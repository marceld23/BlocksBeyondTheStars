// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4924: a white eye offers the Use key only to somebody who carries red fluid; every other usable block always.</summary>
public sealed class UseBlockOfferTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static NetItemStack[] Pack(string item, int count)
        => new[] { new NetItemStack { Item = "stone", Count = 4 }, new NetItemStack { Item = item, Count = count } };

    [Fact]
    public void TheWhiteEye_OffersUse_OnlyWithRedFluidInThePack()
    {
        var eye = Content.GetBlock(UseBlockOffer.Eye);
        Assert.NotNull(eye);
        Assert.True(eye!.Usable);

        Assert.False(UseBlockOffer.Offers(eye, null));
        Assert.False(UseBlockOffer.Offers(eye, System.Array.Empty<NetItemStack>()));
        Assert.False(UseBlockOffer.Offers(eye, Pack("water", 20)));
        Assert.False(UseBlockOffer.Offers(eye, Pack(UseBlockOffer.Fluid, 0)));

        // One is enough for the prompt: the server then says how many are still missing.
        Assert.True(UseBlockOffer.Offers(eye, Pack(UseBlockOffer.Fluid, 1)));
    }

    [Fact]
    public void EveryOtherUsableBlock_NeedsNothing_AndAPlainBlockNeverOffersUse()
    {
        Assert.NotNull(Content.GetItem(UseBlockOffer.Fluid));
        foreach (var block in Content.Blocks.Values)
        {
            if (block.Key != UseBlockOffer.Eye)
            {
                Assert.Equal(block.Usable, UseBlockOffer.Offers(block, null));
            }
        }

        Assert.False(UseBlockOffer.Offers(null, Pack(UseBlockOffer.Fluid, 6)));
    }

    [Fact]
    public void TheClient_AsksThisRule_AndNamesTheAirBesideTheWokenOne()
    {
        static string Script(string file) => System.IO.File.ReadAllText(System.IO.Path.Combine(
            ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

        Assert.Contains("UseBlockOffer.Offers(Game.Content?.GetBlock(key), Game.Personal)", Script("PlayerController.InteractTarget.cs"));
        string vitals = Script("HudUi.Vitals.cs");
        Assert.Contains("Game.LifeSupportSource == 7 ? \"  (\" + loc.Get(\"ui.hud.technician_air\")", vitals);
        Assert.Contains("Game.LifeSupportSource == 8 ? \"  (\" + loc.Get(\"ui.hud.aquaris_air\")", vitals);
    }
}
