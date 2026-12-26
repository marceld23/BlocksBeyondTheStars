// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One critter on desktop Medium and High: its form (<see cref="CritterFineBodies"/>), how it holds itself
    /// (<see cref="CritterGait"/>) and its lamp (<see cref="CritterLamp"/>). It reads the way the critter goes from where it is each
    /// frame and changes nothing about it: <see cref="MicroFaunaView"/> moves it as on every other preset.
    /// </summary>
    internal sealed class CritterFineBody
    {
        private const float Feet = 0.14f; // a walker's feet lie this far under its middle, in body lengths

        private readonly CritterKind _kind;
        private readonly MeshRenderer _renderer;
        private readonly float _size, _girth;
        private readonly CritterLamp.Lamp _lamp;
        private readonly Vector3 _airNight, _airDay;
        private CritterGait _gait;
        private Vector3 _last;
        private float _clock, _sitting;
        private uint _told;
        private bool _seen;

        /// <summary>What a new critter brings to its form.</summary>
        public struct Birth
        {
            public int KindIndex;
            public Color Tint;
            public Color? Accent;
            public bool Chosen;      // its colour comes from a designed palette: hardly any white in it
            public float SizeScale;
            public float Phase;      // its own start in every rhythm
            public string World;     // which wings the butterflies of this world wear
            public float ToCeiling;  // blocks up to the rock a glow-worm hangs from
        }

        /// <summary>Models the critter into <paramref name="mesh"/>.</summary>
        public CritterFineBody(MeshRenderer renderer, Mesh mesh, in Birth birth)
        {
            _kind = MicroFauna.Kinds[birth.KindIndex];
            _renderer = renderer;
            _girth = birth.SizeScale;
            _size = _kind.Size * 2f * birth.SizeScale * CritterBodies.Scale;
            _clock = birth.Phase * 7.3f;
            _gait = new CritterGait { Tall = 1f };
            _lamp = CritterLamp.Of(_kind.Key);
            _airNight = Air(birth.Tint, 0f);
            _airDay = Air(birth.Tint, 1f);
            float wash = birth.Chosen ? CritterTones.ChosenWash : _kind.Glow ? 0f : CritterTones.PictureWash;
            CritterFineBodies.Fill(mesh, birth.KindIndex, DesignOf(birth), birth.Tint, wash, birth.Phase, birth.Accent);
            renderer.sharedMaterial = CritterFineBodies.Material();
            Tell(1f);
        }

        private static Vector3 Air(Color tint, float day)
        {
            var air = CritterLamp.Air(tint.r, tint.g, tint.b, day);
            return new Vector3(air.R, air.G, air.B);
        }

        private int DesignOf(in Birth birth)
        {
            int individual = (int)(birth.Phase * 1000f);
            return _kind.Build == CritterBuild.Moth ? CritterWings.Pick(birth.World, _kind.Key, individual).Index
                : _kind.Key == "glowworm" ? CritterFineBodies.ThreadFor(birth.ToCeiling / _size)
                : _kind.Build == CritterBuild.None ? individual % CritterFineBodies.LampDesigns(_kind.Key)
                : 0;
        }

        /// <summary>Puts the critter where it is this frame.</summary>
        /// <param name="scene">Its place in the scene.</param>
        /// <param name="world">Its place in the world, which it moves in (the scene shifts under the player).</param>
        /// <param name="surface">How far a walker's place lies over the ground.</param>
        public void Pose(Transform body, Vector3 scene, Vector3 world, float heading, bool airborne, float surface, float dt)
        {
            Vector3 way = _seen ? world - _last : Vector3.zero;
            if (way.sqrMagnitude > 1f)
            {
                way = Vector3.zero; // set to another place, not gone there
            }

            _last = world;
            _seen = true;
            _clock += dt;
            Hold(way, heading, airborne, dt);

            // An upright body (a jellyfish, a drifting seed) only sways; the others lean into the curve and climb nose first.
            float lean = Upright ? 0.35f : 1f;
            var turn = Quaternion.Euler(-_gait.Pitch * lean * Mathf.Rad2Deg, 0f, _gait.Bank * lean * Mathf.Rad2Deg);
            body.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)), Vector3.up) * turn;
            float wide = _size / Mathf.Sqrt(_gait.Tall);
            body.localScale = new Vector3(wide, _size * _gait.Tall, wide);
            Vector3 at = Walks || _kind.Motion == CritterMotion.Hop ? scene + (Vector3.up * ((Feet * _size * _gait.Tall) - surface)) : scene;
            body.position = at;
            Shine(body, at);
        }

        private bool Walks => _kind.Motion is CritterMotion.Crawl or CritterMotion.BedCrawl or CritterMotion.Skate;

        private bool Upright => _kind.Motion is CritterMotion.Drift or CritterMotion.Pulse || _kind.Build == CritterBuild.Seahorse;

        private void Hold(Vector3 way, float heading, bool airborne, float dt)
        {
            if (Walks)
            {
                _gait.Walk(dt, new Vector2(way.x, way.z).magnitude, _size);
            }
            else if (_kind.Motion == CritterMotion.Hop)
            {
                _sitting = airborne ? 0f : _sitting + dt;
                _gait.Hop(dt, airborne, dt > 0f ? way.y / dt : 0f, _sitting);
            }
            else if (_kind.Motion != CritterMotion.Cling)
            {
                // Bees and flies never rest their wings in the air.
                bool glides = _kind.Build is CritterBuild.Moth or CritterBuild.Dragonfly or CritterBuild.Ray;
                _gait.Fly(dt, heading, dt > 0f ? way.y / dt : 0f, _clock, glides);
            }
        }

        private void Shine(Transform body, Vector3 at)
        {
            float level = _kind.Glow || _lamp.Lit ? CritterLamp.Level(_kind.Key, _clock, FxKit.ReduceFlashes) : 1f;
            Tell(level);
            if (_lamp.Lit)
            {
                float day = CritterGlows.Day, left = level * CritterLamp.InDaylight(day);
                Vector3 lamp = at + (body.rotation * new Vector3(0f, _lamp.Above * _size, _lamp.Ahead * _size));
                CritterGlows.Add(lamp, Vector3.Lerp(_airNight, _airDay, day), _lamp.Radius * _girth, _lamp.Strength * left, _lamp.Heart * left);
            }
        }

        private void Tell(float level)
        {
            uint value = _gait.Pack(level);
            if (value != _told)
            {
                _told = value;
                _renderer.SetShaderUserValue(value);
            }
        }
    }
}
