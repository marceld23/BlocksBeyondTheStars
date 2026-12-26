// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for lamp light on walls, floors and awnings and for the window posts of a ship's cabin (docs/developer/LOOK.md
/// §15). The mesher's numbers are checked in the Unity suite (ChunkMesherCornerBlockLightEditModeTests).
/// </summary>
public sealed class RoomLookWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    /// <summary>The light of a window stood on the wall as squares while a face had one direction for all four corners. Medium and
    /// High on a desktop alone read the corners; the switch is read once per build, so a chunk never mixes two tiers.</summary>
    [Theory]
    [InlineData("GameLook.Rooms.cs", "public static bool SmoothLampLight => NearDrawersRun && !BrightGlowsOff;")]
    [InlineData("ChunkMesher.BuildContext.cs", "SmoothLamp = GameLook.SmoothLampLight;")]
    [InlineData("ChunkMesher.cs", "occlusion.AddFaceLightDir(data, build.SmoothLamp && !transparent, wx, wy, wz, f, faceBlDir);")]
    [InlineData("ChunkMesher.CellKinds.cs", "SmoothFormLight(data, ctx, in cell, firstVert, shBl, shBlDir);")]
    public void TheLampsDirection_IsReadPerCorner_OnMediumAndHigh(string file, string line)
        => Assert.Contains(line, Read("Scripts", file));

    /// <summary>Aboard a ship the lamps hang right over the head: their lens is smaller there, the light in the room is not.</summary>
    [Fact]
    public void ACabinsLamps_HaveASmallerLens()
        => Assert.Contains("float small = lerp(1.0, 1.5, aboard);", Read("Shaders", "BlockAtlas.shader"));

    /// <summary>A window post is steel first and a mirror second: with a third of the room's picture on nearly black steel it was a
    /// blur right beside the eye.</summary>
    [Fact]
    public void AWindowPost_IsSteelMoreThanMirror()
    {
        string shader = Read("Shaders", "BlockAtlasTransparent.shader");
        var m = Regex.Match(shader, @"float3 steel = float3\((?<steel>\d\.\d+), [\d., ]+\) \* lit \* \(bright \* grain\) \+ seen \* \((?<mirror>\d\.\d+) \+ (?<lip>\d\.\d+) \* lip\);",
            RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));
        Assert.True(m.Success, "the steel frame of BbtsCabinPane was not found");
        float Value(string group) => float.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);
        Assert.True(Value("mirror") + Value("lip") < Value("steel"), $"steel {Value("steel")}, mirror {Value("mirror")} and {Value("lip")} more on the lip");
    }
}
