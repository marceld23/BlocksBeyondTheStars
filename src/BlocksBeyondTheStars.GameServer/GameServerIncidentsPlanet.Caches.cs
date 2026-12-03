// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The two treasure hunts of the planet incidents: <c>bottle_post</c> (#4161) — a bottle glints on the shore, the map in it
/// leads to a chest — and <c>unknown_signal</c> (#4162) — VEGA's tuned-in signal is the beacon of a forgotten cache. Both
/// end at an ordinary treasure chest (the one <c>StampChests</c> scatters: a one-time loot container, revealed on the planet
/// map); looting it completes the incident. If the incident ends first, the chest simply stays a normal treasure.
/// </summary>
public sealed partial class GameServer
{
    internal const string BottleStartLine = "incident.bottle_post.start";
    internal const string BottleMarker = "incident.bottle_post.marker";
    internal const string BottleChip = "incident.bottle_post.chip";
    internal const string BottleFoundLine = "incident.bottle_post.found";
    internal const string BottleChestMarker = "incident.bottle_post.marker_chest";
    internal const string BottleChestChip = "incident.bottle_post.chip_chest";
    internal const string BottleDoneLine = "incident.bottle_post.done";
    internal const string BottleObject = "bottle";

    internal const string SignalStartLine = "incident.unknown_signal.start";
    internal const string SignalTuneLabel = "incident.unknown_signal.c_tune";
    internal const string SignalLaterLabel = "incident.unknown_signal.c_later";
    internal const string SignalLaterLine = "incident.unknown_signal.later";
    internal const string SignalChip = "incident.unknown_signal.chip";
    internal const string SignalDecodedLine = "incident.unknown_signal.decoded";
    internal const string SignalDecodedSelfLine = "incident.unknown_signal.decoded_self";
    internal const string SignalMarker = "incident.unknown_signal.marker";
    internal const string SignalCacheChip = "incident.unknown_signal.chip_cache";
    internal const string SignalDoneLine = "incident.unknown_signal.done";

    /// <summary>The minigame the signal is tuned in with (a registered client minigame).</summary>
    internal const string SignalTunerGame = "signal_tuner";

    /// <summary>The bottle's glass (a dye-able block) and its bottle green.</summary>
    internal const string BottleBlock = "glass";
    private const int BottleDye = 0x3FA66B;

    private const float BottleFindRange = 3f;

    /// <summary>Knowledge for a looted bottle chest goes to everyone this close to it.</summary>
    private const float PlanetCacheRewardRange = 12f;

    private const int PlanetCacheNone = 0;
    private const int PlanetCachePlaced = 1;
    private const string PlanetCacheIdVar = "cache";
    private const string PlanetCacheCellVar = "cache_cell";

    // ---------------------------------------------------------------------------------------------
    // bottle_post
    // ---------------------------------------------------------------------------------------------

    private bool BottlePostStart(PlayerSession lead, Incident inc)
    {
        if (!TryFindShoreSpot(lead.State.Position, 30, 160, inc.Rng, out var bottle))
        {
            return false;
        }

        var bottleAt = new Vector3f(bottle.X + 0.5f, bottle.Y, bottle.Z + 0.5f);
        if (!TryPlanetCacheSpot(bottleAt, 80, 220, inc.Rng, out var chest)
            || !PlaceIncidentObject(inc, BottleObject, bottle, new List<(Vector3i, string, int)> { (new Vector3i(0, 0, 0), BottleBlock, BottleDye) }))
        {
            return false;
        }

        inc.Vars[PlanetCacheCellVar] = PlanetCell(chest);
        SetIncidentSite(inc, bottleAt, BottleMarker);
        SetIncidentObjective(inc, BottleChip);
        IncidentSayAll(inc, BottleStartLine);
        return true;
    }

    /// <summary>1 Hz: the first player at the bottle finds the map — the bottle goes, the chest appears and is marked; once the
    /// chest is looted, everyone near it gets the knowledge and the incident completes.</summary>
    private void BottlePostTick(Incident inc)
    {
        if (inc.Stage == PlanetCachePlaced)
        {
            TryFinishPlanetCache(inc, BottleDoneLine, payKnowledge: true);
            return;
        }

        var finder = PlanetPlayersNear(inc, inc.Site, BottleFindRange).FirstOrDefault();
        if (finder is null)
        {
            return;
        }

        RemoveIncidentObject(inc, BottleObject);
        IncidentSay(finder, inc, BottleFoundLine);
        if (!PlacePlanetCache(inc, inc.Site, 80, 220, BottleChestMarker, BottleChestChip))
        {
            IncidentReward(inc, finder, inc.Def.Knowledge, inc.Def.Reward); // no chest spot left: the find itself pays
            CompleteIncident(inc);
        }
    }

    /// <summary>A dry, standable shore cell between <paramref name="minDist"/> and <paramref name="maxDist"/> blocks from
    /// <paramref name="near"/> with open (not frozen) surface water on one of its four sides: rays every 15° from a random
    /// start angle, walked outwards block by block. Out: the cell the bottle stands in (on the ground).</summary>
    private bool TryFindShoreSpot(Vector3f near, int minDist, int maxDist, Random rng, out Vector3i cell)
    {
        cell = default;
        if (_world.Planet is null || _world.Planet.Void)
        {
            return false;
        }

        int circ = _world.Circumference;
        double turn = rng.NextDouble() * Math.PI * 2.0;
        const int rays = 24;
        for (int k = 0; k < rays; k++)
        {
            double a = turn + k * Math.PI * 2.0 / rays;
            double cos = Math.Cos(a), sin = Math.Sin(a);
            for (int r = minDist; r <= maxDist; r++)
            {
                int x = WorldConstants.WrapX((int)Math.Floor(near.X + cos * r), circ);
                int z = WorldConstants.WrapZ((int)Math.Floor(near.Z + sin * r), circ);
                if (IsPlanetShoreCell(x, z, out cell))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether column (x, z) is dry, real (unbuilt, undug) ground beside open water, with room to stand.</summary>
    private bool IsPlanetShoreCell(int x, int z, out Vector3i cell)
    {
        cell = default;
        var planet = _world.Planet;
        int circ = _world.Circumference;
        if (PlanetColumnWet(x, z) || _generator.IsSurfaceLava(planet, x, z)
            || !(PlanetOpenWater(WorldConstants.WrapX(x + 1, circ), z) || PlanetOpenWater(WorldConstants.WrapX(x - 1, circ), z)
                || PlanetOpenWater(x, WorldConstants.WrapZ(z + 1, circ)) || PlanetOpenWater(x, WorldConstants.WrapZ(z - 1, circ))))
        {
            return false;
        }

        int feet = HunterGroundFeet(x, z);
        var c = new Vector3i(x, feet, z);
        if (Math.Abs(feet - (_generator.SurfaceHeight(planet, x, z) + 1)) > 2
            || IsFluid(_world.GetBlock(new Vector3i(x, feet - 1, z)).Value)
            || IsCollidingBlock(_world.GetBlock(c), fluidsPass: false, foliagePasses: true)
            || IsCollidingBlock(_world.GetBlock(new Vector3i(x, feet + 1, z)), fluidsPass: false, foliagePasses: true)
            || InAnyBaseZone(c) || IsSettlementBlock(c) || EntityBlockedByShip(new Vector3f(x + 0.5f, feet, z + 0.5f)))
        {
            return false;
        }

        cell = c;
        return true;
    }

    /// <summary>Whether the generator puts liquid (or a frozen sea) over this column's ground.</summary>
    private bool PlanetColumnWet(int x, int z)
        => _generator.TryGetWaterSurface(_world.Planet, x, z, out int top, out _) && top >= _generator.SurfaceHeight(_world.Planet, x, z) + 1;

    /// <summary>Open surface water: wet, no ice sheet on it, and still water in the world at its top (nobody filled it in).</summary>
    private bool PlanetOpenWater(int x, int z)
        => _generator.TryGetWaterSurface(_world.Planet, x, z, out int top, out _)
            && top >= _generator.SurfaceHeight(_world.Planet, x, z) + 1
            && _generator.SurfaceIceThickness(_world.Planet, x, z) == 0
            && IsFluid(_world.GetBlock(new Vector3i(x, top, z)).Value);

    // ---------------------------------------------------------------------------------------------
    // unknown_signal
    // ---------------------------------------------------------------------------------------------

    private bool UnknownSignalStart(PlayerSession lead, Incident inc)
    {
        if (!TryPlanetCacheSpot(lead.State.Position, 60, 180, inc.Rng, out var cache))
        {
            return false;
        }

        inc.Vars[PlanetCacheCellVar] = PlanetCell(cache);
        SetIncidentObjective(inc, SignalChip);
        IncidentSay(lead, inc, SignalStartLine, null, (SignalTuneLabel, "tune"), (SignalLaterLabel, "later"));
        return true;
    }

    /// <summary>"Tune in" opens the Signal Tuner for that player; "Later" lets the signal go (the incident ends, nothing is
    /// left behind).</summary>
    private void UnknownSignalChoice(Incident inc, PlayerSession who, string choice)
    {
        if (inc.Stage != PlanetCacheNone)
        {
            return;
        }

        if (choice == "tune")
        {
            OpenIncidentMinigame(inc, who, SignalTunerGame);
        }
        else if (choice == "later")
        {
            IncidentSay(who, inc, SignalLaterLine);
            EndIncident(inc, completed: false);
        }
    }

    /// <summary>Decoded — played (knowledge for the decoder) or, after two failed tries, by VEGA herself (no knowledge): the
    /// cache's chest appears 60–180 blocks from the decoder, revealed and marked.</summary>
    private void UnknownSignalDecoded(Incident inc, PlayerSession who, bool skipped)
    {
        if (inc.Stage != PlanetCacheNone)
        {
            return;
        }

        IncidentSay(who, inc, skipped ? SignalDecodedSelfLine : SignalDecodedLine);
        if (!skipped)
        {
            IncidentReward(inc, who, inc.Def.Knowledge, inc.Def.Reward);
        }

        if (!PlacePlanetCache(inc, who.State.Position, 60, 180, SignalMarker, SignalCacheChip))
        {
            CompleteIncident(inc); // no spot for the cache any more: the decoding was the find
        }
    }

    /// <summary>1 Hz: the looted cache completes the incident.</summary>
    private void UnknownSignalTick(Incident inc)
    {
        if (inc.Stage == PlanetCachePlaced)
        {
            TryFinishPlanetCache(inc, SignalDoneLine, payKnowledge: false);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The chest both of them lead to.
    // ---------------------------------------------------------------------------------------------

    /// <summary>A cell for a cache chest on dry, real ground (the core's spot search for a 1 × 1 footprint: no water — a frozen
    /// sea counts as water —, no base zone, no settlement, no landing pad, no hull or object) that is not lava and where no
    /// chest was ever generated (a looted one never comes back). Out: the chest's cell (one above the ground).</summary>
    private bool TryPlanetCacheSpot(Vector3f near, int minDist, int maxDist, Random rng, out Vector3i cell)
    {
        cell = default;
        int circ = _world.Circumference;
        for (int lo = minDist; lo <= maxDist; lo += 12)
        {
            if (!TryFindPlanetSpot(near, lo, maxDist, 1, 1, rng, out var origin))
            {
                return false;
            }

            int x = WorldConstants.WrapX(origin.X, circ), z = WorldConstants.WrapZ(origin.Z, circ);
            var at = new Vector3i(x, origin.Y, z);
            if (!_generator.IsSurfaceLava(_world.Planet, x, z) && !_meta.GeneratedLoot.Contains(PlanetChestLootKey(at)))
            {
                cell = at;
                return true;
            }
        }

        return false;
    }

    /// <summary>The loot key <c>SpawnStructureLoot("chest", "chest", …)</c> records for a chest in this cell.</summary>
    private static string PlanetChestLootKey(Vector3i cell)
        => "chest:chest:" + PlanetCell(cell).Replace(',', ':');

    /// <summary>The container id of that chest (<c>loot_</c> + the key with every ':' made '_').</summary>
    private static string PlanetChestId(Vector3i cell) => "loot_" + PlanetChestLootKey(cell).Replace(':', '_');

    private static string PlanetCell(Vector3i c)
        => c.X.ToString(CultureInfo.InvariantCulture) + "," + c.Y.ToString(CultureInfo.InvariantCulture) + "," + c.Z.ToString(CultureInfo.InvariantCulture);

    private static Vector3i ParsePlanetCell(string text)
    {
        var p = text.Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return new Vector3i(p[0], p[1], p[2]);
    }

    /// <summary>Places the incident's chest — at the cell chosen at the start, else a new one between
    /// <paramref name="minDist"/> and <paramref name="maxDist"/> blocks from <paramref name="near"/> — reveals it on the planet
    /// map as a treasure, moves the marker to it and sets the row. False when no chest could be placed.</summary>
    private bool PlacePlanetCache(Incident inc, Vector3f near, int minDist, int maxDist, string markerKey, string chipKey)
    {
        var tries = new List<Vector3i>();
        if (inc.Vars.TryGetValue(PlanetCacheCellVar, out string? planned) && planned is not null)
        {
            tries.Add(ParsePlanetCell(planned));
        }

        for (int i = 0; i < 3 && TryPlanetCacheSpot(near, minDist, maxDist, inc.Rng, out var spot); i++)
        {
            tries.Add(spot);
        }

        foreach (var cell in tries)
        {
            if (SpawnPlanetChest(inc, cell) is { } id)
            {
                inc.Vars[PlanetCacheIdVar] = id;
                inc.Stage = PlanetCachePlaced;
                SetIncidentSite(inc, new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 0.5f), markerKey);
                SetIncidentObjective(inc, chipKey);
                return true;
            }
        }

        return false;
    }

    /// <summary>An ordinary treasure chest in <paramref name="cell"/> (the scattered chests' loot and container), revealed on the
    /// planet map. Not listed on the incident: it is a normal treasure and outlives it. Its container id, or null.</summary>
    private string? SpawnPlanetChest(Incident inc, Vector3i cell)
    {
        if (_meta.GeneratedLoot.Contains(PlanetChestLootKey(cell)))
        {
            return null; // a chest stood here once — it never comes back
        }

        SpawnStructureLoot("chest", "chest", new Vector3f(cell.X, cell.Y, cell.Z), inc.Rng);
        string id = PlanetChestId(cell);
        if (_containers.FirstOrDefault(c => c.Id == id) is not { } chest)
        {
            return null;
        }

        RevealPoi(ChestRevealKey(chest));
        return id;
    }

    /// <summary>Once the chest is gone (looted empty): VEGA's last line — and, for the bottle, the knowledge — to everyone near
    /// it, then the incident completes.</summary>
    private void TryFinishPlanetCache(Incident inc, string doneLine, bool payKnowledge)
    {
        if (!inc.Vars.TryGetValue(PlanetCacheIdVar, out string? id) || _containers.Any(c => c.Id == id))
        {
            return;
        }

        foreach (var s in PlanetPlayersNear(inc, inc.Site, PlanetCacheRewardRange))
        {
            IncidentSay(s, inc, doneLine);
            if (payKnowledge)
            {
                IncidentReward(inc, s, inc.Def.Knowledge, inc.Def.Reward);
            }
        }

        CompleteIncident(inc);
    }
}
