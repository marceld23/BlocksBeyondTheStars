// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>What a line of a <see cref="GuidedPlan"/> is.</summary>
public enum PathPartKind
{
    /// <summary>Found or bought: ore, plants, water that has to be pumped.</summary>
    Material,

    /// <summary>Made from other things on the way.</summary>
    Part,

    /// <summary>Made too, but behind a blueprint of its own: one line, not opened. The player usually has it already.</summary>
    Gear,

    /// <summary>What the plan is for.</summary>
    Target,
}

/// <summary>One line of a plan.</summary>
/// <param name="Key">The recipe key for something that is made (for a target: the recipe, module, ship or blueprint key);
/// the item key for a <see cref="PathPartKind.Material"/>.</param>
/// <param name="Item">The item key; for a module, a ship or a blueprint the same as <paramref name="Key"/>.</param>
/// <param name="Group">The item group that counts too (any log); empty for exactly this item.</param>
/// <param name="Need">How many the plan needs in all.</param>
/// <param name="Have">How many of them the player has, at most <paramref name="Need"/>.</param>
public sealed record PathPart(string Key, string Item, string Group, int Need, int Have, PathPartKind Kind)
{
    public int Missing => Need - Have;
}

/// <summary>What a target is made of.</summary>
/// <param name="Parts">Everything that has to be made, in making order, the target last. Empty for a target without parts
/// or an unknown one.</param>
/// <param name="Materials">What has to be found or bought for it.</param>
/// <param name="Stations">The stations the missing parts need beyond the hand and the workshop every start ship has.</param>
public sealed record GuidedPlan(IReadOnlyList<PathPart> Parts, IReadOnlyList<PathPart> Materials, IReadOnlyList<CraftingStation> Stations)
{
    public static readonly GuidedPlan Empty = new(Array.Empty<PathPart>(), Array.Empty<PathPart>(), Array.Empty<CraftingStation>());

    public PathPart? Target => Parts.Count > 0 ? Parts[Parts.Count - 1] : null;
}

/// <summary>
/// #4867: works out what a target of the guided path is made of, down to what is dug up. Pure, and the same on the server
/// (VEGA's tips, the next goal) and in the client (the menu pages, the pinned card). Reached by
/// <see cref="GameContent.PathPlanner"/>.
/// </summary>
public sealed class GuidedPathPlanner
{
    private readonly GameContent _content;
    private readonly Dictionary<string, List<RecipeDefinition>> _byOutput = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ItemDefinition>> _byBlueprint = new(StringComparer.Ordinal);

    internal GuidedPathPlanner(GameContent content)
    {
        _content = content;
        foreach (var recipe in content.Recipes.Values.Where(r => r.Inputs.Count > 0))
        {
            foreach (var output in recipe.Outputs)
            {
                if (!_byOutput.TryGetValue(output.Item, out var list))
                {
                    _byOutput[output.Item] = list = new List<RecipeDefinition>();
                }

                list.Add(recipe);
            }
        }

        foreach (var recipe in content.Recipes.Values.Where(r => !string.IsNullOrEmpty(r.RequiredBlueprint)))
        {
            if (!_byBlueprint.TryGetValue(recipe.RequiredBlueprint!, out var built))
            {
                _byBlueprint[recipe.RequiredBlueprint!] = built = new List<ItemDefinition>();
            }

            built.AddRange(recipe.Outputs.Select(o => content.GetItem(o.Item)).OfType<ItemDefinition>());
        }
    }

    /// <summary>The products of every recipe behind the blueprint, in file order (<see cref="GearRules.BuiltWith"/>).</summary>
    public IReadOnlyList<ItemDefinition> BuiltWith(string blueprintKey)
        => _byBlueprint.TryGetValue(blueprintKey, out var items) ? items : Array.Empty<ItemDefinition>();

    /// <summary>The recipe a beginner can follow for this item: without a blueprint and not a factory's or a market's. Of
    /// those the item's own recipe (its key is the item's: polymer from the workshop, not from oil), then the first that
    /// needs no pumped liquid, then the first at all: water is melted snow, not filtered mud. Null = there is none.</summary>
    public RecipeDefinition? EasyRecipeFor(string item)
    {
        var easy = MadeBy(item).Where(r => string.IsNullOrEmpty(r.RequiredBlueprint)
            && r.Station is not (CraftingStation.Factory or CraftingStation.Market)).ToList();
        return easy.Find(r => r.Key == item)
            ?? easy.Find(r => !r.Inputs.Exists(i => _content.Sources.Of(i.Item).Liquid != null))
            ?? easy.FirstOrDefault();
    }

    /// <summary>The one recipe a plan uses for this item: the easy one, else the first behind a blueprint that the player
    /// makes at a station of their own. Null = the item is found or bought; ore is dug up, whatever a converter can turn into it.</summary>
    public RecipeDefinition? RecipeFor(string item)
        => _content.CraftDepth(item) <= 0 || _content.Sources.IsRaw(item)
            ? null
            : EasyRecipeFor(item) ?? MadeBy(item).FirstOrDefault(r => r.Station
                is not (CraftingStation.Factory or CraftingStation.Market or CraftingStation.Transmuter));

    /// <summary>The plan of a target word (<see cref="PathTargets"/>).</summary>
    /// <param name="count">How many are still wanted; what the player has of the target itself is not taken off.</param>
    /// <param name="have">How many of an amount's item (or group) the player has; null = plan from nothing.</param>
    public GuidedPlan ForTarget(string? target, int count = 1, Func<ItemAmount, int>? have = null)
    {
        var (kind, key) = PathTargets.Parse(target);
        switch (kind)
        {
            case PathTargetKind.Craft:
                return _content.GetRecipe(key) is { } recipe ? ForRecipe(recipe, key, count, have) : GuidedPlan.Empty;
            case PathTargetKind.Item:
                return RecipeFor(key) is { } made ? ForRecipe(made, key, count, have) : ForFound(key, count);
            case PathTargetKind.Module:
                return _content.GetShipModule(key) is { } module ? ForCost(key, module.RequiredBlueprint, module.BuildCost, have) : GuidedPlan.Empty;
            case PathTargetKind.Ship:
                return _content.GetShip(key) is { } ship ? ForCost(key, ship.RequiredBlueprint, ship.CraftCost, have) : GuidedPlan.Empty;
            case PathTargetKind.Research:
                return _content.GetBlueprint(key) is { } blueprint ? ForCost(key, null, blueprint.UnlockCost, have) : GuidedPlan.Empty;
            default:
                return GuidedPlan.Empty;
        }
    }

    /// <summary>The blueprint a target word cannot do without; null = none. The one rule for server, menu and screen.</summary>
    public string? BlueprintOf(string? target)
    {
        var (kind, key) = PathTargets.Parse(target);
        string? blueprint = kind switch
        {
            PathTargetKind.Research => key,
            PathTargetKind.Craft => _content.GetRecipe(key)?.RequiredBlueprint,
            PathTargetKind.Item => RecipeFor(key)?.RequiredBlueprint,
            PathTargetKind.Module => _content.GetShipModule(key)?.RequiredBlueprint,
            PathTargetKind.Ship => _content.GetShip(key)?.RequiredBlueprint,
            _ => null,
        };
        return string.IsNullOrEmpty(blueprint) ? null : blueprint;
    }

    /// <summary>The target word for what a blueprint opens: its module, else its ship, else the recipe of the same name,
    /// else its first recipe. Null for a blueprint that only opens a function (bio synthesis).</summary>
    public string? TargetOf(string blueprintKey)
    {
        if (_content.ShipModules.Values.FirstOrDefault(m => m.RequiredBlueprint == blueprintKey) is { } module)
        {
            return PathTargets.Module(module.Key);
        }

        if (_content.Ships.Values.FirstOrDefault(s => s.RequiredBlueprint == blueprintKey) is { } ship)
        {
            return PathTargets.Ship(ship.Key);
        }

        var recipes = _content.Recipes.Values.Where(r => r.RequiredBlueprint == blueprintKey).ToList();
        var recipe = recipes.Find(r => r.Key == blueprintKey) ?? recipes.FirstOrDefault();
        return recipe is null ? null : PathTargets.Craft(recipe.Key);
    }

    /// <summary>Whether the player can work towards a piece of the path's gear: everything its blueprint builds on is known, or
    /// is gear of the path so far. Else it waits (<c>ion_pulse</c> for the crystal workshop). The one rule for menu and VEGA.</summary>
    public bool GearInReach(string blueprint, Func<string, bool> knows, ICollection<string> gearSoFar)
        => _content.GetBlueprint(blueprint) is { } bp && bp.Prerequisites.All(p => knows(p) || gearSoFar.Contains(p));

    private IEnumerable<RecipeDefinition> MadeBy(string item)
        => _byOutput.TryGetValue(item, out var list) ? list : Enumerable.Empty<RecipeDefinition>();

    /// <summary>A quest counts the runs of a recipe, a plan counts pieces: three runs of copper wire are six wires. Every
    /// other target counts the same in both.</summary>
    public int PiecesOf(string? target, int runs)
        => Math.Max(1, runs) * (PathTargets.Parse(target) is (PathTargetKind.Craft, var key)
            && _content.GetRecipe(key) is { Outputs.Count: > 0 } recipe
                ? Math.Max(1, (recipe.Outputs.Find(o => o.Item == key) ?? recipe.Outputs[0]).Count)
                : 1);

    private static int OutputOf(RecipeDefinition recipe, string item)
        => Math.Max(1, recipe.Outputs.Find(o => o.Item == item)?.Count ?? 1);

    private static int Batches(int wanted, int perCraft) => (Math.Max(1, wanted) + perCraft - 1) / perCraft;

    private GuidedPlan ForRecipe(RecipeDefinition recipe, string wantedItem, int count, Func<ItemAmount, int>? have)
    {
        string item = recipe.Outputs.Exists(o => o.Item == wantedItem) ? wantedItem : recipe.Outputs.FirstOrDefault()?.Item ?? recipe.Key;
        var walk = new Walk(this, have, recipe.RequiredBlueprint);
        walk.Station(recipe.Station);
        int batches = Batches(count, OutputOf(recipe, item));
        return walk.Plan(recipe.Inputs, batches, new PathPart(recipe.Key, item, string.Empty, Math.Max(1, count), 0, PathPartKind.Target));
    }

    private GuidedPlan ForCost(string key, string? blueprint, IEnumerable<ItemAmount> cost, Func<ItemAmount, int>? have)
        => new Walk(this, have, blueprint).Plan(cost, 1, new PathPart(key, key, string.Empty, 1, 0, PathPartKind.Target));

    private static GuidedPlan ForFound(string item, int count) => new(Array.Empty<PathPart>(),
        new[] { new PathPart(item, item, string.Empty, Math.Max(1, count), 0, PathPartKind.Material) }, Array.Empty<CraftingStation>());

    /// <summary>One plan being worked out. First the order, depth first; then the amounts from the target downwards with the
    /// needs added up, because rounding up to whole crafts branch by branch would ask for too much.</summary>
    private sealed class Walk
    {
        private readonly GuidedPathPlanner _planner;
        private readonly Func<ItemAmount, int>? _have;
        private readonly string? _blueprint;
        private readonly List<Node> _order = new();
        private readonly Dictionary<string, Node> _nodes = new(StringComparer.Ordinal);
        private readonly List<CraftingStation> _stations = new();

        public Walk(GuidedPathPlanner planner, Func<ItemAmount, int>? have, string? blueprint)
        {
            _planner = planner;
            _have = have;
            _blueprint = blueprint;
        }

        private sealed class Node
        {
            public ItemAmount Amount = new();
            public RecipeDefinition? Recipe;
            public PathPartKind Kind;
            public int Need;
        }

        public void Station(CraftingStation station)
        {
            if (station is not (CraftingStation.Hand or CraftingStation.Workshop) && !_stations.Contains(station))
            {
                _stations.Add(station);
            }
        }

        public GuidedPlan Plan(IEnumerable<ItemAmount> cost, int batches, PathPart target)
        {
            var wanted = cost.Where(c => !string.IsNullOrEmpty(c.Item)).ToList();
            wanted.ForEach(c => Visit(c));
            wanted.ForEach(c => _nodes[KeyOf(c)].Need += c.Count * batches);

            var parts = new List<PathPart>();
            var materials = new List<PathPart>();
            for (int i = _order.Count - 1; i >= 0; i--)
            {
                var node = _order[i];
                if (node.Need <= 0)
                {
                    continue; // only for something the player already has
                }

                var asked = new ItemAmount(node.Amount.Item, node.Need) { Group = node.Amount.Group };
                int have = Math.Min(node.Need, Math.Max(0, _have?.Invoke(asked) ?? 0));
                bool made = node.Kind == PathPartKind.Part;
                (node.Kind == PathPartKind.Material ? materials : parts).Add(new PathPart(
                    node.Recipe?.Key ?? node.Amount.Item, node.Amount.Item, node.Amount.Group, node.Need, have, node.Kind));
                if (made && node.Need > have)
                {
                    Station(node.Recipe!.Station);
                    int crafts = Batches(node.Need - have, OutputOf(node.Recipe, node.Amount.Item));
                    foreach (var input in node.Recipe.Inputs.Where(n => _nodes.ContainsKey(KeyOf(n))))
                    {
                        _nodes[KeyOf(input)].Need += input.Count * crafts;
                    }
                }
            }

            parts.Reverse();
            materials.Reverse();
            parts.Add(target);
            return new GuidedPlan(parts, materials, _stations);
        }

        private static string KeyOf(ItemAmount a) => a.Item + "|" + a.Group;

        private void Visit(ItemAmount amount)
        {
            string key = KeyOf(amount);
            if (_nodes.ContainsKey(key))
            {
                return; // known, or being visited right now: recipes that run in a circle end here
            }

            var node = new Node { Amount = amount, Kind = PathPartKind.Material };
            _nodes[key] = node;
            if (_planner.RecipeFor(amount.Item) is { } recipe)
            {
                node.Recipe = recipe;
                bool own = string.IsNullOrEmpty(recipe.RequiredBlueprint) || recipe.RequiredBlueprint == _blueprint;
                node.Kind = own ? PathPartKind.Part : PathPartKind.Gear;
                if (own)
                {
                    recipe.Inputs.Where(i => !string.IsNullOrEmpty(i.Item)).ToList().ForEach(Visit);
                }
            }

            _order.Add(node);
        }
    }
}
