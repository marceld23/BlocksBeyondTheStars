// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The boost over a planet (#4794): the keyboard holds it, a pad and a finger switch it on and off. It needs no charge
/// there, and it ends when the ship is no longer steered anywhere.</summary>
public sealed class BoostSwitch
{
    private bool _latched;

    /// <summary>What the last <see cref="Next"/> said.</summary>
    public bool On { get; private set; }

    /// <summary>One frame: <paramref name="held"/> = the key is down, <paramref name="pressed"/> = the button went down now,
    /// <paramref name="thrusting"/> = the pilot flies somewhere.</summary>
    public bool Next(bool held, bool pressed, bool thrusting)
    {
        _latched = thrusting && (pressed ? !_latched : _latched);
        return On = thrusting && (held || _latched);
    }
}
