// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4622, guarded as source text (scripts and shaders cannot load headless): a WebGL 2 tab translates every shader variant on
/// its first start, and that wait grew from 46 s to 141 s when a look package put more behind switches that are never on in
/// a browser. Those switches are constants there (<c>DesktopSwitch.hlsl</c>), and the warm-up holds only the variants the
/// browser's presets draw with.
/// </summary>
public sealed class WebGl2ShaderSizeTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The switches, each 0 on Potato, on Low and on every client that is not desktop class.</summary>
    private static readonly string[] Switches =
    {
        "_Sc_ScreenFx",        // Medium and up (ClientSettings.Apply)
        "_Sc_SoftParticles",   // Medium and up (ClientSettings.AtmosphereEffect)
        "_Sc_Caustics",        // Medium and up (ClientSettings.AtmosphereEffect)
        "_Sc_ModelGloss",      // desktop, Medium and up (ModelGloss.Publish)
        "_Sc_LookPlantFarInfo", // desktop, Low and up (GameLook.PlantFarPictures)
        "_Sc_Relief",          // desktop High (HighDetails.Configure)
        "_Sc_RoomProbe",       // desktop High (RoomReflections)
        "_Sc_LampVoxel",       // desktop High (LampVolume)
        "_Sc_IndirectLight",   // desktop High (IndirectLight)
        "_Sc_AirLook",         // the rest: desktop, Medium and up. GameLook.FineLight: the air, the night, the clouds (AirLook)
        "_Sc_NightLook",
        "_Sc_NightAir",
        "_Sc_ThinGlow",
        "_Sc_CloudLook",
        "_Sc_RangeStyle",
        "_Sc_LookEdge",        // ... the finer light (GameLook.PublishEdgeLight)
        "_Sc_LookCrownMid",    // ... the tufts of the crowns in the middle distance (GameLook.CrownMidNow)
        "_Sc_LookNear",        // ... the material up close (GameLook.PublishNearSurface)
        "_Sc_LookNearFine",
        "_Sc_LookGround",
        "_Sc_LookIce",         // ... the ice of lakes and the points of frost (WaterLook.Ice)
        "_Sc_SpaceEdges",      // SpaceLook.Fine: the flight view
        "_Sc_CabinLamps",      // the lamps of a parked ship's cabin (CabinLamps)
    };

    private static string Folder(string name)
        => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", name);

    private static string Script(string file) => File.ReadAllText(Path.Combine(Folder("Scripts"), file));

    private static IEnumerable<string> ShaderFiles()
        => Directory.EnumerateFiles(Folder("Shaders")).Where(f => f.EndsWith(".shader", StringComparison.Ordinal) || f.EndsWith(".hlsl", StringComparison.Ordinal));

    [Fact]
    public void ASwitchTheBrowserNeverTurnsOn_IsDeclaredThroughTheMacro()
    {
        var plain = new Regex(@"^\s*(uniform\s+)?(float|half)4?\s+(" + string.Join("|", Switches) + @")\s*;", RegexOptions.Multiline | RegexOptions.ExplicitCapture, RegexTimeout);
        var offenders = ShaderFiles().Where(f => plain.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToList();
        Assert.True(offenders.Count == 0, "Declare these through BBTS_DESKTOP_SWITCH, BBTS_FINE_SWITCH or BBTS_HIGH_SWITCH (DesktopSwitch.hlsl), or a WebGL 2 tab translates the part behind them: " + string.Join(", ", offenders));
    }

    /// <summary>A name in a macro is a constant 0 in a WebGL 2 tab: a global that can be on there would silently stay off.</summary>
    [Fact]
    public void TheMacro_HoldsOnlyTheListedSwitches()
    {
        var used = new Regex(@"^\s*BBTS_(DESKTOP|FINE|HIGH)_SWITCH\(\s*float4?\s*,\s*(?<v>\w+)\s*\)\s*;", RegexOptions.Multiline | RegexOptions.ExplicitCapture, RegexTimeout);
        var names = ShaderFiles().SelectMany(f => used.Matches(File.ReadAllText(f)).Select(m => m.Groups["v"].Value)).Distinct(StringComparer.Ordinal);
        Assert.Equal(Switches.Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheMacro_IsAConstantOnWebGl2_AndAPlainUniformEverywhereElse()
    {
        string text = File.ReadAllText(Path.Combine(Folder("Shaders"), "DesktopSwitch.hlsl"));
        Assert.Contains(
            "#if defined(SHADER_API_GLES3)\n#define BBTS_DESKTOP_SWITCH(type, name) static const type name = (type)0\n"
            + "#else\n#define BBTS_DESKTOP_SWITCH(type, name) type name\n#endif", text);
    }

    /// <summary>The gates that keep the switches off in a browser. A browser that offers Medium, or a part that moves down to Low,
    /// must leave the macro first.</summary>
    [Fact]
    public void TheSwitches_AreOffOnEveryPresetTheBrowserOffers()
    {
        Assert.True(PresetLimit.Highest(browser: true) < QualityCalibration.Medium);
        string settings = Script("ClientSettings.cs");
        Assert.Contains("bool wantsScreenSpace = Preset >= QualityPreset.Medium;", settings);
        Assert.Contains("SetGlobalFloat(\"_Sc_ScreenFx\", wantsScreenSpace ? 1f : 0f)", settings);
        Assert.Contains("SetGlobalFloat(\"_Sc_SoftParticles\", AtmosphereEffect(SoftParticles, cheap: false) ? 1f : 0f)", settings);
        Assert.Contains("SetGlobalFloat(\"_Sc_Caustics\", AtmosphereEffect(Underwater, cheap: false) ? 1f : 0f)", settings);
        Assert.Contains("SetGlobalFloat(TierId, HighDetails.DesktopClass && preset >= QualityPreset.Medium ? 1f : 0f)", Script("ModelGloss.cs"));
        Assert.Contains("PlantFarPictures => HighDetails.DesktopClass && ", Script("GameLook.Tiers.cs"));
        Assert.Contains("FineLight => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", Script("GameLook.Light.cs"));
        Assert.Contains("bool Fine => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", Script("SpaceLook.cs"));
        Assert.Contains("=> RangeLayersOff || !GameLook.FineLight ? Vector4.zero : ", Script("AirLook.cs"));
        Assert.Contains("internal static Vector4 Ice => GameLook.FineLight\n", Script("WaterLook.cs"));
        Assert.Contains("bool active = s != null && s.Preset == QualityPreset.High && DesktopClass;", Script("HighDetails.cs"));
    }

    /// <summary>The short version of Low and Potato is a keyword, and so is Medium's, so without this every shader that has them would double
    /// or treble its variants, and with them the first start of a tab. The browser has the zeros built in and never sets a keyword.</summary>
    [Fact]
    public void TheShortVersion_AddsNoVariantToABrowserBuild()
    {
        string stripper = File.ReadAllText(Path.Combine(Folder("Editor"), "PlainBlocksShaderStripper.cs"));
        Assert.Contains("bool browser = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL;", stripper);
        Assert.Contains("bool isPlain = keywords.IsEnabled(plain), isMiddle = middle.isValid && keywords.IsEnabled(middle);", stripper);
        Assert.Contains("(isPlain || isMiddle) && (browser || ", stripper);
        Assert.DoesNotContain("shader.name", stripper); // every shader with the keyword, not a list that can fall behind
        Assert.Contains("&& Application.platform != RuntimePlatform.WebGLPlayer;", Script("GameLook.Near.cs"));
    }

    /// <summary>The two shadow states a browser frame can have. "None" is not one of them: URP strips that variant from a player
    /// and sets the single-cascade keyword over an empty map. With another cascade count, or a sun without soft edges, the
    /// first shaded frame would translate its variants in the middle of the game.</summary>
    [Fact]
    public void TheWarmUp_HoldsWhatTheBrowserDrawsWith()
    {
        string prewarm = Script("ShaderPrewarm.cs");
        int at = prewarm.IndexOf("WebGl2ShadowKeywords =", StringComparison.Ordinal);
        string sets = prewarm.Substring(at, prewarm.IndexOf("};", at, StringComparison.Ordinal) - at);
        Assert.Equal(2, sets.Split("new[]").Length - 1);
        Assert.Contains("new[] { \"_MAIN_LIGHT_SHADOWS\" }", sets);
        Assert.Contains("new[] { \"_MAIN_LIGHT_SHADOWS_CASCADE\", \"_SHADOWS_SOFT\" }", sets);

        Assert.Contains("urp.shadowCascadeCount = desktopHigh ? 4 : 2;", Script("ClientSettings.HighDetails.cs"));
        Assert.Contains("_sun.shadows = urp ? LightShadows.Soft : LightShadows.None;", Script("Sky.cs"));
    }

    /// <summary>WebGL 2 builds an instanced variant once per array size (17 programs). The browser draws no ground detail: the
    /// tufts start at Medium. A tuft on Low there needs its shader back in the warm-up.</summary>
    [Fact]
    public void TheWarmUp_LeavesTheInstancedGroundDetailToTheDesktop()
    {
        string prewarm = Script("ShaderPrewarm.cs");
        int at = prewarm.IndexOf("InstancedShaders =", StringComparison.Ordinal);
        string list = prewarm.Substring(at, prewarm.IndexOf("};", at, StringComparison.Ordinal) - at);
        Assert.Contains("\", true)", list);
        Assert.DoesNotContain("\", false)", list);
        Assert.Contains("UrpScenePost.Instance.Preset >= QualityPreset.Medium", Script("GroundScatter.cs"));
    }
}
