// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using BlocksBeyondTheStars.Client.Feedback;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Remappable, discrete input actions, each resolved to a <see cref="KeyCode"/> through the player's
    /// bindings. This is the seed set for the controls-remapping work (Stream C): the legacy hardcoded
    /// <c>Input.GetKey(KeyCode.X)</c> call sites migrate onto these one subsystem at a time, and a settings UI
    /// can then rebind them. Continuous movement axes still go through the legacy Input Manager for now.
    /// </summary>
    public enum InputAction
    {
        Interact,          // generic "use / board / open" — default E
        PrimaryFire,       // melee swing / fire the held weapon — default F
        StowVehicle,       // pack up a deployed speeder you're standing next to — default X
        RecallVehicle,     // at the own cockpit/console: the ship brings a stranded speeder/boat back (#1661) — default X
        ToggleThirdPerson, // switch first/third-person camera — default V
        LootContainer,     // loot the nearest container — default G
        DepositToCrate,    // deposit into the nearest storage crate — default H
        RepairWreck,       // repair the nearest wreck cell (on foot) — default R
        ToggleLamp,        // toggle the suit lamp — default L
        ToggleStealth,     // the stealth suit's cloak on/off (#2291) — default B (EVA's station deploy shares it: never both)
        RotateShape,       // cycle a held building shape's orientation (auto → the 6 up-faces) — default R
        ToggleThermal,     // infrared mode while looking through the thermal binoculars — default I
        ToggleChat,        // mute/unmute the chat scrollback overlay for this session (#636) — default J
        OpenChat,          // open the chat input box (#1211) — default Return, pad d-pad up
        HotbarAction,      // slot actions on the selected hotbar slot (swap/colour/form) — default middle mouse

        // Flight / EVA (cockpit + spacewalk). Interact (dock/land/board) and ToggleThirdPerson (view) are
        // reused from the on-foot set so one binding works in both contexts.
        FlightEnterInterior,  // leave the helm and walk the ship interior — default F
        FlightPadChooser,     // open the landing-pad chooser for your launch body — default L
        FlightAutopilot,      // toggle VEGA autopilot — default P
        FlightMap,            // open the system chart to set a nav waypoint (#597) — default M
        EvaDeployStation,     // deploy a station core during EVA — default B

        // Vehicle (speeder) + multiplayer dock/trade
        SpeederBoost,         // hold to boost the speeder — default LeftShift
        SpeederExit,          // dismount the speeder — default F
        SpeederRefuel,        // refuel the speeder — default R
        Disembark,            // leave a boarded station / undock — default U
        ToggleStationZeroG,   // zero-g construction mode on a boarded player station, per player (#1842) — default O
        RequestTrade,         // request a trade with a nearby player — default T
        RequestDock,          // request to dock with a nearby player — default K

        // Device-neutral verbs (#1041–#1043). These used to be raw keys (or did not exist), which left
        // touch and gamepad without any path to them: VEGA's continue key was keyboard-only, the planet
        // map polled KeyCode.M directly, and there was no way to reach the long tail of on-foot verbs
        // from a pad with only two free buttons.
        VegaContinue,         // advance / dismiss the VEGA speech line — default N, pad Back
        PlanetMap,            // toggle the on-foot planet map — default M (the flight chart is FlightMap)
        ContextActions,       // open the list of currently applicable verbs — no key by default, pad LS, touch "⋯"
        PingMarker,           // "look here!" ping at the crosshair (#1217) — default the period key; pad/touch reach
                              // it through the ContextActions list, like the rest of the on-foot long tail
        FeedCreature,         // throw one piece of the held food to a begging herd (#2018) — default Q; pad/touch reach it
                              // through the ContextActions list, and touch also gets a contextual FEED button

        // Menu verbs (#1198). Nine screens used to poll KeyCode.JoystickButton1 / JoystickButton7 right next
        // to their Escape / Tab check, which left the pad's two menu buttons outside the binding system:
        // not remappable, and a reader had to know that "1" means B. Routing them through actions makes the
        // pad column rebindable and leaves ONE place that says what closes a screen.
        // Their KEYBOARD key is deliberately fixed (see <see cref="InputMap.KeyboardLocked"/>): Escape and
        // Tab are the two keys a player must not be able to bind away — that can strand them in a modal.
        UiCancel,             // close / step back out of a screen — Escape, pad B
        UiMenu,               // toggle the in-game Tab menu — Tab, pad Start

        // Flight target lock (#2277), appended so no existing value moves (bindings are stored by name anyway).
        // Read at the helm only: T / R / the right mouse button are on-foot verbs elsewhere, never in the cockpit.
        FlightTargetNext,     // cycle to the next target; hold ~0.6 s to clear the lock — default T, pad LB, touch TARGET
        FlightTargetHostile,  // lock the nearest enemy, again = the next nearest — default R, pad R3
        FlightTargetAhead,    // lock what is under the crosshair; nothing there = clear — default right mouse button

        // #3374/#3376: running on foot, appended so no existing value moves. The keyboard HOLDS it (default Left Shift — free
        // on foot, the speeder's boost reads it only while driving); the pad's left-stick click (shared with ContextActions:
        // moving = run, standing = the list) and the touch RUN button switch it on while moving.
        Sprint,

        // #3503: the admin view (the panel of the in-game admin mode), appended so no existing value moves. Only read for a
        // player the server lets into it (NetworkClient.HasAdminView); a pad reaches it through the pause menu's Admin button.
        AdminMode,         // enter admin mode and open its panel / toggle the panel while in it — default F8

        // The feel pass, appended so no existing value moves: the whole HUD off and on again (a clean view, a
        // screenshot) — default F10; a note names the key while the HUD is away.
        ToggleHud,

        // The emote wheel — the keyboard HOLDS it (default P) and lets go over a wedge; the pad and the tablet open it
        // from the ContextActions list.
        EmoteWheel,

        // #3755: the two flight manoeuvres, appended so no existing value moves. Read at the helm only.
        FlightBoost,          // boost while the charge lasts — keyboard holds Left Shift; pad L3 while thrusting / touch BOOST switch it on
        FlightRoll,           // barrel roll (direction from the strafe, else to the right) — default Space, pad A, touch ROLL

        // #3847: the Test Pilot key, appended so no existing value moves. Read by the shell (AppShell.TestPilot.cs) while a
        // playtest task is being worked on: in a world it opens the task's page and leaves it again, in an editor it opens
        // and folds the task's list. Default F4; a pad reaches the page through the pause menu's Test Pilot row.
        TestPilot,

        // #4794: up and down while the ship flies over a planet, appended so no existing value moves. Read in the air only.
        AirAscend,            // default Space
        AirDescend,           // default C
    }

    /// <summary>
    /// Central indirection over the game's input. Two things flow through here: (1) discrete rebindable
    /// actions (<see cref="InputAction"/>) resolved to a <see cref="KeyCode"/> through the player's bindings
    /// (<see cref="ClientSettings"/>), and (2) the continuous locomotion/camera/interaction core (move, look,
    /// jump, mine/place, hotbar) that used to poll <c>UnityEngine.Input</c> directly.
    ///
    /// Rather than switching between input devices (a mode that could strand the keyboard), the map
    /// <b>combines</b> a keyboard/mouse backend and a gamepad backend: every getter reads BOTH and merges
    /// them, so a player can mix mouse and pad and neither can lock the other out. With no pad connected the
    /// gamepad backend returns zero/false, so this is exactly the legacy behaviour — the abstraction is
    /// behaviour-preserving on keyboard+mouse. <see cref="ActiveDevice"/> tracks which family was used most
    /// recently, purely to choose which button glyphs to show (see <see cref="Glyph"/>).
    ///
    /// Call <see cref="Use"/> once at startup with the loaded settings; an unbound action falls back to
    /// <see cref="DefaultKey"/> (the key it had before remapping existed).
    /// </summary>
    public static partial class InputMap
    {
        private static ClientSettings _settings;

        // The live backends. All are polled every frame and merged; see the class summary. The touch source
        // is inert unless a touch UI is active (tablet / touch browser), so it contributes nothing on desktop.
        private static readonly IInputSource _desktop = new DesktopInputSource();
        private static readonly GamepadInputSource _pad = new GamepadInputSource();
        private static readonly IInputSource _touch = new TouchInputSource();

        private static int _deviceFrame = -1;
        private static InputDeviceKind _activeDevice = InputDeviceKind.KeyboardMouse;
        private static bool _deviceSeen; // any backend reported activity yet (#2461: until then a touch device reads as touch)

        /// <summary>Test seam: pins <see cref="ActiveDevice"/> to a device the build machine cannot plug in,
        /// so the gamepad-only paths (the on-screen keyboard, glyph swapping) are reachable in CI. Null in
        /// normal play, where the answer always comes from what the player actually touched.</summary>
        public static InputDeviceKind? DeviceOverrideForTest;

        /// <summary>The input family used most recently — drives which glyphs the HUD shows. Recomputed at
        /// most once per frame; sticks to the last device when neither backend is active this frame.</summary>
        public static InputDeviceKind ActiveDevice
        {
            get
            {
                if (DeviceOverrideForTest.HasValue)
                {
                    return DeviceOverrideForTest.Value;
                }

                if (Time.frameCount != _deviceFrame)
                {
                    _deviceFrame = Time.frameCount;
                    if (_touch.HadActivityThisFrame())
                    {
                        _activeDevice = InputDeviceKind.Touch;
                        _deviceSeen = true;
                    }
                    else if (_pad.HadActivityThisFrame())
                    {
                        _activeDevice = InputDeviceKind.Gamepad;
                        _deviceSeen = true;
                    }
                    else if (_desktop.HadActivityThisFrame())
                    {
                        _activeDevice = InputDeviceKind.KeyboardMouse;
                        _deviceSeen = true;
                    }
                    else if (!_deviceSeen && TouchControlsUi.ShouldShow())
                    {
                        // Nothing pressed yet (#2461, N8): a phone or tablet starts on touch hints. The keyboard default
                        // made the first lines name keys a tablet does not have, until a tap on an on-screen button.
                        _activeDevice = InputDeviceKind.Touch;
                    }
                }

                return _activeDevice;
            }
        }

        /// <summary>True if a gamepad is connected (any slot). Cheap; safe to poll from UI.</summary>
        public static bool GamepadConnected => GamepadInputSource.Connected();

        /// <summary>On-foot actions exposed in the controls-rebinding UI, in display order.</summary>
        public static readonly InputAction[] Remappable =
        {
            InputAction.Interact, InputAction.PrimaryFire, InputAction.StowVehicle, InputAction.RecallVehicle,
            InputAction.ToggleThirdPerson, InputAction.LootContainer, InputAction.DepositToCrate,
            InputAction.RepairWreck, InputAction.ToggleLamp, InputAction.ToggleStealth, InputAction.RotateShape,
            InputAction.ToggleThermal, InputAction.ToggleChat, InputAction.OpenChat, InputAction.HotbarAction,
            InputAction.PlanetMap, InputAction.VegaContinue, InputAction.ContextActions,
            InputAction.PingMarker, InputAction.FeedCreature, // #2282: Feed was in no group, so Q could not be rebound
            InputAction.Sprint, // #3374
            InputAction.AdminMode, // #3503: F8 — the admin view
            InputAction.ToggleHud, // F10 — the HUD off and on
            InputAction.EmoteWheel, // P — the emote wheel
            InputAction.TestPilot, // #3847: F4 — the playtest task being worked on
        };

        /// <summary>Flight / EVA actions exposed as a second rebinding group.</summary>
        public static readonly InputAction[] FlightRemappable =
        {
            InputAction.FlightEnterInterior, InputAction.FlightPadChooser,
            InputAction.FlightAutopilot, InputAction.FlightMap, InputAction.EvaDeployStation,
            InputAction.FlightTargetNext, InputAction.FlightTargetHostile, InputAction.FlightTargetAhead, // #2277
            InputAction.FlightBoost, InputAction.FlightRoll, // #3755
            InputAction.AirAscend, InputAction.AirDescend, // #4794
        };

        /// <summary>Vehicle (speeder) + dock/trade actions exposed as a third rebinding group.</summary>
        public static readonly InputAction[] VehicleRemappable =
        {
            InputAction.SpeederBoost, InputAction.SpeederExit, InputAction.SpeederRefuel,
            InputAction.Disembark, InputAction.ToggleStationZeroG, InputAction.RequestTrade, InputAction.RequestDock,
        };

        /// <summary>Menu verbs shown in the rebinding UI with their PAD column only (#1198). Their keyboard
        /// key is fixed — see <see cref="KeyboardLocked"/>.</summary>
        public static readonly InputAction[] MenuRemappable =
        {
            InputAction.UiCancel, InputAction.UiMenu,
        };

        /// <summary>True for actions whose keyboard key cannot be rebound. Escape closes every screen and Tab
        /// opens the in-game menu; a player who bound either of them away could end up inside a modal with no
        /// key that leaves it. The PAD button of these actions stays freely rebindable (#1198).</summary>
        public static bool KeyboardLocked(InputAction action) =>
            action == InputAction.UiCancel || action == InputAction.UiMenu;

        /// <summary>Points the map at the active settings (called once after <c>ClientSettings.Load()</c>).
        /// Also hands them to the gamepad backend so pad-button rebinds resolve.</summary>
        public static void Use(ClientSettings settings)
        {
            _settings = settings;
            GamepadInputSource.Settings = settings;
        }

        /// <summary>The built-in default key for an action (its binding before remapping existed).</summary>
        public static KeyCode DefaultKey(InputAction action) => action switch
        {
            InputAction.Interact => KeyCode.E,
            InputAction.PrimaryFire => KeyCode.F,
            InputAction.StowVehicle => KeyCode.X,
            InputAction.RecallVehicle => KeyCode.X, // shares X with the pack-up: a parked vehicle beside you wins, the cockpit recall otherwise
            InputAction.ToggleThirdPerson => KeyCode.V,
            InputAction.LootContainer => KeyCode.G,
            InputAction.DepositToCrate => KeyCode.H,
            InputAction.RepairWreck => KeyCode.R,
            InputAction.ToggleLamp => KeyCode.L,
            InputAction.ToggleStealth => KeyCode.B, // #2291: on foot only — EvaDeployStation's B is read in EVA, the same split as M (PlanetMap / FlightMap)
            InputAction.RotateShape => KeyCode.R,
            InputAction.ToggleThermal => KeyCode.I, // "infrared"; N was taken by the VEGA dialogue advance
            InputAction.ToggleChat => KeyCode.J,    // one of the last free letters near the movement hand
            InputAction.OpenChat => KeyCode.Return, // the key that always opened the chat box (#1211)
            InputAction.HotbarAction => KeyCode.Mouse2, // middle click — free, and "act on what I hold" reads naturally there
            InputAction.FlightEnterInterior => KeyCode.F,
            InputAction.FlightPadChooser => KeyCode.L,
            InputAction.FlightAutopilot => KeyCode.P,
            InputAction.FlightMap => KeyCode.M,
            InputAction.EvaDeployStation => KeyCode.B,
            InputAction.SpeederBoost => KeyCode.LeftShift,
            InputAction.SpeederExit => KeyCode.F,
            InputAction.SpeederRefuel => KeyCode.R,
            InputAction.Disembark => KeyCode.U,
            InputAction.ToggleStationZeroG => KeyCode.O, // the last free letter (#1842); only read while on a player station
            InputAction.RequestTrade => KeyCode.T,
            InputAction.RequestDock => KeyCode.K,
            InputAction.VegaContinue => KeyCode.N,  // the key VegaPanel always used; now rebindable + reachable from pad/touch (#1041)
            InputAction.PlanetMap => KeyCode.M,     // WorldMap's historical key — same letter as FlightMap, different context (#1042)
            InputAction.ContextActions => KeyCode.None, // keyboard players have every verb on a key already; pad LS / touch "⋯"
            // Not C: the keyboard's crouch is hard-wired to Ctrl and C (DesktopInputSource), so every sneak on C also
            // pinged the allies. Every letter is taken on foot; the period sits on the same key of a German and an
            // English keyboard and the browser does nothing with it. OnFootKeyClashTests guards the whole group.
            InputAction.PingMarker => KeyCode.Period,
            InputAction.FeedCreature => KeyCode.Q,  // free on foot (#2018): the editors read Q only inside their own screens
            InputAction.UiCancel => KeyCode.Escape, // the key every screen already closed on (#1198)
            InputAction.UiMenu => KeyCode.Tab,      // the key that always opened the in-game menu (#1198)
            // #2277: T is the genre's target key and R sits next to it; the right mouse button is idle at the helm
            // (SecondaryDown is an EVA verb). On foot T/R trade, repair and rotate — another context, never both.
            InputAction.FlightTargetNext => KeyCode.T,
            InputAction.FlightTargetHostile => KeyCode.R,
            InputAction.FlightTargetAhead => KeyCode.Mouse1,
            InputAction.Sprint => KeyCode.LeftShift, // #3374: free on foot; SpeederBoost reads the same key only while driving
            InputAction.AdminMode => KeyCode.F8, // #3503: one of the free function keys, far from the movement hand
            InputAction.ToggleHud => KeyCode.F10, // a free function key (F9 is the cutscene dev palette's)
            // #3755: Shift is "faster" everywhere (running, the speeder's boost — other contexts); Space is not read at the
            // helm (it lifts the suit on a spacewalk only).
            InputAction.FlightBoost => KeyCode.LeftShift,
            InputAction.FlightRoll => KeyCode.Space,
            InputAction.EmoteWheel => KeyCode.P,  // free on foot (the autopilot's P is flight only). NEVER Y or Z as a default: keys are read by POSITION, and those two swap on a German keyboard
            InputAction.TestPilot => KeyCode.F4,  // #3847: a free function key (every letter is taken); works on foot, at the helm and in the editors
            InputAction.AirAscend => KeyCode.Space,  // #4794: the jump and crouch keys — on foot and in the air are never at once
            InputAction.AirDescend => KeyCode.C,
            _ => KeyCode.None,
        };

        // #1512: the per-action key table. Resolving a binding used to cost action.ToString() + a linear string
        // scan over the overrides + Enum.TryParse on EVERY poll — ~25–35 polls per frame across the controller,
        // the flight view and the UI, i.e. ~100 small allocations per frame. The table is rebuilt only when the
        // settings object or its BindingsVersion changes (rebind UI, reset, reload).
        private static KeyCode[] _keyTable;
        private static ClientSettings _keyTableSettings;
        private static int _keyTableVersion = -1;

        /// <summary>The currently bound key for an action — the player's override if set, else the default.</summary>
        public static KeyCode Key(InputAction action)
        {
            if (_settings == null || KeyboardLocked(action))
            {
                return DefaultKey(action);
            }

            if (_keyTable == null || !ReferenceEquals(_keyTableSettings, _settings) || _keyTableVersion != _settings.BindingsVersion)
            {
                RebuildKeyTable();
            }

            int i = (int)action;
            return i >= 0 && i < _keyTable.Length ? _keyTable[i] : ResolveKey(action);
        }

        /// <summary>The uncached resolution (the player's override if set, else the default) — the table's source.</summary>
        private static KeyCode ResolveKey(InputAction action)
        {
            var def = DefaultKey(action);
            if (_settings == null || KeyboardLocked(action))
            {
                return def;
            }

            string name = _settings.BoundKeyName(action.ToString());
            return !string.IsNullOrEmpty(name) && System.Enum.TryParse<KeyCode>(name, out var kc) ? kc : def;
        }

        private static void RebuildKeyTable()
        {
            var values = (InputAction[])System.Enum.GetValues(typeof(InputAction));
            int max = 0;
            foreach (var v in values)
            {
                max = Mathf.Max(max, (int)v);
            }

            var table = new KeyCode[max + 1];
            foreach (var v in values)
            {
                table[(int)v] = ResolveKey(v);
            }

            _keyTable = table;
            _keyTableSettings = _settings;
            _keyTableVersion = _settings.BindingsVersion;
        }

        // ---- Injected edges ------------------------------------------------------------------------------
        // A UI (the context-actions list, #1042/#1043) can fire an action on the caller's behalf. The edge is
        // armed for the NEXT frame, not this one: the list closes on the pick, and the gameplay poll sites
        // (PlayerController / PlayerInteractions / SpaceView) only run once Game.MenuOpen is false again —
        // which is the following Update. Frame-stable like every other Down(): every read that frame agrees.
        private static InputAction _injected;
        private static int _injectedFrame = -1;

        /// <summary>Makes <see cref="Down"/> report <paramref name="action"/> exactly once, on the next frame —
        /// the path a menu pick takes to fire a gameplay verb without a physical control.</summary>
        public static void InjectNextFrame(InputAction action)
        {
            _injected = action;
            _injectedFrame = Time.frameCount + 1;
        }

        private static bool Injected(InputAction action) => _injectedFrame == Time.frameCount && _injected == action;

        /// <summary>Set while a modal owns the pad's menu buttons — today the on-screen keyboard (#1211).
        /// While it is true, <see cref="UiCancel"/> and <see cref="UiMenu"/> read false for EVERY caller, so
        /// one press of B closes exactly one thing instead of the keyboard and the screen behind it in the
        /// same frame (Update order between two MonoBehaviours is not something a screen may rely on). The
        /// modal itself polls the physical button through <see cref="PadDown"/>, which is unaffected.</summary>
        public static bool ModalCapture;

        /// <summary>Whether <paramref name="action"/> is currently being swallowed by an open modal — true
        /// only for the two menu verbs, and only while <see cref="ModalCapture"/> is up. Public because it
        /// is the whole rule: a screen that wants to know why its Cancel went quiet can ask, and CI can pin
        /// it without a pad in the machine.</summary>
        public static bool ModalCaptures(InputAction action)
            => ModalCapture && (action == InputAction.UiCancel || action == InputAction.UiMenu);

        /// <summary>#3346: the frame the open melody bar last claimed its keys (the HUD writes it every frame it takes them).
        /// Frame-stamped, so a bar that stops updating can never keep the keys.</summary>
        public static int MelodyBarFrame = -10;

        /// <summary>#3346: the melody bar is open and takes the number keys 1–8, the pad's d-pad and its shoulders — the hotbar
        /// keys, the d-pad's hotbar cycle and its chat/rotate verbs, and the shoulders' mine/place stay quiet meanwhile (a
        /// shoulder is the bar's "tones 5–8" modifier, it must not mine the pillar in front of the player). On the other
        /// side the Resonance Blaster's hands read the pad themselves meanwhile (<see cref="PalettePadHands"/>).</summary>
        public static bool MelodyBarCapture => MelodyBarFrame >= Time.frameCount - 1;

        /// <summary>The two verbs that live on the pad's d-pad (up: chat, down: rotate shape) — the bar's tones while it is open.</summary>
        private static bool PadDpadVerb(InputAction action) => action == InputAction.OpenChat || action == InputAction.RotateShape;

        /// <summary>The pad's part of <see cref="Down"/>: its d-pad verbs go quiet while the melody bar has the d-pad.</summary>
        private static bool PadActionDown(InputAction action) => !(MelodyBarCapture && PadDpadVerb(action)) && _pad.ActionDown(action);

        // The text-entry gate (#1858), cached once per frame: TextFieldFocused walks the EventSystem selection
        // and GetComponent<InputField>, and Down/Held/Up are polled dozens of times a frame. Frame-stable like
        // Injected(): a field that loses focus mid-frame (Enter closing the chat box) keeps the rest of that
        // frame's polls swallowed, so the closing keystroke never doubles as a gameplay verb.
        private static int _textEntryFrame = -1;
        private static bool _textEntryActive;

        /// <summary>Test seam: pins <see cref="TextEntryActive"/> (an EditMode test has no EventSystem to focus a
        /// field in). Null in normal play.</summary>
        public static bool? TextEntryOverrideForTest;

        /// <summary>True while the player is typing — a focused uGUI text field or the pad's on-screen keyboard
        /// (<see cref="UiKit.TextFieldFocused"/>), sampled at most once per frame. While it is true every
        /// gameplay action reads "not pressed" from <see cref="Down"/> / <see cref="Held"/> / <see cref="Up"/>;
        /// only the two menu verbs pass (<see cref="InputGate.Allows"/>). Public so call sites that also read
        /// the continuous axes can hold still on the same answer.</summary>
        public static bool TextEntryActive
        {
            get
            {
                if (TextEntryOverrideForTest.HasValue)
                {
                    return TextEntryOverrideForTest.Value;
                }

                if (Time.frameCount != _textEntryFrame)
                {
                    _textEntryFrame = Time.frameCount;
                    _textEntryActive = UiKit.TextFieldFocused();
                }

                return _textEntryActive;
            }
        }

        /// <summary>The two gates every discrete poll passes: the pad modal capture and the text-entry gate.</summary>
        private static bool Passes(InputAction action) => !ModalCaptures(action) && InputGate.Allows(action, TextEntryActive);

        // Discrete rebindable actions — combined across all backends so a pad button, the touch USE button, or
        // the bound key all fire the action. The keyboard resolution is unchanged (DesktopInputSource calls Key).
        // Typing into any text field (#1858) swallows them all except UiCancel / UiMenu — see Passes.
        public static bool Down(InputAction action) => Passes(action) && !(action == InputAction.FlightRoll && MenuPresses.Jump.Owned) // #4564: the A that closed a menu is no roll
            && ((!AirPressIsMenus(action) && (_desktop.ActionDown(action) || PadActionDown(action) || _touch.ActionDown(action))) || Injected(action));
        public static bool Held(InputAction action) => Passes(action) && !AirPressIsMenus(action) && (_desktop.ActionHeld(action) || _pad.ActionHeld(action) || _touch.ActionHeld(action));
        public static bool Up(InputAction action) => Passes(action) && (_desktop.ActionUp(action) || _pad.ActionUp(action) || _touch.ActionUp(action));

        /// <summary>Comfort (settings → Accessibility): the keyboard's run key SWITCHES the run on and off instead of
        /// being held — it then behaves like the pad's and the tablet's control.</summary>
        public static bool SprintToggle;

        /// <summary>Comfort (settings → Accessibility): the keyboard's crouch key switches crouching on and off instead
        /// of being held. A jump stands the body up again.</summary>
        public static bool CrouchToggle;

        /// <summary>#3793: a press of the crouch key may switch sneaking right now — the body is on foot on the ground
        /// (PlayerController sets it every frame before it reads the crouch). Anywhere else the key means "down"
        /// (<see cref="DescendHeld"/>) and a press leaves the switch as it is.</summary>
        public static bool CrouchSwitchArmed = true;

        private static bool _crouchLatched;
        private static int _crouchLatchFrame = -1;

        /// <summary>The keyboard's crouch as the player set it: the key held, or — with <see cref="CrouchToggle"/> — a
        /// state each press of the key on the ground flips (once per frame, however often it is asked) and a jump clears
        /// (<see cref="CrouchSwitch"/>).</summary>
        internal static bool KeyboardCrouch(bool held, bool pressed)
        {
            if (!CrouchToggle)
            {
                _crouchLatched = false;
                return held;
            }

            if (Time.frameCount != _crouchLatchFrame)
            {
                _crouchLatchFrame = Time.frameCount;
                _crouchLatched = CrouchSwitch.Next(_crouchLatched, pressed, JumpDown(), CrouchSwitchArmed);
            }

            return _crouchLatched;
        }

        /// <summary>#3374: the run as the keyboard does it — the bound key held (not with <see cref="SprintToggle"/>).</summary>
        public static bool SprintKeyHeld() => !SprintToggle && Passes(InputAction.Sprint) && _desktop.ActionHeld(InputAction.Sprint);

        /// <summary>#3376: the run as the pad and the tablet do it — a press of the left-stick click / the RUN button switches
        /// it on while moving (<see cref="SprintState"/>). With <see cref="SprintToggle"/> the keyboard's key does the same.</summary>
        public static bool SprintToggleDown()
            => Passes(InputAction.Sprint) && (PadStickClickIsFor(InputAction.Sprint) || _touch.ActionDown(InputAction.Sprint)
                || (SprintToggle && _desktop.ActionDown(InputAction.Sprint)));

        /// <summary>#3755: the boost as the keyboard does it — the bound key held.</summary>
        public static bool BoostKeyHeld() => Passes(InputAction.FlightBoost) && _desktop.ActionHeld(InputAction.FlightBoost);

        /// <summary>#3755: the boost as the pad and the tablet do it — a press of the left-stick click / the BOOST button
        /// switches it on (and off again); it then runs until the charge is empty or the thrust ends.</summary>
        public static bool BoostToggleDown()
            => Passes(InputAction.FlightBoost) && (PadStickClickIsFor(InputAction.FlightBoost) || _touch.ActionDown(InputAction.FlightBoost));

        /// <summary>#4565: the pad's press of <paramref name="run"/> (the run, the boost) — and where it shares its button with
        /// the Actions list, only while the stick is really pushed (<see cref="SprintState.StickClickIsRun"/>). A click tilts
        /// the stick a little: one press must not open the list AND start to run.</summary>
        private static bool PadStickClickIsFor(InputAction run)
            => _pad.ActionDown(run)
               && (GamepadInputSource.ButtonFor(run) != GamepadInputSource.ButtonFor(InputAction.ContextActions)
                   || SprintState.StickClickIsRun(MoveX(), MoveY()));

        /// <summary>#3755: this frame's press of the context-actions control belongs to the boost — at the helm the stock
        /// pad layout puts both on the left-stick click, which boosts while thrusting and opens the list while the stick
        /// rests (the same split as running on foot, <see cref="ContextPressIsSprint"/>).</summary>
        public static bool ContextPressIsBoost(bool atHelm)
            => SprintState.PadPressIsSprint(
                GamepadInputSource.ButtonFor(InputAction.ContextActions) == GamepadInputSource.ButtonFor(InputAction.FlightBoost),
                _pad.ActionDown(InputAction.ContextActions),
                _desktop.ActionDown(InputAction.ContextActions) || _touch.ActionDown(InputAction.ContextActions),
                atHelm, MoveX(), MoveY());

        /// <summary>#3376: this frame's press of the context-actions control belongs to the run — the stock pad layout puts
        /// both on the left-stick click, which runs while moving and opens the list while standing
        /// (<see cref="SprintState.PadPressIsSprint"/>). <paramref name="runPossible"/>: the body could run here at all
        /// (<see cref="PlayerController.SprintPossible"/>) — in a speeder, an EVA or the water the stick steers but nothing
        /// runs, so the click keeps opening the list there.</summary>
        public static bool ContextPressIsSprint(bool runPossible)
            => SprintState.PadPressIsSprint(
                GamepadInputSource.ButtonFor(InputAction.ContextActions) == GamepadInputSource.ButtonFor(InputAction.Sprint),
                _pad.ActionDown(InputAction.ContextActions),
                _desktop.ActionDown(InputAction.ContextActions) || _touch.ActionDown(InputAction.ContextActions),
                runPossible, MoveX(), MoveY());

        /// <summary>#4312: "rotate the held shape" and "repair" answer to the same input on the device in use — the stock
        /// R on a keyboard, where one press is split between them (<see cref="RotateOrRepairKey"/>). A pad turns on the
        /// d-pad and repairs from the Actions list unless the player put both on one button; touch has a key for neither.</summary>
        public static bool RotateSharesRepairInput => ActiveDevice switch
        {
            InputDeviceKind.KeyboardMouse => Key(InputAction.RotateShape) == Key(InputAction.RepairWreck),
            InputDeviceKind.Gamepad => GamepadInputSource.ButtonFor(InputAction.RotateShape) != KeyCode.None
                && GamepadInputSource.ButtonFor(InputAction.RotateShape) == GamepadInputSource.ButtonFor(InputAction.RepairWreck),
            _ => false,
        };

        // ---- Continuous locomotion / camera / interaction core -------------------------------------------
        // Each merges the backends. Movement + look are additive (mouse delta + stick delta + touch); the
        // button verbs OR together. This is what the migrated PlayerController/SpaceView call sites read
        // instead of Input.GetAxis / GetButton / GetMouseButton. The touch source is zero unless a touch UI
        // is live, so on desktop these equal the keyboard/mouse (+ pad) behaviour exactly.

        /// <summary>Scripted locomotion injected by automation (PerfProbe traversal). Zero in normal play;
        /// additive like the other sources, so a real key press still wins the clamp.</summary>
        public static Vector2 ScriptedMove;

        /// <summary>Strafe axis, −1..1 — replaces <c>Input.GetAxis("Horizontal")</c>.</summary>
        public static float MoveX() => Mathf.Clamp(_desktop.MoveX() + _pad.MoveX() + _touch.MoveX() + ScriptedMove.x, -1f, 1f);

        /// <summary>Forward axis, −1..1 — replaces <c>Input.GetAxis("Vertical")</c>.</summary>
        public static float MoveY() => Mathf.Clamp(_desktop.MoveY() + _pad.MoveY() + _touch.MoveY() + ScriptedMove.y, -1f, 1f);

        /// <summary>The strafe axis WITHOUT the input manager's generic smoothing (a third of a second both ways): the same
        /// keys and the same stick as <see cref="MoveX"/>, read raw. For the callers that shape the motion themselves —
        /// the walk (<c>WalkInertia</c>) and the helm (<c>FlightFeel</c>) — so the two curves do not stack.</summary>
        public static float MoveXRaw() => Mathf.Clamp(Input.GetAxisRaw("Horizontal") + _pad.MoveX() + _touch.MoveX() + ScriptedMove.x, -1f, 1f);

        /// <summary>The forward axis without the input manager's smoothing — see <see cref="MoveXRaw"/>.</summary>
        public static float MoveYRaw() => Mathf.Clamp(Input.GetAxisRaw("Vertical") + _pad.MoveY() + _touch.MoveY() + ScriptedMove.y, -1f, 1f);

        /// <summary>Yaw look delta (caller still multiplies by sensitivity) — replaces <c>GetAxis("Mouse X")</c>.</summary>
        public static float LookX() => _desktop.LookX() + _pad.LookX() + _touch.LookX();

        /// <summary>Pitch look delta (caller still multiplies by sensitivity) — replaces <c>GetAxis("Mouse Y")</c>.</summary>
        public static float LookY() => _desktop.LookY() + _pad.LookY() + _touch.LookY();

        /// <summary>Hotbar scroll: &gt;0 = previous slot, &lt;0 = next — replaces <c>GetAxis("Mouse ScrollWheel")</c>.
        /// Mouse wheel takes precedence; the pad d-pad / touch ◄► buttons fill in when the wheel is idle.</summary>
        public static float HotbarScroll()
        {
            float d = _desktop.HotbarScroll();
            if (Mathf.Abs(d) > 0.0001f)
            {
                return Stepped(HotbarStepSource.Wheel, d);
            }

            float p = MelodyBarCapture ? 0f : _pad.HotbarScroll(); // #3346: the open melody bar plays tones on the d-pad
            return Mathf.Abs(p) > 0.0001f ? Stepped(HotbarStepSource.Dpad, p) : Stepped(HotbarStepSource.Touch, _touch.HotbarScroll());
        }

        // #4568: a report says what moved the hotbar lately.
        private static float Stepped(HotbarStepSource source, float step)
        {
            if (Mathf.Abs(step) > 0.0001f)
            {
                InputReportSampler.Steps.Add(source, Time.unscaledTime);
            }

            return step;
        }

        // ---- Named pad buttons + raw sticks ---------------------------------------------------------------
        // For screens that need more of the pad than the rebindable action set covers: an editor viewport
        // where the sticks drive a camera or a paint cursor rather than the player (#1198), and later the
        // minigame host (#1218). Everything stays behind InputMap so no screen spells out a JoystickButton
        // number, and "no pad connected" keeps returning zero/false in one place.

        /// <summary>A named pad button pressed this frame (see <see cref="PadButton"/>).</summary>
        public static bool PadDown(PadButton button) => GamepadInputSource.Down(button);

        /// <summary>A named pad button held this frame.</summary>
        public static bool PadHeld(PadButton button) => GamepadInputSource.Held(button);

        /// <summary>Left stick X on its own, deadzoned — see <see cref="GamepadInputSource.RawStickX"/>.</summary>
        public static float PadStickX() => GamepadInputSource.RawStickX();

        /// <summary>Left stick Y on its own, deadzoned.</summary>
        public static float PadStickY() => GamepadInputSource.RawStickY();

        /// <summary>D-pad X as a raw axis (no cooldown) — the minigame host runs its own repeat (#1218).</summary>
        public static float PadDpadX() => GamepadInputSource.RawDpadX();

        /// <summary>D-pad Y raw (positive = up) — see <see cref="PadDpadX"/>.</summary>
        public static float PadDpadY() => GamepadInputSource.RawDpadY();

        /// <summary>Right stick Y as a raw −1..1 axis (deadzoned, positive = up), for menus that scroll a
        /// pane with it — unlike <see cref="PadLookY"/> this carries no look rate or sensitivity.</summary>
        public static float PadScrollY() => GamepadInputSource.RawRightStickY();

        /// <summary>Right stick X in the same way, for a pane that also moves sideways.</summary>
        public static float PadScrollX() => GamepadInputSource.RawRightStickX();

        /// <summary>The triggers inside a menu, while the player has them switched on: RT = +1, LT = −1. Out in the world they mine
        /// and place, which a press that began in a menu never does (<see cref="PadTriggerMineHeld"/>).</summary>
        public static float PadMenuTriggers() => (_pad.TriggerMineHeld() ? 1f : 0f) - (_pad.TriggerPlaceHeld() ? 1f : 0f);

        /// <summary>Right-stick look from the PAD ALONE (already a per-frame delta). <see cref="LookX"/>
        /// merges the mouse in; an editor viewport wants stick look without the mouse, which moves the
        /// pointer over its panels instead.</summary>
        public static float PadLookX() => _pad.LookX();

        /// <summary>Right-stick pitch from the pad alone — see <see cref="PadLookX"/>.</summary>
        public static float PadLookY() => _pad.LookY();

        /// <summary>One repeat-gated d-pad left/right step from the pad alone: &gt;0 = left/previous,
        /// &lt;0 = right/next, 0 while the d-pad rests or its repeat is on cooldown. Same sign convention and
        /// the same cooldown as the hotbar cycle (<see cref="HotbarScroll"/>), minus the mouse wheel — a
        /// screen that steps a list on the d-pad wants the gating without the wheel.</summary>
        public static float PadDpadStep() => _pad.DpadStep();

        // #4564: a press that began in a menu stays the menu's (InputMap.MenuPresses.cs) — jump, down, mine and place.
        public static bool JumpHeld() => !MenuPresses.Jump.Owned && (_desktop.JumpHeld() || _pad.JumpHeld() || _touch.JumpHeld());
        public static bool JumpDown() => !MenuPresses.Jump.Owned && (_desktop.JumpDown() || _pad.JumpDown() || _touch.JumpDown());

        /// <summary>The crouch control on the ground. The keyboard's switch (<see cref="CrouchToggle"/>) is a state, no press:
        /// it stays as the player set it while a menu's press is still down (#4564).</summary>
        public static bool CrouchHeld()
        {
            bool keyboard = _desktop.CrouchHeld(); // always asked: it keeps the switch
            return (CrouchToggle && keyboard)
                || (!MenuPresses.Descend.Owned && (keyboard || _pad.CrouchHeld() || _touch.CrouchHeld()));
        }

        /// <summary>The crouch control read as a plain hold, for everything it does besides sneaking: diving in water (#3860), sinking in flight and
        /// in zero-g, climbing down, letting go of a wall or the rope, standing up from a seat or a bed. Never the
        /// <see cref="CrouchToggle"/> switch — that one is for sneaking on the ground (<see cref="CrouchHeld"/>) alone.</summary>
        public static bool DescendHeld() => !MenuPresses.Descend.Owned && (_desktop.DescendHeld() || _pad.DescendHeld() || _touch.DescendHeld());

        // #3346: while the melody bar is open the pad's shoulders are its "tones 5–8" modifier — they neither mine nor place.
        public static bool PrimaryDown() => !MenuPresses.Primary.Owned && (_desktop.PrimaryDown() || (!MelodyBarCapture && _pad.PrimaryDown()) || _touch.PrimaryDown());
        public static bool PrimaryHeld() => !MenuPresses.Primary.Owned && (_desktop.PrimaryHeld() || (!MelodyBarCapture && _pad.PrimaryHeld()) || _touch.PrimaryHeld());
        public static bool SecondaryDown() => !MenuPresses.Secondary.Owned && (_desktop.SecondaryDown() || (!MelodyBarCapture && _pad.SecondaryDown()) || _touch.SecondaryDown());
        public static bool SecondaryHeld() => !MenuPresses.Secondary.Owned && (_desktop.SecondaryHeld() || (!MelodyBarCapture && _pad.SecondaryHeld()) || _touch.SecondaryHeld());

        /// <summary>The pad's mine trigger (RT) on its own — true only while the player switched the triggers on. The other
        /// side's palette reads the triggers and the shoulder buttons apart (<see cref="PalettePadHands"/>): a trigger is
        /// never the melody bar's modifier, so it shapes and dissolves while the bar holds the shoulders.</summary>
        public static bool PadTriggerMineHeld() => !MenuPresses.Primary.Owned && _pad.TriggerMineHeld();

        /// <summary>The pad's place trigger (LT) on its own — see <see cref="PadTriggerMineHeld"/>.</summary>
        public static bool PadTriggerPlaceHeld() => !MenuPresses.Secondary.Owned && _pad.TriggerPlaceHeld();

        /// <summary>Hotbar slot 0..8 picked directly this frame (a number key, or a finger's tap on the slot, #4748), or −1. The
        /// pad has no direct pick (it cycles via <see cref="HotbarScroll"/>). #3346: none while the melody bar is open — the
        /// number keys play its tones then.</summary>
        public static int HotbarSlotDown()
        {
            if (MelodyBarCapture)
            {
                return -1;
            }

            int s = _desktop.HotbarSlotDown();
            s = s >= 0 ? s : _pad.HotbarSlotDown();
            return s >= 0 ? s : TouchHotbarSlotDown();
        }

        /// <summary>#4748: the hotbar slot a finger tapped this frame, or −1. The spacewalk asks for it on its own, beside its
        /// number keys.</summary>
        public static int TouchHotbarSlotDown()
        {
            int s = MelodyBarCapture ? -1 : _touch.HotbarSlotDown();
            if (s >= 0)
            {
                InputReportSampler.Steps.Add(HotbarStepSource.Touch, Time.unscaledTime);
            }

            return s;
        }

        /// <summary>Locale key of an action's human name (<c>ui.key.*</c>) — the settings rebind rows and the
        /// context-actions list (#1042) both label actions through this one table.</summary>
        public static string LabelKey(InputAction action) => action switch
        {
            InputAction.Interact => "ui.key.interact",
            InputAction.PrimaryFire => "ui.key.primary_fire",
            InputAction.StowVehicle => "ui.key.stow_vehicle",
            InputAction.RecallVehicle => "ui.key.recall_vehicle",
            InputAction.ToggleThirdPerson => "ui.key.toggle_third_person",
            InputAction.LootContainer => "ui.key.loot_container",
            InputAction.DepositToCrate => "ui.key.deposit_to_crate",
            InputAction.RepairWreck => "ui.key.repair_wreck",
            InputAction.ToggleLamp => "ui.key.toggle_lamp",
            InputAction.ToggleStealth => "ui.key.toggle_stealth",
            InputAction.RotateShape => "ui.key.rotate_shape",
            InputAction.ToggleThermal => "ui.key.toggle_thermal",
            InputAction.ToggleChat => "ui.key.toggle_chat",
            InputAction.OpenChat => "ui.key.open_chat",
            InputAction.HotbarAction => "ui.key.hotbar_action",
            InputAction.FlightEnterInterior => "ui.key.flight_enter_interior",
            InputAction.FlightPadChooser => "ui.key.flight_pad_chooser",
            InputAction.FlightAutopilot => "ui.key.flight_autopilot",
            InputAction.FlightMap => "ui.key.flight_map",
            InputAction.EvaDeployStation => "ui.key.eva_deploy_station",
            InputAction.SpeederBoost => "ui.key.speeder_boost",
            InputAction.SpeederExit => "ui.key.speeder_exit",
            InputAction.SpeederRefuel => "ui.key.speeder_refuel",
            InputAction.Disembark => "ui.key.disembark",
            InputAction.ToggleStationZeroG => "ui.key.toggle_station_zero_g",
            InputAction.RequestTrade => "ui.key.request_trade",
            InputAction.RequestDock => "ui.key.request_dock",
            InputAction.VegaContinue => "ui.key.vega_continue",
            InputAction.PlanetMap => "ui.key.planet_map",
            InputAction.ContextActions => "ui.key.context_actions",
            InputAction.PingMarker => "ui.key.ping",
            InputAction.FeedCreature => "ui.key.feed_creature",
            InputAction.UiCancel => "ui.key.ui_cancel",
            InputAction.UiMenu => "ui.key.ui_menu",
            InputAction.FlightTargetNext => "ui.key.flight_target_next",
            InputAction.FlightTargetHostile => "ui.key.flight_target_hostile",
            InputAction.FlightTargetAhead => "ui.key.flight_target_ahead",
            InputAction.Sprint => "ui.key.sprint",
            InputAction.ToggleHud => "ui.key.toggle_hud",
            InputAction.EmoteWheel => "ui.key.emote_wheel",
            InputAction.AdminMode => "ui.key.admin_mode",
            InputAction.FlightBoost => "ui.key.flight_boost",
            InputAction.FlightRoll => "ui.key.flight_roll",
            InputAction.TestPilot => "ui.key.test_pilot",
            InputAction.AirAscend => "ui.key.air_ascend",
            InputAction.AirDescend => "ui.key.air_descend",
            _ => string.Empty,
        };

        // ---- Glyphs -------------------------------------------------------------------------------------

        /// <summary>A short on-screen label for an action's control, matched to the <see cref="ActiveDevice"/>:
        /// the pad face-button letter when a pad is in use and the action is mapped, otherwise the bound
        /// keyboard key. Used for HUD control hints so they read correctly whichever device is in hand.</summary>
        public static string Glyph(InputAction action)
        {
            if (ActiveDevice == InputDeviceKind.Gamepad)
            {
                string pad = PadGlyph(GamepadInputSource.ButtonFor(action));
                if (pad != null)
                {
                    return pad;
                }
            }

            return Key(action).ToString();
        }

        /// <summary>Locale key for a mouse button's short on-screen name (<c>ui.key.mouse_*</c>), or null for
        /// non-mouse codes. Returned as a KEY because InputMap has no localizer — HUD callers resolve it.
        /// <see cref="Glyph"/> alone prints the raw KeyCode name ("Mouse2") for mouse-bound actions, which
        /// reads like a debug string next to the localized LMB/RMB wording of the hint line (#935).</summary>
        public static string MouseLocaleKey(KeyCode key) => key switch
        {
            KeyCode.Mouse0 => "ui.key.mouse_left",
            KeyCode.Mouse1 => "ui.key.mouse_right",
            KeyCode.Mouse2 => "ui.key.mouse_middle",
            _ => null,
        };

        /// <summary>True for a mouse button (<see cref="KeyCode.Mouse0"/>…<see cref="KeyCode.Mouse6"/>) — the keys a touch
        /// screen fakes, which the keyboard/mouse source reads only while the mouse counts (#4489).</summary>
        public static bool IsMouseKey(KeyCode key) => key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6;

        /// <summary>Human label for a pad button, or null for <see cref="KeyCode.None"/> / non-pad codes.
        /// The wording follows the layout the player picked in the controller settings (#1219): the BUTTON
        /// NUMBER never changes — a pad reports the same code whatever is printed on it — only the name
        /// does, matched by PHYSICAL POSITION (JoystickButton0 is the bottom face button: Xbox A,
        /// PlayStation Cross, Nintendo B). The table itself lives in Client.Core (<see cref="PadGlyphTable"/>,
        /// #2507) so the composed pad lines are tested headless.</summary>
        public static string PadGlyph(KeyCode button) => PadGlyphTable.Button(PadButtonIndex(button), PadGlyphs);

        /// <summary>The number of a pad button (<see cref="KeyCode.JoystickButton0"/>…19 → 0…19), or −1 for
        /// <see cref="KeyCode.None"/> and every code that is no pad button.</summary>
        public static int PadButtonIndex(KeyCode button)
            => button >= KeyCode.JoystickButton0 && button <= KeyCode.JoystickButton19 ? button - KeyCode.JoystickButton0 : -1;

        /// <summary>The name of a trigger in the player's glyph set (#2461): RT/LT on Xbox, R2/L2 on PlayStation, ZR/ZL
        /// on Nintendo. The triggers are an axis, not a button, so <see cref="PadGlyph"/> cannot name them.</summary>
        public static string PadTriggerGlyph(bool right) => PadGlyphTable.Trigger(right, PadGlyphs);

        /// <summary>The pad glyph set in use — Xbox with no settings loaded. With "Automatic" (the default) it follows the
        /// connected pad's own name (<see cref="PadGlyphTable.Detect"/>); a pad whose name says nothing, and the
        /// player's explicit choice, use the set from the settings.</summary>
        public static PadGlyphSet PadGlyphs
        {
            get
            {
                var settings = GamepadInputSource.Settings;
                if (settings == null)
                {
                    return PadGlyphSet.Xbox;
                }

                return settings.PadGlyphsAuto ? DetectedPadGlyphs ?? settings.PadGlyphs : settings.PadGlyphs;
            }
        }

        private static PadGlyphSet? _detectedPad;
        private static float _detectedPadAt = -10f;

        /// <summary>What the connected pad's name says about its buttons, or null — asked of the system once a second.</summary>
        public static PadGlyphSet? DetectedPadGlyphs
        {
            get
            {
                if (Time.unscaledTime - _detectedPadAt >= 1f)
                {
                    _detectedPadAt = Time.unscaledTime;
                    _detectedPad = null;
                    foreach (string name in Input.GetJoystickNames())
                    {
                        _detectedPad = PadGlyphTable.Detect(name);
                        if (_detectedPad != null)
                        {
                            break;
                        }
                    }
                }

                return _detectedPad;
            }
        }
    }
}
