// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="GuardianTrainSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).
/// Implemented in <c>GameServerGuardianTrain.cs</c>.</summary>
internal interface IGuardianTrainHost : IServerHost
{
    /// <summary>Whether hostile machines are on here (peaceful worlds: the train shuttles without guards or a chase).</summary>
    bool MachinesActive { get; }

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    /// <summary>The active world's Guardian line, null when it has none (or it is not built).</summary>
    GameServer.RailLine? GuardianRailLine();

    /// <summary>The Guardian train on the line, null when there is none.</summary>
    GameServer.ServerTrain? GuardianTrainOn(GameServer.RailLine line);

    /// <summary>A new Guardian train, waiting at the line's first station.</summary>
    GameServer.ServerTrain AddGuardianTrain(GameServer.RailLine line);

    /// <summary>Takes a train off the world (its riders set down where they are).</summary>
    void RemoveTrain(GameServer.ServerTrain train);

    void DepartTrain(GameServer.ServerTrain train);

    float TrainSpan(GameServer.ServerTrain train);

    /// <summary>A wagon-local point in world space (wrapped).</summary>
    Vector3f WagonPoint(GameServer.ServerTrain train, GameServer.RailLine line, int wagon, Vector3f local);

    /// <summary>The posts of the Guardian stations' guards: a stable key, the feet point, whether it is the Archive
    /// Guardian's, and the station's centre.</summary>
    IReadOnlyList<(string Key, Vector3f At, bool Archive, Vector3f Station)> GuardianStationPosts();

    CombatEntity NewGuardRobot(Vector3f at);

    CombatEntity NewArchiveGuard(Vector3f at);

    List<CombatEntity> PlanetEnemies { get; }

    /// <summary>How far a machine's attack reaches.</summary>
    float EnemyReach(CombatEntity enemy);

    /// <summary>Hurts a player like a machine's blow (armour, the fight clock, the hit marker, a death respawns).</summary>
    void HurtPlayer(PlayerSession session, CombatEntity from, float amount);

    void BroadcastPlanetEnemies();

    /// <summary>Marks the trains changed and sends the list at once.</summary>
    void BroadcastTrains();

    /// <summary>Whether the beaten train of this world is still away.</summary>
    bool CooldownActive();

    /// <summary>Saves when the beaten train comes back.</summary>
    void StartCooldown();

    bool WearsJetpack(PlayerSession session);

    /// <summary>Fills the suit's energy (the jetpack's) to the top.</summary>
    void RefillSuit(PlayerSession session);

    /// <summary>Boards a player into wagon 0 as a chaser, at a point of the head's frame.</summary>
    void BoardAsChaser(PlayerSession session, GameServer.ServerTrain train, GameServer.RailLine line, Vector3f local);

    /// <summary>Takes a chaser off the train where they fly.</summary>
    void SetDownChaser(PlayerSession session);

    /// <summary>The owner-locked crate of the beaten head (near <paramref name="near"/>; the backpack, or the ground).</summary>
    void GiveTrainLoot(PlayerSession session, Vector3f near);

    void AdvanceAchievement(PlayerSession session, string counter);

    void SendVega(PlayerSession session, string lineKey);
}

/// <summary>
/// The Guardian train (#4506/#4507): the guards aboard while it waits at its station, the shuttle once they are beaten, the
/// chase (roof cannons, then the head), the turn at the line's end with a blackout, the station guards and the reset. All
/// state is runtime only — the train itself is never saved (it is made anew at its station), only the beaten train's
/// return time is (<see cref="IGuardianTrainHost.StartCooldown"/>). Built once in <c>GameServer.ConstructSystems</c>.
/// See docs/developer/GUARDIAN_TRAIN.md.
/// </summary>
internal sealed partial class GuardianTrainSystem
{
    private const double StationBeatSeconds = 1.0;
    private const double BroadcastSeconds = 0.2;
    private const double RefusalGapSeconds = 4.0;

    /// <summary>One world's share: everything aboard (the hook list), the train's fight, the station guards.</summary>
    private sealed class WorldFight
    {
        public readonly List<CombatEntity> Here = new();
        public TrainFight? Fight;
        public readonly Dictionary<string, CombatEntity> StationGuards = new(StringComparer.Ordinal);
        public readonly HashSet<string> StationBeaten = new(StringComparer.Ordinal);
        public double StationLastNear;
        public double StationBeat;
        public double SinceBroadcast;
    }

    /// <summary>One Guardian train's fight.</summary>
    private sealed class TrainFight
    {
        public TrainFight(GameServer.ServerTrain train) => Train = train;

        public readonly GameServer.ServerTrain Train;
        public byte Phase = GuardianTrainRules.PhaseWaiting;
        public bool GuardsSpawned;
        public bool PartsSpawned;
        public double LastNear;
        public readonly Dictionary<string, (int Wagon, Vector3f Local)> Spots = new(StringComparer.Ordinal);
        public readonly HashSet<string> Chasers = new(StringComparer.Ordinal);
        public readonly Dictionary<int, CombatEntity> Cannons = new();
        public CombatEntity? Head;
        public readonly Dictionary<string, double> NextShot = new(StringComparer.Ordinal);
        public readonly Dictionary<string, double> RefusedAt = new(StringComparer.Ordinal);
    }

    private static readonly string[] NoChasers = Array.Empty<string>();

    private readonly IGuardianTrainHost _host;
    private readonly IGameLogger _log;
    private readonly Dictionary<LoadedWorld, WorldFight> _worlds = new();

    internal GuardianTrainSystem(IGuardianTrainHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>The active world's guards aboard and the train's parts — the list the attack, beam and broadcast hooks read.</summary>
    internal List<CombatEntity> Here => WorldOf(_host.Worlds.Active).Here;

    private WorldFight WorldOf(LoadedWorld world)
    {
        if (!_worlds.TryGetValue(world, out var w))
        {
            w = new WorldFight();
            _worlds[world] = w;
        }

        return w;
    }

    /// <summary>The players chasing a train (empty for every other train).</summary>
    internal string[] ChasersOf(GameServer.ServerTrain train)
        => WorldOf(_host.Worlds.Active).Fight is { } f && ReferenceEquals(f.Train, train) && f.Chasers.Count > 0
            ? f.Chasers.ToArray()
            : NoChasers;

    /// <summary>Whether <paramref name="playerId"/> chases <paramref name="train"/>.</summary>
    internal bool IsChaser(GameServer.ServerTrain train, string playerId)
        => WorldOf(_host.Worlds.Active).Fight is { } f && ReferenceEquals(f.Train, train) && f.Chasers.Contains(playerId);

    /// <summary>The train's phase (<see cref="GuardianTrainRules.PhaseWaiting"/> for a train without a fight yet).</summary>
    internal byte PhaseOf(GameServer.ServerTrain train)
        => WorldOf(_host.Worlds.Active).Fight is { } f && ReferenceEquals(f.Train, train) ? f.Phase : GuardianTrainRules.PhaseWaiting;

    /// <summary>The active world's tick (from the trains' tick): the train is made, fought, chased and reset; the stations'
    /// guards wake and come back.</summary>
    internal void Tick(double dt)
    {
        var world = _host.Worlds.Active;
        var w = WorldOf(world);
        var line = _host.GuardianRailLine();
        if (line is null)
        {
            Forget(w);
            return;
        }

        TickStations(w, dt);
        var train = _host.GuardianTrainOn(line);
        if (train is null)
        {
            Forget(w);
            if (_host.CooldownActive())
            {
                return; // the beaten train is still away
            }

            train = _host.AddGuardianTrain(line);
            w.Fight = new TrainFight(train) { LastNear = _host.Uptime };
            _host.BroadcastTrains();
        }

        if (w.Fight is null || !ReferenceEquals(w.Fight.Train, train))
        {
            Forget(w);
            w.Fight = new TrainFight(train) { LastNear = _host.Uptime, Phase = InitialPhase(train) };
        }

        TickFight(w, w.Fight, line, dt);
        if ((w.SinceBroadcast += dt) >= BroadcastSeconds && w.Here.Count > 0 && (w.Fight.Phase != GuardianTrainRules.PhaseWaiting))
        {
            w.SinceBroadcast = 0;
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>A train met without a fight (a world loaded with one already standing): broken stays broken, a halted one
    /// at its station waits, anything else runs.</summary>
    private static byte InitialPhase(GameServer.ServerTrain train)
        => GuardianTrainRules.IsBroken(train.Wagons[0]) ? GuardianTrainRules.PhaseBroken
            : train.Halted && train.HaltUntil <= 0 ? GuardianTrainRules.PhaseWaiting
            : GuardianTrainRules.PhaseRunning;

    private void TickFight(WorldFight w, TrainFight f, GameServer.RailLine line, double dt)
    {
        if (AnyoneNear(f, line))
        {
            f.LastNear = _host.Uptime;
        }
        else if (_host.Uptime - f.LastNear >= GuardianTrainRules.ResetSeconds)
        {
            Reset(w, f);
            return;
        }

        switch (f.Phase)
        {
            case GuardianTrainRules.PhaseWaiting:
                TickWaiting(w, f, line, dt);
                break;
            case GuardianTrainRules.PhaseChase:
                TickChase(f, line);
                break;
        }

        PlaceParts(f, line);
    }

    // ---------------- Waiting at the station: the guards aboard ----------------

    private void TickWaiting(WorldFight w, TrainFight f, GameServer.RailLine line, double dt)
    {
        if (!_host.MachinesActive)
        {
            ClearGuards(w, f);
            Depart(f);
            return;
        }

        if (!f.GuardsSpawned)
        {
            if (AnyoneWithin(_host.WagonPoint(f.Train, line, f.Train.Wagons.Count / 2, default), _host.TrainSpan(f.Train) * 0.5f + GuardianTrainRules.WakeRange))
            {
                SpawnGuards(w, f, line);
            }

            return;
        }

        if (!w.Here.Any(e => f.Spots.ContainsKey(e.Id)))
        {
            f.Spots.Clear();
            Depart(f);
            return;
        }

        MoveGuards(w, f, line, dt);
    }

    /// <summary>One guard per wagon after the head — sword or laser robots, two of them Archive Guardians.</summary>
    private void SpawnGuards(WorldFight w, TrainFight f, GameServer.RailLine line)
    {
        int wagons = f.Train.Wagons.Count;
        for (int i = 1; i < wagons; i++)
        {
            bool archive = i == wagons / 2 || i == wagons - 1;
            var local = new Vector3f(i % 2 == 0 ? 0.6f : -0.6f, 0f, i % 3 == 0 ? 1.2f : -1.2f);
            var at = _host.WagonPoint(f.Train, line, i, local);
            var guard = archive ? _host.NewArchiveGuard(at) : _host.NewGuardRobot(at);
            w.Here.Add(guard);
            f.Spots[guard.Id] = (i, local);
        }

        f.GuardsSpawned = true;
        _host.BroadcastPlanetEnemies();
        _log.Info($"Guardian train {f.Train.Id}: {wagons - 1} guards aboard.");
    }

    /// <summary>The guards walk their wagon toward the nearest rider in it and strike who is in reach.</summary>
    private void MoveGuards(WorldFight w, TrainFight f, GameServer.RailLine line, double dt)
    {
        bool moved = false;
        foreach (var guard in w.Here)
        {
            if (!f.Spots.TryGetValue(guard.Id, out var spot))
            {
                continue;
            }

            var target = NearestTarget(f, guard.Position, spot.Wagon, out var targetLocal);
            if (target is not null && Math.Abs(targetLocal.Z - spot.Local.Z) > 0.8f)
            {
                float step = (float)(GuardianTrainRules.GuardWalkSpeed * dt) * Math.Sign(targetLocal.Z - spot.Local.Z);
                float z = Math.Clamp(spot.Local.Z + step, -RailRules.RiderHalfLength, RailRules.RiderHalfLength);
                spot = (spot.Wagon, new Vector3f(spot.Local.X, 0f, z));
                f.Spots[guard.Id] = spot;
                moved = true;
            }

            guard.Position = _host.WagonPoint(f.Train, line, spot.Wagon, spot.Local);
            if (target is not null)
            {
                Strike(guard, target, dt);
            }
        }

        if (moved)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>The nearest player a guard may strike: a rider of its wagon, or anybody right beside it.</summary>
    private PlayerSession? NearestTarget(TrainFight f, Vector3f at, int wagon, out Vector3f local)
    {
        PlayerSession? best = null;
        double bestD = double.MaxValue;
        local = default;
        foreach (var s in _host.JoinedInActiveWorld())
        {
            var p = s.State;
            bool aboard = f.Train.Riders.TryGetValue(p.PlayerId, out var rider) && rider.Wagon == wagon;
            double d = _host.WrapDistSq(p.Position, at);
            if ((aboard || d <= 2.5 * 2.5) && d < bestD && p.Health > 0f && !_host.OffGround(p.PlayerId))
            {
                best = s;
                bestD = d;
                local = aboard ? rider!.Local : new Vector3f(0f, 0f, 0f);
            }
        }

        return best;
    }

    private void Strike(CombatEntity guard, PlayerSession target, double dt)
    {
        float reach = _host.EnemyReach(guard);
        if (_host.WrapDistSq(target.State.Position, guard.Position) <= reach * reach)
        {
            _host.HurtPlayer(target, guard, (float)(guard.DamagePerSecond * dt));
        }
    }

    private void Depart(TrainFight f)
    {
        f.Phase = GuardianTrainRules.PhaseRunning;
        f.Train.Autopilot = true;
        f.Train.Speed = GuardianTrainRules.RunSpeed;
        _host.DepartTrain(f.Train);
        BroadcastStatus(f, 0f);
        _host.BroadcastTrains();
        _log.Info($"Guardian train {f.Train.Id}: the guards are beaten — it departs.");
    }

    private void ClearGuards(WorldFight w, TrainFight f)
    {
        if (f.Spots.Count == 0)
        {
            return;
        }

        w.Here.RemoveAll(e => f.Spots.ContainsKey(e.Id));
        f.Spots.Clear();
        f.GuardsSpawned = false;
        _host.BroadcastPlanetEnemies();
    }

    // ---------------- Reset ----------------

    /// <summary>Nobody near for a while: a waiting train sends its guards home (they come back whole); any other train goes,
    /// and a fresh one waits at its station on the next tick (a beaten one after its cooldown).</summary>
    private void Reset(WorldFight w, TrainFight f)
    {
        if (f.Phase == GuardianTrainRules.PhaseWaiting)
        {
            ClearGuards(w, f);
            f.LastNear = _host.Uptime;
            return;
        }

        foreach (string id in f.Chasers.ToList())
        {
            if (_host.FindSessionByPlayerId(id) is { } s)
            {
                EndBoss(f, s, defeated: false);
            }
        }

        _host.RemoveTrain(f.Train);
        Forget(w);
        _host.BroadcastTrains();
    }

    /// <summary>Drops the world's train fight and everything aboard.</summary>
    private void Forget(WorldFight w)
    {
        if (w.Fight is null && w.Here.Count == 0)
        {
            return;
        }

        w.Fight = null;
        if (w.Here.Count > 0)
        {
            w.Here.Clear();
            _host.BroadcastPlanetEnemies();
        }
    }

    // ---------------- Helpers ----------------

    private bool AnyoneNear(TrainFight f, GameServer.RailLine line)
    {
        if (f.Chasers.Count > 0 || f.Train.Riders.Count > 0)
        {
            return true;
        }

        var middle = _host.WagonPoint(f.Train, line, f.Train.Wagons.Count / 2, default);
        return AnyoneWithin(middle, _host.TrainSpan(f.Train) * 0.5f + GuardianTrainRules.WakeRange * 2f);
    }

    private bool AnyoneWithin(Vector3f at, float range)
    {
        foreach (var s in _host.JoinedInActiveWorld())
        {
            var p = s.State;
            if (!s.Spectating && !p.AboardShip && !_host.OffGround(p.PlayerId) && _host.WrapDistSq(p.Position, at) <= range * range)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The last status told (tests read it).</summary>
    internal GuardianTrainStatus? LastStatus { get; private set; }

    /// <summary>Tells the world the train's phase (and, above 0, the blackout of a turn).</summary>
    private void BroadcastStatus(TrainFight f, float blackout)
    {
        LastStatus = new GuardianTrainStatus
        {
            TrainId = f.Train.Id,
            Phase = f.Phase,
            BlackoutSeconds = blackout,
            CannonsLeft = f.Cannons.Count,
        };
        _host.BroadcastToWorld(LastStatus);
    }
}
