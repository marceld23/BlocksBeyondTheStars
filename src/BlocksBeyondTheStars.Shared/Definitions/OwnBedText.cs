// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>What the server says when a bed becomes the player's own (#4744). An older client would show an unknown key as
/// it is, so the token is one it knows ("Respawn point set to your quarters.") with an argument it leaves out.</summary>
public static class OwnBedText
{
    public const string Token = "@srv.station.quarters_set:own_bed";

    /// <summary>The locale key of the sentence.</summary>
    public const string Key = "srv.base.own_bed";

    /// <summary>The locale key a client shows for a server token's key and argument: every other token is its own key.</summary>
    public static string ReasonKey(string key, string? arg) => "@" + key + ":" + arg == Token ? Key : key;
}
