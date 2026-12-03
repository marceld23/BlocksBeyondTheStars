// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Sounders;

namespace BlocksBeyondTheStars.Client.Minigames
{
    /// <summary>What kind of run the story-minigame window holds.</summary>
    public enum StoryMinigameMode
    {
        /// <summary>A Song Disc's note-key minigame (#3352): the disc's words, the spelled answers go to the server.</summary>
        NoteKey,

        /// <summary>An incident's minigame (#4154): any registered game, the server only hears finished or failed.</summary>
        Incident,
    }

    /// <summary>
    /// The decisions of the story-minigame window (#3352, #4154), Unity-free so they are tested headless: which server-opened
    /// minigame the window runs, which texts it shows and from which failure count it offers Skip. A start whose context
    /// belongs to an incident (<see cref="IncidentWire.IsIncidentContext"/>) runs any game of the <see cref="MinigameRegistry"/>
    /// under the incident's texts; the note key outside an incident runs exactly as before under its own texts; anything else
    /// (an unknown game, a newer server's channel) opens no window.
    /// </summary>
    public sealed class StoryMinigameRules
    {
        private StoryMinigameRules(StoryMinigameMode mode, string game, string titleKey)
        {
            Mode = mode;
            Game = game;
            TitleKey = titleKey;
        }

        /// <summary>The kind of run.</summary>
        public StoryMinigameMode Mode { get; }

        /// <summary>The minigame's registry key.</summary>
        public string Game { get; }

        /// <summary>The window's title: the note key's story title, or the incident game's own title.</summary>
        public string TitleKey { get; }

        /// <summary>The hint line under the title.</summary>
        public string HintKey => Mode == StoryMinigameMode.NoteKey ? "minigame.note_key.story_hint" : "ui.incident.minigame_hint";

        /// <summary>The Skip button's caption.</summary>
        public string SkipKey => Mode == StoryMinigameMode.NoteKey ? "minigame.note_key.skip" : "ui.incident.minigame_skip";

        /// <summary>The status line after a completed run.</summary>
        public string DoneKey => Mode == StoryMinigameMode.NoteKey ? "minigame.note_key.decoded" : "ui.incident.minigame_done";

        /// <summary>Failed tries (the server's count) from which the window offers Skip.</summary>
        public int SkipAfter => Mode == StoryMinigameMode.NoteKey ? SongDiscs.FailuresBeforeSkip : IncidentWire.FailuresBeforeSkip;

        /// <summary>The rules for a start of <paramref name="game"/> with <paramref name="context"/>, or null when the window
        /// does not run it.</summary>
        public static StoryMinigameRules? For(string? game, string? context)
        {
            if (string.IsNullOrEmpty(game))
            {
                return null;
            }

            if (IncidentWire.IsIncidentContext(context))
            {
                var made = MinigameRegistry.Create(game!);
                return made is null ? null : new StoryMinigameRules(StoryMinigameMode.Incident, game!, made.Title.Key);
            }

            return game == SongDiscs.NoteKeyGame
                ? new StoryMinigameRules(StoryMinigameMode.NoteKey, game!, "minigame.note_key.story_title")
                : null;
        }

        /// <summary>Whether the window offers Skip at <paramref name="failures"/> failed tries.</summary>
        public bool MaySkip(int failures) => failures >= SkipAfter;

        /// <summary>The status line for the server's failure count: VEGA's skip offer, "try again", or nothing (empty).</summary>
        public string StatusKey(int failures)
        {
            if (MaySkip(failures))
            {
                return Mode == StoryMinigameMode.NoteKey ? "minigame.note_key.skip_offer" : "ui.incident.minigame_skip_offer";
            }

            if (failures > 0)
            {
                return Mode == StoryMinigameMode.NoteKey ? "minigame.note_key.try_again" : "ui.incident.minigame_try_again";
            }

            return string.Empty;
        }

        /// <summary>A fresh game for an incident run (null for the note key, whose game the window builds from the disc).</summary>
        public IMinigame? CreateIncidentGame() => Mode == StoryMinigameMode.Incident ? MinigameRegistry.Create(Game) : null;
    }
}
