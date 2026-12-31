// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4887: source guards for the automatic 3D resolution of Medium. The rule itself is in <see cref="QualityCalibrationTests"/>; here is
/// what must hold around it: it is chosen at the start of a session and never while playing, and what a player set by hand is theirs.
/// </summary>
public sealed class AutoRenderScaleWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string Text(string language, string key)
    {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", language + ".json")));
        return table.RootElement.GetProperty(key).GetString()!;
    }

    [Fact]
    public void ItRuns_OnlyWhereTheCalibrationChoseEverythingElseToo()
    {
        string settings = Script("ClientSettings.AutoQuality.cs");
        Assert.Contains(
            "AutoScaleAllowed => PresetAuto && Preset == QualityPreset.Medium && !RenderScaleByHand && RenderScale > 0.999f\n"
            + "            && HighDetails.DesktopClass && AutoQualityCalibrator.Enabled;", settings);
        Assert.Contains("public float AutoRenderScale = 1f;", settings); // an older settings file starts with the whole picture
        Assert.Contains("public float AutoWorldScale;", settings); // and its old measurement says that it knows no scale
    }

    [Fact]
    public void ItIsChosen_AtTheStartOfASession_AndNowhereElse()
    {
        string calibrator = Script("AutoQualityCalibrator.cs");
        int start = calibrator.IndexOf("public static void SessionStart(", StringComparison.Ordinal);
        int play = calibrator.IndexOf("private void Update()", StringComparison.Ordinal);
        int choose = calibrator.IndexOf("ChooseScale(settings, gpu);", StringComparison.Ordinal);
        Assert.InRange(choose, start, play);
        Assert.Equal(choose, calibrator.LastIndexOf("ChooseScale(settings, gpu);", StringComparison.Ordinal));
        Assert.DoesNotContain("AutoRenderScale =", Script("WorldPerfWatch.cs"));
    }

    /// <summary>The scale belongs to the preset and the machine it was measured on. Every way off them brings the whole picture back.</summary>
    [Fact]
    public void EveryChoiceByHand_AndEveryOtherPreset_EndsIt()
    {
        Assert.Contains("S.PresetAuto = false;\n                S.AutoRenderScale = 1f;", Script("UiSettings.Graphics.cs"));
        Assert.Contains("S.RenderScaleByHand = true;\n            S.AutoRenderScale = 1f;", Script("UiSettings.Feel.cs"));
        Assert.Equal(2, Script("AutoQualityCalibrator.cs").Split("settings.AutoRenderScale = 1f;").Length - 1); // to High, and down in the menu
        string reset = Script("UiSettings.Reset.cs");
        Assert.Contains("S.AutoRenderScale = d.AutoRenderScale;", reset);
        Assert.Contains("S.RenderScaleByHand = d.RenderScaleByHand;", reset);
    }

    [Fact]
    public void ThePipeline_DrawsBothScales_AndSharpensThem()
    {
        string feel = Script("ClientSettings.Feel.cs");
        Assert.Contains("float own = browser ? 1f : DrawnScale;", feel);
        Assert.Contains("urp.upscalingFilter = own < 0.999f", feel);
        Assert.Contains("DrawnScale => UnityEngine.Mathf.Clamp(RenderScale, RenderScaleMin, 1f) * AutoScaleNow;", Script("ClientSettings.AutoQuality.cs"));
    }

    /// <summary>A laptop on battery is slower than the same laptop on its desk.</summary>
    [Fact]
    public void ASlowSampleOnBattery_IsNotKept()
    {
        string watch = Script("WorldPerfWatch.cs");
        int battery = watch.IndexOf("if (AutoQualityCalibrator.OnBattery && QualityCalibration.ScaleTooDear(stats))", StringComparison.Ordinal);
        Assert.InRange(battery, 0, watch.IndexOf("settings.RecordWorldSample(", StringComparison.Ordinal));
        Assert.Contains("AutoQualityCalibrator.DeviceKey, _sampledScale);", watch);
    }

    [Fact]
    public void TheRow_SaysBothValues_AndThePlayersStepStartsFromWhatIsDrawn()
    {
        string row = Script("UiSettings.Feel.cs");
        Assert.Contains("float drawn = S.DrawnScale;", row);
        Assert.Contains("() => StepRenderScale(drawn, -1), () => StepRenderScale(drawn, 1), RenderScaleLabel()", row);
        foreach (string language in new[] { "en", "de" })
        {
            string label = Text(language, "ui.settings.render_scale_auto");
            Assert.Contains("{own} %", label);
            Assert.Contains("{auto} %", label);
        }
    }

    /// <summary>The hint names the row by the name it has in the settings.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void TheSlowHint_NamesTheRow(string language)
        => Assert.Contains(Text(language, "ui.settings.render_scale"), Text(language, "ui.perf.slow_hint"));
}
