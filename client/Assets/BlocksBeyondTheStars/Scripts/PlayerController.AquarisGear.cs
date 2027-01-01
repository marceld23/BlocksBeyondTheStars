// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the Aquaris gear needs from the controls (#4928, #4929, #4930), all of it by data fields any item may have: a
    /// weapon that fires while the control is held (<see cref="HandleHoldFire"/>), the further shots of one press
    /// (<see cref="NoteShot"/>), a drill and a pump with a longer reach (<see cref="MineFurther"/>, <see cref="PumpFurther"/>),
    /// faster swimming in the full armour (<see cref="SwimShare"/>) and the light stones' switch (<see cref="LightStonesOn"/>).
    /// What the hand did last is kept in <see cref="Hand"/> for whatever draws the held item. Nothing here decides a hit, a
    /// cooldown or a block: the server does.
    /// </summary>
    public sealed partial class PlayerController
    {
        private readonly HandAction _hand = new HandAction();
        private readonly HoldFireLatch _holdFire = new HoldFireLatch();

        /// <summary>What the hand did last: shots with their targets, the weapon's pause, digging. Times are <c>Time.time</c>,
        /// positions are scene positions. Read only.</summary>
        public HandAction Hand => _hand;

        // ---------------- a weapon that fires while the control is held (#4929) ----------------

        /// <summary>Once a frame from the on-foot update: with a <c>holdToFire</c> weapon in the hand the next shot follows as
        /// soon as the cooldown allows, for as long as the fire control stays down. The same controls as for the press: the
        /// fire key, the left click, the pad's fire button and trigger, the touch attack and mine buttons.</summary>
        private void HandleHoldFire()
        {
            if (Game?.Network == null || Camera == null)
            {
                return; // the gap in the frames ends a hold
            }

            var tool = HeldTool();
            bool key = !_trainExitHoldsFire; // #4302: the F that left the train does not fire
            bool down = InputMap.PrimaryDown() || (key && InputMap.Down(InputAction.PrimaryFire));
            bool held = InputMap.PrimaryHeld() || (key && InputMap.Held(InputAction.PrimaryFire));
            bool mayRepeat = tool != null && tool.HoldToFire && !CarryHoldsHands && !BinocularsRaised && !OverThere
                && Game.Health > 0f && Game.SuitEnergy >= tool.EnergyPerUse; // without energy the hold ends quietly; the next press says why
            if (_holdFire.Tick(Time.frameCount, down, held, Game.ItemInSlot(Game.SelectedHotbarSlot), mayRepeat) && WeaponSwingReady())
            {
                TriggerSwing();
                AttackNearestEnemy();
            }
        }

        // ---------------- one press, several shots (#4929) ----------------

        /// <summary>Called for every shot: notes it in <see cref="Hand"/> and, for a weapon with several shots per press, draws the
        /// further ones at the targets the server hits with them (<see cref="VolleyRules"/>, one rule for both).</summary>
        private void NoteShot(FxLook look, Vector3 from, Vector3 to, string targetId, Vector3 targetFeet, bool hit, Vector3 normal)
        {
            var tool = HeldTool();
            var extras = targetId != null ? VolleyPoints(tool, targetId, targetFeet) : NoPoints;
            var shots = HandAction.ShotsTo(tool, ToShared(to), extras);
            float pause = (tool?.CooldownSeconds ?? 0f) * Game.SwingCooldownFactor;
            _hand.NoteShot(Time.time, pause, shots, hit);
            ShootStone(pause);
            for (int i = 1; i < shots.Length; i++)
            {
                // Each from its own stone; otherwise a little beside each other, or shots at one target would look like one.
                var start = HeldFloatShape != null ? Muzzle(Camera.transform) : from + (Camera.transform.right * (i % 2 == 1 ? 0.14f : -0.14f));
                ShootStone(pause);
                Weapons.Fire(look, start, new Vector3(shots[i].X, shots[i].Y, shots[i].Z), hit, normal, local: true, terrain: hit && targetId == null);
            }
        }

        // ---------------- what floats (#4928) ----------------

        /// <summary>The held item's stones, null for an item that lies in the hand.</summary>
        private HeldFloatProperties HeldFloatShape => Game?.Content?.GetItem(ItemKey.Base(Game.ItemInSlot(Game.SelectedHotbarSlot) ?? string.Empty))?.HeldFloat;

        /// <summary>The stone that was asked for its muzzle has shot, in both views; it stays dark for <paramref name="pause"/> seconds.</summary>
        private void ShootStone(float pause)
        {
            _viewmodel?.FloatShot(pause);
            Avatar?.FloatShot(pause);
        }

        /// <summary>The floating tool works for a moment.</summary>
        private void WorkStones(float seconds)
        {
            _viewmodel?.FloatWork(seconds);
            Avatar?.FloatWork(seconds);
        }

        /// <summary>A floating item is taken: its stones fly together, then click into their places. Scrolled past, it clicks for nobody.</summary>
        private void CueGather(string key)
        {
            bool calm = UiKit.ReducedMotion;
            if (!calm && Time.time - _lastDrawCue > DrawCueGap)
            {
                ClientAudio.Instance?.Cue(FloatCues.Gather, 0.5f);
            }

            _lastDrawCue = Time.time;
            FxKit.Delay(calm ? 0f : HeldSwap.HolsterSeconds + HeldSwap.DrawSeconds, () =>
            {
                if (_heldKey == key)
                {
                    ClientAudio.Instance?.Cue(FloatCues.Click, 0.6f);
                }
            }, this);
        }

        private static readonly Vector3f[] NoPoints = System.Array.Empty<Vector3f>();

        /// <summary>Where the further shots of this press end. Only hostile machines and robbers, as the server sees them too.</summary>
        private IReadOnlyList<Vector3f> VolleyPoints(ToolProperties tool, string firstId, Vector3 firstFeet)
        {
            if (!VolleyRules.FiresVolley(tool))
            {
                return NoPoints;
            }

            var candidates = new List<(Vector3f Target, Vector3f Feet)>();
            foreach (var e in Game.PlanetEnemies)
            {
                if (e.Id != firstId && e.Hull > 0f
                    && VolleyRules.MayBeExtra(e.Hostile, e.Kind == GiantRideRules.GuardianGiantPlan,
                        down: e.Pose == GuardianPose.PoweredDown || e.Pose == GuardianPose.KnockedDown))
                {
                    var feet = ToShared(Game.ScenePos(e.X, e.Y, e.Z));
                    candidates.Add((feet, feet));
                }
            }

            var eye = transform.position + (Vector3.up * VolleyRules.EyeHeight);
            var picked = VolleyRules.PickExtras(tool, ToShared(transform.position), ToShared(Camera.transform.forward), ToShared(firstFeet), candidates,
                feet => WeaponLineClear(eye, new Vector3(feet.X, feet.Y + VolleyRules.EyeHeight, feet.Z)));
            for (int i = 0; i < picked.Count; i++)
            {
                picked[i] = new Vector3f(picked[i].X, picked[i].Y + 0.4f, picked[i].Z); // the height the first shot is drawn to
            }

            return picked;
        }

        private static Vector3f ToShared(Vector3 v) => new Vector3f(v.x, v.y, v.z);

        // ---------------- reach (#4928) ----------------

        /// <summary>How much farther than <see cref="Reach"/> the tool in hand mines. For the mining aim only: building, doors,
        /// crates and the interact key keep the normal reach. The server asks the same rule.</summary>
        private float MineFurther => Mathf.Max(0f, MiningRules.MineReach(HeldTool()) - MiningRules.NormalReach);

        /// <summary>How much farther the pump in hand draws; 0 for everything else.</summary>
        private float PumpFurther => MiningRules.IsFluidPump(Game.ItemInSlot(Game.SelectedHotbarSlot))
            ? Mathf.Max(0f, MiningRules.PumpReach(HeldTool()) - MiningRules.NormalReach)
            : 0f;

        // ---------------- the armour and the light stones (#4930, #4928) ----------------

        /// <summary>The swimmer's share of the walking speed: faster in the full Aquaris armour, in water only.</summary>
        private float SwimShare()
            => Game.WearsAquarisSuit() && Game.IsPlainWaterAt(transform.position + (Vector3.up * 1.1f)) ? AquarisSuitRules.SwimSpeed : SwimSpeedMul;

        /// <summary>What shines on the player now, by the rule the server asks too (<see cref="SuitEquipment.ShineOf"/>). Dark for a
        /// pilot over a planet.</summary>
        private LampShine Shine => Game == null ? LampShine.Dark : Game.LampShine(_lampOn && !Game.Airborne);

        /// <summary>The worn light stones shine: switched on with the lamp key. They win over a lamp with a beam, which rests.
        /// What the others see is <see cref="GearLook.LightStonesLit"/> in the presence mask.</summary>
        public bool LightStonesOn => Shine == LampShine.Stones;

        /// <summary>A lamp throws its beam: the worn one, or the recording tool's. For the gear strip.</summary>
        public bool LampBeamOn => LampOn && LampHasBeam;

        /// <summary>Whether the lit lamp throws a beam: a lamp on the helmet while no light stones are worn, or the recording tool's.</summary>
        private bool LampHasBeam => (_capture != null && _capture.LampLit) || Shine == LampShine.Beam;
    }
}
