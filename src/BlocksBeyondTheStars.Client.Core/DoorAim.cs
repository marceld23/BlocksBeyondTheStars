// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A door on the aim ray. Doors are no blocks, so the walk through the cells (<see cref="AimWalk"/>) does not see them: how far
    /// away one stands comes from the door view, infinitely far when there is none, and is compared with the block the walk found.
    /// </summary>
    public static class DoorAim
    {
        /// <summary>Whether the ray meets the door before (or with) the block it ends at.</summary>
        public static bool StandsBefore(float doorDistance, in AimRay ray, in AimHit block) => doorDistance <= DistanceTo(ray, block);

        /// <summary>#4928: whether a door keeps a tool with a longer reach from the block behind it. <paramref name="further"/> is how
        /// much longer that reach is. The normal reach asks for the door itself first, so nothing changes there.</summary>
        public static bool StopsFarDig(float further, float doorDistance, in AimRay ray, in AimHit block)
            => further > 0f && StandsBefore(doorDistance, ray, block);

        /// <summary>The tip of a tall plant stands outside the plant's own cell: there the walk's own distance counts.</summary>
        private static float DistanceTo(in AimRay ray, in AimHit block)
            => block.OutsideCell
                ? block.Distance
                : RayBox.Entry(ray.Ox, ray.Oy, ray.Oz, ray.Dx, ray.Dy, ray.Dz,
                    block.X, block.Y, block.Z, block.X + 1f, block.Y + 1f, block.Z + 1f);
    }
}
