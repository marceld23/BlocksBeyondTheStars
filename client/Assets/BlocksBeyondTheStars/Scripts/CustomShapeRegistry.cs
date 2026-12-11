// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The client's view of this save's player-designed forms (#844) — the geometry sibling of
    /// <see cref="PaintDesignAtlas"/>. Holds the bitmaps the server registered (pushed on join, in one or more parts
    /// that are merged, then one message per new or wiped form) and republishes them to <see cref="BlockShapeGeometry"/>
    /// as an immutable snapshot, because the mesher reads them off the main thread. The bookkeeping itself lives in
    /// <see cref="CustomShapeBook"/> (Client.Core), where the merge rules are tested headless.
    ///
    /// Unlike the paint atlas there is no texture: a form is geometry, so a client that meets an unknown id
    /// simply renders a plain cube until the registry message arrives — no pink, no flicker.
    /// </summary>
    public sealed class CustomShapeRegistry
    {
        private readonly CustomShapeBook _book = new CustomShapeBook();

        /// <summary>Fires after a form is registered or wiped, so open UI (the crafting list, the library)
        /// can refresh and the world can be re-meshed.</summary>
        public event System.Action Changed;

        /// <summary>Registers or wipes one form. Empty voxels = wiped: the id is dropped, and every block
        /// still holding it falls back to a plain cube on the next remesh.</summary>
        public void Register(int id, string voxels, string name, string owner)
        {
            if (_book.Register(id, voxels, name, owner))
            {
                Publish();
            }
        }

        /// <summary>Bulk registration from one part of the join push (one snapshot publish, not one per form). Merges:
        /// the forms of earlier parts stay.</summary>
        public void RegisterAll(int[] ids, string[] voxels, string[] names, string[] owners)
        {
            if (ids == null || voxels == null)
            {
                return;
            }

            _book.Merge(ids, voxels, names, owners);
            Publish();
        }

        /// <summary>The form bitmap registered under a shape index, or false when this save has no such form.</summary>
        public bool TryGetVoxels(int id, out string voxels) => _book.TryGetVoxels(id, out voxels);

        /// <summary>The designer's name for a form (empty when unknown).</summary>
        public string NameOf(int id) => _book.NameOf(id);

        /// <summary>Who registered the form (empty when unknown) — the attribution a copy keeps.</summary>
        public string OwnerOf(int id) => _book.OwnerOf(id);

        /// <summary>Every registered form, lowest id first: (id, name, voxels).</summary>
        public List<(int Id, string Name, string Voxels)> All() => _book.All();

        /// <summary>Drops everything (session teardown — the next world registers its own forms).</summary>
        public void Clear()
        {
            _book.Clear();
            BlockShapeGeometry.ClearCache();
        }

        private void Publish()
        {
            // Copy-on-write: hand the geometry layer a fresh dictionary it can read from worker threads while
            // this one keeps changing.
            BlockShapeGeometry.PublishCustomShapes(_book.Snapshot());
            Changed?.Invoke();
        }
    }
}
