// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.FarTerrain
{
    /// <summary>
    /// The stems under rock caps and pillar crowns. A far cell reads one column, so it can meet a cap's overhang and miss the
    /// stem beside it; the columns around the cap's middle tell where it stands. A single rock arch gets its two legs, with
    /// nothing under its bar. Sky islands, bridges and ledges have no stem and stay as they are. Runs only for a column that carries a cap or a crown, on the sampling thread.
    /// </summary>
    public sealed partial class FarTerrainSource
    {
        private const int CapReach = 8;       // the widest rock cap ends inside this distance from its middle (a sea stack's, 7)
        private const int CrownReach = 46;    // the longest crown on two pillars: 39 from its middle, a ragged rim on top
        private const int CrownStep = 2;
        private const int StemPitch = 5;      // finds every pillar: the thinnest has a radius of 4
        private const int StemRings = 4;      // a pillar stands at most 15 from the crown's middle
        private const int LegRings = 6;       // a leg stands at most 30 from any column of the bar
        private const int BarSag = 3;         // the bar of a rock arch hangs through by up to two blocks
        private const int WidestStem = 22;    // two pillars that touch; anything wider is a hill
        private const int PillarClear = 12;   // outside every pillar (radius 10) and every leg (7)
        private const int UpperStem = 3;      // the second storey's pillar, radius 3 to 5
        private const float TrueSizeCells = 1.5f; // a crown up to this many cells wide is drawn at its own size

        private enum CapState
        {
            Free,     // no stem to be drawn: it floats, or hangs on a cliff
            LeftOut,  // its stem is missing: a loose slab in the air
            Stands,
        }

        /// <summary>Finds what the column's caps and crowns stand on and notes it in <paramref name="caps"/>. Returns the bands
        /// that are done with (drawn as a <see cref="FarCap"/> or left out), one bit each; a column on a stem reads the land
        /// around it, for the stem is drawn on its own and not as a hill.</summary>
        private int PlaceCaps(Span<WorldGenerator.ColumnBand> bands, int x, int z, int ground, bool detail, List<FarCap> caps, int cell, bool drawn,
            ref FarSample sample)
        {
            int done = 0;
            for (int i = 0; i < bands.Length; i++)
            {
                var band = bands[i];
                if (!IsCap(band) || band.Top + 1 <= sample.Top)
                {
                    continue;
                }

                switch (StandingOf(band, x, z, detail, caps, cell, drawn, out var cap))
                {
                    case CapState.LeftOut:
                        done |= 1 << i;
                        break;
                    case CapState.Stands:
                        done |= (cap.Own ? 1 << i : 0) | (cap.OnGround ? 0 : StemUnder(bands, band));
                        if (ground - AttachGap > cap.Land && (cap.First.Holds(x, z) || cap.Second.Holds(x, z)))
                        {
                            ground = cap.Land;
                            sample = GroundSample(x, z, ground, detail);
                        }

                        break;
                }
            }

            return done;
        }

        /// <summary>The bit of the rock band that carries a second storey here: its stem is drawn on its own, not as a slab a cell wide.</summary>
        private static int StemUnder(Span<WorldGenerator.ColumnBand> bands, in WorldGenerator.ColumnBand crown)
        {
            int bits = 0;
            for (int i = 0; i < bands.Length; i++)
            {
                bits |= Carries(bands[i], crown) ? 1 << i : 0;
            }

            return bits;
        }

        private static bool Carries(in WorldGenerator.ColumnBand rock, in WorldGenerator.ColumnBand crown)
            => rock.Kind == WorldGenerator.BandKind.Rock && rock.Bottom < crown.Bottom && rock.Top + 1 + AttachGap >= crown.Bottom;

        /// <summary>A cap, a crown, or the pond in a crown's middle.</summary>
        private bool IsCap(in WorldGenerator.ColumnBand band)
            => band.Kind == WorldGenerator.BandKind.Cap || band.Kind == WorldGenerator.BandKind.Crown
                || (band.Kind == WorldGenerator.BandKind.IslandPond && !Planet.FloatingIslands);

        private CapState StandingOf(in WorldGenerator.ColumnBand band, int x, int z, bool detail, List<FarCap> caps, int cell, bool drawn, out FarCap cap)
        {
            for (int k = 0; k < caps.Count; k++)
            {
                if (caps[k].Covers(x, z, band.Top + 1))
                {
                    cap = caps[k];
                    if (drawn && !cap.Drawn)
                    {
                        caps[k] = cap = cap.AsDrawn();
                    }

                    return CapState.Stands;
                }
            }

            cap = default;
            bool rock = band.Kind == WorldGenerator.BandKind.Cap;
            var extent = CapExtent(x, z, band.Top, rock ? 1 : CrownStep, rock ? CapReach * 2 : CrownReach * 2, out int cx, out int cz);
            var found = rock ? RockStems(cx, cz, extent, band) : CrownStems(cx, cz, band);
            if (found.Carried == 0)
            {
                return found.Missing ? CapState.LeftOut : rock ? CapState.Free : BalconyState(found, x, z, cell);
            }

            bool bar = rock && found.Second.HalfX > 0;
            if (found.Second.HalfX > 0)
            {
                extent = bar ? Between(found.First, found.Second) : Join(extent, Join(CapExtent(found.First, band.Top), CapExtent(found.Second, band.Top)));
            }

            var middle = MiddleOf(found, cx, cz, band, bar);
            if (middle.Kind == WorldGenerator.BandKind.IslandPond)
            {
                middle.Kind = WorldGenerator.BandKind.Crown; // one colour for the whole top: the meadow's, not its pond's
            }

            bool own = rock || (extent.East - extent.West < cell * TrueSizeCells && extent.North - extent.South < cell * TrueSizeCells);
            var body = new FarFloat(Math.Min(middle.Bottom, band.Bottom), middle.Top + 1, FarFloatKind.Solid, BandSample(middle, x, z, detail), SideBlockOf(band));
            cap = new FarCap(body, extent, found.First, found.Second, found.Land, own, bar, drawn);
            caps.Add(cap);
            return CapState.Stands;
        }

        /// <summary>What was found under a cap: up to two stems, how many of them carry this cap, and the land around them.</summary>
        private struct Stems
        {
            public FarStem First;
            public FarStem Second;
            public int Carried;
            public int Land;

            /// <summary>A small cap on its own without a stem: a loose slab in the air.</summary>
            public bool Missing;
        }

        /// <summary>A balcony on a pillar's side carries no stem of its own. Beside its pillar it stays a slab; where the slab
        /// would hang clear of it, or be a coarse cell wide, it is left out.</summary>
        private static CapState BalconyState(in Stems pillars, int x, int z, int cell)
        {
            if (pillars.First.HalfX == 0)
            {
                return CapState.Free;
            }

            int gap = pillars.First.Gap(x, z);
            if (pillars.Second.HalfX > 0)
            {
                gap = Math.Min(gap, pillars.Second.Gap(x, z));
            }

            return gap > cell / 2 || cell > 2 * CapReach ? CapState.LeftOut : CapState.Free;
        }

        /// <summary>The outermost columns of the cap with this top, measured along the axes through its middle.</summary>
        private (int West, int East, int South, int North) CapExtent(int x, int z, int top, int step, int limit, out int cx, out int cz)
        {
            cx = x;
            cz = z;
            int west = 0, east = 0, south = 0, north = 0;
            for (int pass = 0; pass < 2; pass++) // the second pass measures through the middle the first one found
            {
                west = cx - CapRun(cx, cz, -step, 0, top, limit);
                east = cx + CapRun(cx, cz, step, 0, top, limit);
                cx = (west + east) >> 1;
                south = cz - CapRun(cx, cz, 0, -step, top, limit);
                north = cz + CapRun(cx, cz, 0, step, top, limit);
                cz = (south + north) >> 1;
            }

            return (west, east, south, north);
        }

        /// <summary>The same measured once through a stem: the axes through the middle of a long crown miss its slanting ends.</summary>
        private (int West, int East, int South, int North) CapExtent(in FarStem stem, int top)
            => (stem.X - CapRun(stem.X, stem.Z, -CrownStep, 0, top, CrownReach * 2), stem.X + CapRun(stem.X, stem.Z, CrownStep, 0, top, CrownReach * 2),
                stem.Z - CapRun(stem.X, stem.Z, 0, -CrownStep, top, CrownReach * 2), stem.Z + CapRun(stem.X, stem.Z, 0, CrownStep, top, CrownReach * 2));

        /// <summary>The ground a bar covers between its legs, the legs included.</summary>
        private static (int West, int East, int South, int North) Between(in FarStem a, in FarStem b)
            => (Math.Min(a.X - a.HalfX, b.X - b.HalfX), Math.Max(a.X + a.HalfX, b.X + b.HalfX),
                Math.Min(a.Z - a.HalfZ, b.Z - b.HalfZ), Math.Max(a.Z + a.HalfZ, b.Z + b.HalfZ));

        private static (int West, int East, int South, int North) Join((int West, int East, int South, int North) a, (int West, int East, int South, int North) b)
            => (Math.Min(a.West, b.West), Math.Max(a.East, b.East), Math.Min(a.South, b.South), Math.Max(a.North, b.North));

        private int CapRun(int x, int z, int dx, int dz, int top, int limit)
        {
            int step = Math.Abs(dx + dz), run = 0;
            while (run < limit && TryCapAt(x + dx, z + dz, top, 0, out _))
            {
                x += dx;
                z += dz;
                run += step;
            }

            return run;
        }

        /// <summary>The cap or crown over a column whose top lies within <paramref name="slack"/> of the given one.</summary>
        private bool TryCapAt(int x, int z, int top, int slack, out WorldGenerator.ColumnBand found)
        {
            Span<WorldGenerator.ColumnBand> bands = stackalloc WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
            int n = _generator.GetExtraBands(Planet, x, z, bands);
            for (int i = 0; i < n; i++)
            {
                if (IsCap(bands[i]) && Math.Abs(bands[i].Top - top) <= slack)
                {
                    found = bands[i];
                    return true;
                }
            }

            found = default;
            return false;
        }

        /// <summary>The band over the cap's middle (a bar's: between its legs), so every column that meets the cap reads the same
        /// heights; the rim of a crown lies higher than the rock it rests on.</summary>
        private WorldGenerator.ColumnBand MiddleOf(in Stems found, int cx, int cz, in WorldGenerator.ColumnBand band, bool bar)
        {
            int x = bar ? (found.First.X + found.Second.X) >> 1 : cx, z = bar ? (found.First.Z + found.Second.Z) >> 1 : cz;
            return TryCapAt(x, z, band.Top, bar ? BarSag : 0, out var middle) ? middle : band;
        }

        /// <summary>The stem in the middle of a small rock cap, from what stands under the cap itself: beyond it the land may be a
        /// terrace or a gorge's wall. <paramref name="past"/> counts the sides on which the cap reaches past the stem.</summary>
        private bool CapStem(int cx, int cz, (int West, int East, int South, int North) extent, in WorldGenerator.ColumnBand band,
            out FarStem stem, out int land, out int past)
        {
            int a = _generator.SurfaceHeight(Planet, extent.West - 1, cz), b = _generator.SurfaceHeight(Planet, extent.East + 1, cz);
            int c = _generator.SurfaceHeight(Planet, cx, extent.South - 1), d = _generator.SurfaceHeight(Planet, cx, extent.North + 1);
            land = SecondLowest(a, b, c, d, out int lowest);
            int peak = int.MinValue, px = cx, pz = cz;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int h = _generator.SurfaceHeight(Planet, cx + i, cz + j);
                    if (h > peak || (h == peak && i == 0 && j == 0))
                    {
                        (peak, px, pz) = (h, cx + i, cz + j);
                    }
                }

            stem = default;
            past = 0;
            if (peak - land <= AttachGap)
            {
                return false;
            }

            int wanted = land + ((peak - land + 1) / 2);
            int west = StemRun(px, pz, -1, 0, wanted, px - extent.West), east = StemRun(px, pz, 1, 0, wanted, extent.East - px);
            int south = StemRun(px, pz, 0, -1, wanted, pz - extent.South), north = StemRun(px, pz, 0, 1, wanted, extent.North - pz);
            past = (px - west > extent.West ? 1 : 0) + (px + east < extent.East ? 1 : 0) + (pz - south > extent.South ? 1 : 0) + (pz + north < extent.North ? 1 : 0);
            stem = new FarStem(px + ((east - west) / 2), pz + ((north - south) / 2), Math.Max(1, (west + east + 1) / 2), Math.Max(1, (south + north + 1) / 2),
                lowest, band.Top);
            return true;
        }

        /// <summary>True when no cap of about this height lies at <see cref="CapReach"/> in any direction: a small cap on its
        /// own, not a piece of an arch, a bridge or a ledge.</summary>
        private bool IsLoose(int cx, int cz, int top)
        {
            for (int side = 0; side < 4; side++)
                for (int k = 0; k < 4; k++)
                {
                    var (a, b) = k switch { 0 => (8, 0), 1 => (7, 3), 2 => (6, 6), _ => (3, 7) };
                    var (dx, dz) = side switch { 0 => (a, b), 1 => (-b, a), 2 => (-a, -b), _ => (b, -a) };
                    if (TryCapAt(cx + dx, cz + dz, top, AttachGap, out _))
                    {
                        return false;
                    }
                }

            return true;
        }

        /// <summary>The stem in the middle of a rock cap, or the two legs of a rock arch whose bar the column met.</summary>
        private Stems RockStems(int cx, int cz, (int West, int East, int South, int North) extent, in WorldGenerator.ColumnBand band)
        {
            bool stands = CapStem(cx, cz, extent, band, out var stem, out int land, out int past);
            bool loose = IsLoose(cx, cz, band.Top);
            if (stands && (loose || past >= 3)) // the bar that starts at an arch's leg reaches past it on one side only
            {
                return new Stems { First = stem, Carried = 1, Land = land };
            }

            if (loose)
            {
                return new Stems { Missing = true };
            }

            var found = StemsAround(cx, cz, band, LegRings, BarSag);
            return found.Carried == 2 && IsBar(found.First, found.Second, band.Top) ? found : default;
        }

        /// <summary>Whether two stems are the legs of one arch: narrow, and the bar runs all the way between them.</summary>
        private bool IsBar(in FarStem a, in FarStem b, int top)
        {
            if (Math.Max(Math.Max(a.HalfX, a.HalfZ), Math.Max(b.HalfX, b.HalfZ)) > CapReach)
            {
                return false; // the banks of a rift under a natural bridge, not legs
            }

            for (int k = 1; k < 8; k++)
            {
                if (!TryCapAt(a.X + ((b.X - a.X) * k / 8), a.Z + ((b.Z - a.Z) * k / 8), top, BarSag, out _))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The one or two pillars under a crown — or the rock band that carries the second storey of a pillar island.</summary>
        private Stems CrownStems(int cx, int cz, in WorldGenerator.ColumnBand band)
        {
            Span<WorldGenerator.ColumnBand> bands = stackalloc WorldGenerator.ColumnBand[WorldGenerator.MaxColumnBands];
            int n = _generator.GetExtraBands(Planet, cx, cz, bands);
            for (int i = 0; i < n; i++)
            {
                if (Carries(bands[i], band))
                {
                    // It stands on the crown below: the ground stays as it is.
                    return new Stems { First = new FarStem(cx, cz, UpperStem, UpperStem, bands[i].Bottom, band.Top), Carried = 1, Land = FarCap.OnCrown };
                }
            }

            return StemsAround(cx, cz, band, StemRings, 0);
        }

        /// <summary>Looks for stems on a coarse grid around a column, the nearest rings first. The legs of a bar
        /// (<paramref name="sag"/> over 0) count only when they carry it.</summary>
        private Stems StemsAround(int cx, int cz, in WorldGenerator.ColumnBand band, int rings, int sag)
        {
            var found = default(Stems);
            int land = LandAround(cx, cz, PillarClear, out _), widest = sag > 0 ? CapReach : WidestStem; // an arch's leg is narrow
            for (int ring = 0; ring <= rings && found.Second.HalfX == 0; ring++)
                for (int j = -ring; j <= ring; j++)
                    for (int i = -ring; i <= ring; i += Math.Abs(j) == ring || ring == 0 ? 1 : 2 * ring)
                    {
                        int x = cx + (i * StemPitch), z = cz + (j * StemPitch);
                        if (found.Second.HalfX > 0 || found.First.Holds(x, z)
                            || !GroundStem(x, z, band, land, widest, out var stem, out int around) || found.First.Holds(stem.X, stem.Z))
                        {
                            continue;
                        }

                        // A bar ends in the middle of its leg: look a little toward the column it was met at.
                        int inX = stem.X + (sag * Math.Sign(cx - stem.X)), inZ = stem.Z + (sag * Math.Sign(cz - stem.Z));
                        bool carries = TryCapAt(inX, inZ, band.Top, sag, out _);
                        if (carries || sag == 0)
                        {
                            Note(ref found, stem, carries, around);
                        }
                    }

            return found;
        }

        private static void Note(ref Stems found, in FarStem stem, bool carries, int around)
        {
            found.Carried += carries ? 1 : 0;
            if (found.First.HalfX == 0)
            {
                found.First = stem;
                found.Land = around;
            }
            else
            {
                found.Second = stem;
                found.Land = Math.Min(found.Land, around);
            }
        }

        /// <summary>The narrow rise of ground a column belongs to: at least half as high over the <paramref name="land"/> as the
        /// cap. Its middle and width are measured along both axes. False on ordinary land and on a hill: anything over
        /// <paramref name="widest"/> to each side.</summary>
        private bool GroundStem(int x, int z, in WorldGenerator.ColumnBand band, int land, int widest, out FarStem stem, out int around)
        {
            stem = default;
            around = land;
            int wanted = (land + band.Bottom + 1) / 2;
            if (band.Bottom - land <= AttachGap + 1 || _generator.SurfaceHeight(Planet, x, z) < wanted)
            {
                return false;
            }

            int halfX = 0, halfZ = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                if (!StemWidth(x, z, 1, 0, wanted, widest, out halfX, out int shift))
                {
                    return false;
                }

                x += shift;
                if (!StemWidth(x, z, 0, 1, wanted, widest, out halfZ, out shift))
                {
                    return false;
                }

                z += shift;
            }

            around = LandAround(x, z, Math.Max(PillarClear, Math.Max(halfX, halfZ) + 2), out int lowest);
            stem = new FarStem(x, z, Math.Max(1, halfX), Math.Max(1, halfZ), lowest, band.Top);
            return true;
        }

        /// <summary>Half the width of a rise along one axis, and how far its middle lies from the column. False over
        /// <paramref name="widest"/>: beside a cliff most columns of the search stand on such a hill, so the first long run ends it.</summary>
        private bool StemWidth(int x, int z, int dx, int dz, int wanted, int widest, out int half, out int shift)
        {
            int back = StemRun(x, z, -dx, -dz, wanted, (2 * widest) + 1);
            int ahead = back > 2 * widest ? 0 : StemRun(x, z, dx, dz, wanted, (2 * widest) + 1);
            half = (back + ahead + 1) >> 1;
            shift = (ahead - back) >> 1;
            return half <= widest;
        }

        private int StemRun(int x, int z, int dx, int dz, int wanted, int limit)
        {
            int run = 0;
            while (run < limit && _generator.SurfaceHeight(Planet, x + ((run + 1) * dx), z + ((run + 1) * dz)) >= wanted)
            {
                run++;
            }

            return run;
        }

        /// <summary>The ground around a column: the second lowest of four columns at a distance (another stem may stand on one of
        /// them), and the lowest.</summary>
        private int LandAround(int x, int z, int distance, out int lowest)
        {
            int a = _generator.SurfaceHeight(Planet, x - distance, z), b = _generator.SurfaceHeight(Planet, x + distance, z);
            int c = _generator.SurfaceHeight(Planet, x, z - distance), d = _generator.SurfaceHeight(Planet, x, z + distance);
            return SecondLowest(a, b, c, d, out lowest);
        }

        private static int SecondLowest(int a, int b, int c, int d, out int lowest)
        {
            lowest = Math.Min(Math.Min(a, b), Math.Min(c, d));
            int low = Math.Max(Math.Min(a, b), Math.Min(c, d));                // the larger of the two pair minima …
            return Math.Min(low, Math.Min(Math.Max(a, b), Math.Max(c, d)));    // … unless a pair maximum lies below it
        }
    }
}
