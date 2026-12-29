// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The animal of the film's meadow (<see cref="FilmAnimal"/>): built by the game's own <see cref="CreatureBuilder"/> and moved by its own
    /// <see cref="CreatureAnimator"/>. The film only wakes it in time and tells it from when on it can see the ship; that it lifts its head
    /// and looks after it is what a shy animal does.
    /// </summary>
    internal sealed class FilmMeadowAnimal
    {
        private readonly GameObject _root, _floor;
        private readonly CreatureAnimator _animator;
        private readonly NetCreature _net;

        private FilmMeadowAnimal(GameObject root, GameObject floor, CreatureAnimator animator, NetCreature net)
            => (_root, _floor, _animator, _net) = (root, floor, animator, net);

        /// <summary>Builds it on its place, held still. Null when it could not be built: the log says why.</summary>
        /// <param name="film">The film's root.</param>
        /// <param name="land">The set it stands in.</param>
        public static FilmMeadowAnimal Build(Transform film, FilmLandscape land)
        {
            var net = FilmAnimal.Net();
            var root = new GameObject("FilmAnimal");
            root.transform.SetParent(film, false);
            root.transform.position = IntroFilmSet.U(FilmAnimal.At);
            try
            {
                new CreatureBuilder { Ground = land.Ground, Planets = land.Planet }.Build(root, net);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FilmSet] The animal could not be built, the film stays in space: {e}");
            }

            root.transform.rotation = Quaternion.Euler(0f, FilmAnimal.Heading, 0f);
            if (!root.TryGetComponent<CreatureAnimator>(out var animator))
            {
                Object.Destroy(root);
                return null;
            }

            var floor = Floor(film, root.transform.position, 4f);
            BlobShadow.Attach(root, land.Game, 0.75f * net.Size);
            var animal = new FilmMeadowAnimal(root, floor, animator, net);
            animal.Hold(awake: false, sees: false, Vector3.zero);
            return animal;
        }

        /// <summary>A flat place for a contact shadow to fall on: the set's chunks have no colliders.</summary>
        internal static GameObject Floor(Transform film, Vector3 at, float side)
        {
            var floor = new GameObject("FilmFloor");
            floor.transform.SetParent(film, false);
            floor.transform.position = at + (Vector3.down * 0.1f);
            floor.AddComponent<BoxCollider>().size = new Vector3(side, 0.2f, side);
            return floor;
        }

        /// <summary>One frame, in every shot on the ground: it wakes up before its own begins.</summary>
        public void Draw(FilmShot shot, float time, FilmFrame frame)
            => Hold(FilmAnimal.Awake(shot, time), FilmAnimal.Sees(shot, time), IntroFilmSet.U(frame.Ship));

        public void Leave()
        {
            Object.Destroy(_root);
            Object.Destroy(_floor);
        }

        private void Hold(bool awake, bool sees, Vector3 ship)
        {
            if (_animator == null)
            {
                return;
            }

            _animator.SetMotion(_net.Motion, airborne: false, perched: false);
            _animator.SetLod(CreatureLod.Near);
            _animator.SetIndividual(_net.Id, frozen: !awake, dazed: false);
            _animator.SetGazeTarget(ship, sees);
        }
    }
}
