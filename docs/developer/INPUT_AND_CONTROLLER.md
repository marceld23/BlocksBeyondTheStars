# Input abstraction & controller support

Gameplay input flows through **`InputMap`** (a static facade), not through direct `UnityEngine.Input`
polling. This is the seam that lets a new input device be added without touching gameplay code — it is
how controller support was built and how touch (tablet-web) will be.

## Layers

- **`IInputSource`** (`client/Assets/BlocksBeyondTheStars/Scripts/Input/IInputSource.cs`) — one hardware
  backend expressed as the game's control verbs: `MoveX/MoveY`, `LookX/LookY`, `HotbarScroll`,
  `Jump/Crouch/Primary/Secondary`, `HotbarSlotDown`, and the discrete `ActionDown/Held/Up(InputAction)`.
- **`DesktopInputSource`** — a 1:1 wrapper over the exact legacy calls the code used before (`GetAxis`,
  `GetButton`, mouse buttons). Routing a call site onto it is behaviour-preserving. One deliberate exception
  (#2461): jump reads `KeyCode.Space`, not the legacy "Jump" button — that input-manager entry also carries
  Unity's stock `joystick button 3` (pad **Y** on XInput), so Y jumped *and* toggled the camera view.
- **`GamepadInputSource`** — reads the joystick axes + `KeyCode.JoystickButton*` buttons.
- **`InputMap`** — **combines** both sources (it does not switch between them): axes are summed/clamped and
  the button verbs OR together, so keyboard+mouse and a pad are always live at once and neither can lock
  the other out. With no pad connected the gamepad source returns zero/false, so the combined result equals
  the pure keyboard/mouse behaviour. `InputMap.ActiveDevice` tracks the most recently used family purely to
  pick HUD glyphs (`InputMap.Glyph(action)`). Priority per frame: touch → pad → keyboard/mouse. Since #2461:
  any raw finger on the screen counts as touch (a tap on the look pad moved nothing and pressed no button, and
  the browser's mouse emulation of it then flipped the glyphs back to the keyboard); before any activity at all
  a touch device (`TouchControlsUi.ShouldShow()`) starts on touch hints; and the pad source counts the shared
  "Horizontal"/"Vertical" axes (left stick **and** WASD/arrows) only while no movement key is held
  (`InputDeviceRules.SharedMoveAxesArePad`, `Client.Core`, tested) — a keyboard walk with a pad plugged in used
  to flip the glyphs to the pad set.

## Migrating a call site

Replace the raw call with the `InputMap` verb, e.g. `Input.GetAxis("Horizontal")` → `InputMap.MoveX()`,
`Input.GetMouseButtonDown(0)` → `InputMap.PrimaryDown()`, `Input.GetButton("Jump")` → `InputMap.JumpHeld()`.
The migrated gameplay surface is `PlayerController` (on-foot; the speeder in its `PlayerVehicleDrive` component),
`SpaceView` (flight + EVA + turret), `PlayerInteractions` (trade / dock / undock), `WorldMap` (`PlanetMap`),
`VegaPanel` (`VegaContinue`) and `FinaleView` (the breach hold is `PrimaryFire` held — or, on a pad, the mine control:
the stock layout has no button for `PrimaryFire`, so without RB nobody could finish the story on a pad, #4570;
while the core is being breached RB does not dig). Number-key picks keep a
device-neutral fallback: the on-foot / EVA hotbar and the ship-systems quick-bar all also step on
`InputMap.HotbarScroll()` (wheel, d-pad ◄►, touch ◄►). Escape stays keyboard; every panel that a pad can reach
also closes on **B** (`KeyCode.JoystickButton1`).

### A menu keeps its button press (#4564)

A menu acts on the **press** of A or B and closes at once; the button is still down in the next frame, where A means jump
and B means crouch. So the held gameplay verbs ask whom their current press belongs to: `MenuPressLatch` (Client.Core) —
a press that **begins** while a menu owns the input stays the menu's until the button comes up, a control held before the
menu opened keeps its meaning. `InputMap.MenuPresses.cs` holds one latch each for jump, down/crouch, mine and place, and
`JumpHeld/JumpDown/DescendHeld/CrouchHeld/PrimaryDown/PrimaryHeld/SecondaryDown/SecondaryHeld` (and the two trigger
getters) read "not pressed" while theirs is owned. `MenuPressGuard` (on the world root) ticks them once a frame at
execution order −90 — after the touch controls (−100), before everything that reads a control — with "a menu owns the
input" asked as the last frame ended **and** as this one begins: `ControlFreeze.Frozen` (menu, chat, cutscene, on-screen
keyboard) or the respawn prompt. The crouch **switch** (`CrouchToggle`) is a state, no press, and is left alone. A new
held verb needs a latch too; `PadInputWiringTests` lists the ones that have it.

### Context-actions list + injected edges (#1042/#1043)

Twenty-odd on-foot / flight verbs have a letter each on the keyboard, but the stock pad has two free
buttons and a tablet a handful of thumb targets. `ContextActionsUi` (`Scripts/ContextActionsUi.cs`) is the
device-neutral answer: one control — `InputAction.ContextActions` (pad **LS** click, touch **ACT**, no key by
default) — opens a list of every verb whose *applicability probe* is true right now (rotate with a rotatable
block held, trade / dock with a player in reach, undock when docked, loot / stash with a container in reach,
lamp with a worn suit lamp, the stealth cloak with a worn stealth suit (#2291, keyboard **B** — on foot only, the EVA
station deploy keeps its B in space), thermal with binoculars raised, EVA deploy, speeder exit / refuel, VEGA continue,
feed a begging herd
with food in hand (#2018, `PlayerController.CanFeedCreature`, keyboard **Q**, plus a contextual touch **FEED**
button), …). Picking an entry
calls **`InputMap.InjectNextFrame(action)`**, which makes `InputMap.Down(action)` true exactly once on the
following frame — after the list has closed and gameplay polls again — so the existing poll sites fire
unchanged; the list is a second *front-end*, not a second rule set. Probes live next to the handlers they
mirror (`PlayerController.HeldRotatable / NearContainer / NearCrate / NearWreck / NearOwnParkedSpeeder /
HoldsWeapon / BinocularsRaised`, `PlayerInteractions.CanRequestTrade / CanRequestDock / CanDisembark`,
`VegaPanel.LineShowing`); add a probe + a `Table` row when a new verb lands, or it stays keyboard-only.
`InputMap.LabelKey(action)` (`ui.key.*`) names entries and the settings rows from one table. The table's order is the
list's order, and the pad starts on the first entry: what lies in front of the player comes first, VEGA's "continue" after
it (#4565 — a VEGA line is up most of the time, so the first A in the list used to answer her instead of looting).

### Looting on the use control (#4565)

Looting is **G** on the keyboard and had no pad button: the line read "LS: loot", but LS only opens the list. Now the
**use** control loots where it has nothing else to do: `InteractKind.Loot` is the last pick of `InteractResolver`'s nearby
tier, and `InteractReach.UseLoots` keeps it to what is meant to be taken — a capsule, a cache, the own reward crate; never a
storage crate (E opens that one), a village's cache or somebody else's crate. It is the same on every device. The line names
the control that works (`LootPrompt`): the key; on a pad and a tablet the use button where it loots, else "LS → Actions".

### The Crystal Net rides Interact (#2049)

The Crystal Net (#2045, [CRYSTAL_NET.md](CRYSTAL_NET.md)) adds **no binding**. Everything a player does at a
device is the existing `InputAction.Interact` — keyboard **E**, pad **(X)**, touch **USE** — resolved by what
is under the crosshair (`Game.AimedCrystalDevice`): a switch toggles, a button presses, a configurable device
(sensor filters, gate modes, sound picks, the fabricator's recipe, a sender's or beam pad's pair, the clone
tank's species) opens `CrystalDeviceUi` — a mode grid, cycling setting rows or a list, modal like `BeamPadUi`,
pad-navigable, closed by Esc / pad **(B)** / its Close button. Step plates, sensors and the Device Eye take no input at all. The
HUD prompt names the verb per device (`ui.crystal.prompt.toggle / press / menu`, formatted with the active
device's Interact glyph via `HudUi.CrystalPromptKey`); on touch the text hint is blank as usual and the **USE**
button carries the verb — nothing is added to the ACT list, because Interact already has a button in every
cluster.

## Pad rebinding & glyphs

- **Rebinding:** every control row in the settings screen has two buttons — the keyboard key and the pad
  button. The pad column captures `KeyCode.JoystickButton0..19` and persists to
  `ClientSettings.PadBindings` (mirroring `KeyBindings`); `GamepadInputSource.ButtonFor` resolves
  override-then-default (`DefaultButtonFor`). Reset clears both lists. An action with no stock pad button
  (shown "—") can still be bound.
- **Glyph set by the pad's name (the feel pass, 2026-11-17):** with `ClientSettings.PadGlyphsAuto` (the default) the
  set follows the connected pad — `PadGlyphTable.Detect(joystickName)` reads Unity's joystick name ("DualSense",
  "Wireless Controller", "Pro Controller", "Xbox", "XInput" …) and returns a `PadGlyphSet`, or `null` for a name that
  says nothing; `InputMap.DetectedPadGlyphs` caches it and the settings row shows "Automatic: Xbox". Picking a fixed
  set in the row switches the automatic off. The glyphs are still TEXT ("(A)", "RT"); pictures are open — except the two
  small buttons in the middle of an Xbox pad, which carry no letters: **☰** (Menu) and **⧉** (View) since #4566. The two
  symbols are drawn into `NotoSansSymbols2-Subset.ttf` by `tools/add_pad_glyphs.py`, so the HUD (TMP) and the menus
  (legacy Text) both have them; run it again after rebuilding the subset (NOTICES.md).
- **The short controls line on a pad (#4566):** the hint of the moment ("RS slot actions", "D-pad ▼ rotate") is added
  behind the line there instead of taking its last part (`HudUi.AddContextHint`) — that part names the menu button, and on
  a pad nothing else does.
- **Raw move axes, keys that switch (same pass):** the on-foot walk reads `InputMap.MoveXRaw/MoveYRaw` (Unity's
  `GetAxisRaw`) and eases them itself (`WalkInertia`, [GAME_FEEL.md](GAME_FEEL.md) §1) — the smoothed axes stay for
  everything else. `InputMap.SprintToggle` / `CrouchToggle` (Settings → Accessibility → Keys) turn the keyboard's run
  and crouch into a press: run reuses the pad's stick-click rule (`SprintToggleDown` → `SprintState`), crouch latches
  in `InputMap.KeyboardCrouch` and the space bar (the keyboard's jump) clears it. Two new actions: `InputAction.EmoteWheel` (P, held or tapped — the wheel
  is open while the key is down) and `InputAction.ToggleHud` (F10); neither has a stock pad button, the emote wheel
  is in the context-actions list. `InputAction.TestPilot` (F4, #3847) is read by the shell, not by the world: while a
  playtest task is being worked on it opens that task's page from the world and leaves it again, and in an editor it
  opens and folds the task's list (`AppShell.HandleTestPilotKey`); a pad reaches the page through the pause menu.
- **Never Y or Z as a default key.** `ProjectSettings/InputManager.asset` has `m_UsePhysicalKeys: 1`: a `KeyCode` names
  a key's POSITION on a US keyboard, which keeps WASD in place on every layout. Y and Z are the two letters a German
  keyboard swaps, so a default on `KeyCode.Y` sits on the key labelled Z there while every text says "Y" (the emote
  wheel did, for one evening). The editors' Ctrl+Z / Ctrl+Y undo and redo have the same swap.
- **Glyphs:** `InputMap.Glyph(action)` returns the pad label while a pad is the active device, else the
  bound key name; `InputMap.PadGlyph(keyCode)` names all 20 pad buttons, `InputMap.PadTriggerGlyph(right)` the
  triggers (RT/LT, R2/L2, ZR/ZL). Since #2507 both read the ONE table in Client.Core (`PadGlyphTable.Button(index,
  set)` / `.Trigger`, with the `PadGlyphSet` enum moved there from `ClientSettings` — same namespace and values,
  JsonUtility stores the number); `InputMap.PadButtonIndex(keyCode)` turns `JoystickButton0..19` into the table's
  index. Wired into: the HUD control hint, the speeder exit/refuel hint, the flight + EVA controls hints, and the
  board/land prompts (`ui.space.*_fmt` keys take the glyph as `{0}`). The on-foot pad line is composed from the
  glyphs since #2461 (`HudUi.PadHint`, template `ui.hud.hint_pad_glyphs` with `{mine} {place} {jump} {crouch} {use}
  {view} {actions} {vega} {menu}`, cached per language / bindings version / glyph set / triggers switch); the old
  fixed `ui.hud.hint_pad` was removed from all 14 tables (#2459).
- **The pad's flight and EVA lines (#2507):** `ui.space.controls_pad` / `ui.space.eva_controls_pad` were fixed Xbox text
  ("RB fire · (X) land/dock"); they are `{key:Action}` templates now, one token per control — `{key:Move}` /
  `{key:Look}` (the sticks), `{key:Mine}` (fire / mine), `{key:Place}`, `{key:Jump}`/`{key:Crouch}` (up·down),
  `{key:Hotbar}` (the d-pad's system cycle), `{key:FlightTargetNext}`, `{key:Interact}`, `{key:ToggleThirdPerson}`,
  `{key:ContextActions}` — with the verbs translatable around them. `HudUi.PadLine(loc, key)` composes them through
  `PadControlNames.ComposeLine` (Client.Core): the template's ` · ` segments, each token named by
  `HudUi.PadControlGlyph` → `PadControlNames.Glyph(action, buttonOf, set, triggers, localize)` — the stick and d-pad
  names (`ui.key.pad_left_stick` / `_right_stick` / `ui.key.pad_dpad` + ◄ ►), the fixed face and shoulder buttons
  (with "/RT" etc. beside RB/LB while the triggers switch is on), and every rebindable action by its bound pad button
  (`GamepadInputSource.ButtonFor`). A control without a pad button drops its whole segment — never "?", "—" or the
  Actions-list fallback (the line already ends in "LS actions"). Only the dot with spaces separates, so "up·down"
  stays one segment. `SpaceView` caches the result per device, language and `HudUi.GlyphStamp`, which carries the
  triggers switch too since #2507. The pseudo-actions' pad branch of `KeyTokenGlyph` reads the same
  `PadControlGlyph`, so a VEGA line says "RB/RT" as well once the triggers mine; for a real action without a pad
  button `KeyTokenGlyph` still names the Actions list. Keyboard and touch never show these two lines (touch: blank;
  keyboard: `ui.space.controls` / `eva_controls`). Guards: `PadControlNamesTests` (Xbox, PlayStation, Nintendo, the
  triggers, a rebound and an unbound button; every language names the same controls as English and fits the
  160-character bottom row in its longest form, PlayStation names with triggers) and
  `VegaLineBudgetTests.ConvertedPrompts_NameNoPadControlLiterally` (no "RB", "LS", "Left stick" or "D-pad" written in).
- **`{key:Action}` tokens (#2463, #2502):** locale texts name a control by token, never by letter; the one resolver
  is `HudUi.KeyTokenGlyph(loc, action[, prompt])` (`HudUi.ExpandKeyTokens` for a whole text). Keyboard: the bound
  key (`HudUi.GlyphText` — mouse buttons as LMB/RMB, Unity's "Return" as "Enter"); pad: the pad button, or for a
  verb without one the Actions list (`ActionGlyph`, **LS**); tablet: the layout's own button (`VegaText.
  TouchControlLabel` — USE, MAP, FEED, ≡ …), else a fallback: **ACT** (`ui.touch.actions`, the button that opens
  the list) in HUD prompts, buttons and toasts (`prompt: true`, which `ExpandKeyTokens` uses), "the on-screen action
  menu" (`ui.vega.key_touch`) in VEGA's lines and cutscene captions. Pseudo-actions (`Move`, `Look`, `Jump`, `Crouch`,
  `Mine`, `Place`, `Scan`, `Hotbar`) name the fixed controls per device. Since #2502 the keyboard controls line
  (`ui.hud.hint`, `HudUi.KeyboardHint`), the flight/EVA keyboard lines (`ui.space.controls` / `eva_controls`) and the
  appended autopilot/chart/fly hints are tokenised and cached per language + `HudUi.GlyphStamp` (settings object,
  bindings version, pad glyph set) — so the pad no longer reads "Space×2", "[P] Autopilot" or "[M] Chart". The on-foot
  line spans the HUD less a 16-unit margin and shrinks to fit (`UiText.Fit`, #3431 — in German with the fly and
  slot-action parts it ran past both screen edges); while the melody bar is open its `{key:Hotbar}` segment drops out. The
  `{0}`-slot prompts (`ui.space.*_fmt`, `ui.hud.talk`, `hud.speeder.*`, stow cargo, recall vehicle) take
  `HudUi.PromptGlyph` / `KeyTokenGlyph(…, prompt: true)` instead of `InputMap.Glyph`, which fell back to the key
  letter on a tablet ("Press E to board" → "Press USE to board"). A pad glyph already wears parentheses: "(X)" is
  never wrapped again (`LineText.ExpandKeyTokens` drops the text's pair around a lone token, `LineText.InParentheses`,
  `CollapseGlyphParentheses`). The pad lines `ui.space.controls_pad` / `eva_controls_pad` are templates since #2507
  (previous bullet). Since #2503 the item, block, blueprint and ship-module descriptions are tokenised too ("press
  {key:Interact}", "Use {key:Place} to …", `{key:LootContainer}`/`{key:DepositToCrate}`, `{key:StowVehicle}`,
  `{key:EvaDeployStation}`, `{key:ToggleThermal}`): `CraftingTechShipUI.Desc` and `WikiUI.Desc` (the Codex's
  Items/Blocks/Tech/Ships/Modules lists) return `HudUi.ExpandKeyTokens(…)` — prompt form, so a tablet reads ACT for a
  verb without its own button. `VegaLineBudgetTests.ItemBlockBlueprintAndModuleDescriptions_NameNoKeyLiterally` guards
  EN/DE. Since #2508 the Codex articles (`data/wiki/locales/<code>.json`) carry tokens too ("press {key:Interact}",
  "hold {key:Jump}", "({key:PlanetMap})"): `WikiUI` fills titles and bodies with `HudUi.ExpandKeyTokens` (prompt form),
  a body after `WikiMarkup.ToUnityRichText` so a glyph is never taken for a tag; `CodexTextGuardTests` guards EN/DE.
- **Cutscene skip (#2461):** every cinematic skips on `InputAction.UiCancel` (Esc, pad **B** or its rebind) via
  `CinematicFrame.SkipPressed()`, plus an on-screen skip button for touch and a free mouse
  (`CinematicFrame.EnableSkipButton`, VEGA's prologue skip pill); the label comes from
  `CinematicFrame.SkipLabel` (`ui.cutscene.skip_key` / `_pad` / `_touch`). Pad B is crouch on foot, but a
  cutscene freezes the controls, so the two never meet.
- **Default conflict rule:** `FlightEnterInterior` deliberately has NO default pad button —
  `ToggleThirdPerson` (Y) is also polled during flight, so sharing Y would fire both on one press.
- **Stock pad layout (Xbox):** A jump · B crouch / close · X Interact · Y ToggleThirdPerson · LB place ·
  RB mine · d-pad ◄► hotbar / ship system · **d-pad ▲ = OpenChat** · **d-pad ▼ = RotateShape** ·
  **LS = ContextActions** (the list above) while standing, **`Sprint` while moving** (#3376, see below) · **RS = HotbarAction** (slot pie) · **View = VegaContinue** (`PadButton.Back`, JoystickButton6 — shown as ⧉, the symbol printed on it; Unity's "Back" is the 360 name nobody finds on a modern pad) ·
  **Menu = UiMenu** (`PadButton.Start`, JoystickButton7 — shown as ☰, the symbol printed on it; the Xbox-logo button belongs to the Windows Game Bar and never reaches the game). Every other action reaches the pad through the context-actions list or a rebind.
- **Menu: tap or hold (#4567).** A short press opens and closes the console, half a second opens the **pause menu**
  (Settings, Feedback, Back to my ship, Leave), which only Esc and a button inside the console reached before
  (`TapOrHold` in Client.Core, `GameMenu.MenuButton.cs`). The short press therefore acts on the **release** — on the pad
  only; Tab and the tablet's ≡ act on the press as ever. The console's own pause button names the shortcut while a pad is
  in hand. The pause menu's **Feedback** row opens the F1 form (`FeedbackUi.OpenSoon`: once the menu is gone and the HUD is
  back, so the screenshot shows the game), and pad **B** closes the form in a world too.
- **VEGA's buttons: tap or hold `VegaContinue` (#2499).** A VEGA line with two buttons (the first-start question
  "Let's go / I know the game — skip", a course offer "Later / Start now") puts the primary on the continue pill and
  the secondary where the prologue's skip pill is. No stock pad button is free for the secondary (the layout above is
  full), and on foot the mouse cursor is captured, so the secondary rides on the continue control itself: **released
  before 0.8 s = the primary, held 0.8 s = the secondary** (`VegaChoiceInput` in Client.Core, the same tap/hold idea
  as LB's target lock above). It works for every source of `VegaContinue` — keyboard N, the pad's View, touch NEXT; an
  injected press (the context-actions list, `PerfProbe`) is a tap. A click or tap on either pill picks it directly.
  `UiCancel` (Esc / pad B) never answers a button — Esc is a reflex, and a skip must be deliberate.
- **Flight target lock (#2277).** At the helm **LB = `FlightTargetNext`** (tap = next target, hold ~0.6 s =
  clear — `SpaceTargetLock` fires the cycle on the release so the hold can win) and **RS = `FlightTargetHostile`**
  (nearest enemy, again = the next nearest). Both buttons are shared on purpose, like `FlightEnterInterior`'s
  rule above in reverse: LB is *place* on foot and in an EVA, where the lock is not read; RS is `HotbarAction`,
  whose pie never opens at the helm (`HotbarActionUi.CanOpen`). Holding LB also slows the pad look
  (precision) — harmless for a tap. `FlightTargetAhead` (keyboard: right mouse button) has no stock pad button —
  RB fires and nothing else at the helm is free — so it sits in the context-actions list (pad L3, touch ⋯) like
  `FlightTargetHostile` (#2326): the only route to a rock without a mouse, since the cycle skips asteroids outside
  a mining context (#2328). Keyboard T / R are on-foot verbs too (trade, repair/rotate) — `PlayerController`
  is frozen while the flight view is up, so they never fire together. All three sit in `FlightRemappable`.
- **Flying over a planet (#4794).** Everything a pilot needs all the time sits on its own button; the rest is in the
  context-actions list. Moving and looking are the same axes as everywhere; `InputMap.Air.cs` adds what needs more than one key.

  | Action | Keyboard | Pad (Xbox names) | Touch |
  |---|---|---|---|
  | fly, turn | WASD, mouse | left and right stick | stick, look pad |
  | up, down — `AirAscend`, `AirDescend` | Space, C (also Ctrl on the desktop) | A, B | UP, DOWN (hold) |
  | faster — `FlightBoost` | Shift (hold) | left stick click (switch) | BOOST (switch, lit while on) |
  | land — `Interact` | E | X | LAND |
  | next pad — `FlightTargetNext` | T | LB | TARGET |
  | pad list — `FlightPadChooser` | L | actions list | PADS |
  | view — `ToggleThirdPerson` | V | Y | VIEW |
  | map — `PlanetMap` | M | actions list | MAP |

  `InputMap.AirRise()` answers up or down for every device: the keys, the pad's triggers while the player has them switched on, and a pick
  from the actions list, which rises or sinks for one second. Ctrl counts only beside the stock key and never in a browser, where Ctrl+W
  closes the page. `InputMap.AirBoost()` (`BoostSwitch`) holds on a key and switches on a pad or a finger; it ends when nobody steers any
  more. B, C or Ctrl that stopped a landing does not sink the ship as well (`TakeDescendPress`), and an A or B that closed a menu is
  neither up nor down (`MenuPresses`).
- **Running shares LS (#3376).** `InputAction.Sprint` is held on the keyboard (Left Shift; `InputMap.SprintKeyHeld`)
  but *switched* on the pad and the tablet (`InputMap.SprintToggleDown`): its stock pad button is LS, the same as
  `ContextActions`. `SprintState.PadPressIsSprint` splits the two by context — a pad press of the shared button while
  the movement input is deflected belongs to the run, a press while standing opens the list
  (`InputMap.ContextPressIsSprint`, read by `ContextActionsUi`). A key or the touch ACT button always opens the list,
  and a player who gives `Sprint` its own pad button ends the sharing. "Deflected" is half of the stick's way
  (`SprintState.StickClickIsRun`, #4565): a click tilts the stick a little, and that used to start a run instead of opening
  the list. The same rule gates the run and the boost themselves, so one press never does both. The run switch (`SprintState.Latched`) goes off
  when the player stops, the stamina runs out, the place forbids running, or the control is pressed again. Touch has
  its own RUN button above the stick (lit while on).
- **The two d-pad verbs are fixed (#1220).** An axis cannot be written as a `KeyCode`, so `OpenChat` and
  `RotateShape` fire from inside `GamepadInputSource.DpadActionDown` rather than through the binding table —
  both are still bindable to a *button* as well. Up went to chat because that is what makes text entry
  reachable at all; down went to `RotateShape` because it is the frequent verb with no stock pad button,
  while the context list keeps LS.
- **Triggers (opt-in).** `Settings → Controller → mine and place on the triggers` adds RT = mine and
  LT = place on top of RB/LB. On Windows (and the Windows build under Proton) the two are read **apart** through
  XInput (`XInputTriggers`, #4571: known pads every frame, all four slots every two seconds — asking an empty slot is
  slow); the combined axis, where only the sign tells left from right, is the fallback for the browser, native Linux and a
  pad XInput does not know (`PadTriggers` in Client.Core). A wrong sign there swaps mine and place — the likely cause of
  the report that LT drilled. Shipped **off**: the combined trigger axis is the one reading that genuinely
  differs between XInput, Proton and the browser Gamepad API, and a pad that idles at full deflection would
  otherwise mine on its own. `HadActivityThisFrame` ignores the axis while the option is off for the same
  reason.
- **A d-pad that never lets go (#4568).** A held d-pad steps the hotbar at a steady rate, but only once round: after nine
  steps in one direction without a release `StuckDpadGuard` (Client.Core) ignores that direction until the d-pad was in the
  middle or points the other way, and it no longer counts as "the pad is in use". Menus that step a list
  (`InputMap.PadDpadStep`) are not guarded.
- **What a report says about the input (#4568).** The feedback form's data carries an `input` node (`InputReportInfo`,
  sampled by `InputReportSampler` as the form opens): the device in hand, the pads' names, buttons that are down, the raw
  axes, both triggers, whether the d-pad is stuck — and what moved the hotbar in the last 30 seconds, by source. Wheel steps
  from a player who holds a pad mean a second program is turning the pad into a mouse (Steam's desktop layout does).
- **Precision look.** While LB or RB is held, pad look runs at half speed — those buttons *are* place and
  mine, so "holding one" and "aiming carefully" are the same moment. Mouse look is untouched.

## Retuning the gamepad (needs real hardware — issue #201)

The mapping targets **Xbox / XInput on Windows**. Two places hold every tunable:

1. **`GamepadInputSource`** — the button table (`BtnA`…`BtnRb`, `DefaultButtonFor`), stick deadzone, and the
   look rates (`LookYawSpeed` / `LookPitchSpeed`, applied as `rate × Time.deltaTime` so the value lands in
   the same space as a mouse delta and the caller's sensitivity slider still scales it).
2. **`client/ProjectSettings/InputManager.asset`** — the joystick **axes**. The left stick already feeds the
   shared `Horizontal`/`Vertical` axes (so movement is free); this project adds `RightStickX` (axis 3),
   `RightStickY` (axis 4, inverted so up = look up), `DPadX` (axis 5), `DPadY` (axis 6, positive = up) and
   `Triggers` (axis 2 — the combined XInput trigger axis, LT positive / RT negative). Other pad families
   report different axis numbers — change them here (players can fix the *buttons* themselves via
   rebinding). If a real pad turns out to report d-pad up as negative, flip `invert` on `DPadY`; that is the
   whole fix, and the trigger option can simply stay off until someone confirms its number on that platform.

Since #1219 the dead zone and the pad look speeds are **player settings**, not constants — `Settings →
Controller` writes `PadDeadzone`, `PadLookX/Y`, `PadInvertY`, `PadGlyphs`, `PadVibration` (see *Rumble* below)
and `PadTriggersMinePlace`. Their defaults are exactly the
values the code used before they were settings, so an existing `client_settings.json` feels unchanged.

CI never compiles or runs the Unity client (`.github/workflows/ci.yml` is .NET-only), and it cannot drive a
controller, so the pad path is validated by a **local Unity build + manual on-device test**. The
Unity-free parts (inert-without-pad guarantee, mapping tables, key resolution, glyphs) have EditMode tests
in `client/Assets/Tests/EditMode/InputAbstractionEditModeTests.cs`.

### Rumble (#2746)

The legacy Input Manager has no motor API, and the Input System package is deliberately **not** added for it. The
rumble is three pieces:

- **`Client.Core/RumbleMixer`** (pure, headless-tested in `RumbleMixerTests`): every effect adds a pulse — a strength
  per motor (low = the heavy left motor, high = the light right one, 0..1) that fades linearly over its time; the
  motors run at the strongest pulse still going (max, never a sum); a frame in which rumble is not allowed returns zero
  and drops every pulse; trauma under `MinTrauma` (0.05 — the hot hull's per-frame shimmer) never rumbles. A rumble that
  **lasts** is no row of pulses: whoever makes it calls `Hold(low, high)` every frame, and it ends one frame after the last call.
- **`PadRumble`** (a component on the world root, built by `WorldRig`): steps the mixer once a frame on
  `Time.unscaledDeltaTime` and sends the levels when they change (1/64 steps). It rumbles only while `PadVibration` is
  on, `InputMap.ActiveDevice` is the pad, a pad is connected, the window has the focus, no menu holds the game
  (`MenuOpen`) and the player is not dead (`AwaitingRespawnConfirm`, health 0). The motors stop at once on focus loss,
  application pause, world teardown (`FxCamera.Reset` → `StopAll`, and the component's own destruction) and quit.
  Triggers, all the local player's own: the damage pulse (`HudUi`, next to `FxCamera.AddDamageTrauma`), the own shot
  or swing (`FxCamera.Kick`), camera trauma (`FxCamera.AddTrauma` — explosions, ship hits, hyperspace, a giant's stomp;
  the ordinary landing kick passes `rumble: false`), a landing at 60 % of the safe fall speed or more (a heavy thump
  when it hurts), and the own block breaking (`MiningFx`). In a dive through an atmosphere, in the landing film and in bad weather over a
  planet `AirRumble` holds the motors (`PadRumble.Hold`) and adds a soft push for each bump (`PadRumble.AirBump`, #4804). It is
  its own setting, independent of the camera-motion comfort switch.
- **The backend**: XInput's `XInputSetState` via P/Invoke (`xinput1_4.dll`, falling back to `xinput9_1_0.dll`; every
  pad slot; a missing library is remembered and every error swallowed), compiled only under
  `(UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL`. That covers Windows and the Windows build under
  Proton — Xbox pads and anything presenting itself as one (Steam Input, DS4Windows); a pad Windows only sees through
  DirectInput does not rumble. WebGL and the native Linux build have no backend: `PadRumble.Supported` is false and the
  settings row shows `ui.settings.pad_vibration_unsupported` instead of the hint. EditMode tests
  (`PadRumbleEditModeTests`) drive the component through `BackendOverrideForTest` and the focus / pad / setting seams.

## Menu navigation

`UiNavFocus` (`Scripts/UiNav.cs`) makes a menu pad-navigable: uGUI's `StandaloneInputModule` already turns
the stick/d-pad into directional nav and A/B into Submit/Cancel, so the only gap is that a mouse-built menu
has nothing selected — this component selects (and re-selects, self-healing) the first interactable control
while a pad is the active device, and is completely inert on keyboard/mouse. Wire it with `UiNav.Enable(root)`.

> **Put it on the CANVAS, not on the owning MonoBehaviour.** `UiKit.CreateCanvas` returns a **scene-root**
> GameObject that is never reparented, so a `UiNavFocus` sitting on the screen's owner sees none of its
> controls — it only walks its own subtree. That was #1198: `GameMenu` enabled UiNav on its own object while
> `CraftingTechShipUI` built the 11 tabs on a canvas of its own, so the entire in-game menu was unreachable by
> pad while the code claimed it "covers every tab".

Three rules the component enforces so it never does harm off-screen:

* **It respects `Canvas.enabled`.** Screens hide two ways — `gameObject.SetActive(false)` (which disables the
  component for you) and `canvas.enabled = false` (which does **not**: the GameObject stays active). Without
  the check a hidden screen keeps pulling the selection off whatever is really on screen.
* **It never auto-selects an `InputField`.** A focused field swallows the navigation axes, so a pad player
  dropped into one is stuck until the on-screen keyboard lands (#1211). Screens that called
  `ActivateInputField()` on open now skip that while a pad is the active device.
* **It restores the position of the last selection after a rebuild** instead of snapping back to control #1
  (the crafting pane rebuilds all three panels on every pick).

`UiNav.SetSuspended(root, true)` hands the sticks to a screen's 3D viewport and clears the selection — used by
the ship and face editors, where **Menu** (Start) swaps between panel and viewport focus. `AppShell` uses the same
switch to park the **main menu** while a shell modal on its own canvas ("What's new?", the update notice) is open
over it, re-applied every frame because a rebuilt menu comes back unsuspended (#2165). Those modals also sit at
`UiKit.ShellModalSortingOrder`, so a menu rebuilt behind them cannot draw or raycast over them (#2163). `WantsFocus`, `FocusTarget()`
and `NoteSelection()` are the seams `UiNavEditModeTests` checks, since CI has no pad.

Beyond claiming the selection, `UiNavFocus` supplies the three things a mouse pointer gives a menu for free
(2026-08-30 controller review, #1404–#1411) — all gated on `InputMap.ActiveDevice == Gamepad`, so
keyboard/mouse is untouched:

* **Selection chrome (#1410):** a cyan `Outline` on the selected control's `targetGraphic` and the hover blip
  on every move (`UiHover` is pointer-enter only, so the stick used to move the cursor in silence).
* **Scroll into view (#1407):** when the selection moves inside a vertical `ScrollRect`, the pane scrolls
  the minimum distance that brings the row inside the viewport (`UiNavFocus.ScrollDelta` is the pure part;
  applied through `verticalNormalizedPosition`, so content pivot/anchor conventions do not matter).
* **Stick scrolling:** the right stick (`InputMap.PadScrollY`, raw −1..1) and the d-pad — which
  `StandaloneInputModule` never reads, it only maps the left stick — scroll the pane around the selection, or
  the screen's first vertical `ScrollRect` when nothing is selected. That is what lets a pad read the credits
  / What's new / a story page at all: they hold nothing selectable, so directional navigation has no cursor
  to move and the pane never scrolled. The hint strip adds "RS scroll" while a pane overflows.
* **Hint strip (#1408):** a bottom-centre line "(A) choose · (B) back" (+ "type" on an `InputField`), built by
  `ComposeHint` through `InputMap.PadGlyph` so it follows the glyph set and pad rebinds; verbs are
  `ui.pad.*`. Screens add their own lines with `UiNav.AddHint(root, "ui.pad.tabs", PadButton.Lb, PadButton.Rb)`;
  the two editors pass `UiNav.Enable(root, padHints: false)` because they draw a hint line of their own.

Four traps the review found, so nobody builds them again:

* **A runtime-built `Selectable` has no `targetGraphic`** — Unity fills it only from the editor-side
  `Reset()`, and `DoStateTransition` returns while it is null. `UiKit.AddInput` now sets it (#1406); any
  hand-rolled Selectable must too, or it never shows focus.
* **`Navigation.Automatic` fails completely for concentric rects.** `Selectable.FindSelectable` scores a
  candidate by the vector from the current rect's *edge* to the candidate's *centre*; rects sharing a
  centre always score `dot ≤ 0`. Radial layouts need `Navigation.Explicit` (`HotbarActionUi.WireRing`, #1405).
* **Every text field goes through `UiKit.AddInput`.** The crafting search box was the one hand-built
  `InputField` and therefore had no `PadTextEntryBridge`: it swallowed the axes *and* made
  `TextFieldFocused()` read "typing", which switched off B and Start in `GameMenu` (#1404).
* **Scrollbars opt out of navigation** (`Navigation.Mode.None` in both `UiKit` builders, #1411); `UiNavFocus`
  also skips `Mode.None` controls when picking a focus target.
* **A stale HUD selection made every pop-up inert.** uGUI keeps the last mouse-clicked Button selected for
  ever (a wreck-claim or taming button on the HUD), and `UiNavFocus` used to treat ANY valid selection as
  "nothing to do" — so the slot-action pie opened with the stick driving an invisible HUD cursor.
  `StaleForeignSelection` now claims the selection unless it belongs to another screen that currently
  wants focus (the on-screen keyboard over a dialog); pop-ups additionally clear the selection on open.

The in-game menu steps its tab row with **LB / RB** (`CraftingTechShipUI.CycleTab`, #1409) — free while a
screen owns the input, like B doubling as crouch — and selects the new tab's button on rebuild.

Wired on: the main menu, the in-game (Tab/Start) menu **and all 11 of its tabs**, settings, the world picker,
vendor trade, the Codex (Wiki), the Arcade, credits, the feedback dialog, the respawn prompt, the slot-action
pie, the context-actions list, the landing-pad chooser (land map), the trade / dock prompts + trade panel, the
bandit demand, the planet map, the flight system chart (#1043), the blueprint tool, the beacon-label and
beam-pad modals, and the ship / face editors (#1198). Add the same one-liner after `UiKit.CreateCanvas` for any
new interactive screen (a `UiPanel` gets it from `EnsureCanvas` / `CreateCanvasNow` — see
[UI_PANELS.md](UI_PANELS.md)), and let **B** close it (see `WorldMap.Update` for the pattern). Still pointer-only: the
map *markers* (waypoint by click) and the finale duel's IMGUI choices.

### Menu verbs: `UiCancel` / `UiMenu`

Nine screens used to poll `KeyCode.JoystickButton1` / `JoystickButton7` raw, right next to their `Escape` /
`Tab` check — not rebindable, and a reader had to know that "1" means B. They now go through two actions (#1198):

| Action | Keyboard | Pad | Rebindable |
|---|---|---|---|
| `InputAction.UiCancel` | `Escape` | **B** | pad column only |
| `InputAction.UiMenu` | `Tab` | **Menu** (Unity: Start) | pad column only |

`InputMap.KeyboardLocked(action)` makes the keyboard column fixed and `UiSettings.KeyRow` renders those rows
with a disabled key button. Escape and Tab must not be bindable away: a player who did could end up inside a
modal with no key that leaves it.

**`AppShell` is the exception.** Its shell-level cancel accepts pad B in the *menu* phases only — in
`ShellPhase.InGame` B is crouch (`GamepadInputSource.CrouchHeld`), and ducking must never pop the quit dialog.
The in-game screens are safe because each gates its cancel on being open, and an open screen freezes player
control. Consequently the pause menu has **no pad button of its own** (every stock button is taken): the pad
reaches it through the **Pause menu** button on the Start screen's top strip (`CraftingTechShipUI` →
`AppShell.OpenPauseMenu()`), and while the dialog is up — the world held, B nobody's crouch — **B resumes**.
The dialog's canvas is `UiNav`-enabled like every other screen.

### Named pad buttons (`PadButton`)

For screens that need more of the pad than the rebindable action set covers, `InputMap.PadDown/PadHeld` take a
`PadButton` (`A`, `B`, `X`, `Y`, `Lb`, `Rb`, `Back`, `Start`, `L3`, `R3`), and `PadStickX/Y`, `PadLookX/Y` and
`PadDpadStep` expose the sticks and the repeat-gated d-pad **without** the mouse merged in. The XInput button
numbers stay in `GamepadInputSource` alone. The two editors use them today; the minigame host (#1218) is next.

### Editors on a pad

Both standalone editors are pointer-native tools, so they get a **focus toggle** rather than a cursor
emulation: **Menu** (Start) swaps between the side panels (UiNav) and the work surface, because one stick cannot walk
a list and steer a brush at the same time. **B** leaves the surface; from the panels it leaves the editor.

| | Ship editor (`ShipEditor`) | Pixel editor (`FaceEditor`) |
|---|---|---|
| Aim | centre reticle (`PickPoint()`) | cell cursor, stepped + repeat-gated |
| Left stick | fly | move the cursor |
| Right stick | look | — |
| A / X / Y | place / remove / turn brush | paint / erase / pick up colour |
| LB / RB | down / up | LB = fill's "whole colour" modifier |
| D-pad | step the palette | — |
| L3 | fly faster | — |

## Touch controls (tablet-web)

`TouchInputSource` (`Scripts/Input/`) + `TouchControlsUi` (`Scripts/TouchControlsUi.cs`) implement the touch
layer, added to `InputMap`'s combine exactly like the pad — no gameplay changes.

- **`TouchControlsUi`** builds the on-screen UI on its own overlay canvas, using uGUI pointer handlers
  (`TouchStick`, `TouchLookPad`, `TouchButton`) so the canvas scaler and multitouch routing are the
  EventSystem's job. It is created in `WorldRig` on `root` and builds **lazily on the first Update** (so the
  localizer is up — button labels are DE/EN via `ui.touch.*`). Shared controls: left virtual joystick,
  full-screen right look pad, hotbar ◄►, slot-actions "…" (#940), **ACT** (the context-actions list, #1042),
  **NEXT ▶** (VEGA continue, shown only while a line is up, #1041), menu (≡). Four per-context **clusters**
  swap with the control state: **on foot** (JUMP / MINE-hold / PLACE / USE / DOWN / CHAT / VIEW / MAP, plus
  contextual **ROTATE** while a rotatable block is held and **ATTACK** (tap = swing, hold = finale breach)
  while a weapon is held), **flight + EVA** (`Game.SpaceViewActive`: FIRE-hold / USE / VIEW / UP / DOWN,
  and at the helm LAND / SHIP / AUTO / MAP / **TARGET** which swap for **PLACE / DEPLOY** in EVA — `Game.InEva`;
  TARGET is registered for both the press and the hold, so a tap cycles and a long press clears, #2277),
  **over a planet** (`Game.Airborne`, `TouchControlsUi.Air.cs`: LAND / PADS / TARGET / VIEW / MAP / UP-hold / DOWN-hold / BOOST as a
  switch, #4794) and **speeder** (`Game.DrivenSpeeder != null`: BOOST-hold / JUMP / EXIT / FUEL). Discrete buttons map to
  `InputAction`s through a lookup the `TouchInputSource.ActionDown/ActionHeld` methods read, so
  rebind-consuming call sites work unchanged; everything without a button is one tap away behind ACT.
  Contextual buttons hide while their verb does not apply (probes on `PlayerController` / `FinaleView`), so
  a tablet never carries a dead target.
- **Inert on desktop / behaviour-preserving:** the UI is only built when touch is actually in use
  (`TouchControlsUi.ShouldShow()` = `Application.isMobilePlatform` OR a real touch has been seen —
  `Input.touchCount > 0` latches once), and `TouchInputSource` reads zero whenever the controls aren't
  `Visible`. `Input.touchSupported` is deliberately NOT consulted: it reports the OS/browser touch API
  (true on Windows ≥ 8 and in desktop Chrome without any touchscreen, #219). A desktop mouse rig never
  latches; touch laptops and iPad-Safari's desktop UA get the controls on the first tap.
- **Edges:** `TouchButton.DownThisFrame` is a frame-idempotent edge (like `GetKeyDown`) computed in an early
  `Update` (order −100), because a single action is polled at more than one call site per frame — a
  consume-on-read latch would let the first site eat the edge. All widget state clears on disable, so a
  button can't stay "held" across a cluster switch. The whole layer hides while a menu is open — and while a
  cutscene plays (`GameBootstrap.CutsceneActive`, #2461): its canvas (order 100) sat above every cinematic
  frame and its look pad swallowed the taps meant for the skip/continue buttons, which uGUI now receives directly.
- **Device glyphs:** `InputDeviceKind.Touch` is tracked; the HUD/flight text hints blank on touch (the
  on-screen buttons are self-labelling). Prompts that name a control read the button's label — USE, MAP, … — and
  **ACT** for a verb that only lives in the action list (#2502, see "`{key:Action}` tokens" above). Over a planet the same control has
  another name — `Interact` is LAND there, not USE — so a text asks `AirTouchLabels` (Client.Core) while that cluster is up.
- **Tap-vs-drag:** the shared EventSystem scales its `pixelDragThreshold` to ≈1 mm from `Screen.dpi` on
  touch devices (the 10 px mouse default misreads finger taps as drags in menus).
- **A finger is no mouse (#4489).** The client runs the legacy Input Manager, where `Input.simulateMouseWithTouches`
  is on by default: up to three fingers become mouse-button state (one finger = left, a second = right, a third =
  middle), and a browser adds its own emulated click after a tap. `DesktopInputSource` therefore reads every mouse
  input — buttons, look axes, wheel, and actions bound to a mouse button (`InputMap.IsMouseKey`) — through
  `DesktopInputSource.MouseCounts`, a frame-stable sample of `TouchMouseGuard` (`Client.Core/Input`): no mouse while a
  finger is on the screen, nor for 0.5 s after the last one left; the shell samples it every frame. Before, the thumb on
  the stick mined, the second finger placed (or ate the food in hand), and at the helm the laser fired and the second
  finger cleared the target lock. The simulation itself stays ON on purpose: the editors (face, texture, material,
  layer canvas, ship, structure), the map clicks, the minigames and slot dragging read `Input.GetMouseButton` directly
  and need the finger as a pointer. New gameplay code reads the mouse through `InputMap`, never directly.
- **Fingers are followed, not dragged (#4490).** uGUI drops every drag event while the cursor is locked
  (`PointerInputModule.ProcessDrag` returns on `CursorLockMode.Locked`, for touches too), and play locks the cursor
  every frame (`GameBootstrap.LateUpdate`). So the widgets take only their PRESS from uGUI (pointer-down/up still
  arrive) and follow the pressing finger's movement themselves: `TouchFingers` finds the finger in `Input.touches` by
  the pointer id (a uGUI touch pointer's id is the finger id), `TouchFingerTrack` (`Client.Core/Input`) keeps the
  press point, the tap threshold (the EventSystem's) and the per-frame delta. The stick follows its finger every frame;
  the look pad adds its finger's delta (a mouse in the Editor still uses `OnDrag`) and hands a tap on to VEGA / the HUD
  cards only when the finger never left the threshold. Widgets with a per-frame finger run at execution order −100,
  before gameplay reads them.
- **Drag from a button (#4491).** A `TouchButton` follows its finger too: once it is farther from its press point than
  `TouchFingerTrack.ButtonLookThresholdScale` (4) tap thresholds — about 4 mm, so a thumb that merely drifts while it
  holds MINE or JUMP does not steer — its movement goes to the look pad (`TouchLookPad.AddDelta`) while the button stays
  pressed. JUMP / MINE / PLACE / USE sit where the right thumb rests while it steers, and a drag that started on one
  used to press it and stop the view.
- **A tap on a hotbar slot (#4748).** The look pad lies over the whole HUD, so it hands the tap on: `HudUi.HotbarSlotAt`
  asks `HotbarLayout.SlotAt` (`Client.Core` — the numbers the hotbar is drawn from) which slot is under the finger,
  `HotbarTap` holds it for exactly one frame, and `InputMap.HotbarSlotDown` returns it like a number key (a spacewalk asks
  `TouchHotbarSlotDown`). Fingers only; nothing while the bar is hidden or the melody bar is open. The buttons around the
  bar keep off the slots (`TouchBarButtons`, see [UI_LAYOUT.md](UI_LAYOUT.md)).

## Text entry on a gamepad (#1211)

A pad could reach every screen but not a single text field: uGUI activates an `InputField` the moment it is
selected, and a focused field swallows the navigation axes — so a pad player who landed on one could neither
type nor leave. `OnScreenKeyboardUi` (`Scripts/OnScreenKeyboardUi.cs`) is the answer: a uGUI button grid on
its own canvas (`sortingOrder` 5000, `UiNav`-enabled), with the layout and every text edit in
`Client.Core/OnScreenKeyboardLayout.cs` so they are unit-tested headlessly.

- `UiKit.AddInput` attaches a `PadTextEntryBridge` to **every** field it builds (63 call sites), so no screen
  opts in. While a pad is the active device the bridge keeps the field deactivated every frame (one
  `ActivateInputField` arms a flag the field re-reads next Update), and **A on the field** opens the
  keyboard; the result is written back through `field.text`, so the field's own `onValueChanged` listeners
  fire exactly as they would after typing.
- `ChatUi.OpenInput` takes the same route, and **d-pad up** opens it (`InputAction.OpenChat`). Since #3264 the chat
  opens the keyboard with `dim: false` (no full-screen scrim) and docks its big history window above the keyboard's
  panel — `OnScreenKeyboardUi.PanelTop` (1920 × 1080 reference) converted by `ChatWindowLayout.OskTopInHud`; after a
  slash command the keyboard reopens for the next line, and B closes both.
- While the keyboard is up, `InputMap.ModalCapture` blanks `UiCancel`/`UiMenu` for every *other* screen, so
  one press of B closes exactly one thing; the keyboard itself reads the physical button through
  `InputMap.PadDown`. `UiKit.TextFieldFocused()` reports true, which is the gate the rest of the game
  already uses for "the player is typing".
- Layout: QWERTY + digits + `äöüß`, a symbol page (no `<`/`>` — a label has no rich-text neutralising pass),
  space / delete / done / cancel. Shift uppercases per character with the invariant culture so `ß` is left
  alone rather than becoming "SS" and quietly costing two characters of the limit.
- Native mobile keeps the OS keyboard and WebGL-touch keeps the browser prompt below; the keyboard is
  wanted only when `InputMap.ActiveDevice == Gamepad`.

## Text entry on touch

Native tablets (Android/iOS) need nothing — uGUI's `InputField` opens the OS soft keyboard by itself. The
gap is **WebGL on a touch device**: `TouchScreenKeyboard` is unsupported in the browser, so a tapped field
would be dead. `TouchTextEntry` (`Scripts/TouchTextEntry.cs`) + `client/Assets/Plugins/BbsTextPrompt.jslib`
fall back to the browser's `window.prompt()` (which opens the OS keyboard on every mobile browser):
`UiKit.AddInput` attaches the bridge to every themed input field (main-menu name/host/port/password,
settings, feedback), and `ChatUi.OpenInput` — also reachable via the touch CHAT button — prompts directly
and submits. Since #3264 it first opens the big chat window in the upper half (without its reveal animation) and
prompts one frame later, so the history shows behind the blocking prompt; after a slash command the window stays
open (CHAT again prompts for the next line, × closes it). On every other platform `TouchTextEntry.NeedsPrompt` is
false and nothing is even attached.

## Web / performance (P5)

- **Lite graphics default:** on a fresh install on a tablet or the WebGL build, `ClientSettings.Load` starts
  the quality `Preset` at `Low` (the scene is heavy: custom URP, SSAO, SMAA, PBR). Only on a genuine first
  run — a returning player keeps their choice.
- **Closing the page by mistake (#4794).** Ctrl+W, a swipe back or a slip on the × used to end a game without a word. `PageCloseGuard`
  tells the page when a player is in a world, and the page (`BbsPageClose.jslib`, `beforeunload`) then lets the browser ask first, in the
  browser's own words.
- **Browser gamepad:** the same `GamepadInputSource` runs under WebGL, but the browser Gamepad API's axis /
  button numbering can differ from native XInput; verifying it is a playtest item (issue #203). Players can
  already fix wrong *buttons* themselves via the pad rebinding UI; wrong *axes* need an `InputManager.asset`
  change (see "Retuning" above) — except the triggers, which a player can simply leave switched off.
