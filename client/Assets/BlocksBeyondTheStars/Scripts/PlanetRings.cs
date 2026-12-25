// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Planetary rings (#596): shared geometry/texture/style bits for every view that shows a ringed
    /// planet — the space-flight view and the surface sky both attach the same flat annulus (as a child
    /// of the body sphere, so it inherits position and scale) and the on-planet <see cref="RingBand"/>
    /// derives its sky arc from the same style values. Everything is a pure function of the body's
    /// RingSeed (0 = no rings), so all clients and all views agree on tilt, bands and hue.
    /// </summary>
    internal static class PlanetRings
    {
        // The parent body is a unit sphere primitive (mesh radius 0.5 before the diameter scale), so in
        // the same local space the annulus spans 1.24..2.30 planet radii — Saturn-ish proportions.
        internal const float InnerRadius = 0.62f;
        internal const float OuterRadius = 1.15f;
        private const int Segments = 96;

        private static Mesh _annulus;
        private static readonly Dictionary<int, Texture2D> _bandCache = new();

        /// <summary>Ring-plane tilt away from the orbital plane, seeded 8..32° with a random sign — the
        /// bodies themselves never rotate, so the ring alone defines the planet's perceived axial tilt.</summary>
        public static float TiltDegrees(int ringSeed)
        {
            var rng = new System.Random(ringSeed);
            float tilt = 8f + (float)rng.NextDouble() * 24f;
            return rng.NextDouble() < 0.5 ? -tilt : tilt;
        }

        /// <summary>Azimuth of the tilt axis, seeded 0..360° so two ringed planets never look cloned.</summary>
        public static float AzimuthDegrees(int ringSeed)
        {
            var rng = new System.Random(ringSeed * 31 + 7);
            return (float)rng.NextDouble() * 360f;
        }

        /// <summary>The ring's base colour (#684): a seeded MATERIAL FAMILY per ring system — mostly
        /// pale water-ice white (real rings are water ice, so it stays the norm), sometimes dusty tan
        /// or bare rocky grey, rarely a pale exotic violet — pulled a little toward the given body/star
        /// hue, with a small seeded warm/cool drift on top. Before the families every ring in a system
        /// wore virtually the same ice-grey (the drift alone is ±0.06); now two ringed planets under
        /// the same star read as different ring systems. Same RingSeed → same family in every view
        /// (flight orbit, surface sky, horizon band).</summary>
        public static Color TintFor(int ringSeed, Color bodyHue)
        {
            var rng = new System.Random(ringSeed * 17 + 3);
            double family = rng.NextDouble();
            var pale = family < 0.55 ? new Color(0.93f, 0.90f, 0.85f)  // water ice — the common look
                : family < 0.75 ? new Color(0.86f, 0.73f, 0.55f)       // dusty tan
                : family < 0.90 ? new Color(0.70f, 0.71f, 0.74f)       // bare rocky grey
                : new Color(0.82f, 0.73f, 0.93f);                      // rare pale violet
            var c = Color.Lerp(pale, bodyHue, 0.28f);
            float drift = ((float)rng.NextDouble() - 0.5f) * 0.12f;
            return new Color(Mathf.Clamp01(c.r + drift), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b - drift));
        }

        /// <summary>Attaches the ring disc under a body sphere. The material's colour stays caller-owned
        /// (the surface sky re-tints it every frame for the daytime sky wash); the initial colour is the
        /// seeded tint at the given alpha.</summary>
        public static GameObject Attach(Transform bodySphere, int ringSeed, Color hue, float alpha, int renderQueue, out Material mat)
        {
            var go = new GameObject("PlanetRing");
            go.transform.SetParent(bodySphere, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation =
                Quaternion.AngleAxis(AzimuthDegrees(ringSeed), Vector3.up)
                * Quaternion.AngleAxis(TiltDegrees(ringSeed), Vector3.right);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = AnnulusMesh();

            var shader = Shader.Find("BlocksBeyondTheStars/PlanetRing") ?? Shader.Find("BlocksBeyondTheStars/ParticleAlpha");
            mat = new Material(shader) { mainTexture = BandTexture(ringSeed), renderQueue = renderQueue };
            var tint = TintFor(ringSeed, hue);
            tint.a = alpha;
            mat.color = ShaderColor.Srgb(tint);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Lights a ring from its star and gives it the planet's shadow, on the desktop presets from Medium up also the
        /// strands too fine for the band picture, the light's course from the side toward the star to the far one, thin divisions and
        /// grain (the orbit view; the rings in a planet's own sky are not lit this way).</summary>
        public static void LightFrom(Material ring, Vector3 toStar, float planetRadius)
        {
            if (ring != null && ring.HasProperty(RingSunId) && toStar.sqrMagnitude > 1e-6f)
            {
                var d = toStar.normalized;
                ring.SetVector(RingSunId, new Vector4(d.x, d.y, d.z, planetRadius));
                ring.SetFloat(FineId, HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? 1f : 0f);
                ring.SetFloat(SunlitId, SpaceLook.Fine ? 1f : 0f);
            }
        }

        private static readonly int RingSunId = Shader.PropertyToID("_RingSun");
        private static readonly int FineId = Shader.PropertyToID("_Fine");
        private static readonly int SunlitId = Shader.PropertyToID("_Sunlit");

        /// <summary>The shared flat unit annulus in the XZ plane; u runs radially across the ring (the
        /// band texture's axis), v around it. Single-sided geometry — the shader culls off.</summary>
        public static Mesh AnnulusMesh()
        {
            if (_annulus != null)
            {
                return _annulus;
            }

            var verts = new Vector3[(Segments + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[Segments * 6];
            for (int s = 0; s <= Segments; s++)
            {
                float a = s / (float)Segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                verts[s * 2] = new Vector3(cos * InnerRadius, 0f, sin * InnerRadius);
                verts[s * 2 + 1] = new Vector3(cos * OuterRadius, 0f, sin * OuterRadius);
                uvs[s * 2] = new Vector2(0f, s / (float)Segments);
                uvs[s * 2 + 1] = new Vector2(1f, s / (float)Segments);
                if (s < Segments)
                {
                    int t = s * 6, i = s * 2;
                    tris[t] = i; tris[t + 1] = i + 2; tris[t + 2] = i + 1;
                    tris[t + 3] = i + 1; tris[t + 4] = i + 2; tris[t + 5] = i + 3;
                }
            }

            _annulus = new Mesh { name = "PlanetRingAnnulus", vertices = verts, uv = uvs, triangles = tris };
            _annulus.RecalculateBounds();
            return _annulus;
        }

        private const int BandTexels = 1024;

        /// <summary>The widths of the strands (how many fit across the ring) and how strongly each shows.</summary>
        private static readonly int[] StrandCells = { 9, 31, 103, 377 };
        private static readonly float[] StrandWeights = { 0.40f, 0.42f, 0.34f, 0.26f };

        /// <summary>The seeded concentric band pattern: one broad ring of countless uneven strands with a crisp outer edge, parted
        /// by its one or two widest gaps (Cassini-style); the narrower ones are only thin faint divisions. u = radial position;
        /// cached per seed (the same texture serves every view of that planet).</summary>
        public static Texture2D BandTexture(int ringSeed)
        {
            if (_bandCache.TryGetValue(ringSeed, out var cached) && cached != null)
            {
                return cached;
            }

            const int n = BandTexels;
            var rng = new System.Random(ringSeed);
            int gaps = 2 + rng.Next(4);
            var gapCenter = new float[gaps];
            var gapWidth = new float[gaps];
            for (int g = 0; g < gaps; g++)
            {
                gapCenter[g] = 0.14f + (float)rng.NextDouble() * 0.72f;
                gapWidth[g] = 0.018f + (float)rng.NextDouble() * 0.06f;
            }

            var strands = Strands(rng);
            var px = new Color[n * 2];
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1);
                // Dense strands are bright and solid, sparse ones dim and thin; the ring thins out toward the planet.
                float a = (0.80f + 0.42f * strands[x]) * Mathf.SmoothStep(0.55f, 1f, u / 0.22f);
                for (int g = 0; g < gaps; g++)
                {
                    float d = Mathf.Abs(u - gapCenter[g]) / gapWidth[g];
                    a *= WiderGaps(gapWidth, g) < 2 ? Mathf.SmoothStep(0.05f, 1f, (d - 0.55f) / 0.45f) : Mathf.SmoothStep(0.55f, 1f, d / 0.3f);
                }

                a *= Mathf.SmoothStep(0f, 1f, u / 0.04f);
                a *= Mathf.SmoothStep(0f, 1f, (1f - u) / 0.010f);
                float v = Mathf.Clamp(0.86f + 0.42f * strands[x], 0.55f, 1f);
                var c = new Color(v, v, v, Mathf.Clamp01(a));
                px[x] = c;
                px[n + x] = c;
            }

            var tex = new Texture2D(n, 2, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            tex.SetPixels(px);
            tex.Apply(true);
            _bandCache[ringSeed] = tex;
            return tex;
        }

        /// <summary>How many of the gaps are wider than gap <paramref name="g"/>.</summary>
        private static int WiderGaps(float[] widths, int g)
        {
            int wider = 0;
            for (int i = 0; i < widths.Length; i++)
            {
                wider += widths[i] > widths[g] ? 1 : 0;
            }

            return wider;
        }

        /// <summary>How dense the ring is at every radius, around 0: smooth random steps in four widths, so no two strands are
        /// alike and none repeats.</summary>
        private static float[] Strands(System.Random rng)
        {
            var density = new float[BandTexels];
            for (int w = 0; w < StrandCells.Length; w++)
            {
                var steps = new float[StrandCells[w] + 2];
                for (int i = 0; i < steps.Length; i++)
                {
                    steps[i] = ((float)rng.NextDouble() - 0.5f) * StrandWeights[w];
                }

                for (int x = 0; x < BandTexels; x++)
                {
                    float at = x / (float)(BandTexels - 1) * StrandCells[w];
                    int cell = (int)at;
                    density[x] += Mathf.SmoothStep(steps[cell], steps[cell + 1], at - cell);
                }
            }

            return density;
        }
    }
}
