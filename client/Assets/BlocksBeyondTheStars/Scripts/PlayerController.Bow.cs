// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A draw weapon in the player's own hand (#4183, the energy bow): the fire control — the fire key, the left click,
    /// the pad's fire button or trigger, the touch attack button — is HELD to draw and the bow shoots when it is let go.
    /// The Unity-free <see cref="DrawTrigger"/> tells the press, the draw, the full draw, the release and a dropped draw
    /// apart; here the control is read, the draw is shown (the first-person bow, the own figure, the hum of the string)
    /// and the release fires the ordinary attack with the draw it reached. The press-fire code of every other weapon
    /// steps aside for a draw weapon (<see cref="HoldingDrawWeapon"/>). Nothing here decides a hit, the damage or the
    /// reach — the server does, and bounds the claimed draw by its own clock (<c>GameServerDrawWeapons</c>).
    /// </summary>
    public sealed partial class PlayerController
    {
        private const string BowDrawCue = "energy_bow_draw";
        private const string BowReadyCue = "energy_bow_ready";

        private readonly DrawTrigger _bowTrigger = new DrawTrigger();
        private int _bowFrame = -1;
        private bool _bowHintShown;
        private AudioSource _bowHum; // the draw's hum on its own source: it ends with the draw, a pooled one-shot would not

        /// <summary>The held weapon is drawn and let go: a press of the fire control shoots nothing.</summary>
        private bool HoldingDrawWeapon() => Game != null && DrawWeaponRules.IsDrawWeapon(HeldTool());

        /// <summary>How far the held item reaches: a weapon its range — a draw weapon the range of a shot at
        /// <paramref name="charge"/> — and everything else the melee reach.</summary>
        private static float HeldReach(ToolProperties tool, float charge)
        {
            if (tool == null || tool.Kind != ToolKind.Weapon)
            {
                return MeleeRules.MeleeReach;
            }

            return DrawWeaponRules.IsDrawWeapon(tool) ? DrawWeaponRules.Range(tool, charge) : Mathf.Max(MeleeRules.MeleeReach, tool.Range);
        }

        /// <summary>The draw the reticle and the aim count with: the draw reached so far while the bow is drawn, a full
        /// one otherwise (what the bow could reach).</summary>
        private float AimCharge => _bowTrigger.Drawing ? _bowTrigger.Charge : 1f;

        /// <summary>Once a frame from the on-foot update: feeds the fire control to the trigger and does what it says.</summary>
        private void HandleBowWeapon()
        {
            _bowFrame = Time.frameCount;
            if (Game == null)
            {
                return;
            }

            var tool = HeldTool();
            bool bow = DrawWeaponRules.IsDrawWeapon(tool);
            bool held = InputMap.Held(InputAction.PrimaryFire) || InputMap.PrimaryHeld();
            if (_trainExitHoldsFire)
            {
                held = InputMap.PrimaryHeld(); // #4302: the F that left the train does not draw (the click still does)
            }

            bool inHand = bow && Camera != null && Game.Network != null && !CarryHoldsHands && !BinocularsRaised && Game.Health > 0f
                && !OverThere; // #3906: no weapon fires over there (the server refuses the shot)
            bool canPay = bow && Game.SuitEnergy >= tool.EnergyPerUse;
            var before = _bowTrigger.State;
            var step = _bowTrigger.Update(Time.deltaTime, held, inHand, canPay, bow ? tool.DrawSeconds : 0f);

            if (bow && !_bowHintShown)
            {
                // Once per world: the weapon in the hand is used like no other.
                _bowHintShown = true;
                Game.ShowMessage(HudUi.ExpandKeyTokens(Game.Localizer, Game.Localizer?.Get("ui.hud.bow_hold")
                    ?? "{key:PrimaryFire}: hold to draw the bow, let go to shoot. The longer you draw, the harder and farther the arrow flies."));
            }

            if (before == DrawTrigger.Phase.Idle && _bowTrigger.State == DrawTrigger.Phase.Waiting)
            {
                // Pressed with a suit too empty for an arrow: the bow does not draw, and says why.
                Game.ShowMessage(Game.Localizer?.Get("srv.attack.no_energy") ?? "Not enough suit energy to fire.");
            }

            if (step.Started)
            {
                StartBowHum();
            }

            if (step.Full)
            {
                ClientAudio.Instance?.Cue(BowReadyCue, 0.55f);
            }

            if (step.Cancelled)
            {
                EndOwnDraw();
            }
            else if (step.Released)
            {
                LooseOwnBow(step.Charge);
            }
            else if (_bowTrigger.Drawing)
            {
                ShowOwnDraw(BowPose.Shown(_bowTrigger.Charge));
            }
        }

        /// <summary>The control was let go: the arrow leaves with <paramref name="charge"/> — unless the last arrow left
        /// too short a time ago (the weapon's own time between two arrows, the server's rule too), then the string only
        /// relaxes.</summary>
        private void LooseOwnBow(float charge)
        {
            StopBowHum();
            if (!WeaponSwingReady())
            {
                ShowOwnDraw(0f);
                return;
            }

            AttackNearestEnemy(charge); // first: the arrow leaves from where it lies on the drawn string
            _viewmodel?.LooseBow();
            Avatar?.BowLoose();
        }

        private void ShowOwnDraw(float shown)
        {
            _viewmodel?.SetBowDraw(shown);
            Avatar?.SetBowDraw(shown);
        }

        /// <summary>The draw is over without a shot: the bow goes back to rest and the hum ends.</summary>
        private void EndOwnDraw()
        {
            StopBowHum();
            ShowOwnDraw(0f);
        }

        private void StartBowHum()
        {
            var audio = ClientAudio.Instance;
            var clip = audio != null ? audio.Clip(BowDrawCue) : null;
            if (clip == null)
            {
                return; // no clip in this build: the draw is silent, nothing else changes
            }

            if (_bowHum == null)
            {
                var go = new GameObject("BowDrawHum");
                go.transform.SetParent(transform, false);
                _bowHum = go.AddComponent<AudioSource>();
                _bowHum.playOnAwake = false;
                _bowHum.loop = false;
                _bowHum.spatialBlend = 0f;
            }

            _bowHum.clip = clip;
            _bowHum.volume = ClientAudio.EffectsVolume * 0.5f;
            _bowHum.Play();
        }

        private void StopBowHum()
        {
            if (_bowHum != null && _bowHum.isPlaying)
            {
                _bowHum.Stop();
            }
        }

        /// <summary>From <c>LateUpdate</c>: the on-foot update did not run this frame (a menu, a seat, a vehicle, the
        /// ship's view) — a draw that was on is dropped without a shot, and a control still down is no new press when
        /// the input comes back.</summary>
        private void LateBowWeapon()
        {
            if (_bowFrame != Time.frameCount && _bowTrigger.Cancel())
            {
                EndOwnDraw();
            }
        }
    }
}
