// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="PeacefulGuardianSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerPeacefulGuardians.cs</c>.</summary>
internal interface IPeacefulGuardianHost : IServerHost
{
    /// <summary>Whether this hostile may hunt and hit the pilot (false: it is peaceful toward them).</summary>
    bool MayHunt(string pilotId, CombatEntity hostile);

    /// <summary>The longest side of the pilot's ship as it flies here, 0 when it has no hull in the scene.</summary>
    float ShipLength(SpaceInstance instance, string pilotId);

    /// <summary>The longest side of the hull this machine flies, 0 when it flies none.</summary>
    float HullLength(SpaceInstance instance, CombatEntity machine);

    /// <summary>Adds the planets and moons of the flight scene, each as the shell no ship enters.</summary>
    void AddBodies(SpaceInstance instance, List<KeepAwaySolid> into);

    /// <summary>VEGA explains once per player why this machine does not attack.</summary>
    void ExplainPeace(string pilotId, CombatEntity machine);
}

/// <summary>
/// Guardian ships that do not attack a pilot keep their distance from that pilot (#4675). Two rules make them peaceful: the
/// pilot plays in Sandbox (#2712) or flies a Guardian ship (#4436). They used to fly on along their ring as if nobody was
/// there, so they stood in the way and flew through the player's ship.
/// <para>While a machine hunts nobody it flies its patrol through <see cref="KeepAwayCourse"/>: about three lengths of the
/// larger of the two ships stay free, it swings aside early and smoothly, goes on with its patrol afterwards, and never flies
/// into a planet, a moon or a station to get away. The distance has a ceiling below the reach of the starter laser, so a pilot
/// who wants the fight can still have it. Raiders, traders and the ships of other players are not touched by this.</para>
/// <para>Runtime state only, never persisted. Built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</para>
/// </summary>
internal sealed class PeacefulGuardianSystem
{
    /// <summary>The distance in lengths of the larger ship.</summary>
    internal const float Lengths = 3f;

    /// <summary>The least distance, for two very small ships.</summary>
    internal const float LeastDistance = 18f;

    /// <summary>The most, for very large ones: with the course's margin still inside the starter laser's 60.</summary>
    internal const float MostDistance = 54f;

    /// <summary>The ring round its post a hostile patrols on.</summary>
    private const float PatrolRadius = 18f;

    private const float StationClearance = 8f;
    private const double VelocitySmoothing = 0.25; // seconds
    private const float JumpSpeed = 200f;          // a pose that moves faster than this was set, not flown
    private const float TurnRate = 120f;           // degrees per second

    private readonly IPeacefulGuardianHost _host;
    private readonly ConditionalWeakTable<SpaceInstance, Scene> _scenes = new();
    private readonly List<KeepAwayPilot> _pilots = new(); // scratch, one machine at a time
    private readonly List<KeepAwaySolid> _solids = new(); // scratch, one machine at a time

    /// <summary>What is known about one flight scene.</summary>
    private sealed class Scene
    {
        public readonly Dictionary<string, Track> Tracks = new(StringComparer.Ordinal);
        public List<KeepAwaySolid>? Bodies;
    }

    /// <summary>One pilot's last two positions and smoothed velocity.</summary>
    private sealed class Track
    {
        public Vector3 From;
        public Vector3 To;
        public Vector3 Velocity;
    }

    internal PeacefulGuardianSystem(IPeacefulGuardianHost host) => _host = host;

    /// <summary>The distance a peaceful machine keeps, by the longest sides of the two ships.</summary>
    internal static float DistanceFor(float shipLength, float machineLength)
        => Math.Clamp(Math.Max(shipLength, machineLength) * Lengths, LeastDistance, MostDistance);

    /// <summary>Once per tick and flight scene, before its machines move: how the pilots move.</summary>
    internal void NotePilots(SpaceInstance instance, double dt)
    {
        var tracks = _scenes.GetOrCreateValue(instance).Tracks;
        if (tracks.Count > instance.PlayerPoses.Count)
        {
            tracks.Clear(); // somebody left; the others' velocities are back within a moment
        }

        foreach (var (pilotId, pose) in instance.PlayerPoses)
        {
            var at = V(pose.Pos);
            if (!tracks.TryGetValue(pilotId, out var track))
            {
                tracks[pilotId] = new Track { From = at, To = at };
                continue;
            }

            track.From = track.To;
            track.To = at;
            var flown = dt > 0.0 ? (track.To - track.From) / (float)dt : Vector3.Zero;
            if (flown.Length() > JumpSpeed)
            {
                track.From = at;
                track.Velocity = Vector3.Zero;
                continue;
            }

            track.Velocity += (flown - track.Velocity) * (float)(1.0 - Math.Exp(-dt / VelocitySmoothing));
        }
    }

    /// <summary>Moves a Guardian machine that hunts nobody. False when no pilot here has peace with it: then its ordinary
    /// patrol goes on (and nothing was moved).</summary>
    internal bool Patrols(SpaceInstance instance, CombatEntity machine, float speed, double dt)
    {
        if (!GuardianTruceSystem.IsGuardianKind(machine.Kind) || !GatherPilots(instance, machine))
        {
            machine.PeacefulVelocity = default;
            return false;
        }

        GatherSolids(instance);
        if (machine.OrbitSign == 0)
        {
            machine.OrbitSign = (WorldGenerator.StableHash(machine.Id) & 1) == 0 ? 1 : -1;
        }

        var position = V(machine.Position);
        var velocity = V(machine.PeacefulVelocity);
        var goal = PatrolPoint(machine, _host.Uptime);
        float share = Vector3.Distance(position, goal) > PatrolRadius * 2f ? 1f : 0.45f; // sent far from its post: it hurries home
        KeepAwayCourse.Step(ref position, ref velocity, goal, speed * share, machine.OrbitSign, _pilots, _solids, (float)dt);
        machine.Position = F(position);
        machine.PeacefulVelocity = F(velocity);
        Face(machine, velocity, (float)dt);
        return true;
    }

    /// <summary>The point of the patrol ring a machine makes for: a slow circle round its post with a light bob.</summary>
    internal static Vector3 PatrolPoint(CombatEntity e, double uptime)
    {
        double t = (uptime * 0.15) + e.PatrolPhase;
        return new Vector3(
            e.PatrolCenter.X + ((float)Math.Cos(t) * PatrolRadius),
            e.PatrolCenter.Y + ((float)Math.Sin(t * 2.0) * 4f),
            e.PatrolCenter.Z + ((float)Math.Sin(t) * PatrolRadius));
    }

    private bool GatherPilots(SpaceInstance instance, CombatEntity machine)
    {
        _pilots.Clear();
        var tracks = _scenes.GetOrCreateValue(instance).Tracks;
        float machineLength = -1f;
        foreach (var pilotId in instance.Players)
        {
            if (!instance.PlayerPoses.TryGetValue(pilotId, out var pose) || _host.MayHunt(pilotId, machine))
            {
                continue;
            }

            if (machineLength < 0f)
            {
                machineLength = LengthOf(instance, machine);
            }

            float ship = _host.ShipLength(instance, pilotId);
            float keep = DistanceFor(ship > 0f ? ship : 12f, machineLength);
            var at = V(pose.Pos);
            _pilots.Add(tracks.TryGetValue(pilotId, out var track)
                ? new KeepAwayPilot(track.From, track.To, track.Velocity, keep)
                : new KeepAwayPilot(at, at, Vector3.Zero, keep));
            float near = Math.Max(SpaceCombatRules.EngageRange, keep * 1.5f);
            if (pose.Pos.DistanceSquared(machine.Position) <= near * near)
            {
                _host.ExplainPeace(pilotId, machine);
            }
        }

        return _pilots.Count > 0;
    }

    /// <summary>The machine's length: its voxel hull's, or the size of the model the client draws for its kind.</summary>
    private float LengthOf(SpaceInstance instance, CombatEntity machine)
    {
        float hull = _host.HullLength(instance, machine);
        return hull > 0f ? hull : machine.Kind switch
        {
            CombatEntityKind.Drone => 5f,
            CombatEntityKind.Cruiser => 18f,
            _ => 7f,
        };
    }

    private void GatherSolids(SpaceInstance instance)
    {
        var scene = _scenes.GetOrCreateValue(instance);
        if (scene.Bodies is null)
        {
            _host.AddBodies(instance, scene.Bodies = new List<KeepAwaySolid>());
        }

        _solids.Clear();
        _solids.AddRange(scene.Bodies);
        foreach (var e in instance.Entities)
        {
            if (e.Kind == CombatEntityKind.SpaceStation && !instance.Structures.ContainsKey(e.Id))
            {
                _solids.Add(new KeepAwaySolid(V(e.Position), (10f * Math.Max(1f, e.Scale)) + StationClearance, Vector3.Zero));
            }
        }

        foreach (var s in instance.Structures.Values)
        {
            if (s.Kind == "station")
            {
                var half = new Vector3((s.Width * 0.5f) + StationClearance, (s.Height * 0.5f) + StationClearance, (s.Length * 0.5f) + StationClearance);
                _solids.Add(new KeepAwaySolid(V(s.Position), 0f, half));
            }
        }
    }

    /// <summary>The nose turns toward the course at an even rate — no snap when the ship swings aside.</summary>
    private static void Face(CombatEntity machine, Vector3 velocity, float dt)
    {
        if ((velocity.X * velocity.X) + (velocity.Z * velocity.Z) < 0.25f)
        {
            return;
        }

        float course = (float)(Math.Atan2(velocity.X, velocity.Z) * (180.0 / Math.PI));
        float turn = (float)Math.IEEERemainder(course - machine.Yaw, 360.0);
        float most = TurnRate * dt;
        machine.Yaw = (float)Math.IEEERemainder(machine.Yaw + Math.Clamp(turn, -most, most), 360.0);
    }

    private static Vector3 V(Vector3f v) => new(v.X, v.Y, v.Z);

    private static Vector3f F(Vector3 v) => new(v.X, v.Y, v.Z);
}
