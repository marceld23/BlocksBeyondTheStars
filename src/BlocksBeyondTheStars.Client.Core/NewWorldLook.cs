// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4820: the structure editor's switch "As in a new world". The editor always holds the plain plan; a world of
    /// <see cref="Generation"/> lays the look of refined structures over it when it builds. This makes the cells the switch shows, out of
    /// a copy: the design, its material tokens as blocks, and the look's cells on top. Markers, ports, keep flags, cavities and device
    /// settings stay where they are. Unity-free, so the headless suite can hold it against the world's own build.
    /// </summary>
    public static class NewWorldLook
    {
        /// <summary>The terrain generation the switch builds with.</summary>
        public const int Generation = WorldDescription.RefinedStructuresGeneration;

        /// <summary>How a design of <paramref name="target"/> stands in the world, for its look.</summary>
        public static TemplateLookUse UseOf(StampTarget target) => target switch
        {
            StampTarget.SettlementWhole => TemplateLookUse.Settlement,
            StampTarget.SettlementModule => TemplateLookUse.SettlementModule,
            StampTarget.CityModule => TemplateLookUse.CityModule,
            StampTarget.StationWhole => TemplateLookUse.Station,
            StampTarget.StationModule => TemplateLookUse.StationModule,
            StampTarget.Landmark or StampTarget.Civilization => TemplateLookUse.Site,
            _ => TemplateLookUse.None,
        };

        /// <summary>Whether the editor offers the switch: not for an underground settlement or a module of an underground
        /// <paramref name="kit"/> (they get no look of this kind) nor a giant ship (its wreck preview shows its own).</summary>
        public static bool Shows(StampTarget target, StructureKit? kit = null)
            => StructureStampRules.IsEntry(target) || (UseOf(target) != TemplateLookUse.None && kit is not { Underground: true });

        /// <summary>The key whose hand list (<c>data/structure_trims</c>) the design wears: the shipped template it started from, else its
        /// own. A landmark or a civilization's piece names its original only in <paramref name="loadedFrom"/>
        /// (<c>landmark:copy:porta_nigra</c>).</summary>
        public static string KeyOf(string? basedOn, string? loadedFrom, string? key)
        {
            if (!string.IsNullOrEmpty(basedOn))
            {
                return basedOn!;
            }

            string from = loadedFrom ?? string.Empty;
            bool site = from.StartsWith("landmark:", StringComparison.Ordinal) || from.StartsWith("civilization:", StringComparison.Ordinal);
            return site ? from.Substring(from.LastIndexOf(':') + 1) : key ?? string.Empty;
        }

        /// <summary>The cells of <paramref name="design"/> as a new world builds it intact. <paramref name="design"/> is the editor's own
        /// throwaway template under the key of <see cref="KeyOf"/>; its box may grow to the box of the shipped template of that key (some
        /// have a free row on top, which a coping needs). <paramref name="changed"/>: how many cells the look changed or added.</summary>
        public static List<TemplateCell> Cells(StructureTemplate design, StampTarget target, ModuleMaterials materials, string surface, GameContent content,
            out int changed)
        {
            GrowToShipped(design, target, content);
            var look = new Dictionary<(int, int, int), TemplateLookCell>();
            foreach (var c in TemplateLook.Cells(design, UseOf(target), materials, surface, content))
            {
                look[(c.X, c.Y, c.Z)] = c;
            }

            changed = 0;
            var cells = new List<TemplateCell>(design.Cells.Count + look.Count);
            foreach (var c in design.Cells)
            {
                var copy = Copy(c);
                bool worn = look.Remove((c.X, c.Y, c.Z), out var l);
                if (worn && c.Kind == "block")
                {
                    (copy.Id, copy.Tint, copy.Glow, copy.Shape) = (l.Block, l.Tint, l.Glow, l.Shape);
                    changed++;
                }
                else if (c.Kind == "block" && MaterialTokens.IsToken(c.Id))
                {
                    copy.Id = content.BlockById(new BlockId(materials.Resolve(c.Id)))?.Key ?? c.Id;
                }

                cells.Add(copy);
            }

            foreach (var l in look.Values)
            {
                if (l.Added)
                {
                    cells.Add(new TemplateCell { X = l.X, Y = l.Y, Z = l.Z, Id = l.Block, Tint = l.Tint, Glow = l.Glow, Shape = l.Shape });
                    changed++;
                }
            }

            return cells;
        }

        internal static TemplateCell Copy(TemplateCell c) => new()
        {
            X = c.X,
            Y = c.Y,
            Z = c.Z,
            Kind = c.Kind,
            Id = c.Id,
            Keep = c.Keep,
            Tint = c.Tint,
            Glow = c.Glow,
            Shape = c.Shape,
            Port = c.Port,
            Mode = c.Mode,
            Config = c.Config,
            Label = c.Label,
        };

        private static void GrowToShipped(StructureTemplate design, StampTarget target, GameContent content)
        {
            IReadOnlyList<StructureTemplate> pool = target switch
            {
                StampTarget.Landmark => content.Landmarks,
                StampTarget.Civilization => content.CivilizationTemplates,
                _ => StructureStampRules.IsStation(target) ? content.StationTemplates : content.SettlementTemplates,
            };
            foreach (var t in pool)
            {
                if (t.Key == design.Key && !t.IsSource)
                {
                    design.Width = Math.Max(design.Width, t.Width);
                    design.Height = Math.Max(design.Height, t.Height);
                    design.Length = Math.Max(design.Length, t.Length);
                    return;
                }
            }
        }
    }
}
