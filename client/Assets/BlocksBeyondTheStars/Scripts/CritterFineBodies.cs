// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The micro-fauna on desktop Medium and High: all 57 kinds as rounded bodies with walking legs, drawn wings, eyes and small lamps
    /// (<c>CritterFine.shader</c>). Low, Potato and the browser keep the bodies of boxes and the six glowing sprites
    /// (<see cref="CritterBodies"/>).
    /// <para>
    /// A form is modelled once per kind and design (<see cref="CritterFineForm"/>) and kept; a new critter takes the kept form in
    /// its own colours, which is a copy and no modelling. A form holds shares of five tones, never a colour, so every world
    /// dresses it anew.
    /// </para>
    /// The space is the old bodies': +Z ahead, +Y up, about one unit long, a walker's feet 0.14 under its middle.
    /// </summary>
    public static partial class CritterFineBodies
    {
        /// <summary>The micro-fauna as before, for a comparison: <c>critters=off</c>. Read when a critter appears.</summary>
        public static bool Off;

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
        };

        private static readonly Dictionary<int, Form> Forms = new Dictionary<int, Form>();
        private static readonly CritterFineForm Table = new CritterFineForm();
        private static Vertex[] _scratch = new Vertex[1024];
        private static Material _material;

        /// <summary>Whether a critter that appears now gets the finer form.</summary>
        public static bool Wanted => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium && Material() != null;

        /// <summary>The one material all of them share (null when the shader is missing from the build).</summary>
        public static Material Material()
        {
            if (_material == null)
            {
                var shader = Shader.Find("BlocksBeyondTheStars/CritterFine");
                if (shader != null)
                {
                    _material = new Material(shader) { name = "CritterFine" };
                }
            }

            return _material;
        }

        /// <summary>Fills <paramref name="mesh"/> with the form of a kind in the critter's own colours.</summary>
        /// <param name="kindIndex">The kind's place in <see cref="MicroFauna.Kinds"/>.</param>
        /// <param name="design">Which of its kind's forms it has: a wing design (<see cref="CritterWings"/>), a glow-worm's thread.</param>
        /// <param name="tint">The critter's colour (sRGB-authored), as the sprites and the plain bodies take it.</param>
        /// <param name="wash">How much white that tint was thinned with (<see cref="CritterTones.Deepen"/>).</param>
        /// <param name="accent">The honey insects' second colour in place of the dark tone.</param>
        public static void Fill(Mesh mesh, int kindIndex, int design, Color tint, float wash, float phase, Color? accent)
        {
            Form form = FormOf(kindIndex, design);
            var tones = new Tones(tint, wash, accent, MicroFauna.Kinds[kindIndex].Glow);
            int count = form.Points.Length;
            if (_scratch.Length < count)
            {
                _scratch = new Vertex[count * 2];
            }

            for (int i = 0; i < count; i++)
            {
                ref Vertex v = ref _scratch[i];
                v = form.Points[i];
                v.Colour = tones.Of(form.Inks[i]);
                if (KeepsTime(v.Part.x))
                {
                    v.Beat.x += phase;
                }
            }

            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.Clear();
            mesh.SetVertexBufferParams(count, Layout);
            mesh.SetVertexBufferData(_scratch, 0, 0, count, 0, quiet);
            mesh.SetIndexBufferParams(form.Tris.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(form.Tris, 0, 0, form.Tris.Length, quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, form.Tris.Length), quiet);
            mesh.bounds = form.Bounds;
        }

        /// <summary>True for the motions that run by the clock, which every critter starts at its own time. The others follow the
        /// way it goes.</summary>
        private static bool KeepsTime(float move)
            => Mathf.Abs(move) == 1f || move == CritterFineForm.Wag || move == CritterFineForm.Draw || move == CritterFineForm.Hang || move == CritterFineForm.Orbit;

        private static Form FormOf(int kindIndex, int design)
        {
            int key = (kindIndex * 64) + design;
            if (!Forms.TryGetValue(key, out var form))
            {
                Shape(Table, MicroFauna.Kinds[kindIndex], design);
                Forms[key] = form = new Form(Table);
            }

            return form;
        }

        /// <summary>Models one kind on the table.</summary>
        internal static void Shape(CritterFineForm f, CritterKind kind, int design)
        {
            f.Begin();
            switch (kind.Build)
            {
                case CritterBuild.None: Lamp(f, kind.Key, design); break;
                case CritterBuild.Moth: Moth(f, kind.Key, design); break;
                case CritterBuild.Buzzer: Buzzer(f, kind.Key); break;
                case CritterBuild.Dragonfly: Dragonfly(f); break;
                case CritterBuild.Fluff: Fluff(f); break;
                case CritterBuild.Balloon: Balloon(f); break;
                default: ShapeLand(f, kind, design); break;
            }
        }

        /// <summary>A tone that gives its kind's light: only the kinds that glow have one, for the rest it is the plain tone.</summary>
        private static Ink Glow(Ink ink) => ink.Lit(1f);

        /// <summary>The five tones of one critter, all from its one tint. The dark one is the accent of an insect that has one.</summary>
        private readonly struct Tones
        {
            private readonly Color _main, _light, _dark, _pale;
            private readonly float _glow;

            public Tones(Color tint, float wash, Color? accent, bool glows)
            {
                var deep = CritterTones.Deepen(tint.r, tint.g, tint.b, wash);
                var main = new Color(deep.R, deep.G, deep.B, 1f);
                _main = ShaderColor.Srgb(main);
                _light = ShaderColor.Srgb(Color.Lerp(main, Color.white, 0.42f));
                _dark = ShaderColor.Srgb(accent ?? new Color(main.r * 0.30f, main.g * 0.30f, main.b * 0.30f, 1f));
                _pale = ShaderColor.Srgb(Color.Lerp(main, new Color(0.96f, 0.94f, 0.90f), 0.72f));
                _glow = glows ? 1f : 0f;
            }

            public Color Of(in Ink ink)
            {
                Color c = (_main * ink.Main) + (_light * ink.Light) + (_dark * ink.Dark) + (_pale * ink.Pale);
                c.a = ink.Glow * _glow;
                return c;
            }
        }

        /// <summary>A kept form: its points without colour, their inks, its triangles.</summary>
        private sealed class Form
        {
            public readonly Vertex[] Points;
            public readonly Ink[] Inks;
            public readonly ushort[] Tris;
            public readonly Bounds Bounds;

            public Form(CritterFineForm f)
            {
                Points = new Vertex[f.Verts.Count];
                Inks = f.Inks.ToArray();
                Tris = new ushort[f.Tris.Count];
                float reach = 0.6f, top = 0.6f;
                for (int i = 0; i < Points.Length; i++)
                {
                    Points[i] = new Vertex { At = f.Verts[i], Normal = f.Normals[i], Part = f.Parts[i], Beat = f.Beats[i], Skin = f.Skins[i] };
                    reach = Mathf.Max(reach, new Vector2(f.Verts[i].x, f.Verts[i].z).magnitude);
                    top = Mathf.Max(top, Mathf.Abs(f.Verts[i].y));
                }

                for (int i = 0; i < Tris.Length; i++)
                {
                    Tris[i] = (ushort)f.Tris[i];
                }

                // Wings and tails move in the shader: a box that holds every pose.
                top = Mathf.Max(top, reach);
                Bounds = new Bounds(Vector3.zero, new Vector3(reach, top, reach) * 2.3f);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 At, Normal;
            public Color Colour;
            public Vector4 Part, Beat, Skin;
        }
    }
}
