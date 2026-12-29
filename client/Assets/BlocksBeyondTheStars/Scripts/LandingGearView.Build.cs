// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The objects of a ship's struts, ramp and ladder, and how a share of the way out looks (<see cref="LandingGearPose"/>).</summary>
    public sealed partial class LandingGearView
    {
        private const int DefaultHull = 0xD1D6E0;
        private const float RampWalkDepth = 0.3f; // the collider reaches under the plate: a thin one lets a fast fall through

        /// <summary>How much of the gear is drawn; the order is the cost.</summary>
        private enum Detail : byte
        {
            /// <summary>Potato: a post per leg and a bare ramp, no movement.</summary>
            Box,

            /// <summary>Low, browser, phone and tablet: square legs on a plate, a bare ramp.</summary>
            Plain,

            /// <summary>Medium: round pistons and feet, a ramp with rails, shadows.</summary>
            Round,

            /// <summary>High: the same, and two rods carry the ramp.</summary>
            Fine,
        }

        private sealed class Strut
        {
            public GearStrut Plan;
            public Transform Sleeve, Rod, Foot;
        }

        private sealed class Ramp
        {
            public GearSlope Plan;
            public Transform Edge;  // at the hatch, turned the way the ramp goes
            public Transform Plate;
            public Transform[] Rods;
        }

        private readonly LandingGearMeshes _meshes = new LandingGearMeshes();
        private readonly Dictionary<(int Hull, bool Plate), Material> _paint = new Dictionary<(int Hull, bool Plate), Material>();
        private Texture2D _tile;

        private static Detail DetailNow()
        {
            if (FxKit.Preset == QualityPreset.Potato)
            {
                return Detail.Box;
            }

            return ClientSettings.FarViewLightDevice || FxKit.Preset == QualityPreset.Low ? Detail.Plain
                : FxKit.Preset == QualityPreset.Medium ? Detail.Round
                : Detail.Fine;
        }

        /// <summary>Builds a ship's gear anew at the detail of this moment. An empty gear has no object at all.</summary>
        private void Build(Gear gear)
        {
            Drop(gear);
            gear.Struts.Clear();
            gear.Ramps.Clear();
            gear.Ladders.Clear();
            gear.Walk = null;
            gear.Posed = false;
            if (gear.Plan.IsEmpty)
            {
                return;
            }

            gear.Root = new GameObject("LandingGear");
            gear.Root.transform.SetParent(transform, false);
            gear.Walk = new GameObject("RampWalk");
            gear.Walk.transform.SetParent(gear.Root.transform, false);
            var legs = Paint(gear.Model.Hull, 0.5f, tiled: false);
            var plate = Paint(gear.Model.Hull, 0.8f, tiled: true);
            foreach (var strut in gear.Plan.Struts)
            {
                gear.Struts.Add(BuildStrut(gear.Root.transform, strut, legs));
            }

            foreach (var slope in gear.Plan.Slopes)
            {
                gear.Ramps.Add(BuildRamp(gear, slope, plate, legs));
            }

            foreach (var ladder in gear.Plan.Ladders)
            {
                var at = Part("Ladder", gear.Root.transform, _meshes.Ladder(ladder.Count), legs);
                at.localPosition = new Vector3(ladder.X, ladder.Top, ladder.Z);
                at.localRotation = Quaternion.LookRotation(new Vector3(ladder.OutX, 0f, ladder.OutZ));
                gear.Ladders.Add(at);
            }

            gear.Root.SetActive(false); // until it has its place
        }

        private Strut BuildStrut(Transform root, GearStrut plan, Material paint)
        {
            bool round = _detail >= Detail.Round;
            var strut = new Strut { Plan = plan, Sleeve = Part("Leg", root, round ? _meshes.Piston : _meshes.Box, paint) };
            if (_detail != Detail.Box)
            {
                strut.Rod = Part("Rod", root, round ? _meshes.Piston : _meshes.Box, paint);
                strut.Foot = Part("Foot", root, round ? _meshes.Piston : _meshes.Box, paint);
            }

            return strut;
        }

        private Ramp BuildRamp(Gear gear, GearSlope plan, Material plate, Material rods)
        {
            var way = Quaternion.LookRotation(new Vector3(plan.OutX, 0f, plan.OutZ));
            var edge = new GameObject("Ramp").transform;
            edge.SetParent(gear.Root.transform, false);
            edge.localPosition = new Vector3(plan.X, plan.Y, plan.Z);
            edge.localRotation = way;
            var ramp = new Ramp
            {
                Plan = plan,
                Edge = edge,
                Plate = Part("Plate", edge, _meshes.Ramp(plan.Width, plan.Steps, rails: _detail >= Detail.Round), plate),
                Rods = _detail == Detail.Fine
                    ? new[] { Part("RodLeft", edge, _meshes.Piston, rods), Part("RodRight", edge, _meshes.Piston, rods) }
                    : System.Array.Empty<Transform>(),
            };

            // The place to walk lies still while the plate comes down.
            var walk = new GameObject("Slope");
            walk.transform.SetParent(gear.Walk.transform, false);
            walk.transform.localPosition = edge.localPosition;
            walk.transform.localRotation = way * Quaternion.Euler(LandingGearPose.RampDegrees, 0f, 0f);
            var box = walk.AddComponent<BoxCollider>();
            box.size = new Vector3(plan.Width, RampWalkDepth, plan.Length);
            box.center = new Vector3(0f, -RampWalkDepth * 0.5f, plan.Length * 0.5f);
            return ramp;
        }

        private Transform Part(string name, Transform parent, Mesh mesh, Material paint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = _detail >= Detail.Round ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Shows a gear with its legs and its ramp out by these shares, the legs given by <paramref name="press"/> blocks.</summary>
        private void Pose(Gear gear, float legs, float ramp, float press)
        {
            bool shown = gear.Stage != Stage.Waiting, firm = Firm(gear);
            if (gear.Root.activeSelf != shown)
            {
                gear.Root.SetActive(shown);
            }

            if (gear.Walk.activeSelf != firm)
            {
                gear.Walk.SetActive(firm);
            }

            if (gear.Posed && gear.Legs == legs && gear.RampShare == ramp && gear.Press == press)
            {
                return; // almost every frame of a ship that just stands there
            }

            (gear.Posed, gear.Legs, gear.RampShare, gear.Press) = (true, legs, ramp, press);
            foreach (var strut in gear.Struts)
            {
                PoseStrut(strut, LandingGearPose.Leg(strut.Plan.Length, legs, press));
            }

            foreach (var one in gear.Ramps)
            {
                PoseRamp(one, ramp);
            }

            foreach (var ladder in gear.Ladders)
            {
                Stretch(ladder, new Vector3(1f, LandingGearPose.RampReach(ramp), 1f));
            }
        }

        private void PoseStrut(Strut strut, GearLegShape shape)
        {
            if (_detail == Detail.Box)
            {
                Column(strut.Sleeve, strut.Plan, 0f, shape.Sole, 0.16f);
                return;
            }

            Column(strut.Sleeve, strut.Plan, 0f, shape.Sleeve, 0.19f);
            Column(strut.Rod, strut.Plan, shape.Sleeve, shape.Ankle, 0.11f);
            Column(strut.Foot, strut.Plan, shape.Ankle, shape.Sole, 0.42f);
        }

        /// <summary>One upright piece of a leg between two heights below its top edge.</summary>
        private static void Column(Transform part, GearStrut plan, float from, float to, float half)
        {
            part.localPosition = new Vector3(plan.X, plan.Top + from, plan.Z);
            Stretch(part, new Vector3(half, from - to, half));
        }

        private static void PoseRamp(Ramp ramp, float share)
        {
            float reach = LandingGearPose.RampReach(share);
            float tilt = LandingGearPose.RampTilt(share);
            ramp.Plate.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            Stretch(ramp.Plate, new Vector3(1f, 1f, reach));
            float hold = LandingGearPose.RodHold(ramp.Plan.Length) * reach;
            for (int i = 0; i < ramp.Rods.Length; i++)
            {
                float side = (i == 0 ? -1f : 1f) * (ramp.Plan.Width * 0.5f - 0.15f);
                var hull = new Vector3(side, -LandingGearPose.RodTop, 0f);
                var plate = ramp.Plate.localRotation * new Vector3(side, -LandingGearPose.PlateThickness, hold);
                ramp.Rods[i].localPosition = hull;
                ramp.Rods[i].localRotation = Quaternion.FromToRotation(Vector3.down, plate - hull);
                Stretch(ramp.Rods[i], new Vector3(0.05f, share > 0f ? Vector3.Distance(hull, plate) : 0f, 0.05f));
            }
        }

        /// <summary>Scales a part; one that has no size left is not drawn.</summary>
        private static void Stretch(Transform part, Vector3 size)
        {
            bool seen = size.y > 0.001f && size.z > 0.001f;
            if (part.gameObject.activeSelf != seen)
            {
                part.gameObject.SetActive(seen);
            }

            if (seen)
            {
                part.localScale = size;
            }
        }

        /// <summary>The hull's paint, darker; the ramp also carries a metal tile so that it reads as something to step on.</summary>
        private Material Paint(int hull, float shade, bool tiled)
        {
            int rgb = hull != 0 ? hull : DefaultHull;
            var colour = new Color(((rgb >> 16) & 0xFF) / 255f * shade, ((rgb >> 8) & 0xFF) / 255f * shade, (rgb & 0xFF) / 255f * shade);
            if (!_paint.TryGetValue((rgb, tiled), out var paint) || paint == null)
            {
                if (tiled && _tile == null)
                {
                    _tile = ModelKit.LoadTex("iron_wall");
                }

                paint = ModelKit.Lit(colour, tiled ? _tile : null, Vector2.one);
                ModelGloss.Apply(paint, ModelGloss.PaintedMetal);
                _paint[(rgb, tiled)] = paint;
            }

            return paint;
        }

        private void ReleasePaint()
        {
            foreach (var paint in _paint.Values)
            {
                Destroy(paint);
            }

            _paint.Clear();
            if (_tile != null)
            {
                Destroy(_tile);
                _tile = null;
            }
        }
    }
}
