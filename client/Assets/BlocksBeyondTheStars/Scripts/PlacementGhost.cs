// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The translucent placement preview (#863): while a rotatable block is held, the exact form + pending
    /// orientation hovers in the cell a right-click would fill, so "which way is it turned?" is answered by
    /// looking instead of by decoding a HUD label. Uses the same <see cref="BlockShapeGeometry"/> the world
    /// mesher renders with — built-in and player-designed forms alike — so the ghost can never promise a
    /// silhouette the placed block then betrays. A custom form this client has no geometry for previews as
    /// a plain cube, which is exactly what the server would place.
    /// </summary>
    internal sealed class PlacementGhost
    {
        // The hologram blue every other energy visual uses (base shield, door fields), a bit fainter — the
        // ghost must read as "not there yet", never as a placed glass block.
        private static readonly Color GhostColor = new Color(0.55f, 0.85f, 1f, 0.35f);

        private GameObject _go;
        private MeshFilter _filter;
        private Mesh _mesh;
        private int _builtKey = int.MinValue;

        /// <summary>Shows the ghost for a shape + orientation at a world cell, rebuilding the mesh only when
        /// the (shape, yaw, up-face) combination actually changed — moving the aim just moves the object.</summary>
        public void Show(Vector3Int cell, int shapeIndex, int yaw, int upFace)
        {
            if (_go == null)
            {
                Create();
            }

            int key = ((shapeIndex & ShapeCode.MaxShapeIndex) << 5) | ((upFace & 7) << 2) | (yaw & 3);
            if (key != _builtKey)
            {
                _builtKey = key;
                BuildMesh(shapeIndex, yaw, upFace);
            }

            _go.transform.position = new Vector3(cell.x, cell.y, cell.z);
            _go.SetActive(true);
        }

        /// <summary>Shows a cube block that has a FRONT (#2124) — a vending machine, a forge, a watcher — with an arrow
        /// standing out of the face that will be its front, so "which way will the screen look?" is answered before the
        /// click. <paramref name="frontFace"/> is a <see cref="CubeFacing"/> face index (2..5).</summary>
        public void ShowFacingCube(Vector3Int cell, int frontFace)
        {
            if (_go == null)
            {
                Create();
            }

            // Facing keys sit above every (shape, yaw, up-face) key (at most 255 << 5 | 31 with the 8-bit form index of
            // #4334) and apart from the doors (< 0).
            int key = 0x10000 + frontFace;
            if (key != _builtKey)
            {
                _builtKey = key;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                UnitBox(verts, tris);
                FrontArrow(verts, tris, frontFace);
                _mesh.Clear();
                _mesh.SetVertices(verts);
                _mesh.SetTriangles(tris, 0);
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();
            }

            _go.transform.position = new Vector3(cell.x, cell.y, cell.z);
            _go.SetActive(true);
        }

        /// <summary>#2683: shows a torch (<paramref name="lantern"/> false) or a lantern as it will be fixed in the cell —
        /// on the wall, standing, or a lantern on its chain (<paramref name="mount"/>, the up-face
        /// <see cref="PropShapes.LightMountOf(int, bool)"/> reads; -1 = standing). Built from the same
        /// <see cref="LightMountGeometry"/> cards the mesher draws the placed light with, translucent and two-sided.</summary>
        public void ShowLight(Vector3Int cell, bool lantern, int mount)
        {
            if (_go == null)
            {
                Create();
            }

            // Light keys sit above the facing-cube keys (0x10000 + face) and apart from the doors (< 0).
            int key = 0x20000 + ((lantern ? 1 : 0) << 4) + (mount + 1);
            if (key != _builtKey)
            {
                _builtKey = key;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                foreach (var card in LightMountGeometry.Build(lantern, mount))
                {
                    var a = new Vector3(card.A.X, card.A.Y, card.A.Z);
                    var b = new Vector3(card.B.X, card.B.Y, card.B.Z);
                    var c = new Vector3(card.C.X, card.C.Y, card.C.Z);
                    var d = new Vector3(card.D.X, card.D.Y, card.D.Z);

                    // Front and back as separate vertices, so each side keeps its own normal.
                    int i = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                    int j = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
                    tris.Add(j); tris.Add(j + 2); tris.Add(j + 3);
                }

                _mesh.Clear();
                _mesh.SetVertices(verts);
                _mesh.SetTriangles(tris, 0);
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();
            }

            _go.transform.position = new Vector3(cell.x, cell.y, cell.z);
            _go.SetActive(true);
        }

        /// <summary>A flat pyramid on the middle of the front face, its tip pointing out — the "this side" marker. #2267: the
        /// top (0) and bottom (1) faces too, for a Crystal Net device pointed up or down.</summary>
        private static void FrontArrow(List<Vector3> verts, List<int> tris, int frontFace)
        {
            var (dx, dy, dz) = ShapeCode.FaceDirection(frontFace);
            var n = new Vector3(dx, dy, dz);
            var centre = new Vector3(0.5f, 0.5f, 0.5f) + (n * 0.5f);
            var side = dy != 0 ? Vector3.right : new Vector3(dz, 0f, -dx); // along the face
            var up = dy != 0 ? Vector3.forward : Vector3.up;
            const float h = 0.22f;
            Vector3 a = centre + ((-side - up) * h), b = centre + ((-side + up) * h);
            Vector3 c = centre + ((side + up) * h), d = centre + ((side - up) * h);
            Vector3 tip = centre + (n * 0.32f);
            Vector3 inside = centre + (n * 0.1f);

            void Tri(Vector3 p, Vector3 q, Vector3 r)
            {
                // Wind every facet outward (away from a point inside the pyramid) whatever the front's direction.
                Vector3 mid = (p + q + r) / 3f;
                if (Vector3.Dot(Vector3.Cross(q - p, r - p), mid - inside) < 0f)
                {
                    (q, r) = (r, q);
                }

                int i = verts.Count;
                verts.Add(p); verts.Add(q); verts.Add(r);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            Tri(a, b, tip);
            Tri(b, c, tip);
            Tri(c, d, tip);
            Tri(d, a, tip);
        }

        /// <summary>Shows a closed door of <paramref name="kind"/> (width 1) in a world cell, turned for the wall
        /// axis (#1975): the door the server will hang when the held door block is placed here. The mesh comes from
        /// the shared <see cref="DoorGeometry"/>, so the hologram cannot promise a door the world then hangs differently.
        /// <paramref name="withField"/> adds an energy door's field (#2607: out in space a closed energy door shows it).</summary>
        public void ShowDoor(Vector3Int cell, string kind, bool axisX, bool withField = false)
        {
            if (_go == null)
            {
                Create();
            }

            // Door keys live below zero, apart from the (shape, yaw, up-face) keys of block ghosts.
            int kindIndex = kind switch { DoorBlocks.Slide => 0, DoorBlocks.Wood => 1, DoorBlocks.Energy => 2, _ => 3 };
            int key = -1 - (kindIndex * 4 + (withField ? 2 : 0) + (axisX ? 1 : 0));
            if (key != _builtKey)
            {
                _builtKey = key;
                var verts = new List<Vector3>();
                var cols = new List<Color>();
                var tris = new List<int>();
                DoorMesh.Append(verts, cols, tris, DoorGeometry.Closed(kind, 1f), axisX, Vector3.zero, _ => Color.white, withField);
                _mesh.Clear();
                _mesh.SetVertices(verts);
                _mesh.SetTriangles(tris, 0);
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();
            }

            // The door's origin is the doorway centre on the floor, not the cell's min corner.
            _go.transform.position = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
            _go.SetActive(true);
        }

        /// <summary>#2119: the same closed door, placed by a world position and rotation — for a door built onto a ship
        /// floating in space, whose grid turns with the ship instead of lining up with the world (#2607: or onto a station).</summary>
        public void ShowDoorAt(Vector3 position, Quaternion rotation, string kind, bool axisX, bool withField = false)
        {
            ShowDoor(Vector3Int.zero, kind, axisX, withField);
            _go.transform.SetPositionAndRotation(position, rotation);
        }

        public void Hide()
        {
            if (_go != null && _go.activeSelf)
            {
                _go.SetActive(false);
            }
        }

        /// <summary>Tears the ghost down with its owner (scene unload / controller destroyed).</summary>
        public void Destroy()
        {
            if (_mesh != null)
            {
                Object.Destroy(_mesh);
                _mesh = null;
            }

            if (_go != null)
            {
                Object.Destroy(_go);
                _go = null;
            }
        }

        private void Create()
        {
            _go = new GameObject("PlacementGhost");
            _filter = _go.AddComponent<MeshFilter>();
            var renderer = _go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // The project's translucent-runtime-mesh pattern (BaseShieldView, DoorView): the Cloud shader is
            // in Always-Included Shaders, so Shader.Find survives build stripping.
            var shader = Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(shader);
            mat.SetColor(Shader.PropertyToID("_Color"), ShaderColor.Srgb(GhostColor));
            mat.renderQueue = 3001; // over the world + fluids, so the preview never vanishes into a wall
            renderer.sharedMaterial = mat;

            _mesh = new Mesh { name = "PlacementGhost" };
            _filter.sharedMesh = _mesh;
        }

        private void BuildMesh(int shapeIndex, int yaw, int upFace)
        {
            // A player form over several blocks (#1961) turns but never tips — the server pins it upright, so the
            // ghost must not promise a tilt. Its further blocks are drawn below, like the bed's foot half.
            string formVoxels = null;
            if (ShapeCode.IsCustomShape(shapeIndex) && BlockShapeGeometry.TryGetCustomVoxels(shapeIndex, out string registered)
                && CustomShape.IsMulti(registered))
            {
                formVoxels = registered;
                upFace = ShapeCode.UpPlusY;
            }

            var faces = BlockShapeGeometry.Build(shapeIndex, yaw, upFace);
            var verts = new List<Vector3>();
            var tris = new List<int>();

            void Add(BlockShapeGeometry.Face f)
            {
                int b = verts.Count;
                verts.Add(f.A); verts.Add(f.B); verts.Add(f.C);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                if (f.IsQuad)
                {
                    verts.Add(f.D);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            if (faces != null && faces.Count > 0)
            {
                foreach (var f in faces)
                {
                    Add(f);
                }

                if (formVoxels != null)
                {
                    // Every block the form will take — the server refuses the place when one of them is not
                    // free, so a ghost block inside a wall is the warning itself.
                    int cells = CustomShape.CellCount(formVoxels);
                    for (int cell = 1; cell < cells; cell++)
                    {
                        var part = BlockShapeGeometry.Build(shapeIndex, yaw, upFace, cell);
                        if (part == null)
                        {
                            continue;
                        }

                        var (ox, oy, oz) = CustomShape.CellOffset(formVoxels, cell, yaw);
                        var offset = new Vector3(ox, oy, oz);
                        foreach (var f in part)
                        {
                            Add(f.Map(p => p + offset));
                        }
                    }
                }

                // A bed is two cells (#1846): preview the foot half on the cell the head's yaw points to, so
                // "where does the other half go?" is answered by looking. The server refuses the place when
                // that cell is not free, so a ghost foot inside a wall is the warning itself.
                if (shapeIndex == (int)BlockShape.BedHead
                    && FurnitureShapes.TryBedPartnerOffset(ShapeCode.Pack(shapeIndex, yaw, upFace), out int dx, out int dz))
                {
                    var foot = BlockShapeGeometry.Build((int)BlockShape.BedFoot, yaw, upFace);
                    var shift = new Vector3(dx, 0f, dz);
                    if (foot != null)
                    {
                        foreach (var f in foot)
                        {
                            Add(f.Map(p => p + shift));
                        }
                    }
                }
            }
            else
            {
                // Cube geometry (or a custom form whose voxels never arrived): a plain unit box.
                UnitBox(verts, tris);
            }

            _mesh.Clear();
            _mesh.SetVertices(verts);
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        /// <summary>Six outward-wound quads of the unit cell [0,1]³ (as triangles).</summary>
        private static void UnitBox(List<Vector3> verts, List<int> tris)
        {
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            Quad(new(0, 1, 0), new(0, 1, 1), new(1, 1, 1), new(1, 1, 0)); // +Y
            Quad(new(0, 0, 1), new(0, 0, 0), new(1, 0, 0), new(1, 0, 1)); // -Y
            Quad(new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1)); // +X
            Quad(new(0, 0, 1), new(0, 1, 1), new(0, 1, 0), new(0, 0, 0)); // -X
            Quad(new(1, 0, 1), new(1, 1, 1), new(0, 1, 1), new(0, 0, 1)); // +Z
            Quad(new(0, 0, 0), new(0, 1, 0), new(1, 1, 0), new(1, 0, 0)); // -Z
        }
    }
}
