// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4820: the structure editor's switch "As in a new world". What it shows is what the world builds, the design stays the plain plan,
/// and what a shipped building is loaded, saved and sent as is the plan too.
/// </summary>
public sealed class NewWorldLookTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private delegate (ushort Block, int Tint, int Glow, int Shape) Built(int x, int y, int z);

    /// <summary>The editor's throwaway template: a shipped one, every cell listed.</summary>
    private static StructureTemplate Design(StructureTemplate t)
    {
        var design = new StructureTemplate
        {
            Key = t.Key,
            Tier = t.Tier,
            Role = t.Role,
            Kit = t.Kit,
            Function = t.Function,
            Style = t.Style,
            Landmark = t.Landmark,
            Civilization = t.Civilization,
            CivPool = t.CivPool,
            GroundRow = t.GroundRow,
            Width = t.Width,
            Height = t.Height,
            Length = t.Length,
        };
        design.Cells.AddRange(WornLook.AllCells(t));
        return design;
    }

    private static ModuleMaterials Materials(StructureTemplate t, StampTarget target)
        => StampStepsDescriber.MaterialsFor(new StampDesign { Target = target, Tier = t.Tier, Alien = t.IsAlienStyle, Surface = "stone", Civilization = t.Civilization }, Content);

    private static List<TemplateCell> Shown(StructureTemplate t, StampTarget target, out int changed)
        => NewWorldLook.Cells(Design(t), target, Materials(t, target), "stone", Content, out changed);

    /// <summary>Every block cell the switch shows stands in the world's build.</summary>
    private static void AssertBuilt(StructureTemplate t, IEnumerable<TemplateCell> shown, Built built)
    {
        foreach (var c in shown.Where(c => c.Kind == "block"))
        {
            var b = built(c.X, c.Y, c.Z);
            string block = Content.BlockById(new BlockId(b.Block))?.Key ?? "nothing";
            Assert.True((block, b.Tint, b.Glow, b.Shape) == (c.Id, c.Tint, c.Glow, c.Shape),
                $"{t.Key} at {c.X},{c.Y},{c.Z}: shown {(c.Id, c.Tint, c.Glow, c.Shape)}, built {(block, b.Tint, b.Glow, b.Shape)}");
        }
    }

    private static Built Of(SettlementStructure s) => (x, y, z) => (s.Get(x, y, z), s.GetModifier(x, y, z).Tint, s.GetModifier(x, y, z).Glow, s.GetShape(x, y, z));

    [Fact]
    public void AWholeStation_ShowsWhatTheWorldBuilds()
    {
        int changed = 0;
        foreach (var t in Content.StationTemplates.Where(t => TemplateLook.UseOf(t, station: true, Content) == TemplateLookUse.Station))
        {
            var cells = Shown(t, StampTarget.StationWhole, out int n);
            var s = StationGenerator.FromTemplate(t, Content, Materials(t, StampTarget.StationWhole), markerSettings: true, NewWorldLook.Generation);
            AssertBuilt(t, cells, (x, y, z) => (s.Get(x, y, z), s.GetModifier(x, y, z).Tint, s.GetModifier(x, y, z).Glow, s.GetShape(x, y, z)));
            changed += n;
        }

        Assert.True(changed > 0, "no station gets a look");
    }

    [Theory]
    [InlineData("earth_brandenburg_gate")]
    [InlineData("soaniri_castle")]
    [InlineData("blocks_king")]
    public void ALandmark_ShowsWhatTheWorldBuilds(string key)
    {
        var t = Content.LandmarkByKey(key)!;
        var cells = Shown(t, StampTarget.Landmark, out int changed);
        var layout = LandmarkGenerator.Build(t, WorldGenerator.StableHash("look:" + key), 0, Content, "stone", ruin: false,
            LandmarkGenerator.RuinRevisionFor(NewWorldLook.Generation), look: true);
        AssertBuilt(t, cells, Of(layout.Structure));
        Assert.True(changed > 0, "no look");
    }

    [Fact]
    public void TheDesign_IsOnlyCopied_AndMarkersStay()
    {
        var module = Content.SettlementTemplates.First(t => t.Key == "lively_village_depot_1");
        var design = Design(module);
        var before = design.Cells.Select(Text).ToList();
        var shown = NewWorldLook.Cells(design, StampTarget.SettlementModule, Materials(module, StampTarget.SettlementModule), "stone", Content, out int changed);

        Assert.True(changed >= 10, $"{changed} cells"); // its hand list alone has ten
        Assert.Equal(before, design.Cells.Select(Text).ToList());
        Assert.Equal(design.Cells.Where(c => c.Kind != "block").Select(Text), shown.Where(c => c.Kind != "block").Select(Text));
        Assert.DoesNotContain(shown, c => MaterialTokens.IsToken(c.Id));
        Assert.Equal(shown.Count, shown.Select(c => (c.X, c.Y, c.Z, c.Kind == "marker")).Distinct().Count());
    }

    [Fact]
    public void ARuin_KeepsWhatIsLeftOfItsLook_AndIsPlainWithoutTheSwitch()
    {
        var t = Content.LandmarkByKey("porta_nigra")!;
        static int Forms(LandmarkLayout l)
        {
            int n = 0;
            for (int x = 0; x < l.Structure.Width; x++)
            {
                for (int y = 0; y < l.Structure.Height; y++)
                {
                    for (int z = 0; z < l.Structure.Length; z++)
                    {
                        n += l.Structure.GetShape(x, y, z) != 0 ? 1 : 0;
                    }
                }
            }

            return n;
        }

        var plain = CivilizationEditorRules.RuinPreview(t, Content, 7, "stone");
        var server = LandmarkGenerator.Build(t, 7, 0, Content, "stone", ruin: true);
        Assert.Equal(Forms(server), Forms(plain));
        Assert.True(Forms(CivilizationEditorRules.RuinPreview(t, Content, 7, "stone", newWorld: true)) > Forms(plain), "the ruin has no look");
    }

    [Fact]
    public void TheSwitch_IsOfferedWhereANewWorldLaysTheLook()
    {
        var with = new[]
        {
            StampTarget.SettlementWhole, StampTarget.SettlementModule, StampTarget.CityModule, StampTarget.StationWhole, StampTarget.StationModule,
            StampTarget.Landmark, StampTarget.Civilization,
        };
        Assert.All(with, t => Assert.True(NewWorldLook.Shows(t), t.ToString()));
        Assert.False(NewWorldLook.Shows(StampTarget.UndergroundWhole));
        Assert.False(NewWorldLook.Shows(StampTarget.GiantShip));
        Assert.False(NewWorldLook.Shows(StampTarget.SettlementModule, new StructureKit { Underground = true }));
        Assert.All(Enum.GetValues<StampTarget>().Where(StructureStampRules.IsEntry), t => Assert.True(NewWorldLook.Shows(t), t.ToString()));
    }

    [Theory]
    [InlineData("house_a", "", "my_house", "house_a")]
    [InlineData("", "landmark:copy:porta_nigra", "my_gate", "porta_nigra")]
    [InlineData("", "landmark:porta_nigra", "my_gate", "porta_nigra")]
    [InlineData(null, "civilization:copy:gt_giant_dwelling", "mine", "gt_giant_dwelling")]
    [InlineData("", "source:monument", "mine", "mine")]
    [InlineData("", null, "mine", "mine")]
    [InlineData(null, null, null, "")]
    public void TheHandList_IsTheOneOfTheOriginal(string? basedOn, string? loadedFrom, string? key, string expected)
        => Assert.Equal(expected, NewWorldLook.KeyOf(basedOn, loadedFrom, key));

    // ---------------------------------------------------------------- the plan is what is loaded, saved and sent

    /// <summary>No shipped template holds its own look, so what the editor loads is the plan. A form an author built himself may be the
    /// look's too, but never the most of it.</summary>
    [Fact]
    public void ShippedTemplates_AreThePlan()
    {
        var pools = new[] { (Content.StationTemplates, true), (Content.SettlementTemplates, false), (Content.Landmarks, false), (Content.CivilizationTemplates, false) };
        int held = 0;
        foreach (var (pool, station) in pools)
        {
            var some = pool.Where(t => TemplateLook.UseOf(t, station, Content) != TemplateLookUse.None && TemplateBody.CellCount(t) < 9000).ToList();
            foreach (var t in some.Where((_, i) => i % Math.Max(1, some.Count / 12) == 0))
            {
                var finding = WornLook.Read(WornLook.AllCells(t), t, TemplateLook.UseOf(t, station, Content), Content);
                Assert.True(finding is null || (finding.Found == 0 && finding.OwnChanges == 0 && !finding.IsUnclear), $"{t.Key}: {finding?.Found} look cells in the data");
                held++;
            }
        }

        Assert.True(held >= 40, $"only {held} templates");
    }

    /// <summary>What the editor keeps of a shipped station or town template (one cell per place, the first of a kind) is what the world
    /// builds, and Submit still knows it as shipped. Some list a wall and then the window in it.</summary>
    [Fact]
    public void AShippedTemplate_LoadsWithTheBlocksTheWorldKeeps()
    {
        int twice = 0;
        var doors = new Dictionary<TemplateCell, string>();
        foreach (var pool in new[] { Content.StationTemplates, Content.SettlementTemplates })
        {
            foreach (var t in pool.Where(t => t.Cells.Count > 0))
            {
                var loaded = ShippedTemplateMatch.Placed(t.Cells);
                var last = new Dictionary<(int, int, int), TemplateCell>();
                t.Cells.Where(c => c.Kind != "marker").ToList().ForEach(c => last[(c.X, c.Y, c.Z)] = c);
                Assert.All(loaded.Where(c => c.Kind != "marker"), c => Assert.Same(last[(c.X, c.Y, c.Z)], c));
                Assert.Equal(loaded.Count, loaded.Select(c => (c.X, c.Y, c.Z)).Distinct().Count());
                loaded.Where(c => c.Kind == "block" && DoorBlocks.IsDoorMarker(c.Id)).ToList().ForEach(c => doors[c] = t.Key);
                var saved = loaded.ConvertAll(c => ShippedTemplateMatch.Cell(c.X, c.Y, c.Z, doors.ContainsKey(c) ? "marker" : c.Kind, c.Id, c.Tint, c.Glow,
                    c.Shape, c.Port, c.Mode, c.Config, c.Label, c.Keep)); // the editor makes a door marker of a door block
                Assert.NotEqual(string.Empty, ShippedTemplateMatch.Find(saved, pool));
                twice += loaded.Count < t.Cells.Count ? 1 : 0;
            }
        }

        Assert.NotEmpty(doors);
        Assert.True(twice > 0, "no template lists a place twice any more: Placed can go");
        Assert.Contains("foreach (var c in Feedback.ShippedTemplateMatch.Placed(t.Cells))", ClientTestPaths.ScriptPartsText("StructureEditor"));
    }

    /// <summary>The Unity editor's files: only the preview asks for the look, and what leaves the editor never comes from a preview.</summary>
    [Fact]
    public void TheEditor_AsksForTheLook_OnlyInItsPreview()
    {
        string editor = ClientTestPaths.ScriptPartsText("StructureEditor");
        Assert.Equal(1, CountOf(editor, "Look = newWorld,"));
        Assert.Equal(1, CountOf(editor, "Look = "));
        Assert.Equal(1, CountOf(editor, "NewWorldLook.Cells("));
        Assert.Contains("BuildSource(IStructureSource source, bool asInWorld, bool newWorld = false)", editor);
        Assert.Equal(1, CountOf(editor, "asInWorld: true, newWorld)")); // the entry's preview; Generate and the export stay plain
        Assert.Contains("if (NewWorldLook.Shows(_target", editor);
        Assert.Contains("\"ui.ed.new_world\", NewWorldShown(), SwitchNewWorld)", editor);
        // Save, submit and a tester's report take the plan along.
        Assert.Contains("foreach (var c in WorkCells())", editor);
        Assert.Contains("foreach (var cell in DesignCells())", editor);
        Assert.Contains("twin = twin.Length > 0 ? twin : ShippedWithLook(key);", editor);
    }

    private static string Text(TemplateCell c) => $"{c.X},{c.Y},{c.Z} {c.Kind} {c.Id} {c.Tint} {c.Glow} {c.Shape} {c.Port} {c.Mode} {c.Config} {c.Label} {c.Keep}";

    private static int CountOf(string text, string what) => text.Split(new[] { what }, StringSplitOptions.None).Length - 1;
}
