// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The sign at the top of the sky (#4798): it says how to go on into orbit as soon as that is possible, and its ring fills
    /// while the pilot keeps climbing. Unlike the ring of a dive it shows empty too, so nobody has to find out by himself.</summary>
    public sealed class ClimbRing : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>Climbing with the throttle: this much of it, and the view this far up (degrees).</summary>
        private const float Throttle = 0.5f, LooksUp = -15f;

        private const float KeyHeld = 0.5f;

        private readonly PressRing _ring = new PressRing(patience: 0f);
        private RingWidget _widget;
        private int _frame = -1;
        private bool _offered;

        /// <summary>One frame of a flight the pilot steers; true once, when he has climbed long enough.</summary>
        internal bool Step(bool offered, in AirInput input, float viewPitch, float dt)
        {
            _frame = Time.frameCount;
            _offered = offered;
            return _ring.Step(offered, input.Rise > KeyHeld || (input.Throttle > Throttle && viewPitch < LooksUp), dt);
        }

        private void LateUpdate()
        {
            if (_frame != Time.frameCount)
            {
                // A menu, the clouds, the ground: the climb starts over. A push that filled the ring is over once it is let go.
                _offered = false;
                _ring.Step(false, InputMap.AirRise() > KeyHeld || InputMap.MoveYRaw() > Throttle, 0f);
            }

            var hud = Game != null ? Game.Views.FlightHud : null;
            if (_offered && !GameBootstrap.HudHidden && hud != null && hud.Root != null)
            {
                if (_widget == null)
                {
                    _widget = RingWidget.Create(hud.Root);
                }

                _widget.Show(_ring.Fill, Game.Localizer != null ? Game.Localizer.Get("ui.air.climb_ring") : "Keep climbing: into orbit");
            }
            else if (_widget != null)
            {
                _widget.Hide();
            }
        }
    }
}
