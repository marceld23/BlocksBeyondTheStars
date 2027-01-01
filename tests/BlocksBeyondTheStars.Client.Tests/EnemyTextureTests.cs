// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Textures;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4902: the Guardian's machines on the ground have texture keys of their own — every one of them, each surface once —
/// with a name in the editor, and the tile the editor starts from is the surface as the renderer shows it.</summary>
public sealed class EnemyTextureTests
{
    private static string Scripts(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void EveryKey_IsValid_ReadsBack_AndNoneTwice()
    {
        var keys = EnemyTextureKeys.All.ToList();
        Assert.Equal(EnemyTextureKeys.AllPlating, keys[0]);
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
        foreach (string key in keys)
        {
            Assert.True(TextureTiles.IsValidKey(key), key);
            Assert.True(EnemyTextureKeys.IsKey(key), key);
            Assert.Equal(TextureAlphaMode.Opaque, TextureTiles.AlphaModeOf(key));
        }

        Assert.All(keys.Skip(1), key =>
        {
            Assert.True(EnemyTextureKeys.TryParse(key, out string look, out string surface), key);
            Assert.Equal(key, EnemyTextureKeys.KeyOf(look, surface));
        });
        Assert.False(EnemyTextureKeys.TryParse(EnemyTextureKeys.AllPlating, out _, out _));
        Assert.False(EnemyTextureKeys.IsKey("enemy_guardian_robot_tank")); // only the spider has one
        Assert.False(EnemyTextureKeys.IsKey(null));
    }

    [Fact]
    public void EveryMachineOfThePlanets_HasALook()
    {
        // The giant is built of blocks (their textures are the blocks'), the robbers are people.
        var ownWay = new[] { "guardian_giant", EnemyCatalog.Bandit, EnemyCatalog.BanditGunner };
        var machines = TestContent.Shared.Enemies.Where(e => e.Where != "space" && !ownWay.Contains(e.Key)).ToList();
        Assert.True(machines.Count >= 11, $"only {machines.Count} machines — did data/enemies.json change?");
        foreach (var enemy in machines)
        {
            Assert.Contains(EnemyTextureKeys.LookOf(enemy.Key), EnemyTextureKeys.Looks);
        }

        Assert.All(EnemyTextureKeys.Looks, look => Assert.Contains(machines, e => e.Key == look));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryEntry_HasAName(string language)
    {
        var table = VegaLineBudgetTests.Core(language);
        Assert.True(table.ContainsKey("ui.cat.tex_enemies"));
        Assert.True(table.ContainsKey("ui.tex.enemy.all"));
        foreach (string look in EnemyTextureKeys.Looks)
        {
            Assert.True(table.ContainsKey("enemy." + look + ".name"), look);
            Assert.All(EnemyTextureKeys.SurfacesOf(look), s => Assert.True(table.ContainsKey("ui.tex.enemy." + s), s));
        }
    }

    [Fact]
    public void ATintedTile_IsMultipliedAsLight()
    {
        var tile = new byte[TextureTiles.BytesPerFrame];
        Array.Fill(tile, (byte)188); // about half the light
        byte[] same = TileTint.Multiply(tile, 1f, 1f, 1f);
        Assert.Equal(188, same[0]);
        Assert.Equal(255, same[3]);

        byte[] half = TileTint.Multiply(tile, 0.5f, 1f, 0f);
        Assert.InRange(half[0], 136, 139); // a quarter of the light, not half of the byte (94)
        Assert.Equal(188, half[1]);
        Assert.Equal(0, half[2]);

        byte[] flat = TileTint.Multiply(null, TileTint.ToLinear(0.5f), 0f, 1f);
        Assert.InRange(flat[0], 127, 128);
        Assert.Equal(255, flat[2]);
    }

    [Fact]
    public void TheWorldAndTheEditor_UseTheSameMaterials()
    {
        foreach (string file in new[] { "WorldEntities.cs", "WorldEntities.Guardians.cs", "WorldEntities.Commanders.cs", "WorldEntities.TankSpider.cs" })
        {
            string text = Scripts(file);
            Assert.DoesNotContain("_hideMat", text, StringComparison.Ordinal);
            Assert.DoesNotContain("_clawMat", text, StringComparison.Ordinal);
        }

        Assert.Contains("EnemyTextures.MaterialFor(", Scripts("WorldEntities.Guardians.cs"), StringComparison.Ordinal);
        Assert.Contains("WorldEntities.BuildPortraitModel(", Scripts("TexturePreviewRig.Enemy.cs"), StringComparison.Ordinal);
        Assert.Contains("EnemyTextures.StartTile(", Scripts("TextureEditor.cs"), StringComparison.Ordinal);
    }
}
