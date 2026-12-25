// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One recording of the species parade (<see cref="SpeciesParade"/>): each frame shows one animal alone on the stage
    /// (<see cref="ParadeStage"/>), built by the game's own <see cref="CreatureBuilder"/> from data the client makes itself —
    /// no server animal is involved. Shown twice, every animal stands there first with the old body
    /// (<see cref="LookProbe.AnimalsOff"/>) and then with the new one, from the same camera.
    /// <para>The clock runs at 60 pictures a second here: the traced light needs its frames after the camera has moved, and
    /// so many frames of a slower clock would last long enough for the animals to start their idle gestures, each at another
    /// moment.</para>
    /// </summary>
    internal sealed class ParadeRun
    {
        /// <summary>Frames between the moment an animal stands in its picture and the picture: a little over a second of
        /// breathing, and enough for the traced light to gather.</summary>
        private const int SettleFrames = 72;

        private const int MeasureFrames = 20; // until the legs are planted and a perched flier has folded its wings
        private const int Clock = 60;
        private const float Fill = 0.6f;

        private readonly GameBootstrap _game;
        private readonly ParadeStage _stage;
        private readonly IReadOnlyList<SpeciesParade.Entry> _row;
        private readonly bool _twice, _wasOff;
        private readonly float _fieldOfView;

        private GameObject _root;
        private CreatureAnimator _animator;
        private NetCreature _animal;
        private readonly List<Vector3> _body = new List<Vector3>(); // the corners of its parts about its spot, unturned
        private float _yaw;

        public ParadeRun(GameBootstrap game, ParadeStage stage, IReadOnlyList<SpeciesParade.Entry> row, bool twice, float fieldOfView)
        {
            _game = game;
            _stage = stage;
            _row = row;
            _twice = twice;
            _fieldOfView = fieldOfView;
            _wasOff = LookProbe.AnimalsOff;
            _body.Add(new Vector3(-0.6f, 0f, -0.6f)); // until the first animal is measured: something a metre high
            _body.Add(new Vector3(0.6f, 1.2f, 0.6f));
            Aim();
        }

        /// <summary>How many pictures the row gives.</summary>
        public int Frames => _row.Count * (_twice ? 2 : 1);

        /// <summary>The camera for the animal on the stage.</summary>
        public Vector3 Position { get; private set; }

        /// <inheritdoc cref="Position"/>
        public Quaternion Rotation { get; private set; }

        /// <summary>Puts the animal of a frame on the stage and lets it stand there until the picture can be taken;
        /// <paramref name="hold"/> keeps the camera at its pose and is called every frame.</summary>
        public IEnumerator Show(int frame, Action hold)
        {
            Time.captureFramerate = Clock;
            var entry = _row[_twice ? frame / 2 : frame];
            bool second = _twice && frame % 2 == 1;
            if (!second)
            {
                yield return Measure(entry, hold);
                Aim();
            }

            LookProbe.AnimalsOff = _twice ? !second : _wasOff;
            Build(entry, _yaw);
            for (int i = 0; i < SettleFrames; i++)
            {
                Pose(entry);
                hold();
                yield return null;
            }

            Pose(entry);
            HideWild(true);
            Report(entry, frame);
        }

        /// <summary>The world's own animals leave the picture while the row is shown: a grazing giant stood in front of half of it.</summary>
        private void HideWild(bool hidden)
        {
            var wild = UnityEngine.Object.FindAnyObjectByType<CreatureView>(); // they hang below its object, not below the server link
            if (wild == null)
            {
                return;
            }

            foreach (Transform child in wild.transform)
            {
                if (!child.name.StartsWith("Creature_", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var part in child.GetComponentsInChildren<Renderer>(true))
                {
                    part.forceRenderingOff = hidden;
                }
            }
        }

        /// <summary>Clears the stage and puts the switch back where it was.</summary>
        public void End()
        {
            Clear();
            HideWild(false);
            LookProbe.AnimalsOff = _wasOff;
        }

        /// <summary>How large the animal is in its standing pose — with the old and the new body, when both are shown, so the
        /// pair is taken from one camera.</summary>
        private IEnumerator Measure(SpeciesParade.Entry entry, Action hold)
        {
            bool any = false;
            for (int pass = 0; pass < (_twice ? 2 : 1); pass++) // the old body, then the new one
            {
                LookProbe.AnimalsOff = _twice ? pass == 0 : _wasOff;
                Build(entry, 0f);
                for (int i = 0; i < MeasureFrames; i++)
                {
                    Pose(entry);
                    hold();
                    yield return null;
                }

                any |= AddCorners(fresh: !any);
            }
        }

        private void Aim()
        {
            _stage.Aim(_body, _fieldOfView, Fill, out var position, out var rotation, out _yaw);
            Position = position;
            Rotation = rotation;
        }

        private void Build(SpeciesParade.Entry entry, float yaw)
        {
            Clear();
            _animal = SpeciesParade.ToNet(entry);
            _root = new GameObject("Parade_" + entry.Key);
            _root.transform.SetParent(_game.transform, true);
            _root.transform.position = _stage.Spot + (Vector3.up * Lift(entry, _animal));
            (_animal.X, _animal.Y, _animal.Z) = (_root.transform.position.x, _root.transform.position.y, _root.transform.position.z);

            // The idle gestures and blinks draw from the shared random numbers: both bodies get the same ones.
            UnityEngine.Random.InitState(CreatureCoat.StableIdHash(entry.Key));
            try
            {
                new CreatureBuilder { Ground = _stage.Ground, Planets = PlanetOf }.Build(_root, _animal);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Clip] parade: {entry.Key} could not be built: {e}"); // the row goes on without it
            }

            if (_animal.Habitat != "Water" && _animal.Size <= 4f)
            {
                // The contact shadow the creature view gives it.
                float wide = _animal.Size > 1.5f ? 0.75f : 0.5f;
                BlobShadow.Attach(_root, _game, wide * Mathf.Clamp(_animal.Size, 0.4f, 4f), flier: _animal.Habitat == "Air");
            }

            _root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _animator = _root.GetComponent<CreatureAnimator>();
        }

        /// <summary>What the creature view tells a calm animal near the player every frame; it looks ahead, not at the
        /// camera, so the head is seen as it is carried.</summary>
        private void Pose(SpeciesParade.Entry entry)
        {
            if (_animator == null)
            {
                return;
            }

            _animator.SetMotion(_animal.Motion, entry.Pose == ParadePose.Fly, entry.Pose == ParadePose.Perch);
            _animator.SetGazeTarget(Vector3.zero, false);
            _animator.SetLod(CreatureLod.Near);
        }

        /// <summary>How high above the ground the root is held.</summary>
        private static float Lift(SpeciesParade.Entry entry, NetCreature animal) => entry.Pose switch
        {
            ParadePose.Fly => 0.6f + (0.6f * animal.Size),
            ParadePose.Swim => 0.3f + (0.5f * animal.Size),
            _ => 0f,
        };

        private PlanetType PlanetOf(string key) => _game.Content?.GetPlanet(key);

        /// <summary>Notes the corners of every drawn part (the coat's blades left out); <paramref name="fresh"/> forgets the
        /// animal before. False, and nothing forgotten, when no part was built.</summary>
        private bool AddCorners(bool fresh)
        {
            bool any = false;
            foreach (var filter in _root.GetComponentsInChildren<MeshFilter>(false))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || filter.name.StartsWith(CoatMotion.Mark.ToString(), StringComparison.Ordinal)
                    || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled)
                {
                    continue;
                }

                if (fresh)
                {
                    _body.Clear();
                    fresh = false;
                }

                any = true;
                var box = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    _body.Add(filter.transform.TransformPoint(corner) - _stage.Spot);
                }
            }

            return any;
        }

        /// <summary>The log line a picture is named by; the renderer count is what the animal costs to draw.</summary>
        private void Report(SpeciesParade.Entry entry, int frame)
        {
            int parts = 0, coat = 0;
            float top = 0f;
            foreach (var corner in _body)
            {
                top = Mathf.Max(top, corner.y);
            }

            foreach (var renderer in _root.GetComponentsInChildren<Renderer>(false))
            {
                bool blades = renderer.name.StartsWith(CoatMotion.Mark.ToString(), StringComparison.Ordinal);
                parts += blades ? 0 : 1;
                coat += blades ? 1 : 0;
            }

            Debug.Log($"[Clip] parade: frame {frame + 1}/{Frames} shows {entry.Key} '{_animal.Name}' ({(LookProbe.AnimalsOff ? "old" : "new")} body), "
                      + $"{entry.Planet} {_animal.SpeciesId}, {_animal.Habitat} {_animal.BodyPlan}, size {_animal.Size:F2}, legs {_animal.Legs}, "
                      + $"segments {_animal.BodySegments}, hide {_animal.Hide}, top {top:F2} m, renderers {parts} + {coat} coat");
        }

        private void Clear()
        {
            if (_root != null)
            {
                _root.SetActive(false); // gone from this frame's picture already, not only at its end
                UnityEngine.Object.Destroy(_root);
            }

            _root = null;
            _animator = null;
        }
    }
}
