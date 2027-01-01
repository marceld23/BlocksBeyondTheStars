// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The living Grand Technician (#4924) on the screen: the eye and four groups of stones (<see cref="TechnicianBody"/>), each one mesh
    /// and one transform that <see cref="TechnicianMotion"/> moves — five draws for the whole figure and nothing rebuilt while it floats.
    /// It carries its own two materials, so its light can follow its speech. From Medium up it also throws a faint red light.
    /// The waking scene hides it until its stones have come together (<see cref="AquarisWakeScene"/>).
    /// </summary>
    public sealed class TechnicianFigure : MonoBehaviour
    {
        /// <summary>Further away than this it hangs still (metres).</summary>
        private const float MovesWithin = 48f;

        private static readonly Color EyeLightColour = new Color(1f, 0.45f, 0.35f);
        private static readonly List<TechnicianFigure> Shown = new List<TechnicianFigure>();

        private readonly TechnicianMotion _motion = new TechnicianMotion();
        private readonly Transform[] _groups = new Transform[TechnicianBody.Groups];
        private readonly Mesh[] _meshes = new Mesh[TechnicianBody.Groups];
        private Material _stone;
        private Material _eye;
        private Texture2D _eyePicture;
        private bool _rounded;
        private bool _hidden;
        private int _light;

        /// <summary>Builds the figure under <paramref name="parent"/>, whose origin is the spot on the ground below it.</summary>
        public static TechnicianFigure Build(Transform parent)
        {
            var go = new GameObject("TechnicianBody");
            go.transform.SetParent(parent, false);
            var figure = go.AddComponent<TechnicianFigure>();
            figure.Make();
            return figure;
        }

        /// <summary>The figure shown within <paramref name="reach"/> metres of <paramref name="feet"/> (scene space), or null.</summary>
        public static TechnicianFigure Near(Vector3 feet, float reach)
        {
            foreach (var figure in Shown)
            {
                if (figure != null && (figure.transform.position - feet).sqrMagnitude <= reach * reach)
                {
                    return figure;
                }
            }

            return null;
        }

        /// <summary>While the waking scene plays, its stones stand in for the figure.</summary>
        public bool Hidden
        {
            get => _hidden;
            set
            {
                if (_hidden == value)
                {
                    return;
                }

                _hidden = value;
                foreach (var group in _groups)
                {
                    if (group != null) // the game may be closing
                    {
                        group.gameObject.SetActive(!value);
                    }
                }
            }
        }

        /// <summary>The waking scene is over: the figure shows itself in the pose the scene ended in.</summary>
        public void TakeOver(float yaw)
        {
            _motion.Restart(yaw);
            Hidden = false;
            Pose(FxKit.ReducedEffects);
        }

        /// <summary>It says something for <paramref name="seconds"/>: its signs shine and its halo beats.</summary>
        public void Speak(float seconds) => _motion.Speak(seconds);

        /// <summary>It is glad: the halo runs once around.</summary>
        public void Spin() => _motion.Spin();

        /// <summary>One frame on. <paramref name="homeYaw"/> is the server's facing; <paramref name="player"/> is where the player's head
        /// is when it may look at them.</summary>
        public void Tick(float dt, float homeYaw, Vector3? player, float distance)
        {
            if (GlyphStones.Rounded != _rounded)
            {
                Shape(); // the quality preset changed
            }

            Light();
            if (_hidden || distance > MovesWithin)
            {
                _motion.Step(0f, homeYaw, false, default, false); // no time passes; a new figure still takes the server's facing
                transform.rotation = Quaternion.Euler(0f, _motion.BodyYaw, 0f);
                return;
            }

            bool calm = FxKit.ReducedEffects;
            var to = player.HasValue ? player.Value - (transform.position + (Vector3.up * TechnicianBody.EyeHeight)) : Vector3.zero;
            _motion.Step(dt, homeYaw, player.HasValue, new System.Numerics.Vector3(to.x, to.y, to.z), calm);
            Pose(calm);
        }

        private void Pose(bool calm)
        {
            transform.rotation = Quaternion.Euler(0f, _motion.BodyYaw, 0f); // the body turns by itself, not with the root
            for (int i = 0; i < _groups.Length; i++)
            {
                var group = (TechnicianGroup)i;
                var pose = _motion.Pose(group, calm);
                _groups[i].localPosition = GlyphStones.ToUnity(TechnicianBody.Pivot(group) + pose.Offset);
                _groups[i].localRotation = GlyphStones.ToUnity(pose.Turn);
                _groups[i].localScale = GlyphStones.ToUnity(pose.Scale);
            }

            bool steady = calm || FxKit.ReduceFlashes;
            GlyphStones.SetGlow(_stone, _motion.StoneLight(steady));
            GlyphStones.SetGlow(_eye, _motion.EyeLight(steady));
        }

        private void Make()
        {
            _stone = GlyphStones.NewMaterial(TechnicianMotion.StoneGlow);
            _eyePicture = GlyphStones.NewTexture("TechnicianEye", TechnicianEye.Size, TextureWrapMode.Clamp);
            _eyePicture.LoadRawTextureData(TechnicianEye.Paint(1f));
            _eyePicture.Apply();
            _eye = GlyphStones.NewLit("TechnicianEye", _eyePicture, TechnicianMotion.EyeGlow);
            for (int i = 0; i < _groups.Length; i++)
            {
                var group = (TechnicianGroup)i;
                _groups[i] = GlyphStones.Part(group.ToString(), transform, null, group == TechnicianGroup.Eye ? _eye : _stone).transform;
                _groups[i].localPosition = GlyphStones.ToUnity(TechnicianBody.Pivot(group));
            }

            Shape();
            Shown.Add(this);
        }

        /// <summary>Builds the meshes, with cut edges or without.</summary>
        private void Shape()
        {
            _rounded = GlyphStones.Rounded;
            for (int i = 0; i < _groups.Length; i++)
            {
                Destroy(_meshes[i]);
                _meshes[i] = (TechnicianGroup)i == TechnicianGroup.Eye ? EyeMesh() : GroupMesh((TechnicianGroup)i);
                _groups[i].GetComponent<MeshFilter>().sharedMesh = _meshes[i];
            }
        }

        /// <summary>The eye's mesh around its own middle: an octagon with a domed front on every preset (one box, so it costs nothing).</summary>
        internal static Mesh EyeMesh()
        {
            var mesh = new StoneMesh();
            mesh.AddFromFront(default, new System.Numerics.Vector3(TechnicianBody.EyeWidth, TechnicianBody.EyeWidth, TechnicianBody.EyeDepth), TechnicianBody.EyeCut);
            return GlyphStones.ToMesh(mesh, "TechnicianEye");
        }

        private static Mesh GroupMesh(TechnicianGroup group)
        {
            var mesh = new StoneMesh();
            for (int i = 0; i < TechnicianBody.Stones.Count; i++)
            {
                var s = TechnicianBody.Stones[i];
                if (s.Group == group)
                {
                    mesh.AddStone(s.Centre, s.Size, s.Turn, GlyphStones.Cut, i);
                }
            }

            return GlyphStones.ToMesh(mesh, "Technician" + group);
        }

        /// <summary>The faint red light around it, from Medium up.</summary>
        private void Light()
        {
            bool wanted = !_hidden && FxKit.Preset >= QualityPreset.Medium;
            bool there = _light != 0 && FxLights.Has(_light);
            if (wanted && !there)
            {
                _light = FxLights.Attach(_groups[(int)TechnicianGroup.Eye], Vector3.zero, EyeLightColour, 0.8f, 5f);
            }
            else if (!wanted && there)
            {
                FxLights.Remove(_light);
                _light = 0;
            }
        }

        private void OnDestroy()
        {
            Shown.Remove(this);
            FxLights.Remove(_light);
            foreach (var mesh in _meshes)
            {
                Destroy(mesh);
            }

            Destroy(_stone);
            Destroy(_eye);
            Destroy(_eyePicture);
        }
    }
}
