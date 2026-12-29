// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the ship does to the air and the ground in the film: a cone of vapour as it drops out of the cloud, and at the landing what every
    /// landing in the game shows (<see cref="ShipCinematicFx"/>): the engines' fire and its light on the sand, dust in the ground's
    /// own colour that is driven outward, a ring of it as the ship sets down, steam from the hull, and the shadow that comes to meet it.
    /// </summary>
    internal sealed class FilmTouchdown
    {
        /// <summary>From this height above the ground on the engines stir up its dust, blocks (the game's own landing).</summary>
        private const float DustHeight = 14f;

        /// <summary>Below this height the dust rolls out in thick puffs the low sun shines through, so many a second, and one ring of them
        /// as the ship sets down; then steam from both sides for a moment.</summary>
        private const float PuffHeight = 10f, PuffRate = 40f, SteamRate = 20f, SteamSeconds = 1.5f;

        private const int PuffRing = 70;

        private const float ConeSize = 2.2f;
        private static readonly Color Fire = new Color(1f, 0.62f, 0.3f);
        private static readonly Vector3 Belly = Vector3.down * IntroFilm.ShipHalf.Y;

        private readonly Transform _ship;
        private readonly GameObject _shade, _floor;
        private readonly Vector3 _ground;
        private readonly Color _dust, _litDust;
        private readonly float _radius;
        private int _light;
        private float _puffs, _steam;
        private bool _outOfCloud, _down;

        public FilmTouchdown(Transform film, FilmLandscape land, Transform ship)
        {
            _ship = ship;
            _ground = IntroFilmSet.U(FilmViews.Landing) + Belly;
            _dust = land.GroundColor(new Vector3i(Mathf.FloorToInt(_ground.x), Mathf.FloorToInt(_ground.y), Mathf.FloorToInt(_ground.z)));
            _litDust = Color.Lerp(_dust, new Color(1f, 0.93f, 0.80f), 0.35f);
            _litDust.a = 0.85f;
            _radius = new Vector2(IntroFilm.ShipHalf.X, IntroFilm.ShipHalf.Z).magnitude;
            _floor = FilmMeadowAnimal.Floor(film, _ground, 40f);
            _shade = new GameObject("FilmShipShade"); // under the ship, not on it: the shadow asks for the ground below its place
            _shade.transform.SetParent(film, false);
            BlobShadow.Attach(_shade, land.Game, _radius, flier: true);
            _shade.SetActive(false);
        }

        /// <summary>One frame of any shot on the ground.</summary>
        public void Draw(FilmShot shot, float time, FilmFrame frame)
        {
            bool landing = shot.Id == GroundShots.LandingShot;
            if (_shade.activeSelf != landing)
            {
                _shade.SetActive(landing);
            }

            if (landing)
            {
                Land(shot, time, IntroFilmSet.U(frame.Ship));
            }
            else if (!_outOfCloud && shot.Id == GroundShots.DescentShot && time >= GroundShots.OutOfCloud)
            {
                _outOfCloud = true;
                ShipCinematicFx.VapourCone(IntroFilmSet.U(frame.Ship), IntroFilmSet.U(frame.ShipWay), ConeSize);
            }
        }

        public void Leave()
        {
            FxLights.Remove(_light);
            _light = 0;
            Object.Destroy(_shade);
            Object.Destroy(_floor);
        }

        private void Land(FilmShot shot, float time, Vector3 at)
        {
            float power = GroundShots.Engines(shot, time), height = Mathf.Max(0f, at.y + Belly.y - _ground.y);
            _shade.transform.position = at + Belly;
            if (_light == 0)
            {
                _light = FxLights.Attach(_ship, Belly + (Vector3.down * 1.5f), Fire, 0f, 18f, flicker: !FxKit.ReduceFlashes);
            }

            FxLights.Set(_light, Fire, 3.2f * power);
            ShipCinematicFx.EngineFire(_ship, null, Belly, Vector3.down, power);
            ShipCinematicFx.DustSwirl(new Vector3(at.x, _ground.y, at.z), _radius + 2f, Mathf.Clamp01(1f - (height / DustHeight)) * power, _dust);
            if (time < GroundShots.Touchdown)
            {
                for (int n = Due(ref _puffs, height < PuffHeight ? PuffRate : 0f); n > 0; n--)
                {
                    Puff(Random.value * Mathf.PI * 2f, 2.5f, 4f);
                }

                return;
            }

            if (!_down)
            {
                _down = true;
                ShipCinematicFx.DustBurst(_ground, _radius + 1f, _dust);
                int ring = FxKit.Scaled(PuffRing);
                for (int i = 0; i < ring; i++)
                {
                    Puff((i + Random.value) * Mathf.PI * 2f / ring, 3f, 5f);
                }
            }

            for (int n = Due(ref _steam, time < GroundShots.Touchdown + SteamSeconds ? SteamRate : 0f); n > 0; n--)
            {
                Steam(at);
            }
        }

        /// <summary>How many of so many a second are due in this frame: the same number at every frame rate.</summary>
        private static int Due(ref float owed, float rate)
        {
            owed += rate * FxKit.Density * Time.deltaTime;
            int now = Mathf.FloorToInt(owed);
            owed -= now;
            return now;
        }

        /// <summary>A thick puff of dust at the foot of the ship, rolling outward over the sand.</summary>
        private void Puff(float angle, float small, float large)
        {
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            FxKit.Emit(FxKit.Kind.Smoke, _ground + (outward * Random.Range(7f, 9f)) + (Vector3.up * Random.Range(0.4f, 1.4f)),
                (outward * Random.Range(5f, 8f)) + (Vector3.up * Random.Range(0.4f, 1.6f)), Random.Range(small, large), Random.Range(1.4f, 2f), _litDust);
        }

        private void Steam(Vector3 ship)
        {
            float side = Random.value < 0.5f ? -1f : 1f; // the ship stands along z
            var from = ship + new Vector3(side * IntroFilm.ShipHalf.X, Random.Range(-2.4f, -1.2f), Random.Range(-0.6f, 0.6f) * IntroFilm.ShipHalf.Z);
            FxKit.Emit(FxKit.Kind.Smoke, from, new Vector3(side * Random.Range(2.5f, 4.5f), Random.Range(1.2f, 2.4f), 0f), Random.Range(1f, 1.8f),
                Random.Range(1.1f, 1.8f), new Color(0.97f, 0.96f, 0.94f, 0.85f));
        }
    }
}
