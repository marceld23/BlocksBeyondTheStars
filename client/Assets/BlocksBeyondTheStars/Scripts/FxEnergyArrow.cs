// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The <c>energy_arrow</c> look (#4185, the energy bow): a ring of light where the string lets go, then a slim arrow
    /// of light — a bright shaft with a glowing head and a thin trail of motes — that flies the gentle arc of an arrow
    /// (<see cref="ArrowFlight"/>, the hunters' own curve) and lights the ground it passes; where it lands, a soft burst
    /// of light and a ring. Purely cosmetic like every shot (the server resolved the hit when the string was let go); the
    /// same code draws another player's arrow. Kid-friendly on purpose: light and sparkle, no scorch mark — the bow
    /// sets nothing alight.
    /// <para>Cheap: one pooled line for the flight, a handful of pooled particles a frame, one tracked FX light. The
    /// trail of motes is an extra layer (<see cref="FxKit.Rich"/>): Potato and reduced effects fly the arrow without it.</para>
    /// </summary>
    public static class FxEnergyArrow
    {
        /// <summary>The arrow's length in metres at an fx size of 1.</summary>
        public const float Length = 0.9f;

        /// <summary>How fast the arrow flies (blocks per second) when the item names no speed.</summary>
        public const float DefaultSpeed = 60f;

        /// <summary>Flies one arrow from <paramref name="muzzle"/> to <paramref name="target"/>. <paramref name="impact"/>:
        /// it ends on something; <paramref name="normal"/> the surface there; <paramref name="local"/>: the player's own.</summary>
        public static void Fire(FxLook look, Vector3 muzzle, Vector3 target, Vector3 dir, bool impact, Vector3 normal, bool local)
        {
            Release(look, muzzle, dir, local);
            float dist = Vector3.Distance(muzzle, target);
            float speed = look.Speed > 0f ? look.Speed : DefaultSpeed;
            float life = Mathf.Clamp(dist / Mathf.Max(1f, speed), 0.04f, 1.5f);
            var from = new System.Numerics.Vector3(muzzle.x, muzzle.y, muzzle.z);
            var to = new System.Numerics.Vector3(target.x, target.y, target.z);
            var kit = FxKit.Ensure();
            var line = RentShaft(kit, look, muzzle);
            Vector3 head = muzzle;
            int lightId = FxLights.Track(() => head, look.Color, 1.2f, 5f, life + 0.05f);
            float trail = 0f;
            FxKit.Animate(life, t =>
            {
                var prev = head;
                var p = ArrowFlight.Position(from, to, t);
                var d = ArrowFlight.Direction(from, to, t);
                head = new Vector3(p.X, p.Y, p.Z);
                var tangent = new Vector3(d.X, d.Y, d.Z);
                if (line != null)
                {
                    float shaft = Mathf.Min(Length * look.Size, (dist * t) + 0.05f); // the shaft leaves the bow, it does not start behind it
                    line.SetPosition(0, head - (tangent * shaft));
                    line.SetPosition(1, head);
                }

                FxKit.Emit(FxKit.Kind.Glow, head, Vector3.zero, 0.12f * look.Size, 0.05f, look.Color2);
                FxKit.Emit(FxKit.Kind.Glow, head, Vector3.zero, 0.26f * look.Size, 0.05f, look.Color);
                if (!FxKit.Rich)
                {
                    return; // Potato and reduced effects: the shaft and its head, no trail
                }

                trail += Vector3.Distance(prev, head) * 0.8f * FxKit.Density;
                while (trail > 0.25f)
                {
                    trail -= 0.25f;
                    FxKit.Emit(FxKit.Kind.Motes, Vector3.Lerp(prev, head, Random.value), Random.insideUnitSphere * 0.25f, 0.045f * look.Size,
                        Random.Range(0.18f, 0.4f), look.Color);
                }
            }, () =>
            {
                kit.ReleaseBeam(line);
                FxLights.Remove(lightId);
                Land(look, target, dir, impact, normal);
            });
        }

        /// <summary>The release: a small flash and a ring of light opening round the arrow's path, a kick for the archer.</summary>
        private static void Release(FxLook look, Vector3 muzzle, Vector3 dir, bool local)
        {
            FxKit.Flash(muzzle, look.Color2, 0.2f * look.Size, 0.07f);
            FxKit.Ring(muzzle + (dir * 0.1f), dir, look.Color, 0.04f, 0.32f * look.Size, 0.28f, thickness: 0.3f, fill: 0f, intensity: 2.2f);
            FxLights.Flash(muzzle + (dir * 0.3f), look.Color, 1.1f, 4f, 0.1f);
            if (local)
            {
                FxCamera.Kick(0.8f);
            }
        }

        /// <summary>The arrow's shaft: one pooled beam line, its tail fading out behind the head. Null without the beam
        /// shader — the arrow then flies as its glowing head alone.</summary>
        private static LineRenderer RentShaft(FxKit kit, FxLook look, Vector3 muzzle)
        {
            var mat = FxKit.BeamMaterial("energy_arrow", look.Color2, coreWidth: 0.55f, noiseScale: 0.8f, noiseSpeed: 24f, intensity: 3.4f);
            var line = mat != null ? kit.RentBeam(mat) : null;
            if (line == null)
            {
                return null;
            }

            var c = FxKit.Lin(look.Color);
            line.startColor = new Color(c.r, c.g, c.b, 0.15f);
            line.endColor = c;
            line.widthMultiplier = 0.07f * look.Size;
            line.SetPosition(0, muzzle);
            line.SetPosition(1, muzzle);
            return line;
        }

        private static void Land(FxLook look, Vector3 target, Vector3 dir, bool impact, Vector3 normal)
        {
            if (!impact)
            {
                FxKit.Flash(target, look.Color, 0.35f, 0.16f); // out of reach: the arrow fades in the air
                FxKit.Burst(FxKit.Kind.Motes, target, 5, dir, 40f, 0.3f, 1.2f, 0.03f, 0.06f, 0.3f, 0.6f, look.Color, look.Color2);
                return;
            }

            FxShots.Impact(look, target, normal, dir, 1.1f);
            FxKit.Ring(target + (normal * 0.05f), normal, look.Color, 0.1f, 1.1f, 0.4f, thickness: 0.2f, fill: 0.08f, intensity: 2.3f);
            FxKit.Burst(FxKit.Kind.Motes, target, 8, normal, 70f, 0.5f, 1.8f, 0.035f, 0.07f, 0.4f, 0.8f, look.Color, look.Color2);
            FxLights.Flash(target + (normal * 0.4f), look.Color, 1.8f, 6.5f, 0.25f);
        }
    }
}
