// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Client.Playtests;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Station/Town editor's export bundle and its Submit button (#3262): the same <c>structure.json</c> +
    /// <c>layout.json</c> Save writes — plus the module's <c>kit.json</c> when it belongs to a kit — sent to the
    /// developers through <see cref="CreationSubmitDialog"/> with a picture from the editor's own camera. The save gate
    /// (<see cref="ValidateForExport"/>: ports, seal, door lanes) runs first, and a module above
    /// <see cref="CreationSubmission.MaxCells"/> cells is refused with a sentence instead of being sent — and so is a build
    /// that is still a shipped template cell for cell (#4067, <see cref="ShippedTemplateMatch"/>).
    /// The reviewer adopts it with <c>tools/pull_submissions.py --kind structure</c> and <c>tools/merge_structure.py</c>.
    /// </summary>
    public sealed partial class StructureEditor : IPlaytestWorkSource
    {
        [Serializable] private sealed class CellJson { public int x, y, z; public string kind, id; public int tint, glow, shape; public string port = string.Empty; public int mode; public string config = string.Empty, label = string.Empty; public bool keep; }
        [Serializable] private sealed class LayoutJson { public int width, height, length; public List<CellJson> cells = new(); }
        [Serializable] private sealed class MetaJson
        {
            public string key, name, kind, tier, pack, layout;
            public int weight = 1;
            public List<string> planetTypes = new(); // carried through so a re-merge keeps the restriction (#1399)
            public string role = string.Empty;       // #1826: "" = whole structure, else a building-module role
            public string kit = string.Empty;        // #1877: the kit this module belongs to
            public string function = string.Empty;   // #1877: the module's function within its kit
            public string style = string.Empty;      // #1890: "" = human, "alien" = the alien variant
            public bool underground;                 // #3333: a whole settlement template only the underground stamper seats
            public string protection = string.Empty; // generation 39: "" = auto (the rule of its kind), protected, open; a module none
            public string basedOn = string.Empty;    // #4067: the shipped template it started from (merge_structure.py ignores it)
        }

        // Data-shaped StructureTemplate (matches the server's StructureTemplate JSON) written straight to
        // the user-content folder so a structure built in-game appears in the next new world WITHOUT a merge.
        [Serializable] private sealed class TemplateJson
        {
            public string key, name, tier, kind, pack;
            public int weight = 1;
            public List<string> planetTypes = new();
            public string role = string.Empty;
            public string kit = string.Empty;
            public string function = string.Empty;
            public string style = string.Empty;
            public bool underground;
            public string protection = string.Empty;
            public string basedOn = string.Empty; // #4067: for a later submission — the server's template loader ignores it
            public int width, height, length;
            public List<CellJson> cells = new();
        }

        /// <summary>#3333: the whole-template "Underground" toggle (settlement editor only — a station hangs in space, and a
        /// module takes the flag from its kit). An underground template is never rolled for the surface.</summary>
        private bool _underground;

        /// <summary>The key of the shipped template last loaded as a starting point (LOAD → built-in), else empty.</summary>
        private string _basedOn = string.Empty;

        private CreationSubmitDialog _submitDialog;
        private bool _capturingPreview;


        /// <summary>The cells a save, a submission or a tester's report takes along: the plan, never the preview that shows — or a
        /// generator entry's build, without the look.</summary>
        private List<CellJson> WorkCells()
            => _entryMode && BuildSource(CurrentSource(), asInWorld: true) is { } built ? BuiltCells(built) : DesignCells();

        /// <summary>The structure as its export files: every authored cell with its device settings (#2260), the
        /// bounding size, and the template facts (kind, tier, pack, role, kit, function, style, underground, protection).</summary>
        private (MetaJson Meta, LayoutJson Layout) BuildExport(string key)
        {
            int maxX = 0, maxY = 0, maxZ = 0;
            var layout = new LayoutJson();
            foreach (var c in WorkCells())
            {
                layout.cells.Add(ExportCell(c));
                maxX = Mathf.Max(maxX, c.x);
                maxY = Mathf.Max(maxY, c.y);
                maxZ = Mathf.Max(maxZ, c.z);
            }

            layout.width = maxX + 1;
            layout.height = maxY + 1;
            layout.length = maxZ + 1;
            return (BuildMeta(key), layout);
        }

        /// <summary>One cell as Save exports it — with the device settings only where they travel.</summary>
        private static CellJson ExportCell(CellJson c) => new CellJson
        {
            x = c.x, y = c.y, z = c.z,
            kind = c.kind, id = c.id,
            tint = c.tint, glow = c.glow, shape = c.shape, port = c.port ?? string.Empty,
            mode = c.mode, label = c.label ?? string.Empty, // #2260
            // #3523: a marker's settings (a chest, a sound, a den — read by generation-38 worlds) and the keep flag (the ruin pass
            // of a fallen whole template or module) travel with every template; Save warns where the target ignores them.
            config = c.config ?? string.Empty,
            keep = c.keep && c.kind != "marker",
        };

        private MetaJson BuildMeta(string key)
        {
            // #1826: a module's role rides along; a city-district module always carries the metropolis tier.
            // #1877: a kit module carries its kit and function too (the settlement role mirrors a known function so
            // the legacy per-plot composer still recognises it).
            SyncRole();
            string role = EditorMode == Mode.Settlement ? _role ?? string.Empty : string.Empty;
            return new MetaJson
            {
                key = key,
                name = _name,
                kind = ModeName,
                tier = StructureRoles.IsCityRole(role) ? StructureRoles.MetropolisTier : _tiers[_tier],
                pack = string.IsNullOrWhiteSpace(_pack) ? "default" : Slug(_pack),
                weight = Mathf.Max(1, _weight),
                layout = $"{key}.json",
                planetTypes = EditorMode == Mode.Settlement ? PlanetTypeList() : new List<string>(),
                role = role,
                kit = _moduleMode ? Slug(_kit) : string.Empty,
                function = _moduleMode ? _function ?? string.Empty : string.Empty,
                style = _moduleMode && EditorMode == Mode.Settlement ? _style ?? string.Empty : string.Empty,
                underground = !_moduleMode && EditorMode == Mode.Settlement && _underground,
                protection = ProtectionWord(), // generation 39: merge_structure.py strips auto
                basedOn = BasedOn(key),        // #4067: kept in the files, so a reopened copy still names its template
            };
        }

        /// <summary>Submit: the save gate, the cell cap, the bundle Save would write (+ kit), a picture, then the dialog.</summary>
        private void Submit()
        {
            if (_capturingPreview || CreationSubmitDialog.IsAnyOpen || SubmitBlockedByMode())
            {
                return;
            }

            string key = Slug(_key);
            if (string.IsNullOrEmpty(key))
            {
                SetStatus(L("ui.ed.need_key"), EditorStatusSeverity.Warning);
                return;
            }

            if (_design.Count == 0)
            {
                SetStatus(L("ui.submit.empty"), EditorStatusSeverity.Warning);
                return;
            }

            // #4067: a shipped template, cell for cell, holds nothing the developers could adopt — say so kindly instead of
            // sending it, like an empty build (the Ship Designer does the same, #4065).
            string twin = ShippedTemplateMatch.Find(MatchCells(), ShippedPool());
            twin = twin.Length > 0 ? twin : ShippedWithLook(key); // #4820: or its finished building out of a new world
            if (twin.Length > 0)
            {
                SetStatus(string.Format(L("ui.submit.unchanged_structure"), ShippedTemplateName(twin)), EditorStatusSeverity.Warning);
                return;
            }

            int maxCells = CreationSubmission.MaxCells(CreationSubmission.KindStructure);
            if (_design.Count > maxCells)
            {
                SetStatus(string.Format(L("ui.submit.too_many_cells"), _design.Count, maxCells), EditorStatusSeverity.Error);
                return;
            }

            if (!ValidateForExport() || RefuseUnreadTokens())
            {
                return; // the same gate as Save: a broken port, a leaking module or a token it cannot resolve is not sent either
            }

            var payload = BuildPayload(key);
            _capturingPreview = true;
            StartCoroutine(EditorPreviewCapture.FromCamera(_cam, _design.Keys, MaxW, MaxL, png =>
            {
                _capturingPreview = false;
                OpenSubmitDialog(key, payload, png);
            }));
        }

        /// <summary>True — with the reason in the status line — when the editor's mode has no submission bundle.</summary>
        private bool SubmitBlockedByMode()
        {
            if (_entryMode || _previewOn)
            {
                // #3523: a generator entry is a file of a few lines (share it); a preview is never the design.
                SetStatus(L(_entryMode ? "ui.ed.entry.no_submit" : PreviewLockedKey()), EditorStatusSeverity.Warning);
                return true;
            }

            if (_landmarkMode)
            {
                SetStatus(L("ui.ed.landmark.no_submit"), EditorStatusSeverity.Warning); // #3492: a landmark's compact file is no submission bundle yet
                return true;
            }

            if (_giantShipMode)
            {
                SetStatus(L("ui.ed.giantship.no_submit"), EditorStatusSeverity.Warning); // #3616: nor is a giant ship's
                return true;
            }

            return false;
        }

        private CreationPayload BuildPayload(string key)
        {
            var (meta, layout) = BuildExport(key);
            var payload = new CreationPayload
            {
                CellCount = layout.cells.Count,
                BlockFingerprint = Shell?.Content?.BlockFingerprint ?? string.Empty,
                BasedOn = BasedOn(key),
            };
            payload.Details["structureKind"] = meta.kind;
            payload.Add("structure.json", JsonUtility.ToJson(meta)).Add("layout.json", JsonUtility.ToJson(layout));

            // A town or station module belongs to its kit: the reviewer needs the kit to place it (#1877).
            if (!string.IsNullOrEmpty(meta.kit) && FindKitFile(meta.kit) is { } kit)
            {
                payload.Details["kit"] = meta.kit;
                payload.Add("kit.json", JsonUtility.ToJson(kit));
            }

            return payload;
        }

        /// <summary>The module on the bench for a playtest report ("send my work along"); nothing while it is empty.
        /// No save gate here: a module that does not pass it is exactly what a tester wants to show.</summary>
        public FeedbackAttachment WorkForPlaytest()
        {
            if (_design.Count == 0)
            {
                return null;
            }

            string key = Slug(_key);
            key = string.IsNullOrEmpty(key) ? CreationSubmission.KindStructure : key;
            return PlaytestWork.OfCreation(CreationSubmission.KindStructure, key, BuildPayload(key));
        }

        /// <summary>The kit file of <paramref name="kitKey"/>: the user's own, else the shipped one.</summary>
        private KitJson FindKitFile(string kitKey)
        {
            foreach (var kit in KitEditorPanel.KnownKits(Shell, ModeName))
            {
                if (string.Equals(kit.key, kitKey, StringComparison.OrdinalIgnoreCase))
                {
                    return kit;
                }
            }

            return null;
        }

        /// <summary>The shipped template this design started from: the one last loaded (also from a saved file, #4067), the one
        /// whose key it carries, or the one it still is cell for cell (a copy saved before its file kept the base).</summary>
        private string BasedOn(string key)
        {
            if (!string.IsNullOrEmpty(_basedOn))
            {
                return _basedOn;
            }

            var pool = ShippedPool();
            if (pool == null)
            {
                return string.Empty;
            }

            foreach (var t in pool)
            {
                if (t.Key == key)
                {
                    return key;
                }
            }

            return ShippedTemplateMatch.Find(MatchCells(), pool);
        }

        /// <summary>The shipped templates of this mode (the client's content holds no user templates); null without content.</summary>
        private IReadOnlyList<StructureTemplate> ShippedPool()
            => Shell?.Content == null ? null
                : EditorMode == Mode.Station ? Shell.Content.StationTemplates : Shell.Content.SettlementTemplates;

        /// <summary>The build as Save exports it, as <see cref="ShippedTemplateMatch"/> compares it.</summary>
        private List<CreationCell> MatchCells()
        {
            var cells = new List<CreationCell>(_design.Count);
            foreach (var cell in DesignCells())
            {
                var c = ExportCell(cell);
                cells.Add(ShippedTemplateMatch.Cell(c.x, c.y, c.z, c.kind, c.id, c.tint, c.glow, c.shape, c.port, c.mode, c.config, c.label, c.keep));
            }

            return cells;
        }

        /// <summary>A shipped template's name as the LOAD list shows it (its key when it has none).</summary>
        private string ShippedTemplateName(string key)
        {
            foreach (var t in ShippedPool() ?? Array.Empty<StructureTemplate>())
            {
                if (t.Key == key)
                {
                    return string.IsNullOrEmpty(t.Name) ? t.Key : t.Name;
                }
            }

            return key;
        }

        /// <summary>A base read back from a saved file (#4067): a key-shaped word, or empty.</summary>
        private static string SavedBase(string fromFile) => Slug(fromFile ?? string.Empty);

        private void OpenSubmitDialog(string key, CreationPayload payload, byte[] png)
        {
            if (_submitDialog == null)
            {
                _submitDialog = gameObject.AddComponent<CreationSubmitDialog>();
                _submitDialog.Localize = L;
                _submitDialog.Settings = Shell != null ? Shell.Settings : null;
                _submitDialog.OnOutcome = (message, _) => SetStatus(message, EditorStatusSeverity.Success); // it reports a sent submission
            }

            _submitDialog.Open(new CreationSubmitRequest
            {
                Kind = CreationSubmission.KindStructure,
                Key = key,
                DisplayName = _name,
                Payload = payload,
                PreviewPng = png,
            });
        }
    }
}
