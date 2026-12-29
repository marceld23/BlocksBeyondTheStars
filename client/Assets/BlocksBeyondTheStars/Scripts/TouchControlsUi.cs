// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// On-screen touch controls for the tablet / browser build (P3+P4): a left virtual joystick, a
    /// full-screen right-side look pad, and per-context action buttons. Three button clusters cover the
    /// game's control contexts — <b>on foot</b> (jump / mine / place / use / down / chat / view / map, plus
    /// ROTATE while a rotatable block is held and ATTACK while a weapon is), <b>flight + EVA</b> (fire /
    /// land / ship / autopilot / map / view / up / down / use at the helm; PLACE + DEPLOY replace land / ship /
    /// autopilot in EVA) and <b>speeder</b> (boost / hop / exit / refuel) — with the stick, look pad, hotbar
    /// ◄►, slot-actions "…" (#940), the context-actions ACT list (#1042), VEGA's NEXT (#1041) and the menu
    /// button shared. State is reported to <see cref="TouchInputSource"/>, which feeds it into
    /// <see cref="InputMap"/>'s combined read alongside keyboard/mouse and gamepad.
    ///
    /// Buttons for verbs that only sometimes apply are shown only then (rotate, attack, next, act): a
    /// tablet has room for a handful of thumb targets, and a button that does nothing reads as broken.
    /// The long tail of verbs (trade / dock / loot / lamp / …) lives behind ACT — see
    /// <see cref="ContextActionsUi"/>.
    ///
    /// Built on uGUI pointer handlers so the canvas scaler and multitouch routing of the PRESSES are handled by the
    /// EventSystem; the MOVEMENT of a pressed finger is read from <c>Input.touches</c> (<see cref="TouchFingers"/>, #4490),
    /// because uGUI drops every drag while the cursor is locked — and play locks it. It is **inert on desktop**: the UI is only built when the
    /// device actually has touch (<see cref="ShouldShow"/>), and while hidden the source reads zero — so the
    /// shipped keyboard/mouse + pad experience cannot regress. The whole layer hides while a menu is open
    /// (menus are tap-navigable via the EventSystem directly). Geometry + feel need an on-device pass
    /// (playtest issue #202); the UI builds lazily on the first Update so labels can use the localizer.
    /// </summary>
    [DefaultExecutionOrder(-100)] // resolve control state before gameplay reads it this frame
    public sealed partial class TouchControlsUi : MonoBehaviour
    {
        public static TouchControlsUi Active { get; private set; }

        public GameBootstrap Game;
        public GameMenu Menu;
        public ChatUi Chat;
        public PlayerController Player; // applicability probes for the contextual buttons (#1042)
        public VegaPanel Vega;          // NEXT shows only while a line is up (#1041)

        private GameObject _rootPanel;
        private GameObject _onFootCluster, _flightCluster, _speederCluster;
        private TouchStick _stick;
        private TouchLookPad _lookPad;
        private TouchButton _jump, _mine, _place, _descend, _chat;      // on foot
        private TouchButton _rotate, _attack;                           // on foot, contextual (#1042)
        private TouchButton _feed;                                      // on foot, contextual (#2018: food in hand + a begging animal near)
        private TouchButton _run;                                       // on foot: the run switch (#3376)
        private Image _runImage;                                        // lit while the run switch is on
        private TouchButton _fire, _flightUp, _flightDown;              // flight + EVA
        private TouchButton _land, _shipIn, _auto, _flightMap;          // helm only — swapped out in EVA
        private TouchButton _target;                                    // helm only: tap = next target, long press = clear (#2277)
        private TouchButton _flyBoost, _flyRoll;                        // helm only (#3755) — UP / DOWN take their spots on a spacewalk
        private Image _flyBoostImage;
        private TouchButton _evaPlace, _evaDeploy;                      // EVA only (#1042)
        private TouchButton _boost, _hop, _fuel, _speederFire;          // speeder (a boat hides hop + fuel, #1215; FIRE only armed, #4504)
        private TouchButton _prev, _next, _menu;                        // shared
        private TouchButton _slotActions;                               // opens the hotbar slot-action pie (#940)
        private TouchButton _contextActions;                            // opens the context-actions list (#1042)
        private TouchButton _vegaNext;                                  // VEGA continue (#1041)
        private readonly List<(InputAction Action, TouchButton Button)> _actions = new();
        private readonly List<(InputAction Action, TouchButton Button)> _heldActions = new();
        private readonly List<TouchButton> _all = new();                // every button — for HadActivityThisFrame
        private bool _built;

        // Input.touchSupported is capability, not usage: Windows ≥8 standalone and desktop browsers
        // report it without any touchscreen (the OS/browser merely exposes the touch API), which popped
        // the overlay on plain desktops (#219). Evidence latch instead: the first REAL touch flips it.
        private static bool s_touchSeen;

        /// <summary>True on a device where touch is in use: mobile platforms immediately, everything else
        /// (desktop, WebGL in a desktop browser) only once an actual touch has been seen — so mouse-only
        /// rigs stay dormant while touch laptops and iPad-Safari's desktop UA get controls on first tap.</summary>
        public static bool ShouldShow() => Application.isMobilePlatform || s_touchSeen;

        /// <summary>Latches "touch is in use". AppShell calls this from the very first frame (per-frame
        /// touch poll + the <see cref="BrowserDevice"/> phone/tablet classification), so the SHELL —
        /// splash, menus, settings — reacts to touch too (#1422); before, the latch lived only in the
        /// in-game overlay's Update and the whole pre-game phase ran with desktop mouse handling. Also
        /// rescales the already-created EventSystem's tap-vs-drag threshold: the EventSystem is born with
        /// the first splash canvas, long before any touch can have been seen.</summary>
        public static void NoteTouch()
        {
            if (s_touchSeen)
            {
                return;
            }

            s_touchSeen = true;
            UiKit.ApplyTouchDragThreshold();
        }

        /// <summary>Whether the controls are currently live (built AND visible). The source reads zero when false.</summary>
        public bool Visible => _built && _rootPanel != null && _rootPanel.activeSelf;

        public Vector2 Move => Visible && _stick != null ? _stick.Value : Vector2.zero;
        public Vector2 LookDelta => Visible && _lookPad != null ? _lookPad.Delta : Vector2.zero;

        // The movement/interaction verbs OR across clusters — inactive clusters can't be pressed, so only the
        // context's own buttons contribute (TouchButton clears its state on disable).
        public bool JumpHeld => Visible && (Pressed(_jump) || Pressed(_flightUp) || Pressed(_hop));
        public bool JumpDown => Visible && (Down(_jump) || Down(_flightUp) || Down(_hop));
        public bool MineHeld => Visible && (Pressed(_mine) || Pressed(_fire) || Pressed(_speederFire));
        public bool MineDown => Visible && (Down(_mine) || Down(_fire));
        public bool PlaceDown => Visible && (Down(_place) || Down(_evaPlace)); // EVA builds through its own PLACE (#1042)
        public bool PlaceHeld => Visible && (Pressed(_place) || Pressed(_evaPlace)); // #2321: the rope gun reels while PLACE is held
        public bool DescendHeld => Visible && (Pressed(_descend) || Pressed(_flightDown));

        /// <summary>Any on-screen button held this frame — flips the HUD into touch glyph mode on ANY tap, not
        /// only on the movement verbs (#1042).</summary>
        public bool AnyButtonPressed
        {
            get
            {
                if (!Visible)
                {
                    return false;
                }

                for (int i = 0; i < _all.Count; i++)
                {
                    if (_all[i] != null && _all[i].Pressed)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private static bool Pressed(TouchButton b) => b != null && b.Pressed;
        private static bool Down(TouchButton b) => b != null && b.DownThisFrame;

        /// <summary>Press edge for a discrete rebindable action (USE / LAND / SHIP / AUTO / VIEW / EXIT / FUEL
        /// buttons). Buttons in hidden clusters are inactive and report false.</summary>
        public bool ActionDownFor(InputAction action)
        {
            if (!Visible)
            {
                return false;
            }

            for (int i = 0; i < _actions.Count; i++)
            {
                if (_actions[i].Action == action && _actions[i].Button.DownThisFrame)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hold state for a discrete rebindable action (the speeder BOOST button).</summary>
        public bool ActionHeldFor(InputAction action)
        {
            if (!Visible)
            {
                return false;
            }

            for (int i = 0; i < _heldActions.Count; i++)
            {
                if (_heldActions[i].Action == action && _heldActions[i].Button.Pressed)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Hotbar step for this frame: &gt;0 = previous slot, &lt;0 = next (mirrors mouse-wheel sign).
        /// Idempotent within the frame (reads the buttons' frame-stable edge).</summary>
        public float HotbarStep()
        {
            if (!Visible)
            {
                return 0f;
            }

            if (_prev != null && _prev.DownThisFrame)
            {
                return 1f;
            }

            if (_next != null && _next.DownThisFrame)
            {
                return -1f;
            }

            return 0f;
        }

        private void Awake() => Active = this;

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
                HudZones.SetTouch(TouchReservation.None); // the HUD lays out for no touch layer again
            }

            // The root panel IS the controls' canvas, a scene root — it goes with the rig, or the sticks and buttons of a
            // left world stay on a tablet's screen (#2936).
            if (_rootPanel != null)
            {
                Destroy(_rootPanel);
            }
        }

        private void Update()
        {
            if (!s_touchSeen && Input.touchCount > 0)
            {
                NoteTouch();
            }

            SlotTap.Step();
            if (!_built)
            {
                // Lazy build on the first frame: WorldRig assigns Game/Menu/Chat after AddComponent (so Awake
                // is too early), and the localizer must be up for the button labels.
                if (!ShouldShow() || Game == null)
                {
                    return;
                }

                Build();
            }

            if (Game == null)
            {
                SetActive(_rootPanel, false);
                return;
            }

            // The HUD keeps its zones clear of this context's controls (HudZones.Touch) — published while the layer hides
            // under a menu too, so the HUD does not jump to the desktop layout and back behind it.
            var cluster = CurrentCluster();
            PublishReservation(cluster);

            // Hide everything while a menu is open so taps reach the menu — and under a cutscene (#2461): this canvas
            // (order 100) sat above every cinematic frame, and its full-screen look pad swallowed the taps meant for the
            // cinematic's own skip and continue buttons.
            bool show = !Game.MenuOpen && !GameBootstrap.CutsceneActive;
            if (_rootPanel.activeSelf != show)
            {
                _rootPanel.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            // Pick the cluster for the current control context.
            SetActive(_flightCluster, cluster == TouchCluster.Flight);
            SetActive(_speederCluster, cluster == TouchCluster.Speeder);
            SetActive(_onFootCluster, cluster == TouchCluster.OnFoot);
            _air.Show(cluster == TouchCluster.Air);
            ShowContextualButtons(cluster);
            PassTapsToOpenChat();

            // NEXT advances VEGA (#1041) — visible only while a line is on screen; the panel itself stays
            // non-modal, so the button sits beside it (PlaceVegaNext) rather than covering the world.
            SetActive(_vegaNext?.gameObject, Vega != null && Vega.LineShowing);

            // ACT opens the context-actions list (#1042) — every verb that applies right now, one tap away.
            // Like the slot pie, opening registers a menu owner (hides this layer); closing brings it back.
            var ctx = Game?.Context.Panel<ContextActionsUi>();
            if (_contextActions != null)
            {
                bool canCtx = ctx != null && ctx.CanOpen;
                SetActive(_contextActions.gameObject, canCtx);
                if (canCtx && _contextActions.DownThisFrame)
                {
                    ctx.Toggle();
                }
            }

            // The menu button toggles the gameplay menu (equivalent to Tab / the pad's Start).
            if (_menu != null && _menu.DownThisFrame && Menu != null)
            {
                Menu.SetMenuOpen(!Game.MenuOpen);
            }

            // The chat button opens the chat input (tablets have no Enter key) — and closes it again (ChatUi.TouchChatPressed).
            if (_chat != null && _chat.DownThisFrame && Chat != null)
            {
                Chat.TouchChatPressed();
            }

            // The "…" button opens the slot-action pie on the selected hotbar slot (#940). Shown only while
            // the pie could actually open (same hidden-hotbar gates; EVA allowed). Opening registers a menu
            // owner, which hides this whole layer — so taps reach the pie, and closing it brings us back.
            var pie = Game?.Context.Panel<HotbarActionUi>();
            if (_slotActions != null)
            {
                bool canAct = pie != null && pie.CanOpen;
                SetActive(_slotActions.gameObject, canAct);
                if (canAct && _slotActions.DownThisFrame)
                {
                    pie.Toggle();
                }
            }
        }

        /// <summary>Contextual buttons (#1042): shown only while their verb applies, so a tablet never carries a dead target.
        /// On foot: ROTATE with a rotatable block in hand, ATTACK with a weapon (or on the Guardian core, where the same hold
        /// breaches it, or with a block held over the head, which it throws — #3766; lifting one goes through the actions
        /// list, a FEED button for it would sit there whenever a block is selected). In flight the helm-only verbs (land /
        /// ship / autopilot / map) give way to the EVA pair (place / deploy) — SpaceView polls each set only in its own
        /// state, so a swapped-out button would be inert anyway. A boat (#1215) has no hop and no cell: those two verbs
        /// would be dead buttons.</summary>
        private void ShowContextualButtons(TouchCluster cluster)
        {
            if (cluster == TouchCluster.Speeder)
            {
                bool boat = Game.DrivenSpeeder.Kind == "boat";
                SetActive(_hop.gameObject, !boat);
                SetActive(_fuel.gameObject, !boat);
                SetActive(_speederFire?.gameObject, VehicleLaserControl.WeaponOf(Game, Game.DrivenSpeeder) != null); // #4504
            }

            if (cluster == TouchCluster.OnFoot)
            {
                SetActive(_rotate?.gameObject, Player != null && Player.HeldRotatable);
                var finale = Game.Views.Finale;
                SetActive(_attack?.gameObject, (Player != null && (Player.HoldsWeapon || Player.CarryingBlock)) || (finale != null && finale.BreachAvailable));
                SetActive(_feed?.gameObject, Player != null && Player.CanFeedCreature); // #2018
                LightRunButton(Player != null && Player.SprintLatched); // #3376
            }

            if (cluster == TouchCluster.Flight)
            {
                bool eva = Game.InEva;
                SetActive(_land?.gameObject, !eva);
                SetActive(_shipIn?.gameObject, !eva);
                SetActive(_auto?.gameObject, !eva);
                SetActive(_flightMap?.gameObject, !eva);
                SetActive(_target?.gameObject, !eva);
                // #3755: BOOST / ROLL at the helm, UP / DOWN on a spacewalk. #4434: a ship without a boost has no BOOST.
                SetActive(_flyBoost?.gameObject, !eva && !(Game.ShipCombat?.NoBoost ?? false));
                SetActive(_flyRoll?.gameObject, !eva);
                SetActive(_flightUp?.gameObject, eva);
                SetActive(_flightDown?.gameObject, eva);
                LightBoostButton(!eva && SpaceView.BoostLit);
                SetActive(_evaPlace?.gameObject, eva);
                SetActive(_evaDeploy?.gameObject, eva);
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }

        private void LateUpdate()
        {
            // Clear the per-frame look accumulation after gameplay has read it this frame.
            _lookPad?.ResetDelta();
            PlaceVegaNext(); // after VEGA's own Update has placed her panel this frame
        }

        /// <summary>Localized short label for a touch button (falls back to the English text pre-localizer).</summary>
        private string L(string key, string fallback)
        {
            var loc = Game != null ? Game.Localizer : null;
            return loc != null ? loc.Get(key) : fallback;
        }

        /// <summary>The layer of the touch controls. Its look pad takes every tap below it.</summary>
        public const int SortingOrder = 100;

        private void Build()
        {
            var canvas = UiKit.CreateCanvas("TouchControls");
            canvas.sortingOrder = SortingOrder; // above the HUD; menus hide these controls so no fight there
            _rootPanel = canvas.gameObject;

            // Full-screen look pad FIRST (bottom sibling) so buttons/stick placed after sit on top of it and
            // win the touch; empty-area drags fall through to the look pad.
            _lookPad = MakeLookPad(canvas.transform);
            _lookPad.Game = Game;
            _lookPadImage = _lookPad.GetComponent<Image>();

            // Left virtual joystick. Every control's place and size comes from one table (TouchLayout) — the HUD keeps its
            // zones clear of the same rectangles (HudZones.Touch).
            _stick = MakeStick(canvas.transform, TouchLayout.Of(TouchControl.Stick));
            BuildShared(canvas.transform);
            BuildOnFoot(MakeCluster(canvas.transform, "OnFoot"));
            BuildFlight(MakeCluster(canvas.transform, "Flight"));
            BuildSpeeder(MakeCluster(canvas.transform, "Speeder"));
            BuildAir(MakeCluster(canvas.transform, "Air"));

            // Only the on-foot cluster starts visible; Update swaps clusters with the control context. The
            // contextual buttons start hidden too — Update shows each while its verb applies.
            _flightCluster.SetActive(false);
            _speederCluster.SetActive(false);
            foreach (var b in new[] { _rotate, _attack, _feed, _evaPlace, _evaDeploy, _vegaNext, _contextActions })
            {
                b.gameObject.SetActive(false);
            }

            _built = true;
        }

        /// <summary>The controls every context shows: the hotbar cycle (bottom centre; clear of the slots, #4748), the menu (top-right),
        /// the two list openers and VEGA's NEXT.</summary>
        private void BuildShared(Transform canvas)
        {
            _prev = MakeButton(canvas, TouchControl.Prev);
            _next = MakeButton(canvas, TouchControl.Next);
            _menu = MakeButton(canvas, TouchControl.Menu);

            // Slot-action pie opener (#940), tucked beside the ► arrow: touch has no key to press, so this
            // button IS the feature's input path here. Symbol label like ◄►≡, so no locale key is needed;
            // Update shows it only while the pie could actually open.
            _slotActions = MakeButton(canvas, TouchControl.SlotActions);

            // Context-actions list opener (#1042), mirrored on the ◄ side: every verb that applies right now
            // (trade / dock / loot / lamp / …), one tap away. Update shows it only while the list could open.
            _contextActions = MakeButton(canvas, TouchControl.ContextActions);

            // VEGA continue (#1041): the speech panel is non-modal and keyboard-only advanced before this — on a tablet a
            // line (and every page after it) simply stayed forever. It sits beside her panel (PlaceVegaNext).
            _vegaNext = MakeButton(canvas, TouchControl.VegaNext);
            _actions.Add((InputAction.VegaContinue, _vegaNext));
        }

        /// <summary>The on-foot cluster: the action buttons bottom right, chat / view / map top right, RUN by the stick.</summary>
        private void BuildOnFoot(GameObject cluster)
        {
            _onFootCluster = cluster;
            var foot = cluster.transform;
            _jump = MakeButton(foot, TouchControl.Jump);
            _mine = MakeButton(foot, TouchControl.Mine);
            _place = MakeButton(foot, TouchControl.Place);
            var use = MakeButton(foot, TouchControl.Use);
            _descend = MakeButton(foot, TouchControl.Descend);
            _chat = MakeButton(foot, TouchControl.Chat);
            var footView = MakeButton(foot, TouchControl.FootView);
            var footMap = MakeButton(foot, TouchControl.FootMap);
            // Contextual (#1042): ROTATE beside PLACE while a rotatable block is held; ATTACK is a hold-capable
            // button (weapon swing on tap; the Guardian-core breach channels while held).
            _rotate = MakeButton(foot, TouchControl.Rotate);
            _attack = MakeButton(foot, TouchControl.Attack);
            // #2018: FEED while food is held and a begging animal is near — above ATTACK, clear of ROTATE.
            _feed = MakeButton(foot, TouchControl.Feed);
            _actions.Add((InputAction.Interact, use));
            _actions.Add((InputAction.ToggleThirdPerson, footView));
            _actions.Add((InputAction.PlanetMap, footMap));
            _actions.Add((InputAction.RotateShape, _rotate));
            _actions.Add((InputAction.PrimaryFire, _attack));
            _actions.Add((InputAction.FeedCreature, _feed));
            _heldActions.Add((InputAction.PrimaryFire, _attack));

            // #3376: RUN above-right of the stick, in reach of the moving thumb — tap it while moving to run; it switches off
            // when you stop, the stamina runs out, or you tap it again. Lit while on.
            _run = MakeButton(foot, TouchControl.Run);
            _runImage = _run.GetComponent<Image>();
            _actions.Add((InputAction.Sprint, _run));
        }

        /// <summary>The flight and EVA cluster.</summary>
        private void BuildFlight(GameObject cluster)
        {
            _flightCluster = cluster;
            var fly = cluster.transform;
            _fire = MakeButton(fly, TouchControl.Fire);
            var flyUse = MakeButton(fly, TouchControl.FlyUse);
            _land = MakeButton(fly, TouchControl.Land);
            _shipIn = MakeButton(fly, TouchControl.Ship);
            _auto = MakeButton(fly, TouchControl.Auto);
            var view = MakeButton(fly, TouchControl.FlyView);
            _flightMap = MakeButton(fly, TouchControl.FlyMap);
            _flightUp = MakeButton(fly, TouchControl.Up);
            _flightDown = MakeButton(fly, TouchControl.Down);
            // EVA (#1042): PLACE + DEPLOY take the helm-only LAND / SHIP spots — Update swaps them with Game.InEva.
            _evaPlace = MakeButton(fly, TouchControl.EvaPlace);
            _evaDeploy = MakeButton(fly, TouchControl.EvaDeploy);
            // #2277: TARGET above AUTO — a tap cycles the target lock, a long press clears it (SpaceView reads the
            // press edge AND the hold, so the button is registered for both).
            _target = MakeButton(fly, TouchControl.Target);
            _actions.Add((InputAction.FlightTargetNext, _target));
            _heldActions.Add((InputAction.FlightTargetNext, _target));
            _flyBoost = MakeButton(fly, TouchControl.FlyBoost); // #3755
            _flyBoostImage = _flyBoost.GetComponent<Image>();
            _flyRoll = MakeButton(fly, TouchControl.FlyRoll);
            _actions.Add((InputAction.FlightBoost, _flyBoost));
            _actions.Add((InputAction.FlightRoll, _flyRoll));
            _actions.Add((InputAction.Interact, flyUse));
            _actions.Add((InputAction.FlightPadChooser, _land));
            _actions.Add((InputAction.FlightEnterInterior, _shipIn));
            _actions.Add((InputAction.FlightAutopilot, _auto));
            _actions.Add((InputAction.ToggleThirdPerson, view));
            _actions.Add((InputAction.FlightMap, _flightMap));
            _actions.Add((InputAction.EvaDeployStation, _evaDeploy));
        }

        /// <summary>The speeder cluster (a boat hides HOP and FUEL).</summary>
        private void BuildSpeeder(GameObject cluster)
        {
            _speederCluster = cluster;
            var spd = cluster.transform;
            _boost = MakeButton(spd, TouchControl.Boost);
            _hop = MakeButton(spd, TouchControl.Hop);
            var exit = MakeButton(spd, TouchControl.Exit);
            _fuel = MakeButton(spd, TouchControl.Fuel);
            _speederFire = MakeButton(spd, TouchControl.SpeederFire); // #4504: read as the primary hold (MineHeld)
            _actions.Add((InputAction.SpeederExit, exit));
            _actions.Add((InputAction.SpeederRefuel, _fuel));
            _heldActions.Add((InputAction.SpeederBoost, _boost));
        }

        // ---- Widget builders ------------------------------------------------------------------------------

        private static GameObject MakeCluster(Transform parent, string name)
        {
            var go = new GameObject("TouchCluster_" + name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one; // stretch, so children anchor to screen corners as usual
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static TouchLookPad MakeLookPad(Transform parent)
        {
            var go = new GameObject("LookPad", typeof(RectTransform), typeof(Image), typeof(TouchLookPad));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one; // full screen
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f); // invisible but raycast-catching
            return go.GetComponent<TouchLookPad>();
        }

        private static TouchStick MakeStick(Transform parent, TouchControlSpec spec)
        {
            float baseSize = spec.Size;
            var baseGo = new GameObject("MoveStick", typeof(RectTransform), typeof(Image), typeof(TouchStick));
            var rt = (RectTransform)baseGo.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(spec.AnchorX, spec.AnchorY); // bottom-left
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(baseSize, baseSize);
            rt.anchoredPosition = new Vector2(spec.X, spec.Y);
            var baseImg = baseGo.GetComponent<Image>();
            baseImg.sprite = UiKit.ButtonSprite;
            baseImg.type = Image.Type.Sliced;
            baseImg.color = new Color(0.4f, 0.7f, 0.9f, 0.18f);

            var thumbGo = new GameObject("Thumb", typeof(RectTransform), typeof(Image));
            var trt = (RectTransform)thumbGo.transform;
            trt.SetParent(rt, false);
            trt.sizeDelta = new Vector2(baseSize * 0.42f, baseSize * 0.42f);
            trt.anchoredPosition = Vector2.zero;
            var thumbImg = thumbGo.GetComponent<Image>();
            thumbImg.sprite = UiKit.ButtonSprite;
            thumbImg.color = new Color(0.5f, 0.85f, 1f, 0.45f);
            thumbImg.raycastTarget = false;

            var stick = baseGo.GetComponent<TouchStick>();
            stick.Init(rt, trt);
            return stick;
        }

        private static readonly Color RunIdle = new Color(0.30f, 0.55f, 0.80f, 0.40f); // MakeButton's own colour
        private static readonly Color RunLit = new Color(0.40f, 0.82f, 1.00f, 0.80f);

        /// <summary>#3376: the RUN button glows while the run switch is on.</summary>
        private void LightRunButton(bool on)
        {
            var col = on ? RunLit : RunIdle;
            if (_runImage != null && _runImage.color != col)
            {
                _runImage.color = col;
            }
        }

        /// <summary>#3755: the BOOST button glows while the boost is on.</summary>
        private void LightBoostButton(bool on)
        {
            var col = on ? RunLit : RunIdle;
            if (_flyBoostImage != null && _flyBoostImage.color != col)
            {
                _flyBoostImage.color = col;
            }
        }

        /// <summary>A button from its <see cref="TouchLayout"/> entry: its anchor, centre, size and (localized) label.</summary>
        private TouchButton MakeButton(Transform parent, TouchControl control)
        {
            var spec = TouchLayout.Of(control);
            string label = spec.LabelKey != null ? L(spec.LabelKey, spec.Fallback) : spec.Fallback;
            return MakeButton(parent, new Vector2(spec.AnchorX, spec.AnchorY), new Vector2(spec.X, spec.Y), spec.Size, label);
        }

        private TouchButton MakeButton(Transform parent, Vector2 anchor, Vector2 anchoredPos, float size, string label)
        {
            var go = new GameObject("TouchBtn_" + label, typeof(RectTransform), typeof(Image), typeof(TouchButton));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = anchoredPos;
            var img = go.GetComponent<Image>();
            img.sprite = UiKit.ButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.30f, 0.55f, 0.80f, 0.40f);

            var text = UiKit.AddText(rt, 0f, 0f, size, size, label, Mathf.RoundToInt(size * 0.24f),
                new Color(0.9f, 0.97f, 1f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            // Localized labels vary in length (e.g. DE "Tanken") — shrink to fit rather than spill.
            UiKit.FitLabel(text, 10, Mathf.RoundToInt(size * 0.26f));

            var button = go.GetComponent<TouchButton>();
            button.LookPad = _lookPad; // #4491: a drag that starts on the button turns the view too
            _all.Add(button); // every button feeds HadActivityThisFrame
            return button;
        }
    }

    /// <summary>
    /// #4490: the fingers of the touch controls, read from the legacy touch list. A control takes its PRESS from uGUI
    /// (pointer-down / pointer-up arrive with the cursor locked) but follows the finger's MOVEMENT here: uGUI drops every
    /// drag while the cursor is locked (<c>PointerInputModule.ProcessDrag</c>), and play locks it every frame — so the look
    /// area turned nothing and the stick kept the point the thumb first landed on. A uGUI touch pointer's id is the
    /// finger id, which is how a control finds its finger again.
    /// </summary>
    internal static class TouchFingers
    {
        /// <summary>The tap-versus-drag distance in pixels — the EventSystem's, DPI-scaled on touch devices
        /// (<see cref="UiKit.ApplyTouchDragThreshold"/>).</summary>
        public static float Threshold => EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f;

        /// <summary>The screen position of finger <paramref name="fingerId"/> this frame; false once it has left the screen.</summary>
        public static bool TryFind(int fingerId, out Vector2 position)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.fingerId == fingerId)
                {
                    position = touch.position;
                    return true;
                }
            }

            position = Vector2.zero;
            return false;
        }

        /// <summary>One frame of a followed finger: its movement once it is farther than <paramref name="threshold"/> pixels
        /// from its press point, else nothing. A finger that has left the screen ends the track.</summary>
        public static Vector2 Step(TouchFingerTrack track, float threshold)
        {
            if (!track.Active)
            {
                return Vector2.zero;
            }

            if (!TryFind(track.FingerId, out var position))
            {
                track.End();
                return Vector2.zero;
            }

            var (x, y) = track.Step(position.x, position.y, threshold);
            return new Vector2(x, y);
        }
    }

    /// <summary>A momentary/hold touch button. <see cref="Pressed"/> is the current hold; <see cref="DownThisFrame"/>
    /// is the press edge, and — like <c>Input.GetKeyDown</c> — it is **idempotent within a frame**: every read
    /// during the same frame returns the same value, and it is true on exactly one frame per press. That matters
    /// because a single action (e.g. Interact) is polled at more than one call site per frame; a consume-on-read
    /// latch would let the first site eat the edge. The edge is computed in an early Update (execution order
    /// −100) from the pointer state the EventSystem set, so gameplay (default order) reads a stable value.
    /// All state clears on disable, so a button can't stay "held" across a cluster/context switch.
    /// #4491: the finger that pressed the button also turns the view once it moves past the tap threshold — JUMP, MINE,
    /// PLACE and USE sit where the right thumb rests while it steers, and a look drag that started on one of them used to
    /// press it and stop the view. The button stays pressed meanwhile (MINE digs along what the crosshair sweeps).</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>#4491: where this button's drag goes — the look area.</summary>
        public TouchLookPad LookPad;

        public bool Pressed { get; private set; }
        public bool DownThisFrame { get; private set; }
        private bool _pressedLast;
        private readonly TouchFingerTrack _finger = new TouchFingerTrack();

        public void OnPointerDown(PointerEventData e)
        {
            Pressed = true;
            _finger.Begin(e.pointerId, e.position.x, e.position.y);
        }

        public void OnPointerUp(PointerEventData e)
        {
            Pressed = false;
            if (e.pointerId == _finger.FingerId)
            {
                _finger.End();
            }
        }

        private void Update()
        {
            DownThisFrame = Pressed && !_pressedLast;
            _pressedLast = Pressed;

            var look = TouchFingers.Step(_finger, TouchFingers.Threshold * TouchFingerTrack.ButtonLookThresholdScale);
            if (look != Vector2.zero && LookPad != null)
            {
                LookPad.AddDelta(look);
            }
        }

        private void OnDisable()
        {
            // A hidden button gets no OnPointerUp — clear everything so it can't stay held.
            Pressed = false;
            DownThisFrame = false;
            _pressedLast = false;
            _finger.End();
        }
    }

    /// <summary>Left virtual joystick: outputs a −1..1 vector from the drag offset, clamped to the base radius,
    /// and drives the thumb visual. Snaps back to centre on release (and on disable). #4490: it follows the finger that
    /// pressed it every frame (<see cref="TouchFingers"/>) — uGUI's drag events, which it used to take the offset from,
    /// never arrive while the cursor is locked. A mouse (the Editor) still drives it through the drag events.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Value { get; private set; }
        private RectTransform _baseRect;
        private RectTransform _thumb;
        private Camera _pressCamera;
        private readonly TouchFingerTrack _finger = new TouchFingerTrack();

        public void Init(RectTransform baseRect, RectTransform thumb)
        {
            _baseRect = baseRect;
            _thumb = thumb;
        }

        public void OnPointerDown(PointerEventData e)
        {
            _pressCamera = e.pressEventCamera;
            _finger.Begin(e.pointerId, e.position.x, e.position.y);
            UpdateFrom(e.position);
        }

        public void OnDrag(PointerEventData e) => UpdateFrom(e.position);

        public void OnPointerUp(PointerEventData e)
        {
            // A second finger that pressed the stick took it over; the first one's release leaves it alone.
            if (!_finger.Active || e.pointerId == _finger.FingerId)
            {
                _finger.End();
                Release();
            }
        }

        private void Update()
        {
            if (!_finger.Active)
            {
                return;
            }

            if (TouchFingers.TryFind(_finger.FingerId, out var position))
            {
                UpdateFrom(position);
            }
            else
            {
                _finger.End();
                Release();
            }
        }

        private void OnDisable()
        {
            _finger.End();
            Release();
        }

        private void Release()
        {
            Value = Vector2.zero;
            if (_thumb != null)
            {
                _thumb.anchoredPosition = Vector2.zero;
            }
        }

        private void UpdateFrom(Vector2 screenPosition)
        {
            if (_baseRect == null)
            {
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(_baseRect, screenPosition, _pressCamera, out var local);
            float radius = _baseRect.rect.width * 0.5f;
            Vector2 clamped = Vector2.ClampMagnitude(local, radius);
            Value = radius > 0.01f ? clamped / radius : Vector2.zero;
            if (_thumb != null)
            {
                _thumb.anchoredPosition = clamped;
            }
        }
    }

    /// <summary>Full-screen look area: accumulates drag delta (pixels) for the current frame. Owner clears it in
    /// LateUpdate after gameplay has read it, so each frame reports only that frame's movement. #4490: a finger is followed
    /// every frame (<see cref="TouchFingers"/>) — uGUI's drag events never arrive while the cursor is locked; a mouse (the
    /// Editor) still adds its drag events. The buttons hand their own drags on through <see cref="AddDelta"/> (#4491).</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TouchLookPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IPointerClickHandler
    {
        public GameBootstrap Game;

        public Vector2 Delta { get; private set; }

        private readonly TouchFingerTrack _finger = new TouchFingerTrack();
        private bool _upEndedDrag; // the release that comes before the click was the end of a look drag

        /// <summary>One finger looks at a time: a second one that lands on the pad meanwhile only taps.</summary>
        public void OnPointerDown(PointerEventData e)
        {
            if (!_finger.Active)
            {
                _finger.Begin(e.pointerId, e.position.x, e.position.y);
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            _upEndedDrag = false;
            if (_finger.Active && e.pointerId == _finger.FingerId)
            {
                _upEndedDrag = _finger.Dragging;
                _finger.End();
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId < 0)
            {
                Delta += e.delta; // a mouse; fingers are followed in Update
            }
        }

        /// <summary>#4491: a drag a button hands on — the finger that pressed JUMP or MINE steering the view.</summary>
        public void AddDelta(Vector2 delta) => Delta += delta;

        private void Update() => Delta += TouchFingers.Step(_finger, TouchFingers.Threshold);

        /// <summary>A tap that never became a look drag (#2126). The pad lies over the whole HUD, so a tap meant for
        /// VEGA's continue pill or her folded tab lands here first — hand it on (a drag is never a click). #2471: a playing
        /// story card (the touch controls stay up under it) gets it first — its skip button, continue button and speaker box.
        /// The HUD's context cards next: the wreck card's Claim and the ship-repair card's Repair button sit under this pad
        /// too, and were out of a finger's reach. #4490: with the cursor locked uGUI never marks a swipe as a drag, so the
        /// pad tells a tap itself — the followed finger never left the tap threshold, and the release is near the press.</summary>
        public void OnPointerClick(PointerEventData e)
        {
            float threshold = TouchFingers.Threshold;
            if (_upEndedDrag || (e.position - e.pressPosition).sqrMagnitude > threshold * threshold)
            {
                return;
            }

            if (Game?.Views.Director != null && Game.Views.Director.TapAt(e.position))
            {
                return;
            }

            if (Game?.Views.Hud != null && Game.Views.Hud.TapAt(e.position))
            {
                return;
            }

            if (e.pointerId >= 0 && TapHotbar(e.position))
            {
                return;
            }

            Game?.Views.Vega?.TapAt(e.position);
        }

        /// <summary>#4748: a finger's tap on a hotbar slot picks it. A mouse on this pad (the Editor, a laptop with a touch
        /// screen) picks nothing, as before.</summary>
        private bool TapHotbar(Vector2 screenPos)
        {
            int slot = Game?.Views.Hud != null ? Game.Views.Hud.HotbarSlotAt(screenPos) : -1;
            if (slot < 0 || TouchControlsUi.Active == null)
            {
                return false;
            }

            TouchControlsUi.Active.SlotTap.Tap(slot);
            return true;
        }

        public void ResetDelta() => Delta = Vector2.zero;

        private void OnDisable()
        {
            Delta = Vector2.zero;
            _finger.End();
        }
    }
}
