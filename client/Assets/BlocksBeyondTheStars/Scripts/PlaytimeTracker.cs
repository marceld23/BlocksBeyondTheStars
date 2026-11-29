// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Networking;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The frame-side host of <see cref="Playtime"/>, on its own <c>DontDestroyOnLoad</c> object, created only for a counted
    /// start: it drives the periodic saves and — on the desktop — the end report. <c>Application.wantsToQuit</c> holds the
    /// quit once: the final record is written, <c>POST /api/playtime?…&amp;s=&lt;seconds&gt;</c> (empty body) goes out, and
    /// when its answer arrives or <see cref="PlaytimeRules.QuitBudgetSeconds"/> have passed, the game quits for real. A
    /// 2xx/4xx answer deletes the record; no answer, a timeout or a 5xx keeps it for the late report of the next start.
    /// Nothing waits longer than the budget, and every later quit request passes straight through.
    /// </summary>
    public sealed class PlaytimeTracker : MonoBehaviour
    {
        internal PlaytimeSession Session;
        internal string ReportBase = string.Empty;

        private UnityWebRequest _request;
        private float _deadline;
        private bool _quitRequested; // the game asked to quit while the report was out
        private bool _mayQuit;       // the report is finished (or there was none): quits pass

        private void Awake()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            Application.wantsToQuit += OnWantsToQuit; // the browser reports from the page itself (BbsPlaytime.jslib)
#endif
        }

        private void OnDestroy()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            Application.wantsToQuit -= OnWantsToQuit;
#endif
            if (_request != null)
            {
                _request.Dispose();
                _request = null;
            }
        }

        private void Update()
        {
            if (_request != null)
            {
                if (_request.isDone || Time.realtimeSinceStartup >= _deadline)
                {
                    FinishReport();
                    if (_quitRequested)
                    {
                        Application.Quit(); // now for real: wantsToQuit lets it pass
                    }
                }

                return;
            }

            Playtime.Tick();
        }

        /// <summary>Sends the end report now (idempotent): true while one is out, false when there is nothing to report
        /// (switched off, already reported, the update restart, no address) — then quits pass at once.</summary>
        internal bool BeginQuitReport()
        {
            if (_mayQuit)
            {
                return false;
            }

            if (_request != null)
            {
                return true;
            }

            int seconds = Session != null ? Session.End(Time.realtimeSinceStartup) : 0;
            if (seconds < 1 || string.IsNullOrEmpty(ReportBase))
            {
                _mayQuit = true;
                return false;
            }

            try
            {
                string url = ReportBase + "&s=" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST, new DownloadHandlerBuffer(), null);
                _request.timeout = 2; // whole seconds only — the budget below is the real limit
                _request.SendWebRequest();
                _deadline = Time.realtimeSinceStartup + (float)PlaytimeRules.QuitBudgetSeconds;
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Playtime] End report not sent: {e.Message}");
                if (_request != null)
                {
                    _request.Dispose();
                    _request = null;
                }

                _mayQuit = true; // the final record stays: the next start sends it late
                return false;
            }
        }

        private bool OnWantsToQuit()
        {
            if (_mayQuit)
            {
                return true;
            }

            if (_request != null && (_request.isDone || Time.realtimeSinceStartup >= _deadline))
            {
                FinishReport(); // the menu's Quit started it, and the world save outlasted it
                return true;
            }

            if (!BeginQuitReport())
            {
                return true;
            }

            _quitRequested = true;
            return false; // Update quits for real once the answer is in or the budget is spent
        }

        /// <summary>Reads the answer (or gives up on it), keeps or drops the record by it, and lets quits pass.</summary>
        private void FinishReport()
        {
            long code = 0;
            try
            {
                if (_request.isDone)
                {
                    code = _request.responseCode;
                }
                else
                {
                    _request.Abort();
                }
            }
            catch (System.Exception)
            {
                code = 0;
            }

            _request.Dispose();
            _request = null;
            _mayQuit = true;
            if (Session != null)
            {
                Session.ReportAnswered(code);
            }
        }
    }
}
