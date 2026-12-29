// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A building as the proofs read it: its cells, its markers and what lies below.</summary>
internal sealed record LookView(VoxelGrid Grid, IReadOnlyList<SettlementMarker> Markers, LookGround Ground)
{
    public static LookView Of(SettlementStructure s)
        => new(s.ToGrid(), s.Markers, s.ColumnFloors is { } floors ? LookGround.Columns(floors, s.Width, s.Length) : LookGround.Row(0));

    public static LookView Of(SettlementStructure s, LookGround ground) => new(s.ToGrid(), s.Markers, ground);

    public static LookView Of(StationStructure s)
        => new(s.ToGrid(), s.Markers.Select(m => new SettlementMarker(m.Type, m.LocalPos, DoorWall.Unknown, m.Data)).ToList(), LookGround.Free);

    public static LookView Of(BuiltStructure b, LookGround ground)
        => new(VoxelGrid.CopyOf(b.Width, b.Height, b.Length, b.Blocks, b.Mods, b.Shapes),
            b.Markers.Select(m => new SettlementMarker(m.Type, new Vector3i(m.X, m.Y, m.Z), m.DoorAxis, m.Data)).ToList(), ground);

    /// <summary>The same building in a higher box, for one whose look needs the room.</summary>
    public LookView Raised(int height)
    {
        var to = new VoxelGrid(Grid.W, height, Grid.L);
        for (int i = 0; i < Grid.Blocks.Length; i++)
        {
            var p = StructureLookProof.CellOf(Grid, i);
            if (Grid.Blocks[i] != 0 && p.Y < height)
            {
                var (tint, glow) = Grid.Mods.TryGetValue(i, out var m) ? m : (0, 0);
                to.Set(p.X, p.Y, p.Z, Grid.Blocks[i], tint, glow, StructureLookProof.ShapeOf(Grid, i));
            }
        }

        return this with { Grid = to };
    }
}

/// <summary>
/// The proofs every refined building must pass. <c>before</c> is the building without the look (a world of generation 63, or the same
/// generator with every profile emptied), <c>after</c> the one with it. Each proof returns what is wrong, one line per finding, so a
/// test says <c>Assert.Empty(StructureLookProof.All(before, after, profile))</c>.
/// </summary>
internal static class StructureLookProof
{
    private const int Listed = 8; // so many findings of one proof are written out

    private static readonly GameContent Content = TestContent.Shared;

    private static readonly LookBlocks Blocks = LookBlocks.For(Content);

    /// <summary>Every proof on a building that stands. <paramref name="profile"/>: the profile it was made with, for the limits.</summary>
    public static List<string> All(LookView before, LookView after, LookProfile? profile = null, int minimum = 0)
    {
        var wrong = OnlyTheLookDiffers(before, after);
        wrong.AddRange(WaysStay(before, after));
        wrong.AddRange(DoorsStay(before, after));
        wrong.AddRange(AirStays(before, after));
        wrong.AddRange(NothingHangs(before, after));
        wrong.AddRange(NoLonelySlope(before, after, profile));
        wrong.AddRange(WithinLimits(before, after, profile, minimum));
        return wrong;
    }

    // ---------------------------------------------------------------- 1: only the look differs

    /// <summary>The cells the look changed or added, in index order.</summary>
    public static List<int> Changed(LookView before, LookView after)
    {
        var (a, b) = (before.Grid, after.Grid);
        return Enumerable.Range(0, a.Blocks.Length).Where(i => (a.Blocks[i] | b.Blocks[i]) != 0 && (a.Blocks[i] != b.Blocks[i] || ShapeOf(a, i) != ShapeOf(b, i)))
            .ToList();
    }

    /// <summary>The same box, every solid cell still solid with its block (an eave of logs may take the roof's), markers equal in type,
    /// place, door and data, a cell added only in a column the building owns.</summary>
    public static List<string> OnlyTheLookDiffers(LookView before, LookView after)
    {
        var (a, b) = (before.Grid, after.Grid);
        if ((a.W, a.H, a.L) != (b.W, b.H, b.L))
        {
            return new List<string> { $"the box changed from {a.W} x {a.H} x {a.L} to {b.W} x {b.H} x {b.L}" };
        }

        var wrong = new List<string>();
        foreach (int i in Changed(before, after))
        {
            var p = CellOf(a, i);
            if (b.Blocks[i] == 0)
            {
                wrong.Add($"{p} was {Name(a.Blocks[i])} and is gone");
            }
            else if (a.Blocks[i] == 0 && !after.Ground.Owns(p.X, p.Z))
            {
                wrong.Add($"{p} was added in a column the building does not own");
            }
            else if (a.Blocks[i] != 0 && a.Blocks[i] != b.Blocks[i] && !Blocks.Is(a.Blocks[i], LookBlocks.Log))
            {
                wrong.Add($"{p} was {Name(a.Blocks[i])} and is {Name(b.Blocks[i])}");
            }
        }

        string Text(SettlementMarker m) => $"{m.Type} {m.LocalPos} {m.DoorAxis} {m.Data}";
        if (!before.Markers.Select(Text).SequenceEqual(after.Markers.Select(Text)))
        {
            wrong.Add("the markers differ: " + string.Join(" | ", before.Markers.Select(Text).Except(after.Markers.Select(Text)).Take(Listed)));
        }

        return Short("only the look differs", wrong);
    }

    // ---------------------------------------------------------------- 3: ways

    /// <summary>From every way in, a walker reaches every marker it reached before, and no way is longer.</summary>
    public static List<string> WaysStay(LookView before, LookView after)
    {
        var starts = before.Markers.Where(m => LookField.IsWayIn(m.Type)).Select(m => m.LocalPos).ToList();
        starts = starts.Count > 0 ? starts : before.Markers.Select(m => m.LocalPos).Take(1).ToList();
        var (one, other) = (Walk(before, starts), Walk(after, starts));
        var wrong = new List<string>();
        foreach (var m in before.Markers)
        {
            int was = Reached(one, before.Grid, m.LocalPos), now = Reached(other, after.Grid, m.LocalPos);
            if (was < int.MaxValue && now > was)
            {
                wrong.Add($"{m.Type} at {m.LocalPos} was {was} steps away and is {(now == int.MaxValue ? "cut off" : now + " steps")}");
            }
        }

        return Short("ways", wrong);
    }

    private static int Reached(Dictionary<int, int> walked, VoxelGrid g, Vector3i p)
    {
        int best = int.MaxValue;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (g.In(p.X + x, p.Y + y, p.Z + z) && walked.TryGetValue(g.Index(p.X + x, p.Y + y, p.Z + z), out int steps))
                    {
                        best = Math.Min(best, steps);
                    }
                }

        return best;
    }

    /// <summary>The steps to every cell a walker two high can stand in: one up or down at a time, ladders both ways.</summary>
    public static Dictionary<int, int> Walk(LookView v, IEnumerable<Vector3i> starts)
    {
        var g = v.Grid;
        var steps = new Dictionary<int, int>();
        var open = new Queue<Vector3i>();
        void Reach(Vector3i p, int n)
        {
            if (g.In(p.X, p.Y, p.Z) && StandsAt(g, p.X, p.Y, p.Z) && steps.TryAdd(g.Index(p.X, p.Y, p.Z), n))
            {
                open.Enqueue(p);
            }
        }

        foreach (var s in starts)
        {
            for (int y = 0; y >= -2; y--)
            {
                Reach(new Vector3i(s.X, s.Y + y, s.Z), 0);
            }
        }

        while (open.Count > 0)
        {
            var p = open.Dequeue();
            int n = steps[g.Index(p.X, p.Y, p.Z)] + 1;
            foreach (var d in HullEdgeForms.Sides)
            {
                if (d.Y != 0)
                {
                    Reach(new Vector3i(p.X, p.Y + d.Y, p.Z), n); // a ladder
                    continue;
                }

                Reach(new Vector3i(p.X + d.X, p.Y, p.Z + d.Z), n);
                if (Passes(g, p.X, p.Y + 2, p.Z))
                {
                    Reach(new Vector3i(p.X + d.X, p.Y + 1, p.Z + d.Z), n);
                }

                if (Passes(g, p.X + d.X, p.Y + 1, p.Z + d.Z))
                {
                    Reach(new Vector3i(p.X + d.X, p.Y - 1, p.Z + d.Z), n);
                }
            }
        }

        return steps;
    }

    private static bool StandsAt(VoxelGrid g, int x, int y, int z)
        => Passes(g, x, y, z) && Passes(g, x, y + 1, z) && (y == 0 || Climbs(g, x, y, z) || Climbs(g, x, y - 1, z) || Footing(g, x, y - 1, z) == NpcFooting.Floor
            || Footing(g, x, y, z) == NpcFooting.FloorPlate);

    private static bool Climbs(VoxelGrid g, int x, int y, int z) => g.Solid(x, y, z) && Content.BlockById(new(g.Get(x, y, z)))?.Climb is { Length: > 0 }
        || Name(g.Get(x, y, z)) == "ladder";

    private static bool Passes(VoxelGrid g, int x, int y, int z)
        => !g.Solid(x, y, z) || Content.BlockById(new(g.Get(x, y, z))) is not { Solid: true } || (Footing(g, x, y, z) is { } f && NpcFootings.PassesBody(f));

    private static NpcFooting? Footing(VoxelGrid g, int x, int y, int z)
        => Content.BlockById(new(g.Get(x, y, z))) is { Solid: true } def && g.Solid(x, y, z) ? NpcFootings.Of(def.Key, g.ShapeAt(x, y, z)) : null;

    // ---------------------------------------------------------------- 4: doors

    /// <summary>No door lane is newly blocked, and the server hangs the same doors.</summary>
    public static List<string> DoorsStay(LookView before, LookView after)
    {
        var doors = before.Markers.Where(m => RoomFurnisher.IsDoorMarker(m.Type)).ToList();
        List<Vector3i> Blocked(VoxelGrid g) => RoomFurnisher.BlockedDoorLanes(g.Get, g.ShapeAt, g.W, g.H, g.L, doors.Select(d => d.LocalPos));
        var wrong = Blocked(after.Grid).Except(Blocked(before.Grid)).Select(p => $"{p} blocks a door lane").ToList();
        foreach (var d in doors)
        {
            DoorProbe.Fit Fit(VoxelGrid g) => DoorProbe.Measure(g.Solid, d.LocalPos.X, d.LocalPos.Y, d.LocalPos.Z,
                d.DoorAxis == DoorWall.Unknown ? null : d.DoorAxis == DoorWall.AlongX);
            var (was, now) = (Fit(before.Grid), Fit(after.Grid));
            if ((was.AxisX, was.Lo, was.Hi, was.HasJamb) != (now.AxisX, now.Lo, now.Hi, now.HasJamb))
            {
                wrong.Add($"the door at {d.LocalPos} is hung another way");
            }
        }

        return Short("doors", wrong);
    }

    // ---------------------------------------------------------------- 5: air

    /// <summary>Every closed room holds the same air. A void without a marker or a door that nobody can enter — the hollow of a roof —
    /// is no room.</summary>
    public static List<string> AirStays(LookView before, LookView after)
    {
        var one = Rooms(before);
        var other = Rooms(after);
        var g = before.Grid;
        var wrong = one.Where(i => !other.Contains(i) && after.Grid.Blocks[i] == 0).Select(i => $"the air at {CellOf(g, i)} leaks out").ToList();
        wrong.AddRange(one.Where(i => before.Grid.Blocks[i] != after.Grid.Blocks[i]).Select(i => $"{CellOf(g, i)} lies in a room and changed"));
        return Short("air", wrong);
    }

    /// <summary>The free cells no way through faces leads out from; a full cube and a door hold the air.</summary>
    private static HashSet<int> Rooms(LookView v)
    {
        var g = v.Grid;
        var doors = new HashSet<int>();
        foreach (var lane in RoomFurnisher.DoorLanes(g.Get, g.W, g.H, g.L, v.Markers.Where(m => RoomFurnisher.IsDoorMarker(m.Type)).Select(m => m.LocalPos)))
        {
            foreach (var (x, z) in lane.Gap)
            {
                for (int y = lane.FootY; g.In(x, y, z) && g.Blocks[g.Index(x, y, z)] == 0; y++)
                {
                    doors.Add(g.Index(x, y, z));
                }
            }
        }

        var seen = new System.Collections.BitArray(g.Blocks.Length);
        bool Holds(int i) => doors.Contains(i) || (g.Blocks[i] != 0 && ShapeCode.IsCube(ShapeOf(g, i)) && Content.BlockById(new(g.Blocks[i])) is { Airtight: true });
        List<int> Flood(IEnumerable<int> from)
        {
            var cells = new List<int>();
            var open = new Stack<int>(from.Where(i => !seen[i] && !Holds(i)));
            foreach (int i in open)
            {
                seen[i] = true;
            }

            while (open.Count > 0)
            {
                int i = open.Pop();
                cells.Add(i);
                foreach (int next in Beside(g, i))
                {
                    if (!seen[next] && !Holds(next))
                    {
                        seen[next] = true;
                        open.Push(next);
                    }
                }
            }

            return cells;
        }

        Flood(Enumerable.Range(0, g.Blocks.Length).Where(i => OnBoxSide(g, i) && !(v.Ground.Grounded && CellOf(g, i).Y == 0 && !OnWallSide(g, i))).Distinct());
        var marked = new HashSet<int>(v.Markers.Where(m => g.In(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z)).Select(m => g.Index(m.LocalPos.X, m.LocalPos.Y, m.LocalPos.Z)));
        var rooms = new HashSet<int>();
        for (int i = 0; i < g.Blocks.Length; i++)
        {
            if (seen[i] || Holds(i))
            {
                continue;
            }

            var cells = Flood(new[] { i });
            if (cells.Any(c => marked.Contains(c) || g.Blocks[c] != 0 || Beside(g, c).Any(doors.Contains)))
            {
                rooms.UnionWith(cells);
            }
        }

        return rooms;
    }

    // ---------------------------------------------------------------- 6: nothing hangs free

    /// <summary>Every added cell touches what stands, in eighths, or lies on bare ground: in the first row, with nothing of the building in
    /// the column below it, so no shaft and no cellar counts. Every ladder, slim lamp and sign keeps the full cube behind it.
    /// <paramref name="buried"/>: the building lies deep in the ground, so rock the grid does not know lies over it; its test checks the shafts itself.</summary>
    public static List<string> NothingHangs(LookView before, LookView after, bool buried = false)
    {
        var (a, b) = (before.Grid, after.Grid);
        var changed = Changed(before, after);
        bool OnBareGround(int i) => CellOf(b, i) is var p && after.Ground.Grounded && after.Ground.Owns(p.X, p.Z) && p.Y == after.Ground.FloorAt(p.X, p.Z) + 1
            && (buried || Enumerable.Range(0, p.Y).All(y => b.Blocks[b.Index(p.X, y, p.Z)] == 0)) && StructureLookForms.Contact(ShapeOf(b, i), 0, 0, -1, 0) > 0;
        var loose = new HashSet<int>(changed.Where(i => a.Blocks[i] == 0 && !OnBareGround(i)));
        for (bool found = true; found;)
        {
            var held = loose.Where(i => HullEdgeForms.Sides.Any(d => Next(b, i, d) is { } at && b.Blocks[at] != 0 && !loose.Contains(at)
                && StructureLookForms.Contact(ShapeOf(b, i), ShapeOf(b, at), d.X, d.Y, d.Z) > 0)).ToList();
            found = held.Count > 0;
            loose.ExceptWith(held);
        }

        var wrong = loose.Select(i => $"{CellOf(b, i)} ({Form(b, i)}) hangs free").ToList();
        foreach (int i in changed.Where(i => a.Blocks[i] != 0 && ShapeCode.IsCube(ShapeOf(a, i))))
        {
            foreach (int at in Beside(b, i).Where(at => b.Blocks[at] != 0 && Content.BlockById(new(b.Blocks[at])) is { Solid: false, Liquid: false }))
            {
                wrong.Add($"{Name(b.Blocks[at])} at {CellOf(b, at)} loses the full wall at {CellOf(b, i)}");
            }
        }

        return Short("nothing hangs free", wrong);
    }

    // ---------------------------------------------------------------- 8: no slope alone

    /// <summary>No single slope, and no square corner between two slopes where the rules could have cut it.</summary>
    public static List<string> NoLonelySlope(LookView before, LookView after, LookProfile? profile = null)
    {
        var g = after.Grid;
        var changed = new HashSet<int>(Changed(before, after));
        bool Sloped(int? i) => i is { } at && changed.Contains(at) && (BlockShape)ShapeCode.ShapeOf(ShapeOf(g, at)) is BlockShape.Ramp or BlockShape.CornerRamp
            or BlockShape.InnerCornerRamp or BlockShape.LowRamp;
        var wrong = changed.Where(i => (BlockShape)ShapeCode.ShapeOf(ShapeOf(g, i)) == BlockShape.Ramp && !HullEdgeForms.Sides.Any(d => Sloped(Next(g, i, d))))
            .Select(i => $"the slope at {CellOf(g, i)} stands alone").ToList();
        if (profile is not null)
        {
            var field = new LookField(before.Grid, before.Ground, Content, before.Markers);
            var planner = new LookPlanner(field, LookRegion.Whole(before.Grid, profile, 0), before.Markers);
            wrong.AddRange(SquareCorners(g, changed).Where(planner.MayCut).Select(i => $"the corner at {CellOf(g, i)} stays square between two slopes"));
        }

        return Short("no slope alone", wrong);
    }

    /// <summary>The plain blocks two slopes run into from two sides, each falling the way the corner would.</summary>
    private static IEnumerable<int> SquareCorners(VoxelGrid g, HashSet<int> changed)
    {
        bool Falls(int? i, int low) => i is { } at && changed.Contains(at) && ShapeOf(g, at) == HullEdgeForms.Slope(HullEdgeForms.Sides[0], HullEdgeForms.Sides[low]);
        for (int i = 0; i < g.Blocks.Length; i++)
        {
            for (int a = 2; a < 4 && g.Blocks[i] != 0 && ShapeOf(g, i) == 0; a++)
                for (int b = 4; b < 6; b++)
                {
                    bool outer = Falls(Next(g, i, HullEdgeForms.Sides[a ^ 1]), b) && Falls(Next(g, i, HullEdgeForms.Sides[b ^ 1]), a);
                    if (outer && !(Next(g, i, HullEdgeForms.Sides[0]) is { } over && g.Blocks[over] != 0))
                    {
                        yield return i;
                    }
                }
        }
    }

    // ---------------------------------------------------------------- 9: limits

    /// <summary>The limits of a profile, its minimum when one is asked for, and never more than its share in one chunk.</summary>
    public static List<string> WithinLimits(LookView before, LookView after, LookProfile? profile, int minimum = 0)
    {
        profile ??= new LookProfile();
        var changed = Changed(before, after);
        int added = changed.Count(i => before.Grid.Blocks[i] == 0);
        int densest = changed.GroupBy(i => CellOf(after.Grid, i) is var p ? (p.X / 16, p.Y / 16, p.Z / 16) : default).Select(c => c.Count()).DefaultIfEmpty().Max();
        var wrong = new List<string>();
        if (changed.Count > profile.MaxCells || changed.Count < minimum)
        {
            wrong.Add($"{changed.Count} cells of the look, allowed {minimum} to {profile.MaxCells}");
        }

        if (added > profile.MaxAdded)
        {
            wrong.Add($"{added} added cells, allowed {profile.MaxAdded}");
        }

        if (densest > profile.MaxPerChunk)
        {
            wrong.Add($"{densest} cells of the look in one chunk, allowed {profile.MaxPerChunk}");
        }

        return Short("limits", wrong);
    }

    /// <summary>The blocks of a building that look outside above its floor: what 8 percent is counted of.</summary>
    public static int OuterCells(LookView v)
    {
        var field = new LookField(v.Grid, v.Ground, Content, v.Markers);
        return Enumerable.Range(0, v.Grid.Blocks.Length).Count(i => v.Grid.Blocks[i] != 0 && ShapeOf(v.Grid, i) == 0
            && CellOf(v.Grid, i) is var p && p.Y > v.Ground.FloorAt(p.X, p.Z) && Enumerable.Range(0, 6).Any(side => field.LooksOut(i, side)));
    }

    // ---------------------------------------------------------------- 7: symmetry, 10: pure

    /// <summary>The look of the building turned four ways and mirrored is the look turned and mirrored; planned twice it is the same.
    /// Small parts are left out: where their group begins is a hash.</summary>
    public static List<string> TurnsAndMirrors(LookView plain, LookProfile profile, long seed, LookMask? mask = null)
    {
        Dictionary<Vector3i, (LookKind Kind, ushort Block, int Shape)> Look(LookView v)
            => StructureLook.Plan(v.Grid, v.Markers, Content, profile, v.Ground, seed, mask).Cells.Where(c => c.Kind != LookKind.Part)
                .ToDictionary(c => CellOf(v.Grid, c.Index), c => (c.Kind, c.Block, c.Shape));
        var look = Look(plain);
        var wrong = Differences("planned twice", look, Look(plain));
        for (int turns = 1; turns < 8 && mask is null; turns++)
        {
            bool mirrored = turns >= 4;
            var v = Turned(plain, turns % 4, mirrored);
            var expected = look.ToDictionary(c => Place(plain.Grid, c.Key, turns % 4, mirrored),
                c => (c.Value.Kind, c.Value.Block, Shape: LookTurns.Turn(mirrored ? LookTurns.MirrorX(c.Value.Shape) : c.Value.Shape, turns % 4)));
            wrong.AddRange(Differences($"turned {turns % 4} mirrored {mirrored}", expected, Look(v)));
        }

        return Short("turns and mirrors", wrong);
    }

    /// <summary>A building turned by quarter turns, before that mirrored left to right.</summary>
    public static LookView Turned(LookView v, int turns, bool mirrored)
    {
        var g = v.Grid;
        bool swap = (turns & 1) == 1;
        var to = new VoxelGrid(swap ? g.L : g.W, g.H, swap ? g.W : g.L);
        for (int i = 0; i < g.Blocks.Length; i++)
        {
            var p = Place(g, CellOf(g, i), turns, mirrored);
            if (g.Blocks[i] != 0)
            {
                var (tint, glow) = g.Mods.TryGetValue(i, out var m) ? m : (0, 0);
                int shape = ShapeOf(g, i);
                to.Set(p.X, p.Y, p.Z, g.Blocks[i], tint, glow, LookTurns.Turn(mirrored ? LookTurns.MirrorX(shape) : shape, turns));
            }

            to.Keep[to.Index(p.X, p.Y, p.Z)] = g.Keep[i];
        }

        DoorWall Axis(DoorWall wall) => !swap || wall == DoorWall.Unknown ? wall : wall == DoorWall.AlongX ? DoorWall.AlongZ : DoorWall.AlongX;
        var ground = v.Ground;
        if (v.Ground.Grounded)
        {
            var floors = new sbyte[to.W * to.L];
            for (int x = 0; x < g.W; x++)
                for (int z = 0; z < g.L; z++)
                {
                    var p = Place(g, new Vector3i(x, 0, z), turns, mirrored);
                    floors[(p.X * to.L) + p.Z] = (sbyte)v.Ground.FloorAt(x, z);
                }

            ground = LookGround.Columns(floors, to.W, to.L);
        }

        return new LookView(to, v.Markers.Select(m => new SettlementMarker(m.Type, Place(g, m.LocalPos, turns, mirrored), Axis(m.DoorAxis), m.Data)).ToList(), ground);
    }

    private static Vector3i Place(VoxelGrid g, Vector3i p, int turns, bool mirrored)
    {
        var (x, z, w, l) = (mirrored ? g.W - 1 - p.X : p.X, p.Z, g.W, g.L);
        for (int n = 0; n < turns; n++)
        {
            (x, z, w, l) = (l - 1 - z, x, l, w);
        }

        return new Vector3i(x, p.Y, z);
    }

    private static List<string> Differences(string what, Dictionary<Vector3i, (LookKind Kind, ushort Block, int Shape)> expected,
        Dictionary<Vector3i, (LookKind Kind, ushort Block, int Shape)> found)
    {
        bool Same(Vector3i p) => found.TryGetValue(p, out var f) && expected[p] is var e && f.Kind == e.Kind && f.Block == e.Block && StructureLookForms.Same(f.Shape, e.Shape);
        var wrong = expected.Keys.Where(p => !Same(p)).Select(p => $"{what}: {p} should be {expected[p]}, is {(found.TryGetValue(p, out var f) ? f.ToString() : "nothing")}").ToList();
        wrong.AddRange(found.Keys.Where(p => !expected.ContainsKey(p)).Select(p => $"{what}: {p} is {found[p]}, should be nothing"));
        return wrong;
    }

    /// <summary>Whether two builds are the same cell by cell, with dye, glow, form and markers.</summary>
    public static List<string> Same(LookView one, LookView other)
    {
        var wrong = OnlyTheLookDiffers(one, other);
        wrong.AddRange(Changed(one, other).Select(i => $"{CellOf(one.Grid, i)} differs"));
        (int, int) Mods(VoxelGrid g, int i) => g.Mods.TryGetValue(i, out var m) ? m : (0, 0);
        wrong.AddRange(Enumerable.Range(0, wrong.Count > 0 ? 0 : one.Grid.Blocks.Length).Where(i => Mods(one.Grid, i) != Mods(other.Grid, i))
            .Select(i => $"{CellOf(one.Grid, i)} has another dye"));
        return Short("the same build", wrong);
    }

    // ---------------------------------------------------------------- helpers

    private static List<string> Short(string proof, List<string> wrong)
        => wrong.Count <= Listed ? wrong.ConvertAll(w => $"{proof}: {w}")
            : wrong.Take(Listed).Select(w => $"{proof}: {w}").Append($"{proof}: … {wrong.Count} in all").ToList();

    public static int ShapeOf(VoxelGrid g, int i) => g.Shapes.TryGetValue(i, out int shape) ? shape : 0;

    public static Vector3i CellOf(VoxelGrid g, int i) => new(i / (g.H * g.L), i / g.L % g.H, i % g.L);

    private static string Form(VoxelGrid g, int i) => $"{Name(g.Blocks[i])} {(BlockShape)ShapeCode.ShapeOf(ShapeOf(g, i))}";

    private static string Name(ushort block) => Content.BlockById(new(block))?.Key ?? block.ToString();

    private static int? Next(VoxelGrid g, int i, Vector3i d)
        => CellOf(g, i) is var p && g.In(p.X + d.X, p.Y + d.Y, p.Z + d.Z) ? g.Index(p.X + d.X, p.Y + d.Y, p.Z + d.Z) : null;

    private static IEnumerable<int> Beside(VoxelGrid g, int i)
    {
        foreach (var d in HullEdgeForms.Sides)
        {
            if (Next(g, i, d) is { } next)
            {
                yield return next;
            }
        }
    }

    private static bool OnWallSide(VoxelGrid g, int i) => CellOf(g, i) is var p && (p.X == 0 || p.Z == 0 || p.X == g.W - 1 || p.Z == g.L - 1);

    private static bool OnBoxSide(VoxelGrid g, int i) => OnWallSide(g, i) || CellOf(g, i) is { Y: 0 } || CellOf(g, i).Y == g.H - 1;
}
