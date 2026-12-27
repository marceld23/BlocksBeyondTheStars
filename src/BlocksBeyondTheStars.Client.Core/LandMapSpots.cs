// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where things stand on the landing map (#4727): the whole body as one strip, longitude across and latitude up, both round
    /// the world. Corners are the top-left of a square marker, relative to the strip, moved inside it at its edge. Unity-free,
    /// unit-tested headless.
    /// </summary>
    public static class LandMapSpots
    {
        /// <summary>The square of a pad's marker and of a base's.</summary>
        public const float PadSize = 40f;

        /// <summary>The disc of a fragment signal: 25 pixels on a 1280×720 screen.</summary>
        public const float SignalSize = 30f;

        /// <summary>The gap between a pad and a signal that had to step aside.</summary>
        private const float Gap = 2f;

        /// <summary>How much nearer the place under a pad has to be before a signal takes it.</summary>
        private const float CaptionCost = 20f;

        /// <summary>The corner of a marker of <paramref name="size"/> whose middle stands on a world column.</summary>
        public static (float X, float Y) Corner(double worldX, double worldZ, int circumference, float mapW, float mapH, float size)
        {
            int lat = WorldConstants.LatitudePeriodFor(circumference);
            if (lat <= 0)
            {
                return (0f, 0f);
            }

            double u = WorldConstants.WrapX(worldX, circumference) / circumference;
            double north = 0.5 + (WorldConstants.WrapZ(worldZ, circumference) / lat);
            return (Inside((float)(u * mapW) - (size * 0.5f), mapW - size),
                Inside((float)((1.0 - north) * mapH) - (size * 0.5f), mapH - size));
        }

        /// <summary>The corners of every pad marker the map draws: one per communal pad and one per base.</summary>
        public static List<(float X, float Y)> PadCorners(NetLandingPad[]? pads, int circumference, float mapW, float mapH)
        {
            var corners = new List<(float X, float Y)>();
            foreach (var p in BasePadView.Communal(pads))
            {
                corners.Add(Corner(p.X, p.Z, circumference, mapW, mapH, PadSize));
            }

            foreach (var g in BasePadView.GroupByBase(pads))
            {
                corners.Add(Corner(g.BaseX, g.BaseZ, circumference, mapW, mapH, PadSize));
            }

            return corners;
        }

        /// <summary>The corner of a fragment signal. A pad's marker covers a few hundred blocks and would hide the signals nearest
        /// to it: such a signal stands at the pad's nearest free edge instead, below only when that is clearly nearer, for the
        /// pad's captions hang there.</summary>
        public static (float X, float Y) SignalCorner(double worldX, double worldZ, int circumference, float mapW, float mapH,
            IReadOnlyList<(float X, float Y)> pads)
        {
            var at = Corner(worldX, worldZ, circumference, mapW, mapH, SignalSize);
            if (Clear(at, pads))
            {
                return at;
            }

            var best = at;
            float bestCost = float.MaxValue;
            foreach (var pad in pads)
            {
                if (Clear(at, new[] { pad }))
                {
                    continue;
                }

                Consider((pad.X - SignalSize - Gap, at.Y), 0f);
                Consider((pad.X + PadSize + Gap, at.Y), 0f);
                Consider((at.X, pad.Y - SignalSize - Gap), 0f);
                Consider((at.X, pad.Y + PadSize + Gap), CaptionCost);
            }

            return best;

            void Consider((float X, float Y) spot, float extra)
            {
                float cost = Math.Abs(spot.X - at.X) + Math.Abs(spot.Y - at.Y) + extra;
                if (cost < bestCost && spot.X >= 0f && spot.X <= mapW - SignalSize && spot.Y >= 0f && spot.Y <= mapH - SignalSize
                    && Clear(spot, pads))
                {
                    best = spot;
                    bestCost = cost;
                }
            }
        }

        /// <summary>Whether a signal at a corner touches no pad marker.</summary>
        private static bool Clear((float X, float Y) at, IReadOnlyList<(float X, float Y)> pads)
        {
            foreach (var pad in pads)
            {
                if (at.X < pad.X + PadSize && pad.X < at.X + SignalSize && at.Y < pad.Y + PadSize && pad.Y < at.Y + SignalSize)
                {
                    return false;
                }
            }

            return true;
        }

        private static float Inside(float corner, float last) => Math.Max(0f, Math.Min(last, corner));
    }
}
