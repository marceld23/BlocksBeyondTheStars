// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The geometry primitives of a creature body: mesh parts, cube parts and eyes, the tiled and rounded cube meshes
    /// they draw with. The parts that are not plain boxes — tapered boxes, plates cut to an outline, several boxes in one
    /// mesh — live in <c>CreatureBuilder.Forms.cs</c>.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>#2009: a part with its own mesh (the pyramid heads) — the primitive helpers only make cubes and spheres.
        /// Render-only unless colliders are being kept, in which case it gets a box collider of the mesh's bounds.</summary>
        private void AddMeshPart(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat, Mesh mesh)
        {
            if (mesh == null)
            {
                AddPartTo(parent, partName, localPos, scale, mat);
                return;
            }

            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            _renderers.Add(mr);
            if (_keepColliders)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = mesh.bounds.center;
                col.size = mesh.bounds.size;
            }
        }

        /// <summary>Adds a render-only cube parented to an arbitrary transform (e.g. eyes on the head pivot).</summary>
        private GameObject AddPartTo(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat, PrimitiveType shape = PrimitiveType.Cube)
            => AddFormTo(parent, partName, localPos, scale, mat, shape, default);

        /// <summary><see cref="AddPartTo"/> with the form of the part (<see cref="PartForm"/>): one path for every part, so
        /// colliders, renderers and the coat's notes are the same for a box, a tapered box and a plate.</summary>
        private GameObject AddFormTo(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat, PrimitiveType shape, PartForm form)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null && !_keepColliders)
            {
                Object.Destroy(col);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            TileCube(go, shape, scale, mat, form);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            _renderers.Add(go.GetComponent<Renderer>());
            if (shape == PrimitiveType.Cube)
            {
                RecordCoatPart(go, scale, mat, form);
            }

            return go;
        }

        /// <summary>#2866: one eye — a sphere whose front carries the species' eye look (iris, pupil, highlight), turned to
        /// face along <paramref name="normal"/> (the head's front unless an arachnid's sloped face says otherwise).</summary>
        private void AddEye(Transform parent, string partName, Vector3 localPos, float size, Vector3 normal, Material mat)
        {
            var go = AddPartTo(parent, partName, localPos, Vector3.one * size, mat, PrimitiveType.Sphere);
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null)
            {
                filter.sharedMesh = EyeSphereMesh();
            }

            if (normal != Vector3.forward && normal.sqrMagnitude > 1e-6f)
            {
                go.transform.localRotation = Quaternion.LookRotation(normal);
            }
        }

        private void AddPart(GameObject root, string partName, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (col != null && !_keepColliders)
            {
                Object.Destroy(col); // render-only; never blocks the player (a giant's core parts excepted, #1998)
            }

            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            TileCube(go, PrimitiveType.Cube, scale, mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            _renderers.Add(go.GetComponent<Renderer>());
            RecordCoatPart(go, scale, mat);
        }

        /// <summary>#2831: swaps a cube primitive's mesh for the tiled cube of its size (same shape and bounds, so its box
        /// collider is unchanged) — the hide repeats per metre instead of stretching over each face. #2860: a coarse hide
        /// repeats at twice the size; #2863: a countershaded flank maps v once; #2865: the animal's placement shifts the
        /// coat. A <paramref name="form"/> other than the box keeps all of that and only changes the outline.</summary>
        private void TileCube(GameObject go, PrimitiveType shape, Vector3 scale, Material mat, PartForm form = default)
        {
            if (shape != PrimitiveType.Cube)
            {
                return;
            }

            var filter = go.GetComponent<MeshFilter>();
            if (filter != null)
            {
                float metres = MetresOf(mat);
                bool pin = Pinned(mat);
                // The part's edges are rounded (RoundedCube) — same cube, same texture coordinates.
                // From far away the plain tiled cube again (RoundLod): the rounding is under a pixel there.
                var tiled = FormMesh(scale, pin, metres, _placement, 0f, form);
                if (Rounds(scale))
                {
                    RoundLod.Assign(filter, FormMesh(scale, pin, metres, _placement, GameLook.RoundShare, form), tiled, GameLook.RoundShare);
                }
                else
                {
                    filter.sharedMesh = tiled;
                }
            }
        }

        /// <summary>World units one repeat of this material's hide covers (#2860: a coarse hide twice the usual).</summary>
        private float MetresOf(Material mat) => _coat != null ? _coat.MetresOf(mat) : TiledCube.TileMetres;

        /// <summary>True when a part of this material maps v once over its height (the eye band, a countershaded flank).</summary>
        private bool Pinned(Material mat) => _pinV || (_coat != null && _coat.Pins(mat));

        /// <summary>True when a part of this size gets rounded edges — the rounding is on and the part has
        /// a real thickness (an eyelid is built at zero height and scaled up to blink: it keeps the plain cube).</summary>
        private static bool Rounds(Vector3 scale)
            => GameLook.RoundShare > 0f && Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z))) > 0.004f;

        private static readonly Dictionary<(long Shape, long Taper), Mesh> RoundedMeshes = new Dictionary<(long Shape, long Taper), Mesh>();

        /// <summary>The rounded cube for a part of <paramref name="size"/> — one mesh per (repeats, pinning,
        /// placement, proportions, taper): the proportions are quantised to 1/255 of the longest side, so every animal of a
        /// species (and most parts of a kind) share it.</summary>
        private static Mesh RoundedMesh(Vector3 size, bool pinV, float metres, int placement, float share, PartTaper taper = default)
        {
            long key = ShapeKey(size, pinV, metres, placement, share, out var shape, out var cube);
            if (RoundedMeshes.TryGetValue((key, taper.Key), out var cached) && cached != null)
            {
                return cached;
            }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            RoundedCube.Build(shape, RoundedCube.Radius(shape, share), cube.Build(), verts, normals, uvs, tris, taper);
            var mesh = new Mesh { name = taper.IsNone ? "CreatureRoundCube" : "CreatureRoundTaper" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            RoundedMeshes[(key, taper.Key)] = mesh;
            NoteRestPoints(mesh, taper);
            return mesh;
        }

        /// <summary>What a tiled cube is built from, kept back until the mesh is really missing.</summary>
        private readonly struct CubeRepeats
        {
            private readonly int _x, _y, _z, _placement;
            private readonly bool _pinV;

            public CubeRepeats(Vector3 size, bool pinV, float metres, int placement)
            {
                _x = TiledCube.Repeats(Mathf.Abs(size.x), metres);
                _y = TiledCube.Repeats(Mathf.Abs(size.y), metres);
                _z = TiledCube.Repeats(Mathf.Abs(size.z), metres);
                _pinV = pinV;
                _placement = placement;
            }

            public int Key => TiledCube.Key(_x, _y, _z, _pinV, _placement);

            public TiledCube.Data Build() => TiledCube.Build(_x, _y, _z, _pinV, _placement);
        }

        /// <summary>The cache key of a part's proportions, tile repeats and edge radius, with the quantised
        /// <paramref name="shape"/> its mesh is built for (the longest side 1).</summary>
        private static long ShapeKey(Vector3 size, bool pinV, float metres, int placement, float share, out Vector3 shape, out CubeRepeats cube)
        {
            cube = new CubeRepeats(size, pinV, metres, placement);
            float longest = Mathf.Max(1e-6f, Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z))));
            int qx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.x) / longest * 255f), 1, 255);
            int qy = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.y) / longest * 255f), 1, 255);
            int qz = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.z) / longest * 255f), 1, 255);
            shape = new Vector3(qx / 255f, qy / 255f, qz / 255f);
            return (uint)cube.Key | ((long)qx << 20) | ((long)qy << 28) | ((long)qz << 36)
                   | ((long)Mathf.Clamp(Mathf.RoundToInt(share * 100f), 0, 99) << 44);
        }

        // #2831: the part cubes, one shared mesh per (repeats x/y/z, pinned, taper) — see TiledCube.
        private static readonly Dictionary<(int Cube, long Taper), Mesh> TiledMeshes = new Dictionary<(int Cube, long Taper), Mesh>();

        /// <summary>The cube mesh for a part of <paramref name="size"/> (build-space units): the hide repeats once per
        /// <see cref="TiledCube.TileMetres"/> on every face, so a toe and a colossus show the same texel density.</summary>
        private static Mesh TiledMesh(Vector3 size, bool pinV, float metres, int placement, PartTaper taper = default)
        {
            var cube = new CubeRepeats(size, pinV, metres, placement);
            var key = (cube.Key, taper.Key);
            if (TiledMeshes.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var mesh = ToMesh(TiledCube.Tapered(cube.Build(), taper), taper.IsNone ? "CreatureCube" + cube.Key : "CreatureTaper");
            TiledMeshes[key] = mesh;
            NoteRestPoints(mesh, taper);
            return mesh;
        }

        /// <summary>A Unity mesh from the plain arrays.</summary>
        private static Mesh ToMesh(TiledCube.Data d, string name)
        {
            int count = d.Positions.Length / 3;
            var verts = new Vector3[count];
            var normals = new Vector3[count];
            var uvs = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                verts[i] = new Vector3(d.Positions[i * 3], d.Positions[i * 3 + 1], d.Positions[i * 3 + 2]);
                normals[i] = new Vector3(d.Normals[i * 3], d.Normals[i * 3 + 1], d.Normals[i * 3 + 2]);
                uvs[i] = new Vector2(d.Uvs[i * 2], d.Uvs[i * 2 + 1]);
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = d.Triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
