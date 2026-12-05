// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4194–#4198 — the city machines on the client: E at a trade machine, an arcade machine or a parcel station is a thing under
/// the crosshair (<see cref="CityMachineAim"/>, <see cref="InteractResolver"/>), and the Unity half — guarded as source text,
/// the wiring guards' pattern — opens the trade screen bound to the machine, the Arcade on the machine's game and the crate
/// screen on the player's own locker.
/// </summary>
public sealed class CityMachinesClientTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheMachines_AreNamedByTheirBlock()
    {
        Assert.Equal(InteractKind.TradeMachine, CityMachineAim.KindOf(Content.GetBlock("vending_machine")));
        Assert.Equal(InteractKind.TradeMachine, CityMachineAim.KindOf(Content.GetBlock("return_machine")));
        Assert.Equal(InteractKind.TradeMachine, CityMachineAim.KindOf(Content.GetBlock("poster_machine")));
        Assert.Equal(InteractKind.ArcadeMachine, CityMachineAim.KindOf(Content.GetBlock("arcade_machine")));
        Assert.Equal(InteractKind.ParcelStation, CityMachineAim.KindOf(Content.GetBlock("parcel_station")));
        Assert.Equal(InteractKind.None, CityMachineAim.KindOf(Content.GetBlock("shop_counter")));
        Assert.Equal(InteractKind.None, CityMachineAim.KindOf(Content.GetBlock("crate")));
        Assert.Equal(InteractKind.None, CityMachineAim.KindOf(null));
    }

    /// <summary>A machine holds one of the games a data cube can hold. The Start Sequence — the catalogue's 22nd game, handed
    /// out by the drive-failure incident (#4154) — is never a machine's game: a machine must not give that reward away.</summary>
    [Fact]
    public void AMachinesGame_IsACubeGame_NeverTheStartSequence()
    {
        var keys = Enumerable.Range(0, 22).Select(i => "game" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var cube = keys.Take(BlocksBeyondTheStars.Client.Minigames.MinigameRegistry.CubeGameCount).ToList();
        var seen = new HashSet<string>();
        for (int x = 0; x < 60; x++)
        {
            for (int z = 0; z < 9; z++)
            {
                string game = CityMachineAim.ArcadeGame(x, 64, z, 0, keys);
                Assert.Equal(ArcadeMachines.GameFor(x, 64, z, cube), game);
                seen.Add(game);
            }
        }

        Assert.Equal(cube.Count, seen.Count); // every cube game stands somewhere …
        Assert.DoesNotContain(keys[^1], seen); // … and the game after them nowhere
        Assert.Equal(string.Empty, CityMachineAim.ArcadeGame(0, 0, 0, 0, new List<string>()));
    }

    [Fact]
    public void AnAimedMachine_IsOfTheAimedTier_AfterACrate_AndBeforeTheStationBeside()
    {
        var f = new InteractFacts { NearStation = "workshop", Vendor = true };
        CityMachineAim.Apply(f, Content.GetBlock("vending_machine"), null);
        Assert.Equal(InteractKind.TradeMachine, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.TradeMachine));
        Assert.True(InteractResolver.IsAimed(InteractKind.ArcadeMachine));
        Assert.True(InteractResolver.IsAimed(InteractKind.ParcelStation));

        f.Crate = true;
        Assert.Equal(InteractKind.Crate, InteractResolver.Resolve(f));

        f.Clear();
        Assert.False(f.TradeMachine || f.ArcadeMachine || f.ParcelStation);

        CityMachineAim.Apply(f, Content.GetBlock("arcade_machine"), string.Empty); // a broken catalogue holds no game
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
        CityMachineAim.Apply(f, Content.GetBlock("arcade_machine"), "blockfall");
        Assert.Equal(InteractKind.ArcadeMachine, InteractResolver.Resolve(f));
        CityMachineAim.Apply(f, Content.GetBlock("parcel_station"), null);
        Assert.Equal(InteractKind.ParcelStation, InteractResolver.Resolve(f));
    }

    /// <summary>#4240: a machine's screen is its theme's counter (data/market.json) — the vending machine's is the grocer's,
    /// which also sells the parcel station; a machine without a theme has no counter.</summary>
    [Fact]
    public void AMachineScreen_ListsOnlyItsThemesCounter()
    {
        var rows = MarketCounters.OffersFor(Content.Market, "grocer", 0);
        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Equal("grocer", r.Theme));
        Assert.Contains(rows, r => r.Offer.Item == "parcel_station");
        Assert.Empty(MarketCounters.OffersFor(Content.Market, string.Empty, 0));
        Assert.Equal("ui.vendor.theme.returns", VendorReach.ThemeHeaderKey("returns"));
    }

    [Fact]
    public void TheKey_OpensTheMachinesScreens()
    {
        string player = ClientTestPaths.PlayerControllerSources();
        Assert.Contains("GatherAimedCityMachineFacts(key, aimHit);", player);
        Assert.Contains("UseAimedCityMachine(kind);", player);
        Assert.Contains("Menu?.OpenTradeMachine(", player);
        Assert.Contains("Menu?.OpenArcadeMachine(game);", player);
        Assert.Contains("Panel<CrateUi>()?.Open(ParcelLockers.IdForSceneCell(", player);

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("CityMachineUse(loc, kind)", hud);
        Assert.Contains("\"ui.arcade.machine_prompt\"", hud);
        Assert.Contains("\"ui.parcel.prompt\"", hud);
    }

    [Fact]
    public void TheScreens_BindToTheMachine()
    {
        string vendor = ClientTestPaths.ScriptPartsText("VendorTradeUI");
        Assert.Contains("private string CounterTheme => _machine ? _machineTheme : string.Empty;", vendor); // #4233: the quote by the machine's theme
        Assert.Contains("MarketStock.MachineInReach(", vendor);
        Assert.Contains("return MachineServes();", vendor);

        string menu = ClientTestPaths.ScriptPartsText("GameMenu");
        Assert.Contains("_arcadeUi.MachineGame = gameKey;", menu);
        Assert.Contains("_browser = BrowserScreen.Arcade;", menu);
        string arcade = Script("ArcadeUI.cs");
        Assert.Contains("if (machine != null) list.Add(machine);", arcade);
        Assert.Contains("MachineGame = string.Empty;", arcade);

        string crate = Script("CrateUi.cs");
        Assert.Contains("ParcelLockers.IsLockerId(_containerId)", crate);
        Assert.Contains("return L(\"ui.parcel.title\");", crate);
        Assert.Contains("if (!IsLocker)", crate);
    }
}
