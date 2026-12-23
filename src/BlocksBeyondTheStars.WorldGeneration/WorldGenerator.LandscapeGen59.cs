// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>Terrain generation 59 (#4548): the landscape character — how a world composes the landforms and biomes it has
/// (partial of <see cref="WorldGenerator"/>). A calm world spreads one biome over a wide plain, an exciting one lifts half of
/// itself into mountains. Everything here is resolved once per world into a <see cref="LandscapeLayout"/>; a world without a
/// character (<see cref="LandscapeKind.None"/>, so every older generation) has no layout and takes the classic path unchanged.
/// <para>Two rules hold throughout: a rolled SHARE is cut at the measured quantile of its field (the sand sea's method, #2000),
/// so 85 % really is about 85 %; and the relief reads fields of the position only, never the height, so it cannot feed back into
/// itself.</para></summary>
public sealed partial class WorldGenerator
{
    private const long LandscapeSalt = 0x1A4D5CA9;       // the layout's own rolls
    private const long LandscapeFieldSalt = 0x1A4DF1E1D; // where the wild land lies
    private const long LandscapeWarpSalt = 0x1A4D3A29;   // ragged outlines of the lone range and of the halves
    private const double ClassicBiomeWavelength = 360.0;
    private const double MinBiomeShare = 0.04;           // a biome-bound species always finds ground
    private const double ForeignBiomeCap = 0.60;         // how far a biome that is not the type's own may dominate

    /// <summary>How the wild land of a world is laid out.</summary>
    private enum WildForm
    {
        None,   // one relief everywhere
        Field,  // the top share of a broad noise field
        Range,  // one mountain range at a rolled place
        Halves, // one half of the globe
    }

    /// <summary>A world's composition in numbers, rolled once from its seed (#4551–#4554). Immutable after the profile is built.</summary>
    private sealed class LandscapeLayout
    {
        public LandscapeKind Kind;
        public double ScaleMul = 1.0;       // the relief wavelength: longer hills
        public double RegionMul = 1.0;      // the size of style and archetype regions
        public double BiomeWavelength = ClassicBiomeWavelength;
        public double AltitudeWeight = 0.4; // how much of the biome mix is altitude: large regions need less, or every hill cuts them up
        public double Landforms = 1.0;      // how often the large landforms appear
        public double RiverSources = 1.0;   // springs per area: fewer where the high ground is one block and every river crosses the plain

        public double Calm = 1.0;           // factor on the world's own relief in calm land …
        public double Wild = 1.0;           // … and in wild land
        public double Ranges, Gorges;       // the part of the wild relief that is mountain range / gorge country (0..1)
        public double Strength = 1.0;       // the height of those shapes

        public WildForm Form;
        public double WildShare;
        public double FieldScale, Threshold, Blend;
        public double CentreX, CentreZ, HalfLength, HalfWidth, AxisX, AxisZ; // the lone range
        public bool AcrossLatitudes;        // the halves: north/south instead of east/west
        public double Phase;

        /// <summary>The rolled share per biome of <see cref="Mixed"/>, or null = the classic equal cut.</summary>
        public double[]? Shares;

        /// <summary>The resolved biomes the mix spreads over (all but a sand sea and a hot zone).</summary>
        public int[] Mixed = System.Array.Empty<int>();

        /// <summary>The region field's quantiles at the cumulative shares — where a biome's relief multiplier changes.</summary>
        public double[] RegionCuts = System.Array.Empty<double>();
    }

    /// <summary>The landscape character of this world (#4549), <see cref="LandscapeKind.None"/> when it has none.</summary>
    public LandscapeKind LandscapeOf(PlanetType planet) => WonderFor(planet).Landscape?.Kind ?? LandscapeKind.None;

    /// <summary>The body the world's players start on (#4549): it always rolls an average character. A galaxy-global setting like
    /// the terrain generation — every sibling carries it, and the client gets it with the join and the world info. Call BEFORE any
    /// height query.</summary>
    public void SetStartBody(string? bodyId)
    {
        _startBodyId = bodyId ?? string.Empty;
        InvalidateColumnCaches();
    }

    private string _startBodyId = string.Empty;

    /// <summary>Whether this generator stands on the world's start planet (#4550).</summary>
    public bool OnStartBody => _startBodyId.Length != 0 && string.Equals(_startBodyId, _locationId, System.StringComparison.Ordinal);

    /// <summary>The terrain generation as the per-world caches key it: the start body of a galaxy and the same body of a galaxy that
    /// starts elsewhere are different ground (#4549).</summary>
    private int WorldVariant => OnStartBody ? _terrainGeneration + 1_000_000 : _terrainGeneration;

    // ---------------- the roll ----------------

    /// <summary>The layout's own deterministic dice.</summary>
    private sealed class LandscapeDice
    {
        private readonly DeterministicRandom _rng;

        public LandscapeDice(long seed) => _rng = new DeterministicRandom(seed);

        public double Next() => _rng.NextDouble();

        public double Roll(double lo, double hi) => lo + _rng.NextDouble() * (hi - lo);

        public int Pick(int count) => _rng.Range(0, count - 1);
    }

    private LandscapeLayout? LandscapeLayoutFor(PlanetType planet, long seed)
    {
        var kind = LandscapeCharacter.For(planet, RosterSeed, _terrainGeneration, _crateredWorld, OnStartBody);
        if (kind == LandscapeKind.None)
        {
            return null;
        }

        var dice = new LandscapeDice((seed ^ LandscapeSalt) * 2654435761L);
        double classic = dice.Roll(0.9, 1.5); // the classic drama without its extreme tail
        var land = new LandscapeLayout { Kind = kind, Calm = classic, Wild = classic };
        switch (LandscapeKinds.LevelOf(kind))
        {
            case LandscapeLevel.Calm:
                RollCalm(land, dice);
                break;
            case LandscapeLevel.Average:
                RollAverage(land, dice);
                break;
            default:
                RollExciting(land, dice);
                break;
        }

        // The type's identity (#4555): a highland's calm land is still a highland's.
        land.Calm = System.Math.Clamp(land.Calm, planet.LandscapeReliefMin, planet.LandscapeReliefMax);
        land.Wild = System.Math.Clamp(land.Wild, planet.LandscapeReliefMin, planet.LandscapeReliefMax);
        if (land.Form == WildForm.Field)
        {
            var field = SampleOverWorld((x, z) => WildField(land, seed, x, z));
            land.Threshold = Quantile(field, 1.0 - land.WildShare);
        }

        RollBiomeShares(planet, land, dice);
        if (land.Shares is { } shares)
        {
            land.RegionCuts = CutsAt(SampleOverWorld((x, z) => BiomeRegionField(land, seed, x, z)), shares);
        }

        return land;
    }

    /// <summary>The calm compositions: low relief, one lone eye-catcher, large quiet regions.</summary>
    private void RollCalm(LandscapeLayout land, LandscapeDice dice)
    {
        switch (land.Kind)
        {
            case LandscapeKind.WidePlain:
                (land.Calm, land.Wild) = (dice.Roll(0.35, 0.5), dice.Roll(0.9, 1.2));
                (land.Ranges, land.Strength) = (dice.Roll(0.4, 0.6), dice.Roll(1.1, 1.6));
                Spread(land, dice.Roll(0.05, 0.12), _circumference / dice.Roll(4.0, 5.5), 0.035);
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(2.0, 4.0), dice.Roll(700.0, 1300.0), dice.Roll(0.3, 0.6));
                land.AltitudeWeight = 0.2;
                break;

            case LandscapeKind.LoneMountains:
                (land.Calm, land.Wild) = (dice.Roll(0.35, 0.5), dice.Roll(1.0, 1.4));
                (land.Ranges, land.Strength) = (dice.Roll(0.8, 1.0), dice.Roll(2.2, 3.0));
                PlaceRange(land, dice.Roll(0.04, 0.08), dice.Roll(1.6, 2.4), dice.Roll(-1.0, 1.0), dice.Next(), dice.Next());
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(2.0, 4.0), dice.Roll(600.0, 1100.0), dice.Roll(0.0, 0.4));
                land.AltitudeWeight = 0.2;
                break;

            default: // GentleCountry
                (land.Calm, land.Wild) = (dice.Roll(0.5, 0.75), dice.Roll(1.0, 1.3));
                (land.Ranges, land.Strength) = (dice.Roll(0.2, 0.35), dice.Roll(0.5, 0.8));
                Spread(land, dice.Roll(0.04, 0.08), _circumference / dice.Roll(4.0, 6.0), 0.035);
                (land.ScaleMul, land.RegionMul, land.Landforms) = (dice.Roll(1.4, 1.8), dice.Roll(2.0, 3.0), dice.Roll(0.4, 0.8));
                (land.BiomeWavelength, land.AltitudeWeight) = (dice.Roll(900.0, 1700.0), 0.1);
                break;
        }
    }

    /// <summary>The average compositions: the classic relief, laid out in another way.</summary>
    private static void RollAverage(LandscapeLayout land, LandscapeDice dice)
    {
        switch (land.Kind)
        {
            case LandscapeKind.ColourfulMix:
                (land.BiomeWavelength, land.Landforms) = (dice.Roll(280.0, 480.0), dice.Roll(0.7, 1.3));
                break;

            case LandscapeKind.BroadRegions:
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(3.0, 5.0), dice.Roll(1000.0, 1900.0), dice.Roll(0.7, 1.4));
                land.AltitudeWeight = 0.1;
                break;

            default: // ScatteredPatches
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(0.8, 1.6), dice.Roll(300.0, 560.0), dice.Roll(0.6, 1.3));
                break;
        }
    }

    /// <summary>The exciting compositions: about half of the world is wild land.</summary>
    private void RollExciting(LandscapeLayout land, LandscapeDice dice)
    {
        switch (land.Kind)
        {
            case LandscapeKind.TwoHalves:
                (land.Calm, land.Wild) = (dice.Roll(0.4, 0.6), dice.Roll(1.5, 2.0));
                (land.Ranges, land.Strength) = (dice.Roll(0.5, 0.7), dice.Roll(1.9, 2.6));
                (land.Form, land.WildShare, land.Phase) = (WildForm.Halves, 0.5, dice.Next());
                land.AcrossLatitudes = dice.Next() < 0.35;
                land.RiverSources = 0.5;
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(1.5, 3.0), dice.Roll(500.0, 1000.0), dice.Roll(1.2, 1.8));
                land.AltitudeWeight = 0.2;
                break;

            case LandscapeKind.GreatMountains:
                (land.Calm, land.Wild) = (dice.Roll(0.8, 1.1), dice.Roll(1.4, 2.0));
                (land.Ranges, land.Strength) = (dice.Roll(0.65, 0.85), dice.Roll(2.1, 2.9));
                Spread(land, dice.Roll(0.45, 0.65), _circumference / dice.Roll(4.0, 7.0), 0.04);
                land.RiverSources = 0.6;
                (land.RegionMul, land.BiomeWavelength, land.Landforms) = (dice.Roll(1.0, 2.5), dice.Roll(400.0, 1000.0), dice.Roll(1.3, 1.8));
                break;

            default: // TornCountry
                (land.Calm, land.Wild) = (dice.Roll(0.4, 0.6), dice.Roll(1.2, 1.6));
                (land.Gorges, land.Strength) = (dice.Roll(0.7, 0.9), dice.Roll(2.0, 2.8));
                Spread(land, dice.Roll(0.45, 0.6), dice.Roll(260.0, 420.0), 0.025);
                (land.BiomeWavelength, land.Landforms) = (dice.Roll(200.0, 330.0), dice.Roll(1.7, 2.2));
                break;
        }
    }

    private static void Spread(LandscapeLayout land, double share, double fieldScale, double blend)
        => (land.Form, land.WildShare, land.FieldScale, land.Blend) = (WildForm.Field, share, fieldScale, blend);

    /// <summary>Lays the lone range (#4554): an ellipse of the rolled share, counted where it is at least half as wild as its core.</summary>
    private void PlaceRange(LandscapeLayout land, double share, double aspect, double heading, double u, double v)
    {
        double product = share * _circumference * LatPeriod / (System.Math.PI * RangeHalfDistance * RangeHalfDistance);
        land.Form = WildForm.Range;
        land.WildShare = share;
        land.HalfLength = System.Math.Min(System.Math.Sqrt(product * aspect), 0.42 * LatPeriod);
        land.HalfWidth = product / land.HalfLength;
        land.CentreX = u * _circumference;
        land.CentreZ = (v - 0.5) * LatPeriod;
        land.AxisX = heading; // a unit vector from one roll: no sine, whose last bit differs between platforms
        land.AxisZ = System.Math.Sqrt(1.0 - heading * heading);
    }

    private const double RangeCore = 0.45;                          // inside this distance the range is at full height
    private const double RangeHalfDistance = (1.0 + RangeCore) / 2; // where its weight is one half

    /// <summary>Rolls the biome shares (#4551). A dominating biome is one of the type's own (its surface is the type's surface): a
    /// jungle may be grass from pole to pole, never mud — another biome stops at <see cref="ForeignBiomeCap"/>.</summary>
    private void RollBiomeShares(PlanetType planet, LandscapeLayout land, LandscapeDice dice)
    {
        var biomes = ResolveBiomes(planet);
        var mixed = new System.Collections.Generic.List<int>(biomes.Count);
        for (int i = 0; i < biomes.Count; i++)
        {
            if (!biomes[i].Hot && !(biomes[i].SandSea && SandSeaWorld(planet)))
            {
                mixed.Add(i);
            }
        }

        land.Mixed = mixed.ToArray();
        int n = mixed.Count;
        if (n < 2 || land.Kind == LandscapeKind.ColourfulMix)
        {
            return; // one biome, or the classic mix
        }

        double dominant = land.Kind switch
        {
            LandscapeKind.WidePlain => 0.75 + 0.15 * dice.Next(),
            LandscapeKind.LoneMountains => 0.70 + 0.18 * dice.Next(),
            LandscapeKind.ScatteredPatches => 0.75 + 0.13 * dice.Next(),
            _ => 0.0,
        };

        var shares = new double[n];
        double spread = land.Kind == LandscapeKind.TwoHalves ? 0.3 : 1.0; // the halves share the biomes about evenly
        for (int i = 0; i < n; i++)
        {
            shares[i] = 1.0 + spread * (2.2 * dice.Next() - 0.4);
        }

        int lead = -1;
        if (dominant > 0.0)
        {
            var home = ResolveBlock(planet.SurfaceBlock);
            int from = dice.Pick(n);
            for (int i = 0; i < n && lead < 0; i++)
            {
                int candidate = (from + i) % n;
                lead = biomes[mixed[candidate]].Surface == home ? candidate : -1;
            }

            if (lead < 0)
            {
                lead = from;
                dominant = System.Math.Min(dominant, ForeignBiomeCap);
            }
        }

        land.Shares = Normalised(shares, lead, dominant);
    }

    /// <summary>The weights as shares of 1: the lead gets its share, the others split the rest, none below
    /// <see cref="MinBiomeShare"/>.</summary>
    private static double[] Normalised(double[] weights, int lead, double dominant)
    {
        double sum = 0.0;
        for (int i = 0; i < weights.Length; i++)
        {
            sum += i == lead ? 0.0 : weights[i];
        }

        double rest = lead >= 0 ? 1.0 - dominant : 1.0;
        int others = lead >= 0 ? weights.Length - 1 : weights.Length;
        double free = System.Math.Max(0.0, rest - others * MinBiomeShare);
        var shares = new double[weights.Length];
        double given = 0.0;
        for (int i = 0; i < weights.Length; i++)
        {
            shares[i] = i == lead ? 0.0 : MinBiomeShare + free * weights[i] / sum;
            given += shares[i];
        }

        if (lead >= 0)
        {
            shares[lead] = 1.0 - given;
        }

        return shares;
    }

    // ---------------- measuring a field ----------------

    /// <summary>A field's sorted values over the whole torus (128 × 64 samples, the sand sea's grid).</summary>
    private double[] SampleOverWorld(System.Func<int, int, double> field)
    {
        int period = LatPeriod;
        int stepX = System.Math.Max(8, _circumference / 128);
        int stepZ = System.Math.Max(8, period / 64);
        var values = new System.Collections.Generic.List<double>((_circumference / stepX + 1) * (period / stepZ + 1));
        for (int z = -period / 2; z < period / 2; z += stepZ)
            for (int x = 0; x < _circumference; x += stepX)
                values.Add(field(x, z));
        values.Sort();
        return values.ToArray();
    }

    private static double Quantile(double[] sorted, double share)
        => sorted[(int)(System.Math.Clamp(share, 0.0, 1.0) * (sorted.Length - 1))];

    /// <summary>The field values that part the sorted samples at the cumulative shares: one cut fewer than there are shares.</summary>
    private static double[] CutsAt(double[] sorted, double[] shares)
    {
        var cuts = new double[shares.Length - 1];
        double sum = 0.0;
        for (int i = 0; i < cuts.Length; i++)
        {
            sum += shares[i];
            cuts[i] = Quantile(sorted, sum);
        }

        return cuts;
    }

    private static int PartOf(double[] cuts, double value)
    {
        int i = 0;
        while (i < cuts.Length && value >= cuts[i])
        {
            i++;
        }

        return i;
    }

    // ---------------- where the wild land lies ----------------

    private double WildField(LandscapeLayout land, long seed, int worldX, int worldZ)
        => FbmT(seed ^ LandscapeFieldSalt, worldX, worldZ, land.FieldScale, octaves: 2);

    /// <summary>How far a column lies in the wild half: a wave once around the globe with a ragged edge, about −1.2 … 1.2.</summary>
    private double HalvesField(LandscapeLayout land, long seed, int worldX, int worldZ)
    {
        double lap = land.AcrossLatitudes ? (double)worldZ / LatPeriod : (double)worldX / _circumference;
        double warp = FbmT(seed ^ LandscapeWarpSalt, worldX, worldZ, _circumference / 14.0, octaves: 3) - 0.5;
        return Wave(lap + land.Phase) + warp * 0.9;
    }

    /// <summary>A sine-like wave of one turn (−1 … 1) out of two parabolas: exact arithmetic, the same bits on every platform.</summary>
    private static double Wave(double turns)
    {
        double t = turns - System.Math.Floor(turns);
        return t < 0.5 ? 16.0 * t * (0.5 - t) : -16.0 * (t - 0.5) * (1.0 - t);
    }

    /// <summary>The wild weight of a column (#4552): 0 = calm land, 1 = wild land, smooth between them.</summary>
    private double WildWeight(LandscapeLayout land, long seed, int worldX, int worldZ)
    {
        double t;
        switch (land.Form)
        {
            case WildForm.Field:
                t = (WildField(land, seed, worldX, worldZ) - land.Threshold) / (2.0 * land.Blend) + 0.5;
                break;

            case WildForm.Halves:
                t = HalvesField(land, seed, worldX, worldZ) / 0.36 + 0.5;
                break;

            case WildForm.Range:
                double dx = WorldConstants.WrapDeltaX(worldX - land.CentreX, _circumference);
                double dz = WorldConstants.WrapDeltaZ(worldZ - land.CentreZ, _circumference);
                double along = (dx * land.AxisX + dz * land.AxisZ) / land.HalfLength;
                double across = (dz * land.AxisX - dx * land.AxisZ) / land.HalfWidth;
                double distance = System.Math.Sqrt(along * along + across * across);
                if (distance > 1.4)
                {
                    return 0.0; // past every bulge of the outline
                }

                distance += (FbmT(seed ^ LandscapeWarpSalt, worldX, worldZ, land.HalfWidth * 0.7, octaves: 3) - 0.5) * 0.6;
                t = (1.0 - distance) / (1.0 - RangeCore);
                break;

            default:
                return 0.0;
        }

        t = System.Math.Clamp(t, 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    /// <summary>The relief of a column on a world with a character: its own relief at the calm or the wild factor, the wild land mixed
    /// with mountain ranges or gorges (#4552, #4554). Takes the drama's place.</summary>
    private double LandscapeRelief(PlanetType planet, WonderProfile w, LandscapeLayout land, double h, double own, int worldX, int worldZ)
    {
        double calm = own * land.Calm;
        double weight = WildWeight(land, w.Seed, worldX, worldZ);
        if (weight <= 0.0)
        {
            return calm;
        }

        double wild = own * land.Wild * (1.0 - land.Ranges - land.Gorges);
        double crest = (1.0 - System.Math.Abs(h)) * 2.0 - 1.0; // smooth swell → sharp ridge
        double amp = System.Math.Clamp(planet.Amplitude, 18.0, 30.0); // a plain's mountains are mountains too
        if (land.Ranges > 0.0)
        {
            // The mountains style (#700: chains along the world's grain) on lifted country.
            double r = h * 0.25 + crest * 0.30 + OrientedRidge(w.Seed, w.Grain, worldX, worldZ, w.Scale * 0.9) * 0.45;
            r = r > 0.0 ? System.Math.Pow(r, 1.35) : r;
            wild += land.Ranges * land.Strength * amp * (r * 1.7 + 0.9);
        }

        if (land.Gorges > 0.0)
        {
            double g = h * 0.35 + crest * 0.65; // the canyons style
            g = g < 0.0 ? -System.Math.Pow(-g, 0.8) : g;
            wild += land.Gorges * land.Strength * amp * g * 1.4;
        }

        return calm + (wild - calm) * weight;
    }

    // ---------------- biomes ----------------

    /// <summary>The biome region field of a world with a character: the classic field at the world's own wavelength; on a world of two
    /// halves the biomes lean with the half.</summary>
    private double BiomeRegionField(LandscapeLayout land, long seed, int worldX, int worldZ)
    {
        double n = FbmT(seed ^ 0x0B10E, worldX, worldZ, land.BiomeWavelength, octaves: 3);
        return land.Form == WildForm.Halves ? n + 0.18 * HalvesField(land, seed, worldX, worldZ) : n;
    }

    /// <summary>The mix of region field and altitude (classic 60 : 40), unclamped so a quantile cuts it cleanly.</summary>
    private double BiomeMix(WorldCalibration calib, LandscapeLayout land, long seed, int worldX, int worldZ, int surfaceY)
    {
        double region = (BiomeRegionField(land, seed, worldX, worldZ) - 0.5) * 2.4 + 0.5;
        double span = System.Math.Max(1.0, calib.AltHi - calib.AltLo);
        double altitude = System.Math.Clamp((surfaceY - calib.AltLo) / span, 0.0, 1.0);
        return region * (1.0 - land.AltitudeWeight) + altitude * land.AltitudeWeight;
    }

    /// <summary>Calibration step 9 (#4551): the mix values that give every biome its rolled share, measured over the columns the mix
    /// decides — a sand sea and the hot zones claim theirs first.</summary>
    private void CalibrateBiomeShares(PlanetType planet, WorldCalibration c, LandscapeLayout? land)
    {
        if (land?.Shares is not { } shares)
        {
            return;
        }

        long seed = PlanetSeed(planet);
        var mix = new System.Collections.Generic.List<double>(c.SampledHeights.Length);
        int period = LatPeriod, i = 0;
        for (int z = -period / 2; z < period / 2; z += c.SampleStepZ)
        {
            for (int x = 0; x < _circumference; x += c.SampleStepX)
            {
                int y = c.SampledHeights[i++];
                bool claimed = c.SandBiome >= 0 ? SandSeaColumnAt(c, seed, x, z, y) : HotZoneAt(c, seed, x, z);
                if (!claimed)
                {
                    mix.Add(BiomeMix(c, land, seed, x, z, y));
                }
            }
        }

        if (mix.Count > 0)
        {
            mix.Sort();
            c.BiomeCuts = CutsAt(mix.ToArray(), shares);
        }

        c.SampledHeights = System.Array.Empty<int>(); // only this step reads the unsorted sample
    }

    /// <summary>A biome's relief multiplier on a world with rolled shares: like <see cref="ReliefMulAt"/>, with the borders at the
    /// region field's own quantiles and a soft step across each.</summary>
    private double LandscapeReliefMul(LandscapeLayout land, double[] muls, long seed, int worldX, int worldZ)
    {
        double n = BiomeRegionField(land, seed, worldX, worldZ);
        var cuts = land.RegionCuts;
        double value = muls[land.Mixed[0]];
        for (int i = 0; i < cuts.Length; i++)
        {
            double t = System.Math.Clamp((n - cuts[i]) / 0.03 + 0.5, 0.0, 1.0);
            value += (muls[land.Mixed[i + 1]] - muls[land.Mixed[i]]) * (t * t * (3.0 - 2.0 * t));
        }

        return value;
    }

    // ---------------- large landforms ----------------

    /// <summary>The chance of a large landform per cell on this world (#4553): rarer on a calm world, more frequent on an exciting
    /// one, unchanged without a character. Every query of one family must go through here, or its parts would part company.</summary>
    private static double LandformChance(WonderProfile w, double chance)
        => w.Landscape is { } land ? System.Math.Min(0.9, chance * land.Landforms) : chance;

    /// <summary>The spectacle clusters' cell and chance (arches, mesas) on this world: they are the identity of their types, so a calm
    /// world keeps at least 60 % of them.</summary>
    private static (double Cell, double Chance) LandformCell(WonderProfile w, PlanetType planet, double baseCell, double baseChance)
    {
        var (cell, chance) = SpectacleCell(planet, baseCell, baseChance);
        return w.Landscape is { } land ? (cell, System.Math.Min(0.95, chance * System.Math.Max(0.6, land.Landforms))) : (cell, chance);
    }

    // ---------------- test seams ----------------

    /// <summary>The wild weight at a column (tests; 0 without a character).</summary>
    internal double WildWeightForTest(PlanetType planet, int worldX, int worldZ)
        => WonderFor(planet) is { Landscape: { } land } w ? WildWeight(land, w.Seed, worldX, worldZ) : 0.0;

    /// <summary>The surface block of a resolved biome (tests).</summary>
    internal BlockId BiomeSurfaceForTest(PlanetType planet, int biome) => ResolveBiomes(planet)[biome].Surface;

    /// <summary>The rolled numbers of this world's composition (tests).</summary>
    internal (double Calm, double Wild, double WildShare, double Landforms, double[]? Shares, int[] Mixed) LandscapeForTest(PlanetType planet)
        => WonderFor(planet).Landscape is { } l ? (l.Calm, l.Wild, l.WildShare, l.Landforms, l.Shares, l.Mixed)
            : (1.0, 1.0, 0.0, 1.0, null, System.Array.Empty<int>());
}
