// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The firework stars (#4105) of the <see cref="Kind.Firework"/> and <see cref="Kind.FireworkTrail"/> emitters. A star
    /// leaves the shell fast, the drag slows it within a second and the light gravity lets it sink — the firework's own
    /// curve, which the impact <see cref="Kind.Sparks"/> (ballistic, no drag) cannot draw. Stretched along the velocity, so a
    /// fresh star is a streak and a slow one a dot; it burns white-hot at first and cools to a warmer, dimmer tint before
    /// it goes out. <see cref="Kind.FireworkTrail"/> adds real light trails (the Trails module) — only where
    /// <see cref="FireworkTrails"/> allows them; elsewhere the same stars fly without.
    /// </summary>
    public sealed partial class FxKit
    {
        private static Material _fireworkMat;

        /// <summary>Whether the stars may draw light trails: desktop Medium and up without Reduced effects. The trail
        /// meshes are built on the CPU each frame, which a browser tab (one thread) and the low presets cannot spare.</summary>
        public static bool FireworkTrails
            => Preset >= QualityPreset.Medium && !ReducedEffects && Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>The stars' material: the additive particle shader with a hard dot and a stronger HDR boost than the
        /// impact sparks (they are seen from 40 blocks away; bloom does the rest where the preset has it).</summary>
        public static Material FireworkMaterial()
            => _fireworkMat != null ? _fireworkMat : (_fireworkMat = ParticleMat("BlocksBeyondTheStars/Particle", Dot, 3.4f));

        private static bool IsFirework(Kind kind) => kind == Kind.Firework || kind == Kind.FireworkTrail;

        /// <summary>White-hot to a warm, dimmer tint (it multiplies the star's own colour), the alpha holding and then going out.</summary>
        private static Gradient FireworkGradient()
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.45f), new GradientColorKey(new Color(1f, 0.72f, 0.45f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.95f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return grad;
        }

        /// <summary>The drag (and, for the trail kind, the Trails module) of a firework emitter, set while it is stopped.</summary>
        private static void ConfigureFireworkModules(ParticleSystem ps, Kind kind)
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f; // no speed cap — only the drag below
            limit.drag = 1.9f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            if (kind != Kind.FireworkTrail)
            {
                return;
            }

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.22f);
            trails.minVertexDistance = 0.3f;
            trails.worldSpace = true;
            trails.dieWithParticles = true;
            trails.inheritParticleColor = true;
            trails.sizeAffectsWidth = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.7f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(fade);
        }

        /// <summary>Stretched stars; the trail kind also draws its trails with the stars' material.</summary>
        private static void ConfigureFireworkRenderer(ParticleSystemRenderer r, Kind kind)
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1.15f;
            if (kind == Kind.FireworkTrail)
            {
                r.trailMaterial = FireworkMaterial();
            }
        }
    }
}
