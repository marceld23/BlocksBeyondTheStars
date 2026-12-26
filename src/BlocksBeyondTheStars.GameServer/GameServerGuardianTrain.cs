// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the Guardian train (#4506/#4507): the host of <see cref="GuardianTrainSystem"/>, the hooks
/// the rail code calls (each a one-liner there) and the test seams. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IGuardianTrainHost
{
    /// <summary>The active world's guards aboard and the train's parts (the attack, beam and broadcast hooks).</summary>
    private List<CombatEntity> GuardianTrainHere => _guardianTrainSystem.Here;

    private void TickGuardianTrains(double dt) => _guardianTrainSystem.Tick(dt);

    /// <summary>Whether a train is the Guardian train (its first wagon is the head).</summary>
    private static bool IsGuardianTrain(ServerTrain t) => t.Wagons.Count > 0 && GuardianTrainRules.IsHead(t.Wagons[0]);

    /// <summary>The wagon item at <paramref name="index"/>, null outside the train.</summary>
    private static string? WagonItemOf(ServerTrain t, int index) => index >= 0 && index < t.Wagons.Count ? t.Wagons[index] : null;

    private string[] GuardianTrainChasersOf(ServerTrain t) => IsGuardianTrain(t) ? _guardianTrainSystem.ChasersOf(t) : Array.Empty<string>();

    private bool GuardianTrainBoards(PlayerSession session, ServerTrain t, RailLine line, int wagon)
        => IsGuardianTrain(t) && wagon >= 0 && _guardianTrainSystem.TryBoard(session, t, line);

    private void OnGuardianTrainTurned(ServerTrain t, RailLine line, float span)
    {
        if (IsGuardianTrain(t) && !line.Closed)
        {
            _guardianTrainSystem.OnTurned(t, span);
        }
    }

    /// <summary>A chaser's report (#4507): their point in the head's frame, clamped into the chase box — they never "walk
    /// out" of the train. False for every other rider.</summary>
    private bool GuardianTrainChaseMove(PlayerSession session, ServerTrain t, RailLine line, RailRider rider, Vector3f local)
    {
        var p = session.State;
        if (!IsGuardianTrain(t) || !_guardianTrainSystem.IsChaser(t, p.PlayerId))
        {
            return false;
        }

        rider.Wagon = 0;
        rider.Local = GuardianTrainRules.ClampChase(local, TrainSpan(t));
        p.TrainLocalX = rider.Local.X;
        p.TrainLocalY = rider.Local.Y;
        p.TrainLocalZ = rider.Local.Z;
        p.Position = RiderWorld(t, line, rider);
        return true;
    }

    /// <summary>The active world's Guardian line as the rail state knows it.</summary>
    private RailLine? GuardianRailLineHere()
    {
        var state = Intercity.Lines.FirstOrDefault(l => l.Plan.Guardian);
        if (state is null || state.Pylons.Count == 0)
        {
            return null;
        }

        var first = state.Pylons[0];
        return Rails.Lines.Values.FirstOrDefault(l => l.Pylons.Contains(first));
    }

    private string GuardianRailStyleOf(RailLine line)
        => ReferenceEquals(line, GuardianRailLineHere()) ? GuardianTrainRules.LineStyle : string.Empty;

    /// <summary>The Guardian train of a line: the head first, waiting at the line's first stop centred on it, facing the other
    /// station (it leaves head first).</summary>
    private ServerTrain NewGuardianTrain(RailLine line)
    {
        var train = new ServerTrain
        {
            Id = "train-" + _world.LocationId + "-" + Rails.NextTrainId++,
            OwnerId = RailRules.PublicOwnerId,
            LineId = line.Id,
            Speed = GuardianTrainRules.RunSpeed,
            Direction = 1,
            Facing = 1,
            Autopilot = true,
        };
        train.Wagons.AddRange(GuardianTrainRules.Wagons);
        float span = TrainSpan(train);
        float stopArc = line.Stops.Count > 0 ? line.Stops[0].Arc : RailRules.WagonLength;
        train.Arc = RailRules.ArcForMiddleAt(StopHaltArc(line, stopArc, span), train.Facing, span);
        ClampTrainArc(train, line);
        train.Halted = true;
        train.HaltUntil = 0; // it waits until its guards are beaten
        if (line.Stops.Count > 0)
        {
            train.HaltStop = line.Stops[0].Cell;
            train.LastStop = line.Stops[0].Cell;
        }

        return train;
    }

    // ---------------- IGuardianTrainHost ----------------

    bool IGuardianTrainHost.MachinesActive => PlanetEnemiesActive;

    IEnumerable<PlayerSession> IGuardianTrainHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    RailLine? IGuardianTrainHost.GuardianRailLine() => Rails.Loaded ? GuardianRailLineHere() : null;

    ServerTrain? IGuardianTrainHost.GuardianTrainOn(RailLine line)
        => Rails.Trains.FirstOrDefault(t => t.LineId == line.Id && IsGuardianTrain(t));

    ServerTrain IGuardianTrainHost.AddGuardianTrain(RailLine line)
    {
        var train = NewGuardianTrain(line);
        Rails.Trains.Add(train);
        return train;
    }

    void IGuardianTrainHost.RemoveTrain(ServerTrain train)
    {
        foreach (string id in train.Riders.Keys.ToList())
        {
            if (FindSessionByPlayerId(id) is { } s)
            {
                LeaveTrain(s, setDown: false);
                SendPlayerState(s);
            }
        }

        Rails.Trains.Remove(train);
        Rails.TrainsDirty = true;
    }

    void IGuardianTrainHost.DepartTrain(ServerTrain train) => DepartTrain(train);

    float IGuardianTrainHost.TrainSpan(ServerTrain train) => TrainSpan(train);

    Vector3f IGuardianTrainHost.WagonPoint(ServerTrain train, RailLine line, int wagon, Vector3f local)
        => RiderWorld(train, line, new RailRider { Wagon = wagon, Local = local });

    IReadOnlyList<(string Key, Vector3f At, bool Archive, Vector3f Station)> IGuardianTrainHost.GuardianStationPosts()
    {
        var posts = new List<(string, Vector3f, bool, Vector3f)>();
        int circ = _world.Circumference;
        foreach (var st in Intercity.Stations.Where(s => s.Guardian))
        {
            int i = 0;
            foreach (var m in st.Structure.Markers)
            {
                bool archive = m.Type == GuardianStationGenerator.ArchiveMarker;
                if (!archive && m.Type != GuardianStationGenerator.GuardMarker)
                {
                    continue;
                }

                var at = new Vector3f((float)WorldConstants.WrapX(st.Origin.X + m.LocalPos.X + 0.5, circ), st.Origin.Y + 1f,
                    st.Origin.Z + m.LocalPos.Z + 0.5f);
                posts.Add((st.Origin.X + "," + st.Origin.Z + "#" + i++, at, archive, st.Centre));
            }
        }

        return posts;
    }

    CombatEntity IGuardianTrainHost.NewGuardRobot(Vector3f at) => NewGuardianRobot(at);

    CombatEntity IGuardianTrainHost.NewArchiveGuard(Vector3f at)
        => NewEnemy(EnemyCatalog.ArchiveGuard, EnemyTiers.Normal, CombatEntityKind.AlienMonster, at);

    List<CombatEntity> IGuardianTrainHost.PlanetEnemies => _planetEnemies;

    float IGuardianTrainHost.EnemyReach(CombatEntity enemy) => EnemyDamageRange(enemy);

    void IGuardianTrainHost.HurtPlayer(PlayerSession session, CombatEntity from, float amount)
    {
        var p = session.State;
        if (HostilesIgnore(p) || session.Respawn.ChoicePending || p.Health <= 0f)
        {
            return;
        }

        DamagePlayer(p, amount * ModeDamageFactor(from), mitigated: true); // #4674: the guards and the roof cannons
        NoteCombat(session);
        NoteHitFrom(session, from, from.Position);
        MarkPlayerStateDirty(session);
        if (p.Health <= 0f)
        {
            RespawnPlayer(session, "@srv.death.creature");
        }
    }

    void IGuardianTrainHost.BroadcastPlanetEnemies() => BroadcastPlanetEnemies();

    void IGuardianTrainHost.BroadcastTrains()
    {
        Rails.TrainsDirty = true;
        BroadcastTrains(force: true);
    }

    private string GuardianTrainCooldownKey => _world.LocationId + "|guardian_train";

    bool IGuardianTrainHost.CooldownActive()
        => _meta.GiantBackAt.TryGetValue(GuardianTrainCooldownKey, out long back) && NowUnixSeconds < back;

    void IGuardianTrainHost.StartCooldown()
    {
        _meta.GiantBackAt[GuardianTrainCooldownKey] = NowUnixSeconds + GuardianTrainRules.CooldownSeconds;
        _repo.SaveMetadata(_meta);
    }

    bool IGuardianTrainHost.WearsJetpack(PlayerSession session) => EquipmentSystem.Wears(session.State, "jetpack");

    void IGuardianTrainHost.RefillSuit(PlayerSession session)
    {
        float max = _equipmentSystem.MaxSuitEnergy(session.State);
        if (session.State.SuitEnergy < max)
        {
            session.State.SuitEnergy = max;
            MarkPlayerStateDirty(session);
        }
    }

    void IGuardianTrainHost.BoardAsChaser(PlayerSession session, ServerTrain train, RailLine line, Vector3f local)
    {
        var p = session.State;
        if (!string.IsNullOrEmpty(p.InSpeeder))
        {
            HandleExitSpeeder(session);
        }

        var rider = new RailRider { Wagon = 0, Seat = -1, Local = local };
        train.Riders[p.PlayerId] = rider;
        SetRiderFrame(p, train, 0, -1, local);
        p.Position = RiderWorld(train, line, rider);
        session.AwaitingSpawnAdopt = false;
        SendPlayerState(session);
    }

    void IGuardianTrainHost.SetDownChaser(PlayerSession session)
    {
        LeaveTrain(session, setDown: false);
        SendPlayerState(session);
    }

    void IGuardianTrainHost.GiveTrainLoot(PlayerSession session, Vector3f near)
    {
        var items = new List<ItemStack>();
        foreach (var (item, count) in new[] { ("guardian_plate", 4), ("data_fragment", 3), ("crystal", 8), ("carbon", 10) })
        {
            if (_content.GetItem(item) is not null)
            {
                items.Add(new ItemStack(item, count));
            }
        }

        if (items.Count == 0)
        {
            return;
        }

        if (TryFindGuardianTrainCrateSpot(near, session.State.PlayerId, out var cell) && PlaceOwnerCrate(session, cell, items, () => { }))
        {
            return;
        }

        if (!GiveOwnerCrateIntoBackpack(session, items, () => { }))
        {
            SpillToGround(session.State.Position.ToBlock(), items.Select(i => new ItemAmount(i.Item, i.Count)));
        }
    }

    /// <summary>A free crate spot on the ground on rings below and around the broken head.</summary>
    private bool TryFindGuardianTrainCrateSpot(Vector3f centre, string ownerId, out Vector3i cell)
    {
        cell = default;
        int refY = (int)Math.Floor(centre.Y) + 2;
        int circ = _world.Circumference;
        foreach (int ring in new[] { 3, 5, 8 })
        {
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 8.0;
                int cx = (int)Math.Floor(WorldConstants.WrapX(centre.X + (Math.Sin(a) * ring), circ));
                int cz = (int)Math.Floor(WorldConstants.WrapZ(centre.Z + (Math.Cos(a) * ring), circ));
                _world.GetBlock(new Vector3i(cx, refY, cz));
                if (TryGroundFeetYAt(cx, cz, refY, 1, 48, out int y, canopyCarries: false) && OwnerCrateSpotFree(new Vector3i(cx, y, cz), ownerId))
                {
                    cell = new Vector3i(cx, y, cz);
                    return true;
                }
            }
        }

        return false;
    }

    void IGuardianTrainHost.AdvanceAchievement(PlayerSession session, string counter) => Advance(session, counter);

    void IGuardianTrainHost.SendVega(PlayerSession session, string lineKey) => SendVegaLine(session, lineKey, 3);

    // ---------------- Test seams ----------------

    /// <summary>Test seam: the active world's Guardian train, null when there is none.</summary>
    internal ServerTrain? GuardianTrainForTest => GuardianRailLineHere() is { } line ? Rails.Trains.FirstOrDefault(t => t.LineId == line.Id && IsGuardianTrain(t)) : null;

    /// <summary>Test seam: the Guardian train's phase.</summary>
    internal byte GuardianTrainPhaseForTest => GuardianTrainForTest is { } t ? _guardianTrainSystem.PhaseOf(t) : (byte)255;

    /// <summary>Test seam: the guards aboard and the parts.</summary>
    internal IReadOnlyList<CombatEntity> GuardianTrainHereForTest => GuardianTrainHere;

    /// <summary>Test seam: one tick of the Guardian train system on the active world.</summary>
    internal void TickGuardianTrainsForTest(double dt)
    {
        _uptime += dt;
        TickGuardianTrains(dt);
    }

    /// <summary>Test seam: the last Guardian train status told (the blackout of a turn rides it).</summary>
    internal Networking.Messages.GuardianTrainStatus? GuardianTrainStatusForTest => _guardianTrainSystem.LastStatus;

    /// <summary>Test seam: a blow of <paramref name="damage"/> on a guard aboard or a part, as a landed hit books it.</summary>
    internal void HitGuardianTrainPartForTest(PlayerSession session, CombatEntity target, float damage)
        => LandHit(session, target, GuardianTrainHere, isCreature: false, damage, knockback: null, new Vector3f(0f, 0f, 1f));
}
