// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The planet's map as ground under a flying ship (#4792), wherever the far land is not finished yet. It is drawn with the far
    /// land's own material, so the same air lies over it. Every graphics level and the browser show it.</summary>
    public sealed class FarUnderlayView : MonoBehaviour
    {
        private const float RebuildBlocks = 256f;
        private const float RefreshSeconds = 0.25f;
        private const float RimBlocks = 48f;    // so far it reaches in under the finished land
        private const float CutStep = 16f;

        public GameBootstrap Game;

        private GameObject _go;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private PlanetMapData _map;
        private string _mapOf = string.Empty;   // the body _map shows, or was asked for
        private Vector3 _centre;
        private int _range;
        private float _cut = -1f, _refreshIn;

        /// <summary>The map lies under the ship now.</summary>
        internal bool Shown => _go != null && _go.activeSelf;

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftScene(Vector3 delta)
        {
            _centre += delta;
            if (_go != null)
            {
                _go.transform.position = _centre;
            }
        }

        private void LateUpdate()
        {
            var far = Game != null && Game.Airborne ? Game.FarView : null;
            if (far == null || far.ActiveRange == 0 || far.AllBuilt || far.SharedMaterial == null)
            {
                Show(false);
                return;
            }

            _refreshIn -= Time.deltaTime;
            if (_refreshIn > 0f)
            {
                return;
            }

            _refreshIn = RefreshSeconds;
            if (!HasMap())
            {
                Show(false);
                return;
            }

            var p = Game.PlayerPosition;
            float dx = p.x - _centre.x, dz = p.z - _centre.z;
            if (_mesh == null || _range != far.ActiveRange || (dx * dx) + (dz * dz) > RebuildBlocks * RebuildBlocks)
            {
                Rebuild(far, p);
            }

            // Inside the finished land the map must not show: its coarse hills would stand out of the valleys.
            CutOut(Mathf.Max(0f, Mathf.Floor(far.ReadyRadius(p) - RimBlocks)));
            _renderer.sharedMaterial = far.SharedMaterial;
            Show(true);
        }

        private void Show(bool on)
        {
            if (_go != null && _go.activeSelf != on)
            {
                _go.SetActive(on);
                _refreshIn = 0f;
            }
        }

        /// <summary>The map the globe wore, or a small one asked for once per world.</summary>
        private bool HasMap()
        {
            string id = Game.LocationId;
            if (_mapOf != id)
            {
                _mapOf = id;
                _map = null;
                ForgetMesh();
                AskForMap(id);
            }

            return _map != null;
        }

        private void AskForMap(string id)
        {
            var body = Game.FindMapBody(id);
            var planet = body == null ? null : Game.Content?.GetPlanet(body.PlanetType ?? string.Empty);
            if (planet == null)
            {
                _mapOf = string.Empty; // the star map comes later: ask again
                return;
            }

            bool cratered = body.Kind == "Moon" && planet.IsAirless;
            PlanetMapRequest Of(int width) => WorldMinimap.MakeRequest(Game.Content, Game.Atlas, Game.WorldSeed, Game.LocationName, body.PlanetType,
                BodySize.CircumferenceOf(body), width, width / 2, id, Game.Terrain, cratered);
            if (WorldMinimap.TryGet(Of(OrbitBodyBuilder.NearMapWidth), out _, out var near))
            {
                _map = near;
                return;
            }

            WorldMinimap.Request(Of(OrbitBodyBuilder.MapWidth), (_, data) =>
            {
                if (this != null && _mapOf == id)
                {
                    _map = data;
                }
            }, priority: 10);
        }

        private void Rebuild(FarTerrainView far, Vector3 p)
        {
            ForgetMesh();
            _centre = new Vector3(Mathf.Round(p.x), 0f, Mathf.Round(p.z));
            _range = far.ActiveRange;
            var source = far.MainThreadSource;
            int sea = source?.SeaLevel ?? int.MinValue;
            // The ship moves on until the next rebuild: that much more all around.
            var built = FarUnderlay.Build(_map, _centre.x, _centre.z, _range + RebuildBlocks, sea, source is { SeaIsWater: true } ? (byte)128 : (byte)0);
            _mesh = ToMesh(built);
            if (_go == null)
            {
                _go = new GameObject("FarUnderlay");
                _go.transform.SetParent(transform, false);
                _go.AddComponent<MeshFilter>();
                _renderer = _go.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.lightProbeUsage = LightProbeUsage.Off;
                _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            _go.transform.position = _centre;
            _go.GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        private static Mesh ToMesh(FarUnderlayMesh built)
        {
            int n = built.VertexCount;
            var positions = new Vector3[n];
            var normals = new Vector3[n];
            var colors = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(built.Positions[i * 3], built.Positions[(i * 3) + 1], built.Positions[(i * 3) + 2]);
                normals[i] = new Vector3(built.Normals[i * 3], built.Normals[(i * 3) + 1], built.Normals[(i * 3) + 2]);
                uint c = built.Colors[i];
                colors[i] = new Color32((byte)(c & 0xFF), (byte)((c >> 8) & 0xFF), (byte)((c >> 16) & 0xFF), (byte)((c >> 24) & 0xFF));
            }

            var mesh = new Mesh { name = "FarUnderlay", indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(built.Triangles, 0);
            var box = mesh.bounds;
            box.min -= new Vector3(0f, FarBend.MaxDrop, 0f); // the land sinks behind the horizon in the shader
            mesh.bounds = box;
            return mesh;
        }

        /// <summary>The far shader discards everything nearer than the whole number in uv.x.</summary>
        private void CutOut(float radius)
        {
            if (_mesh == null || (_cut >= 0f && Mathf.Abs(radius - _cut) < CutStep))
            {
                return;
            }

            _cut = radius;
            var uv = new Vector2[_mesh.vertexCount];
            System.Array.Fill(uv, new Vector2(radius, 0f));
            _mesh.SetUVs(0, uv);
        }

        private void ForgetMesh()
        {
            _cut = -1f;
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        private void OnDestroy() => ForgetMesh();
    }
}
