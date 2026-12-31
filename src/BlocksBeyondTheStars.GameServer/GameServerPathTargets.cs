// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the steps of stories, lessons and projects ask to be built, as target words (#4869).</summary>
public sealed partial class GameServer
{
    /// <summary>The targets of every running step of the player, the objective line's step first; empty when none of them
    /// needs anything built.</summary>
    private IReadOnlyList<GuidedTarget> RunningTargetsOf(PlayerSession s) => Array.Empty<GuidedTarget>();
}
