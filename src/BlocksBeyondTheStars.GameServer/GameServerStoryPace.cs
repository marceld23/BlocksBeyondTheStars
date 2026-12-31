// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What the story waits for right now (#4832): the beat ahead, its gate, and the score against the one that opens
/// it as well. <paramref name="Settlements"/> is the world's own setting: its texts send nobody to a settlement where none
/// can be.</summary>
internal sealed record StoryWait(StoryBeat Beat, StoryBeatGate Gate, int Score, bool Settlements)
{
    /// <summary>Locale key of the whole sentence (the Journal).</summary>
    public string TextKey => Settlements || Gate.NoSettlementsTextKey.Length == 0 ? Gate.TextKey : Gate.NoSettlementsTextKey;

    /// <summary>Locale key of the few words on the objective line.</summary>
    public string ChipKey => Settlements || Gate.NoSettlementsChipKey.Length == 0 ? Gate.ChipKey : Gate.NoSettlementsChipKey;

    /// <summary>The score at which the story goes on without the drill.</summary>
    public int ScoreNeeded => Gate.OrScore;
}

/// <summary>
/// The world story's pace.
/// <list type="bullet">
/// <item><b>Counting starts with the story</b> (#4830): until some player of the world has started the story track
/// (<see cref="StoryState.Begun"/>), destroyed machines, delivered missions and newly mapped systems add nothing. Fragments and
/// the once-per-save firsts always count: nobody could do them again later.</item>
/// <item><b>Two threshold lists</b> (#4831): a world created with the new pace reads the pack's second list
/// (<see cref="PacedStory"/>), every other world the first.</item>
/// <item><b>The wait before a beat</b> (#4831, <see cref="StoryBeatGate"/>): in a world with the new pace the arc stops before
/// "The Guardian" until somebody has owned a drill of titanium tier, or the score is high enough. It never waits in a world
/// that hands everything out or tells its story densely. <see cref="StoryWaitingFor"/> is the one question to ask; the
/// objective line, the Journal and VEGA's "next step" all read it.</item>
/// <item><b>Half count</b> (#4835): in Hard Survival with the new pace every second destroyed machine counts.</item>
/// <item><b>"Start the story now"</b> (#4832): VEGA mentions the button once to a player who has left the basic training
/// alone for a while.</item>
/// </list>
/// The state lives in <see cref="StoryState"/> (saved with the story's row), <see cref="WorldMetadata.BestDrillTier"/> and the
/// player's milestones.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The player has or had a drill of <see cref="GearRules.BetterDrillTier"/> or better.</summary>
    internal const string BetterDrillKey = "gear:drill:better";

    /// <summary>What <c>world:titanium_plate_carried</c> looks for; a factory's plate is the same item.</summary>
    private const string TitaniumPlateItem = "titanium_plate";

    /// <summary>VEGA's line about the Journal's "Start the story now", and its once-per-player key.</summary>
    internal const string StoryStartHintLine = "vega.hint.story_start_now";
    internal const string StoryStartHintKey = "vega:hint:story_start_now";

    /// <summary>Seconds of the player's own play in which the basic training did not move before VEGA mentions it.</summary>
    internal const double StoryStartHintAfterSeconds = 900.0;

    /// <summary>Seconds of silence from VEGA before a mission that runs beside another one is handed out.</summary>
    internal const double BesideMissionQuietSeconds = 30.0;

    // ---------------------------------------------------------------------------------------------
    // The thresholds.
    // ---------------------------------------------------------------------------------------------

    /// <summary>The pack with the thresholds this world was created with.</summary>
    private StoryDefinition PacedStory(StoryDefinition def) => def.ForPace(NewPacing);

    // ---------------------------------------------------------------------------------------------
    // Counting starts with the story.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Whether repeatable deeds add to the story: one runs, and somebody has started it.</summary>
    private bool StoryCounts => StoryActive && _storyState.Begun;

    /// <summary>A story track has started in this world — remembered for good.</summary>
    private void NoteStoryBegun()
    {
        if (_story is null || _storyState.Begun)
        {
            return;
        }

        _storyState.Begun = true;
        PersistStoryState();
        _log.Info($"Story '{_story.Id}': somebody started it — machines, missions and mapped systems count from now on.");
    }

    /// <summary>A row written before the world remembered it: begun when the arc is past its first beat, or when a saved player
    /// has started the track. Asked once; the row then carries the answer.</summary>
    private bool StoryBegunInOlderSave(StoredStoryState stored)
        => stored.BeatsRevealed > 1
           || _repo.ListPlayerIds().Any(id => _repo.LoadPlayer(id)?.Milestones.Contains(StoryPackKeys.Started(stored.StoryId)) == true);

    /// <summary>Hard Survival with the new pace: the first of two destroyed machines waits for its second.</summary>
    private bool HalvesThisKill()
    {
        if (!HardPacing)
        {
            return false;
        }

        _storyState.HalfKill = !_storyState.HalfKill;
        if (_storyState.HalfKill)
        {
            _storyState.HalvedKills++;
            PersistStoryState();
            BroadcastStoryState();
        }

        return _storyState.HalfKill;
    }

    // ---------------------------------------------------------------------------------------------
    // The wait before a beat.
    // ---------------------------------------------------------------------------------------------

    /// <summary>What the story waits for, with the texts that fit this world, or null while it goes by its score alone.</summary>
    internal StoryWait? StoryWaitingFor()
        => GatedBeatDue() is { WaitsFor: { } gate } beat && StoryWaitsBefore(beat)
            ? new StoryWait(beat, gate, StoryProgressNow(), _meta.Description.Settlements != Frequency.Off)
            : null;

    /// <summary>The next beat when its score is reached and it has a gate, in a world with the new pace.</summary>
    private StoryBeat? GatedBeatDue()
        => NewPacing && _story is not null && _storyState.BeatsRevealed < _story.Beats.Count
           && _story.Beats[_storyState.BeatsRevealed] is { WaitsFor: not null } beat && beat.Threshold <= StoryProgressNow()
            ? beat
            : null;

    /// <summary>Whether the arc holds before this beat although its score is reached.</summary>
    private bool StoryWaitsBefore(StoryBeat beat)
        => NewPacing && beat.WaitsFor is { } gate && StoryProgressNow() < gate.OrScore && _meta.BestDrillTier < gate.DrillTier
           && Rules.StoryDensity != StoryDensity.Dense && !CreativeGrantsActive && !WorldModes.HasHeadStart(CurrentWorldMode());

    /// <summary>1 Hz per player (from <see cref="TickStoryPass"/>): notes a better drill, lets the arc go on when nothing holds it
    /// any more (a drill, another mode, another density), and refreshes the player's Journal when the wait came or went.</summary>
    private void TickStoryPace(PlayerSession s)
    {
        NoteOwnedDrill(s);
        if (GatedBeatDue() is { } beat && !StoryWaitsBefore(beat))
        {
            AdvanceStory();
        }

        bool waits = StoryTrackStarted(s) && StoryWaitingFor() is not null;
        if (waits != s.Story.Help.WaitShown)
        {
            s.Story.Help.WaitShown = waits;
            MarkJournalDirty(s);
        }

        TickStoryStartHint(s);
    }

    /// <summary>Remembers a drill of titanium tier or better in the player's backpack or their active ship's hold — for the
    /// player and for the world, however they got it.</summary>
    private void NoteOwnedDrill(PlayerSession s)
    {
        int best = BestDrillTierIn(s.State.Inventory);
        if (s.Ships.TryGetValue(s.ActiveShipId, out var ship))
        {
            best = Math.Max(best, BestDrillTierIn(ship.Cargo));
        }

        if (best < GearRules.BetterDrillTier)
        {
            return;
        }

        if (s.State.Milestones.Add(BetterDrillKey))
        {
            _repo.SavePlayer(s.State);
        }

        if (best > _meta.BestDrillTier)
        {
            _meta.BestDrillTier = best;
            _repo.SaveMetadata(_meta);
        }
    }

    /// <summary>The highest drill tier in the inventory, 0 without a drill: a pack's gate may ask for more than
    /// <see cref="GearRules.BetterDrillTier"/>, so the world remembers the tier itself.</summary>
    private int BestDrillTierIn(Inventory inventory)
    {
        int best = 0;
        while (GearRules.HoldsDrillOfTier(_content, inventory, best + 1))
        {
            best++;
        }

        return best;
    }

    /// <summary><c>world:better_drill_owned</c>.</summary>
    private bool OwnsOrOwnedBetterDrill(PlayerSession s)
    {
        NoteOwnedDrill(s);
        return s.State.Milestones.Contains(BetterDrillKey);
    }

    /// <summary>The settlement lead while the story waits — the other half of the sentence has a place on this world — or null.</summary>
    private static ResolvedStoryLead? SettlementWhileWaiting(StoryLeadCache cache)
        => cache.Leads.Find(l => l is { Kind: StoryLeadTypes.SettlementHelp, Feasible: true });

    // ---------------------------------------------------------------------------------------------
    // Missions that run beside the others.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Hands out the current chapter's next mission marked <see cref="StoryMission.Beside"/>, in a moment when VEGA has been
    /// quiet, so its briefing does not follow on the heels of another. One the player needs no more is skipped silently.
    /// Returns whether anything changed.</summary>
    private bool StartBesideMission(PlayerSession s, CompiledPack pack, int current)
    {
        if (pack.Missions.Find(m => m.Def.Beside && m.StoryChapterIndex == current && !RunsAsPathOrder(s, m)
                                    && !ChapterRuns(s, m.Chapter) && !ChapterDoneOrSkipped(s, m.Chapter)) is not { } mission
            || _uptime - s.Story.Help.LineAt < BesideMissionQuietSeconds || !MissionStartAllowed(s))
        {
            return false;
        }

        if (EvaluateStoryCondition(mission.FeasibleIf, s))
        {
            BeginMission(s, mission);
        }
        else
        {
            CompleteChapter(s, mission.Chapter, skipped: true, silent: true);
        }

        return true;
    }

    /// <summary>The other running missions' current steps while one of them runs beside: they keep their help and their
    /// evidence although another step is on the chip. Empty otherwise.</summary>
    private List<CompiledStep> StepsBesideTheChip(PlayerSession s, CompiledPack pack, CompiledStep chip)
    {
        var steps = new List<CompiledStep>();
        if (BesideMissionRuns(s, pack))
        {
            foreach (var mission in pack.Missions)
            {
                if (ChapterRuns(s, mission.Chapter) && CurrentStepOf(s, mission) is { } step && step != chip)
                {
                    steps.Add(step);
                }
            }
        }

        return steps;
    }

    private bool BesideMissionRuns(PlayerSession s, CompiledPack pack)
        => pack.Missions.Exists(m => (m.Def.Beside || OutlivesAsPathOrder(s, m)) && ChapterRuns(s, m.Chapter));

    /// <summary>Whether a finished step says its done line: the pack's step on the chip, and while missions run side by side the
    /// current step of each.</summary>
    private bool StepSpeaksWhenDone(PlayerSession s, CompiledStep step)
        => ChipStepOf(s, step.Pack) == step
           || (step.Pack.IsStoryMissions && BesideMissionRuns(s, step.Pack) && MissionOf(step.Chapter) is { } mission && CurrentStepOf(s, mission) == step);

    // ---------------------------------------------------------------------------------------------
    // "Start the story now".
    // ---------------------------------------------------------------------------------------------

    /// <summary>VEGA mentions the Journal's button once to a player whose basic training has not moved for
    /// <see cref="StoryStartHintAfterSeconds"/> of play, in a quiet moment. Only where the button exists. The time is saved with
    /// the player, so short sessions add up.</summary>
    private void TickStoryStartHint(PlayerSession s)
    {
        if (_story?.Start?.EarlyOptIn != true || !s.SupportsPacks || StoryTrackStarted(s)
            || _guidedPathSystem.GuidedFor(s) // #4872: VEGA starts it for them (TickPathStoryStart)
            || s.State.Milestones.Contains(StoryStartHintKey) || TrainingStepOf(s) is not { } step)
        {
            return;
        }

        var help = s.Story.Help;
        ObserveForStoryHelp(s, help);
        s.State.StepProgress.TryGetValue(step.ProgressKey, out int count);
        bool counted = help.TrainingCount is { } before && before != count; // null: the first look in this session
        help.TrainingCount = count;
        if (counted || !string.Equals(step.ProgressKey, s.State.TrainingIdleStep, StringComparison.Ordinal))
        {
            s.State.TrainingIdleStep = step.ProgressKey;
            s.State.TrainingIdleSeconds = 0;
        }

        if (_uptime - help.MovedAt < StoryHelpAwaySeconds)
        {
            s.State.TrainingIdleSeconds++;
        }

        if (s.State.TrainingIdleSeconds < StoryStartHintAfterSeconds || !StoryHelpMaySpeak(s, help))
        {
            return;
        }

        s.State.TrainingIdleStep = string.Empty;
        s.State.TrainingIdleSeconds = 0;
        s.State.Milestones.Add(StoryStartHintKey);
        _repo.SavePlayer(s.State);
        SendVegaLine(s, StoryStartHintLine, 1);
        s.Vega.VegaTipReadyAt = Math.Max(s.Vega.VegaTipReadyAt, _uptime + VegaTipGap);
    }

    /// <summary>The basic training's current step for this player, or null when none is open.</summary>
    private CompiledStep? TrainingStepOf(PlayerSession s)
    {
        foreach (var pack in PlayerPacks)
        {
            if (pack.IsTutorial && ChipStepOf(s, pack, optional: false) is { } step)
            {
                return step;
            }
        }

        return null;
    }

    // ---------------------------------------------------------------------------------------------
    // Test seams.
    // ---------------------------------------------------------------------------------------------

    /// <summary>Test seam: one second of the story's pace for one player.</summary>
    internal void TickStoryPaceForTest(PlayerSession s) => TickStoryPace(s);

    /// <summary>Test seam: somebody has started the story, without a player and their scenes.</summary>
    internal void BeginStoryForTest() => NoteStoryBegun();

    /// <summary>Test seam: whether this world remembers that somebody started the story.</summary>
    internal bool StoryBegunForTest => _storyState.Begun;

    /// <summary>Test seam: the thresholds this world reads.</summary>
    internal IReadOnlyList<int> StoryThresholdsForTest => _story?.Beats.Select(b => b.Threshold).ToList() ?? new List<int>();

    /// <summary>Test seam: the basic training stood still this long — short of a real wait.</summary>
    internal void SetTrainingIdleForTest(PlayerSession s, double seconds) => s.State.TrainingIdleSeconds = (int)seconds;
}
