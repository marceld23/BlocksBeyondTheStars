// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The parts the school club's animals (#4122) add to a body: a pig's snout (#4125, the Hai-Schwein), shark fins standing
    /// up from the back (#4125), antennae with a dark ball at each tip (#4126, the Kuh-Alien — the face keeps its eyes, unlike
    /// <see cref="NetCreature.EyeStalks"/>), and golden star sparks around the body (#4124, the Glitzerpferd, via
    /// <see cref="CreatureSparkles"/>). Every part reads a trait any species may carry
    /// (<see cref="NetCreature.SnoutStyle"/>, <see cref="NetCreature.DorsalFins"/>, <see cref="NetCreature.Antennae"/>,
    /// <see cref="NetCreature.Sparkles"/>), so an older server's species — all none — builds exactly as before.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>What the pig's snout lightens toward: a soft pinkish white over the body colour.</summary>
        private static readonly Color PigSnoutLight = new Color(1f, 0.88f, 0.86f);

        /// <summary>The star sparks: a warm gold, a near-white core.</summary>
        private static readonly Color SparkGold = new Color(1f, 0.84f, 0.3f);
        private static readonly Color SparkCore = new Color(1f, 0.98f, 0.86f);

        /// <summary>The snout and the antennae on the head being built (after <see cref="AddHeadBox"/>, which set
        /// <c>_jawPivot</c> and <c>_faceZ</c>). <paramref name="w"/>/<paramref name="h"/>/<paramref name="d"/> are the head box,
        /// <paramref name="headZ"/> its centre in front of the head pivot.</summary>
        private void AddSchoolClubHead(NetCreature c, float unit, float w, float h, float d, float headZ)
        {
            if (c.SnoutStyle == "Pig")
            {
                AddPigSnout(c, unit, w, h, d, headZ);
            }

            int antennae = Mathf.Clamp(c.Antennae, 0, 4);
            if (antennae > 0)
            {
                AddAntennae(c, antennae, unit, w, h, d, headZ);
            }
        }

        /// <summary>A pig's snout: a flat disc in a lighter shade of the body colour on the face's front, its bottom on the jaw
        /// line below the eyes, with two dark nostrils on its front. On the skull, so it stays put while the jaw opens.</summary>
        private void AddPigSnout(NetCreature c, float unit, float w, float h, float d, float headZ)
        {
            var mood = MoodOf(c, 0.25f, true, true); // the same tints the coat took
            Color skin = Color.Lerp(mood.Tint(Rgb(c.ColorRgb)), PigSnoutLight, 0.35f) * mood.Dim;
            float faceZ = headZ + d * 0.5f;
            float sw = w * 0.46f, sh = h * 0.36f, sd = Mathf.Max(unit * 0.12f, d * 0.2f);
            float y = -h * 0.2f + sh * 0.5f; // the jaw is the lower 30 % of the head: the snout's bottom sits on its top
            AddPartTo(_headPivot, "PigSnout", new Vector3(0f, y, faceZ + sd * 0.5f), new Vector3(sw, sh, sd), Lit(skin, HideOr("skin")));
            var nostril = Lit(HorseNostrilColor, null);
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                AddPartTo(_headPivot, "PigNostril" + side, new Vector3(sx * sw * 0.22f, y, faceZ + sd + unit * 0.008f),
                    new Vector3(sw * 0.17f, sh * 0.36f, unit * 0.03f), nostril);
            }
        }

        /// <summary>Antennae on top of the head: thin stalks in the head's hide leaning a little back and out, each with a dark
        /// ball at its tip. Each stands on a pivot registered as one of the rig's ears, so the animator sways and flicks them.</summary>
        private void AddAntennae(NetCreature c, int count, float unit, float w, float h, float d, float headZ)
        {
            var stalkMat = _coat.Mat(CoatPart.Jaw); // stalks wear the head's hide, never the pattern
            var ballMat = DarkHornMaterial(c);
            float spread = w * (count > 2 ? 0.32f : 0.2f);
            float length = h * 0.8f;
            float thick = Mathf.Max(unit * 0.045f, w * 0.06f);
            float ball = w * 0.17f;
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? 0f : Mathf.Lerp(-spread, spread, i / (float)(count - 1));
                float outward = x > 1e-4f ? 1f : x < -1e-4f ? -1f : 0f; // the middle one of three stands straight
                var pivot = NewPivot(_headPivot, "Antenna" + i, new Vector3(x, h * 0.48f, headZ - d * 0.08f));
                pivot.localRotation = Quaternion.Euler(-12f, 0f, -outward * 16f); // back a little, out to its side
                AddPartTo(pivot, "AntennaStalk", new Vector3(0f, length * 0.5f, 0f), new Vector3(thick, length, thick), stalkMat);
                AddPartTo(pivot, "AntennaBall", new Vector3(0f, length + ball * 0.3f, 0f), Vector3.one * ball, ballMat, PrimitiveType.Sphere);
                _ears.Add(pivot);
            }
        }

        /// <summary>Shark fins standing up from the back of a body that walks: one over the middle, or a tall one over the
        /// shoulders and a smaller one over the rump. In the accent colour, on pivots registered as dorsal fins (they sway a
        /// hair, like a swimmer's dorsal).</summary>
        private void AddSharkFins(NetCreature c, Transform body, float unit, float bodyY, int segments, float segLen)
        {
            int fins = Mathf.Clamp(c.DorsalFins, 0, 2);
            if (fins == 0)
            {
                return;
            }

            var mat = _coat.Mat(CoatPart.Ornament);
            float half = segments * segLen * 0.5f;
            for (int f = 0; f < fins; f++)
            {
                float z = fins == 1 ? half * 0.05f : f == 0 ? half * 0.3f : -half * 0.5f;
                float scale = f == 0 ? 1f : 0.62f;
                float top = bodyY + unit * 0.95f * TaperAt(z, segLen, segments) * 0.5f; // the segment's top face
                var pivot = NewPivot(body, "SharkFin" + f, new Vector3(0f, top, z));
                AddSharkFinBlade(pivot, unit * 0.85f * scale, unit * 0.8f * scale, unit * 0.09f, mat);
                _fins.Add(new FinRig { Pivot = pivot, Kind = FinKind.Dorsal });
            }
        }

        /// <summary>One swept-back blade from stacked, shrinking slabs: each layer's front edge steps back much further than its
        /// rear edge, so the leading edge slopes and the tip points back over the tail, like a shark's dorsal fin. The lowest
        /// layer sinks a little into the back so no seam shows.</summary>
        private void AddSharkFinBlade(Transform pivot, float height, float baseLen, float thick, Material mat)
        {
            const int Layers = 4;
            float layerH = height / Layers;
            for (int i = 0; i < Layers; i++)
            {
                float t = i / (float)Layers;
                float front = baseLen * (0.5f - 1.05f * t);
                float rear = -baseLen * (0.5f + 0.25f * t);
                AddPartTo(pivot, "FinLayer" + i, new Vector3(0f, layerH * (i + 0.5f) - layerH * 0.3f, (front + rear) * 0.5f),
                    new Vector3(thick * (1f - 0.3f * t), layerH * 1.02f, front - rear), mat);
            }
        }

        /// <summary>A glowing creature's point light (#2151: it lights its surroundings), at the body's middle — the standard
        /// body's and the horse's. Nothing on a species that does not glow.</summary>
        private void AddBodyGlow(NetCreature c, Transform body, float bodyY, float unit)
        {
            if (!c.Glows)
            {
                return;
            }

            var go = new GameObject("Glow");
            go.transform.SetParent(body, false);
            go.transform.localPosition = new Vector3(0f, bodyY, 0f);
            _glow = go.AddComponent<Light>();
            FxLightBridge.Mirror(_glow);
            _glow.type = LightType.Point;
            _glow.range = unit * 6f;
            _glow.intensity = 1.1f;
            _glow.color = Rgb(c.ColorRgb);
            _glow.shadows = LightShadows.None;
        }

        /// <summary>Golden star sparks twinkling around the body (#4124): <see cref="CreatureSparkleBudget"/> says how many per
        /// graphics tier (High 12, Potato and the browser 4); none of them is a light. <paramref name="centre"/> and
        /// <paramref name="extent"/> (half sizes) are the cloud the sparks drift in, in the body rig's space. They live on a child
        /// of the body rig, so a rebuild (a mood change) takes them away with the old body.</summary>
        private void AddSparkles(NetCreature c, Transform body, Vector3 centre, Vector3 extent, float unit)
        {
            if (!c.Sparkles)
            {
                return;
            }

            int count = CreatureSparkleBudget.Count((int)FxKit.Preset, HighDetails.DesktopClass, FxKit.ReducedEffects);
            var go = new GameObject("Sparkles");
            go.transform.SetParent(body, false);
            int seed = CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed) ^ (c.Id ?? string.Empty).Length * 7919;
            go.AddComponent<CreatureSparkles>().Init(count, centre, extent, Mathf.Max(0.07f, unit * 0.16f),
                Unlit(SparkGold), Unlit(SparkCore), seed);
        }
    }
}
