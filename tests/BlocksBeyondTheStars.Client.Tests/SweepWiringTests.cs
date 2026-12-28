// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for PerfProbe's sweep: the probe needs Unity and a graphics card. A part that is missing in its list costs a
/// second measuring window, and a switch that does not reach its part compares two equal pictures.
/// </summary>
public sealed class SweepWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Parts of the pipeline, not of the look: <c>LookProbe</c> has no token for them.</summary>
    private static readonly string[] PipelineParts = { "msaa", "shadow50" };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>The method with this <paramref name="signature"/>, up to the brace that closes it at its own indent.</summary>
    private static string Method(string text, string signature)
    {
        int at = text.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(at >= 0, signature);
        int indent = text.Substring(text.LastIndexOf('\n', at) + 1).TakeWhile(c => c == ' ').Count();
        return text.Substring(at, text.IndexOf("\n" + new string(' ', indent) + "}\n", at, StringComparison.Ordinal) - at);
    }

    private static List<string> Yields(string text)
        => Regex.Matches(text, "yield return \\(\"(?<name>[a-z0-9]+)\", on =>", RegexOptions.ExplicitCapture, RegexTimeout).Select(m => m.Groups["name"].Value).ToList();

    [Fact]
    public void EveryRoundThreePart_IsInTheSweep_AndHasItsLookToken()
    {
        string sweep = Script("PerfProbe.Sweep.cs");
        Assert.Contains("parts.AddRange(RoundThreeParts(urp));", sweep);
        var round = Yields(Method(sweep, "RoundThreeParts(UniversalRenderPipelineAsset urp)"));
        Assert.Contains("surfaceforms", round);
        Assert.Contains("growthforms", round);
        Assert.Contains("shadow50", round);
        string probe = Script("LookProbe.cs");
        Assert.All(round.Except(PipelineParts), part => Assert.Contains($"case \"{part}\": ", probe));
    }

    /// <summary>#4729: the crowns' tufts are Medium's alone. On any other preset the part would compare two equal pictures.</summary>
    [Fact]
    public void TheTuftsOfTheCrowns_AreAPartOnMediumOnly()
    {
        string parts = Method(Script("PerfProbe.Sweep.cs"), "> SweepParts(\n            ClientSettings s, ");
        int medium = parts.IndexOf("if (FxKit.Preset == QualityPreset.Medium)", StringComparison.Ordinal);
        Assert.InRange(parts.IndexOf("yield return (\"crownmid\", on => LookProbe.CrownMidOff = !on);", StringComparison.Ordinal), medium, parts.IndexOf('}', medium));
        Assert.Contains("FxKit.Preset == QualityPreset.Medium && !LookProbe.CrownMidOff", Script("GameLook.CrownMid.cs"));
        Assert.Contains("RecordCrownTufts => RecordCrownCells && FxKit.Preset == QualityPreset.Medium;", Script("GameLook.Tiers.cs"));
        Assert.Contains("case \"giantboughs\": ", Script("LookProbe.cs")); // read when a chunk is meshed: two runs with -lookOff, no part of the sweep
    }

    /// <summary>A place given with <c>-perfAt</c> is the one the sweep stands at, and the view stays on it.</summary>
    [Fact]
    public void AChosenPlace_IsTheSweepsSpot()
    {
        string spot = Script("PerfProbe.Spot.cs");
        Assert.Contains("yield return StandAt(boot, spot);", Method(Script("PerfProbe.Outdoor.cs"), "StandOutdoors(GameBootstrap boot, Vector3 spawn)"));
        Assert.Contains("_outdoorSpot = boot.PlayerPosition;", Method(spot, "StandAt(GameBootstrap boot, "));
        Assert.Contains("player.SetLookAngles(yaw, -up);", Method(spot, "HoldView(float yaw, float up)"));
    }

    [Fact]
    public void EveryPartOfTheMediumList_IsInTheSweep()
    {
        var parts = Yields(Script("PerfProbe.Sweep.cs"));
        Assert.Equal(parts.Count, parts.Distinct(StringComparer.Ordinal).Count()); // the second of two equal names would be lost
        Assert.All(SweepPlan.MediumList.Split(',', '.'), part => Assert.Contains(part, parts));
    }

    /// <summary>Some parts are read when an animal, a mesh or the ship is built: switched off after the world has started, they stay.</summary>
    [Fact]
    public void LookOff_IsReadBeforeTheWorldStarts()
    {
        string probe = Script("PerfProbe.cs");
        int read = probe.IndexOf("LookProbe.SwitchOffFromCommandLine()", StringComparison.Ordinal);
        Assert.InRange(read, 0, probe.IndexOf("shell.StartSingleplayerWorld(", StringComparison.Ordinal));
        Assert.InRange(read, 0, probe.IndexOf("shell.StartBrowserSingleplayer(", StringComparison.Ordinal));
        Assert.Contains("_featureTag = WithLookOff(ApplyFeatureOverrides());", probe); // two runs of a pair never write the same file
        Assert.Contains("if (!_lookOff.Contains(name))", Script("PerfProbe.Sweep.cs")); // and the sweep does not bring the part back
    }

    /// <summary>Without near shadows the reach is 0, and the chunk around the camera must not be drawn into the shadow map only to be
    /// thrown away there: the switch would show too small a saving.</summary>
    [Theory]
    [InlineData("CrownClusters.cs")]
    [InlineData("PlantBodies.cs")]
    public void NoNearShadows_MeansNoCasterAtAll(string script)
        => Assert.Contains("bool castsNear = _shadowRange > 0f && distSq < (_shadowRange + 1f) * (_shadowRange + 1f);", Script(script));

    /// <summary>The plants taken away still count into the budget. Otherwise the range of all others grows while they are gone.</summary>
    [Fact]
    public void GrowthForms_AreSkippedInTheDraw_ButStillCounted()
    {
        string bodies = Script("PlantBodies.cs");
        Assert.Contains("slot.Growth = PlantForms.IsGrowth(kind.Family);", bodies);
        Assert.Contains(
            "if (!slot.Growth || !LookProbe.GrowthFormsOff)\n                    {\n                        slot.Batches[b].Draw(slot.Mesh, material, cast, layer);\n                    }\n\n                    _frameBodies += slot.Batches[b].Count;",
            bodies);
    }

    /// <summary>In play every switch is off: a field without a start value is false.</summary>
    [Fact]
    public void TheSwitches_StartOff()
    {
        Assert.Contains("public static bool GrowthFormsOff;", Script("LookProbe.cs"));
        Assert.Contains("public static bool Off;", Script("SurfaceForms.cs"));
        Assert.DoesNotMatch(new Regex(@"public static bool \w+ = true", RegexOptions.None, RegexTimeout), Script("LookProbe.cs"));
    }

    /// <summary>Rain, night and a creature that killed the player spoiled the second half of the long sweep of round two.</summary>
    [Fact]
    public void TheScene_IsHeld_AndTheSweepEndsWhenThePlayerIsGone()
    {
        string sweep = Script("PerfProbe.Sweep.cs");
        string scene = Script("PerfProbe.SweepScene.cs");
        foreach (string command in new[] { "\"set_weather\", stringArg: \"clear\"", "\"set_time\", stringArg: HourText", "\"godmode\"" })
        {
            Assert.Contains(command, Method(scene, "public IEnumerator Hold()"));
        }

        Assert.Contains("SetCaptureEnvironment(Hour, \"clear\")", scene);
        Assert.Contains("\"set_time\"", Method(scene, "public IEnumerator NextRound()")); // the server's night brings its creatures
        Assert.Contains("\"godmode\"", Method(scene, "public IEnumerator Release()")); // a toggle, and saved with the player
        Assert.Contains("yield return scene.Release();", sweep);
        Assert.Contains("[PerfProbe] sweep stopped: the player left the spot", sweep);
        Assert.Contains("_outdoorSpot = boot.PlayerPosition;", Script("PerfProbe.Outdoor.cs"));
        Assert.Contains("ReportSweep(result, txt);", Script("PerfProbe.cs"));
    }
}
