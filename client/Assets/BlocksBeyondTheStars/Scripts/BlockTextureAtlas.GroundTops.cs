// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- ground tops
    //
    // Sandstone's tile shows the rock's layers lying one above the other. That is right on a wall and wrong on the ground,
    // where every block showed the same stripes in the same direction: a desert floor read as wooden boards. Its top and
    // bottom get a cap tile, like the log's end grain, but of plain sand grain, and the mesher turns it by quarters. The
    // grain is made from the block's own colours, so its mean is the mean of the sides and of the far terrain
    // (AverageColor). Its largest form is 8 px, one micro cube of the terrain forms.
    // A tile a player painted (the local pack or the world layer) stays on all six sides as painted.
    public sealed partial class BlockTextureAtlas
    {
        private const string GroundTopKey = "sandstone";

        /// <summary>How strong the layers stay on the sides (1 = as in the bundled tile).</summary>
        private const float LayerShare = 0.7f;

        /// <summary>The grain's strength (standard deviation) as a share of the span from the tile's darkest to its brightest
        /// fifth: between the calm sand tile and the stone tile.</summary>
        private const float GrainShare = 0.17f;

        private ushort _groundTopId;

        /// <summary>Whether the block's cap tile is turned by quarters from cell to cell: ground without a direction, unlike a
        /// log's rings.</summary>
        public bool TurnsCapTile(ushort id) => id != 0 && id == _groundTopId;

        /// <summary>A painted ground block wears its painting on every face, so its cap tile is out of use.</summary>
        private bool WearsPaintingOnly(ushort id) => id == _groundTopId && IsPlayerSlot(id);

        /// <summary>Paints a block's cap tile into its slot: sand grain for the ground block, end grain for a trunk.</summary>
        private void PaintCap(BlockDefinition def, ushort slot)
        {
            ushort id = def.NumericId.Value;
            if (def.Key == GroundTopKey)
            {
                _groundTopId = id;
                PaintGroundTop(id, slot);
            }
            else
            {
                PaintEndGrain(id, slot);
            }
        }

        /// <summary>Softens the layers of the freshly painted tile and paints the cap tile from its colours.</summary>
        private void PaintGroundTop(ushort baseId, ushort slot)
        {
            int sx = (baseId % Cols) * Tile, sy = (baseId / Cols) * Tile;
            int dx = (slot % Cols) * Tile, dy = (slot / Cols) * Tile;
            var side = Texture.GetPixels(sx, sy, Tile, Tile);
            if (IsPlayerSlot(baseId))
            {
                Texture.SetPixels(dx, dy, Tile, Tile, side); // chunks meshed before the repaint still show this slot
                MarkSlot(slot, true, true);
                return;
            }

            var (mean, span) = ToneSpan(side);
            var grain = SandGrain();
            var top = new Color[side.Length];
            for (int i = 0; i < side.Length; i++)
            {
                float a = side[i].a;
                top[i] = Opaque(mean + (span * (grain[i] * GrainShare)), a);
                side[i] = Opaque(Color.LerpUnclamped(mean, side[i], LayerShare), a);
            }

            Texture.SetPixels(sx, sy, Tile, Tile, side);
            Texture.SetPixels(dx, dy, Tile, Tile, top);
            MarkSlot(slot, IsCalmSlot(baseId), false);
        }

        private static Color Opaque(Color c, float a) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), a);

        /// <summary>A tile's mean colour and the way from the mean of its darkest fifth to that of its brightest.</summary>
        private static (Color Mean, Color Span) ToneSpan(Color[] px)
        {
            var lum = new float[px.Length];
            var order = new int[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                lum[i] = (0.299f * px[i].r) + (0.587f * px[i].g) + (0.114f * px[i].b);
                order[i] = i;
            }

            System.Array.Sort(lum, order);
            int fifth = px.Length / 5;
            Color all = Color.clear, dark = Color.clear, bright = Color.clear;
            for (int i = 0; i < order.Length; i++)
            {
                Color c = px[order[i]];
                all += c;
                dark += i < fifth ? c : Color.clear;
                bright += i >= order.Length - fifth ? c : Color.clear;
            }

            return (all / px.Length, (bright - dark) / fifth);
        }

        /// <summary>Soft sand grain that wraps at the tile's edges, with mean 0 and standard deviation 1.</summary>
        private static float[] SandGrain()
        {
            var rng = new System.Random(Hash(GroundTopKey));
            var sum = new float[Tile * Tile];
            AddGrain(sum, rng, 4, 0.60f); // a lattice of 4 px draws forms of up to 8 px
            AddGrain(sum, rng, 2, 0.45f);
            AddGrain(sum, rng, 1, 0.22f);

            float mean = 0f, square = 0f;
            foreach (float v in sum)
            {
                mean += v / sum.Length;
            }

            foreach (float v in sum)
            {
                square += (v - mean) * (v - mean) / sum.Length;
            }

            float scale = 1f / Mathf.Max(Mathf.Sqrt(square), 1e-4f);
            for (int i = 0; i < sum.Length; i++)
            {
                sum[i] = (sum[i] - mean) * scale;
            }

            return sum;
        }

        /// <summary>Adds one octave of value noise on a lattice of <paramref name="step"/> px.</summary>
        private static void AddGrain(float[] sum, System.Random rng, int step, float weight)
        {
            int n = Tile / step;
            var lattice = new float[n * n];
            for (int i = 0; i < lattice.Length; i++)
            {
                lattice[i] = (((float)rng.NextDouble() * 2f) - 1f) * weight;
            }

            for (int y = 0; y < Tile; y++)
            {
                int y0 = y / step, y1 = (y0 + 1) % n;
                float ty = Mathf.SmoothStep(0f, 1f, ((y % step) + 0.5f) / step);
                for (int x = 0; x < Tile; x++)
                {
                    int x0 = x / step, x1 = (x0 + 1) % n;
                    float tx = Mathf.SmoothStep(0f, 1f, ((x % step) + 0.5f) / step);
                    sum[(y * Tile) + x] += Mathf.Lerp(
                        Mathf.Lerp(lattice[(y0 * n) + x0], lattice[(y0 * n) + x1], tx),
                        Mathf.Lerp(lattice[(y1 * n) + x0], lattice[(y1 * n) + x1], tx), ty);
                }
            }
        }
    }
}
