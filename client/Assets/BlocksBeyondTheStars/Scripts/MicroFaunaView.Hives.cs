// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4271: the world's honey insect. Shared's <see cref="HoneyInsects"/> says which it is — a winged bee, a wingless
    /// energy orb or a giant bee, in one of a few colours — and the server asks the same rule what a hive gives, so the
    /// meadows, the hives and the honey agree. It takes the bee's places on the rosters
    /// (<see cref="MicroFaunaRules.SurfaceKinds"/>) and wears the world's honey colour; and a few of them circle every
    /// beehive near the player on a small wobbling orbit and never leave it. The hives come from the world's marker index;
    /// how many insects each gets, and the cap, are <see cref="MicroFaunaHoney"/>'s rules. Hive insects are ordinary
    /// critters of the pool: they come out of the micro-fauna's cap, reduced effects thin them, they can be scanned, and
    /// they never attack. By night, in the rain and in frost they stay in, like the bee.
    /// </summary>
    public sealed partial class MicroFaunaView
    {
        private const float HiveRefreshSeconds = 0.5f;
        private const int HiveSpawnsPerRefresh = 3; // ease them in rather than popping a whole swarm at once

        // The world's honey insect: its kind (a place in MicroFauna.Kinds, -1 = not known yet) and its colours.
        private int _honeyKind = -1;
        private Color _honeyBody = Color.white;
        private Color _honeyAccent = Color.black;
        private long _honeySeed;
        private string _honeyLocation;
        private string _honeyType;

        private int _hiveAlive; // critters of _alive that circle a hive
        private float _hiveTimer;
        private ClientWorld _hiveWorld;
        private ushort _hiveEmptyId, _hiveFullId;
        private readonly List<(Vector3i Pos, ushort Block)> _hiveHits = new();
        private readonly List<HiveSpot> _hiveSpots = new();
        private readonly List<int> _hivePlan = new();
        private readonly List<int> _hiveHave = new();

        /// <summary>The ceiling of the whole micro-fauna, hive insects included.</summary>
        private int PopulationCap => ReducedEffects ? MaxAlive / 2 : MaxAlive;

        /// <summary>Re-reads the world's honey insect when the world (its seed, body or type) changes. A pure function of the
        /// three — no random number of the per-world generator is drawn for it.</summary>
        private void RefreshHoney()
        {
            long seed = Game.WorldSeed;
            string location = Game.LocationId ?? string.Empty;
            string type = Game.LoadingPlanetType ?? string.Empty;
            if (_honeyKind >= 0 && seed == _honeySeed && location == _honeyLocation && type == _honeyType)
            {
                return;
            }

            _honeySeed = seed;
            _honeyLocation = location;
            _honeyType = type;
            var insect = HoneyInsects.For(seed, location, type);
            _honeyKind = MicroFaunaHoney.KindIndex(insect);
            _honeyBody = MicroFauna.Rgb(insect.BodyRgb);
            _honeyAccent = MicroFauna.Rgb(insect.AccentRgb);
            ReleaseHiveInsects(); // the next refresh brings the new world's insects
        }

        /// <summary>The honey insect's tint: the world's body colour, a little softened for a body (the orb keeps it whole —
        /// its glow is its colour), with a slight value wobble so a swarm is not flat.</summary>
        private Color HoneyTint(CritterKind kind)
        {
            Color tint = kind.Glow ? _honeyBody : Color.Lerp(Color.white, _honeyBody, Random.Range(0.75f, 0.95f));
            tint *= Random.Range(0.9f, 1.05f);
            tint.a = 1f;
            return tint;
        }

        /// <summary>Rain or a storm, and frost — the same reading the surface roster takes.</summary>
        private void Weather(out bool wet, out bool freezing)
        {
            var env = Game.Environment;
            wet = env != null && (env.Precipitation == "rain" || env.Weather == "storm" || env.Weather == "rain");
            // #4147: frost follows the seasons, the night and the weather — the local temperature says it all.
            freezing = env != null && env.Temperature < MicroFaunaRules.FrostBelowTemperature;
        }

        /// <summary>Twice a second: the hives in reach, how many insects each gets, and the insects that come and go.</summary>
        private void MaintainHives(float dt)
        {
            _hiveTimer -= dt;
            if (_hiveTimer > 0f)
            {
                return;
            }

            _hiveTimer = HiveRefreshSeconds;
            Weather(out bool wet, out bool freezing);
            if (_honeyKind < 0 || _underwater || _habitat == MicroHabitat.None || !EnsureHiveIndex()
                || !MicroFaunaHoney.InsectsOut(IsNight(), wet, freezing))
            {
                ReleaseHiveInsects();
                return;
            }

            FindHives();
            MicroFaunaHoney.Plan(_hiveSpots, ReducedEffects, _hivePlan);
            TendHiveInsects();
            SpawnHiveInsects();
        }

        /// <summary>Registers both hive blocks with the world's marker index — beside the geyser vents, never in their place
        /// — again whenever the world was rebuilt. False while the content has no hive block.</summary>
        private bool EnsureHiveIndex()
        {
            if (ReferenceEquals(_hiveWorld, Game.World))
            {
                return _hiveEmptyId != 0 || _hiveFullId != 0;
            }

            _hiveWorld = Game.World;
            ReleaseHiveInsects();
            _hiveEmptyId = BlockIdOf("beehive");
            _hiveFullId = BlockIdOf("beehive_full");
            var ids = new List<ushort>(2);
            if (_hiveEmptyId != 0) ids.Add(_hiveEmptyId);
            if (_hiveFullId != 0) ids.Add(_hiveFullId);
            _hiveWorld.AddMarkerBlocks(ids);
            return ids.Count > 0;
        }

        private ushort BlockIdOf(string key)
        {
            var def = Game.Content.GetBlock(key);
            return def != null ? def.NumericId.Value : (ushort)0;
        }

        /// <summary>The hives within reach, in the player's frame (the marker index measures the short way round the seams).</summary>
        private void FindHives()
        {
            var p = Game.PlayerPosition;
            _hiveHits.Clear();
            _hiveSpots.Clear();
            Game.World.MarkersNear(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), (int)MicroFaunaHoney.HiveRadius + 1, _hiveHits);
            foreach (var (pos, block) in _hiveHits)
            {
                if (block != _hiveEmptyId && block != _hiveFullId)
                {
                    continue; // a geyser vent
                }

                float dx = pos.X + 0.5f - p.x, dz = pos.Z + 0.5f - p.z;
                _hiveSpots.Add(new HiveSpot(pos, (dx * dx) + (dz * dz), block == _hiveFullId));
            }
        }

        /// <summary>Keeps the insects whose hive still has room for them (and moves their orbit's centre into the player's
        /// frame); the others — the hive was taken, emptied, left behind or is over its share — go.</summary>
        private void TendHiveInsects()
        {
            _hiveHave.Clear();
            for (int i = 0; i < _hiveSpots.Count; i++)
            {
                _hiveHave.Add(0);
            }

            _despawn.Clear();
            foreach (var c in _alive)
            {
                if (!c.HiveBound)
                {
                    continue;
                }

                int i = HiveSpotOf(c.HiveCell);
                if (i < 0 || _hiveHave[i] >= _hivePlan[i] || c.KindIndex != _honeyKind)
                {
                    _despawn.Add(c);
                    continue;
                }

                _hiveHave[i]++;
                c.HiveCentre = HiveCentreOf(_hiveSpots[i].Cell);
            }

            foreach (var c in _despawn) Recycle(c);
        }

        /// <summary>The missing insects, a few per refresh. At the cap one of the roaming critters makes room.</summary>
        private void SpawnHiveInsects()
        {
            int budget = HiveSpawnsPerRefresh;
            for (int i = 0; i < _hiveSpots.Count && budget > 0; i++)
            {
                while (_hiveHave[i] < _hivePlan[i] && budget > 0)
                {
                    if (_alive.Count >= PopulationCap && !RecycleLastRegular())
                    {
                        return;
                    }

                    SpawnHiveInsect(_hiveSpots[i]);
                    _hiveHave[i]++;
                    budget--;
                }
            }
        }

        private void SpawnHiveInsect(HiveSpot spot)
        {
            Vector3 centre = HiveCentreOf(spot.Cell);
            float angle = Random.value * Mathf.PI * 2f;
            float radius = Random.Range(0.8f, 1.5f);
            float lift = Random.Range(0.1f, 0.9f);
            var at = centre + new Vector3(Mathf.Cos(angle) * radius, lift, Mathf.Sin(angle) * radius);
            var c = Spawn(_honeyKind, at, -1, centre.y + lift);
            c.HiveBound = true;
            c.HiveCell = WorldConstants.CanonicalBlock(spot.Cell, Game.Circumference);
            c.HiveCentre = centre;
            c.OrbitAngle = angle;
            c.OrbitRadius = radius;
            c.OrbitLift = lift;
            c.OrbitSpeed = (Random.value < 0.5f ? -1f : 1f) * c.Speed * 0.55f / radius;
            _hiveAlive++;
        }

        /// <summary>A hive insect's flight: round its hive at its own pace and height, the orbit breathing in and out a
        /// little, the body pointing the way it flies.</summary>
        private void MoveHive(Critter c, float dt)
        {
            c.Phase += dt;
            c.FlapPhase += dt * 18f;
            c.OrbitAngle += c.OrbitSpeed * dt;
            float r = c.OrbitRadius + (Mathf.Sin((c.Phase * 1.3f) + c.BobPhase) * 0.25f);
            float y = c.OrbitLift + (Mathf.Sin((c.Phase * 2.1f) + c.BobPhase) * 0.2f * LowGravityScale());
            c.WorldPos = c.HiveCentre + new Vector3(Mathf.Cos(c.OrbitAngle) * r, y, Mathf.Sin(c.OrbitAngle) * r);
            c.Heading = c.OrbitAngle + (c.OrbitSpeed >= 0f ? Mathf.PI * 0.5f : -Mathf.PI * 0.5f);
            c.LastVelX = -Mathf.Sin(c.OrbitAngle) * c.OrbitSpeed * r;
        }

        private int HiveSpotOf(Vector3i canonicalCell)
        {
            for (int i = 0; i < _hiveSpots.Count; i++)
            {
                if (WorldConstants.CanonicalBlock(_hiveSpots[i].Cell, Game.Circumference) == canonicalCell)
                {
                    return i;
                }
            }

            return -1;
        }

        private static Vector3 HiveCentreOf(Vector3i cell) => new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);

        /// <summary>Every hive insect goes (night, rain, frost, another world).</summary>
        private void ReleaseHiveInsects()
        {
            if (_hiveAlive == 0)
            {
                return;
            }

            _despawn.Clear();
            foreach (var c in _alive)
            {
                if (c.HiveBound) _despawn.Add(c);
            }

            foreach (var c in _despawn) Recycle(c);
        }

        /// <summary>Recycles the newest critter that roams (never a hive insect). False when there is none.</summary>
        private bool RecycleLastRegular()
        {
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                if (!_alive[i].HiveBound)
                {
                    Recycle(_alive[i]);
                    return true;
                }
            }

            return false;
        }
    }
}
