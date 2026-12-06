// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4236–#4239: the Unity half of the credits displays, guarded as source text (the Unity scripts cannot load headless —
/// the <see cref="SeamWiringTests"/> pattern): the wallet event, the HUD tile counting into the vitals' bottom edge, the
/// feed rows, the opt-in setting with its reset, the Tab menu's title row and inventory overview, the trade window's
/// credits control, and the mission form's stake and reward block.
/// </summary>
public sealed class WalletUiWiringTests
{
    private static string Parts(string type) => ClientTestPaths.ScriptPartsText(type);

    [Fact]
    public void TheWallet_RaisesItsChangeEvent_AfterTheJoinBaseline()
    {
        string boot = Parts("GameBootstrap");
        Assert.Contains("public event System.Action<int, int> CreditsChanged;", boot);
        Assert.Contains("ObserveCredits(m.Credits);", boot);
        Assert.Contains("ResetWalletBaseline();", boot);
    }

    [Fact]
    public void TheHudTile_IsOptIn_AndCountsIntoTheVitalsBottomEdge()
    {
        string hud = Parts("HudUi");
        Assert.Contains("VitalsBottomY = RefreshCreditsTile(loc, VitalsPanelY + vitalsHeight);", hud);
        Assert.Contains("Settings.ShowCreditsTile", hud);
        Assert.Contains("Game.CreditsChanged += OnCreditsChanged;", hud);
        Assert.Contains("Game.CreditsChanged -= OnCreditsChanged;", hud);
        Assert.Contains("changed |= DrainCreditFeed();", hud);

        Assert.Contains("public bool ShowCreditsTile = false;", Parts("ClientSettings"));
        string screen = Parts("UiSettings");
        Assert.Contains("S.ShowCreditsTile = !S.ShowCreditsTile", screen);
        Assert.Contains("S.ShowCreditsTile = d.ShowCreditsTile;", screen);
    }

    [Fact]
    public void TheTabMenu_ShowsTheBalance_InTheTitleRow_AndTheInventoryOverview()
    {
        string menu = Parts("CraftingTechShipUI");
        Assert.Contains("AddCreditsBalance(p, closeX - 12f - pauseW);", menu);
        Assert.Contains("return AddOverviewCredits(x, y, w);", menu); // #4285: the status column beside the figure
        Assert.Contains("UiKit.Icon(WalletFeed.IconName)", menu);
    }

    [Fact]
    public void TheMissionPages_StakeCredits_AndListWhatAMissionPays()
    {
        string menu = Parts("CraftingTechShipUI");
        Assert.Contains("y = AddStakeCreditsRow(c, y, W);", menu);
        Assert.Contains("SendCreateMission(_pmTitle, _pmDesc, _pmObjectives.ToArray(), rewards, TakeStakeToSend())", menu);
        Assert.Contains("y = MissionRewardBlock(y + 6f, m2);", menu);
        Assert.Contains("MissionRewardText.CardStatus(status, m, WalletUnit)", menu);
    }

    [Fact]
    public void TheTradeWindow_HasACreditsControl_AndShowsThePartnersCredits()
    {
        string trade = Parts("PlayerInteractions");
        Assert.Contains("BuildTradeCredits(panel, loc, 332f);", trade);
        Assert.Contains("BuildTheirCredits(panel, 414f);", trade);
        Assert.Contains("RefreshTradeCredits(trade, loc);", trade);
        Assert.Contains("Game.Network.SendTradeCredits(", trade);
    }

    [Fact]
    public void EveryNewTextKey_IsInTheEnglishAndGermanTables()
    {
        var keys = new[]
        {
            CreditsText.UnitKey, CreditsText.NameKey, TradeCreditsControl.MineKey, TradeCreditsControl.TheirsKey,
            TradeCreditsControl.NoneKey, "ui.trade.credits_all", MissionRewardText.HeadingKey, MissionRewardText.StakeKey,
            MissionRewardText.StakeHintKey, "ui.settings.show_credits_tile", "ui.settings.show_credits_tile_info",
        };
        foreach (string lang in new[] { "en", "de" })
        {
            string text = File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", lang + ".json"));
            Assert.All(keys, k => Assert.Contains("\"" + k + "\":", text));
        }
    }
}
