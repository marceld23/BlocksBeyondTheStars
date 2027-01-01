// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The context-actions list (#1042/#1043): one control — the touch ACT button, the pad's left-stick
    /// click, or a bound key — opens a short list of every gameplay verb that applies <i>right now</i>
    /// (rotate the held shape, trade / dock with the player beside you, undock, loot the crate in reach,
    /// toggle the lamp, deploy a station in EVA, …). Picking an entry injects that <see cref="InputAction"/>
    /// for the next frame through <see cref="InputMap.InjectNextFrame"/>, so every existing poll site
    /// (<see cref="PlayerController"/>, <see cref="PlayerInteractions"/>, <see cref="SpaceView"/>) fires
    /// exactly as if its key had been pressed — no second rule set, no per-verb wiring.
    ///
    /// Why a list and not more buttons: the keyboard has a letter for each of these 20-odd verbs, but the
    /// stock Xbox layout has two free buttons and a tablet screen has room for a handful of thumb targets.
    /// The frequent verbs still get direct touch buttons (ROTATE, PLACE, MAP, NEXT, ATTACK); this list is
    /// the long tail, filtered by applicability so it never offers a dead action.
    ///
    /// Same construction as <see cref="HotbarActionUi"/>: a plain screen-space canvas (not the diegetic
    /// HUD canvas, whose RT hit-testing lands wrong), <see cref="UiNav"/> for stick navigation, and menu
    /// ownership through the cursor arbiter (#413) so on-foot / flight control freezes while it is up.
    /// </summary>
    public sealed class ContextActionsUi : UiPanel
    {
        public PlayerController Player;
        public PlayerInteractions Interactions;
        public VegaPanel Vega;

        private readonly List<int> _scratch = new List<int>(16); // indices into Table, one per action

        /// <summary>One candidate verb: the action, whether it applies in the current situation, and the label when the
        /// action means something more specific here than its key label (#2724/#2725: "go over", "back to my ship").</summary>
        private readonly struct Entry
        {
            public readonly InputAction Action;
            public readonly Func<ContextActionsUi, bool> Applies;
            public readonly string LabelKey; // null = the action's own label (InputMap.LabelKey)

            public Entry(InputAction action, Func<ContextActionsUi, bool> applies, string labelKey = null)
            {
                Action = action;
                Applies = applies;
                LabelKey = labelKey;
            }
        }

        // The verb table, in display order. Predicates mirror the precondition each handler checks (see the
        // PlayerController / PlayerInteractions probes) so an offered verb always does something. Verbs the
        // player already has a direct touch button for (jump/mine/place/use/…) are not listed. When two entries
        // of one action apply, the first one is shown (a specific label before the general one).
        private static readonly Entry[] Table =
        {
            // On foot.
            new Entry(InputAction.RotateShape, u => u.OnFoot && u.Player != null && u.Player.HeldRotatable),
            new Entry(InputAction.RequestTrade, u => u.OnFoot && u.Interactions != null && u.Interactions.CanRequestTrade), // #2725: docked too
            new Entry(InputAction.RequestDock, u => u.OnFoot && u.Interactions != null && u.Interactions.CanGoOverOnFoot, "ui.visit.go_over"), // #4897
            new Entry(InputAction.RequestDock, u => u.OnFoot && u.Interactions != null && u.Interactions.CanRequestDock),
            new Entry(InputAction.Disembark, u => u.OnFoot && u.Interactions != null && u.Game.Visiting, "ui.visit.back"), // #2725: a guest's U goes home
            new Entry(InputAction.Disembark, u => u.OnFoot && u.Interactions != null && u.Interactions.CanDisembark),
            new Entry(InputAction.ToggleStationZeroG, u => u.OnFoot && u.Interactions != null && u.Interactions.CanToggleStationZeroG), // #1842
            new Entry(InputAction.LootContainer, u => u.OnFoot && u.Player != null && u.Player.NearContainer),
            // #2018: food in hand + a begging animal near. #3766: with nothing to feed the same control lifts the block in the
            // hand and puts it back — it has no pad button and a tablet has no letters, so this list is their way to it.
            new Entry(InputAction.FeedCreature, u => u.OnFoot && u.Player != null
                && (u.Player.CanFeedCreature || u.Player.CanLiftBlock || u.Player.CarryingBlock)),
            new Entry(InputAction.DepositToCrate, u => u.OnFoot && u.Player != null && (u.Player.NearCrate || u.Player.CanStowToCargo)),
            new Entry(InputAction.RepairWreck, u => u.OnFoot && u.Player != null && (u.Player.NearWreck || u.Player.CanRepairOwnShip)), // own ship at its cockpit/console too (#1561 gave R that meaning; pads had no way in)
            new Entry(InputAction.StowVehicle, u => u.OnFoot && u.Player != null && u.Player.CanConnectLamps, "ui.light_switch.connect"), // #4587
            new Entry(InputAction.StowVehicle, u => u.OnFoot && u.Player != null && u.Player.NearOwnParkedSpeeder && !u.Player.CanConnectLamps),
            new Entry(InputAction.RecallVehicle, u => u.OnFoot && u.Player != null && u.Player.CanRecallVehicle), // at the cockpit (#1661)
            // #4565: below what lies in front of the player. It led the list, so the pad's first A in it answered VEGA — a line is
            // up most of the time — while the player wanted the loot. The stock pad has its own button for it anyway.
            new Entry(InputAction.VegaContinue, u => u.Vega != null && u.Vega.LineShowing),
            new Entry(InputAction.PingMarker, u => u.OnFoot), // "look here!" for allies + crew (#1217)
            new Entry(InputAction.EmoteWheel, u => u.OnFoot), // the emote wheel — the pad's and the tablet's way in
            new Entry(InputAction.PrimaryFire, u => u.OnFoot && u.Player != null && (u.Player.HoldsWeapon || u.Player.CarryingBlock)), // #3766: with a block up it throws it
            new Entry(InputAction.ToggleThermal, u => u.OnFoot && u.Player != null && u.Player.BinocularsRaised),
            new Entry(InputAction.PlanetMap, u => u.OnFoot && !u.Game.InSpace),
            new Entry(InputAction.ToggleThirdPerson, u => u.OnFoot),
            new Entry(InputAction.ToggleLamp, u => u.OnFoot && u.Game.WearsLamp()),               // #2291: only with a worn lamp (#3339: any lamp)
            new Entry(InputAction.ToggleStealth, u => u.OnFoot && u.Game.Wears("stealth_suit")), // #2291: the cloak, suit worn
            new Entry(InputAction.ToggleChat, u => u.OnFoot),

            // At the helm.
            new Entry(InputAction.FlightPadChooser, u => u.Piloting),
            new Entry(InputAction.FlightEnterInterior, u => u.Piloting),
            new Entry(InputAction.FlightAutopilot, u => u.Piloting),
            new Entry(InputAction.FlightMap, u => u.Piloting),
            new Entry(InputAction.FlightTargetHostile, u => u.Piloting), // #2277: the pad has R3 too; touch reaches it only here
            new Entry(InputAction.FlightTargetNext, u => u.Piloting),
            new Entry(InputAction.FlightTargetAhead, u => u.Piloting),   // #2326: no free pad button at the helm (RB fires) — the list is the stock route to a rock
            new Entry(InputAction.ToggleThirdPerson, u => u.Piloting),

            // Docking at the helm and on a spacewalk (#2724): K and U have no pad button there and a tablet has no letters;
            // "go over" is the E that takes us into the docked friend's ship (named, because E means many things in flight).
            new Entry(InputAction.Interact, u => (u.Piloting || u.Eva) && u.Interactions != null && u.Interactions.CanGoOverInFlight, "ui.visit.go_over"),
            new Entry(InputAction.RequestDock, u => (u.Piloting || u.Eva) && u.Interactions != null && u.Interactions.CanDockInFlight),
            new Entry(InputAction.Disembark, u => (u.Piloting || u.Eva) && u.Interactions != null && u.Interactions.CanUndockInFlight),

            // EVA.
            new Entry(InputAction.EvaDeployStation, u => u.Eva),

            // Over a planet (#4794): everything a tablet and a pad reach there, and the two keys for up and down for whoever left
            // them without a button (picked here, the ship rises or sinks for a moment — InputMap.AirRise).
            new Entry(InputAction.Interact, u => u.Flying, "ui.air.act_land"),
            new Entry(InputAction.FlightTargetNext, u => u.Flying),
            new Entry(InputAction.FlightPadChooser, u => u.Flying),
            new Entry(InputAction.PlanetMap, u => u.Flying),
            new Entry(InputAction.ToggleThirdPerson, u => u.Flying),
            new Entry(InputAction.AirAscend, u => u.Flying),
            new Entry(InputAction.AirDescend, u => u.Flying),

            // Speeder.
            new Entry(InputAction.SpeederExit, u => u.Driving),
            new Entry(InputAction.SpeederRefuel, u => u.Driving && u.Game.DrivenSpeeder.FuelMax > 0.01f), // a boat has no cell (#1215)
        };

        private bool OnFoot => Game != null && !Game.SpaceViewActive && Game.DrivenSpeeder == null && !Game.Airborne && !Game.Spectating;
        private bool Piloting => Game != null && Game.SpaceViewActive && !Game.InEva;
        private bool Flying => Game != null && Game.Airborne;
        private bool Eva => Game != null && Game.SpaceViewActive && Game.InEva;
        private bool Driving => Game != null && !Game.SpaceViewActive && Game.DrivenSpeeder != null;

        protected override string CanvasName => "ContextActionsUi";

        protected override int CanvasSortingOrder => 40; // above the HUD (10) and the flight overlay (12), like the slot-action pie

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        /// <summary>True while the list is open (gameplay hotkeys stand down through the menu-owner arbiter).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>True while the list could open right now: no other panel owns the input, no text entry, and
        /// at least one verb applies. Also gates the touch ACT button's visibility.</summary>
        public bool CanOpen
        {
            get
            {
                if (Game == null || Game.MenuOpen || Game.ChatTyping || Game.AwaitingRespawnConfirm
                    || GameBootstrap.CutsceneActive) // #2461: nothing opens behind a cutscene's frame
                {
                    return false;
                }

                for (int i = 0; i < Table.Length; i++)
                {
                    if (Table[i].Applies(this))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Opens the list, or closes it — the touch button's entry point. The key/pad path in
        /// <see cref="Update"/> funnels through the same gates.</summary>
        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else if (CanOpen)
            {
                Open();
            }
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (IsOpen)
            {
                // The opening control toggles (not on the very frame that opened it), Esc always closes, and
                // pad B backs out — the list is stick-navigable, so the pad needs an exit besides re-clicking LS.
                bool toggle = Time.frameCount != OpenFrame && InputMap.Down(InputAction.ContextActions);
                if (toggle || CancelPressed(skipOpenFrame: false))
                {
                    ConsumeMenuInput(); // spent here — the app shell / pause menu must not also act on it (#413)
                    Close();
                }

                return;
            }

            // #3376: the pad's left-stick click runs while moving and opens the list only while standing.
            if (InputMap.Down(InputAction.ContextActions) && CanOpen && !InputMap.ContextPressIsSprint(Player != null && Player.SprintPossible)
                && !InputMap.ContextPressIsBoost(Piloting || Flying)) // #3755: at the helm it boosts while thrusting
            {
                Open();
            }
        }

        private void Open()
        {
            CreateCanvasNow();  // pad: auto-focus so the stick walks the entries, A picks
            SetMenuOwned(true); // freezes player control + frees the cursor via the arbiter (#413)
            Build();
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
                if (Player != null)
                {
                    Player.KeepCarry(); // #3766: a block held up is still up — this list is the pad's way to throw it
                }
            }
        }

        private void Build()
        {
            _scratch.Clear();
            for (int i = 0; i < Table.Length; i++)
            {
                if (Table[i].Applies(this) && !Listed(Table[i].Action))
                {
                    _scratch.Add(i);
                }
            }

            // #2569: push-to-talk is a held key, not a verb the list can fire — so it is a hint line, shown on foot while
            // voice is live and a radio is worn (the only time the key does anything).
            string talkHint = OnFoot && VoiceChat.Current is { Available: true } voice && VoiceChat.WearsRadio(Game)
                ? L("ui.voice.hint").Replace("{key}", voice.KeyLabel())
                : null;

            var root = Canvas.transform;
            var dim = UiKit.AddModalDim(root, 0.55f); // lighter than a dialog — the world stays readable behind the list
            var t = dim.transform;

            const float cx = 960f;   // canvas reference centre (1920×1080)
            const float w = 460f, h = 54f, gap = 8f;
            int rows = _scratch.Count + 1 + (talkHint != null ? 1 : 0); // + Close (+ the talk hint)
            float totalH = 44f + rows * (h + gap);
            float y = 540f - totalH * 0.5f;

            var head = UiKit.AddText(t, cx - w * 0.5f, y, w, 34f, L("ui.actions.title"), 24, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(head);
            y += 44f;

            for (int i = 0; i < _scratch.Count; i++)
            {
                var entry = Table[_scratch[i]];
                var action = entry.Action;
                UiKit.AddButton(t, cx - w * 0.5f, y, w, h, L(entry.LabelKey ?? InputMap.LabelKey(action)), () => Pick(action));
                y += h + gap;
            }

            if (talkHint != null)
            {
                var hint = UiKit.AddText(t, cx - w * 0.5f, y, w, h, talkHint, 20, UiKit.Cyan, TextAnchor.MiddleCenter);
                UiKit.AddOutline(hint);
                y += h + gap;
            }

            UiKit.AddTierButton(t, cx - w * 0.5f, y, w, h, L("ui.action.close"), Close, ButtonTier.Quiet, "btn_close"); // #3662, last
        }

        /// <summary>Whether an entry for <paramref name="action"/> is already in the list being built.</summary>
        private bool Listed(InputAction action)
        {
            for (int i = 0; i < _scratch.Count; i++)
            {
                if (Table[_scratch[i]].Action == action)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Fires the picked verb on the next frame (once control is back with gameplay) and closes.</summary>
        private void Pick(InputAction action)
        {
            InputMap.InjectNextFrame(action);
            Close();
        }
    }
}
