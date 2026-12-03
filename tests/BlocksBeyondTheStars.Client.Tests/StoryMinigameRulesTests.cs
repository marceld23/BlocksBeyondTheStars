// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.IO;
using BlocksBeyondTheStars.Client.Minigames;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Sounders;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4154 — the story-minigame window's decisions (<see cref="StoryMinigameRules"/>): the note key keeps its own texts and
/// threshold exactly as before; an incident's start runs any registered game under the incident's texts and offers Skip from
/// <see cref="IncidentWire.FailuresBeforeSkip"/> failed tries; anything else opens no window. Plus a source guard that the
/// Unity window takes its decisions from the rules.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class StoryMinigameRulesTests
{
    [Fact]
    public void TheNoteKey_OutsideAnIncident_KeepsItsOwnTexts()
    {
        var rules = StoryMinigameRules.For(SongDiscs.NoteKeyGame, "disc_builders")!;
        Assert.Equal(StoryMinigameMode.NoteKey, rules.Mode);
        Assert.Equal("minigame.note_key.story_title", rules.TitleKey);
        Assert.Equal("minigame.note_key.story_hint", rules.HintKey);
        Assert.Equal("minigame.note_key.skip", rules.SkipKey);
        Assert.Equal("minigame.note_key.decoded", rules.DoneKey);
        Assert.Equal(SongDiscs.FailuresBeforeSkip, rules.SkipAfter);
        Assert.Equal(string.Empty, rules.StatusKey(0));
        Assert.Equal("minigame.note_key.try_again", rules.StatusKey(1));
        Assert.Equal("minigame.note_key.skip_offer", rules.StatusKey(SongDiscs.FailuresBeforeSkip));
        Assert.Null(rules.CreateIncidentGame()); // the window builds the note key from the disc's words
    }

    [Theory]
    [InlineData("start_sequence", "minigame.start_sequence.title")] // #4155 the drive failure
    [InlineData("signal_tuner", "minigame.signal_tuner.title")]     // #4162 the unknown signal
    [InlineData("circuit_weaver", "minigame.circuit_weaver.title")] // #4167 the base core glitch
    public void AnIncident_RunsAnyRegisteredGame_UnderItsOwnTitle(string game, string title)
    {
        var rules = StoryMinigameRules.For(game, IncidentWire.MinigameContextPrefix + "17")!;
        Assert.Equal(StoryMinigameMode.Incident, rules.Mode);
        Assert.Equal(title, rules.TitleKey);
        Assert.Equal("ui.incident.minigame_hint", rules.HintKey);
        Assert.Equal("ui.incident.minigame_skip", rules.SkipKey);
        Assert.Equal("ui.incident.minigame_done", rules.DoneKey);
        Assert.Equal(game, rules.CreateIncidentGame()!.Key);
    }

    [Fact]
    public void AnIncident_OffersSkip_AfterTwoFailedTries()
    {
        var rules = StoryMinigameRules.For("start_sequence", "incident:3")!;
        Assert.Equal(IncidentWire.FailuresBeforeSkip, rules.SkipAfter);
        Assert.False(rules.MaySkip(0));
        Assert.False(rules.MaySkip(IncidentWire.FailuresBeforeSkip - 1));
        Assert.True(rules.MaySkip(IncidentWire.FailuresBeforeSkip));
        Assert.Equal(string.Empty, rules.StatusKey(0));
        Assert.Equal("ui.incident.minigame_try_again", rules.StatusKey(1));
        Assert.Equal("ui.incident.minigame_skip_offer", rules.StatusKey(IncidentWire.FailuresBeforeSkip));
    }

    [Theory]
    [InlineData("no_such_game", "incident:4")] // an incident naming a game this build does not have
    [InlineData("signal_tuner", "")]           // a registered game outside an incident
    [InlineData("signal_tuner", null)]
    [InlineData("", "incident:4")]
    [InlineData(null, null)]
    public void AnythingElse_OpensNoWindow(string? game, string? context)
        => Assert.Null(StoryMinigameRules.For(game, context));

    [Fact]
    public void TheNoteKey_InAnIncident_RunsAsAnIncidentGame()
    {
        var rules = StoryMinigameRules.For(SongDiscs.NoteKeyGame, "incident:9")!;
        Assert.Equal(StoryMinigameMode.Incident, rules.Mode);
        Assert.Equal("minigame.note_key.title", rules.TitleKey);
    }

    [Fact]
    public void TheWindow_TakesItsDecisionsFromTheRules()
    {
        string window = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "StoryMinigameUI.cs"));
        Assert.Contains("StoryMinigameRules.For(m.Game, m.Context) == null", window);
        Assert.Contains("_rules.MaySkip(failures)", window);
        Assert.Contains("_rules.StatusKey(failures)", window);
        Assert.Contains("_host.Play(_rules.CreateIncidentGame(), 0, L)", window);
        Assert.Contains("SendStoryMinigameResult(_gameKey, _context, completed, null)", window);
        Assert.Contains("SendStoryMinigameResult(_gameKey, _context, completed, _noteKey.Puzzle.Answers)", window); // the note key as before
        Assert.DoesNotContain("m.Game != SongDiscs.NoteKeyGame", window);
    }
}
