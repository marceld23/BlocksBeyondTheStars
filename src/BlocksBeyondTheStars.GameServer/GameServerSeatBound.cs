// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4299: the wider rings of the guaranteed placement search (<see cref="TryPlaceStructureGuaranteed"/>) without the work that
/// cannot change their answer. Creating a world on a wet start planet spent most of its "settlements" step there: the first
/// ring failed its wet test, and every candidate of the wider rings was measured in full — up to 100 sample columns, each with
/// a lava, an ice and a water test, and a water test on a sealed pond is a flood fill over up to 4,096 columns. Most of those
/// candidates had already lost: a better seat was known.
/// <para>The bounded evaluation measures the ground heights first (cheap, and they fix the spread, the median and the
/// highest sample exactly), then runs the wet tests sample by sample and stops as soon as the candidate cannot beat the best
/// seat so far under <c>Consider</c>'s ranking — tier first, then score. That proof only needs the counts that can still
/// grow: a wet or lava sample never leaves a candidate again, so each partial count is a floor of the final one, and the
/// final tier can only stay or get worse. A candidate that might still win is measured in full, sample for sample as before,
/// so the winner — and everything derived from it (seat style, ground level, the caller's seat test) — is the same, and no
/// random draw moves.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary><see cref="EvaluateFootprint"/> for a candidate that has to beat the best seat so far
    /// (<paramref name="bestTier"/>, <paramref name="bestScore"/> as <c>Consider</c> ranks them; <see cref="int.MaxValue"/>
    /// = none yet). Null when the candidate provably cannot — <c>Consider</c> would have left it untouched; otherwise the
    /// complete statistics, exactly as <see cref="EvaluateFootprint"/> gathers them.</summary>
    private SeatCandidate? EvaluateFootprintBounded(PlanetType planet, int ox, int oz, int w, int l, int bestTier, int bestScore,
        SeatPolicy policy)
    {
        var samples = new List<(int X, int Z)>(FootprintSamples(ox, oz, w, l));
        var heights = new List<int>(samples.Count);
        foreach (var (x, z) in samples)
        {
            heights.Add(_generator.SurfaceHeight(planet, x, z));
        }

        heights.Sort();
        var c = new SeatCandidate
        {
            MedianY = heights[heights.Count / 2],
            MaxY = heights[^1],
            Spread = heights[^1] - heights[0],
            Samples = samples.Count, // the score's divisor is final from the start
        };

        // The sea's columns first: their wet test is settled by the sea level, while a column above it may need a sealed
        // pond's flood fill. Each sample is still tested once, and the counts and the highest water surface do not depend
        // on the order — a losing candidate just stops before the flood fill more often.
        var ordered = new List<(int X, int Z)>(samples.Count);
        var above = new List<(int X, int Z)>(samples.Count);
        foreach (var s in samples)
        {
            (_generator.IsSeaColumn(planet, s.X, s.Z) ? ordered : above).Add(s);
        }

        ordered.AddRange(above);
        bool seaIceIsWet = SeaIceIsWet;
        foreach (var (x, z) in ordered)
        {
            if (CannotWin(c, bestTier, bestScore, policy))
            {
                return null; // the remaining wet tests could only make it worse
            }

            AddWetness(planet, c, x, z, seaIceIsWet);
        }

        return c;
    }

    /// <summary>One sample column's lava / ice / water test with the bookkeeping of <see cref="EvaluateFootprint"/>: lava
    /// first, then (from <see cref="WorldDescription.SeaIceWetGeneration"/>) ice, then water.</summary>
    private void AddWetness(PlanetType planet, SeatCandidate c, int x, int z, bool seaIceIsWet)
    {
        if (_generator.IsSurfaceLava(planet, x, z))
        {
            c.LavaSamples++;
        }
        else if (seaIceIsWet && _generator.TryGetIceSurface(planet, x, z, out int iceTop))
        {
            c.WetSamples++;
            c.WaterTop = System.Math.Max(c.WaterTop, iceTop);
        }
        else if (_generator.TryGetWaterSurface(planet, x, z, out int waterTop, out _))
        {
            c.WetSamples++;
            c.WaterTop = System.Math.Max(c.WaterTop, waterTop);
        }
    }

    /// <summary>Whether every completion of a partly measured candidate loses to the best seat so far under
    /// <c>Consider</c>: a tier-3 lava seat scored by its lava share, a tier-1 (stilts) or tier-2 wet seat scored by its wet
    /// share, a tier-0 dry seat scored by its spread (negated for kinds that prefer rugged ground); lower wins, a tie keeps
    /// the earlier seat. The spread is already final, the counts only grow, and a further wet or lava sample only moves the
    /// candidate to a worse tier.</summary>
    private static bool CannotWin(SeatCandidate c, int bestTier, int bestScore, SeatPolicy policy)
    {
        int n = System.Math.Max(1, c.Samples);
        if (c.LavaSamples > 0)
        {
            // Lava is final: refused outright for a kind that may not stand in it, else tier 3 with a share that only grows.
            return !policy.AllowLava || bestTier < 3 || (bestTier == 3 && c.LavaSamples * 1000 / n >= bestScore);
        }

        if (bestTier == int.MaxValue)
        {
            return false; // no seat yet: anything Consider accepts wins
        }

        if (c.WetSamples > 0)
        {
            // The wet tier at best (lava would make it tier 3), with a share that only grows.
            int wetTier = policy.AllowStilts ? 1 : 2;
            return bestTier < wetTier || (bestTier == wetTier && c.WetSamples * 1000 / n >= bestScore);
        }

        // Dry so far: at best a tier-0 seat with its final spread score; any wet or lava sample only makes it worse.
        return bestTier == 0 && (policy.PreferRugged ? -c.Spread : c.Spread) >= bestScore;
    }
}
