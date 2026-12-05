// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>Where a creature lives — governs spawning, movement and survival.</summary>
public enum CreatureHabitat
{
    Land,
    Water,
    Lava,
    Air,
    Cave,       // subterranean: lives in caves underground (often eyeless + bioluminescent)
    Amphibian,  // shorelines: at home both in shallow water and on the land beside it
}

/// <summary>When a creature is active; the rest of the cycle it sleeps/rests.</summary>
public enum CreatureActivity
{
    Diurnal,     // active by day
    Nocturnal,   // active by night
    Crepuscular, // active at dawn/dusk
    Cathemeral,  // active any time
}

/// <summary>
/// How a creature behaves toward the player. Only <see cref="Aggressive"/> and
/// <see cref="PackHunter"/> roam and attack on sight — the rest are not hostile, so a world is
/// never all-hostile.
/// </summary>
public enum CreatureTemperament
{
    Passive,      // ignores the player (grazes/wanders)
    Skittish,     // flees the player
    Territorial,  // only retaliates if attacked (no roaming damage)
    Aggressive,   // hunts nearby players
    PackHunter,   // hunts in groups
}

/// <summary>
/// The broad body architecture the client renders for a species (#637/#638). <see cref="Standard"/>
/// is the classic segment-row body every species had before body plans existed; the other plans give
/// a genuinely different silhouette built from the same parametric traits. Chosen deterministically
/// per species — drawn AFTER every legacy roll so existing worlds keep their species identity.
/// </summary>
public enum CreatureBodyPlan
{
    Standard, // segment-row body + head + limbs (the original, and still the most common)
    Medusa,   // jellyfish: translucent bell, long rim tentacles, drifts in air or water (#637)
    Titan,    // elephant/giraffe-scale land megafauna: pillar legs, neck/trunk, tusks (#638)
    Floral,   // a walking flower: two legs, a petal ring around the head, a grin that becomes a maw (#1760, authored only)
    Ray,      // a flat disc that flies on wing waves — under water, or hovering through the sky (#1778, generation 6)
    Colossus, // a 40–60 block quadruped on very flat, light worlds (#1999, generation 9) — a one-per-world giant
    Sandworm, // the sand sea's giant worm (#2001, generation 9): hears vibrations, breaches through the sand
    Arachnid, // a speeder-sized eight-legger (#2009, generation 10): a rolled head shape, an ambusher when it hunts
    Biped,    // an upright two-legger with two arms and a big head (#2081, generation 16): always peaceful, lives in a group
    Worm,     // a legless slitherer (#2109, generation 18): a head and a chain of 6–12 links that runs a wave — never legs
    Leviathan, // the deep sea's giant (#2111, generation 18): the sandworm's mover in water — cruises under the surface, breaches, hunts fish and boats
    SkyGiant,  // the gas giant's giant (#2112, generation 18): a 40–80 block sky-sailer drifting between the islands, passive — a spectacle
    Robot,     // the friendly hunter robot (#3295): a companion only, never rolled — the hunter's armour on the biped's rig, light-blue lights
    Hound,     // the Schuppenhund (#3325, generation 34, Jafar's idea): a scaly four-legged dog with ears, a toothed muzzle and claws — very dangerous, alone, on the dry worlds
    Reindeer,  // Rudolpho, the alien reindeer (#3322): a companion only, never rolled — branching antlers, a red lantern nose
    Sounder,   // the Sounders (#3355): tall and thin, four arms, an eyeless head with long hare ears, a chest slot — NPC look, never rolled
    Soundi,    // Soaniri's cat-like singer (#3359): fluffy, huge ears, no eyes, a wide smile, a bushy tail — authored only
    Soundrak,  // Soaniri's ten-metre territorial giant (#3359): a bud mouth on top, tentacles on the back — authored only, one about at a time
    Soundeling, // Soaniri's light-loving fluff ball (#3359, #3366): a soft-glowing pastel puff on tiny feet — authored only
    Quali,     // a giant translucent jellyfish of the other reality (#3359): a sky drifter, never hostile, never attackable — authored only
    Whale,     // the whale of Earth (#3975): a 15–25 block calm swimmer of the deep sea, spawned like any animal, never a hunter — authored only
    Horse,     // the school club's horses (#4123, #4124, generation 50): hooves, a deep chest, an upright neck with a mane, a long hair tail — four or five legs, authored only
    CrystalBiped, // the Dignarkdinner (#4275, generation 53, Ben from the school club): an upright crystal being — one faceted body that is also the head, a crown of spikes, hexagonal shoulder plates, shard arms — authored only
}

/// <summary>
/// The snout on a face (#4125). Every species before it has none. Appended values only: the name travels on the wire.
/// </summary>
public enum CreatureSnoutStyle
{
    None,
    Pig, // a flat round disc with two nostrils — the Hai-Schwein's
}

/// <summary>
/// The ears a head carries (#3325, the Schuppenhund). Every species before the hound has none — the titan's elephant ears
/// are part of the titan's own build, not this trait. Appended values only: the name travels on the wire and in saves.
/// </summary>
public enum CreatureEarStyle
{
    None,
    Pointed, // short upright ears — Jafar's drawing
    Tall,    // long upright ears
    Swept,   // ears laid back along the skull
    Floppy,  // #3973: ears that hang down at the sides of the head (a dog's)
}

/// <summary>
/// The silhouette of a head (#2009). Every plan before the arachnid wore <see cref="Box"/>; the arachnid rolls one
/// of the pyramids — all apex up — so its head is sometimes a pyramid and, when it is, not always the same one.
/// The tiers of each shape are in <see cref="ArachnidRules.HeadTiers"/>; the client builds the mesh from them.
/// </summary>
public enum CreatureHeadShape
{
    Box,      // the classic cube head with a hinged jaw
    Pyramid,  // a plain square pyramid, apex up
    Spire,    // a tall, narrow pyramid
    Frustum,  // a pyramid with its top cut flat
    Ziggurat, // two stacked tiers: a flat-topped base and a small pyramid on it
}

/// <summary>
/// What a defeated/harvested creature yields, mirroring the flora property tags. Rarely a
/// creature is a building-material substitute; more often it is edible (food) or poisonous.
/// </summary>
public enum CreatureDropKind
{
    Material, // a building-resource substitute (so creatures can replace some mining) — rare
    Food,     // edible: consuming it restores health
    Poison,   // toxic: consuming it harms the player
}

/// <summary>
/// A procedurally generated creature species (technical requirements / `anf_space_flight.md`
/// §12). Every world deterministically derives its own roster of species from the world seed +
/// planet, so different planets host different, surprising lifeforms. The descriptor is sent to
/// clients so the parametric blocky <c>CreatureBuilder</c> renders the same creature everywhere.
/// Server-authoritative: only the server generates species, spawns them and resolves combat.
/// </summary>
public sealed class CreatureSpecies
{
    /// <summary>Stable per-world id, e.g. "sp0".</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Bilingual display-name key (generated species use a generic fallback name).</summary>
    public string NameKey { get; set; } = "creature.generic.name";

    /// <summary>A coined, pronounceable species name (e.g. "Vexilth Krool"), generated per species and shown
    /// to the player on scan. Language-neutral (invented), so it needs no localization.</summary>
    public string Name { get; set; } = string.Empty;

    public CreatureHabitat Habitat { get; set; }
    public CreatureActivity Activity { get; set; }
    public CreatureTemperament Temperament { get; set; }

    /// <summary>The species' randomly-chosen movement signature (gait/cadence), biased by its body + habitat +
    /// temperament. Drives a per-species <see cref="LocomotionProfile"/> so a world's fauna move in
    /// recognisably different ways (grazers pause to feed, darters skitter, gliders swoop, slitherers weave).</summary>
    public LocomotionStyle LocoStyle { get; set; } = LocomotionStyle.Strider;

    // --- Stats ---
    public float Size { get; set; } = 1f;
    public float MaxHealth { get; set; } = 20f;
    public float Speed { get; set; } = 2f;

    /// <summary>Damage dealt per second to a nearby player — only while hostile AND active.</summary>
    public float AttackDamage { get; set; }

    // --- Appearance (parametric blocky body for the client renderer) ---
    public int Legs { get; set; } = 4;
    public bool HasWings { get; set; }
    public bool HasTail { get; set; }
    public int BodySegments { get; set; } = 1;
    public int ColorRgb { get; set; } = 0xFFFFFF;

    /// <summary>Number of eyes on the head — optional (0 = eyeless) and often, but not always, two; some
    /// species have three or more. Random per species for visual variety.</summary>
    public int Eyes { get; set; } = 2;

    /// <summary>The iris colour (packed 0xRRGGBB, #2069): 0 = the classic look (a pale eye, a dark pupil — every species
    /// that predates it), otherwise the iris the client paints. Rolled AFTER every older roll and only on a generation-15
    /// world; a contaminated roster wears its planet's colour (Toxica-Maxima: green). Additive with a classic default, so
    /// no older world or companion snapshot changes.</summary>
    public int EyeRgb { get; set; }

    /// <summary>Number of horns/spikes on the head/back (0 = none) — silhouette variety.</summary>
    public int Horns { get; set; }

    /// <summary>A row of dorsal-crest spines/frill along the back — extra silhouette variety (Task 6).</summary>
    public bool HasCrest { get; set; }

    /// <summary>Dangling tentacles under the body (0 = none) — mostly water/cave fauna (item-21 morphology).</summary>
    public int Tentacles { get; set; }

    /// <summary>Eyes sit on stalks atop the head instead of in the face (snail-like) — item-21 morphology.</summary>
    public bool EyeStalks { get; set; }

    /// <summary>A translucent buoyancy gas-sac above the body (floating grazers) — item-21 morphology.</summary>
    public bool HasGasSac { get; set; }

    /// <summary>Pectoral + tail fins instead of legs — a legless swimmer's only limbs. Derived from the
    /// species' own traits rather than drawn from the generator's RNG (see
    /// <see cref="CreatureMotion.FinsFor"/>), so adding it left every existing world's species untouched and
    /// a companion snapshot saved before it existed can be lifted on load.</summary>
    public bool HasFins { get; set; }

    /// <summary>Secondary/belly accent colour (packed RGB) for a two-tone body, for more visible variety.</summary>
    public int BellyRgb { get; set; } = 0xFFFFFF;

    /// <summary>The body architecture the client renders (#637/#638) — see <see cref="CreatureBodyPlan"/>.</summary>
    public CreatureBodyPlan BodyPlan { get; set; } = CreatureBodyPlan.Standard;

    /// <summary>Titan plan only (#638): stacked neck segments between body and head (0 = none, ≥2 reads
    /// giraffe). Ignored by the other plans.</summary>
    public int NeckLength { get; set; }

    /// <summary>Titan plan only (#638): a segmented trunk hanging from the head (elephant).</summary>
    public bool HasTrunk { get; set; }

    /// <summary>The head's silhouette (#2009): the classic box on every species that predates it, one of the pyramids on
    /// an arachnid that rolled one. Additive with a classic default, so no older world or companion snapshot changes.</summary>
    public CreatureHeadShape HeadShape { get; set; } = CreatureHeadShape.Box;

    /// <summary>How many heads the body carries (#1780, generation 6): 1 = the classic single head, 2-3 = side by
    /// side on a standard body, or each on its own neck on a titan (the hydra). Rolled AFTER every older roll and
    /// only on a generation-6 world, so every older species keeps its one head.</summary>
    public int Heads { get; set; } = 1;

    /// <summary>How many wing PAIRS a winged body carries (#1781, generation 6): 1 = the classic pair, 2-3 = pairs
    /// spread along the torso beating with a row lag (the dragonfly read). Ignored without <see cref="HasWings"/>.</summary>
    public int WingPairs { get; set; } = 1;

    /// <summary>How many pectoral fin PAIRS a finned body carries (#1782, generation 6): 1 = the classic pair, 2-3 =
    /// pairs along the flanks sculling with a row lag. Ignored without <see cref="HasFins"/>.</summary>
    public int FinPairs { get; set; } = 1;

    /// <summary>How high above the ground an <see cref="CreatureHabitat.Air"/> species hovers (#637) —
    /// per-species instead of one global constant, so the sky gets layers. 0 = the legacy default.</summary>
    public float HoverAltitude { get; set; }

    /// <summary>How many individuals this species lives in a group of (#639): 1 = solitary, 2–5 = the
    /// spawner places a herd/school/flock together and members drift toward their group as they roam.</summary>
    public int SocialGroupSize { get; set; } = 1;

    /// <summary>Bioluminescent — glows in the dark (ties into the lighting system).</summary>
    public bool Glows { get; set; }

    /// <summary>Seed for this species' generated voice (#907). Deliberately NOT derived from
    /// <see cref="Id"/>: ids are "sp0".."sp8" and repeat on every planet, so hashing the id gave the
    /// whole game nine voices per habitat. This carries the species' real per-world sub-seed instead.
    /// Derived without consuming the generator's RNG, so adding it left every existing world's traits
    /// untouched.</summary>
    public int VoiceSeed { get; set; }

    /// <summary>The biome (index into the planet's biome list) this species is native to, so a multi-biome
    /// world shows different fauna in different regions. -1 = at home in any biome (single-biome worlds).</summary>
    public int BiomeAffinity { get; set; } = -1;

    // --- Harvest (drop + its property kind) ---
    public string DropItem { get; set; } = string.Empty;
    public int DropCount { get; set; } = 1;
    public CreatureDropKind DropKind { get; set; } = CreatureDropKind.Food;

    // --- Authored traits (school club wave 3, #1763 / #1760). Every rolled species keeps the defaults, so the
    // spawner, the client and the companion snapshots behave exactly as before for them. ---

    /// <summary>The biome SURFACE block keys this species is native to (authored species only; empty = any).</summary>
    public string[] BiomeSurfaces { get; set; } = System.Array.Empty<string>();

    /// <summary>A hard rule: the species spawns only on ground whose block is in <see cref="BiomeSurfaces"/> —
    /// Leni lives in the snow and the ice and nowhere else. The procedural affinity stays a bias.</summary>
    public bool BiomeExclusive { get; set; }

    /// <summary>The client's hide tile name ("fur", "shaggy", "petal", …); empty = the classic id-hashed pick.</summary>
    public string Hide { get; set; } = string.Empty;

    /// <summary>The planet type key of the world this species' look belongs to (#2868) — the client picks the hide theme
    /// from that type. Empty = the world it is shown on. A rolled roster leaves it empty; a companion snapshot, a sampled
    /// species in the register and a cross carry their home world's, so a pet or a clone keeps its home look anywhere.</summary>
    public string LookPlanet { get; set; } = string.Empty;

    /// <summary>The world look seed (<see cref="World.FaunaLooks.WorldLookSeed"/>) of that world (#2868) — the client
    /// derives the world's random hide motif from it. 0 = the world it is shown on; stamped together with
    /// <see cref="LookPlanet"/>.</summary>
    public int LookSeed { get; set; }

    /// <summary>Turns hostile toward a player it sees breaking a block (the flowerling).</summary>
    public bool AngeredByMining { get; set; }

    /// <summary>Spills a small gift to a nearby player who has not mined for a while (the flowerling).</summary>
    public bool GiftsWhenCalm { get; set; }

    // --- Herds (2026-09, generation 12, #2018). Rolled AFTER every older roll and only on a generation-12 world, so every
    // older species keeps the default and no existing world changes. ---

    /// <summary>The species begs for food (#2018): a passive land herd that comes hopping to a player who holds something
    /// edible, circles and calls, and rushes a thrown piece. Rolled for 30 % of passive standard-plan Land species (which then
    /// always live in a herd of 8–12); the rule that also requires the temper and the habitat is
    /// <see cref="HerdRules.BegsForFood"/>.</summary>
    public bool BegsForFood { get; set; }

    // --- Bipeds + favourite foods (2026-09, generation 16, #2080). Rolled AFTER every older roll and only on a generation-16
    // world, so every older species keeps the defaults and no existing world changes. ---

    /// <summary>How many arms the body carries (#2081): 0 on every plan but the biped, which wears two (shoulder, elbow and
    /// hand cubes the animator swings, raises to beg and hugs in sleep).</summary>
    public int Arms { get; set; }

    /// <summary>The head's size relative to the classic head (#2081): 1 = the classic proportion (every species that predates
    /// it), a biped's big head 1.3–2.0.</summary>
    public float HeadRatio { get; set; } = 1f;

    /// <summary>The item key this species loves (#2082): a begging animal smells it from further away, the scan names it, and
    /// <see cref="HerdRules.FeedsToTameFor"/> favourite meals thrown by one player tame it. Empty = no favourite (every species
    /// of an older world, and every species that does not beg).</summary>
    public string FavouriteFood { get; set; } = string.Empty;

    /// <summary>How many favourite meals from one player tame an animal of this species (#2082); 0 = the rule's default
    /// (<see cref="HerdRules.FeedsToTame"/>). An authored species may name its own count.</summary>
    public int FeedsToTame { get; set; }

    // --- Hounds (2026-11, generation 34, #3325/#3326). None/zero on every other species, so no older world, companion snapshot
    // or wire message changes. ---

    /// <summary>The ears on the head (#3325): <see cref="CreatureEarStyle.None"/> on every species but the hound.</summary>
    public CreatureEarStyle EarStyle { get; set; }

    /// <summary>How far a muzzle reaches in front of the head, as a share of the head's depth (#3325): 0 = the classic flat face,
    /// a hound <see cref="HoundRules.MinSnout"/>–<see cref="HoundRules.MaxSnout"/>. The jaw's half of it opens with the voice.</summary>
    public float SnoutLength { get; set; }

    /// <summary>Three claws on every foot (#3325, the "3" on each foot of Jafar's drawing).</summary>
    public bool HasClaws { get; set; }

    /// <summary>A row of teeth on the muzzle and on the jaw (#3325).</summary>
    public bool HasTeeth { get; set; }

    /// <summary>The damage of ONE bite (#3326). With <see cref="BiteInterval"/> above 0 the species bites in chunks — once per
    /// interval, within reach and in sight — instead of draining <see cref="AttackDamage"/> per second; see
    /// <see cref="CreatureReach.BitesInChunks"/>. 0 on every species but the hound and the Soundrak (#3750).</summary>
    public float BiteDamage { get; set; }

    /// <summary>Seconds between two bites (#3326); 0 = the classic per-second drain.</summary>
    public float BiteInterval { get; set; }

    // --- Giants (#1998, generation 9): the colossus and the sandworm. Zero/empty on every other species. ---

    /// <summary>A giant's height in blocks (the colossus to the top of its head, the sandworm how high it rears);
    /// 0 = not a giant. <see cref="Size"/> is this ÷ 10, so the scan and the voice keep their scale.</summary>
    public float GiantHeight { get; set; }

    /// <summary>Colossus: what grows on its back — "plates", "spikes", "crystals", "forest" or empty.</summary>
    public string BackFeature { get; set; } = string.Empty;

    /// <summary>Colossus: leg length relative to the torso (0.8 stocky … 1.3 long-legged).</summary>
    public float LegRatio { get; set; } = 1f;

    /// <summary>Sandworm: how many mandible petals its mouth opens into (3–5).</summary>
    public int Mandibles { get; set; }

    /// <summary>Sandworm: body length in blocks.</summary>
    public float WormLength { get; set; }

    /// <summary>Sandworm: body diameter in blocks.</summary>
    public float WormGirth { get; set; }

    /// <summary>Sandworm: how far it hears a vibration (blocks).</summary>
    public float Hearing { get; set; }

    /// <summary>Sandworm: it hunts the animals (#2076) — a breach or a strike swallows every ordinary creature in its reach and
    /// leaves a little meat on the sand. Rolled true on generation-17 worlds (<see cref="GiantRules.RolledWormsHunt"/>); an
    /// authored worm names it. Companions and pets are never eaten.</summary>
    public bool SwallowsCreatures { get; set; }

    // --- Duel taming + pack defence (2026-11, the Sounders pack, #3365). False on every other species, so no older world,
    // companion snapshot or wire message changes. ---

    /// <summary>#3365: tamed in a one-on-one duel instead of the translator ritual (the wild Soundi): the translator starts
    /// the duel, only this animal fights the player, it never drops below <see cref="CreatureBehaviour.DuelSurrenderShare"/>
    /// of its health and gives up there — then it is tamed. See <see cref="CreatureBehaviour.TamesByDuel"/>.</summary>
    public bool DuelTame { get; set; }

    /// <summary>#3365: kin defend each other — a player who attacks one outside a duel is fought by every animal of the
    /// species within <see cref="CreatureBehaviour.PackDefenceRange"/> for <see cref="CreatureBehaviour.PackDefenceSeconds"/>,
    /// then they calm down. See <see cref="CreatureBehaviour.DefendsKin"/>.</summary>
    public bool PackDefender { get; set; }

    /// <summary>#4025: a tamed animal of this species travels with its tamer to every world (the wild Soundi, data flag
    /// <c>travels</c>) — see <c>TamedCreature.Travels</c>. False on every other species.</summary>
    public bool Travels { get; set; }

    /// <summary>#3972: the fixed coats of the species (from an authored record's <c>coats</c>); each animal wears the one its
    /// <c>AnimalSeed</c> picks (<see cref="CoatVariants.Pick"/>), sent as its colours, hide and explicit pattern. Empty on
    /// every rolled species and every record so far — those keep the classic look.</summary>
    public List<CoatVariant> Coats { get; set; } = new();

    // --- Fixed species of a home world (#3973, the animals of Earth). Empty/false/null on every rolled species and every older
    // record, so no older world, companion snapshot or wire message changes. ---

    /// <summary>#3973: the climate zones (flora theme names: "temperate", "savanna", …) this species is native to, beside its
    /// <see cref="BiomeSurfaces"/> — a biome of one of these themes counts as its own ground (<see cref="CreatureBiomes"/>).</summary>
    public string[] FloraThemes { get; set; } = System.Array.Empty<string>();

    /// <summary>#3973: the species' own recorded calls by mood (<see cref="SpeciesVoices"/>) instead of its body plan's
    /// generated voice; null = the generated voice.</summary>
    public SpeciesVoices? Voices { get; set; }

    /// <summary>#3973: a shy animal that fights back — it flees the player like a skittish one, but a hit provokes it like a
    /// territorial one (a dog). See <see cref="CreatureBehaviour.RetaliatesWhenAttacked(CreatureSpecies)"/>.</summary>
    public bool DefendsItself { get; set; }

    // --- Beaks (#3974, the birds of Earth). None/zero/false on every other species, so no older world, companion snapshot or
    // wire message changes. ---

    /// <summary>#3974: the beak on the head (<see cref="CreatureBeakStyle"/>); <see cref="CreatureBeakStyle.None"/> on every
    /// species but the birds of Earth and the dolphin.</summary>
    public CreatureBeakStyle BeakStyle { get; set; }

    /// <summary>#3974: how far the beak reaches in front of the face, as a share of the head's depth unit (like
    /// <see cref="SnoutLength"/>); 0 = the style's default (<see cref="CreatureBeaks.LengthOf"/>).</summary>
    public float BeakLength { get; set; }

    /// <summary>#3974: the beak's colour (0xRRGGBB); 0 = the species' horn colour. A rostrum wears the head's coat.</summary>
    public int BeakRgb { get; set; }

    /// <summary>#3974: a red comb on the crown and a wattle under the beak (a chicken's).</summary>
    public bool HasComb { get; set; }

    // --- The sea animals of Earth (#3975). False/zero on every other species, so no older world, companion snapshot or wire
    // message changes. ---

    /// <summary>#3975: the tail fin is a horizontal fluke (a dolphin's, a whale's) that beats up and down, instead of the fish's
    /// vertical caudal fin. A fluked species always carries fins (<see cref="CreatureMotion.FinsFor"/>).</summary>
    public bool TailFluke { get; set; }

    /// <summary>#3975: the shallowest water (in cells) this swimmer is seated in and steps into (<see cref="WaterDepthBand"/>);
    /// 0 = the classic <see cref="CreatureBehaviour.MinSwimDepth"/>. The whale: the deep sea.</summary>
    public int MinWaterDepth { get; set; }

    /// <summary>#3975: the deepest water (in cells) this swimmer is seated in at spawn (<see cref="WaterDepthBand"/>); 0 = no
    /// bound. The dolphin: the coastal shallows.</summary>
    public int MaxWaterDepth { get; set; }

    /// <summary>#4017: this swimmer lives in the open sea only — the spawner seats it in water of the world's sea (the generator's
    /// sea columns, at or below its sea level), never in an upland pond, a lake or a river (<see cref="WaterDepthBand"/> still
    /// applies). The dolphin and the whale. False on every other species.</summary>
    public bool SeaOnly { get; set; }

    // --- The school club animals (#4122, terrain generation 50). Default on every other species, so no older world, companion
    // snapshot or wire message changes. ---

    /// <summary>#4125: the snout on the face — a pig's flat disc with two nostrils (the Hai-Schwein); None on every other species.</summary>
    public CreatureSnoutStyle SnoutStyle { get; set; }

    /// <summary>#4125: shark fins standing up from the back of a body that walks (0–2; the Hai-Schwein's two). Independent of
    /// <see cref="HasFins"/>, which is a swimmer's whole fin set.</summary>
    public int DorsalFins { get; set; }

    /// <summary>#4126: antennae on top of the head, each a thin stalk with a dark ball at its tip (0–4; the Kuh-Alien's two). The
    /// face keeps its eyes — unlike <see cref="EyeStalks"/>, which moves the eyes onto the stalks.</summary>
    public int Antennae { get; set; }

    /// <summary>#4124: golden star sparks twinkle around the body (the Glitzerpferd) — a client effect beside <see cref="Glows"/>.</summary>
    public bool Sparkles { get; set; }

    /// <summary>#4125: a player who comes closer than this (blocks) provokes the animal — it guards its spot and bites (the
    /// Hai-Schwein); 0 = it only fights back when hit, as every territorial species did. Server-only.</summary>
    public float GuardRange { get; set; }

    /// <summary>#4124: what a calm individual of a <see cref="GiftsWhenCalm"/> species leaves at a player's feet (the Glitzerpferd's
    /// crystal); empty = the flowerling's berries and material blocks. Server-only.</summary>
    public string GiftItem { get; set; } = string.Empty;

    /// <summary>True for the one-per-world giants (#1998, #2111): they never come from the spawner and move by their own rules.</summary>
    public bool IsGiant => CreatureBodyPlans.Of(BodyPlan).Giant;

    /// <summary>The two giants that live hidden in a medium and come for what shakes it (#2001 the sandworm in the sand,
    /// #2111 the leviathan in the sea): the same path, the same hearing, the same strike.</summary>
    public bool IsBurrowingGiant => BodyPlan is CreatureBodyPlan.Sandworm or CreatureBodyPlan.Leviathan;

    /// <summary>Only Aggressive/PackHunter creatures roam and deal proximity damage.</summary>
    public bool Hostile => Temperament is CreatureTemperament.Aggressive or CreatureTemperament.PackHunter;

    /// <summary>
    /// The ONE copy of a species (#3971): a companion snapshot, a sampled species in the register, a cross's plan, a story
    /// companion's home look — every path that needs an independent descriptor calls this. Every property is copied (a
    /// memberwise copy, so a trait added later can never be forgotten here), every collection deeply, so the copy shares
    /// nothing mutable with the live roster.
    /// <para>The copy also lifts a snapshot saved before a trait existed, exactly as the hand-written copy always did:
    /// <see cref="HasFins"/> is derived (<see cref="CreatureMotion.HasFins"/>), <see cref="Heads"/>/<see cref="WingPairs"/>/
    /// <see cref="FinPairs"/> of 0 read as 1 and a <see cref="HeadRatio"/> of 0 as the classic 1. On a current species those
    /// lifts change nothing.</para>
    /// </summary>
    public CreatureSpecies Clone()
    {
        var copy = (CreatureSpecies)MemberwiseClone();
        copy.BiomeSurfaces = (string[])BiomeSurfaces.Clone();
        copy.Coats = Coats?.ConvertAll(v => v.Clone()) ?? new List<CoatVariant>(); // #3972
        copy.FloraThemes = (string[])(FloraThemes ?? System.Array.Empty<string>()).Clone(); // #3973
        copy.Voices = Voices?.Clone();
        copy.HasFins = CreatureMotion.HasFins(this);
        copy.Heads = System.Math.Max(1, Heads);
        copy.WingPairs = System.Math.Max(1, WingPairs);
        copy.FinPairs = System.Math.Max(1, FinPairs);
        copy.HeadRatio = HeadRatio > 0f ? HeadRatio : 1f;
        return copy;
    }
}
