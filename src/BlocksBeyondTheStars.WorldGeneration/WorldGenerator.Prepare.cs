// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>One finished piece of <see cref="WorldGenerator.PrepareInSlices"/>.</summary>
public readonly struct PrepareSlice
{
    public PrepareSlice(string stage, float progress, bool nextIsHeavy)
    {
        Stage = stage;
        Progress = progress;
        NextIsHeavy = nextIsHeavy;
    }

    /// <summary>What was worked on: "terrain", "heights", "climate", "rivers", "river net" or "oil".</summary>
    public string Stage { get; }

    /// <summary>0 to 1 of this preparation; it never falls.</summary>
    public float Progress { get; }

    /// <summary>The next piece cannot be cut and takes long enough to be felt in the picture.</summary>
    public bool NextIsHeavy { get; }
}

/// <summary>
/// #4789: the slow one-off part of a new world — the calibration, the routed rivers, the oil find — piece by piece (partial of
/// <see cref="WorldGenerator"/>), so a server can work it out ahead of time, a few milliseconds per tick where it has no threads.
/// <para>The same functions take the same samples in the same order and fill the same process-wide caches as the lazy first
/// question does; only who asks, and when, is new. So every world stays bit for bit the same.</para>
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>Heights, field samples and river cells per piece: under half a millisecond on a laptop, so a budget of a few
    /// milliseconds is kept in the browser too, which is several times slower.</summary>
    private const int HeightRun = 16;
    private const int FieldRun = 512;

    private const float TerrainShare = 0.02f;
    private const float HeightsShare = 0.09f;
    private const float ClimateShare = 0.12f;
    private const float RiversShare = 0.95f;
    private const float RiverNetShare = 0.98f;

    /// <summary>The samples a calibration is measured from, taken beforehand. The fields are sorted, the heights are not.</summary>
    private sealed class CalibrationSamples
    {
        public int[] Heights = Array.Empty<int>();
        public double[] Caves = Array.Empty<double>(); // empty on a world without caves
        public double[] Ores = Array.Empty<double>();
        public double[] OresFine = Array.Empty<double>();
    }

    private (long, string, int, bool, long, bool, bool, int) WorldKey(PlanetType planet)
        => (_worldSeed, planet.Key, _circumference, _crateredWorld, _locationSalt, _continentsEnabled, _lavaCoreVolcanoes, WorldVariant);

    /// <summary>Whether the process already holds everything <see cref="PrepareInSlices"/> would calculate for this body.</summary>
    public bool IsPrepared(PlanetType planet)
    {
        var key = WorldKey(planet);
        return _calibs.TryGet(key, out _) && _riverFields.TryGet(key, out _)
            && (!CarriesOilPockets(planet) || _oilFinds.TryGet(key, out _));
    }

    /// <summary>The highest surface of the whole-world height sample: natural ground, landmarks included, a cone that a sea lifts
    /// not lifted.</summary>
    public int HighestSampledSurface(PlanetType planet) => CalibFor(planet).MaxHeight;

    /// <summary>Test seam: the calibration of a body, or one built now past the process-wide cache, to compare the two.</summary>
    internal object CalibrationForTest(PlanetType planet, bool fresh = false) => fresh ? Calibrate(planet) : CalibFor(planet);

    /// <summary>Fills the process-wide calibration, river field and oil find of this generator's body, piece by piece. The
    /// generator must be a private sibling: nobody else may ask it anything until the walk has ended. Every piece may run on
    /// another thread, one at a time.</summary>
    /// <param name="urgent">Asked between pieces: true = somebody waits, take the build workers for the rest of the river grid.</param>
    public IEnumerable<PrepareSlice> PrepareInSlices(PlanetType planet, Func<bool> urgent)
    {
        if (planet.HasTerrainMap)
        {
            yield return new PrepareSlice("terrain", 0f, nextIsHeavy: true); // a map may have to be unpacked first
        }

        WonderFor(planet);
        yield return new PrepareSlice("terrain", TerrainShare, nextIsHeavy: false);

        foreach (var slice in PrepareCalibration(planet))
        {
            yield return slice;
        }

        // Always, also when somebody else built the calibration in between: the column memos of this generator may hold heights
        // taken without the lift a sea gives its volcanoes, and the river grid must not be read from those.
        InvalidateColumnCaches();
        foreach (var slice in PrepareRivers(planet, urgent))
        {
            yield return slice;
        }

        if (CarriesOilPockets(planet))
        {
            OilFindFor(planet, WonderFor(planet));
        }

        yield return new PrepareSlice("oil", 1f, nextIsHeavy: false);
    }

    private IEnumerable<PrepareSlice> PrepareCalibration(PlanetType planet)
    {
        var key = WorldKey(planet);
        if (_calibs.TryGet(key, out _))
        {
            yield break;
        }

        var (_, _, columns, rows) = CalibrationGrid();
        var samples = new CalibrationSamples { Heights = new int[columns * rows] };
        for (int from = 0; from < samples.Heights.Length; from += HeightRun)
        {
            SampleCalibration(planet, samples.Heights, from, Math.Min(HeightRun, samples.Heights.Length - from));
            yield return Between("heights", TerrainShare, HeightsShare, from + HeightRun, samples.Heights.Length);
        }

        long seed = PlanetSeed(planet);
        var fields = new[] { CaveFieldOf(planet, seed), OreFieldOf(seed), OreFineFieldOf(seed) };
        var sorted = new double[fields.Length][];
        for (int f = 0; f < fields.Length; f++)
        {
            var values = sorted[f] = new double[fields[f].Samples];
            for (int from = 0; from < values.Length; from += FieldRun)
            {
                SampleField(fields[f], values, from, Math.Min(FieldRun, values.Length - from));
                yield return Between("climate", HeightsShare, ClimateShare, (f * values.Length) + from, fields.Length * values.Length);
            }

            Array.Sort(values);
        }

        (samples.Caves, samples.Ores, samples.OresFine) = (sorted[0], sorted[1], sorted[2]);
        _calibs.GetOrBuild(key, () => Calibrate(planet, samples));
        yield return new PrepareSlice("climate", ClimateShare, nextIsHeavy: false);
    }

    private IEnumerable<PrepareSlice> PrepareRivers(PlanetType planet, Func<bool> urgent)
    {
        var key = WorldKey(planet);
        if (!_riverFields.TryGet(key, out _) && NeedsRiverGrid(planet))
        {
            int period = LatPeriod;
            var (gridW, gridH) = RiverNetwork.GridSize(_circumference, period, RiverCellSize);
            var grid = new int[gridW * gridH];
            for (int gz = 0; gz < gridH; gz++)
            {
                if (_buildWorkers > 0 && urgent())
                {
                    SampleRiverRows(planet, grid, gz, period);
                    break;
                }

                for (int gx = 0; gx < gridW; gx += HeightRun)
                {
                    RiverNetwork.SampleCells(gz, gx, Math.Min(HeightRun, gridW - gx), _circumference, period, RiverCellSize,
                        (x, z) => NaturalSurfaceHeight(planet, x, z), grid);
                    yield return Between("rivers", ClimateShare, RiversShare, (gz * gridW) + gx, grid.Length);
                }
            }

            yield return new PrepareSlice("rivers", RiversShare, nextIsHeavy: true);
            _riverFields.GetOrBuild(key, () => NaturalOnly(() => BuildRiverField(planet, grid)));
        }

        RiverFieldFor(planet); // an empty field where no river runs
        yield return new PrepareSlice("river net", RiverNetShare, nextIsHeavy: false);
    }

    private static PrepareSlice Between(string stage, float from, float to, int done, int total)
        => new(stage, from + ((to - from) * Math.Min(1f, done / (float)total)), nextIsHeavy: false);

    /// <summary>The grid of the calibration's whole-world height sample.</summary>
    private (int StepX, int StepZ, int Columns, int Rows) CalibrationGrid()
    {
        int period = LatPeriod;
        int stepX = Math.Max(8, _circumference / 188);
        int stepZ = Math.Max(8, period / 94);
        return (stepX, stepZ, (_circumference + stepX - 1) / stepX, ((period / 2) - (-period / 2) + stepZ - 1) / stepZ);
    }

    /// <summary>Takes <paramref name="count"/> heights of the calibration grid, row by row from the south, from index
    /// <paramref name="from"/> on. The flag that says "the sea is not known yet" belongs to the thread, so it is set and put back
    /// inside one call.</summary>
    private void SampleCalibration(PlanetType planet, int[] into, int from, int count)
    {
        var (stepX, stepZ, columns, _) = CalibrationGrid();
        int south = -LatPeriod / 2;
        bool before = _calibrating;
        _calibrating = true;
        try
        {
            for (int i = from; i < from + count; i++)
            {
                into[i] = NaturalSurfaceHeight(planet, (i % columns) * stepX, south + ((i / columns) * stepZ)); // #3556: the natural ground
            }
        }
        finally
        {
            _calibrating = before;
        }
    }

    /// <summary>A noise field whose distribution the calibration measures.</summary>
    private readonly struct CalibrationField
    {
        public CalibrationField(long seed, double scaleX, double scaleY, double scaleZ, int samples)
        {
            (Seed, ScaleX, ScaleY, ScaleZ, Samples) = (seed, scaleX, scaleY, scaleZ, samples);
        }

        public long Seed { get; }

        public double ScaleX { get; }

        public double ScaleY { get; }

        public double ScaleZ { get; }

        public int Samples { get; }
    }

    /// <summary>The cave field (#472); no samples on a world without caves.</summary>
    private static CalibrationField CaveFieldOf(PlanetType planet, long seed)
        => new(seed + 7777, 22.0, 16.0, 22.0, planet.CaveThreshold > 0.0 ? 4096 : 0);

    /// <summary>The ore field (#472). Ore thresholds sit at 98.5–99.5+ % quantiles, where a 4096-sample estimate drifts a vein's
    /// kept fraction by ±25 % between worlds — so both ore fields take more samples (#1024).</summary>
    private static CalibrationField OreFieldOf(long seed) => new(seed + 100, 9.0, 9.0, 9.0, 16384);

    private static CalibrationField OreFineFieldOf(long seed)
        => new(seed + OreFineFieldSalt, OreFineScale, OreFineScale, OreFineScale, 16384);

    private double[] FieldSamplesSorted(CalibrationField field)
    {
        var values = new double[field.Samples];
        SampleField(field, values, 0, values.Length);
        Array.Sort(values);
        return values;
    }

    /// <summary>Samples of a ValueT field over this world's domain; sorted they are its empirical CDF. Thresholds derived from it
    /// stay meaningful no matter how many interpolation axes the torus sampler stacks.</summary>
    private void SampleField(CalibrationField field, double[] into, int from, int count)
    {
        int period = LatPeriod;
        for (int i = from; i < from + count; i++)
        {
            double u1 = Noise.Value01(field.Seed ^ 0x5A11, i, 1, 0);
            double u2 = Noise.Value01(field.Seed ^ 0x5A11, i, 2, 0);
            double u3 = Noise.Value01(field.Seed ^ 0x5A11, i, 3, 0);
            double x = u1 * _circumference;
            double y = -2100.0 + u2 * 2180.0; // the FULL depth band caves/ore occupy (#580: floors reach ~-1990)
            double z = -period / 2.0 + u3 * period;
            into[i] = ValueT(field.Seed, x, y, z, field.ScaleX, field.ScaleY, field.ScaleZ);
        }
    }
}
