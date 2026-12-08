// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// A hand-placed world for the mesher's tier goldens (<see cref="ChunkMesherTierGoldenEditModeTests"/>): one chunk,
    /// (0, 2, 0), that holds one of every rare cell kind the build loop knows — a geyser vent in dirt, a conifer with its
    /// spire, a palm, a floating broad-leaf crown with room for vines, bred plants in every layout (one solid, one potted,
    /// one with its own colour), a flower pot with its flower, solid and rainbow and palette flora, a dyed flower, a ladder,
    /// shaped and painted blocks, two device forms, a hull tower, water with kelp, the gas sea over its dense gas, Ressaw,
    /// lava, a step in the ground and a rock outcrop beside a dug cell for the terrain forms, an edited ground cell.
    /// Everything else is plain ground: grass over dirt over stone, one block higher for z ≥ 8.
    /// </summary>
    internal sealed class ChunkMesherFeatureWorld
    {
        public static readonly ChunkCoord Center = new ChunkCoord(0, 2, 0);

        /// <summary>The design id <see cref="DesignUv"/> resolves; every other id reads as unresolved.</summary>
        public const int DesignId = 7;

        public readonly Dictionary<ChunkCoord, ChunkData> Chunks = new Dictionary<ChunkCoord, ChunkData>();
        private readonly Dictionary<Vector3i, ushort> _cells = new Dictionary<Vector3i, ushort>();
        private readonly Dictionary<Vector3i, int> _shapes = new Dictionary<Vector3i, int>();
        private readonly Dictionary<Vector3i, (int Tint, int Glow)> _mods = new Dictionary<Vector3i, (int Tint, int Glow)>();
        private readonly HashSet<Vector3i> _edited = new HashSet<Vector3i>();
        private readonly HashSet<Vector3i> _dug = new HashSet<Vector3i>();
        private readonly GameContent _content;
        private readonly ushort _grass, _dirt, _stone;

        public ChunkMesherFeatureWorld(GameContent content)
        {
            _content = content;
            _grass = Id("grass");
            _dirt = Id("dirt");
            _stone = Id("stone");
            PlaceGroundFeatures();
            PlacePlants();
            PlaceBredPlants();
            PlaceBuilt();
            PlaceTrees();
            PlaceFluids();
        }

        /// <summary>The lights the scene passes to the mesher: one over the plants, one over the trees and pools.</summary>
        public static readonly IReadOnlyList<(Vector3i Pos, int Rgb)> Lights = new List<(Vector3i Pos, int Rgb)>
        {
            (new Vector3i(6, 39, 5), 0xFFFFFF),
            (new Vector3i(10, 40, 12), 0xFF8020),
        };

        private ushort Id(string key) => ChunkMesherGoldenEditModeTests.IdOf(_content, key);

        private static int GroundY(int x, int z) => z >= 8 ? 37 : 36;

        private void Put(int x, int y, int z, string key) => _cells[new Vector3i(x, y, z)] = Id(key);

        private void PlaceGroundFeatures()
        {
            // The vent sits in a patch of dirt, so it wears dirt and lays its hole on top.
            for (int x = 0; x <= 2; x++)
                for (int z = 0; z <= 2; z++)
                {
                    Put(x, 36, z, "dirt");
                }

            Put(1, 36, 1, "geyser_vent");
            _edited.Add(new Vector3i(4, 36, 1)); // a built ground cell: no tuft, no terrain form

            // A rock outcrop on the low ground, with a dug air cell beside it (#4011: that side stays a flat cube wall).
            for (int y = 37; y <= 39; y++)
            {
                Put(14, y, 3, "stone");
                Put(15, y, 2, "stone");
            }

            _dug.Add(new Vector3i(15, 38, 3));
            _dug.Add(new Vector3i(13, 38, 3)); // the same mark, answered through worldDug from the neighbourhood's view
        }

        private void PlacePlants()
        {
            Put(4, 37, 1, "flora_fern");
            Put(5, 37, 1, "flora_flower");
            _mods[new Vector3i(5, 37, 1)] = (0xFF2040, 0); // a dyed flower: the dye on its blossom only
            Put(6, 37, 1, "flora_flower");
            Put(7, 37, 1, "torch");
            Put(8, 37, 1, "lantern");
            Put(9, 37, 1, "flora_cactus");
            Put(10, 37, 1, "flora_prismbloom");
            Put(11, 37, 1, "flora_pumpkin");
            Put(12, 37, 1, "saguaro");
            Put(13, 37, 1, "ladder");
            Put(0, 37, 6, "flora_fern");
            _mods[new Vector3i(0, 37, 6)] = (0, 0x80); // a glowing plant cell
        }

        private void PlaceBredPlants()
        {
            Bred(1, 37, 4, "flora_fern", "flora_fern", FloraForm.LayoutPlain, 0, 0);
            Bred(3, 37, 4, "flora_fern", "flora_flower", FloraForm.LayoutStar, 0x40C060, 1);
            Bred(5, 37, 4, "flora_bush", "flora_flower", FloraForm.LayoutTiered, 0, 2);
            Bred(7, 37, 4, "flora_reed", "flora_orchid", FloraForm.LayoutFan, 0x8020A0, 0);
            Bred(9, 37, 4, "flora_cactus", "flora_flower", FloraForm.LayoutTiered, 0, 0); // a solid body under a crown
            Put(11, 37, 4, "flower_pot");
            _shapes[new Vector3i(11, 37, 4)] = ShapeCode.Pack(BlockShape.Pot, 0);
            Bred(11, 38, 4, "flora_flower", "flora_flower", FloraForm.LayoutPlain, 0, 0); // potted
            Put(13, 37, 4, "flower_pot");
            _shapes[new Vector3i(13, 37, 4)] = ShapeCode.Pack(BlockShape.Pot, 1); // the pot's own flower
        }

        private void Bred(int x, int y, int z, string body, string crown, int layout, int tint, int glow)
        {
            Put(x, y, z, FloraForm.BlockKey);
            int form = FloraForm.Pack(new FloraGenome { BodyBlock = body, CrownBlock = crown, Layout = layout, Size = 1 + (x % 3), Glow = glow });
            _mods[new Vector3i(x, y, z)] = (tint, form);
        }

        private void PlaceBuilt()
        {
            Put(1, 37, 6, "stone");
            _shapes[new Vector3i(1, 37, 6)] = ShapeCode.Pack(BlockShape.Stairs, 1);
            Put(3, 37, 6, "glass");
            _shapes[new Vector3i(3, 37, 6)] = ShapeCode.Pack(BlockShape.Sphere, 0);
            Put(5, 37, 6, "stone");
            _shapes[new Vector3i(5, 37, 6)] = ShapeCode.WithDesign(0, DesignId); // a painted cube
            Put(7, 37, 6, "stone");
            _shapes[new Vector3i(7, 37, 6)] = ShapeCode.WithDesign(ShapeCode.Pack(BlockShape.Slab, 0), DesignId); // a painted slab
            Put(9, 37, 6, "forge");
            Put(11, 37, 6, "heal_tank");
            for (int y = 37; y <= 39; y++)
            {
                Put(13, y, 6, "iron_wall");
                Put(14, y, 6, "wood_log");
            }
        }

        private void PlaceTrees()
        {
            // A conifer: a trunk whose bare top has needles on its sides one level down, so a spire closes the cone.
            for (int y = 38; y <= 42; y++)
            {
                Put(3, y, 10, "wood_log");
            }

            for (int y = 40; y <= 41; y++)
                for (int x = 2; x <= 4; x++)
                    for (int z = 9; z <= 11; z++)
                    {
                        if (x != 3 || z != 10)
                        {
                            Put(x, y, z, "pine_needles");
                        }
                    }

            // A palm: a rosette on the axis and fronds that run outward and droop at their ends.
            for (int y = 38; y <= 41; y++)
            {
                Put(8, y, 10, "wood_log");
            }

            Put(8, 42, 10, "palm_frond");
            Put(7, 42, 10, "palm_frond");
            Put(6, 42, 10, "palm_frond");
            Put(9, 42, 10, "palm_frond");
            Put(10, 41, 10, "palm_frond");
            Put(8, 42, 11, "palm_frond");
            Put(8, 41, 12, "palm_frond");
            Put(8, 42, 9, "palm_frond");

            // A broad-leaf crown held up by its trunk, open underneath (crown vines) with a hanging plant under one cell.
            for (int y = 38; y <= 43; y++)
            {
                Put(12, y, 11, "wood_log");
            }

            for (int x = 11; x <= 14; x++)
                for (int z = 9; z <= 12; z++)
                {
                    Put(x, 44, z, "tree_leaves");
                }

            Put(12, 45, 11, "tree_leaves");
            Put(14, 43, 12, "flora_hangkelp");
            _edited.Add(new Vector3i(11, 44, 9)); // a placed leaf: never grows a vine
        }

        private void PlaceFluids()
        {
            // A pond two deep with a kelp strand in it.
            for (int x = 0; x <= 4; x++)
                for (int z = 13; z <= 15; z++)
                {
                    Put(x, 36, z, "water");
                    Put(x, 37, z, "water");
                }

            Put(2, 36, 14, "flora_kelp");
            Put(2, 37, 14, "flora_kelp");

            // The gas sea over its dense gas, a still pool of Ressaw, and lava.
            for (int x = 6; x <= 8; x++)
                for (int z = 13; z <= 15; z++)
                {
                    Put(x, 36, z, "gas_dense");
                    Put(x, 37, z, "gas");
                }

            for (int z = 13; z <= 15; z++)
            {
                Put(10, 37, z, "ressaw");
                Put(11, 37, z, "ressaw");
            }

            Put(13, 37, 14, "lava");
            Put(14, 37, 14, "lava");
        }

        public ushort BlockAt(int x, int y, int z)
        {
            if (_cells.TryGetValue(new Vector3i(x, y, z), out ushort placed))
            {
                return placed;
            }

            int gy = GroundY(x, z);
            return y > gy ? (ushort)0 : y == gy ? _grass : y >= gy - 3 ? _dirt : _stone;
        }

        public int ShapeAt(int x, int y, int z) => _shapes.TryGetValue(new Vector3i(x, y, z), out int s) ? s : 0;

        public bool DugAt(int x, int y, int z) => _dug.Contains(new Vector3i(x, y, z));

        public static Rect? DesignUv(int designId) => designId == DesignId ? new Rect(0.25f, 0.5f, 0.125f, 0.125f) : (Rect?)null;

        public ChunkData ChunkAt(ChunkCoord coord)
        {
            if (Chunks.TryGetValue(coord, out var chunk))
            {
                return chunk;
            }

            var origin = WorldConstants.ChunkOrigin(coord);
            chunk = new ChunkData(coord);
            int n = WorldConstants.ChunkSize;
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                    for (int z = 0; z < n; z++)
                    {
                        var w = new Vector3i(origin.X + x, origin.Y + y, origin.Z + z);
                        chunk.Set(x, y, z, new BlockId(BlockAt(w.X, w.Y, w.Z)));
                        int idx = WorldConstants.LocalIndex(x, y, z);
                        if (_shapes.TryGetValue(w, out int shape))
                        {
                            chunk.SetShapeLocal(idx, shape);
                        }

                        if (_mods.TryGetValue(w, out var mod))
                        {
                            chunk.SetModifierLocal(idx, mod.Tint, mod.Glow);
                        }

                        if (_edited.Contains(w))
                        {
                            chunk.MarkEditedLocal(idx);
                        }

                        if (_dug.Contains(w))
                        {
                            chunk.MarkDugLocal(idx);
                        }
                    }

            Chunks[coord] = chunk;
            return chunk;
        }
    }
}
