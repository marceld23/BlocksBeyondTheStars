// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a flame burns on (#4518, #4521): it decides where the flame stands in its cell and how big it is.</summary>
    public enum FlameKind : byte
    {
        /// <summary>A fire cell over a bed of embers (a burning plant, a rug, oil — and a fire with no fuel stamp).</summary>
        FireGround = 0,

        /// <summary>A fire cell in a charred crown.</summary>
        FireCrown = 1,

        /// <summary>A fire cell round a charred block.</summary>
        FireBlock = 2,

        /// <summary>A lit campfire.</summary>
        Campfire = 3,

        /// <summary>A lit torch.</summary>
        Torch = 4,

        /// <summary>A lit lantern.</summary>
        Lantern = 5,
    }

    /// <summary>One flame card of a flame, in its cell's local frame (0..1 on every axis).</summary>
    public readonly struct FlameCard
    {
        public FlameCard(float x, float y, float z, float width, float height, float push, float rise = 0f, float cycle = 0f)
        {
            X = x;
            Y = y;
            Z = z;
            Width = width;
            Height = height;
            Push = push;
            Rise = rise;
            Cycle = cycle;
        }

        /// <summary>The foot of the card: the middle of its bottom edge.</summary>
        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float Width { get; }

        public float Height { get; }

        /// <summary>How far the card is moved toward the eye (blocks), so it stands in front of the thing that burns.</summary>
        public float Push { get; }

        /// <summary>0 for a standing flame. Above 0 the card is a lick: a small flame that tears off, rises this far over
        /// <see cref="Cycle"/> seconds while it shrinks and fades, and starts again.</summary>
        public float Rise { get; }

        public float Cycle { get; }
    }

    /// <summary>
    /// The numbers of the flames (#4518, #4520–#4522): how many a graphics preset draws, how much of each, and where the
    /// cards of a flame stand. The flame view (<c>FlameView.cs</c>) draws one camera-facing card per flame through the
    /// <c>BlockFlame</c> shader, nearest flames first up to the preset's budget; the richer presets add a second card and
    /// rising licks to the big flames.
    /// <list type="table">
    ///   <listheader><term>Preset</term><description>flames · cards per big flame · licks · shader</description></listheader>
    ///   <item><term>High (desktop)</term><description>512 · 2 · 2 · full</description></item>
    ///   <item><term>Medium (desktop)</term><description>320 · 2 · 1 · full</description></item>
    ///   <item><term>Low (desktop)</term><description>160 · 1 · 0 · full</description></item>
    ///   <item><term>Potato (desktop)</term><description>64 · 1 · 0 · lite</description></item>
    ///   <item><term>Browser, Low</term><description>96 · 1 · 0 · lite</description></item>
    ///   <item><term>Browser, Potato</term><description>48 · 1 · 0 · lite</description></item>
    /// </list>
    /// "Lite" is the shader's cheap path: one noise read per pixel instead of three. A fire cell beyond the budget keeps
    /// its glowing ember bed, crown or block — the mesher draws those — and only goes without the flame card. Reduced
    /// effects drops the licks and the second card on every preset. Unity-free, so the headless suite pins the table.
    /// </summary>
    public static class FlameRules
    {
        /// <summary>Flames further from the player than this are not drawn (blocks).</summary>
        public const float Reach = 44f;

        /// <summary>How often the flame view looks for flames (seconds). A fire spreads about six times a second.</summary>
        public const float ScanInterval = 0.2f;

        /// <summary>A flame that appears near the player grows in over this long (seconds).</summary>
        public const float GrowSeconds = 0.35f;

        /// <summary>A flame whose cell stopped burning shrinks out over this long (seconds).</summary>
        public const float DieSeconds = 0.3f;

        /// <summary>A flame that comes into view further away than this is simply there, without growing in (blocks).</summary>
        public const float GrowWithin = 24f;

        /// <summary>Per pixel (the shader): nothing of a flame within <see cref="NearFadeStart"/> of the eye, fully there
        /// <see cref="NearFadeLength"/> further out (blocks) — a body standing in a fire is not blinded by a card.</summary>
        public const float NearFadeStart = 0.25f, NearFadeLength = 0.6f;

        /// <summary>The largest budget any preset gets, and the most cards one flame can have: the size of the mesh.</summary>
        public const int MaxBudget = 512, MaxCardsPerFlame = 4;

        /// <summary>The tiles of the burning things that are no block (#4519, #4521): the bed of embers under a fire
        /// that burns something small, the charred leaves of a burning crown, the charred body of a burning block (the
        /// first two are cut-outs), and the torch's stick with its glowing head but without the painted flame (a
        /// cut-out). The client deals each a slot in the atlas's face band at run time (<c>LookFlames</c>), so the guard
        /// of that band counts them (<see cref="Tiles"/>).</summary>
        public const string EmbersTile = "fire_embers", CharredLeavesTile = "fire_charred_leaves", CharredTile = "fire_charred",
            TorchStickTile = "torch_stick";

        /// <summary>The four tiles above.</summary>
        public static readonly IReadOnlyList<string> Tiles = new[] { EmbersTile, CharredLeavesTile, CharredTile, TorchStickTile };

        /// <summary>The detail levels of <see cref="Detail"/>.</summary>
        public const int DetailPlain = 0, DetailTwoCards = 1, DetailLicks = 2, DetailTwoLicks = 3;

        /// <summary>How many flames the preset draws (0 Potato, 1 Low, 2 Medium, 3 High), nearest first. The browser
        /// offers Potato and Low only; a higher preset there reads as Low.</summary>
        public static int Budget(int preset, bool browser)
        {
            if (browser)
            {
                return preset <= 0 ? 48 : 96;
            }

            return preset <= 0 ? 64 : preset == 1 ? 160 : preset == 2 ? 320 : MaxBudget;
        }

        /// <summary>How much of a big flame the preset draws: <see cref="DetailPlain"/> one card (Potato, Low, the browser,
        /// and every preset under Reduced effects), <see cref="DetailLicks"/> two cards and one lick (Medium),
        /// <see cref="DetailTwoLicks"/> two cards and two licks (High).</summary>
        public static int Detail(int preset, bool browser, bool reducedEffects)
        {
            if (browser || reducedEffects || preset <= 1)
            {
                return DetailPlain;
            }

            return preset == 2 ? DetailLicks : DetailTwoLicks;
        }

        /// <summary>True when the preset takes the shader's cheap path: Potato and the browser.</summary>
        public static bool Lite(int preset, bool browser) => browser || preset <= 0;

        /// <summary>The kind a fire cell burns as, from its fuel stamp (<see cref="FireFuel"/>).</summary>
        public static FlameKind FireKind(int shapeDescriptor) => FireFuel.FromStamp(shapeDescriptor) switch
        {
            FireFuelKind.Crown => FlameKind.FireCrown,
            FireFuelKind.Block => FlameKind.FireBlock,
            _ => FlameKind.FireGround,
        };

        /// <summary>
        /// Appends the cards of one flame to <paramref name="cards"/>. <paramref name="hash"/> is the cell's hash: it
        /// places the second card and the licks. <paramref name="mount"/> is the light's mount for a torch or lantern
        /// (<c>PropShapes.LightMountOf</c>); <paramref name="slab"/> says a campfire sits on its half-height form.
        /// </summary>
        public static void AppendCards(List<FlameCard> cards, FlameKind kind, int detail, int hash, int mount = -1, bool slab = true)
        {
            float jx = (((hash >> 4) & 0xFF) / 255f) - 0.5f, jz = (((hash >> 12) & 0xFF) / 255f) - 0.5f;
            switch (kind)
            {
                case FlameKind.Torch:
                    {
                        var p = LightMountGeometry.FlamePoint(false, mount);
                        cards.Add(new FlameCard(p.X, p.Y, p.Z, 0.27f, 0.44f, 0f));
                        return;
                    }

                case FlameKind.Lantern:
                    {
                        // The lantern keeps its painted glass; the small flame stands in front of it (its rosette's planes
                        // reach StandingHalfWidth out from the axis the flame is on).
                        var p = LightMountGeometry.FlamePoint(true, mount);
                        cards.Add(new FlameCard(p.X, p.Y, p.Z, 0.12f, 0.16f, LightMountGeometry.StandingHalfWidth + 0.03f));
                        return;
                    }

                case FlameKind.Campfire:
                    {
                        float top = slab ? 0.5f : 1f;
                        cards.Add(new FlameCard(0.5f, top - 0.06f, 0.5f, 0.8f, 1.05f, 0f));
                        if (detail >= DetailTwoCards)
                        {
                            cards.Add(new FlameCard(0.5f + (jx * 0.3f), top - 0.04f, 0.5f + (jz * 0.3f), 0.5f, 0.7f, 0f));
                        }

                        if (detail >= DetailLicks)
                        {
                            cards.Add(new FlameCard(0.5f - (jx * 0.2f), top + 0.55f, 0.5f - (jz * 0.2f), 0.26f, 0.36f, 0f, 0.9f, 1.1f));
                        }

                        return;
                    }

                case FlameKind.FireCrown:
                    // In front of the charred shell, and a second flame out of its top.
                    cards.Add(new FlameCard(0.5f, 0.04f, 0.5f, 1.15f, 1.5f, 0.56f));
                    AppendExtras(cards, detail, 0.5f + (jx * 0.3f), 0.8f, 0.5f + (jz * 0.3f), 0.85f, 0.95f, jx, jz, 1.5f);
                    return;

                case FlameKind.FireBlock:
                    // Licking up the front of the charred block, and a second flame on top of it.
                    cards.Add(new FlameCard(0.5f, 0f, 0.5f, 1.25f, 1.6f, 0.62f));
                    AppendExtras(cards, detail, 0.5f + (jx * 0.3f), 0.97f, 0.5f + (jz * 0.3f), 0.85f, 0.9f, jx, jz, 1.6f);
                    return;

                default:
                    cards.Add(new FlameCard(0.5f, 0.02f, 0.5f, 1.05f, 1.45f, 0f));
                    AppendExtras(cards, detail, 0.5f + (jx * 0.44f), 0.02f, 0.5f + (jz * 0.44f), 0.7f, 0.95f, jx, jz, 1.1f);
                    return;
            }
        }

        /// <summary>The second card of a big flame and its licks, by the detail level.</summary>
        private static void AppendExtras(List<FlameCard> cards, int detail, float x, float y, float z, float width, float height,
            float jx, float jz, float lickFrom)
        {
            if (detail >= DetailTwoCards)
            {
                cards.Add(new FlameCard(x, y, z, width, height, 0f));
            }

            if (detail >= DetailLicks)
            {
                cards.Add(new FlameCard(0.5f - (jx * 0.5f), lickFrom, 0.5f - (jz * 0.5f), 0.34f, 0.46f, 0f, 1.1f, 0.95f));
            }

            if (detail >= DetailTwoLicks)
            {
                cards.Add(new FlameCard(0.5f + (jz * 0.5f), lickFrom - 0.25f, 0.5f - (jx * 0.5f), 0.28f, 0.4f, 0f, 1.3f, 1.25f));
            }
        }
    }
}
