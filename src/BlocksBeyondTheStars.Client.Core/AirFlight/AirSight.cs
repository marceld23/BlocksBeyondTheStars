// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>How far a pilot over a planet sees (#4792): the least far view, and the haze that neither closes in on the ship nor
/// ends beyond the finished land.</summary>
public static class AirSight
{
    /// <summary>In the air the land reaches at least this far, whatever the setting (blocks).</summary>
    public const int LeastFarView = 512;

    /// <summary>The haze of a storm ends no nearer than this in the air.</summary>
    public const float MinSight = 128f;

    /// <summary>The finished land counts as at least this far.</summary>
    public const float LeastRange = 96f;

    private const float GrowPerSecond = 240f;
    private const float ShrinkPerSecond = 480f;

    /// <summary>The far view in effect: the setting, but at least <see cref="LeastFarView"/> while the land far away is asked for.</summary>
    public static int FarView(int setting, bool asked) => asked ? Math.Max(setting, LeastFarView) : setting;

    /// <summary>Where the haze ends: <paramref name="far"/> on foot; in the air at least <see cref="MinSight"/>, but never beyond
    /// the finished land (<paramref name="sight"/>).</summary>
    public static float HazeEnd(float far, float sight, bool airborne) => airborne ? Math.Min(Math.Max(far, MinSight), sight) : far;

    /// <summary>Lets the finished radius follow without a jump: out slowly, in twice as fast.</summary>
    public static float Follow(float now, float want, float dt)
        => want > now ? Math.Min(want, now + (GrowPerSecond * dt)) : Math.Max(want, now - (ShrinkPerSecond * dt));
}
