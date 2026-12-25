// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The light in the air around crystals and glowing plants (Medium and High). The light they throw on the blocks beside
    /// them is not enough to see them shine: on snow and ice there is no brightness left for it to add, and at night a
    /// plant further off is a dot of a few pixels. So each of them carries a ball of lit air of about three blocks around it, with
    /// a point of light in its heart (the glow of ParticleAlpha.shader). It is added to the picture in a deep hue, before the tone
    /// curve: what lies behind it gets brighter and keeps its own colours, and snow still takes the hue. Laid over the picture, as
    /// it was before (<see cref="GameLook.BrightGlowsOff"/>), it was a milky disc that dyed the rock and the plants beside it.
    /// <para>
    /// Where the sources are comes from the world's light index, the same list the mesher floods its light from; placed lamps,
    /// lava and machines are left out. Plants that stand close together share one glow, and where many glows stand together each
    /// one is smaller and gives less, so a crystal field shimmers and does not drown in fog. A glow is only drawn while the
    /// plant itself can be seen, and only those that can be seen count toward the most that are drawn: under every meadow lie
    /// caves full of glowing caps. In daylight a plant glows about an eighth as much; a crystal is seen by day as well, as its stone is
    /// (PlantBody.shader), and what grows in a cave glows as at night.
    /// </para>
    /// The work is spread over the frames: each one reads a few chunks of the light index and follows a few lines of sight.
    /// Installs itself and outlives the scenes. Low, Potato and the browser draw none of it.
    /// </summary>
    [DefaultExecutionOrder(1000)] // after the camera has moved
    public sealed class GlowHalos : MonoBehaviour
    {
        private const int Reach = 128;               // blocks: as far as the ground is loaded on a desktop
        private const int ReachUp = 6;               // chunks above and below the eye
        private const int MaxHigh = 160, MaxMedium = 80;
        private const int GroupBits = 2;             // sources within a cube of 1 << this many blocks (4) share one glow; it divides a chunk
        private const int Bed = 16;                  // so many crystal blocks in one group are a floor or a wall of crystal, no light
        private const int ChunkBits = 4;             // WorldConstants.ChunkSize = 1 << 4
        private const float Radius = 2.6f;           // blocks
        private const float AddedSize = 0.85f;       // a glow that is added shows further out than one that is laid over the picture

        // The glow in full daylight, against the one at night: a plant's, a crystal plant's, and that of the crystal in the rock,
        // which stands in snow and ice and must be seen against them.
        private const float DayPlant = 0.35f, DayCrystalPlant = 0.5f, DayCrystal = 2.0f;
        private const float OreAir = 0.55f, OreHeart = 0.35f; // a crystal block is a glowing body itself: by day its halo and its point of light only frame it
        private const float OreAirNight = 0.95f, OreHeartNight = 0.75f; // by night they are the lights of the land
        private const float ScreensHigh = 8f, ScreensMedium = 4f; // how much picture all cards around the eye may cover together

        // The share of one frame. A round through all chunks in reach takes seven frames, and then rests.
        private const int ChunksPerFrame = 450, SourcesPerFrame = 700, StepsPerFrame = 2500;
        private const float SweepEvery = 0.4f, LookEvery = 0.25f, ChooseEvery = 0.2f; // seconds

        private static readonly int LookDayId = Shader.PropertyToID("_Sc_LookDay");
        private static readonly int LookSunDirId = Shader.PropertyToID("_Sc_LookSunDir");
        private static readonly int SoftParticlesId = Shader.PropertyToID("_Sc_SoftParticles");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int KeepSharpId = Shader.PropertyToID("_KeepSharp");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),     // brighter than 1 on purpose
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), // corner, radius, heart
        };

        private readonly List<ChunkCoord> _around = new List<ChunkCoord>(); // the chunks in reach, counted from the eye's, nearest first
        private readonly List<(Vector3i Pos, int Rgb)> _sources = new List<(Vector3i Pos, int Rgb)>();
        private readonly Dictionary<Vector3i, Halo> _groups = new Dictionary<Vector3i, Halo>();
        private readonly Dictionary<ushort, Kind> _kinds = new Dictionary<ushort, Kind>();
        private readonly List<Halo> _all = new List<Halo>();
        private readonly List<Halo> _order = new List<Halo>(); // the drawn glows, the farthest first
        private readonly Stack<Halo> _free = new Stack<Halo>();

        private GameBootstrap _game;
        private Material _material;
        private Mesh _mesh;
        private Vertex[] _vertices;
        private ChunkCoord _from, _seenCoord;
        private ChunkData _seen;
        private float _lookupIn, _sweepIn, _chooseIn, _edge = Reach;
        private int _sweep, _next = int.MaxValue, _nextLook, _steps, _lava;
        private bool _seenKnown, _snap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!HighDetails.DesktopClass)
            {
                return;
            }

            var go = new GameObject("GlowHalos") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<GlowHalos>();
        }

        private void Awake()
        {
            const int side = Reach >> ChunkBits;
            for (int x = -side; x <= side; x++)
            {
                for (int y = -ReachUp; y <= ReachUp; y++)
                {
                    for (int z = -side; z <= side; z++)
                    {
                        var step = new ChunkCoord(x, y, z);
                        if (Gap(step) < Reach * Reach)
                        {
                            _around.Add(step);
                        }
                    }
                }
            }

            _around.Sort((a, b) => Gap(a).CompareTo(Gap(b)));
        }

        /// <summary>The way between a chunk and the eye's own one, in blocks, squared.</summary>
        private static int Gap(ChunkCoord step)
        {
            int x = Mathf.Max(Mathf.Abs(step.X) - 1, 0), y = Mathf.Max(Mathf.Abs(step.Y) - 1, 0), z = Mathf.Max(Mathf.Abs(step.Z) - 1, 0);
            return ((x * x) + (y * y) + (z * z)) << (2 * ChunkBits);
        }

        private void OnEnable() => GameBootstrap.CaptureSnap += OnCaptureSnap;

        private void OnDisable() => GameBootstrap.CaptureSnap -= OnCaptureSnap;

        private void OnCaptureSnap() => _snap = true;

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || !Wanted())
            {
                Forget();
                return;
            }

            // A picture may be taken from a place the player's own eye is not at.
            Vector3 eye = _game.CaptureLens ?? cam.transform.position;
            if (_snap)
            {
                _next = int.MaxValue;
                _sweepIn = 0f;
            }

            Sweep(eye, _snap ? int.MaxValue : ChunksPerFrame, _snap ? int.MaxValue : SourcesPerFrame);
            LookForThem(eye, _snap ? int.MaxValue : StepsPerFrame);
            _chooseIn -= Time.unscaledDeltaTime;
            if (_chooseIn <= 0f || _snap)
            {
                _chooseIn = ChooseEvery;
                Choose(eye);
            }

            Ease(_snap ? 1f : Time.unscaledDeltaTime * 3f);
            _snap = false;
            if (_order.Count > 0 && Ready())
            {
                Draw(eye);
            }
        }

        /// <summary>Whether there is a world on foot to draw the glows in, on a preset that has them. Without soft particles
        /// a card would cut a hard line into the ground, so the player's switch for those takes the glows with it.</summary>
        private bool Wanted()
        {
            if (LookProbe.GlowsOff || FxKit.Preset < QualityPreset.Medium || Shader.GetGlobalFloat(SoftParticlesId) < 0.5f)
            {
                return false;
            }

            if (_game == null)
            {
                _lookupIn -= Time.unscaledDeltaTime;
                if (_lookupIn > 0f)
                {
                    return false;
                }

                _lookupIn = 1f;
                _game = FindAnyObjectByType<GameBootstrap>();
            }

            return _game != null && _game.World != null && _game.Content != null && !_game.SpaceViewActive;
        }

        private void Forget()
        {
            foreach (var halo in _all)
            {
                _free.Push(halo);
            }

            _all.Clear();
            _groups.Clear();
            _order.Clear();
            _seen = null;
            _next = int.MaxValue;
            _sweepIn = 0f;
        }

        private bool Ready()
        {
            if (_material == null)
            {
                var shader = Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
                if (shader == null)
                {
                    return false;
                }

                // After the water, or a lake would be drawn over the glow of the plants on its shore.
                _material = new Material(shader) { name = "GlowHalos", mainTexture = FxKit.SoftDot, renderQueue = 3010, hideFlags = HideFlags.HideAndDontSave };
                _material.SetFloat(KeepSharpId, 0f);
            }

            float form = GameLook.BrightGlowsOff ? 1f : 2f;
            if (_material.GetFloat(GlowId) != form)
            {
                _material.SetFloat(GlowId, form);
                _material.SetFloat(SrcBlendId, (float)(form > 1f ? BlendMode.One : BlendMode.SrcAlpha));
                _material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            }

            if (_mesh == null)
            {
                BuildMesh();
            }

            return true;
        }

        private void BuildMesh()
        {
            _vertices = new Vertex[MaxHigh * 4];
            var indices = new ushort[MaxHigh * 6];
            for (int q = 0; q < MaxHigh; q++)
            {
                int v = q * 4, i = q * 6;
                indices[i] = (ushort)v;
                indices[i + 1] = (ushort)(v + 1);
                indices[i + 2] = (ushort)(v + 2);
                indices[i + 3] = (ushort)v;
                indices[i + 4] = (ushort)(v + 2);
                indices[i + 5] = (ushort)(v + 3);
            }

            _mesh = new Mesh { name = "GlowHalos", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_vertices.Length, Layout);
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length, MeshUpdateFlags.DontRecalculateBounds);
        }

        /// <summary>Reads the light index around the eye, a few chunks a frame: every group of glowing plants gets one glow, always
        /// at the same plant (<see cref="Leads"/>). Once round, the glows whose plants are gone go too.</summary>
        private void Sweep(Vector3 eye, int chunks, int sources)
        {
            if (_next >= _around.Count)
            {
                _sweepIn -= Time.unscaledDeltaTime;
                if (_sweepIn > 0f)
                {
                    return;
                }

                _sweep++;
                _next = 0;
                _kinds.Clear(); // the colours belong to the world, and another one may have begun
                _lava = Sky.LavaLight(_game.Content);
                _from = WorldConstants.WorldToChunk(new Vector3i(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z)));
            }

            for (; _next < _around.Count && chunks > 0 && sources > 0; chunks--)
            {
                var step = _around[_next++];
                sources -= ReadChunk(new ChunkCoord(_from.X + step.X, _from.Y + step.Y, _from.Z + step.Z));
            }

            if (_next >= _around.Count)
            {
                _sweepIn = SweepEvery;
                DropGone();
            }
        }

        /// <summary>One chunk of the light index. A group never lies across two chunks, so its glow is complete here.</summary>
        private int ReadChunk(ChunkCoord coord)
        {
            _sources.Clear();
            _game.World.LightSourcesNear(coord, 0, _sources);
            if (_sources.Count == 0 || !_game.World.TryGetChunk(coord, out var chunk))
            {
                return 0;
            }

            const int inChunk = WorldConstants.ChunkSize - 1;
            foreach (var (pos, packed) in _sources)
            {
                if (packed == 0 || packed == _lava || BlockLight.RadiusFrom(packed) >= BlockLight.DefaultRadius)
                {
                    continue; // buried in rock, a lava lake's thousands of cells, or a placed lamp
                }

                var kind = KindOf(chunk.Get(pos.X & inChunk, pos.Y & inChunk, pos.Z & inChunk), packed);
                if (kind.Glows)
                {
                    Collect(pos, kind);
                }
            }

            return _sources.Count;
        }

        private void Collect(Vector3i pos, in Kind kind)
        {
            var group = new Vector3i(pos.X >> GroupBits, pos.Y >> GroupBits, pos.Z >> GroupBits);
            if (!_groups.TryGetValue(group, out var halo))
            {
                halo = _free.Count > 0 ? _free.Pop() : new Halo();
                halo.Group = group;
                halo.Sight = halo.Seen = halo.LookAt = 0f;
                _groups[group] = halo;
                _all.Add(halo);
            }

            bool first = halo.Sweep != _sweep;
            if (first)
            {
                halo.Sweep = _sweep;
                halo.Members = 0;
                halo.Low = pos.Y;
            }

            halo.Members++;
            halo.Low = Mathf.Min(halo.Low, pos.Y);
            if (first || Leads(pos, halo.Key))
            {
                halo.Key = pos;
                halo.Kind = kind;
            }
        }

        private void DropGone()
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var halo = _all[i];
                if (halo.Sweep == _sweep)
                {
                    continue;
                }

                _all[i] = _all[_all.Count - 1];
                _all.RemoveAt(_all.Count - 1);
                _groups.Remove(halo.Group);
                _free.Push(halo);
                _chooseIn = 0f; // it may be among the drawn ones, and it will be another plant's next
            }
        }

        /// <summary>Which of two plants of a group carries its glow: the higher one, which stands in sight the longest. By the
        /// cells alone and not by the eye, so the glow does not jump from plant to plant as the player walks past.</summary>
        private static bool Leads(Vector3i a, Vector3i b)
            => a.Y != b.Y ? a.Y > b.Y : a.X != b.X ? a.X < b.X : a.Z < b.Z;

        /// <summary>The colour of a source and whether it carries a glow at all: a plant, or a crystal in the rock. A plant wears
        /// the hue of its body on this world, with a share of the light it throws.</summary>
        private Kind KindOf(BlockId id, int packed)
        {
            bool known = _kinds.TryGetValue(id.Value, out var kind);
            if (known && !kind.Mixed)
            {
                return kind;
            }

            int rgb = BlockLight.ColorFrom(packed);
            Color light = Bright(ShaderColor.Srgb(new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f)));
            if (known)
            {
                kind.Wear(light);
                return kind;
            }

            var def = _game.Content.BlockById(id);
            bool plant = def != null && string.Equals(def.Category, "flora", System.StringComparison.Ordinal);
            bool crystal = def != null && def.Key.Contains("crystal", System.StringComparison.Ordinal);
            kind = new Kind { Glows = plant || crystal, Crystal = crystal, Ore = crystal && !plant, ByDay = !crystal ? DayPlant : plant ? DayCrystalPlant : DayCrystal };
            if (plant)
            {
                int mode = ChunkMesher.WorldTintMode(_game.Content, id);
                Color tint = mode != 0 ? _game.WorldTintOf(id) : Color.black;
                bool none = tint.r + tint.g + tint.b <= 0.01f;
                kind.Mixed = mode == 1 && none; // a species in all colours: every plant has its own light
                if (!kind.Mixed && PlantBodies.TryBodyColours(id, tint, mode != 1 || none, out var main, out _))
                {
                    light = Color.Lerp(Bright(main), light, 0.25f);
                }
            }

            kind.Wear(light);
            _kinds[id.Value] = kind;
            return kind;
        }

        /// <summary>A colour at full brightness, its hue kept.</summary>
        private static Color Bright(Color c)
        {
            float top = Mathf.Max(0.02f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            return new Color(c.r / top, c.g / top, c.b / top, 1f);
        }

        /// <summary>Follows lines of sight until this frame's share of steps is used up. Each glow is looked at four times a second,
        /// less often where there are too many.</summary>
        private void LookForThem(Vector3 eye, int steps)
        {
            _steps = steps;
            _seenKnown = false; // chunks come and go between the frames
            float now = Time.unscaledTime;
            for (int n = _all.Count; n > 0 && _steps > 0; n--)
            {
                _nextLook = (_nextLook + 1) % _all.Count;
                var halo = _all[_nextLook];
                if (now >= halo.LookAt || _snap)
                {
                    halo.LookAt = now + LookEvery;
                    Look(halo, eye);
                }
            }
        }

        /// <summary>Is the plant in sight? The line runs from the plant to the eye through the world's blocks. If a step of the
        /// ground cuts it, a line one block higher decides, and then one two blocks higher: the glow stands above the plant.</summary>
        private void Look(Halo halo, Vector3 eye)
        {
            halo.Sight = 0f;
            Place(halo);
            if ((halo.At - eye).sqrMagnitude > Reach * Reach || (halo.Kind.Ore && halo.Members >= Bed))
            {
                return;
            }

            halo.Covered = Covered(halo.Key);
            for (int up = 0; up <= 2; up++)
            {
                var cell = new Vector3i(halo.Key.X, halo.Key.Y + up, halo.Key.Z);
                if (up > 0 && Seals(cell.X, cell.Y, cell.Z))
                {
                    return;
                }

                if (Clear(cell, eye))
                {
                    halo.Sight = 1f - (0.2f * up);
                    return;
                }
            }
        }

        /// <summary>Where the glow stands: at the plant that leads its group, and at a column of crystals halfway up.</summary>
        private void Place(Halo halo)
        {
            float y = halo.Kind.Crystal ? (halo.Key.Y + halo.Low) * 0.5f : halo.Key.Y;
            halo.At = _game.ScenePos(halo.Key.X + 0.5f, y + 0.5f, halo.Key.Z + 0.5f);
        }

        private bool Clear(Vector3i cell, Vector3 eye)
        {
            // In the plant's own frame, where its cell is a whole number and the world wraps at neither seam.
            Vector3 way = eye - _game.ScenePos(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f);
            float length = way.magnitude;
            if (length < 1f)
            {
                return true;
            }

            way /= length;
            int x = cell.X, y = cell.Y, z = cell.Z;
            int stepX = way.x < 0f ? -1 : 1, stepY = way.y < 0f ? -1 : 1, stepZ = way.z < 0f ? -1 : 1;
            float perX = 1f / Mathf.Max(Mathf.Abs(way.x), 1e-5f), perY = 1f / Mathf.Max(Mathf.Abs(way.y), 1e-5f), perZ = 1f / Mathf.Max(Mathf.Abs(way.z), 1e-5f);
            float nextX = perX * 0.5f, nextY = perY * 0.5f, nextZ = perZ * 0.5f; // the line starts in the middle of its cell
            while (true)
            {
                float at;
                if (nextX <= nextY && nextX <= nextZ)
                {
                    at = nextX;
                    x += stepX;
                    nextX += perX;
                }
                else if (nextY <= nextZ)
                {
                    at = nextY;
                    y += stepY;
                    nextY += perY;
                }
                else
                {
                    at = nextZ;
                    z += stepZ;
                    nextZ += perZ;
                }

                if (at >= length)
                {
                    return true;
                }

                if (Seals(x, y, z))
                {
                    return false;
                }
            }
        }

        /// <summary>A block that fills its cell and cannot be seen through. A line stays in one chunk for many steps, so the last
        /// chunk is kept at hand.</summary>
        private bool Seals(int x, int y, int z)
        {
            _steps--;
            var coord = new ChunkCoord(x >> ChunkBits, y >> ChunkBits, z >> ChunkBits);
            if (!_seenKnown || !coord.Equals(_seenCoord))
            {
                _seenKnown = true;
                _seenCoord = coord;
                _seen = _game.World.TryGetChunk(coord, out var chunk) ? chunk : null;
            }

            const int inChunk = WorldConstants.ChunkSize - 1;
            return _seen != null
                && !ChunkMesher.NeighbourExposesOpaqueFace(_game.Content, _seen.Get(x & inChunk, y & inChunk, z & inChunk));
        }

        /// <summary>Rock or a roof over the plant: daylight does not reach it and it glows as at night.</summary>
        private bool Covered(Vector3i pos)
        {
            for (int up = 1; up <= 24; up++)
            {
                if (Seals(pos.X, pos.Y + up, pos.Z))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The nearest glows in sight are drawn, the farthest of them first. Where there are more than that, the last ones
        /// fade out toward the distance of the first that is left out, so none of them pops.</summary>
        private void Choose(Vector3 eye)
        {
            _order.Clear();
            foreach (var halo in _all)
            {
                if (halo.Sight > 0f || halo.Seen > 0f)
                {
                    Place(halo);
                    halo.Distance = Vector3.Distance(halo.At, eye);
                    _order.Add(halo);
                }
            }

            SortFarthestFirst(_order);
            int left = _order.Count - (FxKit.Preset >= QualityPreset.High ? MaxHigh : MaxMedium);
            _edge = Reach;
            if (left > 0)
            {
                _edge = Mathf.Min(Reach, _order[left - 1].Distance);
                for (int i = 0; i < left; i++)
                {
                    _order[i].Seen = 0f;
                }

                _order.RemoveRange(0, left);
            }

            Crowd();
        }

        /// <summary>A shell sort: the list's own one makes garbage for the comparison.</summary>
        private static void SortFarthestFirst(List<Halo> list)
        {
            for (int gap = list.Count / 2; gap > 0; gap /= 2)
            {
                for (int i = gap; i < list.Count; i++)
                {
                    var halo = list[i];
                    int at = i;
                    for (; at >= gap && list[at - gap].Distance < halo.Distance; at -= gap)
                    {
                        list[at] = list[at - gap];
                    }

                    list[at] = halo;
                }
            }
        }

        /// <summary>How much of its glow each one keeps beside its neighbours, and how much of its size.</summary>
        private void Crowd()
        {
            const float near = 6f; // metres
            foreach (var halo in _order)
            {
                halo.Around = 0;
            }

            for (int i = 0; i < _order.Count; i++)
            {
                var halo = _order[i];
                for (int k = i + 1; k < _order.Count && halo.Distance - _order[k].Distance < near; k++)
                {
                    if ((_order[k].At - halo.At).sqrMagnitude < near * near)
                    {
                        halo.Around++;
                        _order[k].Around++;
                    }
                }
            }
        }

        /// <summary>Glows come and go softly, and make room for a neighbour softly.</summary>
        private void Ease(float step)
        {
            foreach (var halo in _order)
            {
                float share = (1f + (0.12f * Mathf.Min(halo.Members - 1, 4))) / (1f + (0.3f * halo.Around));
                if (halo.Kind.Ore)
                {
                    // On a crystal world the ground itself is crystal: a lamp every few blocks would drown it in light.
                    share *= Mathf.Clamp01((Bed - halo.Members) / (Bed * 0.5f));
                }

                float size = Mathf.Lerp(1f, 0.6f, halo.Around / 6f);
                bool fresh = halo.Seen <= 0f;
                halo.Share = fresh ? share : Mathf.MoveTowards(halo.Share, share, step);
                halo.Size = fresh ? size : Mathf.MoveTowards(halo.Size, size, step);
                halo.Seen = Mathf.MoveTowards(halo.Seen, halo.Sight * Mathf.Clamp01((_edge - halo.Distance) / (_edge * 0.15f)), step);
            }
        }

        private void Draw(Vector3 eye)
        {
            float shrink = Measure(eye);
            // Like BbtsLampDay in the shaders: the day outshines them until the sun has set.
            Vector4 look = Shader.GetGlobalVector(LookDayId);
            float day = Mathf.Max(Mathf.Clamp01(look.x), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.22f, 0.02f, Shader.GetGlobalVector(LookSunDirId).y))) * look.y;
            float byDay = 1f, byNight = 2.6f;
            int cards = 0;
            foreach (var halo in _order)
            {
                float distance = Vector3.Distance(halo.At, eye);
                float lit = halo.Covered ? 0f : day;
                float power = halo.Seen * halo.Share * Mathf.Lerp(byNight, byDay * halo.Kind.ByDay, lit);
                float strength = power * Mathf.Clamp01((distance - 1.5f) / 4f); // right in front of the eye it would be a veil
                if (strength < 0.01f)
                {
                    continue;
                }

                // Close by the plant itself is what shines; further off it shrinks to nothing, and the point of light stands for it.
                float heart = 0.6f * Mathf.Min(power, halo.Seen * halo.Share) * Mathf.SmoothStep(0f, 1f, (distance - 12f) / 28f);
                if (halo.Kind.Ore && !GameLook.BrightGlowsOff)
                {
                    strength *= Mathf.Lerp(OreAirNight, OreAir, lit);
                    heart *= Mathf.Lerp(OreHeartNight, OreHeart, lit);
                }

                Color colour = Color.Lerp(halo.Kind.Night, halo.Kind.Day, lit);
                colour.a = strength;
                Card(cards++, halo.At, colour, halo.Radius * shrink, heart);
            }

            if (cards == 0)
            {
                return;
            }

            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            var bounds = new Bounds(eye, Vector3.one * (2f * (Reach + 32f)));
            _mesh.SetVertexBufferData(_vertices, 0, 0, cards * 4, 0, quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, cards * 6) { bounds = bounds, vertexCount = cards * 4 }, quiet);
            Graphics.RenderMesh(
                new RenderParams(_material)
                {
                    // For every camera, like the plants themselves: a photo and a captured picture are taken by one of their own.
                    worldBounds = bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off,
                },
                _mesh, 0, Matrix4x4.identity);
        }

        /// <summary>Gives every glow its size, and says how much smaller all of them must be: the cards of a crystal field the eye
        /// stands in lie over each other many times, and each layer costs a whole picture of pixels.</summary>
        private float Measure(Vector3 eye)
        {
            float radius = Radius * 1.15f * (GameLook.BrightGlowsOff ? 1f : AddedSize);
            float screens = 0f;
            foreach (var halo in _order)
            {
                // The air between carries a light that is far away: it widens a little with the distance.
                float distance = Vector3.Distance(halo.At, eye);
                halo.Radius = radius * halo.Size * (1f + (0.3f * Mathf.Clamp01((distance - 15f) / 75f)));
                float wide = halo.Radius / Mathf.Max(distance, 1f);
                screens += Mathf.Min(1f, 1.4f * wide * wide); // the share of a wide picture its card fills
            }

            float most = FxKit.Preset >= QualityPreset.High ? ScreensHigh : ScreensMedium;
            return screens > most ? Mathf.Sqrt(most / screens) : 1f;
        }

        /// <summary>All corners lie in the middle of the glow; the shader moves them to where each camera needs them.</summary>
        private void Card(int index, Vector3 middle, Color colour, float radius, float heart)
        {
            for (int k = 0; k < 4; k++)
            {
                ref var corner = ref _vertices[(index * 4) + k];
                corner.Position = middle;
                corner.Colour = colour;
                corner.Ball = new Vector4(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f, radius, heart);
            }
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public Color Colour;
            public Vector4 Ball; // xy = which corner of the card, z = the glow's radius, w = how strong the light in its middle is
        }

        /// <summary>What a species or a crystal glows like on this world.</summary>
        private struct Kind
        {
            public bool Glows, Crystal;
            public bool Ore;         // the crystal in the rock, not a crystal plant
            public bool Mixed;       // its plants differ in colour: read the hue per plant
            public float ByDay;      // its share of the glow by day
            public Color Night, Day; // shader-ready

            /// <summary>Deep in colour, or the glow is a pale fog; on sunlit ground deeper still, where the ground's own light washes it
            /// out. Brighter than what lies under it, or it is a stain.</summary>
            public void Wear(Color hue)
            {
                if (Crystal)
                {
                    // A blue stone shines violet, like an amethyst (BbtsGemHue in PlantBody.shader).
                    hue.r += Mathf.Clamp01(hue.b - hue.g) * Mathf.Clamp01(hue.b - hue.r) * Mathf.Max(0.55f - hue.r, 0f);
                }

                Night = new Color(Mathf.Pow(hue.r, 1.8f), Mathf.Pow(hue.g, 1.8f), Mathf.Pow(hue.b, 1.8f)) * 1.7f;
                Day = new Color(Mathf.Pow(hue.r, 2.2f), Mathf.Pow(hue.g, 2.2f), Mathf.Pow(hue.b, 2.2f)) * 1.6f;
            }
        }

        /// <summary>One glow: the plants that share it and how it shows right now.</summary>
        private sealed class Halo
        {
            public Vector3i Group;   // the cube of cells it stands for
            public Vector3i Key;     // the cell of the plant that leads, in the world's own frame
            public int Low;          // the lowest cell of the group
            public Vector3 At;       // the middle of the glow in the scene
            public Kind Kind;
            public float Distance;   // to the eye, when the drawn ones were last chosen
            public float LookAt;     // when to look for it again
            public float Sight;      // 0 hidden … 1 in full view
            public float Seen;       // moving toward that
            public float Share, Size, Radius;
            public bool Covered;
            public int Members, Around, Sweep;
        }
    }
}
