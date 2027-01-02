// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>What stands on the pinned card (#4870): the player's own pin first, else the parts of the guided path's current
/// target — with the shipped recipes.</summary>
[Trait("Suite", "ClientCore")]
public sealed class PinTargetsTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly Localizer En = Content.CreateLocalizer(GameLocale.English);

    private static readonly string[] NoBlueprints = System.Array.Empty<string>();

    private static CraftGateInput Holding(string[] blueprints, params (string Item, int Count)[] items)
        => new(Content, false, new HashSet<string>(blueprints), items.Select(i => new NetItemStack { Item = i.Item, Count = i.Count }).ToArray(),
            null, null, false, 0, 0, null!, null!);

    private static GuidedPathState Path(params (string Target, int Count)[] targets) => new()
    {
        Available = true,
        Guided = true,
        Orders = new[]
        {
            new NetPathOrder(), // the step on the objective line needs nothing built
            new NetPathOrder { Targets = targets.Select(t => t.Target).ToArray(), Counts = targets.Select(t => t.Count).ToArray() },
        },
    };

    private static PinCard? Card(GuidedPathState? path, CraftGateInput gate, string pin = "", bool parts = true, int knowledge = 0)
        => PinTargets.Resolve(pin, path, parts, knowledge, gate);

    private static (string Item, int Count)[] CostOf(string module)
        => Content.GetShipModule(module)!.BuildCost.Select(c => (c.Item, c.Count)).ToArray();

    [Fact]
    public void ThePlayersOwnPin_AlwaysWins_AndReadsAsItAlwaysDid()
    {
        var gate = Holding(new[] { "titanium_drill" }, ("titanium_plate", 6), ("cable", 1));
        foreach (var path in new[] { null, Path(("module:radar_array", 1)) })
        {
            var card = Card(path, gate, pin: "titanium_drill")!;
            Assert.True(card.Own);
            Assert.Equal(("PINNED RECIPE", "Titanium Drill"), (card.Header(En), card.Title(En)));
            string plate = En.Get("item.titanium_plate.name"), cable = En.Get("item.cable.name"), cell = En.Get("item.energy_cell_1.name"), iron = En.Get("item.iron_plate.name");
            Assert.Equal($"<color=#00ff00>{plate}  6/4</color>\n{cable}  1/4\n{cell}  0/2\n{iron}  0/4", card.Body(En, "#00ff00"));
        }

        var full = Card(null, Holding(NoBlueprints, ("titanium_plate", 4), ("cable", 4), ("energy_cell_1", 2), ("iron_plate", 4)), pin: "titanium_drill")!;
        Assert.EndsWith("\n" + En.Get("ui.hud.pinned_ready"), full.Body(En, "#0"));
    }

    [Fact]
    public void WithoutAPin_ThePartsOfTheCurrentTarget_ComeByThemselves()
    {
        var gate = Holding(new[] { "titanium_drill" }, ("iron_plate", 4), ("cable", 1));
        var card = Card(Path(("craft:titanium_drill", 1)), gate)!;

        Assert.False(card.Own);
        Assert.Equal((PathTargetKind.Craft, "titanium_drill", false), (card.Kind, card.Key, card.Ready));
        Assert.Equal("Titanium Drill", card.Title(En));
        Assert.DoesNotContain(card.Lines, l => l.LabelKey == "item.iron_plate.name"); // complete: folded away
        Assert.Contains(new PinLine("item.cable.name", 1, 6), card.Lines); // four, and one in each of the two energy cells
        Assert.Contains(new PinLine("item.titanium_plate.name", 0, 4), card.Lines);
        Assert.Contains(new PinLine("item.titanium_ore.name", 0, 8), card.Collect);
        string[] lines = card.Body(En, "#0").Split('\n');
        Assert.StartsWith("Collect: ", lines[^1]);
        Assert.DoesNotContain(lines, l => l.Contains("{", System.StringComparison.Ordinal));
        Assert.Single(card.Lines, l => l.LabelKey == "item.copper_wire.name"); // a part of a part, in making order before it
        Assert.True(card.Lines.FindIndex(l => l.LabelKey == "item.copper_wire.name") < card.Lines.FindIndex(l => l.LabelKey == "item.cable.name"));
    }

    [Fact]
    public void WhenEverythingIsThere_TheCardSaysWhatToDo()
    {
        var module = Card(Path(("module:radar_array", 1)), Holding(new[] { "radar_array" }, CostOf("radar_array")))!;
        Assert.True(module.Ready);
        Assert.Equal((En.Get("module.radar_array.name"), En.Get("ui.hud.pin_ready_build")), (module.Title(En), module.Body(En, "#0")));

        var shipCost = Content.GetShip("star_dart")!.CraftCost.Select(c => (c.Item, c.Count)).ToArray();
        var ship = Card(Path(("ship:star_dart", 1)), Holding(new[] { "ship_star_dart" }, shipCost))!; // a ship is built, not fitted into one
        Assert.Equal((En.Get("ship.star_dart.name"), En.Get("ui.hud.pin_ready_ship")), (ship.Title(En), ship.Body(En, "#0")));

        var drill = Card(Path(("craft:titanium_drill", 1)), Holding(new[] { "titanium_drill" }, ("titanium_plate", 4), ("cable", 4), ("energy_cell_1", 2), ("iron_plate", 4)))!;
        Assert.Equal(En.Get("ui.hud.pinned_ready"), drill.Body(En, "#0"));

        var research = Card(Path(("research:titanium_drill", 1)), Holding(NoBlueprints, ("data_fragment", 2), ("iron_plate", 10)), knowledge: 15)!;
        Assert.Equal(("Blueprint: Titanium Drill", En.Get("ui.hud.pin_ready_research")), (research.Title(En), research.Body(En, "#0")));
    }

    /// <summary>Outside the server sends no hold, but it counts it: parts that lie in the ship are not asked for again. What can
    /// be made on the spot is another question, so the card then sends the player aboard, and their own pin keeps the live list.</summary>
    [Fact]
    public void OnFoot_ThePathCountsTheHold_ThePlayersOwnPinDoesNot()
    {
        var hold = CostOf("radar_array").Select(c => new NetItemStack { Item = c.Item, Count = c.Count }).ToArray();
        var outside = Holding(new[] { "radar_array", "titanium_drill" });
        var path = Path(("module:radar_array", 1));

        Assert.NotEmpty(Card(path, outside)!.Lines);
        var card = PinTargets.Resolve(null, path, true, 0, outside, hold)!;
        Assert.True(card.Ready);
        Assert.Equal(En.Get("ui.cargo.not_aboard"), card.Body(En, "#0"));

        var lessOne = hold.Skip(1).ToArray();
        Assert.Equal("item." + hold[0].Item + ".name", PinTargets.Resolve(null, path, true, 0, outside, lessOne)!.Lines[^1].LabelKey);

        var aboard = Holding(new[] { "radar_array" }, CostOf("radar_array"));
        Assert.Equal(En.Get("ui.hud.pin_ready_build"), PinTargets.Resolve(null, path, true, 0, aboard, hold)!.Body(En, "#0"));

        var plates = new[] { new NetItemStack { Item = "titanium_plate", Count = 4 } };
        Assert.Equal(0, PinTargets.Resolve("titanium_drill", path, true, 0, outside, plates)!.Lines.Single(l => l.LabelKey == "item.titanium_plate.name").Have);
    }

    /// <summary>The radar behind its blueprint: first the research, with the knowledge and the blueprints before it.</summary>
    [Fact]
    public void ATargetBehindABlueprint_IsThatBlueprintFirst()
    {
        var card = Card(Path(("module:radar_array", 1)), Holding(NoBlueprints), knowledge: 3)!;
        Assert.Equal((PathTargetKind.Research, "radar_array"), (card.Kind, card.Key));

        var tank = Card(Path(("research:heal_tank", 1)), Holding(NoBlueprints), knowledge: 5)!;
        Assert.Equal(new PinLine("blueprint.field_medkit.name", 0, 0), tank.Lines[0]);
        Assert.Equal(new PinLine("ui.scan.knowledge", 5, 30), tank.Lines[1]);
        Assert.StartsWith("Blueprint: " + En.Get("blueprint.field_medkit.name") + "\n" + En.Get("ui.scan.knowledge") + "  5/30\n", tank.Body(En, "#0"));

        var known = Card(Path(("research:heal_tank", 1)), Holding(new[] { "field_medkit" }), knowledge: 30)!;
        Assert.DoesNotContain(known.Lines, l => l.Need == 0 || l.LabelKey == "ui.scan.knowledge");
        Assert.Null(Card(Path(("research:heal_tank", 1)), Holding(new[] { "heal_tank" }))); // known already
    }

    /// <summary>#4908: the station a part is made at is a part itself while the player never had one: "Forge 0/1" stands first.
    /// With one in the bag, or made before, only the way to it is missing.</summary>
    [Fact]
    public void AStationThatIsMissing_StandsFirst_AndOneThatIsFarAwayIsNamedAtTheEnd()
    {
        (string, int) ore = ("titanium_ore", 2);
        var path = Path(("craft:titanium_plate", 1));
        path.StationsTold = true;

        var without = Card(path, Near(_ => false, ore))!;
        Assert.Equal(new PinLine("block.forge.name", 0, 1), without.Lines[0]);
        Assert.False(without.Ready);

        string far = CraftStationText.NeedStation("refinery", En.Get("block.forge.name"), aboard: false, key => En.Get(key));
        Assert.Contains(En.Get("module.refinery.name"), far, System.StringComparison.Ordinal); // the ship's module would do as well
        var carried = Card(path, Near(_ => false, ore, ("forge", 1)))!;
        Assert.DoesNotContain(carried.Lines, l => l.LabelKey == "block.forge.name");
        Assert.False(carried.Ready);
        Assert.Equal(far, carried.Body(En, "#0"));

        path.Stations = new[] { "refinery" }; // made once: it stands somewhere
        Assert.Equal(far, Card(path, Near(_ => false, ore))!.Body(En, "#0"));

        Assert.True(Card(path, Near(_ => true, ore))!.Ready); // beside it
        path.StationsTold = false; // an older server does not say what was made: never "0/1" for a forge that may stand there
        path.Stations = System.Array.Empty<string>();
        Assert.Equal(far, Card(path, Near(_ => false, ore))!.Body(En, "#0"));
        Assert.True(Card(path, Holding(NoBlueprints, ore))!.Ready); // a host that does not know what is in reach
    }

    [Fact]
    public void TheOwnPin_ListsItsIngredientsOnly_AndTheHudSaysWhatIsInReach()
    {
        var own = Card(null, Near(_ => false, ("titanium_ore", 2)), pin: "titanium_plate")!;
        Assert.DoesNotContain(own.Lines, l => l.LabelKey == "block.forge.name");
        string script = NextGoalClientTests.Script("HudPinnedRecipe.cs");
        Assert.Contains("_game.Aboard, 0, 0, null, _stationInReach)", script);
        Assert.Contains("unlocked.Count, StationsNow(), loc)", script);
    }

    private static CraftGateInput Near(System.Func<CraftingStation, bool> inReach, params (string Item, int Count)[] items)
        => new(Content, false, new HashSet<string>(), items.Select(i => new NetItemStack { Item = i.Item, Count = i.Count }).ToArray(),
            null, null, false, 0, 0, null!, inReach);

    /// <summary>The message counts runs of a recipe, the planner pieces: three runs of two wires are six wires and three ore.</summary>
    [Fact]
    public void RunsOfARecipe_AreCountedInPieces()
    {
        var card = Card(Path(("craft:copper_wire", 3)), Holding(NoBlueprints))!;
        Assert.Equal(6, card.Count);
        Assert.EndsWith("×6", card.Title(En));
        Assert.Equal(new[] { new PinLine("item.copper_ore.name", 0, 3) }, card.Collect);
    }

    /// <summary>The count of an item is what is still missing, so what the player holds is not taken off a second time.</summary>
    [Fact]
    public void SomethingFound_IsToBeCollected()
    {
        var card = Card(Path(("item:titanium_ore", 5)), Holding(NoBlueprints, ("titanium_ore", 2)))!;
        Assert.False(card.Ready);
        Assert.Equal(new[] { new PinLine("item.titanium_ore.name", 0, 5) }, card.Collect);
    }

    [Fact]
    public void ALongList_EndsWithAndNMore()
    {
        var card = new PinCard();
        for (int i = 1; i <= PinTargets.MaxLines + 3; i++)
        {
            card.Lines.Add(new PinLine("item.cable.name", 0, i));
            card.Collect.Add(new PinLine("item.iron_ore.name", 0, i));
        }

        string[] lines = card.Body(En, "#0").Split('\n');
        Assert.Equal(PinTargets.MaxLines + 1, lines.Length); // the lines with their "more", and one line of materials
        Assert.Equal(En.Get("ui.tech.and_more").Replace("{n}", "4"), lines[PinTargets.MaxLines - 1]);
        Assert.EndsWith(", " + En.Get("ui.tech.and_more").Replace("{n}", "3"), lines[^1]);
    }

    [Fact]
    public void NoCard_ForFreePlayers_OlderServers_MutedHints_AndWordsOfANewerServer()
    {
        var gate = Holding(new[] { "titanium_drill", "radar_array" });
        var path = Path(("craft:titanium_drill", 1));
        Assert.NotNull(Card(path, gate));
        Assert.Null(Card(path, gate, parts: false));
        Assert.Null(Card(null, gate));
        path.Guided = false;
        Assert.Null(Card(path, gate));
        Assert.Null(Card(Path(), gate));

        // What this client does not know is passed over; the next target counts. So is a pin of a recipe that is gone.
        var mixed = Path(("dance:waltz", 1), ("craft:no_such_recipe", 1), ("module:no_such_module", 1), ("research:nothing", 1), ("module:radar_array", 1));
        Assert.Equal("radar_array", Card(mixed, gate, pin: "no_such_recipe")!.Key);
    }
}
