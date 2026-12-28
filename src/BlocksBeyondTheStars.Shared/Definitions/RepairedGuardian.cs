// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The repaired Guardian (#4741): an old machine the officers of about one police station in three put right again. It
/// stands beside the counter by day, walks the watch's round every night (where the place has one) and never fights. The keys the server sends and
/// the client draws by.
/// </summary>
public static class RepairedGuardian
{
    /// <summary>Its job on the server.</summary>
    public const string Job = "police_guardian";

    /// <summary>The look key: a white and navy robot with a chequered police band, a badge and blue lights
    /// (<c>RepairedGuardianLook</c>). An older client draws a plain white and navy robot.</summary>
    public const string Look = "police_guardian";

    /// <summary>The nameplate key.</summary>
    public const string NameKey = "npc.role.police_guardian";

    /// <summary>How many lines it has (<see cref="LineKey"/>).</summary>
    public const int Lines = 3;

    /// <summary>The turn of the line that speaks of the round at night.</summary>
    public const int RoundLine = 1;

    /// <summary>The colours of its body on the wire: a white chassis and suit, navy legs.</summary>
    public const uint Chassis = 0xE8EDF2;
    public const uint Legs = 0x24386B;

    /// <summary>The locale key of its <paramref name="turn"/>-th answer; the lines go round.</summary>
    public static string LineKey(int turn) => "npc.police_guardian.line." + ((turn % Lines) + 1).ToString(CultureInfo.InvariantCulture);
}
