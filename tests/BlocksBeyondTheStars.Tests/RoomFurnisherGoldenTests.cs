// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Goldens of the room furnisher's level 1 (#4341) — what every world before terrain generation 54 furnishes its rooms
/// with — and of the structures of a generation-53 world whose rooms the furnisher fills (a procedural and a module
/// settlement, a city, kit stations, planned settlements, whole templates). The pins were taken BEFORE the furnisher got
/// its level 2, so they prove that level 1 still writes exactly the cells it wrote and that no generation-53 caller reaches
/// level 2: settlements are stamped once but re-derive their markers at every load, and kit stations are stamped again
/// every session, so a leak would let an existing world drift. Blocks are hashed by KEY (<see cref="StructureGoldenHash"/>),
/// never by numeric id. These pins must never be re-pinned for a furnishing change — such a change needs a new level
/// behind a new generation.
/// </summary>
public sealed partial class RoomFurnisherGoldenTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly long[] Seeds = { 1, 7, 20261211 };

    private static string N(long seed) => seed.ToString(CultureInfo.InvariantCulture);

    private static List<(int X, int Z)> Rect(int x0, int z0, int w, int l)
    {
        var cells = new List<(int X, int Z)>();
        for (int x = x0; x < x0 + w; x++)
        {
            for (int z = z0; z < z0 + l; z++)
            {
                cells.Add((x, z));
            }
        }

        return cells;
    }

    /// <summary>The rooms every role is furnished in: the interiors of procedural houses (the NPC's centre, the door row and
    /// the ladder corner reserved), a hall, a cramped room, an L-shaped authored room and a wide one.</summary>
    internal static IEnumerable<(string Name, List<(int X, int Z)> Region, HashSet<(int X, int Z)> Reserved, int Clearance)> Rooms()
    {
        yield return ("tiny", Rect(1, 1, 3, 3), new HashSet<(int X, int Z)> { (2, 2) }, 3);
        yield return ("house5", Rect(1, 1, 5, 5), new HashSet<(int X, int Z)> { (3, 3), (2, 1), (3, 1) }, 3);
        yield return ("upper5", Rect(1, 1, 5, 5), new HashSet<(int X, int Z)> { (1, 1), (2, 1), (1, 2) }, 3);
        yield return ("hall7x6", Rect(0, 0, 7, 6), new HashSet<(int X, int Z)> { (3, 0), (4, 0), (3, 1), (4, 1) }, 4);
        var ell = Rect(0, 0, 6, 3);
        ell.AddRange(Rect(0, 3, 3, 4));
        yield return ("ell", ell, new HashSet<(int X, int Z)> { (1, 1) }, 2);
        yield return ("wide9x8", Rect(0, 0, 9, 8), new HashSet<(int X, int Z)> { (4, 4), (0, 3), (0, 4) }, 3);
        yield return ("low", Rect(0, 0, 4, 4), new HashSet<(int X, int Z)>(), 1);
    }

    internal static IEnumerable<(string Name, RoomFurnisher.Palette Palette)> LevelOnePalettes()
    {
        foreach (var style in new[] { RoomFurnisher.Style.Village, RoomFurnisher.Style.Town, RoomFurnisher.Style.Alien, RoomFurnisher.Style.Station })
        {
            yield return (style.ToString(), RoomFurnisher.PaletteFor(style, Content));
        }

        var lit = RoomFurnisher.PaletteFor(RoomFurnisher.Style.Station, Content);
        lit.CeilingLit = true;
        yield return ("StationCeilingLit", lit);
    }

    /// <summary>Every write of one furnishing, in the order it was made, into <paramref name="h"/>.</summary>
    internal static void FurnishInto(StructureGoldenHash h, RoomFurnisher.Palette palette, RoomFurnisher.RoomRole role,
        List<(int X, int Z)> region, HashSet<(int X, int Z)> reserved, int clearance, long seed)
    {
        var writes = new List<(int X, int Y, int Z, ushort B, int Shape, int Tint, int Glow)>();
        int written = RoomFurnisher.Furnish((x, y, z, b, shape, tint, glow) => writes.Add((x, y, z, b, shape, tint, glow)),
            region, 1, clearance, palette, role, new HashSet<(int X, int Z)>(reserved), new Random(unchecked((int)seed)));
        h.Add(written).Add(writes.Count);
        foreach (var w in writes)
        {
            h.Add(w.X).Add(w.Y).Add(w.Z).Cell(w.B, w.Tint, w.Glow, w.Shape);
        }
    }

    [Fact]
    public void LevelOne_FurnishesEveryRoleExactlyAsBefore()
    {
        var cases = new List<(string, ulong)>();
        foreach (var (name, palette) in LevelOnePalettes())
        {
            var h = new StructureGoldenHash(Content);
            foreach (RoomFurnisher.RoomRole role in Enum.GetValues(typeof(RoomFurnisher.RoomRole)))
            {
                foreach (var room in Rooms())
                {
                    foreach (long seed in Seeds)
                    {
                        h.Add(role.ToString()).Add(room.Name).Add(seed);
                        FurnishInto(h, palette, role, room.Region, room.Reserved, room.Clearance, seed);
                    }
                }
            }

            cases.Add(($"level1:{name}", h.Value));
        }

        StructureGoldens.AssertPinned("room furnisher level 1", LevelOnePins, cases, scope: "level1:");
    }

    /// <summary>Taken 2026-12-11 on the furnisher without a level (before #4341).</summary>
    private static readonly Dictionary<string, string> LevelOnePins = new(StringComparer.Ordinal)
    {
        ["level1:Village"] = "ebbbfa2eafb81850",
        ["level1:Town"] = "8f44b12127c9cdb0",
        ["level1:Alien"] = "cbf135232dfee064",
        ["level1:Station"] = "8f44b12127c9cdb0",
        ["level1:StationCeilingLit"] = "1a022a2324fd27ca",
    };
}
