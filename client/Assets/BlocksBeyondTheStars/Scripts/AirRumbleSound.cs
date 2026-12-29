// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The two loops of a ship shaken by the air (#4804): the deep rush of a dive and the rattle of the hull. They follow the strength
    /// frame by frame at the level of the effects slider and stop when it is zero.
    /// </summary>
    internal sealed class AirRumbleSound
    {
        private const float RumbleShare = 0.75f;
        private const float RattleShare = 0.4f;

        /// <summary>The steepest a loop's level climbs or falls in a second: no click, and silent within a third of a second.</summary>
        private const float Slope = 3f;

        private readonly AudioSource _rumble;
        private readonly AudioSource _rattle;

        public AirRumbleSound(Transform parent)
        {
            _rumble = Loop(parent, "EntryRumble");
            _rattle = Loop(parent, "HullRattle");
        }

        /// <summary>One frame: the strength of the dive in air and of the bad weather, both 0..1.</summary>
        public void Set(float dive, float weather)
        {
            var audio = ClientAudio.Instance;
            float level = audio != null ? audio.SfxLevel : 0f;
            Drive(_rumble, audio, "entry_rumble_loop", Mathf.Max(dive, 0.35f * weather) * RumbleShare * level, 0.88f + (0.2f * dive));
            Drive(_rattle, audio, "hull_rattle_loop", Mathf.Max(0.6f * dive, weather) * RattleShare * level, 0.92f + (0.16f * Mathf.Max(dive, weather)));
        }

        public void Stop()
        {
            Silence(_rumble);
            Silence(_rattle);
        }

        private static void Drive(AudioSource source, ClientAudio audio, string clip, float volume, float pitch)
        {
            if (source == null)
            {
                return;
            }

            if (source.clip == null && volume > 0f)
            {
                source.clip = audio.Clip(clip);
            }

            source.volume = Mathf.MoveTowards(source.volume, volume, Time.unscaledDeltaTime * Slope);
            source.pitch = pitch;
            if (source.volume <= 0f)
            {
                Silence(source);
            }
            else if (!source.isPlaying && source.clip != null)
            {
                source.Play();
            }
        }

        private static void Silence(AudioSource source)
        {
            if (source != null && source.isPlaying)
            {
                source.Stop();
            }
        }

        private static AudioSource Loop(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = 0f; // the pilot sits in it
            return source;
        }
    }
}
