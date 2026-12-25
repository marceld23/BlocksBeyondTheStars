// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the foot planner needs to know about this frame's walk.</summary>
    public struct FootStride
    {
        public Transform Root;
        public float Dt;
        public Gait Gait;

        /// <summary>The shared gait phase, in cycles.</summary>
        public float Phase;

        /// <summary>Cycles per second.</summary>
        public float Rate;

        /// <summary>Blocks one planted foot covers.</summary>
        public float Stride;

        public Vector3 Velocity;

        /// <summary>How fast the body turns (degrees per second, + to the right).</summary>
        public float TurnDeg;

        /// <summary>How far the legs stand out sideways (degrees).</summary>
        public float SplayDeg;

        /// <summary>How high a stepping foot arcs, as a share of the leg.</summary>
        public float Lift;

        public bool Enabled;
    }

    /// <summary>
    /// The foot planner of the living animals. What the older one (<see cref="Plan"/>) got wrong, and what this does instead:
    /// <list type="bullet">
    /// <item>feet landed behind the hip, so the leg was dragged along — now a foot lands half a stride AHEAD of where its hip
    /// will be, which is what makes a walk read as striding;</item>
    /// <item>at most two feet of a four-legger could be in the air, which broke the bound — now the gait's own phase
    /// decides;</item>
    /// <item>turning on the spot the phase stands still, so no foot ever stepped until all of them snapped over — now a
    /// standing animal takes small steps, the most twisted foot first;</item>
    /// <item>every leg looked for the ground every frame for a height nobody read — now only a new target does, plus one foot
    /// every quarter of a second in case the block under it was dug away.</item>
    /// </list>
    /// </summary>
    public sealed partial class CreatureFeet
    {
        private const float StandStep = 0.14f;       // a standing foot steps when it is this share of a leg out of place
        private const float LostStep = 2.2f;         // further out than this many legs is a correction, not a step
        private const float RecheckSeconds = 0.25f;
        private const float MaxSlopeDeg = 16f;

        private float _legLength = 1f;
        private Vector3[] _home = System.Array.Empty<Vector3>(); // the sole's place under its hip, in the root's space
        private float _recheck;
        private int _recheckFoot;
        private bool _walking;

        /// <summary>Remembers where every sole stands on the built body. Called once, before anything is posed.</summary>
        public void MeasureHomes(Transform root)
        {
            _home = new Vector3[_legs.Length];
            for (int i = 0; i < _legs.Length; i++)
            {
                var leg = _legs[i];
                if (leg?.Hip == null || root == null)
                {
                    continue;
                }

                var sole = leg.HipRestPos + (leg.HipRest * Vector3.down * leg.Length);
                var parent = leg.Hip.parent;
                _home[i] = root.InverseTransformPoint(parent != null ? parent.TransformPoint(sole) : sole);
            }
        }

        /// <summary>Where this foot stands on a still animal, in the root's space, with the legs set out by
        /// <paramref name="splayDeg"/>.</summary>
        public Vector3 Home(int index, float splayDeg)
        {
            var at = _home[index];
            float outward = _legs[index].Length * Mathf.Sin(splayDeg * Mathf.Deg2Rad);
            at.x += _legs[index].Side == 0 ? -outward : outward;
            return at;
        }

        /// <summary>0 … 1 through this foot's step, or −1 while it stands.</summary>
        public float StepProgress(int index)
            => !_feet[index].Valid || _feet[index].Planted ? -1f : Mathf.Clamp01(_feet[index].SwingT / Mathf.Max(1e-3f, _feet[index].SwingDur));

        /// <summary>Decides for every foot whether it stands or steps, and works out how the body lies on the ground they
        /// found. Call before the body and the legs are posed.</summary>
        public void Walk(in FootStride s)
        {
            if (!s.Enabled || _legs.Length == 0 || _probe == null || s.Root == null)
            {
                if (Active)
                {
                    Reset();
                }

                return;
            }

            var rootPos = s.Root.position;
            float reset = ResetJump * _standHeight;
            if (_hasRoot && (rootPos - _lastRoot).sqrMagnitude > reset * reset)
            {
                Reset();
            }

            _lastRoot = rootPos;
            _hasRoot = true;
            Active = true;

            var flat = new Vector3(s.Velocity.x, 0f, s.Velocity.z);
            bool walking = s.Rate > 0.05f && flat.sqrMagnitude > 0.02f;
            var turned = Upright(s.Root);
            if (_walking && !walking)
            {
                TurnBackHome(s, turned, rootPos);
            }

            _walking = walking;
            for (int i = 0; i < _legs.Length; i++)
            {
                if (_legs[i]?.Hip != null)
                {
                    StepFoot(i, s, flat, walking, turned, rootPos);
                }
            }

            if (!walking)
            {
                ShuffleHome(s, turned, rootPos);
                RecheckGround(s.Dt, rootPos.y);
            }

            LieOnGround(rootPos.y, s);
        }

        private void StepFoot(int i, in FootStride s, Vector3 flat, bool walking, Quaternion turned, Vector3 rootPos)
        {
            var home = rootPos + (turned * Home(i, s.SplayDeg));
            home.y = rootPos.y;
            if (!_feet[i].Valid)
            {
                Plant(i, home);
                return;
            }

            if (!_feet[i].Planted)
            {
                // The step was timed at the beat it began with. A body that speeds up under it (every start does) would leave it
                // hanging in the air, so it follows the faster beat; an announced stomp keeps its own time.
                float hurry = walking && !_feet[i].Forced ? _feet[i].SwingDur * s.Rate / (1f - CreatureGait.DutyFactor(s.Gait)) : 1f;
                _feet[i].SwingT += s.Dt * Mathf.Max(1f, hurry);
                if (_feet[i].SwingT >= _feet[i].SwingDur)
                {
                    _feet[i].Planted = true;
                    _feet[i].Forced = false;
                    _feet[i].SwingT = 0f;
                    FootPlanted?.Invoke(_feet[i].Target);
                }

                return;
            }

            var drift = _feet[i].Target - home;
            drift.y = 0f;
            if (drift.magnitude > LostStep * _legLength)
            {
                Plant(i, home);
            }
            else if (walking)
            {
                Stride(i, s, flat, drift, turned, rootPos);
            }
        }

        /// <summary>A walking foot: it leaves the ground when its share of the cycle says so and the body has passed it, and
        /// is back down when its next stance begins. A foot that missed its turn hurries after.
        /// <para>The step takes the whole rest of the swing phase, however long that is. Cut short, the foot of a big slow animal
        /// came down early, stood too long and was dragged out of its leg's reach behind the body.</para></summary>
        private void Stride(int i, in FootStride s, Vector3 flat, Vector3 drift, Quaternion turned, Vector3 rootPos)
        {
            var leg = _legs[i];
            float speed = flat.magnitude;
            float duty = CreatureGait.DutyFactor(s.Gait);
            float phase = Frac(s.Phase + CreatureGait.PhaseOffset(s.Gait, leg.Side, leg.Row, leg.Rows));
            float left = (1f - phase) / s.Rate;
            float behind = -Vector3.Dot(drift, flat) / speed;

            bool turn = phase >= duty && left > 0.06f && behind > Mathf.Max(0.02f, 0.12f * s.Stride);
            bool late = drift.magnitude > 0.95f * _legLength;
            if (!turn && !late)
            {
                return;
            }

            float time = turn ? Mathf.Max(left, 0.07f) : Mathf.Min(0.12f + (0.02f * _legLength), _maxSwing);
            float ahead = 0.5f * Mathf.Min(speed * duty / s.Rate, 1.1f * s.Stride);
            StepTo(i, HomeSoon(i, s, turned, rootPos, time + (ahead / speed)), time, s.Lift);
        }

        /// <summary>A standing animal puts its feet back under itself, one or two at a time and the most twisted first — this
        /// is how it turns on the spot and how it settles after a stop.</summary>
        private void ShuffleHome(in FootStride s, Quaternion turned, Vector3 rootPos)
        {
            int free = (_legs.Length <= 4 ? (Mathf.Abs(s.TurnDeg) > 40f && _legs.Length > 2 ? 2 : 1) : _legs.Length / 3) - CountSwinging();
            if (free <= 0)
            {
                return;
            }

            int worst = -1;
            float most = Mathf.Max(0.04f, StandStep * _legLength);
            for (int i = 0; i < _legs.Length; i++)
            {
                if (_legs[i]?.Hip == null || !_feet[i].Valid || !_feet[i].Planted)
                {
                    continue;
                }

                var drift = _feet[i].Target - (rootPos + (turned * Home(i, s.SplayDeg)));
                drift.y = 0f;
                if (drift.magnitude > most)
                {
                    most = drift.magnitude;
                    worst = i;
                }
            }

            if (worst >= 0)
            {
                float time = SmallStepSeconds;
                StepTo(worst, HomeSoon(worst, s, turned, rootPos, 2f * time), time, LiftFraction * 0.7f);
            }
        }

        /// <summary>How long a small step takes that has no beat to follow.</summary>
        private float SmallStepSeconds => Mathf.Clamp(0.13f + (0.08f * _legLength), 0.13f, _maxSwing);

        /// <summary>The animal has stopped with feet in the air. The spots they were going to lie half a stride further on, where
        /// the body will not come any more: they turn back on their way and come down under their hips.</summary>
        private void TurnBackHome(in FootStride s, Quaternion turned, Vector3 rootPos)
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                if (_legs[i]?.Hip == null || !_feet[i].Valid || _feet[i].Planted || _feet[i].Forced)
                {
                    continue;
                }

                var from = FootPosition(i);
                StepTo(i, HomeSoon(i, s, turned, rootPos, SmallStepSeconds), SmallStepSeconds, 0.04f); // it is up already
                _feet[i].SwingFrom = from;
            }
        }

        /// <summary>Where the foot's home will be in <paramref name="time"/> seconds if the body goes on along its curve. A step
        /// aims at the MIDDLE of the stance after it, so the foot is as far ahead when it lands as it is behind when it
        /// leaves — in a turn too.</summary>
        private Vector3 HomeSoon(int i, in FootStride s, Quaternion turned, Vector3 rootPos, float time)
        {
            float turn = Mathf.Clamp(s.TurnDeg * time, -60f, 60f);
            var way = Quaternion.AngleAxis(turn * 0.5f, Vector3.up) * new Vector3(s.Velocity.x, 0f, s.Velocity.z) * time;
            var at = rootPos + way + (Quaternion.AngleAxis(turn, Vector3.up) * turned * Home(i, s.SplayDeg));
            at.y = rootPos.y;
            return at;
        }

        private void StepTo(int i, Vector3 target, float time, float lift)
        {
            _feet[i].SwingFrom = _feet[i].Target;
            _feet[i].Target = Ground(target);
            _feet[i].Planted = false;
            _feet[i].Forced = false;
            _feet[i].SwingT = 0f;
            _feet[i].SwingDur = time;
            _feet[i].Lift = lift;
        }

        private void Plant(int i, Vector3 at)
        {
            _feet[i].Valid = true;
            _feet[i].Planted = true;
            _feet[i].Forced = false;
            _feet[i].SwingT = 0f;
            _feet[i].Target = Ground(at);
        }

        private void RecheckGround(float dt, float rootY)
        {
            _recheck -= dt;
            if (_recheck > 0f)
            {
                return;
            }

            _recheck = RecheckSeconds;
            _recheckFoot = (_recheckFoot + 1) % _legs.Length;
            var foot = _feet[_recheckFoot];
            if (!foot.Valid || !foot.Planted)
            {
                return;
            }

            var now = Ground(new Vector3(foot.Target.x, rootY, foot.Target.z));
            if (Mathf.Abs(now.y - foot.Target.y) > 0.05f)
            {
                StepTo(_recheckFoot, now, 0.15f, 0f);
            }
        }

        /// <summary>The body lies on the plane through its feet: every foot counts, the stepping ones with the place they are
        /// going to, so the plane does not tip each time a foot is lifted.</summary>
        private void LieOnGround(float rootY, in FootStride s)
        {
            float sum = 0f, z = 0f, zz = 0f, yz = 0f, xx = 0f, xy = 0f;
            int n = 0;
            for (int i = 0; i < _legs.Length; i++)
            {
                if (_legs[i]?.Hip == null || !_feet[i].Valid || _feet[i].Forced)
                {
                    continue;
                }

                var home = Home(i, s.SplayDeg);
                float y = Mathf.Clamp(_feet[i].Target.y - rootY, -_legLength, _legLength);
                sum += y;
                z += home.z;
                zz += home.z * home.z;
                yz += y * home.z;
                xx += home.x * home.x; // left and right mirror each other, so their middle is 0 anyway
                xy += y * home.x;
                n++;
            }

            if (n == 0)
            {
                return;
            }

            float k = 1f - Mathf.Exp(-6f * s.Dt);
            bool rows = _legs[0] != null && _legs[0].Rows > 1; // a two-legger stays upright on a slope
            float pitch = rows ? Mathf.Atan((yz - (sum * z / n)) / Mathf.Max(0.01f, zz - (z * z / n))) * Mathf.Rad2Deg * 0.8f : 0f;
            float roll = rows ? Mathf.Atan(xy / Mathf.Max(0.01f, xx)) * Mathf.Rad2Deg * 0.7f : 0f;
            float offset = Mathf.Clamp(sum / n, -0.35f * _legLength, 0.35f * _legLength) * 0.6f;
            BodyOffsetY = Mathf.Lerp(BodyOffsetY, offset, k);
            BodyPitchDeg = Mathf.Lerp(BodyPitchDeg, Mathf.Clamp(pitch, -MaxSlopeDeg, MaxSlopeDeg), k);
            BodyRollDeg = Mathf.Lerp(BodyRollDeg, Mathf.Clamp(roll, -MaxSlopeDeg, MaxSlopeDeg), k);
        }

        /// <summary>The root's heading alone — the view may still be tipping it out of an older slope.</summary>
        private static Quaternion Upright(Transform root)
        {
            var ahead = root.forward;
            ahead.y = 0f;
            return ahead.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(ahead, Vector3.up) : Quaternion.identity;
        }
    }
}
