// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The server's side of the Archive Guardians (#4448): the host of <see cref="ArchiveGuardSystem"/>, its tick step, and
/// where the SPS places of the active world are read from — the guide-tower records, the labs, the server halls among the
/// landmarks. No state here (ADR 0019).</summary>
public sealed partial class GameServer : IArchiveGuardHost
{
    /// <summary>The template of the server halls of the SPS headquarters on Earth (#3986).</summary>
    internal const string ServerHallsTemplate = "earth_sps_hq_servers";

    /// <summary>The template row level 1 of the server halls walks on (<c>WALKS</c> in tools/landmarks/_sps_hq_below.py): the
    /// level the main building's basement tunnel opens into.</summary>
    private const int ServerHallsWalkRow = 39;

    /// <summary>How far round a guide tower's footprint its yard reaches — the ground a tower's sentry may stand on.</summary>
    private const int TowerYard = 10;

    private void TickArchiveGuard(double dt) => _archiveGuardSystem.Tick(dt);

    bool IArchiveGuardHost.ArchivesGuarded => PlanetEnemiesActive;

    bool IArchiveGuardHost.ArchiveGuardsTougher
        => Rules.PlanetEnemies is AlienActivity.Frequent or AlienActivity.Extreme
           || (Rules.FrontierDanger && FrontierTierForBody(_world.LocationId) >= 2);

    List<CombatEntity> IArchiveGuardHost.PlanetEnemies => _planetEnemies;

    List<string> IArchiveGuardHost.ArchiveGuardsDefeated => _meta.ArchiveGuardsDefeated;

    /// <summary>The places of the active world, each with its search rule: a guide tower's sentry on its yard, away from the
    /// relay console and the capsule tank (the story's steps); a lab's near the middle of its compound; the halls' on level 1,
    /// near the consoles' plaza in the middle (the halls are square, so their middle is the same at every turn).</summary>
    IReadOnlyList<ArchiveSite> IArchiveGuardHost.ArchiveSites()
    {
        var sites = new List<ArchiveSite>();
        string here = _world.LocationId;
        foreach (var tower in _meta.SpsTowers)
        {
            if (tower.LocationId != here)
            {
                continue;
            }

            var keep = new List<Vector3i>(2);
            if (tower.Console is { } console)
            {
                keep.Add(console.ToVector());
            }

            if (tower.Tank is { } tank)
            {
                keep.Add(tank.ToVector());
            }

            var ground = (tower.X - TowerYard, tower.X + tower.Width - 1 + TowerYard, tower.Z - TowerYard, tower.Z + tower.Length - 1 + TowerYard);
            sites.Add(new ArchiveSite(ArchiveSiteKey("tower", here, tower.X, tower.Z),
                new Vector3i(tower.X + (tower.Width / 2), tower.Y + 1, tower.Z + (tower.Length / 2)), onGround: true,
                searchRadius: (System.Math.Max(tower.Width, tower.Length) / 2) + TowerYard, ground, keep));
        }

        foreach (var lab in _spsLabs)
        {
            var anchor = new Vector3i((int)System.Math.Floor(lab.Center.X), lab.Min.Y + 1, (int)System.Math.Floor(lab.Center.Z));
            sites.Add(new ArchiveSite(ArchiveSiteKey("lab", here, lab.Min.X, lab.Min.Z), anchor, onGround: false, searchRadius: 8,
                (lab.Min.X, lab.Max.X, lab.Min.Z, lab.Max.Z), System.Array.Empty<Vector3i>()));
        }

        foreach (var lm in _worlds.Active.Landmarks)
        {
            if (lm.Key != ServerHallsTemplate)
            {
                continue;
            }

            var s = lm.Structure;
            var anchor = new Vector3i(lm.Origin.X + (s.Width / 2), lm.Origin.Y + ServerHallsWalkRow, lm.Origin.Z + (s.Length / 2));
            sites.Add(new ArchiveSite(ArchiveSiteKey("hall", here, lm.Origin.X, lm.Origin.Z), anchor, onGround: false, searchRadius: 16,
                (lm.Origin.X, lm.Origin.X + s.Width - 1, lm.Origin.Z, lm.Origin.Z + s.Length - 1), System.Array.Empty<Vector3i>()));
        }

        return sites;
    }

    /// <summary>The key of a place's post: its kind, its body and its stored corner.</summary>
    internal static string ArchiveSiteKey(string kind, string locationId, int x, int z)
        => string.Join(":", kind, locationId, x.ToString(CultureInfo.InvariantCulture), z.ToString(CultureInfo.InvariantCulture));

    IEnumerable<PlayerSession> IArchiveGuardHost.JoinedInActiveWorld() => JoinedInActiveWorld();

    CombatEntity IArchiveGuardHost.NewEnemy(string enemyKey, string tierName, CombatEntityKind kind, Vector3f at) => NewEnemy(enemyKey, tierName, kind, at);

    int? IArchiveGuardHost.GroundPost(int x, int z) => ((ICoreGuardHost)this).GroundPost(x, z);

    bool IArchiveGuardHost.StandableAt(int x, int y, int z) => ((ICoreGuardHost)this).StandableAt(x, y, z);

    void IArchiveGuardHost.ForgetMachine(string id) => ForgetMachine(id);

    void IArchiveGuardHost.BroadcastPlanetEnemies() => BroadcastPlanetEnemies();

    void IArchiveGuardHost.PersistArchiveGuards() => _repo.SaveMetadata(_meta);

    // ---------------- Test seams ----------------

    /// <summary>Test seam: one beat of the Archive Guardians on the active world.</summary>
    internal void TickArchiveGuardForTest() => TickArchiveGuard(1.0);

    /// <summary>Test seam: the SPS places of the active world that keep a sentry.</summary>
    internal IReadOnlyList<ArchiveSite> ArchiveSitesForTest() => ((IArchiveGuardHost)this).ArchiveSites();

    /// <summary>Test seam: where the sentry of a place stands, once a player came near (null: not looked for yet, or no room).</summary>
    internal Vector3f? ArchivePostForTest(string key) => _archiveGuardSystem.PostForTest(key);
}
