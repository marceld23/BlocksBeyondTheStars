// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4215 — the tuning garage on the client: E at the console is a thing under the crosshair (<see cref="TuningConsoleAim"/>,
/// <see cref="InteractResolver"/>), and the garage's screen (<see cref="TuningGarageScreen"/>) lists what the server will
/// accept — the console's own four offers at the garage's price in credits (#4233), "Fitted" where the ship carries the module
/// or a higher tier, and the buttons off while the ship is not parked near or the wallet does not cover the price. The Unity
/// half is guarded as source text.
/// </summary>
public sealed class TuningGarageClientTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheConsole_WorksWithinTheMachinesBox()
    {
        Assert.True(TuningConsoleAim.IsConsole(TuningGarage.ConsoleBlock));
        Assert.False(TuningConsoleAim.IsConsole("vending_machine"));
        Assert.False(TuningConsoleAim.IsConsole(null));

        Assert.True(TuningConsoleAim.Works(TuningGarage.ConsoleBlock, 10.5, 64, 12.5, 10, 64, 10, 0));
        Assert.True(TuningConsoleAim.Works(TuningGarage.ConsoleBlock, 13.5, 64, 10.5, 10, 65, 10, 0));
        Assert.False(TuningConsoleAim.Works(TuningGarage.ConsoleBlock, 14.5, 64, 10.5, 10, 64, 10, 0)); // four cells off
        Assert.False(TuningConsoleAim.Works(TuningGarage.ConsoleBlock, 10.5, 70, 10.5, 10, 64, 10, 0)); // a floor up
        Assert.False(TuningConsoleAim.Works("vending_machine", 10.5, 64, 10.5, 10, 64, 10, 0));
        Assert.True(TuningConsoleAim.Works(TuningGarage.ConsoleBlock, 1.5, 64, 10.5, 998, 64, 10, 1000)); // across the seam
    }

    [Fact]
    public void TheConsole_IsOfTheAimedTier()
    {
        var f = new InteractFacts { NearStation = "workshop", Vendor = true };
        TuningConsoleAim.Apply(f, TuningGarage.ConsoleBlock, 10.5, 64, 10.5, 10, 64, 11, 0);
        Assert.True(f.TuningConsole);
        Assert.Equal(InteractKind.TuningConsole, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.TuningConsole));

        TuningConsoleAim.Apply(f, TuningGarage.ConsoleBlock, 30.5, 64, 10.5, 10, 64, 11, 0); // out of reach: no prompt
        Assert.False(f.TuningConsole);
        Assert.NotEqual(InteractKind.TuningConsole, InteractResolver.Resolve(f));

        f.TuningConsole = true;
        f.Clear();
        Assert.False(f.TuningConsole);
    }

    [Fact]
    public void TheOffers_AreTheServersPickAtTheGaragesPrice()
    {
        for (int x = 0; x < 40; x += 7)
        {
            var offers = TuningGarageScreen.Offers(Content, x, 64, 3, 0, null);
            var keys = TuningGarage.OffersForSceneCell(Content.ShipModules.Values, x, 64, 3, 0);
            Assert.Equal(keys, offers.Select(o => o.Key).ToList());
            Assert.Equal(TuningGarage.OffersPerConsole, offers.Count);
            foreach (var offer in offers)
            {
                Assert.False(offer.Fitted);
                Assert.Equal(TuningGarage.CreditPrice(offer.Module, Content.MarketValues), offer.Price);
                Assert.True(offer.Price > 0, offer.Key);
            }
        }

        var wrapped = TuningGarageScreen.Offers(Content, 1003, 64, 3, 1000, null);
        Assert.Equal(TuningGarageScreen.Offers(Content, 3, 64, 3, 1000, null).Select(o => o.Key), wrapped.Select(o => o.Key));
    }

    [Fact]
    public void AFittedModule_OrAHigherTier_ReadsFitted()
    {
        var first = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, null)[0];
        var marked = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, new[] { "hull_basic", first.Key });
        Assert.True(marked[0].Fitted);
        Assert.All(marked.Skip(1), o => Assert.False(o.Fitted));

        Assert.True(TuningGarageScreen.IsFitted(Content, "planet_scanner", new[] { "quantum_scanner" })); // replaced by a higher tier
        Assert.False(TuningGarageScreen.IsFitted(Content, "quantum_scanner", new[] { "planet_scanner" }));
        Assert.False(TuningGarageScreen.IsFitted(Content, "planet_scanner", null));
        Assert.False(TuningGarageScreen.IsFitted(Content, string.Empty, new[] { "planet_scanner" }));
    }

    [Fact]
    public void TheShip_IsInRangeOrAway()
    {
        Assert.Equal((13.5, 24.5), TuningGarageScreen.ShipCentre(10, 20, 7, 9));

        Assert.Equal(GarageShip.Unknown, TuningGarageScreen.ShipState(false, false, 0, 0, 0, 0, 0));
        Assert.Equal(GarageShip.Away, TuningGarageScreen.ShipState(true, false, 0, 0, 0, 0, 0));
        Assert.Equal(GarageShip.InRange, TuningGarageScreen.ShipState(true, true, 100.5, 0.5, 0, 0, 0));
        Assert.Equal(GarageShip.Away, TuningGarageScreen.ShipState(true, true, 0.5 + TuningGarage.ShipRange + 1, 0.5, 0, 0, 0));
        Assert.Equal(GarageShip.InRange, TuningGarageScreen.ShipState(true, true, 1950.5, 0.5, 10, 0, 2000)); // across the seam
    }

    [Fact]
    public void Fit_IsOffForAFittedModule_AShipAway_OrAShortWallet()
    {
        var offer = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, null)[0];
        int price = offer.Price;
        Assert.True(TuningGarageScreen.CanFit(offer, GarageShip.InRange, price));
        Assert.True(TuningGarageScreen.CanFit(offer, GarageShip.Unknown, price)); // the server answers
        Assert.False(TuningGarageScreen.CanFit(offer, GarageShip.Away, price));
        Assert.False(TuningGarageScreen.CanFit(offer, GarageShip.InRange, price - 1)); // not enough credits
        Assert.True(TuningGarageScreen.CanAfford(offer, price));
        Assert.False(TuningGarageScreen.CanAfford(offer, price - 1));

        var fitted = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, new[] { offer.Key })[0];
        Assert.False(TuningGarageScreen.CanFit(fitted, GarageShip.InRange, int.MaxValue));
        Assert.False(TuningGarageScreen.CanFit(null!, GarageShip.InRange, int.MaxValue));
        Assert.False(TuningGarageScreen.CanAfford(null!, int.MaxValue));
    }

    /// <summary>#4248: in creative mode the server fits a module for nothing — the screen priced it in credits anyway and
    /// read "not enough credits" for an empty wallet. Free offers cost 0, so the wallet never stops a fit.</summary>
    [Fact]
    public void InCreativeMode_EveryOfferIsFree_AndAnEmptyWalletFits()
    {
        var paid = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, null);
        var free = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, null, free: true);

        Assert.Equal(paid.Select(o => o.Key), free.Select(o => o.Key));
        Assert.All(paid, o => Assert.False(TuningGarageScreen.CanFit(o, GarageShip.InRange, 0)));
        Assert.All(free, o =>
        {
            Assert.Equal(0, o.Price);
            Assert.True(TuningGarageScreen.CanAfford(o, 0));
            Assert.True(TuningGarageScreen.CanFit(o, GarageShip.InRange, 0));
            Assert.False(TuningGarageScreen.CanFit(o, GarageShip.Away, 0)); // the ship still has to be near
        });

        var fitted = TuningGarageScreen.Offers(Content, 5, 64, 5, 0, new[] { free[0].Key }, free: true)[0];
        Assert.False(TuningGarageScreen.CanFit(fitted, GarageShip.InRange, 0));
    }

    [Fact]
    public void TheKey_OpensTheGaragesScreen()
    {
        string player = ClientTestPaths.PlayerControllerSources();
        Assert.Contains("GatherAimedTuningConsoleFact(key, aimHit);", player);
        Assert.Contains("OpenAimedTuningConsole();", player);
        Assert.Contains("Menu?.OpenTuningGarage(cell.x, cell.y, cell.z);", player);
        Assert.Contains("_facts.TuningConsole = false", player);

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("case InteractKind.TuningConsole:", hud);
        Assert.Contains("\"ui.garage.interact\"", hud);

        string menu = ClientTestPaths.ScriptPartsText("GameMenu");
        Assert.Contains("_garageUi.Open(x, y, z);", menu);
        // Closed with the Tab menu, on a transition, and when the vehicle workshop's window opens (#4260).
        Assert.Equal(4, menu.Split("_garageUi?.Close();").Length);
    }

    [Fact]
    public void TheScreen_ShowsWhatTheServerAccepts()
    {
        string ui = Script("TuningGarageUI.cs");
        Assert.Contains("TuningGarageScreen.Offers(Game.Content, _x, _y, _z, Game.Circumference, Game.ShipCombat?.Modules, Free)", ui);
        Assert.Contains("private bool Free => Game?.Rules != null && Game.Rules.GameMode == \"Creative\";", ui); // #4248
        Assert.Contains("rows.sizeDelta = new Vector2(0f, contentH);", ui); // #4247: the rows keep the viewport's width
        Assert.DoesNotContain("rows.sizeDelta.x", ui);
        Assert.Contains("Game.Network?.SendBuildModule(key)", ui);
        Assert.Contains("TuningGarageScreen.CanFit(offer, _shownShip, Game.Credits)", ui);
        Assert.Contains("TuningGarageScreen.CanAfford(offer, Game.Credits)", ui);
        Assert.Contains("CreditsText.Amount(offer.Price", ui);
        Assert.DoesNotContain("TuningGarageScreen.Have(", ui); // the price is no list of materials any more (#4233)
        Assert.Contains("ship.OwnerId != pid", ui);
        Assert.Contains("if (!ConsoleServes())", ui);
        Assert.Contains("UiKit.AddModalOverlay(_canvas.transform", ui);
        Assert.Contains("Game?.SetMenuOwner(this, true);", ui);
        Assert.Contains("Game?.SetMenuOwner(this, false);", ui);
        Assert.Contains("Game?.MarkMenuInputHandled();", ui);
        foreach (string key in new[] { "ui.garage.title", "ui.garage.hint", "ui.garage.materials", "ui.garage.fit", "ui.garage.fitted", "ui.garage.ship_away", "ui.market.no_credits" })
        {
            Assert.Contains($"\"{key}\"", ui);
        }
    }
}
