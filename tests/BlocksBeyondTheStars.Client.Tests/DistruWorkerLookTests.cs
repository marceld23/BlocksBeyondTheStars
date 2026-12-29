// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4446 — the DISTRU crews' look on the client (<see cref="DistruWorkerLook"/>): the look id the plants' markers name, the
/// company's colours, the boxes that make the figure (hood, glass eye strip, mask with cheek tubes, hose, backpack, a boot
/// on each foot) — and the Unity wiring as source text (the Unity scripts cannot load headless).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class DistruWorkerLookTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void OnlyTheCrewsLook_IsADistruWorker()
    {
        Assert.True(DistruWorkerLook.Is("distru_worker"));
        Assert.False(DistruWorkerLook.Is("sps_guard"));
        Assert.False(DistruWorkerLook.Is(string.Empty));
        Assert.False(DistruWorkerLook.Is(null));
    }

    [Fact]
    public void TheColours_AreTheCompanys()
    {
        Assert.Equal(0xF2C81E, DistruWorkerLook.Suit);
        Assert.Equal(0xC79C12, DistruWorkerLook.Fold);
        Assert.Equal(0x1C1C1F, DistruWorkerLook.Black);
        Assert.Equal(0x3A3A40, DistruWorkerLook.Hose);
        Assert.Equal(0x9FE8FF, DistruWorkerLook.Glass);
    }

    [Fact]
    public void TheFigure_WearsHoodMaskGlassPackHoseAndBoots()
    {
        var parts = DistruWorkerLook.Parts;
        DistruWorkerPart Part(string name) => Assert.Single(parts, p => p.Name == name);

        Assert.Equal(DistruWorkerLook.Suit, Part("Hood").Rgb);
        Assert.Equal(DistruWorkerAnchor.Head, Part("Hood").Anchor);
        Assert.Equal(DistruWorkerLook.Glass, Part("EyeGlass").Rgb);
        Assert.Equal(DistruWorkerLook.Black, Part("Mask").Rgb);
        Assert.Equal(DistruWorkerLook.Black, Part("Pack").Rgb);
        Assert.Equal(DistruWorkerAnchor.Body, Part("Pack").Anchor);
        Assert.Equal(DistruWorkerLook.Hose, Part("CheekL").Rgb);
        Assert.Equal(DistruWorkerLook.Hose, Part("CheekR").Rgb);
        Assert.Equal(DistruWorkerLook.Hose, Part("HoseOver").Rgb);
        Assert.Equal(DistruWorkerAnchor.FootLeft, Part("BootL").Anchor);
        Assert.Equal(DistruWorkerAnchor.FootRight, Part("BootR").Anchor);
        Assert.All(new[] { "BootL", "BootR", "BootShaftL", "BootShaftR" }, n => Assert.Equal(DistruWorkerLook.Black, Part(n).Rgb));
        Assert.Equal(parts.Count, parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.All(parts, p => Assert.True(p.SizeX > 0f && p.SizeY > 0f && p.SizeZ > 0f, p.Name));
    }

    [Fact]
    public void TheFaceParts_StandProudOfTheHeadsFront()
    {
        // The head's front lies at head-local z = 0.5: the glass, the mask, the snout and the cheeks must reach past it,
        // or the hidden face's plain head would show through.
        foreach (var name in new[] { "EyeGlass", "Mask", "Snout", "CheekL", "CheekR" })
        {
            var p = Assert.Single(DistruWorkerLook.Parts, q => q.Name == name);
            Assert.True(p.Z + (p.SizeZ / 2f) > 0.5f, name);
        }
    }

    [Fact]
    public void TheNpcView_BuildsTheCrewInTheSuitAndPutsTheLookOn()
    {
        string view = Script("NpcView.cs");
        Assert.Contains("DistruWorkerLook.Is(nd.Look)", view, StringComparison.Ordinal);
        Assert.Contains("avatar.SetDistruWorkerLook();", view, StringComparison.Ordinal);

        string avatar = Script("PlayerAvatar.DistruWorker.cs");
        Assert.Contains("DistruWorkerLook.Parts", avatar, StringComparison.Ordinal);
        Assert.Contains("_face.CoverAll();", avatar, StringComparison.Ordinal); // the stock face hides under the mask
        Assert.Contains("part.Go.SetActive(false);", Script("AvatarFace.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("Light", avatar.Replace("OwnLit", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("RenderTexture", avatar, StringComparison.Ordinal);
    }
}
