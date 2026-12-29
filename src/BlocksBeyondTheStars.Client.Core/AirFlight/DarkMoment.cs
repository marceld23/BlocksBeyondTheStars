// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The dark moment in which a camera changes its place (#4798): it closes when the change is on its way, stays dark until
/// the change has happened and opens again. With "fewer flashes" it is a slow fade instead of a blink.</summary>
public sealed class DarkMoment
{
    /// <summary>Closing and opening together.</summary>
    public const float UsualSeconds = 0.15f, CalmSeconds = 0.4f;

    /// <summary>It never stays dark longer than this, whatever does not happen.</summary>
    public const float LongestDark = 0.6f;

    private const float MaxStep = 0.05f; // the frame that builds the new picture is a long one

    private bool _closing;
    private float _half = UsualSeconds * 0.5f;
    private float _dark;

    /// <summary>0 = clear, 1 = dark.</summary>
    public float Alpha { get; private set; }

    public bool Shut => Alpha >= 1f;

    public void Close(bool calm)
    {
        _closing = true;
        _half = (calm ? CalmSeconds : UsualSeconds) * 0.5f;
        _dark = 0f;
    }

    /// <summary>The camera stands in its new place, or there is nothing to change.</summary>
    public void Open() => _closing = false;

    /// <summary>The camera has just changed its place, maybe later than the darkness lasted: dark in this very frame. A calm picture
    /// rather jumps than blinks.</summary>
    public void Cut(bool calm)
    {
        if (!calm)
        {
            Alpha = 1f;
        }

        Open();
    }

    public void Tick(float dt)
    {
        float step = Math.Min(dt, MaxStep);
        if (!_closing)
        {
            Alpha = Math.Max(0f, Alpha - (step / _half));
            return;
        }

        Alpha = Math.Min(1f, Alpha + (step / _half));
        _dark += Shut ? step : 0f;
        _closing = _dark < LongestDark;
    }
}
