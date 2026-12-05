// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Dignarkdinner (#4275, terrain generation 53 — a blue crystal being designed by Ben from the school club) on the server.
/// Everything it does is an existing rule its record switches on: it hunts a player who comes near (an Aggressive temperament:
/// the classic aggro range and give-up leash, bites only while planet enemies are active), it is slower than a walking player
/// (a Strider of speed 3), and it drops its diamonds through the creature loot. The one rule of its own is the cap: it lives
/// alone or in a pair — at most <see cref="CrystalBipedRules.MaxWildAtOnce"/> wild ones about at a time, so a child never meets
/// a crowd of them. The body height and footprint come from <see cref="CrystalBipedRules"/>, the scan line from
/// <see cref="SchoolClubScanTraits"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>#4275: whether the spawner must not place another of this crystal biped species — a pair is about already.</summary>
    internal bool CrystalBipedCapReached(CreatureSpecies sp)
        => CrystalBipedRules.IsCrystalBiped(sp) && WildCountOf(sp.Id) >= CrystalBipedRules.MaxWildAtOnce;

    /// <summary>Test seam: puts <paramref name="sp"/> on this world's roster (as if the world had rolled it), so a test can spawn,
    /// scan and fight the real species. A species with the same id is replaced.</summary>
    public void JoinRosterForTest(CreatureSpecies sp)
    {
        _speciesRoster = _speciesRoster.Where(s => s.Id != sp.Id).Append(sp).ToArray();
        _speciesById[sp.Id] = sp;
        _locoProfiles[sp.Id] = LocomotionController.ForSpecies(sp);
    }
}
