// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client.Feel;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4804: the shaking reaches the camera, the hull, the gamepad and the ears, and never the ship itself. The Unity scripts
/// are read as text.</summary>
public sealed class AirRumbleWiringTests
{
    private static readonly string Rumble = ClientTestPaths.ScriptPartsText("AirRumble");

    /// <summary>A little trauma every frame fades faster than it is added and shows nothing: what lasts is held.</summary>
    [Theory]
    [InlineData("SpaceView.Descent.cs")]
    [InlineData("TransitionDirector.Liftoff.cs")]
    public void AShakeThatLasts_IsHeld_NotAddedByFrameTime(string file)
    {
        string code = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
        Assert.DoesNotMatch(new Regex(@"AddTrauma\([^;\n]*(deltaTime|\bdt\b)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2)), code);
    }

    [Fact]
    public void TheLandingFilm_AndTheLiftOff_HoldTheirShake()
    {
        string space = ClientTestPaths.ScriptPartsText("SpaceView");
        Assert.Contains("Game.Views.AirRumble?.Film(_descentAir.Shake(t), !_descentAirless);", space);
        Assert.Contains("private float DescentSeconds => _descentAir.Seconds;", space);
        Assert.Contains("FxCamera.Hold(EngineTremble.Level(power, height, 60f));", ClientTestPaths.ScriptPartsText("TransitionDirector"));
    }

    /// <summary>A camera that turns on from where the shake left it adds every frame's shake to the next one's.</summary>
    [Fact]
    public void TheFilmsCamera_TurnsOnFromItsStillPose()
    {
        string space = ClientTestPaths.ScriptPartsText("SpaceView");
        Assert.Contains("_descentCam.rotation = Quaternion.Slerp(_descentCam.rotation, aim,", space);
        Assert.DoesNotContain("Quaternion.Slerp(Camera.transform.localRotation", space);
    }

    [Fact]
    public void ThePause_SilencesEverything_AndTheClockIsTheWorlds()
    {
        Assert.Contains("_shake.Step(Game.WorldDeltaTime,", Rumble);
        Assert.Contains("Game.WorldPaused ? 0f : 1f", Rumble);
        Assert.Contains("Mathf.Max(_shake.Dive, film) * _open", Rumble);
        Assert.Contains("_shake.Weather * _open", Rumble);
        Assert.Contains("_sound?.Stop();", Rumble); // the world is torn down
    }

    /// <summary>The camera's comfort switch and the shake slider hold for the hull as they do for the picture.</summary>
    [Fact]
    public void TheHull_ObeysTheComfortSettings()
        => Assert.Contains("FxKit.CameraMotion ? _shake.Strength * Mathf.Clamp01(FxKit.ScreenShake) : 0f", Rumble);

    [Fact]
    public void TheShaking_NeverMovesTheShip()
    {
        Assert.DoesNotContain("ShipTransform.", Rumble);
        Assert.DoesNotContain(".position =", Rumble);
        Assert.DoesNotContain("SendIntent", Rumble);
    }

    [Theory]
    [InlineData("entry_rumble_loop")]
    [InlineData("hull_rattle_loop")]
    [InlineData("air_bump")]
    [InlineData("air_bump_2")]
    public void TheSounds_AreThere_AndSmall(string clip)
    {
        string path = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio", clip + ".mp3");
        Assert.InRange(new FileInfo(path).Length, 5_000, 110_000);
        Assert.True(File.Exists(path + ".meta"), clip);
        Assert.Contains("\"" + clip.Replace("_2", string.Empty, StringComparison.Ordinal) + "\"", Rumble + ClientTestPaths.ScriptPartsText("AirRumbleSound"));
    }

    [Fact]
    public void AHeldLevel_LastsOneFrameLonger_AndTheStrongestWins()
    {
        var held = new HeldLevel();
        Assert.Equal(0f, held.At(0));
        held.Hold(0.3f, 10);
        held.Hold(0.5f, 10);
        held.Hold(0.2f, 10);
        held.Hold(float.NaN, 10);
        Assert.Equal(0.5f, held.At(10));
        Assert.Equal(0.5f, held.At(11)); // read before the holder speaks
        held.Hold(0.2f, 11);
        Assert.Equal(0.2f, held.At(12));
        Assert.Equal(0f, held.At(13));

        held.Hold(4f, 20);
        Assert.Equal(1f, held.At(20));
        Assert.Equal(0f, held.At(22)); // a frame nobody read lies between
        held.Hold(1f, 30);
        held.Clear();
        Assert.Equal(0f, held.At(30));
    }

    [Fact]
    public void TheEnginesTremble_IsLight_Soft_AndGoneWithTheGround()
    {
        Assert.Equal(EngineTremble.Most, EngineTremble.Level(1f, 0f, 60f), 4);
        Assert.Equal(0f, EngineTremble.Level(0f, 0f, 60f));  // engines off
        Assert.Equal(0f, EngineTremble.Level(1f, 60f, 60f));
        Assert.Equal(0f, EngineTremble.Level(1f, 500f, 60f));
        Assert.Equal(0f, EngineTremble.Level(float.NaN, 0f, 60f));
        float last = EngineTremble.Level(1f, 0f, 60f);
        for (int h = 1; h <= 60; h++)
        {
            float level = EngineTremble.Level(1f, h, 60f);
            Assert.True(level <= last && last - level < 0.02f, $"{h}");
            last = level;
        }

        // Clearly weaker than the weakest dive in air: the shake is the square of the level.
        float dive = Client.AirFlight.AirFeel.CameraLevel(Client.AirFlight.AirFeel.DiveStrength(0.2f, 0f), 0.3f);
        Assert.True(EngineTremble.Most * EngineTremble.Most < 0.6f * dive * dive);
    }
}
