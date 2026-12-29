// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The film's second half on the screen (#4770): the landscape set (<see cref="FilmLandscape"/>) with what moves in it — the ship and its
    /// trail, the animal of the meadow, the dust of the landing, the lights of the town. When each of it happens is data
    /// (<see cref="GroundShots"/>, <see cref="FilmAnimal"/>); this class hands it out, one frame at a time. Everything is made while the
    /// space shots run, a small piece per frame: the land first, which takes the longest, then the figures and the sounds. If the land
    /// or the animal does not come, the stage never gets ready and the film ends in space.
    /// </summary>
    internal sealed class FilmGroundStage : IFilmStage
    {
        private readonly Transform _root;
        private readonly IntroFilmSet _set;
        private readonly FilmLandscape _landscape;
        private readonly List<ResourceRequest> _clips = new List<ResourceRequest>(); // held, so that no cue reads from the disk
        private FilmMeadowAnimal _animal;
        private FilmShipTrail _trail;
        private FilmTouchdown _touchdown;
        private GameObject _ownEffects;
        private int _made;
        private GameObject _lampStand;
        private int _lamp;
        private FilmShot _lit;

        /// <param name="shell">Content and settings.</param>
        /// <param name="root">The film's root.</param>
        /// <param name="camera">The film's camera.</param>
        /// <param name="set">The space set: its ship plays on.</param>
        /// <param name="reading">The landscape's file, if reading it has begun already.</param>
        public FilmGroundStage(AppShell shell, Transform root, Camera camera, IntroFilmSet set, FilmSetReading reading)
        {
            (_root, _set) = (root, set);
            _landscape = new FilmLandscape(shell, root, camera, reading);
        }

        /// <inheritdoc/>
        public bool Ready { get; private set; }

        /// <inheritdoc/>
        public bool Failed => _landscape.Failed;

        /// <inheritdoc/>
        public bool NeedsDark => _landscape.NeedsDark;

        /// <inheritdoc/>
        public void Prepare(float seconds)
        {
            if (Ready || Failed)
            {
                return;
            }

            if (!_landscape.Ready)
            {
                _landscape.Step(seconds);
                return;
            }

            switch (_made++)
            {
                case 0:
                    HoldEffects();
                    break;
                case 1:
                    _animal = FilmMeadowAnimal.Build(_root, _landscape);
                    break;
                case 2:
                    _trail = new FilmShipTrail(_root);
                    break;
                case 3:
                    _touchdown = new FilmTouchdown(_root, _landscape, _set.Ship);
                    break;
                default:
                    Ready = _animal != null && _set.Ship != null && !NextClip() && _clips.TrueForAll(c => c.isDone);
                    break;
            }
        }

        /// <inheritdoc/>
        public float Draw(FilmShot shot, float time, FilmFrame frame)
        {
            _landscape.Draw(shot.Daylight, time / shot.Length, FilmViews.HasTown(shot.Id) ? GroundShots.LampsLit(time) : FilmLandscape.NoTown);
            IntroFilmSet.PlaceShip(_set.Ship, frame);
            _set.Ship.position += Vector3.down * GroundShots.Sunk(shot, time);
            _set.CastShadow(shot.Id == GroundShots.LandingShot); // the sun is so low that its shadow would sweep over the whole meadow
            LightLamp(shot);
            _set.Engines(GroundShots.Engines(shot, time));
            _set.Spark(frame, shot.Id == GroundShots.ShoreShot ? 1f : 0f);
            _animal?.Draw(shot, time, frame);
            _trail?.Draw(shot, time);
            _touchdown?.Draw(shot, time, frame);
            return _landscape.Settled ? 0f : 1f; // the first frames of the land are not finished: behind the cloud
        }

        /// <inheritdoc/>
        public void Leave()
        {
            Ready = false;
            _animal?.Leave();
            _trail?.Leave();
            _touchdown?.Leave();
            (_animal, _trail, _touchdown) = (null, null, null);
            FxLights.Remove(_lamp);
            (_lamp, _lit) = (0, null);
            if (_lampStand != null)
            {
                Object.Destroy(_lampStand);
                _lampStand = null;
            }

            _landscape.Leave();
            _clips.Clear();
            if (_ownEffects != null)
            {
                Object.Destroy(_ownEffects);
                _ownEffects = null;
            }
        }

        /// <summary>The shot's own lamp (<see cref="FilmShot.Lamp"/>): it goes on with the cut and off with the next one.</summary>
        private void LightLamp(FilmShot shot)
        {
            if (shot == _lit && (shot.Lamp == null || FxLights.Has(_lamp)))
            {
                return;
            }

            _lit = shot;
            FxLights.Remove(_lamp);
            _lamp = 0;
            if (shot.Lamp == null)
            {
                return;
            }

            if (_lampStand == null)
            {
                _lampStand = new GameObject("FilmLamp");
                _lampStand.transform.SetParent(_root, false);
            }

            var color = shot.Lamp.Color;
            _lampStand.transform.position = IntroFilmSet.U(shot.Lamp.At);
            _lamp = FxLights.Attach(_lampStand.transform, Vector3.zero, new Color(color.X, color.Y, color.Z), shot.Lamp.Strength, shot.Lamp.Radius);
        }

        /// <summary>The effects' host. Without a world there is none yet; one that was made for the film goes with it.</summary>
        private void HoldEffects()
        {
            if (FxKit.Instance == null)
            {
                _ownEffects = FxKit.Ensure().gameObject;
            }
        }

        /// <summary>Asks for one more sound of the shots, on a worker; false when all of them are there.</summary>
        private bool NextClip()
        {
            int known = _clips.Count, seen = 0;
            var asked = new HashSet<string>();
            foreach (var shot in IntroFilm.Surface)
            {
                foreach (var sound in shot.Sounds)
                {
                    if (asked.Add(sound.Clip) && seen++ == known)
                    {
                        _clips.Add(Resources.LoadAsync<AudioClip>("audio/" + sound.Clip));
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
