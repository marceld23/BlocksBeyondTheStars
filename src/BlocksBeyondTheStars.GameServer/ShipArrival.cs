// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Where a ship puts its pilot after a landing, a respawn, a change of ships or a step inside in space (#4782), in this order:
/// <list type="number">
/// <item>the walkway cell BESIDE the medbay (floor under the feet, two free cells above), rather than on top of the block:
/// the room's ceiling lamp hangs exactly over every station cell (#779), so a player stood on the medbay had their head
/// inside that lamp on every layout ship, "still in the wall in the hauler" after the #1247 reseat (#1259);</item>
/// <item>the top of the medbay when it has the headroom;</item>
/// <item>the middle of the hull, if a body has room there and a floor under it (the box ship has no medbay cell);</item>
/// <item>a free cell beside the helm;</item>
/// <item>any cell in the ship where one can stand, the lowest deck first, then the nearest to the middle.</item>
/// </list>
/// Every place lies in the design box, which keeps water and lava out and always holds air. A hull with no place at all
/// keeps the middle, as before.
/// </summary>
internal static class ShipArrival
{
    private static readonly Vector3i[] Sides =
    {
        new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1),
    };

    /// <summary>The structure-local cell the pilot's feet arrive in.</summary>
    public static Vector3i CellOf(SpaceStructure s, GameContent content)
    {
        if (s.MedbayCell is { } mb)
        {
            if (BesideMedbay(s) is { } feet)
            {
                return feet;
            }

            var top = Up(mb);
            if (StandingRoom(s, top))
            {
                return top;
            }
        }

        var middle = Middle(s);
        return RoomToStand(s, content, middle) ? middle : BesideHelm(s, content) ?? AnyPlace(s, content) ?? middle;
    }

    /// <summary>The same place in the world, for a hull whose local origin is <paramref name="origin"/>.</summary>
    public static Vector3f PointOf(SpaceStructure s, Vector3i origin, GameContent content)
    {
        var cell = CellOf(s, content);
        return new Vector3f(origin.X + cell.X + 0.5f, origin.Y + cell.Y, origin.Z + cell.Z + 0.5f);
    }

    /// <summary>The walkway cell beside the medbay, or null when the design has no medbay or no free side. The ship builder
    /// keeps that cell free of furniture (#1941: the bed's foot half must not land on it).</summary>
    public static Vector3i? BesideMedbay(SpaceStructure s)
        => s.MedbayCell is { } mb
            ? Sides.Select(d => (Vector3i?)Plus(mb, d)).FirstOrDefault(c => StandingRoom(s, c!.Value) && !s.Get(Down(c.Value)).IsAir)
            : null;

    /// <summary>
    /// The cells a crash must leave alone, so that the pilot of the wreck stands where the pilot of the ship did: the place
    /// with the floor under it, and the solid cells the choice went past (a hole in one of them would become the new place).
    /// </summary>
    public static HashSet<Vector3i> CellsToKeep(SpaceStructure s, GameContent content)
    {
        var kept = new HashSet<Vector3i>();
        void KeepPlace(Vector3i feet)
        {
            kept.Add(feet);
            kept.Add(Up(feet));
        }

        var place = CellOf(s, content);
        KeepPlace(place);
        kept.Add(Down(place));
        KeepPlace(Middle(s));
        foreach (var anchor in HelmCells(s).Concat(s.MedbayCell is { } mb ? new[] { mb } : System.Array.Empty<Vector3i>()))
        {
            foreach (var d in Sides)
            {
                KeepPlace(Plus(anchor, d));
            }
        }

        return kept;
    }

    private static Vector3i Middle(SpaceStructure s) => new(s.Width / 2, 1, s.Length / 2);

    private static IEnumerable<Vector3i> HelmCells(SpaceStructure s) => s.StationCells.Where(c => c.Type == "cockpit").Select(c => c.Cell);

    private static Vector3i? BesideHelm(SpaceStructure s, GameContent content)
        => HelmCells(s).SelectMany(helm => Sides.Select(d => (Vector3i?)Plus(helm, d)))
            .FirstOrDefault(c => InBox(s, c!.Value) && StandingRoom(s, c.Value) && Carries(s, content, Down(c.Value)));

    private static Vector3i? AnyPlace(SpaceStructure s, GameContent content)
    {
        var middle = Middle(s);
        Vector3i? best = null;
        (int Y, int Far) bestRank = default;
        for (int y = 1; y <= s.Height; y++)
            for (int z = 0; z < s.Length; z++)
                for (int x = 0; x < s.Width; x++)
                {
                    var c = new Vector3i(x, y, z);
                    if (!StandingRoom(s, c) || !Carries(s, content, Down(c)))
                    {
                        continue;
                    }

                    var rank = (y, (x - middle.X) * (x - middle.X) + (z - middle.Z) * (z - middle.Z));
                    if (best is null || rank.CompareTo(bestRank) < 0)
                    {
                        best = c;
                        bestRank = rank;
                    }
                }

        return best;
    }

    /// <summary>Feet and head cell empty: the player capsule is under two blocks tall.</summary>
    private static bool StandingRoom(SpaceStructure s, Vector3i feet) => s.Get(feet).IsAir && s.Get(Up(feet)).IsAir;

    /// <summary>The middle of a furnished cabin: a rug or a stool there is no obstacle, a full block is.</summary>
    private static bool RoomToStand(SpaceStructure s, GameContent content, Vector3i feet)
        => !Encloses(s, content, feet) && !Encloses(s, content, Up(feet)) && Carries(s, content, Down(feet));

    private static bool Encloses(SpaceStructure s, GameContent content, Vector3i cell)
        => Carries(s, content, cell)
           && (!s.Shapes.TryGetValue(cell, out int shape) || BlockShapeFacts.CanEnclosePlayer(ShapeCode.ShapeOf(shape)));

    /// <summary>A cell a body stands on or bumps into (an unknown block counts, as everywhere on the server).</summary>
    internal static bool Carries(SpaceStructure s, GameContent content, Vector3i cell)
        => s.Get(cell) is { IsAir: false } id && (content.BlockById(id) is not { } def || (def.Solid && def.Category != "flora"));

    private static bool InBox(SpaceStructure s, Vector3i c) => c.X >= 0 && c.X < s.Width && c.Z >= 0 && c.Z < s.Length && c.Y <= s.Height;

    private static Vector3i Up(Vector3i c) => new(c.X, c.Y + 1, c.Z);

    private static Vector3i Down(Vector3i c) => new(c.X, c.Y - 1, c.Z);

    private static Vector3i Plus(Vector3i a, Vector3i b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}
