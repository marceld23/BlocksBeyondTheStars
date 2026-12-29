// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The space set of the first-start film (#4769), shots 1 to 4: the thunderbolt with its engines, the light it is from afar, the rock,
    /// the ringed world and the star with its storms, all of it the flight view's own parts. It is built once at the start of the film and
    /// shows what a shot's data asks for (<see cref="Draw"/>). One unit is one block.
    /// </summary>
    internal sealed class IntroFilmSet
    {
        /// <summary>The star stands this far away in its fixed direction, behind the ringed world; its size comes from the shot.</summary>
        private const float StarFar = 6000f;

        /// <summary>The air of the film's world, as a share of its radius: a rim of light that is seen, as on the flight view's globes.</summary>
        private const float Air = 0.07f;

        /// <summary>How far the globe's night side goes from the colours of its map toward moonlight: the deep sea is a pure blue there, and
        /// in the dark it stood out as patches of ink.</summary>
        private const float NightGrey = 0.75f;

        /// <summary>How fast the rock turns, degrees a second.</summary>
        private const float RockTurn = 9f;

        private static readonly Color StarColor = new Color(1f, 0.93f, 0.80f); // a warm white, so that gas and storms have a hue
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Vector3 RockAxis = new Vector3(0.35f, 1f, 0.2f).normalized;

        private readonly Transform _root;
        private readonly Camera _camera;
        private readonly ShowcaseScene _scene;
        private readonly StarBall _star;
        private readonly ShellLight _light;
        private Transform _rock, _beacon;
        private Material _beaconMat;
        private (Renderer Part, UnityEngine.Rendering.ShadowCastingMode Own)[] _hull;
        private bool _castsShadow = true;

        public IntroFilmSet(AppShell shell, Transform root, Camera camera)
        {
            _root = root;
            _camera = camera;
            var settings = shell.Settings;
            _scene = new ShowcaseScene(root, shell.Content, settings != null ? settings.Preset : QualityPreset.Medium, settings != null && settings.ReducedEffects);
            Ship = _scene.BuildShip(default);
            _scene.BuildPlanet(Vector3.zero, IntroFilm.WorldRadius * 2f, ToStar, IntroFilm.WorldRadius * Air, NightGrey);
            _rock = _scene.BuildBlocks("FilmRock", FilmRock.Design(shell.Content));
            _star = new StarBall(root, ShowcaseStar);
            _light = ShellLight.On(camera, root, ToStar, StarColor);
            _light.Ship = Ship;
            HangBeacon();
        }

        /// <summary>The star's id: its storms and arcs are rolled from it.</summary>
        private const string ShowcaseStar = "showcase-star";

        /// <summary>The thunderbolt, one unit per block, its middle at the origin, its nose along z. Null when it could not be built.</summary>
        public Transform Ship { get; }

        private static Vector3 ToStar => U(IntroFilm.StarWay);

        /// <summary>Shows one moment of a space shot. The camera already stands.</summary>
        /// <param name="shot">The shot.</param>
        /// <param name="time">Seconds since its cut.</param>
        /// <param name="frame">Its camera and ship at that moment.</param>
        /// <param name="shown">How far the film's first picture has come up: the far light comes with it.</param>
        public void Draw(FilmShot shot, float time, FilmFrame frame, float shown)
        {
            _scene.Tick(Time.deltaTime);
            Show(_scene.Planet, shot.Planet);
            Show(_rock, shot.Rock.HasValue);
            if (shot.Rock is { } at && _rock != null)
            {
                _rock.SetPositionAndRotation(U(at), Quaternion.AngleAxis(40f + (time * RockTurn), RockAxis));
            }

            PlaceShip(Ship, frame);
            DrawBeacon(frame, shown);
            DrawStar(shot);
            _light.Sunlight = shot.Planet && frame.HasShip ? FilmLight.Daylight(frame.Ship, IntroFilm.StarWay, IntroFilm.WorldRadius) : 1f;
        }

        /// <summary>The film leaves space: nothing of this set is on the screen any more and its light is off. The ship stays where the
        /// stage puts it.</summary>
        public void Hide()
        {
            Show(_scene.Planet, false);
            Show(_rock, false);
            Show(_beacon, false);
            if (_star.Ready)
            {
                _star.Hide();
            }

            _light.enabled = false;
        }

        /// <summary>How hard the ship's engines burn, 0 to 1.</summary>
        public void Engines(float power) => _scene.Engines(power);

        /// <summary>Whether the ship throws its shadow, as each of its parts was built to.</summary>
        public void CastShadow(bool on)
        {
            if (Ship == null || on == _castsShadow)
            {
                return;
            }

            _castsShadow = on;
            _hull ??= System.Array.ConvertAll(Ship.GetComponentsInChildren<Renderer>(true), r => (r, r.shadowCastingMode));
            foreach (var (part, own) in _hull)
            {
                if (part != null)
                {
                    part.shadowCastingMode = on ? own : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>On the ground the ship's engines are a spark in the sky where the shot wants one, however near it is; 0 = none.</summary>
        public void Spark(FilmFrame frame, float strength)
            => Shine(frame, frame.Ship - (frame.ShipWay * (IntroFilm.ShipHalf.Z + 1f)), FilmLight.Beacon(Vector3.Distance(U(frame.Ship), U(frame.Eye)), frame.Lens).Width, strength);

        /// <summary>Puts a ship where a frame has it: nose along its way, leaning into the turn.</summary>
        public static void PlaceShip(Transform ship, FilmFrame frame)
        {
            Show(ship, frame.HasShip);
            if (ship != null && frame.HasShip)
            {
                ship.SetPositionAndRotation(U(frame.Ship), Quaternion.LookRotation(U(frame.ShipWay)) * Quaternion.Euler(0f, 0f, -frame.Bank));
            }
        }

        public void Dispose()
        {
            _star.Dispose();
            if (_beaconMat != null)
            {
                Object.Destroy(_beaconMat);
            }

            _scene.Dispose();
        }

        internal static Vector3 U(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private void DrawStar(FilmShot shot)
        {
            if (!_star.Ready)
            {
                return;
            }

            if (shot.StarRadius <= 0f)
            {
                _star.Hide();
                return;
            }

            float radius = StarFar * Mathf.Sin(shot.StarRadius * Mathf.Deg2Rad);
            // The ball asks the preset itself for its finest look (High); `fine` is the same question the rest of the set asks.
            _star.Draw(_camera, _camera.transform.position + (ToStar * StarFar), radius, StarColor, new StarSight(StarFar, radius), SpaceLook.Fine);
        }

        /// <summary>From afar a ship is a light. The glow keeps its size in the picture and gives way to the ship as it comes near.</summary>
        private void DrawBeacon(FilmFrame frame, float shown)
        {
            float far = Vector3.Distance(U(frame.Ship), U(frame.Eye));
            var (width, strength) = FilmLight.Beacon(far, frame.Lens);
            Shine(frame, frame.Ship, width, strength * shown);
        }

        private void Shine(FilmFrame frame, System.Numerics.Vector3 at, float width, float strength)
        {
            bool on = _beacon != null && frame.HasShip && strength > 0.004f;
            Show(_beacon, on);
            if (on)
            {
                _beacon.SetPositionAndRotation(U(at), _camera.transform.rotation);
                _beacon.localScale = Vector3.one * width;
                Color hue = Color.Lerp(ShowcaseScene.EngineColor, Color.white, 0.55f) * strength;
                _beaconMat.SetColor(ColorId, ShaderColor.Srgb(new Color(hue.r, hue.g, hue.b, 1f)));
            }
        }

        private void HangBeacon()
        {
            var shader = Shader.Find("BlocksBeyondTheStars/SunGlow");
            if (shader == null)
            {
                return;
            }

            var go = new GameObject("ShipLight");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = FxKit.QuadMesh;
            _beaconMat = new Material(shader) { mainTexture = SkyVisuals.GlowTexture(), renderQueue = 3100 }; // over the world's dark side
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _beaconMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _beacon = go.transform;
            Show(_beacon, false);
        }

        private static void Show(Transform part, bool on)
        {
            if (part != null && part.gameObject.activeSelf != on)
            {
                part.gameObject.SetActive(on);
            }
        }
    }
}
