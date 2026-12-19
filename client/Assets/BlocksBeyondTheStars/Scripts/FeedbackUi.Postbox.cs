// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The form's two tabs (#4471) — "New report" (the form as before) and "My reports" (<see cref="FeedbackPostboxPane"/>)
    /// — and the reply window's "Answer later" (#4472): a developer question the player does not answer right away stays
    /// marked on this device and waits in My reports, where it can be answered; the main menu's Feedback button counts it
    /// (<see cref="PostboxAttention"/>, <see cref="UiPostboxMark"/>).
    /// </summary>
    public sealed partial class FeedbackUi
    {
        /// <summary>The tab row's height plus its gap: the form below moves down by this much.</summary>
        private const float TabsH = 56f;

        private FeedbackPostboxPane _postbox;
        private UiKit.Segmented _tabs;
        private GameObject _formPane;
        private bool _openOnPostbox; // the menu's button opens the form on My reports while something waits there

        /// <summary>How many of the player's own reports wait for them (the shell instance's count; 0 without one) — the
        /// number on the main menu's Feedback button.</summary>
        public static int PostboxAttention => _shellInstance != null && _shellInstance._postbox != null ? _shellInstance._postbox.Attention : 0;

        private void CreatePostbox()
        {
            _postbox = new FeedbackPostboxPane(this, L, _replies, _replyKey, () => SentLog, _spool, () => _inbox, DropFromInbox);
        }

        /// <summary>The tab row under the title, and the layer the form's own widgets go on (so a tab can hide them).</summary>
        private Transform BuildTabs(Transform panel, float x, float y, float w, float pw, float ph)
        {
            var labels = new[] { L("ui.postbox.tab_new"), L("ui.postbox.tab_mine") };
            _tabs = UiKit.AddSegmented(panel, x, y, w, 44f, labels, 0, SelectTab, new[] { "btn_feedback", "btn_postbox" });
            _formPane = new GameObject("FeedbackForm", typeof(RectTransform));
            _formPane.transform.SetParent(panel, false);
            UiKit.Place(_formPane, 0f, 0f, pw, ph);
            return _formPane.transform;
        }

        private void SelectTab(int index)
        {
            if (_tabs == null || _formPane == null)
            {
                return;
            }

            _tabs.Select(index);
            var mine = _tabs.Buttons[1].GetComponentInChildren<Text>(true);
            int waiting = _postbox != null ? _postbox.Attention : 0;
            if (mine != null)
            {
                mine.text = L("ui.postbox.tab_mine") + (waiting > 0 ? "  (" + JoinInMark.CountLabel(waiting) + ")" : string.Empty);
            }

            bool postbox = index == 1 && _postbox != null;
            _formPane.SetActive(!postbox);
            if (postbox)
            {
                ReleaseInputFocus(_titleInput, _descInput, _emailInput);
                _postbox.Show();
            }
            else
            {
                _postbox?.Hide();
            }
        }

        /// <summary>The cancel key on the form: back from a report to the list first, then close.</summary>
        private void CloseOrBack()
        {
            if (_postbox != null && _postbox.Back())
            {
                return;
            }

            Close();
        }

        /// <summary>A report read in My reports needs no pop-up any more.</summary>
        private void DropFromInbox(string reportId)
        {
            if (string.IsNullOrEmpty(reportId) || _inbox.Count == 0)
            {
                return;
            }

            var keep = new List<FeedbackReplyThread>(_inbox);
            _inbox.Clear();
            foreach (var thread in keep)
            {
                if (thread.ReportId != reportId)
                {
                    _inbox.Enqueue(thread);
                }
            }
        }

        /// <summary>#4472: the reply window's left button reads "Answer later" while a question waits (it closes the window,
        /// the question stays in My reports), "OK" otherwise.</summary>
        private void SetReplyOkLabel(bool later)
        {
            var label = _replyOkBtn != null ? _replyOkBtn.GetComponentInChildren<Text>(true) : null;
            if (label != null)
            {
                label.text = L(later ? "ui.postbox.answer_later" : "ui.feedback.reply.ok");
            }
        }

        /// <summary>
        /// Marks or clears the open question of <paramref name="thread"/>'s report on this device (#4472). A report this
        /// device did not send (a submission, another device under the same key) is remembered first, so the question is
        /// counted — and keeps the reply poll alive — until it is answered.
        /// </summary>
        private void MarkOpenQuestion(FeedbackReplyThread thread, bool open)
        {
            var log = SentLog;
            if (thread == null || log == null || string.IsNullOrEmpty(thread.ReportId))
            {
                return;
            }

            // Record replaces an entry it already has (its date and mark included) — so only for a report not remembered yet.
            if (open && !Remembers(log, thread.ReportId))
            {
                log.Record(thread.ReportId, thread.Title, NowUnix());
            }

            bool changed = log.SetOpenQuestion(thread.ReportId, open);

            if (changed)
            {
                WebGlStorage.Sync(); // browser: the mark must survive a reload (no-op elsewhere)
            }

            _postbox?.Invalidate();
        }

        private static bool Remembers(SentReportsLog log, string reportId)
        {
            foreach (var sent in log.List(NowUnix()))
            {
                if (sent.Id == reportId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
