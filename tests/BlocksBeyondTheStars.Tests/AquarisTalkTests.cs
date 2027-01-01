// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4925 and #4927: the talks with the woken Grand Technician in the order a player meets them — it orders a Language Memory
/// (VEGA notes the plan, free for everybody), takes exactly one, says what it is called to each player in a talk of their own
/// with a present, answers questions, gives the parts of a second memory back — and sells its plans, every one every day, to
/// whoever it told its name. Before that no text a player reads has the word or the name.
/// </summary>
public sealed class AquarisTalkTests : IDisposable
{
    private const string Memory = AquarisSystem.MemoryItem;
    private const string Fluid = AquarisSystem.FluidItem;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly Localizer English = Content.CreateLocalizer(GameLocale.English);

    /// <summary>Three times the value of a plan's data fragments, rounded like every worked-out price (ECONOMY.md).</summary>
    private static readonly (string Plan, int Price)[] Plans =
    {
        ("aquaris_drill", 1550), ("aquaris_ring", 1550), ("aquaris_triangle", 1550), ("aquaris_pump", 1000), ("aquaris_scanner", 1000), ("aquaris_armor", 2050),
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_aquaris_talk_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private static string T(string key) => English.Get(key);

    /// <summary>A world on which one is awake, up in the open air.</summary>
    private SvGameServer World(string name, out RecordingTransport t, bool speaks = false, string story = "")
    {
        t = new RecordingTransport();
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = CivilizationTestWorlds.Config(name, "meadowlands");
        config.Rules.StoryId = story;
        var server = new SvGameServer(config, Content, t, repo);
        server.Start();
        server.Metadata.AquarisAwake.Add(new AquarisRecord { LocationId = server.World.LocationId, X = 100.5f, Y = 200f, Z = 100.5f, Speaks = speaks });
        server.TickAquarisForTest();
        Assert.Single(server.AquarisFiguresForTest);
        return server;
    }

    private static PlayerSession Guest(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }

        p.State.AboardShip = false;
        p.State.Position = new Vector3f(102.5f, 200f, 100.5f);
        p.State.KnowledgePoints = 10;
        return p;
    }

    private static NpcDialogState Talk(SvGameServer server, RecordingTransport t, PlayerSession p)
    {
        server.TalkToNpcForTest(p.State.PlayerId, server.AquarisFiguresForTest[0].Id);
        return t.To<NpcDialogState>(p)[^1];
    }

    private static NpcDialogState Say(SvGameServer server, RecordingTransport t, PlayerSession p, string choiceKey)
    {
        var shown = t.To<NpcDialogState>(p)[^1];
        int index = Array.IndexOf(shown.Choices, T(choiceKey));
        Assert.True(index >= 0, $"{choiceKey} is not among: {string.Join(" | ", shown.Choices)}");
        server.ChooseDialogForTest(p.State.PlayerId, index);
        return t.To<NpcDialogState>(p)[^1];
    }

    private static string Then(string answer, string next) => T(answer) + "\n\n" + T(next);

    private static void Naming(SvGameServer server, RecordingTransport t, PlayerSession p)
    {
        Talk(server, t, p);
        Say(server, t, p, "dlg.aquaris_name.c_hello");
        Say(server, t, p, "dlg.aquaris_name.c_self");
        Say(server, t, p, "dlg.aquaris_name.c_you");
        Say(server, t, p, "dlg.aquaris_name.c_thanks");
    }

    // ---------------------------------------------------------------- the order

    [Theory]
    [InlineData("")]
    [InlineData("none")]
    public void TheWholeWay_FromHummingToItsName_WithEveryStorySetting(string story)
    {
        var server = World("way" + story, out var t, story: story);
        var ada = Guest(server, "Ada");

        // It hums; the first answer brings the order, and the plan is a present of every player's own.
        var panel = Talk(server, t, ada);
        Assert.Equal(("Grand Technicians", T("dlg.aquaris_hum.prompt")), (panel.Name, panel.Text));
        Assert.Equal(new[] { T("dlg.aquaris_hum.c_wave"), T("dlg.aquaris_hum.c_hum"), T("dlg.aquaris_hum.c_bye") }, panel.Choices);
        Assert.Equal(Then("dlg.aquaris_hum.r_wave", "dlg.aquaris_hum.order"), Say(server, t, ada, "dlg.aquaris_hum.c_wave").Text);
        Assert.Contains(Memory, ada.State.UnlockedBlueprints);
        Assert.True(Say(server, t, ada, "dlg.aquaris_hum.c_what").End);

        // Now it waits. Nothing to hand over yet, so it says what it needs.
        panel = Talk(server, t, ada);
        Assert.Equal(T("dlg.aquaris_wait.prompt"), panel.Text);
        Assert.Equal(new[] { T("dlg.aquaris_hum.c_what"), T("dlg.aquaris_wait.c_hum"), T("dlg.aquaris_hum.c_bye") }, panel.Choices);
        ada.State.Inventory.Add(Memory, 1, 4);
        panel = Talk(server, t, ada);
        Assert.Equal(new[] { T("dlg.aquaris_wait.c_give"), T("dlg.aquaris_wait.c_hum"), T("dlg.aquaris_hum.c_bye") }, panel.Choices);
        NoWordSoFar(server, t, ada);

        // One memory, and the same talk runs on into the questions.
        panel = Say(server, t, ada, "dlg.aquaris_wait.c_give");
        Assert.Equal(Then("dlg.aquaris_wait.r_give", "dlg.aquaris_name.ask"), panel.Text);
        Assert.Equal(0, ada.State.Inventory.CountOf(Memory));
        Assert.Contains(T("srv.technician.memory_given"), t.TextsTo(ada));
        NoWordSoFar(server, t, ada);
        Assert.Equal(Then("dlg.aquaris_name.r_gt", "dlg.aquaris_name.other"), Say(server, t, ada, "dlg.aquaris_name.c_gt").Text);
        Assert.Equal(Then("dlg.aquaris_name.r_self", "dlg.aquaris_name.vega"), Say(server, t, ada, "dlg.aquaris_name.c_self").Text);
        Assert.Equal(0, ada.State.Inventory.CountOf(Fluid));
        panel = Say(server, t, ada, "dlg.aquaris_name.c_you");
        server.TickForTest(0.1);
        Assert.Equal(Then("dlg.aquaris_name.r_you", "dlg.aquaris_name.present"), panel.Text);

        // The present, its name over its head and on the map, and a second page in the Codex — the first stays as it was.
        Assert.Equal(SvGameServer.AquarisPresentFluid, ada.State.Inventory.CountOf(Fluid));
        Assert.Contains(SvGameServer.AquarisPresentBlueprint, ada.State.UnlockedBlueprints);
        Assert.Equal(AquarisSystem.NameKey, t.To<NpcList>(ada)[^1].Npcs.Single(n => n.Look == AquarisSystem.Look).NameKey);
        Assert.Contains(server.PlanetPoisForTest(ada.State.PlayerId), poi => poi.Name == "The Watch");
        Assert.Equal("The Aquaris", ada.State.ScannedNames["civ:grosstechniker:aquaris"]);
        Assert.DoesNotContain("civ:grosstechniker", ada.State.Scanned);
        Assert.True(Say(server, t, ada, "dlg.aquaris_name.c_thanks").End);

        // From now on it is the trader's talk, and no second present.
        panel = Talk(server, t, ada);
        Assert.Equal("The Watch", panel.Name);
        Assert.Contains(panel.Text, new[] { "prompt", "prompt2", "prompt3", "prompt4" }.Select(k => T("dlg.aquaris_talk." + k)));
        Assert.Equal(SvGameServer.AquarisPresentFluid, ada.State.Inventory.CountOf(Fluid));
    }

    /// <summary>Everything the player was sent to read so far: no word and no name.</summary>
    private static void NoWordSoFar(SvGameServer server, RecordingTransport t, PlayerSession p)
    {
        var read = new List<string>();
        read.AddRange(t.To<NpcDialogState>(p).SelectMany(d => d.Choices.Append(d.Text).Append(d.Name)));
        read.AddRange(t.To<NpcGreeting>(p).SelectMany(g => new[] { g.Name, g.Text }));
        read.AddRange(t.TextsTo(p));
        read.AddRange(t.To<NpcList>(p).SelectMany(l => l.Npcs).SelectMany(n => new[] { n.Name, n.NameKey.Length > 0 ? T(n.NameKey) : string.Empty }));
        read.AddRange(server.PlanetPoisForTest(p.State.PlayerId).Select(poi => poi.Name));
        read.AddRange(p.State.ScannedNames.Values);
        Assert.NotEmpty(read);
        Assert.DoesNotContain(read, x => x.Contains("Aquari", StringComparison.OrdinalIgnoreCase) || x.Contains("The Watch", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EveryPlayerGetsThePlanFree_WhileItCannotSpeak()
    {
        var server = World("plans", out var t);
        foreach (string name in new[] { "Ada", "Bea" })
        {
            var p = Guest(server, name);
            Assert.DoesNotContain(Memory, p.State.UnlockedBlueprints);
            Talk(server, t, p);
            Say(server, t, p, "dlg.aquaris_hum.c_hum");
            Assert.Contains(Memory, p.State.UnlockedBlueprints);
            Assert.Equal(10, p.State.KnowledgePoints); // noted, not researched
        }
    }

    [Fact]
    public void SomebodyWithAMemoryFromAFriend_CanGiveItInTheVeryFirstTalk()
    {
        var server = World("friend", out var t);
        var p = Guest(server, "Ada");
        p.State.Inventory.Add(Memory, 1, 4);
        Talk(server, t, p);
        Assert.Equal(Then("dlg.aquaris_wait.r_give", "dlg.aquaris_name.ask"), Say(server, t, p, "dlg.aquaris_wait.c_give").Text);
        Assert.True(Assert.Single(server.Metadata.AquarisAwake).Speaks);
    }

    /// <summary>A client of an older release has no text for the key of its name and would show the raw key: it is sent the name
    /// as text. A client of this release keeps the key and shows it in its own language.</summary>
    [Theory]
    [InlineData(true, "", AquarisSystem.NameKey)]
    [InlineData(false, "The Watch", AquarisSystem.UnnamedKey)]
    public void AnOlderClient_GetsItsNameAsText_AndANewOneTheKey(bool newest, string name, string key)
    {
        var server = World("client" + newest, out var t, speaks: true);
        var p = Guest(server, "Ada");
        if (!newest)
        {
            p.ClientFeatures.Remove(ClientFeatures.Goals2);
        }

        NetNpc Seen()
        {
            server.TickForTest(0.1);
            return t.To<NpcList>(p)[^1].Npcs.Single(n => n.Look == AquarisSystem.Look);
        }

        var before = Seen();
        Assert.Equal((string.Empty, AquarisSystem.UnnamedKey), (before.Name, before.NameKey)); // both know this text
        Naming(server, t, p);
        var after = Seen();
        Assert.Equal((name, key), (after.Name, after.NameKey));
    }

    // ---------------------------------------------------------------- two players

    [Fact]
    public void TwoHandItOverAtOnce_ExactlyOneIsTaken_AndBothHearItsName()
    {
        var server = World("both", out var t);
        var ada = Guest(server, "Ada");
        var bea = Guest(server, "Bea");
        foreach (var p in new[] { ada, bea })
        {
            p.State.UnlockedBlueprints.Add(Memory);
            p.State.Inventory.Add(Memory, 1, 4);
            Talk(server, t, p);
        }

        Say(server, t, ada, "dlg.aquaris_wait.c_give");
        var late = Say(server, t, bea, "dlg.aquaris_wait.c_give");
        Assert.Equal((0, 1), (ada.State.Inventory.CountOf(Memory), bea.State.Inventory.CountOf(Memory)));
        Assert.Equal(ada.State.PlayerId, Assert.Single(server.Metadata.AquarisAwake).MemoryBy);
        Assert.Equal(Then("dlg.aquaris_wait.r_late", "dlg.aquaris_name.prompt"), late.Text);
        Assert.DoesNotContain(T("srv.technician.memory_given"), t.TextsTo(bea));

        // Ada hears the name first. For Bea it stays nameless until her own talk, which goes on where it was.
        Say(server, t, ada, "dlg.aquaris_name.c_self");
        Say(server, t, ada, "dlg.aquaris_name.c_you");
        Assert.Contains(AquarisSystem.NamedMilestone, ada.State.Milestones);
        server.TickForTest(0.1);
        Assert.Equal(AquarisSystem.UnnamedKey, t.To<NpcList>(bea)[^1].Npcs.Single(n => n.Look == AquarisSystem.Look).NameKey);
        Assert.DoesNotContain(server.PlanetPoisForTest(bea.State.PlayerId), poi => poi.Name == "The Watch");
        Say(server, t, bea, "dlg.aquaris_name.c_talk");
        Say(server, t, bea, "dlg.aquaris_name.c_self");
        Say(server, t, bea, "dlg.aquaris_name.c_you");
        Assert.Equal(SvGameServer.AquarisPresentFluid, bea.State.Inventory.CountOf(Fluid));
        Say(server, t, bea, "dlg.aquaris_name.c_thanks");

        // The second memory goes back into exactly its parts.
        Talk(server, t, bea);
        var before = bea.State.Inventory.CountOf(Fluid);
        Say(server, t, bea, "dlg.aquaris_talk.c_return");
        Assert.Equal(0, bea.State.Inventory.CountOf(Memory));
        foreach (var part in Content.GetRecipe(Memory)!.Inputs)
        {
            Assert.Equal(part.Count + (part.Item == Fluid ? before : 0), bea.State.Inventory.CountOf(part.Item));
        }

        Assert.DoesNotContain(T("dlg.aquaris_talk.c_return"), Talk(server, t, bea).Choices);
    }

    [Fact]
    public void SomebodyWhoComesLater_HasTheirOwnNaming_Once_AndMayPutItOff()
    {
        var server = World("late", out var t, speaks: true);
        var p = Guest(server, "Cid");
        Assert.Equal(T("dlg.aquaris_name.prompt"), Talk(server, t, p).Text);
        Assert.True(Say(server, t, p, "dlg.aquaris_name.c_later").End);
        NoWordSoFar(server, t, p);
        Assert.Equal(T("dlg.aquaris_name.prompt"), Talk(server, t, p).Text); // it starts again
        Naming(server, t, p);
        Assert.Equal(SvGameServer.AquarisPresentFluid, p.State.Inventory.CountOf(Fluid));
        Assert.DoesNotContain(Memory, p.State.UnlockedBlueprints); // nobody needs another one
        Talk(server, t, p);
        Assert.Equal("The Watch", t.To<NpcDialogState>(p)[^1].Name);
        Assert.Equal(SvGameServer.AquarisPresentFluid, p.State.Inventory.CountOf(Fluid));
    }

    [Fact]
    public void ItAnswersEightQuestions_AsOftenAsYouLike_InALoop()
    {
        var server = World("questions", out var t, speaks: true);
        var p = Guest(server, "Ada");
        Naming(server, t, p);
        Talk(server, t, p);
        Say(server, t, p, "dlg.aquaris_talk.c_ask");
        var pages = new[] { new[] { "here", "built", "where" }, new[] { "fluid", "float", "slept" }, new[] { "others", "stones" } };
        for (int page = 0; page < pages.Length; page++)
        {
            foreach (string q in pages[page].Concat(pages[page].Take(1)))
            {
                var panel = Say(server, t, p, "dlg.aquaris_talk.c_" + q);
                Assert.Equal(Then("dlg.aquaris_talk.r_" + q, "dlg.aquaris_talk.ask"), panel.Text);
                Assert.InRange(panel.Choices.Length, 2, 4); // the panel shows four at most
            }

            if (page < pages.Length - 1)
            {
                Say(server, t, p, "dlg.aquaris_talk.c_more");
            }
        }

        Assert.True(Say(server, t, p, "dlg.aquaris_talk.c_bye").End);
    }

    // ---------------------------------------------------------------- its plans

    [Fact]
    public void ItsPlans_AreAllThereEveryDay_InTheNormalTradeWindow_AndNothingElse()
    {
        var server = World("shop", out var t, speaks: true);
        var p = Guest(server, "Ada");
        Naming(server, t, p);
        server.SetCreditsForTest(p.State.PlayerId, 1550);
        Talk(server, t, p);
        var panel = Say(server, t, p, "dlg.aquaris_talk.c_plans");
        Assert.Equal((true, NpcDialogState.ActionTrade), (panel.End, panel.Action));

        int id = panel.NpcId;
        for (int day = 0; day < 3; day++)
        {
            var quote = server.MarketQuoteForTest(p.State.PlayerId, id);
            Assert.Equal((MarketCounters.AquarisTheme, string.Empty, 0, 0), (quote.Theme, quote.Refusal, quote.Purse, quote.PurseMax));
            Assert.Empty(quote.Offers);
            Assert.Empty(quote.Buys);
            Assert.Equal(Plans, quote.Blueprints.Select(b => (b.Blueprint, b.Price)));
            Assert.Equal(Plans.Select(b => b.Price > 1550 ? "@srv.market.no_credits" : string.Empty), quote.Blueprints.Select(b => b.Refusal));
            server.AdvanceSystemDaysForTest(1);
        }

        var bought = Buy(server, p, id, "aquaris_ring");
        Assert.Equal((true, -1550), (bought.Success, bought.Credits));
        Assert.Contains("aquaris_ring", p.State.UnlockedBlueprints);
        Assert.Equal("@srv.unlock.already", Buy(server, p, id, "aquaris_ring").Reason);
        Assert.Equal("@srv.market.no_credits", Buy(server, p, id, "aquaris_drill").Reason);
        Assert.Equal("@srv.market.not_offered", Buy(server, p, id, "aquaris_light").Reason);
        Assert.Equal("@srv.market.not_offered", Buy(server, p, id, "distru_suit").Reason);
        Assert.Equal(0, server.CreditsForTest(p.State.PlayerId));
        Assert.DoesNotContain("aquaris_drill", p.State.UnlockedBlueprints);
    }

    private static MarketTradeResult Buy(SvGameServer server, PlayerSession p, int vendor, string plan)
        => server.MarketTradeForTest(p.State.PlayerId, new MarketTradeIntent { VendorId = vendor, Blueprint = plan });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeforeItToldAPlayerItsName_ThereIsNoCounter(bool speaks)
    {
        var server = World("closed" + speaks, out _, speaks: speaks);
        var p = Guest(server, "Ada");
        server.SetCreditsForTest(p.State.PlayerId, 9000);
        if (!speaks)
        {
            p.State.Milestones.Add(AquarisSystem.NamedMilestone); // somebody it told on an earlier save, or a forged packet
        }

        int id = server.AquarisFiguresForTest[0].Id;
        var quote = server.MarketQuoteForTest(p.State.PlayerId, id);
        Assert.NotEmpty(quote.Refusal);
        Assert.Empty(quote.Blueprints);
        Assert.NotEqual(MarketCounters.AquarisTheme, quote.Theme);
        Assert.False(Buy(server, p, id, "aquaris_ring").Success);
        Assert.DoesNotContain("aquaris_ring", p.State.UnlockedBlueprints);
        Assert.Equal(9000, server.CreditsForTest(p.State.PlayerId));
    }

    [Fact]
    public void TheCounterIsOutOfReach_FromFarAway()
    {
        var server = World("far", out var t, speaks: true);
        var p = Guest(server, "Ada");
        Naming(server, t, p);
        p.State.Position = new Vector3f(160.5f, 200f, 100.5f);
        Assert.NotEmpty(server.MarketQuoteForTest(p.State.PlayerId, server.AquarisFiguresForTest[0].Id).Refusal);
    }

    // ---------------------------------------------------------------- data and texts

    [Fact]
    public void EveryLineOfItsTalks_IsWritten_InBothLanguages_AndNeverTooLongForThePanel()
    {
        var dialogs = Content.Dialogs.Where(d => d.Character == AquarisSystem.Look).ToList();
        Assert.Equal(new[] { "aquaris_hum", "aquaris_wait", "aquaris_name", "aquaris_talk" }, dialogs.Select(d => d.Key));
        string[] never = { "revive", "wiederbeleb", "dead", "blood", "blut", "switched off", "ausgeschaltet", "endless", "endlos" };
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var texts = Content.CreateLocalizer(locale);
            foreach (var node in dialogs.SelectMany(d => d.Nodes))
            {
                var keys = node.PromptVariants.Append(node.PromptKey).Concat(node.Choices.SelectMany(c => new[] { c.TextKey, c.ResponseKey }));
                foreach (string key in keys)
                {
                    string text = texts.Get(key);
                    Assert.True(text.Length > 0 && text != key && text[0] != '{', $"{locale} has no text for {key}");
                    Assert.All(never, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
                }
            }
        }

        // At most four answers fit into the panel: what hides behind a condition never comes on top of four others.
        Assert.All(dialogs.SelectMany(d => d.Nodes), n => Assert.InRange(n.Choices.Count, 1, 4));
    }

    [Fact]
    public void ResearchersSellAHackingChip_EveryThirdDay_AndOnlyTheyDo()
    {
        var offers = Content.Market.Counters.SelectMany(c => c.Value.Sells.Select(o => (c.Key, Offer: o))).Where(o => o.Offer.Item == "hacking_chip").ToList();
        var (counter, offer) = Assert.Single(offers);
        Assert.Equal(("researchers", 3, 1, true), (counter, offer.Rotation, offer.Stock, offer.Exclusive));
        Assert.True(Content.MarketValues.Of("hacking_chip") > 0);
        Assert.Equal(0, Content.MarketValues.Of(Fluid)); // never for sale
    }
}
