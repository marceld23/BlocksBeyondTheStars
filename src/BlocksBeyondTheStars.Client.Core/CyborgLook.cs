// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pivot of the avatar a cyborg part hangs on: the part turns with it in every pose.</summary>
    public enum CyborgAnchor
    {
        /// <summary>The head, in its own units (1 wide, its front at z = 0.5, its top at y = 0.5).</summary>
        Head,

        /// <summary>The elbows, in metres: the joint at the origin, the forearm below it.</summary>
        ElbowLeft,
        ElbowRight,

        /// <summary>The hands, in metres.</summary>
        HandLeft,
        HandRight,

        /// <summary>The knees, in metres: the joint at the origin, the shin below it.</summary>
        KneeLeft,
        KneeRight,
    }

    /// <summary>What a cyborg wears on the head.</summary>
    public enum CyborgHeadgear
    {
        None,
        Antenna,
        Plate,
        Lamp,
    }

    /// <summary>One extra box of a cyborg: where it hangs, the box in that pivot's frame and its colour (0xRRGGBB).</summary>
    public readonly struct CyborgPart
    {
        public CyborgPart(string name, CyborgAnchor anchor, AvatarBox box, int rgb)
        {
            Name = name;
            Anchor = anchor;
            Box = box;
            Rgb = rgb;
        }

        public string Name { get; }

        public CyborgAnchor Anchor { get; }

        public AvatarBox Box { get; }

        public int Rgb { get; }
    }

    /// <summary>
    /// The look of an implant shop's cyborg trader (#4619): an NPC whose <c>NetNpc.Look</c> is <see cref="LookKey"/>. An
    /// ordinary person — clothes, skin, hair, beard, size and face as the server and the face seed say — with cyborg parts
    /// drawn over the figure: always one to three technical joints, sometimes a metal forearm, a robot eye or something on the
    /// head (an antenna, a plate, a small lamp). The person's own face seed picks them (<see cref="For"/>), so traders differ
    /// and each looks the same on every visit. Friendly by construction: smooth metal caps and small lights over whole skin,
    /// one eye and the mouth always stay the person's own, and no red (the Guardians' colour).
    /// <para>The box list is plain data the Unity side puts on the avatar's pivots once: nothing per frame, no texture, no
    /// light source, the same on every graphics tier. Nothing rides on the wire beyond the look id; an older client shows the
    /// plain person.</para>
    /// </summary>
    public sealed class CyborgLook
    {
        /// <summary>The look id the server sends (<c>CityPosts.CyborgLook</c>).</summary>
        public const string LookKey = "cyborg";

        /// <summary>The dark metal of rings, rods and bolts' beds.</summary>
        public const int DarkMetal = 0x3A3F4A;

        /// <summary>The metals of the caps and plates: steel, brass, white ceramic.</summary>
        public static readonly IReadOnlyList<int> Metals = new[] { 0x9AA6B4, 0xC79A4B, 0xE6EAEE };

        /// <summary>The colours of the small lights: cyan, amber, violet, green. Never red.</summary>
        public static readonly IReadOnlyList<int> Lights = new[] { 0x4FE3FF, 0xFFC44D, 0xB58CFF, 0x7DF0A0 };

        /// <summary>The joints a cyborg may have, bit by bit.</summary>
        public const int JointElbowLeft = 1, JointElbowRight = 2, JointKneeLeft = 4, JointKneeRight = 8;

        /// <summary>The joint sets the seed picks from: one to three, never all four (a person with parts, no robot).</summary>
        private static readonly int[] JointSets =
        {
            JointElbowLeft, JointElbowRight, JointElbowLeft | JointKneeRight, JointElbowRight | JointKneeLeft,
            JointElbowRight | JointKneeRight, JointElbowLeft | JointElbowRight, JointKneeLeft | JointKneeRight | JointElbowLeft,
            JointKneeLeft | JointKneeRight | JointElbowRight,
        };

        private CyborgLook(int joints, int forearmSide, int eyeSide, CyborgHeadgear headgear, int headgearSide, int metal, int light)
        {
            Joints = joints;
            ForearmSide = forearmSide;
            EyeSide = eyeSide;
            Headgear = headgear;
            HeadgearSide = headgearSide;
            Metal = metal;
            Light = light;
            Parts = BuildParts();
        }

        /// <summary>The technical joints (<see cref="JointElbowLeft"/> …): one to three.</summary>
        public int Joints { get; }

        /// <summary>The arm with a metal forearm and hand, always one with a technical elbow: −1 left, 1 right, 0 none.</summary>
        public int ForearmSide { get; }

        /// <summary>The robot eye: −1 left, 1 right, 0 none. The other eye always stays the person's own.</summary>
        public int EyeSide { get; }

        public CyborgHeadgear Headgear { get; }

        /// <summary>The side the antenna or the plate sits on: −1 or 1.</summary>
        public int HeadgearSide { get; }

        public int Metal { get; }

        public int Light { get; }

        /// <summary>The extra boxes, each in the frame of its pivot.</summary>
        public IReadOnlyList<CyborgPart> Parts { get; }

        /// <summary>True for a cyborg's look.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>The selection of the person with face seed <paramref name="seed"/>: the same seed, the same parts.</summary>
        public static CyborgLook For(int seed)
        {
            int joints = JointSets[Roll(seed, 1, JointSets.Length)];
            bool left = (joints & JointElbowLeft) != 0;
            bool right = (joints & JointElbowRight) != 0;
            int side = left && right ? (Roll(seed, 2, 2) == 0 ? -1 : 1) : left ? -1 : 1;
            int forearm = Roll(seed, 3, 2) == 0 ? side : 0;
            int eye = Roll(seed, 4, 3) - 1;
            var headgear = (CyborgHeadgear)Roll(seed, 5, 4);
            int headgearSide = Roll(seed, 6, 2) == 0 ? -1 : 1;
            return new CyborgLook(joints, forearm, eye, headgear, headgearSide, Metals[Roll(seed, 7, Metals.Count)], Lights[Roll(seed, 8, Lights.Count)]);
        }

        /// <summary>One of <paramref name="count"/> choices: a hash of the seed with the choice's own salt, so the choices do
        /// not follow each other (nor the hair and the beard, which read the same seed).</summary>
        private static int Roll(int seed, uint salt, int count)
        {
            uint h = unchecked((uint)seed ^ (salt * 0x9E3779B9u) ^ 0xC1B0A619u);
            h = unchecked((h ^ (h >> 16)) * 0x7FEB352Du);
            h = unchecked((h ^ (h >> 15)) * 0x846CA68Bu);
            return (int)((h ^ (h >> 16)) % (uint)count);
        }

        private CyborgPart[] BuildParts()
        {
            var parts = new List<CyborgPart>();
            foreach (int side in new[] { -1, 1 })
            {
                if ((Joints & (side < 0 ? JointElbowLeft : JointElbowRight)) != 0)
                {
                    AddElbow(parts, side, forearm: side == ForearmSide);
                }

                if ((Joints & (side < 0 ? JointKneeLeft : JointKneeRight)) != 0)
                {
                    AddKnee(parts, side);
                }
            }

            if (EyeSide != 0)
            {
                AddEye(parts, EyeSide);
            }

            AddHeadgear(parts);
            return parts.ToArray();
        }

        /// <summary>A cap over the elbow with a light on its outer side; below it two rings, or a metal forearm and hand.</summary>
        private void AddElbow(List<CyborgPart> parts, int side, bool forearm)
        {
            var elbow = side < 0 ? CyborgAnchor.ElbowLeft : CyborgAnchor.ElbowRight;
            string s = side < 0 ? "L" : "R";
            parts.Add(new CyborgPart("Elbow" + s, elbow, new AvatarBox(0f, 0f, 0f, 0.205f, 0.15f, 0.205f), Metal));
            parts.Add(new CyborgPart("ElbowLight" + s, elbow, new AvatarBox(side * 0.105f, 0f, 0f, 0.03f, 0.07f, 0.07f), Light));
            if (forearm)
            {
                parts.Add(new CyborgPart("Forearm" + s, elbow, AvatarArmourFit.Bracer, Metal));
                parts.Add(new CyborgPart("ForearmRing" + s, elbow, new AvatarBox(0f, -0.25f, 0f, 0.21f, 0.03f, 0.21f), DarkMetal));
                var hand = side < 0 ? CyborgAnchor.HandLeft : CyborgAnchor.HandRight;
                parts.Add(new CyborgPart("Hand" + s, hand, new AvatarBox(0f, -0.06f, 0f, 0.215f, 0.175f, 0.215f), DarkMetal));
                return;
            }

            parts.Add(new CyborgPart("ElbowRingTop" + s, elbow, new AvatarBox(0f, -0.12f, 0f, 0.18f, 0.03f, 0.18f), DarkMetal));
            parts.Add(new CyborgPart("ElbowRingLow" + s, elbow, new AvatarBox(0f, -0.18f, 0f, 0.18f, 0.03f, 0.18f), DarkMetal));
        }

        /// <summary>A cap round the knee with a light in front, and a slim piston down the back of the shin.</summary>
        private void AddKnee(List<CyborgPart> parts, int side)
        {
            var knee = side < 0 ? CyborgAnchor.KneeLeft : CyborgAnchor.KneeRight;
            string s = side < 0 ? "L" : "R";
            parts.Add(new CyborgPart("Knee" + s, knee, new AvatarBox(0f, 0f, 0f, 0.245f, 0.17f, 0.245f), Metal));
            parts.Add(new CyborgPart("KneeRing" + s, knee, new AvatarBox(0f, 0f, 0.115f, 0.13f, 0.11f, 0.04f), DarkMetal));
            parts.Add(new CyborgPart("KneeLight" + s, knee, new AvatarBox(0f, 0f, 0.13f, 0.07f, 0.06f, 0.03f), Light));
            parts.Add(new CyborgPart("ShinPiston" + s, knee, new AvatarBox(0f, -0.2f, -0.11f, 0.05f, 0.26f, 0.05f), DarkMetal));
        }

        /// <summary>A robot eye in a metal ring over one eye. The ring covers the stock eye and pupil wherever the face seed
        /// moved them; the glowing pupil keeps the look of an eye, not of a camera.</summary>
        private void AddEye(List<CyborgPart> parts, int side)
        {
            float x = side * 0.125f;
            parts.Add(new CyborgPart("EyeRing", CyborgAnchor.Head, new AvatarBox(x, 0.075f, 0.53f, 0.24f, 0.2f, 0.08f), Metal));
            parts.Add(new CyborgPart("EyeIris", CyborgAnchor.Head, new AvatarBox(x, 0.075f, 0.56f, 0.16f, 0.13f, 0.05f), DarkMetal));
            parts.Add(new CyborgPart("EyePupil", CyborgAnchor.Head, new AvatarBox(x, 0.075f, 0.58f, 0.09f, 0.08f, 0.04f), Light));
        }

        private void AddHeadgear(List<CyborgPart> parts)
        {
            int side = HeadgearSide;
            switch (Headgear)
            {
                case CyborgHeadgear.Antenna:
                    // An ear piece with a rod and a small light on its tip.
                    parts.Add(new CyborgPart("AntennaFoot", CyborgAnchor.Head, new AvatarBox(side * 0.55f, 0.1f, 0f, 0.13f, 0.26f, 0.26f), Metal));
                    parts.Add(new CyborgPart("AntennaRod", CyborgAnchor.Head, new AvatarBox(side * 0.58f, 0.5f, 0f, 0.05f, 0.7f, 0.05f), DarkMetal));
                    parts.Add(new CyborgPart("AntennaTip", CyborgAnchor.Head, new AvatarBox(side * 0.58f, 0.88f, 0f, 0.11f, 0.11f, 0.11f), Light));
                    return;
                case CyborgHeadgear.Plate:
                    // A smooth plate over the top and the temple of one side, with a small light.
                    parts.Add(new CyborgPart("PlateTop", CyborgAnchor.Head, new AvatarBox(side * 0.31f, 0.58f, 0.08f, 0.52f, 0.17f, 0.74f), Metal));
                    parts.Add(new CyborgPart("PlateTemple", CyborgAnchor.Head, new AvatarBox(side * 0.53f, 0.34f, 0.08f, 0.14f, 0.4f, 0.5f), Metal));
                    parts.Add(new CyborgPart("PlateLight", CyborgAnchor.Head, new AvatarBox(side * 0.6f, 0.36f, 0.14f, 0.04f, 0.1f, 0.16f), Light));
                    return;
                case CyborgHeadgear.Lamp:
                    // A band round the forehead with a little lamp in its middle.
                    parts.Add(new CyborgPart("LampBand", CyborgAnchor.Head, new AvatarBox(0f, 0.36f, 0f, 1.12f, 0.08f, 1.1f), DarkMetal));
                    parts.Add(new CyborgPart("Lamp", CyborgAnchor.Head, new AvatarBox(0f, 0.36f, 0.56f, 0.24f, 0.18f, 0.1f), Metal));
                    parts.Add(new CyborgPart("LampLight", CyborgAnchor.Head, new AvatarBox(0f, 0.36f, 0.61f, 0.16f, 0.11f, 0.03f), Light));
                    return;
                default:
                    return;
            }
        }
    }
}
