// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the drawn position lights of a hull sit: red to port, green to starboard, white at the stern, in hull cells. They follow the
    /// forms of the blocks and not only their cells: a roof edge may be a slope and a wing lamp half a block high, and a light a
    /// block above either would float. Small ship parts (a vent, an antenna, a pipe, a light strip) never carry one. No Unity, tested
    /// headless; the picture is <c>ShipNavLights</c>.
    /// </summary>
    public static class HullLampPlaces
    {
        /// <summary>How far the stern light stands over the surface under it.</summary>
        public const float SternLift = 0.12f;

        /// <summary>The same for a side light on a block that is no lamp, and how far a side light sits outward of its block's middle.</summary>
        private const float SideLift = 0.05f, SideOut = 0.15f;

        /// <summary>The three places of a hull; false when it has no cell. Among blocks that lie equally far out <paramref name="middle"/>
        /// (the hull's own) decides, so both wing lamps sit on the same line.</summary>
        public static bool TryFind(IReadOnlyCollection<HullCell> cells, GameContent content, Vector3 middle,
            out Vector3 port, out Vector3 starboard, out Vector3 stern)
        {
            port = starboard = stern = default;
            var hull = new Dictionary<(int X, int Y, int Z), HullCell>();
            foreach (var c in cells)
            {
                if (c.Block != 0)
                {
                    hull[(c.X, c.Y, c.Z)] = c;
                }
            }

            if (hull.Count == 0)
            {
                return false;
            }

            port = Side(hull, content, middle, -1);
            starboard = Side(hull, content, middle, 1);
            stern = Stern(hull, middle);
            return true;
        }

        // ---------------------------------------------------------------- the sides

        private static Vector3 Side(Dictionary<(int X, int Y, int Z), HullCell> hull, GameContent content, Vector3 middle, int outward)
        {
            HullCell? best = null;
            var bestRank = (Part: 0, Out: 0, NoLamp: 0, Off: 0f);
            foreach (var c in hull.Values)
            {
                var at = new Vector3(c.X + 0.5f, c.Y + 0.5f, c.Z + 0.5f) - middle;
                var rank = (Part: IsSmallPart(c.Shape) ? 1 : 0, Out: -outward * c.X, NoLamp: IsLamp(c, content) ? 0 : 1, Off: Math.Abs(at.Z) + Math.Abs(at.Y));
                if (best == null || rank.CompareTo(bestRank) < 0)
                {
                    best = c;
                    bestRank = rank;
                }
            }

            var cell = best!.Value;
            var (min, max) = BoxOf(cell.Shape);
            var corner = new Vector3(cell.X, cell.Y, cell.Z);
            var centre = corner + ((min + max) * 0.5f);
            var side = new Vector3(outward, 0f, 0f);
            if (IsLamp(cell, content) && !ShapeCode.IsCube(cell.Shape))
            {
                return centre + (side * Math.Min(SideOut, (max.X - min.X) * 0.25f)); // the lens lies round the lamp itself
            }

            // On top where nothing stands there: that is where a wing carries its lamp and where the flight camera sees it; else on the side.
            return hull.ContainsKey((cell.X, cell.Y + 1, cell.Z))
                ? centre + (side * (((max.X - min.X) * 0.5f) + SternLift))
                : new Vector3(centre.X + (outward * SideOut), corner.Y + max.Y + SideLift, centre.Z);
        }

        private static bool IsLamp(in HullCell cell, GameContent content)
            => content.BlockById(new BlockId(cell.Block))?.Key.StartsWith("light_", StringComparison.Ordinal) == true;

        // ---------------------------------------------------------------- the stern

        /// <summary>The highest place far astern: on a cube or a slope with nothing over it, by the height of its real surface. A slope at the
        /// roof's rear edge comes before the flat roof behind it. Two blocks beside the hull's middle line carry it between them. On a pair of
        /// fins with a gap between them neither tip may have it alone: then the highest place on the middle line does.</summary>
        private static Vector3 Stern(Dictionary<(int X, int Y, int Z), HullCell> hull, Vector3 middle, bool onMiddle = false)
        {
            (int X, int Y, int Z) best = default;
            float bestTop = 0f;
            var bestRank = (Covered: 2, Reach: 0f, Aft: 0, Off: 0f);
            foreach (var kv in hull)
            {
                var (x, y, z) = kv.Key;
                if (onMiddle && Math.Abs(x + 0.5f - middle.X) > 0.75f)
                {
                    continue;
                }

                float top = TopAtMiddle(kv.Value.Shape);
                bool free = top > 0f && !IsSmallPart(kv.Value.Shape) && !hull.ContainsKey((x, y + 1, z));
                float height = top > 0f ? top : 1f;
                var rank = (Covered: free ? 0 : 1, Reach: ((z + 0.5f) * 0.5f) - (y + height), Aft: z, Off: Math.Abs(x + 0.5f - middle.X));
                if (rank.CompareTo(bestRank) < 0)
                {
                    best = kv.Key;
                    bestTop = height;
                    bestRank = rank;
                }
            }

            float across = best.X + 0.5f;
            int twin = (int)Math.Round((2f * middle.X) - best.X - 1f);
            if (hull.TryGetValue((twin, best.Y, best.Z), out var other)
                && !hull.ContainsKey((twin, best.Y + 1, best.Z)) && Math.Abs(TopAtMiddle(other.Shape) - bestTop) < 0.01f)
            {
                int apart = Math.Abs(twin - best.X);
                if (apart == 1)
                {
                    across = Math.Max(best.X, twin);
                }
                else if (apart > 1 && !hull.ContainsKey(((int)Math.Floor(middle.X), best.Y, best.Z))
                    && hull.Keys.Any(k => Math.Abs(k.X + 0.5f - middle.X) <= 0.75f))
                {
                    return Stern(hull, middle, onMiddle: true);
                }
            }

            return new Vector3(across, best.Y + bestTop + SternLift, best.Z + 0.5f);
        }

        // ---------------------------------------------------------------- the forms

        /// <summary>The small ship parts (#4765) stand on the hull and are no part of its outline.</summary>
        private static bool IsSmallPart(int shape) => (BlockShape)ShapeCode.ShapeOf(shape) is BlockShape.HullVent or BlockShape.Antenna
            or BlockShape.PipeRun or BlockShape.RunningLight;

        /// <summary>How high the surface of a form stands over the middle of its cell's floor, 0..1; 0 = no even surface a light could sit
        /// on.</summary>
        internal static float TopAtMiddle(int shape)
        {
            if (ShapeCode.IsCube(shape))
            {
                return 1f;
            }

            for (int i = 16; i > 0; i--)
            {
                if (Fills(shape, new Vector3(0.5f, i / 16f, 0.5f)))
                {
                    return i / 16f;
                }
            }

            return 0f;
        }

        /// <summary>Whether a point of the cell lies in a slope, a slab or a player's own form (which counts as the whole cell).</summary>
        private static bool Fills(int descriptor, Vector3 p)
        {
            const float eps = 1e-4f;
            var x = BlockShapeFacts.Turn(descriptor, 1, 0, 0);
            var y = BlockShapeFacts.Turn(descriptor, 0, 1, 0);
            var z = BlockShapeFacts.Turn(descriptor, 0, 0, 1);
            var q = p - new Vector3(0.5f);
            float lx = 0.5f + (q.X * x.X) + (q.Y * x.Y) + (q.Z * x.Z);
            float ly = 0.5f + (q.X * y.X) + (q.Y * y.Y) + (q.Z * y.Z) - eps;
            float lz = 0.5f + (q.X * z.X) + (q.Y * z.Y) + (q.Z * z.Z);
            int shape = ShapeCode.ShapeOf(descriptor);
            return (BlockShape)shape switch
            {
                BlockShape.Ramp => ly <= lz,
                BlockShape.LowRamp => ly <= lz * 0.5f,
                BlockShape.CornerRamp => ly <= Math.Min(lx, lz),
                BlockShape.InnerCornerRamp => ly <= Math.Max(lx, lz),
                BlockShape.Slab => ly <= 0.5f,
                BlockShape.Panel => ly <= 0.25f,
                _ => ShapeCode.IsCustomShape(shape),
            };
        }

        /// <summary>The box round a form in its cell (0..1), turned as the block stands.</summary>
        internal static (Vector3 Min, Vector3 Max) BoxOf(int descriptor)
        {
            var (min, max) = LocalBox(ShapeCode.ShapeOf(descriptor));
            var a = Turned(descriptor, min);
            var b = Turned(descriptor, max);
            return (Vector3.Min(a, b), Vector3.Max(a, b));
        }

        private static Vector3 Turned(int descriptor, Vector3 p)
        {
            var x = BlockShapeFacts.Turn(descriptor, 1, 0, 0);
            var y = BlockShapeFacts.Turn(descriptor, 0, 1, 0);
            var z = BlockShapeFacts.Turn(descriptor, 0, 0, 1);
            var q = p - new Vector3(0.5f);
            return new Vector3(0.5f) + (q.X * new Vector3(x.X, x.Y, x.Z)) + (q.Y * new Vector3(y.X, y.Y, y.Z)) + (q.Z * new Vector3(z.X, z.Y, z.Z));
        }

        private static (Vector3 Min, Vector3 Max) LocalBox(int shape)
        {
            if (BuiltInBitmapForms.TryGetVoxels(shape, out string voxels))
            {
                var min = Vector3.One;
                var max = Vector3.Zero;
                foreach (var b in CustomShape.Merge(voxels))
                {
                    min = Vector3.Min(min, new Vector3(b.X0, b.Y0, b.Z0) / b.Grid);
                    max = Vector3.Max(max, new Vector3(b.X1, b.Y1, b.Z1) / b.Grid);
                }

                return (min, max);
            }

            return (BlockShape)shape switch
            {
                BlockShape.Slab or BlockShape.LowRamp => (Vector3.Zero, new Vector3(1f, 0.5f, 1f)),
                BlockShape.Panel => (Vector3.Zero, new Vector3(1f, 0.25f, 1f)),
                BlockShape.Sheet => (Vector3.Zero, new Vector3(1f, 0.0625f, 1f)),
                BlockShape.Post => (new Vector3(0.3f, 0f, 0.3f), new Vector3(0.7f, 1f, 0.7f)),
                BlockShape.Beam => (new Vector3(0f, 0.35f, 0.35f), new Vector3(1f, 0.65f, 0.65f)),
                BlockShape.QuarterCube => (Vector3.Zero, new Vector3(0.5f)),
                BlockShape.Pot => (new Vector3(0.24f, 0f, 0.24f), new Vector3(0.76f, 0.5f, 0.76f)),
                _ => (Vector3.Zero, Vector3.One),
            };
        }
    }
}
