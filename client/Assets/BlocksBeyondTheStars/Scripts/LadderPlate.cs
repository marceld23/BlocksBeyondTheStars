// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the plate of a ladder is. It has no collider (#803), so no ray meets it, and whatever is drawn in front of it asks
    /// here: the climber's eye and figure (<see cref="StandOff"/>) and its first-person hands (<see cref="InReach"/>). Cells are
    /// looked up like the climb itself does — a parked ship first, then the world.
    /// </summary>
    internal static class LadderPlate
    {
        /// <summary>How many plates <see cref="InReach"/> finds at most: the eye's cell with the ones above and below.</summary>
        public const int MaxInReach = 3;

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
                return game.Views.LandingGear?.LadderFaceAt(x, y, z) ?? -1; // #4796: the ladder a ship let down
            }

            int shape = ShapeCode.ShapeOf(form);
            if (shape == (int)BlockShape.Panel)
            {
                int up = ShapeCode.UpFaceOf(form);
                return up >= 2 && up <= 5 ? up : -1;
            }

            return shape == (int)BlockShape.Post ? -1 : FirstWall(game, ship, cell);
        }

        /// <summary>How far, and which way, the eye and the figure of a climber with its feet at <paramref name="feet"/> are drawn back
        /// from the ladder (<see cref="LadderRules.StandOff"/>). It looks at the four cells from below the feet to over the head: a
        /// generated ladder without a stored form can hang on another wall every few rows, and the view must not sway with that. Only
        /// for a body on the ladder itself, as the climb sees it (feet or chest, <c>PlayerController.OnLadder</c>): another player
        /// on the bare wall above or below it stays at that wall.</summary>
        public static Vector3 StandOff(GameBootstrap game, Vector3 feet)
        {
            int x = Mathf.FloorToInt(feet.x), y = Mathf.FloorToInt(feet.y + 0.3f), z = Mathf.FloorToInt(feet.z);
            if (UpFaceAt(game, x, y, z) < 0 && UpFaceAt(game, x, Mathf.FloorToInt(feet.y + 1.1f), z) < 0)
            {
                return Vector3.zero;
            }

            float most = 0f;
            var back = Vector3.zero;
            for (int cell = y - 1; cell <= y + 2; cell++)
            {
                int face = UpFaceAt(game, x, cell, z);
                if (face < 0)
                {
                    continue;
                }

                var (dx, _, dz) = ShapeCode.FaceDirection(face); // away from the wall
                float fromWall = dx != 0 ? (dx > 0 ? feet.x - x : x + 1f - feet.x) : (dz > 0 ? feet.z - z : z + 1f - feet.z);
                float off = LadderRules.StandOff(fromWall);
                if (off > most)
                {
                    most = off;
                    back = new Vector3(dx, 0f, dz) * off;
                }
            }

            return back;
        }

        /// <summary>The ladder's plates a climber with its eye at <paramref name="eye"/> can reach, as boxes; returns how many. Each is
        /// one cell wider to both sides along the wall than the plate: the next ladder of a wide one may be there, and a hand beside a
        /// narrow one looks the same at the plate's depth as at the wall's.</summary>
        public static int InReach(GameBootstrap game, Vector3 eye, Bounds[] plates)
        {
            int x = Mathf.FloorToInt(eye.x), y = Mathf.FloorToInt(eye.y), z = Mathf.FloorToInt(eye.z);
            int found = 0;
            for (int cell = y - 1; cell <= y + 1; cell++)
            {
                int face = UpFaceAt(game, x, cell, z);
                if (face < 0)
                {
                    continue;
                }

                const float thick = LadderRules.PlateThickness;
                bool alongZ = face <= 3;
                var min = new Vector3(face == 3 ? x + 1f - thick : x, cell, face == 5 ? z + 1f - thick : z);
                var max = new Vector3(face == 2 ? x + thick : x + 1f, cell + 1f, face == 4 ? z + thick : z + 1f);
                var side = alongZ ? Vector3.forward : Vector3.right;
                var plate = default(Bounds);
                plate.SetMinMax(min - side, max + side);
                if (!plate.Contains(eye))
                {
                    plates[found++] = plate;
                }
            }

            return found;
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
