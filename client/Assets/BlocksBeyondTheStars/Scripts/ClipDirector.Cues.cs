// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Effects on cue for a recording: a look check of weapons, scanners and explosions without anybody playing.
    /// Only the picture plays — nothing is sent to the server, nothing is hit.</summary>
    public sealed partial class ClipDirector
    {
        private void FireCue(ClipSpec clip, Camera eye, int frame, int fps)
        {
            if (string.IsNullOrEmpty(clip.fxCue) || eye == null || frame != Mathf.RoundToInt(clip.cueSeconds * fps))
            {
                return;
            }

            var t = eye.transform;
            Vector3 hand = t.position + (t.right * 0.7f) - (t.up * 0.45f) + (t.forward * 1.0f);
            Vector3 aim = t.position + (t.forward * 14f) - (t.up * 0.6f);
            if (Physics.Raycast(t.position, t.forward - (t.up * 0.12f), out var hit, 40f))
            {
                aim = hit.point;
            }

            Vector3 normal = hit.collider != null ? hit.normal : -t.forward;
            var content = _boot != null ? _boot.Content : null;
            switch (clip.fxCue)
            {
                case "scan": FxGadgets.HandScan(FxLook.ForItem(content, "hand_scanner"), hand, new Bounds(aim, Vector3.one * 2.2f), false); break;
                case "terrain_scan": FxGadgets.TerrainScan(FxLook.ForItem(content, "terrain_scanner"), t.position - (t.up * 1.4f)); break;
                case "stasis": FxGadgets.Stasis(FxLook.ForItem(content, "stasis_projector"), aim); break;
                case "heal": FxGadgets.Heal(FxLook.ForItem(content, "medkit"), t.position + (t.forward * 4f) - (t.up * 1.2f)); break;
                case "blast": FxGadgets.Blast(FxLook.ForItem(content, "blaster"), aim); break;
                case "teleport": FxGadgets.Teleport(t.position + (t.forward * 6f) - (t.up * 1.6f), 2.6f, new Color(0.35f, 0.85f, 1f), Color.white); break;
                case "explosion": SpaceFx.Explosion(aim, 1.6f, null, new Color(1f, 0.6f, 0.3f)); break;
                case "ship_explosion": ShipExplosionCue(t.position + (t.forward * 14f)); break;
                default: ItemCue(content, clip.fxCue, hand, aim, normal); break;
            }
        }

        /// <summary>The end of a ship, as the flight view shows it.</summary>
        private static void ShipExplosionCue(Vector3 at)
        {
            var flight = FindAnyObjectByType<SpaceView>(FindObjectsInactive.Include);
            if (flight == null)
            {
                Debug.LogWarning("[Clip] fxCue 'ship_explosion': no flight view in this scene, nothing is shown.");
                return;
            }

            flight.ShowShipExplosion(at);
        }

        /// <summary>An item key fires that item's own shot. Any other name shows nothing and says so: a clip must not record
        /// another effect than the one it asked for.</summary>
        private static void ItemCue(BlocksBeyondTheStars.Shared.Content.GameContent content, string item, Vector3 hand, Vector3 aim, Vector3 normal)
        {
            if (content?.GetItem(item) == null)
            {
                Debug.LogWarning("[Clip] unknown fxCue '" + item + "': neither an effect nor an item, nothing is shown.");
                return;
            }

            FxShots.Fire(FxLook.ForItem(content, item), hand, aim, true, normal, false, true);
        }
    }
}
