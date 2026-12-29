// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;
using BodyPaint = BlocksBeyondTheStars.Shared.State.BodyPaint;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The painted segment meshes of the body paint (#874): a painted part's cubes swap onto these unit-cube meshes, whose
    /// UVs project the part's atlas (<see cref="BodyPaintKit"/>) planar per axis over the row's rest-pose box — every side
    /// face its own chunk, read as painted (#2750), the helmet frame's lips continuing their strips (#1776).
    /// <para>
    /// #3178: the editor has no top or bottom faces, and the torso's and limbs' tops and bottoms used to sit on the atlas's
    /// solid pad — the plain base tint, blue on a default suit, however completely the part was painted: the shoulder tops,
    /// a strip under the chest, a ring at the wrist (the hand is wider than the forearm), a wedge at a bent elbow. Now such a
    /// cap is four triangles, one per side edge, each continuing that side face's edge row inward — the colour of every
    /// pixel along the edge runs straight on round the corner, so the cap wears the painting and meets all four sides.
    /// </para>
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>A painted mesh under construction: the box it is projected over and its vertex streams.</summary>
        private sealed class PaintMeshBuild
        {
            public Vector3 Center, Size, BbMin, BbMax;
            public int Part;
            public int[] Chunks;
            public readonly List<Vector3> Verts = new List<Vector3>(40);
            public readonly List<Vector3> Normals = new List<Vector3>(40);
            public readonly List<Vector2> Uvs = new List<Vector2>(40);
            public readonly List<int> Tris = new List<int>(48);

            /// <summary>A unit-cube point's rest-pose position in the part frame.</summary>
            public Vector3 At(Vector3 unit) => Center + Vector3.Scale(unit, Size);
        }

        // Per cube face (order +x, −x, +y, −y, +z, −z): outward normal, the direction canvas-u grows in
        // (r), and the direction canvas-v grows in (w). Every face reads as someone outside sees it (#2750): u to the
        // observer's RIGHT, v up — the top as seen from in front of the figure (its far edge up), the bottom from
        // below with the front up. In Unity's left-handed frame that is r × w = −normal (right × up = the view
        // direction). The painting used to use r × w = +normal, the mirror view: canvas-left landed on the observer's
        // right and text read backwards. The winding below is the natural BL → TL → TR one for these corners.
        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceR = { Vector3.forward, Vector3.back, Vector3.left, Vector3.left, Vector3.left, Vector3.right };
        private static readonly Vector3[] FaceW = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

        /// <summary>#3178: the side faces round a cap, one triangle each (+x, −x, +z, −z).</summary>
        private static readonly int[] CapSides = { 0, 1, 4, 5 };

        /// <summary>The painted unit-cube mesh of one body-paint segment (<see cref="BuildPaintedMesh"/>, no helmet lip):
        /// public so the EditMode tests can pin that every painted face reads unmirrored (#2750) and that the caps continue
        /// their sides (#3178). The caller owns the mesh.</summary>
        public static Mesh PaintedSegmentMesh(int part, int row, Vector3 center, Vector3 size, Vector3 bbMin, Vector3 bbMax)
            => BuildPaintedMesh(center, size, bbMin, bbMax, part, row);

        /// <summary>Builds a unit-cube mesh for one segment whose UVs project the part's atlas planar per axis: painted faces
        /// map the corner's position within the row's bounding box into their chunk's UV rect; a top or bottom without a
        /// chunk is a cap continuing its sides (#3178); the helmet's open front is its lip (#1776) or the solid pad. Faces
        /// are laid out in face order — a side is one quad (4 vertices), a cap four triangles (12 vertices).</summary>
        private static Mesh BuildPaintedMesh(Vector3 center, Vector3 size, Vector3 bbMin, Vector3 bbMax, int part, int row,
            int frontChunk = -1, PaintLip lip = PaintLip.None, bool sharp = false)
        {
            var m = new PaintMeshBuild
            {
                Center = center, Size = size, BbMin = bbMin, BbMax = bbMax, Part = part,
                Chunks = AvatarPaintMap.ChunksOf(part, row),
            };

            // 0 = the flat faces below; "sharp" asks for them outright (the far stage's twin, RoundLod).
            float radius = sharp ? 0f : PaintRadius(size, bbMin, bbMax);
            if (radius > 0f)
            {
                return BuildRoundedPaintedMesh(m, radius, frontChunk, lip);
            }

            for (int f = 0; f < 6; f++)
            {
                int chunk = m.Chunks[f];
                if (chunk < 0 && (f == 2 || f == 3))
                {
                    AddPaintedCap(m, f);
                    continue;
                }

                bool lipFace = f == 4 && chunk < 0 && frontChunk >= 0 && lip != PaintLip.None; // #1776: a helmet bar's front lip
                AddPaintedQuad(m, f, lipFace ? frontChunk : chunk, lipFace ? lip : PaintLip.None);
            }

            var mesh = new Mesh
            {
                vertices = m.Verts.ToArray(),
                normals = m.Normals.ToArray(),
                uv = m.Uvs.ToArray(),
                triangles = m.Tris.ToArray(),
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The mesh of a cube that shows the piece <paramref name="map"/> of its part's painting (#4774): the cube may sit
        /// and measure what it likes, the painting stays laid over the box it was painted on.</summary>
        private static Mesh BuildPaintedMesh(Vector3 center, Vector3 size, PaintedBox map, bool sharp = false)
        {
            PaintBounds(map, out var min, out var max);
            return BuildPaintedMesh(center, size, min, max, map.Part, map.Row, map.LipChunk, map.Lip, sharp);
        }

        private static void PaintBounds(PaintedBox map, out Vector3 min, out Vector3 max)
        {
            var bounds = AvatarPaintMap.BoundsOf(map.Part, map.Row);
            min = ToUnity(bounds.Min);
            max = ToUnity(bounds.Max);
        }

        private static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private static System.Numerics.Vector3 ToMap(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        /// <summary>One face as a quad: its chunk projected planar, the lip band past its strip's edge, or the solid pad.</summary>
        private static void AddPaintedQuad(PaintMeshBuild m, int f, int chunk, PaintLip lip)
        {
            Vector3 n = FaceN[f], r = FaceR[f], w = FaceW[f];
            Vector3 c = n * 0.5f;
            // BL, TL, TR, BR in the face's canvas orientation (u right, v up).
            var corners = new[]
            {
                c - r * 0.5f - w * 0.5f,
                c - r * 0.5f + w * 0.5f,
                c + r * 0.5f + w * 0.5f,
                c + r * 0.5f - w * 0.5f,
            };

            Rect rect = chunk >= 0 ? BodyPaintKit.ChunkRect(m.Part, chunk) : BodyPaintKit.SolidRect(m.Part);
            int b0 = m.Verts.Count;
            for (int i = 0; i < 4; i++)
            {
                m.Verts.Add(corners[i]);
                m.Normals.Add(n);
                m.Uvs.Add(chunk < 0
                    ? new Vector2(i <= 1 ? rect.xMin : rect.xMax, (i == 0 || i == 3) ? rect.yMin : rect.yMax) // the pad: non-degenerate
                    : QuadUv(m, f, rect, m.At(corners[i]), lip));
            }

            // Winding: BL→TL→TR / BL→TR→BR — clockwise as the observer sees the face, Unity's front face. (The
            // mirrored basis before #2750 needed the reversed order, which was the tell that it was mirrored.)
            m.Tris.Add(b0);
            m.Tris.Add(b0 + 1);
            m.Tris.Add(b0 + 2);
            m.Tris.Add(b0);
            m.Tris.Add(b0 + 2);
            m.Tris.Add(b0 + 3);
        }

        /// <summary>The atlas UV of a painted quad's corner at <paramref name="p"/> (rest pose, part frame).</summary>
        private static Vector2 QuadUv(PaintMeshBuild m, int f, Rect rect, Vector3 p, PaintLip lip)
        {
            var (u, v) = lip != PaintLip.None
                ? AvatarPaintMap.OnLip(lip, ToMap(p), ToMap(m.Center), ToMap(m.Size), ToMap(m.BbMin), ToMap(m.BbMax))
                : (FaceU(m, f, p), FaceV(m, f, p));
            return RectUv(rect, u, v);
        }

        /// <summary>Canvas u of face <paramref name="f"/> at <paramref name="p"/>: along FaceR, to the observer's right (#2750).</summary>
        private static float FaceU(PaintMeshBuild m, int f, Vector3 p) => AvatarPaintMap.Across(f, ToMap(p), ToMap(m.BbMin), ToMap(m.BbMax));

        /// <summary>Canvas v of face <paramref name="f"/> at <paramref name="p"/>: along FaceW, up as the observer sees it.</summary>
        private static float FaceV(PaintMeshBuild m, int f, Vector3 p) => AvatarPaintMap.Up(f, ToMap(p), ToMap(m.BbMin), ToMap(m.BbMax));

        /// <summary>
        /// #3178: a top (<paramref name="f"/> = 2) or bottom (3) without a chunk — four triangles from the cap's centre,
        /// one to each side edge, sampling that side's chunk along the very texel row the side shows right at this edge
        /// (<see cref="BodyPaintEdges.EdgeTexel"/>), with the side's own u. So each pixel of the edge runs straight on
        /// inward: the shoulder top continues the shoulder's sides, the wrist ring the hand's top row, the elbow wedge the
        /// row at the elbow.
        /// </summary>
        private static void AddPaintedCap(PaintMeshBuild m, int f)
        {
            Vector3 n = FaceN[f];
            float y = n.y * 0.5f;
            var centre = new Vector3(0f, y, 0f);
            float edgeV = FaceV(m, 0, m.At(centre));
            int texel = BodyPaintEdges.EdgeTexel(edgeV, f == 2, BodyPaintKit.Face); // a top shows the row below its edge
            float rowV = BodyPaintEdges.TexelCentre(texel, BodyPaintKit.Face);
            float centreV = rowV + 0.25f / BodyPaintKit.Face; // still that row — keeps the triangle non-degenerate in UV

            foreach (int side in CapSides)
            {
                Vector3 mid = FaceN[side] * 0.5f + centre, along = FaceR[side] * 0.5f;
                Vector3 a = mid - along, b = mid + along;
                if (Vector3.Dot(Vector3.Cross(b - a, centre - a), n) < 0f)
                {
                    (a, b) = (b, a); // clockwise as the observer outside sees it, Unity's front face
                }

                int chunk = m.Chunks[side];
                Rect rect = chunk >= 0 ? BodyPaintKit.ChunkRect(m.Part, chunk) : BodyPaintKit.SolidRect(m.Part);
                AddCapVertex(m, a, n, rect, chunk >= 0 ? FaceU(m, side, m.At(a)) : 0f, rowV);
                AddCapVertex(m, b, n, rect, chunk >= 0 ? FaceU(m, side, m.At(b)) : 1f, rowV);
                AddCapVertex(m, centre, n, rect, chunk >= 0 ? FaceU(m, side, m.At(centre)) : 0.5f, centreV);
            }
        }

        private static void AddCapVertex(PaintMeshBuild m, Vector3 unit, Vector3 n, Rect rect, float u, float v)
        {
            m.Tris.Add(m.Verts.Count);
            m.Verts.Add(unit);
            m.Normals.Add(n);
            m.Uvs.Add(new Vector2(rect.xMin + Mathf.Clamp01(u) * rect.width, rect.yMin + Mathf.Clamp01(v) * rect.height));
        }

        /// <summary>
        /// Where the arms' atlas is read for a point on the avatar's hand (<paramref name="hand"/>) or forearm: the first-person
        /// glove and sleeve (<see cref="HeldHandLook"/>) wear the same painting on many small pieces. <paramref name="share"/>
        /// is the point in the segment's box (−½ … ½ per axis, the arm hanging down); beyond the forearm's top the upper arm
        /// follows. <paramref name="side"/> is the way the surface looks (+x, −x, +y, −y, +z, −z); an end goes on with the arm's
        /// outer side, as the caps go on with theirs (#3178). A quarter texel stays free at the borders of a chunk: the
        /// neighbouring chunk is another side's painting.
        /// </summary>
        public static Vector2 PaintedArmUv(int row, bool hand, int side, Vector3 share)
        {
            const float border = 0.25f / BodyPaintKit.Face;
            var box = PaintedArm(row, hand);
            var (min, max) = AvatarPaintMap.BoundsOf(box.Part, row);
            var chunks = AvatarPaintMap.ChunksOf(box.Part, row);
            var p = box.Center + (ToMap(share) * box.Size);
            if (chunks[side] < 0)
            {
                side = row == 0 ? 1 : 0; // the outer side: −x on the left arm, +x on the right
            }

            return RectUv(BodyPaintKit.ChunkRect(BodyPaint.Arms, chunks[side]), Mathf.Clamp(AvatarPaintMap.Across(side, p, min, max), border, 1f - border),
                Mathf.Clamp(AvatarPaintMap.Up(side, p, min, max), border, 1f - border));
        }
    }
}
