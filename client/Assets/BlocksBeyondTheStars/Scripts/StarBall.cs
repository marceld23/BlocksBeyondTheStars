// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flight view's star near by (#4725): its ball (<c>StarBall.shader</c>) and the glow round it (<c>StarCorona.shader</c>), two
    /// quads that stand in the plane of the ball's outline and turn with the eye. Where storms and arcs are comes from
    /// <see cref="StarWeather"/>, how much shows from <see cref="StarSight"/>. There is one star, so all of it goes out as globals.
    /// </summary>
    internal sealed class StarBall
    {
        /// <summary>How far the glow reaches beyond the disc at the distance of the picture in the sky (as wide as that one's), and by
        /// how much it widens near by, as an angle.</summary>
        private const float GlowReach = 327f, PlainGlowReach = 200f, GlowGrowth = 0.6f;

        /// <summary>What of the glow's strength is left near by, where it covers much of the view, and how far it breathes in how long.</summary>
        private const float GlowNear = 0.62f, Breath = 0.06f, BreathSeconds = 19f;

        /// <summary>The plain glow's strength where the ball takes over: the plain picture in the sky is that much fainter.</summary>
        private const float PlainGlowFar = 0.21f;

        /// <summary>How fast the gas changes its shape, and the streamers in the glow: noise units a second.</summary>
        private const float Churn = 0.05f, StreamerDrift = 0.022f;

        /// <summary>With reduced effects: how fast everything on the star goes, and how much of its contrast stays.</summary>
        private const float CalmPace = 0.35f, CalmContrast = 0.7f;

        /// <summary>An arc's half width for its height.</summary>
        private const float ArcWidth = 0.8f;

        /// <summary>The deepest tone of a star's colour: its darkest channel comes down to this.</summary>
        private const float DarkTone = 0.05f;

        private const string FineKeyword = "BBTS_STAR_FINE";

        private static readonly int BallId = Shader.PropertyToID("_Sc_StarBall");
        private static readonly int HueId = Shader.PropertyToID("_Sc_StarHue");
        private static readonly int SeenId = Shader.PropertyToID("_Sc_StarSeen");
        private static readonly int ClockId = Shader.PropertyToID("_Sc_StarClock");
        private static readonly int FormId = Shader.PropertyToID("_Sc_StarForm");
        private static readonly int AxisId = Shader.PropertyToID("_Sc_StarAxis");
        private static readonly int StormId = Shader.PropertyToID("_Sc_StarStorm");
        private static readonly int WindId = Shader.PropertyToID("_Sc_StarWind");
        private static readonly int BurstId = Shader.PropertyToID("_Sc_StarBurst");
        private static readonly int GlowId = Shader.PropertyToID("_Sc_StarGlow");
        private static readonly int ArcId = Shader.PropertyToID("_Sc_StarArc");

        private static readonly Quaternion Axis = Quaternion.Euler(8f, 0f, 14f); // bands that lie dead level look drawn with a ruler
        private static readonly Vector4[] AxisRows = { Axis * Vector3.right, Axis * Vector3.up, Axis * Vector3.forward };

        private readonly Vector4[] _storms = new Vector4[StarWeather.MaxStorms * 3], _winds = new Vector4[StarWeather.MaxStorms];
        private readonly Vector4[] _bursts = new Vector4[StarWeather.BurstCount], _arcs = new Vector4[StarWeather.ArcCount * 2];
        private readonly float[] _arcSeen = new float[StarWeather.ArcSites], _arcShown = new float[StarWeather.ArcCount];
        private readonly int[] _arcBest = new int[StarWeather.ArcCount];
        private readonly Vector4[] _arcLaid = new Vector4[StarWeather.ArcSites * 2];
        private readonly MeshRenderer _ball, _glow;
        private readonly StarWeather _weather;
        private double _clock = Time.realtimeSinceStartupAsDouble;

        public StarBall(Transform scene, string starId)
        {
            _weather = new StarWeather(starId);
            _glow = Quad(scene, "StarGlow", "BlocksBeyondTheStars/StarCorona");
            _ball = Quad(scene, "StarBall", "BlocksBeyondTheStars/StarBall");
        }

        /// <summary>The picture in the sky has to stay when a build came without these shaders.</summary>
        public bool Ready => _ball != null && _glow != null;

        private static MeshRenderer Quad(Transform scene, string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(scene, false);
            go.AddComponent<MeshFilter>().sharedMesh = FxKit.QuadMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = new Material(shader);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        public void Hide() => _ball.enabled = _glow.enabled = false;

        /// <summary>Frees the two materials, for a scene that is built again and again (the start film); the quads go with it.</summary>
        public void Dispose()
        {
            foreach (var quad in new[] { _ball, _glow })
            {
                if (quad != null)
                {
                    UnityEngine.Object.Destroy(quad.sharedMaterial);
                }
            }
        }

        /// <summary>Once per frame: the ball of <paramref name="radius"/> at <paramref name="at"/> (world), as <paramref name="sight"/>
        /// has it from the eye. <paramref name="fine"/> = the drawn look of the desktop presets from Medium up.</summary>
        public void Draw(Camera eye, Vector3 at, float radius, Color star, StarSight sight, bool fine)
        {
            _ball.enabled = _glow.enabled = sight.Shown > 0f;
            if (!_ball.enabled)
            {
                return;
            }

            _clock += Time.deltaTime * (FxKit.ReducedEffects ? CalmPace : 1f);
            bool high = fine && FxKit.Preset >= QualityPreset.High;
            float edge = sight.GlowEdge(fine ? GlowReach : PlainGlowReach, GlowGrowth);
            Vector3 ahead = (at - eye.transform.position).normalized;
            var turn = Quaternion.LookRotation(ahead, Mathf.Abs(ahead.y) > 0.98f ? Vector3.forward : Vector3.up);
            Vector3 plane = eye.transform.position + (ahead * sight.Plane);
            Stand(_ball, plane, turn, sight.Outline * 2.12f, fine); // a little wider than the outline: its soft edge
            Stand(_glow, plane, turn, sight.Outline * 2f * edge, fine);

            Shader.SetGlobalVector(BallId, new Vector4(at.x, at.y, at.z, radius));
            Shader.SetGlobalVector(HueId, Hue(star));
            Shader.SetGlobalVector(SeenId, new Vector4(sight.Shown, sight.Gas, sight.Storms, FxKit.ReducedEffects ? CalmContrast : 1f));
            var (first, second, weight) = StarWeather.Shear(_clock);
            Shader.SetGlobalVector(ClockId, new Vector4((float)(_clock * Churn), first, second, weight));
            Shader.SetGlobalVectorArray(AxisId, AxisRows);
            float breath = 1f + (Breath * Mathf.Sin((float)(_clock % BreathSeconds) / BreathSeconds * Mathf.PI * 2f));
            float glow = Mathf.Lerp(1f, GlowNear, sight.Near) * (fine ? 1f : Mathf.Lerp(PlainGlowFar, 1f, sight.Gas));
            Shader.SetGlobalVector(GlowId, new Vector4(edge, glow, breath, (float)(_clock * StreamerDrift)));

            int storms = PlaceStorms(!fine ? 3 : high ? StarWeather.MaxStorms : 4);
            Shader.SetGlobalVector(FormId, new Vector4(storms, SpaceLook.Round(radius), high ? 1f : 0f, 0f));
            if (fine)
            {
                bool calm = FxKit.ReducedEffects || FxKit.ReduceFlashes;
                PlaceBursts(calm ? 0 : high ? StarWeather.BurstCount : 2);
                PlaceArcs(FxKit.ReducedEffects ? 0 : high ? StarWeather.ArcCount : 3, sight, ahead, turn);
            }
        }

        private static void Stand(MeshRenderer quad, Vector3 at, Quaternion turn, float size, bool fine)
        {
            quad.transform.SetPositionAndRotation(at, turn);
            quad.transform.localScale = new Vector3(size, size, 1f);
            if (quad.sharedMaterial.IsKeywordEnabled(FineKeyword) != fine)
            {
                if (fine)
                {
                    quad.sharedMaterial.EnableKeyword(FineKeyword);
                }
                else
                {
                    quad.sharedMaterial.DisableKeyword(FineKeyword);
                }
            }
        }

        /// <summary>The star's linear colour as powers of two, its brightest channel 1, and the power that makes the darkest tone of it.</summary>
        private static Vector4 Hue(Color star)
        {
            Color lin = FxKit.Lin(star);
            float top = Mathf.Max(lin.r, lin.g, lin.b, 1e-3f);
            float Log(float channel) => Mathf.Log(Mathf.Max(channel / top, 0.004f), 2f);
            var hue = new Vector3(Log(lin.r), Log(lin.g), Log(lin.b));
            float low = Mathf.Min(hue.x, hue.y, hue.z, -0.05f);
            return new Vector4(hue.x, hue.y, hue.z, Mathf.Clamp(Mathf.Log(DarkTone, 2f) / low, 1.7f, 10f));
        }

        private int PlaceStorms(int most)
        {
            int count = Mathf.Min(most, _weather.StormCount);
            for (int i = 0; i < StarWeather.MaxStorms; i++)
            {
                if (i >= count)
                {
                    _storms[(i * 3) + 0] = new Vector4(0f, 1f, 0f, 1f); // the short surface counts to three, whatever there is
                    _storms[(i * 3) + 1] = _storms[(i * 3) + 2] = _winds[i] = Vector4.zero;
                    continue;
                }

                var storm = _weather.StormAt(i);
                var now = _weather.StormNow(i, _clock);
                _storms[(i * 3) + 0] = Row(now.At, storm.Size);
                _storms[(i * 3) + 1] = Row(now.East, now.Turned);
                _storms[(i * 3) + 2] = Row(now.North, storm.Strength);
                _winds[i] = new Vector4(now.Wind, 0f, 0f, 0f);
            }

            Shader.SetGlobalVectorArray(StormId, _storms);
            Shader.SetGlobalVectorArray(WindId, _winds);
            return count;
        }

        private void PlaceBursts(int count)
        {
            for (int i = 0; i < _bursts.Length; i++)
            {
                var burst = _weather.BurstNow(i, _clock);
                _bursts[i] = Row(burst.At, i < count ? burst.Strength : 0f);
            }

            Shader.SetGlobalVectorArray(BurstId, _bursts);
        }

        private void PlaceArcs(int count, StarSight sight, Vector3 ahead, Quaternion turn)
        {
            var (to, right, up) = (Plain(ahead), Plain(turn * Vector3.right), Plain(turn * Vector3.up));
            for (int i = 0; i < StarWeather.ArcSites; i++)
            {
                var arc = _weather.ArcNow(i, _clock);
                _arcSeen[i] = 0f;
                if (count > 0 && arc.Strength > 0f)
                {
                    var on = sight.ArcOnOutline(Turned(arc.At), Turned(arc.Along), arc.Height, arc.Height * ArcWidth, to, right, up);
                    _arcSeen[i] = on.Seen * arc.Strength * sight.Storms;
                    _arcLaid[i * 2] = new Vector4(on.Foot.X, on.Foot.Y, on.ToHeight.X, on.ToHeight.Y);
                    _arcLaid[(i * 2) + 1] = new Vector4(on.ToWidth.X, on.ToWidth.Y, 0f, i * 7.3f);
                }
            }

            int standing = StarWeather.Strongest(_arcSeen, _arcBest.AsSpan(0, count), _arcShown);
            for (int i = 0; i < StarWeather.ArcCount; i++)
            {
                _arcs[i * 2] = i < standing ? _arcLaid[_arcBest[i] * 2] : Vector4.zero;
                _arcs[(i * 2) + 1] = i < standing ? _arcLaid[(_arcBest[i] * 2) + 1] : Vector4.zero;
                _arcs[(i * 2) + 1].z = i < standing ? _arcShown[i] : 0f;
            }

            Shader.SetGlobalVectorArray(ArcId, _arcs);
        }

        private static Vector4 Row(System.Numerics.Vector3 v, float w) => new Vector4(v.X, v.Y, v.Z, w);

        private static System.Numerics.Vector3 Plain(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        /// <summary>From the star's own frame into the scene.</summary>
        private static System.Numerics.Vector3 Turned(System.Numerics.Vector3 v) => Plain(Axis * new Vector3(v.X, v.Y, v.Z));
    }
}
