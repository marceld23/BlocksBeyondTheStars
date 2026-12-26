// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// URP version of the holographic visor composite (the Built-in path uses <see cref="VisorComposite"/> via
    /// OnRenderImage, which URP never calls). Render-graph passes laid over the main camera AFTER
    /// post-processing: the separately rendered HUD RT is first thresholded + downsampled to quarter
    /// resolution and blurred (a real hologram glow, passes 1–3 of <c>BlocksBeyondTheStars/Visor</c>), then the
    /// composite pass (pass 0) lays world (<c>_BlitTexture</c>), HUD (<c>_HudTex</c>) and glow (<c>_HudGlowTex</c>)
    /// together. Enqueued from <c>RenderPipelineManager.beginCameraRendering</c> each frame (code-only — no
    /// renderer-asset editing). Owned + parameterised by <see cref="VisorHud"/>; degrades to nothing if the
    /// shader/material is missing.
    /// </summary>
    public sealed class VisorUrpCompositor : System.IDisposable
    {
        private readonly Camera _mainCamera;
        private readonly Material _mat;
        private readonly VisorPass _pass;

        public Material Material => _mat;

        private readonly RenderTexture _probeRt;
        private readonly RTHandle _probe;

        /// <summary>One pixel holding the orientation verdict on the HUD texture each frame (pass 4 of the shader:
        /// r = flipped, g = marker at the top, b = marker at the bottom). The composite samples it to turn the HUD the
        /// right way up, and <see cref="VisorHud"/> reads it back for the diagnostics (#2843/#2844).</summary>
        public RenderTexture OrientationProbe => _probeRt;

        public VisorUrpCompositor(Camera mainCamera, Shader visorShader)
        {
            _mainCamera = mainCamera;
            _mat = new Material(visorShader) { hideFlags = HideFlags.HideAndDontSave };
            _probeRt = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32) { name = "VisorHudOrientationProbe", filterMode = FilterMode.Point };
            _probeRt.Create();
            _probe = RTHandles.Alloc(_probeRt);
            _pass = new VisorPass(_mat) { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing, Probe = _probe };
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>The URP renderer without ambient occlusion (the one of Low and Potato).</summary>
        private const int PlainRendererIndex = 1;

        /// <summary>The HUD camera draws flat canvases and nothing else. Without URP data of its own it took the pipeline's default
        /// renderer: full ambient occlusion over an empty depth and a search for shadow casters, every frame, neither of which can
        /// show in the HUD. The depth texture stays: without it URP draws straight into the HUD texture, and that has no stencil
        /// for the canvases' masks in the Editor and in development builds.</summary>
        public static void KeepPlain(Camera hudCamera)
        {
            var data = hudCamera.GetUniversalAdditionalCameraData();
            data.SetRenderer(PlainRendererIndex);
            data.renderShadows = false;
        }

        /// <summary>The HUD render texture as an RTHandle (imported into the render graph each frame so the glow
        /// chain can read it). Null = composite only, no glow.</summary>
        public void SetHud(RTHandle hud)
        {
            _pass.Hud = hud;
            if (hud != null && hud.rt != null && _mat != null)
            {
                // Blitter does not publish _BlitTexture_TexelSize for blit passes, so the glow chain gets its
                // texel sizes from here: the HUD RT for the downsample, the quarter-res targets for the blurs.
                float w = hud.rt.width, h = hud.rt.height;
                _mat.SetVector(HudTexelId, new Vector4(1f / w, 1f / h, w, h));
                float gw = Mathf.Max(8, hud.rt.width / 4), gh = Mathf.Max(8, hud.rt.height / 4);
                _mat.SetVector(HudGlowTexelId, new Vector4(1f / gw, 1f / gh, gw, gh));
            }
        }

        private static readonly int HudTexelId = Shader.PropertyToID("_HudTexel");
        private static readonly int HudGlowTexelId = Shader.PropertyToID("_HudGlowTexel");

        private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != _mainCamera || _mat == null)
            {
                return;
            }

            cam.GetUniversalAdditionalCameraData()?.scriptableRenderer?.EnqueuePass(_pass);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (_mat != null)
            {
                Object.Destroy(_mat);
            }

            RTHandles.Release(_probe);
            if (_probeRt != null)
            {
                _probeRt.Release();
                Object.Destroy(_probeRt);
            }
        }

        /// <summary>The render-graph passes: glow chain on the HUD RT, then blit cameraColor → temp through the
        /// visor material and swap the camera colour to the composited target (the documented URP "blit with
        /// material" pattern, plus extra inputs bound in the render function).</summary>
        private sealed class VisorPass : ScriptableRenderPass
        {
            private static readonly int HudTexId = Shader.PropertyToID("_HudTex");
            private static readonly int HudGlowTexId = Shader.PropertyToID("_HudGlowTex");
            private static readonly int HudProbeId = Shader.PropertyToID("_HudProbe");

            private readonly Material _mat;
            public RTHandle Hud;

            // Quarter-res glow target format, chosen once per session. B10G11R11 is the compact HDR-ish choice on
            // desktop, but as a RENDER target under WebGL 2 it needs EXT_color_buffer_float, which older mobile
            // GPUs (and some tablets' browsers) do not expose — the render graph then fails to allocate the
            // texture and the whole visor pass errors out every frame. The glow chain's input is the LDR ARGB32
            // HUD RT and the threshold pass never writes values above 1, so plain 8-bit RGBA loses nothing
            // visible; it is guaranteed on every WebGL 2 / GLES 3 device. Checked for render + bilinear sampling
            // (the blur taps rely on linear filtering).
            private static GraphicsFormat? _glowFormat;

            private static GraphicsFormat GlowFormat
            {
                get
                {
                    if (_glowFormat.HasValue)
                    {
                        return _glowFormat.Value;
                    }

                    var preferred = GraphicsFormat.B10G11R11_UFloatPack32;
                    bool ok = SystemInfo.IsFormatSupported(preferred, GraphicsFormatUsage.Render)
                              && SystemInfo.IsFormatSupported(preferred, GraphicsFormatUsage.Linear);
                    _glowFormat = ok ? preferred : GraphicsFormat.R8G8B8A8_UNorm;
                    if (!ok)
                    {
                        Debug.Log("[VisorUrpCompositor] B10G11R11_UFloatPack32 render targets unsupported here — HUD glow uses R8G8B8A8_UNorm.");
                    }

                    return _glowFormat.Value;
                }
            }

            private sealed class PassData
            {
                public TextureHandle Source, Hud, Glow, Probe;
                public Material Mat;
                public bool HasGlow, HasProbe;
            }

            public VisorPass(Material mat) => _mat = mat;

            /// <summary>The one-pixel orientation probe (<see cref="OrientationProbe"/>).</summary>
            public RTHandle Probe;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                {
                    return; // can't sample the back buffer as _BlitTexture — skip (HUD then simply isn't styled)
                }

                var source = resources.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "VisorComposited";
                desc.clearBuffer = false;
                var dest = renderGraph.CreateTexture(desc);

                TextureHandle hud = TextureHandle.nullHandle, glow = TextureHandle.nullHandle, probe = TextureHandle.nullHandle;
                bool hasGlow = false;
                if (Hud != null && Hud.rt != null)
                {
                    hud = renderGraph.ImportTexture(Hud);
                    if (Probe != null)
                    {
                        // #2843: the orientation verdict first — the composite below reads it.
                        probe = renderGraph.ImportTexture(Probe);
                        renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(hud, probe, _mat, 4),
                            passName: "Visor HUD Orientation Probe");
                    }

                    int gw = Mathf.Max(8, Hud.rt.width / 4), gh = Mathf.Max(8, Hud.rt.height / 4);
                    var gdesc = new TextureDesc(gw, gh)
                    {
                        name = "VisorHudGlowA",
                        colorFormat = GlowFormat,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        clearBuffer = false,
                    };
                    var glowA = renderGraph.CreateTexture(gdesc);
                    gdesc.name = "VisorHudGlowB";
                    var glowB = renderGraph.CreateTexture(gdesc);
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(hud, glowA, _mat, 1), passName: "Visor HUD Glow Down");
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(glowA, glowB, _mat, 2), passName: "Visor HUD Glow H");
                    renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(glowB, glowA, _mat, 3), passName: "Visor HUD Glow V");
                    glow = glowA;
                    hasGlow = true;
                }

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Visor HUD Composite", out var data))
                {
                    data.Source = source;
                    data.Hud = hud;
                    data.Glow = glow;
                    data.Mat = _mat;
                    data.HasGlow = hasGlow;
                    data.Probe = probe;
                    data.HasProbe = hasGlow && Probe != null;
                    builder.UseTexture(source);
                    if (hasGlow)
                    {
                        builder.UseTexture(hud);
                        builder.UseTexture(glow);
                    }

                    if (data.HasProbe)
                    {
                        builder.UseTexture(probe);
                    }

                    builder.SetRenderAttachment(dest, 0);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                    {
                        if (d.HasGlow)
                        {
                            RTHandle hudRt = d.Hud, glowRt = d.Glow;
                            d.Mat.SetTexture(HudTexId, hudRt);
                            d.Mat.SetTexture(HudGlowTexId, glowRt);
                        }
                        else
                        {
                            d.Mat.SetTexture(HudGlowTexId, Texture2D.blackTexture);
                        }

                        if (d.HasProbe)
                        {
                            RTHandle probeRt = d.Probe;
                            d.Mat.SetTexture(HudProbeId, probeRt);
                        }
                        else
                        {
                            d.Mat.SetTexture(HudProbeId, Texture2D.blackTexture); // no verdict: leave the HUD as it lies
                        }

                        RTHandle sourceRt = d.Source;
                        Blitter.BlitTexture(ctx.cmd, sourceRt, new Vector4(1f, 1f, 0f, 0f), d.Mat, 0);
                    });
                }

                resources.cameraColor = dest;
            }
        }
    }
}
