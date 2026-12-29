// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>How a template stands in a world, which decides the look it gets there.</summary>
public enum TemplateLookUse
{
    /// <summary>It gets none: an underground settlement or a module of one, a giant ship, a generator entry (its source has its own).</summary>
    None,
    Settlement,
    SettlementModule,
    CityModule,
    Station,
    StationModule,

    /// <summary>A landmark or a civilization's site.</summary>
    Site,
}

/// <summary>A cell the look changes, in the template's coordinates: what stands there afterwards. <see cref="Added"/>: the plan leaves
/// it free.</summary>
public readonly record struct TemplateLookCell(int X, int Y, int Z, string Block, int Tint, int Glow, int Shape, bool Added);

/// <summary>
/// #4820: what the look of refined structures (<see cref="StructureLook"/>) does to one template, as a list of changed cells: the
/// template built the way its pool builds it, without and with the look. The editor shows a design "as in a new world" with it, and a
/// submission that already wears the look is recognised by it. The template itself is only read. A module stands alone here: in a real
/// station or town its neighbours, the seed of the place and the common limits may leave out or add a few parts.
/// </summary>
public static class TemplateLook
{
    /// <summary>The rows a module gets above its own box, as in the composers: in a planned settlement for a coping or an antenna, on
    /// a station for the parts on its roof.</summary>
    private const int SettlementHeadRoom = 2;
    private const int StationHeadRoom = 3;

    /// <summary>How a template of a pool stands in the world; <paramref name="station"/>: it is of the station pool.</summary>
    public static TemplateLookUse UseOf(StructureTemplate t, bool station, GameContent content)
    {
        if (t.IsSource || t.GiantShip || t.SpsTower)
        {
            return TemplateLookUse.None;
        }

        if (t.Landmark || !string.IsNullOrWhiteSpace(t.CivPool)) // a town module may name a civilization too
        {
            return TemplateLookUse.Site;
        }

        bool module = t.IsModule || !string.IsNullOrWhiteSpace(t.Function);
        if (station)
        {
            return module ? TemplateLookUse.StationModule : TemplateLookUse.Station;
        }

        if (!module)
        {
            return t.Underground ? TemplateLookUse.None : TemplateLookUse.Settlement;
        }

        var kit = content.KitByKey(t.Kit);
        if (kit is { Underground: true })
        {
            return TemplateLookUse.None; // enclosed, or an ancient ruin that wears its own
        }

        bool city = StructureRoles.IsCityRole(t.Role) || t.Tier == StructureRoles.MetropolisTier || kit?.KindOrDefault == StructureKit.KindCity;
        return city ? TemplateLookUse.CityModule : TemplateLookUse.SettlementModule;
    }

    /// <summary>The cells the look changes on <paramref name="t"/>, in index order; empty when it gets none. A template with a hand list
    /// is found by its key. <paramref name="materials"/> resolves the material tokens.</summary>
    public static List<TemplateLookCell> Cells(StructureTemplate t, TemplateLookUse use, ModuleMaterials materials, string surface, GameContent content)
    {
        long seed = WorldGenerator.StableHash("look:" + t.Key);
        switch (use)
        {
            case TemplateLookUse.Settlement:
                SettlementStructure Whole(int generation) => SettlementGenerator.FromTemplate(t, content, materials,
                    new TemplateStamp { Surface = surface, TerrainGeneration = generation });
                return Differences(Whole(Before).ToGrid(), Whole(WorldDescription.RefinedStructuresGeneration).ToGrid(), content);
            case TemplateLookUse.Station:
                StationStructure Station(int generation) => StationGenerator.FromTemplate(t, content, materials, markerSettings: true, generation);
                return Differences(Station(Before).ToGrid(), Station(WorldDescription.RefinedStructuresGeneration).ToGrid(), content);
            case TemplateLookUse.Site:
                VoxelGrid Site(bool look) => LandmarkGenerator.Build(t, seed, 0, content, surface, ruin: false, LandmarkGenerator.RuinRevision,
                    materials, options: null, dress: null, look).Structure.ToGrid();
                return Differences(Site(false), Site(true), content);
            case TemplateLookUse.SettlementModule:
            case TemplateLookUse.CityModule:
            case TemplateLookUse.StationModule:
                return OfModule(t, use, materials, surface, content, seed);
            default:
                return new List<TemplateLookCell>();
        }
    }

    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;

    private static List<TemplateLookCell> OfModule(StructureTemplate t, TemplateLookUse use, ModuleMaterials materials, string surface, GameContent content, long seed)
    {
        int height = use switch
        {
            TemplateLookUse.CityModule => Math.Max(t.Height, CityGenerator.Height),
            TemplateLookUse.StationModule => Math.Max(1, t.Height) + StationHeadRoom,
            _ => Math.Max(1, t.Height) + SettlementHeadRoom,
        };
        var plain = new VoxelGrid(Math.Max(1, t.Width), height, Math.Max(1, t.Length));
        LandmarkGenerator.FillBlocks(t, 0, plain, content, materials);
        var markers = LandmarkGenerator.ReadMarkers(t, 0, plain, content);
        if (use == TemplateLookUse.StationModule)
        {
            return Differences(plain, StationModule(t, plain, markers, content, seed), content);
        }

        var dressed = VoxelGrid.CopyOf(plain.W, plain.H, plain.L, plain.Blocks, plain.Mods, plain.Shapes);
        dressed.Keep.Or(plain.Keep);
        if (use == TemplateLookUse.CityModule)
        {
            CityGenerator.LayLook(dressed, new List<LookRegion>(), new[] { (t, 0, 0) }, markers, LookGround.Row(0), Array.Empty<CityGenerator.OpenZone>(), seed, content);
        }
        else
        {
            var mask = LookMask.For(t, 0, content);
            var profile = LookProfiles.Of(mask, LookProfiles.House(t, t.Tier, seed, surface));
            SettlementGenerator.PlanHouses(dressed, markers, content, new[] { LookRegion.Whole(dressed, profile, seed, mask ?? new LookMask()) },
                LookGround.Row(0), LookProfiles.Whole(t.Tier, new[] { t })).Lay(dressed);
        }

        return Differences(plain, dressed, content);
    }

    private static VoxelGrid StationModule(StructureTemplate t, VoxelGrid plain, List<SettlementMarker> markers, GameContent content, long seed)
    {
        var mask = new LookMask().Merge(LookMask.For(t, 0, content), 0, 0, 0, t.Width, t.Height, t.Length);
        var trim = new StationTrim(content, mask);
        trim.Module(default, new Vector3i(plain.W - 1, t.Height - 1, plain.L - 1));
        var station = new StationStructure(plain.W, plain.H, plain.L, t.Tier, plain.W, plain.H, plain.L, plain.Blocks,
            markers.ConvertAll(m => new StationMarker(m.Type, m.LocalPos, m.Data)), new List<StationModule>(), plain.Mods, plain.Shapes);
        return StationTrim.Dress(station, trim, content, seed).ToGrid();
    }

    private static List<TemplateLookCell> Differences(VoxelGrid plain, VoxelGrid dressed, GameContent content)
    {
        var cells = new List<TemplateLookCell>();
        for (int i = 0; i < plain.Blocks.Length; i++)
        {
            ushort was = plain.Blocks[i], now = dressed.Blocks[i];
            var (tint, glow) = dressed.Mods.TryGetValue(i, out var mods) ? mods : (0, 0);
            int shape = dressed.Shapes.TryGetValue(i, out int s) ? s : 0;
            if (now == 0 || (was == now && (plain.Mods.TryGetValue(i, out var old) ? old : (0, 0)) == (tint, glow)
                && (plain.Shapes.TryGetValue(i, out int form) ? form : 0) == shape))
            {
                continue;
            }

            string block = content.BlockById(new BlockId(now))?.Key ?? string.Empty;
            cells.Add(new TemplateLookCell(i / (plain.H * plain.L), i / plain.L % plain.H, i % plain.L, block, tint, glow, shape, was == 0));
        }

        return cells;
    }
}
