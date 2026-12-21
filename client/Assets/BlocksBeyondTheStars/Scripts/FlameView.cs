// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flames (#4518, #4521, #4522): the fire of a burning cell, a lit campfire, a lit torch and a lit lantern, drawn
    /// as flame cards through the <c>BlockFlame</c> shader instead of a still flame picture on a cube.
    /// <para>
    /// A few times a second (<see cref="FlameRules.ScanInterval"/>) the view asks the world's light-source index for the
    /// lights within <see cref="FlameRules.Reach"/> blocks of the player — a fire, a lit campfire, a lit torch and a lit
    /// lantern are all lights, so nothing walks the block grid — keeps the nearest up to the preset's budget
    /// (<see cref="FlameRules.Budget"/>) and hands them to the <see cref="FlameTracker"/>, which gives every flame the
    /// moment it was born and the moment it dies. All cards are ONE dynamic mesh (one draw call). It is written again
    /// only when the set of flames changed or the player moved far enough to change their order (far to near, for the
    /// blending); between two writes the shader moves everything from the two times and the flame clock. The world's
    /// grid only: a parked ship is an object outside it and keeps its classic lights.
    /// </para>
    /// <para>
    /// Which things get a flame card is <see cref="GameLook.FlameLook"/>; the chunk mesher leaves the painted flame out
    /// for exactly those (<c>ChunkMesher.Fire.cs</c>). The view finds the burning cells for the fire's sparks, smoke and
    /// light too (<see cref="FireFx"/>), also on a client that draws no flame cards. The flame clock is world time, so
    /// the flames hold with the rest of the world behind the pause menu. Budgets, detail and the shader path per preset:
    /// <see cref="FlameRules"/>.
    /// </para>
    /// </summary>
    public sealed class FlameView : MonoBehaviour
    {
        public GameBootstrap Game;

        private const string LiteKeyword = "BBTS_FLAME_LITE";
        private const int MaxQuads = FlameRules.MaxBudget * FlameRules.MaxCardsPerFlame;

        /// <summary>The player moving this far has the cards written again: their order far to near, and on a round world
        /// the copy of each cell that is nearest (blocks).</summary>
        private const float ReorderDistance = 1.5f;

        /// <summary>How fast the noise climbs through a flame, in noise tiles per second: the coarse octave, the fine
        /// one, and the slow read that sways the tip.</summary>
        private const double CoarseScroll = 0.75, FineScroll = 1.95, SwayScroll = 0.31;

        private static readonly int ClockId = Shader.PropertyToID("_FlameClock");
        private static readonly int ScrollId = Shader.PropertyToID("_FlameScroll");
        private static readonly int FadeId = Shader.PropertyToID("_FlameFade");
        private static readonly System.Comparison<FlameTracker.Source> NearFirst = (a, b) => a.Distance.CompareTo(b.Distance);
        private static readonly System.Comparison<FlameTracker.Flame> FarFirst = CompareFarFirst;

        private readonly FlameTracker _tracker = new FlameTracker();
        private readonly List<(Vector3i Pos, int Rgb)> _lights = new List<(Vector3i Pos, int Rgb)>();
        private readonly List<FlameTracker.Source> _sources = new List<FlameTracker.Source>();
        private readonly List<FlameTracker.Source> _ended = new List<FlameTracker.Source>();
        private readonly List<FlameTracker.Flame> _order = new List<FlameTracker.Flame>();
        private readonly List<FlameCard> _cards = new List<FlameCard>(FlameRules.MaxCardsPerFlame);
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Vector4> _uv0 = new List<Vector4>();
        private readonly List<Vector4> _uv1 = new List<Vector4>();
        private readonly List<Vector4> _uv2 = new List<Vector4>();
        private readonly List<Color> _colors = new List<Color>();

        private Material _mat;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private int[] _tris;
        private object _world;        // the world the tracked flames belong to
        private object _content;      // the content the block ids below were read from
        private ushort _fire, _campfire, _torch, _lantern;
        private double _clock;        // the flame clock: world seconds since the view began
        private float _pulse;         // the same, wrapped at 2 pi (the shader's sines)
        private float _scanTimer;
        private float _hdr;
        private int _setup = -1;      // what the last write was made for: the look's bits, the detail, the shader path
        private bool _dirty;
        private bool _lookStale;      // a texture layer changed: which things are the game's own is worked out again
        private bool _settle = true;  // the next look lets every flame stand at full size (a new world, a capture)
        private Vector3 _writtenAt;

        /// <summary>Raised for a flame that began to die in the last look at the world: its cell stopped burning, or it
        /// only left the reach or the budget (the listener tells them apart by the cell).</summary>
        public event System.Action<FlameTracker.Source> FlameEnded;

        /// <summary>The burning things the last look at the world found, nearest first, cut to the preset's budget.</summary>
        public IReadOnlyList<FlameTracker.Source> Sources => _sources;

        private void Awake()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/BlockFlame");
            if (shader != null && shader.isSupported)
            {
                _mat = new Material(shader) { mainTexture = MistNoiseTexture.Get(), renderQueue = 3000 };
                // x/y = the fade at the eye, z = the soft-particle depth (blocks), w = how long a flame grows in.
                _mat.SetVector(FadeId, new Vector4(FlameRules.NearFadeStart, FlameRules.NearFadeLength, 0.2f, FlameRules.GrowSeconds));
                BuildMesh();
            }

            GameLook.RefreshFlameLook(_mat != null);
        }

        private void OnEnable()
        {
            GameBootstrap.CaptureSnap += OnCaptureSnap;
            GameTextures.Changed += OnTexturesChanged;
            _lookStale = true;
        }

        private void OnDisable()
        {
            GameBootstrap.CaptureSnap -= OnCaptureSnap;
            GameTextures.Changed -= OnTexturesChanged;
            Sleep();
        }

        /// <summary>A player's texture pack or the world's textures changed: a fire, torch, lantern or campfire tile may
        /// have become a painted one (or the game's own again).</summary>
        private void OnTexturesChanged(IReadOnlyCollection<string> keys) => _lookStale = true;

        private void OnDestroy()
        {
            GameLook.RefreshFlameLook(false); // no view, no flame cards: the mesher draws the classic look again
            if (_mat != null)
            {
                Destroy(_mat);
            }

            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }

        /// <summary>A capture asks every eased look to settle (#2405): the next look shows every flame at full size.</summary>
        private void OnCaptureSnap()
        {
            _settle = true;
            _scanTimer = 0f;
        }

        private void LateUpdate()
        {
            if (Game == null || Game.World == null || Game.Content == null || Game.SpaceViewActive || !ResolveBlocks())
            {
                Sleep();
                return;
            }

            if (!ReferenceEquals(_world, Game.World))
            {
                _world = Game.World; // another world: its flames are not the old world's
                _tracker.Clear();
                _settle = true;
                _dirty = true;
                _scanTimer = 0f;
            }

            float dt = Game.WorldDeltaTime;
            _clock += dt;
            _pulse = Mathf.Repeat(_pulse + dt, Mathf.PI * 2f);
            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = FlameRules.ScanInterval;
                Rescan((float)_clock);
            }

            if (_mat == null)
            {
                return;
            }

            Vector3 player = Game.PlayerPosition;
            if (_dirty || (player - _writtenAt).sqrMagnitude >= ReorderDistance * ReorderDistance)
            {
                Write(player);
            }

            if (_renderer.enabled)
            {
                _mat.SetVector(ClockId, new Vector4((float)_clock, _pulse, _hdr, 0f));
                _mat.SetVector(ScrollId, new Vector4(Wrapped(_clock * CoarseScroll), Wrapped(_clock * FineScroll), Wrapped(_clock * SwayScroll), 0f));
            }
        }

        /// <summary>The noise repeats after one tile, so only the fraction of a scroll is sent: exact however long the
        /// session runs.</summary>
        private static float Wrapped(double tiles) => (float)(tiles - System.Math.Floor(tiles));

        /// <summary>The ids of the four burning blocks, once per content snapshot. False when the content has no fire.</summary>
        private bool ResolveBlocks()
        {
            if (ReferenceEquals(_content, Game.Content))
            {
                return _fire != 0;
            }

            _content = Game.Content;
            _fire = IdOf("fire");
            _campfire = IdOf("campfire");
            _torch = IdOf("torch");
            _lantern = IdOf("lantern");
            return _fire != 0;
        }

        private ushort IdOf(string key) => Game.Content.GetBlock(key)?.NumericId.Value ?? 0;

        /// <summary>One look at the world: the burning things in reach, nearest first up to the budget, into the tracker.</summary>
        private void Rescan(float now)
        {
            int preset = (int)FxKit.Preset;
            bool browser = ClientSettings.FarViewLightDevice;
            RefreshSetup(preset, browser);
            CollectSources(GameLook.FlameLook);
            _sources.Sort(NearFirst);
            int budget = FlameRules.Budget(preset, browser);
            if (_sources.Count > budget)
            {
                _sources.RemoveRange(budget, _sources.Count - budget);
            }

            _ended.Clear();
            _dirty |= _tracker.Update(_sources, now, _settle, _ended);
            _settle = false;
            for (int i = 0; i < _ended.Count && FlameEnded != null; i++)
            {
                FlameEnded.Invoke(_ended[i]);
            }
        }

        /// <summary>What the cards are drawn for and how: the look's bits (worked out again after a texture change), the
        /// preset's detail and shader path, and whether the camera renders HDR. A change has the mesh written again.</summary>
        private void RefreshSetup(int preset, bool browser)
        {
            if (_lookStale)
            {
                _lookStale = false;
                GameLook.RefreshFlameLook(_mat != null);
            }

            bool lite = FlameRules.Lite(preset, browser);
            int setup = GameLook.FlameLook | (FlameRules.Detail(preset, browser, FxKit.ReducedEffects) << 4) | (lite ? 64 : 0);
            if (setup != _setup)
            {
                _setup = setup;
                _dirty = true;
                SetLite(lite);
            }

            _hdr = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.supportsHDR ? 1f : 0f;
        }

        /// <summary>Fills <see cref="_sources"/> with the burning things within reach of the player, from the world's
        /// light-source index (only the chunk buckets in reach; nothing walks the block grid).</summary>
        private void CollectSources(int look)
        {
            var world = Game.World;
            Vector3 player = Game.PlayerPosition;
            var cell = WorldConstants.CanonicalBlock(
                new Vector3i(Mathf.FloorToInt(player.x), Mathf.FloorToInt(player.y), Mathf.FloorToInt(player.z)), Game.Circumference);
            _lights.Clear();
            world.LightSourcesNear(WorldConstants.WorldToChunk(cell), Mathf.CeilToInt(FlameRules.Reach), _lights);
            _sources.Clear();
            float reach2 = FlameRules.Reach * FlameRules.Reach;
            for (int i = 0; i < _lights.Count; i++)
            {
                // The short-reach natural emitters first (lava faces, crystals, glowing plants): a lava lake holds
                // thousands of them, and nothing that burns is one.
                if (BlockLight.RadiusFrom(_lights[i].Rgb) < BlockLight.DefaultRadius)
                {
                    continue;
                }

                var pos = _lights[i].Pos;
                float d2 = (Game.ScenePos(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f) - player).sqrMagnitude;
                // A torch, lantern or campfire that gets no flame card (its tile is a player's) takes no place in the budget;
                // a burning cell always counts — the fire's sparks, smoke and light go by it (FireFx).
                if (d2 <= reach2 && TrySource(world, pos, out var source) && (source.Kind <= FlameKind.FireBlock || Draws(source.Kind, look)))
                {
                    source.Distance = Mathf.Sqrt(d2);
                    _sources.Add(source);
                }
            }
        }

        /// <summary>What burns in a cell, as the tracker's source: a fire by its fuel stamp, a torch or lantern with its
        /// mount and dye, a campfire with its form. False for every other light.</summary>
        private bool TrySource(ClientWorld world, Vector3i pos, out FlameTracker.Source source)
        {
            source = default;
            ushort id = world.GetBlock(pos.X, pos.Y, pos.Z).Value;
            if (id == 0 || (id != _fire && id != _campfire && id != _torch && id != _lantern))
            {
                return false;
            }

            int shape = world.GetShape(pos.X, pos.Y, pos.Z);
            var canonical = WorldConstants.CanonicalBlock(pos, Game.Circumference);
            source = new FlameTracker.Source { X = canonical.X, Y = canonical.Y, Z = canonical.Z, Mount = -1 };
            if (id == _fire)
            {
                source.Kind = FlameRules.FireKind(shape);
            }
            else if (id == _campfire)
            {
                source.Kind = FlameKind.Campfire;
                source.Slab = ShapeCode.ShapeOf(shape) == (int)BlockShape.Slab;
            }
            else
            {
                bool lantern = id == _lantern;
                source.Kind = lantern ? FlameKind.Lantern : FlameKind.Torch;
                source.Mount = (sbyte)PropShapes.LightMountOf(shape, lantern);
                source.Tint = world.GetModifier(pos.X, pos.Y, pos.Z).Tint; // a dyed torch or lantern burns in its dye
            }

            return true;
        }

        /// <summary>Whether the look draws a flame card for this kind (<see cref="GameLook.FlameLook"/>).</summary>
        private static bool Draws(FlameKind kind, int look) => kind switch
        {
            FlameKind.Campfire => (look & GameLook.FlameCampfire) != 0,
            FlameKind.Torch => (look & GameLook.FlameTorch) != 0,
            FlameKind.Lantern => (look & GameLook.FlameLantern) != 0,
            _ => (look & GameLook.FlameFire) != 0,
        };

        private static int CompareFarFirst(FlameTracker.Flame a, FlameTracker.Flame b)
        {
            int byDistance = b.Source.Distance.CompareTo(a.Source.Distance);
            if (byDistance != 0)
            {
                return byDistance;
            }

            // Equal distances keep one order from write to write (the sort is not stable).
            int byX = a.Source.X.CompareTo(b.Source.X);
            return byX != 0 ? byX : a.Source.Y != b.Source.Y ? a.Source.Y.CompareTo(b.Source.Y) : a.Source.Z.CompareTo(b.Source.Z);
        }

        /// <summary>Writes every flame's cards into the one mesh, far to near.</summary>
        private void Write(Vector3 player)
        {
            _dirty = false;
            _writtenAt = player;
            int look = GameLook.FlameLook;
            int detail = (_setup >> 4) & 3;
            _order.Clear();
            foreach (var tracked in _tracker.Flames)
            {
                if (!Draws(tracked.Source.Kind, look))
                {
                    continue;
                }

                var flame = tracked;
                var s = flame.Source;
                flame.Source.Distance = (Game.ScenePos(s.X + 0.5f, s.Y + 0.5f, s.Z + 0.5f) - player).sqrMagnitude;
                _order.Add(flame);
            }

            _order.Sort(FarFirst);
            _verts.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _uv2.Clear();
            _colors.Clear();
            int quads = 0;
            for (int i = 0; i < _order.Count && quads < MaxQuads; i++)
            {
                quads = AppendFlame(_order[i], detail, quads);
            }

            _mesh.Clear(true);
            if (quads == 0)
            {
                Hide();
                return;
            }

            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetUVs(1, _uv1);
            _mesh.SetUVs(2, _uv2);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0, quads * 6, 0, false);
            // Every corner of a card sits on the flame's foot (the shader opens the card), so the bounds are set by hand:
            // everything in reach of the player, with room for the tallest flame and the walk between two writes.
            _mesh.bounds = new Bounds(player, Vector3.one * (2f * (FlameRules.Reach + 6f)));
            if (!_renderer.enabled)
            {
                _renderer.enabled = true;
            }
        }

        /// <summary>The cards of one flame: four corners each, all on the card's foot. uv0 = the corner and the card's
        /// size, uv1 = seed, born, dies, push, uv2 = the lick's rise and cycle and the dyed flag, colour = the dye.</summary>
        private int AppendFlame(in FlameTracker.Flame flame, int detail, int quads)
        {
            var s = flame.Source;
            int hash = unchecked((s.X * 73856093) ^ (s.Y * 19349663) ^ (s.Z * 83492791));
            _cards.Clear();
            FlameRules.AppendCards(_cards, s.Kind, detail, hash, s.Mount, s.Slab);
            float seed = ((hash >> 3) & 0x3FF) / 1023f;
            bool dyed = s.Tint != 0;
            Color dye = dyed
                ? ShaderColor.Srgb(new Color(((s.Tint >> 16) & 0xFF) / 255f, ((s.Tint >> 8) & 0xFF) / 255f, (s.Tint & 0xFF) / 255f, 1f))
                : Color.white;
            for (int c = 0; c < _cards.Count && quads < MaxQuads; c++, quads++)
            {
                var card = _cards[c];
                Vector3 foot = Game.ScenePos(s.X + card.X, s.Y + card.Y, s.Z + card.Z);
                var life = new Vector4(Mathf.Repeat(seed + (c * 0.381f), 1f), flame.Born, flame.Dies, card.Push);
                var lick = new Vector4(card.Rise, card.Cycle, dyed ? 1f : 0f, 0f);
                for (int k = 0; k < 4; k++)
                {
                    _verts.Add(foot);
                    _uv0.Add(new Vector4((k & 1) == 0 ? -1f : 1f, k < 2 ? 0f : 1f, card.Width, card.Height));
                    _uv1.Add(life);
                    _uv2.Add(lick);
                    _colors.Add(dye);
                }
            }

            return quads;
        }

        /// <summary>The shader's cheap path on or off (<see cref="FlameRules.Lite"/>).</summary>
        private void SetLite(bool lite)
        {
            if (_mat == null)
            {
                return;
            }

            if (lite)
            {
                _mat.EnableKeyword(LiteKeyword);
            }
            else
            {
                _mat.DisableKeyword(LiteKeyword);
            }
        }

        /// <summary>The one mesh and its renderer; the triangle list is built once for the largest budget and a write
        /// hands the mesh the part it filled.</summary>
        private void BuildMesh()
        {
            _mesh = new Mesh { name = "Flames" };
            _mesh.MarkDynamic();
            _tris = new int[MaxQuads * 6];
            for (int q = 0; q < MaxQuads; q++)
            {
                int v = q * 4, t = q * 6;
                _tris[t] = v;
                _tris[t + 1] = v + 2;
                _tris[t + 2] = v + 1;
                _tris[t + 3] = v + 1;
                _tris[t + 4] = v + 2;
                _tris[t + 5] = v + 3;
            }

            var go = new GameObject("Flames");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // the vertices are scene positions
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _mat;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
        }

        /// <summary>Nothing to draw and nothing kept: no world, the flight view, the view switched off.</summary>
        private void Sleep()
        {
            if (_tracker.Count > 0 || _sources.Count > 0)
            {
                _tracker.Clear();
                _sources.Clear();
            }

            _world = null;
            Hide();
        }

        private void Hide()
        {
            if (_renderer != null && _renderer.enabled)
            {
                _renderer.enabled = false;
            }
        }
    }
}
