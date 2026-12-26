// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Builds the in-game scene rig entirely in code (M21), so the only thing the launcher
    /// scene needs is an <see cref="AppShell"/>: a server link (<see cref="GameBootstrap"/>),
    /// a chunk material from the bundled vertex-colour shader, a first-person player
    /// (CharacterController + camera + <see cref="PlayerController"/>) and the <see cref="HudUi"/>.
    /// Everything is parented under one root so it can be torn down on return to the menu.
    /// </summary>
    public static class WorldRig
    {
        public static GameObject Build(AppShell shell)
        {
            var root = new GameObject("Game");

            // VFX overhaul (#2152): the shared effect toolkit lives on the world root (destroyed with it) and is added
            // FIRST, so no effect creates a stand-alone one; the player's effect settings are pushed in right away.
            root.AddComponent<FxKit>();
            FxKit.Configure(shell.Settings.Preset, shell.Settings.ReducedEffects, shell.Settings.ScreenShake,
                shell.Settings.ReduceFlashes, shell.Settings.CameraMotion);
            FxCamera.Reset();

            // Render the (unlit) per-block vertex colours; fall back if the shader is missing.
            var shader = Shader.Find("BlocksBeyondTheStars/VertexColorOpaque") ?? Shader.Find("Unlit/Color");
            var material = new Material(shader);

            var boot = AddServerLink(shell, root, material);
            DisableSceneCamerasAndListeners();
            var (player, cam, ears) = AddPlayerBody(shell, root);
            var (avatar, pc) = AddVisorAvatarAndController(shell, root, boot, player, cam, ears);
            var chat = AddHudAndChat(shell, root, boot);
            AddToolScreens(root, boot);
            AddDeviceViewsAndPanels(root, boot, pc);
            var vega = AddStoryReaderAndVega(shell, root, boot, cam);
            var trains = AddShipsAndVehicles(root, boot);
            AddTransitionsAndLoading(root, boot, cam);
            var (menu, remotes) = AddMenuTouchAndRemotes(shell, root, boot, avatar, pc, chat, vega, trains);
            AddWorldObjectViews(root, boot, trains);
            AddCutscenesAndPrompts(shell, root, boot, cam, pc);
            var interactions = AddDialogsAndInteractions(shell, root, boot, pc, vega, menu, remotes);
            AddEntitiesAudioAndSpaceViews(shell, root, boot, cam, interactions);
            var (probe, sky) = AddProbeAndSky(shell, root, boot, cam);
            AddLightAndMist(shell, root, boot, cam, probe, sky);
            AddFarTerrainAndAirFx(shell, root, boot, cam);
            AddSkyBackdropsAndClouds(shell, root, boot, cam, probe, sky);
            AddWeatherAndNatureFx(shell, root, boot, cam);
            AddShipDecorAndSoundscapes(root, boot, cam);
            AddPostAndOverlays(shell, root, boot, cam, pc, remotes);
            AddPlayerFx(root, boot, cam, pc, remotes);

            // Jetpack thrust flames for the local third-person avatar would render via the player's own VFX.

            // The "last played" picture of a local world for My worlds and the Continue card (none for a remote world).
            WorldPreviewCapture.Attach(root, boot, cam, shell);

            return root;
        }

        /// <summary>Server link + world streaming/meshing, the pad rumble, and the join settings handed to the link.</summary>
        private static GameBootstrap AddServerLink(AppShell shell, GameObject root, Material material)
        {
            // Server link + world streaming/meshing.
            var linkGo = new GameObject("Server Link");
            linkGo.transform.SetParent(root.transform);
            var boot = linkGo.AddComponent<GameBootstrap>();

            // #2746: the gamepad's rumble lives on the world root — destroyed with it, which stops the motors.
            var rumble = root.AddComponent<PadRumble>();
            rumble.Game = boot;

            // In-process singleplayer: hand the running loopback wire over — GameBootstrap then talks
            // to the in-browser server directly instead of opening any socket.
            boot.Loopback = shell.BrowserServer != null && shell.BrowserServer.Running ? shell.BrowserServer.Link : null;
            boot.Host = shell.Host;
            boot.LocalServer = shell.LocalServer; // null for remote hosts — picks the patient local connect budget
            // A port that doesn't parse can only come from the hand-typed connect dialog, and that dialog
            // exists for LAN/self-host joins — so fall back to the hosted-world port, not the official one (#978).
            boot.Port = int.TryParse(shell.Port, out var p) && p > 0 ? p : LocalServerLauncher.DefaultPort;
            boot.PlayerName = string.IsNullOrWhiteSpace(shell.PlayerName) ? "Pilot" : shell.PlayerName;
            boot.Password = shell.Password ?? "";
            // Arcade sessions claim their name with the install-derived gateway token — the browser-local
            // PlayerToken resets with every Glitch deployment and would lock returning guests out.
            boot.Token = !string.IsNullOrEmpty(shell.ArcadeNameToken)
                ? shell.ArcadeNameToken
                : shell.Settings.PlayerToken ?? "";
            boot.HostedToken = shell.HostedToken ?? ""; // official-worlds join grant (empty for SP/LAN/self-host)
            boot.HostedWorldId = shell.HostedWorldId ?? ""; // which official world — attached to player reports
            boot.PortalUrl = shell.Settings.PortalUrl ?? "";
            boot.PortalSession = shell.Settings.PortalSessionToken ?? "";
            boot.HostInfo = shell.HostInfo ?? "";
            boot.Locale = GameLocaleExtensions.Parse(shell.Settings.Language);
            boot.ViewDistanceChunks = shell.Settings.ViewDistanceChunks; // forward the slider so remote hosts stream this radius
            boot.ChunkMaterial = material;
            boot.SkinRgb = Rgb(shell.Settings.SkinColor);
            boot.TorsoRgb = Rgb(shell.Settings.TorsoColor);
            boot.ArmRgb = Rgb(shell.Settings.ArmColor);
            boot.LegRgb = Rgb(shell.Settings.LegColor);
            boot.HullRgb = Rgb(shell.Settings.HullColor); // ship hull tint (item 32)
            boot.FacePixels = shell.Settings.FacePixels ?? ""; // custom pixel face, sent on join
            for (int part = 0; part < BodyPaintKit.PartCount; part++)
            {
                boot.BodyPaintPixels[part] = shell.Settings.GetBodyPaint(part); // body paintings, ditto (#874)
            }
            boot.Settings = shell.Settings; // live read for the auto-stow comfort option
            return boot;
        }

        /// <summary>Disables any pre-existing scene camera and audio listener: only the rig's own see and hear.</summary>
        private static void DisableSceneCamerasAndListeners()
        {
            // Only our camera should render in-game; disable any pre-existing scene cameras.
            foreach (var existing in Camera.allCameras)
            {
                existing.enabled = false;
            }

            // And only our listener should hear; mute any pre-existing scene/splash AudioListener.
            foreach (var al in Object.FindObjectsByType<AudioListener>())
            {
                al.enabled = false;
            }
        }

        /// <summary>The first-person player body: character controller, camera, ears and the URP camera look.</summary>
        private static (GameObject player, Camera cam, GameObject ears) AddPlayerBody(AppShell shell, GameObject root)
        {
            // First-person player rig. Starts high and falls onto the streamed terrain until
            // the server spawn snaps it into place (PlayerController).
            var player = new GameObject("Player");
            player.transform.SetParent(root.transform);
            player.transform.position = new Vector3(0.5f, 100f, 0.5f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            // Skin width padding — set explicitly instead of leaving Unity's oversized 0.08 default. At 0.08 the
            // effective standing height is ~1.96 (1.8 + 2×skin), leaving only ~0.04 clearance under a 2-block-high
            // ceiling, so a tiny step-up sweep would punch the head through and the player would randomly stick
            // (Severin playtest #2: "sometimes I get stuck under 2-high ceilings, sometimes not"). 0.03 (~10% of the
            // radius, Unity's recommended value) raises the clearance to ~0.14 so flat 2-high tunnels pass reliably.
            cc.skinWidth = 0.03f;
            // Auto-step + slope walking so the crafted building shapes are usable on foot: a slab (top at 0.5)
            // and each stair tread (0.5 high) are climbed without jumping, while a full 1.0-high block still
            // needs a jump. The 50° slope limit lets the 45° ramp wedge be walked up smoothly. (Issues #127.)
            cc.stepOffset = 0.6f;
            cc.slopeLimit = 50f;

            var camGo = new GameObject("Player Camera");
            camGo.transform.SetParent(player.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            // Hear the SFX (M26) through the scene's one AudioListener, on a child of the camera: it turns with the camera,
            // and in third person PlayerController puts it at the head instead of 3.5 m behind it (#3240).
            var ears = new GameObject("Player Ears");
            ears.transform.SetParent(camGo.transform, false);
            ears.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";
            // Unity's default near plane (0.3) cuts through the first-person viewmodel: the forearm's rear
            // ~6 cm sat behind it and was clipped into a hollow open tube whenever a swing raised it into
            // view (#1428). 0.1 matches the avatar/ship preview rigs; reversed-Z depth keeps precision fine.
            cam.nearClipPlane = 0.1f;
            // Field of view from the settings (default 80°, #1589/#1590). Left unset, a code-created camera runs
            // on Unity's 60°, which is why the blocks used to feel oversized in first person. PlayerController
            // reads this as its base FOV at Start (the walking kick and the binocular zoom are relative to it).
            cam.fieldOfView = shell.Settings.ClampedFieldOfView;

            // URP look wiring: a code-created URP camera has post-processing OFF by default, so the global
            // UrpScenePost Volume (bloom/tonemap/vignette/teal-orange grade/lens flare) and SMAA would never run
            // in-game. Turn it on here and push the per-camera look (SMAA + SSAO-renderer choice) from settings;
            // ActiveCameraData lets the pause-menu graphics toggles re-apply live. No-op under Built-in RP.
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            {
                ClientSettings.ActiveCameraData = cam.GetUniversalAdditionalCameraData();
                shell.Settings.ApplyCameraLook();
            }

            return (player, cam, ears);
        }

        /// <summary>The visor HUD pass, the blocky avatar and the player controller.</summary>
        private static (PlayerAvatar avatar, PlayerController pc) AddVisorAvatarAndController(AppShell shell, GameObject root,
            GameBootstrap boot, GameObject player, Camera cam, GameObject ears)
        {
            // Holographic visor HUD: render the diegetic HUD through a UI camera + a BlocksBeyondTheStars/Visor pass.
            // Created before the HUD components so UiKit.HudCamera is set when they build their canvases.
            var visor = root.AddComponent<VisorHud>();
            visor.MainCamera = cam;
            visor.Settings = shell.Settings; // so the "visor effect" toggle reads live
            visor.ApplyPreset(shell.Settings.Preset, shell.Settings.ReducedEffects);

            // Blocky avatar (shown in third-person), coloured from the player's settings.
            var avatarGo = new GameObject("Avatar");
            avatarGo.transform.SetParent(player.transform, false);
            var avatar = avatarGo.AddComponent<PlayerAvatar>();
            avatar.Build(shell.Settings);
            avatar.SetFace(shell.Settings.FacePixels); // custom pixel face on our own figure (third person)
            for (int part = 0; part < BodyPaintKit.PartCount; part++)
            {
                avatar.SetBodyPaint(part, shell.Settings.GetBodyPaint(part)); // body paintings too (#874)
            }

            var pc = player.AddComponent<PlayerController>();
            pc.Game = boot;
            pc.Camera = cam;
            pc.Ears = ears.transform; // #3240
            pc.Avatar = avatar;
            pc.MouseSensitivity = shell.Settings.MouseSensitivity;
            pc.InvertY = shell.Settings.InvertY;
            pc.CameraMotion = shell.Settings.CameraMotion;
            pc.ThirdPerson = shell.Settings.ThirdPerson;
            pc.ThirdPersonView = ThirdPersonRig.Normalize((int)shell.Settings.ThirdPersonView); // #4027
            return (avatar, pc);
        }

        /// <summary>The HUD, its frame, the planet map, chat, voice chat and the feedback form.</summary>
        private static ChatUi AddHudAndChat(AppShell shell, GameObject root, GameBootstrap boot)
        {
            // Localized vitals HUD + hotbar.
            var hud = root.AddComponent<HudUi>(); // modern uGUI HUD
            boot.Views.Hud = hud;
            hud.Game = boot;
            hud.Settings = shell.Settings; // live read for the optional playtime readout

            // The player's own HUD frame around the view (#3317), on its own canvas below the HUD widgets.
            var hudFrame = root.AddComponent<HudFrame>();
            hudFrame.Game = boot;
            hudFrame.Settings = shell.Settings;

            // #4473: the admin-mode frame and pill (replaces the HUD's text badge), on its own canvas just below the HUD.
            AdminModeCue.Attach(root, boot);

            // Toggleable full-screen planet map (key M), distinct from the star map.
            var worldMap = root.AddComponent<WorldMap>();
            worldMap.Game = boot;

            // Player chat overlay (Enter to type; needs a comm radio).
            var chat = root.AddComponent<ChatUi>();
            chat.Game = boot;
            chat.Settings = shell.Settings; // live read for the chat-visibility comfort setting (#636)

            // Live push-to-talk voice chat (opt-in: server flag + the Concentus plugin via the BBS_VOICE define).
            // Inert otherwise; shares the radio gate + tiered reach with text chat.
            var voice = root.AddComponent<VoiceChat>();
            voice.Game = boot;
            voice.Settings = shell.Settings;

            // Player feedback (F1 or the small HUD button): bug reports + feature wishes from any player →
            // website API + the existing /bump server snapshot.
            var feedback = root.AddComponent<FeedbackUi>();
            boot.Views.Feedback = feedback; // #4209: the mayor opens it too
            feedback.Game = boot;
            feedback.Settings = shell.Settings;
            return chat;
        }

        /// <summary>The tool and storage screens: beacon names, blueprints, crates, bags, posters, paint, shapes, hotbar actions.</summary>
        private static void AddToolScreens(GameObject root, GameBootstrap boot)
        {
            // Beacon name/rename overlay (item 37): opens when placing or renaming a radio beacon.
            var beaconLabel = root.AddComponent<BeaconLabelUi>();
            beaconLabel.Game = boot;

            // Blueprint tool overlay (#1117): corner marking + export/paste dialogs for build share codes.
            var blueprintTool = root.AddComponent<BlueprintToolUi>();
            blueprintTool.Game = boot;

            // Crate stash filter (#1032): opened from the crate screen's button — pick what belongs in it.
            var containerFilter = root.AddComponent<ContainerFilterUi>();
            containerFilter.Game = boot;

            // The crate screen (#2436): opens on E at a storage crate — contents above, backpack below, click to move.
            var crateUi = root.AddComponent<CrateUi>();
            crateUi.Game = boot;

            // The storage bag screen (#3099): opens from the inventory or with the bag in hand — the bag above, backpack below.
            var bagUi = root.AddComponent<BagUi>();
            bagUi.Game = boot;

            // Photo posters (#4143): the picker the blank poster opens on a wall, and the posters on the walls.
            root.AddComponent<PosterPicker>().Game = boot;
            root.AddComponent<PosterView>().Game = boot;
            root.AddComponent<DoorKeyDialog>().Game = boot; // #4620: the name of a door
            root.AddComponent<SignDialog>().Game = boot; // #4249: the sign screen (signs are drawn by PosterView)
            root.AddComponent<ItemFrameDialog>().Game = boot; // #4338 (screens use the PosterPicker's screen mode, #4337)
            root.AddComponent<PinboardDialog>().Game = boot; // #4585
            root.AddComponent<LightSwitchUi>().Game = boot; // #4587: the lamps of a light switch

            // Block-paint editor host (#818): opens when using the paint tool on a placed block.
            var paintTool = root.AddComponent<PaintToolUi>();
            boot.Views.PaintTool = paintTool;
            paintTool.Game = boot;

            // Form editor host (#845): opens when using the shaping tool — on a block to copy its form,
            // anywhere else to design a new one.
            var shapeTool = root.AddComponent<ShapeToolUi>();
            boot.Views.ShapeTool = shapeTool;
            shapeTool.Game = boot;

            // Hotbar slot actions: swap/colour/form on the selected slot, straight from the HUD.
            var hotbarActions = root.AddComponent<HotbarActionUi>();
            hotbarActions.Game = boot;
            root.AddComponent<EmoteWheelUi>().Game = boot; // the emote wheel (wave, dance, sit …)
        }

        /// <summary>The views and panels of placed devices (beacons, beams, the Crystal Net, lifts, labs, cabs, pads) and the admin view.</summary>
        private static void AddDeviceViewsAndPanels(GameObject root, GameBootstrap boot, PlayerController pc)
        {
            // Floating beacon labels above their blocks in the world (item 37).
            var beaconView = root.AddComponent<BeaconView>();
            beaconView.Game = boot;

            // Beam blocks (teleporter pads): glow column + idle hum + floating names + jump VFX.
            var beamView = root.AddComponent<BeamView>();
            boot.Views.Beams = beamView;
            beamView.Game = boot;

            // #2049: the Crystal Net's glow over ON conduits + the device menu (mode grid / pairing list).
            var crystalView = root.AddComponent<CrystalNetView>();
            crystalView.Game = boot;
            var crystalUi = root.AddComponent<CrystalDeviceUi>();
            crystalUi.Game = boot;

            // #2266: the lifts' platforms (drawn + collided here, carried riders).
            var liftView = root.AddComponent<LiftView>();
            liftView.Game = boot;

            // #2203: the bio lab's panel (analyse a sample, mix a preparation, change a tool) — opens on E at the lab block.
            var bioLabUi = root.AddComponent<BioLabUi>();
            bioLabUi.Game = boot;

            // #2113: the monorail cab's panel (speed, halt, autopilot, pack up).
            var cabUi = root.AddComponent<TrainCabUi>();
            cabUi.Game = boot;

            // Transporter panel: opens on E at a beam pad (destinations: own + allied pads on this world).
            var beamPad = root.AddComponent<BeamPadUi>();
            beamPad.Game = boot;

            // #3171: the lift's floor picker — E on a lift platform, or at a stop where the platform waits.
            var liftFloors = root.AddComponent<LiftFloorUi>();
            liftFloors.Game = boot;

            // #3070: a base landing pad's panel — name + who may land (owner), whose and what state (everyone). E at the pad.
            var basePad = root.AddComponent<BasePadUi>();
            basePad.Game = boot;

            // #3509: the admin view (F8 / the pause menu's Admin button) — who plays where, the log, direct chat and the
            // world's reports, for the players the server lets in. Follow steers the local observer, hence the controller.
            var adminPanel = root.AddComponent<AdminPanelUi>();
            adminPanel.Game = boot;
            adminPanel.Player = pc;
        }

        /// <summary>The story reader, VEGA, the prologue cinematic and the memory flashback.</summary>
        private static VegaPanel AddStoryReaderAndVega(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            // Story reader (#1110): fragments, memories and lore texts open in a modal reader, re-readable
            // from the Story tab. Must exist before the network handlers fire their first reveal.
            var reader = root.AddComponent<StoryReaderUi>();
            reader.Game = boot;

            // Ship AI companion "VEGA": onboarding lines, objective chip, advisor hints, story beats.
            var vega = root.AddComponent<VegaPanel>();
            vega.Game = boot;
            vega.Settings = shell.Settings;

            // Cinematic staging for the first-spawn VEGA prologue (#760): letterbox + an exterior orbit
            // of the player's landed ship while the story pages show, then a snap back to the seat.
            var prologueCine = root.AddComponent<PrologueCinematic>();
            prologueCine.Game = boot;
            prologueCine.Camera = cam;
            vega.Cinematic = prologueCine;

            // Flashback treatment for recovered memories (#762): letterbox + desaturation + grain pulse.
            var flashback = root.AddComponent<MemoryFlashback>();
            flashback.Game = boot;
            vega.Flashback = flashback;
            return vega;
        }

        /// <summary>Landing and landed ships, speeders and the monorail.</summary>
        private static TrainView AddShipsAndVehicles(GameObject root, GameBootstrap boot)
        {
            // Other players' ships landing/launching at pads, in multiplayer (item 38).
            var shipTransit = root.AddComponent<ShipTransitView>();
            shipTransit.Game = boot;

            // Ships parked on this world as placed voxel objects (ship-as-object): the own + other players'
            // landed ships, painted in their hull colours, with colliders to walk on/in.
            var landedShips = root.AddComponent<LandedShipView>();
            landedShips.Game = boot;
            boot.Views.LandedShips = landedShips;

            // Hover speeders (craftable surface vehicles): voxel objects parked/driven on this world, with
            // hover dust + engine glow and deploy/destruction bursts.
            var speeders = root.AddComponent<SpeederView>();
            speeders.Game = boot;
            root.AddComponent<VehicleWorkshopFrameView>().Game = boot; // #4260: the build box of the aimed vehicle workshop

            // #2113: the monorail — the glowing rail lines and the trains hovering on them.
            var rails = root.AddComponent<RailView>();
            rails.Game = boot;
            var trains = root.AddComponent<TrainView>();
            trains.Game = boot;
            trains.Rails = rails;
            var boards = root.AddComponent<StationBoardView>(); // #3633: the intercity stations' departure boards
            boards.Game = boot;
            boards.Rails = rails;
            var guardianTrain = root.AddComponent<GuardianTrainView>(); // #4507: the Guardian train's cannons and blackout
            guardianTrain.Game = boot;
            guardianTrain.Trains = trains;
            return trains;
        }

        /// <summary>The seamless transitions, the hyperspace warp and the loading curtain.</summary>
        private static void AddTransitionsAndLoading(GameObject root, GameBootstrap boot, Camera cam)
        {
            // #3139–#3142: the seamless transitions — the cover (clouds, glare, hangar doors) that replaces the loading veil
            // for landings and dockings, and the director that flies the touchdown and the lift-off on the surface.
            var transitionCover = root.AddComponent<TransitionCover>();
            transitionCover.Game = boot;
            var transitions = root.AddComponent<TransitionDirector>();
            transitions.Game = boot;
            transitions.Camera = cam;
            transitions.Cover = transitionCover;
            boot.Views.Transitions = transitions;

            // Hyperspace warp animation (plays on a system-to-system jump).
            var warp = root.AddComponent<HyperspaceWarp>();
            warp.Game = boot;

            // Loading curtain over the world build-up on join / landing / station boarding.
            var loading = root.AddComponent<WorldLoadingOverlay>();
            loading.Game = boot;
            // Raise the curtain opaque NOW, synchronously, before this frame renders — so the freshly-built
            // rig never flashes its raw scene (the star system, then the bare surface) during entry. It holds
            // until the join confirms and the world is ready, then fades to reveal the world.
            loading.PrimeForInitialLoad();
        }

        /// <summary>The Tab menu, the touch controls, the other players and the suit teleporter.</summary>
        private static (GameMenu menu, RemotePlayers remotes) AddMenuTouchAndRemotes(AppShell shell, GameObject root,
            GameBootstrap boot, PlayerAvatar avatar, PlayerController pc, ChatUi chat, VegaPanel vega, TrainView trains)
        {
            // In-game gameplay menu (inventory / crafting / tech / ship / map / missions), Tab.
            var menu = root.AddComponent<GameMenu>();
            menu.Game = boot;
            menu.Settings = shell.Settings;
            menu.Avatar = avatar;
            pc.Menu = menu;

            // On-screen touch controls (tablet / touch browser). Inert on desktop: builds its UI only on a
            // touch device and reads zero otherwise, so keyboard/mouse + pad are unaffected.
            var touch = root.AddComponent<TouchControlsUi>();
            touch.Game = boot;
            touch.Menu = menu;
            touch.Chat = chat;
            touch.Player = pc;   // contextual ROTATE / ATTACK probes (#1042)
            touch.Vega = vega;   // NEXT while a line is up (#1041)
            root.AddComponent<MenuPressGuard>().Game = boot; // #4564: a menu's button press never reaches the player

            // Render other players (multiplayer presence).
            var remotes = root.AddComponent<RemotePlayers>();
            remotes.Game = boot;
            remotes.Trains = trains; // #2113: riders are placed relative to the wagons this client draws
            pc.Remotes = remotes;    // #2122: nobody sits down into a seated player

            // Suit teleporter destination picker (#1056): back to ship, or to an allied player on this body.
            var teleporter = root.AddComponent<TeleporterUi>();
            teleporter.Game = boot;
            teleporter.Remotes = remotes;
            return (menu, remotes);
        }

        /// <summary>NPCs, doors, shields, data cubes, factories, drop packets, net fragments and the finale.</summary>
        private static void AddWorldObjectViews(GameObject root, GameBootstrap boot, TrainView trains)
        {
            // Render settlement + space-station NPCs.
            var npcs = root.AddComponent<NpcView>();
            boot.Views.Npcs = npcs;
            npcs.Game = boot;
            npcs.Trains = trains; // #3445: NPC passengers are placed relative to the wagons this client draws

            // Render + collide doors (sci-fi sliders auto-open; village hinge doors toggle on E).
            var doors = root.AddComponent<DoorView>();
            boot.Views.Doors = doors;
            doors.Game = boot;

            // Base life-support shield domes (#795): a soft bubble over every founded base's core on
            // worlds without breathable air, so the #782 air zone reads at a glance.
            var baseShields = root.AddComponent<BaseShieldView>();
            baseShields.Game = boot;

            // Render glowing minigame "data cubes" scattered on the surface; press E to download (item: arcade).
            var dataCubes = root.AddComponent<DataCubeView>();
            boot.Views.DataCubes = dataCubes;
            dataCubes.Game = boot;

            // Render factories' animated machines (pistons/rotors/conveyors) + the production-terminal prompt.
            var factories = root.AddComponent<FactoryView>();
            boot.Views.Factories = factories;
            factories.Game = boot;

            // Render ground drop packets (#853): what a full backpack left lying around while mining.
            // Collected automatically by the server when the player walks near with room — no prompt.
            var dropPackets = root.AddComponent<DropPacketView>();
            dropPackets.Game = boot;

            // Render story "net fragments" scattered on the surface; press E to recover (text-only story finds).
            var netFragments = root.AddComponent<NetFragmentView>();
            boot.Views.NetFragments = netFragments;
            netFragments.Game = boot;

            // Finale (P6): the core-hack channel bar + the argument-duel panel at the Guardian core.
            var finale = root.AddComponent<FinaleView>();
            boot.Views.Finale = finale;
            finale.Game = boot;
        }

        /// <summary>The ending, the story-pack cutscenes, death feedback and the prompts.</summary>
        private static void AddCutscenesAndPrompts(AppShell shell, GameObject root, GameBootstrap boot, Camera cam, PlayerController pc)
        {
            // The ending (#1124): resolution card + credits roll + epilogue, played when the server says
            // the story is resolved (win, join catch-up, or the Story tab's replay button).
            var resolution = root.AddComponent<ResolutionCinematic>();
            boot.Views.Resolution = resolution;
            resolution.Game = boot;

            // Story-pack cutscenes (#2468): banners, cards and staged scenes the server sends by id (CutscenePlay). Its
            // existence makes the join announce "cutscenes1"; it brings its own camera rig (execution order 211). The dev
            // palette (-devSeq or a development build, F9) plays any loaded scene locally.
            var director = root.AddComponent<CutsceneDirector>();
            boot.Views.Director = director;
            director.Game = boot;
            director.Camera = cam;
            director.Settings = shell.Settings;
            director.Player = pc;
            var devPalette = root.AddComponent<CutsceneDevPalette>();
            devPalette.Game = boot;
            devPalette.Director = director;

            // Death feedback: red flash + sound on planet death, explosion glare on ship destruction.
            var deathFx = root.AddComponent<DeathFx>();
            deathFx.Game = boot;

            // "Du bist gestorben" / "Das Schiff wurde zerstört" prompt: after the death/explosion animation,
            // hold the respawn behind a Weiter button (gates AwaitingRespawnConfirm).
            var respawnPrompt = root.AddComponent<RespawnPrompt>();
            respawnPrompt.Game = boot;

            // #3765: the fallen player's banner on a Hard Survival world (watching until revived).
            var fallenView = root.AddComponent<FallenView>();
            fallenView.Game = boot;

            // "Launch into space?" — E at the cockpit of a landed ship asks instead of only opening the map (#1455).
            var launchPrompt = root.AddComponent<LaunchPrompt>();
            boot.Views.LaunchPrompt = launchPrompt;
            launchPrompt.Game = boot;

            // "Trade or talk?" — E at a vendor NPC offers both instead of always opening the market.
            var vendorChoice = root.AddComponent<VendorChoicePrompt>();
            boot.Views.VendorChoice = vendorChoice;
            vendorChoice.Game = boot;
        }

        /// <summary>The interview, maintenance, bandit and dialogue panels, the disconnect gate, docking/trade and the context actions.</summary>
        private static PlayerInteractions AddDialogsAndInteractions(AppShell shell, GameObject root, GameBootstrap boot,
            PlayerController pc, VegaPanel vega, GameMenu menu, RemotePlayers remotes)
        {
            // The reporter's interview box (2026-09 NPC professions).
            var interview = root.AddComponent<InterviewUi>();
            interview.Game = boot;

            // Maintenance announcements (#249): persistent restart-countdown banner + delayed-ack info modal.
            var maintenance = root.AddComponent<MaintenanceUi>();
            maintenance.Game = boot;

            // Bandit hold-up panel: a robber (on foot or in space) demands goods — comply or refuse.
            var banditUi = root.AddComponent<BanditDemandUi>();
            banditUi.Game = boot;

            // NPC dialogue panel (#1127): talk to people, pick replies, live with the consequences.
            var dialogUi = root.AddComponent<NpcDialogUi>();
            dialogUi.Game = boot;
            dialogUi.Menu = menu; // #3089: the quartermaster's "Show me the jobs" opens the Missions tab

            // "Connection lost" gate (#249): surfaces a mid-game server stop instead of silently freezing.
            var disconnect = root.AddComponent<DisconnectScreen>();
            disconnect.Game = boot;
            disconnect.Shell = shell;

            // Player-to-player docking + trade UI (M24).
            var interactions = root.AddComponent<PlayerInteractions>();
            interactions.Game = boot;
            interactions.Remotes = remotes;

            // Context-actions list (#1042/#1043): the touch ACT button / pad LS opens every verb that applies
            // right now; a pick injects the InputAction so the existing poll sites fire unchanged.
            var contextActions = root.AddComponent<ContextActionsUi>();
            contextActions.Game = boot;
            contextActions.Player = pc;
            contextActions.Interactions = interactions;
            contextActions.Vega = vega;
            return interactions;
        }

        /// <summary>Planet enemies, the sound effects, the space view, its radar and the flight system chart.</summary>
        private static void AddEntitiesAudioAndSpaceViews(AppShell shell, GameObject root, GameBootstrap boot, Camera cam,
            PlayerInteractions interactions)
        {
            // Render planet enemies (M25).
            var entities = root.AddComponent<WorldEntities>();
            entities.Game = boot;

            // Procedural sound effects (M26).
            var audio = root.AddComponent<ClientAudio>();
            audio.Game = boot;
            audio.Settings = shell.Settings;

            // Background music is driven by the persistent AppShell-level ClientMusic director (it spans the
            // shell screens too); it reads this world via AppShell.CurrentBoot, so nothing is wired here.

            // Real space view + launch/landing sequences (M25b).
            var space = root.AddComponent<SpaceView>();
            space.Game = boot;
            space.Camera = cam;
            interactions.Space = space; // #2724: K/U in flight and on a spacewalk read the flight view's docking picture

            // Space radar HUD (M27 polish).
            var radar = root.AddComponent<SpaceRadar>();
            radar.Game = boot;
            radar.Camera = cam;
            radar.SpaceView = space; // so the radar can show bearings to the system's planets/moons

            // Flight system chart (#597): the clickable in-space map that sets the nav waypoint.
            var spaceMap = root.AddComponent<SpaceMap>();
            spaceMap.Game = boot;
            spaceMap.SpaceView = space;
            spaceMap.Camera = cam;
            space.Map = spaceMap;
        }

        /// <summary>The atmosphere probe and the sky (day/night, weather, sun colour, fog).</summary>
        private static (AtmosphereProbe probe, Sky sky) AddProbeAndSky(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            // Day/night + weather + sun colour (World systems).
            // Atmosphere package (#2408): the surroundings probe feeds the height fog's floor, the camera exposure and
            // the eye adaptation; the Sky owns the haze / cloud-shadow / flicker globals.
            var probe = root.AddComponent<AtmosphereProbe>();
            probe.Game = boot;
            probe.Camera = cam;
            probe.AdaptationEnabled = shell.Settings.AtmosphereEffect(shell.Settings.EyeAdaptation, cheap: true);
            probe.ReducedEffects = shell.Settings.ReducedEffects;
            probe.DarkVisibility = shell.Settings.DarkVisibility; // #3265: "Visibility in the dark"

            var sky = root.AddComponent<Sky>();
            sky.Game = boot;
            sky.Camera = cam;
            sky.Probe = probe;
            sky.ViewChunks = shell.Settings.ViewDistanceChunks; // scale distance fog to the render distance
            sky.FogEnabled = shell.Settings.DistanceHaze;       // "Distance haze & sun rays" toggle → distance haze + god-rays
            sky.HeightFogEnabled = shell.Settings.AtmosphereEffect(shell.Settings.HeightFog, cheap: true);
            sky.FogWispsEnabled = shell.Settings.AtmosphereEffect(shell.Settings.FogWisps, cheap: true); // #3271
            sky.CloudFogEnabled = shell.Settings.AtmosphereEffect(shell.Settings.CloudFog, cheap: true); // #3272
            sky.CloudShadowsEnabled = shell.Settings.AtmosphereEffect(shell.Settings.CloudShadows, cheap: false);
            sky.FlickerScale = !shell.Settings.ReduceFlashes && shell.Settings.AtmosphereEffect(shell.Settings.TorchFlicker, cheap: true) ? 1f : 0f;
            sky.GlowPulseEnabled = !shell.Settings.ReduceFlashes; // #2822: glowing plants breathe unless flashes are reduced
            sky.WindSwayEnabled = shell.Settings.AtmosphereEffect(shell.Settings.WindSway, cheap: true);
            sky.WetSurfacesEnabled = shell.Settings.AtmosphereEffect(shell.Settings.WetSurfaces, cheap: true);
            sky.UnderwaterEnabled = shell.Settings.AtmosphereEffect(shell.Settings.Underwater, cheap: true);
            sky.DarkVisibility = shell.Settings.DarkVisibility; // #3265
            sky.DistanceSoftEnabled = DistanceSoftView.EnabledFor(shell.Settings); // #3462: the soft distance (Medium+ desktop)
            sky.TextureSoftEnabled = shell.Settings == null || shell.Settings.DistanceSoftness; // #3480: and the texture softening
            sky.ReducedEffects = shell.Settings.ReducedEffects;
            probe.BubblesEnabled = sky.UnderwaterEnabled;
            return (probe, sky);
        }

        /// <summary>Light shafts, mist cards, the volumetric sun light, the soft distance and the lamp volume.</summary>
        private static void AddLightAndMist(AppShell shell, GameObject root, GameBootstrap boot, Camera cam, AtmosphereProbe probe, Sky sky)
        {
            // Light-shaft cards at cave mouths and canopy gaps (#2402): Medium 6, High 12, off below.
            var shafts = root.AddComponent<LightShafts>();
            shafts.Game = boot;
            shafts.Camera = cam;
            shafts.Probe = probe;
            shafts.MaxCards = ShaftCardsFor(shell.Settings);

            // Fog banks in the air (#3273): a few large mist cards over the valleys — Low 4, Medium 10, High 20; none on
            // Potato or in the browser.
            var mistCards = root.AddComponent<MistCards>();
            mistCards.Game = boot;
            mistCards.Camera = cam;
            mistCards.Probe = probe;
            mistCards.Sky = sky;
            mistCards.MaxCards = MistCards.BudgetFor(shell.Settings);
            mistCards.CoverageCap = MistCards.CoverageCapFor(shell.Settings);

            // Volumetric sun light (#3060): the real beams on High (desktop); the shaft cards stand down meanwhile.
            var volumetric = root.AddComponent<VolumetricSunLight>();
            volumetric.Game = boot;
            volumetric.Camera = cam;
            volumetric.Sky = sky;

            // Soft distance (#3462): a barely noticeable blur of the far haze on worlds with air (Medium+ desktop); the
            // texture softening inside the haze (#3461) is the block shader's own and needs no component.
            var softDistance = root.AddComponent<DistanceSoftView>();
            softDistance.Game = boot;
            softDistance.Camera = cam;
            softDistance.Sky = sky;

            // Headlamp shadows (#3233): the occupancy volume around the camera on High (desktop), only while a lamp is lit.
            var lampVolume = root.AddComponent<LampVolume>();
            lampVolume.Game = boot;
            lampVolume.Camera = cam;
            root.AddComponent<FigureLight>().Follow(boot, cam, sky); // the light of lamps and caves on what is no block (Medium+ desktop)
        }

        /// <summary>The far terrain, the nebula, the atmosphere glow, the air motes and the micro-fauna.</summary>
        private static void AddFarTerrainAndAirFx(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            // Far terrain (#1820): the low-resolution horizon beyond the streamed chunks, and the haze that reaches it (#1822).
            var farView = root.AddComponent<FarTerrainView>();
            farView.Game = boot;
            farView.Camera = cam;
            farView.RangeSetting = shell.Settings.FarViewBlocks;
            boot.FarView = farView;
            boot.FarViewBlocks = shell.Settings.FarViewBlocks;

            // Procedural nebula backdrop behind the stars in deep space (colour + depth instead of flat black).
            var nebula = root.AddComponent<NebulaField>();
            nebula.Game = boot;
            nebula.Camera = cam;

            var ranges = root.AddComponent<FarRanges>(); // block mountains on the horizon behind the last land
            ranges.Game = boot;
            ranges.Camera = cam;

            // Additive atmosphere glow on planets: horizon brightening + warm dawn/dusk sun scattering.
            var atmosphere = root.AddComponent<AtmosphereDome>();
            atmosphere.Game = boot;
            atmosphere.Camera = cam;

            // Slow ambient air motes (dust/pollen/embers) in the open air, warm lamplight motes at home (#2808, #2818).
            // Density and Reduced effects are read live from FxKit.
            var ambientDust = root.AddComponent<AmbientParticles>();
            ambientDust.Game = boot;
            ambientDust.Camera = cam;

            // Tiny cosmetic micro-fauna ("Kleinstlebewesen") — fluttering / crawling / swimming critters + cave
            // glow-worms that make planets feel alive. Client-only, biome + day/night gated, never attack.
            var microFauna = root.AddComponent<MicroFaunaView>();
            boot.Views.MicroFauna = microFauna; // even when the shaders are stripped: an empty view just reports no critters
            microFauna.Game = boot;
            microFauna.Camera = cam;
            microFauna.ReducedEffects = shell.Settings.ReducedEffects;
        }

        /// <summary>Stars, shooting stars, the planet ring, the station backdrop, clouds and the sea of clouds.</summary>
        private static void AddSkyBackdropsAndClouds(AppShell shell, GameObject root, GameBootstrap boot, Camera cam,
            AtmosphereProbe probe, Sky sky)
        {
            // Twinkling stars behind the world (space, airless skies, station windows, planet nights).
            var starfield = root.AddComponent<Starfield>();
            starfield.Game = boot;
            starfield.Camera = cam;

            // Shooting stars on the night sky (#2400).
            var shootingStars = root.AddComponent<ShootingStars>();
            shootingStars.Game = boot;
            shootingStars.Camera = cam;
            shootingStars.Enabled = shell.Settings.AtmosphereEffect(shell.Settings.ShootingStars, cheap: true);

            // The planet's own ring arcing across the surface sky, on ringed planets only (#596).
            var ringBand = root.AddComponent<RingBand>();
            ringBand.Game = boot;
            ringBand.Camera = cam;

            // The planet + sun seen outside an orbital station's windows (only while boarded).
            var backdrop = root.AddComponent<StationBackdrop>();
            backdrop.Game = boot;
            backdrop.Camera = cam;

            // Surface cloud layer (per-planet colour/cover; storms darken it).
            var clouds = root.AddComponent<Clouds>();
            clouds.Game = boot;
            clouds.Camera = cam;

            // The sea of clouds below a summit (#3272): the cloud band seen from above — Medium+ on a desktop ("Cloud fog").
            var cloudSea = root.AddComponent<CloudSea>();
            cloudSea.Game = boot;
            cloudSea.Camera = cam;
            cloudSea.Probe = probe;
            cloudSea.Sky = sky;
            cloudSea.Enabled = CloudSea.EnabledFor(shell.Settings);
        }

        /// <summary>Weather, creatures, geysers, volcano smoke, falls, campfires and flames.</summary>
        private static void AddWeatherAndNatureFx(AppShell shell, GameObject root, GameBootstrap boot, Camera cam)
        {
            // Weather overlay (screen wash + lightning, M27 polish).
            var weather = root.AddComponent<WeatherFx>();
            weather.Game = boot;
            weather.Camera = cam; // #3923: the washes follow the camera's cell, not the body's head

            // In-world 3D rain + storm fog (P7 weather rest).
            var weather3d = root.AddComponent<WeatherFx3D>();
            weather3d.Game = boot;
            weather3d.Cam = cam;
            weather3d.Particles = shell.Settings.AtmosphereEffect(shell.Settings.WeatherParticles, cheap: true); // #2399

            // Procedural creatures / fauna (World systems §12).
            var creatures = root.AddComponent<CreatureView>();
            creatures.Game = boot;
            creatures.ReducedEffects = shell.Settings.ReducedEffects; // pulls the rig detail distances in

            // Geyser vents (#3275): steady steam within 96 blocks, random eruptions within 48 (the world's marker index).
            var geysers = root.AddComponent<GeyserView>();
            geysers.Game = boot;

            // Volcano craters smoke (#3277): a tall wind-bent column over every crater in reach (the far terrain's generator).
            var volcanoSmoke = root.AddComponent<VolcanoSmokeView>();
            volcanoSmoke.Game = boot;

            // Waterfall mist: spray rising off the impact wherever water falls more than three blocks.
            var waterfalls = root.AddComponent<WaterfallMistView>();
            waterfalls.Game = boot;

            // Lavafall embers + heat-haze: the molten counterpart, wherever lava falls more than three blocks.
            var lavafalls = root.AddComponent<LavaFallView>();
            lavafalls.Game = boot;

            // Campfire sparks + a thin smoke column over every lit campfire within 24 blocks (#2821).
            var campfires = root.AddComponent<CampfireFx>();
            campfires.Game = boot;

            // Flames (#4518, #4521): the fire of a burning cell, a campfire, a torch and a lantern as flame cards.
            var flames = root.AddComponent<FlameView>();
            flames.Game = boot;

            // What goes with a spreading fire (#4520): sparks, dark smoke, a flickering light, a last puff.
            var fireFx = root.AddComponent<FireFx>();
            fireFx.Game = boot;
            fireFx.Flames = flames;
        }

        /// <summary>Ship decor and damage, the soundscapes of ships, plants, landmarks and places, and the ship build sweep.</summary>
        private static void AddShipDecorAndSoundscapes(GameObject root, GameBootstrap boot, Camera cam)
        {
            // Ship-station decor (cockpit console + holo map, medbay tank, terminals, workshop sparks).
            var stationDecor = root.AddComponent<StationDecorView>();
            stationDecor.Game = boot;
            stationDecor.Camera = cam;

            // Interior ship-damage dressing (sparks below 50% hull, emergency light + alarm below 25%).
            var shipDamage = root.AddComponent<ShipDamageView>();
            shipDamage.Game = boot;
            shipDamage.Camera = cam;

            // #3247: the ship as a place, by ear — the design hum, module emitters, cooling ticks, the idle hum outside.
            var shipSound = root.AddComponent<ShipSoundscapeView>();
            shipSound.Game = boot;
            shipSound.Camera = cam;

            // #3358/#3367: Soaniri's singing plants hum — the nearest three, silent while a Soundrak is near.
            var singingPlants = root.AddComponent<SingingPlantsView>();
            singingPlants.Game = boot;
            singingPlants.Camera = cam;

            // #3494: world sound emitters — a landmark that sings across a valley, louder as the player comes closer.
            var soundEmitters = root.AddComponent<SoundEmitterView>();
            soundEmitters.Game = boot;
            soundEmitters.Camera = cam;
            root.AddComponent<PlaceAmbienceView>().Game = boot; // the lively places: the bed of the place the player stands in
            root.AddComponent<PlaceSignView>().Game = boot;     // … and the signs beside its doors
            root.AddComponent<PlaceFarView>().Game = boot;      // … and its smoke and lights from afar
            root.AddComponent<PlaceClockView>().Game = boot;    // … and the running dials of its clock tower (#4211)
            root.AddComponent<StationScreenView>().Game = boot; // … and, aboard a station, its console screens are on

            // #3497: the far silhouette of this world's landmarks, beyond the streamed chunks.
            var landmarkSilhouettes = root.AddComponent<LandmarkSilhouetteView>();
            landmarkSilhouettes.Game = boot;

            // Ship-restamp materialize sweep (holo ring + shimmer when the hull is swapped at a pad).
            var shipBuild = root.AddComponent<ShipBuildFx>();
            shipBuild.Game = boot;
        }

        /// <summary>URP post-processing, the ore scan, thermal vision, auroras, heat shimmer and the sky bodies.</summary>
        private static void AddPostAndOverlays(AppShell shell, GameObject root, GameBootstrap boot, Camera cam, PlayerController pc,
            RemotePlayers remotes)
        {
            // URP post-processing volume (bloom/tonemap/vignette/grade + menu blur); no-op under Built-in RP.
            var urpPost = root.AddComponent<UrpScenePost>();
            urpPost.Game = boot;
            urpPost.ReducedEffects = shell.Settings.ReducedEffects; // skip alarm/damage pulses + bursts
            urpPost.Preset = shell.Settings.Preset;                 // gates lens flare (Medium+) / motion blur (High+)
            urpPost.LensFlareEnabled = shell.Settings.LensFlare;
            urpPost.MotionBlurEnabled = shell.Settings.MotionBlur;
            urpPost.Brightness = shell.Settings.Brightness; // global scene brightness (post-exposure)
            GameLook.Style = shell.Settings.LookStyle;      // the look slider (realistic … candy)
            urpPost.Cosiness = shell.Settings.Cosiness;     // #2820: the cosiness slider (warmth, softness, glow)

            // Terrain-scanner overlay (Feature 40): through-wall ore glow markers after a scan pulse.
            var oreScan = root.AddComponent<OreScanView>();
            boot.Views.OreScan = oreScan;
            oreScan.Game = boot;
            oreScan.Player = pc; // the scan wave starts at the player (#2153)

            // Infrared overlay for the upgraded binoculars: cold-graded frame + through-terrain contact blobs.
            // Idle (and free) until BinocularOptic switches it on.
            var thermal = root.AddComponent<ThermalVision>();
            boot.Views.Thermal = thermal;
            thermal.Game = boot;
            thermal.Camera = cam;
            thermal.Remotes = remotes;
            thermal.ReducedEffects = shell.Settings.ReducedEffects; // keep the contacts, drop the screen grade
            pc.Thermal = thermal;

            // Night auroras on cold worlds ("Welten reicher" W-R4).
            var aurora = root.AddComponent<AuroraView>();
            aurora.Game = boot;

            // Heat-haze shimmer on hot worlds: a depth-faded screen warp over the far field (URP only).
            var heat = root.AddComponent<HeatShimmer>();
            heat.Game = boot;
            heat.Camera = cam;

            // Orbital bodies in the planet sky (moons/neighbour planets/landable asteroids — no stations),
            // each on its own deterministic per-planet sky cycle.
            var skyBodies = root.AddComponent<SkyBodiesView>();
            skyBodies.Game = boot;
        }

        /// <summary>The player's block and weapon effects, other players' effects, decals and the lift ride.</summary>
        private static void AddPlayerFx(GameObject root, GameBootstrap boot, Camera cam, PlayerController pc, RemotePlayers remotes)
        {
            // Block selection outline + mining/placing particle feedback (M27 polish).
            var miningFx = root.AddComponent<MiningFx>();
            boot.Views.Mining = miningFx;
            miningFx.Game = boot;
            miningFx.Camera = cam;
            miningFx.Player = pc; // the outline asks the player rig for the very cell a click would take (#1353)

            // Missing hull cells of the parked ship, outlined in the world while the repair panel is up (#1368).
            var hullBreach = root.AddComponent<HullBreachView>();
            hullBreach.Game = boot;
            root.AddComponent<RoomReflections>().Game = boot; // #3057: High (desktop) — glossy room faces show the room
            root.AddComponent<CabinLamps>().Game = boot; // Medium and High (desktop): a cabin's lamps light it as lamps

            // Flora spawn/regrow cue: a growing sprout marks a harvested cell while its plant regrows.
            var floraGrowthFx = root.AddComponent<FloraGrowthFx>();
            floraGrowthFx.Game = boot;

            // Tool/weapon VFX (beam + muzzle flash + impact sparks, drill sparks).
            var weaponFx = root.AddComponent<WeaponFx>();
            pc.Weapons = weaponFx;
            remotes.Weapons = weaponFx; // remote jetpack thrust flames

            // Other players' shots, swings, drilling, scans and every confirmed gadget outcome (#2158).
            var remoteFx = root.AddComponent<FxRemote>();
            remoteFx.Game = boot;
            remoteFx.Remotes = remotes;
            remoteFx.Player = pc;
            var weaponBeams = root.AddComponent<BeamWeaponView>(); // #3898: other players' held beams, and the server's stop of the own one
            weaponBeams.Game = boot;
            weaponBeams.Remotes = remotes;
            weaponBeams.Player = pc;
            root.AddComponent<FxDecals>().Game = boot; // #3058: High (desktop) — scorch marks and craters on the block faces
            root.GetComponent<LiftView>().Player = pc; // #2266: a player on a platform rides along
        }

        /// <summary>How many light-shaft cards (#2402) a preset affords: High 12, Medium 6, Potato/Low none — and 0
        /// when the player switched the effect off, or while the volumetric sun light draws the real beams (#3060: no
        /// double beams; <see cref="HighDetails.Configure"/> has run inside <c>ClientSettings.Apply</c> by then).</summary>
        public static int ShaftCardsFor(ClientSettings s)
        {
            if (!s.AtmosphereEffect(s.LightShafts, cheap: false) || HighDetails.VolumetricLight)
            {
                return 0;
            }

            return s.Preset >= QualityPreset.High ? 12 : 6;
        }

        private static int Rgb(Color c)
            => (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
    }
}
