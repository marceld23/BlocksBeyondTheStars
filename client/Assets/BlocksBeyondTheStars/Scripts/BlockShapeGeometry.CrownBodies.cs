// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // The near forms of the crown bodies (#4724): the giant flower, the mushroom cap, the Fifi blossom. Each face carries in its
    // texture coordinates the place on the block's picture its colour comes from: one place for a small cube, the place in the
    // cell for the closed cube in the middle.
    internal static partial class BlockShapeGeometry
    {
        public const int CrownFormSoftBody = 5;  // loose cubes
        public const int CrownFormSlabBody = 6;  // a closed cube with small ones around it
        public const int CrownFormCapBody = 7;   // the same over a closed plate

        public static int CrownFormOf(CrownBodyKind kind)
            => kind == CrownBodyKind.Cap ? CrownFormCapBody : CrownBodies.HasCore(kind) ? CrownFormSlabBody : CrownFormSoftBody;

        /// <summary>The faces of a crown body, six for each box.</summary>
        public static List<Face> CrownBody(int form, int variant, bool inner)
        {
            var faces = new List<Face>();
            var kind = form == CrownFormCapBody ? CrownBodyKind.Cap : form == CrownFormSlabBody ? CrownBodyKind.Slab : CrownBodyKind.Petals;
            var filling = form == CrownFormSoftBody ? CrownBodyBoxes.LooseInner : CrownBodyBoxes.Inner;
            foreach (var box in inner ? filling : CrownBodyBoxes.Outer(kind, variant))
            {
                int first = faces.Count;
                Box(faces, box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z, (ShapePart)box.Part);
                if (!box.Core)
                {
                    var middle = (box.Min + box.Max) * 0.5f;
                    OneColour(faces, first, new Vector3(middle.X, middle.Y, middle.Z));
                }
            }

            return faces;
        }

        private static void OneColour(List<Face> faces, int first, Vector3 middle)
        {
            var at = CrownBodies.ColourPlace(new System.Numerics.Vector3(middle.x, middle.y, middle.z));
            var uv = new Vector2(at.X, at.Y);
            for (int i = first; i < first + 6; i++)
            {
                var f = faces[i];
                faces[i] = new Face(f.A, f.B, f.C, f.D, uv, uv, uv, uv).Finish(f.Part);
            }
        }
    }
}
