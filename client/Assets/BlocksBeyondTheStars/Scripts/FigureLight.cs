// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Threading;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Light on what is no block (Medium and High on the desktop): animals, avatars, robots, tools and furniture take the light
    /// of lamps, lava and crystals on the side that faces it, and the light of the sky by the place they stand in — not by the
    /// place the camera stands in. The light of the cells around the player (<see cref="FigureLightField"/>) goes to the shaders
    /// as two small 3D textures, which every surface looks its own position up in (<c>FigureLight.hlsl</c>): one lookup, however
    /// many lamps there are, no renderer needs a value of its own, and instanced plants read the same two.
    /// <para>The box follows the eye in steps of eight cells. The main thread only gathers chunks and light sources, a few in each
    /// frame; a worker compares them with the last round, and only when something changed it works the box out and the textures
    /// are uploaded. A lamp that is placed or mined shows on a figure after about a fifth of a second.</para>
    /// Low, Potato and the browser get none of it: their shaders skip the lookup, or do not even hold it.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after the camera has moved
    public sealed class FigureLight : MonoBehaviour
    {
        private const int ChunksPerFrame = 110;  // a round of gathering takes five frames
        private const float RestSeconds = 0.06f; // between two rounds
        private const double SkyEvery = 1.0;     // the least time between two skylights while somebody digs

        /// <summary>What a figure keeps of the lamps' baked light where the traced light (<see cref="IndirectLight"/>) brings the
        /// glow of lava and lamps as well. More than a block keeps: the figure takes only a part of the traced light.</summary>
        private const float ShareUnderTracedLight = 0.65f;

        /// <summary>How much of the lamps' light the bright fill of a station or a cabin takes the place of: figures are fully lit in
        /// there, the lamps only give them a lighter side.</summary>
        private const float LampsInTheFill = 0.65f;

        private const int Resting = 0, Gathering = 1, Working = 2, Done = 3;

        private static readonly int LightId = Shader.PropertyToID("_Sc_FigureLight");
        private static readonly int AimId = Shader.PropertyToID("_Sc_FigureAim");
        private static readonly int BoxId = Shader.PropertyToID("_Sc_FigureBox");
        private static readonly int ShadeId = Shader.PropertyToID("_Sc_FigureShade");
        private static readonly int WorldLightId = Shader.PropertyToID("_Sc_Light");
        private static readonly int ModelLightId = Shader.PropertyToID("_Sc_ModelLight");
        private static readonly int IndoorId = Shader.PropertyToID("_Sc_Indoor");

        private GameBootstrap _game;
        private Camera _camera;
        private Sky _sky;
        private FigureLightField _field;
        private FigureLightField.ToneLight _tone;
        private WaitCallback _work;
        private Texture3D _light, _aim;
        private GameContent _content;
        private bool[] _stops;
        private int _phase, _next, _epoch;
        private int _roundEpoch;
        private bool _changed, _known, _snap, _published;
        private volatile bool _broken;
        private float _rest, _strength;
        private double _now, _skyEvery;
        private Vector3Int _box; // the box the textures hold; the field may already be on its way to the next one

        /// <summary>Called once by <see cref="WorldRig"/>.</summary>
        public void Follow(GameBootstrap game, Camera eye, Sky sky)
        {
            _game = game;
            _camera = eye;
            _sky = sky;
        }

        private void OnEnable() => GameBootstrap.CaptureSnap += OnCaptureSnap;

        private void OnDisable()
        {
            GameBootstrap.CaptureSnap -= OnCaptureSnap;
            Forget();
        }

        private void OnDestroy()
        {
            // The worker may still be at it: it writes into plain arrays, never into the textures.
            if (_light != null)
            {
                Destroy(_light);
                Destroy(_aim);
            }
        }

        private void OnCaptureSnap() => _snap = true;

        private void LateUpdate()
        {
            if (!Wanted())
            {
                Forget();
                return;
            }

            Prepare();
            Vector3 eye = _game.CaptureLens ?? _camera.transform.position; // a picture may be taken where the player is not
            if (_snap)
            {
                Finish(eye);
            }
            else
            {
                Step(eye);
            }

            _strength = _snap ? 1f : Mathf.MoveTowards(_strength, _known ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            _snap = false;
            Publish();
        }

        private bool Wanted()
            => !LookProbe.FigureLightOff && !_broken && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium
               && SystemInfo.supports3DTextures && _game != null && _camera != null && _game.World != null && _game.Content != null
               && !_game.SpaceViewActive;

        private void Prepare()
        {
            if (_field == null)
            {
                _field = new FigureLightField();
                _tone = Tone;
                _work = Work;
                _light = MakeTexture("FigureLight");
                _aim = MakeTexture("FigureAim");
            }

            // The client keeps its world object from one world to the next, so the epoch tells them apart.
            if (_epoch != _game.WorldEpoch)
            {
                _epoch = _game.WorldEpoch;
                _known = false;
                _strength = 0f;
                StopGathering();
            }

            if (!ReferenceEquals(_content, _game.Content) && Volatile.Read(ref _phase) != Working)
            {
                _content = _game.Content;
                _stops = StopsTable(_content);
            }
        }

        private static Texture3D MakeTexture(string label)
            => new Texture3D(FigureLightField.SizeX, FigureLightField.SizeY, FigureLightField.SizeZ, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None)
            {
                name = label,
                filterMode = FilterMode.Bilinear, // between eight cells
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

        /// <summary>By block id: whether the mesher's flood stops at the block.</summary>
        private static bool[] StopsTable(GameContent content)
        {
            int size = 1;
            foreach (var block in content.Blocks.Values)
            {
                size = Mathf.Max(size, block.NumericId.Value + 1);
            }

            var table = new bool[size];
            for (int id = 1; id < size; id++)
            {
                table[id] = ChunkMesher.StopsBlockLight(content, new BlockId((ushort)id));
            }

            return table;
        }

        /// <summary>One frame's share of a round: rest, gather, wait for the worker, upload.</summary>
        private void Step(Vector3 eye)
        {
            switch (Volatile.Read(ref _phase))
            {
                case Resting:
                    _rest -= Time.unscaledDeltaTime;
                    if (_rest <= 0f)
                    {
                        Begin(eye);
                    }

                    break;
                case Gathering:
                    if (Gather(ChunksPerFrame))
                    {
                        (_now, _skyEvery) = (Time.unscaledTimeAsDouble, SkyEvery);
                        Volatile.Write(ref _phase, Working);
                        ThreadPool.UnsafeQueueUserWorkItem(_work, null);
                    }

                    break;
                case Done:
                    TakeOver();
                    break;
            }
        }

        /// <summary>A whole round at once, for a picture that is taken now.</summary>
        private void Finish(Vector3 eye)
        {
            while (Volatile.Read(ref _phase) == Working)
            {
                Thread.Sleep(0);
            }

            if (Volatile.Read(ref _phase) == Done)
            {
                TakeOver(); // else its light is lost: the field holds it by now and sees no change in the next round
            }

            Begin(eye);
            Gather(int.MaxValue);
            (_now, _skyEvery) = (Time.unscaledTimeAsDouble, 0.0); // the skylight does not wait either
            Work(null);
            TakeOver();
        }

        private void Begin(Vector3 eye)
        {
            _field.Place(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            _next = 0;
            _roundEpoch = _epoch;
            _phase = Gathering;
        }

        /// <summary>Hands the field its next chunks and their light sources; true when it has them all.</summary>
        private bool Gather(int chunks)
        {
            for (; _next < _field.ChunkCount && chunks > 0; _next++, chunks--)
            {
                var at = _field.ChunkAt(_next);
                _field.SetChunk(_next, _game.World.TryGetChunk(at, out var chunk) ? chunk : null);
                if (chunk != null && _field.Lights(at))
                {
                    GatherLights(at);
                }
            }

            return _next >= _field.ChunkCount;
        }

        /// <summary>The light sources of one chunk. The world gives them in its own coordinates; behind the seam of a round
        /// world the box counts on, so they are moved to where it expects them.</summary>
        private void GatherLights(ChunkCoord at)
        {
            var sources = _field.Sources;
            int first = sources.Count;
            _game.World.LightSourcesNear(at, 0, sources);
            var home = WorldConstants.CanonicalChunk(at, _game.Circumference);
            int offX = (at.X - home.X) * WorldConstants.ChunkSize, offZ = (at.Z - home.Z) * WorldConstants.ChunkSize;
            for (int i = first; i < sources.Count && (offX != 0 || offZ != 0); i++)
            {
                var (pos, rgb) = sources[i];
                sources[i] = (new Vector3i(pos.X + offX, pos.Y, pos.Z + offZ), rgb);
            }
        }

        /// <summary>Drops a half gathered round, and with it its hold on the chunks.</summary>
        private void StopGathering()
        {
            if (Volatile.Read(ref _phase) == Gathering)
            {
                _field.DropChunks();
                _phase = Resting;
            }
        }

        private void Work(object state)
        {
            _changed = false;
            try
            {
                _changed = _field.Solve(_stops, _tone, _now, _skyEvery);
            }
            catch (System.Exception e)
            {
                _broken = true; // figures without the light of their place, and one report instead of ten a second
                Debug.LogException(e);
            }

            _field.DropChunks();
            Volatile.Write(ref _phase, Done);
        }

        private static void Tone(ref float r, ref float g, ref float b)
        {
            var shown = ChunkMesher.DisplayLight(new Vector3(r, g, b));
            (r, g, b) = (shown.x, shown.y, shown.z);
        }

        private void TakeOver()
        {
            if (_changed)
            {
                _light.SetPixelData(_field.Light, 0);
                _light.Apply(false);
                _aim.SetPixelData(_field.Aim, 0);
                _aim.Apply(false);
                _box = new Vector3Int(_field.OriginX, _field.OriginY, _field.OriginZ);
            }

            _known = _roundEpoch == _epoch; // a round begun in the last world says nothing about this one
            _rest = RestSeconds;
            _phase = Resting;
        }

        /// <summary>What the shaders need besides the two textures. A figure's share of the world's light: the models' light is
        /// one value for the whole picture and follows the place of the CAMERA (<c>Sky.Dark.cs</c>), so here go the values
        /// of a place under rock and one under the open sky as multiples of it, and the skylight of the figure's own cell chooses
        /// between them. So by day a figure under a roof is darker than one outside, the player's own hand too.</summary>
        private void Publish()
        {
            Color light = Shader.GetGlobalColor(WorldLightId);
            float luma = (0.299f * light.r) + (0.587f * light.g) + (0.114f * light.b);
            float fill = Shader.GetGlobalFloat(IndoorId), dark = _sky != null ? _sky.DarkVisibility : 0f;
            float now = Mathf.Max(Shader.GetGlobalFloat(ModelLightId), 0.01f);
            bool traced = IndirectLight.Active;
            Shader.SetGlobalTexture(LightId, _light);
            Shader.SetGlobalTexture(AimId, _aim);
            Shader.SetGlobalVector(BoxId, new Vector4(_box.x, _box.y, _box.z, _strength));
            Shader.SetGlobalVector(ShadeId, new Vector4(
                DarkLightRules.ModelLight(luma, 0f, fill, dark) / now,
                DarkLightRules.ModelLight(luma, 1f, fill, dark) / now,
                (traced ? ShareUnderTracedLight : 1f) * (1f - (LampsInTheFill * Mathf.Clamp01(fill))),
                traced ? 1f : 0f));
            _published = true;
        }

        /// <summary>Off: the shaders skip the lookup. The next time starts from nothing, for blocks may change meanwhile.</summary>
        private void Forget()
        {
            if (!_published)
            {
                return;
            }

            _published = false;
            _known = false;
            _strength = 0f;
            StopGathering();
            Shader.SetGlobalVector(BoxId, Vector4.zero);
            Shader.SetGlobalVector(ShadeId, Vector4.zero);
        }
    }
}
