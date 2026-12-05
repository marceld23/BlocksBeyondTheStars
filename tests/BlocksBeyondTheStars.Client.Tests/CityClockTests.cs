// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4211 — the running clock of a city's clock tower (<see cref="CityClock"/>): the hands follow the planet's time of day on a
/// twelve-hour dial, clockwise on every face as seen from the street, and the ring round the face takes the season's colour.
/// The Unity view only draws; its wiring is guarded as source text.
/// </summary>
public sealed class CityClockTests
{
    private const float Eps = 1e-3f;

    /// <summary>The day fraction of <paramref name="hours"/> o'clock on a 24-hour planet day.</summary>
    private static float At(double hours) => (float)(hours / CityClock.HoursPerDay);

    private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Eps, expected + Eps);

    [Fact]
    public void MidnightAndNoon_PointBothHandsUp()
    {
        Near(0, CityClock.HourAngle(0f));
        Near(0, CityClock.MinuteAngle(0f));
        Near(0, CityClock.HourAngle(0.5f));
        Near(0, CityClock.MinuteAngle(0.5f));

        var (x, y) = CityClock.HandDirection(CityClock.HourAngle(0.5f));
        Near(0, x);
        Near(1, y);
    }

    [Theory]
    [InlineData(3.0, 90.0)]
    [InlineData(6.0, 180.0)]
    [InlineData(9.0, 270.0)]
    [InlineData(15.0, 90.0)]
    [InlineData(21.0, 270.0)]
    public void TheHourHand_TurnsTwicePerDay(double hours, double angle)
    {
        Near(angle, CityClock.HourAngle(At(hours)));
        Near(0, CityClock.MinuteAngle(At(hours))); // on the full hour the minute hand stands at twelve
    }

    [Fact]
    public void QuarterPastThree_AndQuarterToFour()
    {
        Near(97.5, CityClock.HourAngle(At(3.25)));
        Near(90, CityClock.MinuteAngle(At(3.25)));

        Near(112.5, CityClock.HourAngle(At(15.75)));
        Near(270, CityClock.MinuteAngle(At(15.75)));
    }

    [Fact]
    public void HandDirection_IsClockwiseFromTwelve()
    {
        var (x3, y3) = CityClock.HandDirection(90f);
        Near(1, x3); // three o'clock: to the viewer's right
        Near(0, y3);
        var (x6, y6) = CityClock.HandDirection(180f);
        Near(0, x6);
        Near(-1, y6);
        var (x9, y9) = CityClock.HandDirection(270f);
        Near(-1, x9);
        Near(0, y9);
    }

    [Fact]
    public void LocalTime_ShiftsByLongitude_AndWraps()
    {
        Near(0.15, CityClock.LocalTimeOfDay(0.9f, 300, 1200));
        Near(0.85, CityClock.LocalTimeOfDay(0.1f, -300, 1200));
        Near(0.4, CityClock.LocalTimeOfDay(0.4f, 1200, 1200)); // one full lap is the same time
        Near(0.4, CityClock.LocalTimeOfDay(0.4f, 500, 0));     // no circumference: no shift
        float t = CityClock.LocalTimeOfDay(0.999999f, 0.000001, 1000);
        Assert.InRange(t, 0f, 1f);
        Assert.True(t < 1f);
    }

    /// <summary>On every face the viewer's right is Unity's right for somebody looking into the wall (up × forward with
    /// forward = −normal), perpendicular to the normal — so the hands turn clockwise as seen from outside, and opposite faces are
    /// mirrored.</summary>
    [Fact]
    public void EveryFace_TurnsClockwise_FromOutside()
    {
        Assert.Equal(4, CityClock.Faces.Length);
        foreach (var face in CityClock.Faces)
        {
            // forward f = −n; up × f = (f.z, 0, −f.x) in Unity's left-handed cross product.
            int fx = -face.NormalX, fz = -face.NormalZ;
            Assert.Equal(fz, face.RightX);
            Assert.Equal(-fx, face.RightZ);
            Assert.Equal(0, (face.RightX * face.NormalX) + (face.RightZ * face.NormalZ));

            var three = CityClock.HandWorldDirection(face, 90f);
            Near(face.RightX, three.X);
            Near(0, three.Y);
            Near(face.RightZ, three.Z);
            var twelve = CityClock.HandWorldDirection(face, 0f);
            Near(1, twelve.Y);
        }

        var east = CityClock.Faces[0];
        var west = CityClock.Faces[1];
        Assert.Equal(-east.RightZ, west.RightZ);
        var south = CityClock.Faces[2];
        var north = CityClock.Faces[3];
        Assert.Equal(-south.RightX, north.RightX);
    }

    [Fact]
    public void TheDials_HangOnTheHeadsFourWalls()
    {
        var east = CityClock.FaceCentre(10, 64, 20, new ClockFace(1, 0));
        Near(13.0, east.X);
        Near(64.5, east.Y);
        Near(20.5, east.Z);

        var north = CityClock.FaceCentre(10, 64, 20, new ClockFace(0, -1));
        Near(10.5, north.X);
        Near(18.0, north.Z);
        Assert.True(CityClock.DialDiameter <= 3f); // fits the 3×3 dial plate
    }

    [Fact]
    public void TheRing_TakesTheHudsSeasonColours()
    {
        Assert.Equal((0x9b / 255f, 0xe5 / 255f, 0x8a / 255f), CityClock.RingColour(PlanetSeasons.Spring));
        Assert.Equal((0xff / 255f, 0xd2 / 255f, 0x4a / 255f), CityClock.RingColour(PlanetSeasons.Summer));
        Assert.Equal((0xff / 255f, 0x9a / 255f, 0x3c / 255f), CityClock.RingColour(PlanetSeasons.Autumn));
        Assert.Equal((0xbf / 255f, 0xe6 / 255f, 0xff / 255f), CityClock.RingColour(PlanetSeasons.Winter));

        var none = CityClock.RingColour(string.Empty);
        Assert.Equal(none.R, none.G);
        Assert.Equal(none.G, none.B);
        Assert.Equal(none, CityClock.RingColour(null));

        var all = new[] { PlanetSeasons.Spring, PlanetSeasons.Summer, PlanetSeasons.Autumn, PlanetSeasons.Winter, PlanetSeasons.Wet, PlanetSeasons.Dry, string.Empty }
            .Select(s => CityClock.RingColour(s)).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void TheRingsSeason_IsTheHuds()
    {
        Assert.Equal(string.Empty, CityClock.RingSeason(null));
        Assert.Equal(string.Empty, CityClock.RingSeason(new WorldEnvironment()));
        Assert.Equal(PlanetSeasons.Autumn, CityClock.RingSeason(new WorldEnvironment { Season = PlanetSeasons.Autumn }));

        var tropics = new WorldEnvironment { Season = PlanetSeasons.Summer, SeasonHemisphere = "north", SeasonStrength = 0.2f, SeasonWetness = 0.8f };
        Assert.Equal(PlanetSeasons.Wet, CityClock.RingSeason(tropics));
    }

    [Fact]
    public void TheMarker_ShowsOnlyOnATurningYear()
    {
        Assert.False(CityClock.ShowsProgress(null));
        Assert.False(CityClock.ShowsProgress(new WorldEnvironment()));
        Assert.True(CityClock.ShowsProgress(new WorldEnvironment { Season = PlanetSeasons.Winter, SeasonProgress = 0.3f }));
        Assert.False(CityClock.ShowsProgress(new WorldEnvironment { Season = PlanetSeasons.Winter, SeasonCycle = SeasonProfiles.OneCycle }));
        Assert.False(CityClock.ShowsProgress(new WorldEnvironment
        {
            Season = PlanetSeasons.Summer,
            SeasonHemisphere = "north",
            SeasonStrength = 0.2f,
            SeasonWetness = 0.8f,
        }));

        Near(0, CityClock.ProgressAngle(-1f));
        Near(90, CityClock.ProgressAngle(0.25f));
        Near(360, CityClock.ProgressAngle(2f));
    }

    [Fact]
    public void NeighbouringClocks_HaveTheirOwnKeys()
    {
        var keys = new HashSet<long>
        {
            CityClock.KeyOf(0, 64, 0), CityClock.KeyOf(1, 64, 0), CityClock.KeyOf(0, 65, 0), CityClock.KeyOf(0, 64, 1),
            CityClock.KeyOf(-1, 64, 0), CityClock.KeyOf(0, 64, -1),
        };
        Assert.Equal(6, keys.Count);
    }

    [Fact]
    public void TheView_DrawsOnlyClockPoints_ByTheHudsClock()
    {
        string view = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "PlaceClockView.cs"));
        Assert.Contains("point.Kind == PlacePointKinds.Clock", view);
        Assert.Contains("float t = Game.LocalTimeOfDay;", view);
        Assert.Contains("CityClock.RingSeason(env)", view);
        Assert.Contains("Destroy(go.GetComponent<Collider>());", view);
        Assert.Contains("private void OnDisable()", view);
        Assert.DoesNotContain("Resources.Load", view);

        string rig = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "WorldRig.cs"));
        Assert.Contains("root.AddComponent<PlaceClockView>().Game = boot;", rig);
        Assert.Equal((byte)10, PlacePointKinds.Clock);
    }
}
