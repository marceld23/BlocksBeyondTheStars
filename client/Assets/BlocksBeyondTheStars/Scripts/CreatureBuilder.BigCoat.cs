// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The coat of a titan and of a colossus: a pattern that belongs to the whole body (<see cref="BigCoat"/>) instead of the
    /// 0.6 m tile of the other animals, which on a trunk ten metres long is the same few blotches in rows. <see cref="CoatKit"/>
    /// bakes the bigger picture, and once the body stands, <see cref="LayBigCoat"/> gives the parts that wear it the texture
    /// coordinates of the unrolled skin. Neither adds a renderer or a material to draw. Whether an animal gets one is decided once,
    /// before its first part (<see cref="BigCoats.RoomFor"/>), so no body wears big and small marks side by side.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        /// <summary>The pictures, the pattern masks they are made from, and the meshes with the coordinates of a big coat: all
        /// shared by every animal of the species. They are big, so they do not stay for ever like the small coats: when the shelf
        /// is full, what no living animal wears goes.</summary>
        private static class BigCoats
        {
            private const int MaxPictures = 64;  // up to sixteen times an ordinary coat each: ~22 MB with their mip chains
            private const int MostOfOne = 9;     // a glowing animal: every part role that glows has a picture of its own
            private const int MaxMeshes = 1024;  // some twenty animals' worth
            private const int MaxMasks = 6;      // kept for the next hide or the angry colours of the same species
            private const float FallApart = 10f; // seconds the pieces of a beaten animal may still fly about in its coat

            public static readonly Dictionary<(string Hide, CoatPattern Pattern, CoatPart Lie, uint Seed, int Own, int Mark, GlowPattern Glow, int GlowRgb, CoatPart GlowPart, int Size), Texture2D> Pictures
                = new Dictionary<(string, CoatPattern, CoatPart, uint, int, int, GlowPattern, int, CoatPart, int), Texture2D>();

            private static readonly Dictionary<(CoatPattern Pattern, CoatPart Lie, uint Seed, int Size), float[]> Masks = new Dictionary<(CoatPattern, CoatPart, uint, int), float[]>();
            private static readonly Dictionary<(Mesh Basis, string Place), Mesh> Meshes = new Dictionary<(Mesh, string), Mesh>();
            private static readonly Dictionary<GameObject, HashSet<Object>> Wearers = new Dictionary<GameObject, HashSet<Object>>();
            private static readonly List<int> Triangles = new List<int>();

            /// <summary>Asked before an animal is built (or built anew: then its old coat counts no more): true when there is room
            /// for all the pictures it may need. False only while the living ones wear the whole shelf; it gets the small coat then.</summary>
            public static bool RoomFor(GameObject animal)
            {
                foreach (var one in new List<GameObject>(Wearers.Keys))
                {
                    if (one == null || one == animal)
                    {
                        Wearers.Remove(one);
                    }
                }

                if (Pictures.Count + MostOfOne > MaxPictures || Meshes.Count > MaxMeshes)
                {
                    DropUnworn();
                }

                return Pictures.Count + MostOfOne <= MaxPictures;
            }

            /// <summary>Notes the pictures and meshes a finished animal wears.</summary>
            public static void Wear(GameObject animal, HashSet<Object> things) => Wearers[animal] = things;

            private static void DropUnworn()
            {
                var worn = new HashSet<Object>();
                foreach (var things in Wearers.Values)
                {
                    worn.UnionWith(things);
                }

                var gone = new HashSet<Object>();
                Drop(Pictures, worn, gone);
                Drop(Meshes, worn, gone);
                foreach (var key in new List<(Color, Texture2D Tex, float, Vector2, CreatureHideSkins.Skin, float)>(LitCache.Keys))
                {
                    if (!ReferenceEquals(key.Tex, null) && gone.Contains(key.Tex))
                    {
                        Object.Destroy(LitCache[key], FallApart);
                        LitCache.Remove(key);
                    }
                }

                foreach (var thing in gone)
                {
                    if (thing is Mesh mesh)
                    {
                        FormMeshes.Corners.Remove(mesh);
                    }

                    Object.Destroy(thing, FallApart);
                }
            }

            private static void Drop<TKey, TThing>(Dictionary<TKey, TThing> shelf, HashSet<Object> worn, HashSet<Object> gone)
                where TThing : Object
            {
                foreach (var entry in new List<KeyValuePair<TKey, TThing>>(shelf))
                {
                    if (!worn.Contains(entry.Value))
                    {
                        shelf.Remove(entry.Key);
                        gone.Add(entry.Value);
                    }
                }
            }

            public static float[] MaskOf(CoatPattern pattern, CoatPart lie, uint seed, int size)
            {
                var key = (pattern, lie, seed, size);
                if (!Masks.TryGetValue(key, out var mask))
                {
                    if (Masks.Count >= MaxMasks)
                    {
                        Masks.Clear();
                    }

                    Masks[key] = mask = BigCoat.Mask(pattern, lie, seed, size, PatternTileBytes);
                }

                return mask;
            }

            /// <summary><paramref name="basis"/> with the coordinates of the unrolled skin on the submeshes in <paramref name="slots"/>
            /// (one bit each). <paramref name="toSkin"/> takes the part's corners to the animal, in units.</summary>
            public static Mesh Laid(Mesh basis, in Matrix4x4 toSkin, int slots, int placement)
            {
                var key = (basis, PlaceKey(toSkin, slots, placement));
                if (Meshes.TryGetValue(key, out var laid) && laid != null)
                {
                    return laid;
                }

                var corners = basis.vertices;
                var points = new System.Numerics.Vector3[corners.Length];
                for (int i = 0; i < corners.Length; i++)
                {
                    var at = toSkin.MultiplyPoint3x4(corners[i]);
                    points[i] = new System.Numerics.Vector3(at.x, at.y, at.z);
                }

                Triangles.Clear();
                for (int slot = 0; slot < basis.subMeshCount; slot++)
                {
                    if ((slots & (1 << slot)) != 0)
                    {
                        Triangles.AddRange(basis.GetTriangles(slot));
                    }
                }

                var old = basis.uv;
                var uvs = System.Array.ConvertAll(old, uv => new System.Numerics.Vector2(uv.x, uv.y));
                TiledCube.Placement(placement, out float du, out float dv, out _);
                BigCoat.Lay(points, Triangles, new System.Numerics.Vector2(du, dv), uvs);
                laid = Object.Instantiate(basis);
                laid.name = "CreatureBigCoat";
                laid.uv = System.Array.ConvertAll(uvs, uv => new Vector2(uv.X, uv.Y));
                Meshes[key] = laid;
                if (FormMeshes.Corners.TryGetValue(basis, out var rest))
                {
                    FormMeshes.Corners[laid] = rest; // the same shape: the lying animal is measured the same way
                }

                return laid;
            }

            /// <summary>Where a part sits on its animal, to half a percent of the unit: the same for the animals of a species (a value
            /// just between two steps may fall either way on one of another size and costs a mesh of its own).</summary>
            private static string PlaceKey(in Matrix4x4 m, int slots, int placement)
            {
                var text = new StringBuilder(80).Append(slots).Append('/').Append(placement);
                for (int row = 0; row < 3; row++)
                {
                    for (int column = 0; column < 4; column++)
                    {
                        text.Append(' ').Append(Mathf.RoundToInt(m[row, column] * 200f).ToString(CultureInfo.InvariantCulture));
                    }
                }

                return text.ToString();
            }
        }

        /// <summary>
        /// Lays the big coat round the finished body. Called while the parts still stand in their rest pose and before the
        /// animator measures them. <paramref name="unit"/> is the animal's unit in metres and <paramref name="back"/> the height of
        /// its back: there the pattern of the flanks goes on over the edge (<see cref="BigCoat.BackLine"/> says how nearly).
        /// </summary>
        private void LayBigCoat(Transform body, float unit, float back)
        {
            if (!_coat.WearsBig)
            {
                return;
            }

            var toSkin = Matrix4x4.TRS(new Vector3(0f, BigCoat.BackLine - (back / unit), 0f), Quaternion.identity, Vector3.one / unit);
            int placement = _placement & 3; // the four shifts; mirrored, the picture would not meet itself at the seams
            var worn = new HashSet<Object>(_coat.BigPictures);
            foreach (var renderer in _renderers)
            {
                int slots = renderer != null ? _coat.BigSlots(renderer.sharedMaterials) : 0;
                var filter = slots != 0 ? renderer.GetComponent<MeshFilter>() : null;
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                var place = toSkin * OnBody(filter.transform, body);
                Mesh round = RoundLod.RoundOf(filter), sharp = RoundLod.SharpOf(filter);
                var near = BigCoats.Laid(round != null ? round : filter.sharedMesh, place, slots, placement);
                worn.Add(near);
                if (sharp != null)
                {
                    var far = BigCoats.Laid(sharp, place, slots, placement);
                    worn.Add(far);
                    RoundLod.Assign(filter, near, far, GameLook.RoundShare);
                }
                else
                {
                    filter.sharedMesh = near;
                }
            }

            BigCoats.Wear(body.parent.gameObject, worn);
        }

        /// <summary>From a part to its body, joint by joint. The way through the world would depend on where the animal stands: far
        /// from the origin its rounding gives every animal meshes of its own.</summary>
        private static Matrix4x4 OnBody(Transform part, Transform body)
        {
            var place = Matrix4x4.identity;
            for (var at = part; at != null && at != body; at = at.parent)
            {
                place = Matrix4x4.TRS(at.localPosition, at.localRotation, at.localScale) * place;
            }

            return place;
        }

        private sealed partial class CoatKit
        {
            private readonly Dictionary<Material, Texture2D> _pictures = new Dictionary<Material, Texture2D>();

            /// <summary>True on a titan and a colossus: a pattern over the whole body is baked as one big picture. Set it before the
            /// first material is asked for, from <see cref="BigCoats.RoomFor"/>.</summary>
            public bool Big { get; set; }

            /// <summary>True when a part of this animal wears a big picture: its body has to be laid (<see cref="LayBigCoat"/>).</summary>
            public bool WearsBig => _pictures.Count > 0;

            public ICollection<Texture2D> BigPictures => _pictures.Values;

            /// <summary>Which of a renderer's materials are big pictures, one bit each.</summary>
            public int BigSlots(Material[] materials)
            {
                int slots = 0;
                for (int i = 0; i < materials.Length; i++)
                {
                    slots |= materials[i] != null && _pictures.ContainsKey(materials[i]) ? 1 << i : 0;
                }

                return slots;
            }

            /// <summary>A pattern or a glow over the whole trunk. The placed ones (a stripe, a cape, an eye band, tail rings) are parts
            /// or bands of their own, and the countershading is one step from top to bottom: they stay as on every animal.</summary>
            private bool WholeBody => Big && (Glow != GlowPattern.None
                || (CreatureCoat.Coverage(Pattern, CoatPart.Torso) == CoatCoverage.Masked && !CreatureCoat.PinsV(Pattern, CoatPart.Torso)));

            /// <summary>The material of a part of a very big animal, or null for the ordinary coat.</summary>
            private Material BigMat(CoatPart part)
            {
                if (!WholeBody || CreatureCoat.PinsV(Pattern, part))
                {
                    return null;
                }

                string hide = _hides.For(part);
                var (own, mul) = part is CoatPart.Belly or CoatPart.Ornament ? (_belly, _bellyMul) : (_body, _bodyMul);
                var coverage = CreatureCoat.Coverage(Pattern, part);
                bool glows = GlowMasks.Coverage(Glow, part) != CoatCoverage.None;
                if (!glows && coverage != CoatCoverage.Masked)
                {
                    var plain = BigPlain(hide, coverage == CoatCoverage.Full ? _mark : own, mul);
                    if (plain != null)
                    {
                        _mats[part] = plain;
                    }

                    return plain;
                }

                var picture = BigPicture(part, hide, own, coverage, glows);
                var m = Worn(Scaled(Color.white, mul), hide, picture, glows ? GlowMasks.Strength : 0f);
                _metres[m] = CreatureHides.TileMetresOf(hide);
                _pictures[m] = picture;
                _mats[part] = m;
                return m;
            }

            /// <summary>
            /// A part in one colour (the belly, the jaw, the lids) beside a baked pattern: its colour is baked into the tile too. As the
            /// material's own colour it goes through one conversion more than the picture next to it and comes out much darker and
            /// redder: the belly read as a dark board under the trunk and the jaw as a red plate. Null = the ordinary way.
            /// </summary>
            private Material BigPlain(string hide, Color own, float mul)
            {
                if (!WholeBody)
                {
                    return null;
                }

                var key = (hide ?? string.Empty, CoatPattern.None, CoatMasks.Variant.None, 0u, Pack(own), 0, GlowPattern.None, 0, CoatPart.Torso, SkinOf(hide) != null);
                if (!BakedCoats.TryGetValue(key, out var tile) || tile == null)
                {
                    if (BakedCoats.Count >= MaxBakedCoats)
                    {
                        return null;
                    }

                    tile = CoatTexture(CoatBake.Bake(TexelsOf(hide), own.r, own.g, own.b, own.r, own.g, own.b, null, null, 0f, 0f, 0f), "CreatureCoat");
                    BakedCoats[key] = tile;
                }

                var m = Worn(Scaled(Color.white, mul), hide, tile);
                _metres[m] = CreatureHides.TileMetresOf(hide);
                return m;
            }

            private Texture2D BigPicture(CoatPart part, string hide, Color own, CoatCoverage coverage, bool glows)
            {
                // Finer where the hide has its own surface (the desktop from Medium up), a quarter of it on the others.
                int size = _grain > 0f ? CoatMasks.Size * 4 : CoatMasks.Size * 2;
                var lie = coverage == CoatCoverage.Masked ? BigCoat.Lie(Pattern, OneOfItsKind(part)) : CoatPart.Belly;
                var glow = glows ? Glow : GlowPattern.None;
                var key = (hide ?? string.Empty, Pattern, lie, _maskSeed, Pack(own), Pack(_mark), glow, Pack(_glowColour), glows ? part : CoatPart.Torso, size);
                if (BigCoats.Pictures.TryGetValue(key, out var picture) && picture != null)
                {
                    return picture;
                }

                var mask = coverage == CoatCoverage.Masked ? BigCoats.MaskOf(Pattern, lie, _maskSeed, size) : null;
                picture = BigTexture(BigCoat.Bake(TexelsOf(hide), (own.r, own.g, own.b), (_mark.r, _mark.g, _mark.b), mask,
                    glows ? GlowMasks.Draw(glow, part, _maskSeed) : null, (_glowColour.r, _glowColour.g, _glowColour.b), size), size);
                BigCoats.Pictures[key] = picture;
                return picture;
            }

            /// <summary>Parts whose stripes run the same way share one picture: those that stand (a leg, a neck) and those that lie.</summary>
            private CoatPart OneOfItsKind(CoatPart part) => CoatMasks.VariantOf(Pattern, part) == CoatMasks.Variant.AlongY ? CoatPart.Limb : CoatPart.Torso;

            private byte[] TexelsOf(string hide)
            {
                var skin = SkinOf(hide);
                return skin != null ? skin.Texels : hide != null && NormalizedHides.TryGetValue(hide, out var texels) ? texels : null;
            }

            /// <summary>One texel is centimetres wide on an animal this big: read softly, the marks have round edges and no steps.</summary>
            private static Texture2D BigTexture(byte[] rgba, int size)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "CreatureBigCoat",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    ignoreMipmapLimit = true,
                };
                tex.SetPixelData(rgba, 0);
                tex.Apply(true, true);
                return tex;
            }
        }
    }
}
