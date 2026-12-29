// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a ship flies through on its way between space and a planet.</summary>
    public enum EntryVeilStyle
    {
        Clouds,

        /// <summary>A world without air: dust thrown up by the engines.</summary>
        Dust,

        /// <summary>Air without clouds.</summary>
        Haze,
    }

    /// <summary>
    /// The clouds that hide a change between space, air and ground, thick enough to steer through (#4793). One mesh that is never
    /// touched again; what moves, thins and changes colour are five shader globals, written anew every frame because WebGPU keeps no
    /// value of a material. It stands in no world, so it goes on unchanged while one is swapped for the other.
    /// </summary>
    public sealed class EntryCloudBank : MonoBehaviour
    {
        public GameBootstrap Game;

        private const float LessMotion = 0.4f;     // "camera movement off"
        private const float PhasePerSecond = 0.02f;
        private const float ColourRate = 4f;       // another colour is there after about a second
        private const int Around = 24, Rows = 12;  // of the sphere
        private static readonly Vector3 Box = new Vector3(90f, 60f, 90f); // EntryCloud.shader has the same

        private static readonly int CloudId = Shader.PropertyToID("_Sc_EntryCloud");
        private static readonly int DriftId = Shader.PropertyToID("_Sc_EntryDrift");
        private static readonly int BrightId = Shader.PropertyToID("_Sc_EntryBright");
        private static readonly int ShadeId = Shader.PropertyToID("_Sc_EntryShade");
        private static readonly int ShipId = Shader.PropertyToID("_Sc_EntryShip");

        private Mesh _mesh;
        private Material _mat;
        private MeshRenderer _renderer;
        private int _cards;
        private Vector3 _drift;
        private Vector4 _ship;
        private float _radius = EntryBankShape.LeastInAir, _depth = EntryBankShape.NoGround;
        private float _phase;
        private Color _bright = Color.white, _shade = Color.grey;

        /// <summary>How many cards a device draws: each one covers much of the screen.</summary>
        internal static int CardsFor(QualityPreset preset, bool lightDevice) => lightDevice ? 12 : preset switch
        {
            QualityPreset.High => 40,
            QualityPreset.Medium => 24,
            QualityPreset.Low => 16,
            _ => 8,
        };

        /// <summary>The bank's colours (sRGB). They ease over while the bank is seen.</summary>
        public void Colours(Color bright, Color shade)
        {
            float k = _renderer != null && _renderer.enabled ? 1f - Mathf.Exp(-Time.deltaTime * ColourRate) : 1f;
            _bright = Color.Lerp(_bright, bright, k);
            _shade = Color.Lerp(_shade, shade, k);
        }

        /// <summary>Where the bank closes (<see cref="EntryBankShape"/>) and which ship it leaves to be seen. It stays like that until it is
        /// called again.</summary>
        /// <param name="toShip">From the eye to the middle of the ship, in the world.</param>
        /// <param name="hull">From there to the farthest corner of the hull.</param>
        /// <param name="radius">How far from the eye the bank closes.</param>
        /// <param name="depth">How deep under the eye it closes at the latest.</param>
        public void Close(Vector3 toShip, float hull, float radius, float depth)
        {
            _ship = new Vector4(toShip.x, toShip.y, toShip.z, hull);
            _radius = radius;
            _depth = depth;
        }

        /// <summary>One frame of the bank: <paramref name="motion"/> is how the ship moves through it (blocks per second).</summary>
        public void Show(float density, EntryVeilStyle style, Vector3 motion)
        {
            bool seen = density > 0f && Ready();
            if (_renderer != null)
            {
                _renderer.enabled = seen;
            }

            if (!seen)
            {
                return;
            }

            float dt = Game.WorldDeltaTime * (FxKit.CameraMotion ? 1f : LessMotion);
            _drift = new Vector3(Mathf.Repeat(_drift.x - (motion.x * dt / Box.x), 1f), Mathf.Repeat(_drift.y - (motion.y * dt / Box.y), 1f),
                Mathf.Repeat(_drift.z - (motion.z * dt / Box.z), 1f));
            _phase = Mathf.Repeat(_phase + (PhasePerSecond * dt), 1f);
            Shader.SetGlobalVector(CloudId, new Vector4(Mathf.Clamp01(density), _radius, (float)style, _phase));
            Shader.SetGlobalVector(DriftId, new Vector4(_drift.x, _drift.y, _drift.z, _depth));
            Shader.SetGlobalVector(ShipId, _ship);
            Shader.SetGlobalVector(BrightId, ShaderColor.Srgb(_bright));
            Shader.SetGlobalVector(ShadeId, ShaderColor.Srgb(_shade));
        }

        private bool Ready()
        {
            if (_renderer == null && !Create())
            {
                return false;
            }

            int cards = CardsFor(FxKit.Preset, ClientSettings.FarViewLightDevice);
            if (cards != _cards)
            {
                _cards = cards;
                Build(cards);
            }

            return true;
        }

        private bool Create()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/EntryCloud");
            if (shader == null)
            {
                return false;
            }

            _mat = new Material(shader) { mainTexture = MistNoiseTexture.Get(), renderQueue = 3400 };
            _mesh = new Mesh { name = "EntryCloudBank" };
            var go = new GameObject("EntryCloudBank");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _mat;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _renderer.enabled = false;
            return true;
        }

        private void Build(int cards)
        {
            var at = new List<Vector3>();
            var uv = new List<Vector4>();
            var turn = new List<Vector4>();
            var tris = new List<int>();
            AddSphere(at, uv, turn, tris); // first, so the cards are drawn over it
            var rng = new System.Random(4793);
            for (int i = 0; i < cards; i++)
            {
                AddCard(rng, (i + 0.5f) / cards, at, uv, turn, tris);
            }

            _mesh.Clear();
            _mesh.SetVertices(at);
            _mesh.SetUVs(0, uv);
            _mesh.SetUVs(1, turn);
            _mesh.SetTriangles(tris, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f); // the shader puts it round the eye, wherever that is
        }

        private static void AddCard(System.Random rng, float along, List<Vector3> at, List<Vector4> uv, List<Vector4> turn, List<int> tris)
        {
            float Next() => (float)rng.NextDouble();
            int first = at.Count;
            var place = new Vector3(along, Next(), Next()); // spread evenly along one side, so few cards leave no hole
            float size = Mathf.Lerp(12f, 22f, Next()), angle = Next() * Mathf.PI * 2f;
            var own = new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), Next(), Next());
            for (int c = 0; c < 4; c++)
            {
                at.Add(place);
                uv.Add(new Vector4((c & 1) == 0 ? -1f : 1f, c < 2 ? -1f : 1f, size, 0f));
                turn.Add(own);
            }

            tris.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }

        private static void AddSphere(List<Vector3> at, List<Vector4> uv, List<Vector4> turn, List<int> tris)
        {
            for (int row = 0; row <= Rows; row++)
            {
                float down = Mathf.PI * row / Rows;
                for (int k = 0; k <= Around; k++)
                {
                    float round = Mathf.PI * 2f * k / Around;
                    at.Add(new Vector3(Mathf.Sin(down) * Mathf.Cos(round), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(round)));
                    uv.Add(new Vector4(0f, 0f, 0f, 1f));
                    turn.Add(Vector4.zero);
                    if (row < Rows && k < Around)
                    {
                        int v = (row * (Around + 1)) + k;
                        tris.AddRange(new[] { v, v + 1, v + Around + 1, v + 1, v + Around + 2, v + Around + 1 });
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (_mat != null)
            {
                Destroy(_mat);
            }

            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}
