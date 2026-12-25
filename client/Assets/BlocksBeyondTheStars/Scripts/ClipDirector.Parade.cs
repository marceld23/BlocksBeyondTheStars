// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The species parade of a clip (<see cref="ClipSpec.parade"/>): one animal per frame, alone on a flat spot near
    /// the player and equally large in every picture. The row is fixed (<see cref="SpeciesParade"/>), so the pictures of two
    /// builds can be laid side by side; <see cref="ParadeRun"/> builds the animals.</summary>
    public sealed partial class ClipDirector
    {
        private ParadeRun _parade; // the parade being recorded; null for every other clip

        /// <summary>Prepares the parade a clip asks for and returns how many frames it has; every other clip keeps
        /// <paramref name="otherwise"/>.</summary>
        private int ParadeFrames(ClipSpec clip, Camera viewCam, int otherwise)
        {
            _parade = null;
            if (clip.parade == null || clip.parade.Length == 0)
            {
                return otherwise;
            }

            if (_boot == null || _boot.Content == null || _boot.World == null || _pc == null)
            {
                Debug.LogWarning($"[Clip] {clip.name}: the parade needs a surface world — recording the view.");
                return otherwise;
            }

            bool Is(string token, string word) => string.Equals(token?.Trim(), word, StringComparison.OrdinalIgnoreCase);
            bool twice = clip.parade.Any(t => Is(t, "twice"));
            var keys = clip.parade.Where(t => !string.IsNullOrWhiteSpace(t) && !Is(t, "twice") && !Is(t, "all")).Select(t => t.Trim());
            var row = SpeciesParade.Pick(_boot.Content, keys, out var unknown);
            foreach (string key in unknown)
            {
                Debug.LogWarning($"[Clip] {clip.name}: the parade has no animal '{key}'.");
            }

            if (row.Count == 0)
            {
                return otherwise;
            }

            var stage = new ParadeStage(_boot, _pc.Capture, _sunDir, (float)ClipWidth / ClipHeight);
            bool open = stage.Find(_pc.Capture.CaptureEyePosition, _pc.transform.forward);
            float fov = clip.fov > 0f ? clip.fov : viewCam != null ? viewCam.fieldOfView : 60f;
            _parade = new ParadeRun(_boot, stage, row, twice, fov);
            Debug.Log($"[Clip] {clip.name}: parade of {row.Count} animals{(twice ? ", each with the old and the new body" : string.Empty)}, stage {stage.Spot}{(open ? string.Empty : " (no flat open place near)")}");
            return _parade.Frames;
        }

        /// <summary>Puts the animal of this frame on the stage and waits until it can be photographed.</summary>
        private IEnumerator NextInParade(ClipLiveLens live, int frame)
        {
            if (_parade != null)
            {
                yield return _parade.Show(frame, () => live?.Hold(ParadePose(out var pos, out var rot), pos, rot));
            }
        }

        /// <summary>The parade's camera; false when no parade is recorded.</summary>
        private bool ParadePose(out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.identity;
            if (_parade == null)
            {
                return false;
            }

            FreeLens();
            (pos, rot) = (_parade.Position, _parade.Rotation);
            _boot.CaptureLens = pos;
            return true;
        }

        private void EndParade()
        {
            _parade?.End();
            _parade = null;
        }
    }
}
