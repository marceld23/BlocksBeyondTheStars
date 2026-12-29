// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The ring that fills while the pilot keeps pushing, for the dive and for the climb (#4797).</summary>
public sealed class PressRing
{
    public PressRing(float seconds = 2f)
    {
        Seconds = seconds;
    }

    /// <summary>How long a push takes to fill the ring.</summary>
    public float Seconds { get; }

    /// <summary>0 to 1.</summary>
    public float Fill => 0f;

    /// <summary>The push was let go once while the ring was offered, so the next push counts.</summary>
    public bool Armed => false;

    /// <summary>One frame; true once, when the ring is full.</summary>
    public bool Step(bool offered, bool pressing, float dt) => false;

    public void Reset()
    {
    }
}
