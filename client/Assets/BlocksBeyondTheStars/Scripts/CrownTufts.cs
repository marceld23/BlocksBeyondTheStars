// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The middle distance of staged crowns on Medium (GameLook.CrownMid.cs, #4729). Behind the near clusters a crown cell is the closed cube of
    /// the chunk mesh, painted with small cubes but with the outline of a block; a giant tree, whose crown hangs higher than the
    /// clusters reach, was a stack of blocks to a player at its foot. This component gives every leaf face that looks into air
    /// a tuft of three small cubes that stick out of it: an instance of a shared mesh of 30 triangles, drawn by the block
    /// atlas shader as the clusters are and lit like the face. The cube behind it stays, so nothing can open.
    /// <para>A tuft has no fade of its own. The shader lets it grow out of its face before the cluster in front of it thins out, and
    /// sink back at the end of the range (BbtsCrownPartScale). It casts no shadow, the cube does, so chunks outside the view are
    /// not drawn, only built ahead for the moment the player turns. The cells are the ones <see cref="CrownClusters"/> holds.</para>
    /// <para>The instances of a chunk are made in steps of a few hundred faces, and a chunk that does not fit into a frame's share goes on
    /// in the next one. Until it is done it shows the tufts it had.</para>
    /// </summary>
    public sealed class CrownTufts : MonoBehaviour
    {
        private const int FaceCount = 6, Turns = 4;
        private const float BuildMsPerFrame = 1f; // a frame starts no further step after this much main-thread time, and one at least
        private const int StepFaces = 256;        // the faces of one step; or it sends one batch to the graphics card
        private const int MostSpare = 16;
        private const float ViewSlack = 5f;       // the camera still moves after this pass; and how far a tuft leaves its chunk

        private static readonly Mesh[] Meshes = new Mesh[BlockShapeGeometry.CrownTuftVariants];
        private static readonly Matrix4x4[] FaceTurns = BuildFaceTurns();
        private static readonly Plane[] View = new Plane[6];
        private static Camera _cam;
        private static int _tickedFrame = -1;
        private static Vector3 _camPos;
        private static Vector4 _ring; // GameLook.CrownMidNow
        private static int _reachFaces, _viewFaces, _living;
        private static float _frameBuildMs;
        private static readonly List<CrownTufts> Unseen = new List<CrownTufts>(); // this frame's chunks in the ring, outside the view, to build
        private static readonly Stack<CrownClusters.Batch> Spare = new Stack<CrownClusters.Batch>(); // batches of chunks built anew

        private readonly CrownClusters.Batch[] _open = new CrownClusters.Batch[BlockShapeGeometry.CrownTuftVariants];
        private List<(int Variant, CrownClusters.Batch Batch)> _drawn = new List<(int, CrownClusters.Batch)>();
        private List<(int Variant, CrownClusters.Batch Batch)> _making = new List<(int, CrownClusters.Batch)>();
        private CrownClusters _crowns;
        private MeshRenderer _chunkRenderer;
        private Vector3 _bakedPos, _makingPos;
        private int _faces;
        private int _nextCell = -1, _nextCommit; // where the work goes on; -1 = none has begun
        private bool _dirty = true, _built;

        /// <summary>Takes the chunk's crown cells, right after the clusters took theirs.</summary>
        public void Setup(CrownClusters crowns)
        {
            _crowns = crowns;
            _dirty = true;
            _nextCell = -1;
            _faces = 0;
            if (crowns.HasData)
            {
                foreach (var cell in crowns.Cells)
                {
                    _faces += OpenFaceCount(cell);
                }
            }

            HasData = _faces > 0;
            if (!HasData)
            {
                ReleaseBatches(); // a chunk without open leaf faces, or a preset without tufts: the buffers go back
                _built = false;
            }
        }

        /// <summary>True while the chunk holds something for this drawer (GameBootstrap.Detail.cs).</summary>
        public bool HasData { get; private set; }

        /// <summary>The once-a-frame step and how far the tufts reach this frame, 0 without a camera or on a preset without them.</summary>
        public static float FrameReach() => TickFrame() ? _ring.z : 0f;

        private void Awake()
        {
            _chunkRenderer = GetComponent<MeshRenderer>();
            _living++;
        }

        /// <summary>The last chunk goes with its world, on a journey or back to the menu: then the spare batches go too.</summary>
        private void OnDestroy()
        {
            ReleaseBatches();
            if (--_living == 0)
            {
                ReleaseSpare();
            }
        }

        /// <summary>Gives the batches' buffers on the graphics card back.</summary>
        private void ReleaseBatches()
        {
            _drawn.ForEach(part => part.Batch.Release());
            _making.ForEach(part => part.Batch.Release());
            _drawn.Clear();
            _making.Clear();
        }

        /// <summary>Submits this chunk's tufts for the current frame (the detail pass, for chunks inside the reach).</summary>
        public void Draw()
        {
            if (!TickFrame() || _ring.z <= 0f || _chunkRenderer == null || !_chunkRenderer.enabled
                || _chunkRenderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
            {
                return; // nothing to draw, or a chunk the eye does not see
            }

            var pos = transform.position;
            if (!InRing(pos))
            {
                return;
            }

            _reachFaces += _faces;
            const float n = WorldConstants.ChunkSize;
            var box = new Bounds(pos + new Vector3(n * 0.5f, n * 0.5f, n * 0.5f), Vector3.one * (n + (2f * ViewSlack)));
            if (!GeometryUtility.TestPlanesAABB(View, box))
            {
                if (Outdated(pos))
                {
                    Unseen.Add(this);
                }

                return;
            }

            var material = CrownClusters.MaterialFor(_chunkRenderer.sharedMaterial);
            if (material == null || !Ready(pos))
            {
                return;
            }

            foreach (var (variant, batch) in _drawn)
            {
                batch.Draw(TuftMesh(variant), material, ShadowCastingMode.Off, gameObject.layer);
                _viewFaces += batch.Count;
            }
        }

        /// <summary>Spends what the chunks in view left of the frame's build time on the ones around the player, so a turn shows
        /// crowns that are complete. Called at the end of the detail pass.</summary>
        public static void BuildAhead()
        {
            for (int i = 0; i < Unseen.Count && _frameBuildMs < BuildMsPerFrame; i++)
            {
                Unseen[i].Ready(Unseen[i].transform.position);
            }

            Unseen.Clear();
        }

        /// <summary>The once-per-frame work shared by every chunk: the camera, its view, the ring, and the last frame's count.</summary>
        private static bool TickFrame()
        {
            if (_tickedFrame != Time.frameCount)
            {
                _tickedFrame = Time.frameCount;
                CrownWorkStats.AddFrame(CrownClusters.LastClusters, _reachFaces, _viewFaces, GameLook.CrownRangeNow, _ring.z);
                GameLook.AdaptCrownMid(_viewFaces);
                _ring = GameLook.CrownMidNow;
                if (_ring.z <= 0f)
                {
                    ReleaseSpare(); // a preset without tufts
                }

                _reachFaces = _viewFaces = 0;
                _frameBuildMs = 0f;
                _cam = Camera.main;
                if (_cam != null)
                {
                    _camPos = _cam.transform.position;
                    GeometryUtility.CalculateFrustumPlanes(_cam, View);
                }
            }

            return _cam != null;
        }

        /// <summary>Whether any part of the chunk lies where tufts have a size: not beyond the ring and not wholly in front of it.</summary>
        private static bool InRing(Vector3 origin)
        {
            const float n = WorldConstants.ChunkSize;
            float outer = _ring.z + 1f, inner = Mathf.Max(0f, _ring.x - 1f);
            var far = new Vector3(Mathf.Max(_camPos.x - origin.x, origin.x + n - _camPos.x), Mathf.Max(_camPos.y - origin.y, origin.y + n - _camPos.y),
                Mathf.Max(_camPos.z - origin.z, origin.z + n - _camPos.z));
            return CrownClusters.DistanceSqToChunk(_camPos, origin) <= outer * outer && far.sqrMagnitude >= inner * inner;
        }

        /// <summary>Whether the instances are missing or no longer those of the chunk's cells and place.</summary>
        private bool Outdated(Vector3 pos) => _dirty || pos != _bakedPos;

        /// <summary>Brings the instances up to date while the frame has build time left; false while there are none that fit its place.</summary>
        private bool Ready(Vector3 pos)
        {
            if (Outdated(pos) && _frameBuildMs < BuildMsPerFrame)
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                Begin(pos);
                bool done;
                float ms;
                do
                {
                    done = Step();
                    ms = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000f / System.Diagnostics.Stopwatch.Frequency;
                }
                while (!done && _frameBuildMs + ms < BuildMsPerFrame);
                _frameBuildMs += ms;
                CrownWorkStats.AddBuild(ms, done);
            }

            return _built && pos == _bakedPos;
        }

        /// <summary>Starts a chunk's work, or lets it go on where the last frame left it. The instances are in scene space, and the
        /// chunk moves across the world's seam: then it starts again.</summary>
        private void Begin(Vector3 pos)
        {
            if (_nextCell >= 0 && _makingPos == pos)
            {
                return;
            }

            _nextCell = _nextCommit = 0;
            _makingPos = pos;
            Recycle(_making);
            System.Array.Clear(_open, 0, _open.Length);
        }

        /// <summary>The next few hundred faces, or the next batch to the graphics card; true when the chunk is done and shows them.</summary>
        private bool Step()
        {
            var cells = _crowns.Cells;
            if (_nextCell < cells.Count)
            {
                for (int faces = 0; faces < StepFaces && _nextCell < cells.Count; _nextCell++)
                {
                    faces += AddFaces(cells[_nextCell]);
                }

                return false;
            }

            if (_nextCommit < _making.Count)
            {
                _making[_nextCommit++].Batch.Commit();
            }

            if (_nextCommit < _making.Count)
            {
                return false;
            }

            (_drawn, _making) = (_making, _drawn);
            Recycle(_making);
            _bakedPos = _makingPos;
            _nextCell = -1;
            _dirty = false;
            return _built = true;
        }

        /// <summary>One instance per open face of a leaf cell; the cell's hash picks its mesh and its turn.</summary>
        private int AddFaces(in CrownCell cell)
        {
            if (cell.OpenFaces == 0u)
            {
                return 0;
            }

            Vector3 middle = _makingPos + cell.Local + new Vector3(0.5f, 0.5f, 0.5f);
            var tile = new Vector4(cell.Tile.x, cell.Tile.y, cell.Emission, cell.Metal);
            var tint = new Vector4(cell.Tint.r, cell.Tint.g, cell.Tint.b, cell.TintMode);
            var lightDir = new Vector4(cell.LightDir.x, cell.LightDir.y, cell.LightDir.z, 0f);
            int added = 0;
            for (int face = 0; face < FaceCount; face++)
            {
                if (!cell.FaceOpen(face, out float sky))
                {
                    continue;
                }

                uint hash = unchecked((uint)(cell.Hash ^ (face * 1013904223)) * 2654435761u);
                int variant = (int)((hash >> 28) % (uint)_open.Length);
                var matrix = FaceTurns[(face * Turns) + (int)((hash >> 24) % Turns)];
                matrix.m03 = middle.x;
                matrix.m13 = middle.y;
                matrix.m23 = middle.z;
                BatchFor(variant).Add(matrix, tile, tint, new Vector4(cell.Light.x, cell.Light.y, cell.Light.z, sky), lightDir);
                added++;
            }

            return added;
        }

        private CrownClusters.Batch BatchFor(int variant)
        {
            var batch = _open[variant];
            if (batch == null || batch.Count == CrownClusters.BatchSize)
            {
                _open[variant] = batch = Spare.Count > 0 ? Spare.Pop() : new CrownClusters.Batch();
                batch.Begin();
                batch.Reserve(Mathf.Min(CrownClusters.BatchSize, (_faces * 5 / 8) + 16)); // about half of the faces take each mesh
                _making.Add((variant, batch));
            }

            return batch;
        }

        /// <summary>Keeps a few batches with their buffers for the next chunk and gives the others back.</summary>
        private static void Recycle(List<(int Variant, CrownClusters.Batch Batch)> parts)
        {
            foreach (var (_, batch) in parts)
            {
                if (Spare.Count < MostSpare)
                {
                    Spare.Push(batch);
                }
                else
                {
                    batch.Release();
                }
            }

            parts.Clear();
        }

        /// <summary>Gives the spare batches' buffers back: no garbage collector does.</summary>
        private static void ReleaseSpare()
        {
            while (Spare.Count > 0)
            {
                Spare.Pop().Release();
            }
        }

        private static int OpenFaceCount(in CrownCell cell)
        {
            int open = 0;
            for (int face = 0; cell.OpenFaces != 0u && face < FaceCount; face++)
            {
                open += cell.FaceOpen(face, out _) ? 1 : 0;
            }

            return open;
        }

        /// <summary>The turns that lay the mesh's top onto each face (the mesher's order: up, down, east, west, north, south), four
        /// quarter turns about the face's own axis each.</summary>
        private static Matrix4x4[] BuildFaceTurns()
        {
            var tilt = new[]
            {
                Quaternion.identity, Quaternion.Euler(180f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f), Quaternion.Euler(0f, 0f, 90f),
                Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(-90f, 0f, 0f),
            };
            var turns = new Matrix4x4[FaceCount * Turns];
            for (int i = 0; i < turns.Length; i++)
            {
                turns[i] = Matrix4x4.Rotate(tilt[i / Turns] * Quaternion.Euler(0f, 90f * (i % Turns), 0f));
            }

            return turns;
        }

        /// <summary>The shared mesh of a tuft, centred on its cell, with what the crown shader reads per vertex
        /// (<see cref="CrownClusters"/>). TEXCOORD5 is the middle of a cube's foot on the leaf face: toward it the shader shrinks the
        /// cube, so it grows out of the face. The side that lies in the leaf cube is left out.</summary>
        private static Mesh TuftMesh(int variant)
        {
            if (Meshes[variant] != null)
            {
                return Meshes[variant];
            }

            var faces = BlockShapeGeometry.CrownTuft(variant);
            var (verts, normals, cube) = (new List<Vector3>(), new List<Vector3>(), new List<Vector3>());
            var (tangents, leaf) = (new List<Vector4>(), new List<Vector4>());
            var colors = new List<Color>();
            var places = new List<Vector2>();
            var tris = new List<int>();
            var half = new Vector3(0.5f, 0.5f, 0.5f);
            for (int f = 0; f < faces.Count; f++)
            {
                if (f % FaceCount == 1)
                {
                    continue;
                }

                var face = faces[f];
                var foot = faces[f - (f % FaceCount) + 1]; // a box's faces: top, bottom, then the sides
                Vector3 edge1 = face.B - face.A, edge2 = face.D - face.A, normal = Vector3.Cross(edge1, edge2).normalized;
                CrownClusters.CrownFaceLook(face, normal, edge1, edge2, out float tone, out Color colour, out Vector4 tangent);
                int first = verts.Count;
                verts.AddRange(new[] { face.A - half, face.B - half, face.C - half, face.D - half });
                places.AddRange(new[] { face.UvA, face.UvB, face.UvC, face.UvD });
                tris.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(normal);
                    tangents.Add(tangent);
                    colors.Add(colour);
                    leaf.Add(new Vector4(ChunkMesher.LeafCodeCrownTuft, tone, tone, tone));
                    cube.Add(((foot.A + foot.C) * 0.5f) - half);
                }
            }

            // the cell, the tuft on it, the sway
            return Meshes[variant] = CrownClusters.Uploaded($"CrownTuft {variant}", 1.6f, verts, normals, tangents, colors, places, leaf, cube, tris);
        }
    }
}
