// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- the light rays' scene
    //
    // What Unity's light rays see (#4361): the block world near the camera and the sun. Unity keeps one entry per PART
    // of a mesh, empty or not, and takes a renderer by its rendering layer; with every chunk of the view in it, three
    // parts each, the scene was several thousand entries that Unity rebuilt whenever a chunk streamed in. So:
    //   - a chunk mesh for the rays carries only the parts it has, and the renderer one material per part;
    //   - only chunks within reach of Unity's light volume carry the rays' layer (the volume ends 64 m from the camera);
    //   - the faces of glowing blocks are a part of their own, drawn with a twin of the block material. Only the twin is
    //     flagged as emitting — with the block material itself flagged, every block triangle of the loaded world sat
    //     in Unity's list of light sources.
    // Everything else in the scene (creatures, plant bodies, props, effects, previews) stays out: it receives the light
    // but neither shades nor bounces it.
    public sealed partial class IndirectLight
    {
        /// <summary>The rendering layer that marks what the rays see: near chunk meshes and the sun.</summary>
        private const uint RayLayer = 1u << 8;

        /// <summary>A chunk is in the rays' scene while its centre is this close to the camera on every axis (m).
        /// Unity's light volume is a cube of <see cref="VolumeSize"/>, so this leaves a margin of two chunks.</summary>
        private const float RayReach = 96f;

        private const float ChunkHalf = 8f; // a chunk is 16 blocks per axis
        private const float ReachSlack = 8f; // a chunk in the scene leaves it this much later than it would enter
        private const float GlowSyncSeconds = 2f;
        private const int PartOpaque = 1, PartGlow = 2, PartTransparent = 4, PartPaint = 8;

        /// <summary>The recolour the forward pass gives a tinted tile (BlockAtlas.shader): luminance x tint x gain,
        /// blended in by a share — flora 1.6 at 100 %, bark and tinted plant bodies 1.4 at 72 %.</summary>
        private const float FloraGain = 1.6f, FloraShare = 1f, BarkGain = 1.4f, BarkShare = 0.72f;

        private static readonly int TileGlowId = Shader.PropertyToID("_Sc_IndirectTileGlow");
        private static readonly int TileTintId = Shader.PropertyToID("_Sc_IndirectTileTint");
        private static readonly int TableVersionId = Shader.PropertyToID("_Sc_IndirectTileVersion");

        /// <summary>The chunk renderers whose mesh is laid out for the rays, as a list for the sweep and as a set.</summary>
        private static readonly List<MeshRenderer> Chunks = new List<MeshRenderer>();
        private static readonly HashSet<MeshRenderer> Known = new HashSet<MeshRenderer>();
        private static readonly List<int> GlowScratch = new List<int>();
        private static readonly Material[][] PartMaterials = new Material[16][];
        private static bool[] _slotGlows = Array.Empty<bool>();
        private static Material _glowMaterial, _glowSource, _partsFor;
        private static Texture2D _tileGlow, _tileTint;
        private static int _glowCrc, _sweepAt, _tableVersion;
        private static float _glowSyncAt;

        private static bool InReach(Vector3 chunkOrigin, Vector3 eye, bool wasIn)
        {
            float reach = RayReach + (wasIn ? ReachSlack : 0f);
            return Mathf.Abs(chunkOrigin.x + ChunkHalf - eye.x) <= reach
                && Mathf.Abs(chunkOrigin.y + ChunkHalf - eye.y) <= reach
                && Mathf.Abs(chunkOrigin.z + ChunkHalf - eye.z) <= reach;
        }

        /// <summary>Walks a slice of the chunk renderers per frame (the whole list in about ten frames) and takes each
        /// into or out of the rays' scene by its distance to the camera. Unity notices the changed rendering layer by
        /// itself and adds or removes the chunk. Unloaded chunks, and chunks meshed the classic way again, drop out.</summary>
        private static void SweepNear()
        {
            var cd = ClientSettings.ActiveCameraData;
            Vector3 eye = cd != null ? cd.transform.position : Vector3.zero;
            int budget = Mathf.Min(Chunks.Count, Mathf.Max(96, Chunks.Count / 10));
            while (budget-- > 0 && Chunks.Count > 0)
            {
                if (_sweepAt >= Chunks.Count)
                {
                    _sweepAt = 0;
                }

                var renderer = Chunks[_sweepAt];
                if (renderer == null || !Known.Contains(renderer))
                {
                    Known.Remove(renderer);
                    Chunks[_sweepAt] = Chunks[Chunks.Count - 1];
                    Chunks.RemoveAt(Chunks.Count - 1);
                    continue;
                }

                uint mask = renderer.renderingLayerMask;
                bool isIn = (mask & RayLayer) != 0;
                bool want = Active && cd != null && InReach(renderer.transform.position, eye, isIn);
                if (want != isIn)
                {
                    renderer.renderingLayerMask = want ? mask | RayLayer : mask & ~RayLayer;
                }

                _sweepAt++;
            }
        }

        /// <summary>The switch went off: every chunk leaves the rays' scene at once. The chunks keep their layout until
        /// they are meshed again the classic way (<see cref="MeshKey"/> re-dirties them all).</summary>
        private static void LeaveRayScene()
        {
            foreach (var renderer in Chunks)
            {
                if (renderer != null)
                {
                    renderer.renderingLayerMask &= ~RayLayer;
                }
            }
        }

        /// <summary>The rays read a mesh's buffers on the graphics card; a mesh must say so before its first upload.</summary>
        public static void PrepareMesh(Mesh mesh)
        {
            if (!Active)
            {
                return;
            }

            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;
        }

        /// <summary>Moves the triangles of glowing blocks to the end of a chunk's opaque index list and returns how many
        /// indices they are. A triangle glows when the atlas tile under its centre does — the same lookup the block
        /// shader's "Meta" pass makes. Main thread only (it runs in the mesh upload).</summary>
        public static int MoveGlowLast(ChunkMeshData.PackedVertex[] verts, List<int> tris)
        {
            if (!Active || _slotGlows.Length == 0)
            {
                return 0;
            }

            const int cols = BlockTextureAtlas.Cols, rows = BlockTextureAtlas.Rows;
            var glow = GlowScratch;
            glow.Clear();
            int n = tris.Count, kept = 0;
            for (int i = 0; i + 2 < n; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector2 uv = (verts[a].Uv + verts[b].Uv + verts[c].Uv) * (1f / 3f);
                int col = Mathf.Clamp((int)(uv.x * cols), 0, cols - 1);
                int row = Mathf.Clamp((int)(uv.y * rows), 0, rows - 1);
                if (_slotGlows[(row * cols) + col])
                {
                    glow.Add(a);
                    glow.Add(b);
                    glow.Add(c);
                }
                else
                {
                    tris[kept] = a;
                    tris[kept + 1] = b;
                    tris[kept + 2] = c;
                    kept += 3;
                }
            }

            for (int i = 0; i < glow.Count; i++)
            {
                tris[kept + i] = glow[i];
            }

            return glow.Count;
        }

        /// <summary>Gives a world chunk's mesh only the parts it has, in the order opaque, glowing, see-through, paint
        /// (the index buffer is laid out that way), and returns which they are; -1 = the indirect light is off and the
        /// caller keeps the classic three parts.</summary>
        public static int LayOut(Mesh mesh, Bounds bounds, int nOpaque, int nGlow, int nTransparent, int nPaint, MeshUpdateFlags flags)
        {
            if (!Active)
            {
                return -1;
            }

            int nPlain = nOpaque - nGlow;
            int parts = (nPlain > 0 ? PartOpaque : 0) | (nGlow > 0 ? PartGlow : 0)
                | (nTransparent > 0 ? PartTransparent : 0) | (nPaint > 0 ? PartPaint : 0);
            int count = (nPlain > 0 ? 1 : 0) + (nGlow > 0 ? 1 : 0) + (nTransparent > 0 ? 1 : 0) + (nPaint > 0 ? 1 : 0);
            mesh.subMeshCount = Mathf.Max(1, count);
            if (count == 0)
            {
                mesh.SetSubMesh(0, Part(mesh, 0, 0, bounds), flags);
                return 0;
            }

            int at = 0;
            if (nPlain > 0)
            {
                mesh.SetSubMesh(at++, Part(mesh, 0, nPlain, bounds), flags);
            }

            if (nGlow > 0)
            {
                mesh.SetSubMesh(at++, Part(mesh, nPlain, nGlow, bounds), flags);
            }

            if (nTransparent > 0)
            {
                mesh.SetSubMesh(at++, Part(mesh, nOpaque, nTransparent, bounds), flags);
            }

            if (nPaint > 0)
            {
                mesh.SetSubMesh(at, Part(mesh, nOpaque + nTransparent, nPaint, bounds), flags);
            }

            return parts;
        }

        /// <summary>One part of a chunk mesh for the rays. Unity's rays read a hit's texture coordinates and normal from
        /// their own copy of the part's vertices, and they copy exactly the part's vertex range (GeometryPool:
        /// firstVertex, vertexCount). The chunk upload tells SetSubMesh not to recalculate the bounds, and then Unity
        /// leaves that range empty — nothing is copied, and every hit reads a blank vertex: one colour for every
        /// surface, no glow. The whole vertex buffer is a valid range for every part, because the indices are absolute.</summary>
        private static SubMeshDescriptor Part(Mesh mesh, int indexStart, int indexCount, Bounds bounds)
        {
            var part = new SubMeshDescriptor(indexStart, indexCount) { bounds = bounds };
            if (indexCount > 0)
            {
                part.firstVertex = 0;
                part.vertexCount = mesh.vertexCount;
            }

            return part;
        }

        /// <summary>Gives a chunk's renderer the materials that match the parts its new mesh has (see
        /// <see cref="LayOut"/>): one material per part, so no part is drawn twice — and takes the chunk into the rays'
        /// scene when it is near. Returns false for a classic mesh on a renderer that carried parts before: the caller
        /// gives it the classic three materials back.</summary>
        public static bool ApplyParts(MeshRenderer renderer, int parts, Material opaque, Material transparent, Material paint)
        {
            if (parts < 0)
            {
                return Known.Count == 0 || !Known.Remove(renderer);
            }

            if (!ReferenceEquals(_partsFor, opaque))
            {
                Array.Clear(PartMaterials, 0, PartMaterials.Length);
                _partsFor = opaque;
            }

            renderer.sharedMaterials = PartMaterials[parts & 15] ??= MaterialsFor(parts, opaque, transparent, paint);
            if (Known.Add(renderer))
            {
                Chunks.Add(renderer);
            }

            var cd = ClientSettings.ActiveCameraData;
            if (Active && cd != null && InReach(renderer.transform.position, cd.transform.position, wasIn: false))
            {
                renderer.renderingLayerMask |= RayLayer;
            }

            return true;
        }

        private static Material[] MaterialsFor(int parts, Material opaque, Material transparent, Material paint)
        {
            var list = new List<Material>(4);
            if ((parts & PartOpaque) != 0 || parts == 0)
            {
                list.Add(opaque);
            }

            if ((parts & PartGlow) != 0)
            {
                list.Add(_glowMaterial != null ? _glowMaterial : opaque);
            }

            if ((parts & PartTransparent) != 0)
            {
                list.Add(transparent != null ? transparent : opaque);
            }

            if ((parts & PartPaint) != 0)
            {
                list.Add(paint != null ? paint : opaque);
            }

            return list.ToArray();
        }

        /// <summary>The twin of the block material that the glowing parts are drawn with: the same shader and settings,
        /// so the picture does not change — only Unity's light reads it as emitting.</summary>
        private static void MakeGlowMaterial(Material opaque)
        {
            _glowSource = opaque;
            _glowCrc = opaque.ComputeCRC();
            _glowMaterial = new Material(opaque) { name = opaque.name + " (glowing parts)" };
            _glowMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }

        /// <summary>Keeps the twin in step when the game changes a setting on the block material.</summary>
        private static void SyncGlowMaterial()
        {
            if (_glowMaterial == null || _glowSource == null || Time.unscaledTime < _glowSyncAt)
            {
                return;
            }

            _glowSyncAt = Time.unscaledTime + GlowSyncSeconds;
            int crc = _glowSource.ComputeCRC();
            if (crc != _glowCrc)
            {
                _glowCrc = crc;
                _glowMaterial.CopyPropertiesFromMaterial(_glowSource);
                _glowMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
        }

        /// <summary>One texel per atlas tile: how strongly the block of that tile glows, 0..1, times what its kind of light is
        /// stronger by to the rays (<c>IndirectLight.Look.cs</c>). The variant and end-grain tiles of a block take its value.</summary>
        private static void PublishGlow(GameContent content, BlockTextureAtlas atlas)
        {
            const int cols = BlockTextureAtlas.Cols, rows = BlockTextureAtlas.Rows;
            var raw = new float[cols * rows];
            var kinds = new RayGlow[cols * rows];
            var glows = new bool[cols * rows];
            if (content != null)
            {
                foreach (var def in content.Blocks.Values)
                {
                    byte level = (byte)Mathf.RoundToInt(Mathf.Clamp01(ChunkMesher.EmissionOf(content, def.NumericId)) * 255f);
                    if (level > 0)
                    {
                        var kind = KindOf(def);
                        ForTilesOf(atlas, def.NumericId, raw.Length, slot =>
                        {
                            raw[slot] = level / 255f;
                            kinds[slot] = kind;
                            glows[slot] = true;
                        });
                    }
                }
            }

            _slotGlows = glows; // the mesh upload sorts the glowing faces out by the same table
            _tileGlow = _tileGlow != null ? _tileGlow : NewTable("IndirectLightTileGlow", TextureFormat.RFloat);
            _glowLevels = raw;
            _glowKinds = kinds;
            FillGlowTable();
            PublishWorldColours(null, null, null); // until a world sets its colours: every tile as painted
        }

        /// <summary>One texel per atlas tile: the colour the world gives the tile (#4363). The rays read a surface's
        /// colour from the material alone, so the per-vertex colour of plants and bark never reaches them; this table
        /// stands in for it. <paramref name="worldTint"/> is the mesher's own lookup (black = no colour of its own).
        /// A colour per cell (rainbow and palette plants) and a dye or a paint per block stay out.</summary>
        public static void PublishWorldColours(GameContent content, BlockTextureAtlas atlas, Func<BlockId, Color> worldTint)
        {
            if (!Supported)
            {
                return;
            }

            const int cols = BlockTextureAtlas.Cols, rows = BlockTextureAtlas.Rows;
            var raw = new Color[cols * rows]; // rgb = colour x gain, a = share; clear = the tile as painted
            if (content != null && worldTint != null)
            {
                foreach (var def in content.Blocks.Values)
                {
                    int mode = ChunkMesher.WorldTintModeOf(content, def.NumericId);
                    Color tint = mode != 0 ? worldTint(def.NumericId) : Color.black;
                    if (tint.r + tint.g + tint.b <= 0.01f)
                    {
                        continue;
                    }

                    float gain = mode == 1 ? FloraGain : BarkGain;
                    var entry = new Color(tint.r * gain, tint.g * gain, tint.b * gain, mode == 1 ? FloraShare : BarkShare);
                    ForTilesOf(atlas, def.NumericId, raw.Length, slot => raw[slot] = entry);
                }
            }

            _tileTint = _tileTint != null ? _tileTint : NewTable("IndirectLightTileTint", TextureFormat.RGBAHalf);
            _tileTint.SetPixels(raw);
            _tileTint.Apply(updateMipmaps: false);
            Shader.SetGlobalTexture(TileTintId, _tileTint);
            TouchMaterials();
        }

        /// <summary>Unity renders a material's colours for the rays once and again when the material changes. A table is
        /// a global texture, not a material setting — so a new table bumps a number on both block materials.</summary>
        private static void TouchMaterials()
        {
            _tableVersion++;
            if (_glowSource != null)
            {
                _glowSource.SetFloat(TableVersionId, _tableVersion);
            }

            if (_glowMaterial != null)
            {
                _glowMaterial.SetFloat(TableVersionId, _tableVersion);
            }
        }

        private static Texture2D NewTable(string name, TextureFormat format)
            => new Texture2D(BlockTextureAtlas.Cols, BlockTextureAtlas.Rows, format, mipChain: false, linear: true)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

        /// <summary>The atlas tiles that show a block: its own slot (the block id), its variants and its end grain.</summary>
        private static void ForTilesOf(BlockTextureAtlas atlas, BlockId id, int slots, Action<int> visit)
        {
            if (id.Value == 0 || id.Value >= slots)
            {
                return;
            }

            visit(id.Value);
            if (atlas == null)
            {
                return;
            }

            if (atlas.TryGetVariants(id.Value, out var variants))
            {
                foreach (ushort slot in variants)
                {
                    visit(slot);
                }
            }

            if (atlas.TryGetCapTile(id.Value, out ushort cap))
            {
                visit(cap);
            }
        }
    }
}
