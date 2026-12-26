// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The micro-fauna's motion on the land and in the air — airborne flutter, surface crawl (height-following),
    /// ceiling cling, parabolic hops and slow balloon drift — the shared wander steering, and the rendering of a critter
    /// (a body that points where it moves, or a camera-facing sprite). The water's motion models are in the Water part.</summary>
    public sealed partial class MicroFaunaView
    {
        private void MoveAndRender(float dt)
        {
            ComputeGroupCentroids();

            Vector3 camPos = Camera.transform.position;
            Vector3 camUp = Camera.transform.up;
            Vector3 camRight = Camera.transform.right;
            CritterGlows.Begin(camPos, Game.ExposedToSky || _underwater);

            foreach (var c in _alive)
            {
                if (c.HiveBound)
                {
                    MoveHive(c, dt); // #4271: round its beehive (the Hives part)
                    Render(c, dt, camPos, camUp, camRight);
                    continue;
                }

                switch (c.Kind.Motion)
                {
                    case CritterMotion.Fly: MoveFly(c, dt); break;
                    case CritterMotion.Crawl: MoveCrawl(c, dt); break;
                    case CritterMotion.Swim: MoveSwim(c, dt); break;
                    case CritterMotion.Cling: MoveCling(c, dt); break;
                    case CritterMotion.Hop: MoveHop(c, dt); break;
                    case CritterMotion.Drift: MoveDrift(c, dt); break;
                    case CritterMotion.Skate: MoveSkate(c, dt); break;
                    case CritterMotion.BedCrawl: MoveBedCrawl(c, dt); break;
                    case CritterMotion.Pulse: MovePulse(c, dt); break;
                }

                Render(c, dt, camPos, camUp, camRight);
            }

            CritterGlows.Draw();
        }

        private void MoveFly(Critter c, float dt)
        {
            c.Phase += dt;
            c.FlapPhase += dt * 18f;
            // #4148: a cloud of gnats holds together much more tightly than a loose flight of butterflies.
            bool dense = c.Kind.Spec.Dense;
            Steer(c, dt, weave: 1.4f, cohesion: dense ? 2.4f : 0.6f, loose: dense ? 0.9f : 2.5f);

            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            if (IsBlockingAt(nx, c.WorldPos.y, nz))
            {
                c.Heading += Mathf.PI * (0.6f + Random.value * 0.5f); // a wall — veer off (#855)
                c.LastVelX = 0f;
                return;
            }

            c.WorldPos.x = nx;
            c.WorldPos.z = nz;

            // Gentle altitude wave around a ground-relative cruising height; low gravity exaggerates the
            // bob so flight on light worlds reads floatier.
            c.BobPhase += dt * 2.2f;
            int gy = GroundTopY(Mathf.FloorToInt(c.WorldPos.x), Mathf.FloorToInt(c.WorldPos.z));
            if (gy != int.MinValue) c.BaseY = Mathf.Lerp(c.BaseY, gy + 2.0f, 0.04f);
            float ny = c.BaseY + Mathf.Sin(c.BobPhase) * 0.45f * LowGravityScale();
            if (!IsBlockingAt(c.WorldPos.x, ny, c.WorldPos.z)) c.WorldPos.y = ny; // don't bob into a ceiling
            c.LastVelX = vel.x;
        }

        private void MoveHop(Critter c, float dt)
        {
            c.Phase += dt;
            if (c.Airborne)
            {
                HopFlight(c, dt);
                return;
            }

            c.LastVelX = 0f;
            if (c.PauseTimer > 0f)
            {
                c.PauseTimer -= dt;
                return; // sitting between hops
            }

            // Launch the next hop — low gravity worlds get long, floaty arcs for free.
            c.Heading += Random.Range(-0.8f, 0.8f);
            c.VertVel = Random.Range(2.2f, 3.4f);
            c.Airborne = true;
        }

        /// <summary>A hopper in the air: its arc under the world's gravity, until it comes down on a floor.</summary>
        private void HopFlight(Critter c, float dt)
        {
            float g = 14f * Mathf.Max(0.3f, Game.Environment?.GravityFactor ?? 1f);
            Vector3 vel = Heading(c) * (c.Speed * 2f);
            float hx = c.WorldPos.x + vel.x * dt, hz = c.WorldPos.z + vel.z * dt;
            float hy = c.WorldPos.y + c.VertVel * dt;
            bool turned = false;
            if (IsBlockingAt(hx, hy, hz))
            {
                // Hopped into a wall (#855): drop straight down here and turn around for the next hop.
                c.Heading += Mathf.PI;
                hx = c.WorldPos.x;
                hz = c.WorldPos.z;
                c.VertVel = Mathf.Min(c.VertVel, 0f);
                hy = c.WorldPos.y;
                turned = true;
            }

            int gy = FloorTopY(Mathf.FloorToInt(hx), Mathf.FloorToInt(hz));
            if (gy == int.MinValue && !turned)
            {
                // Hopping off a ledge, or (#2581) out over water, lava, oil or gas, which is no floor: turn
                // round for the next hop and come down on the column it took off from instead of carrying
                // on — the arc used to land ON the liquid's surface, and a bare bounce-back would have it
                // sit in mid-air over the edge.
                c.Heading += Mathf.PI;
                hx = c.WorldPos.x;
                hz = c.WorldPos.z;
                gy = FloorTopY(Mathf.FloorToInt(hx), Mathf.FloorToInt(hz));
            }

            if (gy == int.MinValue)
            {
                gy = Mathf.FloorToInt(hy); // no floor in reach here either (e.g. it left the scan window) — settle where it is
            }

            c.WorldPos.x = hx;
            c.WorldPos.z = hz;
            c.WorldPos.y = hy;
            c.VertVel -= g * dt;
            c.LastVelX = vel.x;

            if (c.VertVel < 0f && c.WorldPos.y <= gy + CrawlSurfaceY)
            {
                c.WorldPos.y = gy + CrawlSurfaceY;
                c.Airborne = false;
                c.PauseTimer = Random.Range(0.4f, 1.8f);
            }
        }

        private void MoveDrift(Critter c, float dt)
        {
            c.Phase += dt;
            c.BobPhase += dt * 0.9f;
            Steer(c, dt, weave: 0.5f, cohesion: 0.3f);

            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            if (IsBlockingAt(nx, c.WorldPos.y, nz))
            {
                c.Heading += Mathf.PI * (0.6f + Random.value * 0.5f); // drifted into a wall — bounce off (#855)
                c.LastVelX = 0f;
                return;
            }

            c.WorldPos.x = nx;
            c.WorldPos.z = nz;

            // A slow balloon bob around a lazily ground-following cruise height.
            int gy = GroundTopY(Mathf.FloorToInt(c.WorldPos.x), Mathf.FloorToInt(c.WorldPos.z));
            if (gy != int.MinValue) c.BaseY = Mathf.Lerp(c.BaseY, gy + 2.2f, 0.02f);
            float ny = c.BaseY + Mathf.Sin(c.BobPhase) * 0.9f * LowGravityScale();
            if (!IsBlockingAt(c.WorldPos.x, ny, c.WorldPos.z)) c.WorldPos.y = ny; // don't bob into a ceiling
            c.LastVelX = vel.x;
        }

        private void MoveCrawl(Critter c, float dt)
        {
            c.Phase += dt;
            if (c.PauseTimer > 0f)
            {
                c.PauseTimer -= dt;
                c.LastVelX = 0f;
                return; // foraging pause
            }

            Steer(c, dt, weave: 0.8f, cohesion: 0.25f);
            Vector3 vel = Heading(c) * c.Speed;
            float nx = c.WorldPos.x + vel.x * dt, nz = c.WorldPos.z + vel.z * dt;
            // #2581: a real floor only — water, lava, oil and the gas sea are no ground, so a crawler turns
            // round at a deck's or island's edge and at the shore instead of walking out across the surface.
            int gy = FloorTopY(Mathf.FloorToInt(nx), Mathf.FloorToInt(nz));
            // The height delta alone let a crawler walk into anything a block tall (#855) — and inside a room
            // FloorTopY reports the ROOF, not the floor. So the cell it would occupy has to be free as well.
            if (gy == int.MinValue || Mathf.Abs((gy + CrawlSurfaceY) - c.WorldPos.y) > 1.6f
                || IsBlockingAt(nx, c.WorldPos.y, nz) || IsBlockingAt(nx, c.WorldPos.y + 0.5f, nz))
            {
                c.Heading += Mathf.PI * 0.6f; // a ledge / wall / shore — turn away
                c.LastVelX = 0f;
                return;
            }

            c.WorldPos.x = nx; c.WorldPos.z = nz;
            c.WorldPos.y = Mathf.Lerp(c.WorldPos.y, gy + CrawlSurfaceY, 0.3f);
            c.LastVelX = vel.x;
            ForagingPause(c, dt);
        }

        /// <summary>A walker on the ground stops now and then to forage.</summary>
        private static void ForagingPause(Critter c, float dt)
        {
            c.RepathTimer -= dt;
            if (c.RepathTimer <= 0f)
            {
                c.RepathTimer = Random.Range(1.2f, 3.5f);
                if (Random.value < 0.35f) c.PauseTimer = Random.Range(0.6f, 2.2f);
            }
        }

        private void MoveCling(Critter c, float dt)
        {
            // Glow-worms barely move; they sway a hair and pulse their glow.
            c.Phase += dt;
            c.BobPhase += dt * 1.1f;
            c.WorldPos.x += Mathf.Sin(c.Phase * 0.7f) * 0.03f * dt;
            c.LastVelX = 0f;
        }

        /// <summary>Shared wander steering: random heading drift, a sine weave, and (for grouped critters) a pull
        /// toward the swarm/school centroid once a member strays further than <paramref name="loose"/> blocks from it,
        /// plus a soft turn back toward the player when straying too far.</summary>
        private void Steer(Critter c, float dt, float weave, float cohesion, float loose = 2.5f)
        {
            c.RepathTimer -= dt;
            if (c.RepathTimer <= 0f)
            {
                c.RepathTimer = Random.Range(0.8f, 2.6f);
                c.Heading += Random.Range(-0.9f, 0.9f);
            }

            c.Heading += Mathf.Sin(c.Phase * 2.3f) * weave * dt;

            if (c.Group >= 0 && cohesion > 0f && _groupCentroid.TryGetValue(c.Group, out var centroid))
            {
                Vector3 to = centroid - c.WorldPos;
                float d = new Vector2(to.x, to.z).magnitude;
                if (d > loose)
                {
                    float want = Mathf.Atan2(to.z, to.x);
                    c.Heading = Mathf.LerpAngle(c.Heading * Mathf.Rad2Deg, want * Mathf.Rad2Deg, cohesion * dt) * Mathf.Deg2Rad;
                }
            }

            // Keep the cloud near the player so it doesn't all drift off and despawn.
            Vector3 sp = Game.ScenePos(c.WorldPos.x, c.WorldPos.y, c.WorldPos.z);
            float dx = sp.x - Game.PlayerPosition.x, dz = sp.z - Game.PlayerPosition.z;
            if (dx * dx + dz * dz > (CullRadius - 4f) * (CullRadius - 4f))
            {
                float home = Mathf.Atan2(-dz, -dx);
                c.Heading = Mathf.LerpAngle(c.Heading * Mathf.Rad2Deg, home * Mathf.Rad2Deg, 2f * dt) * Mathf.Deg2Rad;
            }
        }

        private static Vector3 Heading(Critter c) => new(Mathf.Cos(c.Heading), 0f, Mathf.Sin(c.Heading));

        private void Render(Critter c, float dt, Vector3 camPos, Vector3 camUp, Vector3 camRight)
        {
            Vector3 sp = Game.ScenePos(c.WorldPos.x, c.WorldPos.y, c.WorldPos.z);
            if (c.Fine != null)
            {
                c.Fine.Pose(c.Go.transform, sp, c.WorldPos, c.Heading, c.Airborne, CrawlSurfaceY - 1f, dt);
                return;
            }

            c.Go.transform.position = sp;
            if (c.Body)
            {
                // A body points the way it moves (its heading turns smoothly, so does the body) and keeps its
                // own size; its wings and tail move in the shader.
                c.Go.transform.rotation = Quaternion.LookRotation(Heading(c), Vector3.up);
                float bodySize = c.Kind.Size * 2f * c.SizeScale * CritterBodies.Scale;
                c.Go.transform.localScale = new Vector3(bodySize, bodySize, bodySize);
                if (c.Kind.Motion is CritterMotion.Crawl or CritterMotion.Hop or CritterMotion.BedCrawl or CritterMotion.Skate)
                {
                    // A walker's place is the middle of its sprite, 12 cm over the ground (or the water it runs on); a
                    // body stands on its legs (they end 0.14 of its size under its middle).
                    c.Go.transform.position = sp + (Vector3.up * ((0.14f * bodySize) - (CrawlSurfaceY - 1f)));
                }

                return;
            }

            c.Go.transform.rotation = Quaternion.LookRotation(sp - camPos, camUp);

            float size = c.Kind.Size * 2f * c.SizeScale;
            float flap = 1f;
            if (c.Kind.Motion == CritterMotion.Fly) flap = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(c.FlapPhase));
            else if (c.Kind.Motion == CritterMotion.Swim) flap = 0.85f + 0.15f * Mathf.Sin(c.FlapPhase);
            else if (c.Kind.Motion is CritterMotion.Drift or CritterMotion.Pulse) flap = 0.92f + 0.08f * Mathf.Sin(c.BobPhase * 2f);

            // Glow kinds pulse their scale so the light reads as a soft blink.
            float pulse = c.Kind.Glow ? 0.7f + 0.3f * Mathf.Sin(c.Phase * (c.Kind.Motion == CritterMotion.Cling ? 1.6f : 4f)) : 1f;

            // Face travel direction on screen by flipping horizontally.
            if (Mathf.Abs(c.LastVelX) > 0.01f)
            {
                Vector3 velScene = new(c.LastVelX, 0f, 0f);
                c.FacingSign = Vector3.Dot(velScene, camRight) >= 0f ? 1f : -1f;
            }

            c.Go.transform.localScale = new Vector3(size * flap * pulse * c.FacingSign, size * pulse, 1f);
        }

        private void ComputeGroupCentroids()
        {
            _groupSum.Clear();
            _groupCount.Clear();
            _groupCentroid.Clear();
            foreach (var c in _alive)
            {
                if (c.Group < 0) continue;
                _groupSum.TryGetValue(c.Group, out var s);
                _groupSum[c.Group] = s + c.WorldPos;
                _groupCount.TryGetValue(c.Group, out int n);
                _groupCount[c.Group] = n + 1;
            }

            foreach (var kv in _groupSum)
            {
                _groupCentroid[kv.Key] = kv.Value / Mathf.Max(1, _groupCount[kv.Key]);
            }
        }
    }
}
