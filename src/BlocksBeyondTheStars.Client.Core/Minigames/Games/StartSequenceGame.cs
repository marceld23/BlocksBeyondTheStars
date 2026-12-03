// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Minigames.Games
{
    /// <summary>
    /// The start-sequence minigame (#4154): the ship's start panel — six big switches in a 3 × 2 grid, each with its own
    /// colour and a digit 1–6. A round shows a sequence (the switches light up one after another, each with its tone), then
    /// the player presses them in the same order. Three rounds of 3, 4 and 5 switches (each round repeats the last one and
    /// adds a switch). A wrong press makes the panel blink, counts a mistake and shows the same sequence again — the round is
    /// never lost; only <see cref="StartSequenceRun.MaxMistakes"/> mistakes fail the run. No time limit.
    /// <para>Two ways in: the drive-failure incident (#4155) opens it through the story window, and it is the 22nd game of the
    /// DataQubes arcade. The rules and the drawing live in <see cref="StartSequenceRun"/>.</para>
    /// </summary>
    public sealed class StartSequenceGame : IMinigame
    {
        /// <summary>The game's registry and catalogue key.</summary>
        public const string GameKey = "start_sequence";

        public string Key => GameKey;
        public LocText Title => new LocText("minigame.start_sequence.title");
        public LocText Desc => new LocText("minigame.start_sequence.desc");
        public LocText Hint => new LocText("minigame.start_sequence.hint");
        public IReadOnlyList<LocText> Help { get; } = new[]
        {
            new LocText("minigame.start_sequence.help1"),
            new LocText("minigame.start_sequence.help2"),
            new LocText("minigame.start_sequence.help3"),
        };
        public int Difficulty => 1;

        /// <summary>The run started last (null before the first start).</summary>
        public StartSequenceRun? Run { get; private set; }

        public MinigameController Create(MinigameApi api)
        {
            var run = new StartSequenceRun(api);
            Run = run;
            return new MinigameController { Start = run.Start };
        }
    }

    /// <summary>Where a start-sequence run stands.</summary>
    public enum StartSequencePhase
    {
        /// <summary>The sequence is being shown; presses are ignored.</summary>
        Showing,

        /// <summary>The player presses the switches.</summary>
        Input,

        /// <summary>A wrong press: the panel blinks, then the same sequence is shown again.</summary>
        Blink,

        /// <summary>A round is done; the next one is shown in a moment.</summary>
        Between,

        /// <summary>The run is complete or failed.</summary>
        Over,
    }

    /// <summary>The start panel's geometry — shared by the drawing, the hit tests and the tests.</summary>
    public static class StartSequenceLayout
    {
        public const int W = 480, H = 420;
        public const int Cols = 3, Rows = 2;
        public const int SwitchW = 120, SwitchH = 96, Gap = 16;
        public const int GridX = (W - ((Cols * SwitchW) + ((Cols - 1) * Gap))) / 2, GridY = 110;
        public const int ButtonW = 220, ButtonH = 44, ButtonX = (W - ButtonW) / 2, ButtonY = 350;

        /// <summary>The rectangle of switch <paramref name="index"/> (0–5, row by row).</summary>
        public static (int X, int Y, int W, int H) Switch(int index)
        {
            int col = index % Cols, row = index / Cols;
            return (GridX + (col * (SwitchW + Gap)), GridY + (row * (SwitchH + Gap)), SwitchW, SwitchH);
        }

        /// <summary>The switch under a canvas point, or -1.</summary>
        public static int HitSwitch(float px, float py)
        {
            for (int i = 0; i < Cols * Rows; i++)
            {
                var (x, y, w, h) = Switch(i);
                if (px >= x && px < x + w && py >= y && py < y + h)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Whether a canvas point is on the "show again" button.</summary>
        public static bool HitShowAgain(float px, float py)
            => px >= ButtonX && px < ButtonX + ButtonW && py >= ButtonY && py < ButtonY + ButtonH;
    }
}
