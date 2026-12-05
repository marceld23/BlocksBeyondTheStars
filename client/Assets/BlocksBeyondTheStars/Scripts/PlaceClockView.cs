// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The clock towers of the cities (#4211): a running dial on each of the four faces of a tower's head. The server sends a
    /// place point of kind <see cref="PlacePointKinds.Clock"/> at the middle of the head; this view hangs four dials around it
    /// (<see cref="CityClock"/>: <see cref="CityClock.FaceDistance"/> from the centre, a hair in front of the wall) — a round
    /// face that glows softly, so it reads at night, twelve ticks, an hour hand and a longer minute hand that follow the HUD's
    /// clock (<see cref="GameBootstrap.LocalTimeOfDay"/>), clockwise on every face, and a thin ring round the face in the season's
    /// colour (<see cref="CityClock.RingColour"/>) with a small marker for how far the season is. Primitives and the project's
    /// LitColor shader only — no texture file, no collider, no shadow; the same on every graphics tier. Only towers near the
    /// player have objects; the hands are set a few times a second and nothing is allocated per frame.
    /// </summary>
    public sealed class PlaceClockView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>Blocks around the player within which the towers have dials (a dial is 3 blocks across; beyond it a few
        /// pixels).</summary>
        private const float Range = 96f;

        /// <summary>The most towers with dials at once (a city has one; a metropolis may show a neighbour's).</summary>
        private const int MaxClocks = 6;

        private const float LookSeconds = 0.7f, HandSeconds = 0.25f;

        // The dial's layers, in front of the wall (local −Z is the way out of the wall): ring, face, ticks, hands, hub.
        private const float RingZ = -0.03f, FaceZ = -0.06f, TickZ = -0.08f, HourZ = -0.09f, MinuteZ = -0.1f, HubZ = -0.11f;
        private const float RingWidth = 0.12f;

        private static readonly Color Iron = new Color(0.1f, 0.1f, 0.12f);
        private static readonly Color Ivory = new Color(0.93f, 0.9f, 0.8f);
        private static readonly Color Marker = new Color(1f, 1f, 1f);
        private static Shader _lit;
        private static Texture2D _glowTex;

        private readonly Dictionary<long, Tower> _towers = new Dictionary<long, Tower>();
        private readonly HashSet<long> _wanted = new HashSet<long>();
        private readonly List<long> _stale = new List<long>();
        private float _lookAt, _handsAt;

        /// <summary>One tower's dials: the root at the marker cell's centre, and per face the two hand pivots, the ring and its
        /// progress marker.</summary>
        private sealed class Tower
        {
            public GameObject Root;
            public readonly Transform[] Hour = new Transform[4];
            public readonly Transform[] Minute = new Transform[4];
            public readonly Renderer[] Ring = new Renderer[4];
            public readonly Transform[] MarkerPivot = new Transform[4];
            public string Season;
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (Time.unscaledTime >= _lookAt)
            {
                _lookAt = Time.unscaledTime + LookSeconds;
                Look();
            }

            if (Time.unscaledTime >= _handsAt && _towers.Count > 0)
            {
                _handsAt = Time.unscaledTime + HandSeconds;
                SetHands();
            }
        }

        /// <summary>Finds the clock towers near the player, builds the dials of a new one and drops those out of reach.</summary>
        private void Look()
        {
            _wanted.Clear();
            var places = Game.Places;
            bool show = Game.World != null && !Game.InSpace && !Game.SpaceViewActive && places != null;
            if (show)
            {
                var player = Game.PlayerPosition;
                foreach (var place in places)
                {
                    if (place.Points == null || place.Points.Length == 0
                        || !PlaceTracker.Contains(place, player.x, player.y, player.z, Game.Circumference, (int)Range))
                    {
                        continue;
                    }

                    foreach (var point in place.Points)
                    {
                        if (point != null && point.Kind == PlacePointKinds.Clock)
                        {
                            Consider(point, player);
                        }
                    }
                }
            }

            _stale.Clear();
            foreach (var pair in _towers)
            {
                if (!_wanted.Contains(pair.Key))
                {
                    _stale.Add(pair.Key);
                }
            }

            foreach (long key in _stale)
            {
                Destroy(_towers[key].Root);
                _towers.Remove(key);
            }
        }

        /// <summary>Builds (or keeps, re-placed across the world's seam) the dials of one tower when it is near enough.</summary>
        private void Consider(NetPlacePoint point, Vector3 player)
        {
            var at = Game.ScenePos(point.X + 0.5f, point.Y + 0.5f, point.Z + 0.5f); // the copy nearest the player across the seam
            long key = CityClock.KeyOf(point.X, point.Y, point.Z);
            if ((at - player).sqrMagnitude > Range * Range || (_wanted.Count >= MaxClocks && !_towers.ContainsKey(key)))
            {
                return;
            }

            _wanted.Add(key);
            if (!_towers.TryGetValue(key, out var tower) || tower.Root == null)
            {
                tower = Build();
                _towers[key] = tower;
                _handsAt = 0f; // a new tower shows the time at once
            }

            tower.Root.transform.position = at;
        }

        /// <summary>Sets every hand to the HUD's time of day, and the rings to the season.</summary>
        private void SetHands()
        {
            float t = Game.LocalTimeOfDay;
            var hour = HandRotation(CityClock.HourAngle(t));
            var minute = HandRotation(CityClock.MinuteAngle(t));
            var env = Game.Environment;
            string season = CityClock.RingSeason(env);
            bool progress = CityClock.ShowsProgress(env);
            var marker = progress ? HandRotation(CityClock.ProgressAngle(env.SeasonProgress)) : Quaternion.identity;
            foreach (var tower in _towers.Values)
            {
                bool newSeason = tower.Season != season;
                var ringMat = newSeason ? RingMaterial(season) : null;
                tower.Season = season;
                for (int f = 0; f < 4; f++)
                {
                    tower.Hour[f].localRotation = hour;
                    tower.Minute[f].localRotation = minute;
                    tower.MarkerPivot[f].localRotation = marker;
                    if (tower.MarkerPivot[f].gameObject.activeSelf != progress)
                    {
                        tower.MarkerPivot[f].gameObject.SetActive(progress);
                    }

                    if (newSeason)
                    {
                        tower.Ring[f].sharedMaterial = ringMat;
                    }
                }
            }
        }

        /// <summary>A hand's turn in the dial's plane: its geometry runs along local +Y, and the angle (clockwise from twelve, as
        /// seen from outside) turns that +Y toward the viewer's right (<see cref="CityClock.HandDirection"/>).</summary>
        private static Quaternion HandRotation(float angleDegrees)
        {
            var (x, y) = CityClock.HandDirection(angleDegrees);
            return Quaternion.LookRotation(Vector3.forward, new Vector3(x, y, 0f));
        }

        private Tower Build()
        {
            var tower = new Tower { Root = new GameObject("place_clock") };
            tower.Root.transform.SetParent(transform, false);
            for (int f = 0; f < 4; f++)
            {
                BuildFace(tower, f, CityClock.Faces[f]);
            }

            return tower;
        }

        /// <summary>One dial on <paramref name="face"/>: its frame looks out of the wall (local −Z outward, local +X the viewer's
        /// right — <see cref="ClockFace.RightX"/>), so every hand turns clockwise as seen from the street.</summary>
        private void BuildFace(Tower tower, int index, ClockFace face)
        {
            var dial = new GameObject("dial").transform;
            dial.SetParent(tower.Root.transform, false);
            dial.localPosition = new Vector3(face.NormalX * CityClock.FaceDistance, 0f, face.NormalZ * CityClock.FaceDistance);
            dial.localRotation = Quaternion.LookRotation(new Vector3(-face.NormalX, 0f, -face.NormalZ), Vector3.up);

            float d = CityClock.DialDiameter;
            var ring = Disc(dial, d, RingZ, 0.04f);
            ring.sharedMaterial = RingMaterial(CityClock.RingSeason(Game.Environment)); // SetHands swaps it when the season turns
            tower.Ring[index] = ring;
            Disc(dial, d - (2f * RingWidth), FaceZ, 0.03f).sharedMaterial = Lit("face", Ivory, 0.45f);
            var iron = Lit("iron", Iron, 0f);
            float r = (d * 0.5f) - RingWidth;
            for (int h = 0; h < 12; h++)
            {
                var (x, y) = CityClock.HandDirection(h * 30f);
                bool quarter = h % 3 == 0;
                float len = quarter ? 0.26f : 0.14f;
                var tick = Part(dial, new Vector3(x * (r - 0.06f - (len * 0.5f)), y * (r - 0.06f - (len * 0.5f)), TickZ),
                    new Vector3(quarter ? 0.08f : 0.05f, len, 0.01f), HandRotation(h * 30f));
                tick.sharedMaterial = iron;
            }

            tower.Hour[index] = Hand(dial, r * 0.55f, 0.1f, HourZ, iron);
            tower.Minute[index] = Hand(dial, r * 0.85f, 0.06f, MinuteZ, iron);
            Disc(dial, 0.16f, HubZ, 0.03f).sharedMaterial = iron;

            var markerPivot = new GameObject("season_marker").transform;
            markerPivot.SetParent(dial, false);
            Part(markerPivot, new Vector3(0f, r + (RingWidth * 0.5f), FaceZ), new Vector3(0.11f, 0.11f, 0.03f), Quaternion.identity)
                .sharedMaterial = Lit("marker", Marker, 0.9f);
            tower.MarkerPivot[index] = markerPivot;
        }

        /// <summary>A hand: a pivot at the dial's centre and a bar from a short tail behind the hub out to
        /// <paramref name="length"/> along the pivot's +Y.</summary>
        private static Transform Hand(Transform dial, float length, float width, float z, Material mat)
        {
            var pivot = new GameObject("hand").transform;
            pivot.SetParent(dial, false);
            pivot.localPosition = new Vector3(0f, 0f, z);
            const float tail = 0.12f;
            Part(pivot, new Vector3(0f, (length - tail) * 0.5f, 0f), new Vector3(width, length + tail, 0.012f), Quaternion.identity)
                .sharedMaterial = mat;
            return pivot;
        }

        /// <summary>A flat disc of <paramref name="diameter"/> facing out of the wall at depth <paramref name="z"/>.</summary>
        private static Renderer Disc(Transform parent, float diameter, float z, float thickness)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>()); // a picture: nobody bumps into it and no ray stops at it
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // the cylinder's axis along the wall's normal
            go.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter); // a primitive cylinder is 2 high
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private static Renderer Part(Transform parent, Vector3 local, Vector3 scale, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>The ring's material for <paramref name="season"/> — the HUD season label's colour, glowing softly.</summary>
        private static Material RingMaterial(string season)
        {
            var (r, g, b) = CityClock.RingColour(season);
            return Lit("ring|" + season, new Color(r, g, b), 0.6f);
        }

        /// <summary>A cached LitColor material. With <paramref name="glow"/> above 0 it carries a tiny white texture whose alpha
        /// is 0 everywhere, so the shader adds the colour unlit on top (its <c>_Glow</c> — the creatures' glow patterns): the
        /// dial stays softly readable at night without a light of its own.</summary>
        private static Material Lit(string key, Color srgb, float glow)
        {
            if (_lit == null)
            {
                _lit = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Color");
            }

            return FxKit.Cached(_lit.name, "place_clock|" + key, m =>
            {
                m.color = ShaderColor.Srgb(new Color(srgb.r, srgb.g, srgb.b, 1f));
                if (glow > 0f && m.HasProperty("_Glow") && m.HasProperty("_MainTex"))
                {
                    m.mainTexture = GlowTexture();
                    m.SetFloat("_Glow", glow);
                }
            });
        }

        /// <summary>A 2×2 white texture with alpha 0 — made once at run time, never a file.</summary>
        private static Texture2D GlowTexture()
        {
            if (_glowTex != null)
            {
                return _glowTex;
            }

            _glowTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "PlaceClockGlow",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var clear = new Color(1f, 1f, 1f, 0f);
            _glowTex.SetPixels(new[] { clear, clear, clear, clear });
            _glowTex.Apply();
            return _glowTex;
        }

        private void OnDisable()
        {
            foreach (var tower in _towers.Values)
            {
                if (tower.Root != null)
                {
                    Destroy(tower.Root);
                }
            }

            _towers.Clear();
        }
    }
}
