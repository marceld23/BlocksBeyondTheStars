// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.State;

/// <summary>#4928: what shines on a player (<see cref="SuitEquipment.ShineOf"/>).</summary>
public enum LampShine
{
    /// <summary>Nothing.</summary>
    Dark,

    /// <summary>The beam of a lamp on the helmet.</summary>
    Beam,

    /// <summary>The light stones, all around.</summary>
    Stones,
}
