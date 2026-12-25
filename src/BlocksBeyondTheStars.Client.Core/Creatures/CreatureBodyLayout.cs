// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where every part of a rolled standard animal sits, in units (u = half its size; Z forward, Y up, the ground at 0): the
    /// torso boxes from the rump to the chest, the belly line, the neck, the head's joint, the legs, the tail.
    /// <para>
    /// The torso is one body: neighbouring boxes run <see cref="Overlap"/> into each other, meet at the same cross-section
    /// and differ a little in height and width, so no flat seam shows. The whole animal lies centred on its position, and
    /// nothing in front of it reaches further than the head reach the server believes in
    /// (<see cref="BodyTraits.Reach"/>) — a long neck or snout shortens the torso instead.
    /// </para>
    /// Unity-free: <c>CreatureBuilder.Stance.cs</c> and its neighbours draw it, plain .NET tests check it.
    /// </summary>
    public sealed class CreatureBodyLayout
    {
        /// <summary>How far two torso boxes run into each other, as a share of a box.</summary>
        public const float Overlap = 0.1f;

        /// <summary>How far belly bands and coat patches stand out of the body (units): enough that they never flicker
        /// against it, too little to see an edge.</summary>
        public const float Proud = 0.016f;

        private const float FrontRoom = 0.04f;    // what is kept free of the head reach
        private const float NeckRoot = 0.24f;     // how deep the neck starts inside the chest
        private const float ShortestTorso = 0.8f;
        private const float TailBeyond = 0.36f;   // how far a tail may stand out behind the reach (the old straight tail did 0.38)
        private const float TailRoot = 0.12f;     // how deep the tail starts inside the rump
        private const float ThighFill = 0.75f;    // how much of the way from hip to hip the thighs may cover

        private readonly float _balance;

        /// <summary>The build and its proportions.</summary>
        public CreatureBuild Build { get; }

        public BuildShape Shape { get; }

        /// <summary>The torso boxes as planned, back to belly; 0 is the rump. Drawn are the two halves of each,
        /// <see cref="Coat"/> and <see cref="Belly"/>.</summary>
        public BodyBox[] Torso { get; }

        /// <summary>The upper half of every torso box, from the <see cref="BellyLine"/> to the back, with a chest and a rump that
        /// round off.</summary>
        public BodyBox[] Coat { get; }

        /// <summary>The pale lower half: inside the coat's outline, narrower below, going up at the chest and the rump.</summary>
        public BodyBox[] Belly { get; }

        /// <summary>The height up to which the belly is pale, the same on every box.</summary>
        public float BellyLine { get; }

        /// <summary>The height down to which a dark back reaches, the same on every box and above the belly.</summary>
        public float CapeLine { get; }

        /// <summary>The first neck joint, or the head's own on a body without a neck.</summary>
        public float NeckY { get; }

        public float NeckZ { get; }

        /// <summary>The step from one neck joint to the next (and to the head).</summary>
        public float LinkY { get; }

        public float LinkZ { get; }

        /// <summary>The head's joint.</summary>
        public float HeadY => NeckY + (LinkY * Shape.NeckLinks);

        public float HeadZ => NeckZ + (LinkZ * Shape.NeckLinks);

        /// <summary>The middle of the skull (with its jaw), measured from the head's joint.</summary>
        public float SkullY { get; }

        public float SkullZ { get; }

        /// <summary>The front-most point of the animal.</summary>
        public float Nose => HeadZ + SkullZ + (Shape.HeadD * 0.5f) + Snout;

        /// <summary>How far the muzzle or beak stands out of the skull.</summary>
        public float Snout { get; }

        /// <summary>The root of the tail, a little inside the rump.</summary>
        public float TailY { get; }

        public float TailZ => Rear + TailRoot;

        /// <summary>Length of a leg: the height of the hips above the ground.</summary>
        public float LegLength { get; }

        public float Rear => Torso[0].Rear;

        public float Front => Torso[Torso.Length - 1].Front;

        private CreatureBodyLayout(CreatureBuild build, BuildShape shape, in BodyTraits t, float snout)
        {
            Build = build;
            Snout = snout;

            // The head hangs on its joint a little behind and below its middle; without a neck it is pushed into the chest.
            bool neck = shape.NeckLinks > 0;
            SkullY = neck ? shape.HeadH * 0.14f : 0f;
            SkullZ = neck ? shape.HeadD * 0.26f : shape.HeadD * 0.5f;
            double rise = shape.NeckDeg * Math.PI / 180.0;
            float link = neck ? shape.NeckLength / shape.NeckLinks : 0f;
            LinkY = (float)Math.Sin(rise) * link;
            LinkZ = (float)Math.Cos(rise) * link;

            float root = neck ? NeckRoot : 0.12f;
            float ahead = (LinkZ * shape.NeckLinks) + SkullZ + (shape.HeadD * 0.5f) + snout - root;
            float torso = Fit(t, ahead, ref shape, out float rear);
            FitThighs(t.Legs / 2, torso, ref shape);
            Shape = shape;
            Torso = LayTorso(shape, t.Segments, rear, torso);
            Coat = new BodyBox[Torso.Length];
            Belly = new BodyBox[Torso.Length];

            float front = rear + torso;
            NeckZ = front - root;
            NeckY = shape.Clearance + shape.Chest.Lift + (shape.Chest.Height * RootHeight(build));
            BellyLine = shape.Clearance + (shape.Chest.Height * t.Vary(CreatureStance.SaltHeight + 100u, 0.26f, 0.40f));
            float lowestBack = Math.Min(shape.Waist.Top, Math.Min(shape.Chest.Top, shape.Rump.Top));
            CapeLine = Math.Max(BellyLine + 0.1f, shape.Clearance + (0.55f * lowestBack));
            TailY = shape.Clearance + shape.Rump.Lift + (shape.Rump.Height * TailHeight(build));
            LegLength = shape.Clearance + (0.42f * Math.Min(shape.Chest.Top, shape.Rump.Top));
            for (int i = 0; i < Torso.Length; i++)
            {
                TrunkHalves.Cut(Torso, i, BellyLine, out Coat[i], out Belly[i]);
            }

            _balance = t.Legs is 2 or 3 ? Balance(t) : 0f;
        }

        /// <summary>
        /// How long the torso is and where it begins, so that the animal lies centred on its position and stays in its room:
        /// what is ahead of the torso (<paramref name="ahead"/>) inside the head reach, the tail no further out than the old
        /// one was. When it is too long the torso gives way first, down to two thirds; then the animal moves forward as far as
        /// the head may; the rest is taken off the tail.
        /// </summary>
        private static float Fit(in BodyTraits t, float ahead, ref BuildShape shape, out float rear)
        {
            float reach = t.Reach - FrontRoom, tail = t.Tail ? TailRun(shape) : 0f;
            float torso = 1.1f * t.Segments * shape.Length, shortest = Math.Min(ShortestTorso, torso);
            torso = Math.Max(shortest, Math.Min(torso, (2f * reach) - ahead));
            float over = ahead + torso + tail - ((2f * reach) + TailBeyond);
            if (tail > 0f && over > 0f)
            {
                torso = Math.Max(Math.Max(shortest, torso * 0.66f), torso - over);
            }

            rear = -(torso + ahead) * 0.5f;
            if (tail > 0f)
            {
                rear = Math.Max(rear, Math.Min(tail - reach - TailBeyond, reach - ahead - torso));
                float free = rear + reach + TailBeyond;
                shape.TailLength *= Math.Min(1f, (free + TailRoot) / (tail + TailRoot));
            }

            return torso;
        }

        /// <summary>
        /// Room between the thighs: on a body of one piece the front and the hind ones ran into each other and one saw a wall of
        /// legs instead of a trunk. The thighs get slimmer first, then the whole legs. No thigh is wider than its side of the body
        /// can hide, either: a big animal's stood beside a slim rump.
        /// </summary>
        private static void FitThighs(int rows, float length, ref BuildShape s)
        {
            const float Slimmest = 1.15f; // a thigh stays thicker than its shin
            const float Widest = 0.66f;   // as a share of the body's width
            if (rows < 2)
            {
                return;
            }

            s.ThighFront = Math.Min(s.ThighFront, Widest * s.Chest.Width / s.LegThick);
            s.ThighBack = Math.Min(s.ThighBack, Widest * s.Rump.Width / s.LegThick);
            for (int i = 0; i < 60; i++)
            {
                float step = (length - (2f * HipEdge(length, s.LegThick))) / (rows - 1);
                float deep = s.LegThick * ((s.ThighFront * ThighDepth(false)) + (s.ThighBack * ThighDepth(true))) * 0.5f;
                if (deep <= step * ThighFill)
                {
                    return;
                }

                if (Math.Min(s.ThighFront, s.ThighBack) > Slimmest)
                {
                    s.ThighFront *= 0.97f;
                    s.ThighBack *= 0.97f;
                }
                else
                {
                    s.LegThick *= 0.97f;
                }
            }
        }

        /// <summary>How deep a thigh is along the body, as a share of its width.</summary>
        public static float ThighDepth(bool hind) => hind ? 1.3f : 1.12f;

        /// <summary>How far the first and the last hip lie inside the ends of the torso.</summary>
        private static float HipEdge(float length, float thick) => Math.Min(length * 0.25f, Math.Max(length * 0.17f, thick * 1.4f));

        /// <summary>How far a tail stands out behind the rump.</summary>
        private static float TailRun(in BuildShape s)
        {
            double run = 0.0;
            for (int i = 0; i < s.TailLinks; i++)
            {
                run += Math.Cos(s.TailSlope(i) * Math.PI / 180.0) * s.TailLength / s.TailLinks;
            }

            return Math.Max(0.01f, (float)run - TailRoot);
        }

        /// <summary>The layout of a species for a snout of this length.</summary>
        public static CreatureBodyLayout For(in BodyTraits t, CreatureBuild build, in BuildShape shape, float snout)
            => new CreatureBodyLayout(build, shape, t, Math.Max(0f, snout));

        /// <summary>The body's cross-section at a place along it, as drawn: half the width, belly and back.</summary>
        public void Across(float z, out float halfWidth, out float bottom, out float top)
        {
            int at = BoxAt(z);
            halfWidth = Coat[at].WidthAt(z) * 0.5f;
            bottom = Math.Min(Belly[at].BottomAt(z), BellyLine);
            top = Coat[at].TopAt(z);
        }

        /// <summary>Where the weight of a two-legged animal lies along its body: trunk, head and neck, and the tail that stands out
        /// behind as a counterweight.</summary>
        private float Balance(in BodyTraits t)
        {
            float sum = 0f, turned = 0f;
            void Add(float mass, float z)
            {
                sum += mass;
                turned += mass * z;
            }

            foreach (var box in Torso)
            {
                float mass(float z) => box.WidthAt(z) * (box.TopAt(z) - box.BottomAt(z));
                float back = mass(box.Rear), fore = mass(box.Front);
                Add((back + fore) * 0.5f * box.Size.Z, box.At.Z + (box.Size.Z * (fore - back) / (6f * (fore + back))));
            }

            Add(Shape.HeadW * Shape.HeadH * (Shape.HeadD + (Snout * 0.4f)) * t.Heads, HeadZ + SkullZ + (Snout * 0.2f));
            Add(Shape.NeckWidth * Shape.NeckWidth * Shape.NeckLength * t.Heads, (NeckZ + HeadZ) * 0.5f);
            if (t.Tail)
            {
                Add(Shape.TailThick * Shape.TailThick * Shape.TailLength * 0.5f, TailZ - (Shape.TailLength * 0.4f));
            }

            return turned / sum;
        }

        /// <summary>The torso box over a place along the body.</summary>
        public int BoxAt(float z)
        {
            int best = 0;
            for (int i = 1; i < Torso.Length; i++)
            {
                best = Math.Abs(z - Torso[i].At.Z) < Math.Abs(z - Torso[best].At.Z) ? i : best;
            }

            return best;
        }

        /// <summary>Where a pair of legs stands along the body: the front pair under the chest, the hind pair under the rump,
        /// the others between them; a single pair under the middle of the weight, a little behind it, because its feet reach
        /// forward.</summary>
        public float HipZ(int row, int rows)
        {
            float length = Front - Rear;
            if (rows <= 1)
            {
                float sole = Shape.LegThick * ((Shape.FootLength * 0.5f) - 0.72f); // the middle of a foot before its ankle
                return Math.Max(Rear + (length * 0.3f), Math.Min(Front - (length * 0.3f), _balance - sole));
            }

            float edge = HipEdge(length, Shape.LegThick);
            float t = row / (float)(rows - 1);
            return Front - edge - ((length - (2f * edge)) * t);
        }

        /// <summary>How far out a leg stands: the thigh bulges a little out of the flank and its top sinks into it
        /// (<see cref="PartSoft.Crown"/>); a crawler's bulges out further, but its top, drawn in to half, ends flush with the
        /// flank.</summary>
        public float HipX(float z, float thigh)
        {
            Across(z, out float half, out _, out _);
            return Math.Max(thigh * 0.55f, Build == CreatureBuild.Crawler ? half - (thigh * 0.25f) : half - (thigh * 0.5f) + 0.05f);
        }

        /// <summary>How high up the chest the neck starts: low heads grow out of its front, high ones out of the
        /// withers.</summary>
        private static float RootHeight(CreatureBuild build) => build switch
        {
            CreatureBuild.Runner => 0.70f,
            CreatureBuild.Hopper => 0.74f,
            CreatureBuild.Climber => 0.72f,
            CreatureBuild.Lumberer => 0.52f,
            CreatureBuild.Waddler => 0.80f,
            CreatureBuild.Crawler => 0.60f,
            CreatureBuild.Swimmer => 0.50f,
            _ => 0.68f,
        };

        /// <summary>How high on the rump the tail starts: a hanging one near the top, a lizard's and a fish's in the
        /// middle.</summary>
        private static float TailHeight(CreatureBuild build) => build switch
        {
            CreatureBuild.Runner or CreatureBuild.Grazer => 0.80f,
            CreatureBuild.Climber => 0.74f,
            CreatureBuild.Lumberer => 0.72f,
            CreatureBuild.Waddler => 0.58f,
            _ => 0.52f,
        };

        private static BodyBox[] LayTorso(in BuildShape s, int segments, float rear, float length)
        {
            var boxes = new BodyBox[segments];
            float step = length / segments, over = step * Overlap * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                var back = SectionAt(s, Joint(i, segments));
                var fore = SectionAt(s, Joint(i + 1, segments));

                // Every other box a little smaller: two boxes never share a surface, so nothing flickers and no seam shows.
                float less = (i & 1) == 0 ? 1f : 0.968f;
                float from = rear + (step * i) - (i == 0 ? 0f : over), to = rear + (step * (i + 1)) + (i == segments - 1 ? 0f : over);
                boxes[i] = BodySections.Between(from, to, Cut(s, back, less), Cut(s, fore, less));
            }

            return boxes;
        }

        /// <summary>Where the joint between two boxes lies along the plan. Of three boxes the middle one is the waist from end
        /// to end: a box cannot be thinnest in its middle.</summary>
        private static float Joint(int index, int segments)
            => segments == 3 && (index == 1 || index == 2) ? 0.5f : index / (float)segments;

        private static (float Bottom, float H, float W) Cut(in BuildShape s, BodySection at, float less)
            => (s.Clearance + at.Lift + (at.Height * (1f - less) * 0.4f), at.Height * less, at.Width * less);

        /// <summary>The planned cross-section from the rump's end (0) to the chest's front (1).</summary>
        private static BodySection SectionAt(in BuildShape s, float t)
        {
            const float RumpAt = 0.14f, ChestAt = 0.86f;
            if (t <= RumpAt)
            {
                return s.Rump;
            }

            if (t >= ChestAt)
            {
                return s.Chest;
            }

            return t < 0.5f
                ? BodySection.Mix(s.Rump, s.Waist, (t - RumpAt) / (0.5f - RumpAt))
                : BodySection.Mix(s.Waist, s.Chest, (t - 0.5f) / (ChestAt - 0.5f));
        }
    }
}
