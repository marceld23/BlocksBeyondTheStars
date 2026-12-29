// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client.Feedback
{
    /// <summary>What <see cref="WornLook"/> found when it held a build against one shipped template.</summary>
    public sealed class WornLookFinding
    {
        /// <summary>The shipped template's key.</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>How many cells the look changes on the shipped template.</summary>
        public int LookCells { get; set; }

        /// <summary>How many of them stand in the build exactly as the look leaves them.</summary>
        public int Found { get; set; }

        /// <summary>The cells the author changed: neither the plan's nor the look's.</summary>
        public int OwnChanges { get; set; }

        /// <summary>The build without the look: the plan's cell wherever the look's stood, the author's own changes kept.</summary>
        public List<TemplateCell> Plain { get; } = new();

        /// <summary>The build wears the look; <see cref="Plain"/> is safe to use. A look with own changes round it does not reach every
        /// cell any more, so three of four are enough.</summary>
        public bool IsWorn => Found > 0 && Found * 4 >= LookCells * 3;

        /// <summary>Some cells of the look, too few to say that the whole look is in it: a person has to decide.</summary>
        public bool IsUnclear => !IsWorn && Found >= 3 && Found * 10 >= LookCells;

        /// <summary>Nothing but the shipped template with its look.</summary>
        public bool IsShipped => IsWorn && OwnChanges == 0;
    }

    /// <summary>
    /// #4820: does a build already wear the look of refined structures? A template holds the plain plan and a new world lays the look
    /// over it (<see cref="StructureLook"/>), so a copy of the finished building must not go into the data: the look would be laid on
    /// itself. The look of a shipped template is known cell by cell (<see cref="TemplateLook"/>), so it can be found in a build and taken
    /// out again without guessing: only a cell that is exactly the look's goes back to the plan's, everything else is the author's and
    /// stays. A shift of the whole build is ignored; material tokens that a preview turned into blocks come back when all of them are the
    /// blocks of one surface.
    /// </summary>
    public static class WornLook
    {
        private const StringComparison Exact = StringComparison.Ordinal;

        /// <summary>Holds <paramref name="build"/> against one shipped template; null when that template gets no look.</summary>
        public static WornLookFinding? Read(IReadOnlyList<TemplateCell> build, StructureTemplate shipped, TemplateLookUse use, GameContent content)
        {
            var mine = Places(build);
            var plan = Places(AllCells(shipped));
            var (at, surface, materials) = Lie(mine, plan, shipped, use, content);
            var look = new Dictionary<(int, int, int), TemplateLookCell>();
            foreach (var c in TemplateLook.Cells(shipped, use, materials, surface, content))
            {
                look[(c.X, c.Y, c.Z)] = c;
            }

            if (look.Count == 0)
            {
                return null;
            }

            var finding = new WornLookFinding { Key = shipped.Key, LookCells = look.Count };
            foreach (var ((x, y, z, marker), cell) in mine)
            {
                var place = (x - at.X, y - at.Y, z - at.Z);
                plan.TryGetValue((place.Item1, place.Item2, place.Item3, marker), out var planned);
                bool looked = look.TryGetValue(place, out var l) && !marker && Wears(cell, l);
                finding.Found += looked ? 1 : 0;
                if (looked && l.Added)
                {
                    continue;
                }

                bool resolved = planned is not null && MaterialTokens.IsToken(planned.Id) && cell.Id == BlockOf(planned.Id, materials, content);
                bool back = looked || (resolved && Same(cell, planned!, cell.Id));
                var kept = back ? Restored(cell, planned!) : cell;
                finding.Plain.Add(kept);
                finding.OwnChanges += planned is not null && Same(kept, planned, planned.Id) && SameSettings(kept, planned) ? 0 : 1;
            }

            foreach (var (x, y, z, marker) in plan.Keys)
            {
                finding.OwnChanges += mine.ContainsKey((x + at.X, y + at.Y, z + at.Z, marker)) ? 0 : 1; // the author took it out
            }

            return finding;
        }

        /// <summary>The template of <paramref name="pool"/> whose look <paramref name="build"/> wears, else the one it wears a part of;
        /// null when there is none. <paramref name="basedOn"/> names the template it says it started from (may be empty); besides that one
        /// only templates with the same markers and a like number of cells are held against it.</summary>
        public static WornLookFinding? Find(IReadOnlyList<TemplateCell> build, string? basedOn, IEnumerable<StructureTemplate>? pool, bool station,
            GameContent? content)
        {
            if (build is null || build.Count == 0 || pool is null || content is null)
            {
                return null;
            }

            string markers = MarkerList(build);
            int cells = build.Count;
            WornLookFinding? best = null;
            foreach (var t in pool)
            {
                var use = TemplateLook.UseOf(t, station, content);
                bool named = string.Equals(t.Key, basedOn, Exact);
                if (use == TemplateLookUse.None || !(named || (Alike(TemplateBody.CellCount(t), cells) && MarkerList(t.Cells) == markers)))
                {
                    continue;
                }

                var finding = Read(build, t, use, content);
                if (finding is not null && (finding.IsWorn || finding.IsUnclear) && (best is null || Rank(finding) > Rank(best)))
                {
                    best = finding;
                }
            }

            return best;
        }

        private static double Rank(WornLookFinding f) => (f.IsShipped ? 2 : 0) + (f.IsWorn ? 1 : 0) + (f.Found / (double)f.LookCells);

        private static bool Alike(int a, int b) => Math.Abs(a - b) * 4 <= Math.Max(a, b);

        /// <summary>Which markers the cells name and how often, wherever they stand.</summary>
        private static string MarkerList(IEnumerable<TemplateCell> cells)
        {
            var ids = new List<string>();
            foreach (var c in cells)
            {
                if (c.Kind == "marker" || ShippedTemplateMatch.IsDoor(c.Kind, c.Id))
                {
                    ids.Add(c.Id);
                }
            }

            ids.Sort(StringComparer.Ordinal);
            return string.Join(",", ids);
        }

        /// <summary>Every cell of a template as a list, its compact rows included, one block per place.</summary>
        public static List<TemplateCell> AllCells(StructureTemplate t)
        {
            var cells = new List<TemplateCell>();
            TemplateBody.ForEachPlain(new StructureTemplate { Palette = t.Palette, Rows = t.Rows }, p => cells.Add(new TemplateCell
            {
                X = p.X,
                Y = p.Y,
                Z = p.Z,
                Kind = CivilizationEditorRules.DesignKind(p),
                Id = p.Id,
                Tint = p.Tint,
                Glow = p.Glow,
                Shape = p.Shape,
                Keep = p.Keep,
            }));
            cells.AddRange(t.Cells);
            return ShippedTemplateMatch.Placed(cells);
        }

        // A marker may share its place with the cavity it stands in, so the two are kept apart. A door listed as a block is the marker the
        // editor makes of it.
        private static Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell> Places(IEnumerable<TemplateCell> cells)
        {
            var places = new Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell>();
            foreach (var c in cells)
            {
                var cell = c;
                if (c.Kind != "marker" && ShippedTemplateMatch.IsDoor(c.Kind, c.Id))
                {
                    cell = NewWorldLook.Copy(c);
                    cell.Kind = "marker";
                }

                places[(c.X, c.Y, c.Z, cell.Kind == "marker")] = cell;
            }

            return places;
        }

        // ---------------------------------------------------------------- how the build lies on the plan

        /// <summary>The shift of the build and the surface its tokens were turned into blocks for.</summary>
        private static ((int X, int Y, int Z) At, string Surface, ModuleMaterials Materials) Lie(
            Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell> mine, Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell> plan,
            StructureTemplate shipped, TemplateLookUse use, GameContent content)
        {
            var shifts = new HashSet<(int, int, int)> { (0, 0, 0), Shift(mine.Keys, plan.Keys, onlyMarkers: false), Shift(mine.Keys, plan.Keys, onlyMarkers: true) };
            (int X, int Y, int Z) at = default;
            int most = -1;
            foreach (var (dx, dy, dz) in shifts)
            {
                int hits = 0;
                foreach (var (p, planned) in plan)
                {
                    hits += mine.TryGetValue((p.X + dx, p.Y + dy, p.Z + dz, p.Marker), out var c) && (c.Id == planned.Id || MaterialTokens.IsToken(planned.Id)) ? 1 : 0;
                }

                (most, at) = hits > most ? (hits, (dx, dy, dz)) : (most, at);
            }

            var (surface, materials) = Tokens(mine, plan, at, shipped, use, content);
            return (at, surface, materials);
        }

        private static (int X, int Y, int Z) Shift(IEnumerable<(int X, int Y, int Z, bool Marker)> mine, IEnumerable<(int X, int Y, int Z, bool Marker)> plan,
            bool onlyMarkers)
        {
            static (int X, int Y, int Z)? Corner(IEnumerable<(int X, int Y, int Z, bool Marker)> cells, bool onlyMarkers)
            {
                (int X, int Y, int Z)? low = null;
                foreach (var c in cells)
                {
                    if (c.Marker || !onlyMarkers)
                    {
                        low = low is { } l ? (Math.Min(l.X, c.X), Math.Min(l.Y, c.Y), Math.Min(l.Z, c.Z)) : (c.X, c.Y, c.Z);
                    }
                }

                return low;
            }

            return Corner(mine, onlyMarkers) is { } a && Corner(plan, onlyMarkers) is { } b ? (a.X - b.X, a.Y - b.Y, a.Z - b.Z) : default;
        }

        /// <summary>The surface whose blocks stand on all token places of the plan that no longer hold the token; "stone" when none fits
        /// better.</summary>
        private static (string Surface, ModuleMaterials Materials) Tokens(Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell> mine,
            Dictionary<(int X, int Y, int Z, bool Marker), TemplateCell> plan, (int X, int Y, int Z) at, StructureTemplate shipped, TemplateLookUse use,
            GameContent content)
        {
            var blocks = new Dictionary<(string Token, string Block), int>();
            foreach (var (p, planned) in plan)
            {
                if (MaterialTokens.IsToken(planned.Id) && mine.TryGetValue((p.X + at.X, p.Y + at.Y, p.Z + at.Z, p.Marker), out var c))
                {
                    blocks[(planned.Id, c.Id)] = blocks.TryGetValue((planned.Id, c.Id), out int n) ? n + 1 : 1;
                }
            }

            var surfaces = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var planet in content.Planets.Values)
            {
                surfaces.Add(planet.SurfaceBlock);
            }

            surfaces.Remove("stone");
            var best = ("stone", Materials: MaterialsFor(shipped, use, "stone", content));
            int most = Fits(blocks, best.Materials, content);
            foreach (string surface in surfaces)
            {
                var materials = blocks.Count == 0 ? best.Materials : MaterialsFor(shipped, use, surface, content);
                int fits = blocks.Count == 0 ? 0 : Fits(blocks, materials, content);
                (most, best) = fits > most ? (fits, (surface, materials)) : (most, best);
            }

            return best;
        }

        private static int Fits(Dictionary<(string Token, string Block), int> blocks, ModuleMaterials materials, GameContent content)
        {
            int fits = 0;
            foreach (var ((token, block), n) in blocks)
            {
                fits += block == BlockOf(token, materials, content) ? n : 0;
            }

            return fits;
        }

        private static ModuleMaterials MaterialsFor(StructureTemplate t, TemplateLookUse use, string surface, GameContent content)
            => StampStepsDescriber.MaterialsFor(new StampDesign
            {
                Target = use switch
                {
                    TemplateLookUse.Station or TemplateLookUse.StationModule => StampTarget.StationWhole,
                    TemplateLookUse.CityModule => StampTarget.CityModule,
                    TemplateLookUse.SettlementModule => StampTarget.SettlementModule,
                    TemplateLookUse.Site => t.Civilization.Length > 0 ? StampTarget.Civilization : StampTarget.Landmark,
                    _ => StampTarget.SettlementWhole,
                },
                Tier = t.Tier,
                Alien = t.IsAlienStyle,
                Surface = surface,
                Civilization = t.Civilization,
            }, content);

        private static string BlockOf(string token, ModuleMaterials materials, GameContent content)
            => content.BlockById(new BlockId(materials.Resolve(token)))?.Key ?? string.Empty;

        // ---------------------------------------------------------------- one cell

        private static bool Wears(TemplateCell c, TemplateLookCell l)
            => c.Kind == "block" && c.Id == l.Block && c.Tint == l.Tint && c.Glow == l.Glow && c.Shape == l.Shape;

        private static bool Same(TemplateCell a, TemplateCell b, string id)
            => a.Kind == b.Kind && a.Id == id && a.Tint == b.Tint && a.Glow == b.Glow && a.Shape == b.Shape;

        private static bool SameSettings(TemplateCell a, TemplateCell b)
            => a.Port == b.Port && a.Mode == b.Mode && a.Config == b.Config && a.Label == b.Label && a.Keep == b.Keep;

        /// <summary>The plan's block, dye and form in the author's cell; its place, port, keep flag and device settings stay.</summary>
        private static TemplateCell Restored(TemplateCell c, TemplateCell planned)
        {
            var cell = NewWorldLook.Copy(c);
            (cell.Id, cell.Tint, cell.Glow, cell.Shape) = (planned.Id, planned.Tint, planned.Glow, planned.Shape);
            return cell;
        }
    }
}
