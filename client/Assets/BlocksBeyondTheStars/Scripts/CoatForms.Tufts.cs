// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The lie of a coat. Blades thrown at random, each with its own length, lean and direction, looked like straw. Here they lie
    /// together in small tufts, as fur does: the hairs of a tuft share their direction, their length and their tone, lean toward its
    /// middle and get a little shorter and darker at its rim, so the body reads as one soft surface with a calm outline. Strands
    /// gather into locks the same way, and a bird's tabs lie in rows like tiles. The same number of blades and triangles as before.
    /// </summary>
    public static partial class CoatForms
    {
        /// <summary>A bit beside the strand places in <see cref="Box.Styles"/>: this coat lies in tufts.</summary>
        public const int Tufted = 64;

        private const float TuftSpan = 4.2f, LockSpan = 3.2f; // a tuft and a lock, in blades and strands across

        /// <summary>The lie of the coats that are made now; the look switch <c>animals=off</c> keeps the old one.</summary>
        private static int Lay => LookProbe.AnimalsOff ? 0 : Tufted;

        /// <summary>What a hair takes from the tuft it stands in.</summary>
        private readonly struct Tuft
        {
            /// <summary>The tuft's own turn away from the lie of the coat (radians), its length and its tone (factors).</summary>
            public readonly float Turn, Length, Tone;

            /// <summary>0 in the middle of the tuft, 1 where it meets the next one.</summary>
            public readonly float Rim;

            /// <summary>The way from the hair to the tuft's middle, in half tufts.</summary>
            public readonly Vector3 Inward;

            public Tuft(float turn, float length, float tone, float rim, Vector3 inward)
            {
                Turn = turn;
                Length = length;
                Tone = tone;
                Rim = rim;
                Inward = inward;
            }
        }

        /// <summary>The tufts of one face: a loose grid of middles, a hair belongs to the nearest.</summary>
        private sealed class Tufts
        {
            private readonly int _nu, _nv;
            private readonly float _lenU, _lenV, _size;
            private readonly Vector3 _u, _v;
            private readonly Vector2[] _middles;
            private readonly Vector3[] _own; // x = turn, y = length, z = tone

            public Tufts(in Face f, float size, float turn, float length, float tone, System.Random rng)
            {
                (_lenU, _lenV, _size) = (f.LenU, f.LenV, size);
                _nu = Mathf.Clamp(Mathf.RoundToInt(_lenU / size), 1, 200);
                _nv = Mathf.Clamp(Mathf.RoundToInt(_lenV / size), 1, 200);
                _u = Scale(f.EdgeU, f.Size) / Mathf.Max(_lenU, 1e-5f);
                _v = Scale(f.EdgeV, f.Size) / Mathf.Max(_lenV, 1e-5f);
                _middles = new Vector2[_nu * _nv];
                _own = new Vector3[_nu * _nv];
                for (int i = 0; i < _middles.Length; i++)
                {
                    float shift = ((i / _nu) & 1) == 0 ? 0.35f : 0.65f; // every other row half a tuft on: no lines between them
                    _middles[i] = new Vector2(
                        ((i % _nu) + shift + Next(rng, -0.22f, 0.22f)) / _nu * _lenU,
                        ((i / _nu) + 0.5f + Next(rng, -0.22f, 0.22f)) / _nv * _lenV);
                    _own[i] = new Vector3(Next(rng, -turn, turn), Next(rng, 1f - length, 1f + length), Next(rng, 1f - tone, 1f + tone));
                }
            }

            public Tuft At(float a, float b)
            {
                var at = new Vector2(a * _lenU, b * _lenV);
                int iu = Mathf.FloorToInt((a * _nu) - 0.5f), iv = Mathf.FloorToInt((b * _nv) - 0.5f);
                float best = float.MaxValue, second = float.MaxValue;
                int own = 0;
                for (int k = 0; k < 4; k++)
                {
                    int cu = iu + (k & 1), cv = iv + (k >> 1);
                    if (cu < 0 || cv < 0 || cu >= _nu || cv >= _nv)
                    {
                        continue;
                    }

                    float d = (_middles[(cv * _nu) + cu] - at).magnitude;
                    if (d < best)
                    {
                        (second, best) = (best, d);
                        own = (cv * _nu) + cu;
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }

                float rim = 1f - Mathf.Clamp01((second - best) / (0.55f * _size));
                var way = (_middles[own] - at) / (0.5f * _size);
                return new Tuft(_own[own].x, _own[own].y, _own[own].z, rim, Vector3.ClampMagnitude((_u * way.x) + (_v * way.y), 1f));
            }
        }

        /// <summary><see cref="FeltFace"/> in tufts.</summary>
        private static void TuftedFace(Shape shape, in Box box, in Face f, float step, float length, System.Random rng)
        {
            int nu = Mathf.Max(1, Mathf.RoundToInt(f.LenU / step));
            int nv = Mathf.Max(1, Mathf.RoundToInt(f.LenV / step));
            bool tabs = box.Kind == Plumage;
            var tufts = new Tufts(f, step * TuftSpan, tabs ? 0.10f : 0.30f, tabs ? 0.04f : 0.12f, tabs ? 0.03f : 0.05f, rng);
            float loose = tabs ? 0.12f : 0.32f;
            for (int iv = 0; iv < nv; iv++)
            {
                float shift = tabs && (iv & 1) == 1 ? 0.75f : tabs ? 0.25f : 0.5f; // tabs lie like tiles on a roof
                for (int iu = 0; iu < nu; iu++)
                {
                    float a = Mathf.Clamp01((iu + shift + Next(rng, -loose, loose)) / nu);
                    float b = (iv + 0.5f + Next(rng, -loose, loose)) / nv;
                    float share = f.Grows(a, b) ? FaceFactor(box, f, a, b) : 0f;
                    if (share <= 0f)
                    {
                        continue;
                    }

                    // Shorter at the part's edge: the hair there would stick out past it, and every box had a fringe.
                    float edge = Mathf.Min(Mathf.Min(a, 1f - a) * f.LenU, Mathf.Min(b, 1f - b) * f.LenV);
                    share *= Mathf.Lerp(0.68f, 1f, Mathf.Clamp01(edge / (1.3f * length)));
                    TuftedBlade(shape, box, f, new Vector2(a, b), tufts.At(a, b), length * share, step, rng);
                }
            }
        }

        private static void TuftedBlade(Shape shape, in Box box, in Face f, Vector2 at, in Tuft tuft, float length, float spacing, System.Random rng)
        {
            var root = f.Surface(at.x, at.y, out Vector3 skin);
            float lean, width, bend;
            switch (box.Kind)
            {
                case Bristle: lean = 0.46f + (0.5f * tuft.Turn); width = 0.42f; bend = 0.3f; length *= 1.4f; break;
                case Plumage: lean = 1.24f; width = 0.80f; bend = 0.2f; length *= 1.75f; break;
                default: lean = 1.14f + (0.25f * tuft.Turn); width = 0.64f; bend = 0.5f; length *= 1.16f; break;
            }

            lean += Next(rng, -0.05f, 0.05f);
            length *= tuft.Length * (1f - (0.20f * tuft.Rim)) * Next(rng, 0.93f, 1.07f);
            var lie = Twist(Grain(box.Zone, skin), skin, tuft.Turn + Next(rng, -0.08f, 0.08f));
            var inward = tuft.Inward - (skin * Vector3.Dot(tuft.Inward, skin));
            if (box.Kind != Plumage)
            {
                lie = (lie + (inward * 0.32f)).normalized;
            }

            var dir = ((skin * Mathf.Cos(lean)) + (lie * Mathf.Sin(lean))).normalized;
            var side = Vector3.Cross(skin, lie).normalized;

            // The light goes over the whole tuft as over one round lock, not over every hair by itself.
            var jitter = new Vector3(Next(rng, -0.05f, 0.05f), Next(rng, -0.05f, 0.05f), Next(rng, -0.05f, 0.05f));
            var normal = f.NormalToCube(((skin * 0.88f) + (dir * 0.24f) - (inward * 0.22f) + jitter).normalized);
            float tone = tuft.Tone * (1f - (0.10f * tuft.Rim)) * Next(rng, 0.985f, 1.015f);
            AddBlade(shape, f, box.Kind == Plumage, new Hair(root, f.Uv(at.x, at.y), dir * length, side * (spacing * width), normal), tone, bend, (float)rng.NextDouble());
        }

        /// <summary>One blade: where it stands, the coat's colour under it, its length and half its width (metres), its normal.</summary>
        private readonly struct Hair
        {
            public readonly Vector3 Root, Along, Side, Normal;
            public readonly Vector2 Uv;

            public Hair(Vector3 root, Vector2 uv, Vector3 along, Vector3 side, Vector3 normal)
            {
                Root = root;
                Uv = uv;
                Along = along;
                Side = side;
                Normal = normal;
            }
        }

        private static void AddBlade(Shape shape, in Face f, bool tab, in Hair h, float tone, float bend, float phase)
        {
            var coat = new Vector4(h.Uv.x, h.Uv.y, phase, 1f / bend); // times the bend weight: the height on the hair, for the shader
            var rootData = new Vector4(h.Root.x, h.Root.y, h.Root.z, 0f);
            var low = new Color(0.66f * tone, 0f, 0f, 0f);
            var high = new Color(0.80f * tone, 0f, 0f, bend);
            int l = shape.Add(h.Root - f.ToCube(h.Side), h.Normal, low, coat, rootData);
            int r = shape.Add(h.Root + f.ToCube(h.Side), h.Normal, low, coat, rootData);
            int tip;
            if (tab)
            {
                // A flat tab with a rounded end: a small covert feather lying on the body.
                var mid = new Color(0.75f * tone, 0f, 0f, bend * 0.3f); // the next row covers most of what lies below it
                int ml = shape.Add(h.Root + f.ToCube((h.Along * 0.66f) - (h.Side * 0.94f)), h.Normal, mid, coat, rootData);
                int mr = shape.Add(h.Root + f.ToCube((h.Along * 0.66f) + (h.Side * 0.94f)), h.Normal, mid, coat, rootData);
                tip = shape.Add(h.Root + f.ToCube(h.Along), h.Normal, high, coat, rootData);
                shape.Tri(l, r, mr);
                shape.Tri(l, mr, ml);
                shape.Tri(ml, mr, tip);
            }
            else
            {
                tip = shape.Add(h.Root + f.ToCube(h.Along), h.Normal, high, coat, rootData);
                shape.Tri(l, r, tip);
            }

            shape.Blades++;
            shape.Reach = Mathf.Max(shape.Reach, f.ToCube(h.Along).magnitude);
        }
    }
}
