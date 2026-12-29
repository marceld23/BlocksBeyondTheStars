// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4777: who wears the sewn clothes, and who looks as before.</summary>
public sealed class FigureClothesTests
{
    [Theory]
    // painted, uniform, machine, visitor -> sewn, dark tones, elbows
    [InlineData(false, false, false, false, true, false, ElbowLook.Band)]    // a villager, a player without a painting, a Tumbli
    [InlineData(true, false, false, false, false, true, ElbowLook.Sleeve)]   // any painting on the body
    [InlineData(false, true, false, false, false, true, ElbowLook.Sleeve)]   // a DISTRU worker
    [InlineData(false, false, true, false, false, false, ElbowLook.Servo)]   // an android, a guard, the police
    [InlineData(true, false, true, false, false, true, ElbowLook.Servo)]
    [InlineData(false, false, false, true, false, false, ElbowLook.Sleeve)]  // a visitor from another world
    [InlineData(true, false, false, true, false, true, ElbowLook.Sleeve)]
    public void OnlyAFigureWithoutAPainting_WearsTheSewnClothes(bool painted, bool uniform, bool machine, bool visitor, bool sewn, bool dark, ElbowLook elbow)
    {
        var clothes = new FigureClothes(painted, uniform, machine, visitor);
        Assert.Equal((sewn, dark, elbow, machine), (clothes.Sewn, clothes.Dark, clothes.Elbow, clothes.KneeBlocks));
    }

    [Fact]
    public void EveryTemplateWithAPainting_KeepsItsLook_AndAFaceAloneIsNone()
    {
        int painted = 0;
        foreach (var skin in TestContent.Shared.Skins)
        {
            bool body = AvatarPaintMap.IsPainted(skin.Paint[BodyPaint.Torso], skin.Paint[BodyPaint.Arms], skin.Paint[BodyPaint.Legs], skin.Paint[BodyPaint.Helmet]);
            Assert.Equal(!body, default(FigureClothes).With(body).Sewn);
            painted += body ? 1 : 0;
            Assert.True(skin.Key != "blue_spacesuit" || body, "the blue spacesuit counts as painted");
        }

        Assert.True(painted >= 3);
        Assert.True(default(FigureClothes).Sewn); // a figure nobody painted, with whatever face
    }

    [Fact]
    public void APaintingPutOnOrTakenOff_ChangesTheClothes_AndNothingElse()
    {
        var machine = default(FigureClothes).AsMachine(true);
        Assert.True(machine.With(true).Machine && machine.With(true).With(false).Machine);
        Assert.True(default(FigureClothes).AsVisitor().With(true).With(false).Visitor);
        Assert.True(default(FigureClothes).With(true).With(false).Sewn);
        Assert.False(default(FigureClothes).AsUniform().With(false).Sewn);
    }

    [Theory]
    [InlineData("avatar_cloth_body")]
    [InlineData("avatar_cloth_arm")]
    public void TheClothTile_IsCalm_AndTheSameFromEverySide(string key)
    {
        byte[] raw = File.ReadAllBytes(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", key + ".bytes"));
        Assert.Equal(64 * 64 * 4, raw.Length);
        int At(int x, int y) => raw[((y * 64) + x) * 4];
        double mean = 0;
        int across = 0;
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                mean += At(x, y) / 4096.0;
                Assert.Equal(255, raw[(((y * 64) + x) * 4) + 3]);
                Assert.InRange(At(x, y), 150, 235); // the outfit's own colour, no black joints
                Assert.InRange(Math.Abs(At(x, y) - At(63 - x, y)), 0, 3); // the sides of a box show it mirrored and turned
                Assert.InRange(Math.Abs(At(x, y) - At(x, 63 - y)), 0, 3);
            }

            across += y is > 2 and < 61 && Math.Abs(At(5, y) - At(5, y - 1)) > 6 ? 1 : 0;
        }

        Assert.InRange(mean, 200.0, 220.0); // under 200 the loader brightens the whole tile (PlayerAvatar.LoadTex)
        Assert.Equal(0, across); // seams run up and down: rows of joints across read as bricks
    }

    /// <summary>The seams go on body, arms, legs and boots, and nowhere else.</summary>
    [Fact]
    public void TheFigure_SewsOnlyItsClothes()
    {
        string dir = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string clothes = File.ReadAllText(Path.Combine(dir, "PlayerAvatar.Clothes.cs")), figure = File.ReadAllText(Path.Combine(dir, "PlayerAvatar.cs"));
        Assert.Contains("GameTextures.LayerOf(\"avatar_suit\") == TextureLayer.Official", clothes); // a pack's own weave is left alone
        Assert.Equal(5, clothes.Split("_colours.Sew(").Length - 1);
        Assert.DoesNotContain("_colours.Sew(_shell", clothes);
        foreach (string part in new[] { "SuitHelmetTop", "SuitHelmetBack", "SuitHelmetL", "SuitHelmetR", "SuitHelmetChin", "SuitCollar" })
        {
            int at = figure.IndexOf($"AddCube(\"{part}\"", StringComparison.Ordinal);
            Assert.Contains("_shell)", figure.Substring(at, figure.IndexOf(';', at) - at));
        }

        Assert.Contains("_colours.Wear(_colours.Clothes.AsVisitor());", File.ReadAllText(Path.Combine(dir, "PlayerAvatar.AlienVisitor.cs")));
        Assert.Contains("_colours.Wear(_colours.Clothes.AsMachine(machine));", File.ReadAllText(Path.Combine(dir, "PlayerAvatar.Gait.cs")));
    }
}
