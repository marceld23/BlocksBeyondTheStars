// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Draws a held model with one mesh per material instead of one renderer per part (<see cref="HeldItem.Build"/>). Every
    /// part keeps its own "Part" transform — the hand's grip, the muzzle and the moving parts (<see cref="HeldSpin"/>) read
    /// and turn those — but parts that share a material and move together are one mesh, hung under the first of them, so it
    /// turns with it. A drill's bit never shares a mesh with its housing.
    /// <para>
    /// A held model is built again on every quick-bar switch, for every player in sight: the merged meshes are kept by
    /// their parts' shapes and shared; an unused one goes once <see cref="KeepIdle"/> are kept.
    /// </para>
    /// </summary>
    public static class HeldItemMerge
    {
        /// <summary>One merged mesh, its sharp twin for the far stage (<see cref="RoundLod"/>) and the parts that show it.</summary>
        private sealed class Shared
        {
            public ulong Key;
            public Mesh Round, Sharp;
            public float Share;
            public readonly List<MeshFilter> ShownBy = new List<MeshFilter>();
        }

        /// <summary>From this many merged meshes on, those that nobody holds go (<see cref="DropIdle"/>).</summary>
        private const int KeepIdle = 64;

        /// <summary>A drill made of more parts than this shows the short model on the low tiers (<see cref="ForTier"/>).</summary>
        private const int ShortDrillOver = 6;

        private static readonly Dictionary<ulong, Shared> Cache = new Dictionary<ulong, Shared>();
        private static readonly List<Vector3> Verts = new List<Vector3>(), Norms = new List<Vector3>(), Read = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>(), ReadUvs = new List<Vector2>();
        private static readonly List<int> Tris = new List<int>(), ReadTris = new List<int>();

        /// <summary>True where a drill shows all its parts (<see cref="ForTier"/>): a desktop from Medium up.</summary>
        public static bool DetailedDrills => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The parts a held model shows on this device: as given on a desktop from Medium up. On Low, Potato, in the
        /// browser and on a phone or tablet a drill of many parts is the kind's three boxes in its own colours and materials
        /// (housing, bit, grip). A player's own look (<paramref name="ownLook"/>) is never shortened.</summary>
        public static List<HeldItemShapes.Part> ForTier(HeldItem.Kind kind, bool ownLook, List<HeldItemShapes.Part> shapes)
        {
            if (DetailedDrills || ownLook || kind != HeldItem.Kind.Drill || shapes.Count <= ShortDrillOver)
            {
                return shapes;
            }

            var bit = HeldDrillBit.SpinParts(shapes);
            int body = -1, tip = -1, grip = -1;
            for (int i = 0; i < shapes.Count; i++)
            {
                if (bit.Contains(i))
                {
                    tip = tip < 0 || Volume(shapes[i]) > Volume(shapes[tip]) ? i : tip;
                    continue;
                }

                body = body < 0 || Volume(shapes[i]) > Volume(shapes[body]) ? i : body;
                grip = grip < 0 || shapes[i].Position.Y < shapes[grip].Position.Y ? i : grip;
            }

            var plain = tip >= 0 && body >= 0 ? HeldItemShapes.Parts(kind.ToString(), shapes[tip].Color) : null;
            return plain == null || plain.Count != 3 // the kind's housing, bit and grip, in this order
                ? shapes
                : new List<HeldItemShapes.Part> { Dressed(plain[0], shapes[body]), Dressed(plain[1], shapes[tip]), Dressed(plain[2], shapes[grip]) };
        }

        /// <summary>Builds the parts <paramref name="shapes"/> of a held model of <paramref name="kind"/> under
        /// <paramref name="holder"/>.</summary>
        public static void Build(Transform holder, HeldItem.Kind kind, IReadOnlyList<HeldItemShapes.Part> shapes)
        {
            var bit = kind == HeldItem.Kind.Drill ? HeldDrillBit.SpinParts(shapes) : null;
            var groups = new List<List<int>>();
            var groupOf = new Dictionary<(Material Of, bool Turns), List<int>>();
            var alone = new bool[shapes.Count];
            for (int i = 0; i < shapes.Count; i++)
            {
                var size = shapes[i].Size;
                if (size.X <= 0f || size.Y <= 0f || size.Z <= 0f)
                {
                    alone[i] = true; // no inverse scale to hang a merged mesh on
                    continue;
                }

                var key = (MaterialOf(shapes[i]), bit != null && bit.Contains(i));
                if (!groupOf.TryGetValue(key, out var group))
                {
                    groupOf[key] = group = new List<int>();
                    groups.Add(group);
                }

                group.Add(i);
            }

            foreach (var group in groups)
            {
                alone[group[0]] = group.Count == 1;
            }

            var nodes = new Transform[shapes.Count];
            for (int i = 0; i < shapes.Count; i++)
            {
                nodes[i] = alone[i] ? HeldItem.PartCube(holder, shapes[i]).transform : EmptyPart(holder, shapes[i]);
            }

            foreach (var group in groups)
            {
                if (group.Count > 1)
                {
                    Hang(nodes[group[0]], shapes, group);
                }
            }
        }

        /// <summary>Drops every merged mesh (session teardown, <see cref="HeldItem.ReleasePartMaterials"/>).</summary>
        public static void Release()
        {
            foreach (var shared in Cache.Values)
            {
                Destroy(shared);
            }

            Cache.Clear();
        }

        /// <summary>Makes room for a new mesh: once <see cref="KeepIdle"/> are kept, those whose models are all gone go. The
        /// parts themselves are asked, as a model that was never active (built for a hidden hand) gets no OnDestroy.</summary>
        private static void DropIdle()
        {
            if (Cache.Count < KeepIdle)
            {
                return;
            }

            foreach (var shared in new List<Shared>(Cache.Values))
            {
                ForgetGone(shared);
                if (shared.ShownBy.Count == 0)
                {
                    Cache.Remove(shared.Key);
                    Destroy(shared);
                }
            }
        }

        private static void ForgetGone(Shared shared) => shared.ShownBy.RemoveAll(part => part == null);

        private static void Destroy(Shared shared)
        {
            BlockCubeFaces.DestroyAsset(shared.Round);
            if (shared.Sharp != null)
            {
                BlockCubeFaces.DestroyAsset(shared.Sharp);
            }
        }

        private static float Volume(HeldItemShapes.Part p) => p.Size.X * p.Size.Y * p.Size.Z;

        /// <summary><paramref name="box"/> in the colour and material of <paramref name="of"/>.</summary>
        private static HeldItemShapes.Part Dressed(HeldItemShapes.Part box, HeldItemShapes.Part of)
            => new HeldItemShapes.Part(box.Position, box.Size, of.Color, of.Glow, of.Material, box.Form, box.Axis, box.Tip, box.Across, box.Lean);

        private static Material MaterialOf(HeldItemShapes.Part p)
            => HeldTextures.MaterialFor(new Color(p.Color.R, p.Color.G, p.Color.B), p.Glow, p.Material);

        /// <summary>The transform of a part whose shape is in a merged mesh: placed and scaled like every part, nothing drawn.</summary>
        private static Transform EmptyPart(Transform holder, HeldItemShapes.Part part)
        {
            var t = new GameObject("Part").transform;
            t.SetParent(holder, false);
            t.localPosition = new Vector3(part.Position.X, part.Position.Y, part.Position.Z);
            t.localScale = new Vector3(part.Size.X, part.Size.Y, part.Size.Z);
            return t;
        }

        /// <summary>Hangs the merged mesh of <paramref name="group"/> under its first part. The mesh is in the holder's space:
        /// the node undoes the part's own place and scale.</summary>
        private static void Hang(Transform host, IReadOnlyList<HeldItemShapes.Part> shapes, List<int> group)
        {
            var at = shapes[group[0]];
            var go = new GameObject("Merged");
            go.transform.SetParent(host, false);
            go.transform.localScale = new Vector3(1f / at.Size.X, 1f / at.Size.Y, 1f / at.Size.Z);
            go.transform.localPosition = new Vector3(-at.Position.X / at.Size.X, -at.Position.Y / at.Size.Y, -at.Position.Z / at.Size.Z);
            var shared = MeshOf(shapes, group);
            var filter = go.AddComponent<MeshFilter>();
            RoundLod.Assign(filter, shared.Round, shared.Sharp, shared.Share);
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialOf(at);
            ForgetGone(shared); // a tool drawn again and again: the list stays as long as the hands that hold it
            shared.ShownBy.Add(filter);
        }

        private static Shared MeshOf(IReadOnlyList<HeldItemShapes.Part> shapes, List<int> group)
        {
            ulong key = KeyOf(shapes, group);
            if (Cache.TryGetValue(key, out var shared) && shared.Round != null)
            {
                return shared;
            }

            DropIdle();

            // The far stage's share belongs to a unit cube the transform scales; the merged node has the holder's even scale,
            // so each part's share is taken in metres and the one that stays visible the farthest decides.
            float share = 0f;
            var round = new Mesh[group.Count];
            var sharp = new Mesh[group.Count];
            for (int n = 0; n < group.Count; n++)
            {
                var part = shapes[group[n]];
                round[n] = HeldTextures.ToolPartMesh(part, out float own);
                sharp[n] = HeldTextures.CubeMesh(part.Size);
                if (round[n] != sharp[n])
                {
                    share = Mathf.Max(share, own * Mathf.Min(part.Size.X, Mathf.Min(part.Size.Y, part.Size.Z)));
                }
            }

            shared = new Shared { Key = key, Round = Combine(shapes, group, round), Share = share };
            shared.Sharp = share > 0f ? Combine(shapes, group, sharp) : null;
            Cache[key] = shared;
            return shared;
        }

        private static Mesh Combine(IReadOnlyList<HeldItemShapes.Part> shapes, List<int> group, Mesh[] units)
        {
            Verts.Clear();
            Norms.Clear();
            Uvs.Clear();
            Tris.Clear();
            for (int n = 0; n < units.Length; n++)
            {
                Append(units[n], shapes[group[n]]);
            }

            var mesh = new Mesh { name = "HeldParts" };
            mesh.SetVertices(Verts);
            mesh.SetNormals(Norms);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Adds a part's unit mesh at its place and size; its normals turn as a scaled transform turns them.</summary>
        private static void Append(Mesh unit, HeldItemShapes.Part part)
        {
            int first = Verts.Count;
            var at = part.Position;
            var size = part.Size;
            unit.GetVertices(Read);
            foreach (var v in Read)
            {
                Verts.Add(new Vector3(at.X + (v.x * size.X), at.Y + (v.y * size.Y), at.Z + (v.z * size.Z)));
            }

            unit.GetNormals(Read);
            foreach (var n in Read)
            {
                Norms.Add(new Vector3(n.x / size.X, n.y / size.Y, n.z / size.Z).normalized);
            }

            unit.GetUVs(0, ReadUvs);
            Uvs.AddRange(ReadUvs);
            unit.GetTriangles(ReadTris, 0);
            foreach (int t in ReadTris)
            {
                Tris.Add(first + t);
            }
        }

        /// <summary>The shape of a merged mesh as a number: every part's place, size and form and how forms are drawn now.</summary>
        private static ulong KeyOf(IReadOnlyList<HeldItemShapes.Part> shapes, List<int> group)
        {
            ulong key = 14695981039346656037UL; // FNV-1a, 64 bits
            Mix(ref key, GameLook.ToolFormsMode);
            Mix(ref key, GameLook.ToolRoundShare);
            Mix(ref key, GameLook.ToolChamferShare);
            foreach (int i in group)
            {
                var p = shapes[i];
                Mix(ref key, p.Position.X);
                Mix(ref key, p.Position.Y);
                Mix(ref key, p.Position.Z);
                Mix(ref key, p.Size.X);
                Mix(ref key, p.Size.Y);
                Mix(ref key, p.Size.Z);
                Mix(ref key, HeldTextures.FormKey(p, p.Form));
            }

            return key;
        }

        private static void Mix(ref ulong key, float value)
            => key = unchecked((key ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL);
    }
}
