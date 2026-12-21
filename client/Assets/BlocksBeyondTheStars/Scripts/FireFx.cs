// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What goes with a spreading fire (#4520): sparks and dark smoke rising from the burning cells, one flickering light
    /// on the nearest of them, and a last word when a cell stops burning — a puff of sparks and soot where it burned
    /// down to ash, a pale puff of steam where water or rain put it out.
    /// <para>
    /// The burning cells are the flame view's (<see cref="FlameView.Sources"/>, found through the light-source index);
    /// only those within <see cref="Reach"/> blocks take part. Sparks and smoke are a fixed amount per second for the
    /// whole fire, not per cell: the preset caps how many cells count (<see cref="EmitterCap"/>: High 10 · Medium 8 ·
    /// Low 4 · Potato 2), the effect density scales it (quality preset × Reduced effects), and each spark or puff starts
    /// at a cell picked at random — so a burning forest smokes all over without costing more than a few campfires.
    /// Nothing rises through a block: a cell with a block right on top sends nothing up. Everything goes through the
    /// shared <see cref="FxKit"/> emitters; the light is one <see cref="FxLights"/> slot (none on Potato), steady under
    /// Reduce flashes.
    /// The crackle is the audio's. Render-only.
    /// </para>
    /// </summary>
    public sealed class FireFx : MonoBehaviour
    {
        public GameBootstrap Game;
        public FlameView Flames;

        /// <summary>Burning cells further from the player than this send up nothing and get no last puff (blocks).</summary>
        private const float Reach = 28f;

        private const float SparksPerCell = 1.5f;  // per second, per counted cell
        private const float SmokePerCell = 0.8f;
        private const float SparkSpeed = 1.1f;     // mean rise of a spark, m/s
        private const int MaxHeadroom = 4;         // free cells counted over a burning cell; this many = open air (wind)
        private const float PuffsPerSecond = 6f;   // how fast the allowance for last puffs refills
        private const float MaxPuffs = 3f;         // a forest burning down all at once puffs here and there, not everywhere

        private static readonly Color LightColor = new Color(1f, 0.55f, 0.2f);

        private readonly List<FlameTracker.Source> _fires = new List<FlameTracker.Source>();
        private FlameView _heard;
        private Transform _lamp;
        private int _lightId;
        private float _sparkAcc, _smokeAcc;
        private float _puffs = MaxPuffs;
        private ushort _fire, _ash;
        private object _content;

        /// <summary>How many burning cells count for the sparks and the smoke on a preset.</summary>
        public static int EmitterCap(QualityPreset preset) => preset switch
        {
            QualityPreset.Potato => 2,
            QualityPreset.Low => 4,
            QualityPreset.Medium => 8,
            _ => 10,
        };

        private void OnDisable()
        {
            Listen(null);
            DropLight();
        }

        private void Update()
        {
            Listen(Flames);
            if (Game == null || Flames == null || Game.World == null || Game.Content == null || Game.SpaceViewActive)
            {
                DropLight();
                return;
            }

            if (!ReferenceEquals(_content, Game.Content))
            {
                _content = Game.Content;
                _fire = Game.Content.GetBlock("fire")?.NumericId.Value ?? 0;
                _ash = Game.Content.GetBlock("ash")?.NumericId.Value ?? 0;
            }

            _puffs = Mathf.Min(MaxPuffs, _puffs + (PuffsPerSecond * Time.deltaTime));
            _fires.Clear();
            var sources = Flames.Sources; // nearest first
            for (int i = 0; i < sources.Count && sources[i].Distance <= Reach; i++)
            {
                if (sources[i].Kind <= FlameKind.FireBlock)
                {
                    _fires.Add(sources[i]);
                }
            }

            if (_fires.Count == 0)
            {
                DropLight();
                return;
            }

            HoldLight(_fires[0], _fires.Count);

            // World time (#908): the fire holds with the rest of the world behind the pause menu.
            float dt = Game.WorldDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float counted = Mathf.Min(_fires.Count, EmitterCap(FxKit.Preset)) * FxKit.Density * dt;
            _sparkAcc = Mathf.Min(_sparkAcc + (SparksPerCell * counted), 6f);
            while (_sparkAcc >= 1f)
            {
                _sparkAcc -= 1f;
                Spark(_fires[Random.Range(0, _fires.Count)]);
            }

            _smokeAcc = Mathf.Min(_smokeAcc + (SmokePerCell * counted), 6f);
            while (_smokeAcc >= 1f)
            {
                _smokeAcc -= 1f;
                Smoke(_fires[Random.Range(0, _fires.Count)]);
            }
        }

        /// <summary>Hears the flame view's "this flame ended" — from one view at a time.</summary>
        private void Listen(FlameView view)
        {
            if (ReferenceEquals(_heard, view))
            {
                return;
            }

            if (_heard != null)
            {
                _heard.FlameEnded -= OnFlameEnded;
            }

            _heard = view;
            if (view != null)
            {
                view.FlameEnded += OnFlameEnded;
            }
        }

        /// <summary>The free cells over a burning cell, up to <see cref="MaxHeadroom"/> — air and more fire count as free.</summary>
        private int Headroom(FlameTracker.Source s)
        {
            // In the scene's frame (the copy of the cell nearest the player), where a parked ship's cells are looked up.
            int x = Mathf.FloorToInt(Game.SceneX(s.X + 0.5)), z = Mathf.FloorToInt(Game.SceneZ(s.Z + 0.5));
            int free = 0;
            while (free < MaxHeadroom)
            {
                int y = s.Y + 1 + free;
                if (!NearbyLights.AirAt(Game, x, y, z) && Game.World.GetBlock(x, y, z).Value != _fire)
                {
                    break;
                }

                free++;
            }

            return free;
        }

        /// <summary>Where something leaves a burning cell: anywhere over an ember bed, the top of a charred crown or block.</summary>
        private Vector3 Mouth(FlameTracker.Source s)
        {
            float y = s.Kind == FlameKind.FireGround ? Random.Range(0.3f, 0.9f) : Random.Range(0.95f, 1.3f);
            return Game.ScenePos(s.X + Random.Range(0.15f, 0.85f), s.Y + y, s.Z + Random.Range(0.15f, 0.85f));
        }

        /// <summary>One spark: an additive gold-to-orange mote torn out of the flames, faster and wider than a campfire's.</summary>
        private void Spark(FlameTracker.Source s)
        {
            int free = Headroom(s);
            if (free == 0)
            {
                return;
            }

            float up = SparkSpeed * Random.Range(0.7f, 1.4f);
            var v = new Vector3(Random.Range(-0.35f, 0.35f), up, Random.Range(-0.35f, 0.35f)) + (Game.WindVector * 0.2f);
            float life = Mathf.Min(Random.Range(0.9f, 1.9f), (free + 0.3f) / up); // gone before the ceiling
            var c = Color.Lerp(new Color(1f, 0.5f, 0.15f), new Color(1f, 0.85f, 0.45f), Random.value);
            FxKit.Emit(FxKit.Kind.Motes, Mouth(s), v, Random.Range(0.03f, 0.06f), life, c);
        }

        /// <summary>One puff of the fire's smoke: darker than a campfire's, leaning with the wind under open sky.</summary>
        private void Smoke(FlameTracker.Source s)
        {
            int free = Headroom(s);
            if (free == 0)
            {
                return;
            }

            Vector3 at = Mouth(s) + new Vector3(0f, 0.5f, 0f);
            Vector3 wind = free >= MaxHeadroom ? Game.WindVector * 0.4f : Vector3.zero;
            var v = new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(0.35f, 0.55f), Random.Range(-0.06f, 0.06f)) + wind;
            float life = Mathf.Clamp((free - 0.2f) / 0.6f, 0.8f, Random.Range(3f, 4.4f));
            FxKit.Emit(FxKit.Kind.Smoke, at, v, Random.Range(0.4f, 0.6f), life, new Color(0.3f, 0.28f, 0.27f, 0.36f));
        }

        /// <summary>The flickering light on the nearest burning cell; a bigger fire shines a little stronger. None on
        /// Potato: there the fire's block light is all.</summary>
        private void HoldLight(FlameTracker.Source nearest, int count)
        {
            if (FxKit.Preset == QualityPreset.Potato)
            {
                DropLight();
                return;
            }

            if (_lamp == null)
            {
                _lamp = new GameObject("FireFxLight").transform;
                _lamp.SetParent(transform, false);
            }

            _lamp.position = Game.ScenePos(nearest.X + 0.5f, nearest.Y + 0.7f, nearest.Z + 0.5f);
            float intensity = Mathf.Lerp(0.9f, 1.5f, Mathf.Clamp01((count - 1) / 7f));
            if (_lightId == 0)
            {
                _lightId = FxLights.Attach(_lamp, Vector3.zero, LightColor, intensity, 8f, flicker: true);
            }
            else
            {
                FxLights.Set(_lightId, LightColor, intensity);
            }
        }

        private void DropLight()
        {
            if (_lightId != 0)
            {
                FxLights.Remove(_lightId);
                _lightId = 0;
            }
        }

        /// <summary>A flame ended. Where the cell really stopped burning it gets its last puff: sparks and soot over
        /// ash, steam where it was put out. A cell that still burns only left the flame view's reach or budget.</summary>
        private void OnFlameEnded(FlameTracker.Source s)
        {
            if (s.Kind > FlameKind.FireBlock || s.Distance > Reach || _puffs < 1f || Game == null || Game.World == null || _fire == 0)
            {
                return;
            }

            if (!Game.World.TryGetBlock(s.X, s.Y, s.Z, out var cell) || cell.Value == _fire)
            {
                return; // not streamed in any more, or still burning
            }

            ushort now = cell.Value;

            _puffs -= 1f;
            Vector3 at = Game.ScenePos(s.X + 0.5f, s.Y + 0.5f, s.Z + 0.5f);
            if (now == _ash && _ash != 0)
            {
                // Burned down: the last sparks fly up, soot hangs over the ash.
                FxKit.Burst(FxKit.Kind.Motes, at, 7, Vector3.up, 55f, 0.6f, 1.8f, 0.03f, 0.06f, 0.6f, 1.4f,
                    new Color(1f, 0.5f, 0.15f), new Color(1f, 0.85f, 0.45f));
                FxKit.Burst(FxKit.Kind.Smoke, at + new Vector3(0f, 0.4f, 0f), 2, Vector3.up, 25f, 0.25f, 0.5f, 0.45f, 0.65f, 1.6f, 2.6f,
                    new Color(0.2f, 0.19f, 0.19f, 0.42f));
            }
            else if (now == 0)
            {
                // Put out by water or rain: a pale puff of steam, no sparks.
                FxKit.Burst(FxKit.Kind.Smoke, at, 3, Vector3.up, 35f, 0.4f, 0.8f, 0.4f, 0.6f, 1.1f, 1.9f,
                    new Color(0.9f, 0.92f, 0.95f, 0.4f));
            }
        }
    }
}
