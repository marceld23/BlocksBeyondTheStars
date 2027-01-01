// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Aquaris;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The waking of a Grand Technician (#4924): the white eye stone lifts off and turns pink, 32 stones rise out of the ground around it
    /// on the notes of the sound, and with the last chord the eye opens, warm red — nine seconds, or one calm second with Reduced effects. The
    /// timetable is <see cref="TechnicianWake"/>; this class draws it and lets bubbles rise under water.
    /// <para>
    /// The server sends three things: the sound at the eye stone, which starts the scene (<see cref="OnSound"/>; the clip itself plays on the
    /// ordinary path), the change of the eye's block, and with the next NPC list the figure (look <see cref="TechnicianBody.LookKey"/>) at its
    /// place, which can be some blocks away. Until then the stones gather at the eye, afterwards at that place. The figure stays hidden until
    /// the last stone is there and then takes over in exactly that pose; however the scene ends, the figure shows. A player who comes
    /// later never sees the scene, only the figure.
    /// </para>
    /// </summary>
    public sealed class AquarisWakeScene : MonoBehaviour
    {
        /// <summary>From further away than this nobody sees it: the figure is simply awake.</summary>
        private const float SeenWithin = 90f;

        /// <summary>How long the finished figure waits for its NPC before the scene gives up.</summary>
        private const float WaitForFigure = 3f;

        /// <summary>The figure belongs to the scene when it stands this close to the eye: the server puts it at most 12 blocks away on each
        /// axis, and only one is awake in a world.</summary>
        private const float FigureReach = 22f;

        private static readonly Color EyeLightColour = new Color(1f, 0.45f, 0.35f);
        private static readonly Color BubbleColour = new Color(0.72f, 0.90f, 1f);
        private static AquarisWakeScene _current;

        private readonly Mesh[] _meshes = new Mesh[TechnicianBody.Stones.Count];
        private readonly MeshRenderer[] _stones = new MeshRenderer[TechnicianBody.Stones.Count];
        private GameBootstrap _game;
        private Vector3 _eyeWorld;
        private Vector3 _feet;           // where the stones gather, from the eye stone
        private float _yaw;
        private bool _calm;
        private bool _bubbles;
        private float _time;
        private float _paintedWarmth = -1f;
        private float _nextPaint;
        private float _nextBubble;
        private int _light;
        private Transform _body;
        private MeshRenderer _eye;
        private Mesh _eyeMesh;
        private Material _stoneMaterial;
        private Material _eyeMaterial;
        private Texture2D _eyePicture;
        private TechnicianFigure _figure;

        /// <summary>A sound the server plays: the one of the waking starts the scene.</summary>
        public static void OnSound(GameBootstrap game, SoundFx m)
        {
            if (m != null && m.SoundId == TechnicianWake.Sound && !m.Stop)
            {
                Play(game, new Vector3(m.X, m.Y, m.Z));
            }
        }

        /// <summary>Plays the scene at <paramref name="eye"/>, the middle of the eye stone that wakes (world position).</summary>
        public static void Play(GameBootstrap game, Vector3 eye)
        {
            Stop();
            if (game == null || Vector3.Distance(game.ScenePos(eye.x, eye.y, eye.z), game.PlayerPosition) > SeenWithin)
            {
                return;
            }

            _current = new GameObject("AquarisWakeScene").AddComponent<AquarisWakeScene>();
            _current.transform.SetParent(game.transform, true); // gone with the game, never left in a menu
            _current.Begin(game, eye);
        }

        /// <summary>Ends a running scene at once (another world): the figure, if it is there, simply is awake.</summary>
        public static void Stop()
        {
            if (_current != null)
            {
                _current.End();
            }
        }

        private void Begin(GameBootstrap game, Vector3 eye)
        {
            _game = game;
            _eyeWorld = eye;
            _feet = Vector3.down * TechnicianBody.EyeHeight;
            _calm = FxKit.ReducedEffects;
            var eyeScene = game.ScenePos(eye.x, eye.y, eye.z);
            var player = game.PlayerPosition - eyeScene;
            _yaw = Mathf.Atan2(player.x, player.z) * Mathf.Rad2Deg; // until the server says how it stands, it faces the player
            _bubbles = !_calm && FxKit.Preset > QualityPreset.Potato && game.IsWaterAt(eyeScene + (Vector3.up * 0.8f));

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            _stoneMaterial = GlyphStones.NewMaterial(0f);
            for (int i = 0; i < _stones.Length; i++)
            {
                var mesh = new StoneMesh();
                mesh.AddStone(default, TechnicianBody.Stones[i].Size, System.Numerics.Quaternion.Identity, GlyphStones.Cut, i); // the signs the figure's stone has
                _meshes[i] = GlyphStones.ToMesh(mesh, "WakeStone");
                _stones[i] = GlyphStones.Part("Stone", _body, _meshes[i], _stoneMaterial);
                _stones[i].enabled = false;
            }

            _eyePicture = GlyphStones.NewTexture("WakeEye", TechnicianEye.Size, TextureWrapMode.Clamp);
            _eyeMaterial = GlyphStones.NewLit("WakeEye", _eyePicture, 0f);
            _eyeMesh = TechnicianFigure.EyeMesh();
            _eye = GlyphStones.Part("Eye", _body, _eyeMesh, _eyeMaterial);
            if (FxKit.Preset >= QualityPreset.Medium)
            {
                _light = FxLights.Attach(_eye.transform, Vector3.zero, EyeLightColour, 0f, 5f);
            }

            Draw();
        }

        /// <summary>After every view has placed its figures: the NPC may have appeared in this very frame.</summary>
        private void LateUpdate()
        {
            if (_game == null)
            {
                End();
                return;
            }

            float before = _time;
            _time += _game.WorldDeltaTime; // stands still while the world is paused
            FindFigure();
            float length = TechnicianWake.Length(_calm);
            if (_time >= length && (_figure != null || _time >= length + WaitForFigure))
            {
                End();
                return;
            }

            Draw();
            Bubbles(before);
        }

        /// <summary>Hides the living figure as long as the scene plays, and gathers the stones where it stands: at once while none of them is
        /// up yet (the normal case), otherwise they slide over and arrive with the chord.</summary>
        private void FindFigure()
        {
            var eye = EyeScene;
            if (_figure == null)
            {
                _figure = TechnicianFigure.Near(eye, FigureReach);
            }

            if (_figure == null)
            {
                return;
            }

            _figure.Hidden = true;
            float dt = _game.WorldDeltaTime, left = TechnicianWake.ChordAt - _time;
            float share = _calm || _time < TechnicianWake.FirstStone || left <= dt ? 1f : dt / left;
            _feet = Vector3.Lerp(_feet, _figure.transform.position - eye, share);
            _yaw = Mathf.LerpAngle(_yaw, _figure.transform.eulerAngles.y, share);
        }

        private Vector3 EyeScene => _game.ScenePos(_eyeWorld.x, _eyeWorld.y, _eyeWorld.z);

        private void Draw()
        {
            var turn = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(EyeScene + _feet, turn);

            // Everything hangs on the middle of the eye, so the shake at the end turns about it.
            var middle = GlyphStones.ToUnity(TechnicianBody.Pivot(TechnicianGroup.Eye));
            _body.localPosition = middle;
            _body.localRotation = Quaternion.AngleAxis(TechnicianWake.Shake(_time, _calm), Vector3.forward);

            var block = Quaternion.Inverse(turn) * -_feet;
            var eye = TechnicianWake.Eye(_time, new System.Numerics.Vector3(block.x, block.y, block.z), _calm, out float lid);
            _eye.transform.localPosition = GlyphStones.ToUnity(eye.At) - middle;
            _eye.transform.localScale = new Vector3(eye.Scale, eye.Scale * lid, eye.Scale);
            GlyphStones.SetGlow(_eyeMaterial, eye.Glow);
            PaintEye(TechnicianWake.Warmth(_time, _calm));
            if (_light != 0)
            {
                FxLights.Set(_light, EyeLightColour, 0.8f * TechnicianWake.Warmth(_time, _calm));
            }

            for (int i = 0; i < _stones.Length; i++)
            {
                var pose = TechnicianWake.Stone(i, _time, _calm);
                _stones[i].enabled = pose.Scale > 0f;
                if (pose.Scale > 0f)
                {
                    var t = _stones[i].transform;
                    t.localPosition = GlyphStones.ToUnity(pose.At) - middle;
                    t.localRotation = GlyphStones.ToUnity(pose.Turn);
                    t.localScale = Vector3.one * pose.Scale;
                    GlyphStones.SetGlow(_stones[i], pose.Glow);
                }
            }
        }

        /// <summary>The iris changes its colour in a small picture, repainted at most fifteen times a second while it warms up.</summary>
        private void PaintEye(float warmth)
        {
            if (Mathf.Approximately(warmth, _paintedWarmth) || (_time < _nextPaint && warmth < 1f))
            {
                return;
            }

            _paintedWarmth = warmth;
            _nextPaint = _time + (1f / 15f);
            _eyePicture.LoadRawTextureData(TechnicianEye.Paint(warmth));
            _eyePicture.Apply();
        }

        /// <summary>Under water: a few bubbles where a stone leaves the ground, and a thin string of them around the eye.</summary>
        private void Bubbles(float before)
        {
            if (!_bubbles)
            {
                return;
            }

            for (int i = 0; i < _stones.Length; i++)
            {
                float start = TechnicianWake.StartOf(i);
                if (before < start && _time >= start)
                {
                    FxKit.Burst(FxKit.Kind.Motes, transform.TransformPoint(GlyphStones.ToUnity(TechnicianWake.Ground(i))), 6, Vector3.up, 25f,
                        0.4f, 0.9f, 0.03f, 0.08f, 1.2f, 2.2f, BubbleColour, Color.white);
                }
            }

            if (_time >= _nextBubble && _time < TechnicianWake.Seconds - 1f)
            {
                _nextBubble = _time + 0.18f;
                FxKit.Burst(FxKit.Kind.Motes, _eye.transform.position + (Random.insideUnitSphere * 0.4f), 1, Vector3.up, 15f,
                    0.5f, 0.9f, 0.03f, 0.06f, 1.2f, 2f, BubbleColour, Color.white);
            }
        }

        private void End()
        {
            if (_current == this)
            {
                _current = null;
            }

            if (_figure != null)
            {
                _figure.TakeOver(_yaw);
                _figure = null;
            }

            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            FxLights.Remove(_light);
            if (_figure != null)
            {
                _figure.Hidden = false;
            }

            foreach (var mesh in _meshes)
            {
                Destroy(mesh);
            }

            Destroy(_eyeMesh);
            Destroy(_stoneMaterial);
            Destroy(_eyeMaterial);
            Destroy(_eyePicture);
        }
    }
}
