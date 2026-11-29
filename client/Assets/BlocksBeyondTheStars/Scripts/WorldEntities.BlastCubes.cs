// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4100: the Blast Cube's two effects, both server <c>WorldFx</c> kinds. <see cref="BlastCubeRules.ArmFx"/>: the cube's
    /// detonator lamp blinks red with a beep, quickening towards the end (<see cref="BlastCubeRules.BeepInterval"/>), until
    /// the countdown runs out or the cube is gone (mined = defused). <see cref="BlastCubeRules.BlastFx"/>: the cube's own
    /// detonation (<see cref="FxBlastCube"/>). Pictures only — the server carved the crater, and no Blast Cube ever pushes
    /// the player.
    /// </summary>
    public sealed partial class WorldEntities
    {
        /// <summary>A countdown further away than this is not drawn (its blast still is).</summary>
        private const float BlastCubeViewRange = 64f;

        private static readonly Color DetonatorRed = new Color(1f, 0.16f, 0.1f);

        /// <summary>The latest countdown per cube cell: a chain hit re-arms a beeping cube shorter, and the older countdown
        /// must fall silent then.</summary>
        private readonly Dictionary<long, int> _blastCubeCountdowns = new Dictionary<long, int>();
        private int _blastCubeGeneration;

        private void OnBlastCubeFx(WorldFx fx)
        {
            if (Game == null)
            {
                return;
            }

            if (fx.Kind == BlastCubeRules.ArmFx)
            {
                StartBlastCubeCountdown(fx);
            }
            else if (fx.Kind == BlastCubeRules.BlastFx)
            {
                FxBlastCube.Detonate(Game, Game.ScenePos(fx.X, fx.Y, fx.Z), fx.Strength, fx.Item ?? string.Empty, this);
            }
        }

        private void StartBlastCubeCountdown(WorldFx fx)
        {
            int x = Mathf.FloorToInt(fx.X), y = Mathf.FloorToInt(fx.Y), z = Mathf.FloorToInt(fx.Z);
            var lamp = Game.ScenePos(fx.X, fx.Y + 0.5f, fx.Z); // the detonator sits on top of the cube
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - lamp).sqrMagnitude > BlastCubeViewRange * BlastCubeViewRange)
            {
                return;
            }

            ushort cubeId = Game.Content?.GetBlock(BlastCubeRules.BlockKey)?.NumericId.Value ?? 0;
            long cell = ((long)x * 73856093L) ^ ((long)y * 19349663L) ^ ((long)z * 83492791L);
            int generation = ++_blastCubeGeneration;
            _blastCubeCountdowns[cell] = generation;
            float seconds = Mathf.Clamp(fx.Strength, 0.1f, 30f);
            float nextBeep = 0f;
            FxKit.Animate(seconds, t =>
            {
                if (!_blastCubeCountdowns.TryGetValue(cell, out int latest) || latest != generation)
                {
                    return; // re-armed (a chain hit) — the newer countdown beeps now
                }

                if (Game?.World == null || (cubeId != 0 && Game.World.GetBlock(x, y, z).Value != cubeId))
                {
                    _blastCubeCountdowns.Remove(cell); // mined (defused) or swept away: the lamp goes dark
                    return;
                }

                float elapsed = t * seconds;
                if (elapsed + 1e-4f < nextBeep)
                {
                    return;
                }

                nextBeep = elapsed + BlastCubeRules.BeepInterval(seconds - elapsed);
                FxKit.Flash(lamp, DetonatorRed, 0.35f, 0.08f);
                FxLights.Flash(lamp, DetonatorRed, 1.4f, 3f, 0.1f);
                ClientAudio.Instance?.At(BlastCubeRules.BeepCue, lamp, 1f + (0.12f * t), 0.8f);
            }, () =>
            {
                if (_blastCubeCountdowns.TryGetValue(cell, out int latest) && latest == generation)
                {
                    _blastCubeCountdowns.Remove(cell);
                }
            }, this);
        }
    }
}
