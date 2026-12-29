// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: where a dive arrives — the place on the map under a point of the turning globe.</summary>
public sealed class DivePointTests
{
    private const int Circ = 6144;

    /// <summary>What lies under the nose in space is what lies under the ship in the air: every longitude, at any hour, for a
    /// globe whose map runs either way round.</summary>
    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(37.0, 1.0)]
    [InlineData(-120.0, -1.0)]
    public void APlace_GoesToTheGlobe_AndBack(double seam, double direction)
    {
        foreach (double time in new[] { 0.0, 0.2, 0.35, 0.5, 0.93 })
        {
            double yaw = PlanetSpin.YawDegrees(time, sunAzimuthDeg: 71, seam, direction);
            for (int i = 0; i < 24; i++)
            {
                float x = i * Circ / 24f, z = (i - 12) * 80f;
                var (u, v) = DivePoint.ToGlobe(x, z, Circ);
                double az = PlanetSpin.AzimuthOf(u, yaw, seam, direction);
                Assert.True(Around(PlanetSpin.LongitudeAt(az, yaw, seam, direction) - u) < 1e-5);

                // The same through a point of the globe, turned back into its own frame as Unity does it.
                double local = (az + yaw) * Math.PI / 180.0, el = (v - 0.5) * Math.PI;
                PlanetSpin.MapPointOf(Math.Cos(el) * Math.Cos(local), Math.Sin(el), Math.Cos(el) * Math.Sin(local), seam, direction, out double mapU, out double mapV);
                var (backX, backZ) = DivePoint.FromGlobe((float)mapU, (float)mapV, Circ);
                Assert.True(Around((backX - x) / Circ) * Circ < 0.05, $"{x} -> {backX} at {time}");
                Assert.Equal(z, backZ, 1);
            }
        }
    }

    [Fact]
    public void TheSeam_GivesACanonicalPlace()
    {
        foreach (float u in new[] { 0f, 1f, -0.25f, 3.75f, 0.99999994f, -1e-9f })
        {
            Assert.InRange(DivePoint.FromGlobe(u, 0.5f, Circ).X, 0f, Circ - 0.0001f);
        }

        Assert.Equal(DivePoint.ToGlobe(100, 40, Circ), DivePoint.ToGlobe(100 + (2 * Circ), 40, Circ));
        var (_, v) = DivePoint.ToGlobe(100, 40 + WorldConstants.LatitudePeriodFor(Circ), Circ);
        Assert.Equal(DivePoint.ToGlobe(100, 40, Circ).V, v, 5);
    }

    [Fact]
    public void ThePoles_AreHeldAtSixtyDegrees_AndTheServerAgrees()
    {
        int period = WorldConstants.LatitudePeriodFor(Circ);
        Assert.Equal(period / 3f, DivePoint.FromGlobe(0.4f, 1f, Circ).Z, 1);
        Assert.Equal(-period / 3f, DivePoint.FromGlobe(0.4f, 0f, Circ).Z, 1);
        foreach (float v in new[] { 0f, 0.1f, 0.5f, 0.71f, 1f })
        {
            int z = (int)Math.Floor(DivePoint.FromGlobe(0.4f, v, Circ).Z);
            Assert.InRange(Math.Abs(BlocksBeyondTheStars.Shared.Flight.AtmosphereFlightRules.ClampEntryZ(z, Circ) - z), 0, 1);
        }
    }

    [Fact]
    public void WithoutASize_NothingBreaks()
    {
        Assert.Equal((0f, 0f), DivePoint.FromGlobe(0.3f, 0.7f, 0));
        Assert.Equal((0f, 0.5f), DivePoint.ToGlobe(20f, 30f, 0));
        PlanetSpin.MapPointOf(0, 0, 0, 0, 1, out double u, out double v);
        Assert.Equal((0.0, 0.5), (u, v));
        PlanetSpin.MapPointOf(0, 1, 0, 0, 1, out u, out v);
        Assert.Equal((0.0, 1.0), (u, v));
    }

    [Fact]
    public void UnderTheNose_IsWhereItsLineMeetsTheGlobe()
    {
        var ship = new Vector3(0f, 0f, -30f);
        Near(new Vector3(0f, 0f, -1f), DivePoint.UnderNose(ship, Vector3.UnitZ, 20f));

        var slanted = Vector3.Normalize(new Vector3(0.3f, 0f, 1f));
        var hit = DivePoint.UnderNose(ship, slanted, 20f);
        Assert.True(hit.X > 0f && hit.Z < 0f);
        Near(Vector3.Zero, Vector3.Cross((hit * 20f) - ship, slanted) / 100f); // on the line

        var past = DivePoint.UnderNose(ship, Vector3.Normalize(new Vector3(1f, 0f, 1f)), 20f);
        Near(Vector3.Normalize(new Vector3(1f, 0f, -1f)), past); // misses: the nearest point of the line

        Near(new Vector3(0f, 0f, -1f), DivePoint.UnderNose(ship, -Vector3.UnitZ, 20f)); // the globe lies behind
        Near(new Vector3(0f, 0f, -1f), DivePoint.UnderNose(ship, Vector3.Zero, 20f));
        Assert.Equal(1f, DivePoint.UnderNose(Vector3.Zero, Vector3.UnitZ, 20f).Length(), 4);
        Assert.Equal(1f, DivePoint.UnderNose(new Vector3(0f, 0f, -5f), Vector3.UnitX, 20f).Length(), 4); // inside
    }

    [Fact]
    public void TheNoseAngle_IsMeasuredFromTheMiddle()
    {
        var ship = new Vector3(0f, 0f, -30f);
        Assert.Equal(0f, DivePoint.NoseAngle(ship, Vector3.UnitZ * 3f), 2);
        Assert.Equal(90f, DivePoint.NoseAngle(ship, Vector3.UnitX), 2);
        Assert.Equal(180f, DivePoint.NoseAngle(ship, -Vector3.UnitZ), 2);
        Assert.Equal(180f, DivePoint.NoseAngle(Vector3.Zero, Vector3.UnitX), 2);
    }

    /// <summary>A heading of the map is the way the map place moves: a small step along the look changes X and Z that way.</summary>
    [Theory]
    [InlineData(1.0)]
    [InlineData(-1.0)]
    public void TheHeading_IsTheWayTheMapPlaceMoves(double direction)
    {
        foreach (var (az, el) in new[] { (0.3, 0.0), (2.1, 0.7), (4.0, -0.9), (5.9, 0.4) })
        {
            double x = Math.Cos(el) * Math.Cos(az), y = Math.Sin(el), z = Math.Cos(el) * Math.Sin(az);
            foreach (var look in new[] { new Vector3(0.2f, 1f, 0.1f), new Vector3(-0.7f, 0.1f, 0.5f), new Vector3(0.1f, -0.6f, -0.9f) })
            {
                Assert.True(PlanetSpin.TryMapHeading(x, y, z, look.X, look.Y, look.Z, direction, out double heading));
                const double step = 1e-5;
                PlanetSpin.MapPointOf(x, y, z, 11, direction, out double u0, out double v0);
                PlanetSpin.MapPointOf(x + (look.X * step), y + (look.Y * step), z + (look.Z * step), 11, direction, out double u1, out double v1);
                double east = (u1 - u0) * 2.0 * Math.Cos(el), north = v1 - v0; // a degree of longitude is shorter off the equator
                double moved = Math.Atan2(east, north) * 180.0 / Math.PI;
                Assert.True(Around((moved - heading) / 360.0) * 360.0 < 0.1, $"{heading} but moves {moved}");
            }
        }

        Assert.True(PlanetSpin.TryMapHeading(1, 0, 0, 0, 1, 0, direction, out double toNorth));
        Assert.Equal(0.0, toNorth, 6);
        Assert.False(PlanetSpin.TryMapHeading(1, 0, 0, -1, 0, 0, direction, out _)); // straight down
        Assert.False(PlanetSpin.TryMapHeading(0, 1, 0, 1, 0, 0, direction, out _)); // over a pole
    }

    private static double Around(double turns) => Math.Abs(turns - Math.Round(turns));

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True((expected - actual).Length() < 1e-3f, $"{expected} != {actual}");
}
