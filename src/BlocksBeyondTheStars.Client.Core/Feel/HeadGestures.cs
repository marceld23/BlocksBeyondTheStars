// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>
    /// The movements of the head alone (#4779): the shake, the beat of a dance, the look up at the sky, and how they come together
    /// with looking at somebody. A gesture is added to the look, it is not a part of it: before, a head that looked at a player took
    /// the player's direction in place of everything else, and a villager never shook its head at the one it talked to.
    /// Every curve starts and ends at 0. Degrees; a yaw to the figure's right and a pitch down are positive.
    /// </summary>
    public static class HeadGestures
    {
        /// <summary>How far the head swings to each side in a shake.</summary>
        public const float ShakeSwing = 28f;

        /// <summary>How far it goes with the beat of a dance.</summary>
        public const float DanceSwing = 14f;

        /// <summary>How far it tips back to look up at the sky.</summary>
        public const float LookUpTilt = 38f;

        /// <summary>No head turns further than this: a gesture on top of a far look swings about a middle a little nearer.</summary>
        public const float YawLimit = 85f;

        /// <summary>Somebody awake in bed turns the head this far on the pillow …</summary>
        public const float PillowYaw = 30f;

        /// <summary>… and lifts it this far to see somebody at the foot of the bed. It never presses into the pillow.</summary>
        public const float PillowLift = 18f;

        /// <summary>The head shake at <paramref name="progress"/> (0 to 1): from side to side.</summary>
        public static float Shake(float progress)
            => (float)Math.Sin(progress * Math.PI * 5.0) * ShakeSwing * EmoteCurves.Envelope(progress, 0.15f, 0.2f);

        /// <summary>The head's beat in a dance at <paramref name="progress"/>.</summary>
        public static float Dance(float progress)
            => (float)Math.Sin(progress * Math.PI * 6.0) * DanceSwing * EmoteCurves.Envelope(progress, 0.12f, 0.15f);

        /// <summary>How much of the look up plays at <paramref name="progress"/> (0 to 1): the head's tilt and the shading hand share it.</summary>
        public static float LookUp(float progress) => EmoteCurves.Envelope(progress, 0.12f, 0.18f);

        /// <summary>
        /// The head's yaw: the <paramref name="pose"/>'s own (the idle look round) gives way to the <paramref name="look"/> by
        /// <paramref name="blend"/>, and the <paramref name="gesture"/> comes on top, as wide at a full look as without one. The sum
        /// never passes <paramref name="limit"/>, which depends on the figure's clothes (<see cref="People.HeadLimits"/>).
        /// </summary>
        public static float Yaw(float pose, float look, float blend, float gesture, float limit = YawLimit)
        {
            float middle = pose + ((look - pose) * Math.Max(0f, Math.Min(1f, blend)));
            float room = Math.Max(0f, limit - Math.Abs(gesture));
            return Clamp(Clamp(middle, -room, room) + gesture, -limit, limit);
        }

        /// <summary>
        /// Where somebody who lies awake in bed turns the head to look at a point (<paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="z"/>) in the body's own frame: x to its right, y over the crown, z before the face, which is up to the
        /// ceiling. False when there is nowhere sensible to look.
        /// </summary>
        public static bool OnPillow(float x, float y, float z, out float yaw, out float pitch)
        {
            yaw = pitch = 0f;
            float flat = (float)Math.Sqrt((x * x) + (z * z));
            if (z <= 0.05f || flat < 0.05f)
            {
                return false; // under the bed
            }

            yaw = Clamp((float)(Math.Atan2(x, z) * 180.0 / Math.PI), -PillowYaw, PillowYaw);
            pitch = Clamp((float)(-Math.Atan2(y, flat) * 180.0 / Math.PI), 0f, PillowLift);
            return true;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
