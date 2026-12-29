// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4820: a building copied out of a new world, look and all, is recognised and brought back to the plain plan
/// (<see cref="WornLook"/>); a plain one is left alone.</summary>
public sealed class WornLookTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static StructureTemplate Module(string key) => Content.SettlementTemplates.First(t => t.Key == key);

    private static StructureTemplate AStation()
        => Content.StationTemplates.First(t => t.IsModule && TemplateLook.Cells(t, TemplateLookUse.StationModule, Materials(t, StampTarget.StationModule, "stone"), "stone", Content).Count >= 12);

    private static ModuleMaterials Materials(StructureTemplate t, StampTarget target, string surface)
        => StampStepsDescriber.MaterialsFor(new StampDesign { Target = target, Tier = t.Tier, Alien = t.IsAlienStyle, Surface = surface }, Content);

    /// <summary>The template as it stands in a new world.</summary>
    private static List<TemplateCell> Finished(StructureTemplate t, StampTarget target, string surface = "stone")
    {
        var design = new StructureTemplate { Key = t.Key, Tier = t.Tier, Role = t.Role, Kit = t.Kit, Function = t.Function, Style = t.Style, Landmark = t.Landmark, GroundRow = t.GroundRow, Width = t.Width, Height = t.Height, Length = t.Length };
        design.Cells.AddRange(WornLook.AllCells(t));
        return NewWorldLook.Cells(design, target, Materials(t, target, surface), surface, Content, out _);
    }

    private static List<string> Texts(IEnumerable<TemplateCell> cells)
        => cells.Select(c => $"{c.X},{c.Y},{c.Z} {c.Kind} {c.Id} {c.Tint} {c.Glow} {c.Shape} {c.Port} {c.Mode} {c.Config} {c.Label} {c.Keep}").OrderBy(s => s, StringComparer.Ordinal).ToList();

    public static IEnumerable<object[]> Samples()
    {
        yield return new object[] { "lively_village_depot_1", StampTarget.SettlementModule };
        yield return new object[] { "city_town_hall_1", StampTarget.SettlementModule };
        yield return new object[] { "city", StampTarget.CityModule };
        yield return new object[] { "station", StampTarget.StationModule };
        yield return new object[] { "earth_brandenburg_gate", StampTarget.Landmark };
    }

    private static (StructureTemplate T, IReadOnlyList<StructureTemplate> Pool, bool Station) Sample(string key, StampTarget target) => target switch
    {
        StampTarget.StationModule => (AStation(), Content.StationTemplates, true),
        StampTarget.CityModule => (Content.SettlementTemplates.First(t => TemplateLook.UseOf(t, station: false, Content) == TemplateLookUse.CityModule), Content.SettlementTemplates, false),
        StampTarget.Landmark => (Content.LandmarkByKey(key)!, Content.Landmarks, false),
        _ => (Module(key), Content.SettlementTemplates, false),
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void AShippedBuilding_WithItsLook_ComesBackAsThePlan(string key, StampTarget target)
    {
        var (t, pool, station) = Sample(key, target);
        foreach (string basedOn in new[] { t.Key, string.Empty })
        {
            var found = WornLook.Find(Finished(t, target), basedOn, pool, station, Content);
            Assert.NotNull(found);
            Assert.True(found!.IsWorn && found.IsShipped, $"{found.Key}: {found.Found} of {found.LookCells}, {found.OwnChanges} own changes");
            Assert.Equal(found.LookCells, found.Found);
            Assert.Equal(Texts(WornLook.AllCells(pool.First(p => p.Key == found.Key))), Texts(found.Plain));
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void ThePlan_IsNoFinding(string key, StampTarget target)
    {
        var (t, pool, station) = Sample(key, target);
        Assert.Null(WornLook.Find(WornLook.AllCells(t), t.Key, pool, station, Content));
    }

    [Fact]
    public void AShiftedBuild_AndTheTokensOfAnotherSurface_AreRead()
    {
        var t = Module("lively_village_depot_1");
        var moved = Finished(t, StampTarget.SettlementModule, "sand");
        moved.ForEach(c => (c.X, c.Y, c.Z) = (c.X + 3, c.Y + 1, c.Z + 6));
        var found = WornLook.Find(moved, t.Key, Content.SettlementTemplates, station: false, Content);
        Assert.True(found is { IsShipped: true }, $"{found?.Found} of {found?.LookCells}, {found?.OwnChanges} own changes");
        var back = found!.Plain.ConvertAll(c => c);
        back.ForEach(c => (c.X, c.Y, c.Z) = (c.X - 3, c.Y - 1, c.Z - 6));
        Assert.Equal(Texts(WornLook.AllCells(t)), Texts(back));
    }

    [Fact]
    public void OwnChanges_AreKept_AndOnlyTheLookGoes()
    {
        var t = Module("lively_village_depot_1");
        var build = Finished(t, StampTarget.SettlementModule);
        var plan = WornLook.AllCells(t);
        var mine = build.First(c => c.Kind == "block" && c.Shape == 0 && plan.Exists(p => (p.X, p.Y, p.Z, p.Id, p.Shape) == (c.X, c.Y, c.Z, c.Id, 0)));
        (mine.Id, mine.Tint) = ("glass", 0x112233);
        build.Add(new TemplateCell { X = 1, Y = 40, Z = 1, Id = "stone" });

        var found = WornLook.Find(build, t.Key, Content.SettlementTemplates, station: false, Content);
        Assert.True(found is { IsWorn: true, IsShipped: false, OwnChanges: 2 }, $"{found?.Found} of {found?.LookCells}, {found?.OwnChanges} own changes");
        Assert.Contains(found!.Plain, c => (c.X, c.Y, c.Z, c.Id, c.Tint) == (mine.X, mine.Y, mine.Z, "glass", 0x112233));
        Assert.Contains(found.Plain, c => (c.Y, c.Id) == (40, "stone"));
        Assert.Equal(plan.Count + 1, found.Plain.Count);
    }

    [Fact]
    public void APartOfTheLook_IsUnclear()
    {
        var t = Module("lively_village_depot_1");
        var look = TemplateLook.Cells(t, TemplateLookUse.SettlementModule, Materials(t, StampTarget.SettlementModule, "stone"), "stone", Content);
        var build = WornLook.AllCells(t).ConvertAll(c => new TemplateCell { X = c.X, Y = c.Y, Z = c.Z, Kind = c.Kind, Id = c.Id, Tint = c.Tint, Glow = c.Glow, Shape = c.Shape, Config = c.Config, Port = c.Port, Mode = c.Mode, Label = c.Label, Keep = c.Keep });
        foreach (var l in look.Where(l => !l.Added).Take((look.Count / 3) + 1))
        {
            var cell = build.First(c => (c.X, c.Y, c.Z) == (l.X, l.Y, l.Z) && c.Kind == "block");
            (cell.Id, cell.Tint, cell.Glow, cell.Shape) = (l.Block, l.Tint, l.Glow, l.Shape);
        }

        var found = WornLook.Find(build, t.Key, Content.SettlementTemplates, station: false, Content);
        Assert.True(found is { IsWorn: false, IsUnclear: true }, $"{found?.Found} of {found?.LookCells}");
    }

    [Fact]
    public void NothingBuilt_OrNoPool_IsNoFinding()
    {
        Assert.Null(WornLook.Find(new List<TemplateCell>(), "x", Content.SettlementTemplates, station: false, Content));
        Assert.Null(WornLook.Find(WornLook.AllCells(Module("lively_village_depot_1")), "x", null, station: false, Content));
    }
}
