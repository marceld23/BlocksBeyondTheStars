// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What the clouds of a dive wait for, as it stands this frame.</summary>
public struct EntryProgress
{
    /// <summary>The player is in the world he dives into, and sees it.</summary>
    public bool WorldOpen;

    /// <summary>The server's words about the dive so far (<see cref="AirborneClientState.EntryWords"/>).</summary>
    public int Words;

    /// <summary>How far the finished land reaches around the ship, and how far it is meant to (blocks; 0 = there is none to wait for).</summary>
    public float ReadyRadius;

    public float WantedRadius;
}

/// <summary>
/// How long the closed clouds of a dive stay (#4793). They open as soon as there is land to see, at the latest
/// <see cref="LatestOpenSeconds"/> after the world opened, and never close again. A server that has gone silent ends the wait
/// before that. Only the time given in counts, so a paused world waits with it.
/// </summary>
public sealed class EntryReadiness
{
    /// <summary>A bank shorter than this reads as a flash.</summary>
    public const float MinBankSeconds = 3f;

    public const float WaitLineSeconds = 20f;

    /// <summary>Without a word of the server. It gives up itself after 60 s, so this is only the net below that.</summary>
    public const float GiveUpSeconds = 65f;

    public const float LatestOpenSeconds = 12f;
    public const float ThinPerSecond = 0.6f;

    /// <summary>The ship never flies faster than it crosses the finished land in this time …</summary>
    public const float SecondsOfLand = 8f;

    /// <summary>… and never has to be slower than this.</summary>
    public const float LeastSpeed = 12f;

    private const float LandToOpen = 256f;
    private const float ShareToOpen = 0.35f;
    private const float ShareToClear = 0.8f;
    private const float FirstOpening = 0.95f;

    private float _bank;
    private float _waited;
    private float _silent;
    private float _open;
    private int _words;
    private bool _saidWait;

    /// <summary>1 = closed clouds, 0 = none; it never rises again once it fell.</summary>
    public float Density { get; private set; } = 1f;

    /// <summary>The clouds have opened far enough to call the world ready.</summary>
    public bool WorldReady => Density < FirstOpening;

    /// <summary>True for one tick: the wait has become long enough to say something about it.</summary>
    public bool SayWait { get; private set; }

    /// <summary>The server has been silent for too long, and the world never opened.</summary>
    public bool GiveUp { get; private set; }

    /// <summary>The fastest a ship may fly while the land around it is still being built.</summary>
    public static float SpeedCap(float readyRadius, float top)
        => Math.Min(top, Math.Max(LeastSpeed, readyRadius / SecondsOfLand));

    /// <summary>The clouds have just closed.</summary>
    public void Reset(int words)
    {
        Density = 1f;
        SayWait = GiveUp = _saidWait = false;
        _bank = _waited = _silent = _open = 0f;
        _words = words;
    }

    public void Tick(float dt, in EntryProgress p)
    {
        SayWait = false;
        if (!(dt > 0f))
        {
            return;
        }

        _bank += dt;
        if (!p.WorldOpen)
        {
            Wait(dt, p.Words);
            return;
        }

        GiveUp = false;
        _open += dt;
        if (_bank >= MinBankSeconds)
        {
            Density = Math.Max(Math.Min(Density, Target(p)), Density - (ThinPerSecond * dt));
        }
    }

    private void Wait(float dt, int words)
    {
        _waited += dt;
        _silent = words == _words ? _silent + dt : 0f;
        _words = words;
        GiveUp = _silent >= GiveUpSeconds;
        if (_waited >= WaitLineSeconds && !_saidWait)
        {
            _saidWait = SayWait = true;
        }
    }

    private float Target(in EntryProgress p)
    {
        if (_open >= LatestOpenSeconds || !(p.WantedRadius > 0f))
        {
            return 0f;
        }

        // A small body, or a short far view, may never have that much land.
        float enough = Math.Max(ShareToOpen * p.WantedRadius, Math.Min(LandToOpen, ShareToClear * p.WantedRadius));
        if (p.ReadyRadius < enough)
        {
            return 1f;
        }

        float t = Math.Clamp(((p.ReadyRadius / p.WantedRadius) - ShareToOpen) / (ShareToClear - ShareToOpen), 0f, 1f);
        return 1f - (t * t * (3f - (2f * t)));
    }
}
