// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The finer look of the weather's particles on desktop clients from Medium up: snowflakes with arms, cut hail grains,
    /// crumbs of grey char, spores with a skin, slim rain with a bright head, grains and lines in blown grit, and a splash
    /// with droplets and a ring. <see cref="WeatherFx3D"/> still decides how many particles there are, where they are and how
    /// they move; this class only draws them, with <c>WeatherBit.shader</c>, the sheet of <see cref="WeatherForms"/> and the
    /// looks of <see cref="WeatherBitRules"/>. One draw call for the drops, one for their splashes, no work per frame but
    /// handing the particles over. Low, Potato and the browser never get here and keep the soft dots and bars.
    /// </summary>
    public sealed class WeatherBits
    {
        /// <summary>The weather's particles as soft dots and bars again: <c>weatherbits=off</c>.</summary>
        public static bool Off;

        /// <summary>What the shader reads, for the drops and the splashes alike: POSITION, COLOR, TEXCOORD0 = (uv, age, size),
        /// TEXCOORD1 = (centre, velocity.x), TEXCOORD2 = velocity.yz. The order IS the layout (Unity packs the streams tightly).</summary>
        private static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent,
            ParticleSystemVertexStream.SizeX,
            ParticleSystemVertexStream.Center,
            ParticleSystemVertexStream.Velocity,
        };

        private const float SplashData = 0.001f; // a splash does not move: its velocity carries two numbers, this small (WeatherBit.shader)

        private static readonly int FormId = Shader.PropertyToID("_Form");
        private static readonly int CellsId = Shader.PropertyToID("_Cells");
        private static readonly int LengthId = Shader.PropertyToID("_Length");
        private static readonly int MoveId = Shader.PropertyToID("_Move");
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int NearId = Shader.PropertyToID("_Near");
        private static readonly int BlownId = Shader.PropertyToID("_Blown");

        private static Task<byte[]> _painting; // the sheet while it is drawn, off the main thread
        private static Texture2D _sheet;
        private static Shader _shader;
        private static bool _missing;          // no shader in this build, or it does not run here: the old look stays
        private static Mesh _splashMesh;

        private readonly ParticleSystemRenderer _dropsRenderer;
        private readonly ParticleSystem _splashes;
        private readonly Material _dropsMaterial;
        private readonly Material _splashMaterial;
        private WeatherBitLook _worn;
        private float _glint = -1f;

        private WeatherBits(Transform parent, int pool)
        {
            _dropsMaterial = new Material(_shader) { name = "WeatherBits", mainTexture = _sheet };
            Drops = NewSystem("WeatherBits", parent, pool, _dropsMaterial, out _dropsRenderer);
            _dropsRenderer.renderMode = ParticleSystemRenderMode.Billboard;

            _splashMaterial = new Material(_shader) { name = "WeatherSplash", mainTexture = _sheet };
            Wear(_splashMaterial, WeatherBitRules.Splash, 0f);
            _splashes = NewSystem("WeatherSplashes", parent, WeatherBitRules.SplashPool, _splashMaterial, out var renderer);
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = SplashMesh();
            renderer.enableGPUInstancing = false; // the shader has no instanced variant
        }

        /// <summary>True where the finer particles belong: a desktop client on Medium or High.</summary>
        public static bool Wanted => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The system that draws the drops — for the capture log.</summary>
        public ParticleSystem Drops { get; }

        /// <summary>The finer particles once they can be drawn, else null (the caller then draws the dots and bars). The first call
        /// starts drawing the sheet on another thread, so call it before the first weather.</summary>
        public static WeatherBits For(ref WeatherBits bits, Transform parent, int pool)
        {
            if (!Wanted || !Ready())
            {
                return null;
            }

            return bits ??= new WeatherBits(parent, pool);
        }

        /// <summary>Dresses the drops for a kind of weather. Cheap to call every frame: the material is written on a change only.</summary>
        public WeatherBitLook Wear(string precipitation, bool storm, bool frozen)
        {
            var look = WeatherBitRules.LookFor(precipitation, storm, frozen);
            float glint = look.Glint * FxKit.FlashScale; // Reduce flashes: facets hardly sparkle
            if (!ReferenceEquals(look, _worn) || glint != _glint)
            {
                _worn = look;
                _glint = glint;
                Wear(_dropsMaterial, look, glint);
            }

            return look;
        }

        /// <summary>Draws this frame's drops.</summary>
        public void Draw(ParticleSystem.Particle[] particles, int count) => Drops.SetParticles(particles, count);

        /// <summary>A splash at <paramref name="at"/>. <paramref name="chance"/> (0..1) tells two splashes apart;
        /// <paramref name="onWater"/> gives its ring full strength; on land it is faint and shows only where it lies on something.</summary>
        public void Splash(Vector3 at, Color srgb, bool onWater, float chance)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = new Vector3(chance, onWater ? 1f : 0f, 0f) * SplashData,
                startSize = Mathf.Lerp(WeatherBitRules.SplashFrom, WeatherBitRules.SplashTo, chance),
                startLifetime = WeatherBitRules.SplashSeconds,
                startColor = FxKit.Lin(srgb),
                applyShapeToPosition = false,
            };
            _splashes.Emit(ep, 1);
        }

        /// <summary>Takes everything out of the picture (the weather is over, a menu, the space view, a lower preset).</summary>
        public void Hide(ParticleSystem.Particle[] particles)
        {
            if (Drops.particleCount > 0)
            {
                Drops.SetParticles(particles, 0);
            }

            if (_splashes.particleCount > 0)
            {
                _splashes.Clear();
            }
        }

        /// <summary>Destroys the two materials made for this weather. The sheet, the mesh and the shader stay: every world shares them.</summary>
        public void Release()
        {
            Object.Destroy(_dropsMaterial);
            Object.Destroy(_splashMaterial);
        }

        private static bool Ready()
        {
            if (_sheet != null)
            {
                return true;
            }

            if (_missing)
            {
                return false;
            }

            if (_painting == null)
            {
                _shader = Shader.Find("BlocksBeyondTheStars/WeatherBit");
                _missing = _shader == null || !_shader.isSupported;
                _painting = _missing ? null : Task.Run(WeatherForms.BuildAtlas);
                return false;
            }

            if (!_painting.IsCompleted)
            {
                return false;
            }

            _missing = _painting.Status != TaskStatus.RanToCompletion;
            if (_missing)
            {
                Debug.LogWarning($"[Weather3D] the sheet of forms failed, the plain particles stay: {_painting.Exception?.GetBaseException().Message}");
                return false;
            }

            _sheet = Upload(_painting.Result);
            _painting = null;
            return true;
        }

        private static Texture2D Upload(byte[] pixels)
        {
            var sheet = new Texture2D(WeatherForms.AtlasSize, WeatherForms.AtlasSize, TextureFormat.RGBA32, true, true)
            {
                name = "WeatherForms",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            sheet.SetPixelData(pixels, 0);
            sheet.Apply(true, true);
            return sheet;
        }

        private static void Wear(Material m, WeatherBitLook look, float glint)
        {
            m.SetFloat(FormId, (int)look.Form);
            m.SetVector(CellsId, new Vector4(look.Cell, look.Cells, look.Char, look.Night));
            m.SetVector(LengthId, new Vector4(look.LengthFrom, look.LengthTo, look.Head, look.Slim));
            m.SetVector(MoveId, new Vector4(look.Turn, look.Rock, look.Curl, glint));
            m.SetVector(LightId, new Vector4(look.OwnLight, look.Thin, look.Opacity, look.SoftMetres));
            m.SetVector(NearId, new Vector4(look.NearFrom, look.NearTo, look.Gain));
            m.SetVector(BlownId, new Vector4(WeatherBitRules.BlownCycle, WeatherBitRules.BlownGrains, WeatherBitRules.BlownCycle - WeatherBitRules.BlownWisps));
        }

        /// <summary>A system that emits nothing by itself and is never culled: the weather follows the camera.</summary>
        private static ParticleSystem NewSystem(string name, Transform parent, int pool, Material material, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = pool;
            var emission = ps.emission;
            emission.enabled = false;
            renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            renderer.SetActiveVertexStreams(Streams);
            ps.Play();
            return ps;
        }

        /// <summary>Two cards: the crown of droplets and, told apart by 2 more in uv.x, the ring on the ground. The shader places
        /// the corners; the positions only give the renderer its bounds.</summary>
        private static Mesh SplashMesh()
        {
            if (_splashMesh != null)
            {
                return _splashMesh;
            }

            _splashMesh = new Mesh { name = "WeatherSplash" };
            _splashMesh.SetVertices(new[]
            {
                new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f),
                new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f),
            });
            _splashMesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(2f, 0f), new Vector2(3f, 0f), new Vector2(3f, 1f), new Vector2(2f, 1f),
            });
            _splashMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }, 0);
            _splashMesh.RecalculateBounds();
            return _splashMesh;
        }
    }
}
