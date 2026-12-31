// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a stomach has to say in this world (#4847), see <see cref="HungerView.Stomach"/>.</summary>
    public enum StomachMode
    {
        /// <summary>Nobody gets hungry here, or the rules are not known yet.</summary>
        Silent,

        /// <summary>Hunger costs health: the stomach growls while the food bar is low.</summary>
        Warns,

        /// <summary>The bar runs down but does no harm: one soft growl when it is empty.</summary>
        Harmless,
    }

    /// <summary>What <see cref="StomachGrowls"/> reads each frame. The default value is a silent stomach.</summary>
    public readonly struct StomachInput
    {
        public StomachInput(StomachMode mode, float food, bool atHome)
        {
            Mode = mode;
            Food = food;
            AtHome = atHome;
        }

        public StomachMode Mode { get; }

        /// <summary>The food bar, 0..100.</summary>
        public float Food { get; }

        /// <summary>Aboard the own ship or under the own base's roof (#2824).</summary>
        public bool AtHome { get; }
    }

    /// <summary>
    /// The hunger warning (#4847): a growling stomach instead of the shared <c>vitals_warning</c> beep. It starts and ends on
    /// the HUD's own lines (under 10 % until 15 % is reached again), growls at once and then after a pause that shortens a
    /// little towards an empty bar, and never plays the same take twice in a row. While the oxygen alarm sounds the growl
    /// waits: that beep is the more urgent one. At home it growls once per hungry spell, as every other low vital beeps once
    /// there (#2824). Where hunger does no harm the bar running empty is one soft growl and nothing more.
    /// The pause is counted from growl to growl whatever happens in between, so no way of eating, walking in and out of the
    /// door or opening menus makes them come faster. Unity-free so the rules are unit-tested.
    /// </summary>
    public sealed class StomachGrowls
    {
        /// <summary>The takes: <c>stomach_growl</c>, <c>_2</c>, <c>_3</c>.</summary>
        public const string Clip = "stomach_growl";

        public const int Takes = 3;

        /// <summary>A hungry spell starts below this and ends at <see cref="FedAt"/> — the lines of the HUD's blinking bar.</summary>
        public const float HungryBelow = 10f;

        public const float FedAt = 15f;

        /// <summary>At or below this the bar is empty. Not 0: the server sends no change smaller than 0.4.</summary>
        public const float EmptyAt = 0.5f;

        /// <summary>A bar that was empty counts as filled again from here on.</summary>
        public const float RefilledAt = 5f;

        /// <summary>The pause (s) after a growl when the spell starts…</summary>
        public const float PauseHungry = 18f;

        /// <summary>…and with an empty bar.</summary>
        public const float PauseEmpty = 12f;

        /// <summary>Each pause is up to this much (s) shorter or longer, so the stomach is no clock.</summary>
        public const float PauseSpread = 1.5f;

        public const float Level = 0.35f;

        /// <summary>The growl of a world where hunger does no harm: a remark, not a warning.</summary>
        public const float SoftLevel = 0.2f;

        private const float PitchSpread = 0.05f;

        private readonly Random _rng;
        private float _pause;        // until the next growl may come
        private int _take = -1;
        private bool _hungry;
        private bool _heardThisSpell;
        private bool _emptyKnown;    // false until the bar was seen once: joining with an empty bar is no "it ran empty"
        private bool _emptyDone;

        public StomachGrowls(Random rng)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        /// <summary>Advances by one frame; returns the growl to play now, or <see cref="BodyCue.None"/>.</summary>
        public BodyCue Tick(float dt, in StomachInput input, bool airAlarm)
        {
            _pause = Math.Max(0f, _pause - dt);
            return input.Mode switch
            {
                StomachMode.Warns => TickWarning(input, airAlarm),
                StomachMode.Harmless => TickHarmless(input.Food, airAlarm),
                _ => BodyCue.None,
            };
        }

        private BodyCue TickWarning(in StomachInput input, bool airAlarm)
        {
            _hungry = input.Food < HungryBelow || (_hungry && input.Food < FedAt);
            if (!_hungry)
            {
                _heardThisSpell = false;
                return BodyCue.None;
            }

            if (airAlarm || _pause > 0f || (input.AtHome && _heardThisSpell))
            {
                return BodyCue.None;
            }

            _heardThisSpell = true;
            return Growl(Level, input.Food);
        }

        private BodyCue TickHarmless(float food, bool airAlarm)
        {
            bool empty = food <= EmptyAt;
            if (!_emptyKnown)
            {
                _emptyKnown = true;
                _emptyDone = empty;
            }

            if (!empty)
            {
                _emptyDone = _emptyDone && food < RefilledAt;
                return BodyCue.None;
            }

            if (_emptyDone || airAlarm || _pause > 0f)
            {
                return BodyCue.None;
            }

            _emptyDone = true;
            return Growl(SoftLevel, food);
        }

        private BodyCue Growl(float level, float food)
        {
            float full = Math.Min(1f, Math.Max(0f, food / HungryBelow));
            _pause = PauseEmpty + ((PauseHungry - PauseEmpty) * full) + (PauseSpread * ((2f * (float)_rng.NextDouble()) - 1f));
            _take = ClipTakes.Next(Takes, _take, _rng.NextDouble());
            return new BodyCue(ClipTakes.Name(Clip, _take + 1), level, FootstepRules.Jitter(_rng.NextDouble(), PitchSpread));
        }
    }
}
