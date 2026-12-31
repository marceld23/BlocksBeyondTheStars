// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #2626 / #2628 / #2629 — the Unity half of the trade-screen fixes, guarded as source text (the Unity scripts cannot load
/// headless — the <see cref="SeamWiringTests"/> pattern): the "Trade" prompt, E's trade-or-talk and the crafting menu's
/// market page ask ONE picker (<see cref="VendorReach"/>), "Trade" binds the screen to the chosen vendor, the screen shows
/// that counter's quote of the credit market (#4235 — buy and sell for credits, no barter recipes) and gives way to "step
/// closer" when it walks off, the crafting menu's market page opens it, and the doctor's treatment plays the heal sound. No
/// private 3.6-block vendor reach is left anywhere.
/// </summary>
public sealed class VendorTradeWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>Every <c>GameBootstrap*.cs</c> part (#2912), by file name — checked against the exact expected set below,
    /// so a renamed or added part cannot slip past the "no private vendor reach" scan unnoticed.</summary>
    private static readonly string[] GameBootstrapParts =
    {
        "GameBootstrap.Air.cs", "GameBootstrap.Airborne.cs", // #4794
        "GameBootstrap.BiomeLooks.cs", "GameBootstrap.Calendar.cs", "GameBootstrap.ChunkPipeline.cs", "GameBootstrap.ChunkStreaming.cs", "GameBootstrap.CityMachines.cs", "GameBootstrap.cs", "GameBootstrap.Detail.cs", "GameBootstrap.Entities.cs",
        "GameBootstrap.Environment.cs", "GameBootstrap.Feel.cs", "GameBootstrap.FilmWorld.cs", "GameBootstrap.GiantTreeEdge.cs", "GameBootstrap.Knowledge.cs", "GameBootstrap.LookTier.cs", "GameBootstrap.Meadow.cs", "GameBootstrap.Melody.cs", "GameBootstrap.Menus.cs",
        "GameBootstrap.Messages.cs", "GameBootstrap.OtherSide.cs", "GameBootstrap.Places.cs",
        "GameBootstrap.PlayerState.cs", "GameBootstrap.Posters.cs", "GameBootstrap.Pvp.cs", "GameBootstrap.SoundersItems.cs", "GameBootstrap.Space.cs",
        "GameBootstrap.StandingBells.cs", // #4891
        "GameBootstrap.Stations.cs",
        "GameBootstrap.Story.cs",
        "GameBootstrap.Structures.cs",
        "GameBootstrap.VehicleWorkshop.cs", // #4260
    };

    /// <summary>The <c>GameBootstrap*.cs</c> file names actually present in the client's Scripts folder, sorted.</summary>
    private static string[] GameBootstrapPartsOnDisk()
        => Directory.EnumerateFiles(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts"), "GameBootstrap*.cs")
            .Select(f => Path.GetFileName(f))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToArray();

    /// <summary>The body of the member that starts at <paramref name="signature"/> (up to the next doc comment).</summary>
    private static string Body(string src, string signature)
    {
        int start = src.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"'{signature}' not found");
        int end = src.IndexOf("/// <summary>", start, StringComparison.Ordinal);
        return end < 0 ? src.Substring(start) : src.Substring(start, end - start);
    }

    [Fact]
    public void ThePrompt_E_AndTheMarketPage_AskTheOneVendorPicker()
    {
        string boot = Script("GameBootstrap.Entities.cs"); // the vendor pickers' GameBootstrap part (#2912)
        Assert.Contains("VendorReach.NearestVendor(Npcs, PlayerPosition.x, PlayerPosition.y, PlayerPosition.z, Circumference)", boot);
        Assert.Contains("public bool NearVendor => NearestTradingVendor() != null;", boot);
        Assert.Contains("NearestTradingVendor()?.Theme", Body(boot, "public string NearestVendorTheme"));
        // #4240: no market recipe is left, so the bootstrap no longer asks which one a vendor has in stock.
        foreach (string barter in new[] { "MarketOfferedBy(", "MarketOfferedHere(", "MarketRecipes()", "MarketStock.Offers(" })
        {
            Assert.DoesNotContain(barter, boot);
        }

        string player = ClientTestPaths.PlayerControllerSources();
        string offer = Body(player, "private bool OfferVendorChoice()");
        Assert.Contains("Game.NearestTradingVendor()", offer);
        Assert.Contains("Menu?.OpenMarket(id);", offer); // "Trade" binds the screen to THIS vendor

        Assert.Equal(GameBootstrapParts.OrderBy(f => f, StringComparer.Ordinal), GameBootstrapPartsOnDisk());
        foreach (string src in GameBootstrapParts.Select(Script).Concat(new[] { ClientTestPaths.PlayerControllerSources(), Script("VendorTradeUI.cs") }))
        {
            Assert.DoesNotContain("3.6f", src); // the old private vendor reach
        }
    }

    [Fact]
    public void TheTradeScreen_IsBoundToItsVendor_AndAsksToStepCloser()
    {
        Assert.Contains("public void OpenMarket(int vendorId = 0)", Script("GameMenu.cs"));
        Assert.Contains("_vendorUi.Open(vendorId);", Script("GameMenu.cs"));

        string main = Script("VendorTradeUI.cs");
        Assert.Contains("public void Open(int vendorId = 0)", main);
        Assert.Contains("VendorReach.ById(Game.Npcs, _vendorId)", main);
        Assert.Contains("VendorReach.StillServes(vendor, p.x, p.y, p.z, Game.Circumference)", main);

        string ui = ClientTestPaths.ScriptPartsText("VendorTradeUI");
        Assert.Contains("VendorReach.ThemeHeaderKey(theme)", ui);
        Assert.Contains("L(\"ui.vendor.step_closer\")", ui);
        Assert.DoesNotContain("NearestVendorName", ui); // the title used to name the nearest vendor at any distance
        Assert.DoesNotContain("Game.MarketOfferedHere(", ui); // the screen no longer re-picks the vendor on every rebuild
    }

    /// <summary>#4235: the screen trades for credits — it asks the server for the bound counter's quote (and keeps only
    /// that counter's), previews quantities with the shared rules, buys and sells through the market intents, plays the coin
    /// on a success, and no longer reads the barter recipes at all.</summary>
    [Fact]
    public void TheTradeScreen_TradesForCredits_ThroughTheQuote()
    {
        string ui = ClientTestPaths.ScriptPartsText("VendorTradeUI");
        Assert.Contains("Game?.Network?.SendMarketQuote(_vendorId, CounterTheme)", ui);
        Assert.Contains("MarketScreen.BelongsTo(q, _vendorId, CounterTheme)", ui);
        Assert.Contains("MarketScreen.ShouldAsk(_quote, day, _quoteAt, _lastAsk, Time.unscaledTime)", ui);
        Assert.Contains("Game.Network.MarketQuoteReceived += OnQuote;", ui);
        Assert.Contains("Game.Network.MarketTradeResultReceived += OnTradeResult;", ui);
        Assert.Contains("Game.Network?.SendMarketBuy(_vendorId, CounterTheme, item, lot, row.Lots)", ui);
        Assert.Contains("Game.Network?.SendMarketSell(_vendorId, CounterTheme, item, row.Units)", ui);
        Assert.Contains("Game.Network?.SendMarketBuyBlueprint(_vendorId, CounterTheme, key)", ui);
        Assert.Contains("MarketScreen.BuyTotal(row.Line, row.Lots, Discount, Rules, Free)", ui); // #4248: free in creative mode
        Assert.Contains("MarketScreen.SellPayout(row.Line, row.Units, Rules)", ui);
        Assert.Contains("ClientAudio.Instance?.Cue(\"ui_coin\")", ui);
        Assert.Contains("L(\"ui.market.your_credits\")", ui);
        Assert.Contains("Cr(Game.Credits)", ui);
        Assert.Contains("MarketScreen.ShowPurse(_quote)", ui);
        Assert.Contains("Game.ServerTokenText(_quote.Refusal)", ui);
        Assert.Contains("DiscountBadge()", ui); // #3292: the flower badge stays
        Assert.Contains("Game.Network.WorldResetReceived += OnWorldReset;", ui);
        Assert.Contains("Game?.MarkMenuInputHandled();", ui);
        Assert.Contains("UiNav.Enable(_canvas.gameObject);", ui);
        Assert.Contains("UiKit.AddModalOverlay(_canvas.transform", ui);
        foreach (string barter in new[] { "MarketRecipes()", "SendCraft(", "MarketPricing", "MarketStock.ListFor", "MarketStock.MachineListFor" })
        {
            Assert.DoesNotContain(barter, ui);
        }
    }

    /// <summary>#4248: every sum of a buy row asks whether the quote is free (creative mode) — the state, the largest count,
    /// the sum and the struck-out full price — and the empty Sell list says why it is empty. #4247: the list's content keeps
    /// its viewport's width (an x of 0), so no row hangs out to the left.</summary>
    [Fact]
    public void TheTradeScreen_TradesForFreeInCreativeMode_AndKeepsItsRowsInTheColumn()
    {
        string ui = ClientTestPaths.ScriptPartsText("VendorTradeUI");
        Assert.Contains("private bool Free => _quote != null && _quote.Free;", ui);
        Assert.Contains("MarketScreen.BuyState(line, credits, Discount, Rules, Free)", ui);
        Assert.Contains("MarketScreen.MaxLotsAffordable(line, credits, Discount, Rules, Free)", ui);
        Assert.Contains("MarketScreen.BuyFullTotal(row.Line, row.Lots, Rules, Free)", ui);
        Assert.Contains("L(MarketScreen.EmptySellKey(_quote))", ui);
        foreach (string unaware in new[]
        {
            "MarketScreen.BuyState(line, credits, Discount, Rules)",
            "MarketScreen.MaxLotsAffordable(line, credits, Discount, Rules)",
            "MarketScreen.BuyTotal(row.Line, row.Lots, Discount, Rules)",
            "MarketScreen.BuyFullTotal(row.Line, row.Lots, Rules)",
        })
        {
            Assert.DoesNotContain(unaware, ui); // a sum that ignores creative mode
        }

        Assert.Contains("rows.sizeDelta = new Vector2(0f, contentH);", ui);
        Assert.DoesNotContain("rows.sizeDelta.x", ui);
    }

    /// <summary>#4235: the crafting menu's market page lists no barter deals any more — it opens the trade screen. #4240: no
    /// tab of the menu filters or gates a recipe by the market station any more (no recipe has it).</summary>
    [Fact]
    public void TheMarketPage_OpensTheTradeScreen()
    {
        string crafting = Script("CraftingTechShipUI.Crafting.cs");
        Assert.Contains("return MarketPage();", crafting);
        Assert.Contains("() => Menu?.OpenMarket(0)", crafting);
        Assert.Contains("Game.MarketAvailable", crafting);
        Assert.DoesNotContain("Game.MarketOfferedHere(", crafting);

        string menu = ClientTestPaths.ScriptPartsText("CraftingTechShipUI");
        Assert.DoesNotContain("CraftingStation.Market", menu);
        Assert.DoesNotContain("TraderDiscount", menu);
    }

    /// <summary>#4591: the innkeeper's talk answers with the trade action: the panel goes by itself after the line (or when the
    /// player closes it) and the trade screen opens bound to that person.</summary>
    [Fact]
    public void TheInnkeepersTalk_OpensTheTradeScreen_BoundToTheInnkeeper()
    {
        string dialog = Script("NpcDialogUi.cs");
        Assert.Contains("_tradeOnClose = m.Action == NpcDialogState.ActionTrade ? m.NpcId : 0;", dialog);
        Assert.Contains("Menu?.OpenMarket(tradeWith);", Body(dialog, "private void Close()"));
        Assert.Contains("_tradeOnClose = 0;", Body(dialog, "private void Hide()"));
        Assert.Equal("trade", NpcDialogState.ActionTrade);
    }

    [Fact]
    public void TheDoctorsTreatment_PlaysTheHealSound()
    {
        string dialog = Script("NpcDialogUi.cs");
        Assert.Contains("m.Action == \"heal\"", dialog);
        Assert.Contains("ClientAudio.Instance?.Cue(\"heal\")", dialog);
    }
}
