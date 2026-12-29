// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The engine of the own ship over a planet (#4794): the loops and the mix of the flight in space
    /// (<see cref="SpaceFlightAudio"/>, <see cref="FlightEngineMix"/>), without the things only space has.</summary>
    internal sealed class FlyingShipSound
    {
        private readonly GameObject _host;
        private AudioSource _idle, _thrust, _boost, _cockpit;
        private float _pitch = 1f;

        internal FlyingShipSound(GameObject host)
        {
            _host = host;
        }

        internal void Start()
        {
            Stop();
            _idle = Loop("engine_idle");
            _thrust = Loop("engine_thrust");
            _boost = Loop("engine_boost");
            _cockpit = Loop("cockpit_ambience");
            _pitch = 1f;
        }

        internal void Stop()
        {
            foreach (var loop in new[] { _idle, _thrust, _boost, _cockpit })
            {
                if (loop != null)
                {
                    Object.Destroy(loop);
                }
            }

            _idle = _thrust = _boost = _cockpit = null;
        }

        /// <summary>One frame. <paramref name="thrust"/> and <paramref name="speedShare"/> run from 0 to 1.</summary>
        internal void Tick(float thrust, float speedShare, bool boost, bool firstPerson)
        {
            float dt = Time.deltaTime, volume = ClientAudio.EffectsVolume;
            var mix = FlightEngineMix.Target(FlightEnginePhase.Cruise, thrust, speedShare, boost, firstPerson);
            _pitch = FlightEngineMix.Ease(_pitch, mix.Pitch, dt, FlightEngineMix.PitchSeconds, FlightEngineMix.PitchSeconds);
            Ease(_idle, mix.Idle * volume, _pitch, dt, FlightEngineMix.IdleSeconds, FlightEngineMix.IdleSeconds);
            Ease(_thrust, mix.Thrust * volume, _pitch, dt, FlightEngineMix.ThrustRiseSeconds, FlightEngineMix.ThrustFallSeconds);
            Ease(_boost, mix.Boost * volume, _pitch, dt, FlightEngineMix.BoostRiseSeconds, FlightEngineMix.BoostFallSeconds);
            Ease(_cockpit, mix.Cockpit * volume, 1f, dt, FlightEngineMix.CockpitSeconds, FlightEngineMix.CockpitSeconds);
        }

        private AudioSource Loop(string id)
        {
            var clip = ClientAudio.Instance != null ? ClientAudio.Instance.Clip(id) : null;
            clip = clip != null ? clip : Resources.Load<AudioClip>("audio/" + id);
            if (clip == null)
            {
                return null;
            }

            var loop = _host.AddComponent<AudioSource>();
            loop.clip = clip;
            loop.loop = true;
            loop.playOnAwake = false;
            loop.spatialBlend = 0f;
            loop.dopplerLevel = 0f;
            loop.volume = 0f;
            loop.Play();
            return loop;
        }

        private static void Ease(AudioSource loop, float volume, float pitch, float dt, float rise, float fall)
        {
            if (loop != null)
            {
                loop.volume = Mathf.Clamp01(FlightEngineMix.Ease(loop.volume, volume, dt, rise, fall));
                loop.pitch = pitch;
            }
        }
    }
}
