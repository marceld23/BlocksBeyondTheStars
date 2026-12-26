// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The micro-fauna's spawning on the land, in the air and in caves: which kind (the habitat's roster, thinned
    /// to the species this world hosts), where (the ring round the player, a village garden, a pond's edge) and how many
    /// (a loner, a swarm, a tight cloud of gnats). The water's spawning is in the Water part.</summary>
    public sealed partial class MicroFaunaView
    {
        private System.Predicate<int> _notKeptOnPlanet;

        /// <summary>Whether this planet hosts a species: its roll in <see cref="RefreshPlanetSeed"/>, or it is the
        /// habitat's signature species (#2582, #4147 — the gas giant always has its gas-bags, a crystal world its prism
        /// wings). #4271: a honey insect follows the bee's roll (<see cref="MicroFaunaHoney.HostingKind"/>) — it stands in
        /// the bee's place.</summary>
        private bool IsKeptOnPlanet(int kindIdx) => _planetKeep[MicroFaunaHoney.HostingKind(kindIdx)] || kindIdx == _signatureKind;

        /// <summary>One kind of <paramref name="roster"/> (weighted by repetition), after dropping the species this
        /// planet doesn't host — unless that empties the list. -1 for an empty roster. The signature exemption lives
        /// here, not in <see cref="RefreshPlanetSeed"/>, so the established per-world rolls and hue casts don't shift
        /// (#2582).</summary>
        private int PickHosted(List<int> roster)
        {
            if (roster.Count == 0)
            {
                return -1;
            }

            if (_planetKeep != null)
            {
                bool anyKept = false;
                for (int i = 0; i < roster.Count && !anyKept; i++) anyKept = IsKeptOnPlanet(roster[i]);
                if (anyKept) roster.RemoveAll(_notKeptOnPlanet ??= i => !IsKeptOnPlanet(i)); // #1554: one delegate, not one per spawn
            }

            return roster[Random.Range(0, roster.Count)];
        }

        private bool SpawnSurfaceOrWater(bool night)
        {
            // Roughly a third of spawns go to the water roster when a pond/sea is nearby.
            if (_waterCells.Count > 0 && Random.value < 0.33f)
            {
                return SpawnWater(night, enclosed: false);
            }

            Weather(out bool wet, out bool freezing);
            // #4271: the world's honey insect takes the bee's places (the same weights, the same hosting roll).
            MicroFaunaRules.SurfaceKinds(_habitat, night, wet, freezing, Game.Environment?.Season, _roster, _honeyKind);
            int kindIdx = PickHosted(_roster);
            if (kindIdx < 0)
            {
                return false;
            }

            var kind = MicroFauna.Kinds[kindIdx];
            return SpawnPosition(kind, night, out float wx, out float wz) && SpawnSurfaceGroup(kindIdx, kind, wx, wz);
        }

        /// <summary>Where a new surface critter (or its swarm's centre) appears. #4148: a kind of the water's edge —
        /// dragonflies, gnats, frogs — takes a spot by a pond when one is in reach and not right beside the player;
        /// everything else the lively places' garden or lantern, or the ring.</summary>
        private bool SpawnPosition(CritterKind kind, bool night, out float wx, out float wz)
        {
            if (kind.Spec.NearWater && _waterCells.Count > 0 && Random.value < 0.8f)
            {
                var cell = _waterCells[Random.Range(0, _waterCells.Count)];
                wx = cell.x + 0.5f + Random.Range(-3f, 3f);
                wz = cell.z + 0.5f + Random.Range(-3f, 3f);
                float dx = wx - Game.PlayerPosition.x, dz = wz - Game.PlayerPosition.z;
                if ((dx * dx) + (dz * dz) > 36f)
                {
                    return true; // six blocks off or more: it does not pop in under the player's nose
                }
            }

            return GatheringOrRingPosition(night, out wx, out wz);
        }

        /// <summary>Seeds one loner or one swarm of a surface kind round a spot. False when the spot has no surface for
        /// it — a crawler over open water, lava, oil or gas spawns nothing (#2581).</summary>
        private bool SpawnSurfaceGroup(int kindIdx, CritterKind kind, float wx, float wz)
        {
            bool airborne = kind.Motion is CritterMotion.Fly or CritterMotion.Drift;
            // #2581: fliers and drifters take a pond's or the gas sea's surface as their reference; crawlers and
            // hoppers need a real floor.
            int gy = airborne ? GroundTopY(Mathf.FloorToInt(wx), Mathf.FloorToInt(wz))
                : FloorTopY(Mathf.FloorToInt(wx), Mathf.FloorToInt(wz));
            if (gy == int.MinValue) return false;

            float baseY = gy + 1f;
            if (kind.Motion == CritterMotion.Fly) baseY = gy + 1.5f + Random.Range(0.5f, 2.2f);
            else if (kind.Motion == CritterMotion.Drift) baseY = gy + 1.2f + Random.Range(0.4f, 1.8f);

            // #4148: gnats fly as one tight cloud — more of them, closer together.
            bool dense = kind.Spec.Dense;
            int group = kind.Groups && Random.value < 0.7f ? ++_groupCounter : -1;
            int n = group < 0 ? 1 : dense ? Random.Range(9, 15) : Random.Range(4, airborne ? 9 : 6);
            float spread = dense ? 0.7f : 1.6f;
            for (int i = 0; i < n && _alive.Count < MaxAlive; i++)
            {
                float jx = wx + Random.Range(-spread, spread), jz = wz + Random.Range(-spread, spread);
                float y = baseY + (airborne ? Random.Range(-0.4f, 0.6f) : 0f);
                if (!airborne)
                {
                    int g2 = FloorTopY(Mathf.FloorToInt(jx), Mathf.FloorToInt(jz));
                    if (g2 == int.MinValue)
                    {
                        // #2581: this member's own column has no floor (the swarm reaches past a deck's edge
                        // over the gas, or out onto a pond) — leave it out instead of parking it at the
                        // leader's height in mid-air.
                        continue;
                    }

                    y = g2 + CrawlSurfaceY;
                }

                if (IsBlockingAt(jx, y, jz))
                {
                    continue; // never seed a critter inside a block (#855) — the swarm just comes out smaller
                }

                Spawn(kindIdx, new Vector3(jx, y, jz), group, airborne ? baseY : gy + 1f);
            }

            return true;
        }

        /// <summary>Under a roof: glow-worms cling just under the ceiling, pale cave moths flutter the passages and the
        /// world's own crawler scuttles the floor (<see cref="MicroFaunaRules.CaveKinds"/>). #4146: an underground lake
        /// has its life too — a third of the spawns go to the water when some is in reach.</summary>
        private bool SpawnCave(bool night)
        {
            if (_waterCells.Count > 0 && Random.value < 0.33f)
            {
                return SpawnWater(night, enclosed: true);
            }

            MicroFaunaRules.CaveKinds(_habitat, _roster);
            if (_roster.Count == 0 || !RingPosition(out float wx, out float wz))
            {
                return false;
            }

            int kindIdx = _roster[Random.Range(0, _roster.Count)];
            int ix = Mathf.FloorToInt(wx), iz = Mathf.FloorToInt(wz);
            switch (MicroFauna.Kinds[kindIdx].Motion)
            {
                case CritterMotion.Cling:
                    return SpawnCeilingGroup(kindIdx, wx, wz);
                case CritterMotion.Fly:
                {
                    int floorY = GroundTopY(ix, iz);
                    if (floorY == int.MinValue) return false;
                    Spawn(kindIdx, new Vector3(wx, floorY + 1.2f + Random.Range(0f, 0.8f), wz), -1, floorY + 1.5f);
                    return true;
                }

                default:
                {
                    int gy = FloorTopY(ix, iz); // #2581: a cave crawler needs a real floor, not an underground pool's surface
                    if (gy == int.MinValue) return false;
                    Spawn(kindIdx, new Vector3(wx, gy + CrawlSurfaceY, wz), -1, gy + 1f);
                    return true;
                }
            }
        }

        // A glow-worm hangs at least this far under its ceiling.
        private const float CeilingGap = 0.4f;

        /// <summary>How much higher the ceiling is over this glow-worm than over the first one of its group: its thread reaches up to it.</summary>
        private float HigherCeiling(Critter c)
        {
            if (c.Kind.Motion != CritterMotion.Cling)
            {
                return 0f;
            }

            int own = CeilingY(Mathf.FloorToInt(c.WorldPos.x), Mathf.FloorToInt(c.WorldPos.z));
            return own == int.MinValue ? 0f : Mathf.Max(0f, own - c.BaseY - CeilingGap);
        }

        private bool SpawnCeilingGroup(int kindIdx, float wx, float wz)
        {
            int ceil = CeilingY(Mathf.FloorToInt(wx), Mathf.FloorToInt(wz));
            if (ceil == int.MinValue) return false;
            int group = Random.value < 0.6f ? ++_groupCounter : -1;
            int n = group >= 0 ? Random.Range(3, 7) : 1;
            for (int i = 0; i < n && _alive.Count < MaxAlive; i++)
            {
                float jx = wx + Random.Range(-1.2f, 1.2f), jz = wz + Random.Range(-1.2f, 1.2f);
                Spawn(kindIdx, new Vector3(jx, ceil - CeilingGap - Random.Range(0f, 0.5f), jz), group, ceil - CeilingGap);
            }

            return true;
        }

        /// <summary>The lively places: in an inhabited place a share of the surface creatures appears at a garden by day
        /// and at a street lantern by night (<see cref="PlaceGathering"/>) — the rest, and everything in the wild, keeps
        /// the ring around the player.</summary>
        private bool GatheringOrRingPosition(bool night, out float wx, out float wz)
        {
            var place = Game.CurrentPlace;
            if (place != null && Random.value < PlaceGathering.Share
                && PlaceGathering.TryPick(place, night, Game.PlayerPosition.x, Game.PlayerPosition.z, Game.Circumference, Random.value,
                    out float dx, out float dz))
            {
                wx = Game.PlayerPosition.x + dx + Random.Range(-PlaceGathering.Spread, PlaceGathering.Spread);
                wz = Game.PlayerPosition.z + dz + Random.Range(-PlaceGathering.Spread, PlaceGathering.Spread);
                return true;
            }

            return RingPosition(out wx, out wz);
        }

        private bool RingPosition(out float wx, out float wz)
        {
            float ang = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(SpawnInner, SpawnOuter);
            wx = Game.PlayerPosition.x + Mathf.Cos(ang) * dist;
            wz = Game.PlayerPosition.z + Mathf.Sin(ang) * dist;
            return true;
        }
    }
}
