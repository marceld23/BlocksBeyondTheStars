// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a hanging climber is doing this frame — each tires the grip at its own rate.</summary>
    public enum ClimbMotion : byte
    {
        Hang = 0,
        Up = 1,
        Side = 2,
        Down = 3,
    }

    /// <summary>
    /// The wall climber's tuning (#2189): how fast the hands move and how fast a climb tires the body. The grip itself is the
    /// shared <see cref="BodyStamina"/> (#3373) that sprinting spends too: below <see cref="BodyStamina.SlowBelow"/> the climb
    /// slows, below <see cref="BodyStamina.StrainBelow"/> the body strains (a tremble and a breath), and at 0 the climber
    /// slides down slowly instead of falling. Holding on is a held button (#2384): letting go of Jump slides the climber down
    /// too (<see cref="SlideSpeedFor"/>). Client-only like all on-foot movement: nothing is saved or sent.
    /// <para>Tiring scales with the world's gravity, so an asteroid lets you climb several times further than a heavy
    /// planet; slippery walls tire twice as fast, and worn climbing gear takes a share of the drain away. The stamina comes
    /// back only at rest (<see cref="BodyStamina.Rest"/>) — never in the air, so letting go and grabbing again is no trick.</para>
    /// </summary>
    public static class ClimbGrip
    {
        /// <summary>A fresh grab needs more stamina left than this.</summary>
        public const float GrabMinimum = 0.2f;

        /// <summary>A slippery wall tires the grip this many times as fast.</summary>
        public const float SlipperyFactor = 2f;

        /// <summary>A wall wet from the rain tires the grip this many times as fast (#3827): at 1 g a rested climber gets
        /// three blocks up it (18 / factor) and then slides down.</summary>
        public const float WetFactor = 6f;

        /// <summary>Whether what falls from the sky wets a wall: rain, drizzle and acid rain — not snow, hail, dust or ash.</summary>
        public static bool RainWets(string? precipitation) => precipitation is "rain" or "drizzle" or "acid";

        /// <summary>Climbing speeds at full grip, m/s. The ladder stays at its own 4 m/s.</summary>
        public const float UpSpeed = 2.0f;
        public const float DownSpeed = 2.5f;
        public const float SideSpeed = 1.8f;

        /// <summary>The slide of an empty grip, m/s — far below the safe-landing speed, so it never hurts.</summary>
        public const float SlideSpeed = 2.5f;

        /// <summary>The slide of a climber who let go of Jump (#2384), m/s — quicker than a spent grip's, still far below
        /// the safe-landing speed.</summary>
        public const float ReleaseSlideSpeed = 4f;

        /// <summary>Seconds after letting go before a new grab — so a let-go is not caught again at once.</summary>
        public const float RegrabCooldown = 0.4f;

        /// <summary>How long a pull-up over a ledge takes.</summary>
        public const float PullUpSeconds = 0.35f;

        /// <summary>
        /// How fast a climber on the wall slides down this frame (#2384), m/s, 0 = no slide. Holding on is a held button
        /// (Jump): letting go of it slides at <see cref="ReleaseSlideSpeed"/>, a spent grip that is still held slides at
        /// the slower <see cref="SlideSpeed"/>, and a held grip with strength left holds.
        /// </summary>
        public static float SlideSpeedFor(bool holding, bool exhausted)
        {
            if (!holding)
            {
                return ReleaseSlideSpeed;
            }

            return exhausted ? SlideSpeed : 0f;
        }

        /// <summary>Stamina spent per second at 1 g on a normal wall without gear.</summary>
        public static float BaseDrain(ClimbMotion motion) => motion switch
        {
            ClimbMotion.Up => 0.10f,
            ClimbMotion.Side => 0.07f,
            ClimbMotion.Down => 0.03f,
            _ => 0.04f,
        };

        /// <summary>Stamina spent per second: <see cref="BaseDrain"/> × the world's gravity factor × slippery (or wet,
        /// #3827: a plain hold on a wall the rain reaches) × (1 − gear).</summary>
        public static float DrainPerSecond(ClimbMotion motion, float gravityFactor, ClimbSurface surface, float gearGrip, bool wet = false)
        {
            float g = Math.Max(0.2f, Math.Min(2.5f, gravityFactor));
            float slip = surface == ClimbSurface.Slippery ? SlipperyFactor : wet && surface == ClimbSurface.Normal ? WetFactor : 1f;
            float gear = 1f - Math.Max(0f, Math.Min(SuitEquipment.MaxClimbGrip, gearGrip));
            return BaseDrain(motion) * g * slip * gear;
        }

        /// <summary>Seconds of <paramref name="motion"/> a full stamina lasts (what the tuning and the manual quote).</summary>
        public static float SecondsFromFull(ClimbMotion motion, float gravityFactor, ClimbSurface surface, float gearGrip, bool wet = false)
            => 1f / DrainPerSecond(motion, gravityFactor, surface, gearGrip, wet);

        /// <summary>Tires <paramref name="stamina"/> for <paramref name="dt"/> seconds of hanging on;
        /// <paramref name="bodyFactor"/> is the cyber legs' share (<c>BodyUpgrades.StaminaDrainFactor</c>, #4543).</summary>
        public static void Drain(BodyStamina stamina, float dt, ClimbMotion motion, float gravityFactor, ClimbSurface surface, float gearGrip,
            bool wet = false, float bodyFactor = 1f)
            => stamina.Spend(dt * bodyFactor * DrainPerSecond(motion, gravityFactor, surface, gearGrip, wet));
    }
}
