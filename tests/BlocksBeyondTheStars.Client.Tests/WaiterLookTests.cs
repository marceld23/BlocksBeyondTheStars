// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4593 — a restaurant's waiter on the client (<see cref="WaiterLook"/>): the look id the server sends, the smart clothes
/// (white shirt, dark waistcoat, bow tie) as plain boxes on the chest that neither hide nor flicker — and the Unity wiring as
/// source text (the Unity scripts cannot load headless).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class WaiterLookTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void OnlyTheWaitersLook_IsAWaiter()
    {
        Assert.Equal(CityPosts.WaiterLook, WaiterLook.LookKey); // the server's key and the client's are one
        Assert.True(WaiterLook.Is("waiter"));
        Assert.False(WaiterLook.Is("sps_police"));
        Assert.False(WaiterLook.Is(string.Empty));
        Assert.False(WaiterLook.Is(null));
    }

    [Fact]
    public void TheClothes_AreAWhiteShirt_ADarkWaistcoat_AndABowTie()
    {
        static int Brightness(int rgb) => ((rgb >> 16) & 0xFF) + ((rgb >> 8) & 0xFF) + (rgb & 0xFF);
        Assert.True(Brightness(WaiterLook.Shirt) > 700);
        Assert.True(Brightness(WaiterLook.Waistcoat) < 220);
        Assert.True(Brightness(WaiterLook.Trousers) < Brightness(WaiterLook.Waistcoat));

        var parts = WaiterLook.Parts;
        WaiterPart Part(string name) => Assert.Single(parts, p => p.Name == name);
        Assert.Equal(WaiterLook.Shirt, Part("ShirtTop").Rgb);
        Assert.Equal(WaiterLook.Shirt, Part("ShirtFront").Rgb);
        Assert.All(new[] { "BowKnot", "BowLeft", "BowRight" }, n => Assert.Equal(WaiterLook.BowTie, Part(n).Rgb));
        Assert.Equal(-Part("BowLeft").Box.X, Part("BowRight").Box.X);
        Assert.Equal(3, parts.Count(p => p.Rgb == WaiterLook.Button));
        Assert.Equal(parts.Count, parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryBox_IsSeenOnTheChest_BelowTheHead_AndSharesNoFrontWithWhatItLiesOn()
    {
        float headBottom = 1.86f - 0.23f;
        foreach (var p in WaiterLook.Parts)
        {
            var body = p.Box.Y > AvatarArmourFit.Chest.Bottom ? AvatarArmourFit.Chest : AvatarArmourFit.Abdomen;
            Assert.True(p.Box.Front - body.Front > AvatarArmourFit.Clearance, $"{p.Name}: hidden in the body or in its plane");
            Assert.True(p.Box.Back < body.Front, $"{p.Name}: floats before the body");
            Assert.True(p.Box.Left >= body.Left && p.Box.Right <= body.Right, $"{p.Name}: reaches past the body");
            Assert.True(p.Box.Top <= AvatarArmourFit.Chest.Top + 0.001f, p.Name);
            foreach (var q in WaiterLook.Parts.Where(q => q.Rgb != p.Rgb))
            {
                bool overlap = p.Box.Left < q.Box.Right && q.Box.Left < p.Box.Right && p.Box.Bottom < q.Box.Top && q.Box.Bottom < p.Box.Top;
                Assert.True(!overlap || Math.Abs(p.Box.Front - q.Box.Front) > AvatarArmourFit.Clearance, $"{p.Name} and {q.Name} would flicker");
            }
        }

        // The bow tie is the frontmost piece, under the chin.
        var bow = WaiterLook.Parts.Where(p => p.Rgb == WaiterLook.BowTie).ToList();
        Assert.All(bow, b => Assert.True(b.Box.Top < headBottom, b.Name));
        Assert.True(bow.Min(b => b.Box.Front) > WaiterLook.Parts.Where(p => p.Rgb == WaiterLook.Shirt).Max(p => p.Box.Front));
    }

    [Fact]
    public void TheNpcView_BuildsThePersonInTheClothes_AndPutsTheBowTieOn()
    {
        string view = Script("NpcView.cs");
        int at = view.IndexOf("WaiterLook.Is(nd.Look)", StringComparison.Ordinal);
        Assert.True(at > 0);
        string branch = view.Substring(at, view.IndexOf("avatar.SetWaiterLook();", at, StringComparison.Ordinal) - at);
        Assert.Contains("avatar.Build(skin, PlayerAvatar.WaiterWaistcoatColour, PlayerAvatar.WaiterShirtColour, PlayerAvatar.WaiterTrousersColour", branch, StringComparison.Ordinal);
        Assert.Contains("hair: hair, lowerFace: lowerFace", branch, StringComparison.Ordinal); // the person's own face stays

        string avatar = Script("PlayerAvatar.Waiter.cs");
        Assert.Contains("WaiterLook.Parts", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("Texture", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("Update(", avatar, StringComparison.Ordinal);
    }
}
