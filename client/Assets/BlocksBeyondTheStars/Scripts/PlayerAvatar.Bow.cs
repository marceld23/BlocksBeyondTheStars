// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A player's bow on the third-person figure (#4184, the energy bow). The arms are the hunters' bow shot (#2647,
    /// <see cref="AvatarGestures.BowShot"/>) — only driven differently: the player's own figure HOLDS the draw for as
    /// long as the fire control is held (<see cref="SetBowDraw"/>: the gesture's first part, stopped where the draw
    /// is), and the release plays the rest from there (<see cref="BowLoose"/>). Another player's figure never hears of
    /// the draw, only of the shot, and plays the whole short gesture. The string of energy on the held bow
    /// (<see cref="EnergyBowString"/>) follows the gesture.
    /// </summary>
    public sealed partial class PlayerAvatar
    {
        private float _bowAim;    // the draw the figure holds its bow at (the shown draw, 0 = not drawing)
        private float _bowRaise;  // how far the bow arm is up this frame (0 = no bow gesture)
        private bool _bowLoosed;  // the running gesture has let the string go
        private GameObject _bowStringOn;
        private EnergyBowString _bowString;

        /// <summary>The held bow is drawn to <paramref name="shown"/> (0..1, <see cref="BowPose.Shown"/>; 0 = it is not):
        /// the figure brings the bow up and holds the string there. Called every frame of the draw.</summary>
        public void SetBowDraw(float shown)
        {
            _bowAim = _lying ? 0f : Mathf.Clamp01(shown);
            if (_bowAim > 0f)
            {
                _bowTimer = 0f; // a new draw ends the last shot's follow-through
                _swingTimer = 0f;
                _waveTimer = _cheerTimer = 0f; // one arm gesture at a time
            }
            else if (_bowTimer <= 0f)
            {
                HeldBowString()?.SetDraw(0f);
            }
        }

        /// <summary>The string is let go: the gesture runs on from the draw the figure held — a full draw goes straight
        /// into the release, a figure that held nothing (another player's) snaps through the whole shot. Ends a work
        /// swing or a greeting; ignored while lying.</summary>
        public void BowLoose()
        {
            if (_lying)
            {
                return;
            }

            _bowTimer = AvatarGestures.BowShotSeconds * (1f - (AvatarGestures.BowReleaseFraction * _bowAim));
            _bowAim = 0f;
            _bowLoosed = false;
            _swingTimer = 0f;
            _waveTimer = _cheerTimer = 0f;
        }

        /// <summary>The string on the held bow, null for everything else (looked up once per held model).</summary>
        private EnergyBowString HeldBowString()
        {
            if (_bowStringOn != _held)
            {
                _bowStringOn = _held;
                _bowString = _held != null ? _held.GetComponent<EnergyBowString>() : null;
            }

            return _bowString;
        }

        /// <summary>The bow gesture of this frame (<see cref="Animate"/>): the held draw, else a running shot. False
        /// without one. <paramref name="raise"/> lifts the bow arm, <paramref name="draw"/> pulls the string hand.</summary>
        private bool BowGesture(float dt, out float raise, out float draw)
        {
            raise = draw = _bowRaise = 0f;
            float c;
            if (_bowAim > 0f)
            {
                c = AvatarGestures.BowReleaseFraction * _bowAim;
                HeldBowString()?.SetDraw(_bowAim);
            }
            else if (_bowTimer > 0f)
            {
                _bowTimer -= dt;
                c = 1f - Mathf.Clamp01(_bowTimer / AvatarGestures.BowShotSeconds);
                StringFollowsShot(c);
            }
            else
            {
                return false;
            }

            (raise, draw) = AvatarGestures.BowShot(c);
            _bowRaise = raise;
            return true;
        }

        /// <summary>The string during a running shot at progress <paramref name="c"/>: pulled back with the snap draw,
        /// let go once at the release.</summary>
        private void StringFollowsShot(float c)
        {
            var bowString = HeldBowString();
            if (bowString == null || _bowLoosed)
            {
                return;
            }

            if (c < AvatarGestures.BowReleaseFraction)
            {
                bowString.SetDraw(Mathf.Max(0.02f, c / AvatarGestures.BowReleaseFraction));
                return;
            }

            _bowLoosed = true;
            bowString.Loose();
        }

        /// <summary>How level the held item is kept under a bow gesture, as a factor on <c>level</c>. The hunters' bow
        /// (carried level) follows the hand for the whole shot, as it always did. A player's bow is carried tipped up
        /// (<see cref="HeldStances.CarryTip"/>) and eases from that into the hand's own turn as the arm comes up — the
        /// stave upright at the aim, no jump at either end.</summary>
        private float BowLevel => _hold.Stance == HeldStance.Bow ? 1f - _bowRaise : (_bowTimer > 0f ? 0f : 1f);
    }
}
