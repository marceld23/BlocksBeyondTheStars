// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's side of <see cref="StandInGround"/> (#4911): walking, driving and standing behind a menu go on where the
    /// ground has not arrived yet. It answers the rule's questions from the chunks, the streamed blocks and the map of the
    /// natural land (<c>FarTerrainSource.StandHeight</c>, there whatever the view distance and the preset), puts the body onto
    /// a late chunk, and shows "Stabilising position" while it lasts. One instance for the walk and the speeder.
    /// </summary>
    internal sealed class PlayerStandIn : IStandInWorld
    {
        private readonly PlayerController _player;
        private readonly StandInGround _rule = new StandInGround();
        private bool _hintShown;
        private int _frame = -1;

        public PlayerStandIn(PlayerController player) => _player = player;

        /// <summary>The body stands on the stand-in floor: what <c>isGrounded</c> is for real ground.</summary>
        public bool Standing => _rule.Standing;

        /// <summary>The ground under the body has not arrived yet.</summary>
        public bool Missing => _rule.Missing;

        /// <summary>The share of its speed the body was left with by the last <see cref="Limit"/> (<see cref="StandInGround.Share"/>).</summary>
        public float Share => _rule.Share;

        /// <summary>False for a touch-down on the stand-in floor and for the first one on real ground after it: no fall damage,
        /// no bounce (<see cref="StandInGround.LandingIsReal"/>).</summary>
        public bool LandingIsReal => _rule.LandingIsReal;

        /// <summary>A teleport or another world: nothing carries over.</summary>
        public void Reset()
        {
            _rule.Reset();
            ShowHint(false);
        }

        /// <summary>
        /// The start of a movement frame. <paramref name="active"/> is false while something else holds the body (water, a
        /// ladder, a wall, the rope's winch, creative flight, a train, zero-g). Answers whether the body stands — on real ground
        /// (<paramref name="realGround"/>) or on the stand-in floor. <paramref name="hover"/>: how far the feet are kept over the
        /// ground (the speeder).
        /// </summary>
        public bool Begin(bool realGround, bool active, float hover = 0f)
        {
            _frame = Time.frameCount;
            if (!active || _player.Game == null || _player.Game.World == null)
            {
                Reset();
                return realGround;
            }

            Vector3 feet = _player.transform.position - (Vector3.up * hover);
            bool carried = !_player.Game.GroundKnownAt(feet - (Vector3.up * 0.05f)) && OnSomethingElse(feet);
            if (_rule.Begin(this, feet.x, feet.y, feet.z, realGround, carried, Time.deltaTime, out var place))
            {
                _player.SnapTo(new Vector3(place.X, place.Y + hover, place.Z)); // the chunk is here: onto what stands there
                return realGround;
            }

            ShowHint(_rule.Hint);
            return realGround || _rule.Standing;
        }

        /// <summary>The end of a movement frame, before the controller moves by <paramref name="move"/> (blocks/s).</summary>
        public void Limit(ref Vector3 move)
        {
            Vector3 feet = _player.transform.position;
            _rule.Limit(this, feet.x, feet.y, feet.z, ref move.x, ref move.z, ref move.y, Time.deltaTime);
        }

        /// <summary>The speeder's frame: <paramref name="groundY"/> becomes the stand-in floor where the ground is missing; answers
        /// the share of its speed the speeder has.</summary>
        public float Drive(float hover, Vector3 velocity, ref float groundY)
        {
            float feetY = _player.transform.position.y - hover;
            Begin(!float.IsNaN(groundY) && Mathf.Abs(groundY - feetY) < 1f, active: true, hover);
            Vector3 to = _player.transform.position + (velocity * Time.deltaTime);
            if (_rule.TryFloor(this, to.x, to.z, to.y - hover, hover, out float floor))
            {
                groundY = floor;
            }

            return _rule.SpeedScale;
        }

        /// <summary>After the frame: no movement step ran (a seat, the flight view, a paused world) — no hint stays behind.</summary>
        public void EndFrame()
        {
            if (_frame != Time.frameCount)
            {
                ShowHint(false);
            }
        }

        private void ShowHint(bool show)
        {
            if (show != _hintShown && _player.Game != null)
            {
                _hintShown = show;
                _player.Game.SettlingHint = show;
            }
        }

        /// <summary>A ship's deck, a lift or another thing that is no chunk right under the feet.</summary>
        private bool OnSomethingElse(Vector3 feet)
            => Physics.Raycast(feet + (Vector3.up * 0.5f), Vector3.down, out var hit, 1.2f, PlayerController.WorldRayMask, QueryTriggerInteraction.Ignore)
               && hit.collider != _player.Body && !_player.Game.IsChunkCollider(hit.collider, hit.point);

        bool IStandInWorld.Known(int x, int y, int z) => _player.Game.GroundKnownAt(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));

        bool? IStandInWorld.Solid(int x, int y, int z)
        {
            var game = _player.Game;
            if (game.Content == null || !game.World.TryGetBlock(x, y, z, out var block))
            {
                return null;
            }

            return !block.IsAir && PlayerController.IsCollidingKey(game.Content.BlockById(block)?.Key);
        }

        bool IStandInWorld.TryNaturalStand(int x, int z, float feetY, out float standY)
        {
            var source = _player.Game.FarView != null ? _player.Game.FarView.MainThreadSource : null;
            standY = source != null ? source.StandHeight(x, z, feetY) : 0f;
            return source != null;
        }
    }
}
