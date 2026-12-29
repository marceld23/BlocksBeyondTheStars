// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>From "fly yourself" to the first picture of the own lift-off (#4798): asks the server, darkens the picture for the moment
    /// in which the camera goes from the seat to its place behind the ship, and takes everything back when nobody lifts off. The
    /// lift-off itself is <see cref="AtmosphereFlight"/>'s.</summary>
    public sealed class SelfStart : MonoBehaviour
    {
        public GameBootstrap Game;

        private readonly DarkMoment _dark = new DarkMoment();
        private CinematicFrame _frame;
        private System.Action _atDark;
        private bool _asked; // the server has not answered yet

        /// <summary>The pilot looks out of the cockpit in space, so he does it here as soon as he has the ship.</summary>
        internal bool FromCockpit { get; private set; }

        internal void Ask()
        {
            var entry = Game.Views.Entry;
            entry?.BeginLiftOff();
            if (entry == null || entry.Route != AirRoute.PadToAir)
            {
                // Another way between air and ground has not ended yet.
                Game.ShowMessage(Game.Localizer != null ? Game.Localizer.Get("ui.air.no_answer") : "That did not work. Just try again.");
                return;
            }

            _asked = true;
            FromCockpit = entry.Space != null && entry.Space._viewMode == 1;
            Game.World.Measure.SetFlying(true, Time.timeAsDouble);
            Game.Network?.SendLiftOff();
            _dark.Close(FxKit.ReduceFlashes);
        }

        /// <summary>Darkens the picture for a moment; <paramref name="atDark"/> runs when it is dark.</summary>
        internal void Blink(System.Action atDark)
        {
            _atDark = atDark;
            _dark.Close(FxKit.ReduceFlashes);
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (_asked)
            {
                WatchAnswer();
            }

            if (_atDark != null && _dark.Shut)
            {
                var change = _atDark;
                _atDark = null;
                change();
                _dark.Open();
            }

            Show();
        }

        /// <summary>In the air, refused, or no answer at all: the reason is on the screen already, and the player stands as before.</summary>
        private void WatchAnswer()
        {
            if (Game.Airborne)
            {
                _asked = false;
                _dark.Cut(FxKit.ReduceFlashes);
            }
            else if (!(Game.Views.Entry is { Route: AirRoute.PadToAir }))
            {
                _asked = false;
                Game.World.Measure.SetFlying(false, Time.timeAsDouble);
                _dark.Open();
            }
        }

        private void Show()
        {
            float before = _dark.Alpha;
            _dark.Tick(Time.unscaledDeltaTime);
            if (before <= 0f && _dark.Alpha <= 0f)
            {
                return;
            }

            if (_frame == null)
            {
                _frame = CinematicFrame.Create("SelfStartBlink", 73); // under the cover of the other ways to space (74)
            }

            _frame.SetFade(_dark.Alpha);
        }

        private void OnDestroy()
        {
            if (_frame != null)
            {
                Destroy(_frame.gameObject); // a scene root of its own
            }
        }
    }
}
