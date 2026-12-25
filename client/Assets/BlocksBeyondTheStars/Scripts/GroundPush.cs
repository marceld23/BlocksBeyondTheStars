// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Who the grass gives way to: the player and the animals nearest to the eye, eight in all, as one global array the grass
    /// clumps, the meadow flowers and the plant bodies read beside the wind (GroundPush.hlsl). Filled once a frame by the
    /// detail pass (GameBootstrap.Detail.cs) while one of those is drawn at all — so on Medium and High on the desktop; on
    /// every other preset and device the array stays empty. Display only: nobody is slowed, nothing is trampled.
    /// </summary>
    public static class GroundPush
    {
        /// <summary>The most walkers the shaders ask for (BBTS_PUSHERS).</summary>
        public const int Max = 8;

        /// <summary>Only walkers this near the eye count, in metres: beyond it a parted tuft is a pixel or two.</summary>
        private const float Reach = 14f;

        /// <summary>How far around the player's feet the grass gives way, in metres.</summary>
        private const float PlayerRadius = 0.75f;

        private static readonly int PushersId = Shader.PropertyToID("_Sc_Pushers");
        private static readonly int AreaId = Shader.PropertyToID("_Sc_PushArea");
        private static readonly int CountId = Shader.PropertyToID("_Sc_PushCount");

        private static readonly Vector4[] Walkers = new Vector4[Max];
        private static bool _published;

        /// <summary>The once-a-frame step. <paramref name="reach"/> = how far the grass and the plants are drawn this frame
        /// (0 = none of them is).</summary>
        public static void Tick(GameBootstrap game, Camera eye, float reach)
        {
            if (eye == null || reach <= 0f || GameLook.PushOff || game.SpaceViewActive)
            {
                Clear();
                return;
            }

            Vector3 at = eye.transform.position, feet = game.PlayerPosition;
            int count = 0;
            if ((feet - at).sqrMagnitude < Reach * Reach) // a picture may be taken where the player is not
            {
                Walkers[count++] = new Vector4(feet.x, feet.y, feet.z, PlayerRadius);
            }

            count = CreatureView.NearestFeet(at, Reach, Walkers, count);
            for (int i = count; i < Max; i++)
            {
                Walkers[i] = Vector4.zero;
            }

            _published = true;
            Shader.SetGlobalVectorArray(PushersId, Walkers);
            Shader.SetGlobalVector(AreaId, new Vector4(at.x, at.y, at.z, count > 0 ? Reach + 1f : 0f));
            Shader.SetGlobalFloat(CountId, count);
        }

        private static void Clear()
        {
            if (!_published)
            {
                return;
            }

            _published = false;
            Shader.SetGlobalVector(AreaId, Vector4.zero);
            Shader.SetGlobalFloat(CountId, 0f);
        }
    }
}
