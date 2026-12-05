// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The behaviour rules of the school club animals (#4122, terrain generation 50) that are new to the server — everything else
/// they do is an existing rule their records switch on:
/// <list type="bullet">
/// <item><b>Guards its spot</b> (#4125, the Hai-Schwein, <see cref="CreatureSpecies.GuardRange"/>) — a player who comes closer
/// than the range to an awake, wild individual provokes it for <see cref="GuardGrudgeSeconds"/>: the provoked path does the rest
/// (it turns on the player and bites in chunks with its record's bite, then calms down when the grudge lapses). It never
/// hunts across the map: walk away and it lets go. Planet enemies off, a calmed or frozen animal, a companion — no bite, as
/// for every other animal.</item>
/// <item><b>Its own gift</b> (#4124, the Glitzerpferd, <see cref="CreatureSpecies.GiftItem"/>) — the calm-gift rule of the
/// flowerling (<c>GameServerFlowerling</c>) hands over the record's item instead of berries and material blocks.</item>
/// <item><b>The scan</b> — a line per new body trait (<see cref="SchoolClubScanTraits"/>).</item>
/// </list>
/// The crazy chicken's movement is the <see cref="LocomotionStyle.Crazy"/> style of the shared locomotion controller.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How long a guarding animal stays angry after a player came too close (seconds) — short, so it lets go soon
    /// after the player has walked off (kid-friendly: a snap, not a hunt).</summary>
    public const double GuardGrudgeSeconds = 6.0;

    /// <summary>#4125: provokes every awake, wild guarding animal with a player of the world within its
    /// <see cref="CreatureSpecies.GuardRange"/>. Runs every creature tick; no allocation (the reactor list is reused).</summary>
    private void TickGuardedSpots(List<PlayerSession> reactors)
    {
        if (_creatures.Count == 0 || reactors.Count == 0 || !PlanetEnemiesActive)
        {
            return;
        }

        foreach (var c in _creatures)
        {
            if (c.IsCompanion || c.FrozenTimer > 0 || !_speciesById.TryGetValue(c.SpeciesId, out var sp) || sp.GuardRange <= 0f
                || IsCalmed(c) || !SpeciesActive(sp, c.Position))
            {
                continue;
            }

            float range2 = sp.GuardRange * sp.GuardRange;
            foreach (var s in reactors)
            {
                if (HostilesIgnore(s.State) || WrapDistSq(s.State.Position, c.Position) > range2)
                {
                    continue;
                }

                c.ProvokeTimer = System.Math.Max(c.ProvokeTimer, GuardGrudgeSeconds);
                break;
            }
        }
    }

    /// <summary>The scan lines of the school club animals' traits (#4123–#4127): five legs, the sparks and their gift, the
    /// guarded spot, the antennae, the crazy gait — and the Dignarkdinner's crystal body (#4275). Empty for every other species.</summary>
    internal static IEnumerable<string> SchoolClubScanTraits(CreatureSpecies sp)
    {
        if (sp.Legs == 5)
        {
            yield return "ui.scan.body.five_legs";
        }

        if (sp.Sparkles && sp.GiftsWhenCalm && !string.IsNullOrEmpty(sp.GiftItem))
        {
            yield return "ui.scan.body.sparkles"; // "Glitters — come close calmly and it leaves you a gift"
        }

        if (sp.GuardRange > 0f)
        {
            yield return "ui.scan.body.guards_spot";
        }

        if (sp.Antennae > 0)
        {
            yield return "ui.scan.body.antennae";
        }

        if (sp.LocoStyle == LocomotionStyle.Crazy)
        {
            yield return "ui.scan.body.crazy";
        }

        if (CrystalBipedRules.IsCrystalBiped(sp))
        {
            yield return "ui.scan.body.crystal"; // #4275: the Dignarkdinner — it attacks, but a walking player gets away
        }
    }
}
