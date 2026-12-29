// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Tools;

/// <summary>
/// The small town of the film's last shot: planned and built by the game's own settlement planner into the ground at the water, laid
/// down as the server does it (floors, foundations, trees taken out, and what they leave hanging in the air), with warm roofs, six
/// lanterns on the walls the camera sees, windows that light up with their house, and every lamp given its place in the order in which
/// they go on.
/// </summary>
internal sealed class FilmTownBuilder
{
    /// <summary>How high above a floor the trees are taken out, and how far round the town their crowns.</summary>
    private const int Clearance = 28, CrownMargin = 3;

    /// <summary>The planner paints the roofs a dark blue, which is gone against the evening sky: every second house a tile red, the rest
    /// a warm brown.</summary>
    private const int BlueRoof = 0x2F6F9F, RedRoof = 0xB4583A, BrownRoof = 0xA06A3C;

    /// <summary>The panes are frosted: a lamp behind them does not show from outside, and glass itself never shines. A lit window is a
    /// plain white block that glows, in a much deeper dye than it looks: at this strength a lighter one bleaches to white.</summary>
    private const int WindowGlow = 0xFFB457, WindowDye = 0xFF5500;
    private const string LitWindow = "sound_block";

    /// <summary>Lanterns on the outside of front walls, each with a wall to its south.</summary>
    private static readonly Vector3i[] Lanterns =
    {
        new(946, 78, 266), new(955, 78, 269), new(967, 79, 267), new(976, 80, 267), new(949, 78, 266), new(970, 79, 267),
    };

    /// <summary>The lamps the camera sees well, some with the one in the room behind, and the step each goes on at; every other lamp of
    /// the town follows at the last one.</summary>
    private static readonly (Vector3i At, int Step)[] First =
    {
        (new(954, 77, 266), 1), (Lanterns[1], 1), (new(976, 79, 265), 2), (Lanterns[2], 3), (new(947, 77, 263), 4), (Lanterns[4], 4),
        (Lanterns[3], 5), (new(969, 78, 265), 6), (Lanterns[5], 6), (Lanterns[0], 7),
    };

    private readonly GameContent _content;
    private readonly PlanetType _planet;
    private readonly WorldGenerator _generator;
    private readonly Func<string, ushort> _key;
    private readonly Func<ushort, string> _name;

    /// <param name="content">The game's content.</param>
    /// <param name="planet">The world.</param>
    /// <param name="generator">Its ground.</param>
    /// <param name="key">The set's number of a block name.</param>
    /// <param name="name">And back.</param>
    public FilmTownBuilder(GameContent content, PlanetType planet, WorldGenerator generator, Func<string, ushort> key, Func<ushort, string> name)
        => (_content, _planet, _generator, _key, _name) = (content, planet, generator, key, name);

    public List<FilmTownCell> Build(Func<int, int, int, BlockDefinition?> land, Action<string> log)
    {
        var site = FilmViews.Town;
        int sea = _generator.SeaLevel(_planet), x0 = site.X, z0 = site.Z;
        int Ground(int x, int z) => Math.Max(sea + 1, _generator.SurfaceHeight(_planet, x0 + x, z0 + z));
        var pool = _content.SettlementTemplates.Where(t => t.IsModule).ToList();
        var plan = SettlementPlanner.Plan(new SettlementPlanRequest
        {
            Tier = site.Tier,
            Seed = site.Seed,
            Kit = _content.KitByKey(site.Kit) ?? throw new InvalidOperationException($"No kit '{site.Kit}'."),
            Pool = pool,
            Extent = site.Extent,
            Ground = Ground,
            WaterSide = site.WaterSide,
        });
        int floor = plan.GroundBase ?? sea + 1;
        var town = SettlementPlanBaker.Bake(plan, site.Tier, ruined: false, site.Seed, site.Surface, _content, pool, log);
        var cells = new Dictionary<Vector3i, FilmTownCell>();
        for (int x = -CrownMargin; x < town.Width + CrownMargin; x++)
        {
            for (int z = -CrownMargin; z < town.Length + CrownMargin; z++)
            {
                Clear(town, x, z, floor, land, cells);
            }
        }

        for (int x = 0; x < town.Width; x++)
        {
            for (int z = 0; z < town.Length; z++)
            {
                if (town.FloorAt(x, z) >= 0)
                {
                    Raise(town, x, z, floor, cells);
                }
            }
        }

        PaintRoofs(cells, plan);
        HangLanterns(cells, land);
        int loose = ClearLoose(town, floor, land, cells);
        var lit = LightWindows(Order(cells.Values), plan);
        log($"town: {loose} cells of cut plants hung in the air and are gone");
        log($"town: {plan.Form} {plan.Lots.Count} buildings on {town.Width}x{town.Length}, floor {floor}, {lit.Count(c => c.Step > 0 && c.Look.Glow != WindowGlow)} lights, {lit.Count(c => c.Look.Glow == WindowGlow)} panes");
        foreach (var lot in plan.Lots)
        {
            log($"  {lot.Module} {lot.Function} at {x0 + lot.X},{z0 + lot.Z} {lot.W}x{lot.L} +{lot.Y}");
        }

        return lit;
    }

    /// <summary>Takes the ground above the floor and every tree out of a column, and the crowns over the town's edge.</summary>
    private void Clear(SettlementStructure town, int x, int z, int floor, Func<int, int, int, BlockDefinition?> land, Dictionary<Vector3i, FilmTownCell> cells)
    {
        int at = town.FloorAt(x, z);
        if (at < 0 && !NearTown(town, x, z))
        {
            return;
        }

        int wx = FilmViews.Town.X + x, wz = FilmViews.Town.Z + z, low = floor + Math.Max(at, 0) + (at < 0 ? -CrownMargin : 1);
        for (int y = low; y <= low + Clearance; y++)
        {
            var block = land(wx, y, wz);
            if (block is null || block.Key == "water" || (at < 0 && !FilmGrowth.Tree(block)))
            {
                continue;
            }

            var cell = new Vector3i(wx, y, wz);
            cells[cell] = new FilmTownCell(cell, 0, 0, 0, default);
        }
    }

    /// <summary>One column of the town: its floor, the foundation down to the ground, its own cells.</summary>
    private void Raise(SettlementStructure town, int x, int z, int floor, Dictionary<Vector3i, FilmTownCell> cells)
    {
        int wx = FilmViews.Town.X + x, wz = FilmViews.Town.Z + z, at = floor + town.FloorAt(x, z);
        for (int y = at; y > Math.Min(at - 1, _generator.SurfaceHeight(_planet, wx, wz)); y--)
        {
            Put(cells, wx, y, wz, FilmViews.Town.Surface, default);
        }

        for (int y = 0; y < town.Height; y++)
        {
            ushort id = town.Get(x, y, z);
            if (id != 0)
            {
                var (tint, glow) = town.GetModifier(x, y, z);
                Put(cells, wx, floor + y, wz, _content.BlockById(new Shared.Primitives.BlockId(id))!.Key, new FilmCellLook(town.GetShape(x, y, z), tint, glow));
            }
        }
    }

    private void Put(Dictionary<Vector3i, FilmTownCell> cells, int x, int y, int z, string key, FilmCellLook look)
    {
        var at = new Vector3i(x, y, z);
        string dark = Dark(key, look);
        cells[at] = new FilmTownCell(at, _key(key), _key(dark), (byte)(dark == key && look.Glow == 0 ? 0 : 1), look);
    }

    /// <summary>What a lamp is before it goes on: the switched-off block of its kind, or glass.</summary>
    private string Dark(string key, FilmCellLook look)
    {
        var block = _content.GetBlock(key)!;
        return _content.GetBlock(key + "_off") is not null ? key + "_off"
            : block.LightColor is > 0 || (block.Emission ?? 0f) > 0.2f ? "glass"
            : key;
    }

    private static void PaintRoofs(Dictionary<Vector3i, FilmTownCell> cells, SettlementPlan plan)
    {
        for (int i = 0; i < plan.Lots.Count; i++)
        {
            var lot = plan.Lots[i];
            int x = FilmViews.Town.X + lot.X, z = FilmViews.Town.Z + lot.Z, color = i % 2 == 0 ? RedRoof : BrownRoof;
            foreach (var cell in cells.Values.Where(c => c.Look.Tint == BlueRoof && c.At.X >= x && c.At.Z >= z && c.At.X < x + lot.W && c.At.Z < z + lot.L).ToList())
            {
                cells[cell.At] = Painted(cell, color);
            }
        }

        foreach (var cell in cells.Values.Where(c => c.Look.Tint == BlueRoof).ToList())
        {
            cells[cell.At] = Painted(cell, RedRoof); // the eaves over a neighbour's ground
        }
    }

    private static FilmTownCell Painted(FilmTownCell cell, int color)
        => new(cell.At, cell.Key, cell.Dark, cell.Step, new FilmCellLook(cell.Look.Shape, color, cell.Look.Glow));

    private void HangLanterns(Dictionary<Vector3i, FilmTownCell> cells, Func<int, int, int, BlockDefinition?> land)
    {
        int north = Shared.World.ShapeCode.FaceFromDirection(0, 0, 1);
        foreach (var at in Lanterns)
        {
            var wall = Block(cells, land, new Vector3i(at.X, at.Y, at.Z - 1));
            if (Block(cells, land, at) is { Key: not "air" } there)
            {
                throw new InvalidOperationException($"No room for the lantern at {at}: {there.Key}.");
            }

            int form = Shared.World.PropShapes.LightForm("lantern", north, _ => Shared.World.PropShapes.HoldsLight(wall));
            if (form <= 0)
            {
                throw new InvalidOperationException($"No wall holds the lantern at {at}: {wall?.Key}.");
            }

            Put(cells, at.X, at.Y, at.Z, "lantern", new FilmCellLook(form, 0, 0));
        }
    }

    /// <summary>Takes out what lost its trunk to the town.</summary>
    private int ClearLoose(SettlementStructure town, int floor, Func<int, int, int, BlockDefinition?> land, Dictionary<Vector3i, FilmTownCell> cells)
    {
        const int beside = 24;
        var low = new Vector3i(FilmViews.Town.X - beside, floor - 2, FilmViews.Town.Z - beside);
        var high = new Vector3i(FilmViews.Town.X + town.Width + beside, floor + 60, FilmViews.Town.Z + town.Length + beside);
        var loose = FilmGrowth.Loose(low, high, at => Block(cells, land, at));
        foreach (var at in loose)
        {
            cells[at] = new FilmTownCell(at, 0, 0, 0, default);
        }

        return loose.Count;
    }

    /// <summary>What stands in a cell with the town in the land.</summary>
    private BlockDefinition? Block(Dictionary<Vector3i, FilmTownCell> cells, Func<int, int, int, BlockDefinition?> land, Vector3i at)
        => cells.TryGetValue(at, out var cell) ? (cell.Key == 0 ? null : _content.GetBlock(_name(cell.Key))) : land(at.X, at.Y, at.Z);

    /// <summary>Gives every lamp its step (<see cref="First"/>).</summary>
    private static List<FilmTownCell> Order(IEnumerable<FilmTownCell> cells)
    {
        var step = First.ToDictionary(l => l.At, l => (byte)l.Step);
        var all = cells.OrderBy(c => c.At.X).ThenBy(c => c.At.Z).ThenBy(c => c.At.Y).ToList();
        var gone = step.Keys.Where(at => !all.Exists(c => c.At == at && c.Step > 0)).ToList();
        if (gone.Count > 0)
        {
            throw new InvalidOperationException("No lamp stands at " + string.Join(", ", gone) + ".");
        }

        return all.ConvertAll(c => c.Step == 0 ? c : new FilmTownCell(c.At, c.Key, c.Dark, step.TryGetValue(c.At, out byte s) ? s : (byte)FilmViews.TownSteps, c.Look));
    }

    /// <summary>The panes of the houses at the water glow from the moment their house's first lamp is on.</summary>
    private List<FilmTownCell> LightWindows(List<FilmTownCell> cells, SettlementPlan plan)
    {
        ushort glass = _key("glass"), lit = _key(LitWindow);
        var houses = plan.Lots.Select(lot => (Lot: lot, Lamps: First.Where(l => In(lot, l.At, 1)).ToList())).Where(h => h.Lamps.Count > 0)
            .Select(h => (h.Lot, Step: (byte)h.Lamps.Min(l => l.Step))).ToList();
        return cells.ConvertAll(c =>
        {
            int house = c.Key == glass ? houses.FindIndex(h => In(h.Lot, c.At, 0)) : -1;
            return house < 0 ? c : new FilmTownCell(c.At, lit, glass, houses[house].Step, new FilmCellLook(c.Look.Shape, WindowDye, WindowGlow));
        });

        static bool In(PlanLot lot, Vector3i at, int before)
        {
            int x = at.X - FilmViews.Town.X - lot.X, z = at.Z - FilmViews.Town.Z - lot.Z;
            return x >= 0 && z >= 0 && x < lot.W && z < lot.L + before;
        }
    }

    private static bool NearTown(SettlementStructure town, int x, int z)
    {
        for (int dx = -CrownMargin; dx <= CrownMargin; dx++)
        {
            for (int dz = -CrownMargin; dz <= CrownMargin; dz++)
            {
                if (town.FloorAt(x + dx, z + dz) >= 0)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
