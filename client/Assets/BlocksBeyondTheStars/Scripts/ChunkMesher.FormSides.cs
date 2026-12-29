// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- sides of building forms (#4762, #4808)
    //
    // A slab, a panel, a ramp, a low ramp and the two corner ramps know how much of each side of their cell they cover
    // (FormSides, Shared). What lies against something closed is neither drawn nor put into the collision mesh:
    //   - A cube beside such a form whose side is a full square treats that side as closed: no face, no bevel along it. The
    //     cut edge used to show as a groove along the ridge and the foot of every slope.
    //   - The form leaves out its own full side toward a cube that fills its cell, and every side that lies completely behind
    //     the side of the next form (two equal ramps in a row, a panel against a slab).
    //   - A smaller side toward a cube is still drawn: the cube's edges are open there and cut, one would look into the form.
    //     The collision mesh has no cut edges and leaves it out.
    // Each side decides for itself, and what it asks of its neighbour is that the neighbour closes the joint. Where the two
    // disagree (a neighbour chunk not loaded, glass, a door, a painted form) a face is drawn that nobody sees, never a hole.
    //
    // The collision faces of these forms come from FormColliderRuns: equal faces in a row become one.
    public static partial class ChunkMesher
    {
        private sealed partial class MeshBuild
        {
            /// <summary>The collision faces of the building forms of this chunk.</summary>
            public readonly FormColliderRuns FormRuns = new FormColliderRuns();

            /// <summary>The key (<see cref="FormSides.KeyOf"/>) of the building form in a world cell, when its sides can close a
            /// neighbour's: an opaque block without a painted design. <see cref="FormSides.Open"/> otherwise.</summary>
            private int ClosedFormAt(int px, int py, int pz)
            {
                if (Shape == null || Atlas == null)
                {
                    return FormSides.Open;
                }

                int form = Shape(px, py, pz);
                int key = FormSides.KeyOf(form);
                return key >= 0 && ShapeCode.DesignOf(form) == 0 && !Traits.ExposesOpaqueFace(World(px, py, pz)) ? key : FormSides.Open;
            }

            /// <summary>Whether a world cell holds a block that is drawn and collides as a full opaque cube. Not a fluid (its lower layers
            /// draw no sides), a device drawn as a form, or a crown body that gives way to its near picture.</summary>
            private bool FillsCell(int px, int py, int pz)
            {
                var id = World(px, py, pz);
                return !Traits.ExposesOpaqueFace(id)
                    && (Traits.FlagsOf(id) & (TraitCollidable | TraitFluid | TraitWater | TraitLava | TraitFire)) == TraitCollidable
                    && ShapeCode.IsCube(Shape(px, py, pz))
                    && !(DeviceForms && Traits.DeviceFormOf(id) != null)
                    && !(RecordCrowns && CrownBodyAt(id, px, py, pz) != CrownBodyKind.None);
            }

            /// <summary>Whether the form in the cell closes the cube face (<paramref name="face"/>, an index of <see cref="Faces"/>) that
            /// looks into it.</summary>
            public bool FormSeals(int px, int py, int pz, int face)
            {
                int key = ClosedFormAt(px, py, pz);
                return key >= 0 && FormSides.SealsCube(key, FormSides.Opposite(face));
            }

            /// <summary>Whether the form that closes the cube face <paramref name="face"/> from the cell leaves out its own side there.</summary>
            public bool SealingSideIsHidden(int px, int py, int pz, int face)
            {
                var dir = Faces[face];
                return FormSides.IsHidden(ClosedFormAt(px, py, pz), FormSides.Opposite(face), BesideForm(px - dir.X, py - dir.Y, pz - dir.Z));
            }

            private int BesideForm(int px, int py, int pz) => FillsCell(px, py, pz) ? FormSides.Cube : ClosedFormAt(px, py, pz);

            /// <summary>The sides of the form in the cell that need no face (one bit per index of <see cref="Faces"/>);
            /// <paramref name="untouchable"/> = those that need none in the collision mesh.</summary>
            public int HiddenFormSides(int px, int py, int pz, out int untouchable)
            {
                untouchable = 0;
                int hidden = 0, key = ClosedFormAt(px, py, pz);
                for (int f = 0; key >= 0 && f < Faces.Length; f++)
                {
                    if (FormSides.MaskOf(key, f) == 0)
                    {
                        continue; // no face lies in this side
                    }

                    var dir = Faces[f];
                    int beside = BesideForm(px + dir.X, py + dir.Y, pz + dir.Z);
                    hidden |= FormSides.IsHidden(key, f, beside) ? 1 << f : 0;
                    untouchable |= FormSides.IsUntouchable(key, f, beside) ? 1 << f : 0;
                }

                return hidden;
            }
        }

        /// <summary>Whether a face of a form lies in one of the cell sides of <paramref name="sides"/> (bits by index of
        /// <see cref="Faces"/>).</summary>
        private static bool LiesInSide(in BlockShapeGeometry.Face face, int sides)
        {
            for (int f = 0; f < Faces.Length; f++)
            {
                if ((sides & (1 << f)) == 0)
                {
                    continue;
                }

                var dir = Faces[f];
                int axis = dir.X != 0 ? 0 : dir.Y != 0 ? 1 : 2;
                float plane = dir.X + dir.Y + dir.Z > 0 ? 1f : 0f;
                if (Mathf.Abs(face.A[axis] - plane) < 1e-3f && Mathf.Abs(face.B[axis] - plane) < 1e-3f
                    && Mathf.Abs(face.C[axis] - plane) < 1e-3f && (!face.IsQuad || Mathf.Abs(face.D[axis] - plane) < 1e-3f))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The light of a building form: that of the cell above it. Under a closed cell that one is dark, and a slope under an eave or
        /// a slab under a floor stood there black. <paramref name="open"/> then names the open neighbours (one bit per index of
        /// <see cref="Faces"/>; 0 = the cell above is open, or no cell is), <see cref="LightCoveredForm"/> gives each face its own light, and what
        /// comes out here is for what looks at no open side: the brightest lamp light, and daylight up to the shade's.
        /// </summary>
        private static void FormLight(MeshBuild ctx, in MeshCell cell, out float sky, out Vector3 bl, out Vector3 blDir, out int open)
        {
            var light = ctx.Light;
            int wx = cell.Wx, wy = cell.Wy, wz = cell.Wz;
            sky = light.Skylight(wx, wy + 1, wz);
            bl = light.BlockLightAt(wx, wy + 1, wz);
            blDir = light.BlockLightDirAt(wx, wy + 1, wz);
            open = 0;
            if (ctx.Traits.ExposesOpaqueFace(ctx.World(wx, wy + 1, wz)))
            {
                return;
            }

            for (int f = 1; f < Faces.Length; f++)
            {
                var dir = Faces[f];
                open |= ctx.Traits.ExposesOpaqueFace(ctx.World(wx + dir.X, wy + dir.Y, wz + dir.Z)) ? 1 << f : 0;
            }

            ChamferLight(light, open, new Vector3i(wx, wy, wz), out float brightest, out Vector3 lamp, out Vector3 lampDir);
            sky = Mathf.Max(sky, Mathf.Min(brightest, SkylightRules.ShadeFloor));
            if (lamp.sqrMagnitude > bl.sqrMagnitude)
            {
                bl = lamp;
                blDir = lampDir;
            }
        }

        /// <summary>
        /// Gives each face of a covered form the light of the <paramref name="open"/> neighbours it looks toward (<see cref="ChamferLight"/>):
        /// one light for the whole form would carry the lamps of a room to the outside of its wall. A face that looks at none, as
        /// the top of a slab under a floor, takes the brightest. A face that looks up borrows no more daylight than shade has: rain
        /// and snow lie where the skylight is above <see cref="SkylightRules.ShadeFloor"/>. <paramref name="lamps"/> false = the lamp
        /// light comes from elsewhere (a pane).
        /// </summary>
        private static void LightCoveredForm(ChunkMeshData data, MeshLight light, in MeshCell cell, List<int> tris, int firstIndex, int open,
            bool lamps)
        {
            var at = new Vector3i(cell.Wx, cell.Wy, cell.Wz);
            float above = light.Skylight(at.X, at.Y + 1, at.Z);
            for (int t = firstIndex; t + 2 < tris.Count; t += 3)
            {
                Vector3 a = data.Verts[tris[t]];
                Vector3 n = Vector3.Cross(data.Verts[tris[t + 1]] - a, data.Verts[tris[t + 2]] - a).normalized;
                int toward = 0;
                for (int axis = 0; axis < 3; axis++)
                {
                    toward |= Mathf.Abs(n[axis]) > 0.01f ? 1 << FaceIndexFor(axis, n[axis] > 0f ? 1 : -1) : 0;
                }

                toward &= open;
                ChamferLight(light, toward != 0 ? toward : open, at, out float sky, out Vector3 bl, out Vector3 blDir);
                if (n.y > 0.01f)
                {
                    sky = Mathf.Max(above, Mathf.Min(sky, SkylightRules.ShadeFloor));
                }
                else if (toward == 0)
                {
                    sky = Mathf.Max(above, sky);
                }

                for (int k = t; k < t + 3; k++)
                {
                    data.SkyUv[tris[k]] = new Vector2(sky, data.SkyUv[tris[k]].y);
                    if (lamps && toward != 0)
                    {
                        data.BlockLight[tris[k]] = bl;
                        data.BlockLightDir[tris[k]] = blDir;
                    }
                }
            }
        }
        /// <summary>Puts the joined collision faces of the building forms into the collision mesh.</summary>
        private static void EmitFormColliderRuns(FormColliderRuns runs, List<Vector3> colliderVerts, List<int> colliderTris)
        {
            runs.Build();
            var corners = runs.Corners;
            int at = 0;
            for (int i = 0; i < runs.Sizes.Count; i++)
            {
                int size = runs.Sizes[i], first = colliderVerts.Count;
                for (int k = 0; k < size; k++, at += 3)
                {
                    colliderVerts.Add(new Vector3(corners[at], corners[at + 1], corners[at + 2]) * 0.25f);
                }

                for (int k = 2; k < size; k++)
                {
                    colliderTris.Add(first); colliderTris.Add(first + k - 1); colliderTris.Add(first + k);
                }
            }
        }
    }
}
