// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>One biome's surface make-up within a planet (World systems).</summary>
public sealed class Biome
{
    public string SurfaceBlock { get; set; } = "dirt";
    public string SubSurfaceBlock { get; set; } = "dirt";

    /// <summary>Optional flora theme override for this biome (see <see cref="FloraThemes"/>). Empty = inherit
    /// the planet's <see cref="PlanetType.FloraTheme"/>. Lets one region of a world read tropical and another
    /// arid, beyond just a different surface block.</summary>
    public string FloraTheme { get; set; } = string.Empty;

    /// <summary>Per-biome multiplier on surface-flora density (1.0 = the planet's density). Makes one biome a
    /// lush meadow and another sparse scrub within the same world.</summary>
    public double FloraDensityMul { get; set; } = 1.0;

    /// <summary>Per-biome multiplier on tree density (1.0 = the planet's tree density; 0 = a treeless biome).</summary>
    public double TreeDensityMul { get; set; } = 1.0;

    /// <summary>Per-biome multiplier on the RELIEF under it (#1645, terrain generation 1 only): a mud marsh at
    /// 0.35 lies flat next to stone country at 1.5 on the same world. Applies to the style/archetype relief,
    /// never to the baseline (continents, escarpments) or landmarks. 1.0 = the planet's relief.</summary>
    public double ReliefMul { get; set; } = 1.0;

    /// <summary>A hot zone (2026-09, Titas): this biome is the volcanic region of its world — basalt and ash, lava in its
    /// ponds, never snow or ice — laid out by <see cref="PlanetType.HotZoneShare"/> instead of the altitude mix.</summary>
    public bool HotZone { get; set; }

    /// <summary>The sand sea (generation 9, #2000): this biome is the deep-sand sea of its world, laid out by
    /// <see cref="PlanetType.SandSeaShare"/> instead of the altitude mix — flat dunes, sand to
    /// <see cref="PlanetType.SandSeaDepth"/>, no caves under it; the sandworm's habitat.</summary>
    public bool SandSea { get; set; }

    /// <summary>The air temperature of this biome in °C (a hot zone's +100), or null to use the planet's.</summary>
    public double? Temperature { get; set; }
}

/// <summary>An ore vein generation rule for a planet type.</summary>
public sealed class OreVein
{
    /// <summary>Block key placed when the vein noise threshold is met (e.g. "iron_ore").</summary>
    public string Block { get; set; } = string.Empty;

    /// <summary>0..1 — higher means more common. Compared against vein noise.</summary>
    public double Rarity { get; set; } = 0.1;

    /// <summary>Depth band below the surface in which this ore can spawn.</summary>
    public int MinDepth { get; set; }
    public int MaxDepth { get; set; } = 256;

    /// <summary>The first terrain generation that grows this vein (#2988: the metallic asteroids' lead from generation 31);
    /// 0 = every generation. An older world neither places nor surveys it, and every other vein keeps its seed (the seed
    /// follows the vein's place in the list, so a gated vein goes at the END of its list).</summary>
    public int MinTerrainGeneration { get; set; }

    /// <summary>Whether a world of terrain <paramref name="generation"/> grows this vein.</summary>
    public bool GrowsAt(int generation) => MinTerrainGeneration <= generation;

    /// <summary>Computed at content load, never from data (#1122): true when the ore's block needs a
    /// tier-2 tool (titanium/cobalt/uranium/platinum/tungsten/neodymium/diamond class) — exactly these
    /// veins get the frontier richness boost in outer star systems.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RareTier { get; set; }
}

/// <summary>
/// Data-driven planet generation profile, loaded from <c>data/planets.json</c>. Drives
/// the deterministic, seed-based world generator (block palette, terrain shape, ores,
/// caves). Same data is used on client (preview) and server (authoritative).
/// </summary>
public sealed class PlanetType
{
    public string Key { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;

    /// <summary>Average surface height (world Y).</summary>
    public int BaseHeight { get; set; } = 64;

    /// <summary>Maximum deviation of the surface from <see cref="BaseHeight"/>.</summary>
    public int Amplitude { get; set; } = 16;

    /// <summary>Horizontal feature scale; larger = smoother, broader terrain.</summary>
    public double TerrainScale { get; set; } = 48.0;

    /// <summary>Overall terrain SHAPE for this world type, so worlds read structurally different — not just
    /// recoloured. Empty = the default mixed archetype blend (flats→rolling→hills→mountains→canyons across
    /// the surface). Other values reshape the heightmap: "flats", "hills", "mountains", "canyons",
    /// "mesa" (terraced plateaus + cliffs), "dunes" (parallel sand ridges), "spires" (sparse tall spikes).</summary>
    public string TerrainStyle { get; set; } = string.Empty;

    /// <summary>The style POOL (#1645, terrain generation 1): a world of this type rolls 1–3 of these styles
    /// and lays them out as regions blended in offset space, so one desert is a dune sea, the next badlands
    /// with dune fields, the third flats with buttes. Empty = the single <see cref="TerrainStyle"/> (every
    /// generation-0 world ignores the pool). Same style names as <see cref="TerrainStyle"/> plus the
    /// generation-1 styles ("archipelago", "fjordlands", "downs", "shattered", "terraces", "drumlins", "glacial").</summary>
    public List<string> TerrainStyles { get; set; } = new();

    /// <summary>The landscape compositions a world of this type may roll (#4548, terrain generation 59; keys of
    /// <see cref="LandscapeKinds"/>): "wide_plain", "lone_mountains", "gentle_country", "colourful_mix", "broad_regions",
    /// "scattered_patches", "two_halves", "great_mountains", "torn_country". The list is the type's identity: a highland names no
    /// plain, a salt flat no high mountains. Empty = no character, the classic ground (the authored worlds). Frozen for the
    /// generation it shipped with: a change moves the ground of existing worlds.</summary>
    public List<string> Landscapes { get; set; } = new();

    /// <summary>The calmest a rolled character may make this type's own relief (#4555, a factor; 1 = the type's relief).</summary>
    public double LandscapeReliefMin { get; set; } = 0.3;

    /// <summary>The wildest a rolled character may make this type's own relief (#4555, a factor).</summary>
    public double LandscapeReliefMax { get; set; } = 2.2;

    /// <summary>What grows on this type in big bundles (terrain generation 62): its row of <c>data/growth.json</c>, handed over
    /// at content load, or null — the table names the type not, so none does.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public GrowthWorld? Growth { get; set; }

    /// <summary>The first terrain generation whose galaxies may roll this type (#1649). 0 = every galaxy; the
    /// eight data-only types of the landscape-variety package carry 1, so a classic-generation galaxy (every
    /// existing save, every test world pinned to generation 0) keeps its exact planet roll — "new worlds only"
    /// holds for the planet mix as well as for the terrain.</summary>
    public int MinTerrainGeneration { get; set; }

    /// <summary>Terrain feature tags this type opts into (#1644): "volcanic", "salt", "buttes", "hoodoos",
    /// "crystal", "wind", "wetland", "glacial", "inselbergs", plus "karst" and "reef" (terrain generation 3;
    /// see <see cref="TerrainTag"/>). The generator gates
    /// its landform families on these — never on the type key — so a data-only type can carry any family.</summary>
    public List<string> TerrainTags { get; set; } = new();

    /// <summary>Computed at content load from <see cref="TerrainTags"/>, never from data (#1644).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public TerrainTag Tags { get; set; }

    /// <summary>True when the type carries <paramref name="tag"/> (#1644).</summary>
    public bool HasTag(TerrainTag tag) => (Tags & tag) != 0;

    /// <summary>Signature alien terrain (item 21 V5): when true, chunks of solid land float in the sky high
    /// above the surface — drifting voxel islands you reach by flying up or building a tower. Off by default.</summary>
    public bool FloatingIslands { get; set; }

    /// <summary>The gas giant (#2112, generation 18): <c>"gas"</c> makes the world's sea a sea of GAS that floods the whole
    /// heightfield (the <c>gas</c> block: a still liquid you sink into and die in; there is no solid surface) — with
    /// <see cref="FloatingIslands"/> the islands are the only ground. Empty (every classic type) = the water/lava rule.</summary>
    public string SeaFluid { get; set; } = string.Empty;

    /// <summary>True for the gas-giant class (#2112): the sea is gas.</summary>
    public bool IsGasWorld => string.Equals(SeaFluid, "gas", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Islands afloat on the sea (#1757, generation 5): lens-shaped land bodies whose top rises a few
    /// blocks above the waterline and whose keel hangs a few blocks below it, with open water between the keel
    /// and the seabed — the "schwimmende Inseln" of the rainbow planet. The world's own terrain stays almost
    /// entirely submerged (the calibration floods 95–98 % of it), so the islands ARE the land. Off by default;
    /// unrelated to <see cref="FloatingIslands"/> (the sky islands).</summary>
    public bool BuoyantIslands { get; set; }

    /// <summary>Airless barren bodies (landable asteroids, and — set per-world — airless moons): replace the
    /// rolling terrain with mostly flat regolith pocked with round impact craters (item 33).</summary>
    public bool Cratered { get; set; }

    /// <summary>The planet map this type's terrain comes from (#3978): the key of <c>data/maps/&lt;key&gt;.bbmap</c>. Empty
    /// (every procedural type) = rolled or cratered terrain. A map world takes its ground and its biome classes from the
    /// map (the <c>Map*</c> fields shape the height curve), floods with water at <see cref="MapSeaLevelY"/> when it has
    /// water, keeps its whole biome list in order (class <c>i</c> = biome <c>i</c>) and carries no giant landforms.</summary>
    public string TerrainMap { get; set; } = string.Empty;

    /// <summary>True when the type's terrain comes from a planet map (<see cref="TerrainMap"/>).</summary>
    public bool HasTerrainMap => !string.IsNullOrEmpty(TerrainMap);

    /// <summary>Map worlds (#3978): the world Y of the map's 0 m — the sea level when the world has water.</summary>
    public int MapSeaLevelY { get; set; } = 80;

    /// <summary>Map worlds: metres per block from 0 m up to <see cref="MapKneeMetres"/> — the stretched lowlands.</summary>
    public int MapLowlandMetresPerBlock { get; set; } = 20;

    /// <summary>Map worlds: the elevation (metres) where the lowland stretch hands over to the highland compression.</summary>
    public int MapKneeMetres { get; set; } = 1500;

    /// <summary>Map worlds: metres per block above <see cref="MapKneeMetres"/> — the compressed high mountains. The
    /// defaults put 8,848 m (Everest) at Y 283, just under the generator's terrain cap (288).</summary>
    public int MapHighlandMetresPerBlock { get; set; } = 57;

    /// <summary>Map worlds: metres per block below 0 m (the sea floor, or a dry world's low ground).</summary>
    public int MapOceanMetresPerBlock { get; set; } = 120;

    /// <summary>Map worlds: the deepest the ground reaches below <see cref="MapSeaLevelY"/> (blocks) — the defaults reach
    /// it from about 5,700 m below sea level; deep-sea trenches are held there.</summary>
    public int MapOceanMaxDepth { get; set; } = 48;

    /// <summary>Map worlds: the amplitude (blocks) of the small rolled detail laid over the map, so a slope between two
    /// cells is no flat ramp. It fades out toward the coast, so the coastline stays the map's.</summary>
    public int MapDetailAmplitude { get; set; } = 3;

    public string SurfaceBlock { get; set; } = "dirt";
    public string SubSurfaceBlock { get; set; } = "dirt";
    public string DeepBlock { get; set; } = "stone";

    /// <summary>Thickness of the surface/sub-surface layer before deep blocks begin.</summary>
    public int SurfaceDepth { get; set; } = 4;

    public List<OreVein> Ores { get; set; } = new();

    /// <summary>3D-noise threshold above which a solid cell is carved into a cave (0 disables caves).</summary>
    public double CaveThreshold { get; set; } = 0.0;

    /// <summary>Probability per eligible deep cell of spawning a rare data cache (0 disables).</summary>
    public double DataCacheRarity { get; set; } = 0.0;

    // --- Day/night & weather (World systems) ---

    /// <summary>Length of a full day on this planet, in seconds.</summary>
    public double DayLengthSeconds { get; set; } = 600.0;

    /// <summary>0..1 bias toward rain/storm weather on this planet (deserts low, ocean worlds high).</summary>
    public double StormChance { get; set; } = 0.35;

    /// <summary>Base air temperature for this planet type, in °C. Each world adds a small seeded variation, plus
    /// weather + day/night, so there are also "especially hot/cold" worlds. Drives the precipitation form.</summary>
    public double BaseTemperature { get; set; } = 15.0;

    /// <summary>
    /// Weather behaviour: "dynamic" (changes over time), "clear" (no clouds, never changes) or
    /// "overcast" (always cloudy). Lets some planets have no weather at all.
    /// </summary>
    public string Weather { get; set; } = "dynamic";

    /// <summary>How fast this planet type's weather turns over (#900). 1 = the seeded per-world default;
    /// above 1 gives shorter, more frequent episodes, below 1 long brooding ones. Null = seeded per world.</summary>
    public double? WeatherVolatility { get; set; }

    /// <summary>How hard this planet type's wet/dry seasons swing, 0..0.5 (#900). 0 = no seasons.</summary>
    public double SeasonAmplitude { get; set; } = 0.35;

    /// <summary>#3041: how many °C summer is warmer and winter colder than the year's middle on this planet type (the four
    /// seasons, <c>PlanetSeasons</c>). 0 = no four seasons; an airless or void type never has them.</summary>
    public double SeasonTemperature { get; set; } = 8.0;

    /// <summary>#3993: the season profile of a body of this type (JSON <c>seasons</c>): <c>roll</c> (the default — rolled per
    /// world and body from <see cref="SeasonRoll"/>), or a fixed one: <c>four</c>, <c>two</c> (summer and winter),
    /// <c>rain</c> (wet and dry season), <c>one</c> (one season all year, chosen from the type's warmth), <c>spring</c> /
    /// <c>summer</c> / <c>autumn</c> / <c>winter</c> (that one all year) or <c>none</c>. The start planet always has
    /// <c>four</c> (<c>SeasonProfiles</c>).</summary>
    public string Seasons { get; set; } = "roll";

    /// <summary>#3993: the weights of the season roll for this type (JSON <c>seasonRoll</c>, keys as <see cref="Seasons"/>
    /// without <c>roll</c>); null = the default weights of <c>SeasonProfiles.DefaultRoll</c>.</summary>
    public Dictionary<string, double>? SeasonRoll { get; set; }

    /// <summary>#3994: whether a body of this type has opposite seasons in the north and the south with tropics between
    /// (JSON <c>hemispheres</c>); null = rolled per world and body (only planets with four or two seasons).</summary>
    public bool? Hemispheres { get; set; }

    /// <summary>Per-type multipliers on the weather EVENT weights, keyed by state
    /// ("acid_rain", "gale", "spore_bloom", …). Missing keys keep the catalogue default; 0 rules an
    /// event out entirely. The hard gates (atmosphere, temperature) always apply first.</summary>
    public Dictionary<string, double>? WeatherEvents { get; set; }

    // --- World variety (size & biomes) ---

    /// <summary>
    /// Biomes blended across the surface. Empty = single biome from <see cref="SurfaceBlock"/>;
    /// one entry = single biome; several = a multi-biome world (chosen per column by noise).
    /// </summary>
    public List<Biome> Biomes { get; set; } = new();

    /// <summary>Soft world radius in blocks (0 = effectively unbounded). Informational for now.</summary>
    public int WorldRadius { get; set; }

    /// <summary>0..1 chance of surface flora per eligible column (0 = no plants). Bounded: one plant per cell.</summary>
    public double FloraDensity { get; set; }

    /// <summary>Default flora theme for this world type (see <see cref="FloraThemes"/>): biases which species
    /// grow + the tree archetypes its woods are made of, so each world type has its own plant signature.
    /// Empty = the temperate default. Biomes may override it per region via <see cref="Biome.FloraTheme"/>.</summary>
    public string FloraTheme { get; set; } = string.Empty;

    /// <summary>#3423: the colours this type's wild plants wear, as <c>"#rrggbb"</c> (JSON <c>floraPalette</c>). Empty = the
    /// classic per-world roll of any hue (<c>FloraTints.For</c>); otherwise every wild species picks one of these per world, with
    /// a little brightness jitter, and so does the world's base flora hue — Soaniri's light greens. Purely visual, nothing is
    /// saved: a change recolours every world of the type on its next load.</summary>
    public List<string> FloraPalette { get; set; } = new();

    /// <summary>The colour harmony (terrain generation 48): the mood of this type's worlds, by name (JSON <c>colourMood</c>:
    /// <c>"balanced"</c>, <c>"vivid"</c>, <c>"pastel"</c>, <c>"earthy"</c> or <c>"gloomy"</c> — <c>WorldMood</c>). Empty = every
    /// world rolls its own (<c>WorldHarmony.MoodOf</c>). The mood sets how saturated and how bright a world's rolled sky,
    /// clouds, mist, water and plants are; authored colours stay as authored. Purely visual, nothing is saved.</summary>
    public string ColourMood { get; set; } = string.Empty;

    /// <summary>#3423: the plants keep their colours all year (JSON <c>evergreenFlora</c>): the seasons still come and go
    /// (warmth, growth), but autumn does not turn the leaves amber and red and winter does not pale them — the client's season
    /// look (<c>SeasonLook.Target</c>). Soaniri, whose singing plants stay light blue and light green.</summary>
    public bool EvergreenFlora { get; set; }

    /// <summary>Optional override of the creature hide theme (#2868, JSON <c>faunaTheme</c>). The client derives a world's
    /// fauna theme from <see cref="FloraTheme"/>, <see cref="BaseTemperature"/> and <see cref="WaterAbundance"/>; a type
    /// that should dress its animals differently names the theme here. Empty = derived. Purely visual: only the client
    /// reads it.</summary>
    public string FaunaTheme { get; set; } = string.Empty;

    /// <summary>#3448: the colours this type's ROLLED animals wear, as <c>"#rrggbb"</c> (JSON <c>faunaPalette</c>, the mirror of
    /// <see cref="FloraPalette"/>). Empty = the classic roll of any colour; otherwise every rolled species' body takes one entry
    /// and its belly another, lighter one (<c>FaunaTints.CoatFor</c>), and the client keeps their coat patterns and the
    /// micro-fauna in the same colours — Soaniri's light blues, aquas and mints. The authored records keep their designed
    /// colours. Purely visual, nothing is saved: a change recolours every world of the type on its next load (a tamed pet and a
    /// bio sample keep the colours they were taken with).</summary>
    public List<string> FaunaPalette { get; set; } = new();

    /// <summary>0..1 — how much surface water this world has (raises the sea level so more basins flood); only
    /// worlds with an atmosphere get water. <c>null</c> = auto (atmosphere worlds get a moderate amount).</summary>
    public double? WaterAbundance { get; set; }

    /// <summary>Beach surface block stamped along sea coasts and large-lake shores (#679). Empty = sand.
    /// Beaches only form where the shore's fluid is water — lava seas keep their volcanic coasts.</summary>
    public string BeachBlock { get; set; } = string.Empty;

    /// <summary>The loose sand the generation-1 paints lay on this type's ground where a classic world gets plain sand — the
    /// dry riverbeds and the floor under a playa (#4018: Mars's red sand). Empty = sand.</summary>
    public string SandBlock { get; set; } = string.Empty;

    // --- School club wave 3 (#1756, generation 5). Every field defaults to its classic no-op. ---

    /// <summary>The floor block of every submerged column beyond the beach apron (#1757: a seabed of sand you can
    /// dig in). Empty = the classic rule (the biome's own surface block). Read on generation-5 worlds only.</summary>
    public string SeabedBlock { get; set; } = string.Empty;

    /// <summary>When true, the seabed kelp and seagrass grow in tall forest patches (#1757) instead of the 2–4 cell
    /// stalks — generation 5 only.</summary>
    public bool UnderwaterForests { get; set; }

    /// <summary>The colour of this type's water (#1758): empty = the classic blue on every world; "auto" = one
    /// seeded hue per world from a blue-dominant palette; "rainbow" = static rainbow bands by position; or a
    /// fixed 0xRRGGBB written as "#rrggbb". Read by <c>FluidTints.ForWorld</c>.</summary>
    public string WaterTint { get; set; } = string.Empty;

    /// <summary>#3699: how far a diver sees in this type's water, in metres (where the underwater murk closes in fully). 0
    /// (the default) derives it from the world's air as before (12–23 m: clear air, clear water); the sea worlds set their
    /// own, clearer water. The glowing liquids (Ressaw, the Grand Technicians' red fluid) keep their own short view.
    /// Read by the client's <c>UnderwaterView</c>.</summary>
    public double WaterView { get; set; }

    /// <summary>Multiplies the per-body ruins roll (#1761): 1.0 = the classic draw; the hard cap stays.</summary>
    public double RuinsBias { get; set; } = 1.0;

    /// <summary>Multiplies the per-body factories roll (#1761): 1.0 = the classic draw; the hard cap stays.</summary>
    public double FactoriesBias { get; set; } = 1.0;

    /// <summary>Keys into <c>data/creatures.json</c> (#1763): authored species appended to this type's roster on
    /// generation-5 worlds, after the procedural slots. With <see cref="CreatureAbundance"/> "authored" the roster
    /// is these and nothing else.</summary>
    public List<string> AuthoredCreatures { get; set; } = new();

    /// <summary>A fruit species (a <c>FloraCatalog</c> fruit block key, "flora_fruit_banana") every generation-16 world of this
    /// type is sure to grow (#2084): the species is always active, and the world's palm and jungle trees bear it — the other
    /// tree kinds keep their roll. Mini-Michi-Paul's bananas on the tropical worlds. Empty = the classic roll.</summary>
    public string GuaranteedFruit { get; set; } = string.Empty;

    /// <summary>The chance (0..1) that a generation-34 world of this type hosts the Schuppenhund (#3325, Jafar's scale hound) —
    /// one per world at most, rolled from the world's own seed. Set on the dry types that carry fauna; 0 = never.</summary>
    public double ScaleHoundChance { get; set; }

    /// <summary>0..1 — how much surface lava this world has (lava seas in basins on volcanic/airless worlds).
    /// <c>null</c> = auto (volcanic worlds get a moderate amount). Watery worlds get no lava SEA — their
    /// molten side comes from volcanoes (summit crater pools + vents, #477) and the deep lava table
    /// (#472), neither of which reads this field.</summary>
    public double? LavaAbundance { get; set; }

    /// <summary>Per-column chance of a multi-block tree (trunk + leaf crown) on grass/dirt ground. <c>null</c>
    /// = auto (a small density on worlds that have flora). 0 = no trees.</summary>
    public double? TreeDensity { get; set; }

    /// <summary>Base cloud tint, packed 0xRRGGBB (storms darken it client-side). Ash worlds are grey-brown,
    /// deserts sandy, ice pale blue. Used for both the surface cloud layer and the view from space.</summary>
    public int CloudColor { get; set; } = 0xEDEFF2;

    /// <summary>0..1 cloud cover: how many/how thick the clouds are (frequency + how far they cut visibility).
    /// 0 = clear skies. Airless bodies have none.</summary>
    public double CloudDensity { get; set; } = 0.45;

    /// <summary>0..1 — how much valley mist a world of this type breeds at its best hour (#3269): swamps and rain forests
    /// high, deserts low, 0 = none. Each world jitters it and scales it with its air density
    /// (<c>Shared.World.MistProfiles</c>), so two worlds of one type differ. Null = the general 0.45.</summary>
    public double? Mist { get; set; }

    /// <summary>A fixed mist colour for this type, packed 0xRRGGBB (#3269, for authored landmarks like Toxica-Maxima);
    /// 0 = the per-world seeded colour from the type's palette family.</summary>
    public int MistColor { get; set; }

    /// <summary>0..1 the share of the type's mist that never burns off (#3269 follow-up): the haze stays all day and in
    /// every weather, swelling and thinning slowly, and the view stays short. The gas giants are never clear; null/0 = the
    /// mist comes and goes with the hour and the weather, as on every other world.</summary>
    public double? MistFloor { get; set; }

    /// <summary>
    /// How much life this world has: "none" (barren), "few" or "many". Drives how many
    /// procedural <see cref="CreatureSpecies"/> the world derives and the live spawn caps. "authored" (#1763)
    /// = no procedural species at all, only <see cref="AuthoredCreatures"/>.
    /// </summary>
    public string CreatureAbundance { get; set; } = "few";

    /// <summary>
    /// Atmosphere type: "breathable" (no suit-oxygen drain on the surface), "toxic"
    /// (non-breathable — drains, the default) or "none" (airless — drains). Aboard the ship
    /// always regenerates regardless.
    /// </summary>
    public string Atmosphere { get; set; } = "toxic";

    /// <summary>True for airless bodies (atmosphere "none"): landable asteroids + airless moons/planets.
    /// The FAUNA roster is forced to zero and the FLORA roster comes up empty (FloraGenerator gates on
    /// this), so nothing grows or lives here — note the worldgen flora *branch* still keys off
    /// <see cref="FloraDensity"/>, so airless types should not declare a flora density (#479).</summary>
    public bool IsAirless => string.Equals(Atmosphere, "none", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>True for atmosphere "breathable" (#3976: where the Earth animals people keep may live).</summary>
    public bool IsBreathable => string.Equals(Atmosphere, "breathable", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>True for atmosphere "toxic": air that is there but not fit to breathe (#4446: where the full DISTRU
    /// protective suit filters it).</summary>
    public bool IsToxicAir => string.Equals(Atmosphere, CivilizationRules.AtmosphereToxic, System.StringComparison.OrdinalIgnoreCase);

    /// <summary>A world where plants AND animals live (#2106, Marcel's rule for "a living world"): air of any kind, a
    /// flora density above zero and a creature abundance that is not "none". Derived from the fields, never from a
    /// planet key, so a new type joins by its data. Oil pockets (generation 18) form only on such worlds — oil is
    /// old life.</summary>
    public bool HasLife => !IsAirless && FloraDensity > 0f && !Void
        && !string.Equals(CreatureAbundance, "none", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// When true, the sky is always space (black + stars) even on the surface — the system's sun
    /// is still visible. Used by landable asteroids / airless bodies; normal planets keep a sky.
    /// </summary>
    public bool SpaceSky { get; set; }

    /// <summary>
    /// 0..1 — how much extractable oxygen a non-breathable atmosphere holds. The suit's oxygen
    /// extractor reduces the drain proportionally; airless ("none") worlds are 0 (nothing to
    /// extract). Ignored on breathable worlds (no drain anyway).
    /// </summary>
    public double OxygenExtractability { get; set; } = 0.5;

    /// <summary>
    /// Absolute world Y above which an on-foot player has climbed out of the atmosphere and is "in
    /// space" — zero-g float + suit-oxygen drain + a space sky (item 10). Set well above the tallest
    /// terrain so it can only be reached by building a tower; thick/breathable worlds sit high, airless
    /// bodies low (a short climb). 0 (the default) disables the feature for that body (e.g. void worlds).
    /// </summary>
    public double AtmosphereHeight { get; set; }

    /// <summary>
    /// How thick / hazy this world's air is, 0..1 (0 = thin & crystal-clear, 1 = soupy). Drives the volumetric
    /// fog density on the client (denser air → shorter view distance) and the likelihood of fog weather. Null
    /// (the default) = derive a per-world seeded value from the atmosphere type; airless bodies are forced to 0.
    /// </summary>
    public double? AtmosphereDensity { get; set; }

    /// <summary>
    /// Whether the universe generator may pick this type for a random system planet. Special
    /// bodies (e.g. landable asteroids) set this false so they don't appear as ordinary planets.
    /// </summary>
    public bool Selectable { get; set; } = true;

    /// <summary>Relative likelihood this (Selectable) type is chosen for a system planet/moon — higher = more
    /// common. Mirrors the <c>Frequency</c> weights (VeryRare 1, Rare 3, Normal 8, Frequent 16). Lets common
    /// worlds (rock/ice/desert/ocean) dominate while exotic ones (fungal/crystalline/floating) stay a find.</summary>
    public int SpawnWeight { get; set; } = 8;

    /// <summary>Marks an EXOTIC world type (crystal/fungal/corrupted/floating…). The world-creation
    /// "Exotische Welten" option scales the spawn weights of exactly these types.</summary>
    public bool Exotic { get; set; }

    /// <summary>
    /// When true the world generates as pure empty space (all air, no terrain/caves/ore/flora). Used by
    /// orbital space stations, which exist as their own free-floating location with only their stamped
    /// structure in the void (space sky, life support — see the station planet type).
    /// </summary>
    public bool Void { get; set; }

    /// <summary>The city composer this world type runs instead of the settlement roll (#1793): "" = the ordinary
    /// hospitality-driven settlements; "gds" = exactly ONE gigantic walled city centred on landing pad 0, the
    /// G.D.S. city of the lava desert. Never combined with the classic roll.</summary>
    public string CityWorld { get; set; } = string.Empty;

    /// <summary>Outfit colours (RRGGBB hex, no prefix) this type's inhabitants wear instead of their trade's
    /// palette (#1793) — the G.D.S. city dresses in purple and red. Empty = the classic per-trade wardrobe.</summary>
    public List<string> NpcOutfits { get; set; } = new();

    /// <summary>The <see cref="NpcOutfits"/> parsed once at content load; empty when none are authored.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public uint[] NpcOutfitRgb { get; set; } = System.Array.Empty<uint>();

    // --- Generation 8 (2026-09): Titas and Valuma, Justus' planets. Every field defaults to its classic no-op and is
    // read on generation-8 worlds only, so every older type stays bit-identical. ---

    /// <summary>At most one body of this type in a galaxy (Titas): the first one rolled in the original systems keeps it,
    /// every other roll becomes another generation type.</summary>
    public bool OncePerGalaxy { get; set; }

    /// <summary>A fixed body name (Titas): every body of this type is called exactly this, in every language.</summary>
    public string FixedName { get; set; } = string.Empty;

    /// <summary>When true only the structures named in <see cref="AllowedStructures"/> stamp on this type (and no
    /// world-generation ruin props): Titas keeps its SPS research stations, Valuma nothing at all.</summary>
    public bool RestrictStructures { get; set; }

    /// <summary>The structure kinds a <see cref="RestrictStructures"/> type still stamps: "sps_labs", "net_fragments".</summary>
    public List<string> AllowedStructures { get; set; } = new();

    /// <summary>Multiplies the planet machines' cap ("Wächter", Titas 2.5); 1 = classic.</summary>
    public double EnemyDensity { get; set; } = 1.0;

    /// <summary>A fixed snow blanket this many blocks deep over the sub-surface block (Titas 10); 0 = the classic altitude
    /// snow/ice rule.</summary>
    public int SnowCoverDepth { get; set; }

    /// <summary>A fixed ice sheet this many blocks thick over liquid water (Titas 5); 0 = the classic freezing rule.</summary>
    public int IceSheetDepth { get; set; }

    /// <summary>Whether the altitude climate (#476) lays snow and solid ice over ground colder than its snow and ice lines.
    /// False keeps the biome ground bare however cold (#4018, Mars at −40 °C: a dry world with nothing to freeze — its ice
    /// is the map's polar caps). Frozen water follows its own rule either way.</summary>
    public bool AltitudeSnow { get; set; } = true;

    /// <summary>Share of the surface that is hot zone (Titas 0.15) — needs one <see cref="Biome.HotZone"/> biome; 0 = none.</summary>
    public double HotZoneShare { get; set; }

    /// <summary>Terrain generation 40 (#3559): how strongly the ground eases down toward this type's surface rivers — scales
    /// a valley's reach, its flat floor and how deep it cuts. Null = 1 (lava rivers take half of it); 0 = no valleys.</summary>
    public double? ValleyStrength { get; set; }

    /// <summary>Only leafless dead trees grow, on snow and bare ground too, and past the tree line (Titas).</summary>
    public bool DeadForests { get; set; }

    /// <summary>Damage per second to anyone in this type's water after a 3 s grace (Titas' toxic water 2); 0 = harmless.</summary>
    public double WaterDamagePerSecond { get; set; }

    /// <summary>The most water or amphibian species the roster may hold (Titas 1); -1 = no cap.</summary>
    public int MaxAquaticSpecies { get; set; } = -1;

    /// <summary>Minutes outside until the cold kills (Titas 40): an exposure meter replaces the classic temperature drain on
    /// this type; 0 = the classic model.</summary>
    public double ExposureMinutesCold { get; set; }

    /// <summary>Minutes in a hot zone until the heat kills (Titas 30).</summary>
    public double ExposureMinutesHot { get; set; }

    /// <summary>Calm terrain (Valuma): no massifs, volcanoes, escarpments or tilted/stepped regimes — wide plains.</summary>
    public bool CalmTerrain { get; set; }

    /// <summary>Peaceful fauna (Valuma): every procedural species is passive or skittish and bites for nothing.</summary>
    public bool PeacefulFauna { get; set; }

    // --- Generation 9 (2026-09, #2000): the sand-sea planet class. No-op defaults; read on generation-9 worlds only. ---

    /// <summary>Share of the surface that is sand sea (≈0.5) — needs one <see cref="Biome.SandSea"/> biome; 0 = none.</summary>
    public double SandSeaShare { get; set; }

    /// <summary>How deep the sand of the sea reaches (blocks); the cave shield covers the same band.</summary>
    public int SandSeaDepth { get; set; } = 24;

    // --- Generation 21 (2026-10, #2331): the spectacle package. Read on generation-21 worlds only. ---

    /// <summary>How dense the spectacle families (pillar islands, arch clusters, bridge mesas, fossil ridges, daylight
    /// halls) stand on a world of this type: 1 = a find (the tagged classic types), 4 = the landscape (the package's own
    /// planet types). Scales each family's cell chance up and its cell pitch down; the tags decide WHICH families.</summary>
    public double SpectacleDensity { get; set; } = 1.0;

    /// <summary>A generation-gated type every galaxy of its generation carries AT LEAST once (#2343): when the retype
    /// pass rolled none on the original systems' planets, the first eligible planet by hash takes it. The inverse of
    /// <see cref="OncePerGalaxy"/> — a spectacle planet a player should always be able to find.</summary>
    public bool GuaranteedOnce { get; set; }

    // --- Generation 13 (2026-09, #2024): the toxic-world class. Its worlds ROLL traits (WorldTraits): a chance of 0 is
    // never, 1 is always (no roll, any generation), anything between rolls per world on generation-13 worlds only. ---

    /// <summary>Chance that a world of this type has CORROSIVE air (#2026): outdoors without life support it eats
    /// <see cref="AirDamagePerSecond"/> of health. 0 = never (every classic type).</summary>
    public double CorrosiveAirChance { get; set; }

    /// <summary>Health per second corrosive air takes outdoors (#2026, toxic worlds 0.2 ≈ 8 minutes from full), before the
    /// hazard tier and the suit's corrosion resistance.</summary>
    public double AirDamagePerSecond { get; set; }

    /// <summary>Chance that a world's water is toxic when <see cref="WaterDamagePerSecond"/> is set (#2027). 1 = every world of
    /// the type (Titas — the default, no roll), toxic worlds 0.8.</summary>
    public double WaterDamageChance { get; set; } = 1.0;

    /// <summary>Chance that a world with no procedural fauna keeps a few CAVE species (#2029, toxic worlds 0.18). 0 = never.</summary>
    public double CaveFaunaChance { get; set; }

    /// <summary>Chance that a barren world (no surface flora) grows plants in its caves (#2029, toxic worlds 0.18); null =
    /// the generation-11 default for every barren type (<c>FloraGenerator.BarrenCaveFloraChance</c>, 0.5).</summary>
    public double? CaveFloraChance { get; set; }

    /// <summary>Chance that a world shows clumps of its rare-tier ores on the surface (#2030, toxic worlds 0.18). 0 = never.</summary>
    public double OreOutcropChance { get; set; }

    /// <summary>Multiplies the expected settlement count (#2031, toxic worlds 0.1); 1 = the classic hospitality model.</summary>
    public double SettlementsBias { get; set; } = 1.0;

    /// <summary>Nobody lives here (#2031): every settlement of such a world is a ruin, and no bandit camp stamps.</summary>
    public bool RuinedSettlementsOnly { get; set; }

    // --- Generation 15 (2026-09, #2062): Toxica-Maxima, Justus' once-per-galaxy toxic landmark. No-op defaults; every
    // field is read on generation-15 worlds only (WorldDescription.ToxicaMaximaGeneration). ---

    /// <summary>A fixed daytime sky colour (packed 0xRRGGBB, #2063); 0 = the classic per-world seeded hue.</summary>
    public int SkyColor { get; set; }

    /// <summary>What the LADDER rain and storm fall as on this type ("acid", #2063); empty = resolved by climate (rain,
    /// snow, sand, ash). The weather events keep their own forms.</summary>
    public string Precipitation { get; set; } = string.Empty;

    /// <summary>The block a <see cref="DeadForests"/> snag is built of (#2068, Toxica-Maxima: tainted wood); empty =
    /// <c>wood_log</c>.</summary>
    public string DeadTreeBlock { get; set; } = string.Empty;

    /// <summary>Contaminated fauna (#2069): every procedural species hunts on sight, never sleeps, wears the type's
    /// <see cref="EyeColor"/> and drops toxic meat instead of food.</summary>
    public bool ContaminatedFauna { get; set; }

    /// <summary>The eye colour (packed 0xRRGGBB) of a <see cref="ContaminatedFauna"/> roster (#2069); 0 = the rolled eyes.</summary>
    public int EyeColor { get; set; }

    /// <summary>How many factories a world of this type stamps, as [min, max] (#2070, Toxica-Maxima 6–10); empty = the
    /// classic 0 / 1 / 2 roll. The first one stands near the landing pad.</summary>
    public List<int> FactoryCount { get; set; } = new();

    /// <summary>The recipe roster of EVERY factory of this type (#2067, Toxica-Maxima: the four ore washes); empty = the
    /// classic seeded subset of all factory recipes.</summary>
    public List<string> FactoryRecipes { get; set; } = new();

    /// <summary>How many sandworms a world of this type carries (#2075, Arena Nigra: 3); 0 = the classic rule of
    /// <c>GiantRules.SandwormCount</c> (one, two on a big world). Read on generation-17 worlds only.</summary>
    public int SandwormCount { get; set; }

    // --- Generation 33 (#3306): KuBa-W, Jafar's school-club asteroid. No-op defaults. ---

    /// <summary>A fixed landing-pad count for every body of this type (#3309, KuBa-W: 2 — one per text monument); 0 = the
    /// classic seeded roll of the body's size class.</summary>
    public int LandingPadCount { get; set; }

    /// <summary>Stone text tablets the server stamps on every body of this type, each in full view of one landing pad
    /// (#3310). Indestructible (#3311) and scannable (#3312). Meant for a <see cref="RestrictStructures"/> type: the tablets
    /// are stamped first and the classic structures do not reserve around them.</summary>
    public List<TextMonumentSpec> TextMonuments { get; set; } = new();

    // --- #3358 (the Sounders story pack): Soaniri, the Sounder home world. No-op defaults, read only where a type sets them,
    // so no other type's generation moves (no terrain-generation gate needed). ---

    /// <summary>How many rune monuments a world of this type stamps, as [min, max] (#3358, Soaniri: 4–6 — "many rune ruins");
    /// empty = the classic 0–3 roll. The classic roll is still drawn first, so the rng stream stays as it was.</summary>
    public List<int> MonumentCount { get; set; } = new();

    /// <summary>The singing meadows (#3358): the world generator plants Soaniri's singing plants on chime moss and in the reed
    /// marsh, raises obsidian outcrops with resonance-crystal caps and harp arches with harp vines under their lintels
    /// (<c>WorldGenerator.StampSingingMeadows</c>). Off for every other type.</summary>
    public bool SingingMeadows { get; set; }

    // --- The school club's landmarks (terrain generation 39). No-op default, read on generation-39 worlds only. ---

    /// <summary>The FIXED LANDMARKS of this type (Soaniri: the castle and the singer statue): landmark template keys stamped on
    /// every body of the type, always — each under its own placement record (the record index is its position in this list),
    /// seat and seed. A type with at least one fixed landmark the pool holds has no rolled landmark. A key the landmark pool
    /// does not hold is reported at load and skipped. Empty = the classic one-per-planet roll. JSON <c>fixedLandmarks</c>.</summary>
    public List<string> FixedLandmarks { get; set; } = new();
}

/// <summary>One stone text tablet of a planet type (#3310, KuBa-W): the lines it spells and the landing pad it faces.</summary>
public sealed class TextMonumentSpec
{
    /// <summary>The tablet's id — the scan subject (<c>monument_&lt;key&gt;</c>), its locale keys and its placement record.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The index of the landing pad the tablet stands in front of (0 = the home touchdown).</summary>
    public int Pad { get; set; }

    /// <summary>The text, top line first. A space is a glyph-wide gap; every line is centred.</summary>
    public List<string> Lines { get; set; } = new();

    /// <summary>Where the accent colour starts, as [line, character]: every glyph from there to the end of that line is
    /// built of the accent block (KuBa-W: the club leads' initials). Empty = no accent.</summary>
    public List<int> AccentFrom { get; set; } = new();
}
