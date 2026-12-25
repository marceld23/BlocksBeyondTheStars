// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Clears the shared part meshes of animals that are gone. A species has proportions of its own, so hardly any of its meshes
    /// serves another one, and a tour of many planets would keep them all in memory. Some seconds after the player came to
    /// another world, and only once the shelf is well filled, what nothing in the scene wears goes. An animal that needs such a
    /// mesh later simply gets it built again.
    /// </summary>
    public sealed partial class CreatureBuilder
    {
        private const int MeshShelfSize = 2000;   // about what the animals of one rich world need
        private const float ShelfWait = 8f;       // seconds: the old world's animals are gone and the pieces of beaten ones have fallen

        private static int _shelfEpoch;
        private static float _shelfDue;

        /// <summary>Called every frame with the number of the world the player is in.</summary>
        internal static void TendMeshShelf(int worldEpoch)
        {
            if (worldEpoch != _shelfEpoch)
            {
                _shelfEpoch = worldEpoch;
                _shelfDue = Time.unscaledTime + ShelfWait;
            }

            if (_shelfDue > 0f && Time.unscaledTime >= _shelfDue)
            {
                _shelfDue = 0f;
                if (RoundedMeshes.Count + TiledMeshes.Count + FormMeshes.Plates.Count + FormMeshes.Baked.Count > MeshShelfSize)
                {
                    ClearMeshShelf();
                }
            }
        }

        /// <summary>Destroys every shared part mesh no object of the scene wears, near or far (<see cref="RoundLod"/>).</summary>
        internal static void ClearMeshShelf()
        {
            var worn = new HashSet<Mesh>();
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                worn.Add(filter.sharedMesh);
                worn.Add(RoundLod.RoundOf(filter));
                worn.Add(RoundLod.SharpOf(filter));
            }

            TakeOff(RoundedMeshes, worn);
            TakeOff(TiledMeshes, worn);
            TakeOff(FormMeshes.Plates, worn);
            TakeOff(FormMeshes.Baked, worn);
        }

        private static void TakeOff<TKey>(Dictionary<TKey, Mesh> shelf, HashSet<Mesh> worn)
        {
            foreach (var entry in new List<KeyValuePair<TKey, Mesh>>(shelf))
            {
                if (!worn.Contains(entry.Value))
                {
                    shelf.Remove(entry.Key);
                    FormMeshes.Corners.Remove(entry.Value);
                    Object.Destroy(entry.Value);
                }
            }
        }
    }
}
