// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The chase of the Guardian train (#4507): a player with a jetpack who boards the running train becomes a chaser — they
/// fly free in the head's frame while the train runs slower; the roof cannons fire red lasers at them; once every cannon is
/// down the head can be hit; at zero it breaks, the train halts and every chaser gets a crate and the achievement. At the
/// line's end a chased train turns with its head leading, behind a short blackout.
/// </summary>
internal sealed partial class GuardianTrainSystem
{
    /// <summary>A player boards a Guardian train (from <c>HandleEnterTrain</c>). True when handled here: a running train is
    /// chased (with a jetpack) or refused (VEGA asks for one); a waiting or a broken train is boarded the normal way.</summary>
    internal bool TryBoard(PlayerSession session, GameServer.ServerTrain train, GameServer.RailLine line)
    {
        var w = WorldOf(_host.Worlds.Active);
        if (w.Fight is not { } f || !ReferenceEquals(f.Train, train) || !_host.MachinesActive
            || f.Phase is GuardianTrainRules.PhaseWaiting or GuardianTrainRules.PhaseBroken)
        {
            return false;
        }

        if (!_host.WearsJetpack(session))
        {
            _host.Send(session, new ServerMessage { Text = "@srv.guardian_train.need_jetpack" });
            _host.SendVega(session, "vega.sys.guardian_train_jetpack");
            return true;
        }

        StartChase(w, f, session, line);
        return true;
    }

    private void StartChase(WorldFight w, TrainFight f, PlayerSession session, GameServer.RailLine line)
    {
        _host.BoardAsChaser(session, f.Train, line, GuardianTrainRules.ChaseStart);
        f.Chasers.Add(session.State.PlayerId);
        f.LastNear = _host.Uptime;
        f.Train.Autopilot = false; // the chaser rides wagon 0: the train runs on to the line's ends, it halts nowhere
        f.Train.Speed = GuardianTrainRules.ChaseSpeed;
        _host.DepartTrain(f.Train);
        f.Phase = GuardianTrainRules.PhaseChase;
        if (!f.PartsSpawned)
        {
            SpawnParts(w, f, line);
        }

        _host.RefillSuit(session);
        _host.Send(session, new ServerMessage { Text = "@srv.guardian_train.chase_start" });
        _host.SendVega(session, "vega.sys.guardian_train_chase");
        SendBoss(f, session);
        BroadcastStatus(f, 0f);
        _host.BroadcastTrains();
        _host.BroadcastPlanetEnemies();
        _log.Info($"Guardian train {f.Train.Id}: '{session.State.Name}' gives chase.");
    }

    /// <summary>The roof cannons of every cannon wagon that is not broken, and the head.</summary>
    private void SpawnParts(WorldFight w, TrainFight f, GameServer.RailLine line)
    {
        for (int i = 0; i < f.Train.Wagons.Count; i++)
        {
            string item = f.Train.Wagons[i];
            if (GuardianTrainRules.IsCannonWagon(item) && !GuardianTrainRules.IsBroken(item))
            {
                var cannon = NewPart(GuardianTrainRules.CannonId(f.Train.Id, i), GuardianTrainRules.CannonVariant,
                    GuardianTrainRules.CannonHealth, _host.WagonPoint(f.Train, line, i, GuardianTrainRules.CannonLocal));
                f.Cannons[i] = cannon;
                w.Here.Add(cannon);
            }
        }

        if (!GuardianTrainRules.IsBroken(f.Train.Wagons[0]))
        {
            f.Head = NewPart(GuardianTrainRules.HeadId(f.Train.Id), GuardianTrainRules.HeadVariant, GuardianTrainRules.HeadHealth,
                _host.WagonPoint(f.Train, line, 0, GuardianTrainRules.HeadLocal));
            w.Here.Add(f.Head);
        }

        f.PartsSpawned = true;
    }

    private static CombatEntity NewPart(string id, string variant, float hull, Vector3f at) => new()
    {
        Id = id,
        Kind = CombatEntityKind.AlienMonster,
        EnemyKey = variant,
        Name = "enemy." + variant + ".name",
        Hostile = true,
        Hull = hull,
        HullMax = hull,
        Position = at,
    };

    /// <summary>The parts ride their wagons: their world points from the wagons' poses, every tick.</summary>
    private void PlaceParts(TrainFight f, GameServer.RailLine line)
    {
        foreach (var (wagon, cannon) in f.Cannons)
        {
            cannon.Position = _host.WagonPoint(f.Train, line, wagon, GuardianTrainRules.CannonLocal);
        }

        if (f.Head is { } head)
        {
            head.Position = _host.WagonPoint(f.Train, line, 0, GuardianTrainRules.HeadLocal);
        }
    }

    private void TickChase(TrainFight f, GameServer.RailLine line)
    {
        foreach (string id in f.Chasers.ToList())
        {
            var s = _host.FindSessionByPlayerId(id);
            if (s is null || !f.Train.Riders.TryGetValue(id, out var rider) || rider.Wagon != 0)
            {
                f.Chasers.Remove(id);
                if (s is not null)
                {
                    EndBoss(f, s, defeated: false);
                }

                continue;
            }

            _host.RefillSuit(s); // the jetpack never runs dry in the chase
        }

        if (f.Chasers.Count == 0)
        {
            f.Phase = GuardianTrainRules.PhaseRunning; // the chase is off: the shuttle runs on, its cannons and head as they are
            f.Train.Autopilot = true;
            f.Train.Speed = GuardianTrainRules.RunSpeed;
            BroadcastStatus(f, 0f);
            _host.BroadcastTrains();
            return;
        }

        if (_host.MachinesActive) // #4668: switched to Sandbox in the middle of a chase, the cannons fall silent
        {
            FireCannons(f, line);
        }
    }

    /// <summary>Every standing cannon fires a red laser at the nearest chaser in its reach, every few seconds.</summary>
    private void FireCannons(TrainFight f, GameServer.RailLine line)
    {
        foreach (var (wagon, cannon) in f.Cannons)
        {
            if (f.NextShot.TryGetValue(cannon.Id, out double next) && _host.Uptime < next)
            {
                continue;
            }

            var muzzle = _host.WagonPoint(f.Train, line, wagon, GuardianTrainRules.CannonLocal);
            PlayerSession? target = null;
            double best = GuardianTrainRules.CannonRange * GuardianTrainRules.CannonRange;
            foreach (string id in f.Chasers)
            {
                if (_host.FindSessionByPlayerId(id) is { } s && !_host.OffGround(id) && _host.WrapDistSq(s.State.Position, muzzle) is var d && d <= best)
                {
                    best = d;
                    target = s;
                }
            }

            if (target is null)
            {
                continue;
            }

            // Staggered by wagon, so the four never fire in one volley.
            f.NextShot[cannon.Id] = _host.Uptime + GuardianTrainRules.CannonInterval + (wagon % 4) * 0.15;
            var to = target.State.Position;
            _host.BroadcastToWorld(new WorldFx
            {
                Kind = "guardian_cannon",
                X = muzzle.X,
                Y = muzzle.Y,
                Z = muzzle.Z,
                ToX = to.X,
                ToY = to.Y + 1f,
                ToZ = to.Z,
                Item = cannon.Id, // Item: the cannon (the client finds its turret)
            });
            _host.HurtPlayer(target, cannon, GuardianTrainRules.CannonDamage);
        }
    }

    // ---------------- Hits ----------------

    /// <summary>A blow on one of the train's parts (from <c>LandHit</c>): true when it was one — the head refuses every blow
    /// while a cannon stands; a cannon at zero is gone (its wagon burnt out), the head at zero breaks the train.</summary>
    internal bool OnHit(PlayerSession session, CombatEntity target, float damage)
    {
        if (!GuardianTrainRules.TryParsePart(target.Id, out _, out int wagon, out bool head)
            || WorldOf(_host.Worlds.Active) is not { Fight: { } f } w
            || (head ? !ReferenceEquals(f.Head, target) : !(f.Cannons.TryGetValue(wagon, out var c) && ReferenceEquals(c, target))))
        {
            return false;
        }

        if (head && f.Cannons.Count > 0)
        {
            string id = session.State.PlayerId;
            if (!f.RefusedAt.TryGetValue(id, out double last) || _host.Uptime - last >= RefusalGapSeconds)
            {
                f.RefusedAt[id] = _host.Uptime;
                _host.Send(session, new ServerMessage { Text = "@srv.guardian_train.cannons_first" });
            }

            return true;
        }

        target.Hull -= damage;
        if (target.Hull > 0f)
        {
            SendBossToChasers(f);
            _host.BroadcastPlanetEnemies();
            return true;
        }

        if (head)
        {
            Defeat(w, f, session);
        }
        else
        {
            CannonDown(w, f, wagon);
        }

        return true;
    }

    private void CannonDown(WorldFight w, TrainFight f, int wagon)
    {
        if (f.Cannons.Remove(wagon, out var cannon))
        {
            w.Here.Remove(cannon);
        }

        f.Train.Wagons[wagon] = GuardianTrainRules.Broken(f.Train.Wagons[wagon]);
        string text = f.Cannons.Count == 0 ? "@srv.guardian_train.head_open" : "@srv.guardian_train.cannon_down";
        foreach (string id in f.Chasers)
        {
            if (_host.FindSessionByPlayerId(id) is { } s)
            {
                _host.Send(s, new ServerMessage { Text = text });
            }
        }

        SendBossToChasers(f);
        BroadcastStatus(f, 0f);
        _host.BroadcastTrains();
        _host.BroadcastPlanetEnemies();
    }

    /// <summary>The head breaks: the train halts for good, every chaser (and the one who struck) gets the crate and the
    /// achievement and is set down where they fly; the train comes back after its cooldown.</summary>
    private void Defeat(WorldFight w, TrainFight f, PlayerSession killer)
    {
        var at = f.Head?.Position ?? killer.State.Position;
        if (f.Head is { } head)
        {
            w.Here.Remove(head);
            f.Head = null;
        }

        f.Train.Wagons[0] = GuardianTrainRules.Broken(f.Train.Wagons[0]);
        f.Train.Halted = true;
        f.Train.HaltUntil = 0;
        f.Train.Velocity = 0f;
        f.Train.Autopilot = true;
        f.Phase = GuardianTrainRules.PhaseBroken;
        var winners = f.Chasers.ToList();
        if (!winners.Contains(killer.State.PlayerId))
        {
            winners.Add(killer.State.PlayerId);
        }

        f.Chasers.Clear();
        foreach (string id in winners)
        {
            if (_host.FindSessionByPlayerId(id) is not { } s)
            {
                continue;
            }

            EndBoss(f, s, defeated: true);
            _host.SetDownChaser(s);
            _host.GiveTrainLoot(s, at);
            _host.AdvanceAchievement(s, GuardianTrainRules.DefeatCounter);
            _host.Send(s, new ServerMessage { Text = "@srv.guardian_train.defeated" });
            _host.SendVega(s, "vega.sys.guardian_train_defeated");
        }

        _host.StartCooldown();
        BroadcastStatus(f, 0f);
        _host.BroadcastTrains();
        _host.BroadcastPlanetEnemies();
        _log.Info($"Guardian train {f.Train.Id}: the head is broken ({winners.Count} winner(s)).");
    }

    // ---------------- The turn ----------------

    /// <summary>The train turned at its line's end (from <c>RunTrain</c>): a chased train flips round so its head leads —
    /// the head takes the tail's place — behind a short blackout for everyone aboard.</summary>
    internal void OnTurned(GameServer.ServerTrain train, float span)
    {
        if (WorldOf(_host.Worlds.Active).Fight is not { } f || !ReferenceEquals(f.Train, train) || f.Phase != GuardianTrainRules.PhaseChase)
        {
            return;
        }

        train.Arc -= train.Facing * span;
        train.Facing = -train.Facing;
        train.Velocity = 0f;
        BroadcastStatus(f, GuardianTrainRules.BlackoutSeconds);
        _host.BroadcastTrains();
    }

    // ---------------- The boss bar ----------------

    private BossStatus Boss(TrainFight f, bool active, bool defeated)
    {
        int total = f.Train.Wagons.Count(GuardianTrainRules.IsCannonWagon);
        return new BossStatus
        {
            Id = GuardianTrainRules.HeadId(f.Train.Id),
            NameKey = "enemy.guardian_train.name",
            Health = f.Head is { } h ? Math.Clamp(h.Hull / Math.Max(1f, h.HullMax), 0f, 1f) : 0f,
            Shield = total > 0 ? f.Cannons.Count / (float)total : 0f, // the cannons are the head's shield
            Phase = (byte)(f.Cannons.Count > 0 ? 1 : 2),
            Source = GuardianTrainRules.BossSource,
            Active = active,
            Defeated = defeated,
        };
    }

    private void SendBoss(TrainFight f, PlayerSession s) => _host.Send(s, Boss(f, active: true, defeated: false));

    private void SendBossToChasers(TrainFight f)
    {
        var status = Boss(f, active: true, defeated: false);
        foreach (string id in f.Chasers)
        {
            if (_host.FindSessionByPlayerId(id) is { } s)
            {
                _host.Send(s, status);
            }
        }
    }

    private void EndBoss(TrainFight f, PlayerSession s, bool defeated) => _host.Send(s, Boss(f, active: false, defeated));
}
