// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Client.Feedback;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The feedback form's second tab, "My reports" (#4471): the player's own reports — F1 reports, submissions
    /// (texture, ship, structure, avatar, HUD frame) and playtest reports — newest first, each with its status chip
    /// (queued · sent · read · question for you · answered · done), and the conversation with the developers behind it.
    /// <para>
    /// Privacy by design: only the title, the status and the conversation show — never the description, the e-mail or
    /// the screenshot. School PCs are shared, and the inbox's list route (<c>GET /api/replies/mine</c>) does not even send
    /// those fields. The list is fetched only while the tab opens (no background traffic); without the inbox (offline, an
    /// older inbox, a build without the key) the reports remembered on this device stand alone, marked as offline.
    /// </para>
    /// <para>
    /// A developer question can be answered right here; opening a report with new developer lines acknowledges them, so
    /// the reply window does not show them again. A question the player left for later stays marked
    /// (<see cref="SentReportsLog.SetOpenQuestion"/>) and counts on the main menu's Feedback button
    /// (<see cref="UiPostboxMark"/>) until it is answered — the reply window used to drop it for good (#4472).
    /// </para>
    /// <para>
    /// Its own class so the form keeps its state count (<c>CodeHealthRatchetTests</c>, #4319): <see cref="FeedbackUi"/>
    /// creates it at start, builds it into the form's panel and pumps it once a frame. The rules (merge, states, keys)
    /// live in <see cref="FeedbackPostbox"/>.
    /// </para>
    /// </summary>
    public sealed class FeedbackPostboxPane
    {
        private const float RowH = 64f, RowGap = 6f, ChipW = 164f, ChipH = 28f, DotSize = 10f;
        private const float ScrollbarW = 12f, Gutter = 8f, AttentionSeconds = 5f, AnswerBoxH = 96f;

        private static readonly Color RowInk = new Color(0.86f, 0.93f, 1.00f);

        private readonly MonoBehaviour _host;
        private readonly Func<string, string> _l;
        private readonly FeedbackReplyClient _replies;
        private readonly string _replyKey;
        private readonly Func<SentReportsLog> _sentLog;
        private readonly FeedbackSpool _spool;
        private readonly Func<IEnumerable<FeedbackReplyThread>> _inbox;
        private readonly Action<string> _dropFromInbox;

        private List<FeedbackReplyThread> _server; // the last inbox list; null = not fetched, or the fetch failed
        private List<PostboxEntry> _entries = new List<PostboxEntry>();
        private bool _fetching, _offline, _answering;
        private Task<FeedbackReplyResult> _fetchTask, _answerTask;
        private string _answerReportId;
        private int _attention;
        private float _attentionAt = -1f;

        private GameObject _pane, _listPane, _detailPane;
        private Text _listStatus, _empty, _detailTitle, _detailMeta, _detailStatus, _answerLabel, _chipText;
        private Image _chip;
        private ScrollRect _listScroll, _bodyScroll;
        private RectTransform _listContent, _bodyContent, _bodyBar;
        private readonly List<GameObject> _rows = new List<GameObject>();
        private readonly List<Text> _bodyChunks = new List<Text>();
        private InputField _answerInput;
        private Button _sendBtn;
        private float _innerW, _bodyFullH, _bodyShortH;
        private PostboxEntry _shown;

        public FeedbackPostboxPane(MonoBehaviour host, Func<string, string> localize, FeedbackReplyClient replies, string replyKey,
            Func<SentReportsLog> sentLog, FeedbackSpool spool, Func<IEnumerable<FeedbackReplyThread>> inbox, Action<string> dropFromInbox)
        {
            _host = host;
            _l = localize;
            _replies = replies;
            _replyKey = replyKey ?? string.Empty;
            _sentLog = sentLog;
            _spool = spool;
            _inbox = inbox;
            _dropFromInbox = dropFromInbox;
        }

        /// <summary>True while an answer is on its way — the form then ignores the cancel key, as it does while sending.</summary>
        public bool Busy => _answering;

        /// <summary>The pane is on screen.</summary>
        public bool Visible => _pane != null && _pane.activeSelf;

        /// <summary>
        /// How many own reports wait for the player: an open question (marked on this device), a thread the reply poll
        /// queued, or a row of the last list with unread developer lines — each report once. Cached for a few seconds: the
        /// main menu's mark asks twice a second, and the marks live in a small file.
        /// </summary>
        public int Attention
        {
            get
            {
                if (Time.unscaledTime >= _attentionAt)
                {
                    _attentionAt = Time.unscaledTime + AttentionSeconds;
                    _attention = CountAttention();
                }

                return _attention;
            }
        }

        /// <summary>Counts afresh on the next <see cref="Attention"/> read — after a poll, a shown reply or an answer.</summary>
        public void Invalidate() => _attentionAt = -1f;

        private int CountAttention()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var log = _sentLog?.Invoke();
            if (log != null)
            {
                foreach (var sent in log.List(NowUnix()))
                {
                    if (sent.OpenQuestion)
                    {
                        ids.Add(sent.Id);
                    }
                }
            }

            foreach (var thread in _inbox?.Invoke() ?? Array.Empty<FeedbackReplyThread>())
            {
                if (thread != null && !string.IsNullOrEmpty(thread.ReportId))
                {
                    ids.Add(thread.ReportId);
                }
            }

            foreach (var entry in _entries)
            {
                if (entry.NeedsAttention && !string.IsNullOrEmpty(entry.ReportId))
                {
                    ids.Add(entry.ReportId);
                }
            }

            return ids.Count;
        }

        // --- Construction --------------------------------------------------------------------------------------

        /// <summary>
        /// Builds the pane into the form's <paramref name="panel"/> (<paramref name="pw"/> wide): content from
        /// <paramref name="top"/> down, the button row at <paramref name="buttonsY"/> — where the form has its Send / Back.
        /// Called again after a language change (the old objects went with the old canvas). Starts hidden.
        /// </summary>
        public void Build(Transform panel, float pw, float ph, float top, float buttonsY, Action close)
        {
            const float m = 36f;
            _innerW = pw - (2f * m);
            _rows.Clear();
            _bodyChunks.Clear();
            _shown = null;
            _pane = NewLayer(panel, "PostboxPane", pw, ph);
            _listPane = NewLayer(_pane.transform, "PostboxList", pw, ph);
            _detailPane = NewLayer(_pane.transform, "PostboxDetail", pw, ph);
            BuildList(_listPane.transform, m, top, buttonsY, close);
            BuildDetail(_detailPane.transform, m, top, buttonsY, close);
            _detailPane.SetActive(false);
            _pane.SetActive(false);
        }

        private static GameObject NewLayer(Transform parent, string name, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UiKit.Place(go, 0f, 0f, w, h);
            return go;
        }

        private void BuildList(Transform pane, float m, float top, float buttonsY, Action close)
        {
            _listStatus = UiKit.AddText(pane, m, top, _innerW, 22, string.Empty, 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(_listStatus, 11, 14);
            float listY = top + 30f, listH = buttonsY - 14f - listY;
            _listContent = UiKit.AddScrollViewport(pane, "PostboxRows", m, listY, _innerW, listH, out _listScroll, hitSprite: UiKit.SolidSprite);
            UiKit.AddVerticalScrollbar(pane, _listScroll, m + _innerW - ScrollbarW, listY, ScrollbarW, listH);
            _empty = UiKit.AddText(pane, m + 40f, listY + 60f, _innerW - 80f, 90, _l("ui.postbox.empty"), 16, UiKit.CyanDim, TextAnchor.MiddleCenter);
            _empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.AddTierButton(pane, m, buttonsY, 330, 56, _l("ui.postbox.refresh"), Refresh, ButtonTier.Quiet, "btn_postbox");
            UiKit.AddButton(pane, m + 358, buttonsY, 330, 56, _l("ui.menu.back"), close, "btn_back");
        }

        private void BuildDetail(Transform pane, float m, float top, float buttonsY, Action close)
        {
            UiKit.AddTierButton(pane, m, top - 4f, 300, 40, _l("ui.postbox.back"), ShowList, ButtonTier.Quiet, "btn_back");
            _chip = UiKit.AddImage(pane, m + _innerW - ChipW, top + 2f, ChipW, ChipH, UiKit.PillSprite, Color.white, Image.Type.Sliced);
            _chipText = UiKit.AddText(_chip.transform, 6f, 0f, ChipW - 12f, ChipH, string.Empty, 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            _detailTitle = UiKit.AddText(pane, m, top + 46f, _innerW, 26, string.Empty, 18, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            _detailTitle.supportRichText = false; // the report title is player text
            _detailMeta = UiKit.AddText(pane, m, top + 74f, _innerW, 20, string.Empty, 14, UiKit.CyanDim, TextAnchor.MiddleLeft);

            float bodyY = top + 102f, statusY = buttonsY - 34f;
            _bodyFullH = statusY - 8f - bodyY;
            _bodyShortH = _bodyFullH - AnswerBoxH - 38f;
            _bodyContent = UiKit.AddScrollViewport(pane, "PostboxThread", m, bodyY, _innerW, _bodyFullH, out _bodyScroll, hitSprite: UiKit.SolidSprite);
            _bodyBar = (RectTransform)UiKit.AddVerticalScrollbar(pane, _bodyScroll, m + _innerW - ScrollbarW, bodyY, ScrollbarW, _bodyFullH).transform;

            float answerY = bodyY + _bodyShortH + 8f;
            _answerLabel = UiKit.AddText(pane, m, answerY, _innerW, 20, _l("ui.feedback.reply.answer_label"), 15, UiKit.TextCol, TextAnchor.MiddleLeft);
            _answerInput = UiKit.AddInput(pane, m, answerY + 26f, _innerW, AnswerBoxH, string.Empty, null, _l("ui.feedback.reply.answer_placeholder"), FeedbackUi.DescLimit);
            _answerInput.lineType = InputField.LineType.MultiLineNewline;
            if (_answerInput.textComponent != null)
            {
                _answerInput.textComponent.alignment = TextAnchor.UpperLeft;
            }

            _detailStatus = UiKit.AddText(pane, m, statusY, _innerW, 24, string.Empty, 15, UiKit.CyanDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            _sendBtn = UiKit.AddTierButton(pane, m, buttonsY, 330, 56, _l("ui.feedback.reply.send"), OnSendClicked, ButtonTier.Primary, "btn_feedback");
            UiKit.AddButton(pane, m + 358, buttonsY, 330, 56, _l("ui.menu.back"), close, "btn_back");
        }

        // --- Showing --------------------------------------------------------------------------------------------

        /// <summary>The tab was selected: the list as this device knows it at once, then the inbox's list when it arrives.</summary>
        public void Show()
        {
            if (_pane == null)
            {
                return;
            }

            _pane.SetActive(true);
            Rebuild();
            Fetch(); // first, so the list opens on "loading" rather than flashing the empty hint
            ShowList();
        }

        /// <summary>The other tab was selected, or the form closed.</summary>
        public void Hide()
        {
            ReleaseAnswerFocus();
            if (_pane != null)
            {
                _pane.SetActive(false);
            }
        }

        /// <summary>The cancel key: from a report back to the list (true), otherwise not handled (false — the form closes).</summary>
        public bool Back()
        {
            if (!Visible || _detailPane == null || !_detailPane.activeSelf)
            {
                return false;
            }

            ShowList();
            return true;
        }

        private void Refresh()
        {
            Rebuild();
            Fetch();
            ShowList();
        }

        private void ShowList()
        {
            if (_pane == null)
            {
                return;
            }

            ReleaseAnswerFocus();
            _shown = null;
            _detailPane.SetActive(false);
            _listPane.SetActive(true);
            foreach (var row in _rows)
            {
                if (row != null)
                {
                    UnityEngine.Object.Destroy(row);
                }
            }

            _rows.Clear();
            float rowW = _innerW - ScrollbarW - Gutter;
            for (int i = 0; i < _entries.Count; i++)
            {
                _rows.Add(AddRow(_entries[i], i * (RowH + RowGap), rowW));
            }

            _listContent.sizeDelta = new Vector2(0f, _entries.Count * (RowH + RowGap));
            _listScroll.verticalNormalizedPosition = 1f;
            _empty.gameObject.SetActive(_entries.Count == 0 && !_fetching);
            SetListStatus();
        }

        private void SetListStatus()
        {
            if (_fetching)
            {
                _listStatus.text = _l("ui.postbox.loading");
                _listStatus.color = UiKit.CyanDim;
            }
            else if (_offline)
            {
                _listStatus.text = _l("ui.postbox.offline");
                _listStatus.color = UiKit.Warn;
            }
            else
            {
                _listStatus.text = _l("ui.postbox.list_hint");
                _listStatus.color = UiKit.CyanDim;
            }
        }

        private GameObject AddRow(PostboxEntry entry, float y, float rowW)
        {
            var row = UiKit.AddButton(_listContent, 0f, y, rowW, RowH, string.Empty, () => ShowDetail(entry));
            var parent = row.transform;
            if (entry.NeedsAttention)
            {
                UiKit.AddImage(parent, 12f, (RowH - DotSize) / 2f, DotSize, DotSize, UiKit.PillSprite, UiKit.Warn, Image.Type.Sliced).raycastTarget = false;
            }

            float textX = 32f, textW = rowW - textX - ChipW - 24f;
            var title = UiKit.AddText(parent, textX, 8f, textW, 26, string.Empty, 17, RowInk, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.supportRichText = false;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.text = UiKit.Ellipsize(TitleOf(entry), textW, 26, 17, FontStyle.Bold);
            UiKit.AddText(parent, textX, 36f, textW, 20, Meta(entry), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
            var chip = UiKit.AddImage(parent, rowW - ChipW - 12f, (RowH - ChipH) / 2f, ChipW, ChipH, UiKit.PillSprite, Color.white, Image.Type.Sliced);
            chip.raycastTarget = false;
            var chipText = UiKit.AddText(chip.transform, 6f, 0f, ChipW - 12f, ChipH, string.Empty, 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetChip(chip, chipText, entry.State);
            return row.gameObject;
        }

        private void ShowDetail(PostboxEntry entry)
        {
            if (entry == null || _pane == null)
            {
                return;
            }

            _shown = entry;
            _listPane.SetActive(false);
            _detailPane.SetActive(true);
            _detailTitle.text = UiKit.Ellipsize(TitleOf(entry), _innerW, 26, 18, FontStyle.Bold);
            _detailMeta.text = Meta(entry);
            SetChip(_chip, _chipText, entry.State);

            bool answer = entry.CanAnswer && !_answering;
            _answerLabel.gameObject.SetActive(answer);
            _answerInput.gameObject.SetActive(answer);
            _sendBtn.gameObject.SetActive(answer);
            _sendBtn.interactable = true;
            _answerInput.text = string.Empty;
            float bodyH = answer ? _bodyShortH : _bodyFullH;
            ((RectTransform)_bodyScroll.transform).sizeDelta = new Vector2(_innerW, bodyH);
            _bodyBar.sizeDelta = new Vector2(ScrollbarW, bodyH);
            _detailStatus.text = answer ? _l("ui.postbox.answer_hint") : string.Empty;
            _detailStatus.color = UiKit.CyanDim;
            SetBody(BodyText(entry), bodyH);
            if (entry.HasUnread)
            {
                Acknowledge(entry);
            }
        }

        private string TitleOf(PostboxEntry entry) => string.IsNullOrWhiteSpace(entry.Title) ? _l("ui.postbox.untitled") : entry.Title.Trim();

        private string Meta(PostboxEntry entry)
        {
            string when = entry.CreatedUnix > 0
                ? UiKit.TimeAgo(_l, DateTimeOffset.FromUnixTimeSeconds(entry.CreatedUnix).UtcDateTime)
                : string.Empty;
            string kind = _l(FeedbackPostbox.KindKey(entry.Kind));
            return when.Length > 0 ? kind + "  ·  " + when : kind;
        }

        private void SetChip(Image chip, Text text, PostboxState state)
        {
            Color ink = state switch
            {
                PostboxState.Question => UiKit.Warn,
                PostboxState.Done => UiKit.Ok,
                PostboxState.Read => UiKit.Cyan,
                PostboxState.Answered => UiKit.Cyan,
                _ => UiKit.CyanDim,
            };
            chip.color = new Color(ink.r, ink.g, ink.b, 0.22f);
            text.color = ink;
            text.text = _l(FeedbackPostbox.StateKey(state));
            UiKit.FitLabel(text, 10, 14);
        }

        /// <summary>The conversation, oldest first, then the version line; a hint where there is nothing to show yet.</summary>
        private string BodyText(PostboxEntry entry)
        {
            if (entry.State == PostboxState.Queued)
            {
                return _l("ui.postbox.queued_hint");
            }

            var sb = new StringBuilder();
            if (entry.Thread != null)
            {
                foreach (var reply in entry.Thread.Replies)
                {
                    string who = reply.IsDev
                        ? (reply.IsQuestion ? _l("ui.feedback.reply.dev_question") : _l("ui.feedback.reply.dev"))
                        : _l("ui.feedback.reply.you");
                    sb.Append(who).Append(' ').Append(reply.Text.Trim()).Append("\n\n");
                }
            }

            if (sb.Length == 0)
            {
                sb.Append(_l(entry.Thread == null && _offline ? "ui.postbox.offline_detail" : "ui.postbox.no_answer_yet")).Append("\n\n");
            }

            string versionKey = FeedbackPostbox.VersionLineKey(entry);
            if (versionKey.Length > 0)
            {
                sb.Append(_l(versionKey).Replace("{0}", entry.FixedInVersion));
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>One plain Text per <see cref="UiTextChunks"/> piece (a long thread would drop a single Text's mesh,
        /// #1097), stacked top-down; developer and player text is shown verbatim — no rich text.</summary>
        private void SetBody(string text, float viewH)
        {
            foreach (var old in _bodyChunks)
            {
                if (old != null)
                {
                    UnityEngine.Object.Destroy(old.gameObject);
                }
            }

            _bodyChunks.Clear();
            float textW = _innerW - ScrollbarW - Gutter, y = 0f;
            foreach (var chunk in UiTextChunks.Split(text))
            {
                var t = UiKit.AddText(_bodyContent, 0f, y, textW, 20f, chunk, 16, UiKit.TextCol, TextAnchor.UpperLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.supportRichText = false;
                float h = Mathf.Ceil(t.preferredHeight) + 2f;
                t.rectTransform.sizeDelta = new Vector2(textW, h);
                y += h;
                _bodyChunks.Add(t);
            }

            _bodyContent.sizeDelta = new Vector2(0f, Mathf.Max(viewH, y + 8f));
            _bodyScroll.verticalNormalizedPosition = 1f;
        }

        private void ReleaseAnswerFocus()
        {
            if (_answerInput == null)
            {
                return;
            }

            if (_answerInput.isFocused)
            {
                _answerInput.DeactivateInputField();
            }

            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.currentSelectedGameObject == _answerInput.gameObject)
            {
                es.SetSelectedGameObject(null);
            }
        }

        // --- The inbox --------------------------------------------------------------------------------------------

        /// <summary>Marshals the desktop requests' results onto the main thread; called by the form once a frame.</summary>
        public void Tick()
        {
            if (_fetchTask != null && _fetchTask.IsCompleted)
            {
                var task = _fetchTask;
                _fetchTask = null;
                _fetching = false;
                OnFetched(Outcome(task));
            }

            if (_answerTask != null && _answerTask.IsCompleted)
            {
                var task = _answerTask;
                _answerTask = null;
                _answering = false;
                OnAnswered(Outcome(task));
            }
        }

        private static FeedbackReplyResult Outcome(Task<FeedbackReplyResult> task)
        {
            try
            {
                return task.Result;
            }
            catch (Exception e)
            {
                return new FeedbackReplyResult { Error = e.GetType().Name };
            }
        }

        private void Fetch()
        {
            if (_fetching)
            {
                return;
            }

            if (_host == null || _replies == null || !_replies.IsConfigured || string.IsNullOrEmpty(_replyKey))
            {
                OnFetched(null); // no inbox in this build: the reports remembered here stand alone
                return;
            }

            _fetching = true;
            if (_pane != null && _listPane.activeSelf)
            {
                SetListStatus();
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            _host.StartCoroutine(FeedbackWebGlTransport.Request(_replies.MineUrl(_replyKey), "GET", null, (res, body) =>
            {
                var result = new FeedbackReplyResult { Ok = res.Ok, StatusCode = res.StatusCode, Error = res.Error };
                if (res.Ok)
                {
                    result.Threads.AddRange(FeedbackReplyClient.ParseThreads(body));
                }

                _fetching = false;
                OnFetched(result);
            }));
#else
            var replies = _replies;
            string key = _replyKey;
            _fetchTask = Task.Run(() => replies.FetchMine(key));
#endif
        }

        private void OnFetched(FeedbackReplyResult result)
        {
            _offline = result == null || !result.Ok;
            if (result != null && !result.Ok && result.Error.Length > 0)
            {
                Debug.Log($"[Feedback] postbox list unavailable: {result.Error}");
            }

            _server = _offline ? null : new List<FeedbackReplyThread>(result.Threads);
            if (!_offline && FeedbackPostbox.SyncOpenQuestions(_sentLog?.Invoke(), _server))
            {
                WebGlStorage.Sync();
            }

            Rebuild();
            Invalidate();
            if (!Visible)
            {
                return;
            }

            string shownId = _shown != null && _detailPane.activeSelf ? _shown.ReportId : null;
            var again = shownId != null ? _entries.Find(e => e.ReportId == shownId) : null;
            if (again != null)
            {
                ShowDetail(again); // the answer just sent shows in the thread
            }
            else
            {
                ShowList();
            }
        }

        private void Rebuild()
        {
            var log = _sentLog?.Invoke();
            _entries = FeedbackPostbox.Build(_server, log?.List(NowUnix()), Queued());
        }

        /// <summary>The reports still in the offline spool, as "queued" rows (title and the moment they were queued).</summary>
        private List<QueuedReport> Queued()
        {
            var queued = new List<QueuedReport>();
            if (_spool == null)
            {
                return queued;
            }

            try
            {
                foreach (var path in _spool.ListPending())
                {
                    long when = new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds();
                    queued.Add(new QueuedReport(FeedbackPostbox.QueuedTitle(_spool.Read(path)), when));
                }
            }
            catch (Exception e)
            {
                Debug.Log($"[Feedback] postbox could not read the spool: {e.GetType().Name}");
            }

            return queued;
        }

        /// <summary>Opening a report reads its new developer lines: acknowledged at the inbox (so neither the reply window
        /// nor the next poll shows them again) and dropped from the queue of replies still to pop up.</summary>
        private void Acknowledge(PostboxEntry entry)
        {
            var thread = entry.Thread;
            if (thread == null || thread.UnseenIds.Count == 0)
            {
                return;
            }

            var ids = new List<long>(thread.UnseenIds);
            thread.UnseenIds.Clear();
            _dropFromInbox?.Invoke(entry.ReportId);
            Invalidate();
            if (_replies == null || !_replies.IsConfigured)
            {
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            _host.StartCoroutine(FeedbackWebGlTransport.Request(_replies.AckUrl, "POST", FeedbackReplyClient.AckBody(_replyKey, ids), (r, b) => { }));
#else
            var replies = _replies;
            string key = _replyKey;
            _ = Task.Run(() => replies.Ack(key, ids));
#endif
        }

        private void OnSendClicked()
        {
            if (_answering || _shown == null)
            {
                return;
            }

            string text = ((_answerInput != null ? _answerInput.text : null) ?? string.Empty).Trim();
            if (text.Length < 2)
            {
                _detailStatus.text = _l("ui.feedback.reply.need_text");
                _detailStatus.color = UiKit.Warn;
                return;
            }

            _answering = true;
            _answerReportId = _shown.ReportId;
            _sendBtn.interactable = false;
            _detailStatus.text = _l("ui.feedback.sending");
            _detailStatus.color = UiKit.CyanDim;
            string reportId = _answerReportId;
#if UNITY_WEBGL && !UNITY_EDITOR
            _host.StartCoroutine(FeedbackWebGlTransport.Request(_replies.AnswerUrl, "POST", FeedbackReplyClient.AnswerBody(_replyKey, reportId, text),
                (res, body) =>
                {
                    _answering = false;
                    OnAnswered(new FeedbackReplyResult { Ok = res.Ok, StatusCode = res.StatusCode, Error = res.Error });
                }));
#else
            var replies = _replies;
            string key = _replyKey;
            _answerTask = Task.Run(() => replies.Answer(key, reportId, text));
#endif
        }

        private void OnAnswered(FeedbackReplyResult result)
        {
            bool ok = result != null && result.Ok;
            if (ok)
            {
                var log = _sentLog?.Invoke();
                if (log != null && log.SetOpenQuestion(_answerReportId, false))
                {
                    WebGlStorage.Sync();
                }

                Invalidate();
            }

            if (_pane == null || _shown == null || _shown.ReportId != _answerReportId || !_detailPane.activeSelf)
            {
                return; // the player moved on; the list shows the new state the next time
            }

            _detailStatus.text = _l(ok ? "ui.feedback.reply.answer_sent" : "ui.feedback.reply.failed");
            _detailStatus.color = ok ? UiKit.Ok : UiKit.Warn;
            _sendBtn.interactable = !ok;
            if (ok)
            {
                ReleaseAnswerFocus();
                Fetch(); // the thread comes back with the answer in it
            }
        }

        private static long NowUnix() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}
