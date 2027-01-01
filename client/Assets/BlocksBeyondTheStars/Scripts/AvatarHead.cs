// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where a figure's head turns, and what it says with it (#4779): the look at somebody (yaw and pitch, eased), a tilt, the turn of
    /// the upper body that goes with a far look, and the gestures of the head alone, the nod, the shake and the look up at the sky.
    /// The gestures come on top of the look (<see cref="HeadGestures.Yaw"/>), so a villager shakes its head at the one it looks at, on
    /// its feet, on a chair and in a train. They stop for somebody asleep, on a ladder or defeated. The sum of it all stays within what
    /// the neck and the clothes allow (<see cref="HeadLimits"/>, #4776). Also here: whether somebody in bed is awake.
    /// </summary>
    internal sealed class AvatarHead
    {
        private static readonly Vector3 NeckPoint = new Vector3(0f, HeadLimits.NeckY, HeadLimits.NeckZ);

        private float _nodLeft, _shakeLeft, _lookUpLeft, _lookUpSeconds = 4f;
        private float _yawWanted = float.NaN, _yaw, _yawBlend, _pitchWanted, _pitch;
        private float _tiltWanted, _tilt, _turnWanted, _turn;
        private float _beat;
        private HeadWear _wear;
        private HeadStance _stance;
        private bool _chestPiece;

        /// <summary>In bed, but not asleep: the eyes half open, the head follows a visitor on the pillow.</summary>
        public bool AwakeInBed { get; set; }

        /// <summary>A full beard hangs before the neck: the head turns less.</summary>
        public bool FullBeard { get; set; }

        /// <summary>The head is tipped back to the sky: nobody is looked at meanwhile.</summary>
        public bool LooksUp => _lookUpLeft > 0f;

        /// <summary>How much of the look up plays now (0 to 1), for the hand that shades the eyes.</summary>
        public float LookUpShare => _lookUpLeft > 0f ? HeadGestures.LookUp(1f - Mathf.Clamp01(_lookUpLeft / _lookUpSeconds)) : 0f;

        /// <summary>How far the clothes let the head turn on the neck, and the upper body with it (#4780).</summary>
        public float NeckTurn => HeadLimits.Turn(_wear, _chestPiece, 0f);

        public float BodyTurnLimit => HeadLimits.UpperTurn(_chestPiece);

        /// <summary>How far down the head is tipped against the upper body now (degrees), with every gesture and limit.</summary>
        public float Pitch { get; private set; }

        /// <summary>The upper body's turn now, in degrees.</summary>
        public float UpperTurn => _turn;

        /// <summary>Turns the head to <paramref name="yaw"/> degrees relative to the body; NaN frees it.</summary>
        public void LookAt(float yaw) => _yawWanted = yaw;

        /// <summary>The look as it was told, without the limits of the neck.</summary>
        public float LookWanted => _pitchWanted;

        public void LookPitch(float pitch) => _pitchWanted = float.IsNaN(pitch) ? 0f : pitch;

        public void TiltTo(float degrees) => _tiltWanted = float.IsNaN(degrees) ? 0f : Mathf.Clamp(degrees, -HeadLimits.Tilt, HeadLimits.Tilt);

        public void TurnTo(float degrees) => _turnWanted = float.IsNaN(degrees) ? 0f : Mathf.Clamp(degrees, -HeadLimits.BodyTurn, HeadLimits.BodyTurn);

        public void Nod() => _nodLeft = AvatarGestures.NodSeconds;

        public void Shake() => _shakeLeft = EmoteCurves.HeadShakeSeconds;

        public void LookUp(float seconds) => _lookUpLeft = _lookUpSeconds = Mathf.Max(0.5f, seconds);

        /// <summary>The head goes with the beat of a dance this frame.</summary>
        public void Beat(float yaw) => _beat = yaw;

        /// <summary>Ends the nod and the shake (a new gesture takes over).</summary>
        public void EndGestures() => _nodLeft = _shakeLeft = 0f;

        /// <summary>What the figure wears and does now, for the limits of this frame.</summary>
        public void Fit(HeadWear wear, bool chestPiece, HeadStance stance)
        {
            _wear = FullBeard && wear == HeadWear.Free ? HeadWear.Helmet : wear;
            _chestPiece = chestPiece;
            _stance = stance;
        }

        /// <summary>One frame. <paramref name="gestures"/>: the head is free for a gesture (not asleep, climbing or defeated);
        /// <paramref name="turns"/>: the body's pose lets the upper body turn.</summary>
        public void Step(float dt, bool lying, bool gestures, bool turns)
        {
            _beat = 0f;
            _nodLeft = gestures ? Mathf.Max(0f, _nodLeft - dt) : 0f;
            _shakeLeft = gestures ? Mathf.Max(0f, _shakeLeft - dt) : 0f;
            _lookUpLeft = gestures && !lying ? Mathf.Max(0f, _lookUpLeft - dt) : 0f;

            // #2434: eased, so the 10 Hz presence steps read as a glance, not a twitch. A head does not fold onto the chest, and one
            // on a pillow only comes up a little.
            bool free = !lying || AwakeInBed;
            float pitch = !free ? 0f : lying ? Mathf.Clamp(_pitchWanted, 0f, HeadGestures.PillowLift)
                : HeadLimits.Pitch(_pitchWanted, _stance);
            _pitch = Mathf.Lerp(_pitch, pitch, Ease(dt, 10f));

            // #2593: the head turns towards someone instead of the idle look-around, eased both ways; with no target the blend
            // sinks to 0 and the yaw is the pose's own again.
            bool looking = free && !float.IsNaN(_yawWanted);
            float ease = Ease(dt, 8f);
            if (looking)
            {
                float limit = lying ? HeadGestures.PillowYaw : AvatarGestures.LookYawLimit;
                _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(_yawWanted, -limit, limit), ease);
            }

            _yawBlend = Mathf.Lerp(_yawBlend, looking ? 1f : 0f, ease);
            _tilt = Mathf.Lerp(_tilt, gestures ? _tiltWanted : 0f, ease);
            _turn = Mathf.Lerp(_turn, turns ? _turnWanted : 0f, Ease(dt, 5f));
        }

        /// <summary>The head's turn against the upper body: the pose's own yaw and nod, the look, the gestures on top, less what the
        /// head takes back of the upper body's lean and turn (#3883), and the sum of it within the limits.</summary>
        public Quaternion Pose(float yaw, float nod, float steadyPitch, float steadyYaw)
        {
            nod += _nodLeft > 0f ? AvatarGestures.Nod(1f - Mathf.Clamp01(_nodLeft / AvatarGestures.NodSeconds)) : 0f;
            nod -= HeadGestures.LookUpTilt * LookUpShare;
            float pitch = Pitch = HeadLimits.Pitch(_pitch + nod - steadyPitch, _stance);
            float room = HeadLimits.Turn(_wear, _chestPiece, pitch);
            float gesture = _beat + (_shakeLeft > 0f ? HeadGestures.Shake(1f - Mathf.Clamp01(_shakeLeft / EmoteCurves.HeadShakeSeconds)) : 0f);
            float turned = HeadGestures.Yaw(yaw - steadyYaw, _yaw - steadyYaw, _yawBlend > 0.001f ? _yawBlend : 0f, gesture, room);
            return Quaternion.Euler(pitch, turned, Mathf.Clamp(_tilt, -HeadLimits.Tilt, HeadLimits.Tilt));
        }

        /// <summary>Where the head's middle goes with that turn: it turns about the neck, not about itself (#4776). A child's larger
        /// head sits higher.</summary>
        public static void Place(Transform head)
        {
            bool child = head.localScale.y > ChildFigure.HeadSize * 1.1f;
            var rest = new Vector3(0f, child ? ChildFigure.ChildHeadCentre : ChildFigure.HeadCentre, 0f);
            head.localPosition = NeckPoint + (head.localRotation * (rest - NeckPoint));
        }

        private static float Ease(float dt, float rate) => dt > 0f ? 1f - Mathf.Exp(-dt * rate) : 1f;
    }
}
