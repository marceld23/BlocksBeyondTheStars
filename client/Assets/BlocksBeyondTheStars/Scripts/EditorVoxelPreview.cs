// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Shared preview helpers for the in-game editors: a dyed (tint) + glowing (emissive) material and the mesh of a form
    /// that is still being drawn. Placed cells are drawn by <see cref="EditorVoxelChunkView"/>, the ghost by
    /// <see cref="EditorGhostMeshes"/>; both build a form turned and tipped as it is stored.
    /// </summary>
    internal static class EditorVoxelPreview
    {
        /// <summary>Builds a unit-cell mesh for a form BITMAP that is not registered anywhere yet — what the
        /// form editor shows while the player is still drawing (#845). Same greedy boxes the world mesher
        /// would emit, so the preview cannot promise a shape the game then renders differently.</summary>
        public static Mesh CustomShapeMesh(string voxels)
        {
            if (!CustomShape.IsValidVoxels(voxels))
            {
                return null;
            }

            var verts = new List<Vector3>();
            var tris = new List<int>();
            int cells = CustomShape.CellCount(voxels); // 1 for a one-block form; every block of a larger one (#1961)
            for (int cell = 0; cell < cells; cell++)
            {
                var (ox, oy, oz) = CustomShape.CellOffset(voxels, cell, 0);
                var offset = new Vector3(ox, oy, oz);
                foreach (var box in CustomShape.Merge(CustomShape.CellVoxels(voxels, cell)))
                {
                    float g = box.Grid;
                    AddBox(verts, tris,
                        offset + new Vector3(box.X0 / g, box.Y0 / g, box.Z0 / g),
                        offset + new Vector3(box.X1 / g, box.Y1 / g, box.Z1 / g));
                }
            }

            if (verts.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = "CustomFormPreview" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A plain lit material for the form preview, created once per session; null only when no
        /// shader at all could be found (the caller then shows no preview rather than throwing).</summary>
        public static Material PreviewMaterial()
        {
            if (_previewMaterial == null)
            {
                // Our own always-included lit shader. URP/Lit was only ever found in the Editor: no asset references
                // it, so every player build stripped it, Shader.Find returned null and new Material(null) threw on
                // each paint stroke in the form editor — no preview, frozen labels (#2136).
                var shader = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color");
                if (shader == null)
                {
                    return null;
                }

                _previewMaterial = new Material(shader) { color = new Color(0.55f, 0.78f, 0.92f) };
            }

            return _previewMaterial;
        }

        private static Material _previewMaterial;

        /// <summary>Six outward-wound quads of an axis-aligned box (as triangles).</summary>
        private static void AddBox(List<Vector3> verts, List<int> tris, Vector3 lo, Vector3 hi)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            Quad(new(lo.x, hi.y, lo.z), new(lo.x, hi.y, hi.z), new(hi.x, hi.y, hi.z), new(hi.x, hi.y, lo.z)); // +Y
            Quad(new(lo.x, lo.y, hi.z), new(lo.x, lo.y, lo.z), new(hi.x, lo.y, lo.z), new(hi.x, lo.y, hi.z)); // -Y
            Quad(new(hi.x, lo.y, lo.z), new(hi.x, hi.y, lo.z), new(hi.x, hi.y, hi.z), new(hi.x, lo.y, hi.z)); // +X
            Quad(new(lo.x, lo.y, hi.z), new(lo.x, hi.y, hi.z), new(lo.x, hi.y, lo.z), new(lo.x, lo.y, lo.z)); // -X
            Quad(new(hi.x, lo.y, hi.z), new(hi.x, hi.y, hi.z), new(lo.x, hi.y, hi.z), new(lo.x, lo.y, hi.z)); // +Z
            Quad(new(lo.x, lo.y, lo.z), new(lo.x, hi.y, lo.z), new(hi.x, hi.y, lo.z), new(hi.x, lo.y, lo.z)); // -Z
        }

        /// <summary>RGB 0xRRGGBB → Unity colour (alpha 1). 0 stays black, callers treat 0 as "no tint".</summary>
        public static Color RgbToColor(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
