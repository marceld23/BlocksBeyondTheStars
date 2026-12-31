// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The guided path on the client: VEGA's question and its answer against the real server, the switch in the Journal
/// (#4868), and the "enough knowledge" toast that stays with the path (#4871).</summary>
[Trait("Suite", "ClientCore")]
public sealed class GuidedPathClientTests
{
    private const string Tutorial = "tutorial";
    private const string AskSkip = "story.tutorial.ask_skip", AskPath = "story.tutorial.ask_path";

    private static readonly GameContent Content = TestContent.Shared;

    // ---------------- The question ----------------

    private static ClientServerHarness Asked(List<ShipAiLine> lines, List<GuidedPathState> states)
    {
        var h = new ClientServerHarness(Content);
        h.Client.ShipAiLineReceived += lines.Add;
        h.Client.GuidedPathStateReceived += states.Add;
        h.Client.ShowsChoices = true;
        h.Client.ShowsGuidedPath = true;
        h.Join("Rookie");
        Assert.True(h.PumpUntil(() => lines.Any(l => l.LineKey == AskPath)));
        return h;
    }

    /// <summary>VEGA's panel: the lines wait in its queue in the order they came (the prologue is a scene in the game).</summary>
    private static VegaLineQueue Panel(IEnumerable<ShipAiLine> lines)
    {
        var queue = new VegaLineQueue();
        foreach (var line in lines.Where(l => l.LineKey.Length > 0 && l.Kind != 4))
        {
            queue.Enqueue(new VegaQueuedLine(line.LineKey, false, line.LineKey, line.PackId, VegaChoiceSet.Parse(line.Choices)),
                VegaLineQueue.ClassOf(line.Kind, line.PackId), 0);
        }

        return queue;
    }

    [Fact]
    public void TheSecondQuestion_FollowsTheFirst_AndYesIsTheContinueControl()
    {
        var lines = new List<ShipAiLine>();
        var states = new List<GuidedPathState>();
        using var h = Asked(lines, states);
        var queue = Panel(lines);

        Assert.True(queue.TryDequeue(out var first));
        Assert.Equal(AskSkip, first.Key);
        Assert.True(queue.TryDequeue(out var second)); // "Let's go" only goes on: the next line is the question
        Assert.Equal(AskPath, second.Key);
        var yes = second.Choices.Primary;
        Assert.Equal((StoryPackActions.PathGuided, Tutorial, true, false), (yes.Action, yes.PackId, yes.SendsIntent, yes.DropsPackLines));
        Assert.Equal(StoryPackActions.PathFree, second.Choices.Secondary!.Action);

        h.Client.SendStoryPack(yes.PackId, yes.Action, yes.ChapterId);
        Assert.True(h.PumpUntil(() => states.Count > 0 && states[^1].Chosen));
        Assert.True(states[^1] is { Available: true, Guided: true });
        h.Client.SendStoryPack(Tutorial, StoryPackActions.PathFree);
        Assert.True(h.PumpUntil(() => !states[^1].Guided));
    }

    [Fact]
    public void IKnowTheGame_TakesTheWaitingQuestionAlong_AndMeansFree()
    {
        var lines = new List<ShipAiLine>();
        var states = new List<GuidedPathState>();
        using var h = Asked(lines, states);
        var queue = Panel(lines);
        Assert.True(queue.TryDequeue(out var first));
        var skip = first.Choices.Secondary!;

        h.Client.SendStoryPack(skip.PackId, skip.Action, skip.ChapterId);
        queue.DropPack(skip.PackId);

        Assert.DoesNotContain(queue.Lines, l => l.Key == AskPath);
        Assert.True(h.PumpUntil(() => states.Count > 0 && states[^1] is { Chosen: true, Guided: false }));
    }

    [Fact]
    public void TheQuestion_IsNoAdviceToReadAgain()
    {
        var story = new StoryClientState();
        story.OnShipAiLine(new ShipAiLine { LineKey = AskPath, PackId = Tutorial }, Content);
        Assert.Empty(story.VegaLogKeys);
    }

    // ---------------- The switch in the Journal ----------------

    private static string[] Buttons(GuidedPathState? path, bool parts = true, bool hints = true)
        => JournalPathSwitch.Actions(path, parts, hints).Select(a => a.LabelKey + ">" + a.Action).ToArray();

    [Fact]
    public void TheSwitch_NamesHowItStands_AndTurnsItOver()
    {
        Assert.Empty(Buttons(null)); // an older server
        Assert.Empty(Buttons(new GuidedPathState { Available = false }));

        Assert.Equal(new[] { "ui.journal.path_free>" + StoryPackActions.PathGuided }, Buttons(new GuidedPathState { Available = true }));

        var guided = new GuidedPathState { Available = true, Guided = true };
        string on = "ui.journal.path_guided>" + StoryPackActions.PathFree;
        Assert.Equal(new[] { on, "ui.journal.path_parts_on>" + JournalPathSwitch.PartsAction }, Buttons(guided));
        Assert.Equal(new[] { on, "ui.journal.path_parts_off>" + JournalPathSwitch.PartsAction }, Buttons(guided, parts: false));
        Assert.Equal(new[] { on }, Buttons(guided, hints: false)); // muted: no card, whatever the button says
    }

    /// <summary>Unity's side cannot run here: the two pages, the local button, the card and the toast's filter are read off the
    /// sources.</summary>
    [Fact]
    public void TheMenuAndTheHud_AreWiredToIt()
    {
        string journal = ClientTestPaths.ScriptPartsText("CraftingTechShipUI");
        Assert.Contains("JournalPackPage.IsTutorial(pack) ? AddPathSwitch(pack.Id, y)", journal);
        Assert.Contains("AddPathSwitch(s.StoryId, y)", journal);
        int local = journal.IndexOf("action.Action == JournalPathSwitch.PartsAction", System.StringComparison.Ordinal);
        Assert.True(local > 0 && local < journal.IndexOf("SendStoryPack(packId, action.Action", System.StringComparison.Ordinal));

        string card = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "HudPinnedRecipe.cs"));
        Assert.Contains("settings.VegaHints && settings.PathPartsOnHud", card);
        string game = ClientTestPaths.ScriptPartsText("GameBootstrap");
        Assert.Contains("GuidedMenu.Announces(bp.Key, _story.GuidedPath, Content)", game);
        Assert.Contains("OnInventory(m, MenuOpen, Content, BlueprintAnnounced)", game);
    }

    [Fact]
    public void TheNewWords_AreInEnglishAndGerman()
    {
        var en = Content.CreateLocalizer(Shared.Localization.GameLocale.English);
        var de = Content.CreateLocalizer(Shared.Localization.GameLocale.German);
        foreach (string key in new[]
        {
            "ui.journal.path_guided", "ui.journal.path_free", "ui.journal.path_hint", "ui.journal.path_parts_on", "ui.journal.path_parts_off",
            "ui.hud.path_parts", "ui.hud.path_collect", "ui.hud.pin_ready_build", "ui.hud.pin_ready_ship", "ui.hud.pin_ready_research",
        })
        {
            Assert.True(en.Has(key) && de.Has(key), key);
            Assert.NotEqual(en.Get(key), de.Get(key));
        }
    }

    // ---------------- The toast ----------------

    /// <summary>Which blueprints say "you know enough" when the knowledge jumps far, with the filter of the game.</summary>
    private static string[] Announced(GuidedPathState? path)
    {
        var player = new PlayerClientState();
        bool Filter(BlueprintDefinition bp, ICollection<string> known) => GuidedMenu.Announces(bp.Key, path, Content);
        player.OnInventory(new InventoryUpdate { KnowledgePoints = 0 }, false, Content, Filter);
        player.OnInventory(new InventoryUpdate { KnowledgePoints = 5000 }, false, Content, Filter);
        return player.ResearchAvailable.ToArray();
    }

    [Fact]
    public void OnThePath_OnlyItsOwnBlueprints_AnnounceThemselves()
    {
        string[] today = Announced(null);
        Assert.Equal(PlayerClientState.ResearchToastCap, today.Length);
        Assert.Equal(today, Announced(new GuidedPathState { Available = true })); // a free player: as today

        var guided = new GuidedPathState
        {
            Available = true,
            Guided = true,
            Helpful = new[] { "research:field_medkit" },
            Orders = new[] { new NetPathOrder { Targets = new[] { "module:radar_array" }, Counts = new[] { 1 } } },
        };
        Assert.Equal(new[] { "field_medkit", "radar_array" }, Announced(guided).OrderBy(k => k, System.StringComparer.Ordinal));
    }
}
