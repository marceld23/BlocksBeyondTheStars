// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// First-person controller: WASD + mouse look, jump, and left/right-click to mine/place.
    /// Mining and placing only *send intents* — the server validates and the world updates
    /// when the resulting <c>BlockChanged</c> message arrives.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class PlayerController : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;
        public PlayerAvatar Avatar;
        public GameMenu Menu;
        public WeaponFx Weapons;

        /// <summary>Infrared overlay for the upgraded binoculars (wired by <see cref="WorldRig"/>); handed to
        /// the optic when the player first raises it.</summary>
        public ThermalVision Thermal;

        public float MoveSpeed = 6f;
        public float JumpSpeed = 7f;
        public float Gravity = 20f;
        public float SafeFallSpeed = 14f; // impact speed you can land at unharmed (~5 blocks); faster hurts
        public float JetpackAccel = 26f;   // upward acceleration while the jetpack fires
        public float JetpackMaxRise = 6.5f; // cap on jetpack-driven rise speed

        /// <summary>How hard a full gale pushes a hovering (jetpacking) player downwind, in m/s (#900).
        /// Deliberately small: readable drift, never a loss of control.</summary>
        private const float WindDriftPerSecond = 3.2f;
        // Zero-g (above the atmosphere): float instead of fall — Jump rises, crouch sinks, else drift to a stop.
        public float SpaceFloatSpeed = 4f;
        public float SpaceFloatAccel = 14f;
        // #2276: above a PLANET's line, with no vertical control held, the suit sinks gently back toward the air instead
        // of hovering forever — a way down that needs no knowledge (a station's zero-g keeps hovering). Consts, not
        // serialized fields, so no scene can override them.
        private const float SpaceSinkSpeed = 1.5f;
        // #2276: after sinking back below the line ("re-entry") the suit's brake thrusters cap the fall until the first
        // landing — always below the safe landing speed, so the descent from a summit or a tower never hurts.
        private const float ReentryMaxFallSpeed = 10f;
        private bool _reentryBrake;      // armed at re-entry, cleared at the first landing (ground, water, ladder, wall, flight)
        private bool _wasAbovePlanet;    // last frame's Game.OnFootAbovePlanet, to see the re-entry edge
        // Swimming: in water the player drifts down slowly and holds Jump to rise / surface (no fast falls).
        public float SwimUpSpeed = 4f;     // rise speed while holding Jump underwater
        public float SwimSinkSpeed = 1.5f; // gentle idle sink toward the seabed
        public float SwimAccel = 12f;      // how fast vertical speed eases toward the swim target
        public float SwimSpeedMul = 0.62f; // horizontal movement is slower in water
        // #2134: the dense gas under a gas giant's gas sea — consts, not serialized fields, so no scene can override them.
        private const float DenseGasSinkSpeed = 3.5f; // idle, it pulls you down more than twice as fast as water
        private const float DenseGasRiseSpeed = 1.2f; // holding Jump only wins a slow climb
        private const float DenseGasSpeedMul = 0.4f;  // every stroke is heavy
        public float ClimbSpeed = 4f;      // up/down speed while on a ladder (Minecraft-style climbing, #126)
        public float MouseSensitivity = 2f;
        public bool InvertY = false;

        // --- Per-world gravity ---
        // The movement fields above are the BASELINE (1.0× gravity). These are the live values actually used by
        // Move()/ApplyGravityOnly(), recomputed from this world's WorldEnvironment.GravityFactor: lighter worlds
        // jump higher and walk faster, heavier worlds jump only ~1 block and walk slower. A ≥1-block jump is
        // always preserved, and jetpack net-thrust + safe fall distance stay constant so nothing breaks.
        private float _gFactor = 1f;           // last applied factor (only redo the maths when it moves)
        private float _effGravity = 20f;       // live gravity accel
        private float _effJumpSpeed = 7f;      // live jump impulse (sized to clear the target jump height)
        private float _effMoveSpeed = 6f;      // live walk speed
        private float _effJetpackAccel = 26f;  // live jetpack accel (net thrust kept constant vs gravity)
        private float _effSafeFallSpeed = 14f; // live fall-damage threshold (keeps ~constant fall distance)

        /// <summary>Comfort toggle (settings): head bob + FOV kick + impact shake. Off = steady camera.</summary>
        public bool CameraMotion = true;
        public bool ThirdPerson = false;

        /// <summary>#4027: where the third-person camera sits (settings; <see cref="ThirdPersonRig"/> holds the numbers).</summary>
        public ThirdPersonView ThirdPersonView = ThirdPersonView.High;
        public float Reach = 8f; // match the server's MaxReach (8) — a shorter client reach left a silent dead-band (B32)

        private const int HotbarSlots = 9;

        internal static readonly Vector3 FirstPersonEye = new Vector3(0f, 1.6f, 0f);

        // Crouch / sneak (hold Ctrl or C on the ground): shrink the capsule so you fit tight spaces, walk slower,
        // and — crucially — refuse to step off a ledge. That edge-stop lets you lean out over an edge and lay a
        // bridging block against the side of the block you stand on (Severin playtest #2: "I miss crouching from
        // Minecraft" / "I can't build forward beneath me to make a bridge").
        private const float StandHeight = 1.8f;
        private const float CrouchHeight = 1.2f;
        private const float CrouchSpeedMul = 0.4f;
        private const float SneakEdgeOverhang = 0.2f; // how far the centre may hang past an edge while sneaking before the stop fires (#1309, #1486)
        private static readonly Vector3 CrouchEye = new Vector3(0f, 1.0f, 0f);
        private bool _crouched;
        private float _crouchT; // 0 = standing, 1 = fully crouched (eases the camera; the collider snaps)

        // Creative flight (#836). Only offered when the SERVER says this world allows it (GameBootstrap.CanFly:
        // Creative/Sandbox worlds, or the /fly cheat) — the client never grants itself flight.
        //
        // Double-tapping jump toggles it, because that is the gesture every Minecraft player already has in
        // their fingers, and the command it replaces (/fly) was so undiscoverable that a tester asked for the
        // feature in capitals while sitting in a Creative world that technically had it.
        private const float FlySpeed = 9f;          // vertical blocks/s while holding jump / crouch
        private const float FlyHorizontalMul = 1.8f; // flying is a way to COVER ground, so it outruns walking
        private const float FlyDoubleTapWindow = 0.35f;
        private bool _flying;
        private float _lastJumpTapTime = -1f;

        /// <summary>Other players (wired by WorldRig) — the quick "is somebody sitting there?" look (#2122).</summary>
        public RemotePlayers Remotes;

        private CharacterController _controller;

        /// <summary>The body's capsule, for the capture pose search (<see cref="PlayerCapture"/>).</summary>
        internal CharacterController Body => _controller;

        private PlayerCapture _capture;

        /// <summary>The screenshot/clip pose search (tooling) — created on first use.</summary>
        public PlayerCapture Capture
        {
            get
            {
                if (_capture == null)
                {
                    _capture = gameObject.AddComponent<PlayerCapture>();
                    _capture.Player = this;
                }

                return _capture;
            }
        }

        /// <summary>Speeder and boat driving (#1215) — a sibling component created in <see cref="Awake"/>.</summary>
        private PlayerVehicleDrive _vehicles;

        /// <summary>The monorail moving frame (#2113) — a sibling component created in <see cref="Awake"/>.</summary>
        private PlayerTrainRider _train;

        /// <summary>A parked speeder of ours is within stow range (StowVehicle applies).</summary>
        public bool NearOwnParkedSpeeder => _vehicles.NearOwnParkedSpeeder;

        /// <summary>Standing at the own landed ship's cockpit or console with a deployed vehicle out on this world
        /// (RecallVehicle applies, #1661). Never aboard the floating interior — the ship is not landed there.</summary>
        public bool CanRecallVehicle => _vehicles.CanRecallVehicle;

        /// <summary>How many of our own vehicles stand parked (not driven) on this world.</summary>
        public int OwnParkedVehicleCount => _vehicles.OwnParkedVehicleCount;

        /// <summary>The on-foot board reach E boards an own parked vehicle within — the HUD's "Board (E)" prompt reads it (#2926).</summary>
        public float SpeederBoardRange => _vehicles.SpeederBoardRange;

        private float _pitch;

        private float _verticalVelocity;

        /// <summary>The body's vertical speed, for the vehicle and train components (they zero it when they take the body).</summary>
        internal float VerticalVelocity { get => _verticalVelocity; set => _verticalVelocity = value; }

        private float _moveSendTimer;
        private bool _spawned;
        private Vector3 _spawnPos;
        private bool _settling;
        private float _settleTimer; // how long we've been frozen at spawn waiting for the floor to stream
        private bool _worldRevealed; // settle: has the loading overlay been dismissed for this spawn yet
        private bool _awaitingFloor;   // released on the grace timer with no floor yet — hover instead of falling
        private bool _snapOntoFloor;   // this settle came from a server snap onto a floor cell (respawn / beam / landing)

        /// <summary>How far below a server snap the ground may be before it counts as "the floor under us":
        /// the ray starts 0.5 m up, so this allows the pad itself plus a one-block step down. A collider
        /// further down (the room under a one-block slab, in a chunk that had already meshed) used to
        /// release the settle freeze, and the player fell through the slab whose own chunk had not
        /// streamed yet — Lyxette's beam pad on a thin second-floor ceiling (#1276). The settle freeze's
        /// other limits live with this one in <see cref="SpawnSettleGate"/>.</summary>
        private const float SnapFloorMaxDrop = SpawnSettleGate.SnapFloorMaxDrop;
        private float _awaitFloorTimer;

        /// <summary>Whether the client actually holds the chunk under <paramref name="feet"/> — false while it
        /// is still streaming, in which case "air below" means "unknown", not "open" (#1449). Since #1529 a
        /// streamed chunk may still carry an un-cooked collider, so the chunk must also have its collision
        /// cooked (#1583): a collider metres further down answering the ray is not this chunk's floor.</summary>
        private bool FootingKnown(Vector3 feet)
            => Game?.World == null
               || (Game.World.TryGetBlock(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y - 0.05f), Mathf.FloorToInt(feet.z), out _)
                   && Game.ChunkColliderReadyAt(new Vector3(feet.x, feet.y - 0.05f, feet.z)));

        /// <summary>Upper bound on hovering while waiting for a floor that never arrives (#773). Only reached
        /// when the spawn chunk truly never streams; the server's void rescue then takes over as before.</summary>
        private const float AwaitFloorMaxSeconds = 30f;
        private bool _wasGrounded = true;

        private int _lastWorldEpoch;

        /// <summary>#1998: a push from a stomp or a sandworm strike (horizontal, blocks/s), easing off.</summary>
        private Vector3 _knock;

        /// <summary>#1998: every environment raycast of the player (ground snap, spawn search, headroom, camera boom)
        /// ignores the giants' colliders — they block the capsule, but nobody should "stand" on a foot or snap onto a leg.</summary>
        internal static int WorldRayMask => ~(1 << CreatureView.GiantLayer);

        /// <summary>#1998: shakes the camera (0..1), e.g. a giant's footfall or a sandworm breaching nearby. Since #2152 it
        /// adds trauma to <see cref="FxCamera"/> (trauma² rotational shake); the Camera-motion comfort setting and the
        /// Screen-shake slider still scale it away.</summary>
        public void AddCameraShake(float amount) => FxCamera.AddTrauma(Mathf.Clamp01(amount) * 0.85f);

        /// <summary>#1998: knocks the player away (a stomp, a strike): an upward pop plus a horizontal push that eases off.</summary>
        public void ApplyKnock(Vector3 impulse)
        {
            _knock = new Vector3(impulse.x, 0f, impulse.z);
            if (impulse.y > 0f)
            {
                _verticalVelocity = Mathf.Max(_verticalVelocity, impulse.y);
                _grav.Knocked(); // #4918: no longer the way of the own jump
            }
        }

        private bool _moving;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _vehicles = gameObject.AddComponent<PlayerVehicleDrive>();
            _vehicles.Player = this;
            _train = gameObject.AddComponent<PlayerTrainRider>();
            _train.Player = this;
            _glide = new PlayerGlide(this);
            _grav = new PlayerGravBoots(this);
            _standIn = new PlayerStandIn(this);
        }

        private void Start()
        {
            // First-person viewmodel lives on the camera (shown when the avatar is hidden).
            if (Camera != null)
            {
                _viewmodel = Camera.gameObject.AddComponent<Viewmodel>();
                _viewmodel.Game = Game;
                _viewmodel.Body = transform; // #4132: the bob is measured in the frame that carries the body
                _baseFov = Camera.fieldOfView; // WorldRig applied the settings value (#1589) before this runs
                _viewmodel.SetReferenceFov(_baseFov);
            }

            ApplyCameraMode();
        }

        private void Update()
        {
            RefreshLiquidKeys(); // #2106: cheap (a reference compare) once the content is known
            RecomputeGravity(); // keep the live movement constants in step with this world's gravity factor
            UpdateRopeFrame(); // #2321: the rope's line, poses and the states it cannot survive — before any early return

            // #2291: our own cloak, seen in third person — the figure turns to shimmering glass (a no-op unless it flips).
            Avatar?.SetStealthShimmer(Game != null && Game.Stealthed);

            TakeServerSnaps(); // travel, the first spawn, a respawn, a set-down off a train
            TickRest(); // #2823: before any early return — a snap above, the flight view or a cutscene ends the rest

            // #4794: over a planet the ship owns the frame; it stands before the holds below, so no change of world stops it.
            if (Game != null && Game.Views.AirFlight is { } air && air.RunFrame())
            {
                return;
            }

            if (!_spawned && Game != null) // the server has not told us where we are yet
            {
                HoldBeforeSpawn();
                return;
            }

            if (_settling && Game != null && HoldSettle()) // the settle freeze after a snap
            {
                return;
            }

            // #3373: seated, in bed, at the helm, driving or behind a menu the movement step below never runs — rest here.
            RestStaminaOutsideMove();

            if (ViewOwnsFrame()) // the flight view or the death screen
            {
                return;
            }

            SyncWagonIntoPhysics(); // before anything below moves us, the menu branch (the cab panel) included

            if (ControlModeOwnsFrame()) // a menu, the speeder, a train seat or its interact, a chair, a bed
            {
                return;
            }

            // Just stepped out of a speeder → restore the on-foot camera + viewmodel.
            _vehicles.FinishDismount();

            if (TryVehicleKeys()) // board, pack up or recall a vehicle
            {
                return;
            }

            OnFootViewKeys();
            RefreshHeldItem();
            OnFootHandKeys();
            OnFootToggleKeys();
            OnFootFrame();
        }

        /// <summary>#2129: aboard a train the body is a child of the moving wagon. Physics.autoSyncTransforms is off in this
        /// project, so CharacterController.Move starts from the last SIMULATED position and would throw away the wagon's motion
        /// since the last physics step — the rider drifted to the rear and fell out. TrainView runs earlier in the frame, so
        /// the wagons are already posed.</summary>
        private void SyncWagonIntoPhysics()
        {
            if (_train.Frame != null)
            {
                Physics.SyncTransforms();
            }
        }

        /// <summary>The server's snaps, read once a frame before anything else moves the body: a travel re-runs the spawn
        /// snap, the first spawn and a respawn start the settle freeze, and a set-down off a train moves the body plainly.</summary>
        private void TakeServerSnaps()
        {
            // On travel the world is rebuilt at a new location: re-run the spawn snap there.
            if (Game != null && Game.WorldEpoch != _lastWorldEpoch)
            {
                _lastWorldEpoch = Game.WorldEpoch;
                _spawned = false;
                _settling = false;
                _awaitingFloor = false;
                ForgetGround(); // #4911: no rescue goes back to a place of the world before
            }

            if (TakeAirArrival())
            {
                return;
            }

            // Snap to the server's authoritative spawn once it is known, then take over.
            if (!_spawned && Game != null && Game.ServerSpawn.HasValue)
            {
                _spawnPos = Game.ServerSpawn.Value;
                SnapTo(_spawnPos);
                ResetStamina(); // #3373: a fresh body in a new world
                _spawned = true;
                _settling = true; // hold at spawn until the ground/ship chunk streams in
                _settleTimer = 0f;
                _worldRevealed = false;
                _awaitingFloor = false; // the freeze owns us again; the release below re-decides
                _snapOntoFloor = false; // a world spawn may sit a little above the terrain — any ground below counts
            }

            // On death the server respawns us at the ship's heal-tank — teleport the body there.
            if (Game != null && Game.RespawnTarget.HasValue)
            {
                _spawnPos = Game.RespawnTarget.Value;
                SnapTo(_spawnPos);
                ResetStamina(); // #3373: a fresh body after a respawn
                Game.RespawnTarget = null;
                _spawned = true; // a server snap is an authoritative position — never wait for ServerSpawn past it
                _settling = true; // hold at the heal-tank until its chunk is streamed
                _settleTimer = 0f;
                _worldRevealed = false;
                _awaitingFloor = false;
                _snapOntoFloor = true; // heal-tank / beam pad / landing: the feet are ON a floor cell (#1276)
            }

            // #3458: set down off a train — moved there plainly, never held in the settle freeze ("Stabilisiere
            // Position": the surroundings are streamed); a walk-off keeps its own spot when the server's agrees.
            if (Game != null && Game.TrainExitTarget.HasValue)
            {
                var exitAt = Game.TrainExitTarget.Value;
                Game.TrainExitTarget = null;
                if (_train.ConsumeExitSnap(exitAt))
                {
                    SnapTo(exitAt);
                }
            }
        }

        /// <summary>
        /// Until the server has told us where we are, the controller must not exist as far as the simulation is concerned:
        /// the scene-default transform sits near the world origin, and letting gravity + SendMovement run from there
        /// streamed that bogus position to the server at 10 Hz — which trusted it, overwrote the freshly computed ship
        /// spawn, and left new players entombed in the origin column for the void rescue to dig into a random cave (#865,
        /// the root cause of #834).
        /// </summary>
        private void HoldBeforeSpawn()
        {
            UpdateJetpack(false);
            UpdateGlide(false);
        }

        /// <summary>
        /// The settle freeze: holds the player frozen at the spawn (no gravity, no control, no movement sent) until the
        /// floor chunk's collider has actually streamed in below them and the view has settled — then reveals the world
        /// and releases (the rules: <see cref="SpawnSettleGate"/>). Reacting only after a fall let a far teleport (boarding
        /// a station, travel) drop through while chunks loaded. Releasing on the grace alone used to hand the player
        /// straight into free fall through terrain that had not streamed yet (#773), so gravity is held off separately
        /// until a floor exists: the veil lifts on time, the player just doesn't fall. True while the body stays frozen
        /// (the caller ends the frame), false on the frame the freeze lets go.
        /// </summary>
        private bool HoldSettle()
        {
            // The settle freeze was the one early-return that skipped this: jetpack-thrusting onto a
            // beam pad froze the player with the jetpack still "on" server-side, draining suit energy
            // the whole wait (#413 N3).
            UpdateJetpack(false);
            UpdateGlide(false); // #2296: a teleport folds the wing too
            transform.position = _spawnPos;
            _verticalVelocity = 0f;

            // While the "Du bist gestorben" prompt is up, stay frozen at the heal-tank and do NOT reveal
            // the world yet — the player only "appears" in the ship once they click Weiter. Freeze the
            // settle timer too so the void-rescue grace doesn't fire the instant they confirm.
            bool awaitingConfirm = Game.AwaitingRespawnConfirm;
            _settleTimer = SpawnSettleGate.Advance(_settleTimer, Time.deltaTime, awaitingConfirm);

            // Publish the spawn position NOW (before the settling return below) so the world's seam-aware
            // chunk placement (GameBootstrap.SceneX uses PlayerPosition) renders the chunks AROUND the spawn
            // and the ground-check raycast lines up with their colliders. Without this, a spawn far from X=0
            // (e.g. a landing pad near the longitude-wrap seam) left PlayerPosition stale at the origin, so
            // chunks rendered far away ("only sky") and the raycast missed the ground → frozen at spawn.
            Game.PlayerPosition = transform.position;

            // Solid ground loaded below the spawn? (the chunk's MeshCollider exists) — after a server snap onto a floor
            // cell it has to be THAT floor (#1276, #1449).
            bool groundBelow = Physics.Raycast(_spawnPos + Vector3.up * 0.5f, Vector3.down, out var gHit, 10f, WorldRayMask)
                               && gHit.collider != _controller
                               && SnapFloorCounts(gHit.distance);

            // The view has settled (#390), or a snap inside an already-revealed world only waits a short quiet window
            // (#1462); "Stabilising…" shows once the freeze lasts longer than a blink.
            bool viewSettled = SpawnSettleGate.ViewSettled(Game.TimeSinceLastChunk, Game.PendingMeshCount);
            var gate = SpawnSettleGate.Decide(groundBelow, viewSettled, _snapOntoFloor, Game.WorldReady, awaitingConfirm,
                _settleTimer);
            Game.SettlingHint = gate.ShowHint;
            if (gate.Release)
            {
                if (!_worldRevealed)
                {
                    _worldRevealed = true;
                    Game.NotifyWorldReady();
                }

                _awaitingFloor = !groundBelow;
                _awaitFloorTimer = 0f;
                _settling = false;
                _settleTimer = 0f;
                Game.SettlingHint = false;
            }
            else
            {
                return true; // stay frozen behind the veil (no fall) until the ground chunk streams in
            }

            return false;
        }

        /// <summary>Whether a ground hit <paramref name="hitDistance"/> below the settle ray's start is the floor under the
        /// spawn (<see cref="SpawnSettleGate.FloorHit"/>); a step down asks the streamed chunk under the feet.</summary>
        private bool SnapFloorCounts(float hitDistance)
        {
            var hit = SpawnSettleGate.FloorHit(_snapOntoFloor, hitDistance);
            return hit == SnapFloorHit.Counts || (hit == SnapFloorHit.NeedsFooting && FootingKnown(_spawnPos));
        }

        /// <summary>The flight view and the death screen own the whole frame: true when one of them did (the caller ends
        /// the frame), false when the body is on the ground.</summary>
        private bool ViewOwnsFrame()
        {
            // The space view owns the camera and freezes on-foot control entirely.
            if (Game != null && Game.SpaceViewActive)
            {
                UpdateJetpack(false);
                UpdateGlide(false);
                // Entering space skips the per-frame UpdateLamp() below, so the suit headlamp's
                // shader global would otherwise stay lit. Turn it off once on the way in.
                if (_lampOn)
                {
                    _lampOn = false;
                    UpdateLamp();
                }
                return true;
            }

            // #3369: the deferred respawn choice (#462). The server has not moved the body yet, so no snap started the settle
            // freeze above — and the on-foot frame below ran under the death screen: the mouse turned the camera on its way to
            // the buttons, and every click on them mined or built at the crosshair. The body holds still until the pick.
            if (Game != null && Game.AwaitingRespawnConfirm)
            {
                _sprint.Stop(); // #3374: no run (nor its wider view) held through the death screen
                HoldForDeathScreen();
                return true;
            }

            return false;
        }

        /// <summary>The modes that freeze on-foot control, first match wins: a panel, the chat or a cinematic; the speeder; a
        /// train seat (or a train interact); a chair; a bed. True when one of them owned the frame (the caller ends it); a
        /// rider standing in a wagon falls through to the on-foot code (false).</summary>
        private bool ControlModeOwnsFrame()
        {
            if (Game != null && ControlFrozenByUi)
            {
                HoldBehindPanel();
                return true;
            }

            // Driving a hover speeder takes over movement + camera entirely (arcade hover, car-style).
            if (Game != null && !string.IsNullOrEmpty(Game.InSpeeder))
            {
                DriveSpeederFrame();
                return true;
            }

            if (StepTrain() == TrainStep.Consumed)
            {
                return true;
            }

            // Sitting on a chair (#806): control frozen, look free. Stand with E/jump/crouch/movement —
            // or when the chair vanishes under us (mined, reshaped, chunk unloaded).
            if (_seatCell is { } seat)
            {
                SeatFrame(seat);
                return true;
            }

            // Lying in a bed (#2823): control frozen, look free. Up again with E/jump/crouch/movement — the same keys and
            // sticks that stand you up from a chair; TickRest gets you up when the bed vanishes or anything else takes over.
            if (_restCell is { } bed)
            {
                BedFrame(bed);
                return true;
            }

            return false;
        }

        /// <summary>A panel, the chat, a cinematic, a cutscene or the on-screen keyboard freezes on-foot control this frame
        /// (<see cref="ControlFreeze"/>). Callers check <c>Game</c> first.</summary>
        internal bool ControlFrozenByUi
            => ControlFreeze.Frozen(Game.MenuOpen, Game.ChatTyping, Game.CinematicCameraActive, GameBootstrap.CutsceneActive,
                OnScreenKeyboardUi.IsOpen);

        /// <summary>
        /// Control is frozen (<see cref="ControlFrozenByUi"/>): don't steer/interact, just settle by gravity — unless
        /// we're driving a speeder: on-foot gravity would drag the player out of hover under the menu
        /// and yank them back up on close (#413 N4). Hold the hover position instead. A running camera
        /// cinematic (#760) freezes control the same way — and by skipping the per-frame eye-pose
        /// re-assert below, it leaves the camera to the cinematic's LateUpdate.
        /// </summary>
        private void HoldBehindPanel()
        {
            // The jetpack stops (it drains energy server-side). The glider costs nothing, so a wing open when the
            // panel came up stays open and ApplyGravityOnly keeps its slow sink (#2296) — a plunge at full gravity
            // behind a menu would be a fall the player never chose.
            UpdateJetpack(false);
            // #3509: an observer (the invisible admin mode with its panel open) hovers — its controller is off for the
            // noclip flight, and gravity has nothing to move.
            if (!Game.InVehicle && _seatCell is null && _restCell is null && !Game.Spectating)
            {
                StepGiantRide(); // #3467: a giant's back keeps carrying you while the inventory is open
                ApplyGravityOnly(); // seated: the controller is disabled and the chair holds us anyway; resting: we stand still
            }

            // Keep the position stream flowing (position simply frozen): behind an open panel this is
            // the client's ONLY payload, and the server drops sessions silent for 90 s (#964) — browsing
            // the crafting menu or painting an avatar must not read as a dead client (#1008).
            SendMovement();
            UpdateLamp(); // #3154: a cinematic taking the camera darkens the lamp (it would light the shot from the lens)
        }

        /// <summary>Driving a hover speeder: the vehicle component moves the body, the pose is published without a fall.</summary>
        private void DriveSpeederFrame()
        {
            UpdateJetpack(false);
            UpdateGlide(false);
            EndClimb();
            _sprint.Stop(); // #3374: the speeder's own boost reads Shift while driving
            _vehicles.DriveSpeeder();
            SendMovement();
            UpdateLamp(); // #3229: a cinematic or a dropped lamp still darkens it while driving
            Game.PlayerPosition = transform.position;
            Game.PlayerYaw = transform.eulerAngles.y;
            Game.PlayerVerticalVelocity = 0f;
        }

        /// <summary>What the train frame did with this frame (<see cref="StepTrain"/>).</summary>
        private enum TrainStep
        {
            /// <summary>Not aboard a train: the frame goes on.</summary>
            NotAboard,

            /// <summary>Standing in a wagon: the on-foot code below runs aboard it.</summary>
            OnFoot,

            /// <summary>Seated, or a train interact took the press: the frame ends here.</summary>
            Consumed,
        }

        /// <summary>
        /// #2113: aboard a train the wagon is the reference frame — the body is parented to it, so its motion carries
        /// us; a seated rider is parked on the seat, a standing one walks on with the ordinary on-foot code below.
        /// </summary>
        private TrainStep StepTrain()
        {
            if (_train.UpdateTrainFrame())
            {
                UpdateJetpack(false);
                UpdateGlide(false);
                EndClimb(); // no wall climbing aboard a moving wagon
                if (Game.TrainSeat >= 0)
                {
                    HoldTrainSeatView(); // #3471/#3473/#3475: turned across the aisle or lying in a berth, the avatar on the seat
                    bool wantsUp = InputMap.JumpDown() || InputMap.DescendHeld() || InputMap.Down(InputAction.Interact)
                        || Mathf.Abs(InputMap.MoveX()) > 0.3f || Mathf.Abs(InputMap.MoveY()) > 0.3f;
                    if (InputMap.Down(InputAction.SpeederExit))
                    {
                        _train.RequestExit(); // #3458: the server finds a standing spot outside the door
                    }
                    else if (wantsUp && RailRules.TryParseFrame(Game.InTrain, out string sitTrain, out int sitWagon))
                    {
                        Game.Network?.SendEnterTrain(sitTrain, sitWagon, -1); // stand up in the same wagon
                    }

                    SendMovement();
                    Game.PlayerPosition = transform.position;
                    Game.PlayerYaw = transform.eulerAngles.y;
                    Game.PlayerVerticalVelocity = 0f;
                    return TrainStep.Consumed;
                }

                if (InputMap.Down(InputAction.SpeederExit))
                {
                    _trainExitFrame = Time.frameCount; // #4302: this press is not also a swing or a shot (OnFootHandKeys)
                    if (!_train.TryJumpOffMoving(transform.eulerAngles.y, _pitch)) // #3459: off a moving train, a jump
                    {
                        _train.RequestExit(); // #3458: the server finds a standing spot outside the door
                    }
                }
                else if (InputMap.Down(InputAction.Interact) && !PersonAimed() && _train.TrainInteract()) // #3474: talk wins
                {
                    return TrainStep.Consumed;
                }
                else
                {
                    _train.StepDoorExit(); // #3458: walking into the door of a halted train steps out
                }

                return TrainStep.OnFoot;
            }

            return TrainStep.NotAboard;
        }

        /// <summary>Sitting on a chair (#806): the look is free, the body stays on the seat until the player stands up or
        /// the chair goes.</summary>
        private void SeatFrame(Vector3Int seat)
        {
            UpdateJetpack(false);
            UpdateGlide(false);
            EndClimb();
            LookAround();
            if (Camera != null && !ThirdPerson)
            {
                Camera.transform.localPosition = Vector3.Lerp(Camera.transform.localPosition, SeatedEye, Time.deltaTime * 8f);
            }

            ApplySeatedAvatarDrop(); // #3475: the own avatar sits on the seat in the third-person view
            bool chairGone = Game?.World == null
                || Game.Health <= 0f // dying stands you up so the respawn teleport gets a live controller
                || Game.SeatRejections != _seatRejectionsSeen // #2122: the server says somebody sits there (toast shown)
                || !FurnitureShapes.IsSeat(ShapeCode.ShapeOf(SeatDescriptorAt(seat))); // #4343: or the ship's hull cell
            bool wantsUp = Time.frameCount != _satFrame
                && (InputMap.JumpDown() || InputMap.DescendHeld() || InputMap.Down(InputAction.Interact)
                    || Mathf.Abs(InputMap.MoveX()) > 0.3f || Mathf.Abs(InputMap.MoveY()) > 0.3f);
            if (chairGone || wantsUp)
            {
                StandUp();
            }

            SendMovement();
            Game.PlayerPosition = transform.position;
            Game.PlayerYaw = transform.eulerAngles.y;
            Game.PlayerVerticalVelocity = 0f;
        }

        /// <summary>Lying in a bed (#2823): the look is free, the body stays down until the player gets up.</summary>
        private void BedFrame(Vector3Int bed)
        {
            UpdateJetpack(false);
            UpdateGlide(false);
            EndClimb();
            LookAround();
            HoldRestView(bed);
            if (RestWantsUp())
            {
                GetUp(instant: false);
            }

            SendMovement(); // the position stays where we stood: only the keep-alive (#964)
            Game.PlayerPosition = transform.position;
            Game.PlayerYaw = transform.eulerAngles.y;
            Game.PlayerVerticalVelocity = 0f;
        }

        /// <summary>On foot: board a speeder you own that you're standing next to (E), or pack one up (X). Checked before
        /// the generic E interact so boarding the speeder beside you wins. True when a press boarded, stowed or recalled
        /// (the caller ends the frame).</summary>
        private bool TryVehicleKeys()
        {
            if (InputMap.Down(InputAction.Interact) && _vehicles.TryBoardNearbySpeeder())
            {
                return true;
            }

            if (InputMap.Down(InputAction.Interact) && _train.TryBoardNearbyTrain()) // #2113
            {
                return true;
            }

            _train.StepAboardTrain(); // #2129: walking or jumping into a wagon boards it too

            if (InputMap.Down(InputAction.StowVehicle) && (TryConnectLamps() || _vehicles.TryStowNearbySpeeder())) // #4587: at a light switch
            {
                return true;
            }

            // Same key at the own cockpit/console: ask the ship for a vehicle left out on this world (#1661).
            if (InputMap.Down(InputAction.RecallVehicle) && _vehicles.TryRecallVehiclesAtConsole())
            {
                return true;
            }

            return false;
        }

        // #4301: this frame's repair press turned the held block instead (R is both keys by default); set by
        // OnFootViewKeys, read by OnFootToggleKeys in the same frame.
        private bool _repairPressRotated;

        // #4302: the frame the train exit was asked for, and the latch that keeps that F press from swinging or firing.
        private int _trainExitFrame = -1;
        private bool _trainExitHoldsFire;

        /// <summary>
        /// The on-foot keys read before the held item is refreshed: the ping, the camera view and the shape orientation.
        /// <para>The orientation key walks the orientations in the order a builder actually wants them: first the four
        /// QUARTER TURNS about the current up-face (turning a staircase to face another way — what a player asked for: "Ich
        /// will das Treppen in verschiedenen Winkeln platzierbar sind"), then on to the next up-face, and finally back to
        /// Auto. Shift+R walks the same cycle backwards (#863) — one overshoot no longer costs a full lap through 24
        /// states.</para>
        /// <para>Yaw used to be taken solely from where the player was looking, so getting the turn you wanted meant
        /// standing in a particular direction — which does not work when you are building into a corner. The shape
        /// descriptor has always stored yaw × up-face (24 orientations); this just hands the player the controls.
        /// Furniture (bed/campfire/rug/pot) cycles too, but yaw-only: the server pins its up-face to +Y so sit/heal/warmth
        /// keep working — the cycle mirrors that instead of promising a tip that the place would ignore. The ladder gets
        /// its own five-state cycle (#909): the four walls it can hug plus free-standing, because quarter turns of its
        /// square plate are four identical states.</para>
        /// </summary>
        private void OnFootViewKeys()
        {
            // "Look here!" ping (#1217): a transient marker at the crosshair for allies + crew. The server
            // owns TTL + rate limit, so mashing the key stays harmless.
            if (InputMap.Down(InputAction.PingMarker))
            {
                PingAtCrosshair();
            }

            // #2568: not while the same key is the held push-to-talk key (a rebind onto it) — talking must not flip the view.
            if (InputMap.Down(InputAction.ToggleThirdPerson) && !VoiceChat.TalkKeyClaims(InputAction.ToggleThirdPerson))
            {
                ThirdPerson = !ThirdPerson;
                ApplyCameraMode();
            }

            // Rotate the held building shape's placement orientation (the cycle is described above). One press, one
            // action (#4301): where a repair applies (own cockpit/console, a wreck) the shared R repairs and the block
            // keeps its orientation; elsewhere a rotatable block turns and the repair branch stays silent.
            _repairPressRotated = false;
            if (InputMap.Down(InputAction.RotateShape))
            {
                string held = Game != null ? Game.ItemInSlot(Game.SelectedHotbarSlot) : null;
                bool rotatable = HeldOrientable(held, out var heldCycle);
                bool repairDown = InputMap.Down(InputAction.RepairWreck);
                var press = RotateOrRepairKey.Resolve(true, repairDown, rotatable, CanRepairOwnShip || NearWreck);
                _repairPressRotated = repairDown && !press.Repair;
                if (press.Rotate)
                {
                    bool backwards = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    StepPlaceOrientation(backwards, heldCycle);
                    Game.ShowMessage(string.Format(
                        Game.Localizer?.Get("hud.shape.orient") ?? "Shape orientation: {0}",
                        OrientationLabel(heldCycle)));
                }
            }
        }

        /// <summary>The on-foot keys that use the hand: the swing (a carried block is thrown instead), loot, feed or carry,
        /// and deposit.</summary>
        private void OnFootHandKeys()
        {
            // #4302: the F that left the train (or jumped off it) is not also a swing, a throw or a shot — held until the
            // key comes up, because the bow shoots on the release and the beam fires while held.
            _trainExitHoldsFire = TrainExitFireLatch.Hold(_trainExitHoldsFire, _trainExitFrame == Time.frameCount,
                InputMap.Down(InputAction.PrimaryFire), InputMap.Held(InputAction.PrimaryFire));

            // #3766: a carried block is thrown instead. #4183: a draw weapon shoots on the release (PlayerController.Bow.cs).
            // #4302: the latch is asked before WeaponSwingReady, which arms the weapon's cooldown — the press that left
            // the train must not hold the next real swing back.
            if (!CarryTick() && !_trainExitHoldsFire && InputMap.Down(InputAction.PrimaryFire) && !HoldingDrawWeapon() && WeaponSwingReady())
            {
                if (!OverThere) // #3906: no swing over there — the server refuses the hit
                {
                    TriggerSwing(); // first: the gloves pick the punching hand the effect starts at (#2278)
                    AttackNearestEnemy();
                }
            }

            if (InputMap.Down(InputAction.LootContainer))
            {
                LootNearestContainer();
            }

            // #2018: Feed — one piece of the held food flies to the begging herd. The server validates food + a beggar near;
            // the probe keeps the key silent when nothing is hungry, so Q never eats or wastes anything by accident.
            if (InputMap.Down(InputAction.FeedCreature) && CanFeedCreature)
            {
                Game.Network?.SendThrowFood(Game.SelectedHotbarSlot);
                ClientAudio.Instance?.Cue("loot");
            }
            else if (InputMap.Down(InputAction.FeedCreature))
            {
                ToggleCarry(); // #3766: nothing to feed — the control lifts the block in the hand, or puts it back
            }

            if (InputMap.Down(InputAction.DepositToCrate))
            {
                DepositToNearestCrate();
            }
        }

        /// <summary>The on-foot keys that switch something: repair, the lamp and stealth.</summary>
        private void OnFootToggleKeys()
        {
            if (InputMap.Down(InputAction.RepairWreck) && !_repairPressRotated) // #4301: the press turned the held block
            {
                // R at your own cockpit / ship console repairs the SHIP (#1561): the HUD panel's button was the
                // only sender of the repair intent, and it cannot be clicked while the cursor is locked.
                if (!RepairOwnShipAtConsole())
                {
                    if (Game.ShipRepair != null && !NearWreck)
                    {
                        // The repair panel is up but this is neither a terminal nor a wreck: say where to go. R used to
                        // do nothing here, which read as "the repair cannot be triggered" (2026-10-09).
                        Game.ShowMessage(Game.Localizer?.Get("ui.shiprepair.go_to_console")
                            ?? "To repair, stand at the cockpit or the ship console inside your ship.");
                    }
                    else
                    {
                        RepairWreckCell();
                    }
                }
            }

            if (InputMap.Down(InputAction.ToggleLamp))
            {
                ToggleLamp();
            }

            if (InputMap.Down(InputAction.ToggleStealth))
            {
                ToggleStealth(); // #2291: on foot only — in EVA the same B deploys a station (SpaceView owns that frame)
            }
        }

        /// <summary>The on-foot frame pipeline, in its fixed order, then the published pose for the HUD minimap/compass —
        /// and the vertical speed for the collider cook-ahead (#1583). LateUpdate reads the frame stamps this sets (the
        /// placement ghost, the beam, the bow).</summary>
        private void OnFootFrame()
        {
            UpdateLamp();
            HandleHotbar();
            StepGiantRide(); // #3467: standing on a giant's back, it carries you along
            LookAround();
            Move();
            UpdateCameraFeel();
            HandleInteract();
            UpdatePlacementGhost();
            HandleDrillAudio();
            HandleHoldFire(); // #4929: the fire control held with a weapon that goes on firing (PlayerController.AquarisGear.cs)
            HandleBeamWeapon(); // #3898: the fire control held with a beam weapon (PlayerController.BeamWeapon.cs)
            HandleBowWeapon(); // #4183: … and held to draw a bow, let go to shoot (PlayerController.Bow.cs)
            FireRememberedShot(); // #4920: a rifle's press just before it was ready (PlayerController.Rifle.cs)
            UpdateGearPeriodically();
            SendMovement();
            UpdateEnemyAim();

            // Publish local pose for the HUD minimap/compass — and the vertical speed for the collider cook-ahead (#1583).
            if (Game != null)
            {
                Game.PlayerPosition = transform.position;
                Game.PlayerYaw = transform.eulerAngles.y;
                Game.PlayerVerticalVelocity = _verticalVelocity;
                HandleStations();
            }
        }

        /// <summary>Capture hook (#2405): true while the spawn snap still owns the body — before the server's spawn
        /// arrived, or during the settle freeze that pins the transform to the spawn every frame until the floor chunk
        /// is in (or the 8 s grace runs out). A pose taken during the freeze is undone the next frame, so a capture
        /// waits for this to clear first.</summary>
        public bool IsSettling => !_spawned || _settling;

        /// <summary>Capture diagnostics (#2405): the control state a look-check run logs when a pose does not take —
        /// which early return in <see cref="Update"/> owns the body, and whether the server still counts us aboard.</summary>
        public string CaptureDebugState()
            => $"pos={transform.position} published={Game?.PlayerPosition} spawned={_spawned} settling={_settling} awaitingFloor={_awaitingFloor} "
               + $"controller={(_controller != null && _controller.enabled)} grounded={IsCaptureGrounded} seat={_seatCell} "
               + $"menu={Game?.MenuOpen} chat={Game?.ChatTyping} cinematic={Game?.CinematicCameraActive} osk={OnScreenKeyboardUi.IsOpen} "
               + $"aboard={Game?.Aboard} epoch={Game?.WorldEpoch} space={Game?.SpaceViewActive} train='{Game?.InTrain}' speeder='{Game?.InSpeeder}'";

        /// <summary>Capture hook: the player's head is under water (so the shot would be a submerged murk).</summary>
        public bool IsHeadUnderwater() => IsSubmerged();

        /// <summary>Capture hook: the on-foot player is standing on solid ground this frame.</summary>
        public bool IsCaptureGrounded => _controller != null && _controller.enabled && _controller.isGrounded;

        private void LateUpdate()
        {
            PublishLamp(); // #3229: the headlamp follows the camera as it was finally placed this frame

            // The on-foot update never ran this frame (menu, space view, speeder, seat, veil, …): whatever
            // the ghost was showing is stale — hide it and drop the HUD rotate hint with it.
            if (_ghostFrame != Time.frameCount)
            {
                _placementGhost?.Hide();
                _basePadPreview?.Hide(); // #3070
                if (Game != null)
                {
                    Game.HoldingRotatableBlock = false;
                }
            }

            LateAudio(); // #3240: the ears, the bubble bed and the breath/heartbeat layer (PlayerController.Audio.cs)
            LateBeamWeapon(); // #3898: a held beam ends when the on-foot update did not run
            LateBowWeapon(); // #4183: … and a drawn bow is let down without a shot
            LateRifle(); // #4920
            Avatar?.SetSeenOverShoulder(ThirdPerson && ThirdPersonView == ThirdPersonView.Shoulder); // #4928
            _standIn.EndFrame();
        }

        private void OnDestroy()
        {
            _placementGhost?.Destroy();
            _placementGhost = null;
            _basePadPreview?.Destroy();
            _basePadPreview = null;
            DropOwnBeam(); // #3898
            if (_restLevel > 0f)
            {
                ApplyRestLook(0f); // #2823: leaving the world mid-rest must not keep the music quiet or the next world dimmed
            }
        }

        private void SendMovement()
        {
            _moveSendTimer += Time.deltaTime;
            if (_moveSendTimer < 0.1f || Game?.Network == null)
            {
                return; // ~10 position updates per second (unreliable channel)
            }

            _moveSendTimer = 0f;
            if (_train.TrySendFramedMove(transform.eulerAngles.y, _pitch))
            {
                return; // #2113: aboard — the train rider reported the pose in the wagon's frame
            }

            Game.Network.SendMove(transform.position, transform.eulerAngles.y, _pitch, _climbPose, _crouched); // #2193: others see us climb; #2435: and crouch
        }

        private static Vector3Int FloorVec(Vector3 v)
            => new Vector3Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.y), Mathf.FloorToInt(v.z));
    }
}
