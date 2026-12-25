// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Real-time indirect light on the desktop High tier (#4361, ADR 0023): Unity's Surface Cache GI traces the light that
    /// does not come straight from the sun — sky light through openings, the sun's bounce in the colour of what it hits,
    /// the glow of blocks — and the block shader takes it in place of its flat fills (<c>IndirectLight.hlsl</c>).
    /// <para>One of the "Details (High)" extras (<see cref="HighDetails.IndirectLighting"/>), and the only one that needs
    /// compute shaders: it exists only in a build that carries the technique (the Windows player, see
    /// <c>IndirectLightBuild</c> in the editor scripts) and on a graphics card that can run it. Everywhere else, and with
    /// the player's switch off, nothing here does anything and the picture is the classic one.</para>
    /// <para>How it sits in the game: a second High renderer carries Unity's renderer feature, and only the gameplay
    /// camera selects it (<see cref="RendererFor"/>) — every camera on that renderer would get a light cache of its own.
    /// The rays' scene is the block world near the camera plus the sun (<c>IndirectLight.RayScene.cs</c>).</para>
    /// </summary>
    public sealed partial class IndirectLight : MonoBehaviour
    {
        /// <summary>The share of the baked block light that stays while the traced light is on: glowing blocks light
        /// their surroundings through the rays then, and both at full strength would light a lava cave twice.</summary>
        private const float BakedBlockLightShare = 0.35f;

        /// <summary>Unity's light volume around the camera (m, a cube) and its cascades.</summary>
        private const float VolumeSize = 128f;
        private const int VolumeCascades = 4;

        /// <summary>Unity's renderer feature, found by name: the type exists only where Unity supports the technique.</summary>
        private const string FeatureTypeName = "SurfaceCacheGIRendererFeature";

        /// <summary>Frames without a lit gameplay frame after which Unity's light is torn down. Unity's own limit is
        /// 64: in a player its scene tracking (<c>ObjectDispatcher</c>) switches itself off when nobody asks it for
        /// changes for more than 64 frames (6000.7.0f1 lifts that limit in the Editor only), and the next frame that
        /// uses the light then throws in <c>SurfaceCacheWorldAdapter.UpdateMeshRenderers</c> — every frame, so nothing
        /// is drawn any more. The renderer feature builds its resources when the pipeline starts, long before the
        /// gameplay camera exists, so in the game that limit is always hit. The light's resources therefore never sit
        /// idle here: they are released while the gameplay camera does not use them and rebuilt, with fresh tracking,
        /// in the first frame that does.</summary>
        private const int IdleFrames = 32;

        private static readonly int GlobalId = Shader.PropertyToID("_Sc_IndirectLight");
        private static readonly int WorldLightId = Shader.PropertyToID("_Sc_Light");

        private static ScriptableRendererFeature _feature;
        private static int _rendererIndex = -1;
        private static bool _lookedUp, _shipped, _parked, _gameplayLit;
        private static int _lastLitFrame = -1;
        private static float _openDay; // IndirectLightRules.OpenDay of the last frame that changed it
        private static Light _sun;

        /// <summary>This build carries the technique and this graphics card can run it.</summary>
        public static bool Supported => HighDetails.DesktopClass && SystemInfo.supportsComputeShaders && Shipped;

        /// <summary>On right now: the High preset on a desktop client, the player's switch on, supported.</summary>
        public static bool Active { get; private set; }

        /// <summary>The build carries Unity's renderer feature, switched on (the build decides that per target).</summary>
        private static bool Shipped
        {
            get
            {
                LookUp();
                return _shipped;
            }
        }

        private static void LookUp()
        {
            if (_lookedUp || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
            {
                return; // no pipeline yet: the next caller asks again
            }

            _lookedUp = true;
            var renderers = urp.rendererDataList;
            for (int r = 0; r < renderers.Length && _feature == null; r++)
            {
                if (renderers[r] == null)
                {
                    continue;
                }

                foreach (var feature in renderers[r].rendererFeatures)
                {
                    if (feature != null && feature.GetType().Name == FeatureTypeName)
                    {
                        _feature = feature;
                        _rendererIndex = r;
                        _shipped = feature.isActive;
                        break;
                    }
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void GuardLight()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        /// <summary>Releases the light's resources and keeps Unity from building them again until a frame needs them.</summary>
        private static void Park()
        {
            _feature.SetActive(false);
            _feature.Dispose();
            _parked = true;
        }

        /// <summary>Runs before a camera's passes are set up. The gameplay camera on the lit renderer gets the light
        /// switched on — rebuilt first when it sat idle; every other camera only notices when the light went unused
        /// (the very first camera of a session parks it: the menu comes long before a world).</summary>
        private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Shipped)
            {
                return;
            }

            // Active as well: a caller that switches the light off without moving the camera to its classic renderer
            // must not leave Unity's light running unseen.
            var cd = ClientSettings.ActiveCameraData;
            bool lit = Active && _gameplayLit && cd != null && camera != null && camera.gameObject == cd.gameObject;
            int frame = Time.frameCount;
            int idle = _lastLitFrame < 0 ? int.MaxValue : frame - _lastLitFrame;
            if (!lit)
            {
                if (!_parked && idle > IdleFrames)
                {
                    Park();
                }

                return;
            }

            if (_parked || idle > IdleFrames)
            {
                _feature.Dispose(); // drops whatever sat idle; Unity builds it anew in this frame's setup
                _feature.SetActive(true);
                _parked = false;
            }

            _lastLitFrame = frame;
            LendShadeHue();
        }

        /// <summary>Takes the switch from <see cref="HighDetails.Configure"/>. The camera's renderer follows in
        /// <see cref="ClientSettings.ApplyCameraLook()"/>, the chunk meshes through the look's mesh key
        /// (<see cref="MeshKey"/>): every loaded chunk is meshed again in the layout the new state needs.</summary>
        public static void Configure(bool on)
        {
            bool active = on && Supported;
            PublishShares(active);
            if (active == Active)
            {
                return;
            }

            Active = active;
            if (!active)
            {
                LeaveRayScene();
            }
        }

        /// <summary>#4371: z and w are the shade's shares (<see cref="IndirectLightRules"/>) — the flat fills that stay, the edge
        /// shade spared.</summary>
        private static void PublishShares(bool active)
        {
            Shader.SetGlobalVector(GlobalId, active
                ? new Vector4(1f, BakedBlockLightShare, IndirectLightRules.FillShare(_openDay), IndirectLightRules.EdgeShadeSpare)
                : Vector4.zero);
            PublishLook(active);
        }

        /// <summary>Tells the shade how much of an open day it lies in (<see cref="IndirectLightRules.OpenDay"/>), every frame
        /// from <see cref="Sky"/>. Unity's own light keeps its strength: more of it would lift the sunlit tops as much as the
        /// shade, and caves with them.</summary>
        internal static void SetOpenDay(float openDay)
        {
            if (Mathf.Abs(openDay - _openDay) < 0.004f && (openDay > 0f || _openDay <= 0f))
            {
                return;
            }

            _openDay = openDay;
            if (Active)
            {
                PublishShares(true);
            }
        }

        /// <summary>Part of the key the loaded chunks were meshed with (<c>GameBootstrap.LookTier.cs</c>): a chunk
        /// mesh for the rays is laid out differently from a classic one.</summary>
        public static int MeshKey => Active ? 1 : 0;

        /// <summary>The renderer a camera gets: the gameplay camera on the High preset moves to the renderer with
        /// Unity's light while it is on; every other camera (previews, menus, probes, the clip recorder) keeps its own.</summary>
        public static int RendererFor(UniversalAdditionalCameraData cd, int presetRenderer)
        {
            bool gameplay = cd != null && cd == ClientSettings.ActiveCameraData;
            bool lit = Active && gameplay && presetRenderer == 0;
            if (gameplay)
            {
                _gameplayLit = lit;
            }

            return lit ? _rendererIndex : presetRenderer;
        }

        /// <summary>The settings of Unity's light, as a part of the scene's post-processing profile. A camera without
        /// the lit renderer ignores them.</summary>
        public static void AddVolume(VolumeProfile profile)
        {
            if (!Supported)
            {
                return;
            }

            var light = profile.Add<SurfaceCacheGIVolumeOverride>(true);
            light.ApplyPreset(SurfaceCacheGIVolumeOverride.PresetQuality.High);
            light.enabled.Override(true);
            light.volumeSize.Override(VolumeSize);
            light.volumeCascadeCount.Override(VolumeCascades);
            RenderingLayerMask rays = RayLayer;
            light.lightTransportRenderingLayerMask.Override(rays);
        }

        /// <summary>Unity's light takes its sun from the render settings, and a light by its rendering layer.</summary>
        public static void RegisterSun(Light sun)
        {
            if (!Supported || sun == null)
            {
                return;
            }

            _sun = sun;
            RenderSettings.sun = sun;
            sun.renderingLayerMask |= (int)RayLayer;
        }

        /// <summary>Called once the chunk materials exist: tells the rays which block faces glow, marks the materials
        /// and starts the per-frame upkeep.</summary>
        public static void Attach(GameObject host, GameContent content, BlockTextureAtlas atlas, Material opaque, Material paint)
        {
            if (!Supported || host == null || opaque == null || host.GetComponent<IndirectLight>() != null)
            {
                return;
            }

            PublishGlow(content, atlas);
            MakeGlowMaterial(opaque);
            // Only the glowing parts' twin emits into the rays. The paint atlas has its own slots; the glow table is
            // the block atlas'.
            opaque.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (paint != null)
            {
                paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            host.AddComponent<IndirectLight>();
        }

        private void OnDestroy() => PublishShares(false);

        private void Update()
        {
            if (!Active)
            {
                if (Chunks.Count > 0)
                {
                    SweepNear(); // switched off: the chunks leave the list as they are meshed the classic way again
                }

                return;
            }

            MatchSun();
            SweepNear();
            SyncGlowMaterial();
            KeepLook();
        }

        /// <summary>The sun lamp as Unity's light may read it. The game keeps the lamp shining all night on a full
        /// circle (<c>Sky.cs</c>: a third of noon, in the star's colour) and darkens the night in the block shader by
        /// the world light instead. Unity's light would take the lamp at its word: a sun that shines up from under the
        /// ground (the rays only know the loaded chunks, no planet stands in the way). So a sun below the horizon
        /// bounces nothing, and above it the bounce follows the level the block shader gives the sun.</summary>
        private static void MatchSun()
        {
            if (_sun == null)
            {
                return;
            }

            float height = -_sun.transform.forward.y; // the direction TO the sun
            float above = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.08f, height));
            float lamp = Luma(_sun.color.linear) * _sun.intensity;
            float world = Luma(Shader.GetGlobalColor(WorldLightId));
            float bounce = above * (lamp > 1e-4f ? Mathf.Clamp(world / lamp, 0f, 2f) : 0f);
            if (Mathf.Abs(_sun.bounceIntensity - bounce) > 0.004f)
            {
                _sun.bounceIntensity = bounce; // only on a real change: every write makes Unity's light update the lamp
            }
        }

        private static float Luma(Color c) => (0.2126f * c.r) + (0.7152f * c.g) + (0.0722f * c.b);
    }
}
