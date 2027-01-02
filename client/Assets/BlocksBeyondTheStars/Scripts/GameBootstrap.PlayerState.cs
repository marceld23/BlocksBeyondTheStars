// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// GameBootstrap's local player state (#2912): vitals, aboard / EVA / return-to-ship, respawn, the Bio lab,
    /// inventory, equipment, cargo, unlocks and achievements, and OnPlayerState, which fills them from the server. The
    /// mirrored state and its rules live in the Unity-free <see cref="PlayerClientState"/> (#4320); the members here
    /// forward to it under their old names. Positions (Unity vectors) and the frame- and clock-based members stay here.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The player state (#4320). A field initializer, so it exists before <see cref="Start"/> runs.</summary>
        private readonly PlayerClientState _player = new PlayerClientState();

        // Latest authoritative player vitals for the HUD.
        public float Health => _player.Health;
        public float Oxygen => _player.Oxygen;
        public float SuitEnergy => _player.SuitEnergy;
        public float Hunger => _player.Hunger;

        /// <summary>True while the suit's climate control is fighting extreme heat/cold/vacuum (#666) —
        /// the HUD colors the energy bar and names the drain; server-authoritative.</summary>
        public bool SuitClimateActive => _player.SuitClimateActive;

        /// <summary>Our own stealth cloak is up (#2291) — server-authoritative (it needs the worn suit and energy, and drops
        /// when either runs out). The HUD gear strip lights the cloak from it; its sound plays when this flips.</summary>
        public bool Stealthed => _player.Stealthed;

        /// <summary>The exposure meter 0..1 (2026-09, Titas) and whether it is running / counting heat — server-authoritative.</summary>
        public float Exposure => _player.Exposure;
        public bool ExposureActive => _player.ExposureActive;
        public bool ExposureHot => _player.ExposureHot;

        /// <summary>Valuma's mood (2026-09): the music darkens after a long stay — server-authoritative.</summary>
        public bool Uneasy => _player.Uneasy;

        /// <summary>Which life support keeps us breathing (#794): 0 none (own tank / the world's air),
        /// 1 ship cabin, 2 station, 3 base (zone cube or sealed room). Server-authoritative — the client
        /// cannot mirror the sealed-room fill locally; 0 on servers older than this field.</summary>
        public byte LifeSupportSource => _player.LifeSupportSource;

        /// <summary>Our own player id (from the join handshake), used to pick our state out of broadcasts.</summary>
        public string LocalPlayerId => _player.LocalPlayerId;

        /// <summary>Friendly current location ("System · Planet") for the HUD.</summary>
        public string LocationName { get; private set; } = string.Empty;

        /// <summary>The id of the body we are on ("sys0-p1"; the join and every world reset carry it) — what the per-world
        /// colours that hash the body's id are built from (the colour harmony, terrain generation 48). Empty from an
        /// older server.</summary>
        public string LocationId { get; private set; } = string.Empty;
        public string StationName => _player.StationName; // non-empty while boarded on a station
        public string CurrentStationId => _player.CurrentStationId; // id of the boarded station (for in-station rename)

        /// <summary>AI-core tier of the active ship (1 = bare VEGA, 2 = Mk2, 3 = Mk3) — gates the autopilot.</summary>
        public int AiCoreTier => _player.AiCoreTier;

        /// <summary>True while the basic training runs (#2469: the tutorial pack) — the Character tab offers "skip tutorial" then,
        /// "restart tutorial" otherwise. Since #2462 the server reports it on every VEGA line
        /// (<c>ShipAiLine.TutorialActive</c>), whatever the chip shows; an older server is read from the chip's key.</summary>
        public bool OnboardingActive { get; private set; }

        /// <summary>Whether we're currently inside the ship (authoritative; enables cargo crafting).</summary>
        public bool Aboard => _player.Aboard;
        public bool InEva => _player.InEva; // server-authoritative: floating outside the ship in space

        /// <summary>When set, the on-foot player floats in zero-g instead of falling — <see cref="PlayerController"/>
        /// drops gravity. Mirrors the server's <c>AboveAtmosphere</c> flag: above a planet's atmosphere line (item 10 —
        /// a tower, or since #578 a high summit) or, on a player station, outside its gravity box (#1485/#1842). See
        /// <see cref="OnFootAbovePlanet"/> for the planet case alone.</summary>
        public bool OnFootInSpace
        {
            get => _player.OnFootInSpace;
            set => _player.OnFootInSpace = value;
        }

        /// <summary>#2276: zero-g above a PLANET's atmosphere line — not a station's. Above a planet the suit sinks gently
        /// when no vertical control is held (a way back down that needs no knowledge) and the HUD shows the ZERO-G badge;
        /// a station's zero-g keeps hovering in place.</summary>
        public bool OnFootAbovePlanet => OnFootInSpace && string.IsNullOrEmpty(StationName);

        /// <summary>Zero-g construction mode on the boarded player station (#1842), server-authoritative and
        /// session-only. While set, <see cref="OnFootInSpace"/> is a chosen float rather than a drift over the
        /// deck's edge: the HUD shows a badge and the toggle hints instead of the atmosphere wording.</summary>
        public bool StationZeroG => _player.StationZeroG;

        /// <summary>Fleet-admin observer mode (issue #487), server-authoritative. The controller switches to
        /// free flight without collision, the HUD hides the hotbar/viewmodel and shows the SPECTATOR badge.
        /// Never set locally: invisibility is the server's decision, and the client only reflects it.</summary>
        public bool Spectating => _player.Spectating;

        /// <summary>True while <see cref="Spectating"/> means "fallen and watching" (#3765, the death rule of a Hard
        /// Survival world) rather than the admin's observer mode: the server uses the same state for both, but a fallen
        /// player is no observer — no OBSERVER badge and none of the two observer lines (the second one replaced "You
        /// are back on your feet"). Set by the <c>RespawnOptions</c> that says <c>Fallen</c>, which the server sends
        /// before the state update that starts the watching; over when the watching is.</summary>
        public bool WatchingFallen => _player.WatchingFallen;

        /// <summary>A deferred death: the reason shows under the choice modal. A fall (#3765) has no modal — the player
        /// watches from here on (<see cref="WatchingFallen"/>).</summary>
        private void OnRespawnOptions(BlocksBeyondTheStars.Networking.Messages.RespawnOptions m)
        {
            LastMessage = ServerMessageText(m.Reason);
            _player.OnRespawnOptions(m);
        }

        /// <summary>This world allows free flight (Creative/Sandbox, or the <c>/fly</c> cheat) —
        /// server-authoritative. Only while this is set does double-tapping jump toggle flight.</summary>
        public bool CanFly => _player.CanFly;

        /// <summary>#3924: the frame the own figure last swam (the chest in water, the body on its controller) — the controls
        /// line names the swim keys meanwhile. Frame-stamped like the bare-hand hint's frame (#3914), so a rig that stops
        /// updating never leaves the hint up.</summary>
        public int SwimmingFrame { get; set; } = -10;

        /// <summary>#3924: whether the own figure swims this frame (<see cref="SwimmingFrame"/> is current).</summary>
        public bool Swimming => SwimmingFrame >= Time.frameCount - 1;

        /// <summary>#4028: the frame the own figure last floated at the water's open surface — where a double-tap of Jump
        /// flies, so the controls line names it there. Frame-stamped like <see cref="SwimmingFrame"/>.</summary>
        public int SwimSurfaceFrame { get; set; } = -10;

        /// <summary>#4028: whether the own figure floats at the surface this frame (<see cref="SwimSurfaceFrame"/> is current).</summary>
        public bool SwimmingAtSurface => SwimSurfaceFrame >= Time.frameCount - 1;

        /// <summary>#2286: the <see cref="WorldTime"/> at which "Back to my ship" is ready again, from the server's last
        /// state update (the server sends the seconds left; the pause menu counts them down between updates). On the
        /// world clock, not <c>Time.time</c>: the server's cooldown runs on its uptime, which stands still while the
        /// world is held — and the pause menu that shows this countdown is exactly what holds it in singleplayer.</summary>
        private float _returnToShipReadyAt;

        /// <summary>Seconds until "Back to my ship" may be used again; 0 when it is ready (#2286). Frozen with the world.</summary>
        public float ReturnToShipCooldownLeft => Mathf.Max(0f, _returnToShipReadyAt - _worldClock.Now);

        /// <summary>#2559: the <c>Time.realtimeSinceStartup</c> at which the fight stops blocking "Back to my ship", from the
        /// server's last state update (or its last refusal). REAL time, unlike the cooldown: the server's fight grace keeps
        /// running while the pause menu holds the world (#2558), and that menu is where this countdown is shown.</summary>
        private float _returnToShipFightUntil;

        /// <summary>Seconds a fight still blocks "Back to my ship"; 0 when none does (#2559). Runs on while the world is held.</summary>
        public float ReturnToShipFightLeft => Mathf.Max(0f, _returnToShipFightUntil - Time.realtimeSinceStartup);

        /// <summary>#2559: a robber waits for the player's answer — "Back to my ship" is blocked without a countdown (the
        /// hold-up ends with the answer, not with a clock). From the server's last state update.</summary>
        public bool ReturnToShipRobberWaiting => _player.ReturnToShipRobberWaiting;

        /// <summary>#2559: bumped when the server puts the player back aboard through "Back to my ship" (the
        /// <c>@srv.return_ship.done</c> snap) — the pause menu closes on it, and only on it.</summary>
        public int ReturnToShipArrivals => _player.ReturnToShipArrivals;

        /// <summary>#2559: bumped on every refused "Back to my ship" (<c>ActionRejected</c> with action "return_ship"); the
        /// open pause menu shows <see cref="ReturnToShipRefusalText"/> instead of closing.</summary>
        public int ReturnToShipRefusals => _player.ReturnToShipRefusals;

        /// <summary>#2559: the last refusal of "Back to my ship", localized — shown inside the pause menu.</summary>
        public string ReturnToShipRefusalText => _player.ReturnToShipRefusalText;

        /// <summary>Whether the pause menu offers "Back to my ship" right now (#2286): the world rule is on (an older server
        /// never sends it and gets no button — it would drop the intent anyway) and the player is on foot — not aboard,
        /// not flying or in EVA, not driving, not riding a train, not observing. The server checks all of it again, plus
        /// the gates the client cannot see (own ship landed here, not in a fight, not falling, the cooldown).</summary>
        public bool ReturnToShipOffered
            => Rules != null && string.Equals(Rules.ReturnToShip, "On", System.StringComparison.Ordinal)
               && !Aboard && !SpaceViewActive && !InEva && !InVehicle && string.IsNullOrEmpty(InTrain)
               && !Spectating
               && !Visiting; // #2725: a guest in a friend's ship goes home with "back to my ship" (U), not this landed-ship trip

        /// <summary>World position of the player's ship (for the HUD minimap / compass), once known.</summary>
        public Vector3? ShipPosition { get; private set; }

        /// <summary>The player's achievements with live progress, as last sent by the server (authoritative —
        /// the client never counts anything itself). Empty until the join snapshot arrives.</summary>
        public NetAchievement[] Achievements => _player.Achievements;

        /// <summary>The player's raw lifetime counters (blocks mined, worlds visited, blueprints researched …)
        /// as last sent with the achievement list — the "Journey" figures on the Progress page (#1103).</summary>
        public System.Collections.Generic.Dictionary<string, int> AchievementCounters => _player.AchievementCounters;

        /// <summary>The authoritative spawn the server reported for us; the rig snaps to it once.</summary>
        public Vector3? ServerSpawn { get; private set; }

        /// <summary>Set when the server respawns us (death) — the player controller snaps the camera/body
        /// to this point (the ship's heal-tank) on the next frame, then clears it.</summary>
        public Vector3? RespawnTarget;

        /// <summary>#3458: the spot the server set us down at when we left a train. Unlike <see cref="RespawnTarget"/> it
        /// never holds the body in the settle freeze ("Stabilisiere Position") — the surroundings are streamed; a walk-off
        /// keeps its own spot when the two agree (<see cref="TrainExitRules.SnapToServer"/>).</summary>
        public Vector3? TrainExitTarget;

        /// <summary>True while the "Du bist gestorben" / "Das Schiff wurde zerstört" prompt is up after a
        /// death or ship destruction. The server has already respawned us; the client holds the world
        /// reveal (on-foot settle) and the space-view landing teardown until the player clicks "Weiter",
        /// so the player/ship only re-appears once they confirm. Set/cleared by <see cref="RespawnPrompt"/>.</summary>
        public bool AwaitingRespawnConfirm;

        /// <summary>True while a server maintenance-restart countdown is running (set/cleared by
        /// <see cref="MaintenanceUi"/>). The disconnect screen reads it to tell a planned restart
        /// ("reconnect shortly") apart from an unexpected connection loss.</summary>
        public bool MaintenanceRestartPending;

        /// <summary>The bio lab on the client (#2201-#2206): the sample case, the running effects, the research book.</summary>
        public BioClientState Bio { get; } = new BioClientState();

        /// <summary>What the bio lab last answered, and a counter that goes up with every answer (the lab panel shows it once).</summary>
        public BioLabResult LastBioLabResult => _player.LastBioLabResult;
        public int BioLabResultCount => _player.BioLabResultCount;

        // Latest authoritative inventory (personal + ship cargo) for the UI.
        public NetItemStack[] Personal => _player.Personal;

        /// <summary>The worn suit gear by <c>EquipSlot</c> index (#2110) — the only gear that works.</summary>
        public NetItemStack[] Equipment => _player.Equipment;

        /// <summary>How many personal slots the server keeps (#2110: 36 = quick-bar 9 + backpack 27; a server from
        /// before the slots sends 0 and the classic 24 is assumed).</summary>
        public int PersonalSlots => _player.PersonalSlots;

        /// <summary>The item worn in an equipment slot, or empty.</summary>
        public string ItemInEquipSlot(int slot) => _player.ItemInEquipSlot(slot);

        /// <summary>True while the gear is worn in one of the suit's slots (#2110) — what every suit effect reads.</summary>
        public bool Wears(string key) => _player.Wears(key);

        /// <summary>#3339: true while a lamp the lamp key switches is worn — the suit lamp, or a night-sight lamp (the Ressaw
        /// lamp, whose night sight the server keeps running while it shines). The server's rule:
        /// <see cref="BlocksBeyondTheStars.Shared.State.SuitEquipment.IsLamp"/>.</summary>
        public bool WearsLamp() => _player.WearsLamp(Content);

        /// <summary>#4928: true while a worn lamp throws a beam, so every lamp but the light stones.</summary>
        public bool WearsBeamLamp() => _player.WearsBeamLamp(Content);

        /// <summary>#4928: what shines with the lamp key <paramref name="on"/>: the worn light stones, a lamp's beam or nothing.</summary>
        public BlocksBeyondTheStars.Shared.State.LampShine LampShine(bool on) => _player.LampShine(Content, on);

        /// <summary>#4928: whether light stones are worn. They win over every other lamp.</summary>
        public bool WearsLightStones() => _player.WearsLightStones(Content);

        /// <summary>#4930: true while the full Aquaris armour is worn. What it does in water:
        /// <see cref="BlocksBeyondTheStars.Shared.State.AquarisSuitRules"/>.</summary>
        public bool WearsAquarisSuit() => _player.WearsAquarisSuit(Content);

        /// <summary>#4930: whether the cell is in water itself, not in oil, lava, Ressaw, the red fluid or a gas sea. With
        /// <paramref name="whenDry"/> a dry cell counts as well (a view that is just leaving the water).</summary>
        public bool IsPlainWaterAt(Vector3 point, bool whenDry = false)
            => World != null && Content != null && BlocksBeyondTheStars.Shared.State.AquarisSuitRules.IsWater(
                Content.BlockById(World.GetBlock(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y), Mathf.FloorToInt(point.z))),
                wet: whenDry || IsWaterAt(point));

        /// <summary>#4917: true while worn gear has a rocket (the jetpack).</summary>
        public bool WearsThrust() => _player.WearsThrust(Content);

        /// <summary>#4917: true while worn gear has a wing (the glider).</summary>
        public bool WearsWing() => _player.WearsWing(Content);

        /// <summary>Maximum suit oxygen with the tank currently worn — the HUD bar's full mark (#1270). The
        /// bar used to divide by a flat 100, so a Tank III's 300 sat pinned at "full" until two thirds were gone.</summary>
        public float SuitOxygenMax => _player.SuitOxygenMax;

        /// <summary>Maximum suit energy with the gear currently worn (#2297: 150 with the suit battery) — the HUD energy
        /// bar's full mark, the same formula the server fills and clamps to.</summary>
        public float SuitEnergyMax => _player.SuitEnergyMax;

        /// <summary>#4536: what the installed body parts add up to.</summary>
        public BlocksBeyondTheStars.Shared.State.BodyStats BodyStats => _player.Body;

        /// <summary>The cooldown of weapons and fists: preparation and reflex booster together, the server's formula — a client
        /// with another rhythm shows swings the server drops (#4526).</summary>
        public float SwingCooldownFactor => BlocksBeyondTheStars.Shared.State.BodyUpgrades.CooldownFactor(Bio.Effects, _player.Body);

        /// <summary>#4542: the pause between two digging hits, as a share of the plain one — the mining preparation and the
        /// synthetic muscles together.</summary>
        public float DigPaceFactor => BlocksBeyondTheStars.Shared.State.BodyUpgrades.DigPaceFactor(Bio.Effects, _player.Body);

        /// <summary>How much brighter the dark is (0..1): the preparation, the lamp or the Night Eyes, whichever is stronger.</summary>
        public float NightSightStrength => BlocksBeyondTheStars.Shared.State.BodyUpgrades.NightSight(Bio.NightSight, _player.Body);

        /// <summary>The item keys of the worn gear — what the lab changed on a piece rides in its key (#2206).</summary>
        public IEnumerable<string> WornKeys() => _player.WornKeys();
        public NetItemStack[] Cargo => _player.Cargo;

        /// <summary>The hold as the guided path counts it (#4870): as it was when the player was last aboard. Never for what can
        /// be crafted right now — that is <see cref="Cargo"/>.</summary>
        public NetItemStack[] PathCargo => _player.Hold.Stacks;

        /// <summary>Item gains since the last HUD drain, aggregated per inventory update — the HUD
        /// pickup feed (#745) consumes these. Base item key + amount gained.</summary>
        public Queue<(string Item, int Gained)> PickupGains => _player.PickupGains;

        /// <summary>Blueprint keys whose knowledge threshold a knowledge gain just crossed — the HUD
        /// research toast (#763) consumes these. Unlike pickups they survive menus and flight: newly
        /// being ABLE to research something is rare enough to announce a little late rather than drop.</summary>
        public Queue<string> ResearchAvailable => _player.ResearchAvailable;

        /// <summary>#2597: achievement keys just unlocked — the HUD's celebration banner (the research toast's slot) consumes
        /// these after any waiting research, one at a time with the success sound. Like research they survive menus and
        /// flight (the banner waits for the HUD); at most <see cref="AchievementBannerQueueCap"/> wait.</summary>
        public Queue<string> AchievementsUnlocked => _player.AchievementsUnlocked;

        /// <summary>#3082: achievements whose reward did not fit yet, with the slots it still needs — the celebration slot shows
        /// "reward waiting" with the reward and the slots to free (after the unlocks). The server sends each once and hands the
        /// reward over by itself as soon as there is room.</summary>
        public Queue<(string Key, int Slots)> AchievementRewardsWaiting => _player.AchievementRewardsWaiting;

        /// <summary>#2597: the most achievement banners that wait at once (a burst beyond that is not replayed one by one).</summary>
        public const int AchievementBannerQueueCap = PlayerClientState.AchievementBannerQueueCap;

        /// <summary>#3082: an item's display name for the reward lines (rewards are plain items: no custom form, no species).</summary>
        internal string RewardItemName(string item) => BlocksBeyondTheStars.Shared.Localization.ItemNames.Display(Localizer, item);

        /// <summary>#3082: a localized text, or the key itself while no localizer is loaded (never null).</summary>
        internal string RewardText(string key) => Localizer?.Get(key) ?? key;

        /// <summary>#3082: an achievement's display name — never a raw key: a nameless one reads as "Achievements".</summary>
        internal string AchievementDisplayName(string key)
        {
            string nameKey = $"achv.{key}.name";
            string name = Localizer?.Get(nameKey);
            return string.IsNullOrEmpty(name) || name == nameKey || name == $"[{nameKey}]" ? RewardText("ui.achv.title") : name;
        }

        /// <summary>Total slots in the ship's cargo hold (capacity), so the cargo tab can show "used/total". 0
        /// when not aboard (the cargo list is empty then).</summary>
        public int CargoSlots => _player.CargoSlots;

        /// <summary>Blueprint keys the player has unlocked (synced from the server) — drives craftable/locked UI.</summary>
        public System.Collections.Generic.HashSet<string> UnlockedBlueprints => _player.UnlockedBlueprints;

        /// <summary>Minigame keys the player has downloaded from data cubes (synced from the server) — drives
        /// the Arcade collection menu. Mirrors <see cref="UnlockedBlueprints"/>.</summary>
        public System.Collections.Generic.HashSet<string> UnlockedGames => _player.UnlockedGames;

        /// <summary>Set when a new data-cube minigame arrives but the Arcade hasn't been opened since — the menu
        /// badges the Arcade entry while true. Cleared by <see cref="MarkArcadeSeen"/> when the Arcade is opened.</summary>
        public bool NewArcadeUnseen => _player.NewArcadeUnseen;
        public void MarkArcadeSeen() => _player.MarkArcadeSeen();

        /// <summary>The last cell the player tried to mine (set by the controller) — if the server rejects the
        /// dig as already-empty, the client clears its ghost block there to heal a stale chunk view (B32).</summary>
        public Vector3Int LastMineCell;

        /// <summary>The item key in a personal inventory slot, or empty if none.</summary>
        public string ItemInSlot(int slot) => _player.ItemInSlot(slot);

        /// <summary>The stack size in a personal inventory slot, or 0 if the slot is empty (#744).</summary>
        public int CountInSlot(int slot) => _player.CountInSlot(slot);

        private void OnPlayerState(BlocksBeyondTheStars.Networking.Messages.PlayerStateUpdate m)
        {
            // Only our own authoritative state drives the HUD and the one-time spawn snap.
            if (!_player.IsOwn(m))
            {
                return;
            }

            Bio.OnPlayerState(m); // #2202: the running status effects and the shield cushion
            LastHit.Observe(m.LastHitSeq, m.LastHitEntityId, m.LastHitFromX, m.LastHitFromY, m.LastHitFromZ, Time.time); // #2564: before the health, which the HUD reads
            var changes = _player.OnPlayerState(m); // the vitals, aboard / EVA, watching, zero-g, the atmosphere line, the station
            if ((changes & PlayerStateChanges.CloakCue) != 0)
            {
                ClientAudio.Instance?.Cue(m.Stealthed ? "stealth_on" : "stealth_off"); // #2291: the server's answer, not the key
            }

            if (m.LifeSupportSource == 2 && _stationAirWarning.Length > 0 && LastMessage == _stationAirWarning)
            {
                // #1836: the station reports the pocket sealed again — the hull-open banner has no lifetime of its own
                // and would stay pinned over a breathing player until the next server line replaced it.
                LastMessage = string.Empty;
                _stationAirWarning = string.Empty;
            }
            // Comfort: auto-stow loose materials into the cargo hold the moment you board the ship (off by
            // default — opt in via Settings). Fires only on the not-aboard → aboard edge, and reuses the same
            // server-authoritative bulk "stow all" intent the cargo tab's button sends.
            if ((changes & PlayerStateChanges.Boarded) != 0 && Settings != null && Settings.AutoStowOnBoard)
            {
                Network?.SendMoveCargoItem(toCargo: true, item: string.Empty, bulkAll: true, quiet: true);
            }

            if (_structures.OnRide(m.InSpeeder, m.InTrain, m.TrainSeat)) // #2113: the speeder, the train frame and the seat
            {
                TrainExitTarget = new Vector3(m.X, m.Y, m.Z); // #2113/#3458: set down beside the wagon — no settle freeze
            }

            // Observer mode (issue #487): the line says which mode this is — the visual difference (no hotbar, free flight)
            // is easy to mistake for a bug otherwise. A fallen player (#3765) has the banner for that (FallenView).
            if ((changes & PlayerStateChanges.AnnounceSpectating) != 0)
            {
                LastMessage = Localizer?.Get(m.Spectating ? "hud.observer.on" : "hud.observer.off") ?? LastMessage;
            }

            _returnToShipReadyAt = _worldClock.Now + m.ReturnToShipCooldownSeconds; // #2286: 0 from the server = ready now; world clock, so it freezes with the hold
            _returnToShipFightUntil = Time.realtimeSinceStartup + Mathf.Max(0f, m.ReturnToShipFightSeconds); // #2559: real time — the grace runs on through the hold (#2558)
            AnnouncePlace(m, changes);
            ServerSpawn ??= new Vector3(m.X, m.Y, m.Z);
        }

        /// <summary>The lines and the snap of a state update's place: zero-g construction mode on a player station (#1842)
        /// has its own hints, worded for the station, which replace the planet's "left the atmosphere" line for the float
        /// that comes with the flip; boarding or leaving a space station is a server-side teleport, so the body snaps to the
        /// new authoritative position — otherwise the player stayed where they were and appeared to "land on the planet".</summary>
        private void AnnouncePlace(BlocksBeyondTheStars.Networking.Messages.PlayerStateUpdate m, PlayerStateChanges changes)
        {
            if ((changes & PlayerStateChanges.ZeroGChanged) != 0)
            {
                LastMessage = m.StationZeroG
                    ? string.Format(Localizer?.Get("hud.station.zero_g.on") ?? "Construction mode: zero gravity. Press {0} to walk again.",
                        InputMap.Glyph(InputAction.ToggleStationZeroG))
                    : Localizer?.Get("hud.station.zero_g.off") ?? LastMessage;
            }

            // #2276: the planet's line only. A station's float has its own server line that names the controls
            // (srv.station.zero_g) — the atmosphere wording was wrong there and could bury it.
            if ((changes & PlayerStateChanges.AnnounceAtmosphere) != 0)
            {
                LastMessage = m.AboveAtmosphere
                    ? AtmosphereLeftToast()
                    : Localizer?.Get("hud.atmosphere.entered") ?? LastMessage;
            }

            if ((changes & PlayerStateChanges.StationChanged) != 0)
            {
                RespawnTarget = new Vector3(m.X, m.Y, m.Z);
            }
        }

        /// <summary>#2276: the toast for floating up past a planet's atmosphere line — what happened, then the controls
        /// that bring you back (the old line only said "zero gravity", and a child who climbed a summit into space did not
        /// know what to press). Two keys so the long-translated first half stays valid in every language.</summary>
        private string AtmosphereLeftToast()
        {
            string left = Localizer?.Get("hud.atmosphere.left") ?? "You have left the atmosphere — zero gravity";
            string controls = Localizer?.Get("hud.atmosphere.controls")
                              ?? "Let go to drift slowly down · hold {0} to sink faster · {1} rises";
            return left + "  ·  " + string.Format(controls, LocomotionGlyph(jump: false), LocomotionGlyph(jump: true));
        }

        /// <summary>#2276: the on-screen label of the fixed Jump / Crouch control for the device in hand. They are not
        /// rebindable <see cref="InputAction"/>s, so <see cref="InputMap.Glyph"/> cannot name them: the pad's bottom /
        /// right face button (GamepadInputSource), the touch JUMP / DOWN buttons, else the keyboard keys
        /// DesktopInputSource reads (Space, Ctrl or C).</summary>
        private string LocomotionGlyph(bool jump)
        {
            switch (InputMap.ActiveDevice)
            {
                case InputDeviceKind.Gamepad:
                    return InputMap.PadGlyph(jump ? KeyCode.JoystickButton0 : KeyCode.JoystickButton1) ?? string.Empty;
                case InputDeviceKind.Touch:
                    return Localizer?.Get(jump ? "ui.touch.jump" : "ui.touch.down") ?? string.Empty;
                default:
                    return Localizer?.Get(jump ? "ui.key.jump_keys" : "ui.key.crouch_keys") ?? (jump ? "Space" : "Ctrl/C");
            }
        }

        /// <summary>Whether a blueprint may say "you know enough for it": never a hidden one, and on the guided path only one of
        /// the path (#4871).</summary>
        private bool BlueprintAnnounced(BlueprintDefinition bp, ICollection<string> known)
            => Network.IsBlueprintShown(bp, known) && GuidedMenu.Announces(bp.Key, _story.GuidedPath, Content);

        /// <summary>Start's subscriptions for the player's own state: vitals, inventory, ship placement, the bio lab,
        /// unlocks, achievements and respawn. Called once from <see cref="Start"/>, before the transport connects.</summary>
        private void WirePlayerState()
        {
            Network.PlayerStateUpdated += OnPlayerState;
            Network.InventoryUpdated += Bio.OnInventory; // #2201: the sample case rides the inventory update
            Network.InventoryUpdated += m =>
            {
                // The pickup feed (#745: the join's first update is the baseline, gains while a menu is open are dropped),
                // the inventory, worn gear and cargo, the blueprints (#1535: an omitted list is "unchanged"), the research
                // toast (#763) and the knowledge total — the rules live in PlayerClientState.
                _player.OnInventory(m, MenuOpen, Content, BlueprintAnnounced);
                ObserveCredits(m.Credits); // #4227 the wallet; #4236 a change after the join's baseline raises CreditsChanged
            };
            Network.ShipPlacementReceived += m => ShipPosition = new Vector3(m.X, m.Y, m.Z);
            Network.BioBookReceived += Bio.OnBook; // #2203: the research book
            Network.BioLabResultReceived += m => _player.OnBioLabResult(m);
            Network.BeamTeleportedReceived += m => RespawnTarget = new Vector3(m.X, m.Y, m.Z); // snap the body onto the destination pad
            Network.GameUnlocksReceived += m =>
            {
                // Only a list that grows AFTER the join seed is a real pickup worth the badge + toast (#1069) —
                // otherwise every join with any unlocked game flashed "DataQube recovered!" and re-badged the
                // Arcade entry. The badge is set with the list.
                bool grew = _player.OnGameUnlocks(m);
                RebuildWikiState();
                if (grew)
                {
                    LastMessage = Localizer?.Get("ui.arcade.downloaded") ?? "Game downloaded to your Arcade.";
                }
            };
            // Achievements: the server owns the counters and the payouts; the client just renders them.
            Network.AchievementsReceived += m => _player.OnAchievements(m);
            Network.AchievementUnlockedReceived += m =>
            {
                // #2597: a celebration banner (HudUi, the research toast's slot) replaces the status line; the success
                // sound plays when the banner appears, not here. The handler only queues (capped).
                _player.OnAchievementUnlocked(m);
            };
            Network.AchievementRewardDeferredReceived += m =>
            {
                // Earned but unpaid — say so, because the reward is the point of the achievement. #3082: a banner in the
                // celebration slot names the reward and the slots to free (the status line says the same); the server hands
                // the reward over by itself as soon as it fits.
                if (!_player.OnAchievementRewardDeferred(m))
                {
                    return;
                }

                var rewards = AchievementRewardText.RewardsOf(Content, m.Key);
                LastMessage = rewards.Count == 0
                    ? Localizer?.Get("ui.achv.reward_full") ?? "Achievement earned — but no room for the reward! Make space in your inventory."
                    : AchievementRewardText.StatusLine(AchievementDisplayName(m.Key), rewards, m.SlotsNeeded, RewardItemName, RewardText);
            };

            Network.RespawnNoticeReceived += m =>
            {
                LastMessage = ServerMessageText(m.Reason);
                RespawnTarget = new Vector3(m.X, m.Y, m.Z); // teleport the body to the heal-tank on respawn
                _player.OnRespawnNotice(m); // #2559: a "Back to my ship" arrival closes the pause menu that asked
            };
            Network.RespawnOptionsReceived += OnRespawnOptions;
        }
    }
}
