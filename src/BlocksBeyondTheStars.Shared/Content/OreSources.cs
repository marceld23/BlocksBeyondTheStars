// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The ways to get an item apart from the worlds whose ground holds it (<see cref="ItemSource.Worlds"/>).</summary>
[Flags]
public enum SourceKinds
{
    None = 0,
    Digging = 1 << 0,
    Water = 1 << 1,
    Plants = 1 << 2,
    Animals = 1 << 3,
    Hives = 1 << 4,
    Machines = 1 << 5,
    Robbers = 1 << 6,
    Ruins = 1 << 7,
    Wrecks = 1 << 8,
    Chests = 1 << 9,
    Traders = 1 << 10,
    Gifts = 1 << 11,

    /// <summary>The rocks that drift in space, shot apart by the ship (<see cref="AsteroidRocks"/>).</summary>
    SpaceRocks = 1 << 12,

    /// <summary>The data caches buried in the rock of most worlds.</summary>
    DataCaches = 1 << 13,

    /// <summary>#4865: the trade console aboard the player's own ship — always at hand, so a player who is short of an ore
    /// reads that before "traders".</summary>
    ShipConsole = 1 << 14,
}

/// <summary>One planet type whose ground holds an item: from which depth on, and how much of it.</summary>
public sealed class WorldSource
{
    public WorldSource(PlanetType planet, BlockDefinition block, int fromDepth, double richness, int minGeneration)
    {
        Planet = planet;
        Block = block;
        FromDepth = fromDepth;
        Richness = richness;
        MinGeneration = Math.Max(minGeneration, planet.MinTerrainGeneration);
    }

    public PlanetType Planet { get; }

    /// <summary>The block that holds it there — it says which tool breaks it.</summary>
    public BlockDefinition Block { get; }

    /// <summary>Blocks below the surface where it begins; 0 = the surface itself.</summary>
    public int FromDepth { get; }

    /// <summary>The vein's rarity value (higher = more), 1 for a block the ground is made of.</summary>
    public double Richness { get; }

    /// <summary>The first terrain generation that has it.</summary>
    public int MinGeneration { get; }
}

/// <summary>Where one item comes from.</summary>
public sealed class ItemSource
{
    internal static readonly ItemSource Nothing = new(new List<WorldSource>(), SourceKinds.None, false, null, new List<BlockDefinition>());

    internal ItemSource(IReadOnlyList<WorldSource> worlds, SourceKinds kinds, bool fromVein, BlockDefinition? liquid,
        IReadOnlyList<BlockDefinition> plants)
    {
        Plants = plants;
        Liquid = liquid;
        Worlds = worlds;
        Kinds = kinds;
        FromVein = fromVein;
    }

    /// <summary>Every planet type whose ground holds it, the best first: ordinary types before exotic ones, then the richest,
    /// then the shallowest. Special worlds are in it too, so a player standing on one still reads "here"; a line that names
    /// worlds asks <see cref="OreSources.IsSpecial"/> first.</summary>
    public IReadOnlyList<WorldSource> Worlds { get; }

    public SourceKinds Kinds { get; }

    /// <summary>It comes out of an ore vein somewhere.</summary>
    public bool FromVein { get; }

    /// <summary>The liquid block it is pumped from (<see cref="MiningRules.IsPumpable"/>): digging does not get it out.</summary>
    public BlockDefinition? Liquid { get; }

    /// <summary>Every plant block that drops it: wild plants, crops, leaves and logs.</summary>
    public IReadOnlyList<BlockDefinition> Plants { get; }

    public bool IsEmpty => Worlds.Count == 0 && Kinds == SourceKinds.None;
}

/// <summary>
/// #4845 "Where to find it": what the world gives an item for — the counterpart of <see cref="ItemUses"/>. Read from the
/// content (the planet types' veins and ground, plants, enemy loot, loot tables, salvage, the market), so new content shows
/// up by itself; <see cref="FromRules"/> holds only the few items a rule in the code gives.
/// </summary>
public sealed class OreSources
{
    /// <summary>The depth oil pockets begin at, as the Codex tells it.</summary>
    public const int OilFromDepth = 40;

    /// <summary>The first terrain generation whose dry volcanic worlds have obsidian fields.</summary>
    public const int ObsidianGeneration = 3;

    /// <summary>Found in nature, but just as quickly made from the first day on, by hand or at a campfire: water from snow or
    /// ice, salt from water. A row that calls them "raw" sends a beginner to another world. Named one by one: a general rule
    /// would take stone and plant fibre along, which a recipe can make too.</summary>
    private static readonly HashSet<string> MadeFromTheStart = new(StringComparer.Ordinal) { "water", "salt" };

    /// <summary>What no data file says: the world generator or a server rule puts these into the world.</summary>
    private static readonly Dictionary<string, SourceKinds> FromRules = new(StringComparer.Ordinal)
    {
        ["water"] = SourceKinds.Water,
        ["creature_meat"] = SourceKinds.Animals,
        ["toxic_meat"] = SourceKinds.Animals,
        ["toxic_gland"] = SourceKinds.Animals,
        ["honey"] = SourceKinds.Hives,
        ["robot_core"] = SourceKinds.Machines,
        ["guardian_giant_core"] = SourceKinds.Machines,
        ["guardian_plasma_rusted"] = SourceKinds.Gifts,
        ["rune_stone"] = SourceKinds.Ruins,
        ["ancient_brick"] = SourceKinds.Ruins,
        ["ressaw"] = SourceKinds.Ruins,
        ["ressaw_crystal"] = SourceKinds.Ruins,
        ["gt_fluid"] = SourceKinds.Ruins,
        ["alien_slime"] = SourceKinds.Wrecks,
    };

    private const SourceKinds InNature = SourceKinds.Digging | SourceKinds.Water | SourceKinds.Plants | SourceKinds.Animals | SourceKinds.Hives;

    private const string ToxicPrefix = "toxic_";
    private const string LogGroup = "logs";
    private const string OilBlock = "oil";
    private const string ObsidianBlock = "obsidian";
    private const string DataCacheBlock = "data_cache";

    private readonly Dictionary<string, List<WorldSource>> _worlds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SourceKinds> _kinds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _veins = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BlockDefinition> _liquids = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<BlockDefinition>> _plants = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemSource> _items = new(StringComparer.Ordinal);

    private OreSources(GameContent content)
    {
        AddWorlds(content);
        AddBlocks(content);
        AddLoot(content);
        AddTrade(content);
        foreach (var rule in FromRules)
        {
            Add(rule.Key, rule.Value);
        }

        AddToxicTwins(content);
        foreach (string item in _worlds.Keys.Concat(_kinds.Keys).Distinct().ToList())
        {
            _items[item] = new ItemSource(
                _worlds.TryGetValue(item, out var worlds) ? Sorted(worlds) : new List<WorldSource>(),
                _kinds.TryGetValue(item, out var kinds) ? kinds : SourceKinds.None,
                _veins.Contains(item),
                _liquids.TryGetValue(item, out var liquid) ? liquid : null,
                _plants.TryGetValue(item, out var plants) ? plants : new List<BlockDefinition>());
        }
    }

    /// <summary>Reads the sources out of <paramref name="content"/>; ask <see cref="GameContent.Sources"/>, which keeps them.</summary>
    internal static OreSources Build(GameContent content) => new(content);

    /// <summary>The sources of <paramref name="itemKey"/> (its base key — a dyed or tuned item counts as its plain one); an
    /// empty source, never null, for an item that is only made.</summary>
    public ItemSource Of(string? itemKey)
        => _items.TryGetValue(ItemKey.Base(itemKey ?? string.Empty), out var source) ? source : ItemSource.Nothing;

    /// <summary>Whether a player finds the item in nature — in a vein, in the ground, in water, on a plant, from an animal or a beehive. Such an
    /// ingredient reads "raw resource" even when a late converter recipe can make it too: nine ores said "craftable". Not so
    /// what is <see cref="IsAlsoMade"/>.</summary>
    public bool IsRaw(string? itemKey)
    {
        if (IsAlsoMade(itemKey))
        {
            return false;
        }

        var source = Of(itemKey);
        return source.Worlds.Count > 0 || (source.Kinds & InNature) != 0;
    }

    /// <summary>Water and salt: found in nature and made at once from other things. Such an ingredient reads "craftable" and
    /// shows both what it is made of and where it is found.</summary>
    public bool IsAlsoMade(string? itemKey) => MadeFromTheStart.Contains(ItemKey.Base(itemKey ?? string.Empty));

    /// <summary>A world a source line never names: one of a kind, or only reached by its own way (weight 0).</summary>
    public static bool IsSpecial(PlanetType planet)
        => planet.SpawnWeight <= 0 || planet.OncePerGalaxy || !string.IsNullOrEmpty(planet.FixedName)
           || !string.IsNullOrEmpty(planet.CityWorld);

    /// <summary>Whether a type holds oil pockets (the world generator's rule: old life, solid ground).</summary>
    public static bool HoldsOil(PlanetType planet) => planet.HasLife && !planet.Cratered && !planet.IsGasWorld;

    /// <summary>Whether a world of the type has them in a save of terrain <paramref name="generation"/>: older ones got none.</summary>
    public static bool HoldsOil(PlanetType planet, int generation) => generation >= WorldDescription.OilGeneration && HoldsOil(planet);

    /// <summary>Whether a type has fields of obsidian on its ground: dry volcanic country with air. The world generator asks
    /// this too (from <see cref="ObsidianGeneration"/> on).</summary>
    public static bool HoldsObsidian(PlanetType planet)
        => !planet.Void && !planet.Cratered && !planet.FloatingIslands
           && !string.Equals(planet.Atmosphere, "none", StringComparison.OrdinalIgnoreCase)
           && planet.HasTag(TerrainTag.Volcanic) && planet.WaterAbundance is <= 0.3;

    /// <summary>The veins a world of <paramref name="planet"/> grows in terrain <paramref name="generation"/>, the shallowest first.</summary>
    public static List<OreVein> VeinsOf(PlanetType planet, int generation)
        => (planet.Ores ?? new List<OreVein>()).Where(v => v.GrowsAt(generation)).OrderBy(v => v.MinDepth).ToList();

    private void Add(string? item, SourceKinds kind)
    {
        if (!string.IsNullOrEmpty(item))
        {
            _kinds[item!] = (_kinds.TryGetValue(item!, out var had) ? had : SourceKinds.None) | kind;
        }
    }

    private void AddWorlds(GameContent content)
    {
        foreach (var planet in content.Planets.Values.Where(p => !p.Void))
        {
            foreach (var vein in planet.Ores)
            {
                AddWorld(content, vein.Block, b => new WorldSource(planet, b, vein.MinDepth, vein.Rarity, vein.MinTerrainGeneration), vein: true);
            }

            foreach (string block in new[] { planet.SurfaceBlock, planet.SubSurfaceBlock, planet.DeadTreeBlock }
                         .Concat(planet.Biomes.SelectMany(b => new[] { b.SurfaceBlock, b.SubSurfaceBlock })))
            {
                AddWorld(content, block, b => new WorldSource(planet, b, 0, 1.0, 0), vein: false);
            }

            AddWorld(content, planet.DeepBlock, b => new WorldSource(planet, b, planet.SurfaceDepth, 1.0, 0), vein: false);
            if (HoldsOil(planet))
            {
                AddWorld(content, OilBlock, b => new WorldSource(planet, b, OilFromDepth, 0.0, WorldDescription.OilGeneration), vein: false);
            }

            if (HoldsObsidian(planet))
            {
                AddWorld(content, ObsidianBlock, b => new WorldSource(planet, b, 0, 0.0, ObsidianGeneration), vein: false);
            }
        }
    }

    /// <summary>Files a planet under everything <paramref name="blockKey"/> drops; a type with two layers of it keeps the
    /// shallower one.</summary>
    private void AddWorld(GameContent content, string blockKey, Func<BlockDefinition, WorldSource> at, bool vein)
    {
        if (content.GetBlock(blockKey) is not { } block)
        {
            return;
        }

        var source = at(block);
        foreach (string item in block.Drops.Select(d => d.Item))
        {
            if (vein)
            {
                _veins.Add(item);
            }

            if (!_worlds.TryGetValue(item, out var list))
            {
                _worlds[item] = list = new List<WorldSource>();
            }

            int same = list.FindIndex(w => w.Planet == source.Planet);
            if (same < 0)
            {
                list.Add(source);
            }
            else if (source.MinGeneration <= list[same].MinGeneration && source.FromDepth < list[same].FromDepth)
            {
                list[same] = source;
            }
        }
    }

    /// <summary>Plants and trees, data caches, and the ground no planet type names in its layers (tar pits, bones, deep slate).</summary>
    private void AddBlocks(GameContent content)
    {
        foreach (var block in content.Blocks.Values)
        {
            foreach (string item in block.Drops.Select(d => d.Item).Distinct())
            {
                if (MiningRules.IsPumpable(block))
                {
                    _liquids[item] = block;
                }

                if (block.Category == "flora" || content.ItemGroupOf(item) == LogGroup)
                {
                    Add(item, SourceKinds.Plants);
                    if (!_plants.TryGetValue(item, out var plants))
                    {
                        _plants[item] = plants = new List<BlockDefinition>();
                    }

                    plants.Add(block);
                }
                else if (block.Key == DataCacheBlock)
                {
                    Add(item, SourceKinds.DataCaches);
                }
                else if (block.Category == "terrain" && !_worlds.ContainsKey(item) && !FromRules.ContainsKey(item)
                         && content.CraftDepth(item) == 0)
                {
                    Add(item, SourceKinds.Digging);
                }
            }
        }
    }

    private void AddLoot(GameContent content)
    {
        foreach (var enemy in content.Enemies)
        {
            var kind = enemy.Key.StartsWith(EnemyCatalog.Bandit, StringComparison.Ordinal) ? SourceKinds.Robbers : SourceKinds.Machines;
            foreach (var tier in enemy.Tiers.Values)
            {
                foreach (string item in tier.Loot.Select(l => l.Item).Concat(tier.RareLoot.Select(l => l.Item)))
                {
                    Add(item, kind);
                }
            }
        }

        foreach (var entry in content.LootTables.Values.SelectMany(t => t.Rolls).SelectMany(r => r.Entries))
        {
            Add(entry.Item, SourceKinds.Chests);
        }

        var salvage = content.SpaceSalvage;
        foreach (string item in salvage.Themes.Values.SelectMany(t => t.FragmentLoot.Concat(t.CapsuleLoot)).Concat(salvage.CombatDebris.Loot)
                     .Select(r => r.Item).Concat(salvage.Wreck.Human.Concat(salvage.Wreck.Alien).Select(r => r.Item)))
        {
            Add(item, SourceKinds.Wrecks);
        }

        foreach (string item in AsteroidRocks.Families.SelectMany(f => AsteroidRocks.Loot(f.Family, AsteroidRocks.BigRadius)).Select(l => l.Item))
        {
            Add(item, SourceKinds.SpaceRocks);
        }

        foreach (var animal in content.AuthoredCreatures.Values)
        {
            Add(animal.Pen, SourceKinds.Animals);
        }
    }

    private void AddTrade(GameContent content)
    {
        foreach (var counter in content.Market.Counters)
        {
            var kind = counter.Key == MarketCounters.ConsoleTheme ? SourceKinds.ShipConsole : SourceKinds.Traders;
            foreach (var offer in counter.Value.Sells)
            {
                Add(offer.Item, kind);
            }
        }
    }

    /// <summary>A poisonous kind gives the <c>toxic_</c> twin of its fruit or honey, from the same kind of place.</summary>
    private void AddToxicTwins(GameContent content)
    {
        const SourceKinds living = SourceKinds.Plants | SourceKinds.Hives;
        foreach (string item in content.Items.Keys.Where(k => k.StartsWith(ToxicPrefix, StringComparison.Ordinal)))
        {
            if (_kinds.TryGetValue(item.Substring(ToxicPrefix.Length), out var plain) && (plain & living) != 0)
            {
                Add(item, plain & living);
            }
        }
    }

    private static List<WorldSource> Sorted(List<WorldSource> worlds)
        => worlds.OrderBy(w => w.Planet.Exotic ? 1 : 0)
            .ThenByDescending(w => w.Richness)
            .ThenBy(w => w.FromDepth)
            .ThenByDescending(w => w.Planet.SpawnWeight)
            .ThenBy(w => w.Planet.Key, StringComparer.Ordinal)
            .ToList();
}
