// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Builds a player ship's 1:1 voxel mesh from the server's <c>SpaceShipDesign</c> — using the same block
    /// atlas + <see cref="ChunkMesher"/> the flight view uses — so the in-menu ship preview shows the REAL ship
    /// the player flies (and other players see) instead of a placeholder silhouette. Mirrors SpaceView's voxel
    /// build, minus the flight-only FX + collision bookkeeping (a preview needs neither). Static + self-contained.
    /// </summary>
    public static class ShipMeshBuilder
    {
        /// <summary>True if a design carries any blocks to mesh.</summary>
        public static bool HasDesign(BlocksBeyondTheStars.Networking.Messages.SpaceShipDesign d)
            => d != null && d.Block != null && d.Block.Length > 0;

        /// <summary>Per-block paint resolver for ship meshes (item 32): the ship's hull colour for the
        /// paintable hull block (<c>iron_wall</c>), black (= unpainted) for every other block. The colour is
        /// converted at this boundary (<see cref="ShaderColor.Srgb"/>) because the mesher writes it raw into
        /// the mesh's tint stream.</summary>
        public static System.Func<BlockId, Color> HullPaint(GameContent content, Color hull)
        {
            var tint = ShaderColor.Srgb(hull);
            return id => content.BlockById(id)?.Key == "iron_wall" ? tint : Color.black;
        }

        /// <summary>Builds the centred voxel ship under <paramref name="parent"/> and reports its largest
        /// dimension via <paramref name="extent"/> (so a preview can frame its camera to any ship size). When
        /// <paramref name="hull"/> is an opaque colour the hull blocks are painted with it (item 32). Returns
        /// null when the design or the block atlas/material isn't ready (caller falls back to a placeholder).
        /// <paramref name="engineRgb"/> = the glow in the bells of its engines (#4763), the colour of the caller's plumes.</summary>
        public static GameObject BuildVoxelShip(GameBootstrap game, Transform parent,
            BlocksBeyondTheStars.Networking.Messages.SpaceShipDesign d, out float extent, Color hull = default,
            int engineRgb = HullDetailPlan.EngineBlue)
            => BuildVoxelShip(game?.Content, game?.Atlas, game?.ChunkMaterial, game?.ChunkMaterialTransparent,
                parent, d, out extent, hull, engineRgb);

        /// <summary>Game-less overload: builds the voxel ship straight from the block atlas + chunk materials, so the
        /// menu attract scene (which has no <see cref="GameBootstrap"/>) can render the SAME real voxel ship the
        /// flight view does. The in-game overload forwards here. Returns null when any piece is missing.</summary>
        public static GameObject BuildVoxelShip(GameContent content, BlockTextureAtlas atlas,
            Material chunkMat, Material chunkMatTransparent, Transform parent,
            BlocksBeyondTheStars.Networking.Messages.SpaceShipDesign d, out float extent, Color hull = default,
            int engineRgb = HullDetailPlan.EngineBlue)
        {
            extent = 2f;
            if (content == null || atlas == null || chunkMat == null || !HasDesign(d))
            {
                return null;
            }

            var cells = new Dictionary<Vector3i, BlockId>(d.Block.Length);
            // Authored per-voxel dye/glow + shape ride parallel arrays (empty for plain hulls).
            var mods = new Dictionary<Vector3i, (int Tint, int Glow)>();
            var shapes = new Dictionary<Vector3i, int>();
            bool hasTint = d.Tint != null && d.Tint.Length == d.Block.Length;
            bool hasGlow = d.Glow != null && d.Glow.Length == d.Block.Length;
            bool hasShape = d.Shape != null && d.Shape.Length == d.Block.Length;
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < d.Block.Length; i++)
            {
                int bx = d.X[i], by = d.Y[i], bz = d.Z[i];
                var key = new Vector3i(bx, by, bz);
                cells[key] = new BlockId(d.Block[i]);
                int tint = hasTint ? d.Tint[i] : 0, glow = hasGlow ? d.Glow[i] : 0;
                if (tint != 0 || glow != 0) mods[key] = (tint, glow);
                if (hasShape && d.Shape[i] != 0) shapes[key] = d.Shape[i];
                if (bx < minX) minX = bx; if (by < minY) minY = by; if (bz < minZ) minZ = bz;
                if (bx > maxX) maxX = bx; if (by > maxY) maxY = by; if (bz > maxZ) maxZ = bz;
            }

            var centre = new Vector3((minX + maxX + 1) * 0.5f, (minY + maxY + 1) * 0.5f, (minZ + maxZ + 1) * 0.5f);
            extent = Mathf.Max(maxX - minX + 1, Mathf.Max(maxY - minY + 1, maxZ - minZ + 1));

            var ship = new GameObject("VoxelShip");
            ship.transform.SetParent(parent, false);
            var details = HullDetails.PlanFor(content, cells, mods, shapes, new HullDetailOptions { Level = HullDetails.LevelNow, EngineRgb = engineRgb });
            BuildVoxChunks(content, atlas, chunkMat, chunkMatTransparent, ship.transform, cells, centre,
                hull.a > 0f ? HullPaint(content, hull) : null, details, mods, shapes);
            return ship;
        }

        /// <summary>Where a design's engine plumes go (#2162), in the centred ship-local frame <c>BuildVoxelShip</c>
        /// meshes in: one point per engine (see <see cref="ShipExhausts"/>) just behind its rear face, with its plume
        /// size. Empty when there is no design.</summary>
        public static List<(Vector3 Local, float Size)> ExhaustPoints(GameContent content,
            BlocksBeyondTheStars.Networking.Messages.SpaceShipDesign d)
        {
            if (content == null || !HasDesign(d))
            {
                return new List<(Vector3 Local, float Size)>();
            }

            var cells = new Dictionary<Vector3i, BlockId>(d.Block.Length);
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < d.Block.Length; i++)
            {
                int bx = d.X[i], by = d.Y[i], bz = d.Z[i];
                cells[new Vector3i(bx, by, bz)] = new BlockId(d.Block[i]);
                if (bx < minX) minX = bx; if (by < minY) minY = by; if (bz < minZ) minZ = bz;
                if (bx > maxX) maxX = bx; if (by > maxY) maxY = by; if (bz > maxZ) maxZ = bz;
            }

            var centre = new Vector3((minX + maxX + 1) * 0.5f, (minY + maxY + 1) * 0.5f, (minZ + maxZ + 1) * 0.5f);
            return ExhaustPoints(content, cells, centre, ShapesOf(d));
        }

        /// <summary>The forms of a design's blocks by cell; empty when all are cubes.</summary>
        public static Dictionary<Vector3i, int> ShapesOf(BlocksBeyondTheStars.Networking.Messages.SpaceShipDesign d)
        {
            var shapes = new Dictionary<Vector3i, int>();
            for (int i = 0; d.Shape != null && d.Shape.Length == d.Block.Length && i < d.Shape.Length; i++)
            {
                if (d.Shape[i] != 0)
                {
                    shapes[new Vector3i(d.X[i], d.Y[i], d.Z[i])] = d.Shape[i];
                }
            }

            return shapes;
        }

        /// <summary>The exhaust points of an already indexed hull (the flight view's own ship), centred on
        /// <paramref name="centre"/>. A hull without any open engine nozzle (a bare custom build) gets plumes at its
        /// lower rear corners, where the stock ships carry theirs — never the middle of the stern, which is where the
        /// boarding door sits. An engine block with a form (<paramref name="shapes"/>) is a gun and gives no plume (#4763).</summary>
        public static List<(Vector3 Local, float Size)> ExhaustPoints(GameContent content,
            Dictionary<Vector3i, BlockId> cells, Vector3 centre, Dictionary<Vector3i, int> shapes = null)
        {
            var points = new List<(Vector3 Local, float Size)>();
            if (content == null || cells == null || cells.Count == 0)
            {
                return points;
            }

            var engines = new List<(int X, int Y, int Z)>();
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;
            foreach (var kv in cells)
            {
                var p = kv.Key;
                if (p.X < minX) minX = p.X; if (p.Y < minY) minY = p.Y; if (p.Z < minZ) minZ = p.Z;
                if (p.X > maxX) maxX = p.X; if (p.Y > maxY) maxY = p.Y;
                if (HullDetails.IsEngine(content, kv.Value, p, shapes))
                {
                    engines.Add((p.X, p.Y, p.Z));
                }
            }

            foreach (var e in ShipExhausts.Find(engines, (x, y, z) => cells.ContainsKey(new Vector3i(x, y, z))))
            {
                points.Add((new Vector3(e.X, e.Y, e.Z - 0.1f) - centre, e.Size));
            }

            if (points.Count > 0)
            {
                return points;
            }

            int y0 = Mathf.Min(minY + 1, maxY);
            if (maxX - minX >= 2)
            {
                points.Add((new Vector3(minX + 0.5f, y0 + 0.5f, RearZ(cells, minX, y0, minZ) - 0.1f) - centre, 1f));
                points.Add((new Vector3(maxX + 0.5f, y0 + 0.5f, RearZ(cells, maxX, y0, minZ) - 0.1f) - centre, 1f));
            }
            else
            {
                int x = (minX + maxX) / 2;
                points.Add((new Vector3((minX + maxX + 1) * 0.5f, minY + 0.5f, RearZ(cells, x, minY, minZ) - 0.1f) - centre, 1f));
            }

            return points;
        }

        /// <summary>The rear face (lowest z) of the hull's (x, y) column, or <paramref name="fallback"/> if the column
        /// is empty.</summary>
        private static int RearZ(Dictionary<Vector3i, BlockId> cells, int x, int y, int fallback)
        {
            int best = int.MaxValue;
            foreach (var p in cells.Keys)
            {
                if (p.X == x && p.Y == y && p.Z < best)
                {
                    best = p.Z;
                }
            }

            return best == int.MaxValue ? fallback : best;
        }

        /// <summary>Every light-emitting cell of a sparse ship/structure grid, as the mesher's light-source
        /// list. Ship hulls are meshed one 16³ chunk at a time, and without this list <see cref="ChunkMesher"/>
        /// falls back to scanning only the chunk it is currently meshing — so a lamp stopped dead at whatever
        /// chunk seam it happened to sit next to, cutting a big hull's lighting along arbitrary planes (#776).
        /// The planet path solves the same problem with ClientWorld.LightSourcesNear. Shared by every ship
        /// voxel-build path. Range culling happens inside the mesher, so the whole hull's list is fine.</summary>
        public static List<(Vector3i Pos, int Rgb)> LightSources(GameContent content,
            IEnumerable<KeyValuePair<Vector3i, BlockId>> cells,
            Dictionary<Vector3i, (int Tint, int Glow)> mods = null)
        {
            var lights = new List<(Vector3i Pos, int Rgb)>();
            if (content == null || cells == null)
            {
                return lights;
            }

            foreach (var kv in cells)
            {
                int glow = 0, tint = 0;
                if (mods != null && mods.TryGetValue(kv.Key, out var m))
                {
                    glow = m.Glow;
                    tint = m.Tint;
                }

                // Same priority as the planet path (#1126/#1159): glow > dye-on-a-light-source > natural —
                // a red-dyed lamp aboard floods its corridor red, exactly like in a base.
                int rgb = ChunkMesher.BlockLightColor(content, kv.Value, glow, tint);
                if (rgb != 0)
                {
                    lights.Add((kv.Key, rgb));
                }
            }

            return lights;
        }

        /// <summary>Writes a cell's authored dye/glow + shape into a chunk so the shared mesher renders them
        /// (no-op for cells without modifiers). Shared by every ship/structure voxel-build path.</summary>
        public static void ApplyMods(ChunkData chunk, int lx, int ly, int lz, Vector3i worldCell,
            Dictionary<Vector3i, (int Tint, int Glow)> mods, Dictionary<Vector3i, int> shapes)
        {
            if (mods != null && mods.TryGetValue(worldCell, out var m))
            {
                chunk.SetModifier(lx, ly, lz, m.Tint, m.Glow);
            }

            if (shapes != null && shapes.TryGetValue(worldCell, out var sh) && sh != 0)
            {
                chunk.SetShape(lx, ly, lz, sh);
            }
        }

        /// <summary>The mesh of a standard vehicle (#4771) in the frame of its hull box, made like a ship's: its blocks with their forms and
        /// dyes, the hull blocks painted in <paramref name="hullRgb"/> (a vehicle with its own look keeps its own dye), engine bells and
        /// raised plates by the level of the preset. <paramref name="collider"/> false = display only.</summary>
        public static (Mesh Render, Mesh Collider) BuildVehicle(GameContent content, BlockTextureAtlas atlas, string kind,
            VehicleCells vehicle, int hullRgb, bool collider)
        {
            bool own = VehicleVoxels.HasOwnLook(kind);
            int rgb = own ? VehicleVoxels.GuardianHullTint : hullRgb;
            var hull = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
            var details = HullDetails.PlanFor(content, vehicle.Blocks, vehicle.Dyes, vehicle.Shapes, new HullDetailOptions
            {
                Level = HullDetails.LevelNow,
                EngineRgb = own ? VehicleVoxels.GuardianBlue : HullDetailPlan.EngineBlue,
            });
            return BuildGrid(content, atlas, vehicle, HullPaint(content, hull), details, collider);
        }

        /// <summary>Meshes a small block grid that lies in one chunk: a vehicle, or a design from the vehicle workshop, which has neither
        /// paint nor details.</summary>
        public static (Mesh Render, Mesh Collider) BuildGrid(GameContent content, BlockTextureAtlas atlas, VehicleCells grid,
            System.Func<BlockId, Color> paint, HullDetailPlan details, bool collider)
        {
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            foreach (var kv in grid.Blocks)
            {
                chunk.Set(kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Value);
                ApplyMods(chunk, kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Key, grid.Dyes, grid.Shapes);
            }

            BlockId CellAt(int x, int y, int z) => grid.Blocks.TryGetValue(new Vector3i(x, y, z), out var b) ? b : BlockId.Air;
            int ShapeAt(int x, int y, int z) => grid.Shapes.TryGetValue(new Vector3i(x, y, z), out int s) ? s : 0;

            // The faces of a cube beside a cell with a form must be drawn (#420), as on the ships.
            var data = ChunkMesher.BuildGeometry(chunk, content, CellAt, atlas, paintTint: paint,
                worldShape: grid.Shapes.Count > 0 ? ShapeAt : null, hull: details);
            var meshes = data.ToMeshes(buildCollider: collider);
            data.Release();
            return meshes;
        }

        /// <summary>Meshes a sparse block grid into chunk meshes under <paramref name="parent"/>, centred on
        /// <paramref name="centre"/> (mirrors SpaceView.BuildVoxChunks; no colliders — display only).</summary>
        private static void BuildVoxChunks(GameContent content, BlockTextureAtlas atlas, Material chunkMat, Material chunkMatTransparent,
            Transform parent, Dictionary<Vector3i, BlockId> cells, Vector3 centre,
            System.Func<BlockId, Color> paint, HullDetailPlan details,
            Dictionary<Vector3i, (int Tint, int Glow)> mods = null, Dictionary<Vector3i, int> shapes = null)
        {
            int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue;
            foreach (var c in cells.Keys)
            {
                if (c.X < minX) minX = c.X; if (c.Y < minY) minY = c.Y; if (c.Z < minZ) minZ = c.Z;
                if (c.X > maxX) maxX = c.X; if (c.Y > maxY) maxY = c.Y; if (c.Z > maxZ) maxZ = c.Z;
            }

            BlockId WorldBlock(int x, int y, int z) => cells.TryGetValue(new Vector3i(x, y, z), out var b) ? b : BlockId.Air;
            // A cube face bordering a shaped (slab/ramp/…) neighbour must not be culled — the shaped cell doesn't
            // fill its volume, so culling leaves a see-through hole into the hull (#420 M12). The mesher rescues
            // that face only when handed a worldShape delegate reading the same shapes dict the planet uses.
            System.Func<int, int, int, int> WorldShape = shapes == null ? null
                : (x, y, z) => shapes.TryGetValue(new Vector3i(x, y, z), out var s) ? s : 0;

            var lights = LightSources(content, cells, mods);
            int cs = WorldConstants.ChunkSize;
            int FloorDiv(int a, int b) => (a >= 0 ? a : a - (b - 1)) / b;
            var mats = chunkMatTransparent != null
                ? new[] { chunkMat, chunkMatTransparent }
                : new[] { chunkMat };

            for (int cx = FloorDiv(minX, cs); cx <= FloorDiv(maxX, cs); cx++)
            for (int cy = FloorDiv(minY, cs); cy <= FloorDiv(maxY, cs); cy++)
            for (int cz = FloorDiv(minZ, cs); cz <= FloorDiv(maxZ, cs); cz++)
            {
                var coord = new ChunkCoord(cx, cy, cz);
                var origin = WorldConstants.ChunkOrigin(coord);
                var chunk = new ChunkData(coord);
                for (int lx = 0; lx < cs; lx++)
                for (int ly = 0; ly < cs; ly++)
                for (int lz = 0; lz < cs; lz++)
                {
                    var wc = new Vector3i(origin.X + lx, origin.Y + ly, origin.Z + lz);
                    var b = WorldBlock(wc.X, wc.Y, wc.Z);
                    if (!b.IsAir)
                    {
                        chunk.Set(lx, ly, lz, b);
                        ApplyMods(chunk, lx, ly, lz, wc, mods, shapes);
                    }
                }

                // Display only: no collider mesh is made (it used to be built, uploaded and thrown away for every chunk).
                var data = ChunkMesher.BuildGeometry(chunk, content, WorldBlock, atlas, paintTint: paint, lights: lights, worldShape: WorldShape,
                    hull: details);
                var (mesh, _) = data.ToMeshes(buildCollider: false);
                data.Release();
                if (mesh.vertexCount == 0)
                {
                    Object.Destroy(mesh); // all-air chunk cell — free the empty mesh instead of orphaning it
                    continue;
                }

                var go = new GameObject($"VoxChunk {cx},{cy},{cz}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(origin.X, origin.Y, origin.Z) - centre;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                go.AddComponent<OwnedProceduralMesh>(); // the mesh dies with the chunk object (paint re-mesh, transit end, …)
            }
        }
    }

    /// <summary>Destroys the <see cref="MeshFilter"/>'s procedural mesh together with its GameObject. Unity
    /// never garbage-collects Mesh assets, so display meshers (ship previews, transits, speeder hulls) attach
    /// this to every object whose mesh they own — teardown paths only destroy GameObjects, which would leak
    /// one mesh per rebuild otherwise (#423). A <see cref="MeshCollider"/>'s mesh on the same object (parked vehicles, wagons)
    /// goes with it (#4771). Attach ONLY where the meshes are exclusive to this object — never
    /// on primitives, whose sharedMesh is the shared built-in asset.</summary>
    public sealed class OwnedProceduralMesh : MonoBehaviour
    {
        private void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            var drawn = filter != null ? filter.sharedMesh : null;
            if (drawn != null)
            {
                Destroy(drawn);
            }

            var body = GetComponent<MeshCollider>();
            if (body != null && body.sharedMesh != null && body.sharedMesh != drawn)
            {
                Destroy(body.sharedMesh);
            }
        }
    }
}
