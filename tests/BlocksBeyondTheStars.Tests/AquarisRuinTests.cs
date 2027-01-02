// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4924 over the shipped ruins of the Grand Technicians, without a server: every small eye a diver can get at wakes somebody
/// who finds a free place beside it, in sight of the diver and never behind a wall — although most of these eyes sit in floors
/// and walls. Plus the spot search by itself (<see cref="AquarisSpots"/>).
/// </summary>
public sealed class AquarisRuinTests
{
    private static readonly GameContent Shipped = TestContent.Shared;

    private static readonly Vector3i[] Faces = { new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1) };

    private readonly ITestOutputHelper _out;

    public AquarisRuinTests(ITestOutputHelper output) => _out = output;

    private static Vector3i Add(Vector3i a, Vector3i b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    [Theory]
    [InlineData("gt_giant_dwelling", 10)]
    [InlineData("gt_sunken_city_grid", 10)]
    [InlineData("gt_sunken_city_ring", 10)]
    [InlineData("gt_fallen_technician", 24)]
    [InlineData("gt_glyph_pillar", 24)]
    [InlineData("gt_red_basin", 24)]
    public void EverySmallEyeOfTheRuins_FindsAPlaceBesideIt(string template, int seeds)
    {
        var civ = Shipped.GetCivilization("grosstechniker")!;
        var t = Shipped.CivilizationTemplateByKey(template)!;
        int revision = LandmarkGenerator.RuinRevisionFor(WorldDescription.CurrentTerrainGeneration);
        int eyes = 0, big = 0, buried = 0, behindWall = 0, inBlock = 0, floods = 0;
        double farthest = 0;
        var failures = new List<string>();
        for (int seed = 1; seed <= seeds; seed++)
        {
            var layout = CivilizationLayouts.Build(t, civ, (seed * 7919L) + 13, seed % 4, Shipped, "sand", revision, airless: false, underwater: true);
            var ruin = new Ruin(layout, t.GroundRow);
            foreach (var eye in ruin.Eyes)
            {
                if (!ruin.IsSingle(eye))
                {
                    big++;
                    continue;
                }

                eyes++;
                var open = Faces.Select(f => Add(eye, f)).Where(c => ruin.Read(c) == AquarisCell.Open).ToList();
                inBlock += Faces.Count(f => ruin.Read(Add(eye, f)) == AquarisCell.Blocked) >= 3 ? 1 : 0;
                floods += open.Any(ruin.IsPocket) && open.Any(c => !ruin.IsPocket(c)) ? 1 : 0;
                var diver = open.FirstOrDefault(ruin.Outside.Contains, new Vector3i(int.MinValue, 0, 0));
                if (diver.X == int.MinValue)
                {
                    buried++; // nobody can aim at it before something round it is mined away
                    continue;
                }

                var head = new Vector3f(diver.X + 0.5f, diver.Y + 0.5f, diver.Z + 0.5f);
                var spot = AquarisSpots.NearEye(ruin.Read, eye, head);
                if (spot is not { } corner)
                {
                    failures.Add($"seed {seed}: no place beside the eye at {eye}");
                    continue;
                }

                AquarisCell Opened(Vector3i c) => c == eye ? AquarisCell.Open : ruin.Read(c); // its own cell is free once it wakes
                if (!AquarisSpots.IsFree(Opened, corner) || !AquarisSpots.IsRoomy(Opened, corner))
                {
                    failures.Add($"seed {seed}: the place {corner} beside the eye at {eye} is no free room");
                }

                if (!AquarisSpots.Box(corner).Any(ruin.Outside.Contains))
                {
                    behindWall++;
                    failures.Add($"seed {seed}: the place {corner} beside the eye at {eye} lies behind a wall");
                }

                var feet = AquarisSpots.Feet(corner);
                farthest = Math.Max(farthest, Math.Sqrt(Math.Pow(feet.X - eye.X - 0.5, 2) + Math.Pow(feet.Y + 0.5 - eye.Y, 2) + Math.Pow(feet.Z - eye.Z - 0.5, 2)));
            }
        }

        _out.WriteLine($"{template}: {seeds} seeds, {eyes} small eyes, {big} cells of big eyes, {buried} buried, {inBlock} with 3+ blocked sides, "
                       + $"{floods} between the sea and an air pocket, {behindWall} behind a wall, farthest place {farthest:0.0}");
        Assert.True(failures.Count == 0, $"{failures.Count} of {eyes}:\n" + string.Join("\n", failures.Take(12)));
    }

    /// <summary>A layout read as the sea floor it is stamped into: water outside and in its empty cells, sand under the ground
    /// row outside the box.</summary>
    private sealed class Ruin
    {
        private readonly LandmarkLayout _layout;
        private readonly int _groundRow;
        private readonly ushort _fluid = Shipped.GetBlock("gt_fluid")!.NumericId.Value;

        public Ruin(LandmarkLayout layout, int groundRow)
        {
            (_layout, _groundRow) = (layout, groundRow);
            ushort eye = Shipped.GetBlock("gt_eye")!.NumericId.Value;
            Eyes = GiantWreckTestWorlds.AllCells(layout.Structure).Where(c => layout.Structure.Get(c.X, c.Y, c.Z) == eye).ToHashSet();
            var s = layout.Structure;
            var queue = new Queue<Vector3i>();
            queue.Enqueue(new Vector3i(-1, s.Height, -1));
            Outside.Add(queue.Peek());
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                foreach (var f in Faces)
                {
                    var c = Add(at, f);
                    if (InBox(c) && !Outside.Contains(c) && Read(c) is AquarisCell.Open or AquarisCell.Passable)
                    {
                        Outside.Add(c);
                        queue.Enqueue(c);
                    }
                }
            }

            bool InBox(Vector3i c) => c.X >= -2 && c.Z >= -2 && c.Y >= -2 && c.X <= s.Width + 1 && c.Z <= s.Length + 1 && c.Y <= s.Height + 1;
        }

        public HashSet<Vector3i> Eyes { get; }

        /// <summary>Every cell a diver gets to from the open sea.</summary>
        public HashSet<Vector3i> Outside { get; } = new();

        public bool IsPocket(Vector3i c) => _layout.Structure.InBounds(c.X, c.Y, c.Z) && _layout.IsAirPocket(c.X, c.Y, c.Z);

        public bool IsSingle(Vector3i eye)
            => !Eyes.Any(e => e != eye && Math.Abs(e.X - eye.X) <= 1 && Math.Abs(e.Y - eye.Y) <= 1 && Math.Abs(e.Z - eye.Z) <= 1);

        public AquarisCell Read(Vector3i c)
        {
            if (!_layout.Structure.InBounds(c.X, c.Y, c.Z))
            {
                return c.Y <= _groundRow ? AquarisCell.Blocked : AquarisCell.Open;
            }

            ushort b = _layout.Structure.Get(c.X, c.Y, c.Z);
            if (b == 0)
            {
                // below the ground row an empty cell that is no cavity and no pocket keeps the sand
                return c.Y <= _groundRow && !_layout.IsCavity(c.X, c.Y, c.Z) && !_layout.IsAirPocket(c.X, c.Y, c.Z) ? AquarisCell.Blocked : AquarisCell.Open;
            }

            var def = Shipped.BlockById(new BlockId(b))!;
            return b == _fluid ? AquarisCell.Passable : def.Solid && def.Category != "flora" ? AquarisCell.Blocked : AquarisCell.Open;
        }
    }

    // ---------------------------------------------------------------- the search by itself

    /// <summary>A world of stone with the given cells open.</summary>
    private static Func<Vector3i, AquarisCell> Carved(Func<Vector3i, bool> open) => c => open(c) ? AquarisCell.Open : AquarisCell.Blocked;

    [Fact]
    public void AnEyeInAThinWall_WakesOnTheSideOfWhoWakesIt()
    {
        // A wall one block thick at x = 0, water on both sides; the eye sits in it.
        var read = Carved(c => c.X != 0);
        var eye = new Vector3i(0, 5, 0);
        var left = AquarisSpots.NearEye(read, eye, new Vector3f(-3.5f, 5.5f, 0.5f))!.Value;
        var right = AquarisSpots.NearEye(read, eye, new Vector3f(3.5f, 5.5f, 0.5f))!.Value;
        Assert.True(AquarisSpots.Feet(left).X < 0f);
        Assert.True(AquarisSpots.Feet(right).X > 0f);
        Assert.True(AquarisSpots.IsFree(read, left) && AquarisSpots.IsFree(read, right));
    }

    [Fact]
    public void AnEyeInTheFloor_WakesAboveIt_AndNotInsideTheDiver()
    {
        var read = Carved(c => c.Y > 0);
        var eye = new Vector3i(0, 0, 0);
        var diver = new Vector3f(0.5f, 2.5f, 0.5f); // floating right over it
        var corner = AquarisSpots.NearEye(read, eye, diver)!.Value;
        var feet = AquarisSpots.Feet(corner);
        Assert.True(feet.Y >= 1f);
        Assert.True(Math.Abs(feet.X - diver.X) >= 1.4f || Math.Abs(feet.Z - diver.Z) >= 1.4f || feet.Y > diver.Y, $"it woke inside the diver: {feet}");
    }

    [Fact]
    public void WithoutRoomRoundTheEye_TheSearchSaysSo_AndTheNextFreeRoomIsFound()
    {
        // A gap one block wide above the eye: no room for a body. Ten blocks off a hall.
        var read = Carved(c => (c.X == 0 && c.Z == 0 && c.Y is > 0 and < 30) || (c.X is > 7 and < 14 && c.Y is > 0 and < 6 && c.Z is > -4 and < 4));
        var eye = new Vector3i(0, 0, 0);
        Assert.Null(AquarisSpots.NearEye(read, eye, new Vector3f(0.5f, 2.5f, 0.5f)));
        var hall = AquarisSpots.Elsewhere(read, eye)!.Value;
        Assert.Equal(8, hall.X);
        Assert.True(AquarisSpots.IsFree(read, hall));
        Assert.Null(AquarisSpots.Elsewhere(Carved(_ => false), eye));
    }

    [Fact]
    public void AClosedBoxIsNoRoom_AHouseIs_AndAnUnloadedWorldCountsAsOpen()
    {
        var corner = new Vector3i(0, 0, 0);
        Assert.False(AquarisSpots.IsRoomy(Carved(c => c.X is 0 or 1 && c.Y is 0 or 1 && c.Z is 0 or 1), corner));
        Assert.True(AquarisSpots.IsRoomy(Carved(c => c.X is >= 0 and < 5 && c.Y is >= 0 and < 3 && c.Z is >= 0 and < 5), corner));
        Assert.True(AquarisSpots.IsRoomy(c => c.X is 0 or 1 && c.Y is 0 or 1 && c.Z is 0 or 1 ? AquarisCell.Open : AquarisCell.Unknown, corner));
    }

    [Fact]
    public void AFigureKnowsItsBoxAgain_FromTheSavedPlace()
    {
        foreach (var corner in new[] { new Vector3i(0, 0, 0), new Vector3i(-5, 40, -7), new Vector3i(1023, 12, 88) })
        {
            Assert.Equal(corner, AquarisSpots.Corner(AquarisSpots.Feet(corner)));
        }
    }
}
