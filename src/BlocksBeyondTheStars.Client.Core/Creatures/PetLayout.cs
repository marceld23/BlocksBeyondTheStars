// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The measures of a dog and of a cat, in the animal's unit (half its size): a deep chest and a waist, a head that is a
    /// little too big for the body — that is what makes a pet look young — a short muzzle, legs that stand under the body and
    /// a tail that is carried up. One table per animal, so the builder is one and the two do not look alike.
    /// <para>The head ends where the server ends it (<c>CreatureFootprint.HeadReach</c>: 1.6 for two segments, plus the
    /// muzzle); <c>AnimalBodyLayoutTests</c> holds the table to that. Unity-free.</para>
    /// </summary>
    public sealed class PetLayout
    {
        /// <summary>The dog: a sturdy puppy with a broad chest and a fluffy tail.</summary>
        public static readonly PetLayout Dog = new()
        {
            HipHeight = 1f,
            Torso = new[]
            {
                BodyBox.Between(-1.02f, 0.12f, 0.8f, 1.5f, 0.86f, PartTaper.Front(0.84f, 0.9f, 1f)),
                BodyBox.Between(-0.12f, 0.98f, 0.68f, 1.53f, 0.94f, PartTaper.Back(0.8f, 0.8f, 1f)),
            },
            Neck = new Vector3(0.6f, 0.72f, 0.56f),
            NeckAt = new Vector3(0f, 1.46f, 0.92f),
            NeckLean = 34f,
            Head = new Vector3(0f, 1.52f, 0.86f),
            HeadScale = 1.08f,
            Skull = new Vector3(0.9f, 0.62f, 0.68f),
            Muzzle = new Vector3(0.46f, 0.32f, 0.48f),
            EyeX = 0.24f,
            EyeSize = 0.25f,
            FrontLeg = 0.27f,
            HindLeg = 0.33f,
            FrontZ = 0.64f,
            HindZ = -0.72f,
            Tail = new[] { 0.16f, 0.21f, 0.23f, 0.17f, 0.05f },
            TailLength = 1.12f,
            TailLift = 34f,
        };

        /// <summary>The cat: slimmer, on thinner legs, with a rounder face, big eyes and a long upright tail.</summary>
        public static readonly PetLayout Cat = new()
        {
            HipHeight = 0.98f,
            Torso = new[]
            {
                BodyBox.Between(-1.04f, 0.1f, 0.8f, 1.42f, 0.74f, PartTaper.Front(0.88f, 0.88f, 1f)),
                BodyBox.Between(-0.12f, 0.9f, 0.76f, 1.4f, 0.72f, PartTaper.Back(0.88f, 0.86f, 1f)),
            },
            Neck = new Vector3(0.5f, 0.6f, 0.48f),
            NeckAt = new Vector3(0f, 1.38f, 0.88f),
            NeckLean = 30f,
            Head = new Vector3(0f, 1.46f, 0.82f),
            HeadScale = 1.12f,
            Skull = new Vector3(0.94f, 0.66f, 0.68f),
            Muzzle = new Vector3(0.36f, 0.2f, 0.2f),
            EyeX = 0.25f,
            EyeSize = 0.29f,
            FrontLeg = 0.2f,
            HindLeg = 0.26f,
            FrontZ = 0.62f,
            HindZ = -0.74f,
            Tail = new[] { 0.16f, 0.15f, 0.15f, 0.14f, 0.1f },
            TailLength = 1.35f,
            TailLift = 56f,
        };

        private PetLayout()
        {
        }

        /// <summary>The hips' height, which is the leg's length.</summary>
        public float HipHeight { get; private set; }

        /// <summary>Rump and chest, rear first; the two narrow towards the waist between them.</summary>
        public BodyBox[] Torso { get; private set; } = System.Array.Empty<BodyBox>();

        public Vector3 Neck { get; private set; }

        public Vector3 NeckAt { get; private set; }

        /// <summary>How far the neck leans forward (degrees).</summary>
        public float NeckLean { get; private set; }

        /// <summary>The head's joint: at the back of the skull.</summary>
        public Vector3 Head { get; private set; }

        /// <summary>Skull, eyes and ears are given for a head of 1 and drawn this much bigger; the muzzle is not (its length
        /// is the server's).</summary>
        public float HeadScale { get; private set; }

        public Vector3 Skull { get; private set; }

        public Vector3 Muzzle { get; private set; }

        public float EyeX { get; private set; }

        public float EyeSize { get; private set; }

        /// <summary>The thigh's width in front and behind.</summary>
        public float FrontLeg { get; private set; }

        public float HindLeg { get; private set; }

        public float FrontZ { get; private set; }

        public float HindZ { get; private set; }

        /// <summary>How far the thigh reaches up over the hip.</summary>
        public const float ThighRise = 0.3f;

        /// <summary>The thigh thins out to the knee; behind, it is a haunch.</summary>
        public static PartTaper ThighTaper(bool front) => front ? PartTaper.Bottom(0.74f, 0.7f) : PartTaper.Bottom(0.62f, 0.5f, -0.25f);

        /// <summary>How far the hip sits from the middle. The thigh stands out of the flank, and because it thins out on its way
        /// down it stands out enough to be in front of the pale belly at the belly's lowest point too.</summary>
        public float HipX(bool front)
        {
            float wide = front ? FrontLeg : HindLeg;
            return (Torso[front ? 1 : 0].WidthAt(front ? FrontZ : HindZ) * 0.5f) - (wide * 0.5f) + 0.06f + (wide * 0.14f);
        }

        /// <summary>The tail's thickness at its joints, root to tip: one more than it has links.</summary>
        public IReadOnlyList<float> Tail { get; private set; } = System.Array.Empty<float>();

        public float TailLength { get; private set; }

        /// <summary>How high the tail is carried (degrees above level).</summary>
        public float TailLift { get; private set; }

        /// <summary>The front of the face, ahead of the animal's middle.</summary>
        public float FaceZ => Head.Z + (Skull.Z * HeadScale);

        /// <summary>The layout of a species, or null for an animal that is no pet of the earth.</summary>
        public static PetLayout? For(string? speciesId) => speciesId switch
        {
            "au_dog" => Dog,
            "au_cat" => Cat,
            _ => null,
        };
    }
}
