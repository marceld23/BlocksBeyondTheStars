// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// A hand-designed station / settlement template, exported from the in-game structure editor and
/// merged into a pool (<c>data/station_templates.json</c> / <c>data/settlement_templates.json</c>).
/// World-gen may roll one of these instead of the procedural generator. Cells carry either a block
/// (<see cref="TemplateCell.Kind"/> = "block", <see cref="TemplateCell.Id"/> = a block key) or an
/// interaction marker ("marker", id = vendor / mission_board / hangar / heal_tank / quarters / npc …).
/// </summary>
public sealed class StructureTemplate
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tier { get; set; } = "medium";
    public string Kind { get; set; } = string.Empty; // "station" | "settlement" (informational)

    /// <summary>Named group this template belongs to (e.g. "default", "mybuilds"); a world enables a
    /// set of packs and world-gen only rolls templates from the enabled packs. Empty ⇒ "default".</summary>
    public string Pack { get; set; } = "default";

    /// <summary>How world-gen uses this template (#1826). Empty = a WHOLE structure rolled as one piece (the
    /// classic path: the whole settlement / station is this template). A role name from
    /// <see cref="StructureRoles"/> = a building MODULE: the procedural settlement composer stamps it into a
    /// plot whose role matches (<c>house</c> / <c>market</c> / <c>board</c> / <c>greenhouse</c>), the city
    /// composer into a district (<c>city_housing</c> / <c>city_market</c> / …). A module never becomes a
    /// settlement on its own — it is excluded from the whole-template pools.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>The structure KIT this module belongs to (#1873): the module name every segment that fits together
    /// shares ("station_small_1"). A kit entry (<see cref="StructureKit"/>) lists the modules by key, so a module
    /// may also be borrowed by other kits. Empty = not a kit module.</summary>
    public string Kit { get; set; } = string.Empty;

    /// <summary>What a kit module is for (#1873): a station function (<see cref="StructureRoles.StationFunctions"/>:
    /// hub, corridor, cabins, canteen, bar, market, mission, medbay, hydro, storage, hangar, room) or, for settlement
    /// and city kits, one of the plot / district roles. Empty falls back to <see cref="Role"/>.</summary>
    public string Function { get; set; } = string.Empty;

    /// <summary>The function of a module, whichever field carries it (<see cref="Function"/> first, else <see cref="Role"/>).</summary>
    public string FunctionOrRole => string.IsNullOrWhiteSpace(Function) ? Role : Function;

    /// <summary>True on a template that stays ONLY for pinned replays (#1874: the four original tiny stations) —
    /// never rolled for a new structure, but a world that pinned it keeps it. Never remove such a template.</summary>
    public bool PinOnly { get; set; }

    /// <summary>#3333: an UNDERGROUND whole template (the editor's "Underground" toggle) — never rolled by the surface
    /// pools; only the underground stamper (#3334) seats it, into a cavity carved at depth.</summary>
    public bool Underground { get; set; }

    /// <summary>True when this template is a building module (<see cref="Role"/> or <see cref="Kit"/> set), false
    /// for a whole structure.</summary>
    public bool IsModule => !string.IsNullOrWhiteSpace(Role) || !string.IsNullOrWhiteSpace(Kit);

    /// <summary>Who a settlement module is built for (#1885): empty = human, <see cref="StyleAlien"/> = the alien
    /// variant (crystal, other roofs). A kit only puts modules of the settlement's own inhabitants into its plots.</summary>
    public string Style { get; set; } = string.Empty;

    public const string StyleAlien = "alien";

    /// <summary>Whether this module is an alien variant (<see cref="Style"/>).</summary>
    public bool IsAlienStyle => string.Equals(Style, StyleAlien, System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Relative selection weight within its tier sub-pool (higher = more likely). Clamped to ≥1
    /// at selection time so a 0/negative value never makes a template unpickable by accident.</summary>
    public int Weight { get; set; } = 1;

    /// <summary>Planet-type keys this template may appear on (#1115) — empty = every world. Only consulted
    /// for settlements (stations float in space); an unknown key simply never matches, it never breaks.</summary>
    public List<string> PlanetTypes { get; set; } = new();

    /// <summary>True on the templates that existed BEFORE the pool grew (#1115: river_hamlet,
    /// hub_outpost). Structures stamped before template pinning existed replay against ONLY these, which
    /// reproduces the old selection stream draw-for-draw — their layouts never morph under a bigger pool.
    /// Never set this on a new template, and never REMOVE a template either (a missing key breaks pins).</summary>
    public bool LegacyPool { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }
    public int Length { get; set; }
    public List<TemplateCell> Cells { get; set; } = new();

    // --- landmarks (#3484): one building that stands on its own -------------------------------------------------

    /// <summary>#3484: a LANDMARK — a single authored building the landmark stamper seats on a planet on its own. It is
    /// never a settlement, a module or an underground structure, and no settlement pool ever offers it.</summary>
    public bool Landmark { get; set; }

    /// <summary>#3607: a GIANT SHIP (<see cref="GiantShipRules"/>) — a huge authored spaceship that exists only as a wreck
    /// (on a planet and in space). It is never a ship type, never a landmark, and no other pool ever offers it.</summary>
    public bool GiantShip { get; set; }

    /// <summary>#4766: a giant ship whose outer hull gets slopes and small parts by rule when it is built (GiantShipTrim in the
    /// world generation). Not part of the ship's fingerprint: a wreck that already stands is remembered as built without them.</summary>
    public bool HullTrim { get; set; }

    /// <summary>#4890: the small ships parked inside a giant ship. The body holds their plain hulls as blocks; the list says which ship
    /// stands where, so the world generation can lay each ship's own trim over them (ParkedShipTrim). Not part of the ship's
    /// fingerprint, like <see cref="HullTrim"/>.</summary>
    public List<ParkedShip> ParkedShips { get; set; } = new();

    /// <summary>#3893: an SPS GUIDE TOWER (<see cref="SpsTowerRules"/>) — the ruin of a Scout and Pioneer Service guide tower,
    /// a landmark-shaped template of <c>data/sps_towers/</c> that only the tower stamper offers. It is never a landmark and
    /// no other pool ever offers it.</summary>
    public bool SpsTower { get; set; }

    /// <summary>#3639: the CIVILIZATION this template belongs to (<see cref="CivilizationDefinition"/>), empty = none. A template of
    /// a framework civilization lives in <c>data/civilizations/&lt;key&gt;/</c>, is offered only by the civilization stage (no
    /// settlement, station, landmark, giant ship or underground pool ever offers it) and draws from <see cref="CivPool"/>. On any
    /// other template or kit it is a tag only (#3643: the G.D.S. kits).</summary>
    public string Civilization { get; set; } = string.Empty;

    /// <summary>#3639: the civilization pool a civilization template belongs to (<see cref="CivilizationRules.TemplatePools"/>:
    /// giant, city, small, prop).</summary>
    public string CivPool { get; set; } = string.Empty;

    /// <summary>#3641: a prop's own pool name (<c>statue</c>, <c>remains</c> …) that a <c>prop pool=…</c> marker asks for.</summary>
    public string PropPool { get; set; } = string.Empty;

    /// <summary>#3484: whether the landmark stands as a ruin: <see cref="LandmarkRules.RuinNever"/> (or empty) = as
    /// built, <see cref="LandmarkRules.RuinAlways"/> = run through the shared ruin pass with the instance's seed.</summary>
    public string Ruin { get; set; } = string.Empty;

    /// <summary>#3487: how the ruin pass treats the structure — <c>masonry</c> (walls and towers, the default),
    /// <c>lattice</c> (light erosion, whole spans fall) or <c>underground</c> (cave-ins, the rock stays).</summary>
    public string RuinProfile { get; set; } = string.Empty;

    /// <summary>#3487: how far the decay goes, 0..1 (0 = the profile's own default).</summary>
    public double RuinStrength { get; set; }

    /// <summary>#3484: what a planet must offer (<see cref="LandmarkRules.RequiresAtmosphere"/>,
    /// <see cref="LandmarkRules.RequiresInhabited"/>); empty = no condition beyond the stamper's own.</summary>
    public List<string> Requires { get; set; } = new();

    /// <summary>#3490: the template row that sits on the ground. Rows above it stand in the open, the rows below it are
    /// carved into the rock (0 = the whole structure stands on the ground).</summary>
    public int GroundRow { get; set; }

    /// <summary>#3499: an inhabited landmark — its box is read-only like a lodge's and its posts are staffed. Read on worlds
    /// below terrain generation 39 only: from there <see cref="Protection"/> decides the box, and every intact landmark's
    /// posts are staffed.</summary>
    public bool Protected { get; set; }

    /// <summary>#3496: the locale key of the landmark's display name (the map entry, VEGA's hint); empty = <see cref="Name"/>.</summary>
    public string NameKey { get; set; } = string.Empty;

    /// <summary>
    /// The school club's landmarks (terrain generation 39): the RUIN ZONES of a landmark — boxes of the template that decay
    /// with a profile and a strength of their own (a lattice tower on a masonry pyramid). The ruin pass runs once per zone
    /// (everything outside it untouched), then once over the cells of no zone with the template's own profile and strength,
    /// then one shared settle, rubble and overgrowth. Template coordinates (before the quarter turn), inclusive corners; where
    /// two zones overlap the first one wins. Empty = the whole landmark decays as one, exactly as before
    /// (<see cref="LandmarkRules.ZoneProblems"/> validates them). JSON <c>ruinZones</c>.
    /// </summary>
    public List<RuinZone> RuinZones { get; set; } = new();

    /// <summary>
    /// The school club's landmarks (terrain generation 39): how a landmark is seated — empty = the guaranteed search every
    /// landmark takes, <see cref="LandmarkRules.SeatSpan"/> = a span across water or a valley (a bridge): the middle third of
    /// its long axis over the gap, both ends on the banks at its ground row (= the deck row). Older worlds ignore it.
    /// </summary>
    public string Seat { get; set; } = string.Empty;

    /// <summary>
    /// Whether the stamped structure is read-only for players, for EVERY whole template (a settlement, a station, a landmark,
    /// an underground structure, a generator entry): <see cref="LandmarkRules.ProtectionAuto"/> (or empty, the default) = the
    /// rule of its kind as it always was (an inhabited settlement and a station protected, a ruin open; a landmark protected
    /// while intact), <see cref="LandmarkRules.ProtectionProtected"/> = always protected,
    /// <see cref="LandmarkRules.ProtectionOpen"/> = never. Read on worlds of terrain generation 39 or later only; a template
    /// without the field behaves exactly as before.
    /// </summary>
    public string Protection { get; set; } = string.Empty;

    /// <summary>The oldest terrain generation a world may have for the landmark stamper to ROLL this template (the school club's
    /// landmarks: 39, so a world created before them never grows one on a body it has not visited yet); 0 = every world, as
    /// before. A pinned record, a fixed landmark (generation 39 anyway) and an admin's <c>/landmark</c> do not ask. Read by
    /// the landmark pool only. JSON <c>minTerrainGeneration</c>.</summary>
    public int MinTerrainGeneration { get; set; }

    /// <summary>#3485: the compact body's palette — what a run of <see cref="Rows"/> places. Empty on a template that
    /// lists every cell in <see cref="Cells"/>.</summary>
    public List<TemplatePaletteEntry> Palette { get; set; } = new();

    /// <summary>#3485: the compact body — one string per (y, z) row that holds blocks:
    /// <c>"y,z:x.count.palette x.count.palette"</c> (see <c>TemplateBody</c>). Cells with settings (markers, ports,
    /// devices) stay in <see cref="Cells"/>.</summary>
    public List<string> Rows { get; set; } = new();

    // --- generator entries (#3518): a procedural source as a weighted pool entry -------------------------------------

    /// <summary>
    /// #3518: a GENERATOR ENTRY — the key of a structure source (<c>StructureSources</c> in WorldGeneration: <c>monument</c>,
    /// <c>settlement</c>, <c>station</c> …) that builds this entry instead of authored cells. Such a template holds no cells;
    /// it takes part in its pool like a whole template — pack, weight, planet types, tier, <see cref="Underground"/> — and the
    /// source builds the structure from <see cref="SourceParams"/> and the instance's seed. It is offered by the settlement
    /// pool (whole entries; tier <see cref="StructureRoles.MetropolisTier"/> = a city world's city), the station pool, the
    /// landmark pool and the underground pool, only on worlds of terrain generation 38 or later, and never as a kit module.
    /// Empty = an authored template.
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>#3518: the source's parameters as a settings line (<c>key=value;key=value</c>, see <c>MarkerSettings</c>);
    /// a parameter it does not name takes its default. Read only when <see cref="Source"/> is set.</summary>
    public string SourceParams { get; set; } = string.Empty;

    /// <summary>Whether this template is a generator entry (<see cref="Source"/> set).</summary>
    public bool IsSource => !string.IsNullOrWhiteSpace(Source);

    /// <summary>The pack this template belongs to, normalized ("default" when unset).</summary>
    public string PackOrDefault => string.IsNullOrWhiteSpace(Pack) ? "default" : Pack;
}

/// <summary>#3485: one palette entry of a template's compact body — a block (or a cavity) with its per-cell modifiers.</summary>
public sealed class TemplatePaletteEntry
{
    /// <summary><c>block</c> (default) or <c>cavity</c> (#3490: "this cell is air").</summary>
    public string Kind { get; set; } = "block";

    /// <summary>The block key or material token; empty for a cavity.</summary>
    public string Id { get; set; } = string.Empty;

    public int Tint { get; set; }

    public int Glow { get; set; }

    public int Shape { get; set; }

    /// <summary>#3487: the ruin pass leaves these cells standing.</summary>
    public bool Keep { get; set; }
}

/// <summary>#4890: a small ship parked inside a giant ship: the ship's key (<c>data/ships</c>) and the template cell in which the cell
/// (0, 0, 0) of its layout lies. It stands as its layout has it, stern toward −Z.</summary>
public sealed class ParkedShip
{
    public string Ship { get; set; } = string.Empty;

    public int X { get; set; }

    public int Y { get; set; }

    public int Z { get; set; }
}

/// <summary>One ruin zone of a landmark (<see cref="StructureTemplate.RuinZones"/>): a box of the template (inclusive corners,
/// template coordinates before the quarter turn) that decays with its own profile and strength. JSON
/// <c>{ "x0", "y0", "z0", "x1", "y1", "z1", "profile", "strength" }</c>.</summary>
public sealed class RuinZone
{
    public int X0 { get; set; }

    public int Y0 { get; set; }

    public int Z0 { get; set; }

    public int X1 { get; set; }

    public int Y1 { get; set; }

    public int Z1 { get; set; }

    /// <summary>The zone's ruin profile (<see cref="LandmarkRules.Profiles"/>); empty = the template's.</summary>
    public string Profile { get; set; } = string.Empty;

    /// <summary>How far the zone decays, 0..1; 0 = its profile's own default.</summary>
    public double Strength { get; set; }

    /// <summary>Whether the cell lies in the zone's box.</summary>
    public bool Contains(int x, int y, int z)
        => x >= System.Math.Min(X0, X1) && x <= System.Math.Max(X0, X1)
           && y >= System.Math.Min(Y0, Y1) && y <= System.Math.Max(Y0, Y1)
           && z >= System.Math.Min(Z0, Z1) && z <= System.Math.Max(Z0, Z1);
}

/// <summary>The module roles a settlement template can take (#1826) — the vocabulary the editor's "Use as"
/// stepper, the merge tool and the composers share. Plot modules (<see cref="PlotRoles"/>) replace one
/// building of a procedural settlement and must fit its plot (6 × 6, up to the tier's storey height); city
/// modules (<see cref="CityRoles"/>) replace one 32 × 32 district of the composed city (#1793) and carry the
/// tier <see cref="MetropolisTier"/>.</summary>
public static class StructureRoles
{
    public const string House = "house";
    public const string Market = "market";
    public const string Board = "board";
    public const string Greenhouse = "greenhouse";
    public const string CityHousing = "city_housing";
    public const string CityMarket = "city_market";
    public const string CityHall = "city_hall";
    public const string CityGarden = "city_garden";
    public const string CityTower = "city_tower";

    /// <summary>#3983: a metropolis's landing plaza (the district map's <c>P</c>) — a kit city may fill it with a module; the
    /// G.D.S. city keeps its procedural plaza.</summary>
    public const string CityPlaza = "city_plaza";

    /// <summary>#3983: a quay along a metropolis's coast (the district map's <c>Q</c>).</summary>
    public const string CityQuay = "city_quay";

    /// <summary>The tier value of a city-composer module: the district envelope, not a settlement size.</summary>
    public const string MetropolisTier = "metropolis";

    /// <summary>The village / town meeting place (#1885): tables and a counter, the residents' evening seats. It takes a
    /// dwelling plot.</summary>
    public const string Tavern = "tavern";

    /// <summary>A craftsman's workshop (#1885): workbench, forge, crates. It takes a dwelling plot.</summary>
    public const string Workshop = "workshop";

    // --- the profession buildings (2026-09, NpcProfessions): each houses one profession post; it takes a dwelling plot ---

    public const string Clinic = "clinic";
    public const string Shop = "shop";
    public const string Armory = "armory";
    public const string Library = "library";
    public const string Stable = "stable";
    public const string Quarry = "quarry";
    public const string Studio = "studio";
    public const string Newsroom = "newsroom";

    /// <summary>#2113: the rail dealer's depot — the monorail's parts, pylons to wagons. It takes a dwelling plot.</summary>
    public const string Depot = "depot";

    // --- the farm functions at a grown settlement's edge (#3595): each takes a dwelling plot in a classic grid ---

    /// <summary>A field of tilled soil and rows of crops (#3595); its crops regrow slower than a greenhouse's (#3596).</summary>
    public const string Field = "field";

    /// <summary>A kitchen garden (#3595).</summary>
    public const string Garden = "garden";

    /// <summary>A fenced pen with tame animals and a product crate (#3597).</summary>
    public const string Pen = "pen";

    // --- the lively places (terrain generation 46): a place's one landmark. A landmark module's function is this prefix and
    // its kind (landmark_mill, landmark_bell …); it is a function only — never a plot role of the classic grid. ---

    /// <summary>The prefix of a landmark module's function.</summary>
    public const string LandmarkPrefix = "landmark_";

    /// <summary>Whether a function names a landmark.</summary>
    public static bool IsLandmark(string? function) => function != null && function.StartsWith(LandmarkPrefix, System.StringComparison.Ordinal);

    // --- the city services (terrain generation 51, #4201): functions only — never a plot role of the classic grid. A
    // planned settlement whose kit offers modules of a service function gets exactly ONE of them (the planner's rule). ---

    /// <summary>A city's spaceport (#4190): an apron with six landing fields, seated in a corner of the city before
    /// anything else grows. Nobody's home.</summary>
    public const string Spaceport = "spaceport";

    /// <summary>A city's supermarket (#4193): a hall with the grocer's till and three to five machines. Nobody's home.</summary>
    public const string Supermarket = "supermarket";

    /// <summary>The service functions, in the order a plan places them.</summary>
    public static readonly string[] CityServices = { Spaceport, Supermarket };

    /// <summary>Whether a function names a city service (<see cref="CityServices"/>).</summary>
    public static bool IsCityService(string? function) => function is Spaceport or Supermarket;

    // --- the city buildings (terrain generation 52, #4223): functions only — never a plot role of the classic grid. Each is a
    // random draw of the fourth city kits (the police station, generation 57: of the fifth ones; the restaurant, generation
    // 60: of the sixth ones; the implant shop, generation 61: of the seventh ones); a plan holds at most ONE building of
    // each (the planner's rule). ---

    /// <summary>A city's town hall (#4207, the "Bürgerhaus"): the mayor's desk in the hall, the mayor's flat upstairs.</summary>
    public const string TownHall = "town_hall";

    /// <summary>A city's clock tower (#4210): a closed 5 × 5 × 5 head with a dial on every face around the <c>clock</c>
    /// marker. No landmark (the one-landmark rule never touches it) and nobody's home.</summary>
    public const string ClockTower = "clock_tower";

    /// <summary>A city's pharmacy (#4212): the pharmacist's counter and shelves, a green cross over the door.</summary>
    public const string Pharmacy = "pharmacy";

    /// <summary>A city's tuning garage (#4213): the tuning console and the mechanic. Only in a city whose spaceport is
    /// seated — the planner drops it otherwise.</summary>
    public const string Garage = "garage";

    /// <summary>A city's police station (#4480, terrain generation 57 — a draw of the fifth city kits, never a village's):
    /// the counter of the police officer — a settler in the old SPS armour — a holding cell and the officer's back room.</summary>
    public const string Police = "police";

    /// <summary>A city's restaurant (#4592, terrain generation 60 — a draw of the sixth city kits, never a village's): the
    /// dining room and the terrace, the waiter's counter before the open kitchen and the waiter's back room.</summary>
    public const string Restaurant = "restaurant";

    /// <summary>A city's implant shop (#4619, terrain generation 61 — a draw of the seventh city kits, never a village's):
    /// the counter where the cyborg trader sells cyber parts, an armchair and the trader's back room.</summary>
    public const string ImplantShop = "implant_shop";

    // --- the town life (terrain generation 63, #4682-#4684): three more city buildings of the eighth city kits — the school
    // also of the fourth town kits. They are no weighted draws but come on top of a plan's other buildings
    // (IsTownLifeBuilding, SettlementPlanner.PickExtras), so no older building becomes rarer. ---

    /// <summary>A school (#4682): the classroom with the board and eight pupils' desks, the teacher's flat upstairs, a fenced
    /// yard beside it. Cities have a bigger one than towns.</summary>
    public const string School = "school";

    /// <summary>A city's scrapyard (#4683): a fenced yard of scrap — with the scrap dealer's house beside it, or the yard
    /// alone (nobody's home).</summary>
    public const string Scrapyard = "scrapyard";

    /// <summary>A city's fire station (#4684): the hall with the red fire engine, the hose tower, the firefighter's room.</summary>
    public const string FireStation = "fire_station";

    /// <summary>The town life functions, in the order a plan places them.</summary>
    public static readonly string[] TownLifeBuildings = { School, FireStation, Scrapyard };

    /// <summary>Whether a function names one of the buildings of generation 63 (<see cref="TownLifeBuildings"/>). A planned
    /// kit's entry of such a function gives its <see cref="KitEntry.Weight"/> as the chance in per cent that a settlement
    /// of its style has it.</summary>
    public static bool IsTownLifeBuilding(string? function) => function is School or Scrapyard or FireStation;

    /// <summary>The city building functions.</summary>
    public static readonly string[] CityBuildings = { TownHall, ClockTower, Pharmacy, Garage, Police, Restaurant, ImplantShop, School, Scrapyard, FireStation };

    /// <summary>Whether a function names a city building (<see cref="CityBuildings"/>).</summary>
    public static bool IsCityBuilding(string? function)
        => function is TownHall or ClockTower or Pharmacy or Garage or Police or Restaurant or ImplantShop || IsTownLifeBuilding(function);

    public static readonly string[] PlotRoles = { House, Market, Board, Greenhouse, Tavern, Workshop, Clinic, Shop, Armory, Library, Stable, Quarry, Studio, Newsroom, Depot, Field, Garden, Pen };
    public static readonly string[] CityRoles = { CityHousing, CityMarket, CityHall, CityGarden, CityTower, CityPlaza, CityQuay };

    /// <summary>Every role, in the order the editor's pick list shows them (whole first).</summary>
    public static readonly string[] All =
    {
        string.Empty, House, Market, Board, Greenhouse, Tavern, Workshop, Clinic, Shop, Armory, Library, Stable, Quarry, Studio, Newsroom, Depot,
        Field, Garden, Pen,
        CityHousing, CityMarket, CityHall, CityGarden, CityTower, CityPlaza, CityQuay,
    };

    /// <summary>Where a planned settlement puts a function (#3586, #3587): 0 at the plaza (market, notice house, tavern), 2 at
    /// the edge (the farm functions, the greenhouse, the stable and the quarry), 1 in between (houses, workshops, the other
    /// professions and any free name). The city buildings (generation 52): the town hall and the clock tower at the plaza;
    /// the pharmacy and the tuning garage in between (a workshop's ring — at the edge the garage would grow last, after
    /// every house, and a full grown city drops about every third one); the police station (generation 57) in between too, and so
    /// are the school and the fire station (generation 63). The scrapyard wants the edge: nobody lives beside scrap.</summary>
    public static int Ring(string? function) => function switch
    {
        Market or Board or Tavern or TownHall or ClockTower => 0,
        Field or Garden or Pen or Greenhouse or Stable or Quarry or Scrapyard => 2,
        _ when IsLandmark(function) => 0, // a place's landmark stands at its heart
        _ => 1,
    };

    public static bool IsCityRole(string? role) => role != null && System.Array.IndexOf(CityRoles, role) >= 0;

    public static bool IsPlotRole(string? role) => role != null && System.Array.IndexOf(PlotRoles, role) >= 0;

    public static bool IsKnown(string? role) => string.IsNullOrEmpty(role) || IsPlotRole(role) || IsCityRole(role);

    /// <summary>Whether a settlement tier builds town-style (modern iron/glass, multi-storey) — the same split
    /// the procedural generator uses; a plot module only ever lands in a settlement of its own style.</summary>
    public static bool IsTownStyleTier(string? tier) => tier == "town" || tier == "city";

    // --- station kit functions (#1873) ---

    public const string Hub = "hub";
    public const string Corridor = "corridor";
    public const string Cabins = "cabins";
    public const string Canteen = "canteen";
    public const string Bar = "bar";
    public const string Mission = "mission";
    public const string Medbay = "medbay";
    public const string Hydro = "hydro";
    public const string Storage = "storage";
    public const string Hangar = "hangar";
    public const string Room = "room";

    /// <summary>What a station kit module can be — the vocabulary the composer's furnishing and crew posts read.
    /// <see cref="Market"/> is shared with the settlement plot roles (a market is a market).</summary>
    public static readonly string[] StationFunctions = { Hub, Corridor, Cabins, Canteen, Bar, Market, Mission, Medbay, Hydro, Storage, Hangar, Room,
        Clinic, Shop, Armory, Library, Studio, Newsroom }; // 2026-09: the profession rooms a station staffs (no tamer, no quarry)

    /// <summary>Functions a canteen or bar module's rooms count as a lounge: where the crew sits in the evening.</summary>
    public static bool IsLoungeFunction(string? function) => function == Canteen || function == Bar;

    public static bool IsStationFunction(string? function) => function != null && System.Array.IndexOf(StationFunctions, function) >= 0;

    /// <summary>The functions a kit of <paramref name="kind"/> (station / settlement / city) accepts on its modules.</summary>
    public static string[] FunctionsForKind(string? kind) => kind switch
    {
        StructureKit.KindStation => StationFunctions,
        StructureKit.KindCity => CityRoles,
        _ => PlotRoles,
    };

    /// <summary>Whether <paramref name="function"/> is one a module of a <paramref name="kind"/> kit may carry — any
    /// unknown word counts as a dwelling / a plain room, so an author's "tavern" is never rejected.</summary>
    public static bool IsKnownFunction(string? kind, string? function)
        => !string.IsNullOrEmpty(function);
}

/// <summary>
/// Material TOKENS (#1885, Marcel 2026-09-14: "walls follow the biome"): a block cell of a settlement module may name a
/// token instead of a block key, and the composer puts the settlement's own material there — the rules the procedural
/// buildings use: a village-style wall is the planet's surface block, a town-style wall iron; accents are crystal for
/// aliens, glass for towns, carbon for villages. Complete templates and city districts resolve them the same way.
/// </summary>
public static class MaterialTokens
{
    public const string Wall = "@wall";
    public const string Accent = "@accent";
    public const string Roof = "@roof";
    public const string Floor = "@floor";
    public const string Path = "@path";

    public static readonly string[] All = { Wall, Accent, Roof, Floor, Path };

    public static bool IsToken(string? id) => id != null && id.Length > 1 && id[0] == '@' && System.Array.IndexOf(All, id) >= 0;
}

/// <summary>One cell of a <see cref="StructureTemplate"/>: a block or an interaction marker.</summary>
public sealed class TemplateCell
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public string Kind { get; set; } = "block"; // "block" | "marker" | "cavity" (#3490: carve this cell to air)
    public string Id { get; set; } = string.Empty;

    /// <summary>#3487: the ruin pass leaves this cell standing (block cells of a landmark).</summary>
    public bool Keep { get; set; }

    /// <summary>Per-cell dye colour (0xRRGGBB; 0 = none). Applied to tintable blocks like in-game dye.</summary>
    public int Tint { get; set; }

    /// <summary>Per-cell glow colour (0xRRGGBB; 0 = none) — the coloured-light blocks.</summary>
    public int Glow { get; set; }

    /// <summary>Packed shape + orientation (<c>ShapeCode.Pack(shape, facing)</c>; 0 = plain cube).</summary>
    public int Shape { get; set; }

    /// <summary>
    /// A docking PORT on a wall block (#1873, block cells only): <c>tag[:door]</c> — the tag says which ports fit
    /// together (<c>door</c>, <c>wide</c>, <c>ladder</c>, or any word; equal tag + equal rectangle + opposite faces
    /// dock), the door option says what fills the opened joint: <c>slide</c> (default), <c>energy</c>, <c>hinge</c>
    /// or <c>open</c> (no door). The block itself stays in the data: it is the seal while nothing docks here, and it
    /// is cut away when a module docks. Empty = a plain block.
    /// </summary>
    public string Port { get; set; } = string.Empty;

    /// <summary>#2260: a Crystal Net device's picked mode (block cells only; 0 = the default) — a pre-built world circuit
    /// in a settlement or station module comes out set the way its author left it.</summary>
    public int Mode { get; set; }

    /// <summary>#2260: a Crystal Net device's settings line (<c>key=value;key=value</c>: a timer's period, a display's
    /// symbols, a direction <c>yaw=4</c>/<c>yaw=5</c> for up / down — a horizontal direction rides in <see cref="Shape"/>
    /// as the block's front, so a turned module turns it along). Empty = defaults.
    /// <para>#3488: on a MARKER cell of a landmark the same field is the marker's settings line (a chest's content, a
    /// vendor's theme, a sound's key and radius, a den's species — see <c>MarkerSettings</c>).</para></summary>
    public string Config { get; set; } = string.Empty;

    /// <summary>#2260: a Crystal Net device's name / own line (a display's text, an announcer's line, a sender's name).</summary>
    public string Label { get; set; } = string.Empty;
}

/// <summary>#2260: how a pre-built Crystal Net circuit travels from a structure template into the world. Every conduit and
/// device cell of a template (not the plain ports — lamps and trays join by themselves when a wire meets them) produces a
/// <see cref="Marker"/> marker at its cell whose data is the device's mode, settings and name; markers already travel through
/// every generator, offset and quarter turn, and the server registers each one as a world circuit (owner
/// <see cref="CrystalNetRules.WorldOwnerId"/>).</summary>
public static class TemplateDevices
{
    /// <summary>The marker type of a pre-built device.</summary>
    public const string Marker = "crystal";

    /// <summary>The marker data for a template cell, or null when the cell is no conduit / device.</summary>
    public static string? DataFor(TemplateCell cell)
    {
        if (cell.Kind != "block")
        {
            return null;
        }

        var kind = CrystalNetRules.KindOfKey(cell.Id);
        if (kind == CrystalDeviceKind.None || CrystalNetRules.IsPassivePort(kind))
        {
            return null;
        }

        return Encode(cell.Mode, cell.Config, cell.Label);
    }

    /// <summary>Mode, settings and name as one marker data string (<c>mode|config|label</c>).</summary>
    public static string Encode(int mode, string? config, string? label)
        => mode.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Clean(config) + "|" + Clean(label);

    /// <summary>The inverse of <see cref="Encode"/>; a malformed string reads as the defaults.</summary>
    public static (int Mode, string Config, string Label) Decode(string? data)
    {
        if (string.IsNullOrEmpty(data))
        {
            return (0, string.Empty, string.Empty);
        }

        var parts = data!.Split('|');
        int mode = int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int m) ? m : 0;
        return (mode, parts.Length > 1 ? parts[1] : string.Empty, parts.Length > 2 ? parts[2] : string.Empty);
    }

    private static string Clean(string? s) => string.IsNullOrEmpty(s) ? string.Empty : s!.Replace('|', ' ').Replace('\n', ' ');
}
