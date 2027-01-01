// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Floating
{
    /// <summary>A place for the middle of a pattern: where, how big, and how it is tipped and turned (degrees; positive tips the front
    /// down and turns it to the right).</summary>
    public readonly struct FloatPlace
    {
        public FloatPlace(Vector3 at, float scale, float pitch = 0f, float yaw = 0f)
        {
            At = at;
            Scale = scale;
            Pitch = pitch;
            Yaw = yaw;
        }

        public Vector3 At { get; }

        public float Scale { get; }

        public float Pitch { get; }

        public float Yaw { get; }
    }

    /// <summary>What a figure does, as far as its floating stones care.</summary>
    public enum FloatBody
    {
        /// <summary>It stands, walks, jumps or swims.</summary>
        Free,

        /// <summary>It climbs, sits, drives or carries a block: the stones wait small over the shoulder.</summary>
        Busy,

        /// <summary>It hangs under a glider or lies in bed: no stones.</summary>
        Away,
    }

    /// <summary>
    /// Where a floating item hangs (#4928). In first person: a weapon as an open frame round the crosshair, a tool low at the right; both
    /// hands stay empty. On a figure: beside the head, in front, so it can be seen from behind and covers nobody's crosshair. The numbers
    /// are measured by <c>FloatViewTests</c>.
    /// </summary>
    public static class FloatPlaces
    {
        /// <summary>A figure farther away than this keeps its stones still, metres.</summary>
        public const float StillBeyond = 48f;

        /// <summary>How fast the stones change their place on a figure, metres a second.</summary>
        public const float FigureSpeed = 4f;

        /// <summary>What a wall in front leaves free before the eye, metres.</summary>
        public const float WallGap = 0.06f;

        /// <summary>The nearest the stones may come to the eye, as a share: in front of the camera's near plane.</summary>
        public const float NearestShare = 0.22f;

        private static readonly FloatPlace FrontPlace = new FloatPlace(new Vector3(0f, 0f, 0.80f), 1f);
        private static readonly FloatPlace SidePlace = new FloatPlace(new Vector3(0.20f, -0.13f, 0.66f), 0.72f, 4f, -10f);

        /// <summary>The robot companion: from its feet, for a robot of size 1.</summary>
        public static readonly FloatPlace Robot = new FloatPlace(new Vector3(0.35f, 1.10f, 0.60f), 1f);

        private static readonly FloatPlace Beside = new FloatPlace(new Vector3(0.55f, 1.60f, 0.80f), 1f);
        private static readonly FloatPlace OverLeft = new FloatPlace(new Vector3(-0.60f, 1.60f, 0.40f), 1f);
        private static readonly FloatPlace Narrow = new FloatPlace(new Vector3(0.33f, 1.70f, 0.60f), 0.8f);
        private static readonly FloatPlace Shoulder = new FloatPlace(new Vector3(0.46f, 1.95f, 0.10f), 0.6f);

        /// <summary>In first person, from the eye at the reference field of view. <paramref name="forward"/> 0..1 is
        /// <see cref="FloatMotion.Forward"/>.</summary>
        public static FloatPlace InView(FloatPattern pattern, float forward)
        {
            if (!pattern.Front)
            {
                return SidePlace;
            }

            // The triangle is the smaller frame: as far forward as the ring it would close round the crosshair.
            float push = pattern.Kind == HeldFloatProperties.Ring ? 0.30f : 0.15f;
            return new FloatPlace(FrontPlace.At + new Vector3(0f, 0f, push * forward), FrontPlace.Scale);
        }

        /// <summary>How many lines of sight ask for a wall: the middle and the outer edge on four sides.</summary>
        public const int Probes = 5;

        /// <summary>The point line of sight <paramref name="probe"/> runs to, from the eye: a little beyond the foremost stone.</summary>
        public static Vector3 ProbeEnd(FloatPattern pattern, FloatPlace place, int probe)
        {
            float side = pattern.Reach * place.Scale;
            return place.At + new Vector3(probe == 1 ? side : probe == 2 ? -side : 0f, probe == 3 ? side : probe == 4 ? -side : 0f, (pattern.Nose * place.Scale) + WallGap);
        }

        /// <summary>How much the whole picture is drawn toward the eye when a line of sight of <paramref name="length"/> metres meets a
        /// wall after <paramref name="hit"/>. Moved and shrunk alike, the stones look exactly the same.</summary>
        public static float ShareBefore(float hit, float length)
        {
            float share = hit / length;
            return share >= 1f ? 1f : share < NearestShare ? NearestShare : share;
        }

        /// <summary>On a figure, from its feet; null = they are not shown. <paramref name="overShoulder"/>: the own figure, seen over the
        /// right shoulder; there the right side is where the crosshair is. <paramref name="narrow"/>: a wall is where they would hang.</summary>
        public static FloatPlace? OnFigure(FloatBody body, bool overShoulder, bool narrow) => body switch
        {
            FloatBody.Away => null,
            FloatBody.Busy => overShoulder ? Mirrored(Shoulder) : Shoulder,
            _ when overShoulder => narrow ? Mirrored(Shoulder) : OverLeft,
            _ => narrow ? Narrow : Beside,
        };

        /// <summary>Where a figure's stones want to hang, to ask whether a wall is in the way.</summary>
        public static Vector3 Wanted(bool overShoulder) => (overShoulder ? OverLeft : Beside).At;

        private static FloatPlace Mirrored(FloatPlace p) => new FloatPlace(new Vector3(-p.At.X, p.At.Y, p.At.Z), p.Scale, p.Pitch, -p.Yaw);
    }
}
