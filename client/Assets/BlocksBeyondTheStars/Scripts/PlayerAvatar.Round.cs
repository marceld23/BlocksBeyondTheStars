// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The bevelled edges of the figure's boxes (#4777): flat and narrow (<see cref="BevelBuild"/>), so that a limb reads as cut from a
    /// block, not as inflated. The width is <see cref="GameLook.AvatarRoundShare"/> of a part's thinnest side; at 0 nothing here runs and
    /// every part keeps Unity's primitive cube and the flat painted meshes. Animals keep their round edges (<see cref="RoundedCube"/>).
    /// <para>
    /// <b>Plain parts</b> (<see cref="RoundLabPart"/>, from <c>AddCube</c> and the first-person hand): a bevelled box with
    /// the SAME texture mapping per face as the primitive cube it replaces. The mapping is read from the primitive itself
    /// (on each face its UV is an affine function of the position), because the primitive's faces lay their UVs out
    /// turned and mirrored, and the suit textures must keep their orientation. One mesh per quantised proportions, shared by every figure
    /// (players, other players, villagers).
    /// </para>
    /// <para>
    /// <b>Painted parts</b> (<see cref="BuildPaintedMesh"/>): the flat middle of a face shows exactly what it showed, and the strips
    /// along its edges are read at the SHARP box, through the very projection the flat mesh uses. A bevel is at most one
    /// texel of the 32-texel paint tile wide (<see cref="PaintRadius"/>), and each of its halves belongs to its own side, so every dot
    /// stays on its side and only the outermost row or column leans over. Tops and
    /// bottoms stay the caps that continue the sides (#3178).
    /// </para>
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        /// <summary>Parts thinner than this in the world (metres) keep the sharp cube: a pupil or a status light is a few
        /// centimetres of plate, and a radius on it would be a fraction of a millimetre for a dozen extra triangles.</summary>
        private const float RoundMinThickness = 0.012f;

        /// <summary>The shared rounded boxes, by quantised proportions and share (<see cref="RoundedBox"/>).</summary>
        private static readonly Dictionary<long, Mesh> RoundBoxes = new Dictionary<long, Mesh>();

        /// <summary>The primitive cube's texture mapping, three vectors per face (face order +x, −x, +y, −y, +z, −z): on
        /// face k the UV is [0] + [1]·p[(k+1)%3] + [2]·p[(k+2)%3] for a point p of the unit cube. Null until read.</summary>
        private static Vector2[] _cubeUvMap;

        /// <summary>Gives a cube part built from the primitive its rounded box (when the avatar rounding is
        /// on and the part is thick enough). <paramref name="scale"/> is the part's local scale; the part must already
        /// hang on its parent, whose scale tells its size in the world.</summary>
        internal static void RoundLabPart(GameObject go, Vector3 scale)
        {
            float share = GameLook.AvatarRoundShare;
            if (share <= 0f || go == null)
            {
                return;
            }

            var filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                return;
            }

            var parent = go.transform.parent;
            var lossy = parent != null ? parent.lossyScale : Vector3.one;
            float thinnest = Mathf.Min(Mathf.Abs(scale.x * lossy.x), Mathf.Min(Mathf.Abs(scale.y * lossy.y), Mathf.Abs(scale.z * lossy.z)));
            if (thinnest < RoundMinThickness)
            {
                return;
            }

            var rounded = RoundedBox(filter.sharedMesh, scale, share);
            if (rounded != null)
            {
                RoundLod.Assign(filter, rounded, filter.sharedMesh, FarShare(share)); // far away the primitive it replaces
            }
        }

        /// <summary>The share <see cref="RoundLod"/> is told for a bevel of <paramref name="share"/>: a flat bevel leaves the sharp corner by
        /// 0.71 of its width, a round edge by 0.29 of its radius, and the distance at which a part goes sharp is counted by the latter.</summary>
        private static float FarShare(float share) => share * 2.414f;

        /// <summary>
        /// The head under a drawn face. The pixel face is a flat plate over the head's whole front
        /// (<see cref="EnsureFacePlate"/>); on a fully rounded head its edges stood off the bend like a card stuck on, with
        /// a wedge of air behind them seen from the side. The face is the head's painting, so the head follows the paint
        /// rule while a face shows: its radius is capped at one face texel (1/32 of the head), the plate stays flat and
        /// sits flush. Without a drawn face (the stock eyes and mouth sit well inside the flat middle) the head is fully
        /// round again. Called whenever the face's visibility is reconciled.
        /// </summary>
        private void RoundHeadForFace(bool custom)
        {
            float share = GameLook.AvatarRoundShare;
            var filter = share > 0f && _head != null ? _head.GetComponent<MeshFilter>() : null;
            // Far away the head shows its sharp twin (RoundLod): what counts is the rounded mesh it has, not the one shown.
            var rounded = filter != null ? RoundLod.RoundOf(filter) ?? filter.sharedMesh : null;
            if (rounded == null || rounded.name != "AvatarRoundCube")
            {
                return; // a head RoundLabPart left sharp stays sharp
            }

            float headShare = custom ? Mathf.Min(share, 1f / FacePalette.Size) : share;
            var mesh = RoundedBox(rounded, _head.localScale, headShare);
            if (mesh != null)
            {
                RoundLod.Assign(filter, mesh, RoundLod.SharpOf(filter), FarShare(headShare));
            }
        }

        /// <summary>Gives a painted segment its mesh (<paramref name="mesh"/>, rounded when the avatar rounding is
        /// on) and — for the far stage (<see cref="RoundLod"/>) — builds its flat twin, the painting on the sharp box as
        /// without rounding. Returns the twin (the caller owns and destroys it with the painting), null when the segment
        /// is flat anyway or the far stage is off.</summary>
        private static Mesh AssignPainted(PaintSeg seg, Mesh mesh)
        {
            PaintBounds(seg.Map, out var bbMin, out var bbMax);
            var filter = seg.Go.GetComponent<MeshFilter>();
            float radius = PaintRadius(seg.Size, bbMin, bbMax);
            float thinnest = Mathf.Min(Mathf.Abs(seg.Size.x), Mathf.Min(Mathf.Abs(seg.Size.y), Mathf.Abs(seg.Size.z)));
            Mesh flat = radius > 0f && thinnest > 0f && RoundLod.On
                ? BuildPaintedMesh(seg.Center, seg.Size, seg.Map, sharp: true)
                : null;
            RoundLod.Assign(filter, mesh, flat, thinnest > 0f ? FarShare(radius / thinnest) : 0f);
            return flat;
        }

        /// <summary>The face plate reaches a little deeper into the head (its front stays where it is), so the
        /// one-texel bend of the head's front edges (<see cref="RoundHeadForFace"/>) never opens a sliver behind the
        /// plate's rim.</summary>
        private static void LabFacePlateDepth(Transform plate)
        {
            if (GameLook.AvatarRoundShare <= 0f || plate == null)
            {
                return;
            }

            const float front = FacePlateZ + 0.025f, back = FacePlateZ - 0.045f;
            var p = plate.localPosition;
            plate.localPosition = new Vector3(p.x, p.y, (front + back) * 0.5f);
            var s = plate.localScale;
            plate.localScale = new Vector3(s.x, s.y, front - back);
        }

        /// <summary>The rounded unit box for a part of <paramref name="size"/>, mapped like <paramref name="primitive"/>
        /// (Unity's cube). Proportions are quantised to 1/255 of the longest side, as for the creatures' rounded parts, so a
        /// figure's few dozen parts share a handful of meshes and every figure shares them. Null when the primitive is not
        /// the 24-vertex cube this expects (the part then keeps it).</summary>
        private static Mesh RoundedBox(Mesh primitive, Vector3 size, float share)
        {
            if (_cubeUvMap == null && !ReadCubeUvs(primitive))
            {
                return null;
            }

            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (longest <= 0f)
            {
                return null;
            }

            int qx = Mathf.Clamp(Mathf.RoundToInt(size.x / longest * 255f), 1, 255);
            int qy = Mathf.Clamp(Mathf.RoundToInt(size.y / longest * 255f), 1, 255);
            int qz = Mathf.Clamp(Mathf.RoundToInt(size.z / longest * 255f), 1, 255);
            long key = qx | ((long)qy << 8) | ((long)qz << 16) | ((long)Mathf.Clamp(Mathf.RoundToInt(share * 100f), 0, 99) << 24);
            if (RoundBoxes.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var shape = new Vector3(qx / 255f, qy / 255f, qz / 255f);
            var uvOf = new System.Func<Vector3, Vector2>[6];
            for (int face = 0; face < 6; face++)
            {
                int k = face / 2, i = (k + 1) % 3, j = (k + 2) % 3;
                Vector2 a = _cubeUvMap[face * 3], b = _cubeUvMap[(face * 3) + 1], c = _cubeUvMap[(face * 3) + 2];
                uvOf[face] = p => a + (b * p[i]) + (c * p[j]);
            }

            var build = new BevelBuild(shape, RoundedCube.Radius(shape, share), uvOf);
            build.Faces();
            build.Edges(split: false);
            build.Corners();
            var mesh = build.ToMesh("AvatarRoundCube");
            RoundBoxes[key] = mesh;
            return mesh;
        }

        /// <summary>Reads the primitive cube's texture mapping per face (<see cref="_cubeUvMap"/>). A face's four corners sit
        /// at (±½, ±½) in its two tangent axes, so the least-squares fit of uv = A + B·p_i + C·p_j is exact and closed:
        /// A is the mean UV, B = Σ uv·p_i and C = Σ uv·p_j.</summary>
        private static bool ReadCubeUvs(Mesh cube)
        {
            if (cube == null || cube.vertexCount != 24)
            {
                return false;
            }

            var pos = cube.vertices;
            var nrm = cube.normals;
            var uv = cube.uv;
            if (nrm.Length != 24 || uv.Length != 24)
            {
                return false;
            }

            var map = new Vector2[18];
            var count = new int[6];
            for (int v = 0; v < 24; v++)
            {
                int face = FaceOf(nrm[v]);
                int k = face / 2, i = (k + 1) % 3, j = (k + 2) % 3;
                map[face * 3] += uv[v] * 0.25f;
                map[(face * 3) + 1] += uv[v] * pos[v][i];
                map[(face * 3) + 2] += uv[v] * pos[v][j];
                count[face]++;
            }

            for (int face = 0; face < 6; face++)
            {
                if (count[face] != 4)
                {
                    return false;
                }
            }

            _cubeUvMap = map;
            return true;
        }

        /// <summary>The face (+x, −x, +y, −y, +z, −z = 0..5) a normal points out of.</summary>
        private static int FaceOf(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            int k = ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
            return (k * 2) + (n[k] < 0f ? 1 : 0);
        }

        /// <summary>The edge radius of a painted segment of <paramref name="size"/> (0 = the flat mesh): the
        /// avatar's share of its thinnest side, but never more than one texel of the paint tile — a tile spans the row's
        /// rest-pose box on each axis, so a texel is that box's extent / 32, and the smallest of the three axes bounds every
        /// face. The arm's tile is only 0.2 m wide, so its segments (the hand among them) get a far smaller radius than
        /// the unpainted arm; the helmet's tile is wide enough for its full radius.</summary>
        private static float PaintRadius(Vector3 size, Vector3 bbMin, Vector3 bbMax)
        {
            float share = GameLook.AvatarRoundShare;
            if (share <= 0f)
            {
                return 0f;
            }

            var ext = bbMax - bbMin;
            float texel = Mathf.Min(ext.x, Mathf.Min(ext.y, ext.z)) / BodyPaintKit.Face;
            return Mathf.Max(0f, Mathf.Min(RoundedCube.Radius(size, share), texel));
        }

        /// <summary>The bevelled painted segment: the faces of <see cref="BuildPaintedMesh"/> (same chunks, lips, pad and
        /// caps), read at the sharp box (see the class note).</summary>
        private static Mesh BuildRoundedPaintedMesh(PaintMeshBuild m, float radius, int frontChunk, PaintLip lip)
        {
            var uvOf = new System.Func<Vector3, Vector2>[6];
            for (int f = 0; f < 6; f++)
            {
                int face = f;
                int chunk = m.Chunks[face];
                if (chunk < 0 && (face == 2 || face == 3))
                {
                    continue; // a cap: its strips go on with the sides, as the cap itself does
                }

                bool lipFace = face == 4 && chunk < 0 && frontChunk >= 0 && lip != PaintLip.None; // #1776: a helmet bar's front lip
                int useChunk = lipFace ? frontChunk : chunk;
                var useLip = lipFace ? lip : PaintLip.None;
                Rect rect = useChunk >= 0 ? BodyPaintKit.ChunkRect(m.Part, useChunk) : BodyPaintKit.SolidRect(m.Part);
                uvOf[face] = useChunk >= 0
                    ? p => QuadUv(m, face, rect, m.At(p), useLip)
                    // The pad, spread over the face as the flat quad's corners spread it (BL = xMin/yMin … TR = xMax/yMax).
                    : p => new Vector2(
                        rect.xMin + ((Vector3.Dot(p, FaceR[face]) + 0.5f) * rect.width),
                        rect.yMin + ((Vector3.Dot(p, FaceW[face]) + 0.5f) * rect.height));
            }

            var build = new BevelBuild(m.Size, radius, uvOf);
            build.Faces();
            for (int face = 2; face <= 3; face++)
            {
                if (uvOf[face] == null)
                {
                    AddBevelledCap(m, build, face);
                }
            }

            build.Edges(split: true);
            build.Corners();
            return build.ToMesh("AvatarRoundPaint");
        }

        /// <summary>
        /// The flat middle of a cap (<paramref name="f"/> = 2 top, 3 bottom): the four triangles of <see cref="AddPaintedCap"/>, each
        /// from a side to the centre in that side's edge row, only as far out as the bevel leaves the face flat.
        /// </summary>
        private static void AddBevelledCap(PaintMeshBuild m, BevelBuild build, int f)
        {
            Vector3 n = FaceN[f];
            var centre = n * 0.5f;
            float edgeV = FaceV(m, 0, m.At(centre));
            int texel = BodyPaintEdges.EdgeTexel(edgeV, f == 2, BodyPaintKit.Face); // a top shows the row below its edge
            float rowV = BodyPaintEdges.TexelCentre(texel, BodyPaintKit.Face);
            float centreV = rowV + 0.25f / BodyPaintKit.Face; // still that row — keeps the triangle non-degenerate in UV
            foreach (int side in CapSides)
            {
                Vector3 mid = Vector3.Scale(FaceN[side], build.Inner) + centre, along = Vector3.Scale(FaceR[side], build.Inner);
                int chunk = m.Chunks[side];
                Rect rect = chunk >= 0 ? BodyPaintKit.ChunkRect(m.Part, chunk) : BodyPaintKit.SolidRect(m.Part);
                Vector2 Uv(Vector3 p, float pad, float v) => RectUv(rect, chunk >= 0 ? FaceU(m, side, m.At(p)) : pad, v);
                build.Triangle(mid - along, mid + along, centre, n, Uv(mid - along, 0f, rowV), Uv(mid + along, 1f, rowV), Uv(centre, 0.5f, centreV));
            }
        }

        private static Vector2 RectUv(Rect rect, float u, float v)
            => new Vector2(rect.xMin + Mathf.Clamp01(u) * rect.width, rect.yMin + Mathf.Clamp01(v) * rect.height);
    }
}
