// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the depth of the flight view (LOOK.md §24): shaders and components that need Unity cannot load here. They
/// hold who pays for it, what must go with the flight, and that drawing a globe round moves nothing but its picture.
/// </summary>
public sealed class SpaceLookWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n");

    [Fact]
    public void OnlyTheDesktopFromMediumUp_PaysForIt()
    {
        string look = Read("Scripts", "SpaceLook.cs");
        Assert.Contains("public static bool Fine => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", look);
        foreach (string part in new[] { "float Octaves => !Fine ?", "float Ambient => Fine ?", "float Sun => Fine ?", "float Below => Fine ?", "float WindowGlow => Fine ?", "float Round(float radius) => Fine ?" })
        {
            Assert.Contains(part, look);
        }

        Assert.Contains("ring.SetFloat(SunlitId, SpaceLook.Fine ? 1f : 0f);", Read("Scripts", "PlanetRings.cs"));
        Assert.Contains("var wanted = SpaceLook.Fine ? DrawnClouds : PlainClouds;", Read("Scripts", "OrbitBodyBuilder.cs"));
    }

    /// <summary>The dark side is only right with both halves: the soft lights on top of the old even light would make a hull's shade
    /// brighter than it was. And <c>space=off</c> has to reach every part, or a before/after pair compares new with new.</summary>
    [Theory]
    [InlineData("Scripts", "Sky.Space.cs", "PublishLookLight(StarLight.Key, shade, 1f, SpaceLook.Ambient, SpaceLook.Sun);")]
    [InlineData("Scripts", "Sky.Space.cs", "new Vector4(shade.r * SpaceLook.Below, shade.g * SpaceLook.Below, shade.b * SpaceLook.Below, 1f)")]
    [InlineData("Scripts", "Sky.cs", "Shader.SetGlobalFloat(WindowGlowId, SpaceLook.WindowGlow);")]
    [InlineData("Scripts", "LookProbe.cs", "case \"space\": SpaceLook.Off = true; return true;")]
    [InlineData("Scripts", "PerfProbe.Sweep.cs", "yield return (\"space\", on => SpaceLook.Off = !on);")]
    [InlineData("Shaders", "BlockAtlas.shader", "if (_Sc_SpaceEdges > 0.0)")]
    [InlineData("Scripts", "SpaceView.HullLod.cs", "vs.LodMesh = SpaceLook.Fine\n                ? HullSkinLight.Build(vs.LodData,")]
    [InlineData("Scripts", "SpaceView.HullLod.cs", "if (!SpaceLook.Fine)\n            {\n                return; // SpaceLook.Leave has taken it back")]
    [InlineData("Shaders", "BlockAtlas.shader", "if (_Sc_HullLight[0].w > 0.0)")]
    [InlineData("Scripts", "EngineFlameCore.cs", "bool white = SpaceLook.Fine;")]
    [InlineData("Scripts", "ShipNavLights.cs", "SpaceLook.Fine ? GlowSize : PlainGlowSize;")]
    [InlineData("Scripts", "Starfield.cs", "FineStarSize(float cube, float big) => SpaceLook.Off")]
    [InlineData("Scripts", "NebulaField.cs", "_deepSpace && SpaceLook.Fine ? 1f : 0f")]
    public void EveryPart_AsksTheOneSwitch(string folder, string file, string line) => Assert.Contains(line, Read(folder, file));

    /// <summary>Each part of a shader is off until somebody sets it, because the sky over a planet and the cockpit's hologram use the
    /// same shaders. Only <c>_Round</c> and <c>_Depth</c> belong to the flight view; the rest follows the preset wherever an orbit
    /// body is built, so the planet of the menu, of the intro film and of the story's vista wears it too.</summary>
    [Theory]
    [InlineData("SkyBodyPhase.shader", "_Octaves (\"Sizes of noise in the coasts (0 = the coarse bend)\", Range(0, 4)) = 0")]
    [InlineData("SkyBodyPhase.shader", "_Round (\"Globe radius, drawn round at the picture's side (0 = off)\", Float) = 0")]
    [InlineData("PlanetRing.shader", "_Round (\"Globe radius, drawn round at the picture's side (0 = off)\", Float) = 0")]
    [InlineData("PlanetRing.shader", "_Sunlit (\"The light's course over the ring, its divisions and its grain\", Range(0, 1)) = 0")]
    [InlineData("PlanetLimb.shader", "_Round (\"Globe radius, drawn round at the picture's side (0 = off)\", Float) = 0")]
    [InlineData("PlanetLimb.shader", "_Sunlit (\"The light's course along the rim\", Range(0, 1)) = 0")]
    [InlineData("PlanetLimb.shader", "_Clouds (\"The shell is the world's clouds\", Range(0, 1)) = 0")]
    [InlineData("Nebula.shader", "_Depth (\"Thin gas sinks back, dense gas stands out (deep space only)\", Range(0, 1)) = 0")]
    public void TheParts_AreOffByDefault(string shader, string property) => Assert.Contains(property, Read("Shaders", shader));

    /// <summary>Globe, clouds, air and ring belong together: drawn round by different rules, a ring would cut into its globe.</summary>
    [Fact]
    public void EverythingThatHangsOnAGlobe_IsDrawnRoundWithIt()
    {
        string scene = Read("Scripts", "SpaceView.Scene.cs");
        Assert.Equal(4, scene.Split("SetFloat(RoundId, round);").Length - 1);
        foreach (string shader in new[] { "SkyBodyPhase.shader", "PlanetLimb.shader", "PlanetRing.shader" })
        {
            Assert.Contains("BbtsRoundBody(", Read("Shaders", shader));
        }
    }

    /// <summary>Only the place on the screen changes. The depth decides what covers what, and the world position lights the globe and
    /// carries the scanner's sweep.</summary>
    [Fact]
    public void DrawingAGlobeRound_LeavesItsDepthAlone()
    {
        string shared = Read("Shaders", "OrbitBody.hlsl");
        int at = shared.IndexOf("float4 BbtsRoundBody(", StringComparison.Ordinal);
        string body = shared.Substring(at, shared.IndexOf("\n}\n", at, StringComparison.Ordinal) - at);
        Assert.Contains("cs.xy = q * lens;", body);
        Assert.DoesNotContain("cs.z =", body);
        Assert.DoesNotContain("cs.w =", body);
        Assert.DoesNotContain("cs =", body);
    }

    /// <summary>A ring reaches more than twice as far as its globe and is still in the picture when the globe has left it: a correction
    /// that starts at one angle would throw a wide piece of ring out of the picture in a single frame. Lightning and meteors are drawn
    /// in the scene and not by a globe's shader, so they need the same move, by the same numbers.</summary>
    [Fact]
    public void DrawingAGlobeRound_FadesOutBeforeTheGlobeLeavesThePicture_AndTakesItsStormsAlong()
    {
        string shared = Read("Shaders", "OrbitBody.hlsl");
        Assert.Contains("float weight = (1.0 - smoothstep(0.12, 0.30, sinSize)) * smoothstep(0.40, 0.65, ahead);", shared);
        Assert.DoesNotContain("ahead < 0", shared);
        Assert.Contains("float weight = (1f - Smooth(0.12f, 0.30f, sinSize)) * Smooth(0.40f, 0.65f, ahead);", Read("Scripts", "SpaceLook.cs"));

        string scene = Read("Scripts", "SpaceView.Scene.cs");
        int storm = scene.IndexOf("private void StormFx(", StringComparison.Ordinal);
        Assert.Equal(3, scene.Substring(storm).Split("SpaceLook.OnRound(Camera, ").Length - 1); // the flash, a meteor's start and its end
    }

    /// <summary>One light for all worlds, from the sum of theirs: taken from the nearest world alone it would jump on the way from a
    /// planet to its moon.</summary>
    [Fact]
    public void TheWorldsLight_IsTheSumOfAllWorlds()
    {
        string look = Read("Scripts", "SpaceLook.cs");
        Assert.Contains("Way += way / far * strength;", look);
        string scene = Read("Scripts", "SpaceView.Scene.cs");
        int each = scene.IndexOf("SpaceLook.LightOf(ob.Sphere,", StringComparison.Ordinal);
        Assert.True(each >= 0 && scene.IndexOf("SpaceLook.ShineWorlds();", each, StringComparison.Ordinal) > each);
    }

    /// <summary>The two soft lights take two of the eight effect lights: left behind, they would light the next planet's ground.</summary>
    [Fact]
    public void TheSoftLights_GoWithTheFlight()
    {
        string view = Read("Scripts", "SpaceView.cs");
        int exit = view.IndexOf("private void Exit()", StringComparison.Ordinal);
        Assert.True(exit >= 0 && view.IndexOf("SpaceLook.Leave();", exit, StringComparison.Ordinal) > exit);
        string look = Read("Scripts", "SpaceLook.cs");
        Assert.Contains("if (!Fine || scene == null)\n            {\n                Leave();", look); // a lower preset in flight, too
        Assert.Contains("FxLights.Remove(id);", look);
        Assert.Contains("HullSkinLight.Leave();", look);
        Assert.Contains("Shader.SetGlobalFloat(EdgesId, 0f);", look);
    }

    /// <summary>A big hull's blocks get from the shader what its far skin has in its colours: one sum in two places, and a light that
    /// changes on the one has to reach the other.</summary>
    [Fact]
    public void ABigHullsLight_IsTheSameSum_OnItsSkinAndOnItsBlocks()
    {
        string shader = Read("Shaders", "FxCommon.hlsl");
        foreach (string part in new[] { "float gas = 0.5 + 0.5 * dot(way, _Sc_HullLight[3].xyz);", "* (gas * gas)", "* (world * world)", "saturate(0.5 + 0.9 * dot(off, _Sc_HullLight[2].xyz) * _Sc_HullLight[2].w)" })
        {
            Assert.Contains(part, shader);
        }

        Assert.Contains("float4 _Sc_HullLight[11];", shader);
        Assert.Contains("new Vector4[11]", Read("Scripts", "HullSkinLight.cs"));
        Assert.Contains("RetintHullSkins(ob, hue);", Read("Scripts", "SpaceView.Scene.cs")); // a world's colour comes with its map
        Assert.Contains("LightNearHull(viewer);", Read("Scripts", "SpaceView.Structures.cs"));
    }
}
