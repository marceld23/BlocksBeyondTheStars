// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4739: the one <see cref="EscortCruiserHull"/> of the running content. It is built on first need — on a worker thread, in
    /// the browser (which has none) one slice per frame — and kept, so a second cruiser costs nothing.
    /// </summary>
    internal static class EscortCruiserHulls
    {
        private static GameContent _content;
        private static Task<EscortCruiserHull> _task;
        private static EscortCruiserHull.Builder _slices;
        private static EscortCruiserHull _hull;
        private static bool _done;
        private static int _sliceFrame;
        private static readonly object DetailGate = new object();
        private static (EscortCruiserHull Hull, HullDetailPlan Plan) _details;

        /// <summary>Whether the content has the ship at all.</summary>
        internal static bool Known(GameContent content) => content?.GetGiantShip(CruiserWreckRules.TemplateKey) != null;

        /// <summary>True once the build has ended; <paramref name="hull"/> is null when it came to nothing. Ask every frame until
        /// then: that is what drives the build in the browser.</summary>
        internal static bool TryGet(GameContent content, out EscortCruiserHull hull)
        {
            if (!ReferenceEquals(content, _content))
            {
                (_content, _task, _slices, _hull, _done) = (content, null, null, null, false);
            }

            if (!_done)
            {
                Advance(content);
            }

            hull = _hull;
            return _done;
        }

        /// <summary>#4764: the raised plates of the hull, made with its first chunk (on the worker that meshes it) and kept while the
        /// graphics level stays.</summary>
        internal static HullDetailPlan Details(EscortCruiserHull hull, GameContent content)
        {
            var level = HullDetails.LevelNow;
            lock (DetailGate)
            {
                if (_details.Plan == null || !ReferenceEquals(_details.Hull, hull) || _details.Plan.Level != level)
                {
                    _details = (hull, MakeDetails(hull, content, level));
                }

                return _details.Plan;
            }
        }

        private static HullDetailPlan MakeDetails(EscortCruiserHull hull, GameContent content, HullDetailLevel level)
        {
            var cells = new List<HullCell>();
            for (int i = 0; i < hull.Width * hull.Height * hull.Length; i++)
            {
                int x = i % hull.Width, y = (i / hull.Width) % hull.Height, z = i / (hull.Width * hull.Height);
                ushort block = hull.BlockAt(x, y, z);
                if (block != 0)
                {
                    var (tint, glow) = hull.ModifierAt(x, y, z);
                    cells.Add(new HullCell(x, y, z, block, hull.ShapeAt(x, y, z), HullCell.LookOf(tint, glow)));
                }
            }

            return HullDetailPlan.Build(cells, content, new HullDetailOptions { Level = level, Large = true, FlatPanels = false, EngineRgb = HullDetailPlan.EngineRed });
        }

        private static void Advance(GameContent content)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                _slices ??= new EscortCruiserHull.Builder(content);
                if (_sliceFrame != Time.frameCount)
                {
                    _sliceFrame = Time.frameCount;
                    _done = _slices.Next();
                    _hull = _slices.Hull;
                }

                return;
            }

            _task ??= Task.Run(() => EscortCruiserHull.Build(content));
            if (!_task.IsCompleted)
            {
                return;
            }

            _done = true;
            if (_task.Status == TaskStatus.RanToCompletion)
            {
                _hull = _task.Result;
            }
            else
            {
                Debug.LogWarning($"[EscortCruiser] The hull could not be built: {_task.Exception?.GetBaseException().Message}");
            }

            _task = null;
        }
    }

    /// <summary>
    /// #4739: draws the flying escort cruiser from <see cref="EscortCruiserHull"/> — the blocks of its own ship at the scale of all
    /// ships in flight (<see cref="EscortCruiserRules.FlightScale"/>).
    /// <list type="bullet">
    /// <item><b>Far away</b> one mesh, one draw call: the same outline in the blocks' colours, lit from the star.</item>
    /// <item><b>Near by</b> the real blocks, 20 chunk meshes. They are made while the cruiser comes closer, one at a time — on a
    /// worker thread, in the browser one per frame — and take over when the last one is there; then they are kept.</item>
    /// <item><b>Always</b> the glowing panes and the glowing engine discs, one mesh each, whose materials
    /// <see cref="SpaceEscortCruisers.EscortCruiserRig"/> lets pulse.</item>
    /// </list>
    /// Without the ship in the content it shows the plain cruiser, enlarged.
    /// </summary>
    internal sealed class EscortCruiserHullView : MonoBehaviour
    {
        /// <summary>Distance to the hull under which the blocks take over, and over which the far skin comes back; a light device or
        /// a low preset waits longer. The cruiser fights from <see cref="EscortCruiserRules.StandOff"/> units, bow first — about
        /// 26 from its hull, so a fight always shows the blocks.</summary>
        private const float NearEnter = 90f, NearEnterLight = 60f, FarLeaveGap = 20f;

        /// <summary>How far the glowing faces lie in front of the blocks, in cells.</summary>
        private const float GlowLift = 0.1f;

        /// <summary>The far skin's light follows the ship's turning in steps of this many degrees.</summary>
        private const float RelightDegrees = 6f;

        private readonly List<GameObject> _chunks = new List<GameObject>();
        private GameBootstrap _game;
        private System.Func<Vector3> _toStar;
        private System.Action<EscortCruiserHull> _ready;
        private bool _picture; // the Codex portrait: the skin only
        private bool _settled;
        private Transform _body;   // cells → model frame: the flight scale, the ship's middle at the origin
        private MeshFilter _windows, _engines;
        private GameObject _skin;
        private Mesh _skinMesh;
        private Material _skinMaterial;
        private Color[] _palette;
        private Quaternion _litAt;
        private bool _lit;
        private bool _near;
        private int _nextChunk;
        private Task<ChunkMeshData> _meshing;
        private List<(Vector3i Pos, int Rgb)> _lamps;

        /// <summary>The hull once it is built; null before, and for the plain cruiser.</summary>
        internal EscortCruiserHull Hull { get; private set; }

        /// <summary>Half the ship's size in flight units.</summary>
        internal Vector3f HalfSize { get; private set; }

        /// <summary>The barrel's muzzle in the model's frame.</summary>
        internal Vector3 Muzzle => Hull != null ? new Vector3(Hull.Muzzle.X, Hull.Muzzle.Y, Hull.Muzzle.Z) : new Vector3(0f, 0f, HalfSize.Z);

        /// <summary>Makes the empty parts; the hull fills them once it is there — at once when it is already built. Called inside
        /// the model's owned scope (the materials go with the parts that wear them).</summary>
        internal void Init(GameBootstrap game, Material windows, Material engines, bool picture, System.Func<Vector3> toStar,
            System.Action<EscortCruiserHull> ready)
        {
            _game = game;
            _picture = picture;
            _toStar = toStar;
            _ready = ready;
            var content = game != null ? game.Content : null;
            if (!EscortCruiserHulls.Known(content))
            {
                ShowPlainCruiser();
                return;
            }

            HalfSize = EscortCruiserAim.HalfSize(content.GetGiantShip(CruiserWreckRules.TemplateKey));
            _body = new GameObject("Hull").transform;
            _body.SetParent(transform, false);
            _body.localScale = Vector3.one * EscortCruiserRules.FlightScale;
            _windows = Part("Windows", windows);
            _engines = Part("EngineGlow", engines);
            _skinMaterial = ModelKit.VertexColoured();
            var skin = Part("FarSkin", _skinMaterial);
            _skin = skin.gameObject;
            TakeHull(content);
        }

        private MeshFilter Part(string partName, Material material)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(_body, false);
            var filter = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.AddComponent<OwnedProceduralMesh>();
            return filter;
        }

        /// <summary>The stand-in for content without the ship, or a build that failed: the plain cruiser, as big as the boss is on
        /// the wire.</summary>
        private void ShowPlainCruiser()
        {
            _settled = true;
            const float scale = EscortCruiserRules.ModelScale;
            HalfSize = new Vector3f(1.1f * scale, 0.9f * scale, 2.9f * scale);
            var owned = ModelKit.BeginOwned();
            var plain = SpaceView.BuildCruiserModel(transform);
            ModelKit.EndOwned(owned, plain);
            plain.transform.localScale = Vector3.one * scale;
        }

        private void Update()
        {
            if (!_settled)
            {
                TakeHull(_game != null ? _game.Content : null);
            }

            if (Hull == null)
            {
                return;
            }

            if (!_picture)
            {
                ChooseNearOrFar();
            }

            if (_skin != null && _skin.activeSelf)
            {
                LightSkin();
            }
        }

        private void TakeHull(GameContent content)
        {
            if (!EscortCruiserHulls.TryGet(content, out var hull))
            {
                return;
            }

            if (hull == null)
            {
                Destroy(_body.gameObject);
                ShowPlainCruiser();
                return;
            }

            _settled = true;
            Hull = hull;
            _body.localPosition = new Vector3(hull.Width, hull.Height, hull.Length) * (-0.5f * EscortCruiserRules.FlightScale);
            _windows.sharedMesh = FaceMesh(hull.Windows, "CruiserWindows", GlowLift);
            _engines.sharedMesh = FaceMesh(hull.EngineGlow, "CruiserEngineGlow", GlowLift);
            _skinMesh = FaceMesh(hull.Skin, "CruiserSkin", 0f);
            _skin.GetComponent<MeshFilter>().sharedMesh = _skinMesh;
            _palette = SpaceView.HullLodPalette(_game.Atlas, hull.SkinBlocks, hull.SkinTints);
            LightSkin();
            _ready?.Invoke(hull);
        }

        // ---------------------------------------------------------------- the far skin

        private static Mesh FaceMesh(IReadOnlyList<HullFace> faces, string meshName, float lift)
        {
            var positions = new Vector3[faces.Count * 4];
            var normals = new Vector3[faces.Count * 4];
            var triangles = new int[faces.Count * 6];
            for (int i = 0; i < faces.Count; i++)
            {
                var face = faces[i];
                var normal = NormalOf(face);
                int v = i * 4, t = i * 6;
                for (int c = 0; c < 4; c++)
                {
                    var (x, y, z) = face.Corner(c, lift);
                    positions[v + c] = new Vector3(x, y, z);
                    normals[v + c] = normal;
                }

                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = meshName, indexFormat = positions.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private static Vector3 NormalOf(HullFace face)
        {
            float n = face.Positive ? 1f : -1f;
            return face.Axis == 0 ? new Vector3(n, 0f, 0f) : face.Axis == 1 ? new Vector3(0f, n, 0f) : new Vector3(0f, 0f, n);
        }

        /// <summary>Colours the skin for the way the ship lies: every face its block's colour, on the desktop from Medium up in the
        /// star's light (as the giant wrecks' skins), else with a fixed shade per side. Again once the ship has turned a little.</summary>
        private void LightSkin()
        {
            bool starlit = _toStar != null && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;
            if (_lit && (!starlit || Quaternion.Angle(_litAt, transform.rotation) < RelightDegrees))
            {
                return;
            }

            _lit = true;
            _litAt = transform.rotation;
            var toStar = starlit ? StarLight.OnHulls(_toStar()) : Vector3.zero;
            var colors = new Color32[Hull.Skin.Count * 4];
            for (int i = 0; i < Hull.Skin.Count; i++)
            {
                var face = Hull.Skin[i];
                Color c = _palette[face.Look - 1];
                var normal = NormalOf(face);
                float side = normal.y > 0.5f ? 1f : normal.y < -0.5f ? 0.55f : Mathf.Abs(normal.x) > 0.5f ? 0.8f : 0.68f;
                Color shade = starlit ? StarLight.OnSkin(_litAt * normal, toStar, 0.5f) : new Color(side, side, side);
                c = starlit ? ShaderColor.Srgb(c) : c;
                var painted = (Color32)new Color(Mathf.Clamp01(c.r * shade.r), Mathf.Clamp01(c.g * shade.g), Mathf.Clamp01(c.b * shade.b), 1f);
                for (int v = 0; v < 4; v++)
                {
                    colors[(i * 4) + v] = painted;
                }
            }

            _skinMesh.SetColors(colors);
        }

        // ---------------------------------------------------------------- the blocks near by

        private void ChooseNearOrFar()
        {
            var cam = Camera.main;
            if (cam == null || _game == null || _game.ChunkMaterial == null || _game.Atlas == null)
            {
                return; // nothing to measure from, or no blocks to draw: the skin stays
            }

            bool light = !HighDetails.DesktopClass || FxKit.Preset <= QualityPreset.Low;
            float distance = Vector3.Distance(cam.transform.position, transform.position) - HalfSize.Z;
            _near = distance < (light ? NearEnterLight : NearEnter) + (_near ? FarLeaveGap : 0f);
            bool built = _nextChunk >= Hull.Chunks.Count;
            if (_near && !built)
            {
                MeshNextChunk();
            }

            bool blocks = _near && built;
            if (_skin.activeSelf == blocks)
            {
                _skin.SetActive(!blocks);
                foreach (var chunk in _chunks)
                {
                    chunk.SetActive(blocks);
                }
            }
        }

        private void MeshNextChunk()
        {
            var coord = Hull.Chunks[_nextChunk];
            if (_meshing == null)
            {
                _lamps ??= Lamps(Hull, _game.Content);
                var hull = Hull;
                var content = _game.Content;
                var atlas = _game.Atlas;
                var lamps = _lamps;
                _meshing = Application.platform == RuntimePlatform.WebGLPlayer
                    ? Task.FromResult(MeshChunk(hull, coord, content, atlas, lamps))
                    : Task.Run(() => MeshChunk(hull, coord, content, atlas, lamps));
            }

            if (!_meshing.IsCompleted)
            {
                return;
            }

            _nextChunk++;
            var done = _meshing;
            _meshing = null;
            if (done.Status != TaskStatus.RanToCompletion)
            {
                Debug.LogWarning($"[EscortCruiser] A part of the hull could not be meshed: {done.Exception?.GetBaseException().Message}");
                return;
            }

            var (mesh, _) = done.Result.ToMeshes(buildCollider: false);
            done.Result.Release();
            AddChunk(coord, mesh);
        }

        private void AddChunk(ChunkCoord coord, Mesh mesh)
        {
            var origin = WorldConstants.ChunkOrigin(coord);
            var go = new GameObject($"CruiserChunk {coord.X},{coord.Y},{coord.Z}");
            go.transform.SetParent(_body, false);
            go.transform.localPosition = new Vector3(origin.X, origin.Y, origin.Z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = _game.ChunkMaterialTransparent != null
                ? new[] { _game.ChunkMaterial, _game.ChunkMaterialTransparent }
                : new[] { _game.ChunkMaterial };
            go.AddComponent<OwnedProceduralMesh>(); // before the switch-off: a part that was never on would not free its mesh
            go.SetActive(false); // all of them appear together, in the frame the skin goes
            _chunks.Add(go);
        }

        /// <summary>Runs on a worker: reads only the finished hull, the content and the atlas.</summary>
        private static ChunkMeshData MeshChunk(EscortCruiserHull hull, ChunkCoord coord, GameContent content, BlockTextureAtlas atlas,
            List<(Vector3i Pos, int Rgb)> lamps)
        {
            var origin = WorldConstants.ChunkOrigin(coord);
            var chunk = new ChunkData(coord);
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                for (int y = 0; y < WorldConstants.ChunkSize; y++)
                {
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    {
                        int hx = origin.X + x, hy = origin.Y + y, hz = origin.Z + z;
                        ushort block = hull.BlockAt(hx, hy, hz);
                        if (block == 0)
                        {
                            continue;
                        }

                        chunk.Set(x, y, z, new BlockId(block));
                        var (tint, glow) = hull.ModifierAt(hx, hy, hz);
                        if (tint != 0 || glow != 0)
                        {
                            chunk.SetModifier(x, y, z, tint, glow);
                        }

                        int shape = hull.ShapeAt(hx, hy, hz);
                        if (shape != 0)
                        {
                            chunk.SetShape(x, y, z, shape);
                        }
                    }
                }
            }

            return ChunkMesher.BuildGeometry(chunk, content, (x, y, z) => new BlockId(hull.BlockAt(x, y, z)), atlas,
                paintTint: _ => Color.black, // no paint, but a ship: the plates run on into the slopes (#4766)
                lights: lamps, worldShape: hull.ShapeAt, hull: EscortCruiserHulls.Details(hull, content));
        }

        /// <summary>The lamps on the outside, for the light they throw on the plates around them.</summary>
        private static List<(Vector3i Pos, int Rgb)> Lamps(EscortCruiserHull hull, GameContent content)
        {
            var lamps = new List<(Vector3i Pos, int Rgb)>();
            for (int x = 0; x < hull.Width; x++)
            {
                for (int y = 0; y < hull.Height; y++)
                {
                    for (int z = 0; z < hull.Length; z++)
                    {
                        ushort block = hull.BlockAt(x, y, z);
                        if (block == 0)
                        {
                            continue;
                        }

                        var (tint, glow) = hull.ModifierAt(x, y, z);
                        int rgb = ChunkMesher.BlockLightColor(content, new BlockId(block), glow, tint);
                        if (rgb != 0)
                        {
                            lamps.Add((new Vector3i(x, y, z), rgb));
                        }
                    }
                }
            }

            return lamps;
        }
    }
}
