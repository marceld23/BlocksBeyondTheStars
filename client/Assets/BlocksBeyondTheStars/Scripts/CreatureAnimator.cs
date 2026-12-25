// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Procedural creature animation. The legs run a real gait (<see cref="CreatureGait"/>): the cycle rate
    /// follows from speed ÷ stride length, so a planted foot stays put on the ground instead of sliding — the
    /// old sine wave beat at <c>3 + speed·2.2</c>, unrelated to the distance the body covered, and every
    /// animal in the game skated. On top of that: wings flap (only in the air since #1333 — a perched bird
    /// folds them), the tail sways, the legs tuck mid-jump and the body squashes on landing, crawlers and
    /// swimmers undulate. Self-driven from the root's world movement — the same approach as
    /// <see cref="PlayerAvatar"/> — plus the motion class + airborne/perched flags the server streams
    /// (<see cref="SetMotion"/>). The rig comes from <see cref="CreatureBuilder"/> as a
    /// <see cref="RigDescription"/>.
    /// </summary>
    public sealed partial class CreatureAnimator : MonoBehaviour
    {
        private enum Idle { Breathe, Graze, Alert, Lunge }

        // --- tuning ---
        private const float IdleAmpDeg = 12f;      // stride amplitude at a crawl …
        private const float WalkAmpDeg = 30f;      // … and at full speed. Deliberately a narrow band: the
                                                   // cycle RATE carries the speed, the stride length only
                                                   // stretches ~2× so the frequency range stays believable.
        private const float UndulateAmpScale = 0.45f; // swimmers/crawlers barely stride — fins and body do the work
        private const float GaitFadeDuration = 0.25f; // a gait switch re-phases every leg; fade it or they pop
        private const float SquashDuration = 0.18f;
        private const float KneeStandBend = 8f;       // a standing leg is not ruler-straight
        private const float WingFoldYaw = 140f;       // how far the wrist folds the outer panel back along the body

        private RigDescription _rig;
        private LegRig[] _legs = System.Array.Empty<LegRig>();
        private WingRig[] _wings = System.Array.Empty<WingRig>();
        private ArmRig[] _arms = System.Array.Empty<ArmRig>(); // #2081: a biped's arms
        private Transform[] _tail = System.Array.Empty<Transform>();
        private Transform[] _neck = System.Array.Empty<Transform>();
        private Transform[] _trunk = System.Array.Empty<Transform>();
        private FinRig[] _fins = System.Array.Empty<FinRig>();
        private Transform[][] _rayWings = System.Array.Empty<Transform[]>();
        private Transform[][] _tentacles = System.Array.Empty<Transform[]>();
        private Transform _head;   // the first head — the one that carries the gaze and the neck share
        private Transform _jaw;
        private Transform[] _heads = System.Array.Empty<Transform>();   // #1780: every head, first one = _head
        private Transform[] _jaws = System.Array.Empty<Transform>();
        private Quaternion[] _jawRests = System.Array.Empty<Quaternion>();
        private int _jawOpenHead;  // which head's jaw the current pulse opens (they take turns)
        private int _jawTurn;
        private int _wingRows = 1; // #1781: the most wing pairs any wing reports — sets the beat rate
        private bool _skyGlider;   // #1778/#1779: a hoverer that glides — fins scull in the air, the wing wave runs
        private bool _ray;         // #1778: the ray plan — wing wave instead of a flap, a gentler body weave
        private bool _fluked;      // #3975: a dolphin or a whale — tail and body beat up and down
        private Transform[] _eyelids = System.Array.Empty<Transform>();
        private Transform[] _ears = System.Array.Empty<Transform>();
        private Quaternion[] _earRest = System.Array.Empty<Quaternion>();
        private Transform _body;   // the body rig — undulated for swimming / crawling, squashed on landing
        private Transform _bell;   // medusa plan (#637): pulses; the rim arms trail it
        private Vector3 _bellBaseScale = Vector3.one;
        private float _bellPulse;  // this frame's contraction, so the arms can trail it
        private float _finFold;    // 0 = fins spread and rowing, 1 = folded flat (an amphibian ashore)
        private bool _aquatic;     // swimmers undulate + flutter instead of striding

        // --- jaw (the voice finally moves a mouth) ---
        private float _jawT = 999f;   // time into the current open (large = closed)
        private float _jawDur;
        private float _jawDeg;

        // --- blink ---
        private float _blinkTimer;
        private float _blinkT = 999f;
        private int _blinksLeft;
        private const float BlinkDuration = 0.11f;

        // --- gaze ---
        private Vector3 _gazeTarget;
        private bool _gazeValid;
        private float _gazeHold;    // > 0 while actively looking at the target
        private float _gazeTimer;   // counts down to the next look
        private float _gazeYaw;     // smoothed

        // --- rest pose (a sleeping animal lies down instead of dozing on its feet) ---
        private float _rest;
        private float _lurk;     // #2009: 0..1 smoothed ambush crouch (an arachnid lying in wait)
        private bool _lurking;   // #2009: the server says it is sitting in wait this tick
        private bool _begging;   // #2018: the server says it begs for food this tick
        private float _beg;      // #2018: 0..1 smoothed begging pose (head up, a bounce, no flourish)
        private float _restSide;    // which way the head tucks — stable per creature

        // --- long-idle flourishes ---
        private enum Flourish { None, TailSwat, EarFlick, WeightShift }
        private Flourish _flourish = Flourish.None;
        private float _flourishT;
        private float _flourishDur;
        private float _flourishTimer;
        private float _idleTime;

        // --- foot planting (near LOD only) ---
        private readonly CreatureFeet _feet = new CreatureFeet();
        private float _cycleRate;
        private float _stride = 1f;
        private Vector3 _rootVel;

        /// <summary>True while the feet are tilting the body from the ground they are standing on, so
        /// <see cref="CreatureView"/> stops applying its own velocity-derived slope pitch on top.</summary>
        public bool FootPitchActive => _feet.Active;

        /// <summary>#1999: the foot planner — a giant listens to its footfalls (dust, shake) and forces a stomp.</summary>
        public CreatureFeet Feet => _feet;

        /// <summary>#1999: the server announced a stomp — leg <paramref name="leg"/> lifts high and lands on
        /// <paramref name="target"/> when the telegraph runs out.</summary>
        public void Stomp(int leg, Vector3 target, float remaining) => _feet.ForceStep(leg, target, remaining, 0.55f);

        // --- level of detail ---
        private CreatureLod _lod = CreatureLod.Near;
        private float _lodAccum;   // dt banked while skipping frames at the Far tier
        private int _lodSkip;

        /// <summary>The detail tier this rig is currently animating at.</summary>
        public CreatureLod Lod => _lod;

        /// <summary>Face detail (blink, gaze, jaw, flourishes) is only worth posing where it can be seen.</summary>
        private bool FaceDetail => _lod == CreatureLod.Near || _lod == CreatureLod.Mid;

        /// <summary>Walk-cadence multiplier: a small extra drag on the beat for bodies whose stride length
        /// alone does not carry the scale read. Default 1 = the geometry decides.</summary>
        public float CadenceScale = 1f;

        // Motion class + vertical state from the server (#1333). Defaults read as a grounded walker, which is
        // what a legacy server (no fields) sends.
        private MotionClass _motionClass = MotionClass.Walker;
        private bool _airborne;
        private bool _perched;
        private bool _gliding;   // a ground bird mid-bound holds its wings spread instead of beating them
        private bool _prevAirborne;
        private float _squashT = 999f;   // time into the landing squash (large = none)
        private float _legTuck;          // 0..1 smoothed leg tuck while airborne
        private float _wingFold;         // 0..1 smoothed fold while perched / grounded flier

        // Gait state.
        private Gait _gait = Gait.Walk;
        private Gait _prevGait = Gait.Walk;
        private float _gaitFade = 1f;    // 1 = fully on _gait
        private float _walk;             // gait phase, in CYCLES (not radians)

        private CreatureLife _life; // the living motion (CreatureAnimator.Lively.cs); null = the classic one (look switch animals=off)

        private float _phase;     // per-creature offset so they don't move in lockstep
        private Vector3 _lastPos;
        private bool _hasPrev;
        private float _speedSmooth;   // #2667: the measured root speed through a short low-pass
        private Vector3 _velSmooth;   // #2667: and the root velocity the foot planner leads with

        /// <summary>#2667: time constant of the speed low-pass (seconds). Raw per-frame root deltas carry frame jitter and
        /// any ripple in the drawn motion straight into the cadence (speed ÷ stride), the gait choice and the foot targets.</summary>
        private const float SpeedSmoothTau = 0.08f;

        // Per-temperament idle head gestures.
        private bool _hostile;
        private bool _snarls;      // #1997: an angry flowerling holds its jaw open — the maw has to show
        private bool _asleep;
        private Idle _idleKind = Idle.Breathe;
        private float _gestureTimer;   // counts down to the next gesture
        private float _gestureT = 999f; // time into the current gesture (large = none active)
        private float _gestureDur;
        private float _gestureLook;    // a random look direction for the alert gesture

        /// <summary>Takes the rig over from the builder. Rest poses are already captured on each part, so
        /// every effect below poses additively rather than overwriting a rotation.</summary>
        public void Init(RigDescription rig)
        {
            _rig = rig ?? new RigDescription();
            _legs = _rig.Legs ?? System.Array.Empty<LegRig>();
            _wings = _rig.Wings ?? System.Array.Empty<WingRig>();
            _arms = _rig.Arms ?? System.Array.Empty<ArmRig>();
            _tail = _rig.Tail ?? System.Array.Empty<Transform>();
            _neck = _rig.Neck ?? System.Array.Empty<Transform>();
            _trunk = _rig.Trunk ?? System.Array.Empty<Transform>();
            _fins = _rig.Fins ?? System.Array.Empty<FinRig>();
            _rayWings = _rig.RayWings ?? System.Array.Empty<Transform[]>();
            _tentacles = _rig.Tentacles ?? System.Array.Empty<Transform[]>();
            _head = _rig.Head;
            _jaw = _rig.Jaw;
            _heads = _rig.Heads != null && _rig.Heads.Length > 0 ? _rig.Heads : (_head != null ? new[] { _head } : System.Array.Empty<Transform>());
            _jaws = _rig.Jaws != null && _rig.Jaws.Length > 0 ? _rig.Jaws : (_jaw != null ? new[] { _jaw } : System.Array.Empty<Transform>());
            _jawRests = new Quaternion[_jaws.Length];
            for (int i = 0; i < _jaws.Length; i++)
            {
                _jawRests[i] = _jaws[i] != null ? _jaws[i].localRotation : Quaternion.identity;
            }

            _wingRows = 1;
            foreach (var w in _wings)
            {
                _wingRows = Mathf.Max(_wingRows, w?.Rows ?? 1);
            }

            _skyGlider = _rig.SkyGlider;
            _hound = string.Equals(_rig.BodyPlan, "Hound", System.StringComparison.OrdinalIgnoreCase); // #3327
            _ray = string.Equals(_rig.BodyPlan, "Ray", System.StringComparison.OrdinalIgnoreCase);
            _fluked = _rig.Fluked;
            _snarls = _rig.Hostile && string.Equals(_rig.BodyPlan, "Floral", System.StringComparison.OrdinalIgnoreCase);
            _eyelids = _rig.Eyelids ?? System.Array.Empty<Transform>();
            _ears = _rig.Ears ?? System.Array.Empty<Transform>();
            _earRest = new Quaternion[_ears.Length];
            for (int i = 0; i < _ears.Length; i++)
            {
                _earRest[i] = _ears[i] != null ? _ears[i].localRotation : Quaternion.identity;
            }

            _body = _rig.Body;
            _bell = _rig.Bell;
            _bellBaseScale = _bell != null ? _bell.localScale : Vector3.one;
            _hostile = _rig.Hostile;
            _asleep = _rig.Asleep;
            _aquatic = _rig.Aquatic;
            _phase = (GetEntityId().GetHashCode() & 0x3ff) * 0.1f; // stable pseudo-random offset
            _walk = (_rig.IdHash & 0xff) / 255f;                   // and a stable gait phase, so a herd is not in lockstep
            _restSide = (_rig.IdHash & 0x100) == 0 ? -1f : 1f;
            _rest = _asleep ? 1f : 0f;                             // spawned asleep → already lying down
            _blinkTimer = Random.Range(1.5f, 5f);
            _gazeTimer = Random.Range(2f, 6f);
            _flourishTimer = Random.Range(4f, 9f);
            _feet.Init(_legs, _rig.Ground, _rig.LegLength);

            // Map the species temperament to its resting idle gesture.
            string t = (_rig.Temperament ?? string.Empty).ToLowerInvariant();
            _idleKind = _hostile || t.Contains("aggress") || t.Contains("hostile") ? Idle.Lunge
                : t.Contains("skittish") || t.Contains("timid") || t.Contains("wary") || t.Contains("flighty") ? Idle.Alert
                : t.Contains("passive") || t.Contains("docile") || t.Contains("calm") || t.Contains("placid") ? Idle.Graze
                : Idle.Breathe;
            _gestureTimer = Random.Range(1.5f, 4f);

            // Last, while every joint still has the builder's pose: the living motion measures the body.
            _life = LookProbe.AnimalsOff ? null : new CreatureLife(transform, _rig, _legs, _heads, _wingRows, _feet);
        }

        /// <summary>Feeds the streamed motion class ("walker" | "crawler" | "flier" | "hoverer" | "swimmer"),
        /// the vertical flags (#1333) and the live sleep state each frame. A landing (airborne → grounded)
        /// starts the squash; sleep is fed here rather than baked at build time because a creature dozes off
        /// and wakes while its rig lives, and it should lie down and get up when it does.</summary>
        public void SetMotion(string motion, bool airborne, bool perched, bool asleep = false, bool gliding = false)
        {
            _gliding = gliding;
            _motionClass = CreatureMotion.Parse(string.IsNullOrEmpty(motion) ? "walker" : motion);
            _asleep = asleep;
            if (_prevAirborne && !airborne && (_motionClass == MotionClass.Walker || _motionClass == MotionClass.Crawler))
            {
                _squashT = 0f; // just landed
            }

            _prevAirborne = airborne;
            _airborne = airborne;
            _perched = perched;
        }

        /// <summary>#2009: the server's ambush flag — while set the body flattens toward the ground, the legs spread
        /// wider and every idle flourish stops: a rock, until the rock moves.</summary>
        public void SetLurking(bool lurking) => _lurking = lurking;

        /// <summary>#2018: the server's begging flag — while set the head comes up and stays up (no grazing dip), the body
        /// bounces on a quick beat and the long-idle flourishes stop: all eyes on the food.</summary>
        public void SetBegging(bool begging) => _begging = begging;

        /// <summary>Opens the jaw for one vocalisation pulse. <see cref="CreatureView"/> already knows exactly
        /// when a phrase pulse fires (#902) — this is what turns that into a moving mouth.</summary>
        public void Pulse(float strength)
        {
            if (_jaw == null)
            {
                return;
            }

            float deg = Mathf.Lerp(20f, 38f, Mathf.Clamp01(strength));
            if (_jawT < _jawDur && _jawDeg > deg)
            {
                return; // don't cut a bigger open short with a smaller one
            }

            _jawDeg = deg;
            _jawDur = 0.17f;
            _jawT = 0f;
            _jawOpenHead = _jaws.Length == 0 ? 0 : _jawTurn++ % _jaws.Length; // #1780: the heads take turns calling
        }

        /// <summary>A hard snap of the jaw for an attack.</summary>
        public void Bite()
        {
            if (_jaw == null)
            {
                return;
            }

            _jawDeg = 55f;
            _jawDur = 0.22f;
            _jawT = 0f;
            _jawOpenHead = _jaws.Length == 0 ? 0 : _jawTurn++ % _jaws.Length;
        }

        /// <summary>Where the player is, so an idle animal can look up at them. Passing
        /// <paramref name="valid"/> false (out of range, or the rig is beyond the near LOD) releases the gaze.</summary>
        public void SetGazeTarget(Vector3 worldPos, bool valid)
        {
            _gazeTarget = worldPos;
            _gazeValid = valid;
        }

        /// <summary>Sets how much of the rig to animate at this distance (<see cref="CreatureView"/> decides).
        /// Frozen switches the component off entirely — the body keeps moving, it just stops posing itself —
        /// and coming back re-syncs the speed estimate so a creature does not sprint on its first frame.</summary>
        public void SetLod(CreatureLod lod)
        {
            if (_lod == lod)
            {
                return;
            }

            _lod = lod;
            _lodAccum = 0f;
            _lodSkip = 0;
            _feet.Reset(); // the body moved while we were coarse; re-plant rather than drag the old targets
            if (lod == CreatureLod.Frozen)
            {
                enabled = false;
            }
            else if (!enabled)
            {
                enabled = true;
                _hasPrev = false; // the root moved while we were off; do not read that as speed
                _life?.Wake();
            }
        }

        private void Update()
        {
            // The living motion stops with the world (pause, stasis); the classic one ran on the frame's own time.
            float dt = _life == null ? Time.deltaTime : _life.FrameTime();
            if (dt <= 0f || !TakesFrame(ref dt))
            {
                return;
            }

            float speed = MeasureMotion(dt);
            float moving = Mathf.Clamp01(speed / 3f);
            float t = (_life == null ? Time.time : _life.Clock) + _phase;
            StepStates(dt);
            if (_life == null)
            {
                PoseClassic(dt, t, speed, moving);
            }
            else
            {
                PoseLively(dt, t, speed, moving);
            }

            PoseHound(dt, t, moving); // #3327: the Schuppenhund's head, tail and ears while it prowls and charges
            PoseSounders(dt, t, moving); // #3355/#3359/#3366: four wavy arms, a floating Echo, a raised tail, the bud, the curl
        }

        /// <summary>Far away, pose every third frame with the banked time. The gait is a function of phase, and the phase
        /// advances by the same amount either way, so the walk stays in step — it just updates coarsely, which at that
        /// distance is a few pixels.</summary>
        private bool TakesFrame(ref float dt)
        {
            if (_lod != CreatureLod.Far)
            {
                return true;
            }

            _lodAccum += dt;
            if (++_lodSkip < 3)
            {
                return false;
            }

            _lodSkip = 0;
            dt = _lodAccum;
            _lodAccum = 0f;
            return true;
        }

        /// <summary>Reads the drawn motion off the root: returns the smoothed ground speed and keeps the smoothed velocity.</summary>
        private float MeasureMotion(float dt)
        {
            var pos = transform.position;
            float speed = 0f;
            var rawVel = Vector3.zero;
            if (_hasPrev)
            {
                var d = pos - _lastPos;
                rawVel = d / dt;
                d.y = 0f;
                speed = d.magnitude / dt;
            }
            else
            {
                _speedSmooth = 0f; // re-enabled (LOD) or first frame: start the filter from rest, not from a stale value
                _velSmooth = Vector3.zero;
            }

            _lastPos = pos;
            _hasPrev = true;

            // #2667: low-pass what the rig reads. A jump of the root (a teleport, a floating-origin shift) is one absurd
            // frame, so the raw values are capped before they go in.
            float lowPass = 1f - Mathf.Exp(-dt / SpeedSmoothTau);
            _speedSmooth += (Mathf.Min(speed, 40f) - _speedSmooth) * lowPass;
            _velSmooth += (Vector3.ClampMagnitude(rawVel, 40f) - _velSmooth) * lowPass;
            _rootVel = _velSmooth;
            return _speedSmooth;
        }

        /// <summary>Lying down and getting up, the ambush crouch and the begging pose, each eased in and out.</summary>
        private void StepStates(float dt)
        {
            // Ground movers only — a sleeping flier is on a perch and a hoverer never touches down, so neither has
            // anywhere to lie.
            bool canRest = _motionClass == MotionClass.Walker || _motionClass == MotionClass.Crawler;
            float restTarget = _asleep && canRest && !_airborne ? 1f : 0f;
            _rest = Mathf.MoveTowards(_rest, restTarget, dt / (restTarget > _rest ? 1.2f : 0.6f));
            _lurk = Mathf.MoveTowards(_lurk, _lurking && !_airborne && _rest < 0.5f ? 1f : 0f, dt / 0.5f); // #2009
            _beg = Mathf.MoveTowards(_beg, _begging && _rest < 0.5f ? 1f : 0f, dt / 0.4f); // #2018
        }

        /// <summary>Swimmers and land crawlers both move by the body, not the legs — the arachnid strides (#2009).</summary>
        private bool Undulates => _aquatic || (_motionClass == MotionClass.Crawler && !_rig.LeggedCrawler);

        /// <summary>The older motion, whole and unchanged: the look switch <c>animals=off</c> shows it beside the living one
        /// (<see cref="PoseLively"/>).</summary>
        private void PoseClassic(float dt, float t, float speed, float moving)
        {
            bool crawler = _motionClass == MotionClass.Crawler;
            bool flier = _motionClass == MotionClass.Flier;
            bool hoverer = _motionClass == MotionClass.Hoverer;
            bool undulates = Undulates;

            // Long-idle flourishes: only once an animal has genuinely settled, and only close enough to see.
            // An ambusher (#2009) never fidgets — a tail swat would give the rock away. A beggar (#2018) has no idle either.
            _idleTime = moving < 0.05f && _rest < 0.2f && _lurk < 0.5f && _beg < 0.5f ? _idleTime + dt : 0f;
            if (FaceDetail)
            {
                StepFlourish(dt);
            }
            else
            {
                _flourish = Flourish.None;
            }

            float gaitAmp = StepGait(dt, speed, moving, undulates);

            // Foot planting, near LOD only and only for bodies that actually stand on the ground. Runs before
            // the body is posed, because the body's tilt comes out of where the feet ended up.
            bool groundBound = _motionClass == MotionClass.Walker || _motionClass == MotionClass.Crawler;
            bool wantFeet = _lod == CreatureLod.Near && groundBound && !_airborne && _rest < 0.05f
                && _legs.Length > 0 && _legs[0]?.Knee != null;
            _feet.Plan(transform, dt, _gait, _walk, _cycleRate, _stride, _rootVel, wantFeet);

            PoseBell(t);
            PoseTentacles(t, moving);
            PoseFins(t, moving);
            // The body is posed before the legs: the hips move with it, and the IK below solves against where
            // they actually end up this frame rather than where they were last frame.
            PoseBody(dt, t, moving, undulates);
            PoseLegs(dt, gaitAmp, moving, crawler, t);
            PoseArms(gaitAmp, moving, t);
            PoseWings(dt, t, moving, flier, hoverer);
            PoseRayWings(t, moving);
            PoseTail(t, moving, undulates);
            float neckShare = PoseHead(dt, t, moving);
            PoseNeck(t, neckShare);
            if (FaceDetail)
            {
                PoseJaw(dt, t);
                PoseEyelids(dt);
                PoseEars(dt, t);
                PoseTrunk(t, neckShare);
            }
        }

        /// <summary>Advances the classic gait: the rate is <c>speed ÷ stride length</c> — that division is the whole anti-skate
        /// mechanism, though it leaves out the share of the cycle a foot is down (see <see cref="StepStride"/>).</summary>
        private float StepGait(float dt, float speed, float moving, bool undulates)
        {
            float ampScale = undulates ? UndulateAmpScale : 1f;
            float amp = Mathf.Lerp(IdleAmpDeg, WalkAmpDeg, moving) * ampScale;
            StepGaitChoice(dt, SpeedNorm(speed));
            _stride = CreatureGait.StrideLength(_rig.LegLength, amp);
            AdvanceWalk(dt, CreatureGait.CycleRate(speed, _stride, CadenceScale));
            return amp;
        }

        /// <summary>The speed as a share of what this body can do.</summary>
        private float SpeedNorm(float speed) => Mathf.Clamp01(speed / Mathf.Max(1f, 2f + _rig.Size));

        /// <summary>Picks the gait. A change is held off until the speed is clear of the transition band, then cross-faded so
        /// the re-phased legs do not pop.</summary>
        private void StepGaitChoice(float dt, float speedNorm)
        {
            var want = CreatureGait.Select(_motionClass, _rig.LegCount, _rig.Giant, speedNorm);
            if (want != _gait
                && CreatureGait.Select(_motionClass, _rig.LegCount, _rig.Giant, Mathf.Clamp01(speedNorm - CreatureGait.TransitionHysteresis)) == want
                && CreatureGait.Select(_motionClass, _rig.LegCount, _rig.Giant, Mathf.Clamp01(speedNorm + CreatureGait.TransitionHysteresis)) == want)
            {
                _prevGait = _gait;
                _gait = want;
                _gaitFade = 0f;
            }

            _gaitFade = Mathf.Min(1f, _gaitFade + dt / GaitFadeDuration);
        }

        private void AdvanceWalk(float dt, float rate)
        {
            _cycleRate = rate;
            _walk += dt * _cycleRate;
            if (_walk > 1f)
            {
                _walk -= Mathf.Floor(_walk); // keep the accumulator in [0,1) — it runs for the whole session
            }
        }

        /// <summary>Legs: each one runs the shared cycle at its own offset. Standing still, the gait is faded
        /// out to a barely-there idle sway (the cycle rate is zero by then, so the pose would otherwise
        /// freeze mid-stride). Airborne the legs tuck back under the body.</summary>
        private void PoseLegs(float dt, float amp, float moving, bool crawler, float t)
        {
            bool groundAirborne = _airborne && (_motionClass == MotionClass.Walker || crawler);
            _legTuck = Mathf.Lerp(_legTuck, groundAirborne ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
            if (_legs.Length == 0)
            {
                return;
            }

            // How much of the gait to show: none while standing (the phase is frozen), all once walking.
            float gaitWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.3f, moving)) * (1f - _legTuck);
            float dutyNow = CreatureGait.DutyFactor(_gait);
            float dutyPrev = CreatureGait.DutyFactor(_prevGait);
            bool fading = _gaitFade < 1f;
            float splay = (crawler && _legs.Length >= 6 ? 22f : 0f) + _lurk * 14f; // many-legged bodies stand wide, not underneath; wider still in ambush (#2009)

            for (int i = 0; i < _legs.Length; i++)
            {
                var leg = _legs[i];
                if (leg?.Hip == null)
                {
                    continue;
                }

                float phase = _walk + CreatureGait.PhaseOffset(_gait, leg.Side, leg.Row, leg.Rows);
                var pose = CreatureGait.Evaluate(phase, dutyNow, amp);
                float swing = pose.SwingDeg;
                float lift = pose.Lift01;
                if (fading)
                {
                    float pPrev = _walk + CreatureGait.PhaseOffset(_prevGait, leg.Side, leg.Row, leg.Rows);
                    var posePrev = CreatureGait.Evaluate(pPrev, dutyPrev, amp);
                    swing = Mathf.Lerp(posePrev.SwingDeg, swing, _gaitFade);
                    lift = Mathf.Lerp(posePrev.Lift01, lift, _gaitFade);
                }

                // Idle sway: a slow, tiny shuffle so a standing animal is not a statue.
                float idle = Mathf.Sin(t * 1.1f + i * 0.7f) * 1.5f * (1f - _lurk); // a lurking body is a statue on purpose (#2009)
                float pitch = Mathf.Lerp(idle, swing, gaitWeight) - 35f * _legTuck;

                // Lying down: the legs tuck under the belly — the front pair folds back, the rear pair
                // forward — so the body can settle onto the ground instead of dozing bolt upright.
                if (_rest > 0f)
                {
                    float tuckDir = leg.Rows <= 1 ? 1f : leg.Row == 0 ? -1f : 1f;
                    pitch = Mathf.Lerp(pitch, tuckDir * 70f, _rest);
                }

                float side = leg.Side == 0 ? 1f : -1f;

                // With foot planting on, the leg is solved backwards from where the foot actually is —
                // a real spot on a real block, which is the only way legs can follow a slope or a ledge.
                if (_feet.Active && leg.Knee != null && _feet.HasTarget(i))
                {
                    var target = _feet.LocalTarget(i);
                    var s = CreatureIk.SolveTwoBone(target.x, target.y, target.z,
                        leg.UpperLen, leg.LowerLen, leg.KneeSign);
                    leg.Hip.localRotation = leg.HipRest * Quaternion.Euler(s.HipPitchDeg, s.HipYawDeg, side * splay);
                    leg.Knee.localRotation = Quaternion.Euler(s.KneeDeg, 0f, 0f);
                    if (leg.Foot != null)
                    {
                        leg.Foot.localRotation = Quaternion.Euler(-(s.HipPitchDeg + s.KneeDeg), 0f, 0f);
                    }

                    continue;
                }

                leg.Hip.localRotation = leg.HipRest
                    * Quaternion.Euler(pitch, 0f, side * splay);

                if (leg.Knee == null)
                {
                    // Jointless fallback: the leg cannot shorten, so lift the hip enough that the foot clears
                    // the ground instead of sweeping through it.
                    leg.Hip.localPosition = leg.HipRestPos + new Vector3(0f, lift * gaitWeight * leg.Length * 0.12f, 0f);
                    continue;
                }

                // The knee. Straight (bar a slight standing bend) through the stance so the leg carries
                // weight at full extension, folding through the swing so the foot clears the ground — which
                // is the thing a single rigid stick fundamentally cannot do.
                float fold = KneeStandBend + pose.Fold01 * Mathf.Lerp(18f, 52f, moving) * gaitWeight;
                fold += 70f * _legTuck;                                    // tucked up mid-jump
                if (_rest > 0f)
                {
                    fold = Mathf.Lerp(fold, 105f, _rest);                  // folded right up while lying down
                }

                float knee = leg.KneeSign * fold;
                leg.Knee.localRotation = Quaternion.Euler(knee, 0f, 0f);

                // Keep the sole flat: cancel everything the hip and knee did, so the foot meets the ground
                // instead of pointing at it.
                if (leg.Foot != null)
                {
                    leg.Foot.localRotation = Quaternion.Euler(-(pitch + knee), 0f, 0f);
                }
            }
        }

        /// <summary>Arms (#2081, a biped): walking they swing against the legs — each arm with the OPPOSITE leg, as ours do;
        /// standing they sway a little; begging (#2018) both go up and reach, waving on a quick beat ("meins, meins!"); mid-jump
        /// they fly up; lying down they hug the body. Everything poses on top of the rest rotations the builder captured.</summary>
        private void PoseArms(float amp, float moving, float t)
        {
            if (_arms.Length == 0)
            {
                return;
            }

            float gaitWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.3f, moving)) * (1f - _legTuck);
            float duty = CreatureGait.DutyFactor(_gait);
            for (int i = 0; i < _arms.Length; i++)
            {
                var arm = _arms[i];
                if (arm?.Shoulder == null)
                {
                    continue;
                }

                float sx = arm.Side == 0 ? -1f : 1f;
                // The opposite leg's swing, a little smaller: the counter-swing of a walk.
                // (+ pitch swings an arm back, + SwingDeg is a leg forward: the classic pose left the sign out, on arms and legs alike.)
                float swing = CreatureGait.Evaluate(_walk + CreatureGait.PhaseOffset(_gait, 1 - arm.Side, 0, 1), duty, amp).SwingDeg
                    * (_life == null ? 0.8f : -0.8f);
                float idle = Mathf.Sin(t * 1.3f + arm.Side * 1.7f) * 3f;
                float pitch = Mathf.Lerp(idle, swing, gaitWeight);
                float roll = 0f;
                float elbow = -10f - 18f * gaitWeight;                          // a walking arm bends at the elbow

                // Begging: both arms up and forward, reaching, waving out of step.
                if (_beg > 0f)
                {
                    float wave = Mathf.Sin(t * 10f + arm.Side * Mathf.PI) * 18f;
                    pitch = Mathf.Lerp(pitch, -150f + wave, _beg);
                    roll = Mathf.Lerp(roll, sx * -18f, _beg);
                    elbow = Mathf.Lerp(elbow, -25f + wave * 0.5f, _beg);
                }

                // A hop throws the arms up.
                pitch -= 60f * _legTuck;

                // Lying down: the arms hug the body.
                if (_rest > 0f)
                {
                    pitch = Mathf.Lerp(pitch, -45f, _rest);
                    roll = Mathf.Lerp(roll, sx * 25f, _rest);
                    elbow = Mathf.Lerp(elbow, -95f, _rest);
                }

                arm.Shoulder.localRotation = arm.ShoulderRest * Quaternion.Euler(pitch, 0f, roll);
                if (arm.Elbow != null)
                {
                    arm.Elbow.localRotation = arm.ElbowRest * Quaternion.Euler(elbow, 0f, 0f);
                }
            }
        }

        /// <summary>Wings (#1333): beat only in the air — a hard flap when flying, a calm idle beat for a
        /// hoverer's vanes; on the ground (perched flier, a ground bird between bounds) they fold up over the
        /// back.</summary>
        private void PoseWings(float dt, float t, float moving, bool flier, bool hoverer)
        {
            bool wingsBeat = flier ? _airborne
                : hoverer || (_airborne && _motionClass == MotionClass.Walker) || _motionClass == MotionClass.Swimmer;
            bool gliding = _gliding && _airborne;
            _wingFold = Mathf.Lerp(_wingFold, wingsBeat || gliding ? 0f : 1f, 1f - Mathf.Exp(-8f * dt));
            if (_wings.Length == 0)
            {
                return;
            }

            float rate = hoverer ? 3f : 6f + moving * 6f;
            // #1781: a multi-paired body beats faster (the insect read) — two pairs 1.3×, three 1.6×.
            rate *= 1f + 0.3f * (_wingRows - 1);
            float amp = Mathf.Lerp(14f, hoverer ? 22f : 42f, moving) * (1f - _wingFold);

            for (int i = 0; i < _wings.Length; i++)
            {
                var wing = _wings[i];
                if (wing?.Shoulder == null)
                {
                    continue;
                }

                // Each row lags the one in front of it (#1781): two pairs beat in opposition like a dragonfly's,
                // three run a rear-to-front wave — the wing version of the metachronal crawl.
                float lag = wing.Rows <= 1 ? 0f : wing.Row * (wing.Rows == 2 ? Mathf.PI : Mathf.PI * 2f / 3f);
                float beat = Mathf.Sin(t * rate - lag);
                float shoulderZ = beat * amp;
                // The wrist trails the shoulder by roughly a fifth of a beat, which is what gives a wingbeat its
                // whip instead of the flat see-saw a single rigid slab produced.
                float wristZ = Mathf.Sin(t * rate - 1.3f - lag) * amp * 0.45f;
                float twist = Mathf.Max(0f, -beat) * 10f * (1f - _wingFold); // angle of attack on the downstroke

                if (gliding)
                {
                    // Spread and still, with a little dihedral — a ground bird's long flat bound (#1334).
                    shoulderZ = 8f;
                    wristZ = Mathf.Sin(t * 1.6f) * 3f;
                    twist = 0f;
                }

                float side = wing.Side == 0 ? 1f : -1f; // mirror left/right

                // Folding is the wrist's job: the outer panel swings back along the flank and the inner one
                // tips up a little. Rotating the whole wing 70° over the back — the old fold — is not what a
                // bird does when it lands.
                wing.Shoulder.localRotation = wing.ShoulderRest
                    * Quaternion.Euler(twist, 0f, (shoulderZ + 25f * _wingFold) * side);
                if (wing.Wrist != null)
                {
                    wing.Wrist.localRotation = wing.WristRest
                        * Quaternion.Euler(0f, -WingFoldYaw * _wingFold * side, wristZ * side);
                }
            }
        }

        /// <summary>The ray's wings (#1778): a travelling wave along each side — the root panel leads and each
        /// panel outboard of it lags by most of a radian, so the edge ripples the way a real ray's fin edge does
        /// instead of the whole side flapping as one slab. Slow in the water, a touch quicker in the sky, wider on
        /// the move; asleep it barely stirs.</summary>
        private void PoseRayWings(float t, float moving)
        {
            if (_rayWings.Length == 0)
            {
                return;
            }

            float rate = (_motionClass == MotionClass.Swimmer ? 1.4f : 1.8f) + moving * 0.6f;
            if (_asleep)
            {
                rate *= 0.5f;
            }

            float amp = Mathf.Lerp(12f, 26f, moving) * (_asleep ? 0.5f : 1f);
            for (int s = 0; s < _rayWings.Length; s++)
            {
                var chain = _rayWings[s];
                if (chain == null)
                {
                    continue;
                }

                float side = s == 0 ? 1f : -1f;
                for (int k = 0; k < chain.Length; k++)
                {
                    if (chain[k] == null)
                    {
                        continue;
                    }

                    float ph = t * rate - k * 0.9f;
                    float panelAmp = amp * (k == 0 ? 0.7f : 1f); // the root panel is the stiff one
                    chain[k].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(ph) * panelAmp * side);
                }
            }
        }

        /// <summary>Tail: a slow side-to-side sway, a touch livelier on the move (and quicker on hostiles).
        /// For a swimmer or crawler the tail is the motor — it beats faster and wider, leading the body's
        /// undulation. A multi-segment tail runs the beat as a wave, each link lagging the one before it.</summary>
        private void PoseTail(float t, float moving, bool undulates)
        {
            if (_tail.Length == 0)
            {
                return;
            }

            float rate = undulates ? 3.4f : (_hostile ? 2.6f : 1.8f);
            float span = Mathf.Lerp(8f, undulates ? 34f : 18f, moving);
            float swat = _flourish == Flourish.TailSwat
                ? Mathf.Sin(Mathf.Clamp01(_flourishT / _flourishDur) * Mathf.PI * 2f) * 26f
                : 0f;
            for (int i = 0; i < _tail.Length; i++)
            {
                if (_tail[i] == null)
                {
                    continue;
                }

                // Each link lags its parent, so the beat travels outward instead of the tail swinging rigidly.
                float lag = i * 0.55f;
                float sway = (Mathf.Sin(t * rate - lag) * span + swat) / Mathf.Max(1, _tail.Length);
                sway *= _tail.Length == 1 ? 1f : 1.6f;
                if (_fluked)
                {
                    // #3975: a cetacean's tail stock beats up and down (a smaller arc), and it never curls to rest.
                    _tail[i].localRotation = Quaternion.Euler(sway * 0.6f, 0f, 0f);
                    continue;
                }

                if (_rest > 0f)
                {
                    sway = Mathf.Lerp(sway, 38f * _restSide / Mathf.Max(1, _tail.Length), _rest); // curled around the body
                }

                _tail[i].localRotation = Quaternion.Euler(0f, sway, 0f);
            }
        }

        /// <summary>Swim / crawl: undulate the whole body rig — a yaw weave (the tail leads, the body follows a
        /// beat behind), a gentle counter-roll and a slow vertical glide (swimmers only). On top of that the
        /// gait's own weight shift: a vertical bob and a roll toward the loaded side, which is what sells the
        /// body's mass. A landing squash (#1333) rides over everything for ground movers.</summary>
        private void PoseBody(float dt, float t, float moving, bool undulates)
        {
            if (_body == null)
            {
                return;
            }

            Weave(t, moving, undulates, out float weave, out float roll, out float glide, out float bodyPitch);

            // The gait's weight shift. Scaled by how much of the gait is actually showing, so a standing
            // animal does not bob on the spot.
            float gaitWeight = _legs.Length > 0 && !_airborne
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.3f, moving))
                : 0f;
            float bob = CreatureGait.BodyBob(_walk, _gait) * gaitWeight * _rig.LegLength * 0.045f;
            roll += CreatureGait.BodyRoll(_walk, _gait) * gaitWeight * 3.5f;

            // The weight-shift flourish: a slow lean while standing around.
            if (_flourish == Flourish.WeightShift)
            {
                roll += Mathf.Sin(Mathf.Clamp01(_flourishT / _flourishDur) * Mathf.PI) * 3f * _restSide;
            }

            // Lying down drops the body onto the ground; the tucked legs (PoseLegs) raise the feet to meet it. A perched bird
            // settles a little too, and an ambusher flattens itself to the ground (#2009). #4419: never further than the
            // body's own clearance (the builder measured it), so the belly — or a big head's chin — stays above the surface.
            float restDrop = CreatureRestPose.BodyDrop(_rest, _perched && !_airborne, _lurk, _rig.LegLength, _rig.Giant, _rig.LieDownLimit);
            // #2018: the beggar's excited little bounce — a quick body beat on top of whatever the gait does (the real hops
            // come from the server as airborne arcs; this is the fidget between them).
            restDrop -= Mathf.Max(0f, Mathf.Sin(t * 9f)) * 0.06f * _rig.LegLength * _beg;

            // Standing on a slope: the body tilts to the plane through the planted feet. Without this the
            // root pitches but the legs do not, so half the feet hang in the air and half sink into the hill.
            float footPitch = 0f;
            float footLift = 0f;
            if (_feet.Active)
            {
                footPitch = _feet.BodyPitchDeg;
                roll += _feet.BodyRollDeg;
                footLift = _feet.BodyOffsetY;
            }

            _body.localRotation = Quaternion.Euler(bodyPitch - footPitch, weave, roll);
            _body.localPosition = new Vector3(0f, glide + bob - restDrop + footLift, 0f);
            _body.localScale = LandingScale(dt, t);
        }

        /// <summary>The undulation of a swimmer or a crawler: a yaw weave (the tail leads, the body follows a beat behind), a
        /// gentle counter-roll and a slow vertical glide (swimmers only).</summary>
        private void Weave(float t, float moving, bool undulates, out float weave, out float roll, out float glide, out float bodyPitch)
        {
            weave = 0f;
            roll = 0f;
            glide = 0f;
            bodyPitch = 0f;
            if (!undulates)
            {
                return;
            }

            float sp = t * 3.4f;
            weave = Mathf.Sin(sp - 0.7f) * Mathf.Lerp(5f, 15f, moving); // body lags the tail beat
            roll = Mathf.Sin(sp - 1.2f) * Mathf.Lerp(2f, 7f, moving);
            glide = _aquatic ? Mathf.Sin(t * 1.1f) * 0.05f : 0f;    // slow rise/sink bob
            if (_ray)
            {
                weave *= 0.25f; // #1778: a disc glides; the wing wave carries the life, not a fish weave
                roll *= 0.6f;
            }

            if (_fluked)
            {
                bodyPitch = weave * 0.25f; // #3975: a cetacean's body rocks nose-to-tail with the fluke, barely side to side
                weave *= 0.15f;
                roll *= 0.3f;
            }
        }

        /// <summary>The landing squash (#1333), and #4419: a lying sleeper breathes with its body — a slow 2 % stretch (the
        /// whole figure used to bob up and down, CreatureView.UpdateSleep). The clearance margin covers the low point of the
        /// breath.</summary>
        private Vector3 LandingScale(float dt, float t)
        {
            float squash = 0f;
            if (_squashT < SquashDuration)
            {
                _squashT += dt;
                squash = Mathf.Sin(Mathf.Clamp01(_squashT / SquashDuration) * Mathf.PI) * 0.12f; // 0 → 0.12 → 0
            }

            float breath = _rest * Mathf.Sin(t * 1.6f) * 0.02f;
            return new Vector3(1f + squash * 0.6f, 1f - squash + breath, 1f + squash * 0.6f);
        }

        /// <summary>Head: breathing + a per-temperament idle gesture (graze / alert / lunge) while stationary.
        /// A multi-headed body (#1780) poses every head from the same gesture, but out of step: each head breathes
        /// on its own phase, lags the gesture a little, and only the first head carries the gaze — the others
        /// look around on their own, so three heads never read as one head copied twice.</summary>
        private float PoseHead(float dt, float t, float moving)
        {
            if (_head == null || _heads.Length == 0)
            {
                return 0f;
            }

            // A gesture is shared out over the neck joints and the head, so a long-necked animal bends its
            // whole neck to reach the ground instead of nodding at the top of a rigid column.
            int gestureJoints = _neck.Length + 1;
            float gestureNow = 0f;
            float gaze = 0f;
            if (!_asleep)
            {
                if (moving < 0.25f)
                {
                    _gestureTimer -= dt;
                    if (_gestureTimer <= 0f && _gestureT >= _gestureDur)
                    {
                        StartGesture();
                    }
                }

                if (_gestureT < _gestureDur)
                {
                    _gestureT += dt;
                }

                gaze = StepGaze(dt, moving);
            }

            for (int h = 0; h < _heads.Length; h++)
            {
                var head = _heads[h];
                if (head == null)
                {
                    continue;
                }

                float off = h * 1.7f; // per-head phase, so the heads breathe and glance out of step
                float pitch = 0f, yaw = 0f;
                float gesture = 0f;
                if (_asleep)
                {
                    pitch = 22f + Mathf.Sin(t * 0.6f + off) * 2f; // head rests low, slow sleeping breath
                }
                else
                {
                    pitch += Mathf.Sin(t * 1.6f + off) * 3f * (1f - moving); // gentle idle breathing

                    if (_gestureT < _gestureDur)
                    {
                        // The other heads run the same gesture a beat behind the first.
                        float f = Mathf.Clamp01((_gestureT - h * 0.12f) / _gestureDur);
                        float p = Mathf.Sin(f * Mathf.PI); // 0 → 1 → 0
                        switch (_idleKind)
                        {
                            case Idle.Graze: gesture += 52f * p; break;                         // dip head to the ground
                            case Idle.Alert: gesture -= 16f * p; yaw += _gestureLook * Mathf.Sin(f * Mathf.PI * 2f); break; // snap up + look
                            case Idle.Lunge: gesture += 34f * p * (0.6f + 0.4f * Mathf.Sin(f * Mathf.PI * 3f)); break;       // sharp aggressive thrust
                            default: gesture += 4f * p; break;
                        }
                    }

                    // The first head looks at the player; the others follow only a little and glance about on
                    // their own, which is what makes a hydra read as several minds.
                    yaw += h == 0 ? gaze : gaze * 0.35f + Mathf.Sin(t * 0.7f + off) * 6f;
                }

                pitch += gesture / gestureJoints * (1f - _beg) - 14f * _beg; // #2018: a beggar keeps its head up, no grazing dip

                // Lying down: the head lowers and tucks to one side.
                if (_rest > 0f)
                {
                    pitch = Mathf.Lerp(pitch, 34f, _rest);
                    yaw = Mathf.Lerp(yaw, 26f * _restSide, _rest);
                }

                head.localRotation = Quaternion.Euler(pitch, yaw, 0f);
                if (h == 0)
                {
                    gestureNow = gesture;
                }
            }

            return gestureNow / gestureJoints;
        }

        /// <summary>An idle animal turns its head to look at the player — passives glance over now and then,
        /// a hostile tracks. Yaw only, clamped, eased, and released as soon as it starts moving.</summary>
        private float StepGaze(float dt, float moving)
        {
            bool canLook = _gazeValid && moving < 0.25f && _rest < 0.2f && !_asleep;
            if (!canLook)
            {
                _gazeHold = 0f;
            }
            else if (_hostile)
            {
                _gazeHold = 0.2f; // a hostile keeps its eyes on you
            }
            else if (_gazeHold > 0f)
            {
                _gazeHold -= dt;
            }
            else
            {
                _gazeTimer -= dt;
                if (_gazeTimer <= 0f)
                {
                    _gazeHold = Random.Range(1.5f, 3f);
                    _gazeTimer = Random.Range(4f, 9f);
                }
            }

            float want = 0f;
            if (_gazeHold > 0f)
            {
                var to = _gazeTarget - _head.position;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f)
                {
                    want = Mathf.Clamp(Vector3.SignedAngle(transform.forward, to.normalized, Vector3.up), -42f, 42f);
                }
            }

            _gazeYaw = Mathf.Lerp(_gazeYaw, want, 1f - Mathf.Exp(-5f * dt));
            return _gazeYaw;
        }

        /// <summary>The jaw: one open per vocalisation pulse, a hard snap for a bite, and a slack breathing
        /// mouth while asleep. On a multi-headed body (#1780) the pulse opens one head's jaw — they take turns —
        /// while every jaw goes slack in sleep.</summary>
        private void PoseJaw(float dt, float t)
        {
            if (_jaws.Length == 0)
            {
                return;
            }

            float open = 0f;
            if (_jawT < _jawDur)
            {
                _jawT += dt;
                open = Mathf.Sin(Mathf.Clamp01(_jawT / _jawDur) * Mathf.PI) * _jawDeg;
            }

            float slack = _asleep ? 5f + Mathf.Sin(t * 0.6f) * 3f : 0f;
            if (_snarls && !_asleep)
            {
                slack = FloralFaceLayout.SnarlDeg + Mathf.Sin(t * 2.3f) * 2f; // a held snarl with a faint tremble
            }
            for (int i = 0; i < _jaws.Length; i++)
            {
                if (_jaws[i] == null)
                {
                    continue;
                }

                float mine = i == _jawOpenHead ? open : 0f;
                _jaws[i].localRotation = _jawRests[i] * Quaternion.Euler(Mathf.Max(mine, slack), 0f, 0f);
            }
        }

        /// <summary>Blinking. Held shut while asleep; otherwise an occasional single or double blink. The lid
        /// is a skin-coloured box scaled up over the eye, so "open" costs nothing to draw.</summary>
        private void PoseEyelids(float dt)
        {
            if (_eyelids.Length == 0)
            {
                return;
            }

            float closed;
            if (_asleep || _rest > 0.5f)
            {
                closed = 1f;
            }
            else if (_blinkT < BlinkDuration)
            {
                _blinkT += dt;
                closed = Mathf.Sin(Mathf.Clamp01(_blinkT / BlinkDuration) * Mathf.PI);
                if (_blinkT >= BlinkDuration && _blinksLeft > 0)
                {
                    _blinksLeft--;
                    _blinkT = 0f;
                }
            }
            else
            {
                closed = 0f;
                _blinkTimer -= dt;
                if (_blinkTimer <= 0f)
                {
                    _blinkT = 0f;
                    _blinksLeft = Random.value < 0.2f ? 1 : 0; // the odd double blink
                    _blinkTimer = Random.Range(2.5f, 6f);
                }
            }

            for (int i = 0; i < _eyelids.Length; i++)
            {
                if (_eyelids[i] != null)
                {
                    _eyelids[i].localScale = new Vector3(1f, closed, 1f);
                }
            }
        }

        /// <summary>Ears: a slow idle sway, plus the flick flourish.</summary>
        private void PoseEars(float dt, float t)
        {
            if (_ears.Length == 0)
            {
                return;
            }

            float flick = _flourish == Flourish.EarFlick
                ? Mathf.Sin(Mathf.Clamp01(_flourishT / _flourishDur) * Mathf.PI * 3f) * 18f
                : 0f;
            float sway = Mathf.Sin(t * 0.8f) * 2f;
            for (int i = 0; i < _ears.Length; i++)
            {
                if (_ears[i] == null)
                {
                    continue;
                }

                float side = (i & 1) == 0 ? 1f : -1f;
                _ears[i].localRotation = _earRest[i] * Quaternion.Euler(0f, 0f, (sway + flick) * side);
            }
        }

        /// <summary>Picks and runs the small things an animal does while standing around doing nothing —
        /// a tail swat, an ear flick, a shift of weight. Only after it has genuinely settled.</summary>
        private void StepFlourish(float dt)
        {
            if (_flourish != Flourish.None)
            {
                _flourishT += dt;
                if (_flourishT >= _flourishDur)
                {
                    _flourish = Flourish.None;
                }

                return;
            }

            if (_idleTime < 4f)
            {
                return;
            }

            _flourishTimer -= dt;
            if (_flourishTimer > 0f)
            {
                return;
            }

            _flourishTimer = Random.Range(5f, 11f);
            _flourishT = 0f;
            int roll = Random.Range(0, 3);
            _flourish = roll == 0 && _tail.Length > 0 ? Flourish.TailSwat
                : roll == 1 && _ears.Length > 0 ? Flourish.EarFlick
                : Flourish.WeightShift;
            _flourishDur = _flourish == Flourish.TailSwat ? 0.7f : _flourish == Flourish.EarFlick ? 0.5f : 0.9f;
        }

        /// <summary>Medusa (#637): the bell pulses (squash-and-stretch around its base scale). There are no
        /// legs or head, so this and the trailing rim arms are the whole performance.</summary>
        private void PoseBell(float t)
        {
            if (_bell == null)
            {
                return;
            }

            _bellPulse = Mathf.Sin(t * (_asleep ? 0.9f : 1.8f));
            float sink = _rest * 0.15f;
            _bell.localScale = new Vector3(
                _bellBaseScale.x * (1f - 0.06f * _bellPulse),
                _bellBaseScale.y * (1f + 0.12f * _bellPulse) * (1f - sink),
                _bellBaseScale.z * (1f - 0.06f * _bellPulse));
        }

        /// <summary>Tentacles and arms: a wave that travels outward along each chain, out of phase between
        /// arms. On a medusa the bell's own contraction drives the amplitude, so the arms trail the pulse
        /// instead of waving independently of it.</summary>
        private void PoseTentacles(float t, float moving)
        {
            bool medusa = _bell != null;
            for (int i = 0; i < _tentacles.Length; i++)
            {
                var arm = _tentacles[i];
                if (arm == null || arm.Length == 0)
                {
                    continue;
                }

                float span = (medusa ? 8f + 7f * moving + 4f * Mathf.Max(0f, -_bellPulse) : 6f + 9f * moving)
                    / Mathf.Max(1, arm.Length);
                for (int seg = 0; seg < arm.Length; seg++)
                {
                    if (arm[seg] == null)
                    {
                        continue;
                    }

                    float ph = t * (medusa ? 1.3f : 1.9f) + i * 0.9f - seg * 0.55f; // the wave runs outward
                    arm[seg].localRotation = Quaternion.Euler(
                        Mathf.Sin(ph) * span, 0f, Mathf.Cos(ph * 0.8f) * span);
                }
            }
        }

        /// <summary>Fins beat on the paddle phase: pectorals sculling out of phase with each other (and, on a
        /// multi-finned body, each row a little behind the one in front — the metachronal wave, #1782), the tail
        /// fin sweeping with the body's undulation, the dorsal barely moving. Ashore (an amphibian out of the
        /// water) they fold flat against the body instead of rowing at nothing. An air fish (#1779) sculls in the
        /// air — slower and smaller, a hover rather than a swim.</summary>
        private void PoseFins(float t, float moving)
        {
            if (_fins.Length == 0)
            {
                return;
            }

            bool inWater = _motionClass == MotionClass.Swimmer;
            bool inAir = _skyGlider && !inWater;
            float folded = inWater || inAir ? 0f : 1f;
            _finFold = Mathf.MoveTowards(_finFold, folded, Time.deltaTime * 2.5f);

            float rate = inAir ? 2.2f + moving * 1.6f : 5f + moving * 4f;
            float amp = Mathf.Lerp(9f, 26f, moving) * (1f - _finFold) * (inAir ? 0.75f : 1f);
            for (int i = 0; i < _fins.Length; i++)
            {
                var fin = _fins[i];
                if (fin?.Pivot == null)
                {
                    continue;
                }

                switch (fin.Kind)
                {
                    case FinKind.Pectoral:
                    {
                        float side = fin.Side == 0 ? 1f : -1f;
                        float lag = fin.Row * 0.8f;
                        float beat = Mathf.Sin(t * rate + (fin.Side == 0 ? 0f : Mathf.PI) - lag) * amp;
                        fin.Pivot.localRotation = Quaternion.Euler(beat * 0.5f, 0f, (beat + 55f * _finFold) * side);
                        break;
                    }

                    case FinKind.Caudal:
                        fin.Pivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * rate * 0.6f) * amp * 0.8f, 0f);
                        break;

                    case FinKind.Fluke: // #3975: the horizontal fluke beats up and down, a beat behind the tail stock
                        fin.Pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * rate * 0.6f - 0.6f) * amp * 0.7f, 0f, 0f);
                        break;

                    default:
                        fin.Pivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.4f) * 3f);
                        break;
                }
            }
        }

        /// <summary>The trunk: a slow idle curl and sway, dipping with a graze and lifting on a call.</summary>
        private void PoseTrunk(float t, float gesturePitch)
        {
            if (_trunk.Length == 0)
            {
                return;
            }

            float jawLift = _jawT < _jawDur ? Mathf.Sin(Mathf.Clamp01(_jawT / _jawDur) * Mathf.PI) * 12f : 0f;
            for (int i = 0; i < _trunk.Length; i++)
            {
                if (_trunk[i] == null)
                {
                    continue;
                }

                float ph = t * 0.9f - i * 0.6f;
                float curl = (8f + gesturePitch * 0.35f - jawLift) * (0.5f + 0.5f * i / Mathf.Max(1, _trunk.Length));
                _trunk[i].localRotation = Quaternion.Euler(curl, Mathf.Sin(ph) * 5f, Mathf.Sin(ph * 0.7f) * 4f);
            }
        }

        /// <summary>The neck: it carries its share of the head gesture, so lowering the head lowers the whole
        /// neck. As a rigid stack a giraffe's graze could only nod the head at the top of a column.</summary>
        private void PoseNeck(float t, float share)
        {
            for (int i = 0; i < _neck.Length; i++)
            {
                if (_neck[i] == null)
                {
                    continue;
                }

                float sway = Mathf.Sin(t * 0.7f - i * 0.4f) * 1.6f;
                _neck[i].localRotation = Quaternion.Euler(share, sway, 0f);
            }
        }

        private void StartGesture()
        {
            _gestureT = 0f;
            switch (_idleKind)
            {
                case Idle.Graze: _gestureDur = Random.Range(1.6f, 2.6f); _gestureTimer = Random.Range(3f, 6f); break;
                case Idle.Alert: _gestureDur = Random.Range(0.5f, 0.9f); _gestureTimer = Random.Range(1.5f, 4f);
                    _gestureLook = Random.Range(0, 2) == 0 ? -26f : 26f; break;
                case Idle.Lunge: _gestureDur = Random.Range(0.4f, 0.7f); _gestureTimer = Random.Range(2.5f, 5f); break;
                default: _gestureDur = Random.Range(1f, 1.6f); _gestureTimer = Random.Range(4f, 7f); break;
            }
        }
    }
}
