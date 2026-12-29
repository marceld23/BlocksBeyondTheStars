// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.People
{
    /// <summary>What a figure wears round its head and neck, as far as it decides how far the head turns.</summary>
    public enum HeadWear : byte
    {
        /// <summary>A bare head: hair, a moustache or a short beard.</summary>
        Free,

        /// <summary>A suit helmet, a worn helmet or a full beard; a machine's neck is as stiff.</summary>
        Helmet,

        /// <summary>Shoulder armour, a hood that reaches the shoulders, the collar of a jacket.</summary>
        Collar,
    }

    /// <summary>What the body does, as far as it changes how far the head tips.</summary>
    public enum HeadStance : byte
    {
        Upright,

        /// <summary>Level in the water: the head tips further back to look ahead.</summary>
        Swimming,

        /// <summary>Defeated, on the knees: the head hangs.</summary>
        Defeated,
    }

    /// <summary>
    /// How a figure's head sits on its neck (#4776): the point it turns about, and one last limit for the sum of everything that moves
    /// it, the look, the gestures, the body's lean. What the head cannot turn, the eyes and the upper body (<see cref="UpperTurn"/>) do
    /// (<see cref="PersonAttention"/>). Degrees; a yaw to the figure's right and a pitch down are positive. Metres in the body's frame.
    /// </summary>
    public static class HeadLimits
    {
        /// <summary>The point the head turns about: the top of the neck, a little behind its middle.</summary>
        public const float NeckY = 1.66f;

        public const float NeckZ = -0.03f;

        /// <summary>The furthest the chin goes to the chest: with the mouth wide open it still stays before a chest plate.</summary>
        public const float Down = 40f;

        public const float Up = 45f;

        /// <summary>The furthest the head leans to a shoulder.</summary>
        public const float Tilt = 10f;

        public const float SwimmingUp = 55f;

        public const float DefeatedDown = 42f;

        /// <summary>The upper body turns this far against the hips to help the head …</summary>
        public const float BodyTurn = 20f;

        /// <summary>… and this far under a chest piece, whose plate goes on over the waist.</summary>
        public const float ArmouredBodyTurn = 8f;

        /// <summary>How far the panel on a suit's chest goes into the chest: all of it, the light too.</summary>
        public const float PanelDepth = 0.05f;

        // A helmet's chin bar meets the panel from about 14 degrees on; by 20 the bar hides the place where the panel was.
        private const float PanelFrom = 12f, PanelGone = 20f;

        // How far the head may turn while the chin is down: past about 13 degrees the mouth is lower than the top of the chest, and a
        // turn would take it into the body. Pairs of (pitch, turn).
        private static readonly (float Pitch, float Turn)[] OverChest = { (6f, 60f), (15f, 42f), (Down, 32f) };
        private static readonly (float Pitch, float Turn)[] OverPlate = { (4f, 30f), (13f, 15f), (Down, 0f) };
        private static readonly (float Pitch, float Turn)[] Back = { (10f, 60f), (Up, 40f) };

        /// <summary>The furthest the head turns to a side while it is level.</summary>
        public static float Turn(HeadWear wear) => wear switch
        {
            HeadWear.Free => 60f,
            HeadWear.Helmet => 45f,
            _ => 30f,
        };

        /// <summary>The furthest the head turns to a side at <paramref name="pitch"/>: the more it is tipped, the less.</summary>
        public static float Turn(HeadWear wear, bool chestPiece, float pitch)
        {
            float room = Turn(chestPiece ? HeadWear.Collar : wear);
            return Math.Min(room, pitch < 0f ? Along(Back, -pitch) : Along(chestPiece ? OverPlate : OverChest, pitch));
        }

        /// <summary>The pitch the head really takes.</summary>
        public static float Pitch(float pitch, HeadStance stance)
            => Clamp(pitch, stance == HeadStance.Swimming ? -SwimmingUp : -Up, stance == HeadStance.Defeated ? DefeatedDown : Down);

        /// <summary>How far (metres) the panel on a suit's chest is drawn back into the chest while the head is <paramref name="pitch"/>
        /// down: a helmet's chin goes over that place, and the panel would stand before the mouth, inside the helmet.</summary>
        public static float PanelIn(float pitch) => PanelDepth * Clamp((pitch - PanelFrom) / (PanelGone - PanelFrom), 0f, 1f);

        /// <summary>The furthest the upper body turns to help the head.</summary>
        public static float UpperTurn(bool chestPiece) => chestPiece ? ArmouredBodyTurn : BodyTurn;

        private static float Along((float Pitch, float Turn)[] line, float pitch)
        {
            for (int i = 0; i < line.Length; i++)
            {
                if (pitch <= line[i].Pitch)
                {
                    return i == 0 ? line[0].Turn
                        : line[i - 1].Turn + ((line[i].Turn - line[i - 1].Turn) * (pitch - line[i - 1].Pitch) / (line[i].Pitch - line[i - 1].Pitch));
                }
            }

            return line[line.Length - 1].Turn;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
