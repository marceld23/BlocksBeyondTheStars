// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a player state update changed that the rig reacts to (#4320) — the sounds, lines and snaps stay there.</summary>
    [Flags]
    public enum PlayerStateChanges
    {
        None = 0,

        /// <summary>The stealth cloak flipped, and neither the update nor the state before it is the observer's: its sound plays.</summary>
        CloakCue = 1,

        /// <summary>The not-aboard → aboard edge (the auto-stow comfort fires on it).</summary>
        Boarded = 2,

        /// <summary>The watching flipped and it is the admin's observer mode, not a fallen player: its line shows.</summary>
        AnnounceSpectating = 4,

        /// <summary>The station's zero-g construction mode flipped: its own line shows.</summary>
        ZeroGChanged = 8,

        /// <summary>The atmosphere line was crossed on a planet (not with a zero-g flip, not on a station): its line shows.</summary>
        AnnounceAtmosphere = 16,

        /// <summary>The boarded station changed (boarded, left or switched): the body snaps to the new position.</summary>
        StationChanged = 32,
    }

    /// <summary>
    /// The local player's own state as the server sent it (#4320): vitals, aboard / EVA / zero-g / watching, the
    /// return-to-ship counters, the inventory with the worn gear and the cargo, the blueprints and the knowledge, the arcade
    /// unlocks and the achievements — and the HUD queues fed from them (pickups, research, achievement banners). Unity-free,
    /// so the rules run in the headless client tests (the <see cref="StoryClientState"/> precedent); GameBootstrap holds one
    /// instance per world session and forwards its members here under their old names. What a change does elsewhere (lines,
    /// sounds, the body snaps) stays in the rig: the methods report it.
    /// </summary>
    public sealed class PlayerClientState
    {
        /// <summary>#2597: the most achievement banners that wait at once (a burst beyond that is not replayed one by one).</summary>
        public const int AchievementBannerQueueCap = 6;

        /// <summary>#763: the most research toasts that wait at once — a huge knowledge jump (an admin grant) announces no more.</summary>
        public const int ResearchToastCap = 6;

        /// <summary>False until the first InventoryUpdate after a join landed — that one is the baseline snapshot, not a pickup (#745).</summary>
        private bool _inventoryBaselined;

        // Tracks the aboard edge so auto-stow fires once per boarding (not every state packet while aboard).
        private bool _wasAboard;

        /// <summary>Whether a <c>GameUnlocks</c> list has arrived in this session. The first one seeds the collection
        /// (empty → N) and must not read as a fresh pickup (#1069).</summary>
        private bool _unlocksSeeded;

        // Latest authoritative player vitals for the HUD.
        public float Health { get; private set; } = 100f;
        public float Oxygen { get; private set; } = 100f;
        public float SuitEnergy { get; private set; } = 100f;
        public float Hunger { get; private set; } = 100f;
        public bool SuitClimateActive { get; private set; }
        public bool Stealthed { get; private set; }
        public float Exposure { get; private set; }
        public bool ExposureActive { get; private set; }
        public bool ExposureHot { get; private set; }
        public bool Uneasy { get; private set; }
        public byte LifeSupportSource { get; private set; }

        /// <summary>Our own player id (from the join handshake), used to pick our state out of broadcasts.</summary>
        public string? LocalPlayerId { get; private set; }

        public string StationName { get; private set; } = string.Empty;
        public string CurrentStationId { get; private set; } = string.Empty;
        public int AiCoreTier { get; private set; } = 1;
        public bool Aboard { get; private set; }
        public bool InEva { get; private set; }

        /// <summary>Above the atmosphere line or outside a station's gravity box: the on-foot player floats.</summary>
        public bool OnFootInSpace { get; set; }

        public bool StationZeroG { get; private set; }
        public bool Spectating { get; private set; }
        public bool WatchingFallen { get; private set; }
        public bool CanFly { get; private set; }
        public bool ReturnToShipRobberWaiting { get; private set; }
        public int ReturnToShipArrivals { get; private set; }
        public int ReturnToShipRefusals { get; private set; }
        public string ReturnToShipRefusalText { get; private set; } = string.Empty;

        public NetAchievement[] Achievements { get; private set; } = Array.Empty<NetAchievement>();
        public Dictionary<string, int> AchievementCounters { get; private set; } = new Dictionary<string, int>();

        public BioLabResult? LastBioLabResult { get; private set; }
        public int BioLabResultCount { get; private set; }

        public NetItemStack[] Personal { get; private set; } = Array.Empty<NetItemStack>();
        public NetItemStack[] Equipment { get; private set; } = Array.Empty<NetItemStack>();

        /// <summary>How many personal slots the server keeps (a server from before the slots sends 0: the classic 24 stays).</summary>
        public int PersonalSlots { get; private set; } = 24;

        public float SuitOxygenMax { get; private set; } = SuitEquipment.BaseOxygen;
        public float SuitEnergyMax { get; private set; } = SuitEquipment.BaseSuitEnergy;

        /// <summary>#4536: what the installed body parts add up to — the server's own sum (<see cref="BodyUpgrades"/>).</summary>
        public BodyStats Body { get; private set; }

        public NetItemStack[] Cargo { get; private set; } = Array.Empty<NetItemStack>();
        public int CargoSlots { get; private set; }

        /// <summary>The hold as the guided path counts it, on foot too (#4870).</summary>
        public PathHold Hold { get; } = new PathHold();

        /// <summary>Current knowledge total, kept in sync via inventory updates.</summary>
        public int Knowledge { get; private set; }

        public HashSet<string> UnlockedBlueprints { get; private set; } = new HashSet<string>();
        public HashSet<string> UnlockedGames { get; private set; } = new HashSet<string>();

        /// <summary>A data-cube minigame arrived after the join seed and the Arcade has not been opened since.</summary>
        public bool NewArcadeUnseen { get; private set; }

        /// <summary>Item gains (base key + amount) for the HUD pickup feed (#745).</summary>
        public Queue<(string Item, int Gained)> PickupGains { get; } = new Queue<(string Item, int Gained)>();

        /// <summary>Blueprints a knowledge gain just made researchable, for the HUD research toast (#763).</summary>
        public Queue<string> ResearchAvailable { get; } = new Queue<string>();

        /// <summary>Achievements just unlocked, for the HUD's celebration banner (#2597).</summary>
        public Queue<string> AchievementsUnlocked { get; } = new Queue<string>();

        /// <summary>Achievements whose reward did not fit yet, with the slots it still needs (#3082).</summary>
        public Queue<(string Key, int Slots)> AchievementRewardsWaiting { get; } = new Queue<(string Key, int Slots)>();

        public void MarkArcadeSeen() => NewArcadeUnseen = false;

        /// <summary>A join was accepted: the next inventory is the baseline again, and the HUD queues start empty.</summary>
        public void OnJoin(string playerId)
        {
            _inventoryBaselined = false; // next InventoryUpdate is the join baseline, not a pickup (#745)
            PickupGains.Clear();
            ResearchAvailable.Clear();
            AchievementsUnlocked.Clear(); // #2597
            AchievementRewardsWaiting.Clear(); // #3082: the join's own settle tells again what still waits
            LocalPlayerId = playerId;
            Hold.OnJoin();
        }

        /// <summary>Only our own authoritative state drives the HUD: before the join every update counts as ours.</summary>
        public bool IsOwn(PlayerStateUpdate m) => string.IsNullOrEmpty(LocalPlayerId) || m.PlayerId == LocalPlayerId;

        /// <summary>Takes our own player state update and says what changed that the rig reacts to.</summary>
        public PlayerStateChanges OnPlayerState(PlayerStateUpdate m)
        {
            var changes = PlayerStateChanges.None;
            Health = m.Health;
            Oxygen = m.Oxygen;
            SuitEnergy = m.SuitEnergy;
            Hunger = m.Hunger;
            SuitClimateActive = m.SuitClimateActive;
            if (m.Stealthed != Stealthed)
            {
                // #2291: the cloak's sound follows the server's answer, not the key — a refused toggle stays silent. Not
                // for the fleet-admin observer, whom the server cloaks with the same flag (#487).
                Stealthed = m.Stealthed;
                if (!m.Spectating && !Spectating)
                {
                    changes |= PlayerStateChanges.CloakCue;
                }
            }

            Exposure = m.Exposure;
            ExposureActive = m.ExposureActive;
            ExposureHot = m.ExposureHot;
            Uneasy = m.Uneasy;
            LifeSupportSource = m.LifeSupportSource;
            if (m.AboardShip && !_wasAboard)
            {
                changes |= PlayerStateChanges.Boarded;
            }

            _wasAboard = m.AboardShip;
            Aboard = m.AboardShip;
            InEva = m.InEva;
            if (ApplySpectating(m.Spectating))
            {
                changes |= PlayerStateChanges.AnnounceSpectating;
            }

            CanFly = m.CanFly;
            ReturnToShipRobberWaiting = m.ReturnToShipFightSeconds < 0f; // #2559: a robber waits for the answer — blocked, no countdown
            return changes | ApplyPlace(m);
        }

        /// <summary>Zero-g construction mode, the atmosphere line and the boarded station of a state update.</summary>
        private PlayerStateChanges ApplyPlace(PlayerStateUpdate m)
        {
            var changes = PlayerStateChanges.None;
            bool zeroGChanged = m.StationZeroG != StationZeroG;
            StationZeroG = m.StationZeroG;
            if (zeroGChanged)
            {
                changes |= PlayerStateChanges.ZeroGChanged;
            }

            // Built/climbed above the atmosphere → zero-g float on foot + space sky (item 10).
            if (m.AboveAtmosphere != OnFootInSpace)
            {
                OnFootInSpace = m.AboveAtmosphere;
                // #2276: the planet's line only. A station's float has its own server line that names the controls.
                if (!zeroGChanged && !m.StationZeroG && string.IsNullOrEmpty(m.StationName))
                {
                    changes |= PlayerStateChanges.AnnounceAtmosphere;
                }
            }

            if (m.StationName != StationName)
            {
                changes |= PlayerStateChanges.StationChanged;
            }

            StationName = m.StationName;
            if (string.IsNullOrEmpty(StationName))
            {
                CurrentStationId = string.Empty; // left the station — no in-station rename target
            }

            AiCoreTier = m.AiCoreTier;
            return changes;
        }

        /// <summary>The server switched the watching on or off. True when the admin's observer line should say which
        /// mode this is — a fallen player (#3765) has the banner for that. Switching off ends the fallen watching.</summary>
        private bool ApplySpectating(bool spectating)
        {
            if (spectating == Spectating)
            {
                return false;
            }

            Spectating = spectating;
            bool announce = !WatchingFallen;
            if (!spectating)
            {
                WatchingFallen = false;
            }

            return announce;
        }

        /// <summary>A deferred death: a fall (#3765) starts the fallen watching that the next state update switches on.</summary>
        public void OnRespawnOptions(RespawnOptions m)
        {
            if (m.Fallen)
            {
                WatchingFallen = true;
            }
        }

        /// <summary>A respawn notice: the <c>@srv.return_ship.done</c> snap counts as a "Back to my ship" arrival (#2559).</summary>
        public void OnRespawnNotice(RespawnNotice m)
        {
            Hold.OnRespawnNotice(m);
            if (m.Reason == ReturnToShipRules.DoneToken)
            {
                ReturnToShipArrivals++; // #2559: the pause menu that asked closes now
            }
        }

        /// <summary>#2559: "Back to my ship" was refused; the open pause menu shows <paramref name="text"/>.</summary>
        public void OnReturnToShipRefused(string text)
        {
            ReturnToShipRefusalText = text;
            ReturnToShipRefusals++;
        }

        /// <summary>A station was boarded: it becomes the in-station rename target.</summary>
        public void OnStationBoarded(string? stationId) => CurrentStationId = stationId ?? string.Empty;

        /// <summary>Takes an inventory update: the pickup feed, the inventory, worn gear and cargo, the blueprints, the
        /// research toast and the knowledge total. <paramref name="isShown"/> is the client's blueprint filter (#3350).</summary>
        public void OnInventory(InventoryUpdate m, bool menuOpen, GameContent? content, Func<BlueprintDefinition, ICollection<string>, bool> isShown)
        {
            // Pickup feed (#745): the first update after a join is the baseline (the whole inventory is "new" then, not a
            // pickup), and gains while a menu is open are dropped on purpose — craft/trade results have their own in-menu
            // feedback, and re-announcing them after the menu closes would double up.
            bool baseline = !_inventoryBaselined;
            if (baseline)
            {
                _inventoryBaselined = true;
            }
            else if (!menuOpen)
            {
                foreach (var (item, gained) in InventoryDiff.Gains(Personal, m.Personal))
                {
                    PickupGains.Enqueue((item, gained));
                }
            }

            Personal = m.Personal;
            Equipment = m.Equipment ?? Array.Empty<NetItemStack>(); // #2110
            if (m.PersonalSlotCount > 0)
            {
                PersonalSlots = m.PersonalSlotCount;
            }

            RefreshSuitStats(content);
            Cargo = m.Cargo;
            CargoSlots = m.CargoSlotCount;
            Hold.OnInventory(m);
            if (!m.BlueprintsUnchanged) // #1535: an omitted list means "same as before", not "none"
            {
                UnlockedBlueprints = new HashSet<string>(m.UnlockedBlueprints ?? Array.Empty<string>());
            }

            if (!baseline && m.KnowledgePoints > Knowledge && content != null)
            {
                QueueResearch(m.KnowledgePoints, content, isShown);
            }

            Knowledge = m.KnowledgePoints;
        }

        /// <summary>Research toast (#763): a knowledge gain that crosses a still-locked blueprint's threshold makes it newly
        /// researchable. Threshold-only on purpose (prerequisites may still be missing): "you now know enough for X" is true
        /// either way. Cheapest first, and at most <see cref="ResearchToastCap"/> wait, so an admin grant does not announce
        /// toasts for minutes.</summary>
        private void QueueResearch(int knowledge, GameContent content, Func<BlueprintDefinition, ICollection<string>, bool> isShown)
        {
            var crossed = new List<BlueprintDefinition>();
            foreach (var bp in content.Blueprints.Values)
            {
                if (bp.KnowledgeCost > Knowledge && bp.KnowledgeCost <= knowledge
                    && !UnlockedBlueprints.Contains(bp.Key)
                    && isShown(bp, UnlockedBlueprints)) // #3350: never a hidden one
                {
                    crossed.Add(bp);
                }
            }

            crossed.Sort((a, b) => a.KnowledgeCost.CompareTo(b.KnowledgeCost));
            for (int i = 0; i < crossed.Count && ResearchAvailable.Count < ResearchToastCap; i++)
            {
                ResearchAvailable.Enqueue(crossed[i].Key);
            }
        }

        /// <summary>The suit's oxygen and energy maximum with the gear worn now — the formulas the server fills and clamps to.</summary>
        public void RefreshSuitStats(GameContent? content)
        {
            SuitOxygenMax = content == null
                ? SuitEquipment.BaseOxygen
                : SuitEquipment.MaxOxygen(content.Items.Values, Wears) // #2110: worn, not carried
                  + GearMods.Bonus(WornKeys(), ModStat.Oxygen); // #2206: what the lab changed on a worn piece
            SuitEnergyMax = content == null
                ? SuitEquipment.BaseSuitEnergy
                : SuitEquipment.MaxSuitEnergy(content.Items.Values, Wears);
            Body = content == null ? default : BodyUpgrades.Of(WornKeys(), content.GetItem);
        }

        /// <summary>Takes the unlocked minigames. True when the list grew after the session's first list — a real pickup
        /// worth the Arcade badge (set here) and the toast; the join's list only seeds the collection (#1069).</summary>
        public bool OnGameUnlocks(GameUnlocks m)
        {
            var incoming = new HashSet<string>(m.Unlocked ?? Array.Empty<string>());
            bool grew = _unlocksSeeded && incoming.Count > UnlockedGames.Count;
            _unlocksSeeded = true;
            UnlockedGames = incoming;
            if (grew)
            {
                NewArcadeUnseen = true; // badge the Arcade menu entry until the player opens it
            }

            return grew;
        }

        /// <summary>The achievements with live progress and the lifetime counters — the server counts, the client renders.</summary>
        public void OnAchievements(AchievementList? m)
        {
            Achievements = m?.Items?.ToArray() ?? Array.Empty<NetAchievement>();
            AchievementCounters = m?.Counters ?? new Dictionary<string, int>();
        }

        /// <summary>#2597: an unlocked achievement waits for its banner — at most <see cref="AchievementBannerQueueCap"/> wait.</summary>
        public void OnAchievementUnlocked(AchievementUnlocked? m)
        {
            if (m == null || string.IsNullOrEmpty(m.Key))
            {
                return;
            }

            if (AchievementsUnlocked.Count < AchievementBannerQueueCap)
            {
                AchievementsUnlocked.Enqueue(m.Key);
            }
        }

        /// <summary>#3082: an earned achievement whose reward did not fit waits for its banner (capped like the unlocks).
        /// False for a message without a key — then nothing is said at all.</summary>
        public bool OnAchievementRewardDeferred(AchievementRewardDeferred? m)
        {
            if (m == null || string.IsNullOrEmpty(m.Key))
            {
                return false;
            }

            if (AchievementRewardsWaiting.Count < AchievementBannerQueueCap)
            {
                AchievementRewardsWaiting.Enqueue((m.Key, m.SlotsNeeded));
            }

            return true;
        }

        /// <summary>What the bio lab last answered; the counter goes up with every answer (the lab panel shows it once).</summary>
        public void OnBioLabResult(BioLabResult m)
        {
            LastBioLabResult = m;
            BioLabResultCount++;
        }

        /// <summary>The item worn in an equipment slot, or empty.</summary>
        public string ItemInEquipSlot(int slot)
        {
            foreach (var s in Equipment)
            {
                if (s.Slot == slot)
                {
                    return s.Item;
                }
            }

            return string.Empty;
        }

        /// <summary>True while the gear is worn in one of the suit's slots (#2110) — what every suit effect reads.</summary>
        public bool Wears(string key)
        {
            foreach (var s in Equipment)
            {
                if (s.Count > 0 && ItemKey.Base(s.Item) == key)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>#3339: true while a lamp the lamp key switches is worn (<see cref="SuitEquipment.IsLamp"/>); without
        /// content only the suit lamp counts.</summary>
        public bool WearsLamp(GameContent? content) => WearsLamp(content, beamOnly: false);

        /// <summary>#4928: what shines on the player with the lamp key <paramref name="on"/> (<see cref="SuitEquipment.ShineOf"/>,
        /// the server's rule).</summary>
        public LampShine LampShine(GameContent? content, bool on)
            => SuitEquipment.ShineOf(on, WearsLightStones(content), WearsBeamLamp(content));

        /// <summary>#4928: true while light stones are worn.</summary>
        public bool WearsLightStones(GameContent? content)
        {
            if (content != null)
            {
                foreach (var s in Equipment)
                {
                    if (s != null && s.Count > 0 && content.GetItem(s.Item) is { LightStones: true })
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>#4928: true while a worn lamp throws a beam (<see cref="SuitEquipment.IsBeamLamp"/>): every lamp but the
        /// light stones.</summary>
        public bool WearsBeamLamp(GameContent? content) => WearsLamp(content, beamOnly: true);

        private bool WearsLamp(GameContent? content, bool beamOnly)
        {
            if (content == null)
            {
                return Wears(SuitEquipment.SuitLampKey);
            }

            foreach (var s in Equipment)
            {
                if (s != null && s.Count > 0 && content.GetItem(s.Item) is { } def
                    && (beamOnly ? SuitEquipment.IsBeamLamp(def) : SuitEquipment.IsLamp(def)))
                {
                    return true;
                }
            }

            return false;
        }

        private object? _aquarisAskedOf; // the equipment the answer below was worked out for
        private bool _wearsAquarisSuit;

        /// <summary>#4930: true while the full Aquaris armour is worn (<see cref="SuitEquipment.AquarisSuitComplete"/>, the
        /// question the server asks). Worked out once per change of the worn gear, because a swimmer asks every frame.</summary>
        public bool WearsAquarisSuit(GameContent? content)
        {
            if (content == null)
            {
                return false;
            }

            if (!ReferenceEquals(_aquarisAskedOf, Equipment))
            {
                _aquarisAskedOf = Equipment;
                _wearsAquarisSuit = SuitEquipment.AquarisSuitComplete(content.Items.Values, Wears);
            }

            return _wearsAquarisSuit;
        }

        /// <summary>#4917: true while a worn piece has a rocket (<see cref="SuitEquipment.WearsThrust"/>); without content only
        /// the jetpack counts.</summary>
        public bool WearsThrust(GameContent? content)
            => content == null ? Wears("jetpack") : WornGearOf(content).Thrust;

        /// <summary>#4917: true while a worn piece has a wing (<see cref="SuitEquipment.WearsWing"/>); without content only the
        /// glider counts.</summary>
        public bool WearsWing(GameContent? content)
            => content == null ? Wears("glider") : WornGearOf(content).Wing;

        private (object? Gear, GameContent? Content) _wornAskedOf; // what the answer below was worked out for
        private (bool Thrust, bool Wing) _wornGear;

        /// <summary>Both answers, worked out once per change of the worn gear: every player in the air asks in every frame.</summary>
        private (bool Thrust, bool Wing) WornGearOf(GameContent content)
        {
            if (!ReferenceEquals(_wornAskedOf.Gear, Equipment) || !ReferenceEquals(_wornAskedOf.Content, content))
            {
                _wornAskedOf = (Equipment, content);
                _wornGear = (SuitEquipment.WearsThrust(WornKeys(), content.GetItem), SuitEquipment.WearsWing(WornKeys(), content.GetItem));
            }

            return _wornGear;
        }

        /// <summary>The item keys of the worn gear — what the lab changed on a piece rides in its key (#2206).</summary>
        public IEnumerable<string> WornKeys()
        {
            foreach (var s in Equipment)
            {
                if (s.Count > 0)
                {
                    yield return s.Item;
                }
            }
        }

        /// <summary>The item key in a personal inventory slot, or empty if none.</summary>
        public string ItemInSlot(int slot)
        {
            foreach (var s in Personal)
            {
                if (s.Slot == slot)
                {
                    return s.Item;
                }
            }

            return string.Empty;
        }

        /// <summary>The stack size in a personal inventory slot, or 0 if the slot is empty (#744).</summary>
        public int CountInSlot(int slot)
        {
            foreach (var s in Personal)
            {
                if (s.Slot == slot)
                {
                    return s.Count;
                }
            }

            return 0;
        }
    }
}
