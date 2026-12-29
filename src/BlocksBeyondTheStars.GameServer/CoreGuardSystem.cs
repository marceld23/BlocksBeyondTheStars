// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="CoreGuardSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019). Implemented in
/// <c>GameServerCoreGuard.cs</c>.</summary>
internal interface ICoreGuardHost : IServerHost
{
    /// <summary>Whether the core is guarded at all: hostile machines are on, the story runs and its Guardian is not beaten.</summary>
    bool CoreIsGuarded { get; }

    /// <summary>The active world's machines.</summary>
    List<CombatEntity> PlanetEnemies { get; }

    /// <summary>The posts whose guard was beaten — part of the saved story state.</summary>
    HashSet<string> CoreGuardsDefeated { get; }

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    CombatEntity NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at);

    /// <summary>The feet height of a walking robot on the open ground of a column, or null where it cannot stand (water).</summary>
    int? GroundPost(int x, int z);

    bool StandableAt(int x, int y, int z);

    void ForgetMachine(string id);

    void BroadcastPlanetEnemies();

    void PersistStoryState();
}

/// <summary>
/// The core's guard (#4375, Justus' "Cores Wächter Garde"): four golden elite Guardians at the Guardian core of the finale —
/// two beside the mouth of the shaft, two in the chamber. They keep their posts (<see cref="CombatEntity.Post"/>), and while
/// one of the chamber's two stands, the core cannot be hacked (<see cref="RefusesHack"/>). A beaten guard never comes back in
/// this run of the story; one that merely was not loaded does. They are ordinary machines in every other way: moved, shooting,
/// hit and looted by the machines' rules, on top of the world's machine cap.
/// <para>The finale can always be finished: the gate looks at guards that really stand there, never at a count — with hostile
/// machines off, or a post walled up, there is no guard and no gate.</para>
/// <para>Built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</para>
/// </summary>
internal sealed class CoreGuardSystem
{
    /// <summary>A player on foot this close to the core (seen from above) calls the guards to their posts.</summary>
    internal const float WakeRange = 48f;

    /// <summary>A guard gone while a player stood this close to where it was is beaten.</summary>
    private const float WitnessRange = 64f;

    private const double BeatSeconds = 1.0;
    private const double RefusalGapSeconds = 5.0;

    private const string ChamberPrefix = "chamber";

    /// <summary>The posts: name, and the offset from the core's column. The chamber's stand in its two far corners (its floor
    /// cells are the ones under <see cref="LoadedWorld.CoreChamberCenter"/>); the shaft's stand on the ground outside the
    /// plating round its mouth.</summary>
    private static readonly (string Name, int Dx, int Dz)[] Posts =
    {
        (ChamberPrefix + "_west", -3, -3),
        (ChamberPrefix + "_east", 3, -3),
        ("shaft_west", -4, WorldGeneration.GuardianCoreBuilder.ShaftOffsetZ),
        ("shaft_east", 4, WorldGeneration.GuardianCoreBuilder.ShaftOffsetZ),
    };

    private readonly ICoreGuardHost _host;
    private readonly IGameLogger _log;
    private readonly Dictionary<string, CombatEntity> _standing = new(System.StringComparer.Ordinal); // post → its guard
    private readonly Dictionary<string, double> _refusedAt = new(System.StringComparer.Ordinal);      // player → last "guarded" line
    private LoadedWorld? _world;
    private double _beat;

    internal CoreGuardSystem(ICoreGuardHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>The active world's tick: nothing on any world but the core's.</summary>
    internal void Tick(double dt)
    {
        var world = _host.Worlds.Active;
        if (!world.HasCoreChamber || (_beat += dt) < BeatSeconds)
        {
            return;
        }

        _beat = 0;
        if (!ReferenceEquals(_world, world))
        {
            _world = world; // the world was loaded anew: its machines are gone, the beaten posts stay beaten
            _standing.Clear();
        }

        if (!_host.CoreIsGuarded)
        {
            StandDown();
            return;
        }

        bool changed = NoteTheBeaten(world);
        bool near = AnyoneNear(world.CoreChamberCenter, WakeRange);
        foreach (var (name, dx, dz) in Posts)
        {
            if (near && !_standing.ContainsKey(name) && !_host.CoreGuardsDefeated.Contains(name))
            {
                changed |= TakePost(world, name, dx, dz);
            }
        }

        if (changed)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>Whether a guard stands in the chamber — in the world that holds it, whatever the cursor is on.</summary>
    internal bool ChamberGuarded()
    {
        foreach (var (post, guard) in _standing)
        {
            if (InChamber(post) && _world is { } world && world.PlanetEnemies.Contains(guard))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The hack's gate: true — and the player is told, at most every few seconds — while a guard stands in the
    /// chamber.</summary>
    internal bool RefusesHack(PlayerSession session)
    {
        if (!_host.CoreIsGuarded || !ChamberGuarded())
        {
            return false;
        }

        string id = session.State.PlayerId;
        if (!_refusedAt.TryGetValue(id, out double last) || _host.Uptime - last >= RefusalGapSeconds)
        {
            _refusedAt[id] = _host.Uptime;
            _host.Send(session, new ServerMessage { Text = "@srv.finale.guarded" });
        }

        return true;
    }

    private static bool InChamber(string post) => post.StartsWith(ChamberPrefix, System.StringComparison.Ordinal);

    /// <summary>Removes the guards that stand (hostile machines switched off, the Guardian beaten).</summary>
    private void StandDown()
    {
        if (_standing.Count == 0)
        {
            return;
        }

        foreach (var guard in _standing.Values)
        {
            _host.PlanetEnemies.Remove(guard);
            _host.ForgetMachine(guard.Id);
        }

        _standing.Clear();
        _host.BroadcastPlanetEnemies();
    }

    /// <summary>Books the guards that are gone: beaten when a player was near, else just forgotten (they come back).</summary>
    private bool NoteTheBeaten(LoadedWorld world)
    {
        bool beaten = false, chamber = false;
        foreach (var (name, _, _) in Posts)
        {
            if (!_standing.TryGetValue(name, out var guard) || world.PlanetEnemies.Contains(guard))
            {
                continue;
            }

            _standing.Remove(name);
            if (AnyoneNear(guard.Position.ToBlock(), WitnessRange))
            {
                beaten |= _host.CoreGuardsDefeated.Add(name);
                chamber |= InChamber(name);
            }
        }

        if (!beaten)
        {
            return false;
        }

        _host.PersistStoryState();
        _log.Info($"The core's guard lost a post ({_host.CoreGuardsDefeated.Count} of {Posts.Length} beaten).");
        if (chamber && !ChamberGuarded())
        {
            foreach (var s in _host.JoinedInActiveWorld())
            {
                _host.Send(s, new ServerMessage { Text = "@srv.finale.guard_down" });
            }
        }

        return true;
    }

    /// <summary>Puts a guard on its post, when it can stand there.</summary>
    private bool TakePost(LoadedWorld world, string name, int dx, int dz)
    {
        var core = world.CoreChamberCenter;
        int x = WorldConstants.WrapX(core.X + dx, _host.World.Circumference), z = core.Z + dz;
        int y = core.Y - 1; // the chamber's floor cells
        if (!InChamber(name))
        {
            if (_host.GroundPost(x, z) is not { } ground)
            {
                return false;
            }

            y = ground;
        }
        else if (!_host.StandableAt(x, y, z))
        {
            return false; // walled up or dug away: no guard, and no gate
        }

        var at = new Vector3f(x + 0.5f, y, z + 0.5f);
        var guard = _host.NewEnemy(EnemyCatalog.CoreGuard, EnemyTiers.Normal, CombatEntityKind.AlienMonster, at);
        guard.Post = at;
        _host.PlanetEnemies.Add(guard);
        _standing[name] = guard;
        return true;
    }

    private bool AnyoneNear(Vector3i spot, float range)
    {
        var at = new Vector3f(spot.X + 0.5f, 0f, spot.Z + 0.5f);
        foreach (var s in _host.JoinedInActiveWorld())
        {
            var p = s.State;
            if (!s.Spectating && !p.AboardShip && !_host.OffGround(p.PlayerId)
                && _host.WrapDistSq(new Vector3f(p.Position.X, 0f, p.Position.Z), at) <= range * range)
            {
                return true;
            }
        }

        return false;
    }
}
