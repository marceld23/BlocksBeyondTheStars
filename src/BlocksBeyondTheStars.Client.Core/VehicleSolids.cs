// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a standard vehicle is solid (#4771), from its cells and their forms: a point question in the frame of its hull box
    /// (the box's low left stern corner at the origin). Since its decks slope and sit at different heights, "standing on it" is a
    /// question of the surface under the feet and no longer of one height for the whole box.
    /// </summary>
    public static class VehicleSolids
    {
        private const float Step = 1f / 16f;

        /// <summary>Whether the point lies inside a block of the vehicle.</summary>
        public static bool Contains(VehicleCells vehicle, float x, float y, float z)
        {
            var at = new Vector3i((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            if (!vehicle.Blocks.ContainsKey(at))
            {
                return false;
            }

            return !vehicle.Shapes.TryGetValue(at, out int form) || Fills(form, x - at.X, y - at.Y, z - at.Z);
        }

        /// <summary>The height of the highest solid spot of the column at (x, z), 0 where the vehicle has none.</summary>
        public static float TopAt(VehicleCells vehicle, float x, float z)
        {
            for (float y = VehicleHull.Height; y > 0f; y -= Step)
            {
                if (Contains(vehicle, x, y - (Step / 2f), z))
                {
                    return y;
                }
            }

            return 0f;
        }

        /// <summary>Whether a form turned as its descriptor says fills the point (0..1 in its cell). Forms no standard vehicle uses count
        /// as cubes.</summary>
        public static bool Fills(int form, float px, float py, float pz)
        {
            float x = Local(form, 1, 0, 0, px, py, pz), y = Local(form, 0, 1, 0, px, py, pz), z = Local(form, 0, 0, 1, px, py, pz);
            int shape = ShapeCode.ShapeOf(form);
            if (VehicleForms.TryGetVoxels(shape, out string voxels) || BuiltInBitmapForms.TryGetVoxels(shape, out voxels))
            {
                int grid = CustomShape.GridOf(voxels);
                return CustomShape.IsFilled(voxels, Micro(x, grid), Micro(y, grid), Micro(z, grid), grid);
            }

            return (BlockShape)shape switch
            {
                BlockShape.Slab => y < 0.5f,
                BlockShape.Ramp => y < z,
                BlockShape.LowRamp => y < z * 0.5f,
                BlockShape.CornerRamp => y < Math.Min(x, z),
                BlockShape.InnerCornerRamp => y < Math.Max(x, z),
                _ => true,
            };
        }

        private static int Micro(float at, int grid) => Math.Max(0, Math.Min(grid - 1, (int)(at * grid)));

        /// <summary>The point's coordinate along one of the form's own axes, before the form was turned.</summary>
        private static float Local(int form, int ax, int ay, int az, float px, float py, float pz)
        {
            var (x, y, z) = BlockShapeFacts.Turn(form, ax, ay, az);
            return 0.5f + ((px - 0.5f) * x) + ((py - 0.5f) * y) + ((pz - 0.5f) * z);
        }
    }
}
