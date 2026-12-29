// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client.Film;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The stage of the first-start film's landscape (#4770, <c>FilmLandscape</c>), read as text: it leaves the scene as it found it, uses
/// the world's own mesher and views, and its light is the hour the shots are planned for.
/// </summary>
public sealed class FilmLandscapeWiringTests
{
    /// <summary>What the keeper leaves alone: textures and what goes with them, arrays (their count is kept), what the settings own,
    /// and tools.</summary>
    private static readonly HashSet<string> NotKept = new(StringComparer.Ordinal)
    {
        "_Sc_CloudNoise", "_Sc_CloudShapes", "_Sc_FarMask", "_Sc_FigureAim", "_Sc_FigureLight", "_Sc_FxAtlas", "_Sc_IndirectTileGlow", "_Sc_IndirectTileTint",
        "_Sc_IndirectTileVersion", "_Sc_LampVolume", "_Sc_LookPlantFar", "_Sc_LookPlantFarInfo", "_Sc_LookTileMask", "_Sc_RoomCube", "_Sc_RoomCubeLast", "_Sc_SurfaceForms",
        "_Sc_AuroraAt", "_Sc_AuroraSide", "_Sc_AuroraUp", "_Sc_BodyScanOre", "_Sc_CabinLampCol", "_Sc_CabinLampPos", "_Sc_CloudCard", "_Sc_CloudCardSize",
        "_Sc_FxLightCol", "_Sc_FxLightPos", "_Sc_HullLight", "_Sc_Pushers", "_Sc_RLampDir", "_Sc_RLampPos", "_Sc_RangeEdge", "_Sc_RangeLand",
        "_Sc_StarArc", "_Sc_StarAxis", "_Sc_StarBurst", "_Sc_StarStorm", "_Sc_StarWind",
        "_Sc_ModelGloss", "_Sc_Relief", "_Sc_SoftParticles", "_Sc_ScreenFx", "_Sc_SpaceEdges", "_Sc_LookNearFine", "_Sc_AtmoDebug",
    };

    private static string Scripts => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(Scripts, name + ".cs"));

    /// <summary>The shader globals a script names.</summary>
    private static IEnumerable<string> Names(string source)
        => Regex.Matches(source, "\"(?<name>_Sc_\\w+)\"", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)).Select(m => m.Groups["name"].Value);

    [Fact]
    public void EveryShaderValueOfAWorld_IsPutBack()
    {
        var kept = Names(Script("ShaderGlobalsKeeper")).ToHashSet(StringComparer.Ordinal);
        var used = Directory.GetFiles(Scripts, "*.cs").SelectMany(f => Names(File.ReadAllText(f))).ToHashSet(StringComparer.Ordinal);
        var forgotten = used.Where(n => !kept.Contains(n) && !NotKept.Contains(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        Assert.True(forgotten.Count == 0, $"A script publishes {string.Join(", ", forgotten)}: add it to ShaderGlobalsKeeper (Vectors or Floats), "
            + "or here to NotKept when it is a texture, an array or a setting. Else the film leaves it behind in the first world.");
        Assert.Empty(kept.Intersect(NotKept));
        Assert.Empty(kept.Except(used));
    }

    [Fact]
    public void TheStandIn_NeverWakesUp()
    {
        string game = Script("GameBootstrap.FilmWorld");
        int off = game.IndexOf("body.SetActive(false);", StringComparison.Ordinal), on = game.IndexOf("AddComponent<GameBootstrap>()", StringComparison.Ordinal);
        Assert.True(off > 0 && on > off, "The object is switched off before the component comes on it: no Start, no Update, no server.");
        Assert.DoesNotContain("SetActive(true)", game, StringComparison.Ordinal);
        Assert.Contains("ChunkMesher.BuildGeometry(", game, StringComparison.Ordinal);
        Assert.Contains("buildCollider: false", game, StringComparison.Ordinal);
    }

    [Fact]
    public void Leaving_PutsTheSceneBack_AfterTheViewsAreGone()
    {
        string stage = Script("FilmLandscape");
        string leave = stage[stage.IndexOf("public void Leave()", StringComparison.Ordinal)..];
        leave = leave[..leave.IndexOf("\n        }", StringComparison.Ordinal)];
        int air = leave.IndexOf("Object.DestroyImmediate(_air)", StringComparison.Ordinal), last = leave.LastIndexOf("_keep.Restore();", StringComparison.Ordinal);
        Assert.True(air > 0 && last > air, "The views write neutral values on their way out: the kept ones come after them.");
        Assert.Contains("_game?.Leave();", leave, StringComparison.Ordinal);

        string game = Script("GameBootstrap.FilmWorld");
        foreach (string freed in new[] { "Game.ChunkMaterial)", "Game.ChunkMaterialTransparent)", "Game.ChunkMaterialPaint)", "Game.Atlas.Release()", "Game.PaintAtlas?.Destroy()", "Game.DestroyChunkView(view)" })
        {
            Assert.Contains(freed, game, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheViews_AreTheWorldsOwn()
    {
        string stage = Script("FilmLandscape"), rig = Script("WorldRig");
        foreach (string part in new[] { "AddProbeAndSky", "AddLightAndMist", "AddAirFx", "AddSkyBackdropsAndClouds", "AddFarTerrain" })
        {
            Assert.Contains($"WorldRig.{part}(_shell, ", stage, StringComparison.Ordinal);
            Assert.Matches($@"(?m)^            .*\b{part}\(shell, root, boot, cam", rig); // Build uses the same
        }
    }

    [Fact]
    public void TheWater_GetsItsCopyOfThePicture_AndTheClouds_ArePaintedAhead()
    {
        // Without the copy the water has no bed and mirrors black: no camera but the game's own gets one by itself.
        string stage = Script("FilmLandscape");
        Assert.Contains("data.requiresColorOption = on ? CameraOverrideOption.On : CameraOverrideOption.Off;", stage);
        Assert.Contains("CopyPicture(ClientSettings.ScreenSpaceFxAllowed);", stage[stage.IndexOf("private void Open()", StringComparison.Ordinal)..]);
        Assert.Contains("CopyPicture(false);", stage[stage.IndexOf("public void Hide()", StringComparison.Ordinal)..]);

        Assert.Contains("Clouds.PaintAhead();", Script("FilmSetReading"));
        Assert.Contains("!Clouds.PaintedAhead", stage);
    }

    [Fact]
    public void Light_IsLow_InTheMorning_AndBlueInTheEvening()
    {
        foreach (var morning in new[] { FilmDaylight.Descent, FilmDaylight.Sunrise, FilmDaylight.Landing })
        {
            Assert.InRange(FilmDaylight.SunHeight(morning.From), 0.08f, 0.3f);
            Assert.True(morning.To >= morning.From);
        }

        Assert.InRange(FilmDaylight.SunHeight(FilmDaylight.BlueHour.From), -0.25f, -0.19f); // long gone: the lamps are brighter than the sky
        Assert.InRange(FilmDaylight.SunHeight(FilmDaylight.BlueHour.To), -0.45f, -0.35f);   // the stars at full
    }

    [Theory]
    [InlineData(950f)]
    [InlineData(-3000f)]
    [InlineData(6000f)]
    public void TheHour_IsTheSame_WhereverTheCameraStands(float x)
    {
        var env = FilmDaylight.Sunrise.Environment(new FilmWorld { Circumference = 6080, PlanetType = "varied", MistAmount = 0.5f }, 0.5f, x);
        Assert.InRange(env.TimeOfDay, 0f, 1f);
        float local = env.TimeOfDay + (x / 6080f); // GameBootstrap.LocalTimeOfDay
        Assert.Equal(FilmDaylight.Sunrise.Hour(0.5f), local - MathF.Floor(local), 4);
        Assert.Equal(6080, env.Circumference);
        Assert.Equal("clear", env.Weather);
    }
}
