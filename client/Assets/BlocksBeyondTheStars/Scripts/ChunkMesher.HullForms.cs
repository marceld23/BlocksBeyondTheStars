// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- slopes on a hull (#4762)
    //
    // A cube cuts the edge toward a formed neighbour with its bevel, so a flat hull that runs on into a ramp showed a groove
    // of BevelAmount along the ridge and around the foot of every slope. No light came through it: a formed cell always draws
    // all its faces. On a ship (a build with hull paint) a cube beside a slope that covers the whole shared side (the foot or
    // the high wall of a ramp, BlockShapeFacts.SlopeFillsSide) now treats that side as closed: no face there, no bevel along
    // it, and the plates meet edge to edge. The slope still draws its own side, so nothing opens. Planets and bases build
    // without a paint resolver and keep their bevel.
    public static partial class ChunkMesher
    {
        private sealed partial class MeshBuild
        {
            /// <summary>The build is a ship or a vehicle: it has a hull paint resolver.</summary>
            public bool HullForms;

            /// <summary>Whether the cell closes the cube face (<paramref name="face"/>, an index of <see cref="Faces"/>) that looks
            /// into it: a slope of an opaque block without a painted design whose side toward the cube is a full square.</summary>
            public bool HullSlopeSeals(int px, int py, int pz, int face)
            {
                if (!HullForms || Shape == null)
                {
                    return false;
                }

                int form = Shape(px, py, pz);
                var dir = Faces[face];
                return !ShapeCode.IsCube(form) && ShapeCode.DesignOf(form) == 0
                    && BlockShapeFacts.SlopeFillsSide(form, -dir.X, -dir.Y, -dir.Z)
                    && !Traits.ExposesOpaqueFace(World(px, py, pz));
            }
        }
    }
}
