// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
#if !UNITY_WEBGL || UNITY_EDITOR
using System.IO;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Client.Portal;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    internal sealed partial class UiOfficialWorlds
    {
        /// <summary>
        /// Puts one of the player's own worlds into an online world (#4746): the list of "My worlds" → a check of the chosen
        /// world → "this replaces the online world" → the upload with its progress and a Cancel button. The own world is only
        /// read, never changed. The rules are <see cref="OwnWorldCopy"/> and <see cref="PortalUpload"/> (Client.Core).
        /// </summary>
        private sealed class OwnWorldUpload
        {
            private readonly UiOfficialWorlds _tab;
            private readonly AppShell _shell;
            private readonly PortalWorldInfo _world;
            private bool _checking;

            public OwnWorldUpload(UiOfficialWorlds tab, PortalWorldInfo world)
            {
                _tab = tab;
                _shell = tab._shell;
                _world = world;
            }

            // ── 1: which world? ────────────────────────────────────────────────────────────────
            public void OpenPicker()
            {
                const float w = UiSaveSelect.WorldListView.CardW, listH = UiSaveSelect.WorldListView.CardH;
                var dlg = _tab.OpenModalPanel(610f, 80f, w, listH + 150f);
                var title = UiKit.AddText(dlg, 24f, 22f, w - 48f, 34f, _shell.L("ui.portal.own_title"), 22, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.FitLabelSingleLine(title, w - 48f, 14, 22);
                var warn = UiKit.AddText(dlg, 58f, listH - 4f, w - 82f, 66f, "", 15, WarnCol, TextAnchor.UpperLeft, FontStyle.Bold);
                warn.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiKit.AddSpinner(dlg, 24f, listH - 4f, 26f, warn);

                // The list sits in a card of the size it is laid out for; the dialog is taller by the lines under it.
                var card = UiKit.AddPanel(dlg, 0f, 0f, w, listH, new Color(0f, 0f, 0f, 0f)).transform;
                UiSaveSelect.WorldListView list = null;
                list = UiSaveSelect.WorldListView.Attach(_tab._portalModal, _shell, card, 0f, world =>
                {
                    if (!_checking) { list.MarkSelected(world.Name); }
                    CheckWorld(world.Name, Path.Combine(LocalServerLauncher.SavesRoot, world.Name, WorldListCache.WorldFile), warn);
                }, _ => { });

                string backup = Path.Combine(_tab._saveBackupDir, _world.Id + "-world.db");
                if (File.Exists(backup))
                {
                    string name = _shell.L("ui.portal.own_backup") + " · " + UiKit.TimeAgo(_shell.L, File.GetLastWriteTimeUtc(backup));
                    var button = UiKit.AddTierButton(dlg, 24f, listH + 72f, 400f, 54f, name, () => CheckWorld(name, backup, warn), ButtonTier.Secondary, "cat_cargo");
                    UiKit.FitLabelSingleLine(button.GetComponentInChildren<Text>(), 330f, 12, 20);
                }

                UiKit.AddTierButton(dlg, w - 244f, listH + 72f, 220f, 54f, _shell.L("ui.menu.back"), () => _tab.BackToManage(_world), ButtonTier.Quiet, "btn_back");
            }

            // ── 2: can it go online? ───────────────────────────────────────────────────────────
            private async void CheckWorld(string name, string file, Text warn)
            {
                if (_checking)
                {
                    return;
                }

                _checking = true;
                warn.text = _shell.L("ui.portal.working");
                var portal = new PortalClient(_tab.PortalBase());
                string session = _shell.Settings.PortalSessionToken;
                var (server, check) = await Task.Run(() =>
                {
                    var list = portal.ListWorlds(session); // its state now, and what the server takes
                    return (list, list.Ok ? OwnWorldCopy.Check(file, list) : null);
                });
                _checking = false;
                if (_tab._pane == null || warn == null) { return; }

                var online = server.Worlds.Find(w => w.Id == _world.Id);
                if (!server.Ok)
                {
                    warn.text = _tab.PortalErr(server.Code, server.Error);
                }
                else if (server.UploadRefused == "terms_outdated")
                {
                    _tab.CloseModal();
                    _tab.PromptReaccept();
                }
                else if (server.UploadRefused.Length > 0)
                {
                    warn.text = _tab.PortalErr(server.UploadRefused, string.Empty);
                }
                else if (check.Problem != OwnWorldProblem.None)
                {
                    warn.text = ProblemText(check);
                }
                else if (online == null)
                {
                    warn.text = _tab.PortalErr("world_not_found", string.Empty);
                }
                else if (online.Status != PortalWorldInfo.StatusStopped)
                {
                    warn.text = _tab.PortalErr("stop_first", string.Empty);
                }
                else
                {
                    AskReplace(name, file, server, online.IsPublic);
                }
            }

            private string ProblemText(OwnWorldCheck check) => _shell.L(OwnWorldCopy.TextKey(check.Problem))
                .Replace("{size}", OwnWorldCopy.Megabytes(check.SizeBytes).ToString())
                .Replace("{max}", OwnWorldCopy.Megabytes(check.MaxBytes).ToString());

            // ── 3: sure? The server does not tell whether the online world was played, so it always asks. ──
            private void AskReplace(string name, string file, PortalWorldsResult server, bool isPublic)
            {
                var dlg = _tab.OpenModalPanel(560f, 300f, 800f, 460f);
                UiKit.AddText(dlg, 30f, 24f, 740f, 30f, _world.Name, 22, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
                string text = _shell.L("ui.portal.own_ask").Replace("{world}", _world.Name).Replace("{own}", name);
                if (isPublic)
                {
                    text += "\n\n" + _shell.L("ui.portal.public_note");
                }

                var body = UiKit.AddText(dlg, 40f, 74f, 720f, 270f, text, 19, UiKit.TextCol, TextAnchor.UpperLeft);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiKit.AddTierButton(dlg, 40f, 370f, 350f, 54f, _shell.L("ui.portal.own_replace"), () => Upload(file, server), ButtonTier.Danger, "cat_cargo");
                UiKit.AddTierButton(dlg, 410f, 370f, 350f, 54f, _shell.L("ui.menu.back"), OpenPicker, ButtonTier.Quiet, "btn_back");
            }

            // ── 4: the way there ───────────────────────────────────────────────────────────────
            private async void Upload(string file, PortalWorldsResult server)
            {
                using var upload = new PortalUpload();
                var dlg = _tab.OpenModalPanel(560f, 350f, 800f, 320f);
                _tab._stickyModal = _tab._portalModal; // Esc must not hide a running upload; Cancel ends it
                UiKit.AddText(dlg, 30f, 24f, 740f, 30f, _world.Name, 22, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
                var status = UiKit.AddText(dlg, 76f, 78f, 684f, 80f, _shell.L("ui.portal.working"), 18, UiKit.TextCol, TextAnchor.UpperLeft);
                status.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiKit.AddSpinner(dlg, 40f, 78f, 26f, status);
                var bar = UiKit.AddProgressBar(dlg, 40f, 172f, 720f, 16f);
                var stop = UiKit.AddTierButton(dlg, 225f, 226f, 350f, 54f, _shell.L("ui.action.cancel"), () => upload.TryStop(), ButtonTier.Quiet, "btn_back");
                bool running = true;
                UiKit.EveryFrame(dlg.gameObject, () =>
                {
                    if (running && upload.Started && !upload.Stopped)
                    {
                        bar.Set(upload.Percent / 100f);
                        stop.interactable = !upload.AllSent;
                        status.text = upload.AllSent
                            ? _shell.L("ui.portal.own_checking")
                            : _shell.L("ui.portal.own_sending").Replace("{percent}", upload.Percent.ToString());
                    }
                });

                var (check, result) = await SendAsync(file, server, upload);
                running = false;
                _tab._stickyModal = null;
                if (_tab._pane == null || status == null) { return; }
                bar.Hide();
                Object.Destroy(stop.gameObject);
                if (result.Code == "terms_outdated") { _tab.CloseModal(); _tab.PromptReaccept(); return; }
                status.color = result.Ok ? UiKit.Ok : WarnCol;
                status.text = result.Ok ? _shell.L("ui.portal.save_uploaded")
                    : check.Problem != OwnWorldProblem.None ? ProblemText(check)
                    : _tab.PortalErr(result.Code, result.Error);
                System.Action back = result.Ok ? () => _tab.BackToManage(_world) : OpenPicker;
                UiKit.AddTierButton(dlg, 225f, 226f, 350f, 54f, _shell.L("ui.menu.back"), back, ButtonTier.Primary, "btn_back");
                _tab.DoRefresh(); // "needs a server update" goes with the old save
            }

            // The world is copied now, not when it was picked: what goes up is its state of this moment, checked again.
            private Task<(OwnWorldCheck Check, PortalSimpleResult Result)> SendAsync(string file, PortalWorldsResult server, PortalUpload upload)
            {
                var portal = new PortalClient(_tab.PortalBase());
                string session = _shell.Settings.PortalSessionToken;
                return Task.Run(() =>
                {
                    var check = OwnWorldCopy.Copy(file, server);
                    return (check, check.Problem == OwnWorldProblem.None
                        ? portal.UploadSave(session, _world.Id, check.Bytes, upload)
                        : new PortalSimpleResult());
                });
            }
        }
    }
}
#endif
