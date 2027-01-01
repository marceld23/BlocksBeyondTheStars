// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Aquaris;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The waking of a Grand Technician (#4924): the white eye stone lifts off and turns pink, 32 stones rise out of the ground around it
    /// on the notes of the sound, and with the last chord the eye opens, warm red — nine seconds, or one calm second with Reduced effects. The
    /// timetable is <see cref="TechnicianWake"/>; this class draws it, lets bubbles rise under water and plays the sound.
    /// <para>
    /// <see cref="Play"/> is the one way in, called once when the server says that a technician wakes. The server takes the eye stone away and
    /// lists the new NPC (look <see cref="TechnicianBody.LookKey"/>) at the same time; its figure stays hidden until the last stone is
    /// at its place and then takes over in exactly that pose. A player who comes later never sees the scene, only the figure.
    /// </para>
    /// </summary>
    public sealed class AquarisWakeScene : MonoBehaviour
    {
        /// <summary>The sound of the whole scene.</summary>
        public const string WakeSound = "aquaris_wake";

        /// <summary>From further away than this nobody sees it: the figure is simply awake.</summary>
        private const float SeenWithin = 90f;

        /// <summary>How long the finished figure waits for its NPC before the scene gives up.</summary>
        private const float WaitForFigure = 3f;

        /// <summary>The NPC belongs to the scene when it stands this close to the scene's spot.</summary>
        private const float FigureReach = 2.5f;

        private static readonly Color EyeLightColour = new Color(1f, 0.45f, 0.35f);
        private static readonly Color BubbleColour = new Color(0.72f, 0.90f, 1f);
        private static AquarisWakeScene _current;

        private readonly Mesh[] _meshes = new Mesh[TechnicianBody.Stones.Count];
        private readonly MeshRenderer[] _stones = new MeshRenderer[TechnicianBody.Stones.Count];
        private GameBootstrap _game;
        private Vector3 _eyeWorld;
        private Vector3 _feetWorld;
        private Vector3 _aside;          // from the told spot to where the NPC really stands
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

        /// <summary>Plays the scene. All positions are world positions as the server sends them.</summary>
        /// <param name="game">The running game.</param>
        /// <param name="eye">The middle of the eye stone that wakes.</param>
        /// <param name="feet">Where the living technician stands: the position of its NPC.</param>
        /// <param name="yawDegrees">The way it faces.</param>
        public static void Play(GameBootstrap game, Vector3 eye, Vector3 feet, float yawDegrees)
        {
            Stop();
            if (game == null || Vector3.Distance(game.ScenePos(feet.x, feet.y, feet.z), game.PlayerPosition) > SeenWithin)
            {
                return;
            }

            _current = new GameObject("AquarisWakeScene").AddComponent<AquarisWakeScene>();
            _current.transform.SetParent(game.transform, true); // gone with the game, never left in a menu
            _current.Begin(game, eye, feet, yawDegrees);
        }

        /// <summary>Ends a running scene at once (another world): the figure, if it is there, simply is awake.</summary>
        public static void Stop()
        {
            if (_current != null)
            {
                _current.End();
            }
        }

        private void Begin(GameBootstrap game, Vector3 eye, Vector3 feet, float yaw)
        {
            _game = game;
            _eyeWorld = eye;
            _feetWorld = feet;
            _yaw = yaw;
            _calm = FxKit.ReducedEffects;
            var eyeScene = game.ScenePos(eye.x, eye.y, eye.z);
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
            ClientAudio.Instance?.At(WakeSound, eyeScene);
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

        /// <summary>Hides the living figure as long as the scene plays, and slides over to where it really stands.</summary>
        private void FindFigure()
        {
            var told = _game.ScenePos(_feetWorld.x, _feetWorld.y, _feetWorld.z);
            if (_figure == null)
            {
                _figure = TechnicianFigure.Near(told, FigureReach);
            }

            if (_figure != null)
            {
                _figure.Hidden = true;
                _aside = Vector3.MoveTowards(_aside, _figure.transform.position - told, _game.WorldDeltaTime);
            }
        }

        private void Draw()
        {
            var turn = Quaternion.Euler(0f, _yaw, 0f);
            transform.SetPositionAndRotation(_game.ScenePos(_feetWorld.x, _feetWorld.y, _feetWorld.z) + _aside, turn);

            // Everything hangs on the middle of the eye, so the shake at the end turns about it.
            var middle = GlyphStones.ToUnity(TechnicianBody.Pivot(TechnicianGroup.Eye));
            _body.localPosition = middle;
            _body.localRotation = Quaternion.AngleAxis(TechnicianWake.Shake(_time, _calm), Vector3.forward);

            var block = Quaternion.Inverse(turn) * (_game.ScenePos(_eyeWorld.x, _eyeWorld.y, _eyeWorld.z) - transform.position);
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
