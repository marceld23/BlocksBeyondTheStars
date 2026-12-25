// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the animator tells the animal's life about this frame.</summary>
    public struct LifeMoment
    {
        public float Dt;
        public float Speed;          // drawn ground speed, blocks per second
        public float Moving;         // 0 … 1
        public Vector3 Velocity;     // drawn velocity
        public MotionClass Class;
        public bool Airborne;
        public bool Perched;
        public bool Asleep;
        public bool Busy;            // lurks or begs: no time for small things
        public float Rest;           // 0 … 1 lying down
        public bool Hostile;
        public bool Owned;
        public bool Close;           // near enough that a face can be seen
        public Vector3 Player;
        public bool PlayerSeen;
    }

    /// <summary>
    /// Everything about an animal's motion that is not a joint: its sense of its own weight, what it does while it stands
    /// about, what it makes of the player, how it flies. One of these belongs to each animator; the rules themselves are plain
    /// classes in Client.Core (<see cref="CreatureBodySway"/>, <see cref="CreatureIdleActor"/>, <see cref="CreatureAttention"/>,
    /// <see cref="CreatureFlightRhythm"/>, <see cref="CreatureLids"/>), and this feeds them from the scene and the world's clock.
    /// <para>The look switch <c>animals=off</c> leaves it out: the animator then runs its older motion.</para>
    /// </summary>
    public sealed class CreatureLife
    {
        private const float EyeHeight = 1.5f;        // the player's face above the player's feet
        private const float ProbeSeconds = 0.25f;
        private const float HighUp = 99f;
        private static readonly CreatureGazeBudget Looking = new CreatureGazeBudget(); // shared by all animals

        private readonly Transform _root;
        private readonly RigDescription _rig;
        private readonly int _number;                // tells the animals apart in the gaze budget
        private readonly bool _shy;
        private readonly bool _springs;
        private readonly float _firmness;            // 1 an ordinary animal, 0.5 a titan, 0 a body that must not bend
        private readonly int _acts;
        private readonly CreatureMood _mood;
        private readonly System.Func<bool> _food;
        private GameBootstrap _game;
        private bool _searched;
        private bool _frozen;
        private bool _dazed;
        private string _id;
        private float _clock;
        private float _probe;
        private float _below = HighUp;

        /// <summary>The body's lean, nose dip, head lead, tail and ears.</summary>
        public CreatureBodySway Sway { get; }

        /// <summary>What it is doing while it stands.</summary>
        public CreatureIdleActor Acts { get; }

        /// <summary>What it makes of the player.</summary>
        public CreatureAttention Attention { get; }

        /// <summary>Its eyelids.</summary>
        public CreatureLids Lids { get; }

        /// <summary>The wing rhythm of a body with one pair of wings; null for every other one. It only runs while the server
        /// calls the animal a flier: a ground bird that jumps, a hen above all, keeps its own flapping.</summary>
        public CreatureFlightRhythm Flight { get; }

        /// <summary>Its legs.</summary>
        public CreatureLegPoser Legs { get; }

        /// <summary>Its head, neck, eyes and lids.</summary>
        public CreatureFacePoser Face { get; }

        /// <summary>Seconds this animal has lived on the world's clock: stands still while the world is paused.</summary>
        public float Clock => _clock;

        /// <summary>This frame's act, faded in and out.</summary>
        public CreatureActPose Act { get; private set; }

        /// <summary>0 … 1: frozen, head up, looking at the player who has just come near. Only a standing animal freezes.</summary>
        public float Notice { get; private set; }

        /// <summary>0 … 1: glad about its owner.</summary>
        public float Glad { get; private set; }

        /// <summary>How much the body may bend at all: 0 for giants and solid bodies the player bumps into.</summary>
        public float Firmness => _firmness;

        /// <summary>0 … 1: how far the body has gone down into its walking stance. A walker's hips ride lower than a standing
        /// animal's, by a tenth of the leg — a small animal takes that up at once, a big one in about a second: the speed alone
        /// would drop a titan by a third of a block within a few frames.</summary>
        public float Settled { get; private set; }

        /// <summary>True for a body that stands on its legs and bends its head to the ground.</summary>
        public bool Grazes { get; }

        public CreatureLife(Transform root, RigDescription rig, LegRig[] legs, Transform[] heads, int wingRows, CreatureFeet feet)
        {
            _root = root;
            _rig = rig;
            _number = root.GetEntityId().GetHashCode();
            _springs = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium; // as GameLook.Coats: small devices keep the plain pose
            _food = FindsFood;

            var plan = CreatureBodyPlans.Of(rig.BodyPlan);
            bool spider = rig.BodyPlan == "Arachnid"; // solid too, but it stands on eight legs and looks about
            bool stiff = (plan.Solid && !spider) || plan.Giant || rig.BodyPlan == "Quali";
            bool upright = plan.Footprint == BodyFootprint.Upright || rig.BodyPlan is "Sounder" or "CrystalBiped";
            _firmness = stiff ? 0f : spider ? 0.35f : rig.Giant ? 0.5f : 1f;
            string mind = (rig.Temperament ?? string.Empty).ToLowerInvariant();
            _shy = mind.Contains("skittish") || mind.Contains("timid") || mind.Contains("wary") || mind.Contains("flighty");
            _mood = _shy ? CreatureMood.Alert
                : mind.Contains("passive") || mind.Contains("docile") || mind.Contains("calm") || mind.Contains("placid") ? CreatureMood.Calm
                : CreatureMood.Even;
            _acts = CreatureIdleActs.AllowedFor(new CreatureActBody
            {
                Head = heads.Length > 0,
                Legs = legs.Length,
                Tail = rig.Tail?.Length > 0,
                Ears = rig.Ears?.Length > 0,
                Wings = rig.Wings?.Length > 0,
                Upright = upright || spider, // neither bends its head to the ground nor lifts a leg to its ear
                Heavy = rig.Giant,
                Stiff = stiff,
                Floats = rig.SkyGlider || rig.Bell != null || rig.RayWings?.Length > 0,
            });
            Grazes = legs.Length > 0 && !upright && !spider && !stiff;

            int seed = rig.IdHash ^ (_number * 486187739);
            Sway = new CreatureBodySway(rig.Size);
            Acts = new CreatureIdleActor(seed);
            Attention = new CreatureAttention(seed);
            Lids = new CreatureLids(seed);
            Flight = rig.Wings?.Length > 0 && wingRows == 1 ? new CreatureFlightRhythm(Sway.Weight, seed) : null;
            Legs = new CreatureLegPoser(root, legs, feet);

            // As the animator lowers a standing body (LegRoom): the graze has to know it, or a long body's mouth ends in the ground.
            float splay = legs.Length >= 6 ? CreatureAnimator.ManyLegSplay : 0f;
            float stand = legs.Length > 0 && legs[0]?.Knee != null ? CreatureGait.StanceDrop(rig.LegLength, 0f, splay, 0f) : 0f;
            float tip = Grazes ? BodyTip(rig, heads, stand, Legs.HipReachZ) : 0f;
            Face = new CreatureFacePoser(root, rig, heads, tip, stand, Legs.HipReachZ, _springs);
        }

        /// <summary>The animal's own id and whether something holds it: the id makes every client pick the same acts, a frozen
        /// one (stasis) stops altogether, a dazed one has no head for small things. The view calls this once a frame.</summary>
        public void SetIndividual(string id, bool frozen, bool dazed)
        {
            _frozen = frozen;
            _dazed = dazed;
            if (string.IsNullOrEmpty(id) || ReferenceEquals(id, _id))
            {
                return;
            }

            bool same = string.Equals(id, _id, System.StringComparison.Ordinal);
            _id = id;
            if (!same)
            {
                int seed = CreatureIdleActs.SeedOf(id);
                Acts.Seed = seed;
                Attention.Seed = seed;
                Lids.Seed = seed;
                if (Flight != null)
                {
                    Flight.Seed = seed;
                }
            }
        }

        /// <summary>The time this frame moves the animal by: 0 while the world is paused or the animal is held in stasis, so
        /// everything about it stops together.</summary>
        public float FrameTime()
        {
            if (!_searched)
            {
                _searched = true;
                var view = _root.GetComponentInParent<CreatureView>();
                var people = view == null ? _root.GetComponentInParent<NpcView>() : null; // a Sounder is an NPC on this rig
                _game = view != null ? view.Game : people != null ? people.Game : null;
            }

            return _frozen ? 0f : _game != null ? _game.WorldDeltaTime : Time.deltaTime;
        }

        /// <summary>One step: feeds every rule and works out what shows this frame.</summary>
        public void Step(in LifeMoment now)
        {
            _clock += now.Dt;
            bool grounded = now.Class is MotionClass.Walker or MotionClass.Crawler || (now.Class == MotionClass.Flier && now.Perched);
            var ahead = _root.forward;
            float heading = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            float course = now.Speed > 0.05f ? Mathf.Atan2(now.Velocity.x, now.Velocity.z) * Mathf.Rad2Deg : heading;
            Sway.Step(now.Dt, heading, course, now.Speed, _springs);
            StepStance(now);

            bool up = !now.Asleep && now.Rest < 0.2f;
            StepAttention(now, up);
            Notice = Attention.Notice * (1f - Mathf.Clamp01(now.Moving * 4f)) * (up ? 1f : 0f);
            Glad = Attention.Greeting * (1f - (0.6f * now.Moving)) * (up ? 1f : 0f);

            Acts.Step(now.Dt, new CreatureIdleMoment
            {
                Still = grounded && !now.Airborne && now.Moving < 0.08f && Mathf.Abs(Sway.TurnRate) < 70f,
                Free = up && !now.Busy && !_dazed && Notice <= 0f && Glad <= 0.3f,
                Clock = SharedClock(),
                Mood = now.Hostile && !now.Owned ? CreatureMood.Fierce : _mood,
                Can = now.Class == MotionClass.Flier ? CreatureIdleActs.OnPerch(_acts) : _acts,
                Food = _food,
            });
            Act = Acts.Pose();
            if (now.Class == MotionClass.Flier)
            {
                Flight?.Step(now.Dt, now.Velocity.y, now.Speed, AirBelow(now));
            }

            Lids.Step(now.Dt, LidMood(now), startled: Notice > 0.1f);
        }

        /// <summary>After a teleport, a jump of the clock or a time switched off: start from rest.</summary>
        public void Wake()
        {
            Sway.Reset();
            Settled = 0f;
            Acts.Reset();
            Attention.Reset();
            _below = HighUp;
        }

        private void StepStance(in LifeMoment now)
        {
            bool onFeet = now.Class is MotionClass.Walker or MotionClass.Crawler && !now.Airborne;
            float walking = onFeet ? Mathf.InverseLerp(0.03f, 0.08f, now.Moving) : 0f; // full steps from the slowest walk on
            Settled += (walking - Settled) * (1f - Mathf.Exp(-Mathf.Lerp(10f, 3f, Sway.Weight) * now.Dt));
        }

        private void StepAttention(in LifeMoment now, bool up)
        {
            var input = new CreatureGazeInput
            {
                Seen = now.PlayerSeen,
                Awake = up && now.Close && !_dazed && _rig.Head != null,
                Moving = now.Moving,
                Hostile = now.Hostile && !now.Owned,
                Shy = _shy,
                Owned = now.Owned,
                Distance = 99f,
            };
            if (now.PlayerSeen && _rig.Head != null)
            {
                var to = now.Player + (Vector3.up * EyeHeight) - _rig.Head.position;
                var flat = new Vector3(to.x, 0f, to.z);
                var ahead = _root.forward;
                ahead.y = 0f;
                input.Distance = (now.Player - _root.position).magnitude;
                input.YawDeg = Vector3.SignedAngle(ahead, flat, Vector3.up);
                input.PitchDeg = -Mathf.Atan2(to.y, Mathf.Max(0.3f, flat.magnitude)) * Mathf.Rad2Deg;
                input.Granted = input.Awake && Looking.Ask(Time.frameCount, _number, input.Distance, input.Hostile);
            }

            Attention.Step(now.Dt, input);
        }

        /// <summary>Eyes shut in sleep, open while it stands about: a lid resting part of the way down made a waiting animal look
        /// bored or cross. Only what it does (a yawn, a shake, a doze) and joy bring the lid down for a moment.</summary>
        private float LidMood(in LifeMoment now)
            => now.Asleep || now.Rest > 0.5f ? 1f : Mathf.Max(Act.Lid, Glad * CreatureLids.Content);

        /// <summary>The seconds of the server's clock, which every player in the world shares; a figure without a world (a
        /// trophy, a picture) runs on its own.</summary>
        private double SharedClock()
        {
            if (_game == null)
            {
                return _clock;
            }

            var clock = _game.EntityClock;
            return _game.WorldTime - (clock != null && clock.Synced ? clock.Offset : 0.0);
        }

        /// <summary>How much air a sinking bird has under it — looked up a few times a second, only on the way down.</summary>
        private float AirBelow(in LifeMoment now)
        {
            if (!now.Airborne || now.Velocity.y > -0.2f || _rig.Ground == null)
            {
                _below = HighUp;
                _probe = 0f;
                return _below;
            }

            _probe -= now.Dt;
            _below = Mathf.Max(0f, _below + (now.Velocity.y * now.Dt));
            if (_probe <= 0f)
            {
                _probe = ProbeSeconds;
                var at = _root.position;
                _below = _rig.Ground(at, 4f, out float y) ? Mathf.Max(0f, at.y - y) : HighUp;
            }

            return _below;
        }

        /// <summary>Something to eat under the lowered mouth: a plant, or ground that something grows in — and no step up,
        /// or the head would go into the block. Asked once, as the animal is about to eat.</summary>
        private bool FindsFood()
        {
            if (_game == null || _game.World == null || _game.Content == null || _rig.Ground == null)
            {
                return true; // a figure in an empty scene may graze
            }

            var mouth = _root.TransformPoint(new Vector3(Face.Mouth.x, 0f, Face.Mouth.z));
            if (!_rig.Ground(mouth, 1.2f, out float y) || Mathf.Abs(y - _root.position.y) > 0.6f)
            {
                return false;
            }

            int x = Mathf.FloorToInt(mouth.x), z = Mathf.FloorToInt(mouth.z), top = Mathf.FloorToInt(y + 0.1f);
            return CreatureIdleActs.IsFood(KeyAt(x, top - 1, z), KeyAt(x, top, z));
        }

        private string KeyAt(int x, int y, int z) => _game.Content.BlockById(_game.World.GetBlock(x, y, z))?.Key;

        /// <summary>How far this body may tip forward with the head down: never so far that its front touches the ground, and
        /// never as far as a bow.</summary>
        private static float BodyTip(RigDescription rig, Transform[] heads, float standDrop, float hipReach)
        {
            if (heads.Length == 0 || heads[0] == null || rig.Body == null)
            {
                return 0f;
            }

            float front = Mathf.Max(0.05f, rig.Body.InverseTransformPoint(heads[0].position).z);
            return CreatureGrazeReach.TipLimit(rig.LieDownLimit, front, standDrop, hipReach, rig.Giant ? 5f : 12f);
        }
    }
}
