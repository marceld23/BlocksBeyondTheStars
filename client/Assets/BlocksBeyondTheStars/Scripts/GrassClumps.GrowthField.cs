// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    public sealed partial class GrassClumps
    {
        /// <summary>The shader pass of the dark foot: its name and its light mode, so the switch finds it by either.</summary>
        private const string FootPass = "SRPDefaultUnlit";

        /// <summary>One small thing, placed and painted: what one instance of the draw needs.</summary>
        private struct GrowthThing
        {
            public GrowthKind Kind;
            public float Foot;
            public Matrix4x4 Matrix;
            public Vector4 Tile, Light, Accent;
        }

        /// <summary>The groups of one chunk: the mesher's cells and what stands on them.</summary>
        private sealed class GrowthPatch
        {
            private static ulong _stamps;

            private int _palette = -1, _atlas = -1, _state = -1;
            private Vector3 _pos;

            public readonly List<GrowthCell> Cells = new List<GrowthCell>();
            public readonly List<GrowthThing> Leaders = new List<GrowthThing>(); // drawn far (GrowthItem.Far) …
            public readonly List<GrowthThing> Rest = new List<GrowthThing>();    // … and what stands around them

            /// <summary>Another number after every build, never twice: the field sees by it that something changed.</summary>
            public ulong Stamp { get; private set; }

            /// <summary>The squared distance from the camera to the chunk's box when it last showed itself.</summary>
            public float Apart { get; set; }

            public void Take(List<GrowthCell> cells)
            {
                Cells.Clear(); // the things stay until they are built anew: the field may still collect them this frame
                _state = -1;
                if (cells != null)
                {
                    Cells.AddRange(cells);
                }
            }

            public bool IsStale(Vector3 pos)
                => _state != GrowthState || _palette != _paletteVersion || _atlas != _atlasVersion || _pos != pos;

            public void Begin(Vector3 pos)
            {
                Leaders.Clear();
                Rest.Clear();
                _state = GrowthState;
                _palette = _paletteVersion;
                _atlas = _atlasVersion;
                _pos = pos;
                if (Stamp != 0)
                {
                    GrowthField.Hurry(); // the ground under it changed: a tuft must not hang where a block was dug
                }

                ulong s = unchecked(++_stamps * 0x9E3779B97F4A7C15UL);
                Stamp = unchecked((s ^ (s >> 29)) * 0xBF58476D1CE4E5B9UL); // spread out, so that sums of stamps tell sets apart
            }
        }

        /// <summary>
        /// Draws the groups of all chunks together. A draw per kind and chunk meant 50 to 130 of them for a few hundred things;
        /// the wider reach would have made that 500. Here it is one per kind and square of the land. The squares lie fixed in the
        /// world and not around the camera: the boxes of four quarters all meet at the camera, so for somebody who walks on the
        /// ground none of them was ever out of view and the whole field went through every pass. The chunks in reach show
        /// themselves each frame; what they showed is collected anew when it changed or the camera walked on, at most every few
        /// frames, and nothing is touched in between.
        /// </summary>
        private static class GrowthField
        {
            // The squares repeat after this many: farther apart than the field ever reaches, so two never share a batch.
            private const int Across = 5, Squares = Across * Across;
            private const int Slots = (GroundGrowthRules.Kinds + 1) * Squares; // the last kind is the dark foot
            private const int PatientFrames = 8, HastyFrames = 2;
            private const float Stride = 3f; // the camera's way until the things are collected anew …
            private const float Spare = 4f;  // … and how much farther than drawn they are collected: more than it can walk till then

            private static readonly List<GrowthPatch> Shown = new List<GrowthPatch>();
            private static readonly List<Batch>[] Field = new List<Batch>[Slots];
            private static readonly int[] Filled = new int[Slots];
            private static readonly Mesh[] Shapes = new Mesh[GroundGrowthRules.Kinds + 1];
            private static Material _footMaterial;
            private static ulong _shownSum, _filledSum;
            private static Vector3 _filledAt;
            private static int _filledFrame, _count, _layer, _drawers;
            private static float _side; // how wide a square is, in metres
            private static bool _hurry;

            /// <summary>A chunk drawer came or went; with the last one the buffers on the graphics card go too.</summary>
            public static void Join() => _drawers++;

            public static void Leave()
            {
                if (--_drawers <= 0)
                {
                    Release();
                }
            }

            public static void Hurry() => _hurry = true;

            public static void Show(GrowthPatch patch, float distanceSq, int layer)
            {
                if (patch.Leaders.Count + patch.Rest.Count > 0)
                {
                    patch.Apart = distanceSq;
                    Shown.Add(patch);
                    _shownSum = unchecked(_shownSum + patch.Stamp);
                    _layer = layer;
                }
            }

            /// <summary>Once a frame, before the chunks show themselves again: draws what they showed in the last one.</summary>
            public static void Tick()
            {
                if (_cam != null && _atlas != null && IsDue())
                {
                    Collect();
                }

                Shown.Clear();
                _shownSum = 0;
                if (_heartRange > 0f && _count > 0 && _atlas != null)
                {
                    Draw();
                }
            }

            private static bool IsDue()
            {
                int waited = Time.frameCount - _filledFrame;
                if (waited < PatientFrames)
                {
                    return _hurry && waited >= HastyFrames;
                }

                bool stepped = GameLook.AdaptGrowthRange(_count); // one step of the range each time
                return stepped || _hurry || _shownSum != _filledSum || (_camPos - _filledAt).sqrMagnitude > Stride * Stride;
            }

            private static void Collect()
            {
                _filledFrame = Time.frameCount;
                _filledAt = _camPos;
                _filledSum = _shownSum;
                _hurry = false;
                _count = 0;
                System.Array.Clear(Filled, 0, Slots);
                // With squares of 40 m on High about as many draws are in view as with one per chunk before the reach grew, and what
                // lies behind the camera is dropped. Medium's small field gets smaller ones.
                _side = GameLook.GrowthThin ? 24f : 40f;
                float heart = Square(_heartRange), fill = Square(_fillRange), foot = _footRange > 0f ? Square(_footRange) : 0f;
                foreach (var patch in Shown)
                {
                    Gather(patch.Leaders, heart, foot);
                    if (patch.Apart <= fill)
                    {
                        Gather(patch.Rest, fill, foot); // four in five things: the far chunks need not be looked through for them
                    }
                }

                for (int slot = 0; slot < Slots; slot++)
                {
                    for (int b = 0; b < Filled[slot]; b++)
                    {
                        Field[slot][b].Commit();
                    }
                }

                if (_count == 0)
                {
                    Release();
                }
            }

            private static void Gather(List<GrowthThing> things, float reach, float foot)
            {
                foreach (var thing in things)
                {
                    float apart = (new Vector3(thing.Matrix.m03, thing.Matrix.m13, thing.Matrix.m23) - _camPos).sqrMagnitude;
                    if (apart <= reach)
                    {
                        Place(thing, apart < foot);
                    }
                }
            }

            private static float Square(float range) => (range + Spare) * (range + Spare);

            private static int Strip(float at) => ((Mathf.FloorToInt(at / _side) % Across) + Across) % Across;

            private static void Place(in GrowthThing thing, bool withFoot)
            {
                var m = thing.Matrix;
                int square = Strip(m.m03) + (Strip(m.m23) * Across);
                Put(((int)thing.Kind * Squares) + square, m, thing.Tile, thing.Light, thing.Accent);
                _count++;
                if (withFoot && thing.Foot > 0.03f)
                {
                    var disc = Matrix4x4.TRS(new Vector3(m.m03, m.m13, m.m23), Quaternion.identity, new Vector3(thing.Foot, 1f, thing.Foot));
                    Put((GroundGrowthRules.Kinds * Squares) + square, disc, thing.Tile, thing.Light, thing.Accent);
                }
            }

            private static void Put(int slot, in Matrix4x4 matrix, Vector4 tile, Vector4 light, Vector4 accent)
            {
                var list = Field[slot] ??= new List<Batch>();
                if (Filled[slot] == 0 || list[Filled[slot] - 1].Count == BatchSize)
                {
                    if (Filled[slot] == list.Count)
                    {
                        list.Add(new Batch());
                    }

                    list[Filled[slot]++].Begin();
                }

                list[Filled[slot] - 1].Add(matrix, tile, light, accent);
            }

            private static void Draw()
            {
                var material = ClumpMaterial();
                if (material == null)
                {
                    return;
                }

                for (int slot = 0; slot < Slots; slot++)
                {
                    int kind = slot / Squares;
                    for (int b = 0; b < Filled[slot]; b++)
                    {
                        Field[slot][b].Draw(ShapeOf(kind), kind == GroundGrowthRules.Kinds ? FootMaterial(material) : material, _layer);
                    }
                }
            }

            private static Mesh ShapeOf(int kind)
            {
                if (Shapes[kind] == null)
                {
                    Shapes[kind] = kind == GroundGrowthRules.Kinds ? BuildFoot() : BuildGrowthMesh((GrowthKind)kind);
                }

                return Shapes[kind];
            }

            /// <summary>The clumps' shader with its foot pass only, drawn after the ground and the things: it darkens what is there.</summary>
            private static Material FootMaterial(Material clump)
            {
                if (_footMaterial == null)
                {
                    _footMaterial = new Material(clump.shader) { name = "GrowthFoot", enableInstancing = true, renderQueue = 2460 };
                    _footMaterial.SetFloat("_BbtsFoot", 1f);
                    foreach (string pass in new[] { "GrassClumpForward", "UniversalForward", "DepthOnly", "DepthNormals" })
                    {
                        _footMaterial.SetShaderPassEnabled(pass, false);
                    }
                }

                return _footMaterial;
            }

            private static void Release()
            {
                foreach (var list in Field)
                {
                    list?.ForEach(batch => batch.Release());
                    list?.Clear();
                }

                System.Array.Clear(Filled, 0, Slots);
                _count = 0;
            }
        }
    }
}
