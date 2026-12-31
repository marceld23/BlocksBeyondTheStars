// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Something a guided player is to build now.</summary>
/// <param name="Target">A target word (<see cref="PathTargets"/>).</param>
/// <param name="Blueprint">The blueprint it needs, or null.</param>
/// <param name="Count">How many are still to do: runs of the recipe for <c>craft:</c>, pieces for <c>item:</c>, otherwise 1.</param>
internal readonly record struct GuidedTarget(string Target, string? Blueprint, int Count);

/// <summary>
/// What VEGA's hints need to know about a guided player's path (#4871): the targets, and everything that leads to them. Built
/// once per change (<see cref="GuidedPathSystem.ViewOf"/>). What the player OWNS is not in here — it changes every second, so
/// whoever reads the view asks for it.
/// </summary>
internal sealed class GuidedView
{
    /// <summary>The player's section of the path.</summary>
    public string Section { get; init; } = string.Empty;

    /// <summary>The targets of every running step, the objective line's first, then the section's gear in file order.</summary>
    public IReadOnlyList<GuidedTarget> Targets { get; init; } = Array.Empty<GuidedTarget>();

    /// <summary>How many of <see cref="Targets"/> come from running steps. They stay open until the step is done; the gear
    /// behind them is through once the player has it.</summary>
    public int Running { get; init; }

    /// <summary>Blueprints on the way to the targets, missing prerequisites included: key → order (0 = first).</summary>
    public IReadOnlyDictionary<string, int> Blueprints { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>Recipes on the way: key → order, a target before its parts.</summary>
    public IReadOnlyDictionary<string, int> Recipes { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>What has to be collected or made on the way: item key → the target word it is for.</summary>
    public IReadOnlyDictionary<string, string> Materials { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
