// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// #4924: one Grand Technician a player woke in this save — an entry of <see cref="WorldMetadata.AquarisAwake"/>. The figure
/// itself is never saved: the server puts it back from this record whenever its world is loaded. The list holds at most one
/// entry today; it is a list so that more may wake one day without another format.
/// </summary>
public sealed class AquarisRecord
{
    /// <summary>The body (location id) it lives on.</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>Where it floats: the middle of its feet (X and Z wrapped into the body).</summary>
    public float X { get; set; }

    /// <summary>See <see cref="X"/>.</summary>
    public float Y { get; set; }

    /// <summary>See <see cref="X"/>.</summary>
    public float Z { get; set; }

    /// <summary>When it woke (UTC, ISO 8601).</summary>
    public string WokenUtc { get; set; } = string.Empty;

    /// <summary>The player id of whoever woke it.</summary>
    public string WokenBy { get; set; } = string.Empty;

    /// <summary>Whether somebody gave it a Language Memory: from then on it talks, with everybody.</summary>
    public bool Speaks { get; set; }

    /// <summary>The player id of whoever gave it the Language Memory ("" = nobody yet).</summary>
    public string MemoryBy { get; set; } = string.Empty;
}
