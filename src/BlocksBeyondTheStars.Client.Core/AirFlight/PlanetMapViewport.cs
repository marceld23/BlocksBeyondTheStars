// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.AirFlight
{
    /// <summary>
    /// The part of a planet its map shows (#4799): a square window that moves over a world without an edge. East–west it wraps at
    /// the circumference, north–south at the latitude period, which is half as long — so a window wider than that shows the whole
    /// height of the planet once, with a bar above and below. <c>u</c> and <c>v</c> are shares of the window (0..1, v upwards).
    /// </summary>
    public sealed class PlanetMapViewport
    {
        /// <summary>The closest look: this many blocks across.</summary>
        public const float MinBlocksAcross = 120f;

        /// <summary>How many blocks the map shows when it opens for the first time.</summary>
        public const float OpeningBlocksAcross = 360f;

        private readonly int _circumference;
        private readonly int _period;

        public PlanetMapViewport(int circumference)
        {
            _circumference = Math.Max(WorldConstants.ChunkSize * 4, circumference);
            _period = WorldConstants.LatitudePeriodFor(_circumference);
            MaxBlocksAcross = Math.Max(MinBlocksAcross, _circumference);
            BlocksAcross = Math.Min(OpeningBlocksAcross, MaxBlocksAcross);
        }

        /// <summary>The place in the middle, in the world's own coordinates.</summary>
        public float CentreX { get; private set; }

        public float CentreZ { get; private set; }

        /// <summary>The width (and height) of the window in blocks.</summary>
        public float BlocksAcross { get; private set; }

        /// <summary>The widest look: the whole planet once.</summary>
        public float MaxBlocksAcross { get; }

        /// <summary>The share of the window's height the planet fills; below 1 there are bars above and below.</summary>
        public float HeightShare => Math.Min(1f, _period / BlocksAcross);

        /// <summary>The window on a picture of the whole planet whose left edge is X 0 and whose lower edge is the southern seam, for
        /// the part of the map that <see cref="HeightShare"/> leaves. The picture has to repeat.</summary>
        public (float X, float Y, float W, float H) PictureRect
        {
            get
            {
                float w = BlocksAcross / _circumference;
                float h = BlocksAcross * HeightShare / _period;
                return ((CentreX / _circumference) - (w * 0.5f), (CentreZ / _period) + 0.5f - (h * 0.5f), w, h);
            }
        }

        /// <summary>Puts a place in the middle and sets the width.</summary>
        public void Show(float x, float z, float blocksAcross)
        {
            BlocksAcross = Math.Clamp(blocksAcross, MinBlocksAcross, MaxBlocksAcross);
            Centre(x, z);
        }

        /// <summary>Moves the window by shares of itself: +1 is one window further east or north.</summary>
        public void Pan(float du, float dv) => Centre(CentreX + (du * BlocksAcross), CentreZ + (dv * BlocksAcross));

        /// <summary>Looks closer (<paramref name="factor"/> above 1) or wider (below 1); the place at <paramref name="u"/> /
        /// <paramref name="v"/> stays where it is.</summary>
        public void Zoom(float factor, float u, float v)
        {
            if (!(factor > 0f))
            {
                return;
            }

            float across = Math.Clamp(BlocksAcross / factor, MinBlocksAcross, MaxBlocksAcross);
            float shift = BlocksAcross - across;
            BlocksAcross = across;
            Centre(CentreX + ((u - 0.5f) * shift), CentreZ + ((v - 0.5f) * shift));
        }

        /// <summary>The whole planet, X 0 on the left edge as on the landing map.</summary>
        public void WholePlanet() => Show(_circumference * 0.5f, 0f, MaxBlocksAcross);

        /// <summary>The place under a spot of the window, in the world's own coordinates. A spot in a bar reads as the nearest edge of
        /// the planet.</summary>
        public void ToWorld(float u, float v, out float x, out float z)
        {
            float half = HeightShare * 0.5f;
            float dv = Math.Clamp(v - 0.5f, -half, half);
            x = WrapX(CentreX + ((u - 0.5f) * BlocksAcross));
            float raw = CentreZ + (dv * BlocksAcross);
            z = half < 0.5f ? Math.Clamp(raw, -_period * 0.5f, (_period * 0.5f) - 0.01f) : WrapZ(raw);
        }

        /// <summary>Where a place lies in the window; of all its copies the one nearest the middle. False when it is outside — the
        /// spot is then still the right direction.</summary>
        public bool ToView(float x, float z, out float u, out float v)
        {
            u = 0.5f + ((float)WorldConstants.WrapDeltaX((double)x - CentreX, _circumference) / BlocksAcross);
            v = 0.5f + ((float)WorldConstants.WrapDeltaZ((double)z - CentreZ, _circumference) / BlocksAcross);
            return u >= 0f && u <= 1f && v >= 0f && v <= 1f;
        }

        private void Centre(float x, float z)
        {
            CentreX = WrapX(x);
            CentreZ = BlocksAcross >= _period ? 0f : WrapZ(z); // the whole height shows: there is nothing further north
        }

        private float WrapX(float x) => (float)WorldConstants.WrapX((double)x, _circumference);

        private float WrapZ(float z) => (float)WorldConstants.WrapZ((double)z, _circumference);
    }
}
