// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>The four ways between space, air and ground that play without a loading screen (#4793).</summary>
public enum AirRoute : byte
{
    None,

    /// <summary>The dive: out of the space scene into the air over a planet.</summary>
    SpaceToAir,

    /// <summary>The climb: out of the air into orbit.</summary>
    AirToSpace,

    /// <summary>The pilot's own lift-off.</summary>
    PadToAir,

    /// <summary>The landing: the flight hands over to the landing film.</summary>
    AirToGround,
}

/// <summary>Where a way between space, air and ground stands.</summary>
public enum AirStage : byte
{
    None,

    /// <summary>The hull glows; the ship still flies in the space scene.</summary>
    Glow,

    /// <summary>The clouds close.</summary>
    Closing,

    /// <summary>Closed clouds, until the world on the other side is there.</summary>
    Waiting,

    /// <summary>The clouds open again.</summary>
    Thinning,

    /// <summary>The landing film takes the ship over.</summary>
    Handover,

    /// <summary>Broken off: the clouds open where the ship came from.</summary>
    Returning,
}

/// <summary>What a frame of a way depends on.</summary>
public struct AirRouteInput
{
    /// <summary>The server says that the player flies over a planet.</summary>
    public bool Airborne;

    /// <summary>The flight view of space is open.</summary>
    public bool InSpaceView;

    /// <summary>The player is on his way into the world: the space view closes for the dive.</summary>
    public bool WorldChanges;

    /// <summary>How closed the clouds of a dive have to stay over the world (<see cref="EntryReadiness.Density"/>).</summary>
    public float BankDensity;

    /// <summary>The server said no to a climb or a lift-off.</summary>
    public bool Refused;

    /// <summary>Since the way began the server has set the player down somewhere, and the body stands there.</summary>
    public bool SetDown;

    /// <summary>The landing film runs.</summary>
    public bool FilmRuns;
}

/// <summary>
/// One way at a time between space, air and ground (#4793): its stages, how closed the clouds are, and when the server is asked.
/// The server's word wins in every stage. Every way ends by itself: nothing here waits for an answer without a limit but the dive,
/// and that limit is <see cref="EntryReadiness"/>'s.
/// </summary>
public sealed class AirRouteRun
{
    /// <summary>The glow of a dive into ordinary air.</summary>
    public const float UsualGlowSeconds = 4f;

    public const float DiveCloseSeconds = 1.2f, ClimbCloseSeconds = 0.6f, ThinSeconds = 1f;

    /// <summary>A climb or a lift-off without an answer.</summary>
    public const float AnswerSeconds = 8f;

    /// <summary>The landing film waits this long for the parked ship.</summary>
    public const float FilmWaitSeconds = 3f;

    private const float Clear = 0.01f;

    private bool _ask;
    private bool _landed;
    private bool _filmed;

    public AirRoute Route { get; private set; }

    public AirStage Stage { get; private set; }

    /// <summary>Seconds in this stage.</summary>
    public float StageTime { get; private set; }

    /// <summary>How long the last dive that began glows before its clouds close.</summary>
    public float GlowSeconds { get; private set; } = UsualGlowSeconds;

    /// <summary>1 = closed clouds, 0 = none. It outlives a way that ended early, so the clouds never vanish at once.</summary>
    public float Density { get; private set; }

    /// <summary>The ship obeys the pilot. Only a climb flies by itself, until its clouds open again.</summary>
    public bool PilotSteers => Route != AirRoute.AirToSpace || Stage is AirStage.Thinning or AirStage.Returning;

    /// <summary>A dive on the space side, which can still be broken off.</summary>
    public bool Diving => Route == AirRoute.SpaceToAir && Stage is AirStage.Glow or AirStage.Closing or AirStage.Waiting;

    /// <summary>The landing film should begin now.</summary>
    public bool WantsFilm { get; private set; }

    /// <summary>True for one tick: the answer never came.</summary>
    public bool NoAnswer { get; private set; }

    /// <summary>Starts a way. False while another one runs; its tail — clouds that open, a landing the server has not granted — does
    /// not stand in the way of a new one.</summary>
    /// <param name="glowSeconds">Of a dive: how long it glows before the clouds close.</param>
    public bool Begin(AirRoute route, float glowSeconds = UsualGlowSeconds)
    {
        bool tail = Stage is AirStage.None or AirStage.Returning or AirStage.Thinning || (Stage == AirStage.Handover && !_landed);
        if (route == AirRoute.None || !tail)
        {
            return false;
        }

        Route = route;
        GlowSeconds = route == AirRoute.SpaceToAir ? glowSeconds : GlowSeconds;
        Enter(route switch
        {
            AirRoute.SpaceToAir => AirStage.Glow,
            AirRoute.AirToSpace => AirStage.Closing,
            AirRoute.PadToAir => AirStage.Waiting,
            _ => AirStage.Handover,
        });
        _ask = _landed = _filmed = WantsFilm = false;
        return true;
    }

    /// <summary>The server moves the player into the world of a dive, wherever the clouds stand: they are closed from now on until
    /// he has arrived. Also after a dive that was called off too late.</summary>
    public void WorldChanges()
    {
        if (Route == AirRoute.SpaceToAir && Stage is AirStage.Waiting or AirStage.Thinning)
        {
            return;
        }

        _ask = false;
        Route = AirRoute.SpaceToAir;
        Density = 1f;
        Enter(AirStage.Waiting);
    }

    /// <summary>The player flies over the planet he dived into: the clouds open as its land grows.</summary>
    public void Arrive()
    {
        WorldChanges();
        _ask = false;
        Density = 1f;
        Enter(AirStage.Thinning);
    }

    public void Tick(float dt, in AirRouteInput i)
    {
        NoAnswer = false;
        StageTime += dt;
        switch (Route)
        {
            case AirRoute.SpaceToAir: Dive(i); break;
            case AirRoute.AirToSpace: Climb(i); break;
            case AirRoute.PadToAir: LiftOff(i); break;
            case AirRoute.AirToGround: Land(i); break;
        }

        MoveClouds(dt, i.BankDensity);
        if (Stage is AirStage.Thinning or AirStage.Returning && Density <= Clear)
        {
            End();
        }
    }

    /// <summary>True once: the message of this way goes out now.</summary>
    public bool TakeAsk()
    {
        bool ask = _ask;
        _ask = false;
        return ask;
    }

    /// <summary>Called off, refused, or the flight is over: clouds that stand open where the player is; the rest just ends.</summary>
    public void Abort()
    {
        _ask = false;
        if (Route is AirRoute.PadToAir or AirRoute.AirToGround)
        {
            End();
        }
        else if (Route != AirRoute.None && Stage != AirStage.Returning)
        {
            Enter(AirStage.Returning);
        }
    }

    /// <summary>The landing film has taken the ship over.</summary>
    public void FilmBegan()
    {
        _filmed = true;
        WantsFilm = false;
    }

    private void Dive(in AirRouteInput i)
    {
        if (Diving && !i.InSpaceView && !i.WorldChanges)
        {
            Abort(); // the flight in space ended for another reason
        }
        else if (Stage == AirStage.Glow && StageTime >= GlowSeconds)
        {
            Enter(AirStage.Closing);
        }
        else if (Stage == AirStage.Closing && Density >= 1f)
        {
            _ask = true;
            Enter(AirStage.Waiting);
        }
        else if (Stage == AirStage.Thinning && !i.Airborne)
        {
            Abort();
        }
    }

    private void Climb(in AirRouteInput i)
    {
        if (Stage is not (AirStage.Closing or AirStage.Waiting))
        {
            return;
        }

        if (i.Refused || (i.SetDown && !i.Airborne))
        {
            Abort();
        }
        else if (Stage == AirStage.Closing && Density >= 1f)
        {
            _ask = i.Airborne; // a journey may have taken him into space meanwhile
            Enter(AirStage.Waiting);
        }
        else if (Stage == AirStage.Waiting && i.InSpaceView)
        {
            Enter(AirStage.Thinning);
        }
        else if (Stage == AirStage.Waiting && StageTime >= AnswerSeconds)
        {
            NoAnswer = true;
            Abort();
        }
    }

    private void LiftOff(in AirRouteInput i)
    {
        NoAnswer = !i.Airborne && !i.Refused && StageTime >= AnswerSeconds;
        if (i.Airborne || i.Refused || NoAnswer)
        {
            End();
        }
    }

    private void Land(in AirRouteInput i)
    {
        if (!_landed)
        {
            if (i.Airborne)
            {
                return; // the server has not said yes yet
            }

            _landed = true;
            StageTime = 0f;
        }

        WantsFilm = !_filmed && i.SetDown;
        if (_filmed ? !i.FilmRuns : StageTime >= FilmWaitSeconds)
        {
            End();
        }
    }

    private void MoveClouds(float dt, float bank)
    {
        if (Stage == AirStage.Closing)
        {
            Density = Math.Min(1f, Density + (dt / (Route == AirRoute.SpaceToAir ? DiveCloseSeconds : ClimbCloseSeconds)));
        }
        else if (Stage == AirStage.Thinning && Route == AirRoute.SpaceToAir)
        {
            Density = Math.Min(Density, bank);
        }
        else if (Stage != AirStage.Waiting || Route == AirRoute.PadToAir)
        {
            Density = Math.Max(0f, Density - (dt / ThinSeconds));
        }
    }

    private void Enter(AirStage stage)
    {
        Stage = stage;
        StageTime = 0f;
    }

    private void End()
    {
        Route = AirRoute.None;
        WantsFilm = false;
        Enter(AirStage.None);
    }
}
