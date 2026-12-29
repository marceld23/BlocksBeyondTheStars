// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What VEGA says about flying over a planet and about the old landing pads (#4801; canon C23 in
/// docs/developer/LORE_STRUCTURE.md). Every line comes once per player, with a pause between two of them, and only in a quiet
/// moment; what does not fit now comes later in the flight or on a later one.
/// <list type="number">
/// <item><c>vega.hint.air_first</c>: the first flight.</item>
/// <item><c>vega.hint.air_pads</c>: how to land on a pad, with a pad nearby.</item>
/// <item>Where the pads come from, when the player has one of a planet's old pads in sight from the air or lands on one
/// (<see cref="TellOfOldPads"/>).</item>
/// </list>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Seconds after the start of a flight, and after VEGA's last line, before she says more about flying.</summary>
    internal const double AirTalkPauseSeconds = 25.0;

    /// <summary>How far away a landing pad counts as nearby: the client marks pads up to here.</summary>
    internal const float AirPadsNearbyRange = 1200f;

    /// <summary>How far away an old pad is in sight from the air: inside the drawn land on every graphics level.</summary>
    internal const float OldPadsInSightRange = 500f;

    /// <summary>The per-player key of "VEGA wondered who levelled the pads".</summary>
    internal const string OldPadsPuzzledKey = "story:pads_puzzled";

    /// <summary>The per-player key of "VEGA knows that the Service levelled the pads".</summary>
    internal const string OldPadsServiceKey = "story:pads_service";

    private const string OldPadsNeutralHint = "old_pads";

    /// <summary>A flight begins, by a dive or a lift-off.</summary>
    private void ShipAiOnAirborne(PlayerSession session)
    {
        if (QuietForAirTalk(session))
        {
            ShipAiHintOnce(session, "air_first");
        }
    }

    /// <summary>Once a second while the player flies.</summary>
    private void ShipAiOnAirTick(PlayerSession session)
    {
        if (!QuietForAirTalk(session))
        {
            return;
        }

        ShipAiHintOnce(session, "air_first"); // for a flight that began in no quiet moment
        if (_uptime - session.Flight.AirborneSince < AirTalkPauseSeconds || VegaJustSpoke(session))
        {
            return;
        }

        if (!session.State.Milestones.Contains("vega:hint:air_pads") && PadWithin(session, AirPadsNearbyRange))
        {
            ShipAiHintOnce(session, "air_pads");
        }

        if (!VegaJustSpoke(session) && NextOldPadsLine(session) is { } line && OldPadsHere(session) && PadWithin(session, OldPadsInSightRange))
        {
            TellOfOldPads(session, line);
        }
    }

    /// <summary>The ship was put down from the air; <paramref name="kind"/> is one of <c>GameEventKeys.AirLanded*</c>.</summary>
    private void ShipAiOnAirLanded(PlayerSession session, string kind)
    {
        if (kind == GameEventKeys.AirLandedPad)
        {
            ShipAiOnOldPad(session);
        }
    }

    /// <summary>After a landing on an old pad, for whoever never saw one from the air. The basic training goes first: its own lines
    /// come with the same landing.</summary>
    private void ShipAiOnOldPad(PlayerSession session)
    {
        if (NextOldPadsLine(session) is { } line && OldPadsHere(session) && !TutorialPackRunning(session)
            && PlayerPad(session) is { BasePad: false, FreeSpot: false }
            && QuietForAirTalk(session) && !VegaJustSpoke(session))
        {
            TellOfOldPads(session, line);
        }
    }

    /// <summary>No fight, no enemy near, no fall, no low vitals, no scene and no automatic journey.</summary>
    private bool QuietForAirTalk(PlayerSession session)
        => IncidentPersonRefusal(session) is null && IncidentDangerRefusal(session) is null && StagedMomentRefusal(session) is null;

    private bool VegaJustSpoke(PlayerSession session) => _uptime - session.Story.Help.LineAt < AirTalkPauseSeconds;

    /// <summary>Whether the pads of the active world are the old ones of a planet. The pads of a city world belong to its port; about
    /// moons, asteroids and gas worlds the pad map says enough.</summary>
    private bool OldPadsHere(PlayerSession session)
        => _world.Planet is { Void: false, IsGasWorld: false, CityWorld.Length: 0 }
           && _galaxy?.FindBody(session.CurrentLocationId) is { Kind: CelestialKind.Planet };

    /// <summary>Whether a landing pad of the active world lies within a distance of the player, height left aside. A pad under water
    /// or in lava cannot be seen and does not count.</summary>
    private bool PadWithin(PlayerSession session, float range)
    {
        var at = session.State.Position;
        foreach (var pad in _landingPads)
        {
            var centre = new Vector3f(pad.CenterX + 0.5f, at.Y, pad.CenterZ + 0.5f);
            if (!pad.Wet && !pad.Molten && WorldConstants.WrapDistanceSquared(at, centre, _world.Circumference) <= range * range)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What is left to tell this player about the old pads, or null: before their story knows the Service (B2) VEGA is
    /// puzzled, from then on she remembers, and whoever is past B2 already hears only that. Without her story there is one neutral
    /// hint.</summary>
    private string? NextOldPadsLine(PlayerSession session)
    {
        var told = session.State.Milestones;
        var lore = SpsTowerLoreOf(session);
        if (lore == SpsTowerLore.Neutral)
        {
            return told.Contains("vega:hint:" + OldPadsNeutralHint) ? null : OldPadsNeutralHint;
        }

        if (told.Contains(OldPadsServiceKey))
        {
            return null;
        }

        return lore >= SpsTowerLore.Service ? OldPadsServiceKey : told.Contains(OldPadsPuzzledKey) ? null : OldPadsPuzzledKey;
    }

    /// <summary>Speaks what <see cref="NextOldPadsLine"/> named.</summary>
    private void TellOfOldPads(PlayerSession session, string line)
    {
        if (line == OldPadsNeutralHint)
        {
            ShipAiHintOnce(session, OldPadsNeutralHint);
            return;
        }

        session.State.Milestones.Add(line);
        _repo.SavePlayer(session.State);
        SendVegaLine(session, line == OldPadsServiceKey ? "story.vega.pads.service" : "story.vega.pads.puzzled", 2);
    }

    /// <summary>Test seam: the landing pads of the world a player is on.</summary>
    internal IReadOnlyList<LandingPad> LandingPadsOfForTest(PlayerSession session)
    {
        Serve(session);
        return _landingPads;
    }
}
