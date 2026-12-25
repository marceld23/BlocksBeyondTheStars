// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The creature parts that are more than a box, so an animal reads by its outline: a box that narrows towards one end
    /// (<see cref="AddTaperedPart"/>), a flat part cut to an outline (<see cref="AddPlatePart"/>), and several small boxes
    /// drawn by one renderer (<see cref="BakeOnto"/>).
    /// <para>
    /// All of them are the unit cube of <see cref="AddPartTo"/> with another shape inside it: the transform's scale is the
    /// part's size, the collider (where a giant keeps one) is the whole box, the hide repeats per metre with the animal's
    /// placement and its pinned rows, the edges are rounded where the boxes' edges are and go sharp at the same distance
    /// (<see cref="RoundLod"/>), and the far or low-tier version is the same shape with sharp edges. The meshes are
    /// shared by every animal with the same proportions.
    /// </para>
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>What a cube part is shaped to inside its box; <c>default</c> is the box itself.</summary>
        private readonly struct PartForm
        {
            public readonly PartTaper Taper;
            public readonly PartOutline Outline; // null = no plate
            public readonly PlateAxis Thin;

            public PartForm(PartTaper taper, PartOutline outline = null, PlateAxis thin = PlateAxis.X)
            {
                Taper = taper;
                Outline = outline;
                Thin = thin;
            }

            public bool IsBox => Taper.IsNone && Outline == null;

            /// <summary>Equal for equal forms (part of the coat's and the baked meshes' cache keys).</summary>
            public string Key => IsBox ? "box" : Taper.Key.ToString(CultureInfo.InvariantCulture) + (Outline == null ? string.Empty : "/" + (int)Thin + ":" + Outline.Key);
        }

        /// <summary>One more box or plate that <see cref="BakeOnto"/> puts into an existing part's mesh. Position and size
        /// are given like those of a part of its own, in the space of the PARENT of the part it is baked onto.</summary>
        private readonly struct BakedPart
        {
            public readonly Vector3 Pos, Size;
            public readonly Material Mat;
            public readonly PartForm Form;
            public readonly Quaternion Turn;

            public BakedPart(Vector3 pos, Vector3 size, Material mat, PartForm form = default)
                : this(pos, size, mat, form, Quaternion.identity)
            {
            }

            public BakedPart(Vector3 pos, Vector3 size, Material mat, PartForm form, Quaternion turn)
            {
                Pos = pos;
                Size = size;
                Mat = mat;
                Form = form;
                Turn = turn;
            }
        }

        /// <summary>The meshes of the shaped parts, shared by every animal, and the corners the lying-down measurement
        /// reads them by.</summary>
        private static class FormMeshes
        {
            public static readonly Dictionary<(string Outline, PlateAxis Thin, long Shape, long Taper), Mesh> Plates = new Dictionary<(string Outline, PlateAxis Thin, long Shape, long Taper), Mesh>();
            public static readonly Dictionary<(Mesh Basis, string Extras), Mesh> Baked = new Dictionary<(Mesh Basis, string Extras), Mesh>();
            public static readonly Dictionary<Mesh, Vector3[]> Corners = new Dictionary<Mesh, Vector3[]>();
            public static readonly Vector3[] BoxCorners = new Vector3[8];
        }

        /// <summary>A box part that narrows towards one end (<see cref="PartTaper"/>): a thigh, a muzzle, a skull, a horn.
        /// Everything else is <see cref="AddPartTo"/>.</summary>
        private GameObject AddTaperedPart(Transform parent, string partName, Vector3 localPos, Vector3 scale, PartTaper taper, Material mat)
            => AddFormTo(parent, partName, localPos, scale, mat, PrimitiveType.Cube, new PartForm(taper));

        /// <summary>A flat part cut to an outline (<see cref="PartOutline"/>): a fin, a wing panel, an ear, a crest.
        /// <paramref name="scale"/> is the box the outline fills, its side along <paramref name="thin"/> the plate's
        /// thickness. <paramref name="leftSide"/> mirrors outline and taper for the left half of the body, so both sides
        /// are written once; <paramref name="taper"/> may thin the plate out towards its tip.</summary>
        private GameObject AddPlatePart(Transform parent, string partName, Vector3 localPos, Vector3 scale, PlateAxis thin, PartOutline outline, Material mat,
            bool leftSide = false, PartTaper taper = default)
            => AddFormTo(parent, partName, localPos, scale, mat, PrimitiveType.Cube, Plate(thin, outline, leftSide, taper));

        /// <summary>The form of a plate, for <see cref="AddPlatePart"/> and for a <see cref="BakedPart"/>.</summary>
        private static PartForm Plate(PlateAxis thin, PartOutline outline, bool leftSide = false, PartTaper taper = default)
            => new PartForm(leftSide ? taper.Mirrored : taper, leftSide ? PlateForm.OtherSide(outline, thin) : outline, thin);

        /// <summary>
        /// Puts more boxes into the mesh of a finished part, so all of them cost ONE renderer: toes on a sole, teeth of a
        /// comb, knuckles. They become part of <paramref name="part"/> — they move, hide, flash and fall apart with it —
        /// and each material is a submesh of the one renderer. The part keeps its name, its transform and its coat; what is
        /// baked on wears no coat of its own. Call it once per part, after the part was added; a part with a painted or
        /// swapped mesh (an eye) is not a target.
        /// </summary>
        private void BakeOnto(GameObject part, params BakedPart[] extras)
        {
            var filter = part != null ? part.GetComponent<MeshFilter>() : null;
            var renderer = part != null ? part.GetComponent<MeshRenderer>() : null;
            if (filter == null || renderer == null || filter.sharedMesh == null || extras == null || extras.Length == 0)
            {
                return;
            }

            var materials = new List<Material>(renderer.sharedMaterials);
            var slots = new int[extras.Length];
            for (int i = 0; i < extras.Length; i++)
            {
                slots[i] = materials.IndexOf(extras[i].Mat);
                if (slots[i] < 0)
                {
                    slots[i] = materials.Count;
                    materials.Add(extras[i].Mat);
                }

                if (_keepColliders)
                {
                    AddBakedCollider(part, extras[i]);
                }
            }

            // The part as it is drawn now, and its far twin when it has one (RoundLod keeps the pair in step).
            Mesh round = RoundLod.RoundOf(filter), sharp = RoundLod.SharpOf(filter);
            string key = BakeKey(part.transform, extras, slots);
            var near = BakedMesh(round != null ? round : filter.sharedMesh, part.transform, extras, slots, GameLook.RoundShare, key);
            renderer.sharedMaterials = materials.ToArray();
            if (sharp != null)
            {
                RoundLod.Assign(filter, near, BakedMesh(sharp, part.transform, extras, slots, 0f, key), GameLook.RoundShare);
            }
            else
            {
                filter.sharedMesh = near;
            }
        }

        /// <summary>A giant keeps a box to stand on for every part: the baked ones get theirs on the part they joined.</summary>
        private static void AddBakedCollider(GameObject part, in BakedPart extra)
        {
            var at = part.transform;
            var toPart = Quaternion.Inverse(at.localRotation);
            var col = part.AddComponent<BoxCollider>();
            col.center = Divide(toPart * (extra.Pos - at.localPosition), at.localScale);
            col.size = Divide(extra.Size, at.localScale);
        }

        /// <summary>Everything the baked mesh depends on beside the mesh it grows on, relative to the part's size: equal for
        /// all four feet and for every animal of the species.</summary>
        private string BakeKey(Transform part, BakedPart[] extras, int[] slots)
        {
            var text = new StringBuilder();
            text.Append(ShapeKey(part.localScale, false, 1f, 0, 0f, out _, out _));
            var toPart = Quaternion.Inverse(part.localRotation);
            for (int i = 0; i < extras.Length; i++)
            {
                var e = extras[i];
                var at = Divide(toPart * (e.Pos - part.localPosition), part.localScale);
                var size = Divide(e.Size, part.localScale);
                var turn = toPart * e.Turn;
                text.AppendFormat(CultureInfo.InvariantCulture, "|{0}:{1:F3},{2:F3},{3:F3}:{4:F3},{5:F3},{6:F3}:{7:F3},{8:F3},{9:F3},{10:F3}:{11}:{12}", slots[i],
                    at.x, at.y, at.z, size.x, size.y, size.z, turn.x, turn.y, turn.z, turn.w,
                    new CubeRepeats(e.Size, Pinned(e.Mat), MetresOf(e.Mat), _placement).Key, e.Form.Key);
            }

            return text.ToString();
        }

        /// <summary><paramref name="basis"/> with the extra boxes in it, in the part's unit-cube space, one submesh per
        /// material slot; built once.</summary>
        private Mesh BakedMesh(Mesh basis, Transform part, BakedPart[] extras, int[] slots, float share, string key)
        {
            key = (share > 0f ? "round|" : "sharp|") + key;
            if (FormMeshes.Baked.TryGetValue((basis, key), out var cached) && cached != null)
            {
                return cached;
            }

            var build = new MeshBake(basis);
            for (int i = 0; i < extras.Length; i++)
            {
                var e = extras[i];
                build.Add(FormMesh(e.Size, Pinned(e.Mat), MetresOf(e.Mat), _placement, Rounds(e.Size) ? share : 0f, e.Form), e, part, slots[i]);
            }

            var mesh = build.ToMesh();
            FormMeshes.Baked[(basis, key)] = mesh;
            FormMeshes.Corners[mesh] = build.RestCorners.ToArray();
            return mesh;
        }

        /// <summary>A mesh that boxes are being baked into: the part's own mesh first, then every extra box.</summary>
        private sealed class MeshBake
        {
            public readonly List<Vector3> RestCorners = new List<Vector3>();

            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<List<int>> _tris = new List<List<int>>();

            public MeshBake(Mesh basis)
            {
                _verts.AddRange(basis.vertices);
                _normals.AddRange(basis.normals);
                _uvs.AddRange(basis.uv);
                for (int i = 0; i < basis.subMeshCount; i++)
                {
                    _tris.Add(new List<int>(basis.GetTriangles(i)));
                }

                RestCorners.AddRange(RestCornersOf(basis));
            }

            public void Add(Mesh box, in BakedPart extra, Transform part, int slot)
            {
                while (_tris.Count <= slot)
                {
                    _tris.Add(new List<int>());
                }

                var toPart = Quaternion.Inverse(part.localRotation);
                var size = part.localScale;
                var turn = toPart * extra.Turn;
                var at = toPart * (extra.Pos - part.localPosition);
                int first = _verts.Count;
                foreach (var v in box.vertices)
                {
                    _verts.Add(Divide(at + (turn * Vector3.Scale(v, extra.Size)), size));
                }

                foreach (var n in box.normals)
                {
                    // Out of the box's scaled space into the real one, and from there into the part's.
                    _normals.Add(Vector3.Scale(turn * Divide(n, extra.Size).normalized, size).normalized);
                }

                _uvs.AddRange(box.uv);
                foreach (int index in box.triangles)
                {
                    _tris[slot].Add(first + index);
                }

                foreach (var corner in RestCornersOf(box))
                {
                    RestCorners.Add(Divide(at + (turn * Vector3.Scale(corner, extra.Size)), size));
                }
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "CreatureBaked" };
                mesh.SetVertices(_verts);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = _tris.Count;
                for (int i = 0; i < _tris.Count; i++)
                {
                    mesh.SetTriangles(_tris[i], i);
                }

                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(Ratio(a.x, b.x), Ratio(a.y, b.y), Ratio(a.z, b.z));

        private static float Ratio(float a, float b) => Mathf.Abs(b) > 1e-6f ? a / b : 0f;

        /// <summary>The mesh of a cube part of any form: rounded by <paramref name="share"/> of its thinnest side, or with
        /// sharp edges at 0.</summary>
        private static Mesh FormMesh(Vector3 size, bool pinV, float metres, int placement, float share, PartForm form)
        {
            if (form.Outline != null)
            {
                return PlateMesh(size, pinV, metres, placement, share, form);
            }

            return share > 0f ? RoundedMesh(size, pinV, metres, placement, share, form.Taper) : TiledMesh(size, pinV, metres, placement, form.Taper);
        }

        /// <summary>The mesh of a plate: one per outline, proportions, tile repeats, taper and edge.</summary>
        private static Mesh PlateMesh(Vector3 size, bool pinV, float metres, int placement, float share, PartForm form)
        {
            long shapeKey = ShapeKey(size, pinV, metres, placement, share, out var shape, out var cube);
            var key = (form.Outline.Key, form.Thin, shapeKey, form.Taper.Key);
            if (FormMeshes.Plates.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var data = PlateForm.Build(form.Outline, form.Thin, new System.Numerics.Vector3(shape.x, shape.y, shape.z),
                share > 0f ? RoundedCube.Radius(shape, share) : 0f, cube.Build(), foldRim: !pinV, form.Taper);
            var mesh = ToMesh(data, "CreaturePlate");
            FormMeshes.Plates[key] = mesh;
            FormMeshes.Corners[mesh] = CornersOf(form.Outline, form.Thin, form.Taper);
            return mesh;
        }

        /// <summary>Notes where the corners of a tapered box really are (a plain box is measured by its bounds).</summary>
        private static void NoteRestPoints(Mesh mesh, PartTaper taper)
        {
            if (!taper.Soft.IsNone)
            {
                FormMeshes.Corners[mesh] = System.Array.ConvertAll(SoftBox.Corners(taper), at => new Vector3(at.X, at.Y, at.Z));
            }
            else if (!taper.IsNone)
            {
                FormMeshes.Corners[mesh] = CornersOf(PartOutline.Square, PlateAxis.Y, taper);
            }
        }

        private static Vector3[] CornersOf(PartOutline outline, PlateAxis thin, PartTaper taper)
        {
            PlateForm.Plane(thin, out int first, out int second);
            var corners = new Vector3[outline.Count * 2];
            for (int i = 0; i < corners.Length; i++)
            {
                var at = Vector3.zero;
                at[first] = outline.P(i / 2);
                at[second] = outline.Q(i / 2);
                at[(int)thin] = (i & 1) == 0 ? -0.5f : 0.5f;
                taper.Warp(ref at.x, ref at.y, ref at.z);
                corners[i] = at;
            }

            return corners;
        }

        /// <summary>The corners a part is measured by, in its mesh's space: those of the shape itself for a tapered box, a
        /// plate or a baked part — their bounding box reaches lower than they do, and an animal would lie down hovering on
        /// a corner that is not there — and the eight of the bounds for every other mesh. The array is reused: read it
        /// before the next call.</summary>
        private static Vector3[] RestCornersOf(Mesh mesh)
        {
            if (FormMeshes.Corners.TryGetValue(mesh, out var corners))
            {
                return corners;
            }

            var b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                FormMeshes.BoxCorners[i] = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            }

            return FormMeshes.BoxCorners;
        }
    }
}
