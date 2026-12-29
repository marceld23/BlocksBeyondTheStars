// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// #4789: a body whose world is being built for the first time — an entry of <see cref="WorldMetadata.UnfinishedBodies"/>, written
/// when the load begins and removed when it is done. A record found at the start of the server means the load was cut off in the
/// middle: what it had written is removed again, so the next load starts clean. Only what cannot be found by the body's id alone
/// is kept here.
/// </summary>
public sealed class UnfinishedBodyRecord
{
    /// <summary>The body (location id).</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>The entries of <c>WorldMetadata.GeneratedLoot</c> this load added.</summary>
    public List<string> LootKeys { get; set; } = new();

    /// <summary>This load spent the world's guaranteed guide tower (<see cref="WorldMetadata.SpsTowerGuaranteeSpent"/>).</summary>
    public bool TowerGuaranteeSpent { get; set; }
}
