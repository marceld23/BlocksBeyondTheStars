// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the held item rests in the first-person view (#3763: its stance, the turn and the shift that go with it) and the left
    /// hand under a rifle (#4920). Every gun is in the right hand; a rifle lies in the left one too. That second hand is the plain
    /// suit hand, mirrored, and hangs on the gun's own model: it follows every bob, kick, reload and switch by itself, sinks away
    /// with the gun when a climb starts and goes with it when the item changes. Where it holds is <see cref="RiflePose"/>.
    /// <para>It lets go while the player needs the hand (<see cref="Busy"/>) and comes back afterwards.</para>
    /// </summary>
    public sealed class RifleHands
    {
        /// <summary>The stance of the item in the hand.</summary>
        public HeldStance Stance { get; private set; }

        /// <summary>Added to the view's rest turn (degrees).</summary>
        public Vector3 Turn { get; private set; }

        /// <summary>Added to the view's rest position (metres).</summary>
        public Vector3 Shift { get; private set; }

        /// <summary>The left hand is needed elsewhere: it is off the gun.</summary>
        public bool Busy { get; set; }

        /// <summary>The left hand still holds the rifle: it has not let go yet, or it is back.</summary>
        public bool LeftOnGun => _hand != null && _away < 1f;

        /// <summary>A rifle is in the hands.</summary>
        public bool Rifle => Stance == HeldStance.Rifle;

        /// <summary>The share of a pistol's kick the gun makes.</summary>
        public float Kick => Rifle ? RiflePose.KickShare : 1f;

        private Transform _hand;
        private System.Numerics.Vector3 _foreEnd, _magazine;
        private float _away;

        /// <summary>The item that comes into the hand: its stance, and how much higher (<paramref name="lift"/>) it rests.</summary>
        public void Take(HeldItem.Kind kind, string itemStance, float lift)
        {
            Stance = HeldStances.For(kind.ToString(), itemStance);
            var turn = HeldStances.RestTurn(Stance);
            var shift = HeldStances.RestShift(Stance);
            Turn = new Vector3(turn.X, turn.Y, turn.Z);
            Shift = new Vector3(shift.X, shift.Y + lift, shift.Z);
            _hand = null; // it went with the old model
        }

        /// <summary>Puts the left hand under a freshly built rifle. The name "Hand" keeps it out of the gun's own parts
        /// (<see cref="HeldItem.MuzzleOf"/>).</summary>
        public void Attach(GameObject gun, string itemKey, Vector3 restEuler)
        {
            if (!Rifle || gun == null)
            {
                return;
            }

            var parts = PartsOf(itemKey);
            _foreEnd = RiflePose.ForeEnd(parts, RiflePose.ViewHold);
            _magazine = RiflePose.Magazine(parts);
            _hand = new GameObject("Hand").transform;
            _hand.SetParent(gun.transform, false);
            HeldItem.BuildClimbHand(_hand, HeldItem.For(null, null).tint, left: true, gloves: false, claws: false);
            _away = Busy ? 1f : 0f;
            Place(restEuler, default);
        }

        /// <summary>One frame: the hand lets go or comes back, and goes to the magazine and back while the gun is reloaded.</summary>
        public void Pose(float dt, Vector3 restEuler, HeldFlourishPose reload)
        {
            if (_hand == null)
            {
                return;
            }

            _away = Mathf.MoveTowards(_away, Busy ? 1f : 0f, dt / RiflePose.LetGoSeconds);
            Place(restEuler, reload);
        }

        private void Place(Vector3 restEuler, HeldFlourishPose reload)
        {
            if (_hand.gameObject.activeSelf != (_away < 1f))
            {
                _hand.gameObject.SetActive(_away < 1f);
            }

            var view = restEuler + Turn;
            var (at, turn) = RiflePose.ViewHand(_foreEnd, _magazine, new System.Numerics.Vector3(view.x, view.y, view.z),
                reload.OffHand, reload.OffHandPull, _away);
            _hand.localPosition = new Vector3(at.X, at.Y, at.Z);
            _hand.localRotation = new Quaternion(turn.X, turn.Y, turn.Z, turn.W);
        }

        /// <summary>The parts both views hold a rifle by: the item's own model. A player's own look of the tool goes by them too, so
        /// it is held like the rifle it is.</summary>
        internal static System.Collections.Generic.List<HeldItemShapes.Part> PartsOf(string itemKey)
        {
            var model = string.IsNullOrEmpty(itemKey) ? null
                : HeldItem.ModelResolver?.Invoke(BlocksBeyondTheStars.Shared.State.ItemKey.Base(itemKey));
            return HeldItemShapes.Parts(nameof(HeldItem.Kind.Gun), new HeldItemShapes.Rgb(0.6f, 0.6f, 0.6f), model);
        }
    }
}
