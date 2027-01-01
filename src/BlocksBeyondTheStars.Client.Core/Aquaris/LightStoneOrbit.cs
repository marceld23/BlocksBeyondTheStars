// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Aquaris
{
    /// <summary>
    /// The light stones (#4929) without Unity: when they shine, and where they float. Round a figure they circle at the hips, one round in twelve
    /// seconds; for the player's own eyes the same stones hang still at the lower left of the view, so they never cross it. With Reduced
    /// effects the circle stands, too.
    /// </summary>
    public static class LightStoneOrbit
    {
        /// <summary>The height of the circle over the ground, and its speed in degrees a second.</summary>
        public const float Height = 1.0f;

        public const float DegreesPerSecond = 30f;

        /// <summary>The light: over the ground, and how far it reaches.</summary>
        public const float LightHeight = 1.6f;

        public const float LightRadius = 14f;

        public const float LightIntensity = 2.5f;

        /// <summary>In first person: how far before the eye, and the middle of the group as shares of half the view (−1..1).</summary>
        public const float ViewDistance = 0.5f;

        public const float ViewX = -0.66f;

        public const float ViewY = -0.52f;

        /// <summary>How big a stone is in first person against the one round the figure.</summary>
        public const float ViewScale = 0.6f;

        /// <summary>The stones while the content names none.</summary>
        private static readonly HeldFloatProperties Usual = new HeldFloatProperties { Pattern = HeldFloatProperties.Orbit, Stones = 3, Radius = 0.50f, Size = 0.05f };

        // The quiet group in the view, in stone sizes.
        private static readonly Vector3[] Rest = { new Vector3(-0.75f, -0.35f, 0f), new Vector3(0.80f, -0.15f, 0.2f), new Vector3(0f, 0.95f, -0.1f) };

        /// <summary>Whether light stones are worn and no lamp with a beam: then the lamp key lights them. With a lamp beside them the lamp
        /// wins, as the presence says it (<see cref="GearLook.LightStonesLit"/>).</summary>
        public static bool InPlaceOfABeam(NetItemStack[]? worn, GameContent? content)
        {
            if (worn == null || content == null)
            {
                return false;
            }

            bool stones = false;
            foreach (var s in worn)
            {
                var def = s != null && s.Count > 0 ? content.GetItem(s.Item) : null;
                if (def == null)
                {
                    continue;
                }

                if (def.LightStones)
                {
                    stones = true;
                }
                else if (SuitEquipment.IsLamp(def))
                {
                    return false;
                }
            }

            return stones;
        }

        /// <summary>How many stones, how wide and how big: what the item says.</summary>
        public static HeldFloatProperties ShapeOf(GameContent? content)
        {
            if (content != null)
            {
                foreach (var item in content.Items.Values)
                {
                    if (item.LightStones && item.HeldFloat is { Pattern: HeldFloatProperties.Orbit } shape)
                    {
                        return shape;
                    }
                }
            }

            return Usual;
        }

        /// <summary>Stone <paramref name="stone"/> of the circle, from the feet.</summary>
        public static Vector3 Around(HeldFloatProperties shape, int stone, double seconds, bool calm)
        {
            double a = ((stone / (double)shape.Stones) + (calm ? 0.0 : seconds * DegreesPerSecond / 360.0)) * Math.PI * 2.0;
            float bob = calm ? 0f : 0.02f * (float)Math.Sin((seconds * 1.3) + (stone * 2.1));
            return new Vector3(shape.Radius * (float)Math.Sin(a), Height + bob, shape.Radius * (float)Math.Cos(a));
        }

        /// <summary>Stone <paramref name="stone"/> in the view, from the eye (+z ahead), in metres; <paramref name="halfWidth"/> and
        /// <paramref name="halfHeight"/> are the view's half extents at one metre (the tangents of its half angles).</summary>
        public static Vector3 InView(HeldFloatProperties shape, int stone, double seconds, float halfWidth, float halfHeight, bool calm)
        {
            float size = shape.Size * ViewScale;
            var rest = Rest[stone % Rest.Length] * size * 1.3f;
            float bob = calm ? 0f : 0.15f * size * (float)Math.Sin((seconds * 0.9) + (stone * 2.1));
            return new Vector3(ViewX * halfWidth * ViewDistance, (ViewY * halfHeight * ViewDistance) + bob, ViewDistance) + rest;
        }

        /// <summary>How a stone is turned; it tumbles slowly round the figure and hangs still in the view.</summary>
        public static Quaternion Turn(int stone, double seconds, bool calm)
            => Quaternion.CreateFromYawPitchRoll((stone * 1.9f) + (calm ? 0f : (float)((seconds * 0.5) % (Math.PI * 2.0))), 0.5f + (stone * 0.7f), 0.3f);
    }
}
