// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The ring on the ground where the ship would land (#4795), as large as the ship and as uneven as the ground, with a thin line up
    /// to the hull. A full line: level ground. A full line on four feet: the legs level it out. A broken line round a cross: not here.
    /// Dots: not judged yet. A dark rim keeps it readable on snow and on lava. Nothing in it blinks or turns.
    /// <para>High and Medium draw it with a soft glow, Low without one, Potato and light devices (browser, phone) with half the points;
    /// Potato leaves the line to the ship out.</para>
    /// </summary>
    public sealed class LandingRingView : MonoBehaviour
    {
        private const float Over = 0.6f;       // above the ground: nearer, and the soft particles would fade it out
        private const float Margin = 1f;       // outside the hull
        private const float Core = 0.3f, Rim = 0.55f, Glow = 1.5f; // half widths of the line, its dark rim and its glow
        private const float LookAgain = 1f;    // seconds; chunks may have come since
        private const int NearGround = 16, AnyGround = 40; // so far up and down the ground is looked for (blocks)

        public GameBootstrap Game;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colours = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        private GameObject _root;
        private Mesh _mesh;
        private LineRenderer _line;
        private LandingRingSign _sign = LandingRingSign.Good; // the last one, for the way down
        private (float X, float Y, float Z, LandingRingSign Sign, int Points, bool Glow, Vector2 Half, int Epoch) _shown;
        private float _nextLook;
        private float _middle; // the height of the ground in the middle

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftBy(Vector3 delta)
        {
            if (_root != null)
            {
                _root.transform.position += delta;
                _line.SetPosition(0, _line.GetPosition(0) + delta);
                _line.SetPosition(1, _line.GetPosition(1) + delta);
            }
        }

        // Late, so that the ship has moved.
        private void LateUpdate()
        {
            var flight = Game != null ? Game.Views.AirFlight : null;
            var ship = flight != null ? flight.ShipTransform : null;
            if (ship == null || GameBootstrap.HudHidden || !TryPlace(flight, out var at) || !Built())
            {
                if (_root != null && _root.activeSelf)
                {
                    _root.SetActive(false);
                }

                return;
            }

            bool light = !HighDetails.DesktopClass, potato = FxKit.Preset == QualityPreset.Potato;
            var now = (at.x, at.y, at.z, _sign, light || potato ? 16 : 32, !light && FxKit.Preset >= QualityPreset.Medium, flight.HullHalf, Game.WorldEpoch);
            if (!now.Equals(_shown) || Time.time >= _nextLook || !_root.activeSelf)
            {
                _shown = now;
                _nextLook = Time.time + LookAgain;
                Draw();
            }

            _root.SetActive(true);
            var middle = FarSightView.Bent(Game.ScenePos(at.x, _middle + Over, at.z));
            _root.transform.position = middle;
            _line.enabled = !potato;
            _line.SetPosition(0, ship.position);
            _line.SetPosition(1, middle);
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }

            if (_root != null)
            {
                Destroy(_root);
            }
        }

        /// <summary>The middle of the ring on the canonical map and about how high the ground is there. On the way down it stays where the
        /// ship goes; on the way to a pad there is none, the pad has its mark.</summary>
        private bool TryPlace(AtmosphereFlight flight, out Vector3 at)
        {
            at = default;
            if (flight.LandingPlace is { } rest)
            {
                at = rest;
                _sign = _sign == LandingRingSign.Legs ? _sign : LandingRingSign.Good;
                return true;
            }

            if (flight.OnOwnPath || Game.Air.Spot is not { } spot)
            {
                return false;
            }

            _sign = LandingRingLook.Of(spot).Sign;
            bool stands = _sign is LandingRingSign.Good or LandingRingSign.Legs;
            at = new Vector3(spot.X + 0.5f, stands ? spot.DeckY + 1f : Mathf.Round(flight.Pose.Y - flight.HeightOverGround), spot.Z + 0.5f);
            return true;
        }

        private bool Built()
        {
            if (_root != null)
            {
                return true;
            }

            var paint = FxKit.Cached("BlocksBeyondTheStars/ParticleAlpha", "landing-ring", m => m.renderQueue = (int)RenderQueue.Transparent + 100);
            if (paint == null)
            {
                return false;
            }

            _root = new GameObject("LandingRing");
            _root.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "LandingRing" };
            _mesh.MarkDynamic();
            _root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            Plain(_root.AddComponent<MeshRenderer>(), paint);
            var line = new GameObject("ToTheShip");
            line.transform.SetParent(_root.transform, false);
            _line = line.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.useWorldSpace = true;
            _line.startWidth = _line.endWidth = 0.14f;
            Plain(_line, paint);
            return true;
        }

        private static void Plain(Renderer renderer, Material paint)
        {
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ---------------------------------------------------------------- the drawing

        private void Draw()
        {
            int rgb = LandingRingLook.RgbOf(_shown.Sign);
            var colour = FxKit.Lin(new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f));
            var dark = new Color(0.004f, 0.01f, 0.02f, 0.7f);
            Outline();
            _vertices.Clear();
            _colours.Clear();
            _triangles.Clear();
            var none = new Color(colour.r, colour.g, colour.b, 0f);
            var shine = new Color(colour.r, colour.g, colour.b, 0.3f);
            if (_shown.Glow && _shown.Sign != LandingRingSign.Wait)
            {
                Line(-Glow, 0f, none, shine);
                Line(0f, Glow, shine, none);
            }

            Line(-Rim, Rim, dark, dark);
            Line(-Core, Core, colour, colour);
            float size = Mathf.Min(_shown.Half.x, _shown.Half.y);
            if (_shown.Sign == LandingRingSign.No)
            {
                float arm = size * 0.45f;
                Cross(arm, 0.75f, dark);
                Cross(arm, 0.45f, colour);
            }
            else if (_shown.Sign == LandingRingSign.Legs)
            {
                Feet(1.1f, dark);
                Feet(0.8f, colour);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colours);
            _mesh.SetTriangles(_triangles, 0);
            _line.startColor = new Color(colour.r, colour.g, colour.b, 0.15f);
            _line.endColor = new Color(colour.r, colour.g, colour.b, 0.6f);
        }

        /// <summary>The points of the outline, a box with round corners, each on the ground it lies on; measured from the middle.</summary>
        private void Outline()
        {
            int guess = Mathf.RoundToInt(_shown.Y);
            _middle = GroundAt(_shown.X, _shown.Z, guess);
            _points.Clear();
            for (int i = 0; i < _shown.Points; i++)
            {
                float angle = i * 2f * Mathf.PI / _shown.Points, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float x = Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)) * (_shown.Half.x + Margin);
                float z = Mathf.Sign(s) * Mathf.Sqrt(Mathf.Abs(s)) * (_shown.Half.y + Margin);
                _points.Add(new Vector3(x, GroundAt(_shown.X + x, _shown.Z + z, guess) - _middle, z));
            }
        }

        /// <summary>The upper face of the highest block of a column near this height; the height itself while its chunk is not here.</summary>
        private float GroundAt(float x, float z, int guess)
        {
            int cx = WorldConstants.WrapX(Mathf.FloorToInt(x), Game.Circumference), cz = WorldConstants.WrapZ(Mathf.FloorToInt(z), Game.Circumference);
            int reach = _shown.Sign is LandingRingSign.Good or LandingRingSign.Legs ? NearGround : AnyGround;
            for (int y = guess + reach; Game.World != null && y >= guess - reach; y--)
            {
                if (Game.World.TryGetBlock(cx, y, cz, out var block) && !block.IsAir)
                {
                    return y + 1f;
                }
            }

            return guess;
        }

        /// <summary>One stripe of the ring between two distances from its line, with the gaps that belong to the sign.</summary>
        private void Line(float inner, float outer, Color from, Color to)
        {
            int n = _points.Count, dash = n / 16; // eight dashes and eight gaps, or sixteen dots
            for (int i = 0; i < n; i++)
            {
                if (_shown.Sign == LandingRingSign.No && i / dash % 2 == 1)
                {
                    continue;
                }

                Vector3 a = _points[i], b = _points[(i + 1) % n];
                if (_shown.Sign == LandingRingSign.Wait)
                {
                    if (i % dash != 0)
                    {
                        continue;
                    }

                    b = a + Vector3.ClampMagnitude(b - a, outer - inner);
                }

                Vector3 outA = Outward(a), outB = Outward(b);
                Quad(a + (outA * inner), a + (outA * outer), b + (outB * outer), b + (outB * inner), from, to);
            }
        }

        private static Vector3 Outward(Vector3 point) => new Vector3(point.x, 0f, point.z).normalized;

        /// <summary>The cross in the middle: four arms, each down or up to the ground at its end.</summary>
        private void Cross(float arm, float half, Color colour)
        {
            for (int i = 0; i < 4; i++)
            {
                var along = Corner(i) * 0.707f;
                var side = new Vector3(-along.z, 0f, along.x) * half;
                var end = along * arm;
                end.y = GroundAt(_shown.X + end.x, _shown.Z + end.z, Mathf.RoundToInt(_shown.Y)) - _middle;
                Quad(-side, side, end + side, end - side, colour, colour);
            }
        }

        private static Vector3 Corner(int i) => new Vector3((i & 1) == 0 ? -1f : 1f, 0f, (i & 2) == 0 ? -1f : 1f);

        /// <summary>Four feet inside the ring, where the legs come down.</summary>
        private void Feet(float half, Color colour)
        {
            for (int i = 0; i < 4; i++)
            {
                var at = Vector3.Scale(Corner(i), new Vector3(_shown.Half.x * 0.6f, 0f, _shown.Half.y * 0.6f));
                at.y = GroundAt(_shown.X + at.x, _shown.Z + at.z, Mathf.RoundToInt(_shown.Y)) - _middle;
                Quad(at + new Vector3(-half, 0f, -half), at + new Vector3(-half, 0f, half), at + new Vector3(half, 0f, half),
                    at + new Vector3(half, 0f, -half), colour, colour);
            }
        }

        // The first and the last corner get one colour, the two between them the other.
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color outer, Color inner)
        {
            int at = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _vertices.Add(d);
            _colours.Add(outer);
            _colours.Add(inner);
            _colours.Add(inner);
            _colours.Add(outer);
            _triangles.Add(at);
            _triangles.Add(at + 1);
            _triangles.Add(at + 2);
            _triangles.Add(at);
            _triangles.Add(at + 2);
            _triangles.Add(at + 3);
        }
    }
}
