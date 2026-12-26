// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The geyser vent wears the ground around it: it takes the texture of its neighbouring block, and its top opens into a
    /// shaft with a stone rim (<c>ChunkMesher.VentForm.cs</c>).
    /// <para>
    /// A vent is a block of its own whose tile brings dark rock, so it stood as a black square in a meadow, on a beach or
    /// in the snow. The mesher draws the vent's cell as the ground block beside it
    /// (<see cref="VentHost"/>: its tile on every face, its world colour, its material). Display only: the cell stays a vent
    /// in the world, for the server, the steam and the collider. A vent with no ground beside or below it keeps its own tile
    /// and has no opening.
    /// </para>
    /// </summary>
    public static partial class ChunkMesher
    {
        private sealed partial class BlockTraits
        {
            private byte[] _ventHost; // 0 = no, 1 = yes, 2 = only where the world itself put it
            private int _vent = -1;

            /// <summary>The geyser vent's block id, 0 when the content has none. Looked up once.</summary>
            public ushort VentOf()
            {
                if (_vent < 0)
                {
                    var def = Content.GetBlock("geyser_vent");
                    _vent = def != null ? def.NumericId.Value : 0;
                }

                return (ushort)_vent;
            }

            /// <summary>Whether a vent may wear this block: natural ground (<see cref="VentGroundRules.MayWear"/>) that fills
            /// its cell — opaque, no liquid and no plant — and, for an ore, that no player placed
            /// (<see cref="VentGroundRules.OnlyNatural"/>). Built lazily (a benign race between worker threads builds the same
            /// array twice).</summary>
            public bool HostsVent(MeshBuild ctx, BlockId id, int wx, int wy, int wz)
            {
                var host = _ventHost ?? BuildVentHosts();
                byte kind = id.Value < host.Length ? host[id.Value] : (byte)0;
                return kind == 1 || (kind == 2 && !ctx.Edited(wx, wy, wz));
            }

            private byte[] BuildVentHosts()
            {
                var host = new byte[_flags.Length];
                var surfaces = VentGroundRules.WorldSurfaces(Content);
                for (int i = 1; i < host.Length; i++)
                {
                    var id = new BlockId((ushort)i);
                    var def = Content.BlockById(id);
                    bool fits = VentGroundRules.MayWear(def, surfaces)
                        && !ExposesOpaqueFace(id)
                        && (FlagsOf(id) & (TraitTransparent | TraitFlora | TraitFoliage | TraitSlimProp | TraitFluid | TraitWood)) == 0
                        && (FlagsOf(id) & TraitCollidable) != 0;
                    host[i] = !fits ? (byte)0 : VentGroundRules.OnlyNatural(def) ? (byte)2 : (byte)1;
                }

                _ventHost = host;
                return host;
            }
        }

        /// <summary>The ground a vent at (wx, wy, wz) wears: the most common ground block among its four neighbours on
        /// its own level, else among the four one level lower (a vent on a ledge), else the block right below it. Air
        /// when there is none — the vent then keeps its own tile.</summary>
        private static BlockId VentHost(MeshBuild ctx, int wx, int wy, int wz)
        {
            for (int drop = 0; drop <= 1; drop++)
            {
                ushort best = 0;
                int bestCount = 0;
                ushort a = HostAt(ctx, wx + 1, wy - drop, wz), b = HostAt(ctx, wx - 1, wy - drop, wz);
                ushort c = HostAt(ctx, wx, wy - drop, wz + 1), d = HostAt(ctx, wx, wy - drop, wz - 1);
                Tally(a, a, b, c, d, ref best, ref bestCount);
                Tally(b, a, b, c, d, ref best, ref bestCount);
                Tally(c, a, b, c, d, ref best, ref bestCount);
                Tally(d, a, b, c, d, ref best, ref bestCount);
                if (best != 0)
                {
                    return new BlockId(best);
                }
            }

            return new BlockId(HostAt(ctx, wx, wy - 1, wz));
        }

        private static ushort HostAt(MeshBuild ctx, int wx, int wy, int wz)
        {
            var id = ctx.World(wx, wy, wz);
            return !id.IsAir && ctx.Traits.HostsVent(ctx, id, wx, wy, wz) ? id.Value : (ushort)0;
        }

        /// <summary>Counts how often <paramref name="candidate"/> occurs among the four and keeps the most common one;
        /// on a tie the first in the fixed order east, west, north, south wins, so every client picks the same.</summary>
        private static void Tally(ushort candidate, ushort a, ushort b, ushort c, ushort d, ref ushort best, ref int bestCount)
        {
            if (candidate == 0)
            {
                return;
            }

            int count = (a == candidate ? 1 : 0) + (b == candidate ? 1 : 0) + (c == candidate ? 1 : 0) + (d == candidate ? 1 : 0);
            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }

        /// <summary>Vent ground: a geyser vent at (wx, wy, wz) is drawn as the ground beside it (<see cref="VentHost"/>) —
        /// <paramref name="id"/> becomes that ground, and everything after reads it. The cell stays a vent in the
        /// world; one with no ground beside or below it keeps its own tile (false).</summary>
        private static bool TakeVentHost(MeshBuild ctx, int wx, int wy, int wz, ref BlockId id)
        {
            var host = VentHost(ctx, wx, wy, wz);
            if (host.IsAir)
            {
                return false;
            }

            id = host;
            return true;
        }
    }
}
