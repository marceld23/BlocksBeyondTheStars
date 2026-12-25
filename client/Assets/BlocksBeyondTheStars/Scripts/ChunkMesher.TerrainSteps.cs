// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- terrain steps (LOOK.md §17)
    //
    // The calm terrain forms: TerrainSteps (Client.Core) breaks one step out of several blocks of an edge or a wall at once, and
    // TerrainStepMesh gives the cell's faces with every free edge cut like a plain cube's (the bevel, 6 cm). Drawn here with
    // the streams of a cube face and of its chamfer strips, so a step and the whole block beside it read as one material:
    //   - a face on the cell's border is the cube face, only smaller: the same tile place (it runs on under the cut, which is how
    //     the shader knows a free edge), the same corner AO and lamp light, the same parallax relief;
    //   - the floor and the walls of a step take the light of the open side they belong to and darken only into the angle they
    //     meet in;
    //   - the cuts take the light of the brightest face they lie between (ChamferLight's rule). The slanted ones are marked for
    //     the shader (ChunkMeshData.MarkCut): it knows a cube's strip by its place at the cell's border, a step's lies anywhere.
    //     A cap lies flat in the ground or the wall beside it and is no edge, on a step as little as on a cube.
    // A step never ends flush against a neighbour (TerrainSteps), so nothing here needs to know the neighbours' forms.
    // LookProbe.BevelOff brings the older forms back (ChunkMesher.TerrainForms.cs).
    public static partial class ChunkMesher
    {
        /// <summary>What is left of the light in the angle where the floor of a step meets its wall.</summary>
        private const float StepAngleShade = 0.76f;

        private sealed partial class TerrainFormContext : ITerrainGround
        {
            /// <summary>This build draws terrain steps instead of the older forms (MeshBuild.TerrainSteps).</summary>
            public bool Steps;

            /// <summary>The painted tiles of the build, for the cap rule (a painted neighbour keeps hard edges).</summary>
            public System.Func<int, Rect?> DesignUv;

            /// <summary>The form of the last cell <see cref="FormAt"/> was asked for, and its surface.</summary>
            public readonly TerrainStepForm StepForm = new TerrainStepForm();
            public readonly TerrainStepMesh StepMesh = new TerrainStepMesh();

            // What GroundAt answered per cell of the chunk, plus one (0 = not asked yet): a step asks for the blocks along it.
            private readonly ushort[] _ground = new ushort[Shared.World.WorldConstants.BlocksPerChunk];

            public void BeginSteps(bool steps, System.Func<int, Rect?> designUv)
            {
                Steps = steps;
                DesignUv = designUv;
                if (steps)
                {
                    System.Array.Clear(_ground, 0, _ground.Length);
                }
            }

            public int GroundAt(int wx, int wy, int wz)
            {
                int n = Shared.World.WorldConstants.ChunkSize;
                int lx = wx - Origin.X, ly = wy - Origin.Y, lz = wz - Origin.Z;
                if (lx < 0 || ly < 0 || lz < 0 || lx >= n || ly >= n || lz >= n)
                {
                    return 0;
                }

                int idx = Shared.World.WorldConstants.LocalIndex(lx, ly, lz);
                if (_ground[idx] == 0)
                {
                    _ground[idx] = (ushort)(1 + (NaturalAt(wx, wy, wz, false, out byte family, out int open)
                        ? TerrainSteps.Ground(family, open)
                        : 0));
                }

                return _ground[idx] - 1;
            }
        }

        /// <summary>Emits the surface of the cell <see cref="TerrainFormContext.StepForm"/> was chosen for.
        /// <paramref name="exposed"/> = the cell's open faces as bits.</summary>
        private static void AddTerrainStep(ChunkMeshData data, MeshBuild ctx, TerrainFormContext terrain, in MeshCell cell,
            in CubeLook look, DeviceCell c, int exposed)
        {
            var mesh = terrain.StepMesh;
            mesh.Build(terrain.StepForm, exposed, BevelCapMask(ctx, terrain, terrain.DesignUv, cell.Wx, cell.Wy, cell.Wz, exposed));
            float relief = ctx.Traits.ReliefOf(cell.Id);
            for (int i = 0; i < mesh.Faces.Count; i++)
            {
                var face = mesh.Faces[i];
                float mode = look.TintMode + (c.Anim[face.Dir] ? cell.AnimCode : 0f);
                AddStepFace(data, cell.Local, face, c, new Color(cell.MatR, cell.MatG, FaceShade(face.Dir), cell.Emission), mode, look.Leaf);
                data.MarkRelief(data.Verts.Count - 4, relief);
            }

            var leaf = new Vector4(0f, look.Leaf.y, look.Leaf.z, look.Leaf.w); // the tint without the cutout code, as on a cube's strips
            for (int i = 0; i < mesh.Cuts.Count; i++)
            {
                AddStepCut(data, cell, mesh.Cuts[i], c, look.TintMode, leaf);
            }
        }

        /// <summary>Where the tile and the light of a face corner are read: a corner pulled in at the cell's border keeps the place
        /// it had on the border, as a cube face's does (<c>BevelInsetQuad</c>).</summary>
        private static float StepTilePlace(float v) => v < 0.0625f ? 0f : v > 0.9375f ? 1f : v;

        private static void AddStepFace(ChunkMeshData data, Vector3 cell, in TerrainStepMesh.Face face, DeviceCell c, Color col,
            float mode, Vector4 leaf)
        {
            int dir = face.Dir, rot = c.Rot[dir], baseIndex = data.Verts.Count;
            Rect tile = c.Tile[dir];
            Vector4 ao = c.Ao[dir];
            for (int i = 0; i < 4; i++)
            {
                Vector3 u = BlockCubeFaces.Corner(dir, i);
                var p = new Vector3(Mathf.LerpUnclamped(face.Low.X, face.High.X, u.x), Mathf.LerpUnclamped(face.Low.Y, face.High.Y, u.y),
                    Mathf.LerpUnclamped(face.Low.Z, face.High.Z, u.z));
                var place = new Vector3(StepTilePlace(p.x), StepTilePlace(p.y), StepTilePlace(p.z));
                Vector2 at = CubeFaceFraction(dir, place), fr = TurnFraction(at, rot);
                float shade = face.Outer ? CornerAo(ao, at)
                    : face.InAngle(new System.Numerics.Vector3(u.x, u.y, u.z)) ? StepAngleShade : 1f;
                data.Verts.Add(cell + p);
                data.Colors.Add(new Color(col.r, col.g, col.b * shade, col.a));
                data.Uvs.Add(new Vector2(tile.xMin + (fr.x * tile.width), tile.yMin + (fr.y * tile.height)));
                data.SkyUv.Add(new Vector2(c.Sky[dir], mode));
                data.LeafUv.Add(leaf);
                c.AddBlockLight(data, dir, place);
            }

            // The tangent of AddFace for the same quarter turns.
            Vector3 e1 = (data.Verts[baseIndex + 1] - data.Verts[baseIndex]).normalized;
            Vector3 e3 = (data.Verts[baseIndex + 3] - data.Verts[baseIndex]).normalized;
            Vector3 tan = (rot & 3) switch { 1 => e1, 2 => -e3, 3 => -e1, _ => e3 };
            Vector3 vDir = (rot & 3) switch { 1 => -e3, 2 => -e1, 3 => e3, _ => e1 };
            float hand = Vector3.Dot(Vector3.Cross(Vector3.Cross(e1, e3), tan), vDir) < 0f ? -1f : 1f;
            var tangent = new Vector4(tan.x, tan.y, tan.z, hand);
            data.Tangents.Add(tangent); data.Tangents.Add(tangent); data.Tangents.Add(tangent); data.Tangents.Add(tangent);
            var tris = data.OpaqueTris;
            tris.Add(baseIndex); tris.Add(baseIndex + 1); tris.Add(baseIndex + 2);
            tris.Add(baseIndex); tris.Add(baseIndex + 2); tris.Add(baseIndex + 3);
        }

        /// <summary>A strip, corner or cap with the streams <see cref="EmitBevel"/> gives a cube's.</summary>
        private static void AddStepCut(ChunkMeshData data, in MeshCell cell, in TerrainStepMesh.Cut cut, DeviceCell c, float mode, Vector4 leaf)
        {
            float sky = 0f;
            Vector3 light = Vector3.zero, lightDir = Vector3.zero;
            for (int f = 0; f < 6; f++)
            {
                if ((cut.Faces & (1 << f)) == 0)
                {
                    continue;
                }

                sky = Mathf.Max(sky, c.Sky[f]);
                if (c.Light[f].sqrMagnitude > light.sqrMagnitude)
                {
                    light = c.Light[f];
                    lightDir = c.LightDir[f];
                }
            }

            var outward = new Vector3(cut.Outward.X, cut.Outward.Y, cut.Outward.Z);
            var col = new Color(cell.MatR, cell.MatG, Mathf.Clamp(0.72f + (0.28f * outward.normalized.y), 0.5f, 1f), cell.Emission);
            var far = cut.IsQuad ? cut.D : cut.C;
            Vector3 tan = new Vector3(far.X - cut.A.X, far.Y - cut.A.Y, far.Z - cut.A.Z).normalized;
            float ax = Mathf.Abs(outward.x), ay = Mathf.Abs(outward.y), az = Mathf.Abs(outward.z);
            int axis = ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2; // the tile projected along the main axis, as EmitBevel does
            int count = cut.IsQuad ? 4 : 3, baseIndex = data.Verts.Count;
            for (int i = 0; i < count; i++)
            {
                int k = cut.Flipped && i > 0 ? count - i : i;
                var q = k == 0 ? cut.A : k == 1 ? cut.B : k == 2 ? cut.C : cut.D;
                float u = axis == 0 ? q.Y : q.X, v = axis == 2 ? q.Y : q.Z;
                data.Verts.Add(cell.Local + new Vector3(q.X, q.Y, q.Z));
                data.Colors.Add(col);
                data.Uvs.Add(new Vector2(cell.Uv.xMin + (u * cell.Uv.width), cell.Uv.yMin + (v * cell.Uv.height)));
                data.Tangents.Add(new Vector4(tan.x, tan.y, tan.z, -1f));
                data.SkyUv.Add(new Vector2(sky, mode));
                data.LeafUv.Add(leaf);
                data.BlockLight.Add(light);
                data.BlockLightDir.Add(lightDir);
            }

            if (cut.IsSlanted)
            {
                data.MarkCut(baseIndex, count);
            }

            var tris = data.OpaqueTris;
            tris.Add(baseIndex); tris.Add(baseIndex + 1); tris.Add(baseIndex + 2);
            if (cut.IsQuad)
            {
                tris.Add(baseIndex); tris.Add(baseIndex + 2); tris.Add(baseIndex + 3);
            }
        }
    }
}
