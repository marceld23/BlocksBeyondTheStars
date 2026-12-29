// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Shared.Flight;

namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>
/// How a ship flies over a planet (#4794): easy, soft and safe. It goes where its nose points, stops and hovers when nobody
/// touches the controls, rises over mountains by itself (<see cref="AirAvoidance"/>) and cannot be crashed. Long frames are
/// flown in short pieces, so the path does not depend on the frame rate.
/// </summary>
public sealed class AtmosphereFlightModel
{
    // Speeds are blocks per second, times are seconds.

    /// <summary>The share of the top speed without boost.</summary>
    public const float CruiseShare = 0.65f;

    /// <summary>The speed backwards.</summary>
    public const float BackSpeed = 10f;

    /// <summary>The speed sideways as a share of the top speed …</summary>
    public const float StrafeShare = 0.3f;

    /// <summary>… and never more than this.</summary>
    public const float MaxStrafe = 15f;

    /// <summary>Rising and sinking with the keys.</summary>
    public const float RiseSpeed = 14f;

    /// <summary>From standing to top speed.</summary>
    public const float SpoolSeconds = 1.2f;

    /// <summary>From top speed to standing with the controls let go.</summary>
    public const float CoastSeconds = 1.6f;

    /// <summary>What <see cref="AirAvoidance.WishedClearance"/> grows by while the ground ahead is unknown.</summary>
    public const float UnknownClearance = 24f;

    /// <summary>No speed limit of a finished area goes below this.</summary>
    public const float SlowestLimit = 12f;

    /// <summary>The longest frame that is flown completely; what is longer is lost, not jumped.</summary>
    public const float LongestFrame = 0.25f;

    /// <summary>How far the pilot looks up (degrees; up is negative).</summary>
    public const float LookUp = -35f;

    /// <summary>How far the pilot looks down (degrees).</summary>
    public const float LookDown = 50f;

    private const float NoseUp = -20f;
    private const float NoseDown = 25f;
    private const float LevelDegrees = 3f;    // a view this level keeps the height
    private const float PitchFromSpeed = 5f;
    private const float PitchFollowRate = 4f;
    private const float Piece = 1f / 120f;
    private const float Slice = 0.05f;        // a long frame looks at the ground this often
    private const float CourseTurn = 0.9986f; // cosine of 3 degrees: a new course needs a new look at the ground
    private const float LiftGain = RiseSpeed / 0.4f;
    private const float Brake = 150f;
    private const float SinkFromAbove = 3f;
    private const float ToRad = MathF.PI / 180f;

    private readonly AirAvoidance _avoid = new AirAvoidance();
    private readonly float _shipSpeed;
    private readonly float _shipHandling;
    private float _x;
    private float _y;
    private float _z;
    private float _yaw;
    private float _viewPitch;
    private float _pitch;
    private float _bank;
    private float _ahead;     // speed along the nose, negative = backwards
    private float _right;     // speed to the right
    private float _climb;
    private float _brakeFrom; // the speed the ship had when it began to slow down, 0 = it does not
    private float _top;
    private AirInput _input;
    private AirGround _ground;
    private float _ceiling;
    private float _finishedRadius;
    private float _sinceLook = float.MaxValue;

    public AtmosphereFlightModel(AirFlightLimits limits, float shipSpeed, float shipHandling)
    {
        Limits = limits;
        _shipSpeed = Factor(shipSpeed);
        _shipHandling = Factor(shipHandling);
    }

    /// <summary>The heights and speeds of this machine; a changed graphics level may set new ones in the air.</summary>
    public AirFlightLimits Limits { get; set; }

    /// <summary>"Camera movement off": the ship does not lean into curves.</summary>
    public bool Calm { get; set; }

    public AirPose Pose => new AirPose(_x, _y, _z, _yaw, _pitch, _bank, Speed);

    /// <summary>Where the pilot looks up and down (degrees, positive = down). Setting it does not move the ship.</summary>
    public float ViewPitch
    {
        get => _viewPitch;
        set => _viewPitch = Math.Clamp(Number(value), LookUp, LookDown);
    }

    /// <summary>The speed over ground, in whatever direction.</summary>
    public float Speed => MathF.Sqrt(_ahead * _ahead + _right * _right);

    /// <summary>The ship stands in the air: slower than 1 and neither key for up nor down.</summary>
    public bool Hovering => Speed < 1f && _input.Rise == 0f;

    /// <summary>The height over the highest ground under the hull.</summary>
    public float HeightOverGround => _y - _ground.Here;

    /// <summary>The ship is as high as it can get; from here the way into orbit is open.</summary>
    public bool AtCeiling => HasCeiling && _y >= _ceiling - 2f;

    /// <summary>The speed the last step allowed.</summary>
    public float SpeedLimit { get; private set; }

    /// <summary>The ground the last step was held to.</summary>
    public AirGround Ground => _ground;

    /// <summary>Where the ship moves (length 1), or would move with the last input; the nose while it hovers.</summary>
    public (float X, float Z) Course => CourseFor(_yaw, _input);

    private bool HasCeiling => _ceiling > 0f && !float.IsInfinity(_ceiling);

    /// <summary>Puts the ship somewhere: the start of a flight, a correction, the end of a film. Speed goes along the nose, the
    /// view stays. The next step needs ground measured at the new place.</summary>
    public void Reset(in AirPose pose)
    {
        (_x, _y, _z) = (Number(pose.X), Number(pose.Y), Number(pose.Z));
        _yaw = WrapDegrees(Number(pose.Yaw));
        _pitch = Math.Clamp(Number(pose.Pitch), NoseUp, NoseDown);
        _bank = Math.Clamp(Number(pose.Bank), -FlightFeel.MaxBankDegrees, FlightFeel.MaxBankDegrees);
        _ahead = Math.Max(0f, Number(pose.Speed));
        (_right, _climb, _brakeFrom) = (0f, 0f, 0f);
        _input = default;
        _sinceLook = float.MaxValue;
        _avoid.Reset();
    }

    /// <summary>After <see cref="Reset"/>: the ship was rising already, and goes on from that speed (blocks per second, #4798).</summary>
    public void Rising(float speed) => _climb = Number(speed);

    /// <summary>Moves the ship by whole laps (<see cref="LapShift"/>); nothing else changes.</summary>
    public void ShiftBy(float dx, float dz)
    {
        _x += dx;
        _z += dz;
    }

    /// <summary>
    /// One frame, with the ground looked at whenever it is needed: every <paramref name="lookSeconds"/>, on a new course, and
    /// several times in a long frame. This is the form to fly with.
    /// </summary>
    /// <param name="input">What the pilot asks for.</param>
    /// <param name="heights">Measures the ground.</param>
    /// <param name="halfWidth">Half the width of the hull.</param>
    /// <param name="halfLength">Half its length.</param>
    /// <param name="ceiling">The world height no ship passes; 0 = none.</param>
    /// <param name="finishedRadius">How far around the ship the land is drawn completely.</param>
    /// <param name="dt">The time of the frame.</param>
    /// <param name="lookSeconds">The time between two looks at the ground on a straight course.</param>
    public AirPose Step(in AirInput input, FlightHeights heights, float halfWidth, float halfLength, float ceiling,
        float finishedRadius, float dt, float lookSeconds = FlightHeights.CallSeconds)
    {
        dt = Math.Clamp(Number(dt), 0f, LongestFrame);
        int slices = Math.Max(1, (int)MathF.Ceiling(dt / Slice - 0.001f));
        float part = 1f / slices;
        var piece = new AirInput(input.Throttle, input.Strafe, input.Rise, input.YawDelta * part, input.PitchDelta * part, input.Boost);
        for (int i = 0; i < slices; i++)
        {
            _sinceLook += dt * part;
            Look(piece, heights, halfWidth, halfLength, lookSeconds);
            Step(piece, _ground, ceiling, finishedRadius, dt * part);
        }

        return Pose;
    }

    /// <summary>One frame over ground that was measured already. The ship waits at the end of that ground, or where it leaves the
    /// measured course, until it gets new one.</summary>
    public AirPose Step(in AirInput input, in AirGround ground, float ceiling, float finishedRadius, float dt)
    {
        _input = Clean(input);
        _ground = ground;
        _ceiling = float.IsNaN(ceiling) ? 0f : ceiling;
        _finishedRadius = finishedRadius;
        var course = Course;
        _avoid.Take(ground, course.X, course.Z, Speed);
        dt = Math.Clamp(Number(dt), 0f, LongestFrame);
        if (dt <= 0f)
        {
            return Pose;
        }

        int pieces = Math.Max(1, (int)MathF.Ceiling(dt / Piece - 0.001f));
        float yawRate = _input.YawDelta * _shipHandling / dt;
        ViewPitch += _input.PitchDelta;
        for (int i = 0; i < pieces; i++)
        {
            Fly(dt / pieces, yawRate);
        }

        return Pose;
    }

    private void Look(in AirInput input, FlightHeights heights, float halfWidth, float halfLength, float lookSeconds)
    {
        var clean = Clean(input);
        float yaw = _yaw + clean.YawDelta * _shipHandling;
        var course = CourseFor(yaw, clean);
        var seen = _ground.Corridor;
        bool fresh = _sinceLook < lookSeconds && seen is { Measured: > 0 }
            && course.X * seen.CourseX + course.Z * seen.CourseZ >= CourseTurn;
        if (fresh)
        {
            return;
        }

        // A curve looks more often than a straight course, but asks no more than that in the same time.
        float elapsed = Math.Min(_sinceLook, 1f);
        int questions = Math.Max(6, (int)Math.Min(FlightHeights.MaxQuestions, FlightHeights.MaxQuestions * elapsed / FlightHeights.CallSeconds));
        _sinceLook = 0f;
        float enough = Math.Max(AirCorridor.Step, Speed * 1.2f);
        for (int i = 0; i < 8; i++)
        {
            _ground = heights.Sample(_x, _z, yaw, course.X, course.Z, Speed, halfWidth, halfLength, i == 0 ? elapsed : 0f, questions);
            if (heights.MeasuredReach >= enough)
            {
                return; // only the first look of a flight takes more than one
            }

            questions = FlightHeights.MaxQuestions;
        }
    }

    private void Fly(float h, float yawRate)
    {
        float middle = _yaw + yawRate * h * 0.5f;
        _yaw = WrapDegrees(_yaw + yawRate * h);
        _bank += ((Calm ? 0f : FlightFeel.BankTarget(yawRate)) - _bank) * FlightFeel.Follow(FlightFeel.BankFollowRate, h);
        float nose = Speed > PitchFromSpeed ? Math.Clamp(_viewPitch, NoseUp, NoseDown) : 0f;
        _pitch += (nose - _pitch) * FlightFeel.Follow(PitchFollowRate, h);

        var (ahead0, right0) = (_ahead, _right);
        ThrottleUp(h);
        HoldBack(h);
        Lift(h);

        float ahead = (ahead0 + _ahead) * 0.5f * h;
        float right = (right0 + _right) * 0.5f * h;
        float sin = MathF.Sin(middle * ToRad);
        float cos = MathF.Cos(middle * ToRad);
        float dx = ahead * sin + right * cos;
        float dz = ahead * cos - right * sin;
        _avoid.Move(ref dx, ref dz, _y);
        _x += dx;
        _z += dz;
    }

    private void ThrottleUp(float h)
    {
        _top = AtmosphereFlightRules.MaxSpeed(Limits, HeightOverGround, _shipSpeed) * (_input.Boost ? 1f : CruiseShare)
               * (_ground.Known ? 1f : 0.5f);
        if (_finishedRadius >= 0f)
        {
            _top = Math.Min(_top, Math.Max(SlowestLimit, _finishedRadius / 8f));
        }

        float ahead = _input.Throttle >= 0f ? _input.Throttle * _top : _input.Throttle * Math.Min(BackSpeed, _top);
        float right = _input.Strafe * Math.Min(MaxStrafe, _top * StrafeShare);
        bool braking = Math.Abs(ahead) < Math.Abs(_ahead) || ahead * _ahead < 0f;
        _brakeFrom = !braking ? 0f : _brakeFrom > 0f ? _brakeFrom : Math.Abs(_ahead);
        bool opposite = _input.Throttle * _ahead < 0f; // S while flying ahead brakes harder than letting go
        float rate = braking && !opposite ? Math.Max(_top, _brakeFrom) / CoastSeconds : Math.Max(_top, _brakeFrom) / SpoolSeconds;
        _ahead = Toward(_ahead, ahead, rate * h);
        _right = Toward(_right, right, Math.Max(MaxStrafe, Math.Abs(_right)) / 0.6f * h);
        SpeedLimit = _top;
    }

    // Slower in front of ground the ship is not high enough for.
    private void HoldBack(float h)
    {
        float limit = _avoid.SpeedLimit(_y, _climb);
        SpeedLimit = Math.Min(_top, limit);
        float speed = Speed;
        if (speed <= limit)
        {
            return;
        }

        float share = Math.Max(limit, speed - Brake * h) / speed;
        _ahead *= share;
        _right *= share;
    }

    private void Lift(float h)
    {
        float wish = _input.Rise * RiseSpeed;
        float slope = _pitch > LevelDegrees ? _pitch - LevelDegrees : _pitch < -LevelDegrees ? _pitch + LevelDegrees : 0f;
        wish -= MathF.Sin(slope * ToRad) * Math.Max(0f, _ahead);
        float over = HeightOverGround - Limits.CruiseTop;
        if (over > 0f && _input.Rise == 0f && slope == 0f)
        {
            wish = -Math.Min(SinkFromAbove, over * 0.5f);
        }

        if (HasCeiling)
        {
            float room = _ceiling - _y;
            wish = Math.Min(wish, room > 0f ? Math.Max(2f, room * 0.7f) : Math.Max(-10f, room * 0.5f));
        }

        float speed = Speed;
        float must = _avoid.Climb(_y, speed, AirAvoidance.WishedClearance, AirAvoidance.MaxClimb);
        if (!_ground.Known)
        {
            must = Math.Max(must, _avoid.Climb(_y, speed, AirAvoidance.WishedClearance + UnknownClearance, RiseSpeed));
        }

        float target = Math.Max(wish, must);
        float before = _climb;
        float gain = must >= wish || Math.Abs(_climb) > RiseSpeed ? AirAvoidance.ClimbGain : LiftGain;
        _climb = Toward(_climb, target, gain * h);
        Settle(_y + (before + _climb) * 0.5f * h, must);
    }

    private void Settle(float y, float must)
    {
        if (HasCeiling && must <= 0f && y > _ceiling && _y <= _ceiling)
        {
            y = _ceiling;
            _climb = Math.Min(_climb, 0f);
        }

        float floor = _avoid.Floor;
        if (y < floor)
        {
            // Ground that came up under the ship lifts it softly; it never lets it sink further.
            y = Math.Max(y, Math.Min(_y, floor));
            _climb = Math.Max(_climb, 0f);
        }

        _y = y;
    }

    private (float X, float Z) CourseFor(float yaw, in AirInput input)
    {
        // A little of what the pilot asks for: at the moment of a start or a turn-round the way that comes counts.
        float ahead = _ahead + input.Throttle * 2f;
        float right = _right + input.Strafe * 2f;
        float length = MathF.Sqrt(ahead * ahead + right * right);
        (ahead, right) = length < 0.5f ? (1f, 0f) : (ahead / length, right / length);
        float sin = MathF.Sin(yaw * ToRad);
        float cos = MathF.Cos(yaw * ToRad);
        return (ahead * sin + right * cos, ahead * cos - right * sin);
    }

    private static AirInput Clean(in AirInput i) => new AirInput(
        Math.Clamp(Number(i.Throttle), -1f, 1f), Math.Clamp(Number(i.Strafe), -1f, 1f), Math.Clamp(Number(i.Rise), -1f, 1f),
        Number(i.YawDelta), Number(i.PitchDelta), i.Boost);

    private static float Factor(float ship) => ship > 0f ? Math.Clamp(ship, 0.8f, 1.2f) : 1f;

    private static float Number(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;

    private static float Toward(float from, float to, float step)
        => Math.Abs(to - from) <= step ? to : from + (to > from ? step : -step);

    private static float WrapDegrees(float degrees)
    {
        degrees %= 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }
}
