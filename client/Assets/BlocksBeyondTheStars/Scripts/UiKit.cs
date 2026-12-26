// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// uGUI sci-fi theme toolkit (M27 UI rework). Builds a DPI-scaled overlay canvas + an
    /// EventSystem, and provides procedural holographic panel/button sprites, a font and element
    /// helpers — all in code, no bundled assets. Colours match the deep-blue / cyan mockup.
    /// Layout helpers use top-left anchored coordinates in a 1920×1080 reference space.
    /// </summary>
    public static partial class UiKit
    {
        public static readonly Color Cyan = new Color(0.40f, 0.82f, 1.00f);
        public static readonly Color CyanDim = new Color(0.30f, 0.55f, 0.72f);
        public static readonly Color Panel = new Color(0.05f, 0.12f, 0.24f, 0.80f);
        public static readonly Color PanelFill = new Color(1f, 1f, 1f, 1f);
        public static readonly Color TextCol = new Color(0.86f, 0.93f, 1.00f);
        public static Color Ok => UiPalette.Ok;     // green — or the player's colour-vision palette (UiKit.Feel.cs)
        public static Color Warn => UiPalette.Warn; // amber — caution / developer-tool labels
        public static readonly Color TabLocked = new Color(0.30f, 0.34f, 0.42f, 0.85f); // dimmed tab whose context isn't met (stays clickable)

        /// <summary>The ONE dim level behind a menu dialog (#588). The menu stays readable as context but is
        /// clearly pushed back; every menu modal uses this instead of the seven ad-hoc values (0.55…0.92) the
        /// screens grew independently. In-game overlays and the connection-lost/maintenance takeovers keep
        /// their own, deliberately stronger, dims.</summary>
        public const float ScrimDialog = 0.78f;

        /// <summary>Resolves a locale key for shared UI that belongs to no single screen — today the gamepad
        /// on-screen keyboard (#1211), which is opened from the menu shell AND from the in-world HUD and so
        /// cannot reach either one's <c>Localizer</c>. Set once by <see cref="AppShell"/> (and again whenever
        /// the language changes); falls back to the raw key, which is what every other L() here does.</summary>
        public static System.Func<string, string> Localize;

        /// <summary>Localized text for <paramref name="key"/> — see <see cref="Localize"/>.</summary>
        public static string L(string key)
        {
            string text = Localize != null ? Localize(key) : null;
            return string.IsNullOrEmpty(text) ? key : text;
        }

        /// <summary>The in-game prompts' lookup (disconnect, maintenance, respawn, launch, vendor choice): the
        /// localized text for <paramref name="key"/>, or — while <paramref name="localizer"/> is not ready or has no
        /// entry (it echoes the key) — <paramref name="fallback"/>'s answer, which is only evaluated then.</summary>
        public static string Tr(Localizer localizer, string key, System.Func<string, string> fallback)
        {
            string s = localizer?.Get(key);
            return !string.IsNullOrEmpty(s) && s != key ? s : fallback(key);
        }

        /// <summary>True while a uGUI text field has keyboard focus — Esc/Tab hotkey handlers must then
        /// leave the keystroke to the field (unfocus/advance) instead of closing their screen (#413 N5).
        /// The gamepad on-screen keyboard counts as a focused field (#1211): it IS the player typing, and
        /// every caller of this already does the right thing with that answer.</summary>
        public static bool TextFieldFocused()
        {
            if (OnScreenKeyboardUi.IsOpen)
            {
                return true;
            }

            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
            {
                return false;
            }

            var field = selected.GetComponent<InputField>();
            return field != null && field.isFocused;
        }

        /// <summary>Hands keyboard focus back before a screen hides itself with <c>canvas.enabled = false</c> (#1804).
        /// A field left focused under a disabled canvas crashes the next caret rebuild; <see cref="InputFocusGuard"/>
        /// catches the canvas toggle on every field, this is the explicit hand-back for screens that close
        /// programmatically while the player may be typing. <paramref name="within"/> limits it to fields under that
        /// transform, so another screen's field is never touched.</summary>
        public static void ReleaseTextFieldFocus(Transform within = null)
        {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            if (selected == null || (within != null && !selected.transform.IsChildOf(within)))
            {
                return;
            }

            var field = selected.GetComponent<InputField>();
            if (field == null)
            {
                return;
            }

            var guard = selected.GetComponent<InputFocusGuard>();
            if (guard != null)
            {
                guard.Release();
                return;
            }

            if (field.isFocused)
            {
                field.DeactivateInputField();
            }

            es.SetSelectedGameObject(null);
        }

        /// <summary>#3921: lets go of whatever is selected under <paramref name="root"/> before a screen hides itself with
        /// <c>canvas.enabled = false</c>. That way of hiding leaves the screen's buttons alive, and uGUI's input module
        /// still walks a control left selected there with W/A/S/D and clicks it with Space (Submit) — the hidden Tab
        /// menu's "Pause menu" button opened while the player was playing. Another screen's selection is never touched.</summary>
        public static void DropSelectionUnder(Transform root)
        {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            if (selected != null && root != null && selected.transform.IsChildOf(root))
            {
                es.SetSelectedGameObject(null);
            }
        }

        private static Font _font;
        private static Sprite _panelSprite;
        private static Sprite _dialogSprite;
        private static Sprite _buttonSprite;
        private static Sprite _solidSprite;
        private static Sprite _spinnerSprite;
        private static Sprite _discSprite;
        private static Sprite _triangleSprite;

        /// <summary>A plain white sprite (tint via Image.color) — used for fills/bars.</summary>
        public static Sprite SolidSprite
        {
            get
            {
                if (_solidSprite == null)
                {
                    var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    var px = new Color[16];
                    for (int i = 0; i < px.Length; i++)
                    {
                        px[i] = Color.white;
                    }

                    tex.SetPixels(px);
                    tex.Apply();
                    _solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                }

                return _solidSprite;
            }
        }

        /// <summary>A white anti-aliased filled circle (tint via Image.color) — the backing disc that
        /// separates map/HUD markers from a noisy terrain texture underneath (#592). Cached.</summary>
        public static Sprite DiscSprite
        {
            get
            {
                if (_discSprite == null)
                {
                    const int n = 64;
                    var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    var px = new Color[n * n];
                    float c = (n - 1) * 0.5f, r = c - 1f;
                    for (int y = 0; y < n; y++)
                    {
                        for (int x = 0; x < n; x++)
                        {
                            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                            px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 1f)); // 1 px AA edge
                        }
                    }

                    tex.SetPixels(px);
                    tex.Apply();
                    _discSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                }

                return _discSprite;
            }
        }

        /// <summary>
        /// A filled, anti-aliased triangle pointing UP (apex at the top edge, base along the bottom) — the
        /// direction glyph for HUD markers that have to say "that way", rotated by the caller (#1682). Drawn
        /// here rather than taken from a font: the HUD's SDF atlas is built at runtime from Rajdhani, which
        /// carries no geometric shapes, so a "▲" would be a missing-glyph box on some machines. Cached.
        /// </summary>
        public static Sprite TriangleSprite
        {
            get
            {
                if (_triangleSprite == null)
                {
                    const int n = 64;
                    var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                    var px = new Color[n * n];
                    for (int y = 0; y < n; y++)
                    {
                        // Half-width of the triangle at this row: full at the base (y = 0), zero at the apex.
                        float t = y / (float)(n - 1);
                        float half = (1f - t) * (n * 0.5f);
                        for (int x = 0; x < n; x++)
                        {
                            float d = half - Mathf.Abs(x - (n - 1) * 0.5f); // >0 inside, in pixels
                            px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(d)); // 1 px AA edge
                        }
                    }

                    tex.SetPixels(px);
                    tex.Apply();
                    _triangleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                }

                return _triangleSprite;
            }
        }

        public static Font Font =>
            _font != null ? _font
            : _font = (Resources.Load<Font>("fonts/Rajdhani-Medium") // bundled sci-fi UI font (OFL, full DE glyphs)
                       ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                       ?? Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Arial", "Liberation Sans" }, 16));

        public static Sprite PanelSprite => _panelSprite != null ? _panelSprite : _panelSprite = RoundedSprite(18, 3);
        public static Sprite ButtonSprite => _buttonSprite != null ? _buttonSprite : _buttonSprite = RoundedSprite(14, 2);

        /// <summary>The OPAQUE panel sprite used by modal dialogs — same rounded shape and cyan edge as
        /// <see cref="PanelSprite"/>, but a fully opaque fill. <see cref="PanelSprite"/> bakes alpha 0.82
        /// into its texture and uGUI multiplies sprite alpha by <c>Image.color</c> alpha, so a panel drawn
        /// with it can NEVER be made opaque by passing a more opaque tint — the reason dialogs kept
        /// shimmering the animated menu background through their text (#588). The fill matches what the
        /// old three-layer dialog stack composited to, so existing dialogs keep their look.</summary>
        public static Sprite DialogSprite => _dialogSprite != null ? _dialogSprite : _dialogSprite = RoundedSprite(18, 3, new Color(0.002f, 0.008f, 0.031f, 1f));
        public static Sprite SpinnerSprite => _spinnerSprite != null ? _spinnerSprite : _spinnerSprite = SpinnerRingSprite();

        /// <summary>Set from <see cref="ClientSettings.Apply"/>: reduced-effects users keep instant panel snaps.</summary>
        public static bool ReducedMotion;

        /// <summary>
        /// The HUD's boot-up feel for a whole shell screen (main menu, settings, save select, …): the screen
        /// fades in as a whole, every top-level element rises and fades up in build order with a short stagger
        /// (the systems coming online one after another), and every holo frame under the root wipes on
        /// left→right (<see cref="UiHolo.PlayReveal"/>). Call once right after the screen is built. Elements
        /// that are inactive at that moment (modal dialogs, overlays) are skipped — they get their own
        /// TransitionIn when they open. Instant under <see cref="ReducedMotion"/>.
        /// </summary>
        public static void BootScreen(GameObject canvasRoot, float stagger = 0.035f, float maxStagger = 0.45f)
        {
            if (canvasRoot == null)
            {
                return;
            }

            TransitionIn(canvasRoot);
            var root = canvasRoot.transform;
            if (ReducedMotion)
            {
                UiHolo.PlayReveal(root); // snaps every shape to fully drawn
                return;
            }

            int n = 0;
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i) as RectTransform;
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                var group = child.GetComponent<CanvasGroup>();
                if (group == null)
                {
                    group = child.gameObject.AddComponent<CanvasGroup>();
                }

                float delay = Mathf.Min(n * stagger, maxStagger);
                n++;
                group.alpha = 0f;
                UiTween.Alpha(group, 1f, 0.24f, UiTween.Ease.OutQuad, delay);
                var home = child.anchoredPosition;
                UiTween.Move(child, home + new Vector2(0f, -10f), home, 0.28f, UiTween.Ease.OutCubic, delay);
            }

            UiHolo.PlayReveal(root, 0.34f, 0.06f, 0.04f);
        }

        /// <summary>
        /// #2302: the open effect of a modal built with <see cref="AddModalOverlay"/> — the scrim fades in where it is and
        /// the dialog panel (its first child) rises into place, like the Codex and the trade dialogs. Call it once when
        /// the dialog OPENS, never from a rebuild of an open one, or every click would replay it. Instant under
        /// <see cref="ReducedMotion"/>.
        /// </summary>
        public static void OpenModal(GameObject overlay)
        {
            if (overlay == null)
            {
                return;
            }

            TransitionIn(overlay, 0f);
            if (overlay.transform.childCount > 0)
            {
                TransitionIn(overlay.transform.GetChild(0).gameObject);
            }
        }

        /// <summary>Fade+rise-in transition (~0.14 s, unscaled) on a UI root: attaches/reuses a CanvasGroup
        /// and animates alpha 0→1 plus a small upward slide. Instant under <see cref="ReducedMotion"/>.
        /// Canvas roots only fade (their RectTransform is driven by the canvas).</summary>
        public static void TransitionIn(GameObject root, float slide = 14f)
        {
            if (root == null)
            {
                return;
            }

            var group = root.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = root.AddComponent<CanvasGroup>();
            }

            if (ReducedMotion)
            {
                group.alpha = 1f;
                return;
            }

            var run = root.GetComponent<UiTransition>();
            if (run == null)
            {
                run = root.AddComponent<UiTransition>();
            }

            run.Begin(group, slide);
        }

        private sealed class UiTransition : MonoBehaviour
        {
            private const float Life = 0.14f;
            private CanvasGroup _group;
            private RectTransform _rt;
            private Vector2 _home;
            private float _slide, _t;
            private bool _homed;

            public void Begin(CanvasGroup group, float slide)
            {
                _group = group;
                _rt = GetComponent<Canvas>() == null ? transform as RectTransform : null; // canvas roots fade only
                // The home is where the element rests NOW — unless a run is still under way (or was cut off by a hide), when
                // the element still stands displaced. Recording it only once sent an element placed elsewhere since its
                // first opening sliding back to that first place (#3668: the right column's context cards move).
                if (_rt != null && (!_homed || !enabled))
                {
                    _home = _rt.anchoredPosition;
                    _homed = true;
                }

                _slide = slide;
                _t = 0f;
                enabled = true;
                Apply(0f);
            }

            private void Update()
            {
                _t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_t / Life);
                Apply(k * k * (3f - 2f * k)); // smoothstep
                if (k >= 1f)
                {
                    enabled = false;
                }
            }

            private void Apply(float k)
            {
                if (_group != null)
                {
                    _group.alpha = k;
                }

                if (_rt != null && _slide != 0f)
                {
                    _rt.anchoredPosition = _home + Vector2.down * (_slide * (1f - k));
                }
            }
        }

        /// <summary>Creates a screen-space overlay canvas that scales with the screen (fixes high-DPI), plus an EventSystem.</summary>
        private static Texture2D _radar;

        /// <summary>A round radar/minimap face (translucent deep-blue fill + a cyan ring, transparent
        /// outside) for IMGUI HUD radars via <c>GUI.DrawTexture</c>. Cached.</summary>
        public static Texture2D RadarCircle
        {
            get
            {
                if (_radar != null)
                {
                    return _radar;
                }

                const int n = 128;
                _radar = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[n * n];
                float c = (n - 1) * 0.5f, r = c;
                var fill = new Color(0.04f, 0.10f, 0.20f, 0.62f);
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                        px[y * n + x] = d > r ? new Color(0, 0, 0, 0) : (d > r - 3f ? Cyan : fill);
                    }
                }

                _radar.SetPixels(px);
                _radar.Apply();
                return _radar;
            }
        }

        /// <summary>The visor HUD camera (set by <see cref="VisorHud"/> when the holographic pipeline is
        /// active); null = no visor, diegetic canvases render as a plain screen-space overlay.</summary>
        public static Camera HudCamera;

        /// <summary>Layer the diegetic HUD renders on so only the visor camera (not the main camera) sees
        /// it; -1 until the visor pipeline is set up.</summary>
        public static int HudLayer = -1;

        /// <summary>Creates a canvas for the **diegetic HUD**: routed through the visor HUD camera (so the
        /// <c>BlocksBeyondTheStars/Visor</c> pass can curve/glow it) when that pipeline is up, otherwise a normal
        /// screen-space overlay. Menus/dialogs must keep using <see cref="CreateCanvas"/> (stay flat).</summary>
        public static Canvas CreateDiegeticCanvas(string name, float refW = 1920f, float refH = 1080f)
        {
            // Diegetic == the in-world HUD, so it always follows the player's UI-scale setting (#483).
            var canvas = CreateCanvas(name, refW, refH, userScalable: true);
            DiegeticCanvases.Add(canvas);
            ApplyDiegeticTarget(canvas);
            return canvas;
        }

        // Live diegetic canvases, so the visor pipeline can re-target them when it engages/tears down at
        // RUNTIME (the preset/visor toggle in the pause menu). Destroyed canvases go stale in here and are
        // pruned on the next retarget.
        private static readonly System.Collections.Generic.List<Canvas> DiegeticCanvases
            = new System.Collections.Generic.List<Canvas>();

        /// <summary>Points one diegetic canvas at the CURRENT visor state: through the HUD camera when the
        /// visor RT pipeline is up, else a plain screen-space overlay (the flat-HUD fallback path).</summary>
        private static void ApplyDiegeticTarget(Canvas canvas)
        {
            if (HudCamera != null && HudLayer >= 0)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = HudCamera;
                canvas.planeDistance = 1f;
                canvas.gameObject.layer = HudLayer;
                if (canvas.gameObject.GetComponent<HudLayerEnforcer>() == null)
                {
                    canvas.gameObject.AddComponent<HudLayerEnforcer>().Layer = HudLayer;
                }
            }
            else
            {
                // Overlay mode draws the canvas directly (no camera involved), so a canvas that keeps its
                // HUD layer + enforcer from an earlier visor phase still shows correctly.
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
            }
        }

        /// <summary>Re-points every live diegetic canvas at the current visor state. Called by
        /// <see cref="VisorHud"/> when its RT pipeline engages or tears down at runtime.</summary>
        public static void RetargetDiegeticCanvases()
        {
            for (int i = DiegeticCanvases.Count - 1; i >= 0; i--)
            {
                var canvas = DiegeticCanvases[i];
                if (canvas == null)
                {
                    DiegeticCanvases.RemoveAt(i); // canvas was destroyed (world teardown)
                    continue;
                }

                ApplyDiegeticTarget(canvas);
            }
        }

        // The HUD canvases use a smaller reference than the 1920×1080 menus, so ScaleWithScreenSize draws the
        // same layout ~1.25× bigger (more readable on high-res monitors) while Expand keeps it fitting any aspect.
        public const float HudRefW = 1536f, HudRefH = 864f;

        /// <summary>#2953: the shell screens' left line (1920×1080 reference units) — the main menu's column, the titles
        /// (#3663: on this line now, the System Check box that sat above the menu is gone) and the loading screen's panels all
        /// start here, so they read as one edge.</summary>
        public const float ShellColumnX = 90f;

        /// <summary>#3435: the browser menu column's width — the name panel and the menu buttons.</summary>
        public const float ShellColumnW = 440f;

        /// <summary>Bounds of the player's UI-scale setting (#483).</summary>
        public const float UserScaleMin = 0.8f, UserScaleMax = 1.6f;

        /// <summary>The player's UI-scale multiplier, driven from <see cref="ClientSettings.UiScale"/> via
        /// <see cref="SetUserScale"/>. Applied by DIVIDING a canvas' reference resolution — a smaller
        /// reference means ScaleWithScreenSize draws the same layout bigger. 1 = the shipped default.</summary>
        public static float UserScale { get; private set; } = 1f;

        // Canvases that follow UserScale, with the reference they were BUILT at (dividing the live value
        // repeatedly would compound). Menus are deliberately absent: they lay out in absolute 1920
        // coordinates, so scaling them up pushes content off-screen — see #483.
        private sealed class ScaledCanvas
        {
            public Canvas Canvas;
            public Vector2 BaseRef;
        }

        private static readonly System.Collections.Generic.List<ScaledCanvas> ScalableCanvases
            = new System.Collections.Generic.List<ScaledCanvas>();

        /// <summary>Sets the player's UI scale and re-stamps every live scalable canvas, so the pause-menu
        /// setting takes effect instantly instead of on the next world load.</summary>
        public static void SetUserScale(float scale)
        {
            float s = Mathf.Clamp(scale, UserScaleMin, UserScaleMax);
            if (Mathf.Approximately(s, UserScale))
            {
                return;
            }

            UserScale = s;
            for (int i = ScalableCanvases.Count - 1; i >= 0; i--)
            {
                var entry = ScalableCanvases[i];
                if (entry.Canvas == null)
                {
                    ScalableCanvases.RemoveAt(i); // destroyed with its world
                    continue;
                }

                var scaler = entry.Canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.referenceResolution = entry.BaseRef / UserScale;
                }
            }
        }

        /// <summary>Touch devices: scale the live EventSystem's tap-vs-drag threshold with the display's
        /// DPI. The default (10 px) is tuned for a mouse — on a high-DPI tablet a finger wobbles further
        /// than that, so menu taps get misread as drags and silently do nothing; ~1 mm of physical
        /// movement is the usual bound. Called when the EventSystem is created on a known-touch device
        /// AND from <see cref="TouchControlsUi.NoteTouch"/> when touch is first seen later — the
        /// EventSystem is born with the first splash canvas, usually before any touch (#1422).</summary>
        public static void ApplyTouchDragThreshold()
        {
            var system = Object.FindAnyObjectByType<EventSystem>();
            if (system != null && Screen.dpi > 0f)
            {
                system.pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi / 25.4f)); // ≈1 mm
            }
        }

        /// <param name="userScalable">True for HUD-style canvases, which follow the player's UI-scale
        /// setting. Menus must stay false — their layout is absolute 1920 coordinates.</param>
        public static Canvas CreateCanvas(string name, float refW = 1920f, float refH = 1080f, bool userScalable = false)
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();

                if (TouchControlsUi.ShouldShow())
                {
                    ApplyTouchDragThreshold();
                }
            }

            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            var baseRef = new Vector2(refW, refH);
            scaler.referenceResolution = userScalable ? baseRef / UserScale : baseRef;
            // Expand = scale by the smaller of the width/height ratios, so the whole 1920x1080 layout
            // always fits (no right-edge overflow on non-16:9 / high-res monitors); extra space is margin.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // The scaler applies its settings when it is enabled and then once a frame. Without this a screen built and measured in
            // the same frame reads raw pixels: a grown list (GrowDown) asked for its height would answer in the wrong unit.
            scaler.enabled = false;
            scaler.enabled = true;
            // The holo chrome shader (UiHolo) carries its per-element parameters in UV1/UV2; canvases strip
            // those channels unless asked to keep them.
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2
                                               | AdditionalCanvasShaderChannels.TexCoord3;
            go.AddComponent<GraphicRaycaster>();
            if (userScalable)
            {
                ScalableCanvases.Add(new ScaledCanvas { Canvas = canvas, BaseRef = baseRef });
            }

            return canvas;
        }

        /// <summary>Makes <paramref name="go"/> a nested Canvas (its own batch, so per-frame movers do not re-batch
        /// the whole HUD). A nested canvas has its OWN shader-channel mask — without copying the parent's, the
        /// UiHolo/TMP vertex channels (UV1–UV3) are dropped and the chrome renders as white boxes.</summary>
        public static Canvas AddSubCanvas(GameObject go)
        {
            if (go == null)
            {
                return null;
            }

            // In the Editor, GetComponent returns a placeholder object for a missing built-in component (it is what
            // raises MissingComponentException on first use). C# `??` sees that placeholder as non-null, so the
            // AddComponent never ran; Unity's `== null` treats it as null (#4393). A player build returns a real null.
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = go.AddComponent<Canvas>();
            }

            var parent = go.transform.parent != null ? go.transform.parent.GetComponentInParent<Canvas>() : null;
            canvas.additionalShaderChannels = parent != null
                ? parent.additionalShaderChannels
                : AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            canvas.overrideSorting = false;
            return canvas;
        }

        /// <summary>Positions a UI element by a top-left anchored rect in the 1920×1080 reference space.</summary>
        public static RectTransform Place(GameObject go, float x, float y, float w, float h)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        public static Image AddPanel(Transform parent, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject("Panel", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = PanelSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        /// <summary>Loads a UI icon sprite from Resources/icons by name (runtime Sprite from the
        /// Texture2D, so its import type doesn't matter); returns null if the icon isn't present.</summary>
        public static Sprite Icon(string name)
        {
            if (_icons.TryGetValue(name, out var sprite))
            {
                return sprite;
            }

            var tex = TexturePackFolder.IconOverride(name) ?? Resources.Load<Texture2D>("icons/" + name);
            sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            _icons[name] = sprite;
            return sprite;
        }

        /// <summary>Forgets the cached icon sprites — the local texture pack changed an icon (#1952). Screens built
        /// afterwards pick up the new art; the old sprites are swept with the next unused-assets pass.</summary>
        public static void ClearIconCache() => _icons.Clear();

        /// <summary>Places an icon (if it exists) at a square rect; no-op when the icon is missing.</summary>
        public static Image AddIcon(Transform parent, float x, float y, float size, string name)
        {
            var sprite = Icon(name);
            return sprite == null ? null : AddImage(parent, x, y, size, size, sprite, Color.white);
        }

        /// <summary>Places a pre-resolved sprite at a square rect (used for content-styled item icons);
        /// no-op when the sprite is null. The tint lets toxic consumables render green.</summary>
        public static Image AddIconSprite(Transform parent, float x, float y, float size, Sprite sprite, Color tint)
        {
            return sprite == null ? null : AddImage(parent, x, y, size, size, sprite, tint);
        }

        public static Image AddImage(Transform parent, float x, float y, float w, float h, Sprite sprite, Color color, Image.Type type = Image.Type.Simple)
        {
            var go = new GameObject("Image", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = type;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Sort order of the shell's own modal dialogs on their OWN canvas over the main menu — "What's
        /// new?" and the update notice (#2163, #2164). Every shell screen (menu, settings, credits, save select,
        /// loading) is a <see cref="CreateCanvas"/> at the default 0, and between equal sort orders Unity draws AND
        /// raycasts in creation order: a menu rebuilt while such a dialog was open (the browser's late content
        /// load, #377) landed on top of it. Below the content-error overlay (90) and the on-screen keyboard (5000).</summary>
        public const int ShellModalSortingOrder = 20;

        /// <summary>A full-screen dark scrim for modal overlays: dims the menu/scene behind a dialog so the
        /// foreground panel reads clearly, and swallows clicks meant for the panel (raycast target on). Add it to
        /// the canvas root right before the dialog panel so the panel draws on top; parent the panel under the
        /// returned scrim's transform. Returns the scrim <see cref="Image"/> (use <c>.gameObject</c> to show/hide
        /// the whole overlay). It covers a screen of any shape, and what is parented to it is laid out on a 1920×1080 stage in the
        /// middle of the screen (<see cref="AddScreenFill"/>). The scrim is a <see cref="UiModalScope"/>: with controls under it, it is a dialog the pad
        /// focus moves into and stays in until it closes (<see cref="UiNavFocus"/>).</summary>
        public static Image AddModalDim(Transform parent, float alpha = ScrimDialog)
        {
            var dim = AddScreenFill(parent, SolidSprite, new Color(0f, 0f, 0f, alpha));
            dim.raycastTarget = true; // swallow clicks behind the dialog
            dim.gameObject.AddComponent<UiModalScope>();
            return dim;
        }

        /// <summary>A modal dialog panel: the themed frame on a genuinely OPAQUE backing, so whatever lies
        /// behind the dialog can never mix into its content (the plain panel sprite is translucent by
        /// design — fine for HUD chrome, unreadable for forms). Add dialog content to the returned
        /// transform. Was three stacked sliced layers ≈ 98.9 % opaque; now one <see cref="DialogSprite"/>
        /// image that is exactly opaque, in the same colour (#588).</summary>
        public static Transform AddDialogPanel(Transform parent, float x, float y, float w, float h)
        {
            var panel = AddImage(parent, x, y, w, h, DialogSprite, Color.white, Image.Type.Sliced);
            panel.gameObject.name = "DialogPanel";
            return panel.transform;
        }

        /// <summary>The standard menu modal in one call — the shared <see cref="ScrimDialog"/> scrim plus an
        /// opaque dialog panel parented to it — so a new dialog cannot get the combination wrong (#588).
        /// Returns the scrim's GameObject (SetActive that to toggle the whole overlay) and the panel
        /// transform to hang content off.</summary>
        public static (GameObject Overlay, Transform Panel) AddModalOverlay(Transform parent, float x, float y, float w, float h, float scrim = ScrimDialog)
        {
            var dim = AddModalDim(parent, scrim);
            return (dim.gameObject, AddDialogPanel(dim.transform, x, y, w, h));
        }

        /// <summary>A themed panel of <paramref name="w"/>×<paramref name="h"/> centred on <paramref name="parent"/>
        /// and raised by <paramref name="yOffset"/> — anchored and pivoted at the centre, so a caller that later grows
        /// its <c>sizeDelta</c> (the bandit and NPC dialogue panels reflow to their speech line) grows it evenly up and
        /// down.</summary>
        public static GameObject AddCenteredPanel(Transform parent, string name, float w, float h, float yOffset)
        {
            var panel = new GameObject(name, typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(0f, yOffset);
            var img = panel.AddComponent<Image>();
            img.sprite = PanelSprite;
            img.type = Image.Type.Sliced;
            img.color = PanelFill;
            return panel;
        }

        /// <summary>An empty child that stretches over all of <paramref name="parent"/> (zero offsets) — the root
        /// of a full-screen layer such as a takeover panel or one of its toggled sub-groups.</summary>
        public static GameObject AddStretchChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        /// <summary>A clipped, vertically scrolling viewport at a top-left anchored rect — the pattern every scrolling
        /// menu page shares: a clamped <see cref="ScrollRect"/> (wheel step 28), a <see cref="RectMask2D"/>, a
        /// near-transparent hit <see cref="Image"/> so the wheel/drag also works over empty areas (clicks on the rows
        /// still go through), and a top-anchored "Content" rect the rows are placed on absolutely. Returns that content.
        /// The content stretches across the viewport: it is exactly as wide as the viewport and starts with no height
        /// (#4247 — a new <see cref="RectTransform"/> is 100 × 100, which on stretch anchors made the content 100 units
        /// wider than the viewport and hung every row 50 units out to the left). Its height (<c>sizeDelta.y</c>, with an x
        /// of 0) and any scrollbar are the caller's; <paramref name="hitSprite"/> is assigned to the hit image only when
        /// given.</summary>
        public static RectTransform AddScrollViewport(Transform parent, string name, float x, float y, float w, float h,
            out ScrollRect scroll, Sprite hitSprite = null)
        {
            var viewGo = new GameObject(name, typeof(RectTransform));
            viewGo.transform.SetParent(parent, false);
            Place(viewGo, x, y, w, h);

            scroll = viewGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            viewGo.AddComponent<RectMask2D>();

            var hit = viewGo.AddComponent<Image>();
            if (hitSprite != null)
            {
                hit.sprite = hitSprite;
            }

            hit.color = new Color(0f, 0f, 0f, 0.001f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            var content = (RectTransform)contentGo.transform;
            content.SetParent(viewGo.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero; // #4247: not the new rect's 100 × 100 — as wide as the viewport, no height yet
            content.anchoredPosition = Vector2.zero;

            scroll.viewport = (RectTransform)viewGo.transform;
            scroll.content = content;
            return content;
        }

        /// <summary>A visible vertical scrollbar for a <see cref="ScrollRect"/> — the wheel already
        /// scrolls, but a draggable handle shows WHERE you are and jumps anywhere in one drag (long
        /// lists like the settings screen). Place it along the viewport's right edge; it is wired as
        /// the ScrollRect's verticalScrollbar with Permanent visibility (no viewport resizing).</summary>
        public static Scrollbar AddVerticalScrollbar(Transform parent, ScrollRect scroll, float x, float y, float w, float h)
        {
            var go = new GameObject("VScrollbar", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var track = go.AddComponent<Image>();
            track.sprite = ButtonSprite;
            track.type = Image.Type.Sliced;
            track.color = new Color(0.03f, 0.07f, 0.14f, 0.9f);

            var bar = go.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;

            var areaGo = new GameObject("SlidingArea", typeof(RectTransform));
            areaGo.transform.SetParent(go.transform, false);
            var area = areaGo.GetComponent<RectTransform>();
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(2f, 2f);
            area.offsetMax = new Vector2(-2f, -2f);

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(areaGo.transform, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            var handle = handleGo.AddComponent<Image>();
            handle.sprite = ButtonSprite;
            handle.type = Image.Type.Sliced;
            handle.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f);

            bar.handleRect = handleRt;
            bar.targetGraphic = handle;
            bar.navigation = new Navigation { mode = Navigation.Mode.None }; // a drag target, never a pad stop (#1411)
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return bar;
        }

        /// <summary>#4029: a <see cref="ScrollRect"/> only gets the wheel (and a drag) when the pointer's ray hits a raycast
        /// target inside its hierarchy. Rows have gaps and texts are no targets, so over a gap the ray fell through to the
        /// panel behind and the list stopped scrolling. A viewport without a <see cref="Graphic"/> of its own (or the
        /// scroll's own object when it has no viewport) gets the near-transparent hit image of
        /// <see cref="AddScrollViewport"/>. It sits on the viewport, the parent of the rows, so every row, button,
        /// tooltip and drop slot still gets the pointer first, and it covers nothing outside the viewport's rect.</summary>
        public static void EnsureScrollHit(ScrollRect scroll)
        {
            if (scroll == null)
            {
                return;
            }

            var target = scroll.viewport != null ? scroll.viewport.gameObject : scroll.gameObject;
            if (target.GetComponent<Graphic>() != null)
            {
                return; // AddScrollViewport, ScrollList and the wiki already carry one
            }

            var hit = target.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            hit.raycastTarget = true;
        }

        /// <summary>A thin auto-hiding scrollbar hugging the ScrollRect viewport's right edge — anchor-based,
        /// so callers need no coordinates, and AutoHide keeps it invisible whenever the page fits. Parent it
        /// to the VIEWPORT (done here), never the content: per-tab rebuilds clear content children and would
        /// destroy it. Visibility must stay AutoHide, not AutoHideAndExpandViewport — expanding would resize
        /// the viewport and shift Place()-positioned children. It also makes sure the viewport catches the wheel
        /// over the gaps between its rows (<see cref="EnsureScrollHit"/>, #4029).</summary>
        public static Scrollbar AddInlineScrollbar(ScrollRect scroll, float width = 8f)
        {
            EnsureScrollHit(scroll);
            var go = new GameObject("InlineScrollbar", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(scroll.viewport, false);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(width, 0f);
            rt.anchoredPosition = Vector2.zero;
            var track = go.AddComponent<Image>();
            track.color = new Color(0.27f, 0.55f, 0.72f, 0.12f);

            var bar = go.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.SetParent(go.transform, false);
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.sizeDelta = Vector2.zero;
            handleRt.anchoredPosition = Vector2.zero;
            var handle = handleGo.AddComponent<Image>();
            handle.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f);

            bar.handleRect = handleRt;
            bar.targetGraphic = handle;
            // Out of the pad's navigation graph (#1411): while a page scrolls, the bar is interactable and
            // Navigation.Automatic would let the stick park the selection on an 8 px strip where the
            // highlight is invisible — and a vertical Scrollbar's OnMove eats up/down it cannot route.
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return bar;
        }

        public static Text AddText(Transform parent, float x, float y, float w, float h, string text, int size,
            Color color, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>The size from which a title carries the logo's full glow and depth (<see cref="AddLogo"/>).</summary>
        private const float FullLogoSize = 54f;

        /// <summary>Below this size a title is plain white letters on one dark edge.</summary>
        private const int SmallTitleSize = 40;

        /// <summary>Draws the title as a layered "logo": a cyan glow + a 3D extruded depth + a bright white face. Glow and
        /// depth belong to the letters' size. A small heading has none: however near, the copies stood beside its thin strokes
        /// as a second, blurred line of text.</summary>
        public static void AddLogo(Transform parent, float x, float y, float w, float h, string text, int size)
        {
            bool small = size < SmallTitleSize;
            float share = Mathf.Min(1f, size / FullLogoSize);
            if (!small)
            {
                var glow = new Color(0.30f, 0.75f, 1f, 0.35f);
                AddText(parent, x - (4f * share), y, w, h, text, size, glow, TextAnchor.MiddleLeft, FontStyle.Bold);
                AddText(parent, x + (4f * share), y, w, h, text, size, glow, TextAnchor.MiddleLeft, FontStyle.Bold);
            }

            int layers = small ? 1 : Mathf.Max(2, Mathf.RoundToInt(7f * share));
            for (int d = layers; d >= 1; d--)
            {
                float k = d / (float)layers;
                var depth = new Color(0.06f, 0.16f * (1f - k) + 0.06f, 0.30f * (1f - k) + 0.08f, 1f);
                AddText(parent, x + d, y + d, w, h, text, size, depth, TextAnchor.MiddleLeft, FontStyle.Bold);
            }

            AddText(parent, x, y, w, h, text, size, new Color(0.93f, 0.97f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        public static Button AddButton(Transform parent, float x, float y, float w, float h, string label, System.Action onClick, string icon = null)
        {
            var go = new GameObject("Button", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = ButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = PanelFill;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = btn.colors;
            c.normalColor = new Color(0.70f, 0.74f, 0.80f, 1f); // dim
            c.highlightedColor = Color.white;                    // brighten on hover
            c.pressedColor = Cyan;
            c.selectedColor = Color.white;
            c.fadeDuration = 0.08f;
            btn.colors = c;
            go.AddComponent<UiHover>();           // hover blip
            UiClickFx.Attach(btn); btn.onClick.AddListener(UiSound.Click); // click feedback: the press + outline flash, the sound
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            float textX = 18f;
            if (!string.IsNullOrEmpty(icon) && AddIcon(go.transform, 14f, (h - 30f) / 2f, 30f, icon) != null)
            {
                textX = 56f;
            }

            var labelText = AddText(go.transform, textX, 0f, w - textX - 10f, h, label, 22, TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            // Shrink the label to fit its button so a longer word (e.g. German "Einstellungen"/"Schließen") never
            // spills out of the frame (B57); it stays at 22 when it fits and only scales down when it must.
            FitLabel(labelText, 11, 22);
            return btn;
        }

        /// <summary>
        /// Makes a label shrink to fit its rect instead of running past it.
        /// <para>
        /// ⚠ <b>`resizeTextForBestFit` alone does not do this.</b> <see cref="AddText"/> builds every label with
        /// <c>horizontalOverflow = Overflow</c>, and Unity's <c>TextGenerator</c> then treats the available
        /// width as unbounded — so the Best Fit search only ever shrinks text to fit the HEIGHT, and a long
        /// localized label keeps its full size and spills sideways out of the frame. Three separate "shrink
        /// long labels" fixes (button B57, tab bar B28, touch controls) were all quietly no-ops horizontally
        /// for that reason (#918: German "Farbe aufnehmen" hanging out of the paint editor's button).
        /// </para>
        /// Giving the text a width to wrap into is what makes Best Fit consider the width at all; truncating
        /// vertically keeps it from growing a second line instead of scaling down.
        /// </summary>
        public static void FitLabel(Text label, int minSize, int maxSize)
        {
            if (label == null)
            {
                return;
            }

            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minSize;
            label.resizeTextMaxSize = maxSize;
        }

        private static readonly TextGenerator ChipMeasurer = new TextGenerator();

        /// <summary>The width of <paramref name="text"/> on one line at <paramref name="size"/>, in reference units (the
        /// 1920×1080 canvas) — independent of the window, so a layout computed from it holds in the Editor and the build.</summary>
        public static float MeasureWidth(string text, int size, FontStyle style = FontStyle.Bold)
        {
            var settings = new TextGenerationSettings
            {
                font = Font,
                fontSize = size,
                fontStyle = style,
                richText = false,
                scaleFactor = 1f,
                lineSpacing = 1f,
                horizontalOverflow = HorizontalWrapMode.Overflow,
                verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(4096f, 256f),
                textAnchor = TextAnchor.MiddleLeft,
                pivot = new Vector2(0f, 1f),
                color = Color.white,
            };
            return ChipMeasurer.GetPreferredWidth(text ?? string.Empty, settings);
        }

        private static readonly TextGenerator HeightMeasurer = new TextGenerator();

        /// <summary>The height of <paramref name="text"/> wrapped to <paramref name="width"/> at <paramref name="size"/>,
        /// measured with an explicit scaleFactor of 1 so it comes back in the same reference units (the 1920×1080
        /// canvas) the rows are placed in — independent of canvas scaling. <paramref name="richText"/> says whether the
        /// label renders tags (then they take no room).</summary>
        public static float MeasureHeight(string text, float width, int size, FontStyle style, bool richText)
        {
            var settings = new TextGenerationSettings
            {
                font = Font,
                fontSize = size,
                fontStyle = style,
                richText = richText,
                scaleFactor = 1f,
                lineSpacing = 1f,
                horizontalOverflow = HorizontalWrapMode.Wrap,
                verticalOverflow = VerticalWrapMode.Overflow,
                generationExtents = new Vector2(width, 0f),
                textAnchor = TextAnchor.UpperLeft,
                pivot = new Vector2(0f, 1f),
                color = Color.white,
            };
            return HeightMeasurer.GetPreferredHeight(text, settings);
        }

        /// <summary>
        /// Keeps a label on ONE line inside <paramref name="width"/> (#2324): the font comes from a measurement instead of
        /// Best Fit — which, with a wrapping label, picks the size where two lines fit the height and then breaks a word
        /// wider than the rect in the middle ("Lagerstätte" / "n 12"), and with an overflowing label shrinks nothing at
        /// all (see <see cref="FitLabel"/>). Full size when the text fits, scaled down otherwise, never below
        /// <paramref name="minSize"/>.
        /// </summary>
        public static void FitLabelSingleLine(Text label, float width, int minSize, int maxSize)
        {
            if (label == null)
            {
                return;
            }

            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            int size = ChipRowLayout.SingleLineFontSize(MeasureWidth(label.text, maxSize, label.fontStyle), width, minSize, maxSize);
            // Glyph widths do not scale linearly with the size (hinting rounds them), so the estimate can land a pixel or
            // two wide — "Месторождения 12" at the estimated 18 pt needed 164 px in 162. Measure the chosen size and step
            // down until it really fits (or the floor is reached).
            while (size > minSize && MeasureWidth(label.text, size, label.fontStyle) > width)
            {
                size--;
            }

            label.fontSize = size;
        }

        /// <summary>The inset <see cref="AddButton"/> leaves around its label (18 px left, 10 px right).</summary>
        public const float ButtonLabelInset = 28f;

        /// <summary>
        /// A row of chips sized by their labels (#2324): each chip gets its text plus the button inset, clamped to
        /// <paramref name="minChip"/>..<paramref name="maxChip"/>; a <paramref name="tailPreferred"/> above 0 reserves room at
        /// the right end for one more control (returned as <paramref name="tailX"/> / <paramref name="tailWidth"/>, at least
        /// <paramref name="tailMin"/>). A row that still does not fit shrinks every chip and its label's font alike, on one
        /// line, so no word ever breaks in the middle. Returns the buttons in label order.
        /// </summary>
        public static Button[] AddChipRow(Transform parent, float x, float y, float rowWidth, float h, IReadOnlyList<string> labels,
            System.Action<int> onClick, float gap, float tailMin, float tailPreferred, out float tailX, out float tailWidth,
            float minChip = 72f, float maxChip = 190f)
        {
            var widths = new float[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                widths[i] = MeasureWidth(labels[i], 22);
            }

            var fit = ChipRowLayout.Fit(widths, ButtonLabelInset, minChip, maxChip, gap, rowWidth, tailMin, tailPreferred);
            var buttons = new Button[labels.Count];
            float cx = x;
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                float w = Mathf.Round(fit.Chips[i]);
                buttons[i] = AddButton(parent, cx, y, w, h, labels[i], () => onClick?.Invoke(index));
                FitLabelSingleLine(buttons[i].GetComponentInChildren<Text>(), w - ButtonLabelInset, 11, 22);
                cx += w + gap;
            }

            tailX = cx;
            tailWidth = fit.Tail;
            return buttons;
        }

        /// <summary>Pins a small amber "new content" badge dot to the top-right corner of a freshly built button,
        /// so a menu entry can flag that something new is waiting behind it. Idempotent per rebuild.</summary>
        public static void AddBadge(Component button, float buttonW)
        {
            if (button == null)
            {
                return;
            }

            var dot = AddImage(button.transform, buttonW - 18f, 4f, 12f, 12f, SolidSprite, new Color(1f, 0.72f, 0.18f));
            dot.rectTransform.SetAsLastSibling();
            var glow = AddImage(button.transform, buttonW - 21f, 1f, 18f, 18f, SolidSprite, new Color(1f, 0.72f, 0.18f, 0.35f));
            glow.rectTransform.SetSiblingIndex(dot.rectTransform.GetSiblingIndex()); // soft halo behind the dot
        }

        // --- Quick-bar slot (shared by the on-foot hotbar + the flight ship-systems bar so both read alike) ---

        public static readonly Color SlotIdle = new Color(0.04f, 0.10f, 0.20f, 0.88f);
        public static readonly Color SlotSelected = new Color(0.10f, 0.42f, 0.66f, 0.98f);

        /// <summary>One quick-bar cell: a framed box, a big square icon that fills the cell, a hotkey number and a
        /// name caption, plus a selection-ring overlay. Style with <see cref="StyleQuickSlot"/>.</summary>
        public struct QuickSlot
        {
            public RectTransform Rt;     // the slot box (scaled up when selected)
            public Image Border;         // the box fill / frame (tinted by selection)
            public Image Ring;           // bright selection outline (toggled on the active slot)
            public UiHolo.Shape RingShape; // the ring's holo parameters (glow flash on selection) — null on the bitmap fallback
            public RawImage Icon;        // the block-atlas / item texture
            public TMPro.TMP_Text Num, Name;
            public TMPro.TMP_Text Count; // stack size, top-right (#744) — left empty by the ship-systems bar
        }

        /// <summary>Builds a quick-bar cell at a top-left anchored rect. The icon nearly fills the box (only a thin
        /// inset) so the graphic reads large; the number sits top-left and, where <paramref name="named"/>, the name caption along the bottom.
        /// Holo chrome (UiHolo) with SDF captions; bitmap sprites when the shader is unavailable.</summary>
        public static QuickSlot MakeQuickSlot(Transform parent, float x, float y, float size, bool named = true)
        {
            Image ring;
            UiHolo.Shape ringShape = null;
            if (UiHolo.Available)
            {
                ring = UiHolo.AddPanel(parent, x - 3f, y - 3f, size + 6f, size + 6f, new Color(Cyan.r, Cyan.g, Cyan.b, 0.10f), 11f, 2f, 1.8f);
                ringShape = ring.GetComponent<UiHolo.Shape>();
            }
            else
            {
                ring = AddImage(parent, x - 3f, y - 3f, size + 6f, size + 6f, PanelSprite, Cyan); // outline, behind the box
                ring.type = Image.Type.Sliced;
            }

            ring.enabled = false;

            var box = UiHolo.AddPanel(parent, x, y, size, size, SlotIdle, 8f, 1f, 0.45f);

            float inset = 6f;
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(box.transform, false);
            Place(iconGo, inset, inset, size - inset * 2f, size - inset * 2f);
            var icon = iconGo.AddComponent<RawImage>();
            icon.raycastTarget = false;
            icon.enabled = false;

            var num = UiText.Add(box.transform, 5f, 2f, size - 8f, 18f, string.Empty, 15, TextCol, TextAnchor.UpperLeft, FontStyle.Bold, UiText.Look.Outline);
            var name = named ? UiText.Add(box.transform, 2f, size - 17f, size - 4f, 16f, string.Empty, 12, TextCol, TextAnchor.MiddleCenter, FontStyle.Bold, UiText.Look.Outline) : null;
            // Stack size in the free corner: the hotkey number owns top-left, the caption owns the bottom edge.
            var count = UiText.Add(box.transform, 5f, 2f, size - 10f, 18f, string.Empty, 13, TextCol, TextAnchor.UpperRight, FontStyle.Bold, UiText.Look.Outline);

            return new QuickSlot { Rt = box.rectTransform, Border = box, Ring = ring, RingShape = ringShape, Icon = icon, Num = num, Name = name, Count = count };
        }

        /// <summary>Selection feedback on a quick-bar cell: the ring's glow flares and eases back (holo only).</summary>
        public static void FlashQuickSlot(in QuickSlot s) => UiHolo.Flash(s.RingShape, 3.2f, 1.8f, 0.4f);

        /// <summary>Applies the selected/idle look to a quick-bar cell: a bright fill + a cyan outline ring on the
        /// active slot, so the held tool / active system is unmistakable. (The ring sits just behind the cell and
        /// stays aligned at any size, so no scale-up is used — that would drift against the top-left pivot.)</summary>
        public static void StyleQuickSlot(in QuickSlot s, bool selected)
        {
            if (s.Border != null)
            {
                s.Border.color = selected ? SlotSelected : SlotIdle;
            }

            if (s.Ring != null)
            {
                s.Ring.enabled = selected;
            }
        }

        /// <summary>A dark rounded backplate strip behind a quick-bar row, so the cells read as one HUD element
        /// separated from the busy world, with a faint cyan keyline along the bottom.</summary>
        public static void QuickBackplate(Transform parent, float x, float y, float w, float h)
        {
            UiHolo.AddPanel(parent, x, y, w, h, new Color(0.02f, 0.05f, 0.11f, 0.62f), 12f, 1.2f, 0.8f);
            if (!UiHolo.Available)
            {
                AddImage(parent, x + 6f, y + h - 3f, w - 12f, 2f, SolidSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.5f));
            }
        }

        /// <summary>Adds a crisp dark outline to small HUD text so it stays legible over bright terrain/space.</summary>
        public static void AddOutline(Graphic g)
        {
            if (g == null)
            {
                return;
            }

            var o = g.gameObject.AddComponent<UiOutline>(); // #1552: allocation-free rebuilds (see UiOutline)
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.2f, -1.2f);
        }

        /// <summary>Builds a themed text field (background + editable text + placeholder). Single-line by
        /// default; <paramref name="multiline"/> gives a wrapping box for sentence-length input (item
        /// descriptions), where the text must stay INSIDE the frame instead of scrolling out of sight.</summary>
        /// <param name="fontSize">Text size; smaller values fit more characters into a narrow form field.</param>
        public static InputField AddInput(Transform parent, float x, float y, float w, float h, string value,
            System.Action<string> onChange, string placeholder = "", int maxLength = 0, int fontSize = 18,
            bool multiline = false)
        {
            var go = new GameObject("Input", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            var bg = go.AddComponent<Image>();
            bg.sprite = ButtonSprite;
            bg.type = Image.Type.Sliced;
            // The Selectable tint below MULTIPLIES this (0.70 at rest), so the base is the old resting colour
            // divided by 0.70 — a field at rest looks exactly as it always did, and only lights up on focus.
            bg.color = new Color(0.043f, 0.10f, 0.20f, 0.95f);

            var input = go.AddComponent<InputField>();
            // A Selectable added at runtime has NO targetGraphic — Unity only fills it from the editor-side
            // Reset(), and DoStateTransition returns at once while it is null. Without this line a field
            // looks exactly the same selected and unselected, which on a gamepad means there is nothing to
            // lead the player to the box at all (#1406). Same colour block as AddButton so the two families
            // light up alike; the field's own frame stays dark, the tint only brightens it.
            input.targetGraphic = bg;
            var ic = input.colors;
            ic.normalColor = new Color(0.70f, 0.74f, 0.80f, 1f);
            ic.highlightedColor = Color.white;
            ic.selectedColor = Color.white;
            ic.pressedColor = Cyan;
            ic.fadeDuration = 0.08f;
            input.colors = ic;
            var anchor = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            float textY = multiline ? 5f : 0f, textH = multiline ? h - 10f : h;

            var text = AddText(go.transform, 10f, textY, w - 20f, textH, string.Empty, fontSize, TextCol, anchor);
            text.supportRichText = false;
            var ph = AddText(go.transform, 10f, textY, w - 20f, textH, placeholder, fontSize, new Color(0.55f, 0.62f, 0.72f), anchor, FontStyle.Italic);
            input.textComponent = text;
            input.placeholder = ph;
            if (multiline)
            {
                // Set only once the text component is assigned — the lineType setter re-applies the wrap mode
                // to it. InputField wraps the text itself; the placeholder is ours, and without this a long
                // hint would run straight out of the frame.
                input.lineType = InputField.LineType.MultiLineNewline;
                ph.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            input.text = value ?? string.Empty;
            if (maxLength > 0) input.characterLimit = maxLength;
            input.caretColor = Cyan;
            input.selectionColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f);
            if (onChange != null)
            {
                input.onValueChanged.AddListener(v => onChange(v));
            }

            // WebGL on a touch device can't summon a soft keyboard — route taps through the browser prompt.
            // No-op (not even a component) everywhere else.
            TouchTextEntry.Attach(input, placeholder);

            // …and a gamepad has no keyboard at all: route Submit on the field through the on-screen
            // keyboard instead (#1211). Attached to EVERY field built here — 63 call sites across the menus,
            // the world dialogs and the editors — so no screen has to remember to opt in. Inert on
            // keyboard/mouse.
            input.gameObject.AddComponent<PadTextEntryBridge>().Init(input, placeholder);

            // #1791: hand focus back the moment the field's dialog goes inactive — every field, not one dialog at a
            // time (the feedback dialog got this in #1683, the chat box in #1634, and a third dialog crashed anyway).
            input.gameObject.AddComponent<InputFocusGuard>().Init(input);

            return input;
        }

        /// <summary>
        /// A vertically-scrolling list: a masked viewport (top-left anchored rect) plus a content
        /// child with a <see cref="VerticalLayoutGroup"/> + <see cref="ContentSizeFitter"/>. Returns the
        /// content transform — parent pooled rows (with a <c>LayoutElement</c>) to it; inactive rows are
        /// ignored by the layout. Modern replacement for IMGUI <c>BeginScrollView</c>.
        /// </summary>
        public static RectTransform ScrollList(Transform parent, float x, float y, float w, float h, float spacing = 2f)
        {
            var viewGo = new GameObject("Viewport", typeof(RectTransform));
            viewGo.transform.SetParent(parent, false);
            Place(viewGo, x, y, w, h);
            var scroll = viewGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            // Unity's default scrollSensitivity is 1.0 → a mouse wheel barely nudges the list (the editors'
            // palette felt "stuck"). Match the rest of the UI's wheel speed and clamp so it can't over-scroll.
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            viewGo.AddComponent<RectMask2D>();
            var viewImg = viewGo.AddComponent<Image>();
            viewImg.color = new Color(0f, 0f, 0f, 0.18f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewGo.transform, false);
            var content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.childForceExpandHeight = false;
            vlg.childControlHeight = false;
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(4, 12, 4, 4); // right: room for the inline scrollbar
            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewGo.GetComponent<RectTransform>();
            scroll.content = content;

            // A position indicator: the wheel scrolled but nothing SHOWED that a list continued below
            // the viewport (the editor palettes looked like eight-entry lists, #1387). Auto-hides when
            // the content fits, so short lists look unchanged.
            AddInlineScrollbar(scroll);
            return content;
        }

        /// <summary>
        /// A rounded-rect sprite with a baked bright-cyan border and a translucent dark-blue fill,
        /// set up for 9-slicing so panels/buttons scale without distorting the corners.
        /// </summary>
        private static Sprite RoundedSprite(int radius, int border)
            => RoundedSprite(radius, border, new Color(0.05f, 0.12f, 0.24f, 0.82f));

        /// <summary>Same, with an explicit fill — <see cref="DialogSprite"/> needs an opaque one, and the
        /// fill alpha is BAKED into the texture (tinting can only make an Image more transparent).</summary>
        private static Sprite RoundedSprite(int radius, int border, Color fill) => RoundedSprite(radius, border, fill, Cyan);

        /// <summary>A cyan ring with an alpha gradient around its circumference (a fading tail) — rotated
        /// by <see cref="SpinnerRotate"/> it reads as a smooth loading spinner.</summary>
        private static Sprite SpinnerRingSprite()
        {
            const int size = 48;
            float c = (size - 1) / 2f, outer = c, inner = c - 7f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = new Color(0f, 0f, 0f, 0f);
                    if (d <= outer && d >= inner)
                    {
                        // Angle 0..1 around the ring → alpha, so the ring fades to transparent (the tail).
                        float t = (Mathf.Atan2(dy, dx) + Mathf.PI) / (2f * Mathf.PI);
                        col = new Color(Cyan.r, Cyan.g, Cyan.b, t);
                    }

                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A small loading spinner. When <paramref name="follow"/> is given, it is visible only while
        /// that label shows an in-progress message (its text contains "…") — so it auto-appears during
        /// waking/stopping/deleting and hides on the result, with no per-handler wiring.</summary>
        public static GameObject AddSpinner(Transform parent, float x, float y, float size, Text follow = null)
        {
            var go = new GameObject("Spinner", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // Place() pivots at the top-left corner, and Rotate() turns around the pivot — a ring pivoted
            // there orbits its own corner instead of spinning in place (#1382). Re-pivot to the centre and
            // shift by half a size so the top-left placement the callers pass stays where it is on screen.
            var rt = Place(go, x, y, size, size);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + size / 2f, -(y + size / 2f));
            var img = go.AddComponent<Image>();
            img.sprite = SpinnerSprite;
            img.raycastTarget = false;
            var rot = go.AddComponent<SpinnerRotate>();
            rot.Bind(img, follow);
            return go;
        }

        /// <summary>A thin determinate progress bar (dark track, cyan fill). It starts hidden; the caller
        /// drives it with <see cref="ProgressBar.Set"/> (0..1) and <see cref="ProgressBar.Hide"/>.</summary>
        public static ProgressBar AddProgressBar(Transform parent, float x, float y, float w, float h)
        {
            var track = AddPanel(parent, x, y, w, h, new Color(0.03f, 0.07f, 0.14f, 0.9f));
            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(track.transform, false);
            var fill = fillGo.GetComponent<RectTransform>();
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(2f, 0f);
            fill.sizeDelta = new Vector2(0f, -4f);          // 2 px inset on every side
            var img = fillGo.AddComponent<Image>();
            img.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.85f);
            img.raycastTarget = false;
            var bar = track.gameObject.AddComponent<ProgressBar>();
            bar.Bind(fill, w - 4f);
            return bar;
        }

        /// <summary>Handle for <see cref="AddProgressBar"/>: sets the fill width from a 0..1 value.</summary>
        public sealed class ProgressBar : MonoBehaviour
        {
            private RectTransform _fill;
            private float _width;

            public void Bind(RectTransform fill, float width)
            {
                _fill = fill;
                _width = width;
                gameObject.SetActive(false);
            }

            public void Set(float t)
            {
                gameObject.SetActive(true);
                _fill.sizeDelta = new Vector2(Mathf.Round(_width * Mathf.Clamp01(t)), _fill.sizeDelta.y);
            }

            public void Hide() => gameObject.SetActive(false);
        }

        /// <summary>Runs <paramref name="tick"/> every frame for as long as <paramref name="host"/> lives — for
        /// labels that mirror state written from a worker thread (the update download's progress), where
        /// polling on the main thread is simpler and safer than cross-thread callbacks.</summary>
        public static void EveryFrame(GameObject host, System.Action tick)
        {
            host.AddComponent<FrameTick>().Tick = tick;
        }

        private sealed class FrameTick : MonoBehaviour
        {
            public System.Action Tick;

            private void Update() => Tick?.Invoke();
        }

        /// <summary>Spins its image and (when bound to a label) shows it only while an action is in progress.</summary>
        private sealed class SpinnerRotate : MonoBehaviour
        {
            private Image _img;
            private Text _follow;

            public void Bind(Image img, Text follow)
            {
                _img = img;
                _follow = follow;
                if (_follow != null && _img != null)
                {
                    _img.enabled = false; // idle until an in-progress message appears
                }
            }

            private void Update()
            {
                transform.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
                if (_follow != null && _img != null)
                {
                    bool busy = !string.IsNullOrEmpty(_follow.text) && _follow.text.Contains("…");
                    if (_img.enabled != busy)
                    {
                        _img.enabled = busy;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Releases keyboard focus when an input field's screen goes away (#1791, #1804). Screens hide two ways.
    /// <c>SetActive(false)</c> / destroy: uGUI's own <c>InputField.OnDisable</c> deactivates the field, and this
    /// guard only drops the EventSystem selection uGUI leaves behind (#1634 — a hidden field otherwise stays the
    /// "selected" object until the next world click). <c>canvas.enabled = false</c>: the GameObject stays active,
    /// nothing deactivates the field, the caret blink keeps queueing rebuilds, and the next one dereferences
    /// <c>Text.canvas</c>, which is null once no enabled Canvas sits above the field — the
    /// <c>NullReferenceException</c> in <c>InputField.GenerateCaret</c> behind five crash reports (#1683, #1791,
    /// #1804, and again in 2026.9.9).
    /// <para>The 2026.9.7 guard asked <c>textComponent.canvas == null</c> from <c>OnCanvasHierarchyChanged</c>. That
    /// property is a cache the Text only clears in its OWN <c>OnCanvasHierarchyChanged</c>, and this guard sits on the
    /// field's GameObject, above the Text — so it could still read the stale, disabled canvas and let the field stay
    /// focused. It also never saw a field that focused itself one frame later (<c>ActivateInputField</c> only raises a
    /// flag that <c>InputField.LateUpdate</c> acts on) or a field focused under an already hidden canvas, which gets no
    /// message at all. The guard therefore walks the parents itself (<see cref="HasLiveCanvas"/>, never the cache) and
    /// re-checks every frame in a <c>LateUpdate</c> ordered after uGUI's, i.e. after a pending activation landed and
    /// before the canvas rebuild that would draw the caret.</para>
    /// Attached by <see cref="UiKit.AddInput"/> to every field it builds, and by the chat box to its own field.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class InputFocusGuard : MonoBehaviour
    {
        private static readonly List<Canvas> CanvasBuffer = new List<Canvas>();

        private InputField _field;

        public void Init(InputField field) => _field = field;

        private void OnDisable() => Release();

        private void OnCanvasHierarchyChanged() => ReleaseIfCanvasless();

        private void LateUpdate() => ReleaseIfCanvasless();

        private void ReleaseIfCanvasless()
        {
            if (_field != null && _field.isFocused && !HasLiveCanvas(_field))
            {
                Release();
            }
        }

        /// <summary>True when an enabled, active Canvas sits above the field's text — the same walk
        /// <c>Graphic.CacheCanvas</c> does, done fresh instead of trusting the Text's cached result. A nested canvas
        /// toggled under a still-enabled root therefore leaves the field alone.</summary>
        public static bool HasLiveCanvas(InputField field)
        {
            if (field == null)
            {
                return false;
            }

            var from = field.textComponent != null ? field.textComponent.transform : field.transform;
            from.GetComponentsInParent(false, CanvasBuffer);
            bool live = false;
            foreach (var canvas in CanvasBuffer)
            {
                if (canvas != null && canvas.isActiveAndEnabled)
                {
                    live = true;
                    break;
                }
            }

            CanvasBuffer.Clear();
            return live;
        }

        /// <summary>Deactivates the field if it is focused and drops the EventSystem selection if it points here.</summary>
        public void Release()
        {
            if (_field == null)
            {
                return;
            }

            if (_field.isFocused)
            {
                _field.DeactivateInputField();
            }

            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == gameObject)
            {
                es.SetSelectedGameObject(null);
            }
        }
    }
}
