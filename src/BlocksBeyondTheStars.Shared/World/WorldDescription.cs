// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>Relative frequency for procedural features (maps to a spawn weight).</summary>
public enum Frequency
{
    Off,
    VeryRare,
    Rare,
    Normal,
    Frequent,
}

/// <summary>
/// Maps a <see cref="Frequency"/> level to the numeric knobs the generators consume. The exact
/// constants are tuning values and may be retuned; the intended invariants are: every mapping is
/// monotone non-decreasing in enum order, <see cref="Frequency.Off"/> is exactly 0 wherever
/// "off must mean off" (<see cref="OreFactor"/> is the documented exception), and factor-style
/// mappings return 1.0 at the owning property's default level so existing worlds are unchanged.
/// </summary>
public static class FrequencyExtensions
{
    /// <summary>Relative weight for weighted selection — consumed by the universe generator's
    /// planet-type roll (<see cref="WorldDescription.PlanetTypeFrequencies"/>); 0 means the
    /// feature never spawns.</summary>
    public static int Weight(this Frequency f) => f switch
    {
        Frequency.Off => 0,
        Frequency.VeryRare => 1,
        Frequency.Rare => 3,
        Frequency.Normal => 8,
        Frequency.Frequent => 16,
        _ => 0,
    };

    /// <summary>The "Exotic worlds" slider's factor on an exotic planet type's spawn weight (Normal = 1.0 = unchanged).</summary>
    public static double ExoticFactor(this Frequency f) => f switch
    {
        Frequency.Off => 0.0,
        Frequency.VeryRare => 0.34,
        Frequency.Rare => 0.6,
        Frequency.Frequent => 2.5,
        _ => 1.0,
    };

    /// <summary>An exotic type's weight in the planet-type roll under the "Exotic worlds" slider. Up to generation 32 it is
    /// <c>Math.Round(spawnWeight × factor)</c> — which rounds a weight-1 landmark (Titas, Toxica-Maxima, Arena Nigra) to 0
    /// on "Very rare" and lifts it only to 2 on "Frequent" (banker's rounding of 2.5). From
    /// <see cref="WorldDescription.KubaWGeneration"/> (#3313) the rounding is away from zero and a type keeps at least
    /// weight 1 unless the slider is Off or its own spawn weight is 0; at Normal both rules give the spawn weight itself, so
    /// a default galaxy rolls the same.</summary>
    public static int ExoticWeight(int spawnWeight, Frequency exoticWorlds, int terrainGeneration)
    {
        int weight = System.Math.Max(0, spawnWeight);
        double factor = exoticWorlds.ExoticFactor();
        if (terrainGeneration < WorldDescription.KubaWGeneration)
        {
            return (int)System.Math.Round(weight * factor);
        }

        return weight == 0 || factor <= 0.0
            ? 0
            : System.Math.Max(1, (int)System.Math.Round(weight * factor, System.MidpointRounding.AwayFromZero));
    }

    /// <summary>Probability in [0,1] for independent chance rolls — e.g. the universe
    /// generator's space-station and wreck gates (<see cref="WorldDescription.SpaceStations"/>,
    /// <see cref="WorldDescription.Wrecks"/>) and the settlement/station template-use rolls.</summary>
    public static double Probability(this Frequency f) => f switch
    {
        Frequency.Off => 0.0,
        Frequency.VeryRare => 0.05,
        Frequency.Rare => 0.15,
        Frequency.Normal => 0.4,
        Frequency.Frequent => 0.75,
        _ => 0.0,
    };

    /// <summary>Flora/tree density multiplier applied to per-planet flora generation
    /// (world options / <see cref="WorldDescription.FloraDensity"/>; Normal = 1.0 = unchanged,
    /// Off = barren).</summary>
    public static double FloraFactor(this Frequency f) => f switch
    {
        Frequency.Off => 0.0,
        Frequency.VeryRare => 0.45,
        Frequency.Rare => 0.7,
        Frequency.Normal => 1.0,
        Frequency.Frequent => 1.6,
        _ => 1.0,
    };

    /// <summary>Ore-richness factor (world options). The DEFAULT of <see cref="WorldDescription.RareResources"/>
    /// is Rare, so Rare maps to 1.0 (existing worlds unchanged); Off still leaves lean veins — a world
    /// with no ore at all would dead-end the progression.</summary>
    public static double OreFactor(this Frequency f) => f switch
    {
        Frequency.Off => 0.55,
        Frequency.VeryRare => 0.75,
        Frequency.Rare => 1.0,
        Frequency.Normal => 1.35,
        Frequency.Frequent => 1.8,
        _ => 1.0,
    };

    /// <summary>Structure-density factor (settlements/wrecks/vaults; Normal = today's moderate density).</summary>
    public static double StructureFactor(this Frequency f) => f switch
    {
        Frequency.Off => 0.0,
        Frequency.VeryRare => 0.4,
        Frequency.Rare => 0.7,
        Frequency.Normal => 1.0,
        Frequency.Frequent => 1.7,
        _ => 1.0,
    };

    /// <summary>Danger multiplier (#547) for <see cref="WorldDescription.Danger"/>: scales hostile
    /// encounter odds (space ambush chance, bandit-camp presence) on top of the per-archetype gates.
    /// Normal = 1.0 so existing saves (and the default) behave exactly as before; Off disables them.</summary>
    public static double DangerFactor(this Frequency f) => f switch
    {
        Frequency.Off => 0.0,
        Frequency.VeryRare => 0.5,
        Frequency.Rare => 0.75,
        Frequency.Normal => 1.0,
        Frequency.Frequent => 1.5,
        _ => 1.0,
    };
}

/// <summary>
/// The admin-defined structured description of a world's universe (technical requirements /
/// `anf_admin_einstellungen.md` §8): how many systems, how dense the bodies, which planet
/// types appear and how often. Combined with the seed it deterministically produces the
/// galaxy layout.
/// </summary>
public sealed class WorldDescription
{
    /// <summary>Systems in a fixed galaxy. 12 since #1616 (was 8): the launcher's "Normal" tier sends no
    /// explicit count, so this default IS a normal singleplayer world and every dedicated server without
    /// <c>--systems</c>. The galaxy is metadata only (worlds load per occupied body), so the count is a
    /// content knob, not a performance one; the CLI clamps it to 1..<see cref="MaxStarSystemCount"/>. New worlds start
    /// with <see cref="NewWorldStarSystemCount"/> (#3997, <c>ServerConfig.ApplyNewWorldDefaults</c>).</summary>
    public int StarSystemCount { get; set; } = 12;

    public int PlanetsPerSystemMin { get; set; } = 2;
    public int PlanetsPerSystemMax { get; set; } = 6;

    public int MoonsPerPlanetMin { get; set; }
    public int MoonsPerPlanetMax { get; set; } = 3;

    /// <summary>How many rocks the asteroid field of a star system has (#4922, <c>AsteroidFieldRules.RocksFor</c>); Off = no
    /// fields. Every rolled system has one, so an older world gains its fields too: no body moves, and only the rocks somebody
    /// mined are saved. An admin can change it in the running world.</summary>
    public Frequency AsteroidFields { get; set; } = Frequency.Normal;
    public Frequency SpaceStations { get; set; } = Frequency.Rare;
    public Frequency Wrecks { get; set; } = Frequency.Normal;

    /// <summary>How many wormhole pairs the galaxy has (#2242) — <c>data/wormholes.json</c> turns the frequency into
    /// pairs per 12 systems; "rare" = exactly one pair in a standard universe. A save from before the feature reads the
    /// default, so existing worlds get theirs too: wormholes change no terrain and nothing about them is persisted.</summary>
    public Frequency Wormholes { get; set; } = Frequency.Rare;

    /// <summary>How many systems hold a debris field (#2353) — the frequency's odds per fixed system, tilted by the
    /// system archetype (<c>data/space_salvage.json</c>). Like <see cref="Wormholes"/> a save from before the feature
    /// reads the default and gains its fields: they are placed after the generator with their own salt, so no existing
    /// body moves and nothing about them is persisted except the salvage ledger.</summary>
    public Frequency DebrisFields { get; set; } = Frequency.Normal;

    /// <summary>How often a system holds broken old stations (#2632) — besides the one every world guarantees in its start
    /// system. The frequency scales the (rare) per-system odds of one to three derelicts; Off removes them all, the
    /// guaranteed one included. Like <see cref="DebrisFields"/> a save from before the feature reads the default and gains
    /// its derelicts: they are placed after the generator with their own salt, so no existing body moves. What players
    /// change on a derelict is persisted (docs/developer/DERELICT_STATIONS.md).</summary>
    public Frequency Derelicts { get; set; } = Frequency.Normal;

    /// <summary>How often a system holds a giant ship wreck in space (#3614, <c>GiantShipRules</c>) — besides the one every
    /// world guarantees in its start system: a fixed system rolls <c>Probability() × GiantShipRules.SpaceOddsScale</c> for
    /// one. Off removes them all, the guaranteed one included, and keeps the planets free of them too. Like
    /// <see cref="Derelicts"/> a save from before the feature reads the default (Normal) and gains its wrecks in space: they
    /// are placed after the generator with their own salt, so no existing body moves. The giant wrecks on planets come with
    /// terrain generation 42 (<see cref="GiantWrecksGeneration"/>) and only to bodies stamped for the first time.</summary>
    public Frequency GiantWrecks { get; set; } = Frequency.Normal;

    /// <summary>How often an inhabited world carries the ruin of a Scout and Pioneer Service guide tower (#3893,
    /// <c>SpsTowerRules</c>, docs/developer/SPS_TOWERS.md): the frequency scales the <c>sps_tower</c> chance of
    /// <c>data/structure_types.json</c> (Normal = as written). Off places none at all — not even the one a save otherwise
    /// guarantees on the first inhabited world it stamps. The towers come with terrain generation 47
    /// (<see cref="SkyLightsGeneration"/>) and only to bodies stamped for the first time; a save from before the option reads
    /// the default (Normal) and gains nothing.</summary>
    public Frequency SpsTowers { get; set; } = Frequency.Normal;

    /// <summary>Planet-type key → frequency. Empty means "use all known planet types at Normal".</summary>
    public Dictionary<string, Frequency> PlanetTypeFrequencies { get; set; } = new();

    public Frequency RareResources { get; set; } = Frequency.Rare;
    public Frequency Danger { get; set; } = Frequency.Normal;

    /// <summary>Per-system archetype variance (#546): when true, every star system rolls a character
    /// class (lone giant, swarm, belt, hub, desolate, pirate haven, twin worlds …) that shapes its
    /// planet/moon/asteroid/station rolls, sizes and inhabitants. MUST default to false: the galaxy is
    /// re-derived from the seed on every start, so flipping this on an existing save would change body
    /// counts and orphan already-visited worlds. New worlds switch it on at creation (ServerConfig's
    /// default description carries true; a loaded save keeps whatever its metadata stored).</summary>
    public bool SystemVariance { get; set; }

    /// <summary>Asteroid-belt layout (#683): when true, a system's landable asteroids share 1–2 orbit
    /// annuli (real BELTS — big systems may roll a second, inner one) instead of scattering across the
    /// whole disc. MUST default to false for the same reason as <see cref="SystemVariance"/>: the galaxy
    /// is re-derived from the seed on every start, so flipping this on an existing save would move the
    /// asteroid bodies players have visited or set waypoints to. New worlds switch it on at creation
    /// (ServerConfig's default description carries true; a loaded save keeps whatever it stored).</summary>
    public bool AsteroidBelts { get; set; }

    /// <summary>Continents &amp; real oceans (#704): when true, large planets (circumference ≥ 8000) may
    /// roll a bimodal continental-platform/ocean-basin terrain regime (~50 % of eligible bodies) — real
    /// continents separated by real oceans, basalt continents in lava oceans on the volcanic types. MUST
    /// default to false for the same reason as <see cref="SystemVariance"/>: terrain is re-derived from
    /// the seed, and flipping this on an existing save would relocate the oceans wholesale — a player
    /// base could wake up on the seabed. New worlds switch it on at creation (ServerConfig's default
    /// description carries true; a loaded save keeps whatever it stored).</summary>
    public bool TerrainContinents { get; set; }

    /// <summary>Volcanoes on every lava-core world + sea-mount cones (#1631): when true, every non-cratered body
    /// may grow basalt cones (not only watery breathable worlds) and a cone whose base lies under a sea is
    /// lifted into a volcanic island. MUST default to false like <see cref="TerrainContinents"/>: terrain is
    /// re-derived from the seed, and a new mountain on an existing desert save could bury a player base. New
    /// worlds switch it on at creation (ServerConfig's default description carries true).</summary>
    public bool LavaCoreVolcanoes { get; set; }

    /// <summary>Terrain generation number (#1644): which wave of landform generators a world was created with.
    /// 0 = every world created before the landscape-variety package (the classic generators only); 1 = the
    /// 2026-09 package (regional style pools, per-world scale, biome relief, new landmarks, water bodies,
    /// paints, props); 2 = the ocean-pad wave (#1618–#1622, gated by #1665: the two-dimensional dry-land
    /// nudge, deep-water islets on every world with a water sea, the plateau-and-beach islet shape);
    /// 3 = the landform completion package (2026-09): landmark paints that fill a whole column, sea-relative
    /// landmark rows (sea-floor landforms), ice/fluid overhang bands, sub-surface fluid spans, river
    /// morphology, and the landform families built on them; 4 = the flora-roster wave (#1715): the biome
    /// themes take part in the species activation roll (the terrain of a generation-4 world equals
    /// generation 3 — the roster is what changes, and a roster is as much "the world" as a mountain). MUST
    /// default to 0 like <see cref="TerrainContinents"/>: terrain is re-derived from the seed, so a loaded
    /// save keeps the generation it was created with and its terrain never moves — and neither do its
    /// landing pads, which are re-derived the same way. New worlds get the current generation from
    /// ServerConfig's creation-time description (<see cref="CurrentTerrainGeneration"/>). One integer instead
    /// of one bool per wave — every later wave is a single compare.</summary>
    public int TerrainGeneration { get; set; }

    /// <summary>The terrain generation new worlds are created with today (#1644, #1665, landform package,
    /// #1715 flora roster, #1778-#1783 new creature kinds + giant trees, 2026-09 lava pads + the Titas and Valuma
    /// planet types, 2026-09 the giants + the sand-sea planet class, #2009 the arachnid body plan, 2026-09 cave flora,
    /// #2018 big herds + the begging trait, #2024 the toxic-world class, #2038 the fruit trees, #2062 Toxica-Maxima,
    /// #2080 the bipeds + favourite foods + Mini-Michi-Paul, #2085 the Fifi plant, #2073 Arena Nigra, #2104 Justus' package:
    /// oil pockets, the worm body plan, the gas giant, #2125 the intercity monorail, #2166 the abandoned monorail stations,
    /// #2331 the spectacle terrain package, #2370/#2371 the full-height oil pockets and the oil seeps, #2437 a gas giant in
    /// almost every system, #2516 generated water sealed against caves and lower ground, #2639 the wilderness folk,
    /// #2694 the hash-variety package: world-seeded body sizes and mixed sky/flora/water colour families, gravity, settlement
    /// trades and quest-giver names, #2738 sea ice counts as wet for structure placement, #2739 world-seeded station
    /// quartermasters and vendor themes, #2833 twelve more wild plant species and mixed meadows, #2848–#2859 the tree
    /// variety and glow package, #2976 several fruits per world, picked per tree, #2988 the start system carries lead and
    /// uranium, #3005 the pumpkin as a wild species of the green worlds, #3306 KuBa-W, Jafar's school-club asteroid, #3325 the
    /// Schuppenhund on the dry worlds, #3334 the buried G.D.S. ruins flooded with Ressaw, #3416 the rune shrines, #3483 the
    /// landmarks, #3510 the structure pipeline, the school club's giant buildings with their overlay storage, #3555 the
    /// geography package: river valleys, site search with a map, sites that reserve their ground, #3602 the grown
    /// settlements: road-first villages, grown grids, terrain-following towns, a metropolis that grew, farms at the edge,
    /// #3608 the giant ship wrecks on planets, #3629/#3631 the longer and more frequent intercity lines,
    /// #3639 the lost civilizations: the Grand Technicians' sunken ruins, the Labyrinth Builders' mazes,
    /// #3680 the fallen guardian giants, the abandoned beds: a ruin's and a wreck's beds look like today's bed and
    /// work as none, the lively places: a settlement's own colour and shells, street furniture, lamps that shine, a
    /// landmark, stations with a purpose and a colour, #3893 the sky-lights: the ruins of the Scout and Pioneer Service's
    /// guide towers on inhabited worlds, the colour harmony: a world's plants, clouds, mist and water answer its sky, the flora
    /// groups: the small surface plants stand in clumps with open ground between them, #3976 the Earth species: dogs and cats
    /// as pets, cows, sheep and chickens in pens, and dogs and cats living wild on other habitable worlds, #4122 the school
    /// club animals: the Fünfbeinpferd, the Glitzerpferd, the Hai-Schwein, the Kuh-Alien and the Verrücktes Huhn, #4201 the
    /// city services: bigger settlements, a spaceport and a supermarket in every city, #4223 the city buildings: a
    /// Bürgerhaus with a mayor, a clock tower, a pharmacy and a tuning garage in the cities, and the Blocks Restaurant
    /// among the landmarks, #4267 the hives and gems: wild hives where flowers and trees grow, veins of quartz and lapis
    /// lazuli, hives and a beekeeper beside a village's fields, and the Dignarkdinner, #4341 the cosy rooms: carpets,
    /// cushioned armchairs and sofas, lamps, bookcases and shelves in the rooms of villages, cities and space stations, #4376 the
    /// training room: about every third space station from medium size up has one, #4444/#4445/#4446 the wreck signs: failing
    /// lamps and alien slime in the ship wrecks, and the DISTRU power plants on Toxica-Maxima, #4480 the police station: about
    /// every second city — never a village — has one, staffed by a settler in the old SPS armour, and so may Earth's
    /// metropolises, #4504/#4505 the Guardian lines and the SPS garages: about every second planet with air has a Guardian
    /// rail line with two Guardian stations, and the old SPS garage — holding the Guardian speeder's plan — joins the
    /// landmarks, #4548 the landscape character: calm, average and exciting worlds — how large a world's regions are, whether one
    /// biome dominates, where it is flat and where it is wild, #4592 the restaurant: about every second city — never a village — has
    /// one, served by a waiter, and so may Earth's metropolises, #4619 the implant shop: about every second city — never a
    /// village — has one, kept by a cyborg trader, and so may Earth's metropolises, the growth forms: crystal groups, ball
    /// plants and thick grass tufts stand in the middle of the plant groups, corals at the sea, vines before walls and under crowns,
    /// #4688 the town life: crater lakes that end at their rim, oil on every living world, children in every settlement with
    /// houses, and a school, a scrapyard and a fire station, #4805 the refined structures: slopes, finer edges and small parts on
    /// every building, and ruins that lose whole pieces).</summary>
    public const int CurrentTerrainGeneration = RefinedStructuresGeneration;

    /// <summary>The generation of the refined structures: in a world of this generation or later the generators lay a look over
    /// what they build — cut roof edges, stepped roofs filled to slopes, awnings, sills, small parts — as their last step
    /// (<c>WorldGeneration.StructureLook</c>). Markers, rooms and ways come out as without it, and every older generation stays
    /// bit-identical.</summary>
    public const int RefinedStructuresGeneration = 64;

    /// <summary>The generation of the town life (#4688, docs/developer/WORLD_GENERATION.md "Generation 63"). In the chunks: the
    /// water of a crater lake stands at the lowest point of its rim (#4672), and a living world always has at least one oil pocket
    /// (#4685). In the settlements stamped for the first time in such a world: a child's bed in the houses of towns, cities and
    /// Earth's metropolises (#4681), a school (#4682), a scrapyard (#4683), a fire station (#4684). Every chunk of every older
    /// generation stays bit-identical, and a settlement that stands keeps its plan.</summary>
    public const int TownLifeGeneration = 63;

    /// <summary>The generation of the growth forms (docs/developer/WORLD_GENERATION.md "Generation 62"): more than every second
    /// plant group of a world that <c>data/growth.json</c> names gets a heart of big bundles — crystal groups, ball plants, thick
    /// grass tufts (<see cref="GrowthForms"/>) — at a rock foot, a shore, a lava edge or a tree foot when one is near, and the small
    /// plants around it thin out by what the bundles give. Finger corals stand at warm shores, on the sea floor and beside lava,
    /// ledge vines hang before walls, blossom vines under crowns. Every chunk of every older generation stays bit-identical.</summary>
    public const int GrowthFormsGeneration = 62;

    /// <summary>The generation of the implant shop (#4619, docs/developer/CITY_BUILDINGS.md §12, docs/developer/WORLD_GENERATION.md
    /// "Generation 61"): a city stamped for the first time in a world of this generation or later draws the seventh city kits
    /// (<c>city_grown_7</c> / <c>city_grid_7</c>, <c>StructureKit.MinTerrainGeneration</c>; the sixth ones end at 60), which may
    /// hold an implant shop with its cyborg trader, and Earth's metropolises take the kit that holds an implant shop district
    /// (<c>city_earth_5</c>). Towns, villages and hamlets keep their kits. Server-side stamps only: every chunk of every older
    /// generation stays bit-identical, and every settlement that already stands replays exactly as before (its plan is
    /// pinned).</summary>
    public const int ImplantShopGeneration = 61;

    /// <summary>The generation of the restaurant (#4592, docs/developer/CITY_BUILDINGS.md §11, docs/developer/WORLD_GENERATION.md
    /// "Generation 60"): a city stamped for the first time in a world of this generation or later draws the sixth city kits
    /// (<c>city_grown_6</c> / <c>city_grid_6</c>, <c>StructureKit.MinTerrainGeneration</c>; the fifth ones end at 59), which may
    /// hold a restaurant with its waiter, and Earth's metropolises take the kit that holds a restaurant district
    /// (<c>city_earth_4</c>). Towns, villages and hamlets keep their kits. Server-side stamps only: every chunk of every older
    /// generation stays bit-identical, and every settlement that already stands replays exactly as before (its plan is
    /// pinned).</summary>
    public const int RestaurantGeneration = 60;

    /// <summary>The generation of the landscape character (#4548, docs/developer/WORLD_GENERATION.md "Generation 59"): a rolled world of
    /// this generation or later draws one of nine compositions (<see cref="LandscapeKind"/>) — its biome shares, the size of its regions,
    /// its calm and its wild land and how often the large landforms appear. The start planet always draws an average one. Every chunk of
    /// every older generation stays bit-identical.</summary>
    public const int LandscapeCharacterGeneration = 59;

    /// <summary>The generation of the Guardian lines (#4505, docs/developer/GUARDIAN_TRAIN.md, docs/developer/WORLD_GENERATION.md
    /// "Generation 58"): a planet with air of a world of this generation or later may carry one Guardian rail line — two
    /// Guardian stations in open country joined by a line with a red energy line, run by the Guardian train (#4506, #4507).
    /// Server-side stamps only: every chunk of every older generation stays bit-identical.</summary>
    public const int GuardianRailGeneration = 58;

    /// <summary>The generation of the old SPS garage (#4504): from it on the landmark <c>sps_garage</c>, whose back room holds
    /// the Guardian speeder's plan, joins a world's landmark pool (older worlds draw exactly the landmarks they drew before —
    /// <c>GameServerLandmarkGate.RemoveYoungerLandmarks</c>). The same generation as the Guardian lines.</summary>
    public const int SpsGarageGeneration = GuardianRailGeneration;

    /// <summary>The generation of the police station (#4480, docs/developer/CITY_BUILDINGS.md §10, docs/developer/WORLD_GENERATION.md
    /// "Generation 57"): a city stamped for the first time in a world of this generation or later draws the fifth city kits
    /// (<c>city_grown_5</c> / <c>city_grid_5</c>, <c>StructureKit.MinTerrainGeneration</c>; the fourth ones end at 56), which
    /// may hold a police station with its police officer — a settler who still believes in the SPS and wears its old armour —
    /// and Earth's metropolises take the kit that holds a police district (<c>city_earth_3</c>). Towns, villages and hamlets
    /// keep their kits. Server-side stamps only: every chunk of every older generation stays bit-identical, and every
    /// settlement that already stands replays exactly as before (its plan is pinned).</summary>
    public const int PoliceStationGeneration = 57;

    /// <summary>The generation of the wreck signs (#4444, #4445, #4446, docs/developer/WORLD_GENERATION.md "Generation 56"):
    /// a ship wreck ruined in a world of this generation or later leaves some of its dead lamps failing
    /// (<c>&lt;lamp&gt;_flicker</c>) and a giant wreck may hold alien slime; a Toxica-Maxima of such a world carries the two
    /// DISTRU power plants as its fixed landmark. Every wreck and every Toxica-Maxima of an older generation stays
    /// bit-identical — a giant wreck's pinned design (<c>WorldMetadata.GiantWreckDesigns</c>) would not survive a changed
    /// ruin.</summary>
    public const int WreckSignsGeneration = 56;

    /// <summary>The generation of the training room (#4376, docs/developer/LIVELY_PLACES.md §8): a kit station of medium size or
    /// bigger that is composed for the first time in a world of this generation or later may draw a kit with a training room
    /// (<c>station_&lt;tier&gt;_&lt;purpose&gt;_2</c>, <c>StructureKit.MinTerrainGeneration</c>). Only the kit pool grows: no
    /// chunk, no settlement and no station that was composed before changes.</summary>
    public const int TrainingRoomGeneration = 55;

    /// <summary>The generation of the cosy rooms (#4341, docs/developer/WORLD_GENERATION.md "Generation 54"): the room
    /// furnisher fills a room of a settlement, a city or a kit station stamped in a world of this generation or later with its
    /// furnishing level 2 (<c>RoomFurnisher.LevelFor</c>) — the level-1 pieces where they always stood, the floor light swapped
    /// for a table or floor lamp, wall shelves on top of a store room's crates, and a dyed carpet, a cushioned armchair, a
    /// sofa, stools, a bookcase or a planter box on top. Every structure of an older generation stays bit-identical: the
    /// settlement and city generators and the kit station composer take the save's generation, a planned settlement pins plan
    /// revision 4, and a whole template its stamp's generation — the server's whole-settlement path of generation 38 and later
    /// (<c>GameServer.BuildWholeSettlement</c>) passes it. The unstamped template build stays level 1 on purpose: it is only
    /// reached by worlds before generation 38, by the underground ancient ruins (ruins are never cosy) and by a test seam.
    /// Whole station templates and procedural stations have no furnished rooms at any generation.</summary>
    public const int CosyRoomsGeneration = 54;

    /// <summary>The generation of the hives and gems (#4267, docs/developer/HIVES_AND_HONEY.md): a world of this
    /// generation or later has wild hives — full <c>beehive_full</c> blocks set by a set-dressing row where flowers and
    /// trees grow (#4272) —, veins of <c>quartz_ore</c> and <c>lapis_ore</c> at the END of its planet types' ore lists
    /// (<c>OreVein.MinTerrainGeneration</c>, #4274), two or three hives and a beekeeper beside one field of a grown
    /// settlement (#4273), and may host the Dignarkdinner, the school club's hostile crystal creature (a stray record
    /// with <c>minGeneration</c> 53, #4275). Every chunk, every roster and every settlement of an older generation stays
    /// bit-identical: the row and the veins are gated, the roster appends last, the settlement plan pins its revision.</summary>
    public const int HivesAndGemsGeneration = 53;

    /// <summary>The generation of the city buildings (#4223, docs/developer/CITY_BUILDINGS.md): a body stamped for the
    /// first time in a world of this generation or later draws the fourth city kits (<c>city_grown_4</c> /
    /// <c>city_grid_4</c>, <c>StructureKit.MinTerrainGeneration</c>), whose random draws may hold a Bürgerhaus (the
    /// mayor's house), a clock tower, a pharmacy and — only beside a spaceport — a tuning garage; Earth's metropolis
    /// takes the kit that holds their districts; and the Blocks Restaurant joins the landmarks a planet may roll.
    /// Server-side stamps only: every chunk of every older generation stays bit-identical, every settlement that
    /// already stands replays exactly as before (its plan is pinned), and a planet whose landmark was rolled keeps it.</summary>
    public const int CityBuildingsGeneration = 52;

    /// <summary>The generation of the city services (#4201, docs/developer/CITY_SERVICES.md): a body stamped for the first
    /// time in a world of this generation or later draws the third settlement kits (<c>&lt;tier&gt;_grown_3</c> /
    /// <c>&lt;tier&gt;_grid_3</c>, <c>StructureKit.MinTerrainGeneration</c>) — a bigger box, more lots and above all more
    /// houses per tier — and every city of those kits holds a spaceport (an apron with six landing fields, placed by the
    /// planner before anything else grows) and a supermarket (a hall with a grocer and three to five machines). Server-side
    /// stamps only: every chunk of every older generation stays bit-identical, and every settlement that already stands
    /// replays exactly as before (its plan is pinned).</summary>
    public const int CityServicesGeneration = 51;

    /// <summary>The generation of the school club animals (#4122, docs/developer/WORLD_GENERATION.md §65): a record of
    /// <c>data/creatures.json</c> with <c>minGeneration</c> 50 — the Fünfbeinpferd, the Glitzerpferd, the Hai-Schwein, the
    /// Kuh-Alien and the Verrücktes Huhn — joins the roster of a fitting world with its <c>wildElsewhere</c> chance
    /// (<c>StrayAnimals</c>, which honours the record's <c>minGeneration</c> since this generation), each with its own colours
    /// on that world (<c>worldLooks</c>); and the pens of such a world may keep the ones marked <c>pen</c>
    /// (<c>KeptAnimals</c>, the same gate). Appended after every other species, so no rolled or authored species moves.
    /// Server-side and roster only: every chunk stays bit-identical, and an older world keeps its rosters, pets and pens.</summary>
    public const int SchoolClubAnimalsGeneration = 50;

    /// <summary>The generation of the Earth species away from Earth (#3976, docs/developer/WORLD_GENERATION.md §64): in a world of
    /// this generation or later a person's pet (a household's, the animal tamer's) may be a species the record marks
    /// <c>pet</c> (the dog, the cat) and a pen may keep one it marks <c>pen</c> (the cow for milk, the sheep for wool, the
    /// chicken for eggs) although the world's roster does not hold it — half of them, by a stable hash of the person or the
    /// pen, where the world has a candidate of its own (<c>KeptAnimals</c>); and a species with <c>wildElsewhere</c> joins the
    /// roster of a habitable world that is not one of its homes with that chance, rolled from its own salted sub-seed and
    /// appended after every other species (<c>StrayAnimals</c>), so no rolled or authored species moves. On a home world of
    /// such a species (Earth) every pet and pen animal is one of them, whatever the generation. Server-side and roster only:
    /// every chunk of every older generation stays bit-identical, and an older world keeps its rosters, pets and pens.</summary>
    public const int EarthSpeciesGeneration = 49;

    /// <summary>The generation of the flora groups (#3931, the scatter rules): in a world of this generation
    /// or later the small surface plants (one flower, tuft or bush above the ground) no longer sprinkle evenly but stand in
    /// groups — a jittered grid of group centres about eight blocks apart, a cell holding a group more often away from the
    /// mid-scale clearings, each group a ragged disc of about two to four blocks radius that is densely planted and mostly of
    /// one species, with only a stray plant on the ground between. Each group is wrapped in a ring out to one and a half times
    /// its radius: on lush ground, what the density cap cuts off inside a group goes into its ring, so the clump grows larger
    /// instead of the meadow between the clumps filling up. The plants per area stay what they were (the group factor
    /// averages one; the richness mask, biome, beach and cold factors multiply on top as before). Every input is a stateless
    /// hash of the seed and the wrapped column, and the rule is gated on this generation (<c>WorldGenerator.FloraGroupsGen48</c>),
    /// so every older generation keeps its chunks bit for bit. Shares generation 48 with the colour harmony.</summary>
    public const int GroupedFloraGeneration = 48;

    /// <summary>The generation of the rare red and blue suns (<see cref="StarColors"/>): in a world of this generation or
    /// later every galaxy holds at least one red sun and at least one blue sun among the systems it starts with, a
    /// further one only rarely (<see cref="StarColors.RareShare"/> per system and colour), and ordinary suns from white to
    /// orange everywhere else — always in the start system, which never carries a red or a blue sun. Older worlds keep the dealt blocks (one bluish, one orange-to-red, two calm suns in every
    /// four systems), so no existing world's sun changes colour. Colours only, derived at runtime from the seed. Shares
    /// generation 48 with the colour harmony.</summary>
    public const int RareStarsGeneration = 48;

    /// <summary>The generation of the colour harmony (<see cref="WorldHarmony"/>): in a world of this generation or later the
    /// sky stays the anchor and the other per-world colours answer it — the tree crowns take one hue beside, a third away
    /// from or opposite the sky's, every other wild plant species one of three hues around the crowns', and a tinted cloud
    /// deck, a tinted mist, tinted water and the plants' base hue sit next to the sky's. Colours only, computed at runtime
    /// from the seed: the harmony itself changes no block (the flora groups of the same generation,
    /// <see cref="GroupedFloraGeneration"/>, do move the surface plants), and every older world keeps each of its colours
    /// exactly (the rule is gated on the SAVE's generation in <see cref="FloraTints"/>, <see cref="AtmosphereTints"/>,
    /// <see cref="MistProfiles"/> and <see cref="FluidTints"/>).</summary>
    public const int ColourHarmonyGeneration = 48;

    /// <summary>The generation of the sky-lights (#3893, docs/developer/SPS_TOWERS.md): a body stamped for the first time in
    /// a world of this generation or later may carry the ruin of a Scout and Pioneer Service guide tower (<c>sps_tower</c> in
    /// <c>data/structure_types.json</c>) when it has an inhabited settlement — stored as a structure overlay, with its
    /// <c>WorldMetadata.SpsTowers</c> record — and the first such body a save stamps carries one for sure. A server-side
    /// stamp: every chunk of every older generation stays bit-identical, and nothing else of a world reads this generation.</summary>
    public const int SkyLightsGeneration = 47;

    /// <summary>The generation of the lively places (docs/developer/LIVELY_PLACES.md): a body stamped for the first time in a
    /// world of this generation or later plans its settlements with plan revision 2 (<c>SettlementPlan.CurrentRevision</c>:
    /// mirrored modules, a colour per settlement, street furniture, lanterns that cast light, a landmark or a whole template
    /// as the centre) from the kits made for it (<c>StructureKit.MinTerrainGeneration</c>; the older settlement kits end at
    /// the generation before, <c>StructureKit.MaxTerrainGeneration</c>), coins its settlement names from the larger name
    /// table, and a station composed for the first time gets a purpose and a colour (pinned in its kit record). Server-side
    /// stamps only: every chunk of every older generation stays bit-identical, and every settlement and station that already
    /// stands replays exactly as before.</summary>
    public const int LivelyPlacesGeneration = 46;

    /// <summary>The generation of the grown settlements (#3602): a body stamped for the first time in a world of this
    /// generation or later may draw the grown and grown-grid settlement kits (<c>StructureKit.MinTerrainGeneration</c>) — a
    /// layout planned into the site's ground and pinned as a <c>SettlementPlan</c>, stamped by its column map (no box printed
    /// into the land), protected by it, with fields, gardens and pens at its edge — and the G.D.S. city kit that grew beyond
    /// its walls. Server-side stamps only: every chunk of every older generation stays bit-identical, and every settlement
    /// that already stands replays exactly as before.</summary>
    public const int GrownSettlementsGeneration = 41;

    /// <summary>The generation of the giant ship wrecks (#3608): a body stamped for the first time in a world of this
    /// generation or later may carry a giant wreck on its ground (<c>giant_wreck</c> in <c>data/structure_types.json</c>),
    /// stored as a structure overlay. A server-side stamp: every chunk of every older generation stays bit-identical. (The
    /// giant wrecks in space are a galaxy pass of their own and reach older saves too, like the derelict stations.)</summary>
    public const int GiantWrecksGeneration = 42;

    /// <summary>The generation of the longer intercity lines (#3629–#3631, the same generation as the giant wrecks): a body
    /// stamped for the first time in a world of this generation or later may join two towns up to 2000 blocks apart (was 960),
    /// rolls its line at 0.8 (was 0.6, <c>chanceFrom</c> in <c>data/structure_types.json</c>) and clears the trees of a long
    /// corridor whole. A server-side stamp decided once and pinned in the placement records: every older line replays as it
    /// was.</summary>
    public const int LongIntercityGeneration = 42;

    /// <summary>The generation of the lost civilizations (#3639, docs/developer/CIVILIZATIONS.md): a world of this generation or
    /// later picks its civilizations' home bodies (pinned in <c>WorldMetadata.CivilizationHomes</c>), guarantees an ocean world for
    /// the Grand Technicians, and stamps the civilization sites on a home body stamped for the first time — the Grand
    /// Technicians' sunken ruins on one ocean world, the Labyrinth Builders' maze ruins on up to three toxic or airless bodies.
    /// A server-side stamp stored as structure overlays: every chunk of every older generation stays bit-identical.</summary>
    public const int CivilizationsGeneration = 43;

    /// <summary>The generation of the fallen guardian giants (#3680, #3676): a body stamped for the first time in a world of
    /// this generation or later may carry one or two huge block-built hunter robots lying on dry, flat ground
    /// (<c>guardian_giant</c> in <c>data/structure_types.json</c>), each with its <c>WorldMetadata.GuardianGiants</c> record —
    /// about one in four of them can still wake. A server-side stamp of ordinary block edits on reserved ground: every chunk of
    /// every older generation stays bit-identical.</summary>
    public const int GuardianGiantsGeneration = 44;

    /// <summary>The generation of the abandoned beds: in a world of this generation or later a ruin's or a wreck's beds are the
    /// abandoned twin (<see cref="FurnitureShapes.AbandonedBedKey"/>) — the look of today's two-cell bed, but no bed to any rule
    /// (no home spawn, no rest heal, no settler, no sleeper). Applied where such a structure is built (the giant wrecks on a
    /// planet and in space, every ruined structure the settlement stamp writes, the buried G.D.S. ruins): a one-cell bed becomes
    /// a head half, joined with the bed cell beside it or — in a giant wreck — given a foot on a free floor cell beside it.
    /// Every older generation builds its ruins and wrecks exactly as before (their beds still work).</summary>
    public const int AbandonedBedsGeneration = 45;

    /// <summary>The generation of the geography package (#3555): the surface height becomes three stages — the natural
    /// height (every older generation's whole answer), the river valleys (the ground eases down toward every surface river,
    /// #3558) and the site grade (a stamped structure's footprint is level in the generator itself and the land around it is
    /// graded, #3567) — the placement search ranks its candidates by the kind's site rules (#3564), structures build with the
    /// ground of the biome they stand on (#3565), and the biome pick reads the natural height (valleys and grades never move
    /// a biome border). Every chunk of every older generation stays bit-identical: the calibration, the river routing and
    /// the planet-map previews read the natural stage on every generation.</summary>
    public const int GeographyGeneration = 40;

    /// <summary>The generation of the school club's giant buildings: a world created at this generation or later rolls the
    /// school club's landmarks, carries the fixed landmarks of its planet type, and stores every landmark it stamps as ONE
    /// compressed structure overlay per placed landmark (its final cells, applied whenever one of its chunks loads) instead of
    /// a block edit per cell — the record's pin says <c>storage=overlay</c>. Server-side stamps only, so every chunk of every
    /// generation stays bit-identical; an older world keeps its landmarks, their block edits and their replay exactly.</summary>
    public const int SchoolClubLandmarksGeneration = 39;

    /// <summary>The generation of the structure pipeline (#3510): a world created at this generation or later stamps its
    /// structures through the unified pipeline — one footprint registry every stamper keeps clear of, the shared decay pass,
    /// placement rules from <c>data/structure_types.json</c>, wrecks built from the real ship layout — and records a
    /// procedurally composed settlement with an explicit <c>procedural</c> template instead of the ambiguous empty one
    /// (#3513). Server-side stamps only, so every chunk of every generation stays bit-identical; the gate keeps every older
    /// world's structures exactly as they were stamped and replayed.</summary>
    public const int StructurePipelineGeneration = 38;

    /// <summary>The generation of the landmarks (#3483, the school club's giant buildings): a world created at this
    /// generation or later may carry ONE landmark per planet — a giant authored building, usually a ruin derived from the
    /// intact design. A server-side stamp, so every chunk of every generation stays bit-identical; the gate only keeps a
    /// landmark from ever growing into a world created before it.</summary>
    public const int LandmarkGeneration = 37;

    /// <summary>The generation of the rune shrines (#3416, Justus' F1 reports 2026-11-08): a world created at this generation
    /// or later no longer scatters lone rune stones — the rune stones stand in small shrine ruins instead, a ring of stones
    /// around an ancient-brick altar on a worn brick floor, half of them a complete ring of eight (the Sounders' singing-shrine
    /// rule). A chunk pass, so every chunk of an older world stays bit-identical.</summary>
    public const int RuneShrineGeneration = 36;

    /// <summary>The generation of the buried G.D.S. ruins (#3334, Justus' "Alte Städte" 2026-11-01): a world created at this
    /// generation or later may carry ONE underground ruin per planet, composed from an underground kit (#3333) — always under
    /// the city of a <c>gds_desert</c> world, rarely on any other non-void planet. Older worlds never get one.</summary>
    public const int AncientRuinsGeneration = 35;

    /// <summary>The generation of the Schuppenhund (#3325, epic #3329 — Jafar's scale hound): a dry world whose type carries a
    /// <see cref="Definitions.PlanetType.ScaleHoundChance"/> may append ONE hound species to its roster, after every rolled and
    /// authored slot and from its own sub-seed, so no other species moves. Older generations never roll it.</summary>
    public const int ScaleHoundGeneration = 34;

    /// <summary>The generation of KuBa-W (#3306, Jafar's idea from the school club): a guaranteed special ASTEROID — one per
    /// galaxy, breathable, with two landing pads and a stone text monument in view of each (<c>PlanetType.TextMonuments</c>,
    /// <c>PlanetType.LandingPadCount</c>). From this generation <c>UniverseGenerator</c> also places guaranteed asteroid
    /// types and names asteroid fields after a fixed-name type, and the "Exotic worlds" slider no longer rounds a
    /// weight-1 landmark away (#3313). Older generations keep every galaxy bit for bit.</summary>
    public const int KubaWGeneration = 33;

    /// <summary>The generation of the pumpkin (#3005, epic #3000): a solid wild plant of the green worlds, rolled into the
    /// roster like every species (<c>FloraCatalog</c> MinGeneration 32 — inactive on every older world; the festivals' spawner
    /// brings it to those at runtime instead, #3006).</summary>
    public const int PumpkinGeneration = 32;

    /// <summary>The generation of the start-system ore guarantee (#2988, Lyxette 2026-10-28): the way out of the start system
    /// is the jump generator, its reactor fuel needs lead and uranium, and only a handful of planet types carry them — so a
    /// start system none of whose bodies carries one of them gets another of its bodies retyped to a type of its family that
    /// does (<c>UniverseGenerator.EnsureStartSystemJumpOres</c>), and the metallic asteroids grow a lead vein
    /// (<c>OreVein.MinTerrainGeneration</c>). Older generations keep every body's type and vein.</summary>
    public const int StartSystemJumpOresGeneration = 31;

    /// <summary>The generation of the fruit variety (#2976, 2026-10): a world with trees grows at least three of the four tree
    /// fruit shapes (<c>FloraGenerator.MinActiveFruitShapes</c>), every fruit-bearing tree picks its own fruit from them by
    /// its tree hash instead of one shape per tree KIND, and the colour belongs to the fruit shape (all apples of a world
    /// share one colour). Older generations keep their rosters, fruit cells and tints bit for bit.</summary>
    public const int MultiFruitGeneration = 30;

    /// <summary>The generation of the tree variety and glow package (#2848–#2859, 2026-10). Woods are drawn from WEIGHTED
    /// palettes with a fair pick (the classic equal slices of a bell-shaped grove value starved the first and last kinds:
    /// 0.4 % jungle trees on the jungle planet, 86 % dead snags on deserts), mix a second kind into a third of a grove, grow
    /// ten new tree shapes, vary each kind's shape per tree and build their crowns from three leaf slots, a blossom crown
    /// and a pale bark — several tree species with their own looks, colours and names on one planet. Mushroom and crystal
    /// trees finally root (alien grass, mycelium, crystal), the saguaro is a cactus block. A per-world GLOW LEVEL (40 %
    /// none, 30 % low, 20 % normal, 10 % luminous) decides how many glowing plants the surface grows and whether the prism
    /// bloom flowers above ground, and the Fifi plant grows on about every third world. Older generations keep their chunks
    /// bit for bit (every new rule sits behind this gate).</summary>
    public const int TreeVarietyGeneration = 29;

    /// <summary>The generation of the mixed meadows (#2833, 2026-10): twelve more wild bushes and plants join the flora
    /// catalog (<c>FloraCatalog</c> species with <c>MinGeneration</c> 28 — inactive on every older world), and the surface
    /// flora pick stops being one species per patch. Up to generation 27 a low-frequency patch field picks the species of
    /// every column, so a whole meadow was one plant; from this generation a share of the columns
    /// (<c>WorldGenerator.MixedFloraShare</c>) picks from a per-column hash instead, weighted by the same theme weights, so
    /// different species stand side by side while the patches still read. The hash is stateless (no stream is drawn from),
    /// so every older generation keeps its chunks bit for bit.</summary>
    public const int MixedFloraGeneration = 28;

    /// <summary>The generation from which sea ice counts as WET for structure placement (#2738, 2026-10). The surface-water
    /// query deliberately reads a thick sheet (or a body frozen through) as land, because a ship may land on a frozen sea —
    /// and the structure searches used that same query: a settlement, camp, factory, lodge, outpost, monument or ruin could
    /// seat on a frozen sea at the SEABED height, under the ice, or on stilts inside the sheet. From this generation the
    /// placement gates treat any iced column as water: dry land wins, and a stilts seat stands on piles above the ice top.
    /// Unique sites and loot chests skip iced columns too. Landing pads keep reading ice as land (they anchor every structure
    /// search). Nothing in the chunk pipeline changes; the gate keeps every placement of an older world bit for bit.</summary>
    public const int SeaIceWetGeneration = 27;

    /// <summary>The generation from which a space station's quartermaster (its quest-giver) and its extra vendors' themes
    /// are seeded by the world (#2739, 2026-10) — the station twin of the settlement change in
    /// <see cref="HashVarietyGeneration"/> (#2698). Station ids repeat in every world (<c>&lt;system&gt;-st</c>,
    /// <c>pstation:&lt;owner&gt;:&lt;n&gt;</c>), so the classic names and themes, derived from the id alone, met every world with
    /// the same quartermaster and the same vendors. The first vendor stays the station's "traders"; save keys (mission ids,
    /// <c>station_&lt;n&gt;</c> chain places) never change — only names and themes. Older worlds keep theirs bit for bit.</summary>
    public const int WorldSeededStationsGeneration = 27;

    /// <summary>The generation of the hash-variety package (#2694, 2026-10): choices that used to read a poorly mixed
    /// hash read <see cref="StableHashing"/> instead. A body's walkable circumference (#2691) comes from the mixed hash of
    /// its id salted with the world seed (<see cref="WorldConstants.CircumferenceFor(string, WorldConstants.WorldSizeClass,
    /// float, long, int)"/>) — before, the classic <c>h·31+c</c> of the id alone gave every planet of a standard system
    /// the same size and every world the same sizes per system index; and the per-world sky/cloud, flora-base and "auto"
    /// water colour families (#2692) pick from the mixed hash of (location, seed) instead of <c>h·31+c ^ seed</c>, which
    /// gave neighbouring bodies the same family five times in six. A body's gravity (#2697, <see cref="BodyGravity"/>)
    /// rolls from the mixed hash of (id, seed) too — the classic roll gave the planets of a system the same gravity — and a
    /// settlement's trade and quest-giver name (#2698) come from its body-aware place key instead of its name alone. A
    /// world's terrain is derived from its circumference, so the gate is what keeps every world of an older generation at
    /// its size, colours, gravity, vendors and NPC names bit for bit.</summary>
    public const int HashVarietyGeneration = 26;

    /// <summary>The generation of the wilderness folk (#2639, 2026-10): <b>lodges</b> — a small hut in the open land with one or
    /// two residents who gather, mine, chop or hunt around it (#2640-#2645) — and <b>wanderers</b>, named travellers met on the
    /// way (#2646). Both are server-side (a stamp after the bandit camps with placement records, voxels once; transient NPCs);
    /// nothing in the chunk pipeline changes, so every chunk of every generation is bit-identical — the gate only keeps a lodge
    /// from ever growing into, and a wanderer from ever walking through, a world of an older generation.</summary>
    public const int WildernessFolkGeneration = 25;

    /// <summary>The generation of sealed water (#2516, 2026-10): generated water is enclosed. Blob caves and worm tunnels keep
    /// one cell away from the water of the neighbouring columns (and a tunnel never opens the bed under a column's own water);
    /// a pond fills to ONE level — the lowest ground on its rim — instead of each column's own height, so its surface is flat
    /// and never stands above the ground beside it (a pond-mask column whose carved bed would sit above that level stays dry
    /// land, a component too large to resolve keeps the classic fill); the pond slope gate also looks at the direct
    /// neighbours; and a flowing river reach lowers its water to its lowest bank. The fluid automaton treats generated water
    /// above the sea level as finite (#2515), so an open side used to let a pond drain the moment it was touched. Every older
    /// generation keeps its chunks bit for bit.</summary>
    public const int WaterSealGeneration = 24;

    /// <summary>The generation from which almost every star system has a gas giant (#2437, 2026-10): the outermost planet of
    /// every system with at least two planets becomes one in about 85 % of systems, and a system of four planets or more
    /// hangs a second one on the orbit inside with about 35 %; the start system, a one-planet system, the galaxy's first
    /// breathable planet and the once-per-galaxy landmarks are never retyped. Generations 18–22 keep the old roll (a lone
    /// giant always, one other system in six) — the galaxy is re-derived from the seed on every start, so a saved world's
    /// pinned generation is what keeps its planets where its player left them.</summary>
    public const int GasGiantPerSystemGeneration = 23;

    /// <summary>The generation of the oil you can find (#2377, 2026-10): the oil pockets reach the half-height they were
    /// designed with (#2370 — below this generation the half-height read hash bits the pocket's own chance roll had already
    /// zeroed, so every pocket was a pancake at most four cells of oil high), and about a third of them <b>seep</b> (#2371): a
    /// solid tar chimney from the pocket's shell up to the ground, a tar patch on the surface and a small oil puddle on dry
    /// land. Both read only hash bits no older roll used, behind their profile flags, so a world of any older generation keeps
    /// every pocket and every chunk bit for bit.</summary>
    public const int OilSeepGeneration = 22;

    /// <summary>The generation of the spectacle terrain package (#2331, 2026-10): arch lands, pillar islands with
    /// balconies and crowns, bridge mesas and the impossible table mountains, wave rocks and rock shelters, cave
    /// portals and daylight halls, fossils, and four planet types where each family is dense. Every family is a row
    /// in a table that already existed, gated on this generation through its profile flag; bands may carry their own
    /// material from here on (<c>BandKind.Rock</c> / <c>BandKind.Crown</c>) and the per-column band scratch grew
    /// 10 → 16. A world of any older generation keeps its terrain bit for bit — and so do its landing pads, which the
    /// planner now keeps from under a band and over a cavern on the new worlds only.</summary>
    public const int SpectacleGeneration = 21;

    /// <summary>The generation of the abandoned monorail stations (#2166, 2026-10, Justus' idea): on some worlds the ruin of
    /// an old station hall — caved-in roof, a derelict wagon on the track bed, the dead line beyond, salvage and station
    /// notices. Like the intercity line it is a server-side stamp (placement records, voxels once, after the ruins); nothing
    /// in the chunk pipeline changes, so every chunk of every generation is bit-identical — the gate only keeps a ruin from
    /// ever growing into a world of an older generation.</summary>
    public const int RailRuinGeneration = 20;

    /// <summary>The generation of the intercity monorail (#2125, 2026-09, Justus' idea, Marcel's rules): a world with at least
    /// two inhabited towns or cities has a chance to carry one generated train line between the closest pair of them — a
    /// station at each end, pylons along the route, a clear corridor, and a public train that shuttles between the stations
    /// and waits at each one. It is a server-side stamp after the settlements (placement records, voxels once); nothing in
    /// the chunk pipeline changes, so every chunk of every generation is bit-identical — the gate only keeps a line from
    /// ever growing into a world of an older generation.</summary>
    public const int IntercityRailGeneration = 19;

    /// <summary>The generation of Justus' package (#2104, 2026-09): <b>oil</b> (#2106) — a finite, still liquid in sealed
    /// tar-rimmed pockets 40–120 below the surface of every living world (<c>PlanetType.HasLife</c>), harvested with the fluid
    /// pump; the <b>worm</b> body plan (#2109) — legless slitherers rolled last for some standard Land species; and the
    /// <b>gas giant</b> world class (#2112). Every new field defaults to its classic no-op and every roll is appended after
    /// every older roll, so a world of any older generation keeps its terrain, its roster and its chunks bit for bit.</summary>
    public const int OilGeneration = 18;

    /// <summary>The generation of the worm body plan (#2109, the same wave as <see cref="OilGeneration"/>): a standard Land
    /// species may roll <c>CreatureBodyPlan.Worm</c> — legless, a chain of links, the slither style — as the LAST draw, and
    /// the legged slitherer roll (a long body with legs that "slithered") is gone. Older rosters keep every species bit for bit.</summary>
    public const int WormGeneration = 18;

    /// <summary>The generation of the sea giant (#2111, the same wave as <see cref="OilGeneration"/>): a <b>leviathan</b> —
    /// the largest form of water life — lives under every deep sea of a living water world (<c>GiantRules.HostsLeviathan</c>),
    /// on the sandworm's model: it hears swimmers, boats and fish, breaches, strikes and swallows. Rolled outside the roster
    /// like every giant, so no older world's species move; an older save never hosts one.</summary>
    public const int LeviathanGeneration = 18;

    /// <summary>The generation of the gas giant (#2112, the same wave as <see cref="OilGeneration"/>): a world class with no
    /// solid surface — a lethal sea of gas over the whole heightfield, floating islands above it, metal landing decks, sky
    /// cities with a breathable pocket, and the passive <b>sky giant</b> drifting between the islands. The galaxy's
    /// <c>LoneGiant</c> planet becomes one, plus a roll on the outermost orbit. An older galaxy keeps every body's type.</summary>
    public const int GasGiantGeneration = 18;

    /// <summary>The generation of the bipeds (#2080, 2026-09, the school club idea of Paul and Ben): an upright two-legged body
    /// plan with two arms and a big head, rolled last for some standard Land species and always peaceful
    /// (<c>CreatureBodyPlan.Biped</c>); a favourite food for every begging species, drawn from the fruit its world grows, and
    /// feed-taming (two favourite meals from one player make a companion); authored species that wait for a generation
    /// (<c>AuthoredCreature.MinGeneration</c>, Mini-Michi-Paul on the tropical worlds) and a guaranteed fruit per planet type
    /// (<c>PlanetType.GuaranteedFruit</c>, the bananas under their palms). Every roll is appended after every older roll and
    /// every new field defaults to its classic no-op, so an older world keeps its roster and its trees bit for bit.</summary>
    public const int BipedGeneration = 16;

    /// <summary>The generation of the Fifi plant (#2085, 2026-09): Sophie's tree-sized plant from the school club — a green
    /// trunk, yellow leaves, glowing pink blossoms that light their surroundings and berries that always grow back — standing
    /// in groves on every world with plant life (<c>FifiPlantRules</c>). Its berry is an authored catalog species
    /// (<c>FloraCatalog.Species.Authored</c> with this <c>MinGeneration</c>) and the stamp is gated on this generation, so a
    /// world of any older generation keeps its terrain, its roster and its chunks bit for bit.</summary>
    public const int FifiPlantGeneration = 16;

    /// <summary>The generation of Arena Nigra (#2073, 2026-09): Theo's once-per-galaxy black-sand landmark planet and the
    /// hunting sandworms — a sand sea of any granular block (the sea biome's, not the literal <c>sand</c>), an authored giant
    /// per type (<c>PlanetType.AuthoredCreatures</c> with a giant body plan) and a worm count per type
    /// (<c>PlanetType.SandwormCount</c>), sandworms that hear the animals walking on the sea and swallow what a breach hits
    /// (<c>CreatureSpecies.SwallowsCreatures</c>, rolled true from this generation on), and the Crystal Net's sound devices as
    /// vibration sources. Every new field defaults to its classic no-op and the worm's hunting is gated on this generation,
    /// so an older sand-sea world keeps its terrain, its roster and its worm's manners bit for bit.</summary>
    public const int ArenaNigraGeneration = 17;

    /// <summary>The generation of Toxica-Maxima (#2062, 2026-09): Justus' once-per-galaxy toxic landmark planet — tainted
    /// ground and ores, dead forests of tainted wood (<c>PlanetType.DeadTreeBlock</c>), contaminated fauna with green eyes
    /// (<c>PlanetType.ContaminatedFauna</c>), a rolled eye colour for EVERY new species (<c>CreatureSpecies.EyeRgb</c>), a
    /// sky colour, a storm floor and an acid precipitation per type, a factory count and roster per type. Every new field
    /// defaults to its classic no-op and is read on generation-15 worlds only, so an older world keeps its terrain, its
    /// roster and its weather bit for bit.</summary>
    public const int ToxicaMaximaGeneration = 15;

    /// <summary>The generation of the fruit trees (#2038, 2026-09): about a third of the leafy trees hang fruit under their
    /// crowns — four fruit shapes (appended <c>FloraCatalog</c> species with this <c>MinGeneration</c>), the shape and colour
    /// rolled per tree kind and world (<c>FruitRules</c>), toxic exactly when the world's tree species is. The stamp and the
    /// roster entries are gated on this generation and the colour lives in the cell's tint modifier, so a world of any older
    /// generation keeps its trees, its roster and its chunks bit for bit.</summary>
    public const int FruitTreesGeneration = 14;

    /// <summary>The generation of the toxic worlds (#2024, 2026-09): the <c>toxic_world</c> planet class, whose worlds ROLL
    /// their traits (corrosive air, toxic water, cave fauna, rare-ore outcrops — <c>WorldTraits</c>). A data-only planet
    /// type gated on this generation, so no older galaxy ever rolls it; every trait with a real chance (between 0 and 1)
    /// rolls only on a world of this generation, and every new field defaults to its classic no-op, so an older world
    /// (Titas included) stays bit for bit what it was.</summary>
    public const int ToxicWorldsGeneration = 13;

    /// <summary>The generation of the big herds (#2018, 2026-09): a peaceful standard-plan Land species may roll a herd of 6–12
    /// instead of the classic 2–3, and a passive one may roll the begging trait (<see cref="Definitions.CreatureSpecies.BegsForFood"/>).
    /// Both draws come AFTER every older roll (the arachnid draw included) and only on a generation-12 world, so a world of
    /// any older generation keeps its roster bit for bit. No terrain change — a seed lands on the same planet type as before.</summary>
    public const int BigHerdsGeneration = 12;

    /// <summary>The generation of the cave flora wave (2026-09): plants in caves (a cave habitat with its own species,
    /// the fungi of the surface also growing underground, glowers that light their surroundings), the rainbow glow
    /// class (every plant its own colour, in caves and in rare surface clusters), and cold-adapted species that
    /// survive the cold (plus altitude snow and ice hosting their own flora). Species of this wave carry
    /// <c>MinGeneration</c> 11 and every generator change is gated on it, so an older world keeps its plants bit
    /// for bit.</summary>
    public const int CaveFloraGeneration = 11;

    /// <summary>The generation of the arachnid body plan (#2009): a speeder-sized eight-legger rolled into the Land pool
    /// AFTER every older roll (the same discipline as the generation-6 kinds), so a world of any older generation keeps
    /// its roster bit for bit. No terrain changes in this wave — a seed lands on the same planet type as before.</summary>
    public const int ArachnidGeneration = 10;

    /// <summary>The generation of the giants (#2004): the sand-sea planet class (a calibrated sea region of deep sand with
    /// no caves under it), the procedural colossus on very flat, light worlds and the sandworm of the sand seas. Every
    /// field of this wave has a classic no-op default and every giant lives outside the procedural roster, so an older
    /// world's terrain and fauna stay bit-for-bit what they were.</summary>
    public const int GiantsGeneration = 9;

    /// <summary>The generation of the city worlds (#1793): the G.D.S. lava desert with its one walled city. A
    /// data-only planet type gated on this generation, so no older galaxy ever rolls it; the composer itself
    /// keys off the type, not the generation.</summary>
    public const int CityWorldsGeneration = 7;

    /// <summary>The generation of the new-kinds wave (#1778-#1783): the Ray body plan (water + sky), the air fish,
    /// multi-headed / multi-winged / multi-finned bodies and the giant trees. Every roll of this wave is appended
    /// AFTER the last generation-5 roll and only applied on a world of this generation or later, so an older
    /// world's roster stays bit-for-bit what it was; the giant trees are a separate stamp pass gated the same
    /// way (an older world's woods never change).</summary>
    public const int NewKindsGeneration = 6;

    /// <summary>The generation of the school club wave 3 (#1756): the gen-5 planet types, the authored species
    /// overlay on the creature rosters, the strict floral theme, hanging flora, the new prop / giant-flora /
    /// landmark rows and per-world water tints. The terrain of every older type equals generation 4; everything
    /// in this wave is an appended table row or a data field with a classic no-op default.</summary>
    public const int AuthoredContentGeneration = 5;

    /// <summary>The generation from which the flora roster's activation roll reads the biome themes as well as
    /// the planet theme (#1715). Older worlds keep the planet-only roll — a changed roll would rename and
    /// re-pick every species they ever grew.</summary>
    public const int BiomeThemeRosterGeneration = 4;

    /// <summary>The generation from which landing pads use the ocean-pad rules (#1665): the 2-D nudge with the
    /// ocean search budget, islets under every deep all-water pad, the plateau islet shape. Older saves keep the
    /// longitude-only march, the rolled ocean-world islet and the plain sand mound they were created with.</summary>
    public const int OceanPadsGeneration = 2;

    /// <summary>The generation from which landing pads treat LAVA like deep water (2026-09, "landed in the lava"): the
    /// dry-footprint test reads every lava and water body the generator makes (lava rivers, caldera and shield lakes,
    /// gen-3 flows, gen-1 lakes — not just the seas and craters), and a pad that still stands in lava after the
    /// nudge gets a basalt islet over the melt instead of a shaft cut into it. Older saves keep the pads they were
    /// created with; their lava pads are only flagged (<c>Molten</c>) so a ship is parked elsewhere.</summary>
    public const int LavaPadsGeneration = 8;

    /// <summary>Generation 8 also reads the extreme-planet fields of a type (2026-09, Titas + Valuma): snow cover, fixed ice
    /// sheets, hot zones, dead forests, calm terrain, the structure whitelist. Every other type leaves them at their no-op.</summary>
    public const int ExtremePlanetsGeneration = 8;

    /// <summary>The generation from which a start system in <c>sys0</c> gets a REAL station when it rolled none (#1924) —
    /// older saves keep the synthesized <c>sys0-st-local</c> fallback they may already have boarded. A start system
    /// anywhere else gets the real station on every save: nothing guaranteed one there before.</summary>
    public const int StartStationGeneration = 8;

    /// <summary>Growing galaxy (#1123): when true, hyperjumping into one of the current OUTERMOST systems
    /// appends a brand-new system beyond it (deterministic — system N is a pure function of seed + N — and
    /// persisted via <c>WorldMetadata.GalaxyGrownSystems</c>), up to a soft cap. Defaults to false so every
    /// existing save keeps its fixed galaxy. Since #3997 the creation UI no longer offers it (new worlds get the
    /// <see cref="HiddenStarMap"/> instead); worlds created with it keep growing.</summary>
    public bool GalaxyGrowth { get; set; }

    /// <summary>Hidden star map (#3997, docs/developer/HIDDEN_STAR_MAP.md): the whole galaxy is generated at creation, but
    /// a rolled system stays off a player's star map — and is no jump or travel target — until that player (or an ally)
    /// has charted it: entering a system charts 1–4 of its nearest neighbours, a radar array charts more, a wormhole scan
    /// charts its far end, a named story place charts its system, a finished relay shows its system to everyone. A world
    /// with it never grows (<see cref="GalaxyGrowth"/> is ignored). MUST default to false: a save whose metadata predates
    /// the feature keeps its open map. New worlds get it from <c>ServerConfig.ApplyNewWorldDefaults</c>.</summary>
    public bool HiddenStarMap { get; set; }

    /// <summary>The galaxy size a new world gets by default (#3997): the world options' "Normal" of 24 / 36 / 48 / 64.</summary>
    public const int NewWorldStarSystemCount = 36;

    /// <summary>The largest galaxy the server accepts (<c>--systems</c> is clamped to 1..this).</summary>
    public const int MaxStarSystemCount = 64;

    // --- World options (creation-time; baked into the save's metadata — they shape worldgen) ---

    /// <summary>Flora/tree density factor applied on top of each world's seeded variation.</summary>
    public Frequency FloraDensity { get; set; } = Frequency.Normal;

    /// <summary>How readily inhabited/ruined settlements stamp on suitable worlds.</summary>
    public Frequency Settlements { get; set; } = Frequency.Normal;

    /// <summary>How readily a crashed-ship wreck stamps on a world's surface.</summary>
    public Frequency PlanetWrecks { get; set; } = Frequency.Normal;

    /// <summary>How readily buried vault ruins stamp (0–2 per world at Normal).</summary>
    public Frequency Vaults { get; set; } = Frequency.Normal;

    /// <summary>Scales the spawn weights of EXOTIC planet types (data flag `exotic` in planets.json)
    /// relative to the common ones — one slider instead of 17 (an advanced per-type page can still
    /// fill <see cref="PlanetTypeFrequencies"/>, which always wins when non-empty).</summary>
    public Frequency ExoticWorlds { get; set; } = Frequency.Normal;

    // --- Hand-designed structure templates (editor output; rolled in place of the procedural generator) ---

    /// <summary>How readily a space station slot stamps a hand-designed template instead of a procedural
    /// one (uses <see cref="FrequencyExtensions.Probability"/> as the chance; Off ⇒ always procedural).
    /// Only ever fires when the matching tier sub-pool has at least one enabled template.</summary>
    public Frequency StationTemplateUse { get; set; } = Frequency.Rare;

    /// <summary>Settlement twin of <see cref="StationTemplateUse"/>.</summary>
    public Frequency SettlementTemplateUse { get; set; } = Frequency.Rare;

    /// <summary>Structure-template packs enabled for this world (matches <c>StructureTemplate.Pack</c>).
    /// Empty ⇒ all packs allowed. Lets a world opt into a subset of authored stations/settlements.</summary>
    public List<string> EnabledStructurePacks { get; set; } = new();
}
