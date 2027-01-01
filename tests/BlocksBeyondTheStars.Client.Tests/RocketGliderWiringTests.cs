// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;
/// <summary>
/// #4919, guarded as source text because no headless test can run it: the scripts ask for thrust and wing instead of an item's
/// name, the gear strip and the Suit page know the rocket hang glider, and other players' flames burn at its pods.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RocketGliderWiringTests
{
    private static string ScriptsDir => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(ScriptsDir, name));

    [Fact]
    public void NoScript_AsksForTheJetpackOrTheGliderByName_ToFly()
    {
        foreach (string file in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotMatch(@"(HasItem|Wears|IsWorn)\(""(jetpack|glider)""\)", text);
        }

        Assert.Contains("Game.WearsThrust()", Script("PlayerController.Gear.cs"));
        Assert.Contains("Game.WearsWing()", Script("PlayerController.Movement.cs") + Script("PlayerController.RocketFlight.cs"));
    }

    [Fact]
    public void Worn_ItIsARocketAndAWing()
    {
        var state = new PlayerClientState();
        state.OnInventory(new InventoryUpdate { Equipment = new[] { new NetItemStack { Slot = 4, Item = "rocket_glider", Count = 1 } } }, false, TestContent.Shared, (_, _) => true);
        Assert.True(state.WearsThrust(TestContent.Shared) && state.WearsWing(TestContent.Shared));
    }

    [Fact]
    public void TheGearStripAndTheSuitPage_KnowIt()
    {
        string strip = Script("HudUi.GearStrip.cs");
        Assert.Contains("\"glider\", \"rocket_glider\"", strip);
        Assert.Contains("_playerRig.JetpackActive || _playerRig.Gliding", strip);
        Assert.Contains("ui.hud.gear_rocket_glider_hint", strip);
        Assert.Contains("ui.suit.active_rocket_glider", Script("CraftingTechShipUI.Suit.cs"));
        Assert.Contains("RocketGliderInAir", Script("HudUi.HintLine.cs"));
    }

    [Fact]
    public void BothFlames_BurnAtThePods_ForTheOwnFigureAndForOthers()
    {
        Assert.Contains("GearLook.Has(r.Gear, GearLook.RocketGlider)", Script("RemotePlayers.Thrust.cs"));
        Assert.Contains("UpdateThrust(r);", Script("RemotePlayers.cs"));
        Assert.Contains("PlaceJetFlames();", Script("PlayerController.Gear.cs"));
    }
}
