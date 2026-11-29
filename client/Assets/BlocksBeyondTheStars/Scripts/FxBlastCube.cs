// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4100: the Blast Cube's detonation — its own effect, bigger and warmer than the terrain blaster's. In order: a
    /// white-hot core flash and an orange fireball of glow cards, a sphere front, a shock ring racing over the ground (and a
    /// thin white one a moment later), sparks, the crater's rubble flung out as tumbling cubes in the colours and the tile of
    /// the block most of the crater was made of, a dust skirt in that colour, smoke, two FX lights (the flash and a
    /// longer ember glow), a scorched crater decal and a camera rattle that falls off with distance. Richer settings add a
    /// rising smoke column, embers drifting up and a few crackling after-flashes.
    /// <para>Every particle count goes through the quality's density (<see cref="FxKit.Scaled"/>), so Potato keeps the
    /// shape at a fraction of the cost; the flashes follow the reduced-flashes setting (<see cref="FxKit.FlashScale"/>),
    /// the rattle the screen-shake setting. A picture only — the server carved the crater.</para>
    /// </summary>
    public static class FxBlastCube
    {
        private static readonly Color Core = new Color(1f, 0.97f, 0.86f);
        private static readonly Color Fire = new Color(1f, 0.55f, 0.16f);
        private static readonly Color FireHot = new Color(1f, 0.82f, 0.32f);
        private static readonly Color Ember = new Color(1f, 0.42f, 0.1f);
        private static readonly Color SmokeDark = new Color(0.3f, 0.29f, 0.28f);
        private static readonly Color SmokeLight = new Color(0.52f, 0.5f, 0.47f);
        private static readonly Color RubbleFallback = new Color(0.55f, 0.5f, 0.44f);

        /// <summary>The detonation at <paramref name="at"/> (the cube's centre) with a crater of <paramref name="radius"/>
        /// blocks; <paramref name="rubbleKey"/> names the block the rubble is made of (empty = plain grey-brown rubble).</summary>
        public static void Detonate(GameBootstrap game, Vector3 at, float radius, string rubbleKey, Object owner)
        {
            radius = Mathf.Clamp(radius, 1f, BlastCubeRules.MaxRadius);
            var (rubble, rubble2, look) = Rubble(game, rubbleKey);
            float flash = FxKit.FlashScale;
            var ground = at + (Vector3.down * 0.45f);

            // The core and the fireball.
            FxKit.Flash(at, Core, 2.6f * flash, 0.1f);
            FxKit.Flash(at, Fire, (3.2f + radius) * Mathf.Max(0.5f, flash), 0.45f);
            FxKit.Burst(FxKit.Kind.Glow, at, 16, Vector3.zero, 0f, 0.8f, 2.6f, 0.9f, 1.6f, 0.3f, 0.55f, Fire, FireHot);
            FxKit.Shell(at, Fire, 0.3f, radius + 1.8f, 0.32f, rimPower: 1.6f, fill: 0.12f, intensity: 2f);

            // The shock ring over the ground, a thin white one right behind it.
            FxKit.Ring(ground, Vector3.up, Fire, 0.4f, radius * 2.8f, 0.55f, thickness: 0.22f, fill: 0.08f, intensity: 2.6f);
            FxKit.Delay(0.12f, () => FxKit.Ring(ground, Vector3.up, Core, 0.3f, radius * 3.6f, 0.4f, thickness: 0.08f, fill: 0f, intensity: 1.6f), owner);

            // Sparks, the rubble and the dust skirt in the crater's colours.
            FxKit.Burst(FxKit.Kind.Sparks, at, 36, Vector3.zero, 0f, 6f, 15f, 0.05f, 0.1f, 0.4f, 0.9f, FireHot, Fire);
            FxKit.BurstDebris(FxKit.Kind.Debris, at, 22, Vector3.up, 75f, 4f, 9f, 0.16f, 0.32f, 1.1f, 1.7f, rubble, rubble2, look, chipTexels: 24);
            FxKit.Burst(FxKit.Kind.Dust, ground, 18, Vector3.zero, 0f, 2f, 5f, 0.35f, 0.7f, 0.8f, 1.4f, Color.Lerp(rubble, Color.white, 0.25f));
            FxKit.Burst(FxKit.Kind.Smoke, at, 12, Vector3.up, 80f, 0.8f, 2.2f, 0.8f, 1.4f, 1.6f, 2.6f, SmokeDark, SmokeLight);

            // The light: the flash, then a longer ember glow.
            FxLights.Flash(at, Fire, 4.5f * Mathf.Max(0.4f, flash), 14f, 0.5f);
            FxLights.Flash(at, Ember, 1.6f, 8f, 1.4f);
            FxDecals.Crater(at, radius + 1.5f, FxDecals.CraterKind.Blast);

            var cam = Camera.main;
            if (cam != null)
            {
                FxCamera.AddTrauma(Mathf.Clamp01(0.95f - (Vector3.Distance(cam.transform.position, at) / 36f)));
            }

            var audio = ClientAudio.Instance;
            audio?.At(BlastCubeRules.BlastCue, at, Random.Range(0.86f, 0.96f), 1f);
            FxKit.Delay(0.45f, () => audio?.At("debris_bump", at, Random.Range(0.8f, 0.95f), 0.55f), owner); // the rubble comes down

            if (FxKit.Rich)
            {
                Column(at, radius, owner);
            }
        }

        /// <summary>Richer settings: a rising smoke column, embers drifting up out of it and a few crackling after-flashes.</summary>
        private static void Column(Vector3 at, float radius, Object owner)
        {
            FxKit.Delay(0.15f, () =>
            {
                int puffs = FxKit.Scaled(7);
                for (int i = 0; i < puffs; i++)
                {
                    var side = Random.insideUnitCircle * 0.6f;
                    var v = new Vector3(side.x, Random.Range(1.2f, 2.2f), side.y);
                    FxKit.Emit(FxKit.Kind.Plume, at + (Vector3.up * 0.5f), v, Random.Range(1.4f, 2.2f), Random.Range(3f, 4.5f),
                        Color.Lerp(SmokeDark, SmokeLight, Random.value));
                }

                int embers = FxKit.Scaled(24);
                for (int i = 0; i < embers; i++)
                {
                    var side = Random.insideUnitCircle * 1.2f;
                    var v = new Vector3(side.x, Random.Range(0.6f, 1.8f), side.y);
                    FxKit.Emit(FxKit.Kind.Motes, at + (Random.insideUnitSphere * radius * 0.5f), v, Random.Range(0.04f, 0.08f),
                        Random.Range(1.4f, 2.6f), Color.Lerp(Ember, FireHot, Random.value));
                }
            }, owner);

            for (int i = 0; i < 3; i++)
            {
                float delay = 0.08f + (0.07f * i);
                var spot = at + (Random.insideUnitSphere * radius);
                FxKit.Delay(delay, () =>
                {
                    FxKit.Flash(spot, FireHot, 1.1f * FxKit.FlashScale, 0.09f);
                    FxKit.Burst(FxKit.Kind.Sparks, spot, 6, Vector3.zero, 0f, 3f, 7f, 0.04f, 0.07f, 0.25f, 0.5f, FireHot, Fire);
                }, owner);
            }
        }

        /// <summary>The rubble's two colours and its look: the named block's own (its tile on the cubes, tinted like the world
        /// draws it), else plain grey-brown cubes.</summary>
        private static (Color Main, Color Second, FxKit.DebrisLook Look) Rubble(GameBootstrap game, string rubbleKey)
        {
            var def = string.IsNullOrEmpty(rubbleKey) ? null : game?.Content?.GetBlock(rubbleKey);
            var mining = game?.Views.Mining;
            if (def == null || mining == null)
            {
                return (RubbleFallback, Color.Lerp(RubbleFallback, Color.black, 0.25f), default);
            }

            var colors = mining.BlockColors(def.NumericId);
            var main = colors.Length > 0 ? colors[0] : RubbleFallback;
            var second = colors.Length > 1 ? colors[1] : main;
            return (main, second, mining.DebrisLook(def.NumericId));
        }
    }
}
