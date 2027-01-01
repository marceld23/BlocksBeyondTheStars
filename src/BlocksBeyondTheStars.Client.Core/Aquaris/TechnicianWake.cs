// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>Where a single stone is during the waking scene, from the feet; <see cref="Scale"/> 0 = not there yet.</summary>
    public readonly struct WakePose
    {
        public WakePose(Vector3 at, Quaternion turn, float scale, float glow)
        {
            At = at;
            Turn = turn;
            Scale = scale;
            Glow = glow;
        }

        public Vector3 At { get; }

        public Quaternion Turn { get; }

        public float Scale { get; }

        /// <summary>The light of its signs (<c>_Glow</c>).</summary>
        public float Glow { get; }
    }

    /// <summary>
    /// The timetable of the waking (#4924), without Unity, set to the sound <c>aquaris_wake</c>: a hum alone, eleven notes, a chord. The eye
    /// stone lifts off and slowly turns from white to pink. With every note three stones come up out of the ground, one just after the
    /// other: the ring from its lowest stone to its highest, then the wings, then the halo. Before the chord the eye closes; with the
    /// chord it opens, warm red. Then it shakes itself once. The last moment is exactly the rest pose of <see cref="TechnicianMotion"/>, so the living figure
    /// takes over without a jump. The calm version (Reduced effects) moves nothing: in one second eye and stones grow at their places.
    /// No light goes up faster than <see cref="TechnicianMotion.SlowestFlash"/> in either.
    /// </summary>
    public static class TechnicianWake
    {
        /// <summary>The server's sound that starts the scene, at the middle of the eye stone.</summary>
        public const string Sound = "aquaris_wake";

        /// <summary>The length of the scene.</summary>
        public const float Seconds = 9f;

        /// <summary>The length of the calm version.</summary>
        public const float CalmSeconds = 1f;

        /// <summary>The first note: the first stones come up.</summary>
        public const float FirstStone = 1.2f;

        /// <summary>The time from one note to the next.</summary>
        public const float Beat = 0.56f;

        /// <summary>How many notes there are.</summary>
        public const int Beats = 11;

        /// <summary>The chord after the last note: the eye opens.</summary>
        public const float ChordAt = 7.36f;

        /// <summary>How many stones share a note, and how long each waits for the one before it.</summary>
        public const int StonesPerBeat = 3;

        public const float Stagger = 0.09f;

        /// <summary>How long a stone is on its way.</summary>
        public const float RiseSeconds = 0.9f;

        private const float GlowSeconds = 0.5f;
        private const float ShakeAt = 8.1f;
        private const float EyeClosed = 0.9f;        // how far the eye closes

        /// <summary>The eye stone in the ruins is a whole block; the eye starts that big.</summary>
        public const float EyeBlock = 1f / TechnicianBody.EyeWidth;

        private static readonly int[] TurnOf = Order();

        /// <summary>The place of a stone in the order (0 = the first), by its index in <see cref="TechnicianBody.Stones"/>.</summary>
        public static int OrderOf(int stone) => TurnOf[stone];

        /// <summary>When stone <paramref name="stone"/> comes up.</summary>
        public static float StartOf(int stone) => FirstStone + (Beat * (TurnOf[stone] / StonesPerBeat)) + (Stagger * (TurnOf[stone] % StonesPerBeat));

        /// <summary>The whole length for this player.</summary>
        public static float Length(bool calm) => calm ? CalmSeconds : Seconds;

        /// <summary>The colour of the eye at <paramref name="t"/>: 0 white, ½ pink, 1 red (<see cref="TechnicianEye.Colour"/>).</summary>
        public static float Warmth(float t, bool calm)
            => calm ? Smooth(t / CalmSeconds) : 0.5f * (Smooth((t - 0.4f) / 5.6f) + Smooth((t - ChordAt + 0.2f) / 0.7f));

        /// <summary>The light of the eye at <paramref name="t"/>.</summary>
        public static float EyeLight(float t, bool calm) => TechnicianMotion.EyeGlow * Warmth(t, calm);

        /// <summary>The eye at <paramref name="t"/>: it starts in the eye stone at <paramref name="block"/> (from the feet) as big as that
        /// block and goes to its place, longer when that is further off. <paramref name="lid"/> is its height against its width (it closes and opens).</summary>
        public static WakePose Eye(float t, Vector3 block, bool calm, out float lid)
        {
            lid = 1f;
            var home = TechnicianBody.Pivot(TechnicianGroup.Eye);
            if (calm)
            {
                return new WakePose(home, Quaternion.Identity, 1f, EyeLight(t, true));
            }

            float far = Math.Max(0f, Vector3.Distance(block, home) - 3f);
            float up = Smooth((t - 1.0f) / (2.4f + Math.Min(3f, 0.4f * far)));
            float size = EyeBlock + ((1f - EyeBlock) * Smooth(t / 1.6f));
            lid = 1f - (EyeClosed * (Smooth((t - ChordAt + 0.6f) / 0.5f) - Smooth((t - ChordAt) / 0.45f)));
            return new WakePose(Vector3.Lerp(block, home, up), Quaternion.Identity, size, EyeLight(t, false));
        }

        /// <summary>Stone <paramref name="stone"/> at <paramref name="t"/>.</summary>
        public static WakePose Stone(int stone, float t, bool calm)
        {
            var s = TechnicianBody.Stones[stone];
            var home = TechnicianBody.Pivot(s.Group) + s.Centre;
            if (calm)
            {
                float all = Smooth(t / CalmSeconds);
                return new WakePose(home, s.Turn, all, TechnicianMotion.StoneGlow * all);
            }

            float u = (t - StartOf(stone)) / RiseSeconds;
            if (u <= 0f)
            {
                return new WakePose(Ground(stone), s.Turn, 0f, 0f);
            }

            float way = Smooth(u);
            float turn = (1f - way) * 2.4f * ((stone & 1) == 0 ? 1f : -1f);
            return new WakePose(
                Vector3.Lerp(Ground(stone), home, way),
                Quaternion.Concatenate(s.Turn, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn)),
                Smooth(u / 0.4f),
                TechnicianMotion.StoneGlow * Smooth((t - StartOf(stone) - 0.45f) / GlowSeconds));
        }

        /// <summary>It shakes itself once at the end, in degrees about the way it looks.</summary>
        public static float Shake(float t, bool calm)
        {
            float u = (t - ShakeAt) / (Seconds - ShakeAt);
            return calm || u <= 0f || u >= 1f ? 0f : 5f * MathF.Sin(u * MathF.PI * 4f) * MathF.Sin(u * MathF.PI);
        }

        /// <summary>The spot on the ground a stone comes from.</summary>
        public static Vector3 Ground(int stone)
        {
            float a = stone * 2.39996f; // the golden angle: no two beside each other
            float r = 0.45f + (0.35f * (((stone * 5) % 8) / 7f));
            return new Vector3(r * MathF.Sin(a), 0.06f, r * MathF.Cos(a));
        }

        private static int[] Order()
        {
            var order = new int[TechnicianBody.Stones.Count];
            int next = 0;
            foreach (int stone in Enumerable.Range(0, order.Length)
                         .OrderBy(i => Part(TechnicianBody.Stones[i].Group))
                         .ThenBy(i => TechnicianBody.Stones[i].Centre.Y)
                         .ThenBy(i => i))
            {
                order[stone] = next++;
            }

            return order;
        }

        private static int Part(TechnicianGroup group) => group == TechnicianGroup.Collar ? 0 : group == TechnicianGroup.Halo ? 2 : 1;

        private static float Smooth(float t)
        {
            float u = Math.Max(0f, Math.Min(1f, t));
            return u * u * (3f - (2f * u));
        }
    }
}
