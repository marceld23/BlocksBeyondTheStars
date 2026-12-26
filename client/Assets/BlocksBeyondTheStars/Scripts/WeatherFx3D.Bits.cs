// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The joint between the weather's pool of drops and its finer look (<see cref="WeatherBits"/>, desktop from Medium up). The pool
    /// stays what it was: the same number of drops in the same places at the same speed. Only flakes sway instead of
    /// following one sine (<see cref="WeatherBitRules.Sway"/>), and the splash of a drop has a form.
    /// </summary>
    public sealed partial class WeatherFx3D
    {
        private WeatherBits _bits;      // made with the first weather on such a client
        private ParticleSystem _shown;  // the system that drew the last frame

        private void OnDestroy()
        {
            _bits?.Release();
            _bits = null;
        }

        /// <summary>The finer look of this weather, or null where the dots and bars draw it.</summary>
        private WeatherBitLook FinerLook(WorldEnvironment env, string precip)
            => WeatherBits.For(ref _bits, transform, Pool)?.Wear(precip, env.Weather == "storm", env.Temperature <= WindGrit.FreezingAir);

        /// <summary>Hands the frame's drops to the system that draws them and empties the other one: the preset may change in the
        /// middle of a snowfall.</summary>
        private void Show(int live, bool finer)
        {
            _shown = finer ? _bits.Drops : _ps;
            _shown.SetParticles(_particles, live);
            if (!finer)
            {
                _bits?.Hide(_particles);
            }
            else if (_ps.particleCount > 0)
            {
                _ps.SetParticles(_particles, 0);
            }
        }

        /// <summary>How drop <paramref name="i"/> moves (m/s): along the wind, down (or up), and swirling across the wind.</summary>
        private Vector3 Velocity(int i, in DropFrame f)
        {
            float vertical = _speed[i] * f.S.Fall * (f.S.Rises ? 1f : -1f);
            if (f.Look != null && f.Look.Sways)
            {
                var (across, along, fall) = WeatherBitRules.Sway(f.Look, i, f.T, f.S.Drift);
                var downwind = new Vector3(f.Across.z, 0f, -f.Across.x);
                return f.Drive + (f.Across * across) + (downwind * along) + new Vector3(0f, vertical * fall, 0f);
            }

            float wobble = Mathf.Sin(f.T * 2.2f + i) * f.S.Drift; // flakes/embers/sand swirl across the wind
            return f.Drive + f.Across * wobble + new Vector3(0f, vertical, 0f);
        }

        /// <summary>The splash with a form, just above <paramref name="surface"/> or — a drop ends at the top of the water's cell —
        /// on the water below it.</summary>
        private void FinerSplash(Vector3 at, Vector3 surface, Color c)
        {
            var below = Vector3Int.FloorToInt(at + (Vector3.down * 0.1f));
            bool water = Game != null && Game.World != null && Game.Content?.BlockById(Game.World.GetBlock(below.x, below.y, below.z))?.Key == "water";
            c.a *= WeatherBitRules.SplashAlpha / 0.45f; // droplets need more than the wide puff; acid stays the stronger one
            if (water)
            {
                surface.y = below.y + 1f - ChunkMesher.WaterSurfaceInset;
            }

            _bits.Splash(surface, c, water, (float)_rng.NextDouble());
        }
    }
}
