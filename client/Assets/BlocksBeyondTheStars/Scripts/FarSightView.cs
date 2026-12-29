// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How far the player sees and how the land sinks behind the horizon seen from a flying ship (#4792).</summary>
    public sealed class FarSightView : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The bend of the land in this frame; flat on foot.</summary>
        public static FarBendState Bend => default;

        /// <summary>How far the finished land reaches (blocks).</summary>
        public int Range => Game != null && Game.FarView != null ? Game.FarView.ActiveRange : 0;

        /// <summary>0 = the sky of the world, 1 = the black of space.</summary>
        public float Space01 => 0f;

        /// <summary>How far a point of the scene sinks (blocks).</summary>
        public static float DropAt(Vector3 scenePos) => 0f;

        /// <summary>How far a point at this distance from the camera sinks (blocks).</summary>
        public static float DropAtDistance(float distance) => 0f;

        /// <summary>Where the player sees a point of the scene.</summary>
        public static Vector3 Bent(Vector3 scenePos) => scenePos + (Vector3.down * DropAt(scenePos));
    }
}
