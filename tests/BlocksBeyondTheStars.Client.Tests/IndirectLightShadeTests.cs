// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The shade under the real-time indirect light (#4371): the traced light alone left a forest floor at about a quarter of
/// its former light, so the block shader's flat fills keep a share under it and the traced light gets only part of the
/// mesher's edge shade. The numbers, and the chain that carries them to the shader and to the eye adaptation.
/// </summary>
public sealed class IndirectLightShadeTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Fact]
    public void TheFillsKeepAShare_AndTheTracedLightStaysTheMainLight()
    {
        Assert.InRange(IndirectLightRules.ClassicFillShare, 0.15f, 0.5f);
        Assert.InRange(IndirectLightRules.OpenDayFillShare, IndirectLightRules.ClassicFillShare, 0.5f);
        Assert.InRange(IndirectLightRules.EdgeShadeSpare, 0.25f, 0.75f);
    }

    [Fact]
    public void TheShadeIsLighter_OnlyByDayUnderTheOpenSky()
    {
        Assert.Equal(IndirectLightRules.OpenDayFillShare, Share(sunHeight: 1f), 4);
        Assert.Equal(IndirectLightRules.OpenDayFillShare, Share(sunHeight: 0.6f), 4);

        // The night and the evening keep the deep shade.
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: -1f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 0f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 0.2f), 4);

        // So do rooms with a fill of their own and caves, at noon too.
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 1f, interiorFill: 1f), 4);
        Assert.Equal(IndirectLightRules.ClassicFillShare, Share(sunHeight: 1f, underground: 1f), 4);

        static float Share(float sunHeight, float interiorFill = 0f, float underground = 0f)
            => IndirectLightRules.FillShare(IndirectLightRules.OpenDay(sunHeight, interiorFill, underground));
    }

    [Fact]
    public void TheShadesDay_ReachesTheLight()
        => Assert.Contains("IndirectLight.SetOpenDay(spaceSky ? 0f : IndirectLightRules.OpenDay(", Read("Scripts", "Sky.cs"));

    [Fact]
    public void TheInteriorFill_CountsInFullWithoutTheTracedLight_AndByItsShareWithIt()
    {
        Assert.Equal(1f, IndirectLightRules.InteriorFillShare(tracedLight: false));
        Assert.Equal(IndirectLightRules.ClassicFillShare, IndirectLightRules.InteriorFillShare(tracedLight: true));
        Assert.Contains(
            "0.6f * IndirectLightRules.InteriorFillShare(IndirectLight.Active)", Read("Scripts", "AtmosphereProbe.cs"));
    }

    [Fact]
    public void TheShares_ReachTheBlockShader()
    {
        Assert.Contains(
            "new Vector4(1f, BakedBlockLightShare, IndirectLightRules.FillShare(_openDay), IndirectLightRules.EdgeShadeSpare)",
            Read("Scripts", "IndirectLight.cs"));

        string shader = Read("Shaders", "BlockAtlas.shader");
        Assert.Contains("giKeep = lerp(1.0, saturate(_Sc_IndirectLight.z), giShare);", shader);
        Assert.Contains("* (giShare * lerp(faceAo, 1.0, saturate(_Sc_IndirectLight.w)) / max(faceAo, 0.05));", shader);
        // Without the keyword (every other tier, every camera without the light) the fill stays whole: a product
        // with 1 is exact, the classic picture to the bit.
        Assert.Contains("float giKeep = 1.0;", shader);
    }
}
