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
/// <para>#4307: a kind that accepts only some seat styles (a buried landmark only flat or sloped dry ground) says so with
/// <see cref="SeatStyles"/>, and a candidate whose style is already out — a wet sample makes stilts or lava, a spread
/// past the slope limit makes a shelf — stops there too. Before, such a kind refused those seats only in its seat test, so
/// on a frozen ocean no seat was ever accepted, nothing could be pruned, and one landmark measured 760 candidates in full
/// (10–20 s of a world's creation).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The seat styles of the guaranteed search (#4307), as <c>Classify</c> names them: a dry seat is flat, slope or
    /// shelf by its spread; a wet one stands on stilts; lava gets a basalt plinth; a gas world's seat is an island.</summary>
    [System.Flags]
    private enum SeatStyles
    {
        None = 0,
        Flat = 1,
        Slope = 2,
        Shelf = 4,
        Stilts = 8,
        Lava = 16,
        Island = 32,
        Any = Flat | Slope | Shelf | Stilts | Lava | Island,
    }

    /// <summary>What a bounded evaluation must beat or match (#4299, #4307): the best seat so far as <c>Consider</c> ranks it
    /// (<see cref="int.MaxValue"/> = none yet), the kind's policy, the styles it accepts and the slope limit that splits a
    /// slope from a shelf.</summary>
    private readonly record struct SeatBound(int BestTier, int BestScore, SeatPolicy Policy, SeatStyles Allowed, int MaxSpread);

    /// <summary>The style of a dry seat by its spread — the split <c>Classify</c> makes.</summary>
    private static SeatStyles DryStyleOf(int spread, int maxSpread)
        => spread <= 4 ? SeatStyles.Flat : spread <= maxSpread ? SeatStyles.Slope : SeatStyles.Shelf;

    /// <summary>Whether <paramref name="allowed"/> holds the seat style named <paramref name="seat"/>.</summary>
    private static bool AllowsSeat(SeatStyles allowed, string seat) => (allowed & seat switch
    {
        "flat" => SeatStyles.Flat,
        "slope" => SeatStyles.Slope,
        "shelf" => SeatStyles.Shelf,
        "stilts" => SeatStyles.Stilts,
        "lava" => SeatStyles.Lava,
        "island" => SeatStyles.Island,
        _ => SeatStyles.None,
    }) != 0;

    /// <summary><see cref="EvaluateFootprint"/> for a candidate that has to beat the best seat so far and end in an accepted
    /// style (<paramref name="bound"/>). Null when it provably cannot — <c>Consider</c> would have left it untouched;
    /// otherwise the complete statistics, exactly as <see cref="EvaluateFootprint"/> gathers them.</summary>
    private SeatCandidate? EvaluateFootprintBounded(PlanetType planet, int ox, int oz, int w, int l, SeatBound bound)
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
            if (CannotWin(c, bound.BestTier, bound.BestScore, bound.Policy) || StyleRuledOut(c, bound))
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

    /// <summary>Whether no style a partly measured candidate can still end in is accepted (#4307). A lava sample makes a
    /// lava seat for good; a wet sample makes stilts unless a later sample is lava; a candidate dry so far ends in its spread's
    /// dry style, on stilts or in lava. A lava seat counts only for a kind that may stand in lava — <c>Consider</c> refuses
    /// it before any style test otherwise.</summary>
    private static bool StyleRuledOut(SeatCandidate c, SeatBound bound)
    {
        if (bound.Allowed == SeatStyles.Any)
        {
            return false;
        }

        bool lava = bound.Policy.AllowLava && (bound.Allowed & SeatStyles.Lava) != 0;
        if (c.LavaSamples > 0)
        {
            return !lava;
        }

        if (lava || (bound.Allowed & SeatStyles.Stilts) != 0)
        {
            return false;
        }

        return c.WetSamples > 0 || (bound.Allowed & DryStyleOf(c.Spread, bound.MaxSpread)) == 0;
    }
}
