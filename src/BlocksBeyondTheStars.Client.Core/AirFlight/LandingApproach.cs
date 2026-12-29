// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>Where a ship is on its own way to a landing place.</summary>
public enum ApproachStep : byte
{
    None,

    /// <summary>It flies there, over everything that stands in between.</summary>
    Travel,

    /// <summary>It is nearly there: it comes to a stand over the place, turns as it will park and sinks.</summary>
    Descend,

    /// <summary>It hangs still, exactly where the landing film begins.</summary>
    Hang,
}

/// <summary>
/// The ship lands by itself (#4795, #4797): from wherever it is to the first pose of the landing film. The long way is flown by
/// the flight model of the pilot's own ship, so nothing it keeps clear of can be hit here either. The last blocks are a calm glide
/// of its own, and there it only goes lower than what stands around the place once it is right above it.
/// </summary>
public sealed class LandingApproach
{
    /// <summary>The stick, pushed further than this …</summary>
    public const float SteerShare = 0.35f;

    /// <summary>… for this long, gives the ship back to the pilot.</summary>
    public const float SteerSeconds = 0.25f;

    /// <summary>On the way the ship stays this far above the ground ahead (blocks).</summary>
    public const float TravelOver = 20f;

    /// <summary>The film never begins higher than this above the place; the server would not put the ship down.</summary>
    public const float MostDrop = AtmosphereFlightRules.TouchdownHeight - 10f;

    private const float DescendFrom = 14f;    // blocks from the place
    private const float CalmSpeed = 12f;      // and not faster than this: before that the flight model brakes
    private const float FarAway = 250f;       // a way this long is worth the height for the fast speed
    private const float BoostFrom = 150f;
    private const float SlowDown = 0.55f;     // blocks per second for every block that is left
    private const float LeastSpeed = 3f;
    private const float TurnRate = 75f;       // degrees per second
    private const float TurnGain = 2.5f;
    private const float Softness = 2.5f;      // of the last glide: about three seconds from its beginning to its end
    private const float SinkSpeed = 14f;
    private const float Over = 1f;            // from this near on the ship is right above its place
    private const float Straight = 6f;        // and turned as it parks (degrees)
    private const float Piece = 1f / 60f;
    private const float ToDegrees = 180f / MathF.PI;

    private readonly AirAvoidance _avoid = new AirAvoidance();
    private readonly ShipFlightPose _last = TransitionFlightPath.Touchdown(0f, 1f);
    private AtmosphereFlightModel? _model;
    private float _restX;
    private float _restY;
    private float _restZ;
    private float _usualDrop;
    private int _circumference;
    private AirPose _pose;
    private float _vx;
    private float _vy;
    private float _vz;
    private float _vYaw;
    private float _floor;    // the lowest the ship may be now
    private float _sinceLook;
    private float _steered;
    private bool _throttleFree;
    private bool _strafeFree;
    private bool _riseFree;

    public ApproachStep Step { get; private set; }

    public AirPose Pose => _pose;

    /// <summary>The ground of the last step.</summary>
    public AirGround Ground { get; private set; }

    /// <summary>How high over its place the ship hangs in the end: as the landing film begins, or higher where something stands in
    /// that room.</summary>
    public float Drop { get; private set; }

    /// <summary>The blocks left on the map.</summary>
    public float Distance
    {
        get
        {
            var (dx, dz) = Way();
            return MathF.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <param name="from">Where the ship is, on any lap round the world.</param>
    /// <param name="rest">The place of the ship at rest, on the canonical map.</param>
    public void Begin(in AirPose from, (float X, float Y, float Z) rest, float hullHeight, int circumference)
    {
        (_restX, _restY, _restZ) = rest;
        _circumference = circumference;
        _usualDrop = Drop = TransitionFlightPath.TouchdownDrop(hullHeight);
        _pose = from;
        Ground = default;
        _model = null; // made with the first step: the ship may have changed
        Step = ApproachStep.Travel;
        _steered = 0f;
        _throttleFree = _strafeFree = _riseFree = false;
    }

    public void End() => Step = ApproachStep.None;

    /// <summary>The scene moved by whole laps.</summary>
    public void ShiftBy(float dx, float dz)
    {
        _pose = At(_pose.X + dx, _pose.Y, _pose.Z + dz, _pose.Yaw, _pose.Pitch, _pose.Bank, _pose.Speed);
        _model?.ShiftBy(dx, dz);
    }

    /// <summary>On a later lap round the world: the whole laps that bring the last blocks back to the canonical map, where the player
    /// will stand. The scene moves with them while the ship still flies, so nothing jumps when it is put down.</summary>
    public bool WantsHome(out float dx, out float dz)
    {
        dx = dz = 0f;
        if (Step is not (ApproachStep.Descend or ApproachStep.Hang) || _circumference <= 0)
        {
            return false;
        }

        var (wayX, wayZ) = Way();
        dx = WholeLaps(_restX - _pose.X - wayX, _circumference);
        dz = WholeLaps(_restZ - _pose.Z - wayZ, WorldConstants.LatitudePeriodFor(_circumference));
        return dx != 0f || dz != 0f;
    }

    /// <summary>The pilot takes the ship back. Keys that were held when the landing began count only once they were let go: who
    /// asks for a landing in full flight does not mean to break it off.</summary>
    public bool SteeredAway(in AirInput input, float dt)
    {
        bool steers = Pushed(input.Throttle, ref _throttleFree) | Pushed(input.Strafe, ref _strafeFree) | Pushed(input.Rise, ref _riseFree);
        _steered = steers ? _steered + dt : 0f;
        return _steered >= SteerSeconds;
    }

    /// <summary>One frame. In a pause (<paramref name="dt"/> = 0) the ship stands still.</summary>
    public void Advance(FlightHeights heights, in AirFlightLimits limits, float shipFactor, bool calm, float halfWidth, float halfLength,
        float ceiling, float finishedRadius, float dt, float lookSeconds)
    {
        dt = Math.Clamp(dt, 0f, AtmosphereFlightModel.LongestFrame);
        if (dt <= 0f || Step is ApproachStep.None or ApproachStep.Hang)
        {
            return;
        }

        if (Step == ApproachStep.Travel)
        {
            Travel(heights, limits, shipFactor, calm, halfWidth, halfLength, ceiling, finishedRadius, dt, lookSeconds);
            return;
        }

        _sinceLook += dt;
        if (_sinceLook >= lookSeconds)
        {
            Look(heights, halfWidth, halfLength, _sinceLook);
            _sinceLook = 0f;
        }

        int pieces = Math.Max(1, (int)MathF.Ceiling(dt / Piece - 0.001f));
        for (int i = 0; i < pieces; i++)
        {
            Glide(dt / pieces);
        }

        Arrive();
    }

    // ---------------------------------------------------------------- the long way

    private void Travel(FlightHeights heights, in AirFlightLimits limits, float shipFactor, bool calm, float halfWidth, float halfLength,
        float ceiling, float finishedRadius, float dt, float lookSeconds)
    {
        if (_model == null)
        {
            _model = new AtmosphereFlightModel(limits, shipFactor, 1f);
            _model.Reset(_pose);
        }

        _model.Limits = limits;
        _model.Calm = calm;
        float distance = Distance;
        var before = _pose;
        _pose = _model.Step(distance > DescendFrom ? Steer(distance, dt) : default, heights, halfWidth, halfLength, ceiling, finishedRadius, dt, lookSeconds);
        Ground = _model.Ground;
        if (distance > DescendFrom || _pose.Speed > CalmSpeed)
        {
            return; // who asks in fast flight has passed the place when the answer comes: the ship brakes, turns and comes back
        }

        var (wayX, wayZ) = (_pose.X - before.X, _pose.Z - before.Z);
        (_vx, _vy, _vz, _vYaw) = (wayX / dt, (_pose.Y - before.Y) / dt, wayZ / dt, 0f);
        Step = ApproachStep.Descend;
        _avoid.Reset();
        Look(heights, halfWidth, halfLength, 0f);
        _sinceLook = 0f;
    }

    /// <summary>What a calm pilot would do: turn there, fly, slow down in time, and be at the right height.</summary>
    private AirInput Steer(float distance, float dt)
    {
        var (dx, dz) = Way();
        float turn = TurnTo(_pose.Yaw, YawOf(dx, dz));
        float yaw = Math.Clamp(turn * TurnGain, -TurnRate, TurnRate) * dt;
        yaw = Math.Abs(yaw) > Math.Abs(turn) ? turn : yaw;

        // Only as fast as the nose points there, so the ship never circles round its place.
        float ahead = Math.Max(0f, MathF.Cos(turn / ToDegrees));
        float wanted = Math.Max(LeastSpeed, distance * SlowDown) * ahead * ahead;
        float throttle = Math.Clamp(wanted / Math.Max(AtmosphereFlightModel.SlowestLimit, _model!.SpeedLimit), 0f, 1f);

        float height = Math.Max(Math.Max(Ground.Here, Ground.Ahead) + TravelOver, _restY + _usualDrop);
        height = distance > FarAway ? Math.Max(height, Ground.Here + AtmosphereFlightRules.FastFrom + 2f) : height;
        float rise = Math.Clamp((height - _pose.Y) / 12f, -1f, 1f);
        return new AirInput(throttle, rise: Ground.Corridor == null ? 0f : rise, yawDelta: yaw, boost: distance > BoostFrom);
    }

    // ---------------------------------------------------------------- the last blocks

    /// <summary>What the ship may not be lower than: all that stands around while it still moves and turns, only what is right under it
    /// once it hangs over its place.</summary>
    private void Look(FlightHeights heights, float halfWidth, float halfLength, float elapsed)
    {
        var (dx, dz) = Way();
        float distance = MathF.Sqrt(dx * dx + dz * dz);
        (float courseX, float courseZ) = distance > 0.1f ? (dx / distance, dz / distance) : (0f, 1f);
        var ground = heights.Sample(_pose.X, _pose.Z, _pose.Yaw, courseX, courseZ, FlightHeights.SlowestLook, halfWidth, halfLength, elapsed);
        Ground = ground;
        _avoid.Take(ground, courseX, courseZ, FlightHeights.SlowestLook);
        float top = ground.Here;
        if (!RightAbove(distance))
        {
            var corridor = ground.Corridor;
            for (int k = 0; corridor != null && k <= (int)(distance / AirCorridor.Step) + 1 && k < corridor.Count; k++)
            {
                top = Math.Max(top, corridor.Top(k));
            }
        }

        _floor = top + AtmosphereFlightRules.MinOverGround + 0.5f;
        Drop = Math.Clamp(ground.Here + AtmosphereFlightRules.MinOverGround + 0.5f - _restY, _usualDrop, Math.Max(_usualDrop, MostDrop));
    }

    private bool RightAbove(float distance) => distance < Over && Math.Abs(TurnTo(_pose.Yaw, 0f)) < Straight;

    private void Glide(float h)
    {
        var (dx, dz) = Way();
        dz += _last.Z;
        dx += _last.X;
        float x = 0f, z = 0f, y = _pose.Y, yaw = _pose.Yaw;
        Spring(ref x, ref _vx, dx, float.MaxValue, h);
        Spring(ref z, ref _vz, dz, float.MaxValue, h);
        float goal = _restY + Drop;
        bool above = RightAbove(MathF.Sqrt(dx * dx + dz * dz));
        Spring(ref y, ref _vy, above ? goal : Math.Max(goal, _floor), SinkSpeed, h);
        Spring(ref yaw, ref _vYaw, yaw + TurnTo(yaw, 0f), TurnRate, h);
        if (!above)
        {
            var (freeX, freeZ) = (x, z);
            _avoid.Move(ref x, ref z, y);
            (_vx, _vz) = (freeX == x && freeZ == z) ? (_vx, _vz) : (0f, 0f); // it waits, rising, and goes on
        }

        float follow = 1f - MathF.Exp(-Softness * h);
        _pose = At(_pose.X + x, y, _pose.Z + z, yaw, _pose.Pitch + (_last.RotX - _pose.Pitch) * follow,
            _pose.Bank + (_last.RotZ - _pose.Bank) * follow, MathF.Sqrt(_vx * _vx + _vz * _vz));
    }

    /// <summary>The last hair's breadth: from here on the pose is the first one of the film, to the digit.</summary>
    private void Arrive()
    {
        var (dx, dz) = Way();
        bool there = Math.Abs(dx + _last.X) < 0.03f && Math.Abs(dz + _last.Z) < 0.03f && Math.Abs(_pose.Y - _restY - Drop) < 0.05f
            && Math.Abs(TurnTo(_pose.Yaw, 0f)) < 0.15f && Math.Abs(_pose.Pitch - _last.RotX) < 0.15f && Math.Abs(_pose.Bank - _last.RotZ) < 0.15f;
        if (there)
        {
            _pose = At(_pose.X + dx + _last.X, _restY + Drop, _pose.Z + dz + _last.Z, 0f, _last.RotX, _last.RotZ, 0f);
            Step = ApproachStep.Hang;
        }
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>The short way to the place of the ship at rest.</summary>
    private (float X, float Z) Way()
        => (PadSight.WayX(_restX - _pose.X, _circumference), PadSight.WayZ(_restZ - _pose.Z, _circumference));

    private static float WholeLaps(float way, int lap) => lap > 0 ? MathF.Round(way / lap) * lap : 0f;

    /// <summary>The heading (degrees, 0 = +Z) along a way on the map.</summary>
    internal static float YawOf(float dx, float dz) => MathF.Atan2(dx, dz) * ToDegrees;

    /// <summary>The short turn from one heading to another (degrees, -180 to 180).</summary>
    internal static float TurnTo(float from, float to)
    {
        float turn = (to - from) % 360f;
        return turn > 180f ? turn - 360f : turn < -180f ? turn + 360f : turn;
    }

    // Toward a goal as fast as goes without swinging over it.
    private static void Spring(ref float at, ref float speed, float goal, float fastest, float h)
    {
        speed += (Softness * Softness * (goal - at) - 2f * Softness * speed) * h;
        speed = Math.Clamp(speed, -fastest, fastest);
        at += speed * h;
    }

    private static bool Pushed(float axis, ref bool free)
    {
        bool pushed = Math.Abs(axis) > SteerShare;
        free |= !pushed;
        return pushed && free;
    }

    private static AirPose At(float x, float y, float z, float yaw, float pitch, float bank, float speed)
        => new AirPose(x, y, z, yaw, pitch, bank, speed);
}
