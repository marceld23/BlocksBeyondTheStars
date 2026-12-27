// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The star of the flight view: the picture in the sky, three glowing quads that keep their distance from the eye, and near by the
    /// ball that takes over from it (#4725, <see cref="StarBall"/>). Its colour is that of the star of the system the flight is in
    /// (#3075, <see cref="FlightStar"/>), read from the star map: the environment's sun belongs to the world last landed on, and a
    /// hyperjump in flight brings no new environment. One of these lives as long as the flight scene; its objects go with the root.
    /// </summary>
    internal sealed class SpaceStar
    {
        /// <summary>The colour without a star map and without an environment.</summary>
        public static readonly Color Plain = new Color(1f, 0.96f, 0.88f);

        /// <summary>The way to the star when the system does not say where it is.</summary>
        public static readonly Vector3 SomeWay = new Vector3(-0.45f, 0.32f, 1f).normalized;

        /// <summary>How far the star's core is washed toward white — 0.85 read white-hot whatever the star (#3077 made it
        /// 0.6, #3125 0.3: with the white centre on top, 0.6 still clipped most of the disc to white).</summary>
        private const float CoreWhite = 0.3f;

        /// <summary>The sizes of the layers. #3125: the blazing white centre was 64, and the star's colour showed only as a thin rim
        /// around it. The drawn corona falls off softly enough to reach farther.</summary>
        private const float CentreSize = 44f, CoreSize = 150f, Corona = 320f, CoronaDrawn = 720f;

        /// <summary>Wisps of gas drift past a ship this near the limit, one in so many seconds.</summary>
        private const float WispReach = 45f, WispSeconds = 0.35f;

        /// <summary>The lens flare weakens to this share where the star fills the view.</summary>
        private const float FlareNear = 0.35f;

        private static readonly int CoronaId = Shader.PropertyToID("_Corona");
        private static readonly int DiscId = Shader.PropertyToID("_Disc");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Transform _scene, _picture;
        private readonly Material _corona, _core;
        private readonly StarBall _ball;
        private StarMapData _map; // the star map the star was last coloured from
        private StarSight _sight;
        private Vector3 _at;
        private float _nextWisp;

        public SpaceStar(Transform scene, GameBootstrap game, Texture2D glow)
        {
            _scene = scene;
            Color = Take(game);
            _picture = new GameObject("Sun").transform;
            _picture.SetParent(scene, false);
            _corona = Layer("Corona", Corona, glow);
            _core = Layer("Core", CoreSize, glow);
            Layer("Centre", CentreSize, glow).SetColor(ColorId, Color.white);
            Fade(1f);
            FollowPreset();
            _ball = new StarBall(scene, FlightStar.SystemOf(_map, _map?.ActiveLocationId)?.Id);
        }

        public Color Color { get; private set; }

        /// <summary>The ball and its limit in this scene; without either while the star is only a picture.</summary>
        public StarPlace Place { get; private set; }

        /// <summary>Where the star shows (world): the picture's place, in the direction of the ball.</summary>
        public Vector3 Shown => _picture.position;

        public float FlareStrength => Mathf.Lerp(1f, FlareNear, _sight.Near);

        private static bool Fine => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>The star of the system the flight is in; the environment's sun, then the stylised default, as fallbacks.</summary>
        private Color Take(GameBootstrap game)
        {
            _map = game?.StarMap;
            int rgb = FlightStar.ColorOf(_map, game?.Environment != null ? game.Environment.SunColor : 0);
            Color star = rgb != 0 ? PlanetWeatherVisuals.Rgb(rgb) : Plain;
            StarLight.Take(star);
            return star;
        }

        private Material Layer(string name, float size, Texture2D glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_picture, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = FxKit.QuadMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var material = new Material(Shader.Find("BlocksBeyondTheStars/SunGlow") ?? Shader.Find("Unlit/Color")) { mainTexture = glow };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return material;
        }

        /// <summary>Gives the star its place in the scene once the bodies have theirs (<see cref="StarPlace.Settle"/>).</summary>
        public void Stand(Vector3 at, StarPlace place)
        {
            _at = at;
            Place = _ball.Ready ? place : default;
        }

        /// <summary>
        /// Once per frame before the hulls: follows the graphics preset and the star map, also when they change in flight. On a desktop
        /// from Medium up the outer layer is a wide drawn glow and the middle one the star's own disc; Potato, Low and the browser keep
        /// the plain round glow, which costs no noise. A star map that arrives after the scene was built (normally it comes in the same
        /// network batch as the flight state) re-tints the star.
        /// </summary>
        /// <returns>Whether the far hulls' skins, which carry the star's light in their colours, have to be made anew.</returns>
        public bool Follow(GameBootstrap game)
        {
            bool stale = FollowPreset();
            if (ReferenceEquals(_map, game?.StarMap))
            {
                return stale;
            }

            Color lit = StarLight.Key;
            Color = Take(game);
            return stale || StarLight.Key != lit;
        }

        private bool FollowPreset()
        {
            if (!_corona.HasProperty(CoronaId) || (_corona.GetFloat(CoronaId) > 0.5f) == Fine)
            {
                return false;
            }

            _corona.SetFloat(CoronaId, Fine ? 1f : 0f);
            _core.SetFloat(DiscId, Fine ? 1f : 0f);
            _picture.GetChild(0).localScale = Vector3.one * (Fine ? CoronaDrawn : Corona);
            return true;
        }

        private void Fade(float seen)
        {
            _corona.SetColor(ColorId, Weakened(Color, seen));
            _core.SetColor(ColorId, Weakened(Color.Lerp(Color, Color.white, CoreWhite), seen));
        }

        /// <summary>The shader multiplies by the alpha as well, so that stays 1: else the glow would fade twice as fast as the ball's own
        /// comes in.</summary>
        private static Color Weakened(Color star, float seen)
        {
            Color c = ShaderColor.Srgb(star) * seen;
            c.a = 1f;
            return c;
        }

        /// <summary>After the camera has its place: the picture far off in the star's true direction, so that it agrees with the light
        /// on the bodies, or the ball where it stands. <paramref name="known"/> = the system says where its star is.</summary>
        public void Draw(Camera eye, bool known, Vector3 ship)
        {
            if (eye == null)
            {
                return;
            }

            Vector3 from = eye.transform.localPosition;
            Vector3 way = known ? _at - from : SomeWay;
            _sight = new StarSight(way.magnitude, known ? Place.Ball : 0f);
            _picture.localPosition = from + ((way.sqrMagnitude < 1e-4f ? SomeWay : way.normalized) * StarSight.PictureDistance);
            // A disc turned to the eye is drawn out to an egg at the side of a wide picture; one that lies in the picture's own plane
            // stays a circle there.
            _picture.rotation = SpaceLook.Fine ? eye.transform.rotation : Quaternion.LookRotation(_picture.position - eye.transform.position, Vector3.up);
            _picture.gameObject.SetActive(_sight.Shown < 1f && !_sight.Inside);
            Fade(1f - _sight.Shown);
            if (_ball.Ready)
            {
                _ball.Draw(eye, _scene.TransformPoint(_at), Place.Ball, Color, _sight, Fine);
            }

            float gap = known && Place.Stands ? (ship - _at).magnitude - Place.Limit : float.MaxValue;
            StarLight.Near = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(gap / StarLight.NearReach));
            Wisps(gap, ship);
        }

        /// <summary>Close to the star a few faint wisps of its gas drift by, outward and along the ball.</summary>
        private void Wisps(float gap, Vector3 ship)
        {
            if (gap > WispReach || !FxKit.Rich || Time.time < _nextWisp || Time.deltaTime <= 0f)
            {
                return;
            }

            float near = 1f - (Mathf.Max(gap, 0f) / WispReach);
            _nextWisp = Time.time + (WispSeconds / (FxKit.Density * FxKit.Density * Mathf.Lerp(0.4f, 1f, near)));
            Vector3 outward = (ship - _at).normalized;
            Vector3 beside = Vector3.Cross(outward, Random.onUnitSphere);
            Vector3 at = ship + (beside * Random.Range(9f, 20f)) - (outward * Random.Range(0f, 14f));
            Color faint = Color.Lerp(Color, Color.white, 0.15f);
            faint.a = 0.30f * near;
            FxKit.Emit(FxKit.Kind.Motes, _scene.TransformPoint(at), (outward * Random.Range(1.2f, 2.4f)) + (beside.normalized * Random.Range(-0.8f, 0.8f)),
                Random.Range(0.25f, 0.7f), Random.Range(4f, 7f), faint);
        }

        /// <summary>The step toward the star braked over the last stretch (<see cref="StarApproach.Brake"/>).</summary>
        public Vector3 Brake(Vector3 from, Vector3 move, float topStep, float landingZone)
            => Place.Stands ? Seen(StarApproach.Brake(Bare(from), Bare(move), Bare(_at), Place.Limit, topStep, landingZone)) : move;

        /// <summary>A goal the ship can get to, and the point to steer at on the way there: round the star, not into it.</summary>
        public Vector3 Reachable(Vector3 from, Vector3 target)
            => Place.Stands ? Seen(StarApproach.Reachable(Bare(from), Bare(target), Bare(_at), Place.Limit)) : target;

        /// <inheritdoc cref="Reachable"/>
        public Vector3 Course(Vector3 from, Vector3 target)
            => Place.Stands ? Seen(StarApproach.Course(Bare(from), Bare(target), Bare(_at), Place.Limit)) : target;

        private static System.Numerics.Vector3 Bare(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        private static Vector3 Seen(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
