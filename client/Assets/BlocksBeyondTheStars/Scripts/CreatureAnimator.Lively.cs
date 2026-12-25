// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living motion: how the rig is posed when <see cref="CreatureLife"/> runs it. The feet beat at the rate that keeps
    /// them still on the ground, the body leans and dips over them, and what the animal does while it stands comes from its own
    /// clock. The parts that were good already — fins, tentacles, the ray's wing wave, the insects' wings, the sleeping
    /// pose — are the same methods as before; this file layers on top of them.
    /// <para>It holds no state of its own. The classic sequence (<see cref="PoseClassic"/>) stays beside it for the look switch
    /// <c>animals=off</c>, so one build can show both.</para>
    /// </summary>
    public sealed partial class CreatureAnimator
    {
        internal const float ManyLegSplay = 14f; // a many-legger stands wide …
        private const float LurkSplay = 10f;     // … and wider in ambush
        private const float BoundRock = 4.5f;    // degrees the back rocks in a bound
        private const float LeggedWeave = 0.33f; // what is left of a crawler's weave while it walks on legs

        /// <summary>True while this rig runs the living motion (false with the look switch <c>animals=off</c>).</summary>
        public bool Lives => _life != null;

        /// <summary>The animal's id and what holds it — see <see cref="CreatureLife.SetIndividual"/>.</summary>
        public void SetIndividual(string id, bool frozen, bool dazed) => _life?.SetIndividual(id, frozen, dazed);

        /// <summary>True once each time the animal starts to nibble or looks up and chews: the moment for the chewing sound.</summary>
        public bool TakeChew() => _life != null && _life.Acts.TakeChew();

        /// <summary>Makes an owned animal glad now: it was just fed or tamed.</summary>
        public void Greet() => _life?.Attention.Greet();

        private bool OnGround => _motionClass == MotionClass.Walker || _motionClass == MotionClass.Crawler;

        private void PoseLively(float dt, float t, float speed, float moving)
        {
            bool undulates = Undulates;
            StepLife(dt, speed, moving);
            float amp = StepStride(dt, speed, moving, undulates);
            float walk = OnGround && !_airborne ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.3f, moving)) : 0f;
            float splay = (_motionClass == MotionClass.Crawler && _legs.Length >= 6 ? ManyLegSplay : 0f) + (_lurk * LurkSplay);
            float hop = _life.Attention.Hop * _life.Glad * (_legs.Length > 0 && _life.Firmness >= 1f ? _rig.LegLength : 0f);
            _feet.Walk(StrideNow(dt, splay));

            PoseBell(t);
            PoseTentacles(t, moving);
            PoseFins(t, moving);
            BendBody(dt, t, moving, undulates, amp, splay, hop); // before the legs: they stand under wherever the hips end up
            _legTuck = Mathf.Lerp(_legTuck, _airborne && OnGround ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
            _life.Legs.Pose(LegsNow(dt, t, moving, walk, amp, splay, Mathf.Max(0f, hop) * 0.16f));
            PoseArms(amp, moving, t);
            PoseWingsAlive(dt, t, moving);
            PoseRayWings(t, moving);
            PoseTail(t, moving, undulates);
            TrailTail(t);
            PoseHeads(t, moving, walk);
            PoseFace(dt, t);
        }

        private void StepLife(float dt, float speed, float moving) => _life.Step(new LifeMoment
        {
            Dt = dt,
            Speed = speed,
            Moving = moving,
            Velocity = _rootVel,
            Class = _motionClass,
            Airborne = _airborne,
            Perched = _perched,
            Asleep = _asleep,
            Busy = _lurk > 0.1f || _beg > 0.1f,
            Rest = _rest,
            Hostile = _hostile,
            Owned = _owned,
            Close = FaceDetail,
            Player = _gazeTarget,
            PlayerSeen = _gazeValid,
        });

        /// <summary>Advances the gait: which one, how far the legs swing in it, and how fast — the rate at which a planted
        /// foot covers exactly the ground the body does (<see cref="CreatureGait.PlantedCycleRate"/>). A body in the water
        /// does not walk; its legs row at a calm rate of their own.</summary>
        private float StepStride(float dt, float speed, float moving, bool undulates)
        {
            float speedNorm = SpeedNorm(speed);
            StepGaitChoice(dt, speedNorm);
            float duty = Mathf.Lerp(CreatureGait.DutyFactor(_prevGait), CreatureGait.DutyFactor(_gait), _gaitFade);
            float amp = Mathf.Lerp(CreatureGait.AmplitudeDeg(_prevGait, speedNorm), CreatureGait.AmplitudeDeg(_gait, speedNorm), _gaitFade);
            if (OnGround)
            {
                amp *= undulates ? 0.8f : 1f; // a body that weaves carries part of the way itself
                amp = CreatureGait.StretchedAmplitudeDeg(amp, speed, _rig.LegLength, duty);
                amp = _life.Firmness > 0f ? amp : Mathf.Min(amp, CreatureGait.LevelSwingDeg);
            }

            _stride = CreatureGait.StrideLength(_rig.LegLength, amp);
            AdvanceWalk(dt, OnGround ? CreatureGait.PlantedCycleRate(speed, _stride, duty) : 0.6f + (0.9f * moving));
            return amp;
        }

        private FootStride StrideNow(float dt, float splay) => new FootStride
        {
            Root = transform,
            Dt = dt,
            Gait = _gait,
            Phase = _walk,
            Rate = _cycleRate,
            Stride = _stride,
            Velocity = _rootVel,
            TurnDeg = _life.Sway.TurnRate,
            SplayDeg = splay,
            Lift = StepLift(),
            Enabled = _lod == CreatureLod.Near && OnGround && !_airborne && _rest < 0.05f && _legs.Length > 0 && _legs[0]?.Knee != null,
        };

        /// <summary>How high a foot is lifted in a step, as a share of the leg: a friendly block animal picks its feet up.</summary>
        private float StepLift() => _rig.Giant ? 0.13f : _gait switch
        {
            Gait.Bound => 0.28f,
            Gait.Trot => 0.24f,
            Gait.Walk => 0.19f,
            _ => 0.2f,
        };

        private LegsMoment LegsNow(float dt, float t, float moving, float walk, float amp, float splay, float hop) => new LegsMoment
        {
            Dt = dt,
            Time = t,
            Gait = _gait,
            Before = _prevGait,
            GaitFade = _gaitFade,
            Phase = _walk,
            AmpDeg = amp,
            Lift = StepLift(),
            Walk = walk,
            Moving = moving,
            SplayDeg = splay,
            Rest = _rest,
            Airborne = _airborne || _motionClass == MotionClass.Hoverer || _motionClass == MotionClass.Swimmer,
            Air = _motionClass switch
            {
                MotionClass.Flier => LegsInAir.Fly,
                MotionClass.Hoverer => LegsInAir.Hang,
                MotionClass.Swimmer => LegsInAir.Paddle,
                _ => LegsInAir.Jump,
            },
            Reach = _life.Flight?.Flare ?? 0f,
            Hop = hop,
            Scratch = _life.Act.Leg,
            ScratchBeat = _life.Act.LegBeat,
            Side = _life.Acts.Side,
        };

        /// <summary>The body over its feet: the swimmers' weave as before, and on top the weight — the lean into a curve, the
        /// nose that dips on braking, the rocking of a bound, the bow of a grazing animal. The hips only ever go DOWN for it:
        /// a body that tips would else pull its own feet off the ground. A body on legs weaves only a third as far as a legless
        /// one: its hips would swing away from the planted feet.</summary>
        private void BendBody(float dt, float t, float moving, bool undulates, float amp, float splay, float hop)
        {
            if (_body == null)
            {
                return;
            }

            Weave(t, moving, undulates, out float weave, out float roll, out float glide, out float swimPitch);
            float walk = _life.Settled;
            float share = _legs.Length > 0 ? Mathf.Lerp(1f, LeggedWeave, walk) : 1f;
            weave *= share;
            roll *= share;
            var act = _life.Act;
            float firm = _life.Firmness * (1f - _rest);
            bool onLegs = _life.Legs.HasLegs && !_airborne && _motionClass != MotionClass.Swimmer && _motionClass != MotionClass.Hoverer;
            float pitch = 0f, lean = 0f, drop = 0f, lift = 0f;
            if (onLegs)
            {
                pitch = (_life.Sway.NoseDeg * firm) + (act.BodyPitch * firm) + (_life.Face.Reach.BodyDeg * act.Graze * (1f - _rest))
                    + (CreatureGait.BodyRock(_walk, _gait) * BoundRock * walk * firm);
                lean = (_life.Sway.LeanDeg * firm) + (act.BodyRoll * firm) + (CreatureGait.BodyRoll(_walk, _gait) * walk * 2.5f);
                lift = Bob() * walk * _rig.LegLength;
                drop = LegRoom(pitch, lean + roll, amp, splay, walk) + (act.BodyDrop * _rig.LegLength * firm);
            }
            else if (_life.Flight != null && _airborne)
            {
                pitch = -16f * _life.Flight.Flare; // upright to brake
                lift = _life.Flight.Lift * _rig.Unit * 0.12f;
            }

            weave += _legs.Length == 0 ? Mathf.Sin(t * 9f) * 8f * _life.Glad * firm : 0f; // a legless pet wriggles instead of hopping
            lift += hop > 0f ? hop * 0.16f : hop * 0.1f;

            float sink = CreatureRestPose.BodyDrop(_rest, _perched && !_airborne, _lurk, _rig.LegLength, _rig.Giant, _rig.LieDownLimit);
            sink = Mathf.Min(sink + (drop * (1f - _rest)), Mathf.Max(sink, _rig.LieDownLimit * 0.8f));
            sink -= Mathf.Max(0f, Mathf.Sin(t * 9f)) * 0.06f * _rig.LegLength * _beg;

            float slope = _feet.Active ? _feet.BodyPitchDeg : 0f;
            float bank = _feet.Active ? _feet.BodyRollDeg : 0f;
            float ground = _feet.Active ? _feet.BodyOffsetY : 0f;
            _body.localRotation = Quaternion.Euler(swimPitch + pitch - slope, weave, roll + lean + bank);
            _body.localPosition = new Vector3(0f, glide + lift - sink + ground, 0f);
            _body.localScale = LandingScale(dt, t);
        }

        /// <summary>How far the body rides up and down with the steps, as a share of the leg. A body that must keep its height
        /// hardly does, and only upward: below its riding height is no room left (<see cref="CreatureGait.LevelSwingDeg"/>).</summary>
        private float Bob()
        {
            float bob = CreatureGait.BodyBob(_walk, _gait);
            return _life.Firmness <= 0f ? 0.01f * (1f + bob) : bob * (_gait == Gait.Bound ? 0.06f : _gait == Gait.Trot ? 0.045f : 0.03f);
        }

        /// <summary>How far the hips come down so that every foot still reaches the ground: the stride and the wide stance need
        /// the room, and so does each hip that a tipping or leaning body lifts. A body the player bumps into rides at ONE
        /// height, standing or walking: its colliders are on it, and the server's hit volumes do not move.</summary>
        private float LegRoom(float pitch, float lean, float amp, float splay, float walk)
        {
            if (_legs[0]?.Knee == null)
            {
                return 0f; // a stick cannot bend
            }

            if (_life.Firmness <= 0f)
            {
                return CreatureGait.StanceDrop(_rig.LegLength, CreatureGait.LevelSwingDeg, splay, 1f);
            }

            return CreatureGait.StanceDrop(_rig.LegLength, amp, splay, walk)
                + CreatureLegSolve.TipRoom(_life.Legs.HipReachZ, pitch) + CreatureLegSolve.TipRoom(_life.Legs.HipReachX, lean);
        }

        /// <summary>Every head: the first one carries the gaze and the neck, the others do the same a beat later and look about
        /// on their own.</summary>
        private void PoseHeads(float t, float moving, float walk)
        {
            var life = _life;
            float firm = life.Firmness;
            float nod = walk * firm * (_gait == Gait.Bound ? -2f * CreatureGait.BodyRock(_walk, _gait) : 2f * CreatureGait.BodyBob(_walk + 0.12f, _gait));
            float ahead = life.Sway.HeadLeadDeg * firm * (1f - life.Notice);
            var gaze = life.Attention;
            for (int h = 0; h < _heads.Length; h++)
            {
                var act = h == 0 ? life.Act : life.Acts.PoseAt(h * 0.15f);
                float share = h == 0 ? 1f : 0.35f;
                float graze = life.Grazes ? act.Graze * (_trunk.Length > 0 ? 0.45f : 1f) * (1f - _beg) : 0f; // a trunk does the reaching itself
                float about = h == 0 ? 0f : Mathf.Sin((t * 0.7f) + (h * 1.7f)) * 6f * (1f - life.Notice);
                life.Face.PoseHead(h, new HeadMoment
                {
                    Time = t,
                    Graze = graze,
                    Pitch = act.HeadPitch + nod - (10f * life.Notice) - (14f * _beg) - (life.Sway.NoseDeg * 0.5f * firm)
                        + (life.Grazes ? 0f : 14f * act.Graze) + (12f * (life.Flight?.Flare ?? 0f)),
                    Yaw = ahead + act.HeadYaw + (gaze.HeadYaw * share * (1f - graze)) + about,
                    Roll = act.HeadRoll - (life.Sway.LeanDeg * 0.6f * firm), // the eyes stay level while the body leans
                    GazePitch = gaze.HeadPitch * share,
                    Rest = _rest,
                    RestSide = _restSide,
                    Asleep = _asleep,
                    Breath = (1f - moving) * (1f - life.Notice),
                });
            }
        }

        /// <summary>Jaw, lids, eyes, ears and trunk — only where a face can be seen. Further away the lids are simply open, or
        /// shut on a sleeper.</summary>
        private void PoseFace(float dt, float t)
        {
            if (!FaceDetail)
            {
                _life.Face.ShowLids(_asleep || _rest > 0.5f ? 1f : 0f);
                return;
            }

            PoseJaw(dt, t);
            float chew = _life.Act.Jaw;
            for (int i = 0; i < _jaws.Length && chew > 0.1f && _jawT >= _jawDur; i++) // a call or a bite comes first
            {
                if (_jaws[i] != null)
                {
                    _jaws[i].localRotation *= Quaternion.Euler(chew, 0f, 0f);
                }
            }

            _life.Face.ShowLids(_life.Lids.Closed);
            _life.Face.PoseEyes(new HeadMoment
            {
                EyeYaw = _life.Attention.EyeYaw,
                EyePitch = _life.Attention.EyePitch,
                Wide = _life.Notice,
                Rest = _asleep ? 1f : _rest,
            });
            PoseEars(dt, t);
            LayEars(t);
            PoseTrunk(t, _life.Face.HeadGraze);
        }

        /// <summary>The ears on top of their slow sway: laid back on the start, pricked when something comes near, flopping in a
        /// shake, one flicking by itself.</summary>
        private void LayEars(float t)
        {
            var act = _life.Act;
            float pitch = (_life.Sway.EarDeg * _life.Firmness) + act.EarPitch + (16f * _life.Notice) + (_life.Glad * Mathf.Sin(t * 10f) * 9f);
            pitch = Mathf.Clamp(pitch, -45f, 22f) * (1f - _rest);
            int flicking = _life.Acts.Side < 0f ? 0 : 1;
            for (int i = 0; i < _ears.Length; i++)
            {
                if (_ears[i] != null)
                {
                    float roll = act.EarFlop + ((i & 1) == flicking ? act.EarFlick : 0f);
                    _ears[i].localRotation *= Quaternion.Euler(pitch, 0f, roll * (1f - _rest));
                }
            }
        }

        /// <summary>The tail on top of its sway: it swings out of a curve and comes back late, lifts when the animal is alert,
        /// and wags for its owner.</summary>
        private void TrailTail(float t)
        {
            if (_tail.Length == 0 || _fluked)
            {
                return;
            }

            bool slithers = _legs.Length == 0; // the tail is the body then: it follows less and never lifts
            float awake = 1f - _rest;
            float loose = Mathf.Max(0.3f, _life.Firmness) * (slithers ? 0.5f : 1f);
            float wag = _hound || slithers ? 0f : _life.Glad * Mathf.Sin(t * 11f) * 24f; // a tamed hound wags by itself (PoseHound)
            float swing = ((_life.Sway.TailSwingDeg * loose) + _life.Act.TailYaw + wag) * awake;
            float lift = slithers ? 0f
                : (_life.Act.TailLift + (12f * _life.Notice) + (10f * _life.Glad) + (Mathf.Clamp(_life.Sway.Push * 1.2f, -6f, 10f) * _life.Firmness)) * awake;
            float rest = _tail.Length > 1 ? 0.6f / (_tail.Length - 1) : 0f;
            for (int i = 0; i < _tail.Length; i++)
            {
                if (_tail[i] != null)
                {
                    _tail[i].localRotation = Quaternion.Euler(i == 0 ? lift : 0f, swing * (i == 0 ? 0.5f : rest), 0f) * _tail[i].localRotation;
                }
            }
        }

        /// <summary>Wings: a bird with one pair beats and sails by its climb (<see cref="CreatureFlightRhythm"/>); ground birds,
        /// hoverers and the many-winged insects keep their own beat. Folded wings stir a little — for preening, and with
        /// joy.</summary>
        private void PoseWingsAlive(float dt, float t, float moving)
        {
            bool flier = _motionClass == MotionClass.Flier;
            if (_life.Flight == null || !flier)
            {
                PoseWings(dt, t, moving, flier, _motionClass == MotionClass.Hoverer);
            }
            else
            {
                BeatWings(dt);
            }

            float flutter = Mathf.Abs(Mathf.Sin(t * 15f)) * 16f * _life.Glad * _wingFold;
            float preen = _life.Act.WingLift * _wingFold;
            for (int i = 0; i < _wings.Length && flutter + preen > 0.1f; i++)
            {
                if (_wings[i]?.Shoulder != null)
                {
                    float up = _wings[i].Side == 0 ? -1f : 1f;
                    float mine = flutter + ((up < 0f) == (_life.Acts.Side < 0f) ? preen : 0f);
                    _wings[i].Shoulder.localRotation *= Quaternion.Euler(0f, 0f, up * mine);
                }
            }
        }

        private void BeatWings(float dt)
        {
            var flight = _life.Flight;
            _wingFold = Mathf.Lerp(_wingFold, _airborne ? 0f : 1f, 1f - Mathf.Exp(-8f * dt));
            float spread = 1f - _wingFold;
            float reach = Mathf.Lerp(44f, 32f, _life.Sway.Weight); // big wings row, small ones whirr
            float shoulder = ((flight.Stroke * reach) + (16f * flight.Flare)) * spread;
            float wrist = ((flight.Wrist * reach * 0.45f) + (8f * flight.Flare)) * spread;
            float twist = ((Mathf.Max(0f, flight.Lift) * 9f) - (20f * flight.Flare)) * spread; // leading edge down to pull, up to brake
            for (int i = 0; i < _wings.Length; i++)
            {
                var wing = _wings[i];
                if (wing?.Shoulder == null)
                {
                    continue;
                }

                float up = wing.Side == 0 ? -1f : 1f; // + about Z lifts the right wing and lowers the left
                wing.Shoulder.localRotation = wing.ShoulderRest * Quaternion.Euler(twist, 0f, (shoulder - (25f * _wingFold)) * up); // folded: laid along the flank
                if (wing.Wrist != null)
                {
                    wing.Wrist.localRotation = wing.WristRest * Quaternion.Euler(0f, WingFoldYaw * _wingFold * up, wrist * up);
                }
            }
        }
    }
}
