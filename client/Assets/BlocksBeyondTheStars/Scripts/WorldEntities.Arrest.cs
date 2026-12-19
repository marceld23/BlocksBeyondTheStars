// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4481: a robber arrested with the shock cuffs (the server's <c>WorldFx</c> kind <c>"arrest"</c>) — a blue flash, a
    /// spray of blue sparks and a few crackling arcs where he lay, with the shock gloves' zap. The
    /// <c>PlanetEnemyDefeated</c> right behind it leads him away in the robbers' blue beam (<see cref="OnDefeated"/>), so
    /// together they read as "cuffed and taken away", never as a fall. Purely cosmetic; it carries no state.
    /// </summary>
    public sealed partial class WorldEntities
    {
        /// <summary>The cuffs' glow (the held model's shock units, #6fe7ff).</summary>
        private static readonly Color ArrestBlue = new Color(0.44f, 0.91f, 1f);

        /// <summary>An arrest further away than this is not drawn.</summary>
        private const float ArrestViewRange = 60f;

        private void OnArrestFx(WorldFx fx)
        {
            if (Game == null || fx.Kind != "arrest")
            {
                return;
            }

            var at = Game.ScenePos(fx.X, fx.Y, fx.Z);
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - at).sqrMagnitude > ArrestViewRange * ArrestViewRange)
            {
                return;
            }

            FxKit.Flash(at, ArrestBlue, 1.6f * FxKit.FlashScale, 0.25f);
            FxKit.Burst(FxKit.Kind.Sparks, at, 18, Vector3.up, 160f, 1.5f, 4f, 0.03f, 0.06f, 0.25f, 0.5f, ArrestBlue, Color.white);
            FxShots.ElectricArcs(at, ArrestBlue, Color.white, 5, 0.4f);
            ClientAudio.Instance?.At("glove_shock_blast", at, 1.15f, 0.9f);
        }
    }
}
