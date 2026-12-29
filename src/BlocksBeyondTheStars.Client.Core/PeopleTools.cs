// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a person shows in the hand for each hint the server sends (<c>NetNpc.Held</c>, #1869) — the one table for it
    /// (#4758). Four hints show the model of the player's own item (<see cref="Entry.Item"/>: the guard's machete, the
    /// doctor's medkit, the miner's pickaxe, the streamer's camera), eight a model of their own that is no item
    /// (<c>data/people_tools.json</c>, #4759). The woodcutter's axe and the hunter's bow have their own shapes
    /// (<see cref="HeldItemShapes.NpcToolParts"/>).
    /// <para>The hint itself never changes: the swing's pace, the work sounds, the sparks and the lantern's light go by it
    /// (<see cref="NpcWorkTools"/>). <see cref="Entry.Kind"/> and <see cref="Entry.Tint"/> are the simple shape, drawn
    /// on Potato and whenever a model is missing.</para>
    /// Unity-free, so the headless suite checks every hint; <c>NpcView.HoldPeopleTool</c> draws it.
    /// </summary>
    public static class PeopleTools
    {
        /// <summary>One hint's look.</summary>
        public readonly struct Entry
        {
            public Entry(string kind, float r, float g, float b, string? item = null)
            {
                Kind = kind;
                Tint = new HeldItemShapes.Rgb(r, g, b);
                Item = item;
            }

            /// <summary>The kind (<c>HeldItem.Kind</c>) of the simple shape.</summary>
            public string Kind { get; }

            /// <summary>The colour of the simple shape.</summary>
            public HeldItemShapes.Rgb Tint { get; }

            /// <summary>The player's item whose model this hint shows; null for a model of its own.</summary>
            public string? Item { get; }
        }

        /// <summary>The kind of a hint that puts nothing into the hand.</summary>
        public const string NoKind = "None";

        /// <summary>The kind (<c>HeldItem.Kind</c>) of the simple box that basket, book and leash are.</summary>
        public const string PlainToolKind = "Tool";

        /// <summary>How far (metres) a tool may reach from the middle of the hand towards the leg. The hand hangs beside the
        /// thigh; a wider model is carried that much further out (<see cref="ClearOfTheLeg"/>).</summary>
        public const float ReachInwards = 0.08f;

        /// <summary>Where the glass of the night watch's lantern hangs on a standing person, in the figure's own space (metres,
        /// x to its right, z forward): its light shines from there.</summary>
        public static readonly Vector3 LanternGlass = new Vector3(0.39f, 0.39f, 0.2f);

        private static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>(StringComparer.Ordinal)
        {
            ["blade"] = new Entry("Blade", 0.80f, 0.84f, 0.90f, "machete"),                                   // guards, the arms dealer
            ["npc_medkit"] = new Entry(HeldItemShapes.GadgetKind, 0.35f, 1f, 0.55f, "field_medkit"),          // the doctor, the pharmacist
            ["npc_pickaxe"] = new Entry(HeldWorkTools.HammerKind, 0.55f, 0.57f, 0.60f, "wood_pickaxe"),       // the blockfarmer, the miner
            ["npc_camera"] = new Entry(HeldItemShapes.GadgetKind, 0.95f, 0.45f, 0.85f, "camera"),             // the streamer
            ["npc_hammer"] = new Entry(HeldWorkTools.HammerKind, 0.50f, 0.52f, 0.56f),                        // the craftsman
            ["npc_hoe"] = new Entry(HeldWorkTools.HoeKind, 0.62f, 0.64f, 0.68f),                              // the gardener
            [NpcWorkTools.Broom] = new Entry(HeldWorkTools.HoeKind, 0.78f, 0.66f, 0.36f),                     // whoever sweeps at home
            [NpcWorkTools.Basket] = new Entry(PlainToolKind, 0.72f, 0.52f, 0.28f),                            // the grocer, the gatherer
            ["npc_book"] = new Entry(PlainToolKind, 0.45f, 0.30f, 0.62f),                                     // the sage, the teacher, the mayor
            ["npc_leash"] = new Entry(PlainToolKind, 0.50f, 0.34f, 0.20f),                                    // the tamer
            ["npc_microphone"] = new Entry("Scanner", 0.45f, 0.65f, 1f),                                      // the reporter
            [NpcWorkTools.Lantern] = new Entry(HeldItemShapes.GadgetKind, 1f, 0.82f, 0.42f),                  // the night watch
            [NpcWorkTools.Axe] = new Entry(HeldItemShapes.AxeKind, 0.62f, 0.64f, 0.68f),                      // the woodcutter
            [NpcWorkTools.Bow] = new Entry(HeldItemShapes.BowKind, 0.58f, 0.38f, 0.19f),                      // the hunter
            [NpcWorkTools.CrateSeat] = new Entry(NoKind, 1f, 1f, 1f),                                         // drawn under the figure
        };

        /// <summary>Every hint in the table.</summary>
        public static IReadOnlyCollection<string> Hints => Table.Keys;

        /// <summary>The look of a hint; nothing in the hand for none and for one this client does not know.</summary>
        public static Entry For(string? held)
            => held != null && Table.TryGetValue(held, out var entry) ? entry : new Entry(NoKind, 1f, 1f, 1f);

        /// <summary>
        /// The model a hint shows: its item's, or its own from <c>data/people_tools.json</c>, moved clear of the leg. Null
        /// without one (the axe, the bow, a content without the data) — the simple shape is drawn then.
        /// </summary>
        public static IReadOnlyList<HeldModelPart>? ModelFor(GameContent? content, string? held)
        {
            if (content == null || held == null || !Table.TryGetValue(held, out var entry))
            {
                return null;
            }

            var model = entry.Item != null ? content.GetItem(entry.Item)?.HeldModel : content.GetPeopleTool(held)?.HeldModel;
            return model == null ? null : ClearOfTheLeg(model);
        }

        /// <summary><paramref name="model"/> moved outwards until it reaches no further towards the leg than
        /// <see cref="ReachInwards"/> (the medkit, a little wider than a hand); a narrower one as it is. Null when no part of
        /// it can be drawn.</summary>
        public static IReadOnlyList<HeldModelPart>? ClearOfTheLeg(IReadOnlyList<HeldModelPart> model)
        {
            float inner = float.MaxValue;
            foreach (var part in model)
            {
                if (part != null && part.IsValid())
                {
                    inner = Math.Min(inner, part.P[0] - (part.S[0] * 0.5f));
                }
            }

            if (inner == float.MaxValue)
            {
                return null;
            }

            float shift = -ReachInwards - inner;
            if (shift <= 0f)
            {
                return model;
            }

            var moved = new List<HeldModelPart>(model.Count);
            foreach (var part in model)
            {
                if (part != null && part.IsValid())
                {
                    moved.Add(new HeldModelPart { P = new[] { part.P[0] + shift, part.P[1], part.P[2] }, S = part.S, C = part.C, G = part.G, M = part.M, F = part.F });
                }
            }

            return moved;
        }

        /// <summary>The parts of a model for the three kinds no item has (hoe, hammer and the simple tool) with the forms of
        /// every official model; null for any other kind and without a drawable part.</summary>
        public static List<HeldItemShapes.Part>? Parts(string kind, HeldItemShapes.Rgb tint, IReadOnlyList<HeldModelPart>? model)
            => kind is HeldWorkTools.HoeKind or HeldWorkTools.HammerKind or PlainToolKind ? HeldItemShapes.OwnParts(kind, tint, model) : null;
    }
}
