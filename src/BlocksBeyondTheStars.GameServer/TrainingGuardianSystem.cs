// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="TrainingGuardianSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerTrainingGuardians.cs</c>.</summary>
internal interface ITrainingGuardianHost : IServerHost
{
    /// <summary>The training posts of the inhabited station whose interior is the active world (the air cells of its
    /// <c>training</c> markers); null anywhere else.</summary>
    IReadOnlyList<Vector3i>? TrainingPostsHere();

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    CombatEntity NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at);

    bool StandableAt(int x, int y, int z);

    void BroadcastPlanetEnemies();
}

/// <summary>
/// The training robots (#4376, Justus' "Trainingswächter"): white-and-red Guardians with a target on their back that stand in
/// the training room of some inhabited stations. They belong to the station, not to the Guardian core, and are no enemies:
/// they leave everybody alone until someone hits one; then it and the robots beside it side-step and shoot back for a while —
/// without any damage. At zero a robot hangs its head, starts up again a few seconds later, as good as new, and trains on. No
/// loot, no story, no fight clock, in every game mode.
/// <para>They are deliberately NOT in the world's machine list: sentries, blast cubes, fire, the crystal net, a companion and
/// every other system that fights machines never sees them, so nothing but a player's own hit reaches one
/// (<see cref="OnHit"/>). The client gets them in the same list message.</para>
/// <para>Built once in <c>GameServer.ConstructSystems</c> (ADR 0019); runtime state only.</para>
/// </summary>
internal sealed class TrainingGuardianSystem
{
    /// <summary>The station marker a training robot stands on.</summary>
    internal const string Marker = "training";

    /// <summary>How long the robots keep shooting back after the last hit — and one that got up again after getting up.</summary>
    internal const double TrainingSeconds = 20.0;

    /// <summary>How long a beaten one stays down.</summary>
    internal const double DownSeconds = 8.0;

    /// <summary>A player this close meets it (the Codex) — about the size of its room.</summary>
    internal const float MeetRange = 9f;

    /// <summary>A hit rouses the robots this close to the one that was hit: the whole training room answers.</summary>
    internal const float RouseRange = 12f;

    /// <summary>How long a robot stands at each end of a side-step. Longer than a second: a shorter gap between two lists reads
    /// as one slow move on the client (<c>MotionInterpolator.LongGapSeconds</c>).</summary>
    internal const double StepPauseSeconds = 1.25;

    private const float StepSpeed = 1.6f;         // blocks per second of its side-steps
    private const double SyncSeconds = 0.125;     // moving robots go out at the machines' 7.5 Hz

    private static readonly (int Dx, int Dz)[] SideSteps = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    private static readonly List<CombatEntity> Nobody = new(0);

    private readonly ITrainingGuardianHost _host;
    private readonly Dictionary<string, Room> _rooms = new(System.StringComparer.Ordinal); // location id → its robots
    private readonly HashSet<string> _told = new(System.StringComparer.Ordinal);           // players who know that it gets up again

    internal TrainingGuardianSystem(ITrainingGuardianHost host) => _host = host;

    /// <summary>One station's training robots while its world is loaded.</summary>
    private sealed class Room
    {
        public required LoadedWorld World { get; init; }
        public List<CombatEntity> Robots { get; } = new();
        public List<Feet> Steps { get; } = new();
        public int Present { get; set; }
        public double SinceSync { get; set; }
    }

    /// <summary>A robot's side-steps: its post, where it heads, when it sets off again and which side is next.</summary>
    private sealed class Feet
    {
        public required Vector3f Post { get; init; }
        public Vector3f Goal { get; set; }
        public double SetOffAt { get; set; }
        public int Turn { get; set; }
    }

    /// <summary>The training robots of the active world (an empty list almost everywhere).</summary>
    internal List<CombatEntity> Here
        => _rooms.Count > 0 && _rooms.TryGetValue(_host.World.LocationId, out var room) && ReferenceEquals(room.World, _host.Worlds.Active)
            ? room.Robots
            : Nobody;

    /// <summary>The tick of a station's interior world.</summary>
    internal void Tick(double dt)
    {
        int present = 0;
        foreach (var _ in _host.JoinedInActiveWorld())
        {
            present++;
        }

        if (present == 0)
        {
            if (_rooms.TryGetValue(_host.World.LocationId, out var empty))
            {
                empty.Present = 0;
            }

            return;
        }

        if (RoomHere() is not { } room)
        {
            return;
        }

        bool changed = present > room.Present; // somebody new aboard gets the list
        room.Present = present;
        bool moved = false;
        for (int i = 0; i < room.Robots.Count; i++)
        {
            var robot = room.Robots[i];
            changed |= Recover(robot);
            moved |= robot.DownUntil <= 0 && SideStep(robot, room.Steps[i], dt);
        }

        room.SinceSync += dt;
        if (changed || (moved && room.SinceSync >= SyncSeconds))
        {
            room.SinceSync = 0;
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>A player's blow on a training robot: it counts, wakes the room's answer and — at zero — puts the robot down for a
    /// moment. False for every other target.</summary>
    internal bool OnHit(PlayerSession session, CombatEntity target, float damage)
    {
        if (target.EnemyKey != EnemyCatalog.TrainingGuardian)
        {
            return false;
        }

        if (target.DownUntil > 0)
        {
            return true; // it is down already
        }

        target.Hull = System.Math.Max(0f, target.Hull - damage);
        Rouse(target);
        if (target.Hull <= 0f)
        {
            target.TrainingUntil = 0;
            target.DownUntil = _host.Uptime + DownSeconds;
            if (_told.Add(session.State.PlayerId))
            {
                _host.Send(session, new ServerMessage { Text = "@srv.training.beaten" });
            }
        }

        _host.BroadcastPlanetEnemies();
        return true;
    }

    /// <summary>The robot that was hit and every standing one near it answer from now on.</summary>
    private void Rouse(CombatEntity hit)
    {
        foreach (var robot in Here)
        {
            float dx = robot.Position.X - hit.Position.X, dy = robot.Position.Y - hit.Position.Y, dz = robot.Position.Z - hit.Position.Z;
            if (robot.DownUntil <= 0 && (dx * dx) + (dy * dy) + (dz * dz) <= RouseRange * RouseRange)
            {
                robot.TrainingUntil = _host.Uptime + TrainingSeconds;
            }
        }
    }

    /// <summary>The active station's room, built the first time its world is ticked; null where no robot trains.</summary>
    private Room? RoomHere()
    {
        string location = _host.World.LocationId;
        var world = _host.Worlds.Active;
        if (_rooms.TryGetValue(location, out var room) && ReferenceEquals(room.World, world))
        {
            return room.Robots.Count > 0 ? room : null;
        }

        if (_host.TrainingPostsHere() is not { } posts)
        {
            return null; // not an inhabited station, or its interior is not stamped yet
        }

        ForgetUnloadedRooms();
        room = new Room { World = world };
        foreach (var cell in posts)
        {
            var at = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);
            var robot = _host.NewEnemy(EnemyCatalog.TrainingGuardian, EnemyTiers.Normal, CombatEntityKind.Creature, at);
            robot.Hostile = false;
            room.Robots.Add(robot);
            room.Steps.Add(new Feet { Post = at, Goal = at, Turn = 2 * room.Steps.Count }); // two neighbours start to different sides
        }

        _rooms[location] = room;
        return room.Robots.Count > 0 ? room : null;
    }

    /// <summary>Drops the rooms whose station world is unloaded, so no room keeps a whole world in memory.</summary>
    private void ForgetUnloadedRooms()
    {
        var gone = new List<string>();
        foreach (var (location, room) in _rooms)
        {
            if (!ReferenceEquals(_host.Worlds.Find(location), room.World))
            {
                gone.Add(location);
            }
        }

        foreach (string location in gone)
        {
            _rooms.Remove(location);
        }
    }

    /// <summary>Starts a beaten robot up again — it trains on at once — and ends the shooting when nobody has hit it for a while.
    /// True when it changed.</summary>
    private bool Recover(CombatEntity robot)
    {
        bool up = robot.DownUntil > 0 && _host.Uptime >= robot.DownUntil;
        bool calm = robot.TrainingUntil > 0 && _host.Uptime >= robot.TrainingUntil;
        if (!up && !calm)
        {
            return false;
        }

        robot.DownUntil = 0;
        robot.TrainingUntil = up ? _host.Uptime + TrainingSeconds : 0;
        robot.Hull = robot.HullMax;
        return true;
    }

    /// <summary>One block to the side, a rest, back to its post, a rest — while it trains with somebody; straight back to the post
    /// otherwise. True when it moved.</summary>
    private bool SideStep(CombatEntity robot, Feet feet, double dt)
    {
        if (AtGoal(robot.Position, feet.Goal))
        {
            bool home = AtGoal(feet.Goal, feet.Post);
            bool trains = robot.TrainingUntil > 0;
            if (trains ? _host.Uptime < feet.SetOffAt : home)
            {
                return false;
            }

            feet.Goal = home ? NextSpot(feet) : feet.Post;
        }

        float dx = feet.Goal.X - robot.Position.X, dz = feet.Goal.Z - robot.Position.Z;
        float dist = (float)System.Math.Sqrt((dx * dx) + (dz * dz));
        if (dist < 1e-4f)
        {
            return false;
        }

        float step = System.Math.Min(dist, StepSpeed * (float)dt);
        robot.Position = new Vector3f(robot.Position.X + (dx / dist * step), robot.Position.Y, robot.Position.Z + (dz / dist * step));
        if (step >= dist)
        {
            feet.SetOffAt = _host.Uptime + StepPauseSeconds; // arrived
        }

        return true;
    }

    /// <summary>The next free cell beside the post, in turn — first only sides with another free cell behind them, so a robot does
    /// not walk up to a wall while it has a better way; the post itself when every side is taken.</summary>
    private Vector3f NextSpot(Feet feet)
    {
        for (int room = 2; room >= 1; room--)
        {
            for (int k = 0; k < SideSteps.Length; k++)
            {
                int side = (feet.Turn + k) % SideSteps.Length;
                var (dx, dz) = SideSteps[side];
                if (Free(feet.Post, dx, dz) && (room == 1 || Free(feet.Post, 2 * dx, 2 * dz)))
                {
                    feet.Turn = side + 1;
                    return new Vector3f(feet.Post.X + dx, feet.Post.Y, feet.Post.Z + dz);
                }
            }
        }

        return feet.Post;
    }

    private bool Free(Vector3f post, int dx, int dz)
        => _host.StandableAt((int)System.Math.Floor(post.X) + dx, (int)System.Math.Floor(post.Y), (int)System.Math.Floor(post.Z) + dz);

    private static bool AtGoal(Vector3f a, Vector3f b)
        => System.Math.Abs(a.X - b.X) < 0.02f && System.Math.Abs(a.Z - b.Z) < 0.02f;
}
