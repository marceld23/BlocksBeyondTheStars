// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>Tool-specific properties, present only on items of category <see cref="ItemCategory.Tool"/>.</summary>
public sealed class ToolProperties
{
    public ToolKind Kind { get; set; } = ToolKind.Drill;

    /// <summary>Capability tier; must be &gt;= a block's MinToolTier to mine it.</summary>
    public int Tier { get; set; } = 1;

    /// <summary>Mining effort applied per hit (a drill's speed). A block breaks once accumulated effort
    /// reaches its <c>Hardness</c>, so higher power = fewer hits. Default 1 (the basic drill).</summary>
    public float MiningPower { get; set; } = 1f;

    /// <summary>Area mining: 0 = single block; 1 = also clears the surrounding 3×3×3 when the centre
    /// breaks (a powerful excavator drill). Subject to the same protection checks.</summary>
    public int MiningRadius { get; set; }

    /// <summary>Energy consumed per use (0 = no energy cost).</summary>
    public float EnergyPerUse { get; set; }

    /// <summary>Weapon hit damage (<see cref="ToolKind.Weapon"/>); 0 falls back to a tier-scaled default.</summary>
    public float Damage { get; set; }

    /// <summary>Weapon reach in blocks (melee = short, ranged = long); 0 uses the default attack reach.</summary>
    public float Range { get; set; }

    /// <summary>Minimum seconds between uses/swings of this tool/weapon (e.g. a machete swings at most once per
    /// 1.5s). 0 = no time cooldown (energy-free melee weapons fall back to the server's default melee cooldown).</summary>
    public float CooldownSeconds { get; set; }

    /// <summary>Whether a shot from this weapon sets flammable terrain alight (#788) — the energy weapons
    /// (laser/plasma) do; kinetic ones (scrap/gauss) don't. A shot that hits no entity then carries its
    /// impact cell to the server, which ignites it if the block burns and isn't protected.</summary>
    public bool Ignites { get; set; }

    /// <summary>How far a hit pushes the target away from the attacker, in blocks (#2278, the shock gloves); 0 = no push.
    /// The server sweeps the push through the target's own collision rules and scales it by the target's mass
    /// (<see cref="KnockbackRules"/>) — players, companions and giants are never pushed. A bio-lab power change scales it
    /// like the damage.</summary>
    public float Knockback { get; set; }

    /// <summary>Seconds a hit leaves the target dazed (#2278): it neither moves nor attacks. A dazed target cannot be
    /// dazed again until <see cref="KnockbackRules.StaggerImmuneSeconds"/> after the daze ended, so nothing is held
    /// down for good. 0 = no daze.</summary>
    public float StaggerSeconds { get; set; }

    /// <summary>#4481: the shock cuffs — a hit on a robber on foot does no damage: the first one knocks him down for
    /// <see cref="ArrestRules.KnockDownSeconds"/>, one while he lies arrests him (<see cref="ArrestRules"/>). Animals and
    /// machines take the ordinary hit (its <see cref="StaggerSeconds"/> daze included).</summary>
    public bool Arrest { get; set; }

    /// <summary>The held beam (#3898, <see cref="BeamWeaponRules"/>): damage per second while the fire control is HELD.
    /// 0 = this weapon has no beam (it only fires per press). The four <c>beam*</c> values belong together.</summary>
    public float BeamDamagePerSecond { get; set; }

    /// <summary>Suit energy the held beam drains per second, whether or not it meets anything.</summary>
    public float BeamEnergyPerSecond { get; set; }

    /// <summary>The held beam's reach in blocks — its own, usually shorter than the shot's <see cref="Range"/>.</summary>
    public float BeamRange { get; set; }

    /// <summary>Seconds between two resolved hits of the held beam (0 = <see cref="BeamWeaponRules.DefaultTick"/>).</summary>
    public float BeamTick { get; set; }

    /// <summary>A draw weapon (#4182, the energy bow, <see cref="DrawWeaponRules"/>): seconds the fire control is held
    /// for a full draw. Above 0 the weapon shoots when the control is let go, and how long it was held decides the
    /// shot's damage and reach. 0 = an ordinary weapon that fires per press.</summary>
    public float DrawSeconds { get; set; }

    /// <summary>The share of <see cref="Damage"/> and <see cref="Range"/> a shot has without any draw (a tap), 0..1;
    /// 0 = <see cref="DrawWeaponRules.DefaultMinFactor"/>. Only read together with <see cref="DrawSeconds"/>.</summary>
    public float DrawMinFactor { get; set; }

    /// <summary>#4917: the fire control may stay held and the weapon keeps shooting, one shot per
    /// <see cref="CooldownSeconds"/> (the Aquaris ring). False = one shot per press.</summary>
    public bool HoldToFire { get; set; }

    /// <summary>#4917: how many targets one shot may hit (the Aquaris triangle: 3). 1 = an ordinary weapon.</summary>
    public int MaxTargets { get; set; } = 1;

    /// <summary>#4917: how far this tool mines, in blocks (the Aquaris drill: 12). 0 = the normal reach of every tool.</summary>
    public float MineReach { get; set; }

    /// <summary>The look of this tool's action effect (#2152): the shot, the swing, the drill sparks, the scanner or
    /// gadget pulse — the <c>"fx"</c> object in <c>data/items.json</c>. Cosmetic only; null = the client's heuristics
    /// by item key and tool kind.</summary>
    public FxDefinition? Fx { get; set; }
}

/// <summary>
/// Vehicle properties of a deployable vehicle item (the <c>"vehicle"</c> block in <c>data/items.json</c>, #1215):
/// the hover speeder and the boat are two <see cref="Kind"/>s of one system. The server reads kind / medium / fuel
/// (where it may deploy, whether driving drains a cell), the client reads the speeds for its arcade drive model.
/// </summary>
public sealed class VehicleProperties
{
    /// <summary>"speeder" (hovers over ground) or "boat" (floats on water); #4504: any other kind is a hover vehicle whose
    /// kind is its own item's key (the Guardian speeder) — it keeps its own look and returns that item when packed up.</summary>
    public string Kind { get; set; } = "speeder";

    /// <summary>Where it can be deployed and driven: "ground" or "water". Lava is never a medium.</summary>
    public string Medium { get; set; } = "ground";

    /// <summary>Cruise speed in blocks/s (client drive model).</summary>
    public float MaxSpeed { get; set; } = 13f;

    /// <summary>Boost speed in blocks/s (client drive model).</summary>
    public float BoostSpeed { get; set; } = 20f;

    /// <summary>Seats (1 today; reserved for a later two-seater).</summary>
    public int Seats { get; set; } = 1;

    /// <summary>Whether driving drains an onboard energy cell (the speeder) or is free (the boat).</summary>
    public bool Fuel { get; set; } = true;

    /// <summary>A ground vehicle that hovers over WATER too (#2535, the speeder): the water surface counts as ground for
    /// its hover height, there is no shore stop, and the server does not set it back onto dry land. Lava, oil and gas stay
    /// a stop whatever this says (<see cref="IsHoverHazard"/>), and deploying it still needs dry land. Off by default (a ground vehicle stops at the
    /// shore, #1660); meaningless for a water vehicle.</summary>
    public bool HoverOverWater { get; set; }

    /// <summary>#4504: the hull's structural integrity at full repair (the speeder and the boat: 120).</summary>
    public float Hull { get; set; } = DefaultHull;

    /// <summary>The hull of a vehicle whose data names none.</summary>
    public const float DefaultHull = 120f;

    /// <summary>#4504: the vehicle's own weapon (the Guardian speeder's laser), null = unarmed. Read: <c>damage</c>,
    /// <c>range</c>, <c>cooldownSeconds</c>, <c>energyPerUse</c> (paid from the vehicle's cell, not the suit) and <c>fx</c>
    /// (the tracer colour). It never damages blocks and never sets fire, whatever it says.</summary>
    public ToolProperties? Weapon { get; set; }

    /// <summary>The one fluid a ground vehicle may hover over (#2535), and only with <see cref="HoverOverWater"/>.</summary>
    public const string HoverWaterKey = "water";

    /// <summary>A fluid NO hover vehicle may cross (#2535): lava and every still liquid by block data — oil, and a gas
    /// giant's gas sea (<c>gas</c>, <c>gas_dense</c>). Water is the only fluid <see cref="HoverOverWater"/> lifts the stop
    /// for. The server's hull probe and the client's shore stop both ask this, so the two sets cannot drift.</summary>
    public static bool IsHoverHazard(BlockDefinition? block)
        => block != null && block.Key != HoverWaterKey && (block.Key == "lava" || block.Liquid);
}

/// <summary>
/// Data-driven definition of an item (material, block-in-hand, tool, consumable, component),
/// loaded from <c>data/items.json</c>.
/// </summary>
public sealed class ItemDefinition
{
    /// <summary>Unique string key, e.g. "iron_ingot", "titanium_drill".</summary>
    public string Key { get; set; } = string.Empty;

    public string NameKey { get; set; } = string.Empty;
    public string DescriptionKey { get; set; } = string.Empty;

    public ItemCategory Category { get; set; } = ItemCategory.Material;

    /// <summary>#3643: the civilization this item belongs to (<see cref="CivilizationDefinition"/>), empty = none (a tag).</summary>
    public string Civilization { get; set; } = string.Empty;

    /// <summary>Crafting-menu tab override (#1273): <c>"machines"</c> lists the item under Machines instead
    /// of Blocks. Deliberately its own field — <c>BlockDefinition.Category == "machine"</c> already doubles
    /// as the airtightness and settler-machine-count rule and contains bed/campfire, so the UI taxonomy
    /// must not ride on it. Null = the tab follows the item category as before.</summary>
    public string? CraftTab { get; set; }

    /// <summary>Stack size used when <c>data/items.json</c> omits <see cref="MaxStack"/> (and by the few
    /// call sites that have to guess for an item the registry doesn't know).</summary>
    public const int DefaultMaxStack = 1024;

    /// <summary>Maximum stack size in a single inventory slot.</summary>
    public int MaxStack { get; set; } = DefaultMaxStack;

    /// <summary>If this item places a block, the block key it places (else null/empty).</summary>
    public string? PlacesBlock { get; set; }

    /// <summary>#4001: the flora blocks a mixed seed plants, one per cell (the flower seeds: the meadow flowers). The server
    /// picks the block by the cell among those that root on the ground there, so a bed comes out mixed and the same cell
    /// always gives the same flower; <see cref="PlacesBlock"/> stays the item's face (icon, preview) and is one of them.
    /// Null for every other item.</summary>
    public List<string>? PlacesAnyOf { get; set; }

    /// <summary>#4012: the one flora block a DYED copy of this seed plants (the flower seeds: the sun blossom), so a picture
    /// sown from dyed seeds reads evenly. Setting it makes the seed take the always-available Dye action — the colour only,
    /// no glow, no design, no form (<see cref="Content.GameContent.IsDyeable"/>); the planted flower wears the colour on
    /// its blossom and gives the dyed seed back when picked. Null for every other item.</summary>
    public string? DyedPlaces { get; set; }

    /// <summary>#2958: the item group this item belongs to (<c>logs</c>: every wood log, <c>leaves</c>: every leaf kind),
    /// or empty. A recipe ingredient that names the group (<see cref="ItemAmount.Group"/>) takes any member.</summary>
    public string Group { get; set; } = string.Empty;

    /// <summary>Tool properties when <see cref="Category"/> is <see cref="ItemCategory.Tool"/>.</summary>
    public ToolProperties? Tool { get; set; }

    /// <summary>Vehicle properties when this gadget deploys a vehicle (speeder / boat, #1215); null otherwise.</summary>
    public VehicleProperties? Vehicle { get; set; }

    /// <summary>#4504: the blueprint this item teaches (a found plan, e.g. the Guardian speeder plan), empty = none. Taking
    /// the item out of a world chest teaches it to the taker once (the plan stays in the backpack); using it (a
    /// <see cref="ItemCategory.Consumable"/>) teaches whoever does not know the blueprint yet and is used up.</summary>
    public string TeachesBlueprint { get; set; } = string.Empty;

    /// <summary>
    /// Health change when this item is consumed (<see cref="ItemCategory.Consumable"/> only):
    /// positive = food/medicine that heals, negative = poison that harms. 0 = not eat-consumable.
    /// </summary>
    public float ConsumeHealth { get; set; }

    /// <summary>Hunger restored when this item is eaten (food); 0 = doesn't satiate. The HUD calls the bar it fills
    /// "Food" (#4186); the field keeps its name because saves, story packs and content packs read it.</summary>
    public float ConsumeHunger { get; set; }

    /// <summary>#4574: suit energy this item gives when it is used, up to what the suit holds; 0 = none. Unlike the two values
    /// above it does not need <see cref="ItemCategory.Consumable"/>: an energy cell stays the crafting part it is
    /// (<see cref="ConsumableRules.IsEnergyCell"/>).</summary>
    public float ConsumeEnergy { get; set; }

    /// <summary>#4187: this consumable is drunk, not eaten — the client plays the drinking sound for it and VEGA says
    /// "drink it". Nothing else differs: a drink fills the food bar like any food (<see cref="ConsumableRules"/>).</summary>
    public bool Drink { get; set; }

    /// <summary>#4188: the status effect eating or drinking this item starts — a warm drink's cold ward, an iced one's
    /// heat ward — or <see cref="Bio.BioEffect.None"/>. It is an ordinary status effect (three at once, the same kind never
    /// stacks, a stronger running one wins); when it cannot start the item still feeds. Needs
    /// <see cref="ConsumeEffectLevel"/> and <see cref="ConsumeEffectSeconds"/>.</summary>
    public Bio.BioEffect ConsumeEffect { get; set; }

    /// <summary>The level (1..<see cref="Bio.BioRules.MaxLevel"/>) of <see cref="ConsumeEffect"/>.</summary>
    public int ConsumeEffectLevel { get; set; }

    /// <summary>How long <see cref="ConsumeEffect"/> lasts, in seconds.</summary>
    public float ConsumeEffectSeconds { get; set; }

    // --- Equipment effects (applied while the item is carried) ---

    /// <summary>Armor: 0..1 fraction of incoming physical damage this piece blocks (summed, capped).</summary>
    public float ArmorResistance { get; set; }

    /// <summary>Extra maximum suit oxygen this item grants (e.g. a bigger tank).</summary>
    public float OxygenBonus { get; set; }

    /// <summary>Thermal insulation 0..1: fraction of heat/cold/vacuum suit stress this gear absorbs
    /// (issue #669). Like the oxygen tanks only the BEST carried piece counts — tiers, no stacking.</summary>
    public float ThermalInsulation { get; set; }

    /// <summary>Corrosion resistance 0..1 (#2026): the fraction of a toxic world's corrosive-air damage this gear keeps
    /// out. Carried by the suit liners; like the insulation only the BEST carried piece counts.</summary>
    public float CorrosionResistance { get; set; }

    /// <summary>Scanner: multiplies knowledge gained from a first scan (1 = no bonus).</summary>
    public float ScanKnowledgeMultiplier { get; set; } = 1f;

    /// <summary>The suit slot this gear is worn in (#2110): "head", "chest", "legs", "feet", "back", "tank", "liner" or
    /// "module" (any of the four module slots, #2293). Null = not wearable. Since #2110 gear works only while WORN there,
    /// never while it merely rides in the backpack.</summary>
    public string? EquipSlot { get; set; }

    /// <summary>Fall protection 0..1 (#2110, the boots): the fraction of a hard landing's excess speed the worn gear
    /// absorbs before the fall damage is computed (summed, capped).</summary>
    public float FallProtection { get; set; }

    /// <summary>Climbing grip 0..1 (#2192, the climbing gloves and claws): the share of a wall climber's grip drain the
    /// worn gear takes away. Only the best worn piece counts (tiers, no stacking).</summary>
    public float ClimbGrip { get; set; }

    /// <summary>Whether the worn gear holds on icy walls and makes slippery ones grip like any other (#2192, the climbing
    /// claws).</summary>
    public bool ClimbIce { get; set; }

    /// <summary>Jump boost (#2295, the spring boots): how much higher the wearer jumps — 0.6 = about 60 % higher, 0 = no
    /// boost. Only the best worn piece counts. The jump itself is the client's (on-foot movement); the shared formula
    /// keeps the number in one place.</summary>
    public float JumpBoost { get; set; }

    /// <summary>Extra maximum suit energy (#2297, the suit battery) on top of the suit's own 100. Like the oxygen tanks
    /// only the best worn piece counts — tiers, no stacking.</summary>
    public float SuitEnergyBonus { get; set; }

    /// <summary>Trader discount 0..1 (#3292, the flower set): the share of what the wearer pays at a counter that the worn
    /// piece takes off. The worn pieces add up under <see cref="State.SuitEquipment.MaxTraderDiscount"/>; allies near the
    /// wearer trade with it too (the best one counts, never several). Applied to a price by <see cref="MarketMath"/>.</summary>
    public float TraderDiscount { get; set; }

    /// <summary>#3291, the robber disguise: a piece robbers take for one of their own. Only the full disguise counts — a
    /// flagged head piece AND a flagged chest piece worn together (<see cref="State.SuitEquipment.BanditDisguised"/>).</summary>
    public bool BanditDisguise { get; set; }

    /// <summary>#3337, the Ressaw diving suit: a piece of the four-part suit (head, chest, legs, feet). Only the full suit
    /// counts — all four flagged pieces worn together keep Ressaw from hurting the wearer and let them breathe with the
    /// head in Ressaw (<see cref="State.SuitEquipment.RessawSuitComplete"/>).</summary>
    public bool RessawSuit { get; set; }

    /// <summary>#4446, the DISTRU protective suit: a piece of the four-part suit (head, chest, legs, feet). Only the full suit
    /// counts — all four flagged pieces worn together filter the air of a world whose air is toxic: the oxygen does not run
    /// down there and the corrosive air does nothing (<see cref="State.SuitEquipment.DistruSuitComplete"/>).</summary>
    public bool DistruSuit { get; set; }

    /// <summary>#4917, the Aquaris stone armour: a piece of the four-part armour (head, chest, legs, feet).</summary>
    public bool AquarisSuit { get; set; }

    /// <summary>#4917: worn stones that give light all round the wearer and have no beam (the Aquaris light stones). Others see
    /// them by <see cref="State.GearLook.LightStonesLit"/>.</summary>
    public bool LightStones { get; set; }

    /// <summary>#4917: worn, this gear has a rocket that lifts the wearer while Jump is held (the jetpack). Ask the worn gear
    /// with <see cref="State.SuitEquipment.WearsThrust"/>.</summary>
    public bool Thrust { get; set; }

    /// <summary>#4917: worn, this gear has a wing that opens in a fall (the glider). Ask the worn gear with
    /// <see cref="State.SuitEquipment.WearsWing"/>.</summary>
    public bool Wing { get; set; }

    /// <summary>#4917: what grav boots do to a jump and a landing (<see cref="GravBootsProperties"/>). Null = no grav boots.</summary>
    public GravBootsProperties? GravBoots { get; set; }

    /// <summary>#3339, the Ressaw lamp: while a worn piece with this flag is switched on (the suit lamp toggle), the server
    /// keeps the wearer's night sight running (<c>BioEffect.NightSight</c>) — the world around looks like day.</summary>
    public bool NightSight { get; set; }

    /// <summary>#4532, bionics and cyberware: what the part improves while it is installed in its body place
    /// (<see cref="EquipSlot"/> names one of the six). Null = not a body part.</summary>
    public BodyPartDefinition? Body { get; set; }

    /// <summary>What this material <i>is</i>, wherever it was mined (#2205): trait name → level 1..3, e.g.
    /// <c>{ "conductive": 3, "heavy": 1 }</c> (<see cref="Bio.MatTrait"/>). The bio lab reads it for stabilisers and for
    /// changing tools and gear; a deposit's origin only moves these levels by one. Null = no lab traits.</summary>
    public Dictionary<string, int>? LabTraits { get; set; }

    /// <summary>The form this item makes as a carrier in the bio lab's mixer (#2204): "injector", "gel", "bar",
    /// "capsule" or "coating" (<see cref="Bio.BioForm"/>). Null = not a carrier.</summary>
    public string? LabCarrier { get; set; }

    /// <summary>What the item looks like in the hand (#1962): the boxes of its model. Null = the model every item
    /// of its kind has (a basic drill, a plain gun …). Data, so a content pack can give a new tool its own look
    /// and so a player's own tool looks (#1963) and the official ones are the same kind of thing.</summary>
    public List<HeldModelPart>? HeldModel { get; set; }

    /// <summary>How the item is held (#2278): <see cref="HeldGrips.Gloves"/> = worn on BOTH hands — the first-person view
    /// shows two hands, <see cref="HeldModel"/> describes the RIGHT glove and the left one is its mirror image. #2777: one
    /// of the one-handed grips (<see cref="HeldGrips.Fist"/>, <see cref="HeldGrips.Palm"/>, <see cref="HeldGrips.Pinch"/>,
    /// <see cref="HeldGrips.Stem"/>) picks how the first-person suit hand holds it. Null = the grip of the item's kind (a tool
    /// in the fist, a block on the palm …). Cosmetic only; the server never reads it.</summary>
    public string? HeldGrip { get; set; }

    /// <summary>How the item rests in the hand when its kind alone does not say it (#4113):
    /// <see cref="HeldStanceKeys.Upright"/> = a sword, which stands up in the fist instead of the 34° every other melee
    /// blade (machete, knife, club, spear) is tipped up by. A sword cannot be told from its model — the machete has a guard
    /// too and the spear is longer — so the data says it. Null = the stance of the item's kind. Cosmetic only; the server
    /// never reads it.</summary>
    public string? HeldStance { get; set; }

    /// <summary>#4917: the item is no thing in the hand but a group of stones that float beside or before the player
    /// (<see cref="HeldFloatProperties"/>); for worn light stones, round the player. Null = the item has an ordinary look.
    /// Cosmetic only; the server never reads it.</summary>
    public HeldFloatProperties? HeldFloat { get; set; }
}

/// <summary>The values <see cref="ItemDefinition.HeldStance"/> may take (#4113).</summary>
public static class HeldStanceKeys
{
    /// <summary>A sword: held standing up, in first and in third person.</summary>
    public const string Upright = "upright";

    /// <summary>A bow (#4184): the stave stands upright in the outstretched fist, its string toward the player, and the
    /// other hand draws the string. A weapon with this stance is held as a bow, not as a gun.</summary>
    public const string Bow = "bow";

    /// <summary>A rifle (#4920): a gun held with both hands. The word is also what makes a weapon a rifle
    /// (<see cref="RifleRules.IsRifle"/>).</summary>
    public const string Rifle = "rifle";

    /// <summary>True for a value the client knows (null — "the kind's stance" — included).</summary>
    public static bool IsKnown(string? stance) => stance is null or Upright or Bow or Rifle;
}

/// <summary>The values <see cref="ItemDefinition.HeldGrip"/> may take (#2278, #2777).</summary>
public static class HeldGrips
{
    /// <summary>A pair of gloves worn on both hands (the shock and energy gloves).</summary>
    public const string Gloves = "gloves";

    /// <summary>#2777: the fist closes round the model's handle (tools, weapons, the scanner, gadgets).</summary>
    public const string Fist = "fist";

    /// <summary>#2777: the item rests on the open hand, the thumb at its side (blocks, vehicles).</summary>
    public const string Palm = "palm";

    /// <summary>#2777: the hand holds the item by its lower edge (an item's extruded icon: materials, food …).</summary>
    public const string Pinch = "pinch";

    /// <summary>#2777: the fist closes round the foot of a plant, a sapling or a torch.</summary>
    public const string Stem = "stem";

    /// <summary>True when <paramref name="def"/> is held on both hands.</summary>
    public static bool IsGloves(ItemDefinition? def) => def?.HeldGrip == Gloves;

    /// <summary>True for a value the client knows (null — "the kind's grip" — included).</summary>
    public static bool IsKnown(string? grip) => grip is null or Gloves or Fist or Palm or Pinch or Stem;
}

/// <summary>
/// The materials a box of a held model can be made of (#2836) — the <c>"m"</c> of a <see cref="HeldModelPart"/>. Each one
/// is a surface texture the client multiplies over the box's colour (<see cref="TextureKey"/>: <c>held_metal</c> …), so a
/// light, mostly grey tile per material is enough and the colours stay the model's own. Cosmetic only: the server never
/// reads them.
/// </summary>
public static class HeldMaterials
{
    public const string Metal = "metal";
    public const string DarkMetal = "darkmetal";
    public const string Wood = "wood";
    public const string Plastic = "plastic";
    public const string Rubber = "rubber";
    public const string Glass = "glass";
    public const string Energy = "energy";
    public const string Crystal = "crystal";
    public const string Leather = "leather";
    public const string Stone = "stone";
    public const string Bone = "bone";
    public const string Carbon = "carbon";

    /// <summary>Prefix of a material's texture key.</summary>
    public const string TexturePrefix = "held_";

    /// <summary>Every material, in the texture editor's order.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        Metal, DarkMetal, Wood, Plastic, Rubber, Glass, Energy, Crystal, Leather, Stone, Bone, Carbon,
    };

    /// <summary>True for a material the client has a texture slot for.</summary>
    public static bool IsKnown(string? material)
    {
        if (material is null)
        {
            return false;
        }

        foreach (string m in All)
        {
            if (m == material)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The texture key of <paramref name="material"/>: <c>held_&lt;material&gt;</c>.</summary>
    public static string TextureKey(string material) => TexturePrefix + material;
}

/// <summary>One box of a held model, in the holder's frame (metres, the tool points along +Z).</summary>
public sealed class HeldModelPart
{
    /// <summary>Most boxes a held model may have — official or player-made.</summary>
    public const int MaxParts = 32;

    /// <summary>Centre of the box: x, y, z.</summary>
    public float[] P { get; set; } = System.Array.Empty<float>();

    /// <summary>Size of the box: width, height, depth.</summary>
    public float[] S { get; set; } = System.Array.Empty<float>();

    /// <summary>Colour as <c>#rrggbb</c>, or <c>tint</c> for the colour of the item's kind.</summary>
    public string C { get; set; } = "tint";

    /// <summary>True when the box glows (an energy coil, a plasma blade).</summary>
    public bool G { get; set; }

    /// <summary>What the box is made of (#2836): one of <see cref="HeldMaterials.All"/> (<c>"wood"</c>, <c>"metal"</c> …) —
    /// the surface texture the client lays over its colour. Null (or a name the client does not know) = the client
    /// guesses it from the colour and the glow. Cosmetic only; a part with an unknown material is still drawn.</summary>
    public string? M { get; set; }

    /// <summary>The <see cref="F"/> of a part that stays a plain box.</summary>
    public const string FormBox = "box";

    /// <summary>The <see cref="F"/> of a part with flattened (45°) long edges: a bar along its longest side, or a plate
    /// cut about its thinnest side.</summary>
    public const string FormChamfer = "chamfer";

    /// <summary>The <see cref="F"/> of a part drawn as a cone narrowing along its longest side (a drill's bit).</summary>
    public const string FormCone = "cone";

    /// <summary>The <see cref="F"/> of a part narrowing evenly to 60 % along its longest side, its long edges flattened like
    /// <see cref="FormChamfer"/>'s: a barrel, a handle, a nose.</summary>
    public const string FormTaper = "taper";

    /// <summary>The <see cref="F"/> of a part narrowing to an edge: a blade, a point, a ramp.</summary>
    public const string FormWedge = "wedge";

    /// <summary>The <see cref="F"/> of a part whose twelve edges are all cut flat where a box's are rounded: a housing, a
    /// body.</summary>
    public const string FormSoft = "soft";

    /// <summary>The <see cref="F"/> of a drill's bit with a thread wound round it, in one part.</summary>
    public const string FormHelix = "helix";

    /// <summary>The form the client draws the box as (#3934): <see cref="FormBox"/>, <see cref="FormChamfer"/>,
    /// <see cref="FormCone"/>, <see cref="FormTaper"/>, <see cref="FormWedge"/>, <see cref="FormSoft"/> or
    /// <see cref="FormHelix"/>. The ones with a direction may name it: <c>"taper-z"</c> narrows toward −z,
    /// <c>"wedge+z:y"</c> narrows toward +z by closing its height (the client's <c>HeldFormWord</c> has the whole rule).
    /// Null (or a word the client does not know) = the client decides from the box's proportions
    /// for an official model, and keeps the box for a player's own look. Cosmetic only: the part keeps its box for
    /// everything else, and a part with an unknown form is still drawn.</summary>
    public string? F { get; set; }

    /// <summary>A part the game can draw: three finite numbers each, a sane size, a colour it can read.</summary>
    public bool IsValid()
    {
        if (P is not { Length: 3 } || S is not { Length: 3 })
        {
            return false;
        }

        for (int i = 0; i < 3; i++)
        {
            if (float.IsNaN(P[i]) || float.IsInfinity(P[i]) || System.Math.Abs(P[i]) > 2f
                || float.IsNaN(S[i]) || S[i] <= 0f || S[i] > 2f)
            {
                return false;
            }
        }

        return C == "tint" || TryParseColor(C, out _, out _, out _);
    }

    /// <summary>Reads <c>#rrggbb</c> into 0..1 channels.</summary>
    public static bool TryParseColor(string? hex, out float r, out float g, out float b)
    {
        r = g = b = 0f;
        if (hex is not { Length: 7 } || hex[0] != '#'
            || !int.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int rgb))
        {
            return false;
        }

        r = ((rgb >> 16) & 0xFF) / 255f;
        g = ((rgb >> 8) & 0xFF) / 255f;
        b = (rgb & 0xFF) / 255f;
        return true;
    }
}
