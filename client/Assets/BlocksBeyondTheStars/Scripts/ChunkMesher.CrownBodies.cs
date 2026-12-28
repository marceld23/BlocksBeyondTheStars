// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Crown bodies (#4724, <see cref="CrownBodies"/>): the petals and leaves of the giant flower, the cap of a giant mushroom
    /// and the Fifi blossom, drawn like the tree crowns. The chunk mesh keeps the closed cube, which the block shader paints as
    /// small cubes; where the preset draws clusters the cell is recorded for <see cref="CrownClusters"/> as well and the cube
    /// gives way near the eye. Then the cell no longer fills its place, so its neighbours draw the faces toward it.
    /// Display only: collider, sunlight and lamp light are the full cube's on every tier. World chunks only: a ship, a station,
    /// a dropped or a held block has no flora tint and stays the smooth cube.
    /// </summary>
    public static partial class ChunkMesher
    {
        /// <summary>A crown body that sways (petals, blossoms). Inside every ±0.5 window of <see cref="LeafCodeCrown"/>; the tenths
        /// stay below the dyed blossom's pick (<see cref="DyedBlossomCode"/>).</summary>
        public const float LeafCodeCrownBody = 1.2f;

        /// <summary>A crown body that stands still: the mushroom cap and the giant leaf, and every body where no clusters are drawn.
        /// There every block beside it hides its face behind the body, and a body that swayed would open a slit.</summary>
        public const float LeafCodeCrownBodyStill = 1.3f;

        /// <summary>A tuft on a leaf face of the middle distance (<see cref="CrownTufts"/>; the shader's BbtsCrownTuft): below the crown
        /// face's 1, inside its windows, so it sways with the cube it stands on.</summary>
        public const float LeafCodeCrownTuft = 0.8f;

        internal static float CrownBodyCode(CrownBodyKind kind, bool clusters)
            => clusters && !CrownBodies.HasCore(kind) ? LeafCodeCrownBody : LeafCodeCrownBodyStill;

        private sealed partial class BlockTraits
        {
            private CrownBodyKind[] _crownBodies;

            /// <summary>The crown body a block is. Built lazily like the carpet table.</summary>
            public CrownBodyKind CrownBodyOf(BlockId id)
            {
                var table = _crownBodies ?? BuildCrownBodies();
                return id.Value < table.Length ? table[id.Value] : CrownBodyKind.None;
            }

            private CrownBodyKind[] BuildCrownBodies()
            {
                var table = new CrownBodyKind[_flags.Length];
                for (int i = 0; i < table.Length; i++)
                {
                    table[i] = CrownBodies.KindOf(Content.BlockById(new BlockId((ushort)i))?.Key);
                }

                _crownBodies = table;
                return table;
            }
        }

        private sealed partial class MeshBuild
        {
            /// <summary>The crown body the cell is drawn as; None = the plain cube. The same answer in every chunk.</summary>
            public CrownBodyKind CrownBodyAt(int px, int py, int pz) => CrownBodyAt(World(px, py, pz), px, py, pz);

            public CrownBodyKind CrownBodyAt(BlockId id, int px, int py, int pz)
            {
                if (FloraTint == null || Atlas == null)
                {
                    return CrownBodyKind.None;
                }

                var kind = Traits.CrownBodyOf(id);
                return kind != CrownBodyKind.None && CrownBodies.Shown(kind, Edited(px, py, pz), Shape != null ? Shape(px, py, pz) : 0)
                    ? kind : CrownBodyKind.None;
            }

            /// <summary>Whether a neighbour that a full cube would hide a face behind leaves it open, asked by a cell of any kind.
            /// A tree crown keeps its shell closed toward a body (both are clusters); a body draws by <see cref="CrownBodies.DrawsFace"/>.</summary>
            public bool NeighbourOpens(CrownBodyKind body, bool foliage, int px, int py, int pz)
            {
                if (body == CrownBodyKind.None)
                {
                    return foliage ? FormNeighbourOpens(px, py, pz) : ShapedNeighbourOpens(px, py, pz);
                }

                return CrownBodies.DrawsFace(RecordCrowns, body, CrownBodyAt(px, py, pz), FormNeighbourOpens(px, py, pz));
            }

            /// <summary>A face that is drawn but was not there while both cells were full cubes: it adds no collider face.</summary>
            public bool DrawnOnly(CrownBodyKind body, BlockId neighbour, int px, int py, int pz)
                => FormOnlyOpens(px, py, pz)
                   || (body != CrownBodyKind.None && !Traits.ExposesOpaqueFace(neighbour) && !FormNeighbourOpens(px, py, pz));
        }

        /// <summary>Hands a crown body to <see cref="CrownClusters"/>. The cell itself is as dark as the solid cube it is to the
        /// light, so the cluster takes the brightest of the cells around it.</summary>
        private static void RecordCrownBody(ChunkMeshData data, MeshBuild build, CrownBodyKind kind, in MeshCell cell, float tintMode)
        {
            int bodies = 0, sealing = 0;
            float sky = 0f, brightest = -1f;
            Vector3 lamp = Vector3.zero, lampDir = Vector3.zero;
            for (int f = 0; f < Faces.Length; f++)
            {
                int nx = cell.Wx + Faces[f].X, ny = cell.Wy + Faces[f].Y, nz = cell.Wz + Faces[f].Z;
                var nb = build.World(nx, ny, nz);
                if (build.CrownBodyAt(nb, nx, ny, nz) != CrownBodyKind.None)
                {
                    bodies |= 1 << f;
                }
                else if (!build.Traits.ExposesOpaqueFace(nb) && !build.FormNeighbourOpens(nx, ny, nz))
                {
                    sealing |= 1 << f;
                }

                sky = Mathf.Max(sky, build.Light.Skylight(nx, ny, nz));
                Vector3 light = build.Light.BlockLightAt(nx, ny, nz);
                if (light.sqrMagnitude > brightest)
                {
                    brightest = light.sqrMagnitude;
                    lamp = light;
                    lampDir = build.Light.BlockLightDirAt(nx, ny, nz);
                }
            }

            data.CrownCells.Add(new CrownCell
            {
                Local = cell.Local, Hash = unchecked(cell.Wx * 92837111 ^ cell.Wy * 689287499 ^ cell.Wz * 283923481),
                Inner = CrownBodies.Inside(bodies, sealing), Tint = cell.Dyed ? cell.Dye : Color.black, TintMode = tintMode,
                Sky = sky, Light = lamp, LightDir = lampDir, Tile = cell.Uv.center, Metal = cell.MatG, Emission = cell.Emission,
                Form = (byte)BlockShapeGeometry.CrownFormOf(kind),
            });
        }
    }
}
