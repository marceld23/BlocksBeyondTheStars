// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The glider (#2296): arming it in a fall, the glide's steering, sink and wind drift (<see cref="Sail"/>), the refusal
    /// where there is no air to fly in, and opening / folding the wing (<see cref="Set"/>). Owned by
    /// <see cref="PlayerController"/>, which calls it from its movement step; <see cref="TakeoffY"/> is also where the rope
    /// measures a fall from.
    /// <para>Holding Jump while falling with a worn glider opens the wing: the fall slows to a steady sink and the player
    /// sails forward where they look. Like the jetpack's thrust it is the client's own on-foot movement and costs no energy;
    /// the server only checks that a glider is worn (a refusal folds the wing) and shows the wing to others.</para>
    /// </summary>
    internal sealed class PlayerGlide
    {
        /// <summary>The steady sink under the open wing, m/s — the same on every world: gravity only decides how quickly a
        /// glide that started slower than this reaches it. Far under the safe landing speed, so a glide never lands hard.</summary>
        private const float SinkSpeed = 2.5f;

        /// <summary>How hard the opening wing brakes a faster fall, m/s² (gravity is cancelled on top of it).</summary>
        private const float Brake = 35f;

        private const float CruiseSpeed = 8f; // m/s forward, hands off
        private const float FastSpeed = 10f;  // with forward held
        private const float SlowSpeed = 4f;   // with back held — the brake
        private const float SideSpeed = 3f;   // sideways drift with left / right
        private const float Accel = 6f;       // m/s² — the glide's speed has momentum, the walk's does not
        private const float WindDrift = 2.5f; // m/s downwind in a full gale (#900: the wind holds a hanging player)

        /// <summary>How far below the take-off height a fall must reach before a held Jump opens the wing, m — so an
        /// ordinary hop with Jump held (pillar building, hopping along) stays a hop.</summary>
        private const float ArmDrop = 1.5f;

        private readonly PlayerController _player;
        private Vector3 _velocity;      // the glide's horizontal velocity
        private int _rejectionsSeen;    // GameBootstrap.GliderRejections when last checked
        private bool _refused;          // the server refused the wing: it stays folded until Jump is let go
        private bool _noAirHinted;      // "without air …" is said once per session
        private bool _pressArmed;       // Jump pressed again in the air: open the wing as soon as we fall

        public PlayerGlide(PlayerController player) => _player = player;

        /// <summary>The wing is open.</summary>
        public bool Open { get; private set; }

        /// <summary>Where the current fall left the ground (or the water, the ladder, the wall, the rope's anchor), world Y.</summary>
        public float TakeoffY { get; set; }

        /// <summary>The body has a hold (ground, water, ladder, wall, rope, flight): a fall starts here — the glider opens only
        /// on a real drop below it, or on a fresh press in the air.</summary>
        public void Held(float feetY)
        {
            TakeoffY = feetY;
            _pressArmed = false;
        }

        /// <summary>A second press of Jump in the air asks for the wing at once.</summary>
        public void PressedInAir() => _pressArmed = true;

        /// <summary>A wing the server refused (no glider worn as it sees it) folds, and stays folded until Jump is let go.</summary>
        public void TakeRefusals(int rejections, bool jumpHeld)
        {
            if (rejections != _rejectionsSeen)
            {
                _rejectionsSeen = rejections;
                _refused |= Open;
            }

            if (_refused && !jumpHeld)
            {
                _refused = false;
            }
        }

        /// <summary>Whether a held Jump may open (or keep) the wing: an open wing stays open; otherwise only on the way down,
        /// and only on a real drop — past <see cref="ArmDrop"/> below the take-off — or after a fresh press in the air.</summary>
        public bool Armed(float verticalVelocity, float feetY)
            => !_refused && (Open || (verticalVelocity < 0f && (_pressArmed || feetY < TakeoffY - ArmDrop)));

        /// <summary>Whether the air here can carry the glider: a world with an atmosphere (an airless body reports a space
        /// sky and no air density), below its line (<c>OnFootInSpace</c> is the server's "above the atmosphere"), not on a
        /// spacewalk or floating in a station's zero-g; inside a station only where it breathes (a player-built deck is open
        /// space, #1473). Water needs no check: swimming wins in the movement step before the airborne branch.</summary>
        public bool AirHere()
        {
            var game = _player.Game;
            if (game == null || game.OnFootInSpace || game.InEva || game.StationZeroG)
            {
                return false;
            }

            var env = game.Environment;
            if (env == null || env.SpaceSky || env.AtmosphereDensity <= 0f)
            {
                return false;
            }

            return string.IsNullOrEmpty(game.CurrentStationId) || env.Breathable;
        }

        /// <summary>The forward sail of one glide step: the horizontal velocity eases toward cruise speed along the view
        /// (forward speeds up, back brakes, left / right drift sideways), a gale pushes it downwind, and a wall it ran into
        /// eats the speed it took. The sink is <see cref="Sink"/>.</summary>
        public void Sail(float h, float v, ref Vector3 move)
        {
            if (!Open)
            {
                _velocity = new Vector3(move.x, 0f, move.z); // the wing opens with the run the jump had
            }
            else
            {
                var actual = _player.Body.velocity;
                actual.y = 0f;
                if (actual.sqrMagnitude < _velocity.sqrMagnitude)
                {
                    _velocity = actual; // blocked (a wall, a ledge): carry on from what we really did
                }
            }

            // The view's flattened forward is the body's: the camera only pitches under it (first and third person).
            var body = _player.transform;
            var game = _player.Game;
            float speed = v >= 0f ? Mathf.Lerp(CruiseSpeed, FastSpeed, v) : Mathf.Lerp(CruiseSpeed, SlowSpeed, -v);
            Vector3 target = (body.forward * speed) + (body.right * (h * SideSpeed));
            if (game != null && game.WindSpeed > 0.05f && game.ExposedToSky)
            {
                target += game.WindVector * WindDrift;
            }

            target.y = 0f;
            _velocity = Vector3.MoveTowards(_velocity, target, Accel * Time.deltaTime);
            move.x = _velocity.x;
            move.z = _velocity.z;
        }

        /// <summary>The open wing's hold on the fall: a fall faster than the sink brakes toward it, a slower one falls on
        /// under gravity until it gets there — never pushed upward. Call after this frame's gravity.</summary>
        public static float Sink(float verticalVelocity, float gravity, float dt)
            => verticalVelocity < -SinkSpeed ? Mathf.Min(-SinkSpeed, verticalVelocity + ((Brake + gravity) * dt)) : verticalVelocity;

        /// <summary>Holding Jump while falling with the glider where there is no air: say why nothing opens, once. Not
        /// before this world's environment has arrived — until then "no air" is only "not known yet".</summary>
        public void NoAirHint()
        {
            var game = _player.Game;
            if (_noAirHinted || game?.Localizer == null || game.Environment == null)
            {
                return;
            }

            _noAirHinted = true;
            game.ShowMessage(game.Localizer.Get("ui.hud.glider_no_air"));
        }

        /// <summary>Opens or folds the wing: the edge goes to the server (it shows the wing to everyone else) and the avatar,
        /// the opening rustle plays, and every open frame keeps the wind loop up.</summary>
        public void Set(bool active)
        {
            if (active)
            {
                ClientAudio.Instance?.GlideTick();
            }

            if (active == Open)
            {
                return;
            }

            Open = active;
            _player.Avatar?.SetGliding(active);
            _player.Game?.Network?.SendSetGliding(active);
            if (active)
            {
                ClientAudio.Instance?.Cue("glider_open", 0.8f);
            }
        }
    }
}
