// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client;

/// <summary>How long the last line of a talk stays when something else opens after it (Unity-free, for NpcDialogUi). The player
/// closes it sooner with any of the panel's keys.</summary>
public static class DialogReadTime
{
    /// <summary>Before the Missions tab: a short look, the tab says the rest.</summary>
    public const float Short = 1.4f;

    /// <summary>The longest a line holds up the trade window.</summary>
    public const float Longest = 6f;

    /// <summary>Seconds per character: about 20 characters a second.</summary>
    private const float PerCharacter = 0.05f;

    /// <summary>Before the trade window (#4927): as long as the line takes to read, between <see cref="Short"/> and
    /// <see cref="Longest"/>.</summary>
    public static float BeforeTrade(string? line) => Math.Clamp((line?.Length ?? 0) * PerCharacter, Short, Longest);
}
