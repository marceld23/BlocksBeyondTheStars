// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client.Film;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The start screens' light (#4768) and the first-start film (#4769) in the Unity scripts, which no test here can run: that the menu
/// and the film ask the same light, that it puts everything back, and that the film's order, music and measurement hang together.
/// </summary>
public sealed class IntroFilmWiringTests
{
    private static string Read(string script) => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", script));

    [Fact]
    public void ShellLight_PutsBackEveryGlobalItSets()
    {
        string sky = Read("Sky.cs") + Read("Sky.Look.cs") + Read("Sky.Space.cs") + Read("Sky.GlowHaze.cs");
        string light = Read("ShellLight.cs");
        var names = Regex.Matches(sky + light, "int (?<id>\\w+) = Shader.PropertyToID\\(\"(?<name>_Sc_\\w+)\"\\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2))
            .GroupBy(m => m.Groups["id"].Value).ToDictionary(g => g.Key, g => g.First().Groups["name"].Value);
        var set = new HashSet<string>();
        foreach (string body in new[] { Body(sky, "Color PublishSpaceLight("), Body(sky, "void PublishLookLight("), Body(light, "void OnBegin("), Lines(sky, "void PublishLookSun(", 2) })
        {
            foreach (Match m in Regex.Matches(body, "SetGlobal(?:Vector|Color|Float)\\((?<id>\\w+Id),", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2)))
            {
                set.Add(m.Groups["id"].Value == "IndoorId" ? "_Sc_Indoor" : names[m.Groups["id"].Value]);
            }
        }

        string kept = light.Substring(light.IndexOf("NothingIds = Ids(", StringComparison.Ordinal));
        kept = kept.Substring(0, kept.IndexOf("private static readonly int IndoorId", StringComparison.Ordinal));
        Assert.True(set.Count > 15, "the search found too little: " + string.Join(", ", set));
        Assert.All(set, name => Assert.Contains("\"" + name + "\"", kept));
        Assert.Contains("RenderPipelineManager.endCameraRendering += OnEnd;", light);
        Assert.Contains("SpaceLook.Leave();", light);
        Assert.Contains("StarLight.CalmHulls(false);", light);
        Assert.Contains("on &= HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", light); // the hull's shadows
    }

    [Fact]
    public void AWorld_LeavesNoneOfItsLight()
    {
        string reset = Body(Read("Sky.Look.cs"), "static void ResetLook()");
        Assert.Contains("SetGlobalFloat(LookModelId, 0f);", reset);
        Assert.Contains("SetGlobalVector(LookId, Vector4.zero);", reset);
    }

    [Fact]
    public void Menu_AndFilm_HaveTheSameLight_AndShipsOfOneUnitPerBlock()
    {
        Assert.Contains("ShellLight.On(_cam, transform, SunDir, StarColor);", Read("MenuBackground.cs"));
        Assert.Contains("ShellLight.On(camera, root, ToStar, StarColor);", Read("IntroFilmSet.cs"));
        string build = Body(Read("ShowcaseScene.cs"), "public Transform BuildShip(");
        Assert.DoesNotContain("localScale", build);
        Assert.Contains("LightEngines();", build);
        Assert.Contains("FxLights.Attach(Ship,", Lines(Read("ShowcaseScene.cs"), "private void LightEngines()", 2));
        Assert.Contains("FxLights.Remove(_engineLight);", Read("ShowcaseScene.cs"));
    }

    [Fact]
    public void Film_ShowsTheRealStar_AndFreesIt()
    {
        string set = Read("IntroFilmSet.cs"), film = Read("IntroCinematic.cs");
        Assert.Contains("new StarBall(", set);
        Assert.Contains("_star.Dispose();", set);
        Assert.Contains("set?.Dispose()", film);
        Assert.DoesNotContain("SunCorona", film + set);
        Assert.Contains("still: !FxKit.CameraMotion", film);
        Assert.DoesNotContain("SetFlash(", film + set);
        Assert.Contains("_shell.L(key)", film);
    }

    [Fact]
    public void Film_AsksItsStageOnce_AtTheFork()
    {
        string fork = Body(Read("IntroCinematic.cs"), "private void Fork()");
        Assert.Contains("_stage != null && _stage.Ready", fork);
        Assert.Contains("_film = IntroFilm.Whole;", fork);
        Assert.Contains("_stage?.Leave();", fork);
        Assert.Contains("_elapsed < IntroFilm.Decision", fork); // before the cloud shows: the short film has none
        Assert.Contains("IntroFilm.HasSurface", Read("FilmStages.cs"));
        Assert.Contains("StartOrder.WantsSurface(", Read("FilmStages.cs"));
    }

    [Fact]
    public void TheGround_IsMadeInPieces_AndGoesWhole_WheneverTheFilmIsSkipped()
    {
        string film = Read("IntroCinematic.cs"), stage = Read("FilmGroundStage.cs");
        Assert.Contains("stage?.Leave()", Body(film, "private void DestroyRig()"));
        Assert.Contains("IntroFilm.Cloud(_elapsed)", film);

        // One piece per frame, the land first; ready only with everything in memory.
        string prepare = Body(stage, "public void Prepare(float seconds)");
        Assert.True(prepare.IndexOf("_landscape.Step(seconds);", StringComparison.Ordinal) < prepare.IndexOf("switch (_made++)", StringComparison.Ordinal));
        Assert.Contains("Ready || Failed", prepare);
        Assert.Contains("public bool Failed => _landscape.Failed;", stage);
        Assert.Contains("_animal != null && _set.Ship != null && !NextClip() && _clips.TrueForAll(c => c.isDone)", prepare);
        Assert.DoesNotContain("Resources.Load<", stage);

        // Every part may still be missing when a skip comes.
        string leave = Body(stage, "public void Leave()");
        foreach (string part in new[] { "_animal?.Leave();", "_trail?.Leave();", "_touchdown?.Leave();", "_landscape.Leave();", "Object.Destroy(_ownEffects);" })
        {
            Assert.Contains(part, leave);
        }

        Assert.Contains("FxLights.Remove(_light);", Read("FilmTouchdown.cs"));

        // The film's effects host takes all effect lights with it; the menu's ship gets its own back.
        Assert.Contains("!FxLights.Has(_engineLight)", Body(Read("ShowcaseScene.cs"), "public void Tick("));
    }

    [Fact]
    public void AnError_EndsTheFilm_AndTheWayOutComesFirst()
    {
        string film = Read("IntroCinematic.cs"), update = Body(film, "public void Update()");
        int skip = update.IndexOf("SkipAsked()", StringComparison.Ordinal), play = update.IndexOf("Play();", StringComparison.Ordinal);
        Assert.True(skip > 0 && play > skip, "a skip is asked for before anything that can fail");
        Assert.Contains("catch (System.Exception", update[play..]);
        Assert.Contains("Finish();", update[play..]);
        Assert.Contains("_frame?.SetFade(1f);", Body(film, "private void Finish()"));
        Assert.Contains("_stage.Failed", Body(film, "private void Play()"));
        Assert.Contains("StartOrder.FilmSkipped(", film);
        Assert.Contains("new SafeFilmStage(", Read("FilmStages.cs"));

        // The fields are empty before the first part goes: what fails there does not come again every frame.
        string down = Body(film, "private void DestroyRig()");
        Assert.True(down.IndexOf("(_root, _cam, _frame", StringComparison.Ordinal) < down.IndexOf("Leave()", StringComparison.Ordinal));
        Assert.Contains("SweepAfterFilm();", down);
        Assert.Contains("UnloadDestroyedWorldAssets()", Body(Read("AppShell.cs"), "internal void SweepAfterFilm()"));
    }

    [Fact]
    public void TheEffectLightsOfTheFlightView_ComeBackAfterTheFilm()
    {
        Assert.Contains("!FxLights.Has(id)", Body(Read("SpaceLook.cs"), "private static void Hang("));
        Assert.DoesNotContain("Exists", Body(Read("FxLights.cs"), "public static bool Has(int id)"));
        string stage = Read("FilmGroundStage.cs");
        Assert.Contains("FxLights.Remove(_lamp);", Body(stage, "public void Leave()"));
        Assert.Contains("_set.CastShadow(shot.Id == GroundShots.LandingShot);", stage);
    }

    [Fact]
    public void Order_Music_And_Measurement()
    {
        string shell = Read("AppShell.cs");
        Assert.Contains("FilmComes => StartOrder.FilmAfterStudio(InBrowser, FilmSeen, CaptureRun, ContentReady);", shell);
        Assert.Contains("=> GoTo(FilmComes ? ShellPhase.Intro : ShellPhase.Splash);", shell);
        Assert.Contains("StartOrder.FilmAfterTitle(InBrowser, FilmSeen, CaptureRun)", shell);
        Assert.Contains("StartOrder.TitleAfterFilm(InBrowser)", shell);
        Assert.Contains("_shell.OnStudioSplashDone();", Read("StudioSplash.cs"));

        // No silence between the film, the title and the menu.
        Assert.Contains("ShellPhase.Splash or ShellPhase.Studio => Shell.TitleEndsFilm ? MusicLibrary.Film : Silent", Read("ClientMusic.cs"));
        Assert.Contains("Shell.Phase == ShellPhase.Intro || _context == MusicLibrary.Film ? MusicLibrary.Film : MusicLibrary.Menu", Read("ClientMusic.cs"));

        string auto = Read("AutoQualityCalibrator.cs");
        Assert.Contains("film: Shell.Phase == ShellPhase.Intro", auto);
        Assert.Contains("if (!_clock.Full || !(Shell.Phase is ShellPhase.MainMenu or ShellPhase.SaveSelect or ShellPhase.Multiplayer))", auto);
        Assert.Contains("case ShellPhase.SaveSelect:", auto);

        // An unattended run never waits for the film, however its flag is written.
        Assert.Contains("{ \"-captureShots\", \"-captureClip\", \"-capturePoster\", \"-captureMenus\", \"-perfProbe\" }", shell);
        Assert.Contains("StringComparison.OrdinalIgnoreCase", Lines(shell, "static readonly bool CaptureRun", 2));
    }

    [Fact]
    public void Bars_AreAsHighAsTheFramingTakesThem()
    {
        float bar = float.Parse(Regex.Match(Read("CinematicFrame.cs"), @"const float BarH = (?<h>\d+)f;", RegexOptions.ExplicitCapture, System.TimeSpan.FromSeconds(2)).Groups["h"].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(FilmLens.Bars, bar / 1080f, 4);
    }

    private static string Body(string text, string head)
    {
        int at = text.IndexOf(head, StringComparison.Ordinal);
        Assert.True(at >= 0, head);
        int end = text.IndexOf("\n        }\n", at, StringComparison.Ordinal);
        return text.Substring(at, end - at);
    }

    private static string Lines(string text, string head, int count)
        => string.Join("\n", text.Substring(text.IndexOf(head, StringComparison.Ordinal)).Split('\n').Take(count));
}
