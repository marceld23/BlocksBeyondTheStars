// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Text;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The world options chosen in the creation panel (sliders + presets). Indices address the
    /// 5-step enum scales the server understands (<c>AlienActivity</c> / <c>Frequency</c>); defaults
    /// mirror the server defaults exactly, and <see cref="ToArgs"/> only emits the NON-default values
    /// as server CLI overrides — so an untouched panel creates exactly yesterday's world.
    /// </summary>
    public sealed class WorldCreationOptions
    {
        // Enum name tables (index → server enum name). Order matters — it matches the C# enums.
        public static readonly string[] Activity = { "Off", "Rare", "Normal", "Frequent", "Extreme" };
        public static readonly string[] Freq = { "Off", "VeryRare", "Rare", "Normal", "Frequent" };
        public static readonly string[] OxygenSteps = { "Off", "Slow", "Normal", "Fast" };
        public static readonly string[] HungerSteps = { "Off", "Slow", "Normal", "Fast" };
        public static readonly string[] HazardSteps = { "Off", "Light", "Normal", "Hard" };
        public static readonly string[] DeathSteps = { "None", "Light", "Normal", "Hard" };

        // Gameplay (AlienActivity indices; live-editable later in-game)
        public int Creatures = 2;      // Normal
        public int PlanetEnemies = 2;  // Normal
        public int SpaceNpcs = 2;      // Normal (the singleplayer default so far)
        public int Ufos = 0;           // Off (matches today's default)
        public int Bandits = 2;        // Normal (robbers on foot + camps + ship ambushes)

        // Worldgen (Frequency indices; creation-only — baked into the save)
        public int Flora = 3;          // Normal
        public int Ore = 2;            // Rare (the server default baseline)
        public int Settlements = 3;    // Normal
        public int Wrecks = 3;         // Normal
        public int Vaults = 3;         // Normal
        public int Stations = 3;       // Normal (server default since #1114 — most systems get a station)
        public int Wormholes = 2;      // Rare — one pair in a standard universe (#2242)
        public int DebrisFields = 3;   // Normal — a field in roughly four of ten systems (#2353)
        public int AsteroidFields = 3; // Normal — every system has a field of about 90 rocks (#4922); Off = none
        public int Derelicts = 3;      // Normal — one near the start, otherwise rarely 1–3 in a system (#2632); Off = none
        public int GiantWrecks = 3;    // Normal — one in the start system, otherwise rarely one in a system, ~every 20th planet (#3614); Off = none
        public int SpsTowers = 3;      // Normal — a guide tower ruin on about every sixth inhabited world, one for sure (#3893); Off = none
        public int Exotic = 3;         // Normal

        // Galaxy & terrain layout (#1114, creation-only): all three shipped earlier behind creation-time
        // gates and are the default for new worlds; the toggles exist to opt OUT (e.g. the classic flat
        // scatter for determinism comparisons). A loaded save always keeps what its metadata stored.
        public bool SystemVariance = true;
        public bool AsteroidBelts = true;
        public bool TerrainContinents = true;

        /// <summary>Landscape-variety package (#1644): the terrain generation this launcher bakes its previews
        /// with. Always sent (see <see cref="ToArgs"/>) so the server creates the world with the generation the
        /// client understands — the panel shows it read-only; 0 (classic landforms only) stays a CLI-only
        /// escape hatch. A loaded save always keeps the generation stored in its metadata.</summary>
        public int TerrainGeneration = BlocksBeyondTheStars.Shared.World.WorldDescription.CurrentTerrainGeneration;

        /// <summary>#4078: the optional seed the player typed on the main page (#4082, right column) — empty = a random world, a
        /// number = that seed, a word = its hash (<see cref="WorldSeedInput"/>). Not part of <see cref="ToArgs"/>: the form
        /// resolves it into the launch's <c>--seed</c>. A preset never touches it (<see cref="CopyFrom"/>): presets are about
        /// difficulty, and wiping a typed seed with a click on "Peaceful" would only surprise.</summary>
        public string SeedText = string.Empty;

        // Hand-designed structure templates: how readily an authored station/settlement is used in place
        // of a procedural one (Freq index; server default = Rare). 0 (Off) ⇒ always procedural.
        public int StationTemplates = 2;     // Rare
        public int SettlementTemplates = 2;  // Rare

        /// <summary>Structure-template packs DISABLED for this world (advanced page). Empty ⇒ all packs
        /// allowed. We track the disabled set so the common "leave everything on" case emits no override.</summary>
        public readonly HashSet<string> DisabledPacks = new HashSet<string>();

        /// <summary>All structure-template packs the content offers (filled by the UI from the loaded
        /// content). Used to translate <see cref="DisabledPacks"/> into the enabled list the server wants.</summary>
        public readonly List<string> KnownPacks = new List<string>();

        /// <summary>The galaxy sizes of the four "Universe size" steps (#3997): Small · Normal · Large · Huge systems.</summary>
        public static readonly int[] UniverseSystems = { 24, 36, 48, 64 };

        /// <summary>Index into <see cref="UniverseSystems"/> (1 = Normal, 36 systems). Every size keeps the server's normal
        /// planets and moons per system; the whole galaxy exists from the start and is charted per player.</summary>
        public int UniverseSize = 1;

        // Survival (creation-time; part of the world's rules)
        public int Oxygen = 2;         // Normal
        public int Hunger = 2;         // Normal (0=Off,1=Slow,2=Normal,3=Fast)
        public int Hazards = 2;        // Normal
        public int DeathPenalty = 1;   // Light (server default)

        /// <summary>#3765, Hard Survival: the world's death rule is <c>Revive</c> — a player who dies watches until a
        /// team-mate brings them back with a medkit. Set only by <see cref="ForMode"/>; it replaces the
        /// <see cref="DeathPenalty"/> step, which has no fifth position.</summary>
        public bool ReviveOnDeath;

        /// <summary>#4834: whether an empty stomach costs health. Off only in Adventure (<see cref="ForMode"/>).</summary>
        public bool HungerHarms = true;

        /// <summary>Space combat (world rule): ON makes spawned space enemies actually fightable — enabling it
        /// sets both <c>SpaceCombat=PvE</c> and <c>ShipWeapons=NpcsOnly</c> (the server defaults BOTH to Off, so
        /// without this you can meet space NPCs you cannot damage). Default ON since the standard panel already
        /// spawns space NPCs.</summary>
        public bool SpaceCombat = true;

        /// <summary>Keep-ship-on-death (world rule, default ON = server default): ON recovers a ship lost in space
        /// combat intact to base; OFF leaves it a wreck the owner must repair before flying again.</summary>
        public bool KeepShip = true;

        /// <summary>#4848: how many players must sleep in a bed to skip the night (index into
        /// <see cref="NightSkipChoice.Steps"/>; everybody = server default).</summary>
        public int NightSkip = NightSkipChoice.DefaultStep;

        /// <summary>Auto-aim (world rule #693, default ON = server default): ON lets weapons acquire targets
        /// in a forward cone by themselves; OFF means only what is under the crosshair can be hit.</summary>
        public bool AutoAim = true;

        /// <summary>The "Stories" page (#2472): the main story (an installed world story or none), its pace and the
        /// tutorial's world rule. The model and its server arguments live in Client.Core (unit-tested).</summary>
        public readonly WorldStoryOptions Stories = new WorldStoryOptions();

        /// <summary>Advanced page: per-planet-type frequency overrides (type key → Freq index).
        /// Empty = the simple "exotic worlds" slider + data weights decide.</summary>
        public readonly Dictionary<string, int> PlanetTypes = new Dictionary<string, int>();

        /// <summary>Forces the planet type the world SPAWNS on (e.g. "lava", "ocean"). Empty = worldgen default
        /// ("varied"). Not exposed in the normal create-world UI — used by the marketing screenshot capture to
        /// shoot one surface per planet type. Emitted as <c>--start-planet</c>.</summary>
        public string StartPlanetType = "";

        /// <summary>The family preset. Its stories stay at the defaults on purpose — the main story, Normal pace and the
        /// tutorial on Auto (synthesis §5.3: family/school = Auto), like the server's <c>family</c> preset.</summary>
        public static WorldCreationOptions Peaceful()
            => new WorldCreationOptions { Creatures = 3, PlanetEnemies = 0, SpaceNpcs = 0, Ufos = 0, Bandits = 0, Hazards = 1, DeathPenalty = 0, SpaceCombat = false };

        public static WorldCreationOptions Standard() => new WorldCreationOptions();

        /// <summary>A world mode on top of whatever the player set in the world options (#4834, #4835). The values come from the
        /// server's own table (<see cref="WorldModes.Apply"/>), so the new-world screen and <c>/gamemode</c> cannot disagree.
        /// Free building and flight of Sandbox are not options: the launcher passes them on their own.</summary>
        public static WorldCreationOptions ForMode(string mode, WorldCreationOptions basis)
        {
            var o = new WorldCreationOptions();
            o.CopyFrom(basis ?? new WorldCreationOptions());
            var rules = new GameRules
            {
                PlanetEnemies = (AlienActivity)o.PlanetEnemies,
                Bandits = (AlienActivity)o.Bandits,
                SpaceNpcEnemies = (AlienActivity)o.SpaceNpcs,
                EnvironmentalHazards = (HazardLevel)o.Hazards,
                OxygenConsumption = (OxygenConsumption)o.Oxygen,
                HungerConsumption = (HungerConsumption)o.Hunger,
                SpaceCombat = o.SpaceCombat ? SpaceCombatMode.PvE : SpaceCombatMode.Off,
            };
            WorldModes.Apply(rules, mode, WorldModes.Explorer);

            o.PlanetEnemies = (int)rules.PlanetEnemies;
            o.Bandits = (int)rules.Bandits;
            o.SpaceNpcs = (int)rules.SpaceNpcEnemies;
            o.Hazards = (int)rules.EnvironmentalHazards;
            o.Oxygen = (int)rules.OxygenConsumption;
            o.Hunger = (int)rules.HungerConsumption;
            o.SpaceCombat = rules.SpaceCombat != SpaceCombatMode.Off;
            o.HungerHarms = rules.HungerHurts;
            o.ReviveOnDeath = rules.DeathPenalty == BlocksBeyondTheStars.Shared.Configuration.DeathPenalty.Revive;
            return o;
        }

        public static WorldCreationOptions Hostile()
            => new WorldCreationOptions
            {
                Creatures = 1, PlanetEnemies = 3, SpaceNpcs = 3, Ufos = 2, Bandits = 3,
                Flora = 2, Settlements = 2, Hazards = 3, DeathPenalty = 2,
            };

        /// <summary>Copies every value from a preset into this instance (keeps UI bindings alive).</summary>
        public void CopyFrom(WorldCreationOptions other)
        {
            Creatures = other.Creatures; PlanetEnemies = other.PlanetEnemies; SpaceNpcs = other.SpaceNpcs; Ufos = other.Ufos;
            Bandits = other.Bandits;
            Flora = other.Flora; Ore = other.Ore; Settlements = other.Settlements; Wrecks = other.Wrecks; Wormholes = other.Wormholes;
            DebrisFields = other.DebrisFields; AsteroidFields = other.AsteroidFields; Derelicts = other.Derelicts; GiantWrecks = other.GiantWrecks;
            SpsTowers = other.SpsTowers;
            Vaults = other.Vaults; Stations = other.Stations; Exotic = other.Exotic; UniverseSize = other.UniverseSize;
            SystemVariance = other.SystemVariance; AsteroidBelts = other.AsteroidBelts; TerrainContinents = other.TerrainContinents;
            TerrainGeneration = other.TerrainGeneration;
            StationTemplates = other.StationTemplates; SettlementTemplates = other.SettlementTemplates;
            Oxygen = other.Oxygen; Hunger = other.Hunger; Hazards = other.Hazards; DeathPenalty = other.DeathPenalty;
            ReviveOnDeath = other.ReviveOnDeath; HungerHarms = other.HungerHarms;
            SpaceCombat = other.SpaceCombat; KeepShip = other.KeepShip; AutoAim = other.AutoAim; NightSkip = other.NightSkip;
            Stories.CopyFrom(other.Stories);
            StartPlanetType = other.StartPlanetType;
            PlanetTypes.Clear();
            foreach (var kv in other.PlanetTypes)
            {
                PlanetTypes[kv.Key] = kv.Value;
            }

            // Pack enable/disable is a per-world choice, not part of a difficulty preset, so a preset never
            // disables packs — but keep the set consistent (presets reset it to "all on").
            DisabledPacks.Clear();
            foreach (var p in other.DisabledPacks)
            {
                DisabledPacks.Add(p);
            }
        }

        /// <summary>Server CLI overrides for the chosen options — only the non-default ones.</summary>
        public string ToArgs()
        {
            var sb = new StringBuilder();
            void Arg(string key, string value) => sb.Append(' ').Append("--").Append(key).Append(' ').Append(value);

            if (Creatures != 2) Arg("creatures", Activity[Creatures]);
            if (PlanetEnemies != 2) Arg("planet-enemies", Activity[PlanetEnemies]);
            if (SpaceNpcs != 2) Arg("space-npcs", Activity[SpaceNpcs]);
            if (Ufos != 0) Arg("ufos", Activity[Ufos]);
            if (Bandits != 2) Arg("bandits", Activity[Bandits]);

            if (Flora != 3) Arg("flora", Freq[Flora]);
            if (Ore != 2) Arg("ore", Freq[Ore]);
            if (Settlements != 3) Arg("settlements", Freq[Settlements]);
            if (Wrecks != 3) Arg("planet-wrecks", Freq[Wrecks]);
            if (Vaults != 3) Arg("vaults", Freq[Vaults]);
            if (Stations != 3) Arg("stations", Freq[Stations]);
            if (Wormholes != 2) Arg("wormholes", Freq[Wormholes]);
            if (DebrisFields != 3) Arg("debris-fields", Freq[DebrisFields]);
            if (AsteroidFields != 3) Arg("asteroid-fields", Freq[AsteroidFields]); // #4922
            if (Derelicts != 3) Arg("derelicts", Freq[Derelicts]); // #2632
            if (GiantWrecks != 3) Arg("giant-wrecks", Freq[GiantWrecks]); // #3614
            if (SpsTowers != 3) Arg("sps-towers", Freq[SpsTowers]); // #3893
            if (Exotic != 3) Arg("exotic", Freq[Exotic]);

            if (!SystemVariance) Arg("variance", "false");
            if (!AsteroidBelts) Arg("belts", "false");
            if (!TerrainContinents) Arg("continents", "false");

            // Always emitted (the one exception to "non-default only"): it PINS the world to the generation this
            // client bakes its minimap / orbit previews with, so a server whose default moved on still creates
            // the world the previews show (#1644).
            Arg("terrain-generation", TerrainGeneration.ToString());

            if (StationTemplates != 2) Arg("station-templates", Freq[StationTemplates]);
            if (SettlementTemplates != 2) Arg("settlement-templates", Freq[SettlementTemplates]);

            // Pack picker: emit the ENABLED packs only when the player turned some off (else all = default).
            if (DisabledPacks.Count > 0 && KnownPacks.Count > 0)
            {
                var enabled = new List<string>();
                foreach (var p in KnownPacks)
                {
                    if (!DisabledPacks.Contains(p))
                    {
                        enabled.Add(p);
                    }
                }

                // "none enabled" would otherwise read as "all" on the server; send a sentinel so it means none.
                Arg("structure-packs", "\"" + (enabled.Count > 0 ? string.Join(",", enabled) : "__none__") + "\"");
            }

            // #3997: always emitted, like the terrain generation — the whole galaxy at the chosen size (24 / 36 / 48 / 64
            // systems, the server's normal planets and moons per system), its star map charted per player. A galaxy is
            // metadata only (worlds load per occupied body), so even 64 systems cost nothing until someone is there.
            int size = UniverseSize < 0 ? 0 : UniverseSize >= UniverseSystems.Length ? UniverseSystems.Length - 1 : UniverseSize;
            Arg("systems", UniverseSystems[size].ToString(System.Globalization.CultureInfo.InvariantCulture));
            Arg("hidden-map", "true");

            if (Oxygen != 2) Arg("oxygen", OxygenSteps[Oxygen]);
            if (Hunger != 2) Arg("hunger", HungerSteps[Hunger]);
            if (!HungerHarms) Arg("hunger-harm", "false"); // #4834
            if (Hazards != 2) Arg("hazards", HazardSteps[Hazards]);
            if (ReviveOnDeath) Arg("death-penalty", "Revive"); // #3765
            else if (DeathPenalty != 1) Arg("death-penalty", DeathSteps[DeathPenalty]);

            // Space combat: enabling it flips BOTH server rules so spawned space enemies are fightable. The server
            // defaults both to Off, so we emit the overrides whenever the toggle is on (= the panel default).
            if (SpaceCombat) { Arg("space-combat", "PvE"); Arg("ship-weapons", "NpcsOnly"); }
            if (!KeepShip) Arg("keep-ship", "false");
            if (!AutoAim) Arg("auto-aim", "false");
            if (NightSkip != NightSkipChoice.DefaultStep) Arg("night-skip", NightSkipChoice.Steps[NightSkip]); // #4848

            // Stories (#2472): main story, pace and the tutorial rule — non-defaults only (--story, --story-density, --tutorial).
            sb.Append(Stories.ToArgs());

            if (PlanetTypes.Count > 0)
            {
                var pairs = new List<string>();
                foreach (var kv in PlanetTypes)
                {
                    pairs.Add(kv.Key + "=" + Freq[kv.Value]);
                }

                Arg("planet-types", "\"" + string.Join(",", pairs) + "\"");
            }

            if (!string.IsNullOrEmpty(StartPlanetType))
            {
                Arg("start-planet", StartPlanetType);
            }

            return sb.ToString();
        }
    }
}
