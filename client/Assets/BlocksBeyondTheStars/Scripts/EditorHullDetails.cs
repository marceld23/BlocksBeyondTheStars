// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The bells and raised plates (#4763, #4764) over the cells of the ship editor, from the same plan the game draws them with. One
    /// mesh in the editor's own shading without a collider: the pointer still meets the blocks.
    /// </summary>
    internal sealed class EditorHullDetails
    {
        private readonly Transform _parent;
        private readonly Material _material;
        private readonly List<HullQuad> _quads = new List<HullQuad>();
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>(), _flags = new List<Vector2>();
        private readonly List<int> _tris = new List<int>();
        private GameObject _go;
        private Mesh _mesh;

        public EditorHullDetails(Transform parent, Material material)
        {
            _parent = parent;
            _material = material;
        }

        /// <summary>The block a cell of the ship editor becomes on the ship, for the plan: an element or a station has a mark of its
        /// own there. 0 = nothing the plan has to know.</summary>
        public static ushort BlockOf(GameContent content, string kind, string id)
        {
            if (content == null || id == "hatch")
            {
                return 0;
            }

            string key = kind == "station" ? ShipCellBlocks.StationBlockKey(id) : id == "engine" ? ShipCellBlocks.EngineNozzleBlock : id;
            var block = content.GetBlock(key) ?? content.GetBlock(ShipCellBlocks.StationBlockKey("console"));
            return block?.NumericId.Value ?? 0;
        }

        /// <summary>Draws the details of the cells as they stand now.</summary>
        public void Rebuild(IReadOnlyDictionary<Vector3i, EditorVoxelChunkView.Cell> cells, BlockTextureAtlas atlas)
        {
            var content = atlas?.Content;
            var list = new List<HullCell>();
            foreach (var kv in cells)
            {
                if (kv.Value.HullBlock != 0)
                {
                    var c = kv.Value.Color;
                    int colour = HullCell.LookOf((Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f),
                        kv.Value.Glow ? 1 : 0);
                    list.Add(new HullCell(kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Value.HullBlock, kv.Value.Shape, colour));
                }
            }

            _verts.Clear();
            _colors.Clear();
            _uvs.Clear();
            _flags.Clear();
            _tris.Clear();
            if (content != null && list.Count > 0)
            {
                var plan = HullDetailPlan.Build(list, content, new HullDetailOptions { Level = HullDetails.LevelNow, Belly = false });
                foreach (var bell in plan.Bells)
                {
                    _quads.Clear();
                    HullDetailGeometry.AddBell(_quads, in bell, plan.Level);
                    Append(Color.white, default);
                }

                foreach (var plate in plan.Plates)
                {
                    _quads.Clear();
                    HullDetailGeometry.AddPlate(_quads, in plate, plan.Level);
                    var cell = cells[plate.Anchor];
                    Append(cell.Color, cell.Textured ? cell.Uv : default);
                }
            }

            Upload();
        }

        public void Dispose()
        {
            if (_mesh != null)
            {
                EditorSceneKit.Discard(_mesh);
            }

            if (_go != null)
            {
                EditorSceneKit.Discard(_go);
            }
        }

        private void Append(Color colour, Rect tile)
        {
            foreach (var quad in _quads)
            {
                int first = _verts.Count, corners = quad.IsTriangle ? 3 : 4;
                Vector3 a = At(quad.A), b = At(quad.B), c = At(quad.C), d = At(quad.D);
                float side = Mathf.Clamp(0.76f + (0.24f * Vector3.Cross(b - a, c - a).normalized.y), 0.5f, 1f);
                bool textured = quad.Part == HullPart.Plate && tile.width > 0f;
                for (int i = 0; i < corners; i++)
                {
                    float shade = quad.Part == HullPart.Throat ? 1f : side * (i < 2 ? quad.ShadeAb : quad.ShadeCd);
                    Color own = quad.Part switch
                    {
                        HullPart.Mount => new Color(0.42f, 0.44f, 0.47f),
                        HullPart.Bell => new Color(0.5f, 0.52f, 0.55f),
                        HullPart.Rim => new Color(0.32f, 0.33f, 0.36f),
                        HullPart.Lining => new Color(0.24f, 0.22f, 0.21f),
                        HullPart.Throat => new Color(0.6f, 0.85f, 1f),
                        HullPart.VentFloor => colour * 0.15f,
                        _ => textured ? colour : colour * 0.45f,
                    };
                    _verts.Add(i == 0 ? a : i == 1 ? b : i == 2 ? c : d);
                    _colors.Add(new Color(own.r * shade, own.g * shade, own.b * shade, 1f));
                    _uvs.Add(textured ? ChunkMesher.PlainPoint(tile, i is 1 or 2 ? 1f : 0f, i >= 2 ? 1f : 0f) : Vector2.zero);
                    _flags.Add(new Vector2(textured ? 1f : 0f, 0f));
                }

                _tris.Add(first);
                _tris.Add(first + 1);
                _tris.Add(first + 2);
                if (corners == 4)
                {
                    _tris.Add(first);
                    _tris.Add(first + 2);
                    _tris.Add(first + 3);
                }
            }
        }

        private void Upload()
        {
            if (_go == null)
            {
                if (_verts.Count == 0)
                {
                    return;
                }

                _mesh = new Mesh { name = "EditorHullDetails", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                _go = new GameObject("HullDetails", typeof(MeshFilter), typeof(MeshRenderer));
                _go.transform.SetParent(_parent, false);
                _go.GetComponent<MeshFilter>().sharedMesh = _mesh;
                _go.GetComponent<MeshRenderer>().sharedMaterial = _material;
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetUVs(1, _flags);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private static Vector3 At(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
