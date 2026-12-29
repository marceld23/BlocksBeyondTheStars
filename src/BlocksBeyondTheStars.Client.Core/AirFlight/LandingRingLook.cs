// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What the landing ring says. Each has a line and a sign of its own, so the colour never says it alone.</summary>
public enum LandingRingSign : byte
{
    /// <summary>The server has not judged the ground yet: thin dots.</summary>
    Wait,

    /// <summary>Level ground: a full line.</summary>
    Good,

    /// <summary>The legs level the ship out: a full line on four feet.</summary>
    Legs,

    /// <summary>No landing here: a broken line and a cross.</summary>
    No,
}

/// <summary>How the ring on the ground looks and what the line about landing says (#4795), from the server's word about the place.
/// </summary>
public readonly struct LandingRingLook
{
    private LandingRingLook(LandingRingSign sign, string textKey, string reasonKey)
    {
        Sign = sign;
        TextKey = textKey;
        ReasonKey = reasonKey;
    }

    public LandingRingSign Sign { get; }

    /// <summary>What E does here; empty while nothing is known.</summary>
    public string TextKey { get; }

    /// <summary>Why the ship cannot stand here, empty when it can.</summary>
    public string ReasonKey { get; }

    /// <summary>The colour of the line (0xRRGGBB).</summary>
    public int Rgb => RgbOf(Sign);

    public static LandingRingLook Of(LandingSpotState? spot) => spot?.Grade switch
    {
        LandingGrades.Good => new LandingRingLook(LandingRingSign.Good, "ui.air.land_here", string.Empty),
        LandingGrades.Legs => new LandingRingLook(LandingRingSign.Legs, "ui.air.land_legs", string.Empty),
        LandingGrades.No => new LandingRingLook(LandingRingSign.No, "ui.air.land_next", ReasonKeyOf(spot.Reason)),
        _ => new LandingRingLook(LandingRingSign.Wait, string.Empty, string.Empty),
    };

    public static int RgbOf(LandingRingSign sign) => sign switch
    {
        LandingRingSign.Good => 0x4CE07A,
        LandingRingSign.Legs => 0xFFD34D,
        LandingRingSign.No => 0xFF5A4C,
        _ => 0xB8C2CC,
    };

    /// <summary>The text of a <see cref="LandingRefusal"/>; empty for a number of a newer server.</summary>
    public static string ReasonKeyOf(byte reason)
    {
        var refusal = (LandingRefusal)reason;
        return refusal == LandingRefusal.None || !Enum.IsDefined(typeof(LandingRefusal), refusal)
            ? string.Empty
            : "srv.flight.reason." + refusal.ToString().ToLowerInvariant();
    }
}
