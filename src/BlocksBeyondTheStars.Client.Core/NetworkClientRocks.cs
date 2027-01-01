// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The rocks of a flight (#4921, #4922): the server tells this client of a rock once and then only what changes, names a
    /// rock by its recipe, and sends a crater as one message. Here all of that becomes what it was before — a state with every
    /// contact, a design with its blocks, one change per block — so nobody behind the events has to know.
    /// </summary>
    public sealed partial class NetworkClient
    {
        private readonly Dictionary<string, NetCombatEntity> _rocks = new Dictionary<string, NetCombatEntity>(StringComparer.Ordinal);
        private string _rocksOf = string.Empty;

        /// <summary>Whether this client announces <c>rocks1</c>: set by the Unity client before the join. Without the word the
        /// server sends every rock in every state, block by block.</summary>
        public bool KeepsRocks
        {
            get => HasFeature(ClientFeatures.Rocks1);
            set => SetFeature(ClientFeatures.Rocks1, value);
        }

        private void HandleSpaceState(SpaceState m)
        {
            var entities = m.Entities ?? Array.Empty<NetCombatEntity>();
            if (!m.RocksKept || _rocksOf != m.InstanceId)
            {
                _rocks.Clear();
                _rocksOf = m.InstanceId;
            }

            foreach (string id in m.RocksGone ?? Array.Empty<string>())
            {
                _rocks.Remove(id);
            }

            var all = new List<NetCombatEntity>(entities.Length + _rocks.Count);
            foreach (var e in entities)
            {
                if (e.Kind == RockKind)
                {
                    _rocks[e.Id] = e;
                }

                if (e.Kind != RockKind || !m.RocksKept)
                {
                    all.Add(e);
                }
            }

            if (m.RocksKept)
            {
                all.AddRange(_rocks.Values);
                m.Entities = all.ToArray();
            }

            SpaceStateReceived?.Invoke(m);
        }

        private const string RockKind = "Asteroid";

        private void HandleSpaceShipDesign(SpaceShipDesign m)
        {
            if (!string.IsNullOrEmpty(m.Rock) && !BuildRock(m))
            {
                return; // not a rock this build can make
            }

            SpaceShipDesignReceived?.Invoke(m);
        }

        /// <summary>Turns a recipe into the design's blocks.</summary>
        private static bool BuildRock(SpaceShipDesign m)
        {
            var palette = m.Block;
            if (!RockRecipe.TryParse(m.Rock, out var recipe) || palette is null || palette.Length < RockShape.Palette.Length)
            {
                return false;
            }

            var whole = RockShape.Build(recipe);
            var gone = RockShape.UnpackGone(whole, m.RockGone);
            int count = whole.Count - gone.Count;
            m.X = new int[count];
            m.Y = new int[count];
            m.Z = new int[count];
            m.Block = new ushort[count];
            int i = 0;
            foreach (var (cell, block) in whole)
            {
                if (gone.Contains(cell))
                {
                    continue;
                }

                m.X[i] = cell.X;
                m.Y[i] = cell.Y;
                m.Z[i] = cell.Z;
                m.Block[i++] = palette[Math.Max(0, Array.IndexOf(RockShape.Palette, block))];
            }

            return true;
        }

        private void HandleStructureBlockChanged(StructureBlockChanged m)
        {
            StructureBlockChangedReceived?.Invoke(m);
            int more = Math.Min(m.MoreX?.Length ?? 0, Math.Min(m.MoreY?.Length ?? 0, m.MoreZ?.Length ?? 0));
            for (int i = 0; i < more; i++)
            {
                StructureBlockChangedReceived?.Invoke(new StructureBlockChanged
                {
                    StructureId = m.StructureId,
                    X = m.MoreX![i],
                    Y = m.MoreY![i],
                    Z = m.MoreZ![i],
                    Block = m.Block,
                    Tint = m.Tint,
                    Glow = m.Glow,
                    Shape = m.Shape,
                });
            }
        }
    }
}
