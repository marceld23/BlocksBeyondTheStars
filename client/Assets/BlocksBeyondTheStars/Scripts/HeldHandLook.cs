// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Draws the first-person suit hand as a sleeve, a cuff and a glove with fingers (<see cref="HandForms"/>) instead of
    /// three plain boxes: one mesh each, in the colours and the arm painting the avatar wears. A desktop from Medium up; the
    /// low tiers, phones, tablets and the browser keep the boxes (<see cref="HeldItem"/>).
    /// <para>
    /// The hand is built again on every quick-bar switch, but most items are held the same way: the meshes are kept by their
    /// pieces' shapes, and one that no hand shows any more goes once <see cref="KeepIdle"/> are kept.
    /// </para>
    /// </summary>
    public static class HeldHandLook
    {
        /// <summary>Set by the look probe's switch "hand": the plain boxes again.</summary>
        public static bool Off;

        /// <summary>True where the hand has its shape.</summary>
        public static bool On => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        private const int KeepIdle = 48;

        /// <summary>From this radius on an edge is wide enough on the screen for a second step in its bend.</summary>
        private const float FineRadius = 0.016f;

        private static readonly Dictionary<ulong, (Mesh Mesh, List<MeshFilter> ShownBy)> Cache = new Dictionary<ulong, (Mesh, List<MeshFilter>)>();
        private static readonly List<Vector3> Verts = new List<Vector3>(), Norms = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Tris = new List<int>();

        /// <summary>Builds <paramref name="hand"/> under <paramref name="parent"/>, mirrored for the <paramref name="left"/> one;
        /// <paramref name="painted"/> lays the meshes out over the arm's painting, <paramref name="materialOf"/> gives each
        /// cloth its material.</summary>
        public static void Build(Transform parent, HandForms.Dressed hand, bool left, bool painted, Func<HandForms.Cloth, Material> materialOf)
        {
            foreach (HandForms.Cloth cloth in ClothOrder)
            {
                if (!hand.Pieces.Exists(p => p.Cloth == cloth))
                {
                    continue;
                }

                var (mesh, shownBy) = MeshOf(hand, cloth, left, painted);
                var bounds = BoxOf(hand, cloth, left);
                var go = new GameObject("HandPart");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = bounds.center; // a unit box like every held part: the muzzle is read from it
                go.transform.localScale = bounds.size;
                var filter = go.AddComponent<MeshFilter>();
                RoundLod.Assign(filter, mesh, null, 0f);
                shownBy.RemoveAll(f => f == null);
                shownBy.Add(filter);
                go.AddComponent<MeshRenderer>().sharedMaterial = materialOf(cloth);
            }
        }

        /// <summary>The arm painting <paramref name="painting"/> as the cloth of a sleeve before the eye (<see cref="HandCloth"/>), in
        /// its place: the painting itself goes. About half a megabyte, made once per suit.</summary>
        public static Texture2D Woven(Texture2D painting)
        {
            int w = painting.width, h = painting.height;
            var cloth = new Texture2D(w * HandCloth.Scale, h * HandCloth.Scale, TextureFormat.RGBA32, false)
            {
                name = "HandCloth",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            cloth.LoadRawTextureData(HandCloth.Weave(painting.GetRawTextureData(), w, h, BodyPaintKit.Face));
            cloth.Apply(false, true);
            BlockCubeFaces.DestroyAsset(painting);
            return cloth;
        }

        /// <summary>Drops every kept mesh (session teardown).</summary>
        public static void Release()
        {
            foreach (var kept in Cache.Values)
            {
                BlockCubeFaces.DestroyAsset(kept.Mesh);
            }

            Cache.Clear();
        }

        private static readonly HandForms.Cloth[] ClothOrder = { HandForms.Cloth.Sleeve, HandForms.Cloth.Cuff, HandForms.Cloth.Glove };

        private static (Mesh Mesh, List<MeshFilter> ShownBy) MeshOf(HandForms.Dressed hand, HandForms.Cloth cloth, bool left, bool painted)
        {
            ulong key = KeyOf(hand, cloth, left, painted);
            if (Cache.TryGetValue(key, out var kept) && kept.Mesh != null)
            {
                return kept;
            }

            DropIdle();
            kept = (Shape(hand, cloth, left, painted), new List<MeshFilter>());
            Cache[key] = kept;
            return kept;
        }

        private static void DropIdle()
        {
            if (Cache.Count < KeepIdle)
            {
                return;
            }

            foreach (var key in new List<ulong>(Cache.Keys))
            {
                var kept = Cache[key];
                kept.ShownBy.RemoveAll(f => f == null);
                if (kept.ShownBy.Count == 0)
                {
                    BlockCubeFaces.DestroyAsset(kept.Mesh);
                    Cache.Remove(key);
                }
            }
        }

        /// <summary>The mesh of one cloth: its pieces as rounded boxes, in the unit box round them.</summary>
        private static Mesh Shape(HandForms.Dressed hand, HandForms.Cloth cloth, bool left, bool painted)
        {
            Verts.Clear();
            Norms.Clear();
            Uvs.Clear();
            Tris.Clear();
            var bounds = BoxOf(hand, cloth, left);
            foreach (var piece in hand.Pieces)
            {
                if (piece.Cloth == cloth)
                {
                    AddPiece(hand, piece, left, painted, bounds);
                }
            }

            var mesh = new Mesh { name = (painted ? "HandDressPaint" : "HandDress") + cloth };
            mesh.SetVertices(Verts);
            mesh.SetNormals(Norms);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddPiece(HandForms.Dressed hand, HandForms.Piece piece, bool left, bool painted, Bounds bounds)
        {
            Vector3 at = Vec(piece.Position), size = Vec(piece.Size), half = size * 0.5f;
            float radius = Mathf.Min(piece.Radius, 0.45f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            for (int face = 0; face < 6; face++)
            {
                int k = face / 2, i = (k + 1) % 3, j = (k + 2) % 3;
                float[] us = Lines(half[i], radius), vs = Lines(half[j], radius);
                int first = Verts.Count;
                foreach (float v in vs)
                {
                    foreach (float u in us)
                    {
                        var sharp = Vector3.zero;
                        sharp[k] = (face & 1) == 0 ? half[k] : -half[k];
                        sharp[i] = u;
                        sharp[j] = v;
                        var round = at + RoundedCube.Round(sharp, half, radius, out Vector3 normal);
                        Uvs.Add(painted ? PaintUv(hand, piece.Cloth, face, at + sharp, left) : new Vector2(u, v) * PlainTiles);
                        if (left)
                        {
                            round.x = -round.x;
                            normal.x = -normal.x;
                        }

                        Verts.Add(InUnitBox(round - bounds.center, bounds.size));
                        Norms.Add(Vector3.Scale(normal, bounds.size).normalized); // the part's scale turns it back
                    }
                }

                AddGrid(first, us.Length, vs.Length, turned: ((face & 1) != 0) != left);
            }
        }

        /// <summary>Texture repeats per metre where nothing is painted; the hand's plain materials have no texture today.</summary>
        private const float PlainTiles = 4f;

        /// <summary>The grid lines of one side: its two ends, where the bends begin and, on a wide edge, one line within them.</summary>
        private static float[] Lines(float half, float radius)
        {
            float flat = half - radius;
            if (radius < FineRadius)
            {
                return new[] { -half, -flat, flat, half };
            }

            float bend = half - (radius * 0.5858f);
            return new[] { -half, -bend, -flat, flat, bend, half };
        }

        // The grid's own order faces out of a + side (RoundedCube, PlayerAvatar.RoundBuild); a − side and a mirrored hand turn it.
        private static void AddGrid(int first, int across, int up, bool turned)
        {
            for (int v = 0; v + 1 < up; v++)
            {
                for (int u = 0; u + 1 < across; u++)
                {
                    int a = first + (v * across) + u, b = a + 1, c = a + across, d = c + 1;
                    Tris.Add(a);
                    Tris.Add(turned ? d : b);
                    Tris.Add(turned ? b : d);
                    Tris.Add(a);
                    Tris.Add(turned ? c : d);
                    Tris.Add(turned ? d : c);
                }
            }
        }

        /// <summary>
        /// Where a point of the hand reads the player's arm painting. The first-person arm is the avatar's arm raised forward
        /// with the back of the hand up (see <c>HeldItem.HandPaintAtlas</c>): its outer side is on top, its front toward the
        /// body, its hand end forward. The glove's box is the avatar's hand; sleeve and cuff are one piece of the avatar's
        /// forearm from the wrist back, so a stripe or a trim runs on across the folds at its true length.
        /// </summary>
        private static Vector2 PaintUv(HandForms.Dressed hand, HandForms.Cloth cloth, int face, Vector3 p, bool left)
        {
            int row = left ? 0 : 1;
            int side = face switch
            {
                0 => 5,              // away from the body: the arm's back
                1 => 4,              // toward the body: its front
                2 => left ? 1 : 0,   // up: its outer side
                3 => left ? 0 : 1,
                4 => 3,              // forward: the hand's end
                _ => 2,
            };
            Vector3 share; // of the segment's box in the hand's frame, −½ … ½
            if (cloth == HandForms.Cloth.Glove)
            {
                share = InUnitBox(p - Vec(hand.GloveCentre), Vec(hand.GloveSize));
            }
            else
            {
                var from = p - Vec(hand.Wrist);
                share = new Vector3(from.x / HandForms.SleeveWidth, from.y / HandForms.SleeveWidth, 0.5f + (from.z / HandForms.PaintedForearm));
            }

            var onArm = new Vector3(left ? -share.y : share.y, -share.z, -share.x);
            return PlayerAvatar.PaintedArmUv(row, cloth == HandForms.Cloth.Glove, side, onArm);
        }

        private static Bounds BoxOf(HandForms.Dressed hand, HandForms.Cloth cloth, bool left)
        {
            var bounds = new Bounds();
            bool any = false;
            foreach (var piece in hand.Pieces)
            {
                if (piece.Cloth != cloth)
                {
                    continue;
                }

                var at = Vec(piece.Position);
                var box = new Bounds(left ? new Vector3(-at.x, at.y, at.z) : at, Vec(piece.Size));
                if (any)
                {
                    bounds.Encapsulate(box);
                }
                else
                {
                    bounds = box;
                    any = true;
                }
            }

            return bounds;
        }

        private static ulong KeyOf(HandForms.Dressed hand, HandForms.Cloth cloth, bool left, bool painted)
        {
            ulong key = 14695981039346656037UL; // FNV-1a, 64 bits
            Mix(ref key, ((int)cloth * 4) + (left ? 1 : 0) + (painted ? 2 : 0));
            var origin = cloth == HandForms.Cloth.Glove ? hand.GloveCentre : hand.Wrist;
            Mix(ref key, origin);
            foreach (var piece in hand.Pieces)
            {
                if (piece.Cloth == cloth)
                {
                    Mix(ref key, piece.Position);
                    Mix(ref key, piece.Size);
                    Mix(ref key, piece.Radius);
                }
            }

            return key;
        }

        private static void Mix(ref ulong key, System.Numerics.Vector3 v)
        {
            Mix(ref key, v.X);
            Mix(ref key, v.Y);
            Mix(ref key, v.Z);
        }

        private static void Mix(ref ulong key, float value)
            => key = unchecked((key ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL);

        private static Vector3 Vec(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private static Vector3 InUnitBox(Vector3 v, Vector3 size) => new Vector3(v.x / size.x, v.y / size.y, v.z / size.z);
    }
}
