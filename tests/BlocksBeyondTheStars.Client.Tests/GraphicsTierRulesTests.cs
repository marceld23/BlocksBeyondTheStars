// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4885: the one table of what a graphics preset spends. Medium's column may move with a measurement; the others are what players
/// of Potato, Low and High see today, and they stay. The source guards below keep the numbers from growing a second home.
/// </summary>
public sealed class GraphicsTierRulesTests
{
    private const int Potato = QualityCalibration.Potato, Low = QualityCalibration.Low, Medium = QualityCalibration.Medium, High = QualityCalibration.High;

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    [Theory]
    [InlineData(Potato, true, 1)]
    [InlineData(Potato, false, 1)]
    [InlineData(Low, true, 1)]
    [InlineData(Low, false, 1)]
    [InlineData(Medium, true, 1)]
    [InlineData(Medium, false, 2)] // without the pass after it the edges would have no smoothing at all
    [InlineData(High, true, 4)]
    [InlineData(High, false, 4)]
    public void EdgeSmoothing(int preset, bool smaa, int samples) => Assert.Equal(samples, GraphicsTierRules.MsaaSamples(preset, smaa));

    /// <summary>A camera without SMAA has nothing left on Medium. On High it has its four samples, and SMAA on top would change the
    /// picture; below Medium there was never any smoothing.</summary>
    [Theory]
    [InlineData(Potato, true, false)]
    [InlineData(Low, true, false)]
    [InlineData(Medium, true, true)]
    [InlineData(Medium, false, false)] // two samples then
    [InlineData(High, true, false)]
    [InlineData(High, false, false)]
    public void SmaaStandsInForTheSamples_OnMediumOnly(int preset, bool smaa, bool needed)
        => Assert.Equal(needed, GraphicsTierRules.SmaaReplacesSamples(preset, smaa));

    /// <summary>Every script that makes a camera. One that draws to the screen gets the preset's look or at least its smoothing; a new
    /// one fails here until somebody has decided which.</summary>
    [Fact]
    public void EveryCameraOnTheScreen_IsSmoothed()
    {
        string[] smoothed = { "CutsceneStage.cs", "EditorSceneKit.cs", "IntroCinematic.cs", "MenuBackground.cs", "WorldRig.cs" };
        string[] drawIntoATexture =
        {
            "AvatarPreviewRig.cs", "CameraTool.cs", "ClipFrameWriter.cs", "EditorPreviewCapture.cs", "EnemyPortraitRig.cs",
            "LayerCanvasEditor.cs", "ShipPreviewRig.cs", "TexturePreviewRig.cs", "VisorHud.cs", "WorldPreviewCapture.cs",
        };
        const string clearsOnly = "ShellClearCamera.cs";
        string folder = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        var makers = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f) is var text
                && (text.Contains("AddComponent<Camera>()", StringComparison.Ordinal) || text.Contains(", typeof(Camera))", StringComparison.Ordinal)))
            .Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal);
        Assert.Equal(smoothed.Concat(drawIntoATexture).Append(clearsOnly).Order(StringComparer.Ordinal), makers);
        Assert.All(smoothed, f => Assert.Matches("ApplyCameraLook\\(|SmoothEdges\\(", Script(f)));
        Assert.All(drawIntoATexture, f => Assert.Contains(".targetTexture = ", Script(f)));
    }

    [Fact]
    public void TheBuildEditors_TakeTheSmoothing_AndNothingElse()
    {
        Assert.Contains("settings?.SmoothEdges(cam);", Script("EditorSceneKit.cs"));
        Assert.DoesNotContain("ApplyCameraLook", Script("EditorSceneKit.cs")); // it changes the renderer as well
        Assert.Contains("CreateEditorCamera(transform, 800f, Shell != null ? Shell.Settings : null);", Script("ShipEditor.cs"));
        Assert.Contains("CreateEditorCamera(transform, 1600f, Shell != null ? Shell.Settings : null);", Script("StructureEditor.cs"));
        string tier = Script("ClientSettings.HighDetails.cs");
        int rule = tier.IndexOf("!GraphicsTierRules.SmaaReplacesSamples((int)Preset, SmaaOn)", StringComparison.Ordinal);
        Assert.InRange(rule, 0, tier.IndexOf("cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;", StringComparison.Ordinal));
    }

    /// <summary>In the main menu there is no world camera: the backdrop's takes the change, or it stands there with Medium's one sample and
    /// without SMAA.</summary>
    [Fact]
    public void AChangeInTheMainMenu_ReachesTheBackdrop()
    {
        Assert.Contains("public void ApplyCameraLook() => ApplyCameraLook(LiveCameraData);", Script("ClientSettings.cs"));
        string tier = Script("ClientSettings.HighDetails.cs");
        int world = tier.IndexOf("if (ActiveCameraData != null)", StringComparison.Ordinal);
        Assert.InRange(world, 0, tier.IndexOf("MenuBackground.Active != null ? MenuBackground.Active.Camera : null;", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Potato, 0f, 0f)]
    [InlineData(Low, 40f, 40f)]
    [InlineData(Medium, 50f, 50f)]
    [InlineData(High, 90f, 150f)]
    public void SunShadows(int preset, float lightDevice, float desktop)
    {
        Assert.Equal(lightDevice, GraphicsTierRules.ShadowReach(preset, desktop: false));
        Assert.Equal(desktop, GraphicsTierRules.ShadowReach(preset, desktop: true));
    }

    [Theory]
    [InlineData(Potato, false)]
    [InlineData(Low, false)]
    [InlineData(Medium, false)]
    [InlineData(High, true)]
    public void TheTwoBlurs_AreHighsAlone(int preset, bool on)
    {
        Assert.Equal(on, GraphicsTierRules.FocusBlur(preset));
        Assert.Equal(on, GraphicsTierRules.SoftDistanceBlur(preset));
    }

    [Theory]
    [InlineData(Potato, 0f, 0f, 0f, 0f, 0f)]
    [InlineData(Low, 0f, 0f, 0f, 0f, 0f)]
    [InlineData(Medium, 18f, 12f, 40f, 5000f, 2.5f)]
    [InlineData(High, 48f, 28f, 0f, 0f, 8f)]
    public void CrownsAndGlows(int preset, float crowns, float crownShadow, float tuftReach, float tuftBudget, float haloScreens)
    {
        Assert.Equal(crowns, GraphicsTierRules.CrownRange(preset));
        Assert.Equal(crownShadow, GraphicsTierRules.CrownShadowReach(preset));
        Assert.Equal(tuftReach, GraphicsTierRules.TuftReach(preset));
        Assert.Equal(tuftBudget, GraphicsTierRules.TuftBudget(preset));
        Assert.Equal(haloScreens, GraphicsTierRules.HaloScreens(preset));
    }

    /// <summary>A crown on Medium goes from clusters to tufts to its closed picture. The clusters cast no shadow where they already fade,
    /// and there are tufts behind them.</summary>
    [Fact]
    public void MediumsCrownRows_FitTogether()
    {
        const float fade = 3f;
        Assert.Contains("CrownFade = 3f;", Script("GameLook.cs"));
        Assert.True(GraphicsTierRules.CrownShadowReach(Medium) <= GraphicsTierRules.CrownRange(Medium) - (0.5f * fade));
        Assert.True(GraphicsTierRules.TuftReach(Medium) > GraphicsTierRules.CrownRange(Medium));
        Assert.Contains("near = CrownRangeByPreset * _crownAdapt;", Script("GameLook.CrownMid.cs")); // the tufts start from the clusters' own end
    }

    /// <summary>A preset from a settings file edited by hand must not end the game.</summary>
    [Fact]
    public void APresetOutsideTheLadder_TakesTheNearestOne()
    {
        Assert.Equal(1, GraphicsTierRules.MsaaSamples(-1, true));
        Assert.Equal(4, GraphicsTierRules.MsaaSamples(9, true));
    }

    /// <summary>The settings row for SMAA calls <c>ApplyCameraLook</c> and nothing else, in the main menu without a camera. So the
    /// samples have to follow from there too, before the way out for a missing camera.</summary>
    [Fact]
    public void TheSamplesAndTheReach_FollowTheSmaaSwitch()
    {
        string settings = Script("ClientSettings.cs");
        int look = settings.IndexOf("public void ApplyCameraLook(UniversalAdditionalCameraData cd)", StringComparison.Ordinal);
        int leave = settings.IndexOf("if (cd == null)", look, StringComparison.Ordinal);
        Assert.InRange(settings.IndexOf("ApplyTierNumbers();", look, StringComparison.Ordinal), look, leave);
        Assert.InRange(settings.IndexOf("ApplyTierNumbers();", StringComparison.Ordinal), settings.IndexOf("ApplyShadowTier(urp);", StringComparison.Ordinal), look); // and in Apply()

        string tier = Script("ClientSettings.HighDetails.cs");
        Assert.Contains("urp.msaaSampleCount = GraphicsTierRules.MsaaSamples((int)Preset, SmaaOn);", tier);
        Assert.Contains("urp.shadowDistance = GraphicsTierRules.ShadowReach((int)Preset, HighDetails.DesktopClass);", tier);
        Assert.Contains("private bool SmaaOn => Smaa && Preset >= QualityPreset.Medium;", tier);
        Assert.Contains("cd.antialiasing = SmaaOn ?", settings);
        Assert.DoesNotContain("msaaSampleCount", settings);
    }

    [Theory]
    [InlineData("GameLook.cs", "FocusBlur => Dof > 0.01f && HighDetails.DesktopClass && GraphicsTierRules.FocusBlur((int)FxKit.Preset);")]
    [InlineData("GameLook.cs", "CrownRangeByPreset => HighDetails.DesktopClass ? GraphicsTierRules.CrownRange((int)FxKit.Preset) : 0f;")]
    [InlineData("GameLook.cs", "Mathf.Min(GraphicsTierRules.CrownShadowReach((int)FxKit.Preset), CrownRangeNow - (0.5f * CrownFade));")]
    [InlineData("GameLook.CrownMid.cs", "!PlainBlocks ? GraphicsTierRules.TuftReach((int)FxKit.Preset) : 0f;")]
    [InlineData("GameLook.CrownMid.cs", "AdaptedRange(_crownMidAdapt, submitted, GraphicsTierRules.TuftBudget((int)FxKit.Preset));")]
    [InlineData("GlowHalos.cs", "float most = GraphicsTierRules.HaloScreens((int)FxKit.Preset);")]
    public void TheClient_ReadsTheTable(string script, string line) => Assert.Contains(line, Script(script));

    /// <summary>The menu's blur is the same component as the focus blur, and it does not ask the preset's table.</summary>
    [Fact]
    public void TheBlurBehindAMenu_IsNotTheFocusBlur()
    {
        string post = Script("UrpScenePost.cs");
        Assert.Contains("bool focus = !on && DriveFocusBlur();", post);
        Assert.Contains("bool on = _menuBlurLevel > 0.001f;", post);
        Assert.DoesNotContain("GraphicsTierRules", post);
    }

    /// <summary>The softer far textures belong to every preset; only the blur pass went from Medium.</summary>
    [Fact]
    public void TheSofterFarTextures_DoNotAskThePreset()
        => Assert.Contains("sky.TextureSoftEnabled = shell.Settings == null || shell.Settings.DistanceSoftness;", Script("WorldRig.cs"));
}
