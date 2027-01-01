// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Screelit's trader reports, 2026-10-15 (#2628, #2629, #2630): the doctor treats you (once per in-game day), the trade
/// screen names what a vendor deals in, and visitors bring goods of their own — a docked or landed trader pilot a trade drawn
/// per visit, the travelling merchant a bit of everything (<see cref="MarketStock.MixedTheme"/>), the SPS access code only
/// now and then. Since the credits (#4240) a vendor's stock is its counter in <c>data/market.json</c>
/// (<see cref="MarketCounters"/>), and the server's quote lists exactly that.
/// </summary>
public sealed class VendorTradeTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private static MarketDefinition Market => Content.Market;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_vendortrade_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    private static HashSet<string> LocaleKeys(string code)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.DataDir(), "locales", code + ".json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
    }

    private static string En(string key) => Content.CreateLocalizer(GameLocale.English).Get(key);

    // ---- the stock (#2629, #2630) ----------------------------------------------------------------------------

    [Fact]
    public void EveryMarketTheme_HasItsHeaderLine_InEnglishAndGerman()
    {
        var themes = Market.Counters.Keys.ToList();
        Assert.Contains("medics", themes);
        Assert.Contains("traders", themes);
        var en = LocaleKeys("en");
        var de = LocaleKeys("de");
        foreach (string theme in themes.Append(MarketStock.MixedTheme))
        {
            string key = "ui.vendor.theme." + theme;
            Assert.True(en.Contains(key), $"en.json lacks '{key}'");
            Assert.True(de.Contains(key), $"de.json lacks '{key}'");
        }

        Assert.Contains("{0}", En("ui.vendor.step_closer"));
    }

    /// <summary>The vendor screen shows the server's quote of the vendor it is bound to: exactly that trade's counter as
    /// the shared rule has it in stock today — and beside any vendor the ship's console counter is served too (the swaps
    /// every vendor had before the credits).</summary>
    [Fact]
    public void TheVendorScreen_ListsExactlyTheVendorsCounter_AndTheConsoleIsServedBesideIt()
    {
        using var w = new MarketTestWorld("vendor_screens");
        var p = w.Player("Ann");
        var machineThemes = new[] { "returns", "posters", MarketCounters.ConsoleTheme, MarketCounters.AquarisTheme }; // no vendors: two machines, the ship, and the woken technician (AquarisTalkTests)
        foreach (string theme in Market.Counters.Keys.Where(t => !machineThemes.Contains(t)))
        {
            int vendor = w.Vendor(theme);
            var quote = w.Quote(p, vendor);
            Assert.Equal(string.Empty, quote.Refusal);
            Assert.Equal(theme, quote.Theme);
            Assert.NotEmpty(quote.Offers);
            Assert.Equal(MarketTestWorld.Lots(MarketCounters.OffersFor(Market, theme, quote.Day)), MarketTestWorld.Lots(quote));
        }

        // The ship's own console (no vendor), beside them: its own counter.
        var console = w.Quote(p);
        Assert.Equal(MarketCounters.ConsoleTheme, console.Theme);
        Assert.Equal(MarketTestWorld.Lots(MarketCounters.OffersFor(Market, MarketCounters.ConsoleTheme, console.Day)), MarketTestWorld.Lots(console));
    }

    [Fact]
    public void TheMixedStock_SpansSeveralTrades_ChangesFromDayToDay_AndIsAlwaysInStock()
    {
        var mixes = new HashSet<string>(StringComparer.Ordinal);
        for (long day = 0; day < 12; day++)
        {
            var picks = MarketCounters.MixedOffers(Market, day);
            Assert.True(picks.Select(r => r.Theme).Distinct().Count() >= 3, $"day {day}: one offer from each of several trades");
            Assert.All(picks, r => Assert.True(MarketCounters.OfferedOnDay(r.Theme, r.Offer, day), r.Theme + ":" + r.Offer.Item));
            Assert.All(picks, r => Assert.Contains(r.Offer, Market.Counters[r.Theme].Sells)); // a lot of that trade's own counter
            Assert.Equal(MarketTestWorld.Lots(picks), MarketTestWorld.Lots(MarketCounters.OffersFor(Market, MarketStock.MixedTheme, day)));
            mixes.Add(string.Join(",", picks.Select(r => r.Theme + ":" + r.Offer.Item + "x" + r.Offer.Count).OrderBy(k => k, StringComparer.Ordinal)));
        }

        Assert.True(mixes.Count >= 6, $"the merchant's stock should rotate by day ({mixes.Count} different mixes in 12 days)");
    }

    [Fact]
    public void TheAccessCode_IsOnlyInStockSomeDays()
    {
        var code = Market.Counters["traders"].Sells.Single(o => o.Item == "access_code");
        Assert.Equal(3, code.Rotation);
        int inStock = Enumerable.Range(0, 30).Count(day => MarketCounters.OfferedOnDay("traders", code, day));
        Assert.Equal(10, inStock);
        Assert.Contains(Enumerable.Range(0, 3), day => !MarketCounters.OffersFor(Market, "traders", day).Any(o => o.Offer.Item == "access_code"));
    }

    // ---- visitors bring their own goods (#2630) --------------------------------------------------------------

    [Fact]
    public void VisitingTraders_BringDifferentGoodsOnDifferentVisits_DockedOnesNeverTheShopsOwn()
    {
        foreach (string theme in SvGameServer.VisitingTraderThemes)
        {
            // Something to trade on a visit, both ways counted as the barter's deals were: lots it sells and goods it takes.
            var counter = MarketCounters.Of(Market, theme);
            Assert.True(counter is { Sells.Count: > 0 }, $"'{theme}' has goods to bring");
            Assert.True(counter!.Sells.Count + MarketCounters.BuyList(Market, counter).Count >= 2, $"'{theme}' has hardly anything to trade");
        }

        var server = NewServer("visits");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int visit = 0; visit < 12; visit++)
        {
            server.DockTraderForTest("station-under-test");
            string theme = server.VisitingTraderThemeForTest("station-under-test")!;
            Assert.NotEqual("traders", theme); // the station shop keeps "traders"
            Assert.Contains(theme, SvGameServer.VisitingTraderThemes);
            seen.Add(theme);
        }

        Assert.True(seen.Count >= 3, $"twelve visits brought only {string.Join(", ", seen)}");

        // A landed pilot (no shop beside the pad) may bring any of them, "traders" included — still one per visit.
        var landed = Enumerable.Range(0, 24).Select(i => SvGameServer.VisitingTraderTheme("landed:body:t" + i, null)).ToHashSet();
        Assert.True(landed.Count >= 4);
        Assert.Equal(SvGameServer.VisitingTraderTheme("landed:body:t7", null), SvGameServer.VisitingTraderTheme("landed:body:t7", null));
    }

    [Fact]
    public void ALandedTrader_SellsTheGoodsItBrought_AndNoOtherTradesThemedGoods()
    {
        var server = NewServer("landed_goods");
        var pilot = server.AddLocalPlayer("Pilot");
        pilot.State.AboardShip = false;
        string body = pilot.CurrentLocationId;
        Assert.True(server.LandTraderForTest(body));
        server.Tick(0.1); // the body's own tick sets it down
        var at = server.LandedTraderPilotPosForTest(body)!.Value;
        string theme = server.LandedTraderThemeForTest(body)!;
        Assert.Contains(server.NpcJobsForTest, n => n.Role == "vendor" && n.Theme == theme);

        pilot.State.Position = new Vector3f(at.X + 1.2f, at.Y, at.Z);
        server.SetCreditsForTest("Pilot", 100_000);
        int id = server.LandedTraderPilotIdForTest(body);

        var quote = server.MarketQuoteForTest("Pilot", id);
        Assert.Equal(string.Empty, quote.Refusal);
        Assert.Equal(theme, quote.Theme);
        Assert.Equal(MarketTestWorld.Lots(MarketCounters.OffersFor(Market, theme, quote.Day)), MarketTestWorld.Lots(quote));
        var own = quote.Offers.First(o => o.Left > 0);
        int held = pilot.State.Inventory.CountOf(own.Item);
        var bought = MarketTestWorld.BuyOn(server, "Pilot", id, own.Item, own.Lot);
        Assert.True(bought.Success, bought.Reason);
        Assert.Equal(held + own.Lot, pilot.State.Inventory.CountOf(own.Item));

        // Another trade's good, which this counter never sells: not on offer here.
        var sold = Market.Counters[theme].Sells.Select(o => o.Item).ToHashSet(StringComparer.Ordinal);
        var foreign = Market.Counters.Where(c => c.Key != theme && c.Key != MarketCounters.ConsoleTheme)
            .SelectMany(c => c.Value.Sells).First(o => !sold.Contains(o.Item));
        Assert.Equal("@srv.market.not_offered", MarketTestWorld.BuyOn(server, "Pilot", id, foreign.Item, Math.Max(1, foreign.Count)).Reason);
    }

    // ---- the doctor treats (#2628) ---------------------------------------------------------------------------

    [Fact]
    public void TheDoctorsDialogue_OffersTreatment_AndTalksAboutHisGoods()
    {
        var doctor = Assert.Single(Content.Dialogs, d => d.Job == "doctor");
        Assert.Equal(SvGameServer.TreatConsequence, doctor.Nodes[0].Choices[0].Consequence);
        Assert.Equal("dlg.doctor.c_treat", doctor.Nodes[0].Choices[0].TextKey);
        Assert.True(doctor.Nodes[0].Choices[0].Next < 0); // the treatment ends the talk with its own line

        var en = LocaleKeys("en");
        var de = LocaleKeys("de");
        foreach (string key in new[] { "dlg.doctor.c_treat", "dlg.doctor.r_treat", "dlg.doctor.r_treat_again", "dlg.doctor.r_treat_healthy" })
        {
            Assert.True(en.Contains(key) && de.Contains(key), $"missing '{key}'");
        }

        Assert.Contains("medpack", En("dlg.doctor.prompt"), StringComparison.OrdinalIgnoreCase); // the greeting names his goods
    }

    [Fact]
    public void TheDoctor_TreatsYouToFullHealth_OncePerInGameDay()
    {
        using var w = new NpcLifeWorld(Content, "doctor_treats");
        int baseId = w.FoundBase();
        w.Set(NpcLifeWorld.Cx + 4, w.Feet, NpcLifeWorld.Cz + 4, "clinic_post");
        w.Server.ScanBaseLifeForTest();
        int doctor = Assert.Single(w.Server.BaseResidentsForTest(baseId), r => r.Job == "doctor").NpcId;
        var at = w.Server.NpcStateForTest(doctor)!.Value.Pos;
        w.Player.State.Position = new Vector3f(at.X + 1.5f, at.Y, at.Z);
        var p = w.Player.State;

        string Treat()
        {
            w.Server.TalkToNpcForTest(NpcLifeWorld.Owner, doctor);
            w.Server.ChooseDialogForTest(NpcLifeWorld.Owner, 0); // "Can you treat me?"
            var last = w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<NpcDialogState>().Last();
            Assert.True(last.End);
            return last.Text;
        }

        // A healthy patient hears so — and keeps today's visit.
        p.Health = 100f;
        Assert.Equal(En("dlg.doctor.r_treat_healthy"), Treat());

        p.Health = 35f;
        Assert.Equal(En("dlg.doctor.r_treat"), Treat());
        Assert.Equal(100f, p.Health);
        long today = w.Server.MarketDayForTest;
        Assert.Contains(SvGameServer.TreatedMilestonePrefix + today, p.Milestones); // saved with the player
        var healed = w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<NpcDialogState>().Last();
        Assert.Equal("heal", healed.Action);

        // Hurt again the same day: "you're fine — come back tomorrow", and no free second heal.
        p.Health = 35f;
        Assert.Equal(En("dlg.doctor.r_treat_again"), Treat());
        Assert.Equal(35f, p.Health);

        // The next in-game day he treats you again; only the latest visit is remembered.
        w.Server.AdvanceSystemDaysForTest(1.0);
        Assert.Equal(En("dlg.doctor.r_treat"), Treat());
        Assert.Equal(100f, p.Health);
        Assert.Single(p.Milestones, m => m.StartsWith(SvGameServer.TreatedMilestonePrefix, StringComparison.Ordinal));
    }

    // ---- helpers ---------------------------------------------------------------------------------------------

    private SvGameServer NewServer(string name, RecordingTransport? transport = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.Off;
        var server = new SvGameServer(config, Content, transport ?? new RecordingTransport(), repo);
        server.Start();
        return server;
    }

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
        catch (UnauthorizedAccessException)
        {
            // best effort
        }
    }
}
