// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a climber LOOKS in front of a ladder on a wall. The ladder is a plate without a collider (#803: it has to be walked
    /// into), so pushing forward, the usual way up, the climber stops at the wall BEHIND the plate: the plate was 13 cm from the eye,
    /// with both hands and half the figure inside it (player report 2026-12-26). The body stays there — where it stands decides how
    /// it steps off at the top, through an opening or back down, and that is right as it is. Only the eye and the figure are drawn
    /// as far from the plate as from a wall. Unity-free; <c>LadderPlate.cs</c> finds the plate.
    /// </summary>
    public static class LadderRules
    {
        /// <summary>The plate's thickness: the mesher draws a ladder on a wall as a <c>BlockShape.Panel</c>.</summary>
        public const float PlateThickness = 0.25f;

        /// <summary>The place of the eye and the figure, metres from the wall behind the plate: a climber's usual distance, in front
        /// of the plate.</summary>
        public const float OffWall = PlateThickness + ClimbFigurePose.WallDistance;

        /// <summary>How fast the eye and the figure move back from the plate and in again, metres per second.</summary>
        public const float EaseSpeed = 1.5f;

        /// <summary>How far a climber whose body is <paramref name="fromWall"/> metres from the ladder's wall is drawn back from it.
        /// Never further than the plate is thick, so the eye stays inside the room the body has.</summary>
        public static float StandOff(float fromWall) => Math.Clamp(OffWall - fromWall, 0f, PlateThickness);
    }
}
