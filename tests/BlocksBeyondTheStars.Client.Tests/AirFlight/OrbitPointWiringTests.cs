// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4798: a climb comes out over the land it left. The place is worked out before the scene of space exists, so it has to use
/// the very numbers that scene is built with; the Unity scripts are read as text. That a column goes to the globe and back is in
/// <see cref="DivePointTests"/>.</summary>
public sealed class OrbitPointWiringTests
{
    private static readonly string Point = ClientTestPaths.ScriptPartsText("OrbitPoint");

    private static readonly string Space = ClientTestPaths.ScriptPartsText("SpaceView");

    private static readonly string Globe = ClientTestPaths.ScriptPartsText("PlanetWeatherVisuals");

    [Fact]
    public void TheGlobe_IsTurnedAsTheSceneTurnsIt()
    {
        Assert.Contains("sphere.localRotation = Turn(timeOfDay, sunLocal);", LandingPadChooserWiringTests.Method(Globe, "public static void Spin("));
        Assert.Contains("PlanetWeatherVisuals.Turn(PlanetWeatherVisuals.TimeOfDay(game, weather, planet), SpaceView.HomeToStar(home)) * way", Point);
        Assert.Contains("PlanetWeatherVisuals.Spin(ob.Sphere, PlanetWeatherVisuals.TimeOfDay(Game, bw, ob.Planet), ob.SunLocal);", Space);
        Assert.Contains("DivePoint.ToGlobe(x, z, game.Circumference)", Point);
    }

    /// <summary>One place says where the star of the home body stands, for the scene and for the climb.</summary>
    [Fact]
    public void TheStar_StandsWhereTheScenePutsIt()
    {
        Assert.Contains("_starLocal = _hasStar ? StarOf(current) : Vector3.zero;", Space);
        Assert.Contains("=> StarOf(home) - new Vector3(SystemBodyLayout.HomeX, SystemBodyLayout.HomeY, SystemBodyLayout.HomeZ);", Space);
        Assert.Contains("Vector3 sunLocal = _hasStar ? _starLocal - pos : SpaceStar.SomeWay;", Space);
        Assert.Contains("SystemBodyLayout.HomeDiameter(BodySize.VisibleDiameterOf(home, around))", Point);
    }

    /// <summary>The server keeps only a heading, so the view tilts the nose by itself — after a climb, not at the helm.</summary>
    [Fact]
    public void TheNose_PointsAwayFromThePlanet()
    {
        Assert.Contains("_pitch = Game.SpaceFromAir ? OrbitPoint.PitchAway(Game.SpaceResumePos) : 0f;", Space);
        Assert.Contains("Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg", Point);
    }
}
