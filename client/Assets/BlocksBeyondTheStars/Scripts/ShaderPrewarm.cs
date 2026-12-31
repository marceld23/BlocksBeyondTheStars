// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #1521: compiles the shader variants the world will need BEFORE the first frame that needs them. Unity
    /// builds a variant on first use — with no preloaded collection (GraphicsSettings had none) every variant
    /// switch mid-game cost a 20–100 ms hitch: the fog mode the weather changes, the cascade keyword when the
    /// sun comes up, the soft-shadow keyword on a preset change. The four world shaders (terrain, see-through
    /// terrain, lit models, vertex-coloured models) × fog × shadow × soft-shadow keywords are warmed once per
    /// process, behind the opaque world-loading veil (GameBootstrap.Start), so the cost lands where a load is
    /// expected. Variants a shader does not declare are skipped (the collection refuses them).
    /// <para>#3261: the desktop loading screen now warms the same collection a few variants per frame while it waits
    /// for the bundled server (<see cref="WarmUpSome"/>); <see cref="WarmUp"/> in GameBootstrap then only finishes what
    /// is left — usually nothing. Caveat unchanged: on DX12/Vulkan a variant warm-up is not a full pipeline warm-up.
    /// Low and Potato warm Medium's versions next to their short ones on purpose, so a step up to Medium costs no hitch. High's are
    /// warmed on High alone (#4886); a step up to it by hand compiled its traced versions in play before that as well.</para>
    /// <para>#4622: in a WebGL 2 tab one variant of a world shader takes the browser and its driver seconds to translate, so
    /// there the set holds only what the browser's presets can draw with (<see cref="WebGl2"/>), and the loading screen
    /// warms it one variant per frame.</para>
    /// </summary>
    public static class ShaderPrewarm
    {
        private static bool _done;
        private static ShaderVariantCollection _collection; // built once, warmed piecewise and/or at once (#3261)
        private static int _variants;                       // variants the collection holds

        private static readonly string[] Shaders =
        {
            "BlocksBeyondTheStars/BlockAtlas",
            "BlocksBeyondTheStars/BlockAtlasTransparent",
            "BlocksBeyondTheStars/LitColor",
            "BlocksBeyondTheStars/VertexColorOpaque",
        };

        /// <summary>The effect shaders of the VFX overhaul (#2152). They declare no keywords, so one variant each — but
        /// without warming, the FIRST shot, scan or explosion of a session compiled its shader mid-action (a visible
        /// hitch exactly when the effect should pop).</summary>
        private static readonly string[] FxShaders =
        {
            "BlocksBeyondTheStars/Particle",
            "BlocksBeyondTheStars/ParticleAlpha",
            "BlocksBeyondTheStars/ParticleSmoke", // #3274: the first campfire or vent puff compiles behind the loading veil
            "BlocksBeyondTheStars/FxBeam",
            "BlocksBeyondTheStars/FxRing",
            "BlocksBeyondTheStars/FxShell",
            "BlocksBeyondTheStars/FxHolo",
            "BlocksBeyondTheStars/FxDebris",
            "BlocksBeyondTheStars/FxCrack",
            "BlocksBeyondTheStars/FxOutline", // #2556: the selection frame — on screen from the first frame of play
            "BlocksBeyondTheStars/FxSpaceDust",
            "BlocksBeyondTheStars/FxTunnel",
            "BlocksBeyondTheStars/Wormhole", // #2242: no hitch when the first rift comes into view
            "BlocksBeyondTheStars/Decal", // #3058: the first scorch mark (High) compiles behind the loading veil
            "BlocksBeyondTheStars/MistCard", // #3273: the first fog bank of a misty dawn costs no hitch
            "BlocksBeyondTheStars/CloudSea", // #3272: nor the sea of clouds on the first summit
            "BlocksBeyondTheStars/EntryCloud", // #4793: the first dive must not stall while its clouds close
        };

        /// <summary>The ground detail only ever draws GPU-instanced, so its variants carry INSTANCING_ON next to the sun-shadow
        /// keywords (#3063 tufts, #3056 meadow) — warmed so the first tuft or meadow in a tree's shade costs no hitch. The
        /// meadow runs on desktop clients only and the tufts from Medium up (<see cref="GroundScatter.FrameReach"/>), so the
        /// browser skips them all. On WebGL 2 an instanced variant is the dearest kind: the engine builds it once per array
        /// size, 17 programs each, and the tufts alone took a third of the first start (#4622).</summary>
        private static readonly (string Name, bool DesktopOnly)[] InstancedShaders =
        {
            ("BlocksBeyondTheStars/ScatterLit", true),
            ("BlocksBeyondTheStars/GrassShell", true),
            ("BlocksBeyondTheStars/MeadowFlower", true),
        };

        /// <summary>The shaders that read the traced light (<see cref="IndirectLight"/>). While it is on, every draw of the world carries
        /// its keyword, so without these the first creature in view and the sun coming up would compile a variant mid-play.</summary>
        private static readonly string[] TracedShaders =
        {
            "BlocksBeyondTheStars/BlockAtlas",
            "BlocksBeyondTheStars/LitColor",
            "BlocksBeyondTheStars/CreatureCoat",
        };

        /// <summary>The shaders drawn from the first frame on that have a short version for Low and Potato
        /// (<see cref="GameLook.PlainBlocks"/>). The far land, the sky and the clouds have one too, but are not warmed on any preset.</summary>
        private static readonly string[] PlainShaders =
        {
            "BlocksBeyondTheStars/BlockAtlas",
            "BlocksBeyondTheStars/BlockAtlasTransparent",
            "BlocksBeyondTheStars/LitColor",
        };

        /// <summary>#4518: the flame cards. One keyword of its own — the cheap path of Potato and the browser — and both
        /// paths are warmed, so neither the first torch in view nor a preset change costs a hitch.</summary>
        private const string FlameShader = "BlocksBeyondTheStars/BlockFlame";

        private static readonly string[] FlameKeywords = { null, "BBTS_FLAME_LITE" };
        private static readonly string[] WebGl2FlameKeywords = { "BBTS_FLAME_LITE" }; // a browser never leaves the cheap path (FlameRules.Lite)

        /// <summary>#3462: full-screen passes without a LightMode tag (SRPDefaultUnlit) and without keywords, run only on desktop
        /// clients — warmed so the first frame on a world with air does not compile the soft distance mid-play.</summary>
        private static readonly string[] DesktopPostShaders =
        {
            "BlocksBeyondTheStars/DistanceSoft",
            "BlocksBeyondTheStars/WeatherBit", // not full-screen, but the same kind of pass: the first rain or snow costs no hitch
        };

        // Keyword axes as declared by the shaders' multi_compile lines (only the modes the game actually sets:
        // Sky uses linear fog, WeatherFx3D switches to exponential-squared; screen-space shadows are unused).
        private static readonly string[] FogKeywords = { null, "FOG_LINEAR", "FOG_EXP2" };
        private static readonly string[][] ShadowKeywords =
        {
            System.Array.Empty<string>(),
            new[] { "_SHADOWS_SOFT" },
            new[] { "_MAIN_LIGHT_SHADOWS" },
            new[] { "_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT" },
            new[] { "_MAIN_LIGHT_SHADOWS_CASCADE" },
            new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT" },
        };

        // #4622: the same axes on WebGL 2, without the ones no frame there ever sets. The URP passes take the haze from
        // AtmosphereCommon, not from a fog keyword. "No shadow" (Potato, night, indoors, space) is the single-cascade
        // variant with an empty map, because URP strips the variant without a shadow keyword from a player; the sun's
        // shadow (Low) always has two cascades and soft edges (ClientSettings.ApplyShadowTier, Sky).
        private static readonly string[] WebGl2FogKeywords = { null };
        private static readonly string[][] WebGl2ShadowKeywords =
        {
            new[] { "_MAIN_LIGHT_SHADOWS" },
            new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT" },
        };

        private static string[] Fogs => WebGl2 ? WebGl2FogKeywords : FogKeywords;

        private static string[][] Shadows => WebGl2 ? WebGl2ShadowKeywords : ShadowKeywords;

        /// <summary>#4622: true in a browser tab that draws with WebGL 2 — the one place where a shader variant costs seconds. A
        /// WebGPU tab and every desktop client answer false.</summary>
        public static bool WebGl2 => SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3;

        /// <summary>True once every variant is warm.</summary>
        public static bool Done => _done;

        /// <summary>The share of the set that is warm, 0..1 (0 before the first call).</summary>
        public static float Share => _done ? 1f : _collection == null || _variants == 0 ? 0f : Mathf.Clamp01(_collection.warmedUpVariantCount / (float)_variants);

        /// <summary>Variants the loading screen warmed ahead of the world while it waited for the server (#3261).</summary>
        public static int WarmedEarly { get; private set; }

        /// <summary>Milliseconds <see cref="WarmedEarly"/> took.</summary>
        public static double WarmedEarlyMs { get; private set; }

        /// <summary>Warms the variant set once per process — whatever <see cref="WarmUpSome"/> has not warmed yet. Returns
        /// the number of variants this call warmed (0 on later calls, and when the server wait already warmed them all).</summary>
        public static int WarmUp()
        {
            if (_done)
            {
                return 0;
            }

            var collection = Collection();
            int left = Mathf.Max(0, _variants - collection.warmedUpVariantCount);
            if (left > 0)
            {
                collection.WarmUp();
            }

            Finish();
            return left;
        }

        /// <summary>
        /// #3261: warms variants one at a time until <paramref name="budgetMs"/> is spent (always at least one), so the
        /// loading screen spreads the compile over the frames in which it waits for the bundled server anyway — a new
        /// world boots for 10–20 s, and these ~100 variants used to be compiled in one block AFTER that, behind the
        /// world veil. Returns true once every variant is warm; <see cref="WarmUp"/> then has nothing left to do.
        /// </summary>
        public static bool WarmUpSome(double budgetMs)
        {
            if (_done)
            {
                return true;
            }

            var collection = Collection();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool all;
            do
            {
                all = collection.WarmUpProgressively(1);
            }
            while (!all && watch.Elapsed.TotalMilliseconds < budgetMs);

            WarmedEarly = collection.warmedUpVariantCount;
            WarmedEarlyMs += watch.Elapsed.TotalMilliseconds;
            if (all)
            {
                Finish();
            }

            return all;
        }

        /// <summary>Everything is warm: drop the collection (the compiled variants stay with their shaders).</summary>
        private static void Finish()
        {
            _done = true;
            _collection = null;
        }

        /// <summary>The variant set, built once (no compiling — that is <see cref="WarmUp"/>'s and
        /// <see cref="WarmUpSome"/>'s job). Rebuilt if Unity unloaded it in between.</summary>
        private static ShaderVariantCollection Collection()
        {
            if (_collection != null)
            {
                return _collection;
            }

            var collection = new ShaderVariantCollection();
            var keywords = new List<string>(3);
            int added = 0;
            foreach (var name in Shaders)
            {
                var shader = Shader.Find(name);
                if (shader == null)
                {
                    continue;
                }

                bool middle = DrawsMiddleVersion(name);
                foreach (var fog in Fogs)
                    foreach (var shadow in Shadows)
                    {
                        keywords.Clear();
                        if (middle) keywords.Add(GameLook.MiddleBlocksKeyword);
                        if (fog != null) keywords.Add(fog);
                        keywords.AddRange(shadow);
                        if (TryAdd(collection, shader, PassType.ScriptableRenderPipeline, keywords.ToArray()))
                        {
                            added++;
                        }
                    }

                if (TryAdd(collection, shader, PassType.ShadowCaster, System.Array.Empty<string>()))
                {
                    added++;
                }
            }

            foreach (var name in FxShaders)
            {
                var shader = Shader.Find(name);
                if (shader != null && TryAdd(collection, shader, PassType.ScriptableRenderPipeline, System.Array.Empty<string>()))
                {
                    added++;
                }
            }

            added += AddInstanced(collection, keywords);
            added += AddTraced(collection, keywords);
            added += AddPlainBlocks(collection, keywords);
            added += AddDesktopPost(collection);
            added += AddFlames(collection);
            _variants = added;
            _collection = collection;
            return collection;
        }

        /// <summary>Adds the instanced × shadow × soft-shadow variants of <see cref="InstancedShaders"/>.</summary>
        private static int AddInstanced(ShaderVariantCollection collection, List<string> keywords)
        {
            int added = 0;
            foreach (var (name, desktopOnly) in InstancedShaders)
            {
                var shader = desktopOnly && !HighDetails.DesktopClass ? null : Shader.Find(name);
                if (shader == null)
                {
                    continue;
                }

                foreach (var shadow in Shadows)
                {
                    keywords.Clear();
                    keywords.Add("INSTANCING_ON");
                    keywords.AddRange(shadow);
                    if (TryAdd(collection, shader, PassType.ScriptableRenderPipeline, keywords.ToArray()))
                    {
                        added++;
                    }
                }
            }

            return added;
        }

        /// <summary>Adds the shadow × soft-shadow variants of <see cref="TracedShaders"/> with the traced light's keyword, only while
        /// that light is on.</summary>
        private static int AddTraced(ShaderVariantCollection collection, List<string> keywords)
        {
            int added = 0;
            foreach (var name in TracedShaders)
            {
                var shader = IndirectLight.Active ? Shader.Find(name) : null;
                if (shader == null)
                {
                    continue;
                }

                foreach (var shadow in Shadows)
                {
                    keywords.Clear();
                    keywords.Add("_SCREEN_SPACE_IRRADIANCE");
                    keywords.AddRange(shadow);
                    if (TryAdd(collection, shader, PassType.ScriptableRenderPipeline, keywords.ToArray()))
                    {
                        added++;
                    }
                }
            }

            return added;
        }

        /// <summary>Whether a shader is warmed in Medium's version (<see cref="GameLook.MiddleBlocksKeyword"/>) instead of High's: on every
        /// preset below High of a desktop client. The three shaders that have it are those of <see cref="PlainShaders"/>.</summary>
        private static bool DrawsMiddleVersion(string shader)
            => HighDetails.DesktopClass && FxKit.Preset < QualityPreset.High && !LookProbe.MiddleBlocksOff && System.Array.IndexOf(PlainShaders, shader) >= 0;

        /// <summary>Adds the shadow × soft-shadow variants of the short version of <see cref="PlainShaders"/>, only where the world is
        /// drawn with it (<see cref="GameLook.PlainBlocks"/>).</summary>
        private static int AddPlainBlocks(ShaderVariantCollection collection, List<string> keywords)
        {
            int added = 0;
            foreach (var name in PlainShaders)
            {
                var shader = GameLook.PlainBlocks ? Shader.Find(name) : null;
                if (shader == null)
                {
                    continue;
                }

                foreach (var shadow in Shadows)
                {
                    keywords.Clear();
                    keywords.Add(GameLook.PlainBlocksKeyword);
                    keywords.AddRange(shadow);
                    if (TryAdd(collection, shader, PassType.ScriptableRenderPipeline, keywords.ToArray()))
                    {
                        added++;
                    }
                }
            }

            return added;
        }

        /// <summary>Adds the one variant of each <see cref="DesktopPostShaders"/> entry — on desktop clients only.</summary>
        private static int AddDesktopPost(ShaderVariantCollection collection)
        {
            int added = 0;
            foreach (var name in DesktopPostShaders)
            {
                var shader = HighDetails.DesktopClass ? Shader.Find(name) : null;
                if (shader != null && TryAdd(collection, shader, PassType.ScriptableRenderPipelineDefaultUnlit, System.Array.Empty<string>()))
                {
                    added++;
                }
            }

            return added;
        }

        /// <summary>Adds the two paths of the flame shader (<see cref="FlameKeywords"/>).</summary>
        private static int AddFlames(ShaderVariantCollection collection)
        {
            var shader = Shader.Find(FlameShader);
            int added = 0;
            foreach (var keyword in WebGl2 ? WebGl2FlameKeywords : FlameKeywords)
            {
                var keywords = keyword != null ? new[] { keyword } : System.Array.Empty<string>();
                if (shader != null && TryAdd(collection, shader, PassType.ScriptableRenderPipeline, keywords))
                {
                    added++;
                }
            }

            return added;
        }

        private static bool TryAdd(ShaderVariantCollection collection, Shader shader, PassType pass, string[] keywords)
        {
            try
            {
                collection.Add(new ShaderVariantCollection.ShaderVariant(shader, pass, keywords));
                return true;
            }
            catch (System.ArgumentException)
            {
                return false; // this shader does not declare that keyword combination
            }
        }
    }
}
