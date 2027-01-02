// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The rocks of the flight view: a weapon aims at and reaches to a rock's surface and its beam ends there (#4921, the same
    /// <see cref="RockAim"/> the server measures with), and the far rocks of an asteroid field are coarse skins
    /// (#4922, <see cref="RockViewRules"/>).
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>Far skins made per frame: each is a fraction of a millisecond, and a field has up to 120.</summary>
        private const int RockSkinsPerFrame = 4;

        private const float FieldRoom = 40f; // flight room kept beyond the farthest rock of a field

        private bool TryRock(string id, out VoxStruct rock)
            => _structs.TryGetValue(id ?? string.Empty, out rock) && rock.Kind == "asteroid" && rock.Cells != null && rock.Cells.Count > 0;

        /// <summary>A point of the flight space in a rock's own grid. A rock never turns.</summary>
        private static Vector3f InRock(VoxStruct rock, Vector3 at)
        {
            Vector3 p = at - rock.Pos + rock.Centre;
            return new Vector3f(p.x, p.y, p.z);
        }

        /// <summary>How far it is to what a weapon has to reach: the surface of a rock, the middle of everything else. Only to
        /// compare with <paramref name="range"/>: a rock beyond it is not measured exactly (<see cref="RockAim.Distance"/>).</summary>
        internal float WeaponDistance(string id, Vector3 from, float toMiddle, float range)
        {
            return TryRock(id, out var rock)
                ? RockAim.Distance(rock.Cells, new Vector3f(rock.Centre.x, rock.Centre.y, rock.Centre.z), rock.Half.magnitude, InRock(rock, from), range, toMiddle)
                : toMiddle;
        }

        /// <summary>Where the autopilot can go when it is sent into a rock: right beside it.</summary>
        private Vector3 BesideRocks(Vector3 from, Vector3 target)
        {
            var goal = ToNumerics(target);
            foreach (var vs in _structs.Values)
            {
                if (vs.Kind == "asteroid")
                {
                    goal = RockCourse.Reachable(ToNumerics(from), goal, ToNumerics(vs.Pos), vs.Half.magnitude);
                }
            }

            return new Vector3(goal.X, goal.Y, goal.Z);
        }

        /// <summary>The point the autopilot steers at: round the next rock on its course, if there is one.</summary>
        private Vector3 RoundRocks(Vector3 from, Vector3 target)
        {
            var course = new RockCourse(ToNumerics(from), ToNumerics(target));
            foreach (var vs in _structs.Values)
            {
                if (vs.Kind == "asteroid")
                {
                    course.Look(ToNumerics(vs.Pos), vs.Half.magnitude);
                }
            }

            var point = course.Point;
            return new Vector3(point.X, point.Y, point.Z);
        }

        /// <summary>Whether the nose points at a block of this rock, and how far away it is.</summary>
        private bool NoseMeetsRock(string id, Vector3 from, Vector3 fwd, float range, out float at)
        {
            at = 0f;
            if (!TryRock(id, out var rock))
            {
                return false;
            }

            var eye = InRock(rock, from);
            if (!RockAim.TryRay(rock.Cells, eye, new Vector3f(fwd.x, fwd.y, fwd.z), range, out _, out var point))
            {
                return false;
            }

            at = Mathf.Sqrt(point.DistanceSquared(eye));
            return true;
        }

        /// <summary>Where the own shot ends on a rock (world space).</summary>
        private bool RockShotEnd(string id, out Vector3 world)
        {
            world = default;
            if (_ship == null || !TryRock(id, out var rock))
            {
                return false;
            }

            Vector3 fwd = _ship.transform.localRotation * Vector3.forward;
            if (!RockAim.TryHit(rock.Cells, new Vector3f(rock.Centre.x, rock.Centre.y, rock.Centre.z), InRock(rock, _ship.transform.localPosition),
                new Vector3f(fwd.x, fwd.y, fwd.z), out _, out var point))
            {
                return false;
            }

            world = _root.transform.TransformPoint(new Vector3(point.X, point.Y, point.Z) - rock.Centre + rock.Pos);
            return true;
        }

        // ---------------------------------------------------------------- near and far

        /// <summary>Whether a structure is a rock of an asteroid field — those are seen across the whole field.</summary>
        private static bool IsFieldRock(VoxStruct vs) => vs.Id.StartsWith(AsteroidFieldRules.RockIdPrefix, System.StringComparison.Ordinal);

        /// <summary>How far out the flight has to reach for this body: past every rock of a field, or 0.</summary>
        private static float FieldRockReach(VoxStruct vs) => IsFieldRock(vs) ? vs.Pos.magnitude + FieldRoom : 0f;

        /// <summary>How big a rock looks to the target brackets: its blocks, at least <paramref name="least"/>.</summary>
        internal float RockRadius(string id, float least)
            => TryRock(id, out var rock) ? Mathf.Max(least, Mathf.Max(rock.Half.x, Mathf.Max(rock.Half.y, rock.Half.z))) : least;

        /// <summary>Whether a voxel body that is no station is drawn at this distance, and for a field's rock whether with its
        /// blocks or as its skin.</summary>
        private bool BodyInView(VoxStruct vs, float distance)
        {
            int tier = (int)FxKit.Preset;
            float blocks = RockViewRules.BlocksWithin(tier, Application.platform == RuntimePlatform.WebGLPlayer);
            float extent = 2f * Mathf.Max(vs.Half.x, Mathf.Max(vs.Half.y, vs.Half.z));
            if (!IsFieldRock(vs) || !RockViewRules.HasSkin(tier, extent))
            {
                if (vs.Far)
                {
                    // The preset went down to one where this rock has no skin: it is drawn with its blocks again, or not at all.
                    vs.Far = false;
                    vs.MeshDirty = true;
                    DropHullLod(vs);
                }

                return distance <= blocks;
            }

            bool far = distance > blocks + (vs.Far ? 0f : RockViewRules.Hysteresis);
            if (far != vs.Far)
            {
                vs.Far = far;
                vs.MeshDirty = true;
                vs.Building = !far; // the skin stays until the blocks are there
                if (far)
                {
                    DropStructChunks(vs);
                }
            }

            return distance <= RockViewRules.SkinRange;
        }

        /// <summary>Shows a field rock's skin while it is far or its blocks are still being built.</summary>
        private void UpdateRockSkin(VoxStruct vs, ref int made)
        {
            bool show = vs.Far || (vs.Building && vs.Lod != null);
            if (vs.Far && (vs.Lod == null || vs.SkinStale) && made < RockSkinsPerFrame)
            {
                made++;
                vs.SkinStale = false;
                DropHullLod(vs);
                CreateRockSkin(vs);
            }

            if (vs.Lod != null && vs.Lod.activeSelf != show)
            {
                vs.Lod.SetActive(show);
            }
        }

        private void CreateRockSkin(VoxStruct vs)
        {
            int n = vs.Cells.Count;
            int[] xs = new int[n], ys = new int[n], zs = new int[n];
            var blocks = new ushort[n];
            int i = 0;
            foreach (var kv in vs.Cells)
            {
                xs[i] = kv.Key.X;
                ys[i] = kv.Key.Y;
                zs[i] = kv.Key.Z;
                blocks[i++] = kv.Value.Value;
            }

            var skin = HullSilhouette.Build(xs, ys, zs, blocks, null, RockViewRules.SkinStep);
            if (skin.Mesh.VertexCount == 0)
            {
                return;
            }

            // The skin is as wide as whole cells: its far side may stand out by one block, half of it on each side here.
            var palette = HullLodPalette(skin.Model).Select(ShaderColor.Srgb).ToArray();
            vs.LodMesh = SkinMesh(skin, vs.Id, Vector3.zero, palette);
            AddSkinObject(vs, new Vector3(skin.MinX, skin.MinY, skin.MinZ) - vs.Centre);
        }
    }
}
