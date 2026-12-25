// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the species parade (<see cref="ParadeRun"/>) is photographed: one flat, dry, open spot near the player that
    /// every animal stands on in turn, and the camera that makes each of them equally large in the picture. Reads the
    /// streamed blocks only; it changes nothing in the world.
    /// </summary>
    internal sealed class ParadeStage
    {
        private const int NearestSpot = 6, FarthestSpot = 30; // blocks from the player: out of its own shadow, inside the streamed detail
        private const int SpotStep = 2;
        private const int FlatReach = 2; // the spot is a square of 5 × 5 blocks
        private const int SpotsTried = 40;
        private const float WantedSight = 24f; // a titan needs the camera about this far away

        /// <summary>How far the animal turns away from the camera: a three-quarter view shows its face and its side.</summary>
        private const float TurnedAway = 40f;

        private static readonly float[] Elevations = { 9f, 20f, 32f };

        private readonly GameBootstrap _game;
        private readonly PlayerCapture _capture;
        private readonly Vector3 _sun; // flat, toward the sun; zero when there is none
        private readonly float _aspect;
        private readonly Dictionary<(int X, int Z), Column> _columns = new Dictionary<(int X, int Z), Column>();

        private readonly struct Column
        {
            public readonly bool Dry, Plant;
            public readonly int Top;

            public Column(bool dry, bool plant, int top)
            {
                Dry = dry;
                Plant = plant;
                Top = top;
            }
        }

        public ParadeStage(GameBootstrap game, PlayerCapture capture, Vector3? sun, float aspect)
        {
            _game = game;
            _capture = capture;
            _aspect = aspect;
            var flat = sun is Vector3 s ? new Vector3(s.x, 0f, s.z) : Vector3.zero;
            _sun = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.zero;
        }

        /// <summary>The middle of the stage, on the ground.</summary>
        public Vector3 Spot { get; private set; }

        /// <summary>Looks for the stage round the player; false when no flat, dry, open place is near — then it is the
        /// ground in front of the player, whatever that is.</summary>
        public bool Find(Vector3 eye, Vector3 forward)
        {
            var spots = new List<(float Score, Vector3 At)>();
            int px = Mathf.FloorToInt(eye.x), pz = Mathf.FloorToInt(eye.z), py = Mathf.FloorToInt(eye.y);
            for (int dx = -FarthestSpot; dx <= FarthestSpot; dx += SpotStep)
            {
                for (int dz = -FarthestSpot; dz <= FarthestSpot; dz += SpotStep)
                {
                    float away = Mathf.Sqrt((dx * dx) + (dz * dz));
                    if (away >= NearestSpot && away <= FarthestSpot && TryFlat(px + dx, pz + dz, py, out float score, out int top))
                    {
                        spots.Add((score - (away * 0.05f), new Vector3(px + dx + 0.5f, top, pz + dz + 0.5f)));
                    }
                }
            }

            spots.Sort((a, b) => b.Score.CompareTo(a.Score));
            float best = float.NegativeInfinity;
            for (int i = 0; i < spots.Count && i < SpotsTried; i++)
            {
                float score = spots[i].Score + OpenView(spots[i].At);
                if (score > best)
                {
                    best = score;
                    Spot = spots[i].At;
                }
            }

            if (best > float.NegativeInfinity)
            {
                return true;
            }

            var ahead = eye + (new Vector3(forward.x, 0f, forward.z).normalized * NearestSpot);
            Spot = Ground(ahead, 30f, out float y) ? new Vector3(ahead.x, y, ahead.z) : ahead + (Vector3.down * 1.6f);
            return false;
        }

        /// <summary>The ground under a foot (<see cref="CreatureFeet.GroundProbe"/>), as the creature view probes it.</summary>
        public bool Ground(Vector3 scenePos, float maxDrop, out float groundY)
        {
            int from = Mathf.FloorToInt(scenePos.y + 1.1f);
            var column = Read(Mathf.FloorToInt(scenePos.x), Mathf.FloorToInt(scenePos.z), from, Mathf.CeilToInt(Mathf.Max(0.5f, maxDrop)) + 2);
            groundY = column.Dry ? column.Top : scenePos.y;
            return column.Dry;
        }

        /// <summary>
        /// The camera for an animal whose parts reach the corners <paramref name="body"/> (about its root, looking along +Z),
        /// so that it takes <paramref name="fill"/> of the picture's height, and the <paramref name="yaw"/> that turns it
        /// three-quarters toward the lens. Of sixteen directions the one with a free line, light on the animal and land behind
        /// it wins.
        /// </summary>
        public void Aim(IReadOnlyList<Vector3> body, float fieldOfView, float fill, out Vector3 position, out Quaternion rotation, out float yaw)
        {
            float best = float.NegativeInfinity;
            float tanHalf = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            var box = new Bounds(body[0], Vector3.zero);
            foreach (var point in body)
            {
                box.Encapsulate(point);
            }

            float half = box.extents.magnitude;
            position = Spot + (Vector3.back * 4f) + Vector3.up;
            rotation = Quaternion.identity;
            yaw = 0f;
            for (int i = 0; i < 16; i++)
            {
                float around = i * 22.5f;
                float turned = around + TurnedAway;
                var corners = Turned(body, turned);
                var centre = Spot + (Quaternion.Euler(0f, turned, 0f) * box.center);
                foreach (float elevation in Elevations)
                {
                    var toCamera = Quaternion.Euler(-elevation, around, 0f) * Vector3.forward;
                    float distance = Distance(corners, centre, half, toCamera, tanHalf, fill);
                    var at = centre + (toCamera * distance);
                    if (!_capture.IsCaptureCellOpen(at))
                    {
                        continue;
                    }

                    float clear = _capture.CaptureSightDistance(at, -toCamera, distance);
                    float behind = _capture.CaptureSightDistance(centre - (toCamera * half), new Vector3(-toCamera.x, 0f, -toCamera.z), 60f);
                    float score = (Mathf.Log(1f + behind) * 1.5f) + Light(toCamera) - (elevation * 0.12f)
                                  - (clear < distance - half ? 20f : 0f);
                    if (score > best)
                    {
                        best = score;
                        position = at;
                        rotation = Quaternion.LookRotation(-toCamera, Vector3.up);
                        yaw = turned;
                    }
                }
            }
        }

        /// <summary>The sun beside or behind the camera is good, in front of it bad.</summary>
        private float Light(Vector3 toCamera)
        {
            float with = Vector3.Dot(new Vector3(toCamera.x, 0f, toCamera.z).normalized, _sun);
            return with < -0.5f ? -8f : with > 0f ? 3f : 0f;
        }

        private Vector3[] Turned(IReadOnlyList<Vector3> body, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var corners = new Vector3[body.Count];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = Spot + (turn * body[i]);
            }

            return corners;
        }

        /// <summary>How far away the camera must stand for the corners to take <paramref name="fill"/> of the height, and no
        /// more than 85 % of the width.</summary>
        private float Distance(Vector3[] corners, Vector3 centre, float half, Vector3 toCamera, float tanHalf, float fill)
        {
            var view = Quaternion.LookRotation(-toCamera, Vector3.up);
            Vector3 right = view * Vector3.right, up = view * Vector3.up;
            float distance = half * 4f;
            for (int step = 0; step < 8; step++)
            {
                float top = float.MinValue, bottom = float.MaxValue, side = 0f;
                foreach (var corner in corners)
                {
                    var from = corner - (centre + (toCamera * distance));
                    float depth = Mathf.Max(0.05f, Vector3.Dot(from, -toCamera)) * tanHalf;
                    float y = Vector3.Dot(from, up) / depth;
                    top = Mathf.Max(top, y);
                    bottom = Mathf.Min(bottom, y);
                    side = Mathf.Max(side, Mathf.Abs(Vector3.Dot(from, right)) / (depth * _aspect));
                }

                distance = Mathf.Clamp(distance * Mathf.Max((top - bottom) * 0.5f / fill, side / 0.85f), 0.5f, 60f);
            }

            return distance;
        }

        /// <summary>How well the stage is seen from around: the best of eight directions by its free length and its light.</summary>
        private float OpenView(Vector3 spot)
        {
            float best = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var toCamera = Quaternion.Euler(-Elevations[0], i * 45f, 0f) * Vector3.forward;
                float free = _capture.CaptureSightDistance(spot + (Vector3.up * 1.2f), toCamera, WantedSight);
                best = Mathf.Max(best, (free / WantedSight * 8f) + Light(toCamera));
            }

            return best;
        }

        /// <summary>True for a column whose surroundings are dry and level enough for four feet; plants on it and steps
        /// beside it cost points.</summary>
        private bool TryFlat(int x, int z, int eyeY, out float score, out int top)
        {
            score = 0f;
            top = 0;
            var middle = Top(x, z, eyeY);
            if (!middle.Dry || middle.Plant)
            {
                return false;
            }

            top = middle.Top;
            for (int dx = -FlatReach; dx <= FlatReach; dx++)
            {
                for (int dz = -FlatReach; dz <= FlatReach; dz++)
                {
                    var column = Top(x + dx, z + dz, eyeY);
                    if (!column.Dry || Mathf.Abs(column.Top - top) > 1)
                    {
                        return false;
                    }

                    score -= (column.Top != top ? 1.5f : 0f) + (column.Plant ? 0.5f : 0f);
                }
            }

            return true;
        }

        private Column Top(int x, int z, int eyeY)
        {
            if (!_columns.TryGetValue((x, z), out var column))
            {
                column = Read(x, z, eyeY + 14, 34);
                _columns[(x, z)] = column;
            }

            return column;
        }

        /// <summary>The first solid block down a column. Water, lava, a tree crown and a parked ship on the way make it no
        /// place to stand; small plants are noted. Cells that are not streamed yet count as air.</summary>
        private Column Read(int x, int z, int from, int depth)
        {
            bool plant = false;
            for (int y = from; y >= from - depth; y--)
            {
                if (_game.World == null || !_game.World.TryGetBlock(x, y, z, out var id) || id.IsAir)
                {
                    continue;
                }

                var def = _game.Content.BlockById(id);
                string key = def?.Key ?? string.Empty;
                if (key == "water" || key == "lava" || TreeFoliage.IsKey(key) || _game.LandedShipBodyAt(x, y, z))
                {
                    return default;
                }

                if (def == null || !def.Solid || key.StartsWith("flora_", System.StringComparison.Ordinal))
                {
                    plant = true;
                    continue;
                }

                return new Column(true, plant, y + 1);
            }

            return default;
        }
    }
}
