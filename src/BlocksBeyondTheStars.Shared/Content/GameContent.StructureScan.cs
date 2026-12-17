// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>What the Guardian scanner counts on a planet (#4437, <c>data/scan_structures.json</c>).</summary>
public sealed partial class GameContent
{
    /// <summary>The structure kinds a tier-4 planet scan shows — nothing until <see cref="SetStructureScan"/>.</summary>
    public StructureScanRules StructureScan { get; private set; } = StructureScanRules.Empty;

    /// <summary>Replaces the scan rules (null shows nothing).</summary>
    public void SetStructureScan(StructureScanRules? rules) => StructureScan = rules ?? StructureScanRules.Empty;
}
