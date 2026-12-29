// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a surface clip adds to the world before it rolls: the lit headlamp (<see cref="ClipSpec.lamp"/>) and a stage for the
    /// open sides of water (<see cref="ClipSpec.waterStage"/>).</summary>
    public sealed partial class ClipDirector
    {
        private const float WaterStageSettle = 4f; // the chunks round the stage are meshed again
        private const int WaterStageDrop = 64;     // how far below the player the ground is looked for

        /// <summary>After the pose: lights the headlamp and builds the water stage where the clip asks for them.</summary>
        private static IEnumerator DressSurface(GameBootstrap boot, ClipSpec clip)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null)
            {
                yield break;
            }

            if (clip.lamp)
            {
                pc.Capture.LampLit = true;
            }

            if (clip.waterStage)
            {
                BuildWaterStage(boot, pc);
                yield return new WaitForSecondsRealtime(WaterStageSettle);
            }
        }

        /// <summary>A stream in four steps before the player, a pool under a ceiling on the right and a fall on the left. Only in this
        /// client's world: the server never hears of it.</summary>
        private static void BuildWaterStage(GameBootstrap boot, PlayerController pc)
        {
            Vector3 stand = pc.transform.position;
            pc.SetCapturePose(stand, 0f, 4f);
            var p = boot.PlayerPosition;
            int px = Mathf.FloorToInt(p.x), pz = Mathf.FloorToInt(p.z), ground = Mathf.FloorToInt(p.y) - 1;
            for (int i = 0; i < WaterStageDrop && boot.World.GetBlock(px, ground, pz).Value == 0; i++)
            {
                ground--;
            }

            ushort water = boot.Content.GetBlock("water").NumericId.Value, stone = boot.Content.GetBlock("stone").NumericId.Value;
            void Set(int x, int y, int z, ushort b) => boot.CaptureSetBlock(px + x, ground + y, pz + z, b);
            for (int x = -11; x <= 11; x++)
            {
                for (int z = 1; z <= 16; z++)
                {
                    Set(x, 0, z, stone);
                    for (int y = 1; y <= 12; y++)
                    {
                        Set(x, y, z, 0);
                    }
                }
            }

            for (int step = 0; step < 4; step++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    for (int z = 4 + (step * 2); z <= 11; z++)
                    {
                        Set(x, 1 + step, z, z <= 5 + (step * 2) ? water : stone);
                    }
                }
            }

            for (int x = 6; x <= 9; x++)
            {
                for (int z = 6; z <= 8; z++)
                {
                    Set(x, 1, z, stone);
                    Set(x, 2, z, water);
                    Set(x, 3, z, stone);
                }
            }

            for (int x = -9; x <= -6; x++)
            {
                for (int y = 1; y <= 7; y++)
                {
                    Set(x, y, 9, stone);
                    Set(x, y, 8, x is -9 or -6 ? (ushort)0 : water);
                }

                Set(x, 7, 9, water);
            }
        }
    }
}
