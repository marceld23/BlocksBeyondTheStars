// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The frames around the lamps of a light switch (#4745): one around every connected lamp and a warm one around the lamp of
    /// the chosen row, or under the crosshair. One small mesh of plain bars in one draw call, the same on every graphics
    /// preset; it is built again when something changed, and twice a second for a lamp that went and for the world's seam.
    /// </summary>
    public sealed class LampFrames : MonoBehaviour
    {
        public GameBootstrap Game;

        private const float Out = 0.03f;    // the frame stands just outside the block …
        private const float Bar = 0.045f;   // … and its bars are this thick
        private const float RebuildSeconds = 0.5f;

        private static readonly Color32 Connected = new Color32(102, 209, 255, 235);
        private static readonly Color32 Chosen = new Color32(255, 180, 40, 245);

        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _tris = new List<int>();
        private GameObject _go;
        private Mesh _mesh;
        private Material _mat;
        private LightSwitchLamps _list;
        private Vector3i? _chosen;
        private float _builtAt;

        /// <summary>Shows the frames of <paramref name="list"/>, or none with null. Called every frame.</summary>
        public void Show(LightSwitchLamps list, Vector3i? chosen)
        {
            if (list == null || Game == null || Game.SpaceViewActive || GameBootstrap.HudHidden)
            {
                _list = null;
                if (_go != null && _go.activeSelf)
                {
                    _go.SetActive(false);
                }

                return;
            }

            if (ReferenceEquals(list, _list) && System.Nullable.Equals(chosen, _chosen) && Time.unscaledTime - _builtAt < RebuildSeconds)
            {
                return;
            }

            _list = list;
            _chosen = chosen;
            _builtAt = Time.unscaledTime;
            Rebuild();
        }

        private void Rebuild()
        {
            EnsureMesh();
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();
            foreach (var lamp in _list.Lamps)
            {
                var cell = new Vector3i(lamp.X, lamp.Y, lamp.Z);
                if (lamp.Picked && !IsChosen(cell))
                {
                    AddFrame(cell, Connected);
                }
            }

            if (_chosen is { } chosen)
            {
                AddFrame(chosen, Chosen);
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
            _go.SetActive(_verts.Count > 0);
        }

        /// <summary>The aimed cell may count on past the world's seam where the list does not: compared where they are drawn.</summary>
        private bool IsChosen(Vector3i cell)
            => _chosen is { } c && (c.Equals(cell) || (_list.Frame.Length == 0 && c.Y == cell.Y
                && (Game.ScenePos(c.X, c.Y, c.Z) - Game.ScenePos(cell.X, cell.Y, cell.Z)).sqrMagnitude < 0.25f));

        /// <summary>The block of a cell of the world, or of the parked ship <paramref name="frame"/> names, and the scene position
        /// of its corner. False when that ship is not here.</summary>
        public static bool BlockAt(GameBootstrap game, string frame, Vector3i cell, out Vector3 corner, out BlockId block)
        {
            if (string.IsNullOrEmpty(frame))
            {
                corner = game.ScenePos(cell.X, cell.Y, cell.Z);
                block = game.World != null ? game.World.GetBlock(cell.X, cell.Y, cell.Z) : BlockId.Air;
                return true;
            }

            foreach (var ship in game.LandedShips.Values)
            {
                if (ship.StructureId == frame)
                {
                    corner = game.ScenePos(ship.Origin.X + cell.X, ship.Origin.Y + cell.Y, ship.Origin.Z + cell.Z);
                    block = ship.Get(cell);
                    return true;
                }
            }

            corner = default;
            block = BlockId.Air;
            return false;
        }

        private void AddFrame(Vector3i cell, Color32 color)
        {
            if (!BlockAt(Game, _list.Frame, cell, out var corner, out var block) || Game.Content == null
                || !LightSwitchRules.IsSwitchable(Game.Content, Game.Content.BlockById(block)))
            {
                return; // the lamp is gone
            }

            var lo = corner - (Vector3.one * Out);
            float size = 1f + (2f * Out);
            for (int axis = 0; axis < 3; axis++)
            {
                for (int side = 0; side < 4; side++)
                {
                    var from = Vector3.zero;
                    var to = Vector3.one * Bar;
                    to[axis] = size;
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float du = (side & 1) != 0 ? size - Bar : 0f, dv = (side & 2) != 0 ? size - Bar : 0f;
                    from[u] += du;
                    to[u] += du;
                    from[v] += dv;
                    to[v] += dv;
                    AddBar(lo + from, lo + to, color);
                }
            }
        }

        private void AddBar(Vector3 lo, Vector3 hi, Color32 color)
        {
            int i = _verts.Count;
            for (int k = 0; k < 8; k++)
            {
                _verts.Add(new Vector3((k & 1) != 0 ? hi.x : lo.x, (k & 2) != 0 ? hi.y : lo.y, (k & 4) != 0 ? hi.z : lo.z));
                _colors.Add(color);
            }

            Quad(i, 0, 2, 3, 1); // -Z
            Quad(i, 5, 7, 6, 4); // +Z
            Quad(i, 4, 6, 2, 0); // -X
            Quad(i, 1, 3, 7, 5); // +X
            Quad(i, 2, 6, 7, 3); // +Y
            Quad(i, 4, 0, 1, 5); // -Y
        }

        private void Quad(int first, int a, int b, int c, int d)
        {
            _tris.Add(first + a);
            _tris.Add(first + b);
            _tris.Add(first + c);
            _tris.Add(first + a);
            _tris.Add(first + c);
            _tris.Add(first + d);
        }

        private void EnsureMesh()
        {
            if (_go != null)
            {
                return;
            }

            // Vertex colours need this Always-Included shader, as in CrystalNetView.
            var shader = Shader.Find("BlocksBeyondTheStars/ParticleAlpha") ?? Shader.Find("Unlit/Transparent");
            _mat = new Material(shader) { renderQueue = 3050 };
            _go = new GameObject("LampFrames");
            _go.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "LampFrames" };
            _mesh.MarkDynamic();
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = _go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }

            if (_mat != null)
            {
                Destroy(_mat);
            }
        }
    }
}
