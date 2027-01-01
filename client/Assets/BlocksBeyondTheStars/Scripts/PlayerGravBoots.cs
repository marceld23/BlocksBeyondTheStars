// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the feet wear for jumping: the spring boots' higher jump (#2295) and the grav boots' jump, bounce and soft landing
    /// (#4918), with their sounds, dust and ring. Owned by <see cref="PlayerController"/>, which asks it in its movement step;
    /// the heights are <see cref="GravBootRules"/>, what the body is doing is <see cref="GravBootState"/>.
    /// <para>The state runs for every player, because one rule is everybody's: a landing on flat ground after an own jump
    /// never costs health (<see cref="FlatLanding"/>). Everything else does nothing without the grav boots.</para>
    /// </summary>
    internal sealed class PlayerGravBoots
    {
        /// <summary>The item, for the gear strip, the Suit tab and the figure.</summary>
        public const string ItemKey = "grav_boots";

        /// <summary>The setting "Grav boots: bounce" (<see cref="ClientSettings.GravBootsBounce"/>).</summary>
        public static bool BounceOn = true;

        /// <summary>The soles' turquoise: the ring of a bounce, the boots on the figure.</summary>
        public static readonly Color Glow = new Color(0.20f, 0.95f, 0.88f);

        /// <summary>A landing slower than this is a step down and makes no sound.</summary>
        private const float StepSpeed = 3f;

        private readonly PlayerController _player;
        private readonly GravBootState _state = new GravBootState();
        private GravBootsProperties _boots; // the worn grav boots, or null
        private float _jumpBoost;           // how much higher the worn gear jumps (0..1, the spring boots' 0.6)
        private float _jumpSoundAt = -10f;
        private int _frame = -1;            // the frame the state was last told something in
        private GravBootState.Landing _landing;
        private bool _bounced;              // this frame's landing threw the body up again

        public PlayerGravBoots(PlayerController player) => _player = player;

        /// <summary>Grav boots are worn.</summary>
        public bool Worn => _boots != null;

        /// <summary>The worn gear jumps with its own sound: spring boots or grav boots.</summary>
        public bool JumpsHigher => _jumpBoost > 0f || Worn;

        /// <summary>The spring boots' coils are worn (the figure squashes them on a landing).</summary>
        public bool Springs => _jumpBoost > 0f && !Worn;

        /// <summary>This frame's landing is none below the take-off of an own jump or a bounce: it never hurts (#4918).</summary>
        public bool FlatLanding => _landing.Flat;

        /// <summary>The boots take this frame's landing: a flat one, or one that bounces.</summary>
        public bool SoftLanding => Worn && (_bounced || _landing.Flat);

        /// <summary>The speed a jump starts with now, gravity, preparations and worn gear included.</summary>
        public float JumpSpeed => GravBootState.JumpSpeed(_player.PlainJumpSpeed, _player.BioJumpImpulse(), _jumpBoost, _boots, _player.Pull);

        /// <summary>How high a full jump goes here, in blocks — what the gear strip and the Suit tab say.</summary>
        public float JumpHeight => GravBootRules.HeightOf(JumpSpeed, _player.Pull);

        /// <summary>Reads the worn gear (a couple of times a second).</summary>
        public void Dress(GameContent content, GameBootstrap game)
        {
            _jumpBoost = SuitEquipment.JumpBoost(content.Items.Values, game.Wears);
            _boots = SuitEquipment.WornGravBoots(game.WornKeys(), content.GetItem);
        }

        /// <summary>The start of a movement step, once it is known what holds the body. <paramref name="held"/>: ground, water,
        /// a ladder, a wall, the rope, flight, floating.</summary>
        public void Step(bool held)
        {
            Seen();
            float feet = _player.transform.position.y;
            _landing = _state.Land(feet);
            _bounced = false;
            if (held)
            {
                _state.Hold(feet);
            }
        }

        /// <summary>The movement ran this frame, or stood still on purpose (a held world). A gap in between — a seat, a bed, the
        /// helm, a speeder — ends the way before it.</summary>
        public void Seen()
        {
            if (Time.frameCount - _frame > 1)
            {
                _state.Reset();
            }

            _frame = Time.frameCount;
        }

        /// <summary>The body is off the ground this frame. <paramref name="carried"/>: a wing, a jetpack or a brake holds it —
        /// its landing does not bounce; <paramref name="leftTheJump"/>: it flies its own way, no longer the jump's.</summary>
        public void Air(bool carried, bool leftTheJump)
            => _state.Air(_player.transform.position.y, carried, ownWay: !leftTheJump);

        /// <summary>Jump let go: the rise of a full jump is held to a plain jump's. Only for the boots.</summary>
        public float Cut(float verticalVelocity, bool jumpHeld)
            => Worn ? _state.Cut(verticalVelocity, jumpHeld, _player.PlainJumpSpeed * _player.BioJumpImpulse(), Time.deltaTime) : verticalVelocity;

        /// <summary>Whether a jetpack may fire: the boots' jump comes first, thrust starts once the rise is down to its own.</summary>
        public bool JetpackMayFire(float verticalVelocity, float jetpackRise) => !Worn || verticalVelocity <= jetpackRise;

        /// <summary>The speed this landing throws the wearer up with, or 0. <paramref name="speed"/>: how fast the feet came
        /// down; <paramref name="wantsJump"/>: Jump is held — then the larger of the two counts.</summary>
        public float Bounce(float speed, bool wantsJump)
        {
            if (!Worn || !BounceOn || InputMap.DescendHeld())
            {
                return 0f;
            }

            float bounce = GravBootState.BounceSpeed(_landing, _boots, speed, _player.Pull);
            if (!GravBootState.BounceWins(bounce, wantsJump, JumpSpeed))
            {
                return 0f;
            }

            _state.Bounce(_player.transform.position.y, GravBootRules.HeightOf(bounce, _player.Pull));
            _bounced = true;
            return bounce;
        }

        /// <summary>A jump started: its height counts from here, and the worn gear is heard. Debounced, so a jump blocked by a
        /// low ceiling (the body stays grounded and jumps again every frame) does not rattle.</summary>
        public void Jumped()
        {
            _state.Jump(_player.transform.position.y);
            if (!JumpsHigher || Time.time - _jumpSoundAt < 0.25f)
            {
                return;
            }

            _jumpSoundAt = Time.time;
            if (Worn)
            {
                ClientAudio.Instance?.Cue("grav_jump", 0.7f);
                return;
            }

            ClientAudio.Instance?.Cue("spring_jump", 0.7f);
            _player.Avatar?.SpringStretch();
        }

        /// <summary>The head touched a ceiling: the boots' rise ends at once instead of sticking there.</summary>
        public float UnderCeiling(float verticalVelocity, CollisionFlags touched)
            => Worn && verticalVelocity > 0f && (touched & CollisionFlags.Above) != 0 ? 0f : verticalVelocity;

        /// <summary>What a soft landing of the boots shows and sounds like. <paramref name="landingSpeed"/>: how fast the feet came
        /// down; <paramref name="jumping"/>: a jump starts on this landing and is heard instead.</summary>
        public void TouchDown(float landingSpeed, bool jumping, WeaponFx fx)
        {
            if (!SoftLanding || landingSpeed < StepSpeed)
            {
                return;
            }

            if (!_bounced)
            {
                if (!jumping)
                {
                    ClientAudio.Instance?.Cue("grav_bounce", 0.2f);
                }

                return;
            }

            ClientAudio.Instance?.Cue("grav_bounce", 0.45f);
            Vector3 at = _player.transform.position;
            fx?.Dust(at, 12); // the particle count follows the preset by itself (FxKit.Density)
            if (FxKit.Preset > QualityPreset.Potato)
            {
                FxKit.Ring(at + (Vector3.up * 0.06f), Vector3.up, Glow, 0.25f, 1.5f, 0.4f, thickness: 0.16f, fill: 0.05f, intensity: 1.7f);
            }
        }

        /// <summary>A giant pushed the body off its way.</summary>
        public void Knocked() => _state.Knocked();

        /// <summary>A teleport or a respawn: nothing carries over.</summary>
        public void Reset() => _state.Reset();
    }
}
