// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One ground cell that carries a group of small growth, as the mesher found it: where, on what, beside what and in
    /// which light. What exactly stands there is decided when it is drawn (<c>GrassClumps.Growth.cs</c>), by
    /// <see cref="GroundGrowthRules"/>.</summary>
    public struct GrowthCell
    {
        public Vector3 Top;           // the middle of the cell's top, chunk-local
        public ushort Block;          // the ground block
        public ushort Stuff;          // the block the group leans on (a rock, a crystal, a glowing plant); 0 = none
        public bool StuffIsRock;      // that block is bare rock or ore, so the stones at its foot have its colour
        public Color StuffTint;       // its colour on this world (shader-ready); black = the block keeps its tile's colour
        public GrowthGround Ground;
        public GrowthSite Site;
        public byte Level;            // 1 rim … 3 heart of the group
        public float Sky;             // skylight of the air above
        public Vector3 Light;         // the placed block light there
        public int Notch;             // the piece a terrain step broke out of the top edge (TopNotch.Pack)
    }

    /// <summary>The mesher's part of the living ground: finds the cells where small things gather (LOOK.md §5).</summary>
    public static partial class ChunkMesher
    {
        /// <summary>Records a group on one open-topped natural ground cell of a planet, if one belongs there. The caller checked
        /// the air above, the plain cube and that the block grows something (<see cref="BlockTraits.GrowthGroundOf"/>). Display
        /// only: no block, no collision, nothing the server knows. A built cell and one without the open sky above get
        /// nothing — the rule of the ground details (<see cref="GroundScatterRules.Accepts"/>) — and since the chunk is meshed
        /// again when a block changes, the group goes with the ground it stood on. <paramref name="worldDug"/> and
        /// <paramref name="worldEdited"/> = the dug and the placed cells of the other chunks: the rim and the floor of a hole a player
        /// dug stay bare instead of growing tufts the moment it is dug, and so does the ground beside a house, whatever it is made
        /// of.</summary>
        private static void AddGroundGrowth(ChunkMeshData data, BlockTraits traits, ChunkData chunk,
            System.Func<int, int, int, BlockId> world, System.Func<int, int, int, bool> worldDug, System.Func<int, int, int, bool> worldEdited,
            System.Func<BlockId, Color> floraTint, BlockId id, Vector3Int cell, float skylight, Vector3 light, TopNotch notch)
        {
            var ground = traits.GrowthGroundOf(id);
            bool edited = chunk.IsEditedLocal(WorldConstants.LocalIndex(cell.x, cell.y, cell.z));
            if (GameLook.GrowthOff || ground == GrowthGround.None || !GroundScatterRules.Accepts(skylight, edited))
            {
                return;
            }

            var origin = WorldConstants.ChunkOrigin(chunk.Coord);
            int wx = origin.X + cell.x, wy = origin.Y + cell.y, wz = origin.Z + cell.z;
            if (ground == GrowthGround.Ice
                && GroundGrowthRules.IsLakeIce(ground, traits.GrowthGroundOf(world(wx, wy - 1, wz)), traits.GrowthGroundOf(world(wx, wy - 2, wz))))
            {
                return;
            }

            var around = _growthWorld ??= new GrowthWorld();
            around.Begin(chunk, origin, world, worldDug, worldEdited, traits, wy);
            var site = default(GrowthSite);
            bool free = !around.Dug(wx, wy + 1, wz) // dug free from above: the floor of a pit, a levelled site
                && GroundGrowthRules.Read(around, wx, wy, wz, out site, ground);
            around.End();
            int level = free ? GroundGrowthRules.LevelAt(wx, wz, site.Anchors, GroveCircumference) : 0;
            if (level == 0)
            {
                return;
            }

            var stuff = site.StuffX != 0 || site.StuffZ != 0
                ? world(wx + site.StuffX, wy + site.StuffY, wz + site.StuffZ) : BlockId.Air;
            data.GrowthCells.Add(new GrowthCell
            {
                Top = new Vector3(cell.x + 0.5f, cell.y + 1f, cell.z + 0.5f),
                Block = id.Value,
                Stuff = stuff.Value,
                StuffIsRock = !stuff.IsAir && traits.GrowthGroundOf(stuff) is GrowthGround.None or GrowthGround.Rock or GrowthGround.Barren,
                StuffTint = stuff.IsAir || floraTint == null ? Color.black : floraTint(stuff),
                Ground = ground,
                Site = site,
                Level = (byte)level,
                Sky = Mathf.Clamp(skylight, 0f, 0.999f),
                Light = light,
                Notch = notch.Pack(),
            });
        }

        [System.ThreadStatic] private static GrowthWorld _growthWorld;

        /// <summary>The build's blocks as the growth rules read them.</summary>
        private sealed class GrowthWorld : IGrowthWorld
        {
            private ChunkData _chunk;
            private Vector3i _origin;
            private System.Func<int, int, int, BlockId> _world;
            private System.Func<int, int, int, bool> _worldDug, _worldEdited;
            private BlockTraits _traits;
            private int _groundY;

            public void Begin(ChunkData chunk, Vector3i origin, System.Func<int, int, int, BlockId> world,
                System.Func<int, int, int, bool> worldDug, System.Func<int, int, int, bool> worldEdited, BlockTraits traits, int groundY)
            {
                _chunk = chunk;
                _origin = origin;
                _world = world;
                _worldDug = worldDug;
                _worldEdited = worldEdited;
                _traits = traits;
                _groundY = groundY;
            }

            /// <summary>Lets the build's world go: the scratch outlives the build.</summary>
            public void End()
            {
                _chunk = null;
                _world = null;
                _worldDug = null;
                _worldEdited = null;
            }

            public GrowthBeside At(int x, int y, int z)
            {
                var id = _world(x, y, z);
                if (id.IsAir)
                {
                    return y == _groundY && Dug(x, y, z) ? GrowthBeside.Built : GrowthBeside.Open;
                }

                var what = _traits.GrowthBesideOf(id);
                return Edited(x, y, z) ? GroundGrowthRules.AsPlaced(what) : what;
            }

            /// <summary>Whether natural ground was taken out of this cell.</summary>
            public bool Dug(int x, int y, int z)
                => Inside(x, y, z, out int index) ? _chunk.IsDugLocal(index) : _worldDug != null && _worldDug(x, y, z);

            private bool Edited(int x, int y, int z)
                => Inside(x, y, z, out int index) ? _chunk.IsEditedLocal(index) : _worldEdited != null && _worldEdited(x, y, z);

            private bool Inside(int x, int y, int z, out int index)
            {
                int n = WorldConstants.ChunkSize, lx = x - _origin.X, ly = y - _origin.Y, lz = z - _origin.Z;
                bool inside = lx >= 0 && ly >= 0 && lz >= 0 && lx < n && ly < n && lz < n;
                index = inside ? WorldConstants.LocalIndex(lx, ly, lz) : 0;
                return inside;
            }
        }

        private sealed partial class BlockTraits
        {
            private GrowthGround[] _growthGround;
            private GrowthBeside[] _growthBeside;

            /// <summary>What a block's top is to the small growth (None = nothing grows). Built lazily like the scrub table.</summary>
            public GrowthGround GrowthGroundOf(BlockId id)
            {
                var table = _growthGround ?? BuildGrowthGround();
                return id.Value < table.Length ? table[id.Value] : GrowthGround.None;
            }

            /// <summary>What a block is to the growth beside it.</summary>
            public GrowthBeside GrowthBesideOf(BlockId id)
            {
                var table = _growthBeside ?? BuildGrowthBeside();
                return id.Value < table.Length ? table[id.Value] : GrowthBeside.Open;
            }

            private GrowthGround[] BuildGrowthGround()
            {
                var table = new GrowthGround[_flags.Length];
                for (int i = 1; i < table.Length; i++)
                {
                    table[i] = GroundGrowthRules.GroundOf(Content.BlockById(new BlockId((ushort)i))?.Key);
                }

                _growthGround = table;
                return table;
            }

            private GrowthBeside[] BuildGrowthBeside()
            {
                var table = new GrowthBeside[_flags.Length];
                for (int i = 1; i < table.Length; i++)
                {
                    var def = Content.BlockById(new BlockId((ushort)i));
                    table[i] = def == null ? GrowthBeside.Open : GroundGrowthRules.BesideOf(def.Key, def.Solid);
                }

                _growthBeside = table;
                return table;
            }
        }
    }

    /// <summary>The cells with small growth of a mesh build.</summary>
    public sealed partial class ChunkMeshData
    {
        /// <summary>The groups of small growth on the chunk's natural ground, on a preset that draws the grass clumps.</summary>
        public readonly List<GrowthCell> GrowthCells = new List<GrowthCell>();
    }
}
