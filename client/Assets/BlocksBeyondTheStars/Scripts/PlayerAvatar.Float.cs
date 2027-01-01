// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>A floating item on the figure (#4928): its stones hang beside the head (<see cref="FloatFigure"/>), the hands are empty, and
    /// nothing is ever swung.</summary>
    public sealed partial class PlayerAvatar
    {
        private readonly FloatFigure _float = new FloatFigure();

        /// <summary>The own figure is seen over its right shoulder.</summary>
        public void SetSeenOverShoulder(bool over) => _float.OverShoulder = over;

        /// <summary>The next stone shoots: ask <see cref="TryMuzzle"/> first, it says where this shot starts; <paramref name="pause"/> is how
        /// long it stays dark (0 = the item's own). True when another shot of the same press came just before (one sound is
        /// enough); false for every other item too.</summary>
        public bool FloatShot(float pause = 0f)
        {
            if (_float.Stones == null)
            {
                return false;
            }

            FinishSwap();
            return _float.Stones != null && _float.Stones.Fire(pause);
        }

        /// <summary>The held tool works for a moment: a drill, a pump, a scanner made of stones. Nothing for every other item.</summary>
        public void FloatWork(float seconds)
        {
            if (_float.Stones != null)
            {
                _float.Stones.Work(seconds);
            }
        }

        /// <summary>What another player did with their item, as their stones show it (<see cref="FxActionKinds"/>); the answer is
        /// <see cref="FloatShot"/>'s.</summary>
        public bool FloatUsed(byte action, bool byHand)
        {
            if (action == FxActionKinds.Shot)
            {
                return FloatShot();
            }

            if (!byHand && action is FxActionKinds.Mine or FxActionKinds.Scan or FxActionKinds.Gadget)
            {
                FloatWork(FloatStones.RemoteWorkSeconds);
            }

            return false;
        }

        /// <summary>After everything that places the body: the stones beside it.</summary>
        private void PlaceFloat(float dt)
        {
            if (_float.Stones != null && _visible)
            {
                var body = _lying || _gliding || _down ? FloatBody.Away
                    : _climbing || _seated || _sitting || _roped || CarryShows ? FloatBody.Busy
                    : FloatBody.Free;
                _float.Pose(dt, transform, body, 1f - _swap.Drop, _headPose.LookWanted);
            }
        }
    }
}
