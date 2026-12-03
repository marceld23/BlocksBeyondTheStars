// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Client.Minigames;
using BlocksBeyondTheStars.Client.Minigames.Games;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4154 — the start-sequence minigame, headless: a play-through that reads the shown sequence from the host's note sink
/// (each switch sounds its own tone) and presses it back completes with three stars; a wrong press blinks, counts a mistake
/// and shows the SAME sequence again (the round is not lost); eight mistakes fail the run; the keys and the pad reach every
/// switch, the pad's A presses only once although it arrives as Confirm, Primary and a pointer press; and the game is the
/// catalogue's 22nd entry.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class StartSequenceGameTests
{
    private sealed class Session
    {
        public Session(int seed)
        {
            Game = new StartSequenceGame();
            Host = new MinigameHost(Game, seed: seed) { NoteSink = (_, tone) => Tones.Add(tone) };
            Host.OnResult += r => Result = r;
            Host.StartGame();
        }

        public StartSequenceGame Game { get; }

        public MinigameHost Host { get; }

        public List<int> Tones { get; } = new();

        public MinigameResult? Result { get; private set; }

        public StartSequenceRun Run => Game.Run!;

        public void Tick(float seconds)
        {
            for (int i = 0; i < seconds * 20 && Host.State == MinigameState.Playing; i++)
            {
                Host.Tick(0.05f);
            }
        }

        /// <summary>Runs until it is the player's turn and returns the sequence the panel showed (the last tones).</summary>
        public List<int> WaitForTurn()
        {
            for (int i = 0; i < 400 && Run.Phase != StartSequencePhase.Input; i++)
            {
                Host.Tick(0.05f);
            }

            Assert.Equal(StartSequencePhase.Input, Run.Phase);
            var shown = Tones.Skip(Tones.Count - Run.CurrentLength).ToList();
            Tones.Clear();
            return shown;
        }

        public void Click(int sw)
        {
            var (x, y, w, h) = StartSequenceLayout.Switch(sw);
            Host.Pointer(PointerPhase.Down, x + (w / 2f), y + (h / 2f));
            Host.Pointer(PointerPhase.Up, x + (w / 2f), y + (h / 2f));
            Host.Tick(0.05f); // one press per frame
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void ReadingTheShownSequence_AndPressingIt_CompletesWithThreeStars(int seed)
    {
        var s = new Session(seed);
        for (int round = 0; round < StartSequenceRun.RoundLengths.Count; round++)
        {
            var shown = s.WaitForTurn();
            Assert.Equal(StartSequenceRun.RoundLengths[round], shown.Count);
            Assert.Equal(s.Run.CurrentSequence.ToList(), shown); // each switch sounds its own tone (switch i = tone i)
            foreach (int sw in shown)
            {
                s.Click(sw);
            }
        }

        s.Tick(3f);
        Assert.Equal(MinigameState.Result, s.Host.State);
        Assert.True(s.Result!.Value.Completed);
        Assert.Equal(3, s.Result.Value.Rating);
        Assert.Equal(0, s.Run.Mistakes);
    }

    [Fact]
    public void EachRound_RepeatsTheLastOne_AndAddsASwitch()
    {
        var s = new Session(3);
        var first = s.WaitForTurn();
        foreach (int sw in first)
        {
            s.Click(sw);
        }

        var second = s.WaitForTurn();
        Assert.Equal(first, second.Take(first.Count).ToList());
        Assert.Equal(first.Count + 1, second.Count);
        for (int i = 1; i < second.Count; i++)
        {
            Assert.NotEqual(second[i - 1], second[i]); // no switch lights twice in a row
        }
    }

    [Fact]
    public void AWrongPress_CountsAMistake_AndShowsTheSameSequenceAgain()
    {
        var s = new Session(5);
        var shown = s.WaitForTurn();
        s.Click(shown[0]);
        int wrong = (shown[1] + 1) % StartSequenceRun.Switches;
        s.Click(wrong);

        Assert.Equal(1, s.Run.Mistakes);
        Assert.Equal(StartSequencePhase.Blink, s.Run.Phase);
        var again = s.WaitForTurn();
        Assert.Equal(shown, again);   // the same sequence, from its start
        Assert.Equal(0, s.Run.Round); // the round is not lost
        Assert.Equal(0, s.Run.Pressed);

        foreach (int sw in again)
        {
            s.Click(sw);
        }

        Assert.Equal(1, s.Run.Round);
        Assert.Equal(3, s.Run.Rating); // one mistake still earns three stars
    }

    [Fact]
    public void EightMistakes_FailTheRun()
    {
        var s = new Session(9);
        for (int i = 0; i < StartSequenceRun.MaxMistakes; i++)
        {
            var shown = s.WaitForTurn();
            s.Click((shown[0] + 1) % StartSequenceRun.Switches);
        }

        Assert.Equal(StartSequencePhase.Over, s.Run.Phase);
        s.Tick(3f);
        Assert.Equal(MinigameState.Result, s.Host.State);
        Assert.False(s.Result!.Value.Completed);
    }

    [Fact]
    public void TheRating_FollowsTheMistakes()
    {
        var s = new Session(11);
        for (int i = 0; i < 4; i++)
        {
            var shown = s.WaitForTurn();
            s.Click((shown[0] + 1) % StartSequenceRun.Switches);
            Assert.Equal(i <= 0 ? 3 : i <= 2 ? 2 : 1, s.Run.Rating); // after i + 1 mistakes
        }
    }

    [Fact]
    public void PressesWhileTheSequenceIsShown_AreIgnored()
    {
        var s = new Session(13);
        s.Tick(0.3f);
        Assert.Equal(StartSequencePhase.Showing, s.Run.Phase);
        s.Click(0);
        s.Click(1);
        Assert.Equal(0, s.Run.Mistakes);
        Assert.Equal(0, s.Run.Pressed);
    }

    [Fact]
    public void TheKeys_MoveTheHighlight_ConfirmPresses_AndPrimaryShowsTheSequenceAgain()
    {
        var s = new Session(17);
        var shown = s.WaitForTurn();
        KeyTo(s, shown[0]);
        Assert.Equal(shown[0], s.Run.Highlight);
        Press(s, MinigameAction.Confirm);
        Assert.Equal(1, s.Run.Pressed);

        Press(s, MinigameAction.Primary); // show again — no penalty, the round starts over
        Assert.Equal(StartSequencePhase.Showing, s.Run.Phase);
        Assert.Equal(0, s.Run.Mistakes);
        Assert.Equal(shown, s.WaitForTurn());

        foreach (int sw in shown)
        {
            KeyTo(s, sw);
            Press(s, MinigameAction.Confirm);
        }

        Assert.Equal(1, s.Run.Round);
    }

    [Fact]
    public void ThePad_PlaysTheWholeGame_AndItsAPressesOnlyOnce()
    {
        var s = new Session(21);
        var pad = new MinigamePadMapper(s.Host.Press, s.Host.Release, s.Host.Pointer);
        Assert.True(s.Host.WantsPointer); // the stick is the virtual cursor, the D-pad the arrows
        for (int round = 0; round < StartSequenceRun.RoundLengths.Count; round++)
        {
            var shown = s.WaitForTurn();
            foreach (int sw in shown)
            {
                PadTo(s, pad, sw);
                int pressed = s.Run.Pressed;
                PadFrame(s, pad, new PadFrame { A = true }); // Confirm, Primary and a pointer press in one frame
                PadFrame(s, pad, new PadFrame());
                Assert.True(s.Run.Pressed == pressed + 1 || s.Run.Phase != StartSequencePhase.Input, "A presses the switch once and shows nothing again");
            }
        }

        s.Tick(3f);
        Assert.True(s.Result!.Value.Completed);
        Assert.Equal(3, s.Result.Value.Rating);
    }

    [Fact]
    public void ThePointer_MovesTheHighlight_AndTheButtonShowsTheSequenceAgain()
    {
        var s = new Session(23);
        s.WaitForTurn();
        var (x, y, _, _) = StartSequenceLayout.Switch(4);
        s.Host.Pointer(PointerPhase.Move, x + 5, y + 5);
        Assert.Equal(4, s.Run.Highlight);

        s.Host.Pointer(PointerPhase.Down, StartSequenceLayout.ButtonX + 10, StartSequenceLayout.ButtonY + 10);
        Assert.Equal(StartSequencePhase.Showing, s.Run.Phase);
        Assert.Equal(0, s.Run.Mistakes);
        Assert.Equal(StartSequenceLayout.W, s.Host.Api.Surface!.Width);
        Assert.True(StartSequenceLayout.ButtonY + StartSequenceLayout.ButtonH <= StartSequenceLayout.H, "the button fits the canvas");
        Assert.True(StartSequenceLayout.Switch(5).Y + StartSequenceLayout.SwitchH < StartSequenceLayout.ButtonY, "the grid stays above the button");
    }

    [Fact]
    public void TheGame_IsTheCataloguesTwentySecondEntry()
    {
        Assert.Equal(21, MinigameRegistry.IndexOf(StartSequenceGame.GameKey));
        Assert.Equal(MinigameRegistry.Count - 1, MinigameRegistry.IndexOf(StartSequenceGame.GameKey));
        var game = MinigameRegistry.Create(StartSequenceGame.GameKey)!;
        Assert.Equal("minigame.start_sequence.title", game.Title.Key);
        Assert.Equal(3, game.Help.Count);

        string catalog = Path.Combine(ClientTestPaths.RepoRoot(), "data", "minigames", "catalog.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(catalog));
        var last = doc.RootElement.GetProperty("games").EnumerateArray().Last();
        Assert.Equal(StartSequenceGame.GameKey, last.GetProperty("key").GetString());
        Assert.Equal("minigame.start_sequence.title", last.GetProperty("titleKey").GetString());
        Assert.Equal("minigame.start_sequence.card_desc", last.GetProperty("descKey").GetString());
    }

    private static void Press(Session s, MinigameAction action)
    {
        s.Host.Press(action);
        s.Host.Release(action);
        s.Host.Tick(0.05f);
    }

    private static void KeyTo(Session s, int target)
    {
        while (s.Run.Highlight % 3 != target % 3)
        {
            Press(s, s.Run.Highlight % 3 < target % 3 ? MinigameAction.Right : MinigameAction.Left);
        }

        while (s.Run.Highlight / 3 != target / 3)
        {
            Press(s, s.Run.Highlight / 3 < target / 3 ? MinigameAction.Down : MinigameAction.Up);
        }
    }

    private static void PadTo(Session s, MinigamePadMapper pad, int target)
    {
        for (int guard = 0; guard < 8 && s.Run.Highlight != target; guard++)
        {
            int dx = Math.Sign((target % 3) - (s.Run.Highlight % 3));
            int dy = Math.Sign((target / 3) - (s.Run.Highlight / 3));
            PadFrame(s, pad, dx != 0 ? new PadFrame { DpadX = dx } : new PadFrame { DpadY = -dy }); // pad up = row up
            PadFrame(s, pad, new PadFrame());
        }

        Assert.Equal(target, s.Run.Highlight);
    }

    private static void PadFrame(Session s, MinigamePadMapper pad, PadFrame frame)
    {
        pad.Update(frame, 0.05f, s.Host.WantsPointer, StartSequenceLayout.W, StartSequenceLayout.H);
        s.Host.Tick(0.05f);
    }
}
