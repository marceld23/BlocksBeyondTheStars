// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

public sealed partial class GameServer
{
    /// <summary>One guaranteed placement search (<see cref="SeekSeat"/>): what is looked for, and what was found.</summary>
    private sealed class SeatSearch
    {
        internal SeatSearch(SettlementStructure structure, Random rng, List<(int Cx, int Cz, int Hw, int Hl)> reserved, SeatPolicy policy)
        {
            Structure = structure;
            Rng = rng;
            Reserved = reserved;
            Policy = policy;
        }

        internal SettlementStructure Structure { get; }

        internal Random Rng { get; }

        internal List<(int Cx, int Cz, int Hw, int Hl)> Reserved { get; }

        internal SeatPolicy Policy { get; }

        internal bool WantIsland { get; init; }

        /// <summary>Never where a player has built (for a kind that comes to a world somebody has lived on).</summary>
        internal bool AvoidPlayerEdits { get; init; }

        /// <summary>The first ring reaches only this far from the pad; 0 = as far as usual.</summary>
        internal int NearDistance { get; init; }

        /// <summary>The caller's last word on a seat: the footprint's origin at its ground level, and the seat style.</summary>
        internal Func<Vector3i, string, bool>? SeatOk { get; init; }

        /// <summary>The kind whose site rule orders the first ring; null = in the order drawn.</summary>
        internal string? SiteKind { get; init; }

        internal SeatStyles AllowedSeats { get; init; } = SeatStyles.Any;

        // ------------------------------------------------------------------ found

        internal bool Found { get; private set; }

        internal Vector3i Origin { get; private set; }

        internal int GroundY { get; private set; }

        internal bool OnIsland { get; private set; }

        internal string Seat { get; private set; } = "flat";

        internal void Take(Vector3i origin, int groundY, string seat)
        {
            Found = true;
            Origin = origin;
            GroundY = groundY;
            Seat = seat;
            OnIsland = seat == "island";
        }

        internal void Deconstruct(out Vector3i origin, out int groundY, out bool onIsland, out string seat)
            => (origin, groundY, onIsland, seat) = (Origin, GroundY, OnIsland, Seat);
    }
}
