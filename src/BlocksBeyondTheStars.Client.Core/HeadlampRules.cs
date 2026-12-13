// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Unity-free rules of the suit headlamp (#3229–#3234), so the headless tests pin them: which other players' lamps
    /// the shaders get (#3234), what a lit lamp counts as for the eye adaptation (#3230), and where the lamp sits and aims
    /// from the eye (#3229). The Unity side (<c>Headlamp</c>, <c>PlayerController.Gear</c>, <c>RemotePlayers.Lamps</c>)
    /// publishes the result as shader globals.
    /// </summary>
    public static class HeadlampRules
    {
        /// <summary>Slots for other players' lamps — the size of the shader arrays (<c>BBTS_REMOTE_LAMPS</c>).</summary>
        public const int MaxRemoteLamps = 4;

        /// <summary>Another player's lamp further than this from the camera lights nothing here (m): beyond its own range
        /// plus a margin, so a beam pointed at you from afar still reaches.</summary>
        public const float RemoteReach = 48f;

        /// <summary>What a lit headlamp counts as in the eye adaptation's scene brightness (0..1, #3230) while its beam hits
        /// something within <see cref="AdaptationNear"/>: the eyes adapt to the brightly lit spot, so a dark cave earns much
        /// less of the +EV boost and everything outside the beam reads darker.</summary>
        public const float AdaptationBrightness = 0.35f;

        /// <summary>What a lit headlamp counts as when its beam meets nothing within <see cref="AdaptationFar"/> (#4330
        /// cave report): a dim spot on a far wall is no light the eyes adapt to. Low enough that the dark earns the whole
        /// underground cap even at full "Visibility in the dark" (<see cref="EyeAdaptationRules.UndergroundCapEvMax"/>).</summary>
        public const float FarAdaptationBrightness = 0.08f;

        /// <summary>The beam's hit distance (m) up to which a lit lamp counts as <see cref="AdaptationBrightness"/>, and from
        /// which on it counts as <see cref="FarAdaptationBrightness"/> (smoothstep between).</summary>
        public const float AdaptationNear = 4f, AdaptationFar = 15f;

        /// <summary>The own lamp's beam in the volumetric march (High): the metres from the lamp over which its share of the
        /// air fades in. The eye sits at the lamp — the air right in front of the visor scattered most of the light back and
        /// covered the wall the beam lit (#4330 cave report).</summary>
        public const float OwnBeamNearFade = 2.5f;

        /// <summary>The share of the shelter dust (a cave, a roof, a canopy) the own lamp's beam scatters in: a cave's air
        /// is far clearer than the dust that shows the sun through a cave mouth (0.003 of the dust's 0.025 per metre) —
        /// the own beam stays faintly visible instead of veiling the cave.</summary>
        public const float OwnBeamShelterDustShare = 0.12f;

        /// <summary>The share of the own beam the spot it lights sends back into the room (#4359). A rock face
        /// (colour ~0.35) lit by the beam's effective cone (~0.45 sr) returns about 0.05 of it; more, because the walls
        /// of a cave send that light on a second time. #4368: 0.16 (was 0.10) — a little more of the cave beside the beam.</summary>
        public const float ScatterShare = 0.16f;

        /// <summary>How far the scattered light's source stands off the lit face (m), the radius that keeps surfaces
        /// right beside it from burning out (m), and the time over which it follows the beam (s) — the spot glides, it
        /// does not jump with every block edge the beam crosses.</summary>
        public const float ScatterLift = 0.6f, ScatterSoftRadius = 1.5f, ScatterEaseSeconds = 0.12f;

        /// <summary>The lamp on the helmet, from the eye in the first person (m, camera space: right, up, forward) — the
        /// right side of the helmet, where the avatar's lamp sits.</summary>
        public static readonly Vector3f HelmetOffset = new Vector3f(0.13f, 0.08f, 0.05f);

        /// <summary>How far ahead of the eye the beam axis crosses the line of sight (m): the hotspot sits on the
        /// crosshair at a typical working distance.</summary>
        public const float AimDistance = 9f;

        /// <summary>
        /// The nearest lit lamps of other players within <paramref name="reach"/> of <paramref name="viewer"/>, at most
        /// <paramref name="max"/>, nearest first: their indexes in <paramref name="lamps"/> go into <paramref name="into"/>
        /// (cleared first). Positions are scene positions; NaN marks a lamp that is off.
        /// </summary>
        public static void SelectRemote(IReadOnlyList<Vector3f> lamps, Vector3f viewer, float reach, int max, List<int> into)
        {
            into.Clear();
            if (max <= 0)
            {
                return;
            }

            float reach2 = reach * reach;
            for (int i = 0; i < lamps.Count; i++)
            {
                var p = lamps[i];
                if (float.IsNaN(p.X) || p.DistanceSquared(viewer) > reach2)
                {
                    continue;
                }

                into.Add(i);
            }

            into.Sort((a, b) => lamps[a].DistanceSquared(viewer).CompareTo(lamps[b].DistanceSquared(viewer)));
            if (into.Count > max)
            {
                into.RemoveRange(max, into.Count - max);
            }
        }

        /// <summary>#3230: the scene brightness the eye adaptation follows — the scene's own, or what the player's lit lamp
        /// counts as (<see cref="LampAdaptation"/>; 0 with the lamp off), whichever is brighter.</summary>
        public static float AdaptedBrightness(float sceneBrightness, float lampBrightness)
            => Math.Max(sceneBrightness, lampBrightness);

        /// <summary>
        /// What the own lit lamp counts as in the eye adaptation, by how far its beam runs before it meets a block
        /// (<paramref name="hitDistance"/>, m; +∞ or NaN = nothing within reach): <see cref="AdaptationBrightness"/> up to
        /// <see cref="AdaptationNear"/>, easing to <see cref="FarAdaptationBrightness"/> at <see cref="AdaptationFar"/>. A
        /// lamp lighting a wall in front of you is light the eyes adapt to; a lamp lost in a big cave is not, so the cave
        /// earns the dark's boost (and "Visibility in the dark") as without the lamp.
        /// </summary>
        public static float LampAdaptation(float hitDistance)
        {
            if (!(hitDistance < AdaptationFar))
            {
                return FarAdaptationBrightness;
            }

            float t = Math.Max(0f, (hitDistance - AdaptationNear) / (AdaptationFar - AdaptationNear));
            t = t * t * (3f - 2f * t);
            return AdaptationBrightness + (FarAdaptationBrightness - AdaptationBrightness) * t;
        }

        /// <summary>
        /// #4359: how strongly the spot the own beam lights shines back, relative to the beam, by how far the beam runs
        /// before it meets a block (<paramref name="hitDistance"/>, m). The light on the spot falls with
        /// 1 / (d² + r²) (<paramref name="sourceRadius"/> r) while the lit area grows with d², so what comes back is
        /// <see cref="ScatterShare"/> × d² / (d² + r²): little from a wall right in front of the visor, the whole share
        /// from a wall a few metres off — eased to nothing at the lamp's <paramref name="range"/> like the beam itself.
        /// 0 when the beam meets nothing within its range (+∞ or NaN).
        /// </summary>
        public static float ScatterStrength(float hitDistance, float range, float sourceRadius)
        {
            if (!(hitDistance < range) || hitDistance <= 0f)
            {
                return 0f;
            }

            float d2 = hitDistance * hitDistance;
            float x = d2 / (range * range);
            float window = Math.Max(0f, 1f - (x * x));
            return ScatterShare * d2 / (d2 + (sourceRadius * sourceRadius)) * window * window;
        }

        /// <summary>The share of the dust near the camera the own lamp's beam scatters in, for the dust kind there:
        /// <see cref="OwnBeamShelterDustShare"/> under a cave ceiling, a roof or a canopy, all of it aboard and at home
        /// (a room's dust is what shows a beam there).</summary>
        public static float OwnBeamDustShare(VolumetricDust dust)
            => dust == VolumetricDust.Shelter ? OwnBeamShelterDustShare : 1f;
    }
}
