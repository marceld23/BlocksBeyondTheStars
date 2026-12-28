// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The escort cruiser's look (#3900) in numbers: how the flight view recognises the boss among the cruisers, and how big its
    /// brackets, its plumes and its explosion are. The ship itself is <see cref="EscortCruiserHull"/> (#4739); every size here
    /// follows that hull, in flight units.
    /// </summary>
    public static class EscortCruiserLook
    {
        /// <summary>The wire kind the boss shares with the plain cruiser.</summary>
        public const string Kind = "Cruiser";

        /// <summary>A cruiser at least this big is drawn as the boss even when no boss status named it (a status lost
        /// on the way, a server that sends none): the plain cruiser has scale 1, the boss
        /// <see cref="EscortCruiserRules.ModelScale"/>.</summary>
        public const float BossScaleFrom = 2f;

        /// <summary>Whether a space entity is drawn as the escort cruiser: a cruiser a live boss status names, or one
        /// that is simply as big as the boss.</summary>
        public static bool IsEscortCruiser(string? kind, float scale, bool namedByBossStatus)
            => string.Equals(kind, Kind, StringComparison.Ordinal) && (namedByBossStatus || scale >= BossScaleFrom);

        /// <summary>The boss's rough radius in the flight frame, where the whole ship must fit (scan box, enrage flash, explosion):
        /// half its length with a little air, like every voxel ship's. The plain cruiser's is 4.5. What a pilot sees of it is
        /// <see cref="EscortCruiserSight"/>.</summary>
        public static float TargetRadius(Vector3f halfSize) => 1.1f * Math.Max(halfSize.X, Math.Max(halfSize.Y, halfSize.Z));

        /// <summary>The explosion's size factor — the plain cruiser's is 2.2. It grows slower than the ship, so the flash of the
        /// boss's end stays a picture and not a white screen.</summary>
        public static float ExplosionScale(Vector3f halfSize) => 2.2f + (0.12f * TargetRadius(halfSize));

        /// <summary>The size of an engine's plume: the size every ship in flight gives an engine of that many nozzles
        /// (<see cref="ShipExhausts.Exhaust.Size"/>), hotter (longer, wider) once enraged.</summary>
        public static float PlumeSize(float engineSize, bool enraged) => Math.Max(1f, engineSize) * (enraged ? 1.45f : 1f);

        /// <summary>How brightly the windows (and the engines' cores) glow at <paramref name="time"/>, 0 … 1: a calm,
        /// steady red in the first phase; brighter and pulsing once enraged. With reduced motion the enraged glow is the
        /// brighter level without the pulse.</summary>
        public static float Glow(bool enraged, float time, bool reducedMotion)
        {
            if (!enraged)
            {
                return 0.35f;
            }

            return reducedMotion ? 0.85f : 0.7f + (0.3f * (0.5f + (0.5f * (float)Math.Sin(time * 7.0))));
        }
    }

    /// <summary>
    /// The mega laser's warning (#3900) in numbers: the aiming line from the barrel to the targeted ship while the shot
    /// charges. It pulses, and faster the closer the shot comes — the countdown a pilot reads without a number — and it
    /// is drawn for every pilot, strongest for the one it points at.
    /// </summary>
    public static class MegaLaserAim
    {
        /// <summary>The line's pulse rate when the charge starts and just before it fires (pulses per second).</summary>
        public const float PulseStartHz = 1.5f, PulseEndHz = 7f;

        /// <summary>The line fades in over this share of the charge instead of popping up.</summary>
        public const float FadeInShare = 0.06f;

        /// <summary>Whether a heavy shot's style is the mega laser.</summary>
        public static bool IsMegaLaser(string? style)
            => string.Equals(style, SpaceCombatRules.HeavyStyleMegaLaser, StringComparison.Ordinal);

        /// <summary>How many pulses the line has made at <paramref name="t"/> (0 … 1 of a charge of
        /// <paramref name="seconds"/>): the rate rises evenly from <see cref="PulseStartHz"/> to <see cref="PulseEndHz"/>.</summary>
        public static float Pulses(float t, float seconds)
        {
            float u = Clamp01(t);
            return Math.Max(0f, seconds) * ((PulseStartHz * u) + ((PulseEndHz - PulseStartHz) * u * u * 0.5f));
        }

        /// <summary>The line's opacity at <paramref name="t"/> (0 … 1 of the charge): for the pilot it points at
        /// (<paramref name="atMe"/>) clearly stronger than for a bystander at every moment, pulsing between about half
        /// and full — steady under reduced motion.</summary>
        public static float Alpha(float t, float seconds, bool atMe, bool reducedMotion)
        {
            float u = Clamp01(t);
            float peak = atMe ? 0.95f : 0.45f;
            float wave = reducedMotion ? 1f : 0.55f + (0.45f * (0.5f + (0.5f * (float)Math.Cos(Pulses(u, seconds) * 2.0 * Math.PI))));
            float fadeIn = FadeInShare > 0f ? Clamp01(u / FadeInShare) : 1f;
            return peak * wave * fadeIn;
        }

        /// <summary>The line's width in flight units: thin, a little thicker for the pilot it points at, and swelling
        /// toward the shot.</summary>
        public static float Width(float t, bool atMe) => (atMe ? 0.22f : 0.13f) * (1f + (0.8f * Clamp01(t)));

        /// <summary>The whole seconds left to show beside the warning (3, 2, 1) for <paramref name="remaining"/> seconds
        /// of charge; 0 once it fired.</summary>
        public static int Countdown(float remaining)
            => remaining <= 0f || float.IsNaN(remaining) ? 0 : (int)Math.Ceiling(Math.Min(remaining, 99f));

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));
    }
}
