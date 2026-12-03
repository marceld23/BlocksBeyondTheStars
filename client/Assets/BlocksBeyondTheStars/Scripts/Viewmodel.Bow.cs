// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A bow in the first-person view (#4184, the energy bow). At rest it stands upright at the right of the view, its
    /// string toward the eye (<see cref="HeldStance.Bow"/>). While the fire control is held the bow comes up toward the
    /// middle (<see cref="BowPose.Aim"/>: the stave fully upright and leaning in a little, the arrow level at the
    /// crosshair), the string is pulled back with the draw (<see cref="EnergyBowString"/>) and the free hand — the left
    /// climbing hand on the left holder, like the hand that racks a gun (#3134) — comes up and holds the nock. On the
    /// release the hand lets go and drops away, the bow tips forward a little and sinks back to rest.
    /// <para>No cost while no bow is held: every method here returns on the first line.</para>
    /// </summary>
    public sealed partial class Viewmodel
    {
        private const float BowRaisePerSecond = 6f;   // up at the aim in about a sixth of a second
        private const float BowLowerPerSecond = 3f;
        private const float BowHandInPerSecond = 9f;  // the string hand comes up fast (a tap must still show it) …
        private const float BowHandOutPerSecond = 5f; // … and drops away after the release

        // The string hand (camera-local degrees): knuckles tipped up so the forearm runs down out of view, turned toward
        // the bow — the free hand's pose on a gun's slide (Viewmodel.Flourish.cs).
        private static readonly Vector3 BowHandEuler = new Vector3(-40f, 30f, 10f);

        // Where the string hand comes up from and drops back to (camera space, from the nock): below, out of view.
        private static readonly Vector3 BowHandAway = new Vector3(-0.06f, -0.34f, -0.03f);

        private EnergyBowString _bowString; // the string on the held bow; null for every other item
        private float _bowDraw;      // the shown draw the controller reports (0 = not drawing)
        private float _bowRaise;     // 0..1: how far the bow is up at the aim
        private float _bowCant;      // degrees round the view axis this frame
        private float _bowHand;      // 0..1: the string hand on its way to the nock
        private float _bowHandDraw;  // the draw the string hand holds (kept after the release, while it drops away)
        private float _bowLooseAt = float.NegativeInfinity;
        private bool _bowHandShown;

        /// <summary>A new model is in the hand (<see cref="BuildHeld"/>): its string, if it is a bow with one.</summary>
        private void AttachBow()
        {
            _bowString = _mesh != null ? _mesh.GetComponent<EnergyBowString>() : null;
            _bowDraw = _bowRaise = _bowCant = _bowHand = 0f;
            _bowLooseAt = float.NegativeInfinity;
        }

        /// <summary>The held bow is drawn to <paramref name="shown"/> (0..1, <see cref="BowPose.Shown"/>; 0 = it is not).
        /// Called every frame of the draw. A draw cuts a hotbar switch short, like every use of an item.</summary>
        public void SetBowDraw(float shown)
        {
            if (shown > 0f)
            {
                FinishSwap();
            }

            if (_bowString == null)
            {
                return;
            }

            _bowDraw = Mathf.Clamp01(shown);
            _bowString.SetDraw(_bowDraw);
        }

        /// <summary>The string is let go: it snaps forward, the hand drops away and the bow follows through.</summary>
        public void LooseBow()
        {
            if (_bowString == null)
            {
                return;
            }

            _bowDraw = 0f;
            _bowLooseAt = Time.time;
            _bowString.Loose();
        }

        /// <summary>The bow's part of the right hand's pose (camera-local offsets on the rest pose), from <see cref="Tick"/>.</summary>
        private void PoseBow(float dt, ref Vector3 posOff, ref Vector3 rot)
        {
            _bowCant = 0f;
            if (_bowString == null)
            {
                return;
            }

            float sinceLoose = Time.time - _bowLooseAt;
            bool up = _bowDraw > 0f || sinceLoose < BowPose.AimHoldSeconds;
            _bowRaise = Mathf.MoveTowards(_bowRaise, up ? 1f : 0f, dt * (up ? BowRaisePerSecond : BowLowerPerSecond));
            var (shift, turn, cant) = BowPose.Aim(_bowRaise);
            posOff += new Vector3(shift.X, shift.Y, shift.Z);
            rot += new Vector3(turn.X, turn.Y, turn.Z);
            _bowCant = cant;
            if (UiKit.ReducedMotion)
            {
                return;
            }

            // The release: the bow tips forward a little and settles. At a full draw the arm trembles faintly.
            float follow = BowPose.FollowThrough(sinceLoose);
            posOff += new Vector3(0f, -0.008f, 0.03f) * follow;
            rot.x += 7f * follow;
            if (_bowDraw >= BlocksBeyondTheStars.Shared.Definitions.DrawWeaponRules.FullCharge)
            {
                float t = Time.time;
                posOff += new Vector3(Mathf.Sin(t * 47f), Mathf.Sin(t * 61f), 0f) * 0.0012f;
            }
        }

        /// <summary>After the holder was posed this frame: leans the bow by its cant and puts the string hand on the nock.</summary>
        private void FinishBowPose(float dt)
        {
            if (_bowString == null)
            {
                HideBowHand();
                return;
            }

            if (_bowCant != 0f)
            {
                _holder.localRotation = Quaternion.AngleAxis(_bowCant, Vector3.forward) * _holder.localRotation;
            }

            if (_bowDraw > 0f)
            {
                _bowHandDraw = _bowDraw;
            }

            _bowHand = Mathf.MoveTowards(_bowHand, _bowDraw > 0f ? 1f : 0f, dt * (_bowDraw > 0f ? BowHandInPerSecond : BowHandOutPerSecond));
            if (_bowHand <= 0f)
            {
                HideBowHand();
                return;
            }

            if (EnsureClimbHands())
            {
                ApplyVisible(); // a freshly built pair is hidden where it does not belong (the right one sits on the bow's holder)
            }

            _bowHandShown = true;
            SetActive(_holderL.gameObject, true);
            SetActive(_climbL, true);

            // The nock in camera space — on the bow's holder, which is scaled with the FOV like the item — and the fist a
            // little behind it; the hand comes up to there from below the view and drops back the same way.
            _bowString.Ends(out var upper, out var lower);
            var nock = BowPose.Nock(upper, lower, _bowHandDraw);
            var hold = new Vector3(nock.X, nock.Y + BowPose.HandBehindNock, nock.Z) * (ItemScale * _fovScale);
            var onString = _holder.localPosition + (_holder.localRotation * hold);
            float k = Mathf.SmoothStep(0f, 1f, _bowHand);
            var fist = Vector3.Lerp(onString + Compensated(BowHandAway), onString, k);
            _holderL.localPosition = fist - (Quaternion.Euler(BowHandEuler) * (OffHandFist * _fovScale));
            _holderL.localEulerAngles = BowHandEuler;
        }

        /// <summary>The string hand goes: the left holder and the left climbing hand are back to what the gloves and the
        /// climb want of them — hidden otherwise.</summary>
        private void HideBowHand()
        {
            if (!_bowHandShown)
            {
                return;
            }

            _bowHandShown = false;
            _bowHand = 0f;
            ApplyVisible();
        }
    }
}
