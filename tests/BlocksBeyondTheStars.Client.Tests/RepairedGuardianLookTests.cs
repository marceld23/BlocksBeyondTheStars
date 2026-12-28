// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The repaired Guardian of a police station on the client (#4741): the look id the server sends, a body that is told from
/// every enemy by light, dark and shape, boxes that neither hide nor flicker nor cover the face, and the Unity wiring as
/// source text. Also the wiring of the sentence an empty suit reads with a hand gadget.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RepairedGuardianLookTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static double Luma(int rgb) => ((0.299 * ((rgb >> 16) & 0xFF)) + (0.587 * ((rgb >> 8) & 0xFF)) + (0.114 * (rgb & 0xFF))) / 255.0;

    [Fact]
    public void TheLook_IsTheServers_AndNoEnemys()
    {
        Assert.Equal(RepairedGuardian.Look, RepairedGuardianLook.Key);
        Assert.True(RepairedGuardianLook.Is(RepairedGuardian.Look));
        foreach (string? other in new[] { "guardian", "escort_guard", "waiter", string.Empty, null })
        {
            Assert.False(RepairedGuardianLook.Is(other));
        }
    }

    /// <summary>In greys, as somebody sees it who cannot tell the colours: a light body over dark legs, squares that stand out
    /// from their band, and a light bar above the head.</summary>
    [Fact]
    public void WithoutColours_ItIsStillTheMachineOfThePolice()
    {
        Assert.True(Luma((int)RepairedGuardian.Chassis) > 0.85);
        Assert.True(Luma((int)RepairedGuardian.Legs) < 0.3);
        Assert.True(Luma(RepairedGuardianLook.BandLight) - Luma(RepairedGuardianLook.BandDark) > 0.6);
        var parts = RepairedGuardianLook.Parts;
        Assert.Equal(12, parts.Count(p => p.Name.StartsWith("Square", StringComparison.Ordinal)));
        Assert.Equal(2, parts.Count(RepairedGuardianLook.Glows));
        Assert.All(parts.Where(RepairedGuardianLook.Glows), p => Assert.True(p.Anchor == TownLifeAnchor.Head && p.Box.Bottom > 0.5f));
        Assert.True((RepairedGuardianLook.Light & 0xFF) > ((RepairedGuardianLook.Light >> 16) & 0xFF) + 100); // blue
    }

    [Fact]
    public void EveryPart_StandsProudOfTheBody_NoneFlickers_AndTheFaceStaysFree()
    {
        var parts = RepairedGuardianLook.Parts;
        Assert.Equal(parts.Count, parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            var under = p.Anchor == TownLifeAnchor.Head
                ? new[] { new AvatarBox(0f, 0f, 0f, 1f, 1f, 1f) }
                : new[] { AvatarArmourFit.Chest, AvatarArmourFit.Abdomen, AvatarArmourFit.Pelvis };
            foreach (var body in under)
            {
                Assert.False(AvatarArmourFit.ShareAFace(p.Box, body), $"{p.Name} lies in a plane of the body");
                Assert.True(p.Box.Left < body.Left || p.Box.Right > body.Right || p.Box.Front > body.Front || p.Box.Back < body.Back || p.Box.Top > body.Top
                            || p.Box.Bottom < body.Bottom, $"{p.Name} is hidden in the body");
            }

            foreach (var q in parts.Skip(i + 1).Where(q => q.Anchor == p.Anchor && q.Rgb != p.Rgb))
            {
                Assert.False(AvatarArmourFit.ShareAFace(p.Box, q.Box), $"{p.Name} and {q.Name} would flicker");
            }

            Assert.False(p.Anchor == TownLifeAnchor.Head && p.Box.Front > 0.5f, $"{p.Name} is in front of the face");
        }
    }

    [Fact]
    public void TheNpcView_DressesIt_WithoutATextureAndWithoutWorkPerFrame()
    {
        string view = Script("NpcView.cs");
        int at = view.IndexOf("RepairedGuardianLook.Is(nd.Look)", StringComparison.Ordinal);
        Assert.True(at > 0 && view.IndexOf("avatar.SetRepairedGuardianLook();", at, StringComparison.Ordinal) - at < 120);

        string avatar = Script("PlayerAvatar.RepairedGuardian.cs");
        foreach (string never in new[] { "Texture", "Update(", "AddComponent<Light>" })
        {
            Assert.DoesNotContain(never, avatar, StringComparison.Ordinal);
        }
    }

    /// <summary>The wire token stays what every older client knows; the client picks the sentence by the refused action.</summary>
    [Fact]
    public void AnEmptySuitWithAHandGadget_ReadsTheGadgetsSentence()
    {
        Assert.Contains("GadgetRules.NoEnergyKey(action)", Script("GameBootstrap.Messages.cs"), StringComparison.Ordinal);
        string server = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.GameServer", "GameServerGadgets.cs"));
        Assert.Contains("\"@no_energy\"", server, StringComparison.Ordinal);
        Assert.Contains("\"" + GadgetRules.Action + "\"", server, StringComparison.Ordinal);
    }
}
