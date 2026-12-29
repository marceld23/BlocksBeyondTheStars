// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// "As in a new world" (#4820): the switch beside "Show as a ruin". The room holds the plain plan; new worlds lay the look of
    /// refined structures (cut edges, slopes, sills, small parts) over it when they build. The switch shows that, as one more preview:
    /// read-only, built when it is switched on, and never part of what is saved or sent. It stands beside the ruin switch, so a ruin
    /// shows what is left of its look, and a generator entry its source's own. A quarter turn and the materials stay plain.
    /// </summary>
    public sealed partial class StructureEditor
    {
        private bool NewWorldShown() => _previewOn && _previewKind is PreviewKind.NewWorld or PreviewKind.NewWorldRuin or PreviewKind.NewWorldEntry;

        private bool RuinShown() => _previewOn && _previewKind is PreviewKind.Ruin or PreviewKind.NewWorldRuin;

        private bool EntryShown() => _previewOn && _previewKind is PreviewKind.Entry or PreviewKind.NewWorldEntry;

        private void SwitchRuin(bool on)
        {
            if (on)
            {
                ShowRuinPreview(NewWorldShown());
            }
            else if (NewWorldShown())
            {
                ShowNewWorldPreview();
            }
            else
            {
                BackToDesign();
            }
        }

        private void SwitchNewWorld(bool on)
        {
            if (_entryMode)
            {
                ShowEntryPreview(on);
                RebuildUi();
            }
            else if (RuinShown())
            {
                ShowRuinPreview(on);
            }
            else if (on)
            {
                ShowNewWorldPreview();
            }
            else
            {
                BackToDesign();
            }
        }

        /// <summary>The design, intact, with the look of a new world.</summary>
        private void ShowNewWorldPreview()
        {
            var design = DesignCells();
            if (design.Count == 0 || Shell?.Content == null)
            {
                SetStatus(L("ui.submit.empty"), EditorStatusSeverity.Warning);
                RebuildUi(); // the switch goes back
                return;
            }

            var form = StampFormFields(new StampDesign());
            var t = _landmarkMode ? BuildLandmarkTemplate(LookKey(), design) : DesignTemplate(LookKey(), design);
            (t.Tier, t.Function, t.Role, t.Kit) = (form.Tier, _moduleMode ? form.Function : string.Empty, _moduleMode ? _role : string.Empty, _moduleMode ? Slug(_kit) : string.Empty);
            var shown = NewWorldLook.Cells(t, form.Target, StampStepsDescriber.MaterialsFor(form, Shell.Content), form.Surface, Shell.Content, out int changed);
            ShowPreview(PreviewKind.NewWorld, shown.ConvertAll(ToCellJson));
            SetStatus(string.Format(L("ui.ed.new_world.shown"), changed));
            RebuildUi();
        }

        /// <summary>The key whose hand list the design wears (<see cref="NewWorldLook.KeyOf"/>).</summary>
        private string LookKey() => NewWorldLook.KeyOf(_basedOn, _loadedFrom, Slug(_key));

        /// <summary>The shipped template this design is, only with the look of a new world in it; empty when it is none.</summary>
        private string ShippedWithLook(string key)
        {
            var build = DesignTemplate(key, DesignCells()).Cells;
            return WornLook.Find(build, BasedOn(key), ShippedPool(), EditorMode == Mode.Station, Shell?.Content) is { IsShipped: true } worn ? worn.Key : string.Empty;
        }
    }
}
