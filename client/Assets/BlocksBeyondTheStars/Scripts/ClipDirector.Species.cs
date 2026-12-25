// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The species sheet of a clip (<see cref="ClipSpec.eachSpecies"/>): before each frame the subject camera moves
    /// on to a species it has not shown, so one run films a world's animals side by side.</summary>
    public sealed partial class ClipDirector
    {
        private const int SpeciesSettleFrames = 60; // the traced light follows the camera to its new spot

        private readonly HashSet<string> _shownSpecies = new HashSet<string>();

        private IEnumerator NextSpecies(ClipSpec clip, ClipLiveLens live, int frame)
        {
            if (!clip.eachSpecies)
            {
                yield break;
            }

            if (frame > 0)
            {
                foreach (var c in _boot.Creatures)
                {
                    if (c != null && c.Id == _subjectId)
                    {
                        _shownSpecies.Add(c.SpeciesId);
                        break;
                    }
                }

                _subjectId = null;
                for (int i = 0; i < SpeciesSettleFrames; i++)
                {
                    bool posed = TryFrameSubject(clip, out var pos, out var rot);
                    live?.Hold(posed, pos, rot);
                    yield return null;
                }
            }

            LogSpecies(clip, frame);
        }

        private void LogSpecies(ClipSpec clip, int frame)
        {
            foreach (var c in _boot.Creatures)
            {
                if (c != null && c.Id == _subjectId)
                {
                    Debug.Log($"[Clip] {clip.name}: frame {frame + 1} shows {c.Name} ({c.SpeciesId}), size {c.Size:F1}, legs {c.Legs}, "
                              + $"wings {c.HasWings}, segments {c.BodySegments}, {c.Habitat}, {c.Temperament}");
                    return;
                }
            }

            Debug.LogWarning($"[Clip] {clip.name}: frame {frame + 1} has no further species to frame.");
        }
    }
}
