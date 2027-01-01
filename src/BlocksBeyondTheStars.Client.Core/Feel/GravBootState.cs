// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>
    /// What a body off the ground is doing, in heights (#4918): a jump of its own, a bounce of the grav boots, or any other
    /// fall — and from where. It is kept for EVERY player, because one rule holds for all: a landing at most
    /// <see cref="GravBootRules.FlatDepth"/> below where an own jump or a bounce started never costs health. Only
    /// <see cref="Cut"/>, <see cref="BounceSpeed"/> and <see cref="JumpSpeed"/> with boots belong to the wearer of the boots.
    /// <para>Heights, not times: a slow frame can neither start a bounce nor hide a fall. One frame calls
    /// <see cref="Hold"/> (the body has a hold) or <see cref="Air"/> (it has none), never both; on the landing frame
    /// <see cref="Land"/> comes first.</para>
    /// </summary>
    public sealed class GravBootState
    {
        /// <summary>A jump key pressed shorter than this counts as held this long, so a tap — also one remembered from just
        /// before the landing — always jumps the same height.</summary>
        public const float ShortestHold = 0.125f;

        private enum Way
        {
            /// <summary>Walked off an edge, a jetpack, a wing, a rope, a push: the depth counts from the highest point.</summary>
            Fall,
            Jump,
            Bounce,
        }

        private Way _way;
        private float _from;     // where the feet left the ground for the jump or the bounce
        private float _highest;  // the highest point since the last hold
        private float _rise;     // how high the bounce goes by the rules
        private float _sinceJump;
        private bool _tame;      // something carried, pushed or braked the body: it lands, but it does not bounce
        private bool _known;     // a height was seen since the last Reset

        /// <summary>How a landing came about — all a landing is judged by.</summary>
        public readonly struct Landing
        {
            public Landing(float depth, float fallen, bool endsBounce, bool tame)
            {
                Depth = depth;
                Fallen = fallen;
                EndsBounce = endsBounce;
                Tame = tame;
            }

            /// <summary>Blocks below the reference height: the take-off of an own jump or a bounce, otherwise the highest
            /// point of the way.</summary>
            public float Depth { get; }

            /// <summary>Blocks below the highest point of the way.</summary>
            public float Fallen { get; }

            public bool EndsBounce { get; }

            /// <summary>The body was carried or braked until now: no bounce.</summary>
            public bool Tame { get; }

            /// <summary>Flat ground, as far as health goes: an own jump, a bounce on the spot, a step down.</summary>
            public bool Flat => Depth <= GravBootRules.FlatDepth;
        }

        /// <summary>The body has a hold: ground, water, a ladder, a wall, the rope, flight. Every way starts here.</summary>
        public void Hold(float feetY)
        {
            _way = Way.Fall;
            _from = feetY;
            _highest = feetY;
            _tame = false;
            _known = true;
        }

        /// <summary>A frame without a hold. <paramref name="carried"/>: a wing, a jetpack, a brake or a panel in front of the
        /// player holds the body this frame — its landing does not bounce, unless it falls freely again before.
        /// <paramref name="ownWay"/>: the way it goes is no longer the jump's (a wing, a jetpack).</summary>
        public void Air(float feetY, bool carried, bool ownWay = true)
        {
            if (!_known)
            {
                Hold(feetY);
            }

            _highest = Math.Max(_highest, feetY);
            _tame = carried;
            if (!ownWay)
            {
                _way = Way.Fall;
            }
        }

        /// <summary>A jump starts at this height. The highest point is kept: a press just off an edge is no new way.</summary>
        public void Jump(float feetY) => Start(Way.Jump, feetY);

        /// <summary>A bounce starts at this height and goes <paramref name="rise"/> blocks up. Its way down counts from there, not
        /// from the peak the frames draw: at 30 frames a second that is a quarter of a block higher, enough for one bounce more.</summary>
        public void Bounce(float feetY, float rise)
        {
            Start(Way.Bounce, feetY);
            _rise = rise;
        }

        private void Start(Way way, float feetY)
        {
            _way = way;
            _from = feetY;
            _highest = _known ? Math.Max(_highest, feetY) : feetY;
            _sinceJump = 0f;
            _tame = false;
            _known = true;
        }

        /// <summary>A giant pushed the body: from now on the depth counts from the highest point.</summary>
        public void Knocked() => _way = Way.Fall;

        /// <summary>A teleport, a respawn, another world: no height from before counts.</summary>
        public void Reset()
        {
            _known = false;
            _way = Way.Fall;
            _tame = true;
        }

        /// <summary>The landing at this height. Ask before <see cref="Hold"/>.</summary>
        public Landing Land(float feetY)
        {
            if (!_known)
            {
                return new Landing(0f, 0f, false, true);
            }

            float top = _way == Way.Bounce ? Math.Min(_highest, _from + _rise) : _highest;
            float fallen = Math.Max(0f, top - feetY);
            float depth = _way == Way.Fall ? fallen : _from - feetY;
            return new Landing(depth, fallen, _way == Way.Bounce, _tame);
        }

        /// <summary>Jump let go in a full jump: the rise goes on at most as fast as a jump without the boots starts. Call every
        /// frame in the air, after gravity; changes nothing but a jump of the boots.</summary>
        public float Cut(float verticalVelocity, bool jumpHeld, float plainJumpSpeed, float dt)
        {
            if (_way != Way.Jump)
            {
                return verticalVelocity;
            }

            _sinceJump += Math.Max(0f, dt);
            return jumpHeld || _sinceJump < ShortestHold - 1e-4f ? verticalVelocity : Math.Min(verticalVelocity, plainJumpSpeed);
        }

        /// <summary>The speed a jump starts with. <paramref name="plainSpeed"/>: the jump without gear at this pull,
        /// <paramref name="bioFactor"/>: what a preparation does to its speed. Without boots it is the formula of always,
        /// held only by the height no jump passes.</summary>
        public static float JumpSpeed(float plainSpeed, float bioFactor, float jumpBoost, GravBootsProperties? boots, float pull)
        {
            float speed = plainSpeed * bioFactor;
            if (boots != null)
            {
                return GravBootRules.SpeedFor(GravBootRules.FullJump(GravBootRules.HeightOf(speed, pull), jumpBoost, boots, pull), pull);
            }

            return Math.Min(speed * (float)Math.Sqrt(1f + jumpBoost), GravBootRules.SpeedFor(GravBootRules.HighestJump, pull));
        }

        /// <summary>Jump held at a landing takes the larger of the two: the bounce, or the full jump.</summary>
        public static bool BounceWins(float bounceSpeed, bool wantsJump, float jumpSpeed)
            => bounceSpeed > 0f && (!wantsJump || bounceSpeed > jumpSpeed);

        /// <summary>The speed a landing throws the wearer up again, or 0: the boots stand. They bounce after a real fall
        /// (<see cref="GravBootsProperties.BounceFrom"/>) and go on bouncing until the next one would be too low.</summary>
        public static float BounceSpeed(in Landing landing, GravBootsProperties boots, float speed, float pull)
        {
            bool deep = landing.Depth >= boots.BounceFrom - GravBootRules.DepthSlack;
            if (landing.Tame || !(deep || landing.EndsBounce))
            {
                return 0f;
            }

            float height = GravBootRules.BounceHeight(boots, landing.Fallen, speed, pull);
            return height > 0f ? GravBootRules.SpeedFor(height, pull) : 0f;
        }
    }
}
