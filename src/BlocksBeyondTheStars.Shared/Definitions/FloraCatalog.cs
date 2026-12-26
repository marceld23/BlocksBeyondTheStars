// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// Climate/style affinities of a flora species. A planet/biome <see cref="FloraThemes.Theme"/> prefers
/// some of these, which biases both which species a world activates (<see cref="FloraGenerator"/>) and
/// which one a given column grows — so the same surface block reads differently from world to world
/// (a tropical grass world leans to ferns/vines/orchids, a savanna grass world to dry tufts/shrubs).
/// </summary>
[Flags]
public enum FloraTag
{
    None = 0,
    Lush = 1 << 0,      // temperate / fertile greenery
    Dry = 1 << 1,       // arid desert / scrub
    Cold = 1 << 2,      // tundra / icy
    Fungal = 1 << 3,    // mushrooms / mycelium
    Alien = 1 << 4,     // corrupted / otherworldly
    Rocky = 1 << 5,     // stone / mountain / crust
    Wetland = 1 << 6,   // swamp / marsh / shore
    Tropical = 1 << 7,  // jungle heat
    Glow = 1 << 8,      // bioluminescent (cosmetic grouping)
    Floral = 1 << 9,    // flowers — the strict "floral" theme of the flower planet (#1760) activates only these
}

/// <summary>Where a species grows (generation 11, cave flora). <see cref="Surface"/> is every classic species: the
/// air cell above a host surface. <see cref="Cave"/> species live only underground — on a cave floor (or, when
/// <see cref="FloraCatalog.Species.Hanging"/>, from a cave ceiling) — and never join the surface pools or the
/// surface coverage rule. <see cref="Both"/> grows in both places: the fungi of the surface also take to the caves.</summary>
public enum FloraHabitat
{
    Surface = 0,
    Cave,
    Both,
}

/// <summary>How tall a flora billboard renders. <see cref="Tall"/> plants get a taller cross-billboard
/// (client mesher) so a field reads in layers — low ground cover under tall grass/reeds/ferns. Only
/// affects leafy cross-billboard flora; solid/cube flora ignore it.</summary>
public enum FloraHeight
{
    Short,
    Tall,
}

/// <summary>
/// The fixed catalog of surface flora species and the surface block(s) each grows on. Shared by world
/// generation (which seeds biome-appropriate flora from a per-surface pool) and the game server (harvest
/// regrow + replant host validation) so the two never disagree. Flora are plain voxel blocks — their
/// stats/drops live in <c>blocks.json</c>; this records which surface each belongs on plus its climate
/// <see cref="FloraTag"/>s and render <see cref="FloraHeight"/>.
/// </summary>
public static class FloraCatalog
{
    /// <param name="Aquatic">True for in-water plants (kelp/lily): world gen places these directly in the
    /// submerged columns, so they are excluded from the land surface-flora pool even though their hosts
    /// (seabed blocks / water) overlap dry-land surfaces.</param>
    /// <param name="Tags">Climate/style affinities used by <see cref="FloraThemes"/> to weight this species.</param>
    /// <param name="Height">Render height class (tall plants form an upper vegetation layer).</param>
    /// <param name="Cultivated">True for FARMED crops (greenhouse plants, #627) rather than wild flora. World
    /// generation never plants these and never rolls a species identity for them, so they keep the same name,
    /// the same colour and — crucially — the same EDIBLE drop on every world. A wild species rolls
    /// <see cref="FloraSpecies.Toxic"/> at p = 0.3, and a toxic plant's <c>berries</c> drop is swapped for
    /// <c>toxic_berries</c> when it is broken; a crop grown in a village greenhouse must never do that.</param>
    /// <param name="Solid">True for the structural / bulbous / glowing-cap forms that render as a solid cube
    /// (cactus, crystal, caps …) instead of the alpha-cutout leaf look. #1721: THE list — the client mesher
    /// derives its cube set and its tall set from the catalog, and a test holds the leaf-alpha bake to it.</param>
    public sealed record Species(
        string Key,
        string[] Hosts,
        bool Aquatic = false,
        FloraTag Tags = FloraTag.None,
        FloraHeight Height = FloraHeight.Short,
        bool Cultivated = false,
        string[]? LateHosts = null,
        bool Solid = false,
        bool Hanging = false,
        int MinGeneration = 0,
        FloraHabitat Habitat = FloraHabitat.Surface,
        string[]? CaveHosts = null,
        bool Rainbow = false,
        float Light = 0f,
        bool Fruit = false,
        bool Authored = false,
        IReadOnlyList<(float R, float G, float B)>? Palette = null,
        bool Growth = false,
        bool Clings = false)
    {
        // Growth (generation 62): a growth form (GrowthForms) — one block is a whole bundle, taller than its cell. It is a wild
        // species of the roster with a name and a colour of its own, but only its own pass plants it (WorldGenerator.GrowthGen62,
        // data/growth.json), so it never joins the ordinary scatter and never counts as what keeps a surface planted.
        // Clings (generation 62): the plant holds on to a solid block BESIDE it, any of the four — a vine before a rock face. Its
        // Hosts are the walls world generation picks; on the server whatever is solid holds it (GameServerGrowthRoots).
        // Authored (#2085, generation 16): a plant a child of the school club designed — named, coloured and edible the same
        // on every world. Like a crop it never joins a world roster (no coined name, no toxic roll, so its drop is never
        // swapped for the toxic twin) and keeps its authored colour (no world tint); unlike a crop no greenhouse grows it.
        // World generation places it as part of its authored plant (the Fifi plant's berries, FifiPlant), so an authored
        // fruit is not one of the tree fruit shapes either (FruitKeys leaves it out).
        // Habitat / CaveHosts / Rainbow / Light (generation 11, cave flora). Habitat says where the generator plants a
        // species (the surface, the caves or both). CaveHosts are the blocks a species roots on UNDERGROUND — kept apart
        // from Hosts so a surface mushroom that also grows on cave rock never starts growing on mountain stone, and so
        // the surface coverage rule never sees them; null = the ordinary Hosts. Rainbow: every plant of the species takes
        // its own colour from its cell (FloraTints.RainbowAt) instead of the one per-world species hue. Light: the
        // fraction of the plant's colour it casts on its surroundings as coloured block light (0 = it only glows itself,
        // like every classic glower) — a dim colour gives a short reach in the client's flood fill.
        // Fruit (#2038, generation 14): a fruit shape that hangs under a tree crown. It never grows on its own — world
        // generation and a grown sapling hang it under the lowest leaves of a tree kind that rolled its shape — so its
        // foliage hosts are no ground to plant on (GameContent.MarkFloraHostDefaults skips them), it never covers a
        // surface, it is never the island-underside hanger, and it is toxic exactly when the world's tree species is
        // (FloraGenerator overrides its roll). The colour rides in the fruit cell's tint modifier (FruitRules).
        // Hanging (#1759): the plant roots in the block ABOVE it and grows downward — the underside of a floating
        // island. World generation, the server's host check and regrow, and the client's billboard all read this
        // one flag. MinGeneration (#1756): a species appended for a later wave rolls INACTIVE on every world whose
        // terrain generation is older, so an existing world never gains a plant it did not have — its catalog
        // index is still consumed, which is what keeps every older species' roster id where it was.
        /// <summary>Hosts a later terrain generation added (the peat of generation 3). They are NOT part of
        /// <see cref="Hosts"/> on purpose: the roster's host-coverage rule reads <see cref="Hosts"/>, and a host
        /// that only exists on new worlds must never change which species an older world activates. World
        /// generation pools them from generation 3; the server's regrow and the client's fertile-ground cue
        /// always count them (a late host block never exists on an older world).</summary>
        public string[] LateHosts { get; init; } = LateHosts ?? System.Array.Empty<string>();

        /// <summary>The blocks this species roots on in a cave (its <see cref="Hosts"/> unless it names its own).</summary>
        public string[] CaveHosts { get; init; } = CaveHosts ?? Hosts;

        /// <summary>True when the generator may plant this species on a cave floor or ceiling.</summary>
        public bool InCaves => Habitat != FloraHabitat.Surface;

        /// <summary>True when the generator may plant this species on the surface.</summary>
        public bool OnSurface => Habitat != FloraHabitat.Cave;
    }

    // The natural rock a cave floor or ceiling is made of across the planet types: the deep rock and the mantle, the
    // strata bands, the topsoil of a shallow cave, crystal geode shells, karst dripstone (salt) and ice-world rock.
    private static readonly string[] CaveRock =
    {
        "stone", "basalt", "granite", "sandstone", "sulfur_stone", "dirt", "mud", "mycelium", "crystal", "salt", "ice",
    };

    // The foliage a fruit hangs from (#2038): a leaf crown, a needle cone, a palm's fronds.
    // #2851 (generation 29): and the two more leaf slots of the tree-variety package.
    private static readonly string[] FruitHosts = { "tree_leaves", "pine_needles", "palm_frond", "tree_leaves_b", "tree_leaves_c" };

    // What a gardener plants a growth form in. Never ground of a world, so the growth pass finds none of it.
    private static readonly string[] GardenHosts = { "hydro_tray", "flower_pot" };

    /// <summary>The lantern tree's glowing fruit (#2853, generation 29).</summary>
    public const string LanternFruitKey = "flora_lantern_fruit";

    /// <summary>All flora species, paired with the surface block keys they may grow on.</summary>
    public static readonly IReadOnlyList<Species> All = new[]
    {
        // Temperate / jungle greenery (grass, dirt, mud).
        new Species("flora_plant",       new[] { "grass", "dirt", "mud" }, Tags: FloraTag.Lush),
        new Species("flora_fern",        new[] { "grass", "dirt" }, Tags: FloraTag.Lush | FloraTag.Tropical, Height: FloraHeight.Tall),
        new Species("flora_flower",      new[] { "grass", "alien_grass" }, Tags: FloraTag.Lush | FloraTag.Floral), // Floral (#1760): no existing theme prefers it, so old rosters do not move
        new Species("flora_bush",        new[] { "grass" }, Tags: FloraTag.Lush),
        new Species("flora_vine",        new[] { "grass" }, Tags: FloraTag.Lush | FloraTag.Tropical, Height: FloraHeight.Tall),
        new Species("flora_mushroom",    new[] { "grass", "mud", "mycelium" }, Tags: FloraTag.Fungal, Solid: true, Habitat: FloraHabitat.Both, CaveHosts: CaveRock),
        // Desert (sand) + dry salt flats.
        new Species("flora_cactus",      new[] { "sand" }, Tags: FloraTag.Dry, Solid: true),
        new Species("flora_dryshrub",    new[] { "sand", "dirt", "salt" }, Tags: FloraTag.Dry),
        // Swamp / wetland (mud) + fungal mycelium.
        new Species("flora_reed",        new[] { "mud" }, Tags: FloraTag.Wetland, Height: FloraHeight.Tall, LateHosts: new[] { "peat" }), // peat: the cotton-grass stand of a bog
        new Species("flora_glowcap",     new[] { "mud", "mycelium" }, Tags: FloraTag.Fungal | FloraTag.Glow, Solid: true, Habitat: FloraHabitat.Both, CaveHosts: CaveRock),
        // Aquatic — kelp roots on the seabed, lily pads float on the water surface (world gen places these
        // under/at the sea; the host lets harvested plants regrow on the same spot, like land flora).
        new Species("flora_kelp",        new[] { "sand", "dirt", "mud", "stone" }, Aquatic: true, Tags: FloraTag.Wetland, Height: FloraHeight.Tall),
        new Species("flora_lily",        new[] { "water" }, Aquatic: true, Tags: FloraTag.Wetland),
        // Harsh worlds — icy tundra + volcanic ash.
        new Species("flora_frostflower", new[] { "ice", "snow" }, Tags: FloraTag.Cold | FloraTag.Floral),
        new Species("flora_emberbloom",  new[] { "basalt", "ash" }, Tags: FloraTag.Dry | FloraTag.Glow, Solid: true),
        // Crystalline (crystal/stone/basalt).
        new Species("flora_crystal",     new[] { "crystal", "stone", "basalt" }, Tags: FloraTag.Rocky | FloraTag.Glow, Solid: true),

        // --- Task 6: more variety ---
        // Temperate / jungle greenery.
        new Species("flora_palm",        new[] { "grass", "sand" }, Tags: FloraTag.Tropical, Height: FloraHeight.Tall),
        new Species("flora_orchid",      new[] { "grass", "mud", "alien_grass" }, Tags: FloraTag.Tropical | FloraTag.Lush | FloraTag.Floral),
        new Species("flora_bellflower",  new[] { "grass", "alien_grass" }, Tags: FloraTag.Lush | FloraTag.Floral),
        new Species("flora_glowvine",    new[] { "grass", "mud", "mycelium", "alien_grass" }, Tags: FloraTag.Lush | FloraTag.Glow, Solid: true), // bioluminescent (ChunkMesher.GlowFor)
        // Stony / rocky.
        new Species("flora_moss",        new[] { "stone", "dirt" }, Tags: FloraTag.Rocky | FloraTag.Lush),
        new Species("flora_sporepod",    new[] { "crystal", "stone", "mycelium" }, Tags: FloraTag.Fungal | FloraTag.Glow, Solid: true, Habitat: FloraHabitat.Both, CaveHosts: CaveRock), // faintly glowing
        // Desert + dry salt flats.
        new Species("flora_succulent",   new[] { "sand", "salt" }, Tags: FloraTag.Dry, Solid: true),
        new Species("flora_thornbush",   new[] { "sand", "dirt", "alien_grass" }, Tags: FloraTag.Dry, Height: FloraHeight.Tall),
        // Swamp / wetland + fungal mycelium.
        new Species("flora_pitcher",     new[] { "mud", "grass" }, Tags: FloraTag.Wetland, Solid: true),
        new Species("flora_puffball",    new[] { "mud", "dirt", "mycelium" }, Tags: FloraTag.Fungal, Solid: true, Habitat: FloraHabitat.Both, CaveHosts: CaveRock),
        // Harsh worlds — icy tundra.
        new Species("flora_lichen",      new[] { "ice", "stone", "snow" }, Tags: FloraTag.Cold | FloraTag.Rocky, LateHosts: new[] { "peat" }),
        new Species("flora_ashweed",     new[] { "basalt", "ash" }, Tags: FloraTag.Dry),
        // Aquatic — coral reefs + seagrass on the seabed.
        new Species("flora_coral",       new[] { "sand", "stone" }, Aquatic: true, Tags: FloraTag.Wetland | FloraTag.Rocky),
        new Species("flora_seagrass",    new[] { "sand", "dirt", "mud" }, Aquatic: true, Tags: FloraTag.Wetland, Height: FloraHeight.Tall),

        // --- Item 21 V3: alien flora (corrupted / fungal / crystal worlds) ---
        new Species("flora_tendril",     new[] { "alien_grass", "mycelium" }, Tags: FloraTag.Alien, Height: FloraHeight.Tall),
        new Species("flora_bulb",        new[] { "alien_grass", "mycelium" }, Tags: FloraTag.Alien | FloraTag.Glow, Solid: true),        // bioluminescent (ChunkMesher.GlowFor)
        new Species("flora_gasbloom",    new[] { "alien_grass", "mud" }, Tags: FloraTag.Alien, Solid: true),
        new Species("flora_alienfern",   new[] { "alien_grass", "grass" }, Tags: FloraTag.Alien, Height: FloraHeight.Tall),
        new Species("flora_shardbloom",  new[] { "crystal", "stone" }, Tags: FloraTag.Alien | FloraTag.Rocky | FloraTag.Glow, Solid: true), // crystal flower (faint glow)

        // --- Flora variety V2: fill the thin biomes (rock / ice / snow / salt / ash) + signature tall grass ---
        new Species("flora_grasstuft",   new[] { "grass", "dirt" }, Tags: FloraTag.Lush, Height: FloraHeight.Tall),  // waving tall grass — forest-floor / meadow staple
        new Species("flora_rockflower",  new[] { "stone", "dirt" }, Tags: FloraTag.Rocky | FloraTag.Lush | FloraTag.Floral),
        new Species("flora_snowbush",    new[] { "snow", "ice" }, Tags: FloraTag.Cold),
        new Species("flora_icereed",     new[] { "ice", "snow" }, Tags: FloraTag.Cold, Height: FloraHeight.Tall),
        new Species("flora_saltgrass",   new[] { "salt", "sand" }, Tags: FloraTag.Dry, Height: FloraHeight.Tall),
        new Species("flora_cinderbush",  new[] { "ash", "basalt" }, Tags: FloraTag.Dry | FloraTag.Glow),

        // --- School club wave 3 (#1756): generation-5 species. MinGeneration keeps them off every older world;
        // they sit BEFORE the crops so the crops stay at the tail (see below), and the crops' indices moving is
        // harmless — a crop never has a roster id. ---
        new Species("flora_sunblossom",  new[] { "grass", "dirt" }, Tags: FloraTag.Lush | FloraTag.Floral, MinGeneration: 5),          // the flower fields' big round staple (#1760)
        new Species("flora_tulip",       new[] { "grass" }, Tags: FloraTag.Lush | FloraTag.Floral, MinGeneration: 5),                  // slim cups in every colour (#1760)
        new Species("flora_hangkelp",    new[] { "stone", "dirt", "grass" }, Tags: FloraTag.Wetland, Height: FloraHeight.Tall, Hanging: true, MinGeneration: 5), // the underside of a floating island (#1759)

        // --- Cave flora (generation 11): the cave habitat's own species, and the rainbow glow class that grows in the
        // caves and in rare surface clusters. Appended BEFORE the crops for the same reason as the wave above. The cap
        // is the dark cave mushroom; moss, threads and the prism bloom glow and light up the rock around them. ---
        new Species("flora_cavecap",     CaveRock, Tags: FloraTag.Fungal, Solid: true, MinGeneration: 11, Habitat: FloraHabitat.Cave),
        new Species("flora_glowmoss",    CaveRock, Tags: FloraTag.Glow | FloraTag.Rocky, MinGeneration: 11, Habitat: FloraHabitat.Cave, Light: 0.30f),
        new Species("flora_glowthread",  CaveRock, Tags: FloraTag.Glow | FloraTag.Wetland, Height: FloraHeight.Tall, Hanging: true, MinGeneration: 11, Habitat: FloraHabitat.Cave, Light: 0.45f), // hangs from a cave ceiling
        new Species("flora_prismbloom",  new[] { "grass", "dirt", "mud", "alien_grass", "mycelium", "stone", "crystal" }, Tags: FloraTag.Glow, Solid: true, MinGeneration: 11, Habitat: FloraHabitat.Both, CaveHosts: CaveRock, Rainbow: true, Light: 0.50f), // every plant its own colour

        // --- Fruit trees (#2038, generation 14): the four fruit shapes that hang under a tree crown. Which shape a tree
        // kind bears, and in which colour, is rolled per world and kind (FruitRules); the tags only bias which shapes a
        // world activates at all. Appended before the crops for the same reason as the waves above. ---
        new Species("flora_fruit_round",  FruitHosts, Tags: FloraTag.Lush | FloraTag.Cold, Hanging: true, MinGeneration: 14, Fruit: true),    // an apple-like fruit
        new Species("flora_fruit_long",   FruitHosts, Tags: FloraTag.Dry | FloraTag.Lush, Hanging: true, MinGeneration: 14, Fruit: true),     // a long pod
        new Species("flora_fruit_grape",  FruitHosts, Tags: FloraTag.Lush | FloraTag.Wetland, Hanging: true, MinGeneration: 14, Fruit: true), // a grape cluster
        new Species("flora_fruit_banana", FruitHosts, Tags: FloraTag.Tropical, Hanging: true, MinGeneration: 14, Fruit: true),               // a banana

        // --- The Fifi plant (#2085, generation 16): Sophie's berries, hanging under the plant's yellow leaves and back two
        // minutes after picking (Fruit). Authored — the same edible berries in the same colour on every world, in no roster.
        // Appended before the crops like every wave. ---
        new Species(FifiPlant.BerriesKey, new[] { FifiPlant.LeafKey }, Tags: FloraTag.Lush, Hanging: true, MinGeneration: 16, Fruit: true, Authored: true),

        // --- Mixed meadows (#2833, generation 28, 2026-10-19): twelve more wild bushes and plants, so several species stand
        // side by side on one planet (generation 28 also mixes the per-column pick, WorldGenerator.FloraForSurface). All are
        // side-view cross billboards (never Solid). Appended before the crops like every wave: every older species keeps its
        // roster id, and MinGeneration keeps them off every older world. ---
        new Species("flora_berrybush",   new[] { "grass", "dirt" }, Tags: FloraTag.Lush, MinGeneration: 28),                                           // red berries
        new Species("flora_blossombush", new[] { "grass", "alien_grass" }, Tags: FloraTag.Lush | FloraTag.Floral, MinGeneration: 28),                 // pink blossoms
        new Species("flora_featherbush", new[] { "grass", "mud" }, Tags: FloraTag.Lush | FloraTag.Tropical, Height: FloraHeight.Tall, MinGeneration: 28), // feathery plumes
        new Species("flora_droopbush",   new[] { "mud", "grass" }, Tags: FloraTag.Wetland, Height: FloraHeight.Tall, MinGeneration: 28),             // a weeping shrub
        new Species("flora_needlebush",  new[] { "sand", "dirt", "salt" }, Tags: FloraTag.Dry, MinGeneration: 28),                                    // a spiky dry-land shrub
        new Species("flora_frostberry",  new[] { "snow", "ice" }, Tags: FloraTag.Cold, MinGeneration: 28),                                            // pale berries in the frost
        new Species("flora_clover",      new[] { "grass", "dirt" }, Tags: FloraTag.Lush, MinGeneration: 28),                                          // a low patch with flower heads
        new Species("flora_daisy",       new[] { "grass" }, Tags: FloraTag.Lush | FloraTag.Floral, MinGeneration: 28),
        new Species("flora_thistle",     new[] { "grass", "dirt", "sand" }, Tags: FloraTag.Dry | FloraTag.Floral, Height: FloraHeight.Tall, MinGeneration: 28), // purple heads
        new Species("flora_herb",        new[] { "grass", "dirt", "mud" }, Tags: FloraTag.Lush, MinGeneration: 28),                                   // a bushy, mint-like herb
        new Species("flora_foxtail",     new[] { "grass", "dirt", "sand" }, Tags: FloraTag.Lush | FloraTag.Dry, Height: FloraHeight.Tall, MinGeneration: 28), // fluffy seed heads
        new Species("flora_lupine",      new[] { "grass", "dirt" }, Tags: FloraTag.Lush | FloraTag.Floral, Height: FloraHeight.Tall, MinGeneration: 28), // tall flower spikes

        // --- The lantern tree (#2853, generation 29): its glowing golden fruit, hanging under the crown of a tree that only
        // grows on a luminous world (#2857). Authored like the Fifi plant's berries — the same edible fruit in the same colour
        // on every world, in no roster, never a tree kind's rolled fruit shape (FruitKeys leaves it out). It glows and casts
        // light from data/blocks.json (emission + lightColor), like the Fifi plant's blossoms. Appended before the crops. ---
        new Species(LanternFruitKey, FruitHosts, Tags: FloraTag.Lush | FloraTag.Glow, Hanging: true, MinGeneration: 29, Fruit: true, Authored: true),

        // --- The pumpkin (#3005, generation 32): a solid plant body like the saguaro, a wild species of the green worlds — in
        // the roster like every other (Lush: 85 % on a lush world, 40 % elsewhere, toxic on a few) — and a crop from its seeds
        // on soil or in a tray. Every plant takes its own colour from the pumpkin palette (orange mostly, yellow, green, white,
        // blue-grey; FloraTints.PaletteAt from its cell, no traffic). The festivals' spawner multiplies it (#3006). Appended
        // before the crops like every wave. ---
        new Species(PumpkinKey, new[] { "grass", "dirt", "mud" }, Tags: FloraTag.Lush, LateHosts: new[] { "hydro_tray" }, Solid: true, MinGeneration: 32, Palette: FloraPalettes.Pumpkin), // the tray only for sowing (a late host counts for planting, not for the roster coverage)

        // --- The marigold (#3024): the festivals' orange flower (Día de los Muertos, Diwali garlands), planted from seeds on
        // soil, in a tray or a flower pot. Authored, so it is in no world roster and no greenhouse grows it (CultivatedKeys
        // stays as it was) — no world generation changes. Appended before the crops like every wave; its MinGeneration (the
        // pumpkin's 32) only marks the wave — nothing reads it for an authored species, and planting works on every world. ---
        new Species(MarigoldKey, new[] { "grass", "dirt", "mud" }, Tags: FloraTag.Lush, LateHosts: new[] { "hydro_tray", "flower_pot" }, MinGeneration: 32, Authored: true),

        // --- The singing plants of Soaniri (#3358, #3367, the Sounders story pack): the Sounder home world's chime reed, bell
        // bloom (and its open state), harp vine and echo flower. Authored like the marigold — in no world roster, no greenhouse,
        // their own violet-teal colours on every world — so no world generation changes: only the sounder_world type's own
        // pass (WorldGenerator.SingingMeadows) plants them. Their keys carry no flora_ prefix (the contract of the pack's
        // textures); IsPlantKey makes them plants for the mesher, the texture alpha and the walk-through rules anyway.
        // The harp vine hangs from the obsidian above it (the lintel of a harp arch). Appended before the crops. ---
        new Species(ChimeReedKey, new[] { "chime_moss", "mud" }, Tags: FloraTag.Alien | FloraTag.Wetland, Height: FloraHeight.Tall, MinGeneration: 34, Authored: true),
        new Species(BellBloomKey, new[] { "chime_moss" }, Tags: FloraTag.Alien | FloraTag.Floral, MinGeneration: 34, Authored: true),
        new Species(BellBloomOpenKey, new[] { "chime_moss" }, Tags: FloraTag.Alien | FloraTag.Floral, MinGeneration: 34, Authored: true),
        new Species(HarpVineKey, new[] { "obsidian", "carved_obsidian" }, Tags: FloraTag.Alien, Height: FloraHeight.Tall, Hanging: true, MinGeneration: 34, Authored: true),
        new Species(EchoFlowerKey, new[] { "chime_moss" }, Tags: FloraTag.Alien | FloraTag.Floral, MinGeneration: 34, Authored: true),

        // --- The growth forms (generation 62, GrowthForms): a crystal group, a ball plant, a thick grass tuft, a finger coral and
        // two vines. One block is a whole bundle; its height comes from its cell (GrowthForms.Height), never from Height below.
        // None is Solid: the player walks through all of them. Which worlds grow them, and how many, is data/growth.json. The
        // crystal group and the coral are stones among the plants — GrowthForms.IsMineral keeps them out of the toxic roll and off
        // the gatherers' round. The coral grows in water too, but it is no Aquatic species: the water pass plants those. The late
        // hosts are what a gardener plants in. Appended before the crops like every wave. ---
        new Species(GrowthForms.PrismClusterKey, new[] { "stone", "granite", "sandstone", "basalt", "scree", "crystal", "ash", "grass", "dirt", "sand" }, Tags: FloraTag.Rocky, MinGeneration: 62, Growth: true, LateHosts: GardenHosts),
        new Species(GrowthForms.OrbClusterKey, new[] { "grass", "dirt", "mud", "alien_grass", "mycelium" }, Tags: FloraTag.Alien | FloraTag.Wetland, MinGeneration: 62, Growth: true, LateHosts: GardenHosts),
        new Species(GrowthForms.BigTuftKey, new[] { "grass", "dirt", "mud", "sand", "alien_grass", "mycelium", "snow", "ash" }, Tags: FloraTag.Lush | FloraTag.Dry, MinGeneration: 62, Growth: true, LateHosts: new[] { "peat", "hydro_tray", "flower_pot" }),
        new Species(GrowthForms.LedgeVineKey, new[] { "stone", "granite", "sandstone", "basalt", "moss_stone", "scree", "grass", "dirt", "mud", "alien_grass", "mycelium" }, Tags: FloraTag.Lush | FloraTag.Tropical, MinGeneration: 62, Hanging: true, Growth: true, Clings: true),
        new Species(GrowthForms.FingerCoralKey, new[] { "sand", "coral_rock", "stone", "granite", "basalt", "ash", "grass", "dirt", "mud" }, Tags: FloraTag.Rocky | FloraTag.Wetland, MinGeneration: 62, Growth: true, LateHosts: GardenHosts),
        new Species(GrowthForms.BlossomVineKey, new[] { "tree_leaves", "tree_leaves_b", "tree_leaves_c", "blossom_leaves" }, Tags: FloraTag.Lush | FloraTag.Floral, MinGeneration: 62, Hanging: true, Growth: true, LateHosts: GardenHosts),

        // --- Cultivated crops (#627): farmed, not wild. Grown in settlement/station greenhouses and by the
        // player from seeds. Excluded from every world roster (see FloraGenerator), so the berries are edible
        // on every world; the host list is what the greenhouse beds and hydroponic trays are made of.
        new Species("flora_cropberry",   new[] { "dirt", "grass", "mud", "hydro_tray" }, Tags: FloraTag.Lush, Cultivated: true),
        // Two more tenants for the same framework (#1204). Cultivated species MUST stay at the tail of this
        // list: a wild species' roster id is its catalog index, so inserting above them would rename every
        // world's plants. Grain is a tall cereal; the mushroom bed also takes to the fungal soils.
        new Species("flora_cropgrain",   new[] { "dirt", "grass", "mud", "hydro_tray" }, Tags: FloraTag.Lush, Height: FloraHeight.Tall, Cultivated: true),
        new Species("flora_cropshroom",  new[] { "dirt", "mud", "mycelium", "hydro_tray" }, Tags: FloraTag.Fungal, Cultivated: true, Solid: true),
    };

    // Every lookup by block key (Find and the IsX accessors built on it) reads this index, built once from All. It must
    // stay declared AFTER All: static field initializers run in textual order.
    private static readonly Dictionary<string, Species> ByKey = IndexByKey();

    /// <summary>True for a farmed crop rather than wild flora — world generation skips these entirely
    /// (see <c>FloraGenerator.GenerateRoster</c>), so they never take on a world's plant identity.</summary>
    public static bool IsCultivated(string key) => Find(key)?.Cultivated == true;

    /// <summary>The farmed crops in catalog order — what a settlement or station greenhouse may grow
    /// (<c>SettlementGenerator</c>/<c>StationGenerator</c> pick per bed from this set, deterministically).</summary>
    public static IReadOnlyList<string> CultivatedKeys()
    {
        var keys = new List<string>();
        foreach (var sp in All)
        {
            if (sp.Cultivated)
            {
                keys.Add(sp.Key);
            }
        }

        return keys;
    }

    /// <summary>The set of species block keys that render as a TALL cross-billboard (an upper vegetation
    /// layer). The client mesher reads the same catalog for the actual geometry (#1721).</summary>
    public static bool IsTall(string key) => Find(key)?.Height == FloraHeight.Tall;

    /// <summary>True for a species that hangs from the block above it (see <see cref="Species.Hanging"/>, #1759).</summary>
    public static bool IsHanging(string key) => Find(key)?.Hanging == true;

    /// <summary>The catalog entry of a species block key, or null for a key that is no species.</summary>
    public static Species? Find(string key) => key is not null && ByKey.TryGetValue(key, out var sp) ? sp : null;

    // The key → species index behind Find. Keys compare ordinally (as string == does) and the FIRST entry of a key wins,
    // so a lookup answers exactly what a top-down scan of All would; a null key is no species (it never matched a key).
    private static Dictionary<string, Species> IndexByKey()
    {
        var byKey = new Dictionary<string, Species>(All.Count, StringComparer.Ordinal);
        foreach (var sp in All)
        {
            byKey.TryAdd(sp.Key, sp);
        }

        return byKey;
    }

    /// <summary>True for a species whose every plant takes its own colour from its cell (generation 11).</summary>
    public static bool IsRainbow(string key) => Find(key)?.Rainbow == true;

    /// <summary>The pumpkin's block key (#3005).</summary>
    public const string PumpkinKey = "flora_pumpkin";

    /// <summary>#3024: the festivals' marigold — a planted flower only, never wild.</summary>
    public const string MarigoldKey = "flora_marigold";

    /// <summary>#3358: Soaniri's chime reed (the reed marsh and the meadows).</summary>
    public const string ChimeReedKey = "chime_reed";

    /// <summary>#3358: Soaniri's bell bloom, closed — a phrase of the Song of Return opens it (#3367).</summary>
    public const string BellBloomKey = "bell_bloom";

    /// <summary>#3367: the bell bloom, open (glowing).</summary>
    public const string BellBloomOpenKey = "bell_bloom_open";

    /// <summary>#3358: Soaniri's harp vine, hanging under the obsidian of a harp arch.</summary>
    public const string HarpVineKey = "harp_vine";

    /// <summary>#3358: Soaniri's echo flower — it repeats the notes a player plays near it (#3367).</summary>
    public const string EchoFlowerKey = "echo_flower";

    /// <summary>The singing plants of Soaniri (#3358), in catalog order.</summary>
    public static readonly IReadOnlyList<string> SingingPlantKeys = new[] { ChimeReedKey, BellBloomKey, BellBloomOpenKey, HarpVineKey, EchoFlowerKey };

    /// <summary>
    /// True for a plant block — what the client draws as a cross billboard or plant cube, what never fills its cell and gives
    /// no hold: every <c>flora_*</c> key (the classic rule) and every other species of this catalog (#3358: Soaniri's singing
    /// plants, whose keys carry no prefix). Every species before them has the prefix, so the answer for every older key is
    /// what the prefix test said.
    /// </summary>
    public static bool IsPlantKey(string? key)
        => key is not null && (key.StartsWith("flora_", StringComparison.Ordinal) || ByKey.ContainsKey(key));

    /// <summary>
    /// #4707: a species whose plants stand IN water as a bed and carry it from one to the next
    /// (<see cref="BlocksBeyondTheStars.Shared.World.WetCell"/>): the aquatic ones (kelp, lily, coral, seagrass) and the finger
    /// coral, which is no <see cref="Species.Aquatic"/> species because that flag also hands a species to the water pass of
    /// world generation. The hanging kelp is not one of them: it hangs under a crown, in the air.
    /// </summary>
    public static bool GrowsInWater(string? key)
        => key is not null && (key == GrowthForms.FingerCoralKey || Find(key)?.Aquatic == true);

    /// <summary>
    /// Whether a picked plant comes back into a cell that holds water. The finger coral does at any depth; the other water
    /// plants (#4707) only in the topmost cell of the water. That is where a picked plant came back before it left water behind:
    /// further down the water ran into its cell and it stayed picked, so a deep reef is no field to harvest again and again.
    /// </summary>
    public static bool RegrowsInWater(string? key, bool waterAbove)
        => key == GrowthForms.FingerCoralKey || (!waterAbove && GrowsInWater(key));

    /// <summary>The palette of a species whose every plant picks its colour from a short authored list by its cell (#3005,
    /// the pumpkin; <see cref="BlocksBeyondTheStars.Shared.World.FloraTints.PaletteAt"/>), or null for every other species.</summary>
    public static IReadOnlyList<(float R, float G, float B)>? PaletteOf(string key) => Find(key)?.Palette;

    /// <summary>True for a fruit that hangs under a crown and ripens again slowly (#2038, see <see cref="Species.Fruit"/>) —
    /// the tree fruit shapes and the Fifi plant's authored berries (#2085).</summary>
    public static bool IsFruit(string key) => Find(key)?.Fruit == true;

    /// <summary>True for a plant a child of the school club designed (#2085, see <see cref="Species.Authored"/>).</summary>
    public static bool IsAuthored(string key) => Find(key)?.Authored == true;

    /// <summary>True for a plant that holds on to a solid block beside it (see <see cref="Species.Clings"/>).</summary>
    public static bool Clings(string key) => Find(key)?.Clings == true;

    /// <summary>True for a growth form, which only its own pass plants (generation 62, see <see cref="Species.Growth"/>).</summary>
    public static bool IsGrowth(string key) => Find(key)?.Growth == true;

    /// <summary>True for a species that keeps its authored colour on every world instead of the world's flora hue: the
    /// farmed crops (#1716) and the authored plants (#2085).</summary>
    public static bool KeepsOwnColour(string key) => Find(key) is { } sp && (sp.Cultivated || sp.Authored);

    /// <summary>The block keys of the TREE fruit shapes in catalog order — the order the world's active subset keeps. An
    /// authored fruit (#2085) belongs to its own plant, never to a tree, and is left out.</summary>
    public static IReadOnlyList<string> FruitKeys()
    {
        var keys = new List<string>();
        foreach (var sp in All)
        {
            if (sp.Fruit && !sp.Authored)
            {
                keys.Add(sp.Key);
            }
        }

        return keys;
    }

    /// <summary>The fraction of its colour a species casts on its surroundings as block light (0 = none).</summary>
    public static float LightOf(string key) => Find(key)?.Light ?? 0f;

    /// <summary>True for a species that renders as a solid cube (see <see cref="Species.Solid"/>).</summary>
    public static bool IsSolid(string key) => Find(key)?.Solid == true;

    /// <summary>The block keys of every species that renders tall AND leafy — the client's upper vegetation
    /// layer (a solid form ignores its height, so it is absent even when marked tall).</summary>
    public static IReadOnlyList<string> TallKeys()
    {
        var keys = new List<string>();
        foreach (var sp in All)
        {
            if (sp.Height == FloraHeight.Tall && !sp.Solid)
            {
                keys.Add(sp.Key);
            }
        }

        return keys;
    }

    /// <summary>The block keys of every species that renders as a solid cube — the client's cube set, and
    /// the complement of what the leaf-alpha bake (<c>tools/ai-assets/bake_leaf_alpha.py</c>) may list.</summary>
    public static IReadOnlyList<string> SolidKeys()
    {
        var keys = new List<string>();
        foreach (var sp in All)
        {
            if (sp.Solid)
            {
                keys.Add(sp.Key);
            }
        }

        return keys;
    }
}

/// <summary>The authored colour lists of the palette class (#3005): a plant picks one by its cell, the first entries more
/// often than the last (<c>FloraTints.PaletteAt</c>). sRGB 0..1.</summary>
public static class FloraPalettes
{
    /// <summary>The pumpkin: mostly orange, then deep orange and yellow, now and then pale green, white and a blue-grey.</summary>
    public static readonly IReadOnlyList<(float R, float G, float B)> Pumpkin = new[]
    {
        (0.95f, 0.50f, 0.12f), // orange
        (0.98f, 0.60f, 0.18f), // light orange
        (0.86f, 0.36f, 0.08f), // deep orange
        (0.96f, 0.80f, 0.25f), // yellow
        (0.72f, 0.78f, 0.36f), // pale green
        (0.93f, 0.91f, 0.84f), // white
        (0.55f, 0.66f, 0.72f), // blue-grey
    };
}
