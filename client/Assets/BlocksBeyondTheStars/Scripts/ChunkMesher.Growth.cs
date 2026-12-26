// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    public static partial class ChunkMesher
    {
        /// <summary>What a stone's or a coral's crossed picture and the ledge vine's wall card carry instead of <see cref="LeafCodePlant"/>: close enough to be a plant
        /// picture in every other way (cutout, world colour, baked far picture), and the number by which the block shader
        /// knows that the wind does not move it (AtmosphereCommon.hlsl, BbtsBlockSway).</summary>
        public const float LeafCodeStone = 2.9f;

        /// <summary>The crossed picture of a growth form (<see cref="GrowthForms"/>): as high as the bundle in this cell is
        /// built and as wide as every bundle, upright in the middle of its cell — none of the size, lean and offset a plain
        /// plant rolls, so the picture and the body that takes its place near the eye end at the same points. Returns the
        /// height step (the individual of the body); leaves every other plant (<paramref name="family"/>) as it is.</summary>
        private static byte GrowthCard(int family, int wx, int wy, int wz, ref float height, ref float width, ref Vector2 lean,
            ref Vector2 jitter)
        {
            if (!PlantForms.IsGrowth(family))
            {
                return 0;
            }

            string key = PlantForms.GrowthKeyOf(family);
            height = GrowthForms.Height(key, wx, wy, wz) * PlantForms.GrowthPictureRoom; // the picture's tip ends where the body does
            width = PlantForms.ReachOf(family) / PlantCardHalfWidth;
            lean = Vector2.zero;
            jitter = Vector2.zero;
            return (byte)GrowthForms.StepAt(key, wx, wy, wz);
        }

        /// <summary>The body of a growth form that is a part of a bred plant (#2209): the individual built nearest to the part's height, and
        /// how much it is scaled to end where the part's crossed picture ends. Every other family is scaled by the height itself; the
        /// ledge vine's individuals are no heights, and each is a block long.</summary>
        public static float BredGrowthSize(int family, float height, out byte step)
        {
            step = 0;
            string key = PlantForms.GrowthKeyOf(family);
            if (key == null || family == PlantForms.WallVine)
            {
                return height;
            }

            float top = height / PlantForms.GrowthPictureRoom;
            for (int s = 1; s < GrowthForms.Steps; s++)
            {
                if (Mathf.Abs(GrowthForms.HeightOfStep(key, s) - top) < Mathf.Abs(GrowthForms.HeightOfStep(key, step) - top))
                {
                    step = (byte)s;
                }
            }

            return top / GrowthForms.HeightOfStep(key, step);
        }

        /// <summary>The half width of a crossed picture at width factor 1 (<see cref="AddCrossPlant"/>).</summary>
        private const float PlantCardHalfWidth = 0.42f;

        /// <summary>Whether the wind leaves a plant's picture alone: stone and coral are hard, and a card before a wall would swing
        /// into it.</summary>
        internal static bool StandsStill(int family) => PlantForms.IsStill(family) || family == PlantForms.WallVine;

        // --- The ledge vine ---

        // How far before its wall the ledge vine's picture stands: where the stems of its body hang.
        private const float WallCardGap = 0.5f - PlantForms.WallVineDepth;

        /// <summary>The way from a cell to the wall on side <paramref name="wall"/>, the numbers of
        /// <see cref="LadderMountUpFace"/> (2 = −X, 3 = +X, 4 and "no wall" = −Z, 5 = +Z).</summary>
        public static Vector3 WallInto(int wall) => wall switch
        {
            2 => Vector3.left,
            3 => Vector3.right,
            5 => Vector3.forward,
            _ => Vector3.back,
        };

        /// <summary>Whether the ledge vine of a world column (<see cref="PlantCell.Column"/>) is drawn mirrored: every other one along
        /// a wall, so two pieces side by side are never the same.</summary>
        public static bool WallVineMirrored(int column) => (column & 1) != 0;

        /// <summary>The world column's hash, which all cells of a strand share (<see cref="PlantCell.Column"/>).</summary>
        public static int PlantColumn(int wx, int wz) => unchecked((wx * 668265263) ^ (wz * 1013904223));

        /// <summary>The individual of the ledge vine in a cell — which piece of the curtain it is (<see cref="PlantForms.WallVine"/>)
        /// — and the side its wall stands on, 0 for none: it hangs free. The sides are tried in the ladder's order, but the strand
        /// keeps the wall of the cell above where it can, or its stems would change sides on the way down a corner.</summary>
        internal static byte WallVineAt(GameContent content, System.Func<int, int, int, BlockId> worldBlock, BlockId id, int wx, int wy,
            int wz, out int wall)
        {
            const int Longest = 8; // twice what grows by itself; players may stack more
            int top = wy;
            while (top - wy < Longest && worldBlock(wx, top + 1, wz).Value == id.Value)
            {
                top++;
            }

            wall = 0;
            for (int y = top; y >= wy; y--)
            {
                wall = wall != 0 && IsVineWall(content, worldBlock, wall, wx, y, wz) ? wall : VineWallAt(content, worldBlock, wx, y, wz);
            }

            uint look = unchecked((uint)PlantColumn(wx, wz) * 2654435761u);
            return (byte)(((look >> 27) & 1u) * PlantForms.WallVineOtherEnds
                + (worldBlock(wx, wy - 1, wz).Value == id.Value ? PlantForms.WallVineGoesOn : 0) + (top == wy ? PlantForms.WallVineStarts : 0));
        }

        /// <summary>The first side of a cell with something solid to hold on to (<see cref="WallInto"/>'s numbers), 0 = none.</summary>
        internal static int VineWallAt(GameContent content, System.Func<int, int, int, BlockId> worldBlock, int wx, int wy, int wz)
        {
            for (int side = 2; side <= 5; side++)
            {
                if (IsVineWall(content, worldBlock, side, wx, wy, wz))
                {
                    return side;
                }
            }

            return 0;
        }

        // The rule the server lets a ledge vine hold on by, which is a wall torch's: what holds it there is the wall it hugs here.
        private static bool IsVineWall(GameContent content, System.Func<int, int, int, BlockId> worldBlock, int side, int wx, int wy, int wz)
        {
            var into = WallInto(side);
            var id = worldBlock(wx + (int)into.x, wy, wz + (int)into.z);
            return !id.IsAir && PropShapes.HoldsLight(content.BlockById(id));
        }

        /// <summary>The far picture of a ledge vine: ONE card flat before its wall — a crossed one would stand out of the rock and
        /// cut into it. In the lowest cell the card is cut into a pointed strip per strand, each as long as the body's strand, so
        /// the ragged end stays where it is when the picture takes the body's place. Seen from the front only, like the wall.</summary>
        private static void AddWallVineCard(ChunkMeshData data, Vector3 cell, int wall, int individual, int column, Rect uv, Color col,
            float sky, Color tint, Vector3 light, Vector3 lightDir, float tintMode, float leafCode)
        {
            const float Point = 0.16f; // the length of a strip's pointed end
            Vector3 into = WallInto(wall);
            bool right = !WallVineMirrored(column);
            var across = new Vector3(-into.z, 0f, into.x) * (right ? 1f : -1f);
            var top = cell + new Vector3(0.5f, 1f, 0.5f) + (into * (0.5f - WallCardGap));
            var tangent = new Vector4(across.x, 0f, across.z, right ? 1f : -1f);
            var vertex = new Vector4(leafCode, tint.r, tint.g, tint.b);

            void Corner(float x, float down)
            {
                // The tile hangs by its top row; its first and last texel row are the border (PlantForms.GrowthFrame).
                const float Texel = 1f / PlantFarBake.Size;
                data.Verts.Add(top + (across * x) + (Vector3.down * down));
                data.Uvs.Add(new Vector2(uv.x + (uv.width * (x + 0.5f)), uv.y + (uv.height * (1f - (1.1f * Texel) - (down * (1f - (2.2f * Texel)))))));
                data.Colors.Add(col);
                data.Tangents.Add(tangent);
                data.SkyUv.Add(new Vector2(sky, tintMode));
                data.LeafUv.Add(vertex);
                data.BlockLight.Add(light);
                data.BlockLightDir.Add(lightDir);
            }

            bool goesOn = (individual & PlantForms.WallVineGoesOn) != 0;
            for (int i = 0; i < (goesOn ? 1 : PlantForms.WallVineStrands); i++)
            {
                float x0 = PlantForms.WallVineCut(i), x1 = goesOn ? 0.5f : PlantForms.WallVineCut(i + 1);
                float down = PlantForms.WallVineLength(individual, i), sides = goesOn ? down : down - Point;
                int first = data.Verts.Count, corners = goesOn ? 4 : 5;
                Corner(x0, 0f);
                Corner(x1, 0f);
                Corner(x1, sides);
                if (!goesOn)
                {
                    Corner(PlantForms.WallVinePlace(i), down);
                }

                Corner(x0, sides);
                for (int k = 1; k < corners - 1; k++)
                {
                    data.OpaqueTris.Add(first);
                    data.OpaqueTris.Add(first + (right ? k + 1 : k));
                    data.OpaqueTris.Add(first + (right ? k : k + 1));
                }
            }
        }

        // --- The blossom vine ---

        /// <summary>Whether a real blossom vine hangs under the same crown as this cell. The strands a crown shows for display only
        /// step back there: a player must not reach for ten strands to find the one he can pick.</summary>
        private static bool BlossomVineNear(BlockTraits traits, System.Func<int, int, int, BlockId> worldBlock, int wx, int wy, int wz)
        {
            const int Reach = 3;
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                for (int dz = -Reach; dz <= Reach; dz++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (traits.PlantFamilyOf(worldBlock(wx + dx, wy + dy, wz + dz)) == PlantForms.BlossomStrand)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }
}
