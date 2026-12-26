// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How much of a creature's rig is worth animating at its current distance. Before this existed every
    /// creature ran its full rig every frame at any distance — up to the world's live cap (~25–45, hard cap
    /// 64) of them, including ones ninety metres away and four pixels tall.
    /// </summary>
    public enum CreatureLod : byte
    {
        Near,   // everything: foot planting, blink, gaze, jaw, flourishes
        Mid,    // the gait, wings, tail and body; no ground probes, no face detail
        Far,    // the same, at a third of the frame rate
        Frozen, // nothing — the body still moves, it just stops posing itself
    }

    /// <summary>
    /// One leg of a creature rig. Before this existed the animator received a flat <c>Transform[]</c> and
    /// inferred side and row from the array index — which the two body plans filled in opposite orders (the
    /// standard path numbered the REAR pair first, the titan path the FRONT pair), so any gait keyed off the
    /// index ran mirrored on titans. The builder now states side and row explicitly.
    /// </summary>
    public sealed class LegRig
    {
        public Transform Hip;      // pitch (X) + splay (Z); the whole leg before joints exist
        public Transform Knee;     // null until the jointed limbs are built
        public Transform Foot;     // null until the jointed limbs are built

        public int Side;           // 0 = left, 1 = right
        public int Row;            // 0 = the front-most pair
        public int Rows;           // how many pairs this body has

        public float UpperLen;     // hip → knee (the whole leg while Knee is null)
        public float LowerLen;     // knee → foot (0 while Knee is null)

        /// <summary>+1 folds the lower leg forward (hind-limb style), -1 folds it back (fore-limb style).
        /// A quadruped whose knees all bend the same way reads as a table, not an animal.</summary>
        public int KneeSign = 1;

        /// <summary>Rest pose captured at build time — every animator effect poses ADDITIVELY on top of this
        /// instead of overwriting the rotation, so splay, gait, tuck and rest pose can compose.</summary>
        public Quaternion HipRest = Quaternion.identity;
        public Vector3 HipRestPos;

        /// <summary>Hip-to-foot length — the lever the stride length is derived from.</summary>
        public float Length => UpperLen + LowerLen;
    }

    /// <summary>One wing: a shoulder that beats and (once jointed) a wrist that folds the outer panel away.
    /// <see cref="Row"/> / <see cref="Rows"/> (#1781): a multi-winged body carries its pairs along the torso, and
    /// the animator lags each row so the pairs beat as a wave instead of one copied flap.</summary>
    public sealed class WingRig
    {
        public Transform Shoulder;
        public Transform Wrist;    // null until the jointed limbs are built
        public int Side;           // 0 = left, 1 = right
        public int Row;            // 0 = the front-most pair
        public int Rows = 1;       // how many pairs this body has
        public Quaternion ShoulderRest = Quaternion.identity;
        public Quaternion WristRest = Quaternion.identity;
    }

    /// <summary>One arm of a biped (#2081): a shoulder that swings (and lifts to beg) and an elbow that bends the forearm.
    /// Rest rotations are captured at build time so every effect poses additively, as for the legs.</summary>
    public sealed class ArmRig
    {
        public Transform Shoulder;
        public Transform Elbow;
        public int Side;           // 0 = left, 1 = right
        public int Row;            // #3355: 0 = the upper (or only) pair, 1 = a Sounder's lower pair — it waves a beat behind
        public Quaternion ShoulderRest = Quaternion.identity;
        public Quaternion ElbowRest = Quaternion.identity;
    }

    /// <summary>What a fin is, so the animator poses it by kind instead of by array index (#1782).</summary>
    public enum FinKind : byte
    {
        Pectoral, // a flank fin — sculls, mirrored per side, lagged per row
        Caudal,   // the vertical tail fin — sweeps with the body's undulation
        Dorsal,   // the back fin — barely moves
        Fluke,    // #3975: the horizontal tail fluke of a dolphin or a whale — beats up and down
    }

    /// <summary>One fin. Pectorals carry a side and a row (a multi-finned body has two or three pairs along the
    /// flanks); the caudal and dorsal fins are single.</summary>
    public sealed class FinRig
    {
        public Transform Pivot;
        public FinKind Kind;
        public int Side;           // 0 = left, 1 = right (pectorals)
        public int Row;            // 0 = the front-most pair (pectorals)
        public int Rows = 1;
    }

    /// <summary>
    /// Everything <see cref="CreatureAnimator"/> needs to pose a body, handed over once at build time.
    /// Replaces the old positional parameter list, which had run out of room at eight arguments and could
    /// not express joints, chains or a jaw at all. Fields a later body part does not have stay null — the
    /// animator checks each one.
    /// </summary>
    public sealed class RigDescription
    {
        // --- limbs ---
        public LegRig[] Legs = System.Array.Empty<LegRig>();
        public WingRig[] Wings = System.Array.Empty<WingRig>();

        /// <summary>#2081: a biped's two arms (empty on every other plan).</summary>
        public ArmRig[] Arms = System.Array.Empty<ArmRig>();

        /// <summary>Tail segments from the base outward; one entry is the old rigid box.</summary>
        public Transform[] Tail = System.Array.Empty<Transform>();

        /// <summary>Neck segments from the shoulders up; the head hangs off the last one.</summary>
        public Transform[] Neck = System.Array.Empty<Transform>();

        /// <summary>Tentacle/arm chains — outer index is the arm, inner the segments from the root outward.</summary>
        public Transform[][] Tentacles = System.Array.Empty<Transform[]>();

        /// <summary>Trunk segments from the head down (elephant).</summary>
        public Transform[] Trunk = System.Array.Empty<Transform>();

        /// <summary>The fins, each with its kind, side and row (#1782) — a legless swimmer's only limbs.</summary>
        public FinRig[] Fins = System.Array.Empty<FinRig>();

        /// <summary>Ray plan (#1778): one panel chain per side, root panel first — the wave travels outward.</summary>
        public Transform[][] RayWings = System.Array.Empty<Transform[]>();

        // --- head ---
        /// <summary>The first (or only) head; <see cref="Heads"/> lists every head on a multi-headed body (#1780).</summary>
        public Transform Head;
        public Transform Jaw;
        public Transform[] Heads = System.Array.Empty<Transform>();
        public Transform[] Jaws = System.Array.Empty<Transform>();
        public Transform[] Eyelids = System.Array.Empty<Transform>();
        public Transform[] Ears = System.Array.Empty<Transform>();

        // --- body ---
        public Transform Body;     // the body rig — weave, bob, squash, rest pose

        // Medusa plan: the bell pulses and the rim arms trail it.
        public Transform Bell;

        // --- the bodies of Soaniri (#3355, #3359, #3366) ---

        /// <summary>The Soundrak's bud lips: they open with every call (the jaw pulse) and close again.</summary>
        public Transform[] Petals = System.Array.Empty<Transform>();

        /// <summary>The lamp a Soundeling holds up while it carries a light (hidden otherwise; <c>SetCarrying</c>).</summary>
        public GameObject CarriedLight;

        /// <summary>An Echo: the body floats a hand above the ground and the arms drift slowly.</summary>
        public bool Drift;

        /// <summary>How high the body floats (blocks) while <see cref="Drift"/> is set.</summary>
        public float Hover;

        // --- species facts the animator poses from ---
        public bool Hostile;
        public bool Asleep;
        public bool Aquatic;       // water or amphibian — undulates instead of striding
        public bool SkyGlider;     // #1778/#1779: a sky ray or air fish — a hoverer that glides; fins scull in the air
        public bool Fluked;        // #3975: a dolphin or a whale — the tail and the body beat up and down instead of side to side
        public string Temperament = string.Empty;
        public string BodyPlan = "Standard";
        public float Size = 1f;
        public int LegCount;
        public bool Giant;         // titan plan or size past the giant threshold — plods, never bounds

        /// <summary>#2009: a crawler that walks on its legs (the arachnid) — full stride, no body weave; the crawler
        /// path otherwise treats every many-legged body as a beetle that moves by undulating.</summary>
        public bool LeggedCrawler;

        /// <summary>Hip height (also the leg's full length) — the lever every stride is measured against.</summary>
        public float LegLength = 1f;

        /// <summary>Body unit (half a block at size 1) — the scale every offset in the rig is expressed in.</summary>
        public float Unit = 0.5f;

        /// <summary>#4419: how far the body may go down (lying, perching, lurking) before its lowest part reaches the ground —
        /// measured by the builder on the built parts (<see cref="CreatureRestPose.LieDownLimit"/>). Unlimited by default.</summary>
        public float LieDownLimit = float.MaxValue;

        /// <summary>How far the head is lowered when the animal lies down (degrees). The standard body measures it on its own head
        /// (<see cref="CreatureHeadRest"/>), and <see cref="LieDownLimit"/> was measured with it.</summary>
        public float RestHeadPitch = CreatureHeadRest.Full;

        /// <summary>An upright figure (every body with arms): its head stands on the neck, so it only nods in its sleep.</summary>
        public bool Upright;

        /// <summary>Stable per-species hash, so per-individual variation stays deterministic across clients.</summary>
        public int IdHash;

        /// <summary>How the feet find real ground (supplied by <see cref="CreatureView"/>, which owns the world
        /// handle). Null = no foot planting; the rig falls back to the body-relative gait.</summary>
        public CreatureFeet.GroundProbe Ground;
    }
}
