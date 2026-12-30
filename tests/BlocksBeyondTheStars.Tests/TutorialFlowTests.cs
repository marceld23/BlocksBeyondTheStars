// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4837/#4838: nobody is held up in the basic training. Eating and putting gear on step aside after the hint and still count;
/// the berries come before the eating; VEGA's tips wait for the whole survival part; a world or a player without hunger or air
/// gets no lesson about them; the iron ore is marked after two minutes and a toxic plant never; the training points to the job
/// "First Iron", which is no story progress. Every task has a hint of its own, and the skip offer is a button for its step.
/// </summary>
public sealed class TutorialFlowTests : IDisposable
{
    private const string Tutorial = SvGameServer.OfficialTutorialPackId;
    private const string FirstIron = "first_iron";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_tutflow_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            try { repo.Dispose(); } catch { /* best effort */ }
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private (SvGameServer Server, RecordingTransport Transport, PlayerSession Player) World(string world, Action<GameRules>? rules = null, PlayerState? stored = null)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            ViewDistanceChunks = 1,
            MaxPlayers = 6,
            PlaceStarterShip = false,
        };
        rules?.Invoke(config.Rules);
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        _repos.Add(repo);
        if (stored is not null)
        {
            repo.Initialize();
            repo.SavePlayer(stored);
        }

        var transport = new RecordingTransport();
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        server.HandlePayloadForTest(1, NetCodec.Encode(new JoinRequest
        {
            ContentFingerprint = TestJoin.Fingerprint,
            PlayerName = "Kid",
            Features = new[] { ClientFeatures.Packs1, ClientFeatures.Choices1 },
        }));
        return (server, transport, server.Sessions[1]);
    }

    private static void Deliver(SvGameServer server, PlayerSession who, object message)
        => server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));

    private static bool Done(PlayerSession p, string step) => p.State.Milestones.Contains(StoryPackKeys.StepDone(Tutorial, step));

    private static bool Skipped(PlayerSession p, string step) => p.State.Milestones.Contains(StoryPackKeys.StepSkipped(Tutorial, step));

    private static bool Open(PlayerSession p, string step) => p.State.StepProgress.ContainsKey(StoryPackKeys.ProgressKey(Tutorial, step));

    private IEnumerable<StoryStep> Steps => _content.Stories[Tutorial].Chapters.SelectMany(c => c.Steps);

    /// <summary>"I know this" on every step until <paramref name="stop"/> is the task.</summary>
    private static void SkipTo(SvGameServer server, PlayerSession p, string stop)
    {
        for (int i = 0; i < 60; i++)
        {
            string? chip = server.ChipStepForTest(p, Tutorial);
            Assert.NotNull(chip);
            if (chip == stop)
            {
                return;
            }

            Deliver(server, p, new StoryPackIntent { PackId = Tutorial, Action = StoryPackActions.SkipStep, StepId = chip });
            server.TickStoryPacksForTest(p);
        }

        Assert.Fail($"the training never reached {stop}");
    }

    // ---------------- Eating and gear ----------------

    [Fact]
    public void TheBerries_ComeBeforeTheEating_AndEveryStepKeepsItsId()
    {
        var part = _content.Stories[Tutorial].Chapters.Single(c => c.Id == "b2").Steps.Select(s => s.Id).ToList();
        Assert.True(part.IndexOf("b2.3") < part.IndexOf("b2.2"));
        // Saves name these ids; a step that is gone or renamed would be asked again.
        Assert.Equal(new[] { "b2.1", "b2.2", "b2.3", "b2.4", "b2.5", "b2.6", "b2.7", "b2.8" }, part.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(new[] { "b3.1", "b3.2", "b3.3", "b3.4", "b3.5", "b3.6", "b3.7" },
            _content.Stories[Tutorial].Chapters.Single(c => c.Id == "b3").Steps.Select(s => s.Id).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("b2.2", GameEventKeys.EatAny, "berries", "story.tutorial.b2.eat.hint")]
    [InlineData("b3.5", GameEventKeys.GearEquipped, "suit_lamp", "story.tutorial.b3.gear.hint")]
    public void EatingAndGear_StepAsideAfterTheHint_AndStillCount(string step, string evt, string arg, string hint)
    {
        var (server, transport, p) = World("aside_" + step.Replace('.', '_'));
        SkipTo(server, p, step);
        server.TickStoryPacksForTest(p, 175);
        Assert.Equal(step, server.ChipStepForTest(p, Tutorial));

        server.TickStoryPacksForTest(p, 10); // three minutes: the hint, and the training goes on
        server.TickStoryPacksForTest(p);
        Assert.Contains(hint, transport.LineKeys(p));
        string? next = server.ChipStepForTest(p, Tutorial);
        Assert.NotNull(next);
        Assert.NotEqual(step, next);
        Assert.False(Skipped(p, step)); // not failed, not skipped: still open
        Assert.True(Open(p, step));

        server.RaiseGameEventForTest(p, evt, arg);
        Assert.True(Done(p, step));
        Assert.Equal(next, server.ChipStepForTest(p, Tutorial));
    }

    [Fact]
    public void VegasTips_WaitForTheWholeSurvivalPart_NotForTheMeal()
    {
        var (server, _, p) = World("tips");
        foreach (string step in new[] { "b2.2", "b3.1", "b4.1" })
        {
            p.State.Milestones.Add(StoryPackKeys.StepDone(Tutorial, step));
        }

        Assert.False(server.TutorialGateForTest(p, StoryGateNames.OpportunityTips)); // eaten, but the part still runs

        var (other, _, q) = World("tips_hungry");
        SkipTo(other, q, "b2.2");
        other.TickStoryPacksForTest(q, 185); // the meal steps aside
        other.TickStoryPacksForTest(q);
        SkipTo(other, q, "b5.1");
        Assert.False(Done(q, "b2.2") || Skipped(q, "b2.2"));
        Assert.True(other.TutorialGateForTest(q, StoryGateNames.OpportunityTips));
    }

    // ---------------- Worlds without hunger or air ----------------

    [Fact]
    public void InASandbox_FoodAndAirAreNoLessons()
    {
        var (server, transport, p) = World("sandbox", r => r.GameMode = GameMode.Creative);
        SkipTo(server, p, "b3.1");
        Assert.Contains("story.tutorial.b2.bars.start_health", transport.LineKeys(p));
        Assert.DoesNotContain(transport.LineKeys(p), k => k.StartsWith("story.tutorial.b2.eat.", StringComparison.Ordinal)
            || k.StartsWith("story.tutorial.b2.berries.", StringComparison.Ordinal));
        Assert.False(server.WorldPredicateForTest(p, StoryWorldPredicates.Hunger));
        Assert.False(server.WorldPredicateForTest(p, StoryWorldPredicates.Oxygen));
        Assert.False(server.WorldPredicateForTest(p, StoryWorldPredicates.Hazards));
    }

    [Fact]
    public void AnOpenMealInASandboxSave_ClosesAtTheJoin()
    {
        var stored = new PlayerState { PlayerId = "Kid", Name = "Kid" };
        stored.Milestones.Add(StoryLegacy.IntroMilestone);
        stored.Milestones.Add(StoryPackKeys.Migrated(Tutorial));
        stored.Milestones.Add(StoryPackKeys.Started(Tutorial));
        stored.Milestones.Add(StoryPackKeys.ChapterDone(Tutorial, "b1"));
        stored.Milestones.Add(StoryPackKeys.StepDone(Tutorial, "b2.1"));
        stored.StepProgress[StoryPackKeys.ProgressKey(Tutorial, "b2.2")] = 0;
        var (server, transport, p) = World("sandbox_save", r => r.GameMode = GameMode.Creative, stored);

        Assert.True(Skipped(p, "b2.2"));
        Assert.False(Open(p, "b2.2"));
        Assert.Equal("b2.5", server.ChipStepForTest(p, Tutorial));
        Assert.DoesNotContain(transport.LineKeys(p), k => k.StartsWith("story.tutorial.b2.eat.", StringComparison.Ordinal));
    }

    [Fact]
    public void APlayerGivenTheSandboxMode_IsNoLongerAskedToEat()
    {
        var (server, _, p) = World("mode");
        SkipTo(server, p, "b2.2");
        Deliver(server, p, new AdminCommandIntent { Command = "set_mode", TargetPlayer = "Kid", StringArg = "creative" });
        Assert.Equal(PlayerModeOverride.Creative, p.State.ModeOverride);
        Assert.True(Skipped(p, "b2.2"));
        Assert.Equal("b2.5", server.ChipStepForTest(p, Tutorial));
    }

    // ---------------- Markers ----------------

    [Fact]
    public void TheIronOre_IsMarkedAfterTwoMinutes()
    {
        var (server, transport, p) = World("iron_marker");
        SkipTo(server, p, "b3.2");
        var at = p.State.Position;
        server.World.SetBlock(new Vector3i((int)Math.Floor(at.X) + 2, (int)Math.Floor(at.Y), (int)Math.Floor(at.Z)), _content.GetBlock("iron_ore")!.NumericId);
        server.TickStoryPacksForTest(p, 115);
        Assert.Empty(server.StoryMarkersForTest("Kid"));
        server.TickStoryPacksForTest(p, 6);
        Assert.Single(server.StoryMarkersForTest("Kid"));
        Assert.DoesNotContain("story.tutorial.b3.iron.hint", transport.LineKeys(p)); // the marker comes first
    }

    [Fact]
    public void AToxicPlant_IsNoBerryPlant()
    {
        var (server, _, p) = World("toxic");
        var berryPlants = _content.Blocks.Values.Where(b => b.Drops.Any(d => d.Item == "berries") && server.FloraSpeciesForBlock(b.Key) is not null).ToList();
        Assert.NotEmpty(berryPlants);
        var at = p.State.Position;
        server.World.SetBlock(new Vector3i((int)Math.Floor(at.X) + 2, (int)Math.Floor(at.Y), (int)Math.Floor(at.Z)), berryPlants[0].NumericId);

        foreach (var plant in berryPlants)
        {
            server.FloraSpeciesForBlock(plant.Key)!.Toxic = false;
        }

        Assert.True(server.WorldPredicateForTest(p, StoryWorldPredicates.FoodPlantsNear));
        foreach (var plant in berryPlants)
        {
            server.FloraSpeciesForBlock(plant.Key)!.Toxic = true;
        }

        Assert.False(server.WorldPredicateForTest(p, StoryWorldPredicates.FoodPlantsNear));
    }

    // ---------------- First Iron ----------------

    [Fact]
    public void TheTraining_PointsToFirstIron_BeforeTheOre_AndTheJobIsNoStoryProgress()
    {
        const string pointer = "story.tutorial.b3.job.start";
        var (server, transport, p) = World("first_iron");
        SkipTo(server, p, "b3.1");
        Assert.DoesNotContain(pointer, transport.LineKeys(p));
        SkipTo(server, p, "b3.2");
        Assert.Contains(pointer, transport.LineKeys(p));

        server.AcceptMission(p.State.PlayerId, FirstIron);
        Assert.False(server.WorldPredicateForTest(p, StoryWorldPredicates.FirstIronOpen));
        p.State.Missions.Single(m => m.MissionId == FirstIron).ObjectiveProgress[0] = 10;
        int before = server.StorySnapshot.Milestones;
        server.TurnInMission(p.State.PlayerId, FirstIron);
        Assert.Equal(MissionStatus.TurnedIn, p.State.Missions.Single(m => m.MissionId == FirstIron).Status);
        Assert.Equal(before, server.StorySnapshot.Milestones);
    }

    [Fact]
    public void WhoHasTheJobAlready_IsNotSentForIt()
    {
        var (server, transport, p) = World("first_iron_taken");
        server.AcceptMission(p.State.PlayerId, FirstIron);
        SkipTo(server, p, "b3.2");
        Assert.DoesNotContain("story.tutorial.b3.job.start", transport.LineKeys(p));
    }

    // ---------------- Hints ----------------

    /// <summary>The hint comes when the instruction was not enough, so it has to say something else.</summary>
    [Fact]
    public void EveryTask_HasAHintOfItsOwn()
    {
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var loc = _content.CreateLocalizer(locale);
            foreach (var step in Steps.Where(s => s.Kind == StoryStepKinds.Do))
            {
                Assert.True(step.Explain.HintKey.Length > 0, $"step {step.Id} has no hint");
                string hint = loc.Get(step.Explain.HintKey);
                Assert.True(loc.Has(step.Explain.HintKey), step.Explain.HintKey);
                Assert.NotEqual(loc.Get(step.Explain.StartKey), hint);
                Assert.NotEqual(loc.Get(step.Explain.ChipKey), hint);
            }
        }
    }

    // ---------------- The skip offer's button ----------------

    [Fact]
    public void TheSkipOffer_IsAButtonForItsStep_AndSkipsOnlyThat()
    {
        var (server, transport, p) = World("skip_button");
        SkipTo(server, p, "b3.1");
        server.TickStoryPacksForTest(p, 601);
        var offer = Assert.Single(transport.To<ShipAiLine>(p), l => l.LineKey == SvGameServer.StepOfferSkipLine);
        Assert.Equal(2, offer.Choices.Length);
        Assert.True(ShipAiChoices.TryDecode(offer.Choices[0], out string keep, out string keepAction, out _, out _));
        Assert.Equal((SvGameServer.ChoiceKeepTrying, ShipAiChoices.Continue), (keep, keepAction));
        Assert.True(ShipAiChoices.TryDecode(offer.Choices[1], out string label, out string action, out string pack, out string step));
        Assert.Equal((SvGameServer.ChoiceSkipStep, StoryPackActions.SkipStep, Tutorial, "b3.1"), (label, action, pack, step));

        var press = new StoryPackIntent { PackId = pack, Action = action, StepId = step };
        Deliver(server, p, press);
        Assert.True(Skipped(p, "b3.1"));
        Assert.Equal("b3.2", server.ChipStepForTest(p, Tutorial));

        Deliver(server, p, press); // pressed again: the next task stays
        Assert.False(Skipped(p, "b3.2"));
        Assert.Equal("b3.2", server.ChipStepForTest(p, Tutorial));
    }

    [Fact]
    public void ASkipPressedAfterTheStepWasDone_ChangesNothing()
    {
        var (server, _, p) = World("skip_late");
        SkipTo(server, p, "b3.1");
        server.RaiseGameEventForTest(p, GameEventKeys.MineAny, "stone", 3);
        Assert.True(Done(p, "b3.1"));
        Deliver(server, p, new StoryPackIntent { PackId = Tutorial, Action = StoryPackActions.SkipStep, StepId = "b3.1" });
        Assert.False(Skipped(p, "b3.1"));
        Assert.True(Done(p, "b3.1"));
    }

    [Fact]
    public void TheSkipOffersWords_NameTheJournalsPlace_InBothLines()
    {
        var path = new Dictionary<GameLocale, string>
        {
            [GameLocale.English] = "menu ({key:UiMenu}) → “Logbook” → “Journal”",
            [GameLocale.German] = "Menü ({key:UiMenu}) → „Logbuch“ → „Journal“",
        };
        foreach (var (locale, words) in path)
        {
            var loc = _content.CreateLocalizer(locale);
            Assert.Contains(words, loc.Get(SvGameServer.StepOfferSkipLine), StringComparison.Ordinal);
            Assert.Contains(words, loc.Get(SvGameServer.StepOfferSkipNamedLine), StringComparison.Ordinal);
            Assert.True(loc.Has(SvGameServer.ChoiceKeepTrying) && loc.Has(SvGameServer.ChoiceSkipStep));
        }
    }
}
