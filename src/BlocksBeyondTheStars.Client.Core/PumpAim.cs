// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the fluid pump draws for a diver (#4915). The pump's ray stops at the first fluid cell, and under water that is the
    /// water around the diver's own head: the oil or the red fluid right in front of them could never be pumped. So from inside
    /// water the ray looks THROUGH the water for another fluid first. A block in the way ends that search, and without a find
    /// the pump draws the water, as it always did. Above water nothing changes.
    /// </summary>
    public static class PumpAim
    {
        /// <summary>The fluid the diver swims in and the ray looks through.</summary>
        public const string WaterKey = "water";

        /// <summary>The first other fluid along <paramref name="ray"/> that the pump draws, looked for through water only. False
        /// when the eye is not in water, when a block comes first and when there is none: then the ordinary aim counts.</summary>
        /// <param name="cells">The world around the eye.</param>
        /// <param name="ray">The aim ray.</param>
        /// <param name="circumference">The world's circumference, as for <see cref="AimWalk.March{T}"/>.</param>
        /// <param name="pumpable">Whether the pump draws the block with this key (<c>MiningRules.IsPumpable</c>).</param>
        /// <param name="hit">The fluid's cell.</param>
        public static bool TryOtherFluid<T>(ref T cells, in AimRay ray, int circumference, Func<string, bool> pumpable, out AimHit hit)
            where T : struct, IAimCells
        {
            hit = default;
            if (cells.KeyAt((int)Math.Floor(ray.Ox), (int)Math.Floor(ray.Oy), (int)Math.Floor(ray.Oz)) != WaterKey)
            {
                return false;
            }

            var throughWater = new ThroughWater<T>(cells, pumpable);
            return AimWalk.March(ref throughWater, ray, circumference, out hit)
                && !hit.OutsideCell // the tip of a tall plant: a block in the way
                && throughWater.IsWanted(hit.X, hit.Y, hit.Z);
        }

        /// <summary>The same world with every other fluid the pump draws standing in the ray's way like a block. A fluid it cannot
        /// draw is passed like the water.</summary>
        private struct ThroughWater<T> : IAimCells
            where T : struct, IAimCells
        {
            private readonly Func<string, bool> _pumpable;
            private T _cells;

            public ThroughWater(T cells, Func<string, bool> pumpable)
            {
                _cells = cells;
                _pumpable = pumpable;
            }

            public AimCell At(int x, int y, int z, bool fromFluid)
            {
                string? key = _cells.KeyAt(x, y, z);
                if (key == null)
                {
                    return AimCell.Open;
                }

                return _cells.IsFluid(x, y, z) && !IsWanted(key) ? AimCell.Fluid : AimCell.Block;
            }

            public bool IsFluid(int x, int y, int z) => _cells.IsFluid(x, y, z);

            public string? KeyAt(int x, int y, int z) => _cells.KeyAt(x, y, z);

            public bool IsWanted(int x, int y, int z)
                => _cells.IsFluid(x, y, z) && _cells.KeyAt(x, y, z) is { } key && IsWanted(key);

            private readonly bool IsWanted(string key) => key != WaterKey && _pumpable(key);
        }
    }
}
