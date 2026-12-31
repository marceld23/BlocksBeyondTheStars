// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The client half of "Sleep until morning" (#4848): the wire, the question at the bed, the rule in both menus and its
/// texts. The rule itself is tested on the server (<c>NightSkipTests</c>).</summary>
[Trait("Suite", "ClientCore")]
public sealed class NightSkipWiringTests
{
    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    [Fact]
    public void TheWishAndTheRule_CrossTheWire()
    {
        var lie = Assert.IsType<SetSeatedIntent>(NetCodec.Decode(NetCodec.Encode(new SetSeatedIntent { Lying = true, HasCell = true, UntilMorning = true })));
        Assert.True(lie.Lying && lie.UntilMorning);
        Assert.False(lie.Active); // an older server reads "stands up"
        Assert.Equal("Two", Assert.IsType<ServerRules>(NetCodec.Decode(NetCodec.Encode(new ServerRules { NightSkip = "Two" }))).NightSkip);
        Assert.Equal("Off", Assert.IsType<SetWorldRulesIntent>(NetCodec.Decode(NetCodec.Encode(new SetWorldRulesIntent { NightSkip = "Off" }))).NightSkip);
    }

    [Fact]
    public void AnOlderServer_OffersNothing()
    {
        Assert.False(NightSkipChoice.Known(null));
        Assert.False(NightSkipChoice.Known(new ServerRules()));
        Assert.False(NightSkipChoice.Offered(new ServerRules()));
        Assert.True(NightSkipChoice.Known(new ServerRules { NightSkip = "Off" }));
        Assert.False(NightSkipChoice.Offered(new ServerRules { NightSkip = "Off" }));
        Assert.True(NightSkipChoice.Offered(new ServerRules { NightSkip = "One" }));
    }

    [Fact]
    public void TheSteps_AreTheServersRule_InOrder()
    {
        Assert.Equal(Enum.GetNames<NightSkipRule>(), NightSkipChoice.Steps);
        Assert.Equal(new GameRules().NightSkip.ToString(), NightSkipChoice.Steps[NightSkipChoice.DefaultStep]);
    }

    /// <summary>The question is the two-button prompt every device can answer; without it the player lies down as before.</summary>
    [Fact]
    public void ABedAndABunk_AskTheQuestion()
    {
        string stations = Script("PlayerController.Stations.cs");
        Assert.Contains("OfferRest(tankHit, onShip: false);", stations);
        Assert.Contains("OfferRest(quarters, quartersOnShip);", stations);
        Assert.DoesNotContain("TryLieDown(", stations);

        string rest = Script("PlayerController.Rest.cs");
        Assert.Matches(new Regex(@"NightSkipChoice\.Offered\(Game\.Rules\)[\s\S]{0,120}TryOfferPair\([\s\S]{0,700}untilMorning: true\)\)\)\s+\{\s+TryLieDown\(cell, onShip, untilMorning: false\);",
            RegexOptions.None, TimeSpan.FromSeconds(2)), rest);
        Assert.Contains("SendLieDown(cell.x, cell.y, cell.z, untilMorning)", rest);
    }

    [Fact]
    public void TheRule_StandsInBothMenus()
    {
        string live = Script("CraftingTechShipUI.Character.cs");
        Assert.Contains("if (!NightSkipChoice.Known(rules))", live);
        Assert.Contains("SendSetWorldRules(nightSkip: v)", live);

        Assert.Contains("L5(\"ui.worldopt.night\"), () => opt.NightSkip, v => opt.NightSkip = v)", Script("UiWorldOptions.cs"));
        string options = Script("WorldCreationOptions.cs");
        Assert.Contains("NightSkip = other.NightSkip;", options);
        Assert.Contains("if (NightSkip != NightSkipChoice.DefaultStep) Arg(\"night-skip\", NightSkipChoice.Steps[NightSkip]);", options);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryText_IsThere_WithItsPlaceholders(string locale)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", locale + ".json")))!;
        Assert.All(Enumerable.Range(0, NightSkipChoice.Steps.Length), i => Assert.NotEmpty(texts[NightSkipChoice.LabelPrefix + i]));
        Assert.All(new[] { "ui.worldopt.night", "ui.worldopt.night.hint", "ui.rest.choice_title", "ui.rest.choice_sleep",
            "srv.sleep.morning", "srv.sleep.still_day", "srv.sleep.no_night" }, k => Assert.NotEmpty(texts[k]));
        Assert.Contains("{key:Interact}", texts["ui.rest.choice_rest"]);
        Assert.Contains("{0}", texts["srv.sleep.waiting"]);
        Assert.Contains("{1}", texts["srv.sleep.waiting"]);
        Assert.Contains("{0}", texts["srv.sleep.soon"]);
        Assert.Contains("{0}", texts["srv.sleep.skipped"]);
        Assert.Contains(texts["ui.rest.choice_sleep"], texts["ui.worldopt.night.hint"]); // the hint names the button in its own words
    }
}
