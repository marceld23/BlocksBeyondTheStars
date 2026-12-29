// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>
    /// The expressions of the blocky stock face (#4778) as plain numbers: what every <see cref="FaceMood"/> and every shape of a
    /// talking mouth does (<see cref="Of"/>, <see cref="Talking"/>), and where the cubes of a given face lie then
    /// (<see cref="Boxes"/>). Units of the head, whose front is at z 0.5.
    /// <para>The mouth only ever moves <b>down</b> from its resting line, because the breather strip or a moustache sits right above
    /// it. The eye is cut from above and below and a thin lid lies on the cut, so a shut eye is a clear line and never an empty face.
    /// The tone is friendly: startled and funny, never afraid, and nobody cries.</para>
    /// </summary>
    public static class FaceExpressions
    {
        /// <summary>How many cubes an expression moves.</summary>
        public const int PartCount = 15;

        /// <summary>How many shapes a talking mouth has (<see cref="Talking"/>).</summary>
        public const int TalkShapes = 5;

        /// <summary>Half the height of an open eye and of a brow.</summary>
        public const float EyeHalf = 0.065f, BrowHalfHeight = 0.025f;

        /// <summary>The upper edge of a pair of glasses (<c>TownLifeLook</c>, the teacher), and of a cyborg's robot eye
        /// (<see cref="CyborgLook"/>).</summary>
        public const float GlassesTop = 0.1775f;

        /// <summary>The mouth opens at most this far; an android's stays above its voice grille.</summary>
        public const float MostOpen = 0.13f, MostOpenGrille = 0.10f;

        /// <summary>How far each half of a player's resting brow reaches over the middle: more than the edge radius of the bar, so no
        /// notch shows between them.</summary>
        public const float BrowOverlap = 0.0205f;

        /// <summary>The visor band of a suit begins here; no brow goes under it.</summary>
        public const float VisorBottom = 0.21f;

        private const float Bar = 0.045f, LidLine = 0.03f, Clear = 0.004f;

        // The lids end this far from the middle of the face, a shut one a little further: two shut eyes that sit close read as one line
        // across it otherwise.
        private const float LidGap = 0.0105f, LidGapShut = 0.018f;

        // Depths: the brow at rest and before the lid, the lid before the pupil, the mouth before a beard and the breather strip.
        private const float BrowRest = 0.5225f, BrowOut = 0.56f, BrowGlasses = 0.592f, LidFront = 0.55f, MouthRest = 0.51f, MouthOut = 0.54f;

        private static readonly FacePose[] Moods = MakeMoods();

        private static readonly FacePose[] Talks =
        {
            new FacePose { MouthWider = -0.15f }, // M: shut
            new FacePose { MouthWider = 0.15f, Open = 0.065f }, // E
            new FacePose { MouthWider = -0.10f, Open = 0.105f }, // A
            new FacePose { MouthWider = -0.45f, Open = 0.09f }, // O
            new FacePose { MouthWider = -0.05f, Open = 0.055f, Teeth = 1f }, // F
        };

        /// <summary>What <paramref name="mood"/> does to a face, at full strength.</summary>
        public static FacePose Of(FaceMood mood) => (int)mood < Moods.Length ? Moods[(int)mood] : default;

        /// <summary>The same for one face: a player in a suit cannot raise the brows, so another part of the face says it.</summary>
        public static FacePose Of(FaceMood mood, in FaceShape face)
        {
            var pose = Of(mood);
            if (face.Suited && mood == FaceMood.Curious)
            {
                pose.BrowL = -0.045f;
                pose.TiltL = -8f;
            }

            if (face.Lower == LowerFace.FullBeard && mood == FaceMood.Smile)
            {
                pose.Open = 0.054f; // a shut smile sinks into the beard and is lost: this one shows the teeth
                pose.Teeth = 1f;
            }

            return pose;
        }

        /// <summary>Shape <paramref name="shape"/> of a talking mouth: 0 M (shut), 1 E, 2 A, 3 O, 4 F (with teeth).</summary>
        public static FacePose Talking(int shape) => Talks[((shape % TalkShapes) + TalkShapes) % TalkShapes];

        /// <summary>Fills <paramref name="into"/> (<see cref="PartCount"/> long, in the order of <see cref="FacePart"/>) with the cubes of
        /// <paramref name="face"/> in <paramref name="pose"/>. A hidden cube has a place and a size too.</summary>
        public static void Boxes(in FaceShape face, in FacePose pose, FaceBox[] into)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Eye(face, pose, side, into);
                into[(int)(side < 0 ? FacePart.BrowL : FacePart.BrowR)] = Brow(face, pose, side);
            }

            Mouth(face, pose, into);
        }

        private static FacePose[] MakeMoods()
        {
            var all = new FacePose[12];
            all[(int)FaceMood.Smile] = new FacePose { BrowL = 0.02f, BrowR = 0.02f, TiltL = 4f, TiltR = 4f, LidLow = 0.28f, MouthWider = 0.35f, Smile = 0.038f };
            all[(int)FaceMood.Joy] = new FacePose { BrowL = 0.055f, BrowR = 0.055f, TiltL = 6f, TiltR = 6f, LidLow = 0.42f, MouthWider = 0.35f, Open = 0.13f, Teeth = 1f };
            all[(int)FaceMood.Surprised] = new FacePose { BrowL = 0.06f, BrowR = 0.06f, Wide = 0.015f, PupilLess = 0.08f, MouthWider = -0.40f, Open = 0.12f };
            all[(int)FaceMood.Curious] = new FacePose { BrowL = -0.015f, BrowR = 0.07f, TiltL = -4f, TiltR = 10f, Wide = 0.01f, MouthWider = -0.25f, Smile = 0.02f, CornerR = 0.02f };
            all[(int)FaceMood.Thinking] = new FacePose { BrowL = -0.02f, BrowR = 0.04f, TiltL = -8f, LidUp = 0.18f, GazeX = 0.035f, GazeY = 0.028f, MouthWider = -0.30f, MouthShift = 0.03f, CornerR = 0.028f };
            all[(int)FaceMood.Worried] = new FacePose { BrowL = 0.02f, BrowR = 0.02f, TiltL = 15f, TiltR = 15f, LidUp = 0.10f, MouthWider = -0.25f, CornerL = 0.022f, CornerR = 0.022f };
            all[(int)FaceMood.Sad] = new FacePose { BrowL = -0.005f, BrowR = -0.005f, TiltL = 18f, TiltR = 18f, LidUp = 0.38f, GazeY = -0.01f, MouthWider = -0.05f, CornerL = 0.036f, CornerR = 0.036f };
            all[(int)FaceMood.Annoyed] = new FacePose { BrowL = -0.04f, BrowR = -0.04f, TiltL = -15f, TiltR = -15f, BrowIn = 0.012f, LidUp = 0.12f, MouthWider = -0.05f, CornerL = 0.026f, CornerR = 0.026f };
            all[(int)FaceMood.Tired] = new FacePose { BrowL = -0.01f, BrowR = -0.01f, TiltL = 6f, TiltR = 6f, LidUp = 0.58f, GazeY = -0.01f, MouthWider = -0.25f };
            all[(int)FaceMood.Focused] = new FacePose { BrowL = -0.03f, BrowR = -0.03f, TiltL = -6f, TiltR = -6f, BrowIn = 0.01f, LidUp = 0.12f, LidLow = 0.15f, GazeY = -0.01f, MouthWider = -0.40f };
            all[(int)FaceMood.Asleep] = new FacePose { BrowL = -0.01f, BrowR = -0.01f, LidUp = 1f, MouthWider = -0.50f };
            return all;
        }

        /// <summary>One eye: the white cut by the lids, the pupil cut with it, the two lids.</summary>
        private static void Eye(in FaceShape face, in FacePose pose, int side, FaceBox[] into)
        {
            bool left = side < 0;
            float x = side * face.EyeX, room = 2f * (face.EyeX - Clear); // no eye crosses the middle of the face
            float width = Math.Min(0.17f + Math.Max(0f, pose.Wide), Math.Max(0.17f, room));
            float low = face.EyeY - EyeHalf - pose.Wide, high = face.EyeY + EyeHalf + pose.Wide;
            float line = 1f - (LidLine / (high - low)); // from here on the lid lies on its line and the rest closes from below
            float shut = Clamp01((pose.LidUp - line) / (1f - line));
            float top = Math.Max(high - ((high - low) * Clamp01(pose.LidUp)), low + LidLine);
            float bottom = Math.Min(low + ((high - low) * Clamp01(pose.LidLow)), top);
            bottom += (top - bottom) * shut;
            float open = top - bottom;
            into[(int)(left ? FacePart.EyeL : FacePart.EyeR)] = Box(x, (top + bottom) * 0.5f, 0.475f, 0.525f, width, Math.Max(open, Clear), open > 0.008f);

            float pw = face.PupilW * (1f - pose.PupilLess), ph = face.PupilH * (1f - pose.PupilLess);
            float reach = Math.Max(0f, Math.Min(((width - pw) * 0.5f) - 0.002f, face.PupilW > 0.11f ? 0.025f : 1f));
            float middle = face.EyeY - 0.015f + (0.19f * pose.PupilLess) + pose.GazeY;
            float under = Math.Max(middle - (ph * 0.5f), bottom + Math.Min(Clear, bottom - low)), over = Math.Min(middle + (ph * 0.5f), top - Math.Min(Clear, high - top));
            into[(int)(left ? FacePart.PupilL : FacePart.PupilR)] = Box(x + Math.Max(-reach, Math.Min(reach, pose.GazeX)),
                (under + over) * 0.5f, 0.515f, 0.545f, pw, Math.Max(over - under, Clear), over - under > 0.008f && open > 0.008f);

            var (lidAt, lid) = Lid(face, side, 0.095f, LidGap + ((LidGapShut - LidGap) * shut));
            into[(int)(left ? FacePart.LidUpL : FacePart.LidUpR)] = Box(lidAt, top + 0.010f, 0.50f, LidFront, lid, 0.022f + (0.012f * Math.Max(shut, Math.Min(1f, pose.LidUp * 2f))), pose.LidUp > 0.03f);
            (lidAt, lid) = Lid(face, side, 0.09f, LidGap);
            into[(int)(left ? FacePart.LidLowL : FacePart.LidLowR)] = Box(lidAt, bottom - 0.007f, 0.50f, LidFront, lid, 0.022f, pose.LidLow > 0.03f && shut < 0.5f);
        }

        /// <summary>The middle and the width of a lid that reaches <paramref name="half"/> to both sides of its eye, less to the inner one
        /// where the eyes sit close: it ends <paramref name="gap"/> from the middle of the face.</summary>
        private static (float X, float Width) Lid(in FaceShape face, int side, float half, float gap)
        {
            float inner = Math.Max(face.EyeX - half, gap), outer = face.EyeX + half;
            return (side * (inner + outer) * 0.5f, outer - inner);
        }

        /// <summary>One brow. A player's two are one bar at rest and part with the first movement.</summary>
        private static FaceBox Brow(in FaceShape face, in FacePose pose, int side)
        {
            float raise = side < 0 ? pose.BrowL : pose.BrowR, tilt = side < 0 ? pose.TiltL : pose.TiltR;
            float moved = Clamp01(((Math.Abs(pose.BrowL) + Math.Abs(pose.BrowR)) / 0.02f) + ((Math.Abs(pose.TiltL) + Math.Abs(pose.TiltR)) / 6f) + (pose.BrowIn / 0.01f));
            float inner, outer;
            if (face.OneBrow)
            {
                inner = -BrowOverlap + (moved * (BrowOverlap + 0.012f));
                outer = face.BrowW * 0.5f;
            }
            else
            {
                float half = Math.Min(0.085f * face.BrowW / 0.38f, face.EyeX - 0.0125f);
                inner = face.EyeX - half;
                outer = face.EyeX + half;
            }

            float width = outer - inner, along = (inner + outer) * 0.5f;
            along -= Math.Min(pose.BrowIn, Math.Max(0f, inner - Clear));
            float y = face.BrowY + raise;
            if (face.Suited)
            {
                float lean = Math.Abs((float)Math.Sin(tilt * Math.PI / 180.0)) * width * 0.5f;
                y = Math.Min(y, Math.Max(VisorBottom, face.BrowY + BrowHalfHeight) - BrowHalfHeight - lean);
            }

            float front = face.Glasses ? BrowGlasses : BrowRest + ((BrowOut - BrowRest) * moved);
            var box = Box(side * along, y, 0.4775f, front, width, BrowHalfHeight * 2f, shown: true);
            box.Roll = -side * tilt;
            return box;
        }

        /// <summary>The mouth: one bar; a smile or a frown in three; or an open one, lips round a dark inside, with a plain bar of
        /// teeth.</summary>
        private static void Mouth(in FaceShape face, in FacePose pose, FaceBox[] into)
        {
            float shift = pose.MouthShift, width = face.MouthW * (1f + pose.MouthWider);
            if (face.Lower is LowerFace.Moustache or LowerFace.FullBeard)
            {
                width = Math.Min(width, face.MouthW + 0.04f - (2f * Math.Abs(shift))); // between the moustache's tips, the beard's cheeks
            }

            float open = Math.Min(pose.Open, face.Lower == LowerFace.Grille ? MostOpenGrille : MostOpen);
            float top = face.MouthY + (Bar * 0.5f);
            float bent = Math.Max(pose.Smile, Math.Max(Math.Abs(pose.CornerL), Math.Abs(pose.CornerR)));
            float moved = Clamp01((Math.Abs(pose.MouthWider) / 0.1f) + (bent / 0.01f) + (open / 0.02f) + (Math.Abs(shift) / 0.01f));
            float front = MouthRest + ((MouthOut - MouthRest) * moved);
            bool gapes = open > Bar + 0.001f, bends = !gapes && bent > 0.001f;

            into[(int)FacePart.Mouth] = gapes
                ? Box(shift, top - (open * 0.5f), 0.47f, front, width, open, shown: true)
                : Box(shift, face.MouthY - (bends ? pose.Smile : 0f), 0.47f, front, bends ? width * 0.55f : width, Bar, shown: true);
            float corner = (width * 0.275f) + 0.002f;
            into[(int)FacePart.MouthL] = Box(shift - (width * 0.3625f), face.MouthY - pose.CornerL, 0.47f, front, corner, Bar, bends);
            into[(int)FacePart.MouthR] = Box(shift + (width * 0.3625f), face.MouthY - pose.CornerR, 0.47f, front, corner, Bar, bends);

            float lip = 0.011f, inside = Math.Max(0.02f, open - (2f * lip));
            into[(int)FacePart.MouthIn] = Box(shift, top - lip - (inside * 0.5f), 0.50f, front + 0.005f, width - (2f * lip), inside, gapes);
            float teeth = Math.Min(0.032f, inside);
            into[(int)FacePart.Teeth] = Box(shift, top - lip - (teeth * 0.5f), 0.51f, front + 0.010f, width - (2f * lip) - 0.014f, teeth, gapes && pose.Teeth > 0.5f);
        }

        private static FaceBox Box(float x, float y, float back, float front, float w, float h, bool shown)
            => new FaceBox { X = x, Y = y, Z = (back + front) * 0.5f, W = w, H = h, D = front - back, Shown = shown };

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
