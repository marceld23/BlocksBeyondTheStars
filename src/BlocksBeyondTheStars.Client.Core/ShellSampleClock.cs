// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// Which frames of the start screens count for the automatic graphics preset (#1423). The menu's backdrop is the yardstick: it runs
/// behind the studio logo, the title and the menu, and it is the same on every machine. The first-start film is not: its pictures cost
/// more or less than the backdrop, and which ones a machine draws depends on the preset. So while it runs the machine only warms up.
/// </summary>
public sealed class ShellSampleClock
{
    private readonly float _warmup, _sample;
    private float _elapsed;

    /// <param name="warmup">Seconds that are skipped: shaders warm up, the browser still loads.</param>
    /// <param name="sample">Seconds that are measured.</param>
    public ShellSampleClock(float warmup, float sample) => (_warmup, _sample) = (warmup, sample);

    /// <summary>Enough frames are in.</summary>
    public bool Full => _elapsed >= _warmup + _sample;

    /// <summary>One frame of a start screen went by. True when it counts as a measurement.</summary>
    public bool Take(float seconds, bool film)
    {
        if (Full)
        {
            return false;
        }

        if (film)
        {
            _elapsed = Math.Max(_elapsed, Math.Min(_elapsed + seconds, _warmup));
            return false;
        }

        _elapsed += seconds;
        return _elapsed >= _warmup;
    }
}
