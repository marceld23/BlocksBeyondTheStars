// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.GameServer;

internal sealed partial class GuidedPathMemory
{
    /// <summary>VEGA asked about the path in this session: no hint about the switch on top of it.</summary>
    public bool Asked { get; set; }
}

/// <summary>
/// VEGA's buttons (#2499): lines that carry <see cref="ShipAiLine.Choices"/> for a client that draws them
/// (<see cref="ClientFeatures.Choices1"/>, the Unity client). Three uses:
/// <list type="bullet">
/// <item><b>The first-start question.</b> When the basic training starts by itself for a real newcomer (an "Auto" world,
/// not a restart, not on request, no veteran or migrated progress), VEGA asks once — right after part 1's welcome card,
/// before the first lesson's line — "Want me to show you the basics?" with <c>[Let's go]</c> (the continue control: the
/// line just ends, nothing is sent — doing nothing means the training runs) and <c>[I know the game — skip]</c> (a deliberate
/// click, tap or hold; never Esc) = the ordinary <see cref="StoryPackActions.SkipPack"/> intent. The training does not wait
/// for the answer. A skip of that pack while the question is open gets one more line: the training waits in the Journal.</item>
/// <item><b>Course offers.</b> An offer line gets <c>[Later]</c> (the continue control: <see cref="StoryPackActions.DeclineChapter"/>)
/// and <c>[Start now]</c> (deliberate: <see cref="StoryPackActions.StartChapter"/>) — the Journal's own two buttons, right
/// in the panel. A client without <c>choices1</c> gets today's lines.</item>
/// <item><b>The skip offer</b> after ten minutes on one step (#4838): <c>[Keep trying]</c> (the continue control, nothing is
/// sent) and <c>[Skip step]</c> (deliberate: <see cref="StoryPackActions.SkipStep"/>, the Journal's own button) for the step
/// the line is about — whatever is on the chip when the player answers.</item>
/// <item><b>The question about the guided path</b> (#4868), right behind the first-start question: <c>[Yes]</c> (the continue
/// control) and <c>[No]</c>. Both are sent. Whoever has never been asked hears once where the switch is
/// (<see cref="TickPathSwitchHint"/>).</item>
/// </list>
/// Every choice comes back as an ordinary <see cref="StoryPackIntent"/>, validated like the Journal's (pause-whitelisted).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The question about the guided path (#4868), a line of the tutorial pack's locales.</summary>
    internal const string AskPathLine = "story.tutorial.ask_path";

    /// <summary>VEGA's line about the switch in the Journal (#4868), and its once-per-player key.</summary>
    internal const string PathSwitchHintLine = "vega.hint.path_switch";
    internal const string PathSwitchHintKey = "path:hint:switch";

    /// <summary>The first-start question (#2499) — a line of the tutorial pack's locales.</summary>
    internal const string AskSkipLine = "story.tutorial.ask_skip";

    /// <summary>VEGA's answer to "I know the game — skip" from the question (#2499): the training waits in the Journal.</summary>
    internal const string SkippedHintLine = "story.tutorial.skipped_hint";

    /// <summary>The course offer for a client that draws buttons (#2499, {0} = the chapter title): it asks "now?" — the
    /// Journal is the fallback, not the way in.</summary>
    internal const string ChapterOfferChoiceLine = "vega.chapter.offer_choice";

    /// <summary>The button labels (#2499, <c>data/locales</c>).</summary>
    internal const string ChoiceLetsGo = "ui.vega.choice.lets_go";

    internal const string ChoiceKnowGame = "ui.vega.choice.know_game";

    internal const string ChoiceStartNow = "ui.vega.choice.start_now";

    internal const string ChoiceLater = "ui.vega.choice.later";

    internal const string ChoiceKeepTrying = "ui.vega.choice.keep_trying";

    internal const string ChoicePathYes = "ui.vega.choice.path_yes";

    internal const string ChoicePathNo = "ui.vega.choice.path_no";

    /// <summary>The Journal's own label for the same action.</summary>
    internal const string ChoiceSkipStep = "ui.journal.skip_step";

    /// <summary>Whether the tutorial pack that is about to start by itself asks the first-start question (#2499): the
    /// official basic training on an "Auto" world, for a newcomer (the join snapshot: no onboarding before, no veteran
    /// evidence) whose client draws buttons, with nothing of the pack done or skipped yet (a migration found no progress)
    /// and a training that would not complete silently. Never on request (an opt-in world, "Start basic training"), never on
    /// a restart (the pack has started before) and never on a "Short courses only" world (it skips the training itself).</summary>
    private bool AsksBeforeTraining(PlayerSession s, CompiledPack pack)
        => pack.IsTutorial
           && string.Equals(pack.Id, OfficialTutorialPackId, StringComparison.Ordinal)
           && Rules.TutorialPolicy == TutorialPolicy.Auto
           && s.SupportsChoices && s.SupportsPacks
           && s.Join.Newcomer
           && !pack.StepsById.Values.Any(st => StepDoneOrSkipped(s, st))
           && !pack.Chapters.Any(ch => ChapterDoneOrSkipped(s, ch))
           && !PackWouldCompleteSilently(s, pack);

    /// <summary>
    /// VEGA's festival greeting (#3001) and the player packs (#2466) of a join, in the order that suits the player. Usually
    /// the greeting comes first, so a lesson's line stays the last word. A newcomer who is about to be asked the first-start
    /// question hears that first (#4569): behind the greetings it came up only after every one of them had been clicked away,
    /// long after the training it asks about had begun.
    /// </summary>
    private void GreetAndStartPacksOnJoin(PlayerSession s)
    {
        bool asks = TryGetPlayerPack(OfficialTutorialPackId, out var training) && AsksBeforeTraining(s, training);
        if (!asks)
        {
            FestivalsOnJoin(s);
        }

        StoryPacksOnJoin(s);
        if (asks)
        {
            FestivalsOnJoin(s);
        }
    }

    /// <summary>Asks the first-start question (#2499) right before the first lesson's line — after the chapter's welcome card
    /// went out (or was queued), so the panel shows it once the card is gone. Once per start: the flag is spent here.</summary>
    private void AskSkipBeforeFirstStep(PlayerSession s, CompiledStep step)
    {
        if (s.Story.AskSkipDuePack.Length == 0 || !string.Equals(s.Story.AskSkipDuePack, step.Pack.Id, StringComparison.Ordinal))
        {
            return;
        }

        s.Story.AskSkipDuePack = string.Empty;
        s.Story.AskSkipOpenPack = step.Pack.Id;
        SendPackLine(s, step.Pack, AskSkipLine, choices: new[]
        {
            ShipAiChoices.Encode(ChoiceLetsGo, ShipAiChoices.Continue, step.Pack.Id),
            ShipAiChoices.Encode(ChoiceKnowGame, StoryPackActions.SkipPack, step.Pack.Id),
        });
        AskForThePath(s, step.Pack);
    }

    /// <summary>#4868: "Shall I always show you the next thing to build?", directly behind the first-start question and as a line
    /// of the same pack. "Let's go" sends nothing, so the server never learns of it — but it does not have to: the question
    /// waits in the client's queue, "I know the game" throws the pack's waiting lines away, and after "Let's go" it comes up
    /// before the first lesson. "Yes" is on the continue control: the path takes nothing away and can be switched off.</summary>
    private void AskForThePath(PlayerSession s, CompiledPack training)
    {
        if (s.State.PathMode.Length > 0 || !_guidedPathSystem.Available(s))
        {
            return;
        }

        s.Story.Path.Asked = true;
        SendPackLine(s, training, AskPathLine, choices: new[]
        {
            ShipAiChoices.Encode(ChoicePathYes, StoryPackActions.PathGuided, training.Id),
            ShipAiChoices.Encode(ChoicePathNo, StoryPackActions.PathFree, training.Id),
        });
    }

    /// <summary>#4868, 1 Hz per player: whoever has never been asked — an older save, a world without the first-start question —
    /// hears once, in a quiet moment, that the Journal has a switch for the path. Not once a blueprint of the story is known:
    /// that player has found their way.</summary>
    private void TickPathSwitchHint(PlayerSession s)
    {
        if (s.State.PathMode.Length > 0 || s.Story.Path.Asked || s.State.Milestones.Contains(PathSwitchHintKey)
            || !_guidedPathSystem.Available(s) || _guidedPathSystem.GuidedFor(s)
            || _content.GuidedPath.Sections.Any(section => section.Gifts.Any(s.State.UnlockedBlueprints.Contains)))
        {
            return;
        }

        ObserveForStoryHelp(s, s.Story.Help);
        if (!StoryHelpMaySpeak(s, s.Story.Help))
        {
            return;
        }

        s.State.Milestones.Add(PathSwitchHintKey);
        _repo.SavePlayer(s.State);
        SendVegaLine(s, PathSwitchHintLine, 1);
        s.Vega.VegaTipReadyAt = Math.Max(s.Vega.VegaTipReadyAt, _uptime + VegaTipGap);
    }

    /// <summary>Test seam: one second of <see cref="TickPathSwitchHint"/>.</summary>
    internal void TickPathSwitchHintForTest(PlayerSession s) => TickPathSwitchHint(s);

    /// <summary>A skip of <paramref name="pack"/> answers the open first-start question (#2499) when the question went out
    /// this session and the training still had something to skip — then VEGA says where the training waits. Spends the
    /// question either way.</summary>
    private bool AnswersAskSkip(PlayerSession s, CompiledPack pack)
    {
        if (!string.Equals(s.Story.AskSkipOpenPack, pack.Id, StringComparison.Ordinal))
        {
            return false;
        }

        s.Story.AskSkipOpenPack = string.Empty;
        return PackStarted(s, pack) && !MandatoryChaptersThrough(s, pack);
    }

    /// <summary>The two buttons of a course offer (#2499): the continue control says "Later" (the Journal's own Later — the
    /// course stays listed and startable, VEGA does not offer it again), the deliberate one "Start now". "Later" is the
    /// default on purpose: a player tapping through VEGA's lines never lands in a course they did not choose.</summary>
    private static string[] OfferChoices(CompiledChapter ch) => new[]
    {
        ShipAiChoices.Encode(ChoiceLater, StoryPackActions.DeclineChapter, ch.Pack.Id, ch.Id),
        ShipAiChoices.Encode(ChoiceStartNow, StoryPackActions.StartChapter, ch.Pack.Id, ch.Id),
    };

    /// <summary>The two buttons of a skip offer (#4838). The step travels with the button; a step done in the meantime is left
    /// alone (<see cref="SkipStep"/>).</summary>
    private static string[] SkipStepChoices(CompiledStep step) => new[]
    {
        ShipAiChoices.Encode(ChoiceKeepTrying, ShipAiChoices.Continue, step.Pack.Id),
        ShipAiChoices.Encode(ChoiceSkipStep, StoryPackActions.SkipStep, step.Pack.Id, step.Id),
    };
}
