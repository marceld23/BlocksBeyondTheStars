// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="ArchiveGuardSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019). Implemented in
/// <c>GameServerArchiveGuard.cs</c>.</summary>
internal interface IArchiveGuardHost : IServerHost
{
    /// <summary>Whether the SPS places are guarded at all: the planet machines are on (not on a peaceful world, not in
    /// Creative).</summary>
    bool ArchivesGuarded { get; }

    /// <summary>Whether the planet machines come as the tougher kind here (Frequent, Extreme, the frontier's danger): then a
    /// sentry stands in its elite tier.</summary>
    bool ArchiveGuardsTougher { get; }

    /// <summary>The active world's machines.</summary>
    List<CombatEntity> PlanetEnemies { get; }

    /// <summary>The posts whose sentry was beaten — part of the saved world.</summary>
    List<string> ArchiveGuardsDefeated { get; }

    /// <summary>The SPS places of the active world that keep a sentry.</summary>
    IReadOnlyList<ArchiveSite> ArchiveSites();

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    CombatEntity NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at);

    /// <summary>The feet height of a walking robot on the open ground of a column, or null where it cannot stand (water).</summary>
    int? GroundPost(int x, int z);

    /// <summary>Whether a robot can stand with its feet in the cell — the cells are read for real first.</summary>
    bool StandableAt(int x, int y, int z);

    void ForgetMachine(string id);

    void BroadcastPlanetEnemies();

    void PersistArchiveGuards();
}

/// <summary>One SPS place that keeps an Archive Guardian (#4448), as the host reads it off the active world: where the post is
/// looked for and what it keeps clear of. X is in the same (possibly unwrapped) frame as the place's stored corner.</summary>
internal sealed class ArchiveSite
{
    public ArchiveSite(string key, Vector3i anchor, bool onGround, int searchRadius, (int MinX, int MaxX, int MinZ, int MaxZ) ground,
        IReadOnlyList<Vector3i> keepClear)
    {
        Key = key;
        Anchor = anchor;
        OnGround = onGround;
        SearchRadius = searchRadius;
        Ground = ground;
        KeepClear = keepClear;
    }

    /// <summary>The post's key in <c>WorldMetadata.ArchiveGuardsDefeated</c>.</summary>
    public string Key { get; }

    /// <summary>Where the search starts: the middle of the place, at the row a robot's feet stand on there.</summary>
    public Vector3i Anchor { get; }

    /// <summary>True: the post stands on a column's open ground, its feet within a few rows of the anchor's (a tower ruin's
    /// yard). False: on the anchor's own floor (a lab's compound, a level of the server halls).</summary>
    public bool OnGround { get; }

    /// <summary>How many rings out from the anchor the search looks.</summary>
    public int SearchRadius { get; }

    /// <summary>The ground that belongs to the place (inclusive): a post never stands outside it.</summary>
    public (int MinX, int MaxX, int MinZ, int MaxZ) Ground { get; }

    /// <summary>The cells the story needs a player to reach (a guide tower's relay console, its capsule tank): the post keeps
    /// <see cref="ArchiveGuardSystem.KeepClearRange"/> from each, so the sentry's reach never covers one.</summary>
    public IReadOnlyList<Vector3i> KeepClear { get; }
}

/// <summary>
/// The Archive Guardians (#4448, Justus' idea): one sentry at each old place of the Scout and Pioneer Service — every SPS lab,
/// every guide-tower ruin, the server halls of the headquarters on Earth. A sentry is the core's guard without the prongs of
/// its crown and keeps its post the same way (<see cref="CombatEntity.Post"/>: it fights within 14 blocks of it and walks
/// back; outside the machine cap, never despawned for distance). It takes its post while a player on foot is within
/// <see cref="WakeRange"/> and goes off duty again once nobody is within <see cref="OffDutyRange"/> — that is no defeat.
/// A sentry gone while a player was near (or shot down to nothing) is beaten and booked in the world's save: it never comes
/// back.
/// <para>It locks nothing: no console, tank, door or terminal waits for it. Where the story needs a player at a spot of the
/// place (a tower's relay console and capsule tank), the post stands at least <see cref="KeepClearRange"/> blocks from it;
/// a place without room for that gets no sentry. Everything here is runtime state on places the world already stores, so an
/// old world gets its sentries too, and the terrain generation is not touched.</para>
/// <para>Built once in <c>GameServer.ConstructSystems</c> (ADR 0019). Ticked per occupied world; what it remembers is kept per
/// loaded world.</para>
/// </summary>
internal sealed class ArchiveGuardSystem
{
    /// <summary>A player on foot this close to a post (seen from above) calls its sentry — the core guard's range.</summary>
    internal const float WakeRange = CoreGuardSystem.WakeRange;

    /// <summary>A post keeps this far (seen from above) from every spot the story needs — beyond the sentry's reach of 14.</summary>
    internal const float KeepClearRange = 20f;

    /// <summary>A sentry nobody is within this far of goes off duty (and comes back whole for the next visitor).</summary>
    internal const float OffDutyRange = 96f;

    private const double BeatSeconds = 1.0;

    /// <summary>The rows round a floor's anchor a post may stand on (rubble lifts a foot, a dip lowers it), nearest first.</summary>
    private static readonly int[] FloorRows = { 0, 1, -1, 2 };

    private readonly IArchiveGuardHost _host;
    private readonly IGameLogger _log;
    private readonly ConditionalWeakTable<LoadedWorld, Watch> _watches = new();
    private readonly List<string> _gone = new();

    /// <summary>What one loaded world's sentries are doing: the ones standing, and the posts found (null = the place has no
    /// room for one) — looked for once per load.</summary>
    private sealed class Watch
    {
        public double Beat;
        public readonly Dictionary<string, CombatEntity> Standing = new(System.StringComparer.Ordinal);
        public readonly Dictionary<string, Vector3f?> Posts = new(System.StringComparer.Ordinal);
    }

    internal ArchiveGuardSystem(IArchiveGuardHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>The active world's tick (1 Hz): book the beaten, send the unwatched off duty, call the sentries a player
    /// walks up to.</summary>
    internal void Tick(double dt)
    {
        var watch = _watches.GetValue(_host.Worlds.Active, _ => new Watch());
        if ((watch.Beat += dt) < BeatSeconds)
        {
            return;
        }

        watch.Beat = 0;
        if (!_host.ArchivesGuarded)
        {
            StandDown(watch);
            return;
        }

        NoteTheBeaten(watch);
        bool changed = SendOffDuty(watch);
        foreach (var site in _host.ArchiveSites())
        {
            if (watch.Standing.ContainsKey(site.Key) || _host.ArchiveGuardsDefeated.Contains(site.Key)
                || !AnyoneNear(Centre(site.Anchor), WakeRange + (site.SearchRadius * 1.5f), onFoot: true))
            {
                continue;
            }

            if (!watch.Posts.TryGetValue(site.Key, out var post))
            {
                post = FindPost(site);
                watch.Posts[site.Key] = post;
            }

            if (post is { } at && AnyoneNear(at, WakeRange, onFoot: true))
            {
                TakePost(watch, site.Key, at);
                changed = true;
            }
        }

        if (changed)
        {
            _host.BroadcastPlanetEnemies();
        }
    }

    /// <summary>The post of a place: the nearest standable cell to its middle, ring by ring, on the place's own ground and
    /// clear of every spot the story needs — or null when there is none.</summary>
    internal Vector3f? FindPost(ArchiveSite site)
    {
        int circumference = _host.World.Circumference;
        for (int r = 0; r <= site.SearchRadius; r++)
        {
            foreach (var (dx, dz) in Ring(r))
            {
                int x = site.Anchor.X + dx, z = site.Anchor.Z + dz;
                var g = site.Ground;
                if (x < g.MinX || x > g.MaxX || z < g.MinZ || z > g.MaxZ || !ClearOfTheStory(site, x, z, circumference))
                {
                    continue;
                }

                int wx = WorldConstants.WrapX(x, circumference);
                if (FeetAt(site, wx, z) is { } y)
                {
                    return new Vector3f(wx + 0.5f, y, z + 0.5f);
                }
            }
        }

        return null;
    }

    /// <summary>The cells of the square ring <paramref name="r"/> round (0, 0), in a fixed order.</summary>
    private static IEnumerable<(int Dx, int Dz)> Ring(int r)
    {
        if (r == 0)
        {
            yield return (0, 0);
            yield break;
        }

        for (int d = -r; d <= r; d++)
        {
            yield return (d, -r);
            yield return (d, r);
        }

        for (int d = -r + 1; d <= r - 1; d++)
        {
            yield return (-r, d);
            yield return (r, d);
        }
    }

    private static bool ClearOfTheStory(ArchiveSite site, int x, int z, int circumference)
    {
        foreach (var spot in site.KeepClear)
        {
            int dx = WorldConstants.WrapDeltaX(x - spot.X, circumference), dz = z - spot.Z;
            if ((dx * dx) + (dz * dz) < KeepClearRange * KeepClearRange)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Where a robot's feet stand at the column, by the place's rule — or null.</summary>
    private int? FeetAt(ArchiveSite site, int x, int z)
    {
        int row = site.Anchor.Y;
        if (site.OnGround)
        {
            return _host.GroundPost(x, z) is { } feet && System.Math.Abs(feet - row) <= 3 && _host.StandableAt(x, feet, z) ? feet : null;
        }

        foreach (int dy in FloorRows)
        {
            if (_host.StandableAt(x, row + dy, z))
            {
                return row + dy;
            }
        }

        return null;
    }

    private void TakePost(Watch watch, string key, Vector3f at)
    {
        string tier = _host.ArchiveGuardsTougher ? EnemyTiers.Elite : EnemyTiers.Normal;
        var guard = _host.NewEnemy(EnemyCatalog.ArchiveGuard, tier, CombatEntityKind.AlienMonster, at);
        guard.Post = at;
        _host.PlanetEnemies.Add(guard);
        watch.Standing[key] = guard;
    }

    /// <summary>Books the sentries that are gone: beaten when their hull was brought to zero, else just forgotten (they come
    /// back). A player standing near is NOT enough: the win over the Guardian clears every loaded world's machines, and a
    /// machine stranded in deep water is taken away unharmed — neither is a fight won at this post.</summary>
    private void NoteTheBeaten(Watch watch)
    {
        _gone.Clear();
        foreach (var (key, guard) in watch.Standing)
        {
            if (!_host.PlanetEnemies.Contains(guard))
            {
                _gone.Add(key);
            }
        }

        bool beaten = false;
        foreach (string key in _gone)
        {
            var guard = watch.Standing[key];
            watch.Standing.Remove(key);
            if (guard.Hull <= 0f && !_host.ArchiveGuardsDefeated.Contains(key))
            {
                _host.ArchiveGuardsDefeated.Add(key);
                beaten = true;
                _log.Info($"An Archive Guardian was beaten at '{key}'.");
            }
        }

        if (beaten)
        {
            _host.PersistArchiveGuards();
        }
    }

    /// <summary>Takes the sentries nobody is near any more off their posts (no defeat: the next visitor meets one again).</summary>
    private bool SendOffDuty(Watch watch)
    {
        _gone.Clear();
        foreach (var (key, guard) in watch.Standing)
        {
            if (!AnyoneNear(guard.Post ?? guard.Position, OffDutyRange, onFoot: false))
            {
                _gone.Add(key);
            }
        }

        foreach (string key in _gone)
        {
            Remove(watch.Standing[key]);
            watch.Standing.Remove(key);
        }

        return _gone.Count > 0;
    }

    /// <summary>Removes every standing sentry (the planet machines were switched off, or the world turned Creative).</summary>
    private void StandDown(Watch watch)
    {
        if (watch.Standing.Count == 0)
        {
            return;
        }

        foreach (var guard in watch.Standing.Values)
        {
            Remove(guard);
        }

        watch.Standing.Clear();
        _host.BroadcastPlanetEnemies();
    }

    private void Remove(CombatEntity guard)
    {
        _host.PlanetEnemies.Remove(guard);
        _host.ForgetMachine(guard.Id);
    }

    private static Vector3f Centre(Vector3i cell) => new(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);

    /// <summary>Whether a player of this world is within <paramref name="range"/> of <paramref name="spot"/> (seen from above)
    /// — with <paramref name="onFoot"/> only one walking about, else anyone on the surface (in a landed ship too).</summary>
    private bool AnyoneNear(Vector3f spot, float range, bool onFoot)
    {
        var at = new Vector3f(spot.X, 0f, spot.Z);
        foreach (var s in _host.JoinedInActiveWorld())
        {
            var p = s.State;
            if (s.Spectating || _host.OffGround(p.PlayerId) || (onFoot && p.AboardShip))
            {
                continue;
            }

            if (_host.WrapDistSq(new Vector3f(p.Position.X, 0f, p.Position.Z), at) <= range * range)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------- Test seams ----------------

    /// <summary>Test seam: the post found for a place of the active world (null: not looked for yet, or no room).</summary>
    internal Vector3f? PostForTest(string key)
        => _watches.TryGetValue(_host.Worlds.Active, out var watch) && watch.Posts.TryGetValue(key, out var post) ? post : null;
}
