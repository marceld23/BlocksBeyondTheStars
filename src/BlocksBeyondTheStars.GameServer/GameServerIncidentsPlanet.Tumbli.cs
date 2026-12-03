// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>tumbli_crash</c> (#4159): the Tumblis (#4153) tumbled down in their patchwork pod. VEGA marks the spot; two or three
/// Tumblis stand in front of the pod and ask — once a player talks to one — for one need set this world can give. Handed
/// over all at once, they thank the giver with a gift set and knowledge (knowledge also for everyone standing near), chirp,
/// and about ten seconds later the pod lifts off with the Tumblis aboard. Nothing is stamped into the terrain: the pod is a
/// world object and leaves with the incident.
/// </summary>
public sealed partial class GameServer
{
    internal const string TumbliStartLine = "incident.tumbli_crash.start";
    internal const string TumbliSeenLine = "incident.tumbli_crash.vega_seen";
    internal const string TumbliMarker = "incident.tumbli_crash.marker";
    internal const string TumbliChip = "incident.tumbli_crash.chip";
    internal const string TumbliAskFirst = "incident.tumbli_crash.ask_first";
    internal const string TumbliAskAgain = "incident.tumbli_crash.ask_again";
    internal const string TumbliFact = "incident.tumbli_crash.fact";
    internal const string TumbliGiveLabel = "incident.tumbli_crash.c_give";
    internal const string TumbliLaterLabel = "incident.tumbli_crash.c_later";
    internal const string TumbliThanks = "incident.tumbli_crash.thanks";
    internal const string TumbliMissing = "incident.tumbli_crash.missing";
    internal const string TumbliLater = "incident.tumbli_crash.later";
    internal const string TumbliLeaving = "incident.tumbli_crash.leaving";
    internal const string TumbliRoleKey = "npc.role.tumbli";
    internal const string TumbliActivityKey = "npc.activity.tumbli_mending";
    internal const string TumbliPodObject = "pod";
    internal const string TumbliChirpTalkA = "tumbli_chirp_1";
    internal const string TumbliChirpTalkB = "tumbli_chirp_2";
    internal const string TumbliChirpThanks = "tumbli_chirp_3";

    /// <summary>The pod lifts off this long after the hand-over.</summary>
    internal const double TumbliLeaveDelay = 10.0;

    /// <summary>VEGA's "no record of them" line comes once per player who first comes this close to the pod.</summary>
    private const float TumbliSeenRange = 20f;

    /// <summary>Knowledge also goes to every player this close to the giver.</summary>
    private const float TumbliHelperRange = 24f;

    private const int TumbliStageWaiting = 0;
    private const int TumbliStageLeaving = 1;

    private const string TumbliNeedVar = "need";
    private const string TumbliGiftVar = "gift";
    private const string TumbliSeedVar = "seed";
    private const string TumbliLeaveVar = "leave_at";

    private bool TumbliCrashStart(PlayerSession lead, Incident inc)
    {
        var grantable = Enumerable.Range(0, inc.Def.Needs.Count).Where(i => PlanetNeedGrantable(inc.Def.Needs[i])).ToList();
        if (grantable.Count == 0
            || !TryFindPlanetSpot(lead.State.Position, 90, 220, TumbliPodSize, TumbliPodSize, inc.Rng, out var origin))
        {
            return false;
        }

        int seed = inc.Rng.Next();
        if (!PlaceIncidentObject(inc, TumbliPodObject, origin, TumbliPodCells(seed)) || SpawnTumblis(inc, origin) == 0)
        {
            return false;
        }

        inc.Vars[TumbliNeedVar] = grantable[inc.Rng.Next(grantable.Count)].ToString(CultureInfo.InvariantCulture);
        inc.Vars[TumbliGiftVar] = inc.Def.Gifts.Count > 0 ? inc.Rng.Next(inc.Def.Gifts.Count).ToString(CultureInfo.InvariantCulture) : "-1";
        inc.Vars[TumbliSeedVar] = seed.ToString(CultureInfo.InvariantCulture);
        SetIncidentSite(inc, TumbliPodCentre(origin), TumbliMarker);
        SetIncidentObjective(inc, TumbliChip);
        IncidentSayAll(inc, TumbliStartLine);
        return true;
    }

    /// <summary>The pod's centre on the ground (its feet height) — the marker and the lift-off point.</summary>
    private static Vector3f TumbliPodCentre(Vector3i origin)
        => new(origin.X + TumbliPodSize / 2f, origin.Y, origin.Z + TumbliPodSize / 2f);

    /// <summary>Two or three Tumblis in front of the pod's window (−Z); a spot that is wet or too steep falls back to any
    /// free spot a few blocks around the pod. The number that stand there.</summary>
    private int SpawnTumblis(Incident inc, Vector3i origin)
    {
        int count = 2 + inc.Rng.Next(2);
        var centre = TumbliPodCentre(origin);
        var names = new List<string>();
        for (int i = 0; i < count; i++)
        {
            var at = TumbliStandSpot(inc, origin, i, count, centre);
            if (at is not { } feet)
            {
                continue;
            }

            string name = TumbliName(inc.Rng, names);
            names.Add(name);
            var npc = IncidentNpc(inc, "settler", "settlers", feet, name, IncidentWire.TumbliLook);
            if (npc is null)
            {
                continue;
            }

            npc.NameKey = TumbliRoleKey;
            npc.ActivityKey = TumbliActivityKey;
            npc.Leash = 1.2f;
            DressTumbli(npc, inc.Rng);
        }

        BroadcastNpcs(); // the look set after IncidentNpc goes out with this tick's NPC list
        return inc.Npcs.Count;
    }

    private Vector3f? TumbliStandSpot(Incident inc, Vector3i origin, int index, int count, Vector3f centre)
    {
        int circ = _world.Circumference;
        float fx = origin.X + 0.5f + (TumbliPodSize - 1) * (index + 0.5f) / count;
        int x = WorldConstants.WrapX((int)Math.Floor(fx), circ);
        int z = WorldConstants.WrapZ(origin.Z - 2, circ);
        int feet = HunterGroundFeet(x, z);
        var spot = new Vector3f(x + 0.5f, feet, z + 0.5f);
        bool wet = _generator.TryGetWaterSurface(_world.Planet, x, z, out int top, out _) && top >= _generator.SurfaceHeight(_world.Planet, x, z) + 1;
        if (!wet && Math.Abs(feet - origin.Y) <= 2 && !EntityBlockedByShip(spot))
        {
            return spot;
        }

        return TryIncidentStandSpot(centre, 4, 7, inc.Rng, out var other) ? other : null;
    }

    private IncidentNeedSet TumbliNeed(Incident inc)
        => inc.Def.Needs[int.Parse(inc.Vars[TumbliNeedVar], CultureInfo.InvariantCulture)];

    private List<ItemAmount> TumbliGift(Incident inc)
    {
        int gift = inc.Vars.TryGetValue(TumbliGiftVar, out string? g) ? int.Parse(g, CultureInfo.InvariantCulture) : -1;
        return gift >= 0 && gift < inc.Def.Gifts.Count ? inc.Def.Gifts[gift] : inc.Def.Reward;
    }

    /// <summary>1 Hz: VEGA's line for each player who first comes near; after the hand-over, the lift-off when it is due.</summary>
    private void TumbliCrashTick(Incident inc)
    {
        if (inc.Stage == TumbliStageLeaving)
        {
            if (_uptime >= PlanetTime(inc, TumbliLeaveVar))
            {
                TumbliLiftOff(inc);
            }

            return;
        }

        foreach (var s in PlanetPlayersNear(inc, inc.Site, TumbliSeenRange))
        {
            if (PlanetOnce(inc, "seen", s))
            {
                IncidentSay(s, inc, TumbliSeenLine);
            }
        }
    }

    /// <summary>E on a Tumbli: a chirp, then the ask (first meeting or "you know Tumblis") with the fact line of the need
    /// and the answers give / later. After the hand-over only a goodbye.</summary>
    private bool TumbliCrashTalk(Incident inc, PlayerSession who, ServerNpc npc)
    {
        string chirp = inc.Rng.Next(2) == 0 ? TumbliChirpTalkA : TumbliChirpTalkB;
        BroadcastToWorld(new SoundFx { SoundId = chirp, X = npc.Pos.X, Y = npc.Pos.Y + 1f, Z = npc.Pos.Z });
        if (inc.Stage != TumbliStageWaiting)
        {
            IncidentDialog(who, npc, inc, IncidentText(who, TumbliLeaving));
            return true;
        }

        bool helpedBefore = who.State.StepProgress.TryGetValue(IncidentCounterPrefix + inc.Key, out int helped) && helped > 0;
        string text = IncidentText(who, helpedBefore ? TumbliAskAgain : TumbliAskFirst)
            + "\n\n" + IncidentText(who, TumbliFact, PlanetItemList(who, TumbliNeed(inc).Items));
        IncidentDialog(who, npc, inc, text, (TumbliGiveLabel, "give"), (TumbliLaterLabel, "later"));
        return true;
    }

    /// <summary>The answer: <c>give</c> hands everything over at once (or names what is still missing and takes nothing),
    /// <c>later</c> just closes with a cheerful line.</summary>
    private void TumbliCrashChoice(Incident inc, PlayerSession who, string choice)
    {
        if (inc.Stage != TumbliStageWaiting)
        {
            return;
        }

        if (choice == "later")
        {
            IncidentDialogReply(IncidentText(who, TumbliLater));
            return;
        }

        if (choice != "give")
        {
            return;
        }

        if (!TryTakePlanetNeed(who, TumbliNeed(inc).Items, out var missing))
        {
            IncidentDialogReply(IncidentText(who, TumbliMissing, PlanetItemList(who, missing)));
            return;
        }

        var gift = TumbliGift(inc);
        IncidentDialogReply(IncidentText(who, TumbliThanks, PlanetItemList(who, gift)));
        IncidentReward(inc, who, inc.Def.Knowledge, gift);
        IncidentRewardNearby(inc, who.State.Position, TumbliHelperRange, inc.Def.Knowledge);
        BroadcastToWorld(new SoundFx { SoundId = TumbliChirpThanks, X = inc.Site.X, Y = inc.Site.Y + 1f, Z = inc.Site.Z });
        inc.Stage = TumbliStageLeaving;
        double leaveAt = _uptime + TumbliLeaveDelay;
        SetPlanetTime(inc, TumbliLeaveVar, leaveAt);
        KeepPlanetIncidentOpen(inc, leaveAt);
        SetIncidentObjective(inc, string.Empty);
    }

    /// <summary>The pod lifts off like a parked trader ship: the launch FX first (the client then flies the pod's own hull
    /// up when its removal arrives), the jets scare the animals off, and the incident completes — the cleanup takes the pod
    /// and the Tumblis away.</summary>
    private void TumbliLiftOff(Incident inc)
    {
        var at = new Vector3f(inc.Site.X, inc.Site.Y - 1f, inc.Site.Z);
        ScareAnimalsOffPad(inc.LocationId, at);
        var fx = new ShipTransitFx
        {
            PlayerId = IncidentObjectPrefix + inc.Id + ":" + TumbliPodObject,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Landing = false,
            Hull = TumbliPatchColours[0],
        };
        foreach (var s in IncidentPlayers(inc))
        {
            Send(s, fx);
        }

        CompleteIncident(inc);
    }
}
