// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Minigames.Games
{
    /// <summary>
    /// One run of the start-sequence minigame (#4154) on the canvas. Pointer/touch: press a switch, or the "show again"
    /// button. Keys and pad: the arrows move a highlight over the grid, Confirm presses the highlighted switch, Primary or
    /// Secondary shows the sequence again (no penalty). A pointer moving over a switch moves the highlight there, so the pad's
    /// virtual cursor and the arrows agree. The pad's A sends Confirm, Primary and a pointer press in the same frame
    /// (<see cref="MinigamePadMapper"/>), so only the first press of a frame counts and a Primary right after a press is no
    /// "show again". The digits are bitmap glyphs; every localized word is a canvas label (#3382).
    /// </summary>
    public sealed class StartSequenceRun
    {
        /// <summary>Mistakes in one run after which it is failed.</summary>
        public const int MaxMistakes = 8;

        /// <summary>The number of switches.</summary>
        public const int Switches = StartSequenceLayout.Cols * StartSequenceLayout.Rows;

        /// <summary>The instrument the switches' tones play on (the melody block's first).</summary>
        public const int Instrument = 0;

        /// <summary>The sequence length of each round.</summary>
        public static readonly IReadOnlyList<int> RoundLengths = new[] { 3, 4, 5 };

        internal const float LeadIn = 0.6f, StepSeconds = 0.7f, LitSeconds = 0.45f, PressLitSeconds = 0.3f;
        internal const float BlinkSeconds = 0.15f, PauseSeconds = 1.2f;
        internal const int BlinkCount = 6;

        private static readonly Rgba Bg = Rgba.Rgb(8, 12, 24);
        private static readonly Rgba Ink = Rgba.Rgb(226, 236, 255);
        private static readonly Rgba Dim = Rgba.Rgb(70, 86, 118);
        private static readonly Rgba Cyan = Rgba.Rgb(70, 214, 255);
        private static readonly Rgba Ok = Rgba.Rgb(124, 255, 176);
        private static readonly Rgba Soft = Rgba.Rgb(255, 196, 120);
        private static readonly Rgba Alarm = Rgba.Rgb(150, 40, 48);
        private static readonly Rgba[] Lights =
        {
            Rgba.Rgb(255, 84, 84), Rgba.Rgb(255, 160, 60), Rgba.Rgb(255, 226, 80),
            Rgba.Rgb(110, 230, 120), Rgba.Rgb(90, 160, 255), Rgba.Rgb(190, 120, 255),
        };

        /// <summary>The tone of each switch (C D E F G A).</summary>
        private static readonly int[] Tones = { 0, 1, 2, 3, 4, 5 };

        private readonly MinigameApi _api;
        private readonly List<int> _sequence = new List<int>();
        private Canvas2D _canvas = null!;
        private string _message = string.Empty;
        private int _gen;
        private int _frame;
        private int _lastPressFrame = -1;
        private bool _blinkOn;

        internal StartSequenceRun(MinigameApi api) => _api = api;

        /// <summary>Where the run stands.</summary>
        public StartSequencePhase Phase { get; private set; } = StartSequencePhase.Showing;

        /// <summary>The round being played (0-based).</summary>
        public int Round { get; private set; }

        /// <summary>Wrong presses so far.</summary>
        public int Mistakes { get; private set; }

        /// <summary>Switches pressed right in the current showing of the round.</summary>
        public int Pressed { get; private set; }

        /// <summary>The lit switch, or -1.</summary>
        public int Lit { get; private set; } = -1;

        /// <summary>The switch the keys/pad would press.</summary>
        public int Highlight { get; private set; }

        /// <summary>How many switches the current round's sequence has.</summary>
        public int CurrentLength => RoundLengths[System.Math.Min(Round, RoundLengths.Count - 1)];

        /// <summary>The current round's sequence (switch indices 0–5).</summary>
        public IReadOnlyList<int> CurrentSequence => _sequence.GetRange(0, System.Math.Min(CurrentLength, _sequence.Count));

        /// <summary>The run's score: higher with fewer mistakes.</summary>
        public int Score => System.Math.Max(100, 1500 - (150 * Mistakes));

        /// <summary>3 stars for 0–1 mistakes, 2 for 2–3, 1 for more.</summary>
        public int Rating => Mistakes <= 1 ? 3 : Mistakes <= 3 ? 2 : 1;

        internal void Start()
        {
            _canvas = _api.Canvas(StartSequenceLayout.W, StartSequenceLayout.H);
            _api.Bind(MinigameAction.Left, () => MoveHighlight(-1, 0));
            _api.Bind(MinigameAction.Right, () => MoveHighlight(1, 0));
            _api.Bind(MinigameAction.Up, () => MoveHighlight(0, -1));
            _api.Bind(MinigameAction.Down, () => MoveHighlight(0, 1));
            _api.Bind(MinigameAction.Confirm, () => PressSwitch(Highlight));
            _api.Bind(MinigameAction.Primary, ShowAgain);
            _api.Bind(MinigameAction.Secondary, ShowAgain);
            _api.Pointer(OnPointer);
            _api.Loop(_ => _frame++);
            BuildSequence();
            UpdateHud();
            ShowRound();
        }

        /// <summary>The longest sequence once; each round plays its first <see cref="CurrentLength"/> switches, so a round
        /// repeats the one before and adds a switch. No switch follows itself — a light that goes off and on is hard to see.</summary>
        private void BuildSequence()
        {
            _sequence.Clear();
            int last = -1;
            for (int i = 0; i < RoundLengths[RoundLengths.Count - 1]; i++)
            {
                int next = _api.Rand(Switches - 1);
                if (last >= 0 && next >= last)
                {
                    next++;
                }

                _sequence.Add(next);
                last = next;
            }
        }

        // ---------------- showing ----------------

        /// <summary>Shows the current round's sequence from the start: each switch lights up with its tone, then it is the
        /// player's turn. A newer showing (or a blink) cuts an older one's lights.</summary>
        private void ShowRound()
        {
            int id = ++_gen;
            Phase = StartSequencePhase.Showing;
            Pressed = 0;
            Lit = -1;
            Say("minigame.start_sequence.watch");
            Draw();
            int length = CurrentLength;
            for (int i = 0; i < length; i++)
            {
                int sw = _sequence[i];
                float at = LeadIn + (i * StepSeconds);
                _api.After(() => LightUp(id, sw), at);
                _api.After(() => LightOff(id, sw), at + LitSeconds);
            }

            _api.After(() =>
            {
                if (id == _gen)
                {
                    Phase = StartSequencePhase.Input;
                    Say("minigame.start_sequence.your_turn");
                    Draw();
                }
            }, LeadIn + (length * StepSeconds));
        }

        private void LightUp(int id, int sw)
        {
            if (id != _gen)
            {
                return;
            }

            Lit = sw;
            _api.PlayNote(Instrument, Tones[sw]);
            Draw();
        }

        private void LightOff(int id, int sw)
        {
            if (id == _gen && Lit == sw)
            {
                Lit = -1;
                Draw();
            }
        }

        /// <summary>Shows the sequence again — no penalty; what was pressed of it starts over.</summary>
        private void ShowAgain()
        {
            if (Phase == StartSequencePhase.Input && _lastPressFrame != _frame)
            {
                ShowRound();
            }
        }

        // ---------------- pressing ----------------

        private void MoveHighlight(int dCol, int dRow)
        {
            int col = System.Math.Clamp((Highlight % StartSequenceLayout.Cols) + dCol, 0, StartSequenceLayout.Cols - 1);
            int row = System.Math.Clamp((Highlight / StartSequenceLayout.Cols) + dRow, 0, StartSequenceLayout.Rows - 1);
            Highlight = (row * StartSequenceLayout.Cols) + col;
            Draw();
        }

        /// <summary>A press of switch <paramref name="sw"/>. Only while it is the player's turn, and only the first press of a
        /// frame (the pad's A arrives as Confirm and a pointer press at once).</summary>
        public void PressSwitch(int sw)
        {
            if (Phase != StartSequencePhase.Input || sw < 0 || sw >= Switches || _lastPressFrame == _frame)
            {
                return;
            }

            _lastPressFrame = _frame;
            Highlight = sw;
            Lit = sw;
            _api.PlayNote(Instrument, Tones[sw]);
            int id = _gen;
            _api.After(() => LightOff(id, sw), PressLitSeconds);
            if (_sequence[Pressed] == sw)
            {
                Pressed++;
                if (Pressed >= CurrentLength)
                {
                    RoundDone();
                }
            }
            else
            {
                Wrong();
            }

            UpdateHud();
            Draw();
        }

        private void RoundDone()
        {
            Round++;
            if (Round >= RoundLengths.Count)
            {
                Phase = StartSequencePhase.Over;
                Say("minigame.start_sequence.all_done");
                _api.After(() => _api.Complete(Score, Rating), PauseSeconds);
                return;
            }

            Phase = StartSequencePhase.Between;
            Say("minigame.start_sequence.round_done");
            _api.After(ShowRound, PauseSeconds);
        }

        /// <summary>A wrong press: a mistake, the panel blinks, and the same sequence is shown again — or, at the limit, the
        /// run is failed (the window offers another try).</summary>
        private void Wrong()
        {
            Mistakes++;
            if (Mistakes >= MaxMistakes)
            {
                Phase = StartSequencePhase.Over;
                Say("minigame.start_sequence.failed");
                _api.After(() => _api.Fail(Score), PauseSeconds);
                return;
            }

            int id = ++_gen;
            Phase = StartSequencePhase.Blink;
            Say("minigame.start_sequence.again");
            for (int i = 0; i < BlinkCount; i++)
            {
                bool on = i % 2 == 0;
                _api.After(() =>
                {
                    if (id == _gen)
                    {
                        _blinkOn = on;
                        Draw();
                    }
                }, i * BlinkSeconds);
            }

            _api.After(() =>
            {
                if (id == _gen)
                {
                    _blinkOn = false;
                    ShowRound();
                }
            }, (BlinkCount * BlinkSeconds) + 0.4f);
        }

        private void OnPointer(PointerInput p)
        {
            int sw = StartSequenceLayout.HitSwitch(p.X, p.Y);
            if (p.Phase == PointerPhase.Move)
            {
                if (sw >= 0 && sw != Highlight)
                {
                    Highlight = sw;
                    Draw();
                }

                return;
            }

            if (p.Phase != PointerPhase.Down)
            {
                return;
            }

            if (sw >= 0)
            {
                PressSwitch(sw);
            }
            else if (StartSequenceLayout.HitShowAgain(p.X, p.Y))
            {
                ShowAgain();
            }
        }

        private void Say(string key) => _message = _api.Localize(key).ToUpperInvariant();

        private void UpdateHud()
        {
            _api.Hud(_api.Localize("minigame.start_sequence.round"), System.Math.Min(Round + 1, RoundLengths.Count) + "/" + RoundLengths.Count);
            _api.Hud(_api.Localize("minigame.start_sequence.mistakes"), Mistakes + "/" + MaxMistakes);
            _api.Hud(Score);
        }

        // ---------------- drawing ----------------

        internal void Draw()
        {
            if (_canvas is null)
            {
                return;
            }

            _canvas.Clear(Bg);
            string round = (_api.Localize("minigame.start_sequence.round") + " " + System.Math.Min(Round + 1, RoundLengths.Count) + "/" + RoundLengths.Count).ToUpperInvariant();
            _canvas.Label(16, 12, round, Cyan, 2);
            _canvas.LabelCentered(StartSequenceLayout.W / 2, 46, _message, Soft, 2);
            DrawProgress();
            for (int i = 0; i < Switches; i++)
            {
                DrawSwitch(i);
            }

            DrawButton();
        }

        /// <summary>One slot per switch of the round; the pressed ones are filled.</summary>
        private void DrawProgress()
        {
            const int box = 22, gap = 10, y = 80;
            int length = CurrentLength;
            int x0 = (StartSequenceLayout.W - ((length * (box + gap)) - gap)) / 2;
            for (int i = 0; i < length; i++)
            {
                int x = x0 + (i * (box + gap));
                bool done = Phase == StartSequencePhase.Input && i < Pressed;
                _canvas.FillRect(x, y, box, 14, done ? Ok : Bg);
                _canvas.DrawRect(x, y, box, 14, done ? Ok : Dim);
            }
        }

        private void DrawSwitch(int i)
        {
            var (x, y, w, h) = StartSequenceLayout.Switch(i);
            Rgba light = Lights[i];
            bool lit = Lit == i;
            Rgba fill = _blinkOn ? Alarm : lit ? light : Scale(light, 0.28f);
            _canvas.FillRect(x, y, w, h, fill);
            _canvas.DrawRect(x, y, w, h, lit ? Rgba.White : Scale(light, 0.6f));
            if (Highlight == i)
            {
                _canvas.DrawRect(x - 3, y - 3, w + 6, h + 6, Cyan);
                _canvas.DrawRect(x - 4, y - 4, w + 8, h + 8, Cyan);
            }

            string digit = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            _canvas.DrawTextCentered(x + (w / 2), y + (h / 2) - 17, digit, lit ? Bg : Ink, 5);
        }

        private void DrawButton()
        {
            bool active = Phase == StartSequencePhase.Input;
            _canvas.FillRect(StartSequenceLayout.ButtonX, StartSequenceLayout.ButtonY, StartSequenceLayout.ButtonW, StartSequenceLayout.ButtonH, Bg);
            _canvas.DrawRect(StartSequenceLayout.ButtonX, StartSequenceLayout.ButtonY, StartSequenceLayout.ButtonW, StartSequenceLayout.ButtonH, active ? Cyan : Dim);
            string caption = _api.Localize("minigame.start_sequence.show_again").ToUpperInvariant();
            _canvas.LabelCentered(StartSequenceLayout.W / 2, StartSequenceLayout.ButtonY + 15, caption, active ? Ink : Dim, 2, StartSequenceLayout.ButtonW - 12);
        }

        private static Rgba Scale(Rgba c, float f) => Rgba.Rgb((int)(c.R * f), (int)(c.G * f), (int)(c.B * f));
    }
}
