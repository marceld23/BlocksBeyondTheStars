// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The client's book of this save's player-designed forms (#844): id → bitmap, name and designer, as the server
    /// registered them. Unity-free, so the merge rules can be tested headless; the Unity <c>CustomShapeRegistry</c> wraps
    /// it and republishes a snapshot to the mesher.
    /// <para>The join push (<c>CustomShapeList</c>) may come in several parts (#4334): every part is MERGED into the book
    /// — a later part never drops the forms of an earlier one, and a part sent twice changes nothing. Only a single-form
    /// message with empty voxels (a moderation wipe) removes a form.</para>
    /// </summary>
    public sealed class CustomShapeBook
    {
        private readonly Dictionary<int, string> _voxels = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _owners = new Dictionary<int, string>();

        /// <summary>How many forms the book holds.</summary>
        public int Count => _voxels.Count;

        /// <summary>Registers or wipes one form. Empty voxels = wiped: the id is dropped. False when nothing was taken —
        /// an index that is no player-form slot, or a malformed bitmap (the server validates too).</summary>
        public bool Register(int id, string? voxels, string? name, string? owner)
        {
            if (!ShapeCode.IsCustomShape(id))
            {
                return false;
            }

            if (string.IsNullOrEmpty(voxels))
            {
                _voxels.Remove(id);
                _names.Remove(id);
                _owners.Remove(id);
                return true;
            }

            if (!CustomShape.IsValidVoxels(voxels!))
            {
                return false; // a malformed payload would mesh as nonsense — ignore it
            }

            Put(id, voxels!, name, owner);
            return true;
        }

        /// <summary>Merges one part of the join push (parallel arrays). Entries with a non-form index or a malformed
        /// bitmap are skipped; nothing already in the book is removed. Returns how many entries were taken.</summary>
        public int Merge(int[]? ids, string[]? voxels, string[]? names, string[]? owners)
        {
            if (ids == null || voxels == null)
            {
                return 0;
            }

            int taken = 0;
            for (int i = 0; i < ids.Length && i < voxels.Length; i++)
            {
                if (!ShapeCode.IsCustomShape(ids[i]) || string.IsNullOrEmpty(voxels[i]) || !CustomShape.IsValidVoxels(voxels[i]))
                {
                    continue;
                }

                Put(ids[i], voxels[i], names != null && i < names.Length ? names[i] : null, owners != null && i < owners.Length ? owners[i] : null);
                taken++;
            }

            return taken;
        }

        /// <summary>The form bitmap registered under a shape index, or false when this save has no such form.</summary>
        public bool TryGetVoxels(int id, out string voxels)
        {
            if (_voxels.TryGetValue(id, out string? found))
            {
                voxels = found;
                return true;
            }

            voxels = string.Empty;
            return false;
        }

        /// <summary>The designer's name for a form (empty when unknown).</summary>
        public string NameOf(int id) => _names.TryGetValue(id, out string? name) ? name : string.Empty;

        /// <summary>Who registered the form (empty when unknown).</summary>
        public string OwnerOf(int id) => _owners.TryGetValue(id, out string? owner) ? owner : string.Empty;

        /// <summary>Every registered form, lowest id first: (id, name, voxels).</summary>
        public List<(int Id, string Name, string Voxels)> All()
            => _voxels.Keys.OrderBy(id => id).Select(id => (id, NameOf(id), _voxels[id])).ToList();

        /// <summary>A fresh copy of id → bitmap, for readers on other threads (the mesher).</summary>
        public Dictionary<int, string> Snapshot() => new Dictionary<int, string>(_voxels);

        /// <summary>Drops everything (session teardown).</summary>
        public void Clear()
        {
            _voxels.Clear();
            _names.Clear();
            _owners.Clear();
        }

        private void Put(int id, string voxels, string? name, string? owner)
        {
            _voxels[id] = voxels;
            _names[id] = string.IsNullOrEmpty(name) ? "Form " + id.ToString(System.Globalization.CultureInfo.InvariantCulture) : name!;
            _owners[id] = owner ?? string.Empty;
        }
    }
}
