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
    /// <c>-perfSweep [list]</c> (with <c>-perfOutdoor</c>): what each cost-bearing part of the picture costs, in one run. At the
    /// outdoor spot every part is switched off for a few seconds and on again, with a sample of the whole picture before
    /// and after it, so a part is compared with its own neighbours: same place, same warmth of the machine. One run
    /// instead of one per <c>-perfFeature</c> token. The phases are named <c>sweep:base</c> and <c>sweep:&lt;part&gt;</c>; a
    /// part's cost is the mean of the two <c>base</c> samples around it minus its own. The list names single parts, a dot joins
    /// parts that are switched together, <c>medium</c> stands for <see cref="SweepPlan.MediumList"/>, and
    /// <c>-perfSweepRounds &lt;n&gt;</c> measures it several times (<see cref="SweepPlan"/>). While it runs the weather, the hour
    /// and the player are held (PerfProbe.SweepScene.cs), and a table of the costs closes the report.
    /// </summary>
    public sealed partial class PerfProbe
    {
        private const float SweepSampleSeconds = 3f;
        private const float SweepSettleSeconds = 1.5f;
        private const float SweepMeshTimeout = 40f; // a part that lives in the chunk meshes builds them all again
        private const float SweepWarmUpSeconds = 0.5f;
        private const string SweepBase = "sweep:base";

        private IEnumerator Sweep(GameBootstrap boot, AppShell shell, List<PhaseResult> phases)
        {
            var args = Environment.GetCommandLineArgs();
            string list = SweepPlan.ListFrom(args);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cam = ClientSettings.ActiveCameraData;
            if (list == null || urp == null || cam == null)
            {
                yield break;
            }

            var names = new List<string>();
            var parts = new Dictionary<string, Action<bool>>();
            foreach (var (name, set) in AllSweepParts(shell.Settings, urp, cam))
            {
                if (!_lookOff.Contains(name)) // bringing it back after its sample would undo the run's own -lookOff
                {
                    names.Add(name);
                    parts[name] = set;
                }
            }

            var skipped = new List<string>();
            var plan = SweepPlan.Parse(list, names, skipped);
            if (skipped.Count > 0)
            {
                Debug.LogWarning($"[PerfProbe] Sweep: skipped {string.Join(", ", skipped)} (no such part on this preset, or off by -lookOff).");
            }

            int rounds = SweepPlan.RoundsFrom(args);
            Debug.Log($"[PerfProbe] Sweep: {plan.Count} parts, {rounds} round(s).");
            var scene = new SweepScene(boot, _outdoorSpot);
            yield return scene.Hold();
            if (list.Length > 0)
            {
                yield return WarmUpSweep(boot, plan, parts);
            }

            yield return RunSweep(boot, scene, plan, parts, rounds, phases);
            yield return scene.Release();
        }

        /// <summary>Every part of the plan off and on once, unmeasured: the first use of a keyword or of an MSAA count can build
        /// pipelines, and that hitch must not fall into a sample.</summary>
        private static IEnumerator WarmUpSweep(GameBootstrap boot, List<SweepPlan.Entry> plan, Dictionary<string, Action<bool>> parts)
        {
            foreach (var entry in plan)
            {
                SwitchSweep(entry, parts, on: false);
                yield return new WaitForSecondsRealtime(SweepWarmUpSeconds);
                SwitchSweep(entry, parts, on: true);
                yield return null;
            }

            yield return SettleSweep(boot);
        }

        private IEnumerator RunSweep(GameBootstrap boot, SweepScene scene, List<SweepPlan.Entry> plan,
            Dictionary<string, Action<bool>> parts, int rounds, List<PhaseResult> phases)
        {
            var readings = new List<SweepPlan.Reading>();
            PhaseResult before = null, without = null, after = null;
            yield return SampleSweep(SweepBase, scene, phases, x => before = x);
            for (int round = 1; round <= rounds && !scene.PlayerLeft; round++)
            {
                if (round > 1)
                {
                    yield return scene.NextRound();
                }

                foreach (int i in SweepPlan.Order(plan.Count, round))
                {
                    SwitchSweep(plan[i], parts, on: false);
                    yield return SettleSweep(boot);
                    yield return SampleSweep("sweep:" + plan[i].Name, scene, phases, x => without = x);
                    SwitchSweep(plan[i], parts, on: true); // before the way out: a stopped sweep leaves nothing switched off
                    if (scene.PlayerLeft)
                    {
                        break;
                    }

                    yield return SettleSweep(boot);
                    yield return SampleSweep(SweepBase, scene, phases, x => after = x);
                    if (scene.PlayerLeft)
                    {
                        break;
                    }

                    readings.Add(new SweepPlan.Reading(plan[i].Name, SweepTimes(before), SweepTimes(without), SweepTimes(after)));
                    before = after;
                }
            }

            _sweepCosts = SweepPlan.Costs(readings);
        }

        /// <summary>One sample. It is kept but marked when the player is no longer at the spot, and the sweep ends with it.</summary>
        private IEnumerator SampleSweep(string name, SweepScene scene, List<PhaseResult> phases, Action<PhaseResult> done)
        {
            PhaseResult r = null;
            yield return Sample(name, SweepSampleSeconds, x => r = x);
            if (!scene.StillThere())
            {
                r.name += " (invalid)";
                Debug.LogWarning("[PerfProbe] sweep stopped: the player left the spot");
            }

            phases.Add(r);
            done(r);
        }

        private static (float Gpu, float Main) SweepTimes(PhaseResult r) => (r.gpuP50Ms, r.cpuMainP50Ms);

        private static void SwitchSweep(SweepPlan.Entry entry, Dictionary<string, Action<bool>> parts, bool on)
        {
            foreach (string part in entry.Parts)
            {
                parts[part](on);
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

        private static List<(string Name, Action<bool> Set)> AllSweepParts(
            ClientSettings s, UniversalRenderPipelineAsset urp, UniversalAdditionalCameraData cam)
        {
            var parts = new List<(string Name, Action<bool> Set)>(PipelineParts(s, urp, cam));
            parts.AddRange(DrawerParts());
            parts.AddRange(LookParts());
            parts.AddRange(HighDetailParts(s));
            parts.AddRange(RoundThreeParts(urp));
            return parts;
        }

        /// <summary>The parts of the picture as a whole: pixels, edges, post-processing and shadows. This and the lists below hold the parts of
        /// the active preset with their switch: false takes the part away, true brings it back.</summary>
        private static IEnumerable<(string Name, Action<bool> Set)> PipelineParts(
            ClientSettings s, UniversalRenderPipelineAsset urp, UniversalAdditionalCameraData cam)
        {
            float scale = urp.renderScale;
            int samples = urp.msaaSampleCount;
            var filter = urp.upscalingFilter;
            var smoothing = cam.antialiasing;
            yield return ("halfpixels", on => urp.renderScale = on ? scale : scale * 0.7071f); // how much hangs on the pixel count
            yield return ("scale075", on => // as the calibration draws it on a slow card, with the pass that sharpens it
            {
                urp.renderScale = on ? scale : scale * 0.75f;
                urp.upscalingFilter = on ? filter : UpscalingFilterSelection.FSR;
            });
            if (samples > 1) // Medium smooths its edges with SMAA alone: nothing to take away there
            {
                yield return ("msaa", on => urp.msaaSampleCount = on ? samples : 1);
            }

            yield return ("smaa", on => cam.antialiasing = on ? smoothing : AntialiasingMode.None);
            yield return ("post", on => cam.renderPostProcessing = on);
            if (!IndirectLight.Active) // taking its renderer away behind its back breaks Unity's traced light for good; that one has a part of its own
            {
                yield return ("ssao", on => { if (on) { ApplyLookOnly(s); } else { cam.SetRenderer(1); } });
            }

            Light sun = SunLight();
            LightShadows shadows = sun != null ? sun.shadows : LightShadows.None;
            yield return ("sunshadow", on => { if (sun != null) { sun.shadows = on ? shadows : LightShadows.None; } });
            yield return ("sunshadow16", on => LookProbe.SunShadowPipelineQuality = !on);
            yield return ("grassshadow", on => LookProbe.GrassShadowSingle = !on);
        }

        /// <summary>What <see cref="LookProbe"/> can leave out.</summary>
        private static IEnumerable<(string Name, Action<bool> Set)> DrawerParts()
        {
            yield return ("nearshadows", on => LookProbe.NearShadowsOff = !on);
            yield return ("crowns", on => LookProbe.CrownsOff = !on);
            yield return ("clumps", on => LookProbe.ClumpsOff = !on);
            yield return ("plants", on => LookProbe.PlantsOff = !on);
            if (GameLook.FocusBlur) // High only
            {
                yield return ("dof", on => LookProbe.FocusBlurOff = !on);
            }

            var sky = FindAnyObjectByType<Sky>();
            if (sky != null && sky.DistanceSoftEnabled) // the blur pass of the far haze: High only
            {
                yield return ("softdist", on => sky.DistanceSoftEnabled = on);
            }

            yield return ("glows", on => LookProbe.GlowsOff = !on);
            yield return ("ranges", on => LookProbe.RangesOff = !on);
            yield return ("clouds", on => LookProbe.CloudsOff = !on);
            yield return ("edgelight", on => LookProbe.EdgeLightOff = !on);
            yield return ("figurelight", on => LookProbe.FigureLightOff = !on);
            yield return ("neardetail", on => LookProbe.NearDetailOff = !on);
            if (FxKit.Preset == QualityPreset.Medium) // High has no tufts, and the short versions are not built together with its traced light
            {
                yield return ("crownmid", on => LookProbe.CrownMidOff = !on);
                yield return ("fineblocks", on => LookProbe.FineBlocksOff = !on);
                yield return ("middleblocks", on => LookProbe.MiddleBlocksOff = !on); // High's shader version, for the same picture
            }

            yield return ("treeedge", on => LookProbe.TreeEdgeOff = !on);
            yield return ("shallows", on => LookProbe.ShallowsOff = !on);
            yield return ("bigplanet", on => LookProbe.BigPlanetOff = !on);
        }

        /// <summary>The parts of the look with a switch of their own.</summary>
        private static IEnumerable<(string Name, Action<bool> Set)> LookParts()
        {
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
        }

        /// <summary>The third round of the look. Each package has one line here and the same token in <see cref="LookProbe.SwitchOff"/>;
        /// a switch that is only read when a mesh or a figure is built does not belong here (compare two runs with -lookOff).</summary>
        private static IEnumerable<(string Name, Action<bool> Set)> RoundThreeParts(UniversalRenderPipelineAsset urp)
        {
            yield return ("surfaceforms", on => SurfaceForms.Off = !on);
            yield return ("growthforms", on => LookProbe.GrowthFormsOff = !on);
            yield return ("lakeice", on => WaterLook.LakeIceOff = !on);
            yield return ("frostpoints", on => WaterLook.FrostPointsOff = !on);
            yield return ("smallmoons", on => LookProbe.SmallMoonsOff = !on);
            // Next package: one line here. Not the cabin's lamps: the sweep stands outdoors, where no cabin is lit (compare two runs aboard). Not the
            // weather's particles either (it holds clear weather), nor the far trees and the small creatures, which are built anew at a switch.

            float reach = urp.shadowDistance;
            if (reach > 50f) // High's reach against Medium's; the rule for shadow-only chunks reads the value every time
            {
                yield return ("shadow50", on => urp.shadowDistance = on ? reach : 50f);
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
                ApplyLookOnly(s);
            }

            if (s.HighRelief) { yield return ("relief", on => { s.HighRelief = on; Push(); }); }
            if (s.HighGrass) { yield return ("grass", on => { s.HighGrass = on; Push(); }); }
            if (s.HighFlowers) { yield return ("flowers", on => { s.HighFlowers = on; Push(); }); }
            if (s.HighDecals) { yield return ("decals", on => { s.HighDecals = on; Push(); }); }
            if (s.HighVolumetricLight) { yield return ("volumetric", on => { s.HighVolumetricLight = on; Push(); }); }
            if (s.HighLampShadows) { yield return ("lampshadows", on => { s.HighLampShadows = on; Push(); }); }
            if (s.HighIndirectLight) { yield return ("traced", on => { s.HighIndirectLight = on; Push(); }); }
        }

        /// <summary>The camera's look back from the settings, with the run's own edge samples and shadow reach left as they are
        /// (<c>-perfFeature msaa=…,shadowdist=…</c>, or a part that is switched off right now).</summary>
        private static void ApplyLookOnly(ClientSettings settings)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            int samples = urp != null ? urp.msaaSampleCount : 1;
            float reach = urp != null ? urp.shadowDistance : 0f;
            settings.ApplyCameraLook();
            if (urp != null)
            {
                urp.msaaSampleCount = samples;
                urp.shadowDistance = reach;
            }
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
