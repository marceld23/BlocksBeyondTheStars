// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The build box of a vehicle workshop (#4260), outlined in the world: the box's twelve edges as thin glowing bars, the
    /// four edges of its BOW end in a second colour (the vehicle drives that way), and the driver's seat — the two cells
    /// that must stay free — as a small frame of a third. Drawn for the workshop block the player last aimed at
    /// (<see cref="GameBootstrap.VehicleWorkshopCell"/>), while that block stands and the player is near; the box itself
    /// comes from <see cref="VehicleDesign.BoxBounds"/>, the same arithmetic the server reads the box with. Render-only:
    /// unlit bars without colliders, nothing registered with the world's light or any other system.
    /// </summary>
    public sealed class VehicleWorkshopFrameView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>The frame is drawn while the player is within this many blocks of the workshop block.</summary>
        private const float ShowRange = 24f;

        /// <summary>Seconds between two looks at whether the frame still applies.</summary>
        private const float CheckInterval = 0.25f;

        private const float BarThickness = 0.06f;
        private const float SeatBarThickness = 0.04f;

        private static readonly Color EdgeColor = new Color(0.35f, 0.85f, 1f);
        private static readonly Color BowColor = new Color(1f, 0.78f, 0.25f);
        private static readonly Color SeatColor = new Color(1f, 0.35f, 0.35f);

        private GameObject _root;
        private Material _edgeMat, _bowMat, _seatMat;
        private Vector3Int _builtFor;
        private int _builtFront = int.MinValue;
        private Vector3Int _min;
        private float _nextCheck;

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + CheckInterval;
                Refresh();
            }

            if (_root != null && _root.activeSelf)
            {
                // The box's lowest corner, mapped to the scene lap nearest the player (X and Z wrap).
                _root.transform.position = new Vector3(Game.SceneX(_min.x), _min.y, Game.SceneZ(_min.z));
            }
        }

        /// <summary>Shows, rebuilds or hides the frame for the block the player last aimed at.</summary>
        private void Refresh()
        {
            if (GameBootstrap.HudHidden || Game.VehicleWorkshopCell is not { } cell || Game.World == null || Game.Content == null)
            {
                Hide();
                return;
            }

            var p = Game.PlayerPosition;
            float dx = Game.SceneX(cell.x + 0.5) - p.x;
            float dy = cell.y + 0.5f - p.y;
            float dz = Game.SceneZ(cell.z + 0.5) - p.z;
            if (dx * dx + dy * dy + dz * dz > ShowRange * ShowRange)
            {
                Hide(); // far away: the frame comes back when the player returns (the cell is kept)
                return;
            }

            var def = Game.Content.BlockById(Game.World.GetBlock(cell.x, cell.y, cell.z));
            if (def == null || def.Key != VehicleDesign.WorkshopBlock)
            {
                Game.VehicleWorkshopCell = null; // mined, or the world changed: nothing to outline
                Hide();
                return;
            }

            int front = CubeFacing.FrontOf(Game.World.GetShape(cell.x, cell.y, cell.z));
            if (_root == null || cell != _builtFor || front != _builtFront)
            {
                Rebuild(cell, front);
            }

            _root.SetActive(true);
        }

        private void Hide()
        {
            if (_root != null && _root.activeSelf)
            {
                _root.SetActive(false);
            }
        }

        /// <summary>Builds the bars for the workshop block on <paramref name="cell"/> whose front is
        /// <paramref name="front"/>, in a root that sits on the box's lowest corner.</summary>
        private void Rebuild(Vector3Int cell, int front)
        {
            if (_root != null)
            {
                Destroy(_root);
            }

            _builtFor = cell;
            _builtFront = front;
            VehicleDesign.BoxBounds(cell.x, cell.y, cell.z, front, out var min, out int sizeX, out int sizeZ);
            _min = new Vector3Int(min.X, min.Y, min.Z);
            _root = new GameObject("VehicleWorkshopFrame");
            _root.transform.SetParent(transform, false);

            EnsureMaterials();
            VehicleDesign.Axes(front, out int bx, out int bz, out _, out _);
            var size = new Vector3(sizeX, VehicleDesign.Height, sizeZ);
            AddBoxEdges(Vector3.zero, size, BarThickness, a => OnBowFace(a, size, bx, bz) ? _bowMat : _edgeMat);

            // The driver's seat: the two cells above the middle of the floor, as one 1 × 2 × 1 frame.
            var seat = VehicleDesign.BoxCell(cell.x, cell.y, cell.z, front, 1, 1, 2);
            var seatMin = new Vector3(seat.X - min.X, seat.Y - min.Y, seat.Z - min.Z);
            AddBoxEdges(seatMin, new Vector3(1f, 2f, 1f), SeatBarThickness, _ => _seatMat);
        }

        /// <summary>Whether an edge (by its midpoint <paramref name="mid"/>) lies on the box's bow end: the face the bow
        /// direction (<paramref name="bx"/>, <paramref name="bz"/>) points at.</summary>
        private static bool OnBowFace(Vector3 mid, Vector3 size, int bx, int bz)
        {
            if (bx != 0)
            {
                return Mathf.Abs(mid.x - (bx > 0 ? size.x : 0f)) < 0.01f;
            }

            return Mathf.Abs(mid.z - (bz > 0 ? size.z : 0f)) < 0.01f;
        }

        /// <summary>The twelve edges of the box from <paramref name="min"/> with <paramref name="size"/>, each a thin bar in
        /// the material <paramref name="pick"/> chooses from the edge's midpoint (relative to <paramref name="min"/>).</summary>
        private void AddBoxEdges(Vector3 min, Vector3 size, float thickness, System.Func<Vector3, Material> pick)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3;
                int v = (axis + 2) % 3;
                for (int i = 0; i < 2; i++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        var mid = Vector3.zero;
                        mid[axis] = size[axis] * 0.5f;
                        mid[u] = i * size[u];
                        mid[v] = j * size[v];
                        var scale = Vector3.one * thickness;
                        scale[axis] = size[axis] + thickness;
                        AddBar(min + mid, scale, pick(mid));
                    }
                }
            }
        }

        private void AddBar(Vector3 localCentre, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Bar";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = localCentre;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void EnsureMaterials()
        {
            if (_edgeMat != null)
            {
                return;
            }

            _edgeMat = MakeMaterial(EdgeColor);
            _bowMat = MakeMaterial(BowColor);
            _seatMat = MakeMaterial(SeatColor);
        }

        /// <summary>An unlit colour — the engine glow's recipe (<c>SpeederView</c>): the bars read the same by day and night.</summary>
        private static Material MakeMaterial(Color color)
        {
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("BlocksBeyondTheStars/VertexColorOpaque");
            return new Material(shader) { color = ShaderColor.Srgb(color) };
        }

        private void OnDestroy()
        {
            if (_root != null)
            {
                Destroy(_root);
            }

            foreach (var material in new[] { _edgeMat, _bowMat, _seatMat })
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }
        }
    }
}
