// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Signal Pistol's firework (#4105), drawn from the server's confirmed outcome (<c>ActionFx</c> with the style
    /// <c>firework</c>): the same seed gives every client the same <see cref="FireworkShow"/>.
    /// <list type="bullet">
    /// <item><b>Launch</b>: a gold muzzle flash and a puff, then the rocket — a glowing head with an ember trail and a slight
    /// wobble that lights its way (a tracked FX light) — climbs to the burst point in <see cref="FlareGunRules.FlightSeconds"/>,
    /// whistling.</item>
    /// <item><b>Burst</b> (open sky): a white-hot core, a soft halo and a coloured FX light that lights the land in the
    /// burst's colour, then the stars of the show's pattern on the <see cref="FxKit.Kind.Firework"/> emitter (with light
    /// trails where <see cref="FxKit.FireworkTrails"/>). The crackle adds a second stage of silver glitter; by day coloured
    /// smoke puffs stay behind so the burst still reads against a bright sky. The boom comes a moment later the farther
    /// the listener stands (sound at 340 m/s).</item>
    /// <item><b>Pop</b> (a roof stopped it): a small spark pop under the ceiling.</item>
    /// </list>
    /// Tiers: the star count follows <see cref="FxKit.Density"/> (High ≈ 170, Potato ≈ 60); Potato skips the glitter stage
    /// and the day smoke; <see cref="FxKit.FlashScale"/> dims the core, the halo and the light (Reduce flashes). No camera
    /// shake. When more than <see cref="MaxLiveBursts"/> bursts are alive, new ones draw half their stars.
    /// </summary>
    public static class FxFirework
    {
        /// <summary>Above this many live bursts a new one draws half its stars and no trails.</summary>
        public const int MaxLiveBursts = 6;

        private const float SpeedOfSound = 340f;
        private const float StarDrag = 1.9f; // FxKit.Firework.cs — where the drag leaves a star: speed / drag
        private const float StarGravity = 0.3f * 9.81f;

        private static readonly Color RocketGold = new Color(1f, 0.78f, 0.42f);
        private static readonly Color PuffGrey = new Color(0.82f, 0.8f, 0.78f);

        /// <summary>When each live burst ends (<c>Time.time</c>) — timestamps, not a counter a lost tween (a world torn down
        /// mid-burst) could leave high.</summary>
        private static readonly System.Collections.Generic.List<float> LiveUntil = new System.Collections.Generic.List<float>();

        /// <summary>A whole firework: the rocket from <paramref name="from"/>, then the burst (or the pop) at <paramref name="to"/>.</summary>
        public static void Play(int seed, Vector3 from, Vector3 to, bool openSky, bool daylight)
        {
            var show = FireworkShow.For(seed);
            float flight = FlareGunRules.FlightSeconds(Vector3.Distance(from, to));
            Launch(from, to, flight);
            FxKit.Delay(flight, () =>
            {
                if (openSky)
                {
                    Burst(show, to, daylight);
                }
                else
                {
                    Pop(show, to);
                }
            });
        }

        private static Color ToColor(FireworkColour c) => new Color(c.R, c.G, c.B);

        /// <summary>The rocket's climb.</summary>
        private static void Launch(Vector3 from, Vector3 to, float flight)
        {
            var axis = to - from;
            var up = axis.sqrMagnitude > 1e-4f ? axis.normalized : Vector3.up;
            FxKit.Flash(from, RocketGold, 0.55f * FxKit.FlashScale, 0.14f);
            FxKit.Burst(FxKit.Kind.Smoke, from, 4, up, 40f, 0.4f, 1.2f, 0.35f, 0.6f, 1.2f, 2f, PuffGrey);
            FxKit.Burst(FxKit.Kind.Sparks, from, 8, up, 25f, 3f, 7f, 0.03f, 0.06f, 0.15f, 0.35f, RocketGold, Color.white);
            ClientAudio.Instance?.At(FlareGunRules.LaunchCue, from, Random.Range(0.95f, 1.05f), 0.9f);

            var side = Vector3.Cross(up, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            float phase = Random.value * Mathf.PI * 2f;
            var head = new[] { from };
            var last = from;
            float acc = 0f;
            FxLights.Track(() => head[0], RocketGold, 1.1f * FxKit.FlashScale, 9f, flight);
            FxKit.Animate(flight, t =>
            {
                float e = t * (1.35f - (0.35f * t)); // quick off the muzzle, slowing a little near the top
                var p = Vector3.Lerp(from, to, e) + (side * (Mathf.Sin(phase + (t * 17f)) * 0.22f * t));
                head[0] = p;
                FxKit.Emit(FxKit.Kind.Glow, p, Vector3.zero, 0.5f, 0.06f, RocketGold);
                acc += Time.deltaTime * 90f * FxKit.Density;
                var back = last - p;
                var trailDir = back.sqrMagnitude > 1e-6f ? back.normalized : -up;
                while (acc >= 1f)
                {
                    acc -= 1f;
                    FxKit.Emit(FxKit.Kind.Sparks, Vector3.Lerp(last, p, Random.value), (trailDir * Random.Range(1f, 3f)) + (Random.insideUnitSphere * 0.6f),
                        Random.Range(0.04f, 0.08f), Random.Range(0.3f, 0.6f), Color.Lerp(RocketGold, Color.white, Random.value * 0.5f));
                }

                if (FxKit.Rich && Random.value < 0.35f)
                {
                    FxKit.Emit(FxKit.Kind.Smoke, p, Random.insideUnitSphere * 0.2f, 0.3f, 1.4f, PuffGrey);
                }

                last = p;
            });
        }

        /// <summary>The burst in the open sky.</summary>
        private static void Burst(FireworkShow show, Vector3 at, bool daylight)
        {
            float now = Time.time;
            LiveUntil.RemoveAll(t => t <= now);
            LiveUntil.Add(now + show.StarLife + 1.5f);
            bool crowded = LiveUntil.Count > MaxLiveBursts;
            var main = ToColor(show.Colours[0]);

            FxKit.Flash(at, Color.Lerp(main, Color.white, 0.6f), 7f * FxKit.FlashScale, 0.2f);
            FxKit.Flash(at, main, 13f * FxKit.FlashScale, 0.45f);
            FxLights.Flash(at, main, 3f * FxKit.FlashScale, 55f, 0.9f);

            int n = show.StarsAt(FxKit.Density * (crowded ? 0.5f : 1f));
            var kind = show.Trails && FxKit.FireworkTrails && !crowded ? FxKit.Kind.FireworkTrail : FxKit.Kind.Firework;
            for (int i = 0; i < n; i++)
            {
                var d = show.StarDirection(i, n);
                var v = new Vector3(d.X, d.Y, d.Z) * show.StarSpeed(i, n);
                float life = show.StarLife * Random.Range(0.85f, 1.15f);
                FxKit.Emit(kind, at, v, Random.Range(0.32f, 0.46f), life, ToColor(show.StarColour(i, n)));
            }

            float radius = show.Speed / StarDrag;
            bool secondStage = FxKit.Preset > QualityPreset.Potato;
            if (show.Glitter && secondStage)
            {
                Glitter(show, at, radius);
            }

            if (daylight && secondStage)
            {
                DaySmoke(show, at, radius);
            }

            AtWithDistance(FlareGunRules.BurstCue, at, Random.Range(0.92f, 1.06f), 1f, 0f);
        }

        /// <summary>The crackle's second stage: silver glitter where the stars have got to, in quick waves, with its crackle.</summary>
        private static void Glitter(FireworkShow show, Vector3 at, float radius)
        {
            float start = show.StarLife * 0.55f;
            for (int w = 0; w < 6; w++)
            {
                float when = start + (w * 0.12f);
                FxKit.Delay(when, () =>
                {
                    float sink = 0.5f * StarGravity * when * when;
                    int m = FxKit.Scaled(18);
                    for (int k = 0; k < m; k++)
                    {
                        var p = at + (Random.onUnitSphere * radius * Random.Range(0.6f, 1.05f)) + (Vector3.down * sink);
                        FxKit.Emit(FxKit.Kind.Glow, p, Vector3.zero, Random.Range(0.14f, 0.26f), Random.Range(0.06f, 0.14f), ToColor(FireworkShow.Silver));
                    }
                });
            }

            AtWithDistance(FlareGunRules.CrackleCue, at, Random.Range(0.95f, 1.05f), 0.8f, start);
        }

        /// <summary>By day: soft coloured smoke puffs where the shell broke, so the burst still reads against a bright sky.</summary>
        private static void DaySmoke(FireworkShow show, Vector3 at, float radius)
        {
            int puffs = FxKit.Scaled(14);
            for (int k = 0; k < puffs; k++)
            {
                var p = at + (Random.onUnitSphere * radius * Random.Range(0.3f, 0.9f));
                var tint = Color.Lerp(ToColor(show.StarColour(k, puffs)), new Color(0.86f, 0.86f, 0.86f), 0.45f);
                FxKit.Emit(FxKit.Kind.Smoke, p, Random.insideUnitSphere * 0.3f, Random.Range(2.5f, 4f), Random.Range(4f, 6f), tint);
            }
        }

        /// <summary>A roof stopped the rocket: a small, harmless spark pop just below it.</summary>
        private static void Pop(FireworkShow show, Vector3 at)
        {
            var main = ToColor(show.Colours[0]);
            FxKit.Flash(at, Color.Lerp(main, Color.white, 0.5f), 1.2f * FxKit.FlashScale, 0.15f);
            FxKit.Burst(FxKit.Kind.Sparks, at, 26, Vector3.zero, 0f, 2f, 6f, 0.04f, 0.08f, 0.3f, 0.7f, main, Color.white);
            FxLights.Flash(at, main, 1.5f * FxKit.FlashScale, 10f, 0.35f);
            ClientAudio.Instance?.At(FlareGunRules.BurstCue, at, 1.6f, 0.45f);
        }

        /// <summary>Plays a cue at <paramref name="at"/> after <paramref name="after"/> seconds plus the time the sound takes
        /// to reach the camera.</summary>
        private static void AtWithDistance(string cue, Vector3 at, float pitch, float vol, float after)
        {
            var cam = Camera.main;
            float travel = cam != null ? Vector3.Distance(cam.transform.position, at) / SpeedOfSound : 0f;
            FxKit.Delay(after + travel, () => ClientAudio.Instance?.At(cue, at, pitch, vol));
        }
    }
}
