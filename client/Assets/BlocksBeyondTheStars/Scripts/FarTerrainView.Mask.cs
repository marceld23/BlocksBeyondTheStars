// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The column mask of the far terrain: where real chunks are drawn, the far land is not.</summary>
    public sealed partial class FarTerrainView
    {
        /// <summary>#1991: how many chunk columns around the player count as covered as soon as a real chunk is
        /// drawn there, whatever height that chunk sits at. A far patch has no texture and no collider, so one
        /// standing in the near field reads as a white surface you can walk through — which is exactly how a
        /// player reported it from the browser build, at a landing pad.</summary>
        private const int NearCoverChunks = 6;

        /// <summary>Marks every chunk column where a real chunk holding the surface is drawn.</summary>
        private void RefreshMask(Vector3 p)
        {
            _maskTimer -= Time.deltaTime;
            int originCx = Mathf.FloorToInt(p.x / WorldConstants.ChunkSize) - MaskSize / 2;
            int originCz = Mathf.FloorToInt(p.z / WorldConstants.ChunkSize) - MaskSize / 2;
            Shader.SetGlobalVector(MaskParamsId, new Vector4(originCx * WorldConstants.ChunkSize, originCz * WorldConstants.ChunkSize,
                1f / (MaskSize * WorldConstants.ChunkSize), 1f));
            if (_maskTimer > 0f && _maskOriginCx == originCx && _maskOriginCz == originCz)
            {
                return;
            }

            _maskTimer = MaskRefreshSeconds;
            _maskOriginCx = originCx;
            _maskOriginCz = originCz;
            System.Array.Clear(_maskBytes, 0, _maskBytes.Length);
            var src = _maskSource;
            Game.ForEachDrawnChunk((sceneX, sceneZ, y) =>
            {
                int cx = Mathf.FloorToInt(sceneX / WorldConstants.ChunkSize) - originCx;
                int cz = Mathf.FloorToInt(sceneZ / WorldConstants.ChunkSize) - originCz;
                if ((uint)cx >= MaskSize || (uint)cz >= MaskSize || src == null)
                {
                    return;
                }

                // The column counts as covered when this chunk holds its visible surface (terrain or sea top)…
                int surface = ColumnSurface(src, Mathf.FloorToInt(sceneX) + 8, Mathf.FloorToInt(sceneZ) + 8);
                bool holdsSurface = surface >= y && surface < y + WorldConstants.ChunkSize;

                // …or when it is one of the columns right around the player (#1991). That surface comes from the
                // sampler, which knows the terrain the seed makes — not the levelled landing pad or the stamped
                // settlement standing on it. Where the two disagree the column stayed unmasked and the far patch
                // was drawn over ground the player is standing on. Near the player a drawn chunk is proof enough
                // that the real world is there; far away the surface test keeps deep cave chunks from punching
                // holes in the horizon.
                // From the air the proof needs the ground: a chunk of empty sky beside the ship covers nothing.
                // (The mask window is centred on the player, so "near" is a box around its centre — which also
                // keeps the test honest across the longitude wrap.)
                const int centre = MaskSize / 2;
                bool nearPlayer = Mathf.Abs(cx - centre) <= NearCoverChunks && Mathf.Abs(cz - centre) <= NearCoverChunks;
                if (holdsSurface || (nearPlayer && FarBend.NearChunkCovers(Game.Airborne, y, surface)))
                {
                    _maskBytes[cz * MaskSize + cx] = 255;
                }
            });
            _mask.SetPixelData(_maskBytes, 0);
            _mask.Apply(false);
        }

        private int _maskOriginCx = int.MinValue;
        private int _maskOriginCz = int.MinValue;

        // #4052: the mask is rebuilt four times a second from every drawn chunk, and each asked the generator for its
        // column's surface again — about 1200 samples per rebuild at view distance 8, on the main thread (the browser's
        // only one). The surface of a column never changes within a world, so it is asked once and remembered.
        private const int MaxColumnSurfaces = 16384;
        private readonly Dictionary<long, int> _columnSurface = new Dictionary<long, int>();
        private FarTerrainSource _columnSurfaceSource;

        /// <summary>The Y of the surface block of the column at a scene position (the terrain's or the sea's top), as
        /// <paramref name="src"/> samples it; remembered per column until the world's source changes.</summary>
        private int ColumnSurface(FarTerrainSource src, int x, int z)
        {
            if (!ReferenceEquals(src, _columnSurfaceSource) || _columnSurface.Count >= MaxColumnSurfaces)
            {
                _columnSurface.Clear();
                _columnSurfaceSource = src;
            }

            long key = ((long)x << 32) | (uint)z;
            if (!_columnSurface.TryGetValue(key, out int surface))
            {
                surface = src.Sample(x, z, detail: false).Top - 1;
                _columnSurface[key] = surface;
            }

            return surface;
        }
    }
}
