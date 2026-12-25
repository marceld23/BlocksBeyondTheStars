// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a leg does while it carries nothing.</summary>
    public enum LegsInAir : byte
    {
        Jump,   // a walker's bound: folded up under the body
        Fly,    // a bird: laid back along the belly, reaching out before it lands
        Hang,   // a floater: loose, a little behind the movement
        Paddle, // a swimmer with legs
    }

    /// <summary>This frame of the legs.</summary>
    public struct LegsMoment
    {
        public float Dt;
        public float Time;
        public Gait Gait;
        public Gait Before;     // the gait it is changing from …
        public float GaitFade;  // … and how far that is done (0 … 1)
        public float Phase;
        public float AmpDeg;
        public float Lift;      // arc of a stepping foot, share of the leg
        public float Walk;      // 0 standing … 1 walking
        public float Moving;
        public float SplayDeg;
        public float Rest;      // 0 … 1 lying down
        public bool Airborne;
        public LegsInAir Air;
        public float Reach;     // 0 … 1: a landing bird stretches its feet out
        public float Hop;       // blocks the whole animal is off the ground (a glad little jump)
        public float Scratch;   // 0 … 1: one hind foot is up and scratches …
        public float ScratchBeat;
        public float Side;      // … on this side (+1 right)
    }

    /// <summary>
    /// Stands a creature's legs on the ground. Every leg is solved from where its sole should be — on a block the planner
    /// chose (near), or on the flat ground of the gait (further away, or while there is no world to probe) — so the feet stay
    /// put while the body leans, dips and rocks above them. The older pose turned the hip by an angle instead: away from the
    /// planner the legs then ran backwards, and each time a planted foot passed under its hip the whole leg turned round.
    /// <para>In the air the legs do what the body plan says (<see cref="LegsInAir"/>); lying down they fold as they always
    /// did, because the builder measured the lying body with that fold.</para>
    /// </summary>
    public sealed class CreatureLegPoser
    {
        private const float LieHip = 70f;   // the classic lying pose — CreatureRestPose's limit was measured with it
        private const float LieFold = 105f;

        private readonly Transform _root;
        private readonly LegRig[] _legs;
        private readonly CreatureFeet _feet;
        private readonly Quaternion[] _level; // how each foot is turned against the root on the built body
        private readonly Vector3[] _last;
        private readonly Vector3[] _carry;    // what is left of a jump between the planner's foot and the gait's
        private bool _planned;
        private bool _started;
        private float _air;

        /// <summary>True for a body that has legs to pose.</summary>
        public bool HasLegs => _legs.Length > 0;

        /// <summary>How far the hips stand out to the front or back (blocks).</summary>
        public float HipReachZ { get; }

        /// <summary>How far they stand out to the side.</summary>
        public float HipReachX { get; }

        public CreatureLegPoser(Transform root, LegRig[] legs, CreatureFeet feet)
        {
            _root = root;
            _legs = legs;
            _feet = feet;
            _level = new Quaternion[legs.Length];
            _last = new Vector3[legs.Length];
            _carry = new Vector3[legs.Length];
            feet.MeasureHomes(root);
            for (int i = 0; i < legs.Length; i++)
            {
                _level[i] = legs[i]?.Foot != null ? Quaternion.Inverse(root.rotation) * legs[i].Foot.rotation : Quaternion.identity;
                if (legs[i]?.Hip == null)
                {
                    continue;
                }

                HipReachX = Mathf.Max(HipReachX, Mathf.Abs(legs[i].HipRestPos.x));
                HipReachZ = Mathf.Max(HipReachZ, Mathf.Abs(legs[i].HipRestPos.z));
            }
        }

        /// <summary>Poses every leg. Call after the body has its place for this frame.</summary>
        public void Pose(in LegsMoment m)
        {
            float air = m.Airborne ? 1f : 0f;
            _air = _started ? Mathf.Lerp(_air, air, 1f - Mathf.Exp(-(m.Airborne ? 12f : 16f) * m.Dt)) : air;
            bool planned = _feet.Active;
            for (int i = 0; i < _legs.Length; i++)
            {
                var leg = _legs[i];
                if (leg?.Hip == null)
                {
                    continue;
                }

                if (leg.Knee == null)
                {
                    PoseStick(i, m);
                    continue;
                }

                var sole = SoleAt(i, m, planned && _feet.HasTarget(i), planned != _planned && _started);
                PoseJointed(i, sole, m);
            }

            _planned = planned;
            _started = true;
        }

        /// <summary>Where the sole belongs, in the root's space.</summary>
        private Vector3 SoleAt(int i, in LegsMoment m, bool planned, bool changed)
        {
            var leg = _legs[i];
            var home = _feet.Home(i, m.SplayDeg);
            Vector3 at;
            if (planned)
            {
                at = _root.InverseTransformPoint(_feet.FootPosition(i));
                at.y = Mathf.Clamp(at.y, home.y - (0.35f * leg.Length), home.y + (0.55f * leg.Length));
            }
            else
            {
                var step = Step(leg, m);
                at = home;
                at.z += leg.Length * Mathf.Sin(step.SwingDeg * Mathf.Deg2Rad) * m.Walk;
                at.y += leg.Length * step.Lift01 * m.Lift * m.Walk;
            }

            if (changed)
            {
                // The planner has just taken over or let go: slide over to the new place instead of jumping there.
                _carry[i] = Vector3.ClampMagnitude(_last[i] - at, leg.Length);
            }

            _carry[i] *= Mathf.Exp(-9f * m.Dt);
            at += _carry[i];
            _last[i] = at;
            at.y += m.Hop;
            return at;
        }

        private void PoseJointed(int i, Vector3 sole, in LegsMoment m)
        {
            var leg = _legs[i];
            var parent = leg.Hip.parent;
            var local = parent.InverseTransformPoint(_root.TransformPoint(sole)) - leg.HipRestPos;
            local = Quaternion.Inverse(leg.HipRest) * local;
            var pose = CreatureLegSolve.At(local.x, local.y, local.z, leg.UpperLen, leg.LowerLen, leg.KneeSign);
            if (_air > 0.001f)
            {
                pose = pose.Toward(InAir(i, m), _air);
            }

            float scratch = Scratches(leg, m) ? m.Scratch : 0f;
            if (scratch > 0f)
            {
                pose = pose.Toward(Scratching(leg, m), scratch);
            }

            if (m.Rest > 0f)
            {
                float fold = leg.Rows <= 1 ? LieHip : leg.Row == 0 ? -LieHip : LieHip;
                pose = pose.Toward(new CreatureLegSolve(0f, fold, leg.KneeSign * LieFold), m.Rest);
            }

            leg.Hip.localRotation = leg.HipRest * Quaternion.AngleAxis(pose.RollDeg, Vector3.forward) * Quaternion.AngleAxis(pose.PitchDeg, Vector3.right);
            leg.Knee.localRotation = Quaternion.AngleAxis(pose.KneeDeg, Vector3.right);
            if (leg.Foot != null)
            {
                float loose = Mathf.Max(_air * (1f - m.Reach), scratch) * (1f - m.Rest);
                var level = Quaternion.Inverse(leg.Foot.parent.rotation) * _root.rotation * _level[i] * Quaternion.AngleAxis(Toe(i, m), Vector3.right);
                leg.Foot.localRotation = loose > 0.001f ? Quaternion.Slerp(level, Quaternion.AngleAxis(26f, Vector3.right), loose) : level;
            }
        }

        /// <summary>A leg without a knee cannot get shorter: it swings from the hip and is lifted a little.</summary>
        private void PoseStick(int i, in LegsMoment m)
        {
            var leg = _legs[i];
            var step = Step(leg, m);
            float walk = m.Walk * (1f - _air);
            float pitch = (-step.SwingDeg * walk) - (35f * _air);
            float fold = leg.Rows <= 1 ? LieHip : leg.Row == 0 ? -LieHip : LieHip;
            pitch = Mathf.Lerp(pitch, fold, m.Rest);
            float outward = leg.Side == 0 ? -m.SplayDeg : m.SplayDeg;
            leg.Hip.localRotation = leg.HipRest * Quaternion.AngleAxis(outward, Vector3.forward) * Quaternion.AngleAxis(pitch, Vector3.right);
            leg.Hip.localPosition = leg.HipRestPos + new Vector3(0f, (step.Lift01 * walk * leg.Length * 0.12f) + m.Hop, 0f);
        }

        /// <summary>This leg's place in the shared cycle; a change of gait is blended, or every foot would jump.</summary>
        private static LegPose Step(LegRig leg, in LegsMoment m)
        {
            var now = CreatureGait.Evaluate(m.Phase + CreatureGait.PhaseOffset(m.Gait, leg.Side, leg.Row, leg.Rows), CreatureGait.DutyFactor(m.Gait), m.AmpDeg);
            if (m.GaitFade >= 1f)
            {
                return now;
            }

            var old = CreatureGait.Evaluate(m.Phase + CreatureGait.PhaseOffset(m.Before, leg.Side, leg.Row, leg.Rows), CreatureGait.DutyFactor(m.Before), m.AmpDeg);
            return new LegPose(
                Mathf.Lerp(old.SwingDeg, now.SwingDeg, m.GaitFade),
                Mathf.Lerp(old.Lift01, now.Lift01, m.GaitFade),
                Mathf.Lerp(old.Fold01, now.Fold01, m.GaitFade));
        }

        /// <summary>A stepping foot leaves with the toes down and lands with them up — a few degrees, it is a block.</summary>
        private float Toe(int i, in LegsMoment m)
        {
            float t = _feet.Active ? _feet.StepProgress(i) : -1f;
            return t < 0f ? 0f : Mathf.Lerp(20f, -8f, t) * Mathf.Sin(t * Mathf.PI) * m.Walk;
        }

        private CreatureLegSolve InAir(int i, in LegsMoment m)
        {
            var leg = _legs[i];
            float lag = (i * 0.9f) + (leg.Side * 0.6f);
            switch (m.Air)
            {
                case LegsInAir.Fly:
                {
                    var laidBack = new CreatureLegSolve(0f, 64f + (2f * Mathf.Sin((m.Time * 2.2f) + lag)), leg.KneeSign * 24f);
                    return laidBack.Toward(new CreatureLegSolve(0f, -26f, leg.KneeSign * 14f), m.Reach);
                }

                case LegsInAir.Hang:
                    return new CreatureLegSolve(0f, 8f + (16f * m.Moving) + (5f * Mathf.Sin((m.Time * 1.3f) + lag)),
                        leg.KneeSign * (22f + (7f * Mathf.Sin((m.Time * 1.3f) + lag - 0.8f))));

                case LegsInAir.Paddle:
                {
                    var stroke = Step(leg, m);
                    float work = Mathf.Lerp(0.35f, 1f, m.Moving);
                    return new CreatureLegSolve(0f, 14f - (stroke.SwingDeg * 1.4f * work), leg.KneeSign * (16f + (34f * stroke.Lift01 * work)));
                }

                default: // front legs fold back, hind legs forward: a small parcel under the belly
                    return new CreatureLegSolve(0f, -35f * leg.KneeSign, leg.KneeSign * 76f);
            }
        }

        /// <summary>The hindmost leg on the acting side.</summary>
        private static bool Scratches(LegRig leg, in LegsMoment m)
            => m.Scratch > 0.001f && leg.Row == leg.Rows - 1 && (leg.Side == 0) == (m.Side < 0f);

        /// <summary>The hind foot scratching: the thigh forward, the shin after it, beating. It comes about 0.8 of the leg
        /// forward — to the throat of a short body, to the flank of a long one, to the belly of a horse. The ear is out of
        /// reach for a two-bone leg.</summary>
        private static CreatureLegSolve Scratching(LegRig leg, in LegsMoment m)
            => new CreatureLegSolve(m.Side * 16f, -46f - (7f * m.ScratchBeat), leg.KneeSign > 0 ? 30f : -58f - (15f * m.ScratchBeat));
    }
}
