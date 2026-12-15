// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The random mini events on a planet (#4152): <c>tumbli_crash</c> (the Tumblis' crash landing, #4159 —
/// <c>GameServerIncidentsPlanet.Tumbli*.cs</c>), <c>sps_probe</c> (an old survey probe, #4160 —
/// <c>GameServerIncidentsPlanet.Probe.cs</c>), <c>bottle_post</c> (a message in a bottle, #4161) and <c>unknown_signal</c>
/// (an unknown signal, #4162 — both in <c>GameServerIncidentsPlanet.Caches.cs</c>), and the two rare alien visitors
/// <c>ml11_visit</c> and <c>zorby_hide</c> (#4406 — <c>GameServerIncidentsPlanet.Visitors.cs</c>). This file registers them and holds what
/// they share: what the world can grant, item lists in the player's language, distances on the wrapped planet.
/// </summary>
public sealed partial class GameServer
{
    internal const string TumbliCrashKey = "tumbli_crash";
    internal const string SpsProbeKey = "sps_probe";
    internal const string BottlePostKey = "bottle_post";
    internal const string UnknownSignalKey = "unknown_signal";

    private void RegisterPlanetIncidents(Dictionary<string, IncidentHandler> table)
    {
        table[TumbliCrashKey] = new IncidentHandler(TumbliCrashStart)
        {
            Tick = TumbliCrashTick,
            Talk = TumbliCrashTalk,
            Choice = TumbliCrashChoice,
        };
        table[SpsProbeKey] = new IncidentHandler(SpsProbeStart) { Tick = SpsProbeTick, Choice = SpsProbeChoice };
        table[BottlePostKey] = new IncidentHandler(BottlePostStart) { Tick = BottlePostTick };
        table[UnknownSignalKey] = new IncidentHandler(UnknownSignalStart)
        {
            Tick = UnknownSignalTick,
            Choice = UnknownSignalChoice,
            MinigameDone = UnknownSignalDecoded,
        };

        // #4406: the two alien visitors an English class designed (GameServerIncidentsPlanet.Visitors/Ml11/Zorby.cs).
        table[Ml11VisitKey] = new IncidentHandler(Ml11VisitStart) { Tick = Ml11VisitTick, Talk = Ml11VisitTalk, Choice = Ml11VisitChoice };
        table[ZorbyHideKey] = new IncidentHandler(ZorbyHideStart) { Tick = ZorbyHideTick, Talk = ZorbyHideTalk, Choice = ZorbyHideChoice };
    }

    // ---------------------------------------------------------------------------------------------
    // Shared by the planet incidents.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Whether the active world can grant a need set: its <c>requires</c> word is checked the way a villager's
    /// wish is (#2601). For <c>flora_drop</c> one of the set's items must drop from a plant growing here (the set's plant
    /// item — the others are made, not picked).</summary>
    private bool PlanetNeedGrantable(IncidentNeedSet set)
        => set.Items.Count > 0 && (string.IsNullOrEmpty(set.Requires)
            || set.Items.Any(a => WorldGrants(set.Requires, a.Item)));

    /// <summary>"4× Iron Plate, 2× Glass" in the player's language (an item group by its group name).</summary>
    private string PlanetItemList(PlayerSession s, IEnumerable<ItemAmount> items)
        => string.Join(", ", items.Select(a => a.Count.ToString(CultureInfo.InvariantCulture) + "× " + PlanetItemName(s.Locale, a)));

    private string PlanetItemName(string locale, ItemAmount a)
        => string.IsNullOrEmpty(a.Group)
            ? LocalizedName(locale, _content.GetItem(a.Item)?.NameKey, a.Item)
            : Localize(locale, GameContent.ItemGroupNameKey(a.Group));

    /// <summary>What the pool still lacks of <paramref name="need"/> (empty = all of it is there).</summary>
    private static List<ItemAmount> PlanetMissing(MaterialPool pool, IEnumerable<ItemAmount> need)
    {
        var missing = new List<ItemAmount>();
        foreach (var a in need)
        {
            int have = pool.Count(a);
            if (have < a.Count)
            {
                missing.Add(new ItemAmount(a.Item, a.Count - have) { Group = a.Group });
            }
        }

        return missing;
    }

    /// <summary>Takes a whole need set from the player at once (backpack, and the hold when aboard — never the worn gear).
    /// Nothing is taken unless everything is there. Out: what is still missing.</summary>
    private bool TryTakePlanetNeed(PlayerSession who, IReadOnlyList<ItemAmount> need, out List<ItemAmount> missing)
    {
        Serve(who);
        var pool = MaterialPool.WithoutEquipment(_content, who.State, _ship);
        missing = PlanetMissing(pool, need);
        if (missing.Count > 0)
        {
            return false;
        }

        pool.Remove(need);
        SendInventory(who);
        return true;
    }

    /// <summary>The core's level-spot search (<see cref="TryFindIncidentSpot"/>) with the footprint's corner wrapped onto the
    /// world (its ring may cross the longitude seam), so the object, the marker and the NPCs beside it share one frame.</summary>
    private bool TryFindPlanetSpot(Vector3f near, int minDist, int maxDist, int width, int length, Random rng, out Vector3i origin)
    {
        if (!TryFindIncidentSpot(near, minDist, maxDist, width, length, rng, out origin))
        {
            return false;
        }

        int circ = _world.Circumference;
        origin = new Vector3i(WorldConstants.WrapX(origin.X, circ), origin.Y, WorldConstants.WrapZ(origin.Z, circ));
        return true;
    }

    /// <summary>The squared distance on the active (planet) world, the short way round its seams.</summary>
    private double PlanetDistSq(Vector3f a, Vector3f b) => WorldConstants.WrapDistanceSquared(a, b, _world.Circumference);

    /// <summary>The players at the incident's place within <paramref name="range"/> of <paramref name="at"/>.</summary>
    private List<PlayerSession> PlanetPlayersNear(Incident inc, Vector3f at, float range)
    {
        double r2 = (double)range * range;
        return IncidentPlayers(inc).Where(p => PlanetDistSq(p.State.Position, at) <= r2).ToList();
    }

    /// <summary>Marks a per-player "already done" flag in the incident's vars. True the first time.</summary>
    private static bool PlanetOnce(Incident inc, string what, PlayerSession s)
    {
        string key = what + ":" + s.State.PlayerId;
        if (inc.Vars.ContainsKey(key))
        {
            return false;
        }

        inc.Vars[key] = "1";
        return true;
    }

    private static void SetPlanetTime(Incident inc, string key, double at)
        => inc.Vars[key] = at.ToString("R", CultureInfo.InvariantCulture);

    private static double PlanetTime(Incident inc, string key)
        => inc.Vars.TryGetValue(key, out string? v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double t)
            ? t
            : double.MaxValue;

    /// <summary>Keeps the incident open until at least <paramref name="at"/> (plus a little slack).</summary>
    private static void KeepPlanetIncidentOpen(Incident inc, double at) => inc.ExpiresAt = Math.Max(inc.ExpiresAt, at + 5.0);
}
