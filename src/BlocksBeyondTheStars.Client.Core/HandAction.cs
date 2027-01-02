// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the local player's hand did last, for whatever draws the held item (#4928, #4929): the last shot with its targets, how
    /// far the weapon's pause has run, and whether the hand is digging and where. Only a note of what the controls did: nothing
    /// here decides a hit, a cooldown or a block. Times are the caller's clock (Unity's <c>Time.time</c>), positions are in the
    /// scene's frame.
    /// </summary>
    public sealed class HandAction
    {
        /// <summary>How long after the last note of digging the hand still counts as digging, seconds. The note comes every frame
        /// while the button is held on a block, so this only bridges a slow frame.</summary>
        public const float DiggingHold = 0.2f;

        private static readonly Vector3f[] NoShots = Array.Empty<Vector3f>();
        private float _digAt = float.NegativeInfinity;

        /// <summary>Counts up with every shot, so a drawer sees a new one even when two are close together. 0 = none yet.</summary>
        public int ShotNumber { get; private set; }

        /// <summary>When the last shot left.</summary>
        public float ShotAt { get; private set; } = float.NegativeInfinity;

        /// <summary>The pause the weapon takes after that shot, seconds.</summary>
        public float ShotPause { get; private set; }

        /// <summary>Where each of its shots flies, one entry per shot: one for an ordinary weapon, <see cref="ToolProperties.MaxTargets"/>
        /// for a weapon with several. Shots without a target of their own fly to the first.</summary>
        public IReadOnlyList<Vector3f> ShotTargets { get; private set; } = NoShots;

        /// <summary>Whether that shot met a target or a wall (false: it flies into the open).</summary>
        public bool ShotHit { get; private set; }

        /// <summary>The middle of the face the hand digs at; only meaningful while <see cref="IsDigging"/>.</summary>
        public Vector3f DigPoint { get; private set; }

        /// <summary>The held weapon fired.</summary>
        public void NoteShot(float now, float pause, IReadOnlyList<Vector3f> targets, bool hit)
        {
            ShotNumber++;
            ShotAt = now;
            ShotPause = Math.Max(0f, pause);
            ShotTargets = targets;
            ShotHit = hit;
        }

        /// <summary>The hand digs at <paramref name="point"/> this frame.</summary>
        public void NoteDigging(float now, Vector3f point)
        {
            _digAt = now;
            DigPoint = point;
        }

        /// <summary>Whether the hand digs right now.</summary>
        public bool IsDigging(float now) => now >= _digAt && now - _digAt <= DiggingHold;

        /// <summary>How much of the pause after the last shot is still to run: 1 right after the shot, 0 when the weapon is
        /// ready again.</summary>
        public float PauseLeft(float now)
        {
            if (ShotNumber == 0 || ShotPause <= 0f)
            {
                return 0f;
            }

            float left = 1f - ((now - ShotAt) / ShotPause);
            return left <= 0f ? 0f : left >= 1f ? 1f : left;
        }

        /// <summary>The end points of all shots of one press: the first target, the further ones, and the first again for the
        /// shots left over (<see cref="VolleyRules.TargetOfShot"/>).</summary>
        public static Vector3f[] ShotsTo(ToolProperties? tool, Vector3f first, IReadOnlyList<Vector3f> extras)
        {
            int shots = VolleyRules.FiresVolley(tool) ? tool!.MaxTargets : 1;
            var to = new Vector3f[shots];
            for (int shot = 0; shot < shots; shot++)
            {
                int at = VolleyRules.TargetOfShot(shot, extras.Count + 1);
                to[shot] = at == 0 ? first : extras[at - 1];
            }

            return to;
        }
    }
}
