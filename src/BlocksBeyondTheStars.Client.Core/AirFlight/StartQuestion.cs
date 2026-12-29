// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>One answer to "where do you want to fly?".</summary>
public enum StartChoice : byte
{
    /// <summary>Straight into orbit, as every launch before.</summary>
    Orbit,

    /// <summary>The pilot flies over the planet himself.</summary>
    Self,

    /// <summary>Stay here and look at the map.</summary>
    Map,
}

/// <summary>What the cockpit of a landed ship asks (#4798): three ways, or two where nobody can fly over the land — an older
/// server, a server whose rules forbid it, a body without a sky to fly in.</summary>
public sealed class StartQuestion
{
    private static readonly StartQuestion Three = new StartQuestion("ui.launch.title3", StartChoice.Orbit, StartChoice.Self, StartChoice.Map);

    private static readonly StartQuestion Two = new StartQuestion("ui.launch.title", StartChoice.Orbit, StartChoice.Map);

    private StartQuestion(string titleKey, params StartChoice[] buttons)
    {
        TitleKey = titleKey;
        Buttons = buttons;
    }

    public string TitleKey { get; }

    /// <summary>From left to right; the first one is what E and Enter mean.</summary>
    public IReadOnlyList<StartChoice> Buttons { get; }

    /// <summary>The same question is the same object, so whoever drew it sees when it is another one.</summary>
    /// <param name="canFlyOver">The server knows the flight over planets and allows it.</param>
    /// <param name="bodyAllowsFlight">This body has a sky to fly in.</param>
    public static StartQuestion Of(bool canFlyOver, bool bodyAllowsFlight) => canFlyOver && bodyAllowsFlight ? Three : Two;

    public static string TextKey(StartChoice choice) => choice switch
    {
        StartChoice.Orbit => "ui.launch.orbit",
        StartChoice.Self => "ui.launch.self",
        _ => "ui.launch.no",
    };
}
