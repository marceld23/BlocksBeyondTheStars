// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Holographic visor HUD (item 9). The diegetic HUD canvases are rendered through a dedicated UI
    /// camera into a render texture; a fullscreen <c>BlocksBeyondTheStars/Visor</c> pass then composites that over
    /// the post-processed world with barrel curvature, chromatic fringing, scanlines, a fresnel rim glow,
    /// glow and a faint reflection — so the HUD reads as projected onto the inside of the suit visor.
    /// GATED by cost: the RT camera + composite only run when the visor effect is enabled AND the preset is
    /// Medium+ — a second full-screen camera into a screen-sized RT every frame is constant fill-rate the
    /// weak presets (and WebGL's Low first-run default) cannot afford. Below that (or if the layer/shader is
    /// unavailable) the HUD stays a normal screen-space overlay (<see cref="UiKit.HudCamera"/> stays null),
    /// so it is never lost; the pause-menu toggles engage/tear the pipeline down live.
    /// </summary>
    public sealed class VisorHud : MonoBehaviour
    {
        public Camera MainCamera;

        /// <summary>Client settings — read live so the "visor effect" toggle takes effect immediately.</summary>
        public ClientSettings Settings;

        /// <summary>Free layer the diegetic HUD renders on (matches the "VisorHud" entry in TagManager, but
        /// used by index so it works even when a batch build hasn't baked the layer name).</summary>
        private const int HudLayerIndex = 8;

        private Camera _hudCam;
        private RenderTexture _rt;
        private RTHandle _rtHandle; // the HUD RT wrapped for the render graph (glow chain input)
        private float _glitch;      // damage glitch envelope, 0..1, decays every frame

        /// <summary>The live visor (null while no world is up) — for <see cref="Kick"/>.</summary>
        private static VisorHud _live;

        /// <summary>Damage feedback: the HUD hologram glitches for a moment (row jitter + chroma burst),
        /// strength 0..1. No-op on the flat path / reduced effects.</summary>
        public static void Kick(float amount)
        {
            if (_live != null && !UiKit.ReducedMotion)
            {
                _live._glitch = Mathf.Max(_live._glitch, Mathf.Clamp01(amount));
            }
        }
        private VisorComposite _composite;     // Built-in RP path (OnRenderImage)
        private VisorUrpCompositor _urp;       // URP path (render-graph blit after post)
        private float _urpTime;
        private int _w, _h;
        private Vector3 _lastEuler;
        private Vector2 _parallax;
        private bool _active;
        private float _intensity = 0.6f; // subtler visor effect by default (was 1.0 — user: "nicht ganz so stark")

        /// <summary>Always-on, just gentler under the reduced-effects / low-end preset.</summary>
        public void ApplyPreset(QualityPreset preset, bool reducedEffects)
        {
            // Much subtler by default: the visor composite only began rendering once Phase 0 forced an
            // intermediate colour target, and at the old 0.6 it washed the whole frame out. Keep it a faint
            // stylistic touch so the world stays crisp and readable.
            _intensity = reducedEffects ? 0.12f : 0.22f;
            if (_composite != null)
            {
                _composite.Intensity = _intensity;
            }
        }

        private int _layer = -1;
        private Shader _shader;

        /// <summary>The RT pipeline only earns its constant fill-rate cost when the player wants the visor
        /// look AND the preset can afford it. Off (or on Potato/Low) the flat overlay path serves the HUD.</summary>
        private bool PipelineWanted()
            => Settings == null || (Settings.VisorEffects && Settings.Preset >= QualityPreset.Medium);

        private void Start()
        {
            if (MainCamera == null)
            {
                enabled = false;
                return;
            }

            // Prefer the named layer (nice in the Editor) but fall back to a fixed free index: a batch build
            // doesn't always bake a freshly-added layer NAME, yet the index works the same for cull masks.
            _layer = LayerMask.NameToLayer("VisorHud");
            if (_layer < 0)
            {
                _layer = HudLayerIndex;
            }

            _shader = Shader.Find("BlocksBeyondTheStars/Visor");
            if (_shader == null)
            {
                Debug.LogWarning("[VisorHud] disabled — BlocksBeyondTheStars/Visor shader not found; flat HUD fallback.");
                enabled = false;
                return;
            }

            _live = this;

            if (PipelineWanted())
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                EngagePipeline();
                LaunchTiming.Note("visor", watch.Elapsed.TotalMilliseconds); // #3261: its render targets, in [LaunchTiming]
            }
        }

        /// <summary>Builds the RT + HUD camera + composite. Safe to call again after
        /// <see cref="DisengagePipeline"/> (the pause-menu preset/visor toggles flip it live).</summary>
        private void EngagePipeline()
        {
            UiKit.HudLayer = _layer;
            CreateRt();

            var camGo = new GameObject("HUD Camera");
            camGo.transform.SetParent(transform, false);
            _hudCam = camGo.AddComponent<Camera>();
            _hudCam.clearFlags = CameraClearFlags.SolidColor;
            _hudCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // transparent: only the HUD ends up in the RT
            _hudCam.cullingMask = 1 << _layer;
            _hudCam.nearClipPlane = 0.1f;
            _hudCam.farClipPlane = 100f;
            _hudCam.depth = MainCamera.depth - 1; // render the HUD RT before the main camera composites it
            _hudCam.allowHDR = false;
            _hudCam.allowMSAA = false;
            _hudCam.useOcclusionCulling = false;
            _hudCam.targetTexture = _rt;

            // Keep the diegetic HUD out of the main camera's image so only the visor pass shows it.
            MainCamera.cullingMask &= ~(1 << _layer);

            if (GraphicsSettings.currentRenderPipeline != null)
            {
                // URP: composite via a render-graph blit pass after post (OnRenderImage never runs under URP).
                _urp = new VisorUrpCompositor(MainCamera, _shader);
                ForgetUrpConstants(); // #4461: a fresh compositor has a fresh material with none of them set
                _urp.SetHud(_rtHandle);
                VisorUrpCompositor.KeepPlain(_hudCam);
                CreateOrientationMarker();
            }
            else
            {
                _composite = MainCamera.gameObject.AddComponent<VisorComposite>();
                _composite.VisorShader = _shader;
                _composite.Hud = _rt;
                _composite.Intensity = _intensity;
                _composite.Effects = Settings == null || Settings.VisorEffects;
            }

            UiKit.HudCamera = _hudCam; // diegetic canvases created from here on target this camera
            UiKit.RetargetDiegeticCanvases(); // canvases built while the pipeline was down move onto it
            _lastEuler = MainCamera.transform.eulerAngles;
            _active = true;
            Debug.Log($"[VisorHud] engaged — holographic HUD on layer {_layer}, RT {_w}x{_h}, pipeline: "
                      + (GraphicsSettings.currentRenderPipeline != null ? "URP (render graph)" : "Built-in (OnRenderImage)") + ".");
        }

        /// <summary>Tears the RT pipeline down and returns every diegetic canvas to the flat screen-space
        /// overlay path — the HUD itself never disappears, only the visor stylisation does.</summary>
        private void DisengagePipeline()
        {
            _active = false;
            if (UiKit.HudCamera == _hudCam)
            {
                UiKit.HudCamera = null;
            }

            if (MainCamera != null)
            {
                MainCamera.cullingMask |= 1 << _layer; // restore (the layer only ever holds HUD canvases)
            }

            if (_composite != null)
            {
                Destroy(_composite);
                _composite = null;
            }

            _urp?.Dispose();
            _urp = null;
            ReleaseRtHandle();
            DestroyOrientationMarker();

            if (_hudCam != null)
            {
                Destroy(_hudCam.gameObject);
                _hudCam = null;
            }

            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }

            UiKit.RetargetDiegeticCanvases(); // existing canvases fall back to the plain overlay
        }

        private void CreateRt()
        {
            _w = Mathf.Max(2, Screen.width);
            _h = Mathf.Max(2, Screen.height);
            // The depth buffer depends on the build type (#4395); nothing reads it either way, the visor
            // compositor samples color only.
            // - Editor and development builds: none. There the render graph runs its validity checks
            //   (UNITY_ENABLE_CHECKS), and VisorUrpCompositor imports this texture color-only, so a texture
            //   that also has a depth-stencil format throws "Invalid imported texture. Both a color and a
            //   depthStencil format are provided" (on every platform; first seen on Metal). The price is
            //   URP's per-frame warning "the output Render Texture must have a depth buffer" for the HUD
            //   camera, harmless: CreateBackbufferInfo substitutes the default depth-stencil format.
            // - Player builds: 24 bits. They compile without the checks, so the import is fine, and URP's
            //   render graph wants a depth buffer on a camera's target texture — without one it would log
            //   that warning every frame for every player. Built-in is happy without one.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            const int UrpDepth = 0;
#else
            const int UrpDepth = 24;
#endif
            int depth = GraphicsSettings.currentRenderPipeline != null ? UrpDepth : 0;
            _rt = new RenderTexture(_w, _h, depth, RenderTextureFormat.ARGB32)
            {
                name = "VisorHudRT",
                wrapMode = TextureWrapMode.Clamp,   // curvature samples just past the edge → transparent
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1,
            };
            _rt.Create();
            ReleaseRtHandle();
            _rtHandle = RTHandles.Alloc(_rt);
        }

        private void ReleaseRtHandle()
        {
            if (_rtHandle != null)
            {
                RTHandles.Release(_rtHandle);
                _rtHandle = null;
            }
        }

        private void LateUpdate()
        {
            // Live gate: the player can flip VisorEffects or change the preset in the pause menu at any
            // time — engage or tear down the RT pipeline on the spot (canvases are re-targeted either way).
            bool want = PipelineWanted();
            if (want != _active)
            {
                if (want)
                {
                    EngagePipeline();
                }
                else
                {
                    DisengagePipeline();
                }
            }

            if (!_active)
            {
                return;
            }

            CheckOrientation();

            // Live "visor effect" toggle: read each frame so flipping it in Settings applies at once.
            if (_composite != null && Settings != null)
            {
                _composite.Effects = Settings.VisorEffects;
            }

            // Resolution change → rebuild the RT and re-target.
            if (Screen.width != _w || Screen.height != _h)
            {
                if (_hudCam != null)
                {
                    _hudCam.targetTexture = null;
                }

                if (_rt != null)
                {
                    _rt.Release();
                    Destroy(_rt);
                }

                CreateRt();
                if (_hudCam != null)
                {
                    _hudCam.targetTexture = _rt;
                }

                _urp?.SetHud(_rtHandle);

                if (_composite != null)
                {
                    _composite.Hud = _rt;
                }
            }

            // Parallax: the projection lags head turns slightly, then eases back to centre.
            var euler = MainCamera.transform.eulerAngles;
            float dyaw = Mathf.DeltaAngle(_lastEuler.y, euler.y);
            float dpitch = Mathf.DeltaAngle(_lastEuler.x, euler.x);
            _lastEuler = euler;
            var target = new Vector2(Mathf.Clamp(dyaw, -8f, 8f) * 0.0016f, Mathf.Clamp(-dpitch, -8f, 8f) * 0.0016f);
            _parallax = Vector2.Lerp(_parallax, target, 0.25f) * 0.85f;
            if (_composite != null)
            {
                _composite.Parallax = _parallax;
            }

            // URP path: drive the visor material here each frame (the Built-in path does this in
            // VisorComposite.OnRenderImage). Same subtle defaults + the same flat-HUD "effects off" branch.
            if (_urp?.Material is { } m)
            {
                _urpTime += Time.deltaTime;
                bool fx = Settings == null || Settings.VisorEffects;

                // #1516: only the live values go every frame; the constants (and the rarely changing aspect,
                // scan count and HUD texture) are written when they actually change — ids resolved once.
                if (!ReferenceEquals(_urpLastRt, _rt))
                {
                    _urpLastRt = _rt;
                    m.SetTexture(HudTexId, _rt);
                }

                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.78f;
                if (aspect != _urpLastAspect)
                {
                    _urpLastAspect = aspect;
                    m.SetFloat(AspectId, aspect);
                }

                if (_h != _urpLastH)
                {
                    _urpLastH = _h;
                    m.SetFloat(ScanCountId, Mathf.Max(120f, _h * 0.5f));
                }

                int fxState = fx ? 1 : 0;
                if (fxState != _urpLastFx)
                {
                    _urpLastFx = fxState;
                    m.SetFloat(HudOpacityId, 0.97f);
                    m.SetColor(RimColorId, ShaderColor.Srgb(new Color(0.4f, 0.85f, 1f, 1f)));
                    m.SetFloat(CurvatureId, fx ? 0.012f : 0f);   // gentle bow (was 0.045 — warped/softened the HUD)
                    m.SetFloat(ChromaId, fx ? 0.0015f : 0f);     // whisper of fringe (was 0.005)
                    m.SetFloat(GlowId, fx ? 0.55f : 0f);         // blurred hologram glow (quarter-res chain)
                    m.SetFloat(GlowThresholdId, 0.28f);          // only the bright cyan/white HUD pixels bloom
                    m.SetFloat(ReflectId, fx ? 0.02f : 0f);      // barely-there world reflection (was 0.08 — ghosted the frame)
                    m.SetFloat(RimIntensityId, fx ? 0.05f : 0f); // faint edge glow (was 0.10)
                }

                m.SetFloat(VisorTimeId, _urpTime);
                m.SetFloat(IntensityId, fx ? _intensity : 0f);
                _glitch = Mathf.Max(0f, _glitch - Time.deltaTime * 2.8f);
                m.SetFloat(GlitchId, fx ? _glitch * _glitch : 0f); // squared: a sharp hit that fades fast
                m.SetVector(ParallaxId, fx ? new Vector4(_parallax.x, _parallax.y, 0f, 0f) : Vector4.zero);
            }
        }

        private static readonly int HudTexId = Shader.PropertyToID("_HudTex");
        private static readonly int VisorTimeId = Shader.PropertyToID("_VisorTime");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int HudOpacityId = Shader.PropertyToID("_HudOpacity");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int ScanCountId = Shader.PropertyToID("_ScanCount");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int CurvatureId = Shader.PropertyToID("_Curvature");
        private static readonly int ChromaId = Shader.PropertyToID("_Chroma");
        private static readonly int ParallaxId = Shader.PropertyToID("_Parallax");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int GlowThresholdId = Shader.PropertyToID("_GlowThreshold");
        private static readonly int GlitchId = Shader.PropertyToID("_Glitch");
        private static readonly int ReflectId = Shader.PropertyToID("_Reflect");
        private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");
        private RenderTexture _urpLastRt;
        private float _urpLastAspect = -1f;
        private int _urpLastH = -1;
        private int _urpLastFx = -1;

        /// <summary>#4461: clears the write-once caches of the URP material's constants. Every
        /// <see cref="EngagePipeline"/> builds a new <see cref="VisorUrpCompositor"/> with a NEW material, so the
        /// caches must start over, or LateUpdate skips writing them. <c>_HudOpacity</c> is not a declared shader
        /// property, so on a new material it is 0, and the visor composite then blends the HUD with weight 0:
        /// every HUD element was gone after the preset went to Potato/Low and back, or the visor effect was
        /// switched off and on again.</summary>
        private void ForgetUrpConstants()
        {
            _urpLastRt = null;
            _urpLastAspect = -1f;
            _urpLastH = -1;
            _urpLastFx = -1;
        }

        private void OnDestroy()
        {
            if (_live == this)
            {
                _live = null;
            }

            if (UiKit.HudCamera == _hudCam)
            {
                UiKit.HudCamera = null;
            }

            if (_composite != null)
            {
                Destroy(_composite);
                _composite = null;
            }

            _urp?.Dispose();
            _urp = null;
            ReleaseRtHandle();
            DestroyOrientationMarker();

            if (_rt != null)
            {
                _rt.Release();
                Destroy(_rt);
                _rt = null;
            }
        }

        // --- HUD texture orientation (#2843, after #2512) --------------------------------------------------------

        /// <summary>Side of the orientation marker in HUD texture pixels — must match <c>HUD_MARKER_PX</c> in
        /// <c>Visor.shader</c>.</summary>
        private const int MarkerPx = 4;

        /// <summary>How often the diagnostic readback looks at the marker (seconds).</summary>
        private const float OrientationCheckSeconds = 5f;

        private GameObject _marker;
        private float _orientationCheckAt;
        private bool _orientationPending;

        /// <summary>Which way the HUD texture lay at the last check: <c>normal</c>, <c>flipped</c> (the composite turns
        /// it back), <c>nomarker</c>, <c>unknown</c> (no async readback on this API, e.g. WebGL 2) or <c>off</c> (no visor
        /// pipeline). Read into the F1 report's graphics node.</summary>
        public static string HudOrientation { get; private set; } = "off";

        /// <summary>The orientation marker: a <see cref="MarkerPx"/>-pixel opaque magenta square in the HUD texture's
        /// top-left corner, drawn by the HUD camera like every HUD canvas, so it lies however the HUD lies. In the browser
        /// (WebGPU) the HUD texture sometimes came out the other way up than the camera colour the composite reads, and
        /// the whole HUD showed mirrored vertically. Pass 4 of <c>Visor.shader</c> reads both left corners into a one-pixel
        /// verdict, the composite turns a flipped HUD the right way up by it and masks the marker out. No canvas scaler: one
        /// canvas unit is one texture pixel.</summary>
        private void CreateOrientationMarker()
        {
            DestroyOrientationMarker();
            var go = new GameObject("HudOrientationMarker") { layer = _layer };
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _hudCam;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = short.MaxValue; // above every HUD canvas, so nothing covers it
            canvas.pixelPerfect = true;

            var mark = new GameObject("Mark", typeof(RectTransform)) { layer = _layer };
            mark.transform.SetParent(go.transform, false);
            var image = mark.AddComponent<RawImage>();
            image.texture = Texture2D.whiteTexture;
            image.color = Color.magenta;
            image.raycastTarget = false;
            var rect = (RectTransform)mark.transform;
            // Top-left, where the composite expects it. The dev check puts it bottom-left instead — exactly what a flipped
            // HUD texture looks like to the composite, which then has to turn the whole HUD upside down.
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, FlipCheck ? 0f : 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(MarkerPx, MarkerPx);

            _marker = go;
            _orientationCheckAt = Time.unscaledTime + 1f; // give the HUD camera a frame or two first
            HudOrientation = "unknown";
        }

        private void DestroyOrientationMarker()
        {
            if (_marker != null)
            {
                Destroy(_marker);
                _marker = null;
            }

            _orientationPending = false;
            HudOrientation = "off";
        }

        /// <summary>The diagnostic half: every few seconds the one-pixel verdict the composite turns the HUD by
        /// (<see cref="VisorUrpCompositor.OrientationProbe"/>: flipped, marker at the top, marker at the bottom) is read
        /// back asynchronously and recorded, and logged when it changes. The correction itself never waits for this — the
        /// composite samples that pixel on the GPU every frame. A single pixel has no row order: reading back the HUD
        /// texture itself was tried first and gave contradicting answers in the browser, because which way a readback's
        /// rows run is not the same on every API.</summary>
        private void CheckOrientation()
        {
            if (_marker == null || _urp == null || _orientationPending || Time.unscaledTime < _orientationCheckAt)
            {
                return;
            }

            _orientationCheckAt = Time.unscaledTime + OrientationCheckSeconds;
            var probe = _urp.OrientationProbe;
            if (!SystemInfo.supportsAsyncGPUReadback || probe == null)
            {
                SetOrientation("unknown");
                return;
            }

            var urp = _urp;
            _orientationPending = true;
            AsyncGPUReadback.Request(probe, 0, TextureFormat.RGBA32, request =>
            {
                _orientationPending = false;
                if (request.hasError || urp != _urp || _marker == null)
                {
                    return; // the pipeline went down or was rebuilt meanwhile — the next check runs fresh
                }

                var d = request.GetData<byte>();
                if (d.Length < 4)
                {
                    return;
                }

                bool top = d[1] > 127, bottom = d[2] > 127;
                SetOrientation(top && !bottom ? "normal" : bottom && !top ? "flipped" : "nomarker", d[0]);
            });
        }

        private static void SetOrientation(string state, int turned = -1)
        {
            if (state == HudOrientation)
            {
                return;
            }

            HudOrientation = state;
            Debug.Log($"[VisorHud] HUD texture orientation: {state}"
                      + (turned < 0 ? "." : turned > 127 ? " — the composite turns it the right way up." : " — the composite leaves it as it is."));
        }

        private static bool? _flipCheck;

        /// <summary>Dev switch <c>-hudFlipCheck</c> (command line) / <c>?bbsHudFlipCheck=1</c> (browser): the orientation
        /// marker goes into the bottom-left corner instead, so the correction decides the wrong way round — whichever way
        /// the texture really lies, the HUD must then show upside down. That proves the decision reaches the screen. In
        /// the browser check of 2026-10-20 the real texture lay flipped (the diagnostic said "flipped", the HUD stood
        /// upright), and the check showed exactly the reported fault. (Simulations that turned the texture itself did not
        /// work in the browser: a flipped camera projection culled the HUD, a flipped render-graph copy came out unflipped,
        /// and material switches set once never reached the shader.)</summary>
        private static bool FlipCheck
        {
            get
            {
                if (_flipCheck == null)
                {
                    bool on = false;
                    try
                    {
                        foreach (string arg in Environment.GetCommandLineArgs())
                        {
                            on |= string.Equals(arg, "-hudFlipCheck", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                    catch (Exception)
                    {
                        // no command line in this host
                    }

                    string url = Application.absoluteURL ?? string.Empty;
                    on |= url.IndexOf("bbsHudFlipCheck=1", StringComparison.OrdinalIgnoreCase) >= 0;
                    _flipCheck = on;
                    if (on)
                    {
                        Debug.Log("[VisorHud] -hudFlipCheck: the orientation marker sits bottom-left — the correction decides the wrong way round, so the HUD must show upside down.");
                    }
                }

                return _flipCheck.Value;
            }
        }
    }

    /// <summary>
    /// Keeps a diegetic HUD canvas (and every child, including dynamically added ones) on the visor HUD
    /// layer, so the HUD camera renders them and the main camera doesn't. Re-applies only when the
    /// hierarchy changes (cheap), covering toasts/hotbar/etc. that appear after the canvas is built.
    /// </summary>
    public sealed class HudLayerEnforcer : MonoBehaviour
    {
        public int Layer;
        private int _count = -1;

        private void LateUpdate()
        {
            int c = transform.hierarchyCount;
            if (c == _count)
            {
                return;
            }

            _count = c;
            SetLayerRecursive(transform, Layer);
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i), layer);
            }
        }
    }

    /// <summary>
    /// Fullscreen composite (after the camera's post-processing): overlays the separately
    /// rendered HUD render texture onto the post-processed world through the <c>BlocksBeyondTheStars/Visor</c>
    /// shader. Falls back to a straight copy if the material/RT is missing. Built-in-RP path (the project runs
    /// URP, where <see cref="VisorUrpCompositor"/> does this instead) — kept as a fallback.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class VisorComposite : MonoBehaviour
    {
        public Shader VisorShader;
        public RenderTexture Hud;
        public float Intensity = 1f;
        public Vector2 Parallax;

        /// <summary>When false the HUD composites cleanly with NO stylisation (no curvature/chroma/scanlines/
        /// glow) — a flat, maximally-readable overlay (the player's "visor effect off" setting).</summary>
        public bool Effects = true;

        private Material _mat;
        private float _time;

        private void Update() => _time += Time.deltaTime;

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            // Build the material lazily: OnEnable runs synchronously inside AddComponent (before VisorShader is
            // assigned), so create it here once the shader is available — otherwise the HUD would never composite.
            if (_mat == null && VisorShader != null)
            {
                _mat = new Material(VisorShader) { hideFlags = HideFlags.HideAndDontSave };
            }

            if (_mat == null || Hud == null)
            {
                Graphics.Blit(src, dst);
                return;
            }

            _mat.SetTexture("_HudTex", Hud);
            _mat.SetFloat("_VisorTime", _time);
            _mat.SetFloat("_Aspect", src.height > 0 ? (float)src.width / src.height : 1.78f);
            _mat.SetFloat("_HudOpacity", 0.97f);
            _mat.SetColor("_RimColor", ShaderColor.Srgb(new Color(0.4f, 0.85f, 1f, 1f)));
            _mat.SetFloat("_ScanCount", Mathf.Max(120f, Hud.height * 0.5f));

            if (Effects)
            {
                // Stylised — but kept very subtle so the world stays crisp/readable (user: visor was far too strong).
                _mat.SetFloat("_Intensity", Intensity);
                _mat.SetFloat("_Curvature", 0.012f);  // gentle bow (was 0.045)
                _mat.SetFloat("_Chroma", 0.0015f);    // whisper of fringe (was 0.005)
                _mat.SetVector("_Parallax", new Vector4(Parallax.x, Parallax.y, 0f, 0f));
                _mat.SetFloat("_Glow", 0.35f);        // softer hologram glow (was 0.6)
                _mat.SetFloat("_Reflect", 0.02f);     // barely-there reflection (was 0.08)
                _mat.SetFloat("_RimIntensity", 0.05f); // faint edge glow (was 0.10)
            }
            else
            {
                // Off — a clean, flat HUD overlay: no warp, no fringe, no scanlines/glow/rim/reflection.
                _mat.SetFloat("_Intensity", 0f);
                _mat.SetFloat("_Curvature", 0f);
                _mat.SetFloat("_Chroma", 0f);
                _mat.SetVector("_Parallax", Vector4.zero);
                _mat.SetFloat("_Glow", 0f);
                _mat.SetFloat("_Reflect", 0f);
                _mat.SetFloat("_RimIntensity", 0f);
            }

            Graphics.Blit(src, dst, _mat, 0);
        }

        private void OnDisable()
        {
            if (_mat != null)
            {
                Destroy(_mat);
                _mat = null;
            }
        }
    }
}
