// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The ring that fills while the pilot keeps pushing, for the dive and for the climb (#4793). The push that brought the
/// ship here does not count: it must be let go once while the ring is offered. Where the push means "go on" (#4798) it counts at
/// once, but fills the ring only one time.</summary>
public sealed class PressRing
{
    /// <summary>How long a full ring takes to run empty.</summary>
    public const float EmptySeconds = 1f;

    /// <summary>The longest step that counts, so that a hitch cannot fill the ring.</summary>
    private const float MaxStep = 0.25f;

    private readonly float _patience;
    private float _pushed; // how long the push that brought the ship here has gone on
    private bool _spent;   // this push has filled the ring already

    /// <param name="seconds">How long a push takes to fill the ring.</param>
    /// <param name="patience">How long the push that brought the ship here must go on before it counts as well.</param>
    public PressRing(float seconds = 2f, float patience = 1f)
    {
        Seconds = seconds;
        _patience = patience;
    }

    /// <summary>How long a push takes to fill the ring.</summary>
    public float Seconds { get; }

    /// <summary>0 to 1.</summary>
    public float Fill { get; private set; }

    /// <summary>The push counts: it is a new one, or the old one has gone on for long enough.</summary>
    public bool Armed { get; private set; }

    /// <summary>One frame; true once, when the ring is full. <paramref name="counts"/> false = the pilot pushes, but not the right
    /// way: the ring runs empty and the push stays good.</summary>
    public bool Step(bool offered, bool pressing, float dt, bool counts = true)
    {
        _spent &= pressing;
        if (!offered)
        {
            Reset();
            return false;
        }

        float step = System.Math.Min(dt, MaxStep);
        if (!(step > 0f))
        {
            return false; // a held clock neither fills nor empties
        }

        if (!Armed && pressing && counts && !_spent)
        {
            Armed = _pushed >= _patience;
            _pushed += step;
        }

        Armed |= !pressing;

        if (!pressing || !Armed || !counts)
        {
            Fill = System.Math.Max(0f, Fill - (step / EmptySeconds));
            return false;
        }

        Fill += step / System.Math.Max(0.01f, Seconds);
        if (Fill < 1f - 1e-4f)
        {
            return false;
        }

        Fill = 1f;
        Armed = false;
        _pushed = 0f;
        _spent = true;
        return true;
    }

    public void Reset()
    {
        Fill = 0f;
        _pushed = 0f;
        Armed = false;
    }
}
