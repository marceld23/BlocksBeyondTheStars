// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- crystal far forms
    //
    // A crystal plant's place in the chunk mesh used to be the cone it collides with. Where the plant bodies end (32 m on High,
    // 16 m on Medium) or are not drawn at all (Low, Potato, the browser), that cone was the plant: smooth, and as wide as the
    // block. It is drawn as a few cut stones now (CrystalFarForms in Client.Core), with the tile, tint, glow and light the cone
    // had and the mark that hides it behind the near body. The cone stays the collider. A bred plant's crystal parts too.
    // LookProbe.BevelOff brings the cone back.
    public static partial class ChunkMesher
    {
        /// <summary>The far forms as the mesher's faces, by kind and variant. Shared by every meshing thread, never changed.</summary>
        private static class CrystalFar
        {
            private static readonly List<BlockShapeGeometry.Face>[] Faces = BuildAll();

            public static List<BlockShapeGeometry.Face> Of(byte kind, int hash)
                => kind == CrystalFarForms.None ? null : Faces[((kind - 1) * CrystalFarForms.Variants) + (int)((uint)hash % CrystalFarForms.Variants)];

            private static List<BlockShapeGeometry.Face>[] BuildAll()
            {
                var all = new List<BlockShapeGeometry.Face>[CrystalFarForms.Cup * CrystalFarForms.Variants];
                for (int i = 0; i < all.Length; i++)
                {
                    var list = all[i] = new List<BlockShapeGeometry.Face>();
                    foreach (var f in CrystalFarForms.Build(1 + (i / CrystalFarForms.Variants), i % CrystalFarForms.Variants))
                    {
                        // The facet brings its own place on the tile: Finish would lay a facet that looks mostly up flat on
                        // it, and the shader bends the plant by that place (CrystalFarForms.Facet.OnTile).
                        var face = new BlockShapeGeometry.Face(ToUnity(f.A), ToUnity(f.B), ToUnity(f.C), ToUnity(f.D), f.IsQuad,
                            ToUnity(f.OnTile(f.A)), ToUnity(f.OnTile(f.B)), ToUnity(f.OnTile(f.C)), ToUnity(f.OnTile(f.D)), 0);
                        list.Add(face.Finish(ShapePart.Body));
                    }
                }

                return all;
            }

            private static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

            private static Vector2 ToUnity(System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);
        }

        private sealed partial class BlockTraits
        {
            private byte[] _crystalFar;

            /// <summary>The far form of a solid plant that collides as a cone (<see cref="CrystalFarForms.KindOf"/>), built lazily
            /// like the scrub table.</summary>
            public byte CrystalFarOf(BlockId id)
            {
                var table = _crystalFar ?? BuildCrystalFar();
                return id.Value < table.Length ? table[id.Value] : CrystalFarForms.None;
            }

            private byte[] BuildCrystalFar()
            {
                var table = new byte[_flags.Length];
                for (int i = 0; i < table.Length; i++)
                {
                    table[i] = CrystalFarForms.KindOf(Content.BlockById(new BlockId((ushort)i))?.Key);
                }

                _crystalFar = table;
                return table;
            }
        }
    }
}
