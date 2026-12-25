// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Glowing haze: the haze and the valley mist take the colour of the natural lights around the player
    /// (lava, crystals, glowing plants), the more of them there are and the lower the haze lies — the orange fog over
    /// a lava field, the violet shimmer in a crystal hollow. One colour for the whole view (the mean of the lights
    /// within reach, read from the world's light index a few times a second), blended into the haze colour by
    /// <c>BbtsHazeMix</c> as far out as the lights carry; placed lamps play no part. Over a lava lake a hot mist of its own
    /// comes on top (<see cref="MeltAir"/>).
    /// </summary>
    public sealed partial class Sky
    {
        private static readonly int GlowHazeId = Shader.PropertyToID("_Sc_LookGlowHaze");
        private static readonly int GlowHaze2Id = Shader.PropertyToID("_Sc_LookGlowHaze2");

        private const int GlowReach = 56;       // blocks around the player's chunk
        private const float GlowBand = 22f;     // metres above the lights over which the glow fades out of the haze
        private const float GlowCarry = 130f;   // metres from the eye to which a few crystals colour the haze …
        private const float FieldCarry = 420f;  // … and a whole field of lava, which goes on beyond what the scan reaches

        private readonly List<(Vector3i Pos, int Rgb)> _glowSources = new List<(Vector3i Pos, int Rgb)>();
        private readonly MeltAir _melt = new MeltAir(); // the lava among them, on its own (and the scan's clock)
        private Vector4 _glowTarget, _glowNow;
        private Vector4 _glowPlace = new Vector4(0f, GlowCarry, 0f, GlowCarry); // x = the lights' mean height, y = how far they carry; zw = the same as last scanned

        /// <summary>0..1 how much of the land around is one glowing field (lava): its own light is the colour of the haze there.</summary>
        private float GlowField => Mathf.InverseLerp(GlowCarry, FieldCarry, _glowPlace.y) * Mathf.Clamp01(_glowNow.w);

        private const float FewLightsShare = 0.35f; // scattered crystals tint the haze around them, a lava field is its colour

        /// <summary>Publishes the glow of the haze for this frame (called with the look's other globals).</summary>
        private void PublishGlowHaze()
        {
            if (_melt.Enter(Game != null ? Game.LocationId : string.Empty))
            {
                _glowTarget = _glowNow = Vector4.zero;
                _glowPlace = new Vector4(0f, GlowCarry, 0f, GlowCarry);
            }

            float amount = GameLook.GlowHazeNow;
            if (amount <= 0f || Game == null || Game.World == null)
            {
                _glowTarget = Vector4.zero;
                _melt.Clear();
            }
            else
            {
                _melt.NextScan -= Time.deltaTime;
                if (_melt.NextScan <= 0f)
                {
                    _melt.NextScan = 0.6f;
                    ScanGlow(amount);
                }
            }

            float blend = 1f - Mathf.Exp(-Time.deltaTime * 1.5f);
            _glowNow = Vector4.Lerp(_glowNow, _glowTarget, blend);
            _glowPlace.x = Mathf.Lerp(_glowPlace.x, _glowPlace.z, blend);
            _glowPlace.y = Mathf.Lerp(_glowPlace.y, _glowPlace.w, blend);
            Shader.SetGlobalVector(GlowHazeId, _glowNow);
            Shader.SetGlobalVector(GlowHaze2Id, new Vector4(
                _glowPlace.x, 1f / GlowBand, _glowPlace.y, Mathf.Lerp(FewLightsShare, 1f, Mathf.InverseLerp(GlowCarry, FieldCarry, _glowPlace.y))));
            _melt.Publish(blend, HeightFogEnabled);
            IndirectLight.SetGlowPlace(
                Probe != null ? Probe.UndergroundFactor : 0f,
                Game?.Content?.GetPlanet(Game.Environment?.Biome ?? string.Empty)?.SurfaceBlock == "crystal");
        }

        /// <summary>Whether a light lies under the ground or under deep water: at least four of the cells above it are filled (a
        /// tree's canopy over a glowing plant is thinner than that). Asked only while the player stands in the open; in a cave
        /// every light around him counts.</summary>
        private bool Buried(Vector3i pos)
        {
            int filled = 0;
            for (int y = pos.Y + 1; y <= pos.Y + 24; y++)
            {
                if (!Game.World.GetBlock(pos.X, y, pos.Z).IsAir && ++filled >= 4)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The mean colour, the amount and the mean height of the natural lights within reach, each weighted by
        /// its nearness. A huge lava field is sampled (every n-th source), so the scan stays cheap.</summary>
        private void ScanGlow(float amount)
        {
            Vector3 player = Game.PlayerPosition;
            var cell = WorldConstants.CanonicalBlock(
                new Vector3i(Mathf.FloorToInt(player.x), Mathf.FloorToInt(player.y), Mathf.FloorToInt(player.z)), Game.Circumference);
            _glowSources.Clear();
            Game.World.LightSourcesNear(WorldConstants.WorldToChunk(cell), GlowReach, _glowSources);
            int stride = Mathf.Max(1, _glowSources.Count / 300);
            float weight = 0f, height = 0f;
            Vector3 colour = Vector3.zero;
            _melt.Begin(LavaLight(Game.Content));
            for (int i = 0; i < _glowSources.Count; i += stride)
            {
                int packed = _glowSources[i].Rgb;
                if (packed == 0 || BlockLight.RadiusFrom(packed) >= BlockLight.DefaultRadius)
                {
                    continue; // a source that casts nothing, or a placed lamp
                }

                var pos = _glowSources[i].Pos;
                if (Game.ExposedToSky && Buried(pos))
                {
                    continue; // lava deep under a meadow lights no haze above it
                }

                Vector3 scene = Game.ScenePos(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
                float d = Vector3.Distance(scene, player) / 24f;
                float w = stride / (1f + (d * d));
                int rgb = BlockLight.ColorFrom(packed);
                colour += new Vector3(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f) * w;
                height += scene.y * w;
                weight += w;
                _melt.Count(packed, w, scene.y);
            }

            _melt.End(weight, amount, LavaWorld(Game.Content?.GetPlanet(Game.Environment?.Biome ?? string.Empty)));
            if (weight < 0.5f)
            {
                _glowTarget = Vector4.zero; // the height stays where it was while the glow fades
                return;
            }

            // The lights' hue at full brightness, a little over white in the shader's space: the haze glows.
            Vector3 mean = colour / weight;
            float peak = Mathf.Max(0.05f, Mathf.Max(mean.x, Mathf.Max(mean.y, mean.z)));
            Color hue = ShaderColor.Srgb(new Color(mean.x / peak, mean.y / peak, mean.z / peak));
            float strength = Mathf.Clamp01(weight / 40f) * Mathf.Clamp01(amount);
            _glowTarget = new Vector4(hue.r * 1.3f, hue.g * 1.3f, hue.b * 1.3f, strength);
            _glowPlace.z = height / weight;
            _glowPlace.w = Mathf.Lerp(GlowCarry, FieldCarry, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(300f, 3000f, weight)));
        }

        /// <summary>A lava block's light as the world's light index holds it: with the reach the look gives it, not with the one the
        /// block declares. Only the index's own rule tells lava from the other lights in it.</summary>
        internal static int LavaLight(GameContent content)
        {
            var lava = content?.GetBlock("lava");
            return lava != null ? ChunkMesher.BlockLightColor(content, lava.NumericId, 0) : 0;
        }

        /// <summary>A world with air whose basins hold lava instead of water (the generator's own rule).</summary>
        private static bool LavaWorld(PlanetType planet)
        {
            if (planet == null || planet.IsAirless || (planet.WaterAbundance ?? 0.55) > 0.0)
            {
                return false;
            }

            bool volcanic = planet.SurfaceBlock == "basalt" || planet.DeepBlock == "basalt";
            return (planet.LavaAbundance ?? (volcanic ? 0.7 : 0.0)) > 0.0;
        }

        /// <summary>
        /// The hot mist over a lava lake: its own amount, height and colour, counted from the lava alone. In the mean of all
        /// lights the crystals and fire plants on the plateaus pulled the glow up out of the canyon and thinned its colour.
        /// Around any other light the amount is 0, and the shaders leave everything as it was.
        /// </summary>
        private sealed class MeltAir
        {
            private const float Pond = 60f, Lake = 300f; // the lava's weight in the scan: no mist up to a pond, all of it from a lake on
            private const float Band = 18f;              // metres above the lake over which the mist ends: under the rims of the plateaus
            private const float Thickness = 0.043f;      // how fast it closes in per metre at the lake's own height
            private const float Steam = 0.36f;           // the share of white in the lava's colour: lit haze is paler than the melt …
            private const float Glow = 0.62f;            // … and darker

            private static readonly int MeltId = Shader.PropertyToID("_Sc_LookMelt");
            private static readonly int Melt2Id = Shader.PropertyToID("_Sc_LookMelt2");

            private Vector4 _now, _target;       // rgb = the mist's colour, a = its amount (1 at the look slider's middle)
            private Vector4 _place, _placeWanted; // x = the lake's height, y = how far black stone shows its charcoal
            private float _weight, _height;      // the running scan
            private int _lava;                   // the light a lava block casts, as the index packs it
            private string _body = string.Empty; // the world all of this belongs to

            /// <summary>Seconds to the next scan of the lights.</summary>
            public float NextScan;

            /// <summary>On another world (true) the last one's mist and charcoal end at once: they take seconds to fade, and at the
            /// old lake's height they would lie over a green valley.</summary>
            public bool Enter(string body)
            {
                if (string.Equals(body, _body, System.StringComparison.Ordinal))
                {
                    return false;
                }

                _body = body;
                _now = _target = _place = _placeWanted = Vector4.zero;
                NextScan = 0f;
                return true;
            }

            /// <summary>No lava anywhere (the menu, the flight view).</summary>
            public static void Off()
            {
                Shader.SetGlobalVector(MeltId, Vector4.zero);
                Shader.SetGlobalVector(Melt2Id, Vector4.zero);
            }

            public void Clear()
            {
                _target.w = 0f;
                _placeWanted.y = 0f;
            }

            public void Begin(int lavaLight)
            {
                _weight = _height = 0f;
                _lava = lavaLight;
            }

            public void Count(int packed, float weight, float height)
            {
                if (packed == _lava)
                {
                    _weight += weight;
                    _height += height * weight;
                }
            }

            /// <summary>The end of a scan: <paramref name="all"/> = the weight of every light in it, <paramref name="amount"/> = the
            /// look slider's glow. A lava pool in a field of crystals changes nothing, and in a lava world black stone keeps its
            /// charcoal wherever the player stands.</summary>
            public void End(float all, float amount, bool lavaWorld)
            {
                float field = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Pond, Lake, _weight))
                              * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.45f, _weight / Mathf.Max(all, 1f)));
                _placeWanted.y = lavaWorld ? 1f : field;
                _target.w = field * amount / GameLook.GlowHaze;
                if (field <= 0f)
                {
                    return; // colour and height stay while the mist fades
                }

                int rgb = BlockLight.ColorFrom(_lava);
                float peak = Mathf.Max((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255, 1);
                Color hue = ShaderColor.Srgb(new Color(((rgb >> 16) & 255) / peak, ((rgb >> 8) & 255) / peak, (rgb & 255) / peak));
                Color mist = Color.Lerp(hue, Color.white, Steam) * Glow;
                _target = new Vector4(mist.r, mist.g, mist.b, _target.w);
                _placeWanted.x = _height / _weight;
                if (_now.w < 0.01f)
                {
                    _now = new Vector4(mist.r, mist.g, mist.b, _now.w); // a new lake: its mist rises there, it does not slide in
                    _place.x = _placeWanted.x;
                }
            }

            /// <summary>Eases the mist and hands it to the shaders; <paramref name="mist"/> = the player's ground mist is on.</summary>
            public void Publish(float blend, bool mist)
            {
                _now = Vector4.Lerp(_now, _target, blend);
                _place = Vector4.Lerp(_place, _placeWanted, blend);
                Shader.SetGlobalVector(MeltId, _now);
                Shader.SetGlobalVector(Melt2Id, new Vector4(_place.x, 1f / Band, _place.y, mist ? Thickness : 0f));
            }

            public override string ToString() => $"{_now.w:F2} at {_place.x:F1} charcoal {_place.y:F2} lava {_weight:F0}";
        }
    }
}
