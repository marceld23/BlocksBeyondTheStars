// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The micro-fauna's life in the water (#4146, #4149): finding the water round the player, the "under water" state,
    /// spawning by zone (the strider on the surface, schools and jellyfish in the open water, crabs and starfish on the
    /// bed) and the water's motion models. WHICH kinds a cell gets is Client.Core's rule (<see cref="MicroFaunaWater"/>,
    /// <see cref="FaunaColumns.ProbeWater{TColumn}"/>).
    /// </summary>
    public sealed partial class MicroFaunaView
    {
        private const float WaterScanInterval = 1.1f;
        private const int MaxWaterCells = 48;

        /// <summary>A strider's height over its water cell's floor: the water's drawn surface
        /// (<see cref="ChunkMesher.WaterSurfaceInset"/> under the cell's top) plus the 12 cm every walker's middle sits
        /// over what it walks on.</summary>
        private const float SkateY = 1f - ChunkMesher.WaterSurfaceInset + (CrawlSurfaceY - 1f);

        private readonly List<Vector3Int> _waterCells = new(); // nearby water cells to spawn aquatic kinds into
        private float _waterScanTimer;
        private bool _underwater; // #4146: the camera is in the water

        /// <summary>#4146: whether the camera's cell is water. The sky scan takes the water over a diver's head for a
        /// roof, which used to switch the whole system to the cave roster — the sea was emptiest when the player dived
        /// into it.</summary>
        private bool HeadInWater()
        {
            Vector3 eye = Camera.transform.position;
            return ClassifyCell(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z)) == FaunaCell.Water;
        }

        /// <summary>Samples the water cells round the player, evenly over the whole window (#4146: it used to keep the
        /// FIRST 48 of a fixed scan order, so in open water every school appeared 12–14 blocks to one side). Reservoir
        /// sampling: each water cell of the window ends up in the list with the same chance, at the same number of
        /// block lookups. Under water the window reaches further down and up.</summary>
        private void RefreshWaterCells(float dt)
        {
            _waterScanTimer -= dt;
            if (_waterScanTimer > 0f) return;
            _waterScanTimer = WaterScanInterval;

            _waterCells.Clear();
            var p = Game.PlayerPosition;
            int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y), pz = Mathf.FloorToInt(p.z);
            const int r = 14;
            int low = _underwater ? -10 : -6, high = _underwater ? 6 : 3;
            int seen = 0;
            for (int dx = -r; dx <= r; dx += 2)
            for (int dz = -r; dz <= r; dz += 2)
            for (int dy = low; dy <= high; dy += 2)
            {
                if (!IsWater(px + dx, py + dy, pz + dz))
                {
                    continue;
                }

                var cell = new Vector3Int(px + dx, py + dy, pz + dz);
                seen++;
                if (_waterCells.Count < MaxWaterCells)
                {
                    _waterCells.Add(cell);
                }
                else
                {
                    int slot = Random.Range(0, seen);
                    if (slot < MaxWaterCells) _waterCells[slot] = cell;
                }
            }
        }

        // --- spawning ---------------------------------------------------------------------------------------

        /// <summary>Seeds one aquatic critter or school at a random water cell in reach: the cell's zone, depth and
        /// light pick the roster. <paramref name="enclosed"/> = the player has no open sky overhead; a roof over the
        /// water itself then makes it a cave lake, which is dark at any hour.</summary>
        private bool SpawnWater(bool night, bool enclosed)
        {
            if (_waterCells.Count == 0) return false;
            var cell = _waterCells[Random.Range(0, _waterCells.Count)];
            if (!IsWater(cell.x, cell.y, cell.z)) return false; // drained since the scan

            var spot = FaunaColumns.ProbeWater(new WorldColumn(this, cell.x, cell.z), cell.y);
            bool dark = spot.Dark || (enclosed && RoofOver(cell.x, spot.SurfaceY, cell.z));
            MicroFaunaWater.Kinds(_habitat, spot.Zone, spot.Sea, dark, night, _roster);
            int kindIdx = PickHosted(_roster);
            if (kindIdx < 0) return false;

            var kind = MicroFauna.Kinds[kindIdx];
            switch (kind.Motion)
            {
                case CritterMotion.Skate: SpawnSkaters(kindIdx, kind, cell, spot.SurfaceY); break;
                case CritterMotion.BedCrawl: SpawnBedWalker(kindIdx, cell, spot.BedY); break;
                default: SpawnSwimmers(kindIdx, kind, cell); break;
            }

            return true;
        }

        /// <summary>A roof over a body of water — rock, a building — within 24 cells above its surface. Leaves are no
        /// roof: a forest pond is not a cave lake.</summary>
        private bool RoofOver(int wx, int surfaceY, int wz)
        {
            for (int y = surfaceY + 1; y <= surfaceY + 24; y++)
            {
                var id = Game.World.GetBlock(wx, y, wz);
                if (id.IsAir)
                {
                    continue;
                }

                var def = Game.Content.BlockById(id);
                if (def == null || def.Category != "flora")
                {
                    return true;
                }
            }

            return false;
        }

        private void SpawnSwimmers(int kindIdx, CritterKind kind, Vector3Int cell)
        {
            bool dense = kind.Spec.Dense; // krill: one large swarm
            int group = kind.Groups && Random.value < 0.8f ? ++_groupCounter : -1;
            int n = group < 0 ? 1 : dense ? Random.Range(9, 15) : Random.Range(4, 10);
            for (int i = 0; i < n && _alive.Count < MaxAlive; i++)
            {
                float jx = cell.x + 0.5f + Random.Range(-1.4f, 1.4f);
                float jz = cell.z + 0.5f + Random.Range(-1.4f, 1.4f);
                float jy = cell.y + 0.5f + Random.Range(-0.8f, 0.8f);
                if (!IsWater(Mathf.FloorToInt(jx), Mathf.FloorToInt(jy), Mathf.FloorToInt(jz))) { jx = cell.x + 0.5f; jz = cell.z + 0.5f; jy = cell.y + 0.5f; }
                Spawn(kindIdx, new Vector3(jx, jy, jz), group, cell.y + 0.5f);
            }
        }

        /// <summary>Pond striders on the water's surface: only where a member's own column is open water at that
        /// level.</summary>
        private void SpawnSkaters(int kindIdx, CritterKind kind, Vector3Int cell, int surfaceY)
        {
            int group = kind.Groups && Random.value < 0.7f ? ++_groupCounter : -1;
            int n = group >= 0 ? Random.Range(3, 7) : 1;
            for (int i = 0; i < n && _alive.Count < MaxAlive; i++)
            {
                float jx = cell.x + 0.5f + Random.Range(-1.4f, 1.4f);
                float jz = cell.z + 0.5f + Random.Range(-1.4f, 1.4f);
                if (!OpenWaterSurface(Mathf.FloorToInt(jx), surfaceY, Mathf.FloorToInt(jz)))
                {
                    continue;
                }

                Spawn(kindIdx, new Vector3(jx, surfaceY + SkateY, jz), group, surfaceY + SkateY);
            }
        }

        /// <summary>A crab, a shrimp or a starfish on the bed under the cell — nothing where no bed is in reach.</summary>
        private void SpawnBedWalker(int kindIdx, Vector3Int cell, int bedY)
        {
            if (bedY == int.MinValue)
            {
                return;
            }

            Spawn(kindIdx, new Vector3(cell.x + 0.5f, bedY + CrawlSurfaceY, cell.z + 0.5f), -1, bedY + 1f);
        }

        // --- motion -----------------------------------------------------------------------------------------

        private void MoveSwim(Critter c, float dt)
        {
            c.Phase += dt;
            c.FlapPhase += dt * 8f;
            Steer(c, dt, weave: 1.0f, cohesion: 0.9f, loose: c.Kind.Spec.Dense ? 1.2f : 2.5f); // schools cohere strongly

            Vector3 vel = Heading(c) * (c.Speed * Flee(c, dt));
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            c.BobPhase += dt * 1.6f;
            float ny = c.WorldPos.y + Mathf.Sin(c.BobPhase) * 0.12f * dt * 10f;

            if (IsWater(Mathf.FloorToInt(nx), Mathf.FloorToInt(ny), Mathf.FloorToInt(nz)))
            {
                c.WorldPos.x = nx; c.WorldPos.z = nz; c.WorldPos.y = ny;
                c.LastVelX = vel.x;
            }
            else
            {
                c.Heading += Mathf.PI * (0.7f + Random.value * 0.6f); // turn back into the water
                c.LastVelX = 0f;
            }
        }

        /// <summary>#4149: a swimmer close to the player turns away and speeds up — a school parts when the player swims
        /// into it. Returns the factor on its speed (1 when the player is not near).</summary>
        private float Flee(Critter c, float dt)
        {
            Vector3 sp = Game.ScenePos(c.WorldPos.x, c.WorldPos.y, c.WorldPos.z);
            Vector3 away = sp - (Game.PlayerPosition + (Vector3.up * 0.9f)); // from the middle of the player's body
            if (away.sqrMagnitude > MicroFaunaWater.FleeRadius * MicroFaunaWater.FleeRadius)
            {
                return 1f;
            }

            float want = Mathf.Atan2(away.z, away.x);
            c.Heading = Mathf.LerpAngle(c.Heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg, 6f * dt) * Mathf.Deg2Rad;
            return MicroFaunaWater.FleeSpeed;
        }

        /// <summary>#4149: the pond strider runs ON the water in short dashes — it turns at the bank, at a reed and at
        /// anything in its way, and follows the water when its level changes.</summary>
        private void MoveSkate(Critter c, float dt)
        {
            c.Phase += dt;
            int ix = Mathf.FloorToInt(c.WorldPos.x), iy = Mathf.FloorToInt(c.WorldPos.y), iz = Mathf.FloorToInt(c.WorldPos.z);
            FaunaCell own = ClassifyCell(ix, iy, iz);
            if (own == FaunaCell.Air && ClassifyCell(ix, iy - 1, iz) == FaunaCell.Water) c.WorldPos.y -= 1f;      // the water sank
            else if (own == FaunaCell.Water && ClassifyCell(ix, iy + 1, iz) == FaunaCell.Water) c.WorldPos.y += 1f; // the water rose

            if (c.PauseTimer > 0f)
            {
                c.PauseTimer -= dt;
                c.LastVelX = 0f;
                return; // resting on the surface film
            }

            Steer(c, dt, weave: 0.6f, cohesion: 0.3f);
            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            if (!OpenWaterSurface(Mathf.FloorToInt(nx), Mathf.FloorToInt(c.WorldPos.y), Mathf.FloorToInt(nz)))
            {
                c.Heading += Mathf.PI * (0.6f + Random.value * 0.5f);
                c.LastVelX = 0f;
                return;
            }

            c.WorldPos.x = nx;
            c.WorldPos.z = nz;
            c.LastVelX = vel.x;
            if (Random.value < 0.5f * dt) c.PauseTimer = Random.Range(0.3f, 1.2f);
        }

        /// <summary>Water with air right above it — a surface a strider can run on.</summary>
        private bool OpenWaterSurface(int wx, int wy, int wz)
            => ClassifyCell(wx, wy, wz) == FaunaCell.Water && ClassifyCell(wx, wy + 1, wz) == FaunaCell.Air;

        /// <summary>#4149: crabs, shrimps and starfish walk a floor — the bed under water, or the beach beside it. They
        /// climb one block, step down two, and turn at a cliff, a wall or another liquid.</summary>
        private void MoveBedCrawl(Critter c, float dt)
        {
            c.Phase += dt;
            if (c.PauseTimer > 0f)
            {
                c.PauseTimer -= dt;
                c.LastVelX = 0f;
                return;
            }

            Steer(c, dt, weave: 0.8f, cohesion: 0.25f);
            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            int standsOn = Mathf.RoundToInt(c.WorldPos.y - CrawlSurfaceY);
            int gy = FaunaColumns.BedY(new WorldColumn(this, Mathf.FloorToInt(nx), Mathf.FloorToInt(nz)), standsOn);
            if (gy == int.MinValue)
            {
                c.Heading += Mathf.PI * 0.6f;
                c.LastVelX = 0f;
                return;
            }

            c.WorldPos.x = nx;
            c.WorldPos.z = nz;
            c.WorldPos.y = Mathf.Lerp(c.WorldPos.y, gy + CrawlSurfaceY, 0.3f);
            c.LastVelX = vel.x;
            ForagingPause(c, dt);
        }

        /// <summary>#4149: a jellyfish — a stroke of its bell lifts it, then it sinks slowly; it drifts with a lazy
        /// heading and never pokes through the surface or into the bed.</summary>
        private void MovePulse(Critter c, float dt)
        {
            c.Phase += dt;
            c.BobPhase += dt * 1.5f;
            Steer(c, dt, weave: 0.3f, cohesion: 0.4f);

            // The upper half of the sine is the stroke; averaged over a cycle the lift and the sinking cancel out.
            float lift = (Mathf.Max(0f, Mathf.Sin(c.BobPhase)) * 0.44f) - 0.14f;
            int cx = Mathf.FloorToInt(c.WorldPos.x), cz = Mathf.FloorToInt(c.WorldPos.z);
            float ny = c.WorldPos.y + (lift * dt);
            bool bellWet = IsWater(cx, Mathf.FloorToInt(ny + JellyBell), cz);
            bool threadsWet = IsWater(cx, Mathf.FloorToInt(ny - JellyThreads), cz);
            if (!bellWet && threadsWet)
            {
                // At the surface (or under a ledge): sink, and start the next stroke only after the glide.
                ny = c.WorldPos.y - (0.14f * dt);
                if (Mathf.Sin(c.BobPhase) > 0f) c.BobPhase = Mathf.PI;
            }
            else if (bellWet && !threadsWet)
            {
                ny = c.WorldPos.y + (0.2f * dt); // on the bed: rise
            }
            else if (!bellWet)
            {
                ny = c.WorldPos.y; // water too shallow for it to move up or down: it stays at its height
            }

            c.WorldPos.y = ny;

            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + (vel.x * dt), nz = c.WorldPos.z + (vel.z * dt);
            int ix = Mathf.FloorToInt(nx), iz = Mathf.FloorToInt(nz);
            if (IsWater(ix, Mathf.FloorToInt(ny), iz) && IsWater(ix, Mathf.FloorToInt(ny + JellyBell), iz))
            {
                c.WorldPos.x = nx;
                c.WorldPos.z = nz;
                c.LastVelX = vel.x;
            }
            else
            {
                c.Heading += Mathf.PI * (0.5f + (Random.value * 0.5f)); // the bank, a rock or shallower water — turn
                c.LastVelX = 0f;
            }
        }

        /// <summary>How much water a jellyfish keeps over its middle (its bell) and under it (its trailing threads), in
        /// blocks — so neither pokes out of the water.</summary>
        private const float JellyBell = 0.45f;

        /// <summary>See <see cref="JellyBell"/>.</summary>
        private const float JellyThreads = 0.3f;
    }
}
