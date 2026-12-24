// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The medusa plan (#637): a see-through, pulsing bell with a wavy rim that curls inward (Cloud shader, <c>_Jelly</c>)
    /// over an opaque, softly shining nucleus, with thick, solid arms in the accent colour trailing from the rim. No head, no
    /// legs — the drift and the pulse do the talking.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private static readonly Dictionary<Color, Material> JellyCache = new Dictionary<Color, Material>();
        private static Mesh _bellFine, _bellCoarse, _strandMesh;
        private static Texture2D _coreGlow;

        // Where a strand's link starts in its mesh and how far it runs down.
        private const float StrandTop = 0.1f, StrandHeight = 0.12f;

        private void BuildMedusa(GameObject root, NetCreature c)
        {
            float unit = 0.5f * Mathf.Clamp(c.Size, 0.4f, 3f);
            var mood = MoodOf(c, 0f, true, true); // no red cast: a medusa's bell carries no mood
            Color bellColour = mood.Tint(Rgb(c.ColorRgb)) * mood.Dim;
            Color armColour = mood.Tint(Rgb(c.BellyRgb)) * mood.Dim;
            NewCoat(c, mood, 1.6f, 1.4f);
            _bodyMat = _coat.Mat(CoatPart.Torso);
            bool rich = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

            var body = new GameObject("BodyRig");
            body.transform.SetParent(root.transform, false);

            // The bell pivot is what the animator pulses (scale), so the dome + nucleus breathe together. It rides high —
            // the arms need room to trail below.
            float bellR = unit * 1.5f;
            var bell = new GameObject("Bell");
            bell.transform.SetParent(body.transform, false);
            bell.transform.localPosition = new Vector3(0f, unit * 1.7f, 0f);
            AddMeshPart(bell.transform, "BellDome", Vector3.zero, new Vector3(bellR * 2f, bellR * 1.5f, bellR * 2f),
                Jelly(Color.Lerp(bellColour, Color.white, 0.18f)), BellMesh(rich));
            AddNucleus(bell.transform, c, bellR, armColour, rich);
            AddMedusaArms(bell.transform, Mathf.Clamp(c.Tentacles, 3, 10), bellR, unit, armColour, rich);

            if (c.Glows)
            {
                var go = new GameObject("Glow");
                go.transform.SetParent(bell.transform, false);
                _glow = go.AddComponent<Light>();
                FxLightBridge.Mirror(_glow); // #2151: a glowing creature lights its surroundings
                _glow.type = LightType.Point;
                _glow.range = unit * 6f;
                _glow.intensity = 1.1f;
                _glow.color = Rgb(c.ColorRgb);
                _glow.shadows = LightShadows.None;
            }

            // No fish-weave and no gait — the bell pulse carries all of this body's motion.
            var rig = Describe(c, body.transform, unit, unit, CreatureCoat.ProportionHash(c.SpeciesId, c.VoiceSeed));
            rig.Aquatic = false;
            rig.Bell = bell.transform;
            var anim = root.AddComponent<CreatureAnimator>();
            anim.Init(rig);
        }

        /// <summary>The nucleus: opaque, so the creature reads solid through the translucency, and smooth with a soft light of
        /// its own — a glowing species shows its glow pattern there instead. A halo around it fades into the bell
        /// (<paramref name="rich"/>). The eyes (usually none, at most two) sit on its front.</summary>
        private void AddNucleus(Transform bell, NetCreature c, float bellR, Color colour, bool rich)
        {
            var at = new Vector3(0f, -bellR * 0.15f, 0f);
            var core = c.Glows ? _bodyMat : Lit(Color.Lerp(colour, Color.white, 0.35f), CoreGlow(), 0.35f);
            AddPartTo(bell, "Nucleus", at, Vector3.one * (bellR * 0.7f), core, PrimitiveType.Sphere);
            if (rich)
            {
                AddPartTo(bell, "Halo", at, Vector3.one * (bellR * 1.05f), Jelly(Color.Lerp(colour, Color.white, 0.4f)), PrimitiveType.Sphere);
            }

            int eyes = Mathf.Clamp(c.Eyes, 0, 2);
            if (eyes == 0)
            {
                return;
            }

            var eyeMat = EyeFaceMaterial(c);
            for (int e = 0; e < eyes; e++)
            {
                float fx = eyes == 1 ? 0f : (e == 0 ? -bellR * 0.18f : bellR * 0.18f);
                AddEye(bell, "Eye" + e, new Vector3(fx, -bellR * 0.15f, bellR * 0.32f), bellR * 0.22f, Vector3.forward, eyeMat);
            }
        }

        /// <summary>The arms: long, solid, tapering chains in the species' accent colour hanging from the bell's rim in a circle,
        /// and (<paramref name="rich"/>) a ring of finer, shorter ones under the nucleus. They are what the eye finds of the
        /// animal from afar, so only the bell is glass. Every link is its own pivot, so the sway travels down the arm as a wave
        /// behind the pulsing bell. Where the species' glow pattern lives in its arms, the rim arms wear the coat that shines.</summary>
        private void AddMedusaArms(Transform bell, int arms, float bellR, float unit, Color colour, bool rich)
        {
            float length = unit * 2.2f;
            bool shining = GlowMasks.Coverage(_coat.Glow, CoatPart.Ornament) != CoatCoverage.None;
            Color accent = _coat.Accent(colour);
            var flesh = Lit(accent, CoreGlow(), ArmGlow, WetArm);
            for (int i = 0; i < arms; i++)
            {
                float a = i / (float)arms * Mathf.PI * 2f;
                var rim = new Vector3(Mathf.Cos(a) * bellR * 0.9f, -bellR * 0.36f, Mathf.Sin(a) * bellR * 0.9f);
                _tentacleChains.Add(shining
                    ? AddChain(bell, $"Tent{i}_", rim, 0f, 5, unit * 0.15f, length * 0.26f, 0.14f, _coat.Mat(CoatPart.Ornament))
                    : AddStrand(bell, $"Tent{i}_", rim, 5, unit * 0.19f, length * 0.26f, flesh));
            }

            var pale = rich ? Lit(Color.Lerp(accent, Color.white, 0.22f), CoreGlow(), ArmGlow, WetArm) : null;
            for (int i = 0; rich && i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                var inner = new Vector3(Mathf.Cos(a) * bellR * 0.26f, -bellR * 0.4f, Mathf.Sin(a) * bellR * 0.26f);
                _tentacleChains.Add(AddStrand(bell, $"Inner{i}_", inner, 4, unit * 0.1f, length * 0.2f, pale));
            }
        }

        private const float ArmGlow = 0.22f; // an arm's own light, over its shaded side
        private static readonly Vector2 WetArm = new Vector2(0.5f, 0f); // x = gloss, y = metal (ModelGloss)

        /// <summary>One strand: nested pivots like <see cref="AddChain"/>, each with a round, tapering link.
        /// Returns the pivots, root first.</summary>
        private Transform[] AddStrand(Transform parent, string name, Vector3 at, int links, float width, float linkLength, Material mat)
        {
            var chain = new Transform[links];
            float previous = 0f;
            for (int i = 0; i < links; i++)
            {
                float shrink = Mathf.Pow(StrandTaper, i);
                float height = linkLength * (1f - (0.14f * i));
                var pivot = NewPivot(parent, name + i, i == 0 ? at : new Vector3(0f, -previous, 0f));
                float stretch = height / StrandHeight;
                AddMeshPart(pivot, name + "Seg" + i, new Vector3(0f, -StrandTop * stretch, 0f),
                    new Vector3(width * shrink, stretch, width * shrink), mat, StrandMesh());
                chain[i] = pivot;
                parent = pivot;
                previous = height;
            }

            return chain;
        }

        private const float StrandTaper = 0.82f; // a link's lower end over its upper end

        /// <summary>The shared see-through material of a colour: clear in the middle, glowing where the surface curves away.</summary>
        private static Material Jelly(Color tint)
        {
            tint.a = 0.45f;
            if (JellyCache.TryGetValue(tint, out var cached) && cached != null)
            {
                return cached;
            }

            var shader = Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Color");
            var m = new Material(shader) { color = tint };
            if (m.HasProperty("_Jelly"))
            {
                m.SetFloat("_Jelly", 1f);
            }

            JellyCache[tint] = m;
            return m;
        }

        /// <summary>A white texel without alpha: a material that wears it shines evenly by its <c>_Glow</c>.</summary>
        private static Texture2D CoreGlow()
        {
            if (_coreGlow == null)
            {
                _coreGlow = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "MedusaCore" };
                _coreGlow.SetPixel(0, 0, new Color(1f, 1f, 1f, 0f));
                _coreGlow.Apply(false, true);
            }

            return _coreGlow;
        }

        /// <summary>The bell (diameter 1): a dome that turns inward at a rim with twelve soft lobes. The coarse one stays under
        /// the triangles of the plain sphere.</summary>
        private static Mesh BellMesh(bool fine)
        {
            ref Mesh mesh = ref (fine ? ref _bellFine : ref _bellCoarse);
            if (mesh == null)
            {
                mesh = Lathe("MedusaBell", BellProfile, fine ? 60 : 24, 12);
            }

            return mesh;
        }

        // x = radius, y = height, z = how far the rim's lobes move the point.
        private static readonly Vector3[] BellProfile =
        {
            new Vector3(0f, 0.5f, 0f), new Vector3(0.13f, 0.482f, 0f), new Vector3(0.25f, 0.43f, 0f), new Vector3(0.355f, 0.345f, 0f),
            new Vector3(0.435f, 0.23f, 0f), new Vector3(0.485f, 0.095f, 0f), new Vector3(0.5f, -0.04f, 0.004f), new Vector3(0.49f, -0.15f, 0.012f),
            new Vector3(0.465f, -0.23f, 0.022f), new Vector3(0.42f, -0.265f, 0.026f), new Vector3(0.36f, -0.25f, 0.018f), new Vector3(0.31f, -0.2f, 0.008f),
        };

        /// <summary>One link of a strand: a round, slightly tapering tube with a blunt tip, which the next link hides. The tube's
        /// last ring is there twice, so the tip does not bend the light on its side.</summary>
        private static Mesh StrandMesh()
        {
            if (_strandMesh == null)
            {
                const float low = StrandTop - StrandHeight;
                var profile = new[]
                {
                    new Vector3(0f, StrandTop + 0.012f, 0f), new Vector3(0.5f, StrandTop, 0f), // closed at the top: only front faces are drawn
                    new Vector3(0.5f, StrandTop, 0f), new Vector3(0.5f * StrandTaper, low, 0f),
                    new Vector3(0.5f * StrandTaper, low, 0f), new Vector3(0f, low - 0.012f, 0f),
                };
                _strandMesh = Lathe("MedusaStrand", profile, 8, 0);
            }

            return _strandMesh;
        }

        /// <summary>Turns a profile (from the top down) round the Y axis. <paramref name="lobes"/> waves run along every ring by
        /// the profile's z: outward and down on a wave's crest.</summary>
        private static Mesh Lathe(string name, Vector3[] profile, int segments, int lobes)
        {
            var verts = new Vector3[profile.Length * segments];
            var tris = new List<int>((profile.Length - 1) * segments * 6);
            for (int ring = 0; ring < profile.Length; ring++)
            {
                for (int s = 0; s < segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    float wave = profile[ring].z * Mathf.Cos(a * lobes);
                    float r = profile[ring].x + (0.5f * wave);
                    verts[(ring * segments) + s] = new Vector3(Mathf.Cos(a) * r, profile[ring].y - wave, Mathf.Sin(a) * r);
                    if (ring == 0)
                    {
                        continue;
                    }

                    int next = (s + 1) % segments, up = (ring - 1) * segments, down = ring * segments;
                    tris.Add(up + s);
                    tris.Add(up + next);
                    tris.Add(down + s);
                    tris.Add(up + next);
                    tris.Add(down + next);
                    tris.Add(down + s);
                }
            }

            var mesh = new Mesh { name = name, vertices = verts };
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
