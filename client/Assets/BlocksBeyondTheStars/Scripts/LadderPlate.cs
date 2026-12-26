// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the plate of a ladder is. It has no collider (#803), so neither the body nor a ray meets it, and whoever has to stay
    /// in front of it asks here: the climber's body (<c>PlayerController.Ladder.cs</c>) and its hands (<c>Viewmodel.Climb.cs</c>).
    /// Cells are looked up like the climb itself does — a parked ship first, then the world.
    /// </summary>
    internal static class LadderPlate
    {
        /// <summary>The up-face of the ladder on a wall in this cell (2..5, it points away from the wall), or −1: no ladder, or one
        /// that stands free as a pole. The same answer as the mesher's (<c>ChunkMesher.AddLadder</c>): the stored form, else the
        /// first wall beside the cell.</summary>
        public static int UpFaceAt(GameBootstrap game, int x, int y, int z)
        {
            if (game == null || game.World == null || game.Content == null)
            {
                return -1;
            }

            var id = game.LandedShipBlockAt(x, y, z, out var ship, out var cell);
            int form;
            if (id.IsAir)
            {
                ship = null;
                cell = new Vector3i(x, y, z);
                id = game.World.GetBlock(x, y, z);
                form = game.World.GetShape(x, y, z);
            }
            else
            {
                ship.Shapes.TryGetValue(cell, out form);
            }

            if (id.IsAir || game.Content.BlockById(id)?.Key != "ladder")
            {
                return -1;
            }

            int shape = ShapeCode.ShapeOf(form);
            if (shape == (int)BlockShape.Panel)
            {
                int up = ShapeCode.UpFaceOf(form);
                return up >= 2 && up <= 5 ? up : -1;
            }

            return shape == (int)BlockShape.Post ? -1 : FirstWall(game, ship, cell);
        }

        /// <summary>The plates of the ladder a climber with its eye at <paramref name="eye"/> has in front of it, as one box: the
        /// eye's cell with the ones above and below.</summary>
        public static bool InReach(GameBootstrap game, Vector3 eye, out Bounds plate)
        {
            int x = Mathf.FloorToInt(eye.x), y = Mathf.FloorToInt(eye.y), z = Mathf.FloorToInt(eye.z);
            int face = -1, low = 0, high = 0;
            for (int cell = y - 1; cell <= y + 1; cell++)
            {
                int up = UpFaceAt(game, x, cell, z);
                if (up < 0 || (face >= 0 && up != face))
                {
                    continue;
                }

                low = face < 0 ? cell : low;
                high = cell + 1;
                face = up;
            }

            plate = default;
            if (face < 0)
            {
                return false;
            }

            const float thick = LadderRules.PlateThickness;
            var min = new Vector3(face == 3 ? x + 1f - thick : x, low, face == 5 ? z + 1f - thick : z);
            var max = new Vector3(face == 2 ? x + thick : x + 1f, high, face == 4 ? z + thick : z + 1f);
            plate.SetMinMax(min, max);
            return true;
        }

        private static int FirstWall(GameBootstrap game, LandedShipModel ship, Vector3i cell)
        {
            var faces = ShapeCode.WallFaces;
            for (int i = 0; i < faces.Count; i++)
            {
                var (dx, _, dz) = ShapeCode.FaceDirection(faces[i]);
                var beside = ship != null
                    ? ship.Get(new Vector3i(cell.X - dx, cell.Y, cell.Z - dz))
                    : game.World.GetBlock(cell.X - dx, cell.Y, cell.Z - dz);
                if (ChunkMesher.IsLadderMountWall(game.Content, beside))
                {
                    return faces[i];
                }
            }

            return -1;
        }
    }
}
