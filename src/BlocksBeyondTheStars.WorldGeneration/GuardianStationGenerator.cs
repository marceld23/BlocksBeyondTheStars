// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// A Guardian station (#4505): the long, dark hall at each end of a Guardian line. The same station-local frame as the
/// intercity hall (<see cref="RailStationGenerator"/>): <c>u</c> along the track from the line's end (0) toward the partner
/// station, <c>v</c> across it, y = 0 the floor row; the same marker names for the end pylon, the exit pylon and the stop, so
/// the intercity builder seats it unchanged. Long enough for the whole Guardian train (a head and ten wagons, ~72 blocks),
/// a five-wide track bed under the five-wide wagons, obsidian platforms with red glowing edges, steel posts, a roof high
/// enough for the cannon turrets, red lamps. Posts for the station's Guardian robots (<see cref="GuardMarker"/>) and its
/// Archive Guardian (<see cref="ArchiveMarker"/>) stand on the platforms.
/// </summary>
public static class GuardianStationGenerator
{
    /// <summary>Along the track: the whole train (72 blocks) with room at both ends.</summary>
    public const int Length = 80;

    /// <summary>Across the track: the 5-wide bed, a glowing edge, a 2-block platform and a post row on each side.</summary>
    public const int Width = 13;

    /// <summary>The floor row, room for the wagons and their roof turrets, and the roof.</summary>
    public const int Height = 9;

    /// <summary>The track's cross index.</summary>
    public const int TrackV = Width / 2;

    /// <summary>The line's end pylon, the exit pylon at the far end, and the stop in the hall's middle (the halted train
    /// centres on it, both its ends inside the hall).</summary>
    public const int EndPylonU = 1;
    public const int ExitPylonU = Length - 1;
    public const int StopU = Length / 2;
    public const int StopV = TrackV + 3;

    /// <summary>The platform row beside the stop where an admin teleport sets somebody down (#4515): clear of the wagons, the
    /// guards' posts and the post row.</summary>
    public const int ArrivalV = TrackV + 5;

    /// <summary>The structure tier the stamper sees.</summary>
    public const string Tier = "guardian_station";

    /// <summary>Marker types of the station's guards: a Guardian robot's post, the Archive Guardian's post.</summary>
    public const string GuardMarker = "guardian_post";
    public const string ArchiveMarker = "archive_post";

    /// <summary>The guards' posts (u, v): four robots spread along both platforms, the Archive Guardian at the middle.</summary>
    private static readonly (int U, int V)[] GuardPosts =
    {
        (12, TrackV - 4), (30, TrackV + 4), (50, TrackV - 4), (68, TrackV + 4),
    };

    private static readonly (int U, int V) ArchivePost = (StopU, TrackV - 4);

    /// <summary>The structure's footprint (X extent, Z extent) for a heading.</summary>
    public static (int W, int L) Footprint(int heading) => heading < 2 ? (Length, Width) : (Width, Length);

    /// <summary>Station-local (u, v) → structure-local (x, z) for a heading.</summary>
    public static (int X, int Z) ToStructure(int heading, int u, int v) => heading switch
    {
        1 => (Length - 1 - u, v),
        2 => (v, u),
        3 => (v, Length - 1 - u),
        _ => (u, v),
    };

    /// <summary>The Guardian station for a heading (the direction from it toward the partner station); from terrain generation 64
    /// (<paramref name="terrainGeneration"/>) with its look.</summary>
    public static SettlementStructure Generate(int heading, GameContent content, int terrainGeneration = 0)
    {
        var (w, l) = Footprint(heading);
        int h = Height;
        var blocks = new ushort[w * h * l];
        var shapes = new Dictionary<int, int>();
        var markers = new List<SettlementMarker>();

        void Set(int u, int y, int v, ushort id)
        {
            var (x, z) = ToStructure(heading, u, v);
            if (x < 0 || y < 0 || z < 0 || x >= w || y >= h || z >= l)
            {
                return;
            }

            blocks[(x * h + y) * l + z] = id;
        }

        LayHall(content, Set);
        if (StructureLook.For(terrainGeneration))
        {
            new RailHallLook(VoxelGrid.Over(w, h, l, blocks, mods: null, shapes), content, (u, v) => ToStructure(heading, u, v)).DressGuardianHall();
        }

        void Mark(string type, int u, int v)
        {
            var (x, z) = ToStructure(heading, u, v);
            markers.Add(new SettlementMarker(type, new Vector3i(x, 0, z)));
        }

        Mark(RailStationGenerator.EndPylonMarker, EndPylonU, TrackV);
        Mark(RailStationGenerator.ExitPylonMarker, ExitPylonU, TrackV);
        Mark(RailStationGenerator.StopMarker, StopU, StopV);
        foreach (var (u, v) in GuardPosts)
        {
            Mark(GuardMarker, u, v);
        }

        Mark(ArchiveMarker, ArchivePost.U, ArchivePost.V);
        return StructureLook.Dress(new SettlementStructure(w, h, l, Tier, ruined: false, inhabitant: string.Empty,
            blocks, markers, buildingCount: 1, mods: null, shapes: shapes),
            StructureLook.For(terrainGeneration), LookProfiles.GuardianHall, content, seed: 0);
    }

    /// <summary>The hall's ground plan in station-local coordinates: the floor, the posts, the roof, the lamps, the pylons
    /// and the stop plate.</summary>
    private static void LayHall(GameContent content, System.Action<int, int, int, ushort> set)
    {
        int h = Height;
        ushort B(string key, ushort fallback = 0) => content.GetBlock(key)?.NumericId.Value ?? fallback;
        ushort stone = B("stone");
        ushort floor = B("obsidian", stone);
        ushort bed = B("steel_floor", floor);
        ushort glow = B("light_red", bed);
        ushort post = B("steel_wall", B("metal_panel", stone));
        ushort roof = B("metal_panel", post);
        ushort sky = B("glass", roof);
        ushort pylon = B(RailRules.PylonBlockKey, post);
        ushort stop = B(RailRules.StopBlockKey, glow);

        for (int u = 0; u < Length; u++)
        {
            for (int v = 0; v < Width; v++)
            {
                int off = System.Math.Abs(v - TrackV);
                set(u, 0, v, off <= 2 ? bed : off == 3 ? glow : floor);
                set(u, h - 1, v, off <= 2 ? sky : roof);
            }
        }

        for (int u = 0; u < Length; u += 8)
        {
            for (int y = 1; y < h - 1; y++)
            {
                set(u, y, 0, post);
                set(u, y, Width - 1, post);
            }

            set(u, h - 2, 2, glow); // the red lamps under the roof over both platforms
            set(u, h - 2, Width - 3, glow);
        }

        for (int y = 1; y < h - 1; y++)
        {
            set(Length - 1, y, 0, post);
            set(Length - 1, y, Width - 1, post);
        }

        set(EndPylonU, 0, TrackV, pylon);
        set(ExitPylonU, 0, TrackV, pylon);
        set(StopU, 0, StopV, stop);
    }
}
