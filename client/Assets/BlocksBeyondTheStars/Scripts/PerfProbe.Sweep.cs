// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// <c>-perfSweep</c> (with <c>-perfOutdoor</c>): what each cost-bearing part of the picture costs, in one run. At the
    /// outdoor spot every part is switched off for a few seconds and on again, with a sample of the whole picture before
    /// and after it, so a part is compared with its own neighbours: same place, same warmth of the machine. One run
    /// instead of one per <c>-perfFeature</c> token. The phases are named <c>sweep:base</c> and <c>sweep:&lt;part&gt;</c>; a
    /// part's cost is the mean of the two <c>base</c> samples around it minus its own.
    /// </summary>
    public sealed partial class PerfProbe
    {
        private const float SweepSampleSeconds = 3f;
        private const float SweepSettleSeconds = 1.5f;
        private const float SweepMeshTimeout = 40f; // a part that lives in the chunk meshes builds them all again

        private static bool SweepWanted
            => Array.FindIndex(Environment.GetCommandLineArgs(), a => string.Equals(a, "-perfSweep", StringComparison.OrdinalIgnoreCase)) >= 0;

        private IEnumerator Sweep(GameBootstrap boot, AppShell shell, List<PhaseResult> phases)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cam = ClientSettings.ActiveCameraData;
            if (!SweepWanted || urp == null || cam == null)
            {
                yield break;
            }

            PhaseResult r = null;
            yield return Sample("sweep:base", SweepSampleSeconds, x => r = x);
            phases.Add(r);
            foreach (var (name, set) in SweepParts(shell.Settings, urp, cam))
            {
                set(false);
                yield return SettleSweep(boot);
                yield return Sample("sweep:" + name, SweepSampleSeconds, x => r = x);
                phases.Add(r);
                set(true);
                yield return SettleSweep(boot);
                yield return Sample("sweep:base", SweepSampleSeconds, x => r = x);
                phases.Add(r);
            }
        }

        /// <summary>Waits until the chunk meshes a switch asked for are in, then a moment more.</summary>
        private static IEnumerator SettleSweep(GameBootstrap boot)
        {
            yield return new WaitForSecondsRealtime(0.3f); // the meshes are asked for a few frames after the switch
            float until = Time.realtimeSinceStartup + SweepMeshTimeout;
            while (boot.PendingMeshCount > 0 && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            yield return new WaitForSecondsRealtime(SweepSettleSeconds);
        }

        /// <summary>The parts of the active preset with their switch: false takes the part away, true brings it back.</summary>
        private static IEnumerable<(string Name, Action<bool> Set)> SweepParts(
            ClientSettings s, UniversalRenderPipelineAsset urp, UniversalAdditionalCameraData cam)
        {
            float scale = urp.renderScale;
            int samples = urp.msaaSampleCount;
            yield return ("halfpixels", on => urp.renderScale = on ? scale : scale * 0.7071f); // how much hangs on the pixel count
            yield return ("msaa", on => urp.msaaSampleCount = on ? samples : 1);
            yield return ("post", on => cam.renderPostProcessing = on);
            if (!IndirectLight.Active) // taking its renderer away behind its back breaks Unity's traced light for good; that one has a part of its own
            {
                yield return ("ssao", on => { if (on) { s.ApplyCameraLook(); } else { cam.SetRenderer(1); } });
            }

            Light sun = SunLight();
            LightShadows shadows = sun != null ? sun.shadows : LightShadows.None;
            yield return ("sunshadow", on => { if (sun != null) { sun.shadows = on ? shadows : LightShadows.None; } });
            yield return ("sunshadow16", on => LookProbe.SunShadowPipelineQuality = !on);
            yield return ("grassshadow", on => LookProbe.GrassShadowSingle = !on);
            yield return ("nearshadows", on => LookProbe.NearShadowsOff = !on);
            yield return ("crowns", on => LookProbe.CrownsOff = !on);
            yield return ("clumps", on => LookProbe.ClumpsOff = !on);
            yield return ("plants", on => LookProbe.PlantsOff = !on);
            yield return ("dof", on => LookProbe.FocusBlurOff = !on);
            yield return ("glows", on => LookProbe.GlowsOff = !on);
            yield return ("ranges", on => LookProbe.RangesOff = !on);
            yield return ("clouds", on => LookProbe.CloudsOff = !on);
            yield return ("edgelight", on => LookProbe.EdgeLightOff = !on);
            yield return ("figurelight", on => LookProbe.FigureLightOff = !on);
            yield return ("neardetail", on => LookProbe.NearDetailOff = !on);
            yield return ("shallows", on => LookProbe.ShallowsOff = !on);
            yield return ("bigplanet", on => LookProbe.BigPlanetOff = !on);
            yield return ("coolshade", on => GameLook.CoolShadeOff = !on);
            yield return ("meltlight", on => GameLook.MeltLightOff = !on);
            yield return ("highlights", on => GameLook.HighlightsOff = !on);
            yield return ("space", on => SpaceLook.Off = !on);
            yield return ("calmcorners", on => SsaoResolution.FormerPattern = !on);
            yield return ("brightglows", on => GameLook.BrightGlowsOff = !on);
            yield return ("calmjoints", on => GameLook.CalmJointsOff = !on);
            yield return ("patches", on => GameLook.GroundPatchesOff = !on);
            yield return ("metalwear", on => GameLook.MetalWearOff = !on);
            yield return ("growth", on => GameLook.GrowthOff = !on);
            yield return ("push", on => GameLook.PushOff = !on);
            yield return ("water", on => WaterLook.SurfaceOff = !on);
            yield return ("cleanair", on => AirLook.AirOff = !on);
            yield return ("rangelayers", on => AirLook.RangeLayersOff = !on);
            yield return ("cloudlight", on => AirLook.CloudLightOff = !on);
            yield return ("nightrim", on => AirLook.NightRimOff = !on);
            yield return ("thinglow", on => AirLook.ThinGlowOff = !on);
            foreach (var part in HighDetailParts(s))
            {
                yield return part;
            }
        }

        private static IEnumerable<(string Name, Action<bool> Set)> HighDetailParts(ClientSettings s)
        {
            if (!HighDetails.Active)
            {
                yield break;
            }

            void Push()
            {
                HighDetails.Configure(s);
                s.ApplyCameraLook();
            }

            if (s.HighRelief) { yield return ("relief", on => { s.HighRelief = on; Push(); }); }
            if (s.HighGrass) { yield return ("grass", on => { s.HighGrass = on; Push(); }); }
            if (s.HighFlowers) { yield return ("flowers", on => { s.HighFlowers = on; Push(); }); }
            if (s.HighDecals) { yield return ("decals", on => { s.HighDecals = on; Push(); }); }
            if (s.HighVolumetricLight) { yield return ("volumetric", on => { s.HighVolumetricLight = on; Push(); }); }
            if (s.HighLampShadows) { yield return ("lampshadows", on => { s.HighLampShadows = on; Push(); }); }
            if (s.HighIndirectLight) { yield return ("traced", on => { s.HighIndirectLight = on; Push(); }); }
        }

        private static Light SunLight()
        {
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (light.type == LightType.Directional && light.shadows != LightShadows.None)
                {
                    return light;
                }
            }

            return null;
        }
    }
}
