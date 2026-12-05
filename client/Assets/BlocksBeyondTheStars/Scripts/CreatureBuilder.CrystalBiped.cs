// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Dignarkdinner (#4275, a blue crystal being designed by Ben from the school club) — the crystal biped body plan on the
    /// biped's two-legged rig, so <see cref="CreatureAnimator"/> walks its legs and swings its arms against them like any biped.
    /// ONE faceted body that is also the head (no neck, no separate head — the two small dark eyes sit on its front), a stepped
    /// crown of five crystal spikes on top (the middle one tallest), a hexagonal crystal plate on each shoulder (three stacked
    /// bands), two hanging arms of tapering shards and two block feet. Light blue (the species colour) with dark blue parts (its
    /// belly colour) and a faint glow. Every share comes from <see cref="CrystalBipedRules"/>, the rules the server measures the
    /// body height and footprint by; the standing height is the drawn size in blocks.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>The eyes: a very dark blue, never pure black.</summary>
        private static readonly Color CrystalEyeColor = new Color(0.05f, 0.07f, 0.16f);

        /// <summary>The crown's spike heights left to right, as shares of the size — stepped up to the tallest in the middle.</summary>
        private static readonly float[] CrystalSpikeShares = { 0.08f, 0.14f, CrystalBipedRules.CrownShare, 0.14f, 0.08f };

        /// <summary>The materials of one crystal build: the light crystal, the dark blue parts, the bright spike tips, the eyes.</summary>
        private sealed class CrystalMats
        {
            public Material Light, Dark, Bright, Eye;
        }

        /// <summary>Builds the Dignarkdinner: body, crown, eyes, shoulder plates, arms and legs, the faint glow, then hands the rig
        /// to the animator as a two-legged, two-armed body without a head of its own.</summary>
        private void BuildCrystalBiped(GameObject root, NetCreature c)
        {
            float s = CrystalBipedRules.DrawnSize(c.Size);
            var mood = MoodOf(c, 0.12f, true, true); // only a hint of the hostile red: the crystal stays blue
            NewCoat(c, mood, 1.6f, 1.4f);
            Color light = mood.Tint(Rgb(c.ColorRgb)) * mood.Dim;
            var m = new CrystalMats
            {
                Light = _coat.Mat(CoatPart.Torso),
                Dark = _coat.Mat(CoatPart.Belly),
                Bright = Lit(Color.Lerp(light, Color.white, 0.35f), HideOr("crystalline")),
                Eye = Lit(CrystalEyeColor, null),
            };
            _bodyMat = m.Light;

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);
            float legH = s * CrystalBipedRules.LegShare;
            float bodyH = s * CrystalBipedRules.BodyShare;
            float shoulderY = legH + bodyH * CrystalBipedRules.ShoulderShare;
            AddCrystalBody(body.transform, s, legH, bodyH, m);
            AddCrystalCrown(body.transform, s, legH + bodyH, m);
            AddCrystalEyes(body.transform, s, legH + bodyH * 0.72f, m);
            AddCrystalShoulderPlates(body.transform, s, shoulderY, m);
            AddCrystalArms(body.transform, s, shoulderY, m);
            for (int side = 0; side < 2; side++)
            {
                float x = (side == 0 ? -1f : 1f) * s * 0.11f;
                _legs.Add(AddCrystalLeg(body.transform, side, new Vector3(x, legH, 0f), legH, s * 0.13f, m));
            }

            AddCrystalGlow(c, body.transform, legH + bodyH * 0.5f, s);

            _headPivot = null; // the body IS the head: the animator gets no head to turn away from it
            int idh = CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed);
            var rig = Describe(c, body.transform, 0.5f * s, legH, idh);
            rig.Arms = _arms.ToArray();
            var anim = root.AddComponent<CreatureAnimator>();
            anim.Init(rig);
        }

        /// <summary>The faceted body: a core and two crossing slabs (seen from above the three read as an octagon, so the body has
        /// facets instead of a box's corners), a dark step into the hips, a narrower brow under the crown, and a dark facet down
        /// the front and on the back.</summary>
        private void AddCrystalBody(Transform body, float s, float legH, float bodyH, CrystalMats m)
        {
            float w = s * CrystalBipedRules.BodyWidthShare, d = s * CrystalBipedRules.BodyDepthShare;
            float y = legH + bodyH * 0.5f;
            AddPartTo(body, "Core", new Vector3(0f, y, 0f), new Vector3(w * 0.8f, bodyH, d * 0.8f), m.Light);
            AddPartTo(body, "FacetWide", new Vector3(0f, y - bodyH * 0.04f, 0f), new Vector3(w, bodyH * 0.84f, d * 0.62f), m.Light);
            AddPartTo(body, "FacetDeep", new Vector3(0f, y + bodyH * 0.02f, 0f), new Vector3(w * 0.62f, bodyH * 0.92f, d), m.Light);
            AddPartTo(body, "Hips", new Vector3(0f, legH + s * 0.02f, 0f), new Vector3(w * 0.7f, s * 0.06f, d * 0.7f), m.Dark);
            AddPartTo(body, "Brow", new Vector3(0f, legH + bodyH + s * 0.015f, 0f), new Vector3(w * 0.6f, s * 0.04f, d * 0.6f), m.Light);
            AddPartTo(body, "FrontFacet", new Vector3(0f, y - bodyH * 0.12f, d * 0.5f + s * 0.006f),
                new Vector3(w * 0.34f, bodyH * 0.5f, s * 0.02f), m.Dark);
            AddPartTo(body, "BackFacet", new Vector3(0f, y, -d * 0.5f - s * 0.006f), new Vector3(w * 0.5f, bodyH * 0.6f, s * 0.02f), m.Dark);
        }

        /// <summary>The crown: five spikes in a row across the top, stepped up to the middle one (the tallest,
        /// <see cref="CrystalBipedRules.CrownShare"/> of the size, the top of the body's height). Each spike is a wide foot in the
        /// crystal colour under a narrow bright tip, so it reads as a point.</summary>
        private void AddCrystalCrown(Transform body, float s, float topY, CrystalMats m)
        {
            for (int i = 0; i < CrystalSpikeShares.Length; i++)
            {
                float h = s * CrystalSpikeShares[i];
                float x = (i - CrystalSpikeShares.Length / 2) * s * 0.075f;
                float w = s * (i == CrystalSpikeShares.Length / 2 ? 0.075f : 0.06f);
                float foot = h * 0.6f;
                AddPartTo(body, "Spike" + i, new Vector3(x, topY + foot * 0.5f, 0f), new Vector3(w, foot, w), m.Light);
                AddPartTo(body, "SpikeTip" + i, new Vector3(x, topY + foot + (h - foot) * 0.5f, 0f), new Vector3(w * 0.5f, h - foot, w * 0.5f), m.Bright);
            }
        }

        /// <summary>Two small dark eyes on the body's front, each with a lid the animator closes for a blink. They hang on a face
        /// pivot that is never handed over as a head, so they never turn away from the body.</summary>
        private void AddCrystalEyes(Transform body, float s, float eyeY, CrystalMats m)
        {
            _headPivot = NewPivot(body, "Face", new Vector3(0f, eyeY, s * CrystalBipedRules.BodyDepthShare * 0.5f));
            float eye = s * 0.07f;
            for (int side = 0; side < 2; side++)
            {
                var pos = new Vector3((side == 0 ? -1f : 1f) * s * 0.075f, 0f, eye * 0.3f);
                AddPartTo(_headPivot, "Eye" + side, pos, new Vector3(eye, eye * 1.15f, eye * 0.7f), m.Eye);
                AddEyelid(pos, eye, m.Light);
            }
        }

        /// <summary>A large crystal plate on each shoulder: three stacked bands — full width, two thirds, one third, each a little
        /// taller — that read as a hexagon standing upright and facing forward, with a dark facet in its middle. The plate sits on
        /// the body (not on the arm, so it stays put while the arm swings), tilted a little outward like a pauldron. Its outer edge
        /// is the widest part of the body (<see cref="CrystalBipedRules.FootprintShare"/>).</summary>
        private void AddCrystalShoulderPlates(Transform body, float s, float shoulderY, CrystalMats m)
        {
            float r = s * CrystalBipedRules.PlateRadiusShare;
            float halfW = r * 0.866f; // a pointy-top hexagon is √3·r wide
            float t = s * 0.05f;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                var plate = NewPivot(body, side == 0 ? "ShoulderPlateL" : "ShoulderPlateR",
                    new Vector3(sx * s * CrystalBipedRules.PlateOffsetShare, shoulderY + s * 0.06f, 0f));
                plate.localRotation = Quaternion.Euler(0f, 0f, -sx * 16f); // the top leans out, away from the body
                AddPartTo(plate, "Band0", Vector3.zero, new Vector3(2f * halfW, r, t), m.Light);
                AddPartTo(plate, "Band1", Vector3.zero, new Vector3(2f * halfW * 0.66f, r * 1.5f, t * 0.96f), m.Light);
                AddPartTo(plate, "Band2", Vector3.zero, new Vector3(2f * halfW * 0.33f, r * 2f, t * 0.92f), m.Light);
                AddPartTo(plate, "PlateFacet", new Vector3(0f, 0f, t * 0.5f), new Vector3(halfW * 0.7f, r * 0.7f, t * 0.3f), m.Dark);
            }
        }

        /// <summary>Two hanging arms of tapering shards — a dark upper shard, an elbow, a light lower shard and a bright narrow tip —
        /// under the shoulder plates. Registered as <see cref="ArmRig"/>s, so the animator swings them against the legs while it
        /// walks.</summary>
        private void AddCrystalArms(Transform body, float s, float shoulderY, CrystalMats m)
        {
            float len = s * CrystalBipedRules.ArmShare;
            float upper = len * 0.45f, lower = len * 0.35f, tip = len - upper - lower;
            float thick = s * 0.09f;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                var shoulder = NewPivot(body, side == 0 ? "ArmL" : "ArmR", new Vector3(sx * s * 0.27f, shoulderY, 0f));
                AddPartTo(shoulder, "UpperShard", new Vector3(0f, -upper * 0.5f, 0f), new Vector3(thick, upper, thick), m.Dark);
                var elbow = NewPivot(shoulder, "Elbow", new Vector3(0f, -upper, 0f));
                AddPartTo(elbow, "LowerShard", new Vector3(0f, -lower * 0.5f, 0f), new Vector3(thick * 0.75f, lower, thick * 0.75f), m.Light);
                AddPartTo(elbow, "TipShard", new Vector3(0f, -lower - tip * 0.5f, 0f), new Vector3(thick * 0.45f, tip, thick * 0.45f), m.Bright);
                shoulder.localRotation = Quaternion.Euler(0f, 0f, sx * 5f); // the arms hang a touch away from the body
                _arms.Add(new ArmRig
                {
                    Shoulder = shoulder,
                    Elbow = elbow,
                    Side = side,
                    ShoulderRest = shoulder.localRotation,
                    ElbowRest = elbow.localRotation,
                });
            }
        }

        /// <summary>One jointed crystal leg — the same hip → knee → foot pivots as <see cref="AddLeg"/> (so the gait and the foot
        /// planner drive it): a dark thigh, a light shin and a dark block foot; the knee folds the shin back like a biped's.</summary>
        private LegRig AddCrystalLeg(Transform parent, int side, Vector3 hipPos, float legLen, float thick, CrystalMats m)
        {
            float upper = legLen * UpperLegShare;
            float lower = legLen - upper;
            var hip = NewPivot(parent, side == 0 ? "LegL0" : "LegR0", hipPos);
            AddPartTo(hip, "Thigh", new Vector3(0f, -upper * 0.5f, 0f), new Vector3(thick, upper, thick), m.Dark);
            var knee = NewPivot(hip, "Knee", new Vector3(0f, -upper, 0f));
            AddPartTo(knee, "Shin", new Vector3(0f, -lower * 0.5f, 0f), new Vector3(thick * 0.8f, lower, thick * 0.8f), m.Light);
            var foot = NewPivot(knee, "Foot", new Vector3(0f, -lower, 0f));
            AddPartTo(foot, "FootBlock", new Vector3(0f, -thick * 0.2f, thick * 0.3f), new Vector3(thick * 1.5f, thick * 0.6f, thick * 1.9f), m.Dark);
            return new LegRig
            {
                Hip = hip,
                Knee = knee,
                Foot = foot,
                Side = side,
                Row = 0,
                Rows = 1,
                UpperLen = upper,
                LowerLen = lower,
                KneeSign = 1, // a biped's knee folds the shin back
                HipRest = hip.localRotation,
                HipRestPos = hip.localPosition,
            };
        }

        /// <summary>The faint glow (#2151: a glowing creature lights its surroundings): a soft, short-reaching blue point light in
        /// front of the body — a shimmer around it at night, not a lamp. Nothing on a species that does not glow.</summary>
        private void AddCrystalGlow(NetCreature c, Transform body, float bodyY, float s)
        {
            if (!c.Glows)
            {
                return;
            }

            var go = new GameObject("Glow");
            go.transform.SetParent(body, false);
            go.transform.localPosition = new Vector3(0f, bodyY, s * 0.25f);
            _glow = go.AddComponent<Light>();
            FxLightBridge.Mirror(_glow);
            _glow.type = LightType.Point;
            _glow.range = s * 2.5f;
            _glow.intensity = 0.6f;
            _glow.color = Rgb(c.ColorRgb);
            _glow.shadows = LightShadows.None;
        }
    }
}
