// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Plays a film's sound cues (<see cref="FilmTimeline.Sounds"/>) on the film's clock: one source for each cue while it lasts, its volume
    /// and pitch from the data, under the player's effects volume. The music is not touched: the menu's own track carries the film.
    /// </summary>
    internal sealed class FilmSounds
    {
        private readonly GameObject _host;
        private readonly ClientSettings _settings;
        private readonly Dictionary<FilmSound, AudioSource> _playing = new Dictionary<FilmSound, AudioSource>();

        private readonly List<ResourceRequest> _held = new List<ResourceRequest>();

        /// <param name="host">Where the sources sit; they go with it.</param>
        /// <param name="settings">The player's volumes.</param>
        /// <param name="soon">Shots whose clips are asked for at once, on a worker, and held: no cut waits for the disk.</param>
        public FilmSounds(GameObject host, ClientSettings settings, IEnumerable<FilmShot> soon)
        {
            _host = host;
            _settings = settings;
            foreach (var shot in soon)
            {
                foreach (var sound in shot.Sounds)
                {
                    _held.Add(Resources.LoadAsync<AudioClip>("audio/" + sound.Clip));
                }
            }
        }

        /// <summary>Once per frame. A cue whose clip is missing stays silent.</summary>
        public void Follow(FilmTimeline film, float time)
        {
            float level = _settings != null ? Mathf.Clamp01(_settings.SfxVolume) : 1f;
            foreach (var (sound, start) in film.Sounds)
            {
                bool on = time >= start && time < start + sound.Length;
                if (!_playing.TryGetValue(sound, out var source))
                {
                    if (!on)
                    {
                        continue;
                    }

                    _playing[sound] = source = Begin(sound);
                }

                if (source == null)
                {
                    continue;
                }

                var (volume, pitch) = sound.At(time - start);
                source.volume = volume * level;
                source.pitch = pitch;
                if (!on)
                {
                    Object.Destroy(source);
                    _playing[sound] = null;
                }
            }
        }

        private AudioSource Begin(FilmSound sound)
        {
            var clip = Resources.Load<AudioClip>("audio/" + sound.Clip);
            if (clip == null)
            {
                return null;
            }

            var source = _host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = sound.Loop;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.volume = 0f;
            source.time = Mathf.Clamp(sound.From, 0f, Mathf.Max(0f, clip.length - 0.05f));
            source.Play();
            return source;
        }
    }
}
