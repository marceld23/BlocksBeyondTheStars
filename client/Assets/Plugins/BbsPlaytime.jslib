// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
//
// The browser half of the anonymous play-time report (Playtime.Browser.cs, PlaytimeRules in Client.Core). The records
// live in localStorage ("bbs.playtime.session" / "bbs.playtime.pending", the same JSON as the desktop files) — not in
// the IDBFS files, which are only durable after an FS.syncfs. Unity arms the page with the report address (with v and
// p) and the current seconds on every save. The page reports with navigator.sendBeacon ("&s=<seconds>"):
//   - when it is hidden (visibilitychange -> hidden, the last event a page can count on: phones end hidden tabs
//     without pagehide), when it is frozen (Chrome discards frozen background tabs without pagehide) and when it goes
//     away (pagehide);
//   - while it is visible, whenever Unity asks (BbsPlaytimeReport, on the cadence of PlaytimeRules.NextLiveReport),
//     so a crash, a hang or a shutdown loses at most one interval (#4474).
// Every report after the first carries "&r=<seconds already reported>": the inbox then moves the same session to its
// new length instead of counting a new one (#4475). A queued beacon counts as delivered. The session record exists
// only while nothing of the session is reported — the next start sends such a record late (ls=), so a reported session
// is never counted twice.
// Hidden for more than 30 minutes, the session ends at the moment it was hidden: its length stays the one it had then,
// and a page that shows again starts a new session from 0 (#4476). A page that comes back from the back/forward cache
// (pageshow, persisted) starts a new session too — its earlier part was reported when it went away.
// Everything is guarded: localStorage throws in a third-party iframe with blocked storage (the game runs inside an
// iframe on glitch.fun) and the game must never notice.
mergeInto(LibraryManager.library, {
  $BbsPlaytimeState: function () {
    if (Module.BbsPlaytime) {
      return Module.BbsPlaytime;
    }

    var sessionKey = "bbs.playtime.session";
    var pendingKey = "bbs.playtime.pending";
    var longHideMs = 1800 * 1000; // PlaytimeRules.BrowserLongHideSeconds
    var st = {
      url: null,       // the report address with v and p; null = no report (not armed, or switched off)
      base: 0,         // the seconds Unity armed ...
      at: 0,           // ... and the clock then
      reported: 0,     // the seconds of this session the inbox holds
      hiddenAt: -1,    // the clock when the page was hidden; -1 while it is visible
      atHide: 0,       // the seconds at that moment
      ended: false,    // the page went away (pagehide): nothing more until a new session starts
      segmentReset: 0, // a new session started here; Unity restarts its own count on its next poll
      hooked: false
    };

    st.now = function () {
      try {
        return performance.now();
      } catch (e) {
        return Date.now();
      }
    };

    st.longHidden = function () {
      return st.hiddenAt >= 0 && st.now() - st.hiddenAt > longHideMs;
    };

    st.seconds = function () {
      if (st.longHidden()) {
        return st.atHide; // the session ended when the page was hidden
      }
      var s = Math.floor(st.base + (st.now() - st.at) / 1000);
      if (!(s > 0)) {
        return 0;
      }
      return s > 86400 ? 86400 : s;
    };

    st.record = function (seconds) {
      return JSON.stringify({ seconds: seconds, savedAt: new Date().toISOString(), updateQuit: false });
    };

    st.read = function (key) {
      try {
        var v = window.localStorage.getItem(key);
        return v === null || v === undefined ? "" : String(v);
      } catch (e) {
        return "";
      }
    };

    st.write = function (key, text) {
      try {
        window.localStorage.setItem(key, text);
        return true;
      } catch (e) {
        return false;
      }
    };

    st.remove = function (key) {
      try {
        window.localStorage.removeItem(key);
      } catch (e) {
      }
    };

    // Reports the session at s seconds when it grew since the last report; true when the beacon was queued.
    st.report = function (s) {
      if (!st.url || st.ended || !(s >= 1) || s <= st.reported) {
        return false;
      }

      var url = st.url + "&s=" + s;
      if (st.reported > 0) {
        url += "&r=" + st.reported;
      }

      var queued = false;
      try {
        queued = !!navigator.sendBeacon(url);
      } catch (e) {
        queued = false;
      }

      if (queued) {
        st.reported = s;
        st.remove(sessionKey); // reported: the next start must not send it late
      }
      return queued;
    };

    // Keeps the session record at s seconds — only while nothing of the session is reported.
    st.keep = function (s) {
      if (st.reported > 0) {
        st.remove(sessionKey);
      } else if (s >= 1) {
        st.write(sessionKey, st.record(s));
      }
    };

    // A new session from 0. What the earlier one left unreported waits as the pending record (only the youngest is kept).
    st.newSegment = function () {
      var left = st.read(sessionKey);
      if (left) {
        st.write(pendingKey, left);
        st.remove(sessionKey);
      }
      st.base = 0;
      st.at = st.now();
      st.reported = 0;
      st.hiddenAt = -1;
      st.atHide = 0;
      st.ended = false;
      st.segmentReset = 1;
    };

    st.onHidden = function () {
      if (!st.url || st.ended || st.hiddenAt >= 0) {
        return;
      }
      var s = st.seconds();
      st.hiddenAt = st.now();
      st.atHide = s;
      if (!st.report(s)) {
        st.keep(s);
      }
    };

    st.onVisible = function () {
      if (st.hiddenAt < 0) {
        return;
      }
      var ended = st.longHidden();
      st.hiddenAt = -1;
      if (ended) {
        st.newSegment();
      }
    };

    // Chrome may discard a frozen background tab without any further event.
    st.onFreeze = function () {
      if (st.url && !st.ended) {
        st.report(st.seconds());
      }
    };

    st.onPageHide = function () {
      if (!st.url || st.ended) {
        return;
      }
      var s = st.seconds();
      st.report(s);
      st.keep(s); // not queued and never reported: the next start sends it late
      st.ended = true;
    };

    st.onPageShow = function (e) {
      if (e && e.persisted) {
        st.newSegment();
      }
    };

    st.hook = function () {
      if (st.hooked) {
        return;
      }
      st.hooked = true;
      try {
        window.addEventListener("pagehide", function () {
          try { st.onPageHide(); } catch (e) { }
        });
        window.addEventListener("pageshow", function (e) {
          try { st.onPageShow(e); } catch (x) { }
        });
        document.addEventListener("visibilitychange", function () {
          try {
            if (document.visibilityState === "hidden") {
              st.onHidden();
            } else {
              st.onVisible();
            }
          } catch (e) { }
        });
        document.addEventListener("freeze", function () {
          try { st.onFreeze(); } catch (e) { }
        });
        if (document.visibilityState === "hidden") {
          st.onHidden(); // opened in a background tab
        }
      } catch (e) {
      }
    };

    st.sessionKey = sessionKey;
    Module.BbsPlaytime = st;
    return st;
  },

  // The stored record of a key ("" when there is none or storage is blocked).
  BbsPlaytimeRead__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeRead: function (keyPtr) {
    var text = "";
    try {
      text = BbsPlaytimeState().read(UTF8ToString(keyPtr));
    } catch (e) {
      text = "";
    }
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  // Stores a record; 1 when written. Unity's periodic save of the session record is refused once part of the session
  // is reported, while the page is hidden (the record keeps the length it had then), after the page went away and
  // while a new session waits for Unity to take it.
  BbsPlaytimeWrite__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeWrite: function (keyPtr, textPtr) {
    try {
      var st = BbsPlaytimeState();
      var key = UTF8ToString(keyPtr);
      if (key === st.sessionKey && (st.ended || st.reported > 0 || st.hiddenAt >= 0 || st.segmentReset)) {
        return 0;
      }
      return st.write(key, UTF8ToString(textPtr)) ? 1 : 0;
    } catch (e) {
      return 0;
    }
  },

  BbsPlaytimeRemove__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeRemove: function (keyPtr) {
    try {
      BbsPlaytimeState().remove(UTF8ToString(keyPtr));
    } catch (e) {
    }
  },

  // Arms (or refreshes) the page's reports: the report address with v and p, and the seconds so far. Ignored while a
  // new session waits for Unity to take it (Unity's count still runs on from the old one until then).
  BbsPlaytimeArm__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeArm: function (urlPtr, seconds) {
    try {
      var st = BbsPlaytimeState();
      if (st.segmentReset) {
        return;
      }
      var url = UTF8ToString(urlPtr);
      st.url = url ? url : null;
      st.base = seconds > 0 ? seconds : 0;
      st.at = st.now();
      st.hook();
    } catch (e) {
    }
  },

  // The player switched the report off: nothing is sent or written any more.
  BbsPlaytimeDisarm__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeDisarm: function () {
    try {
      BbsPlaytimeState().url = null;
    } catch (e) {
    }
  },

  // An interim report while the page is visible; the seconds it reported, or 0 (hidden, nothing new, not queued).
  BbsPlaytimeReport__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeReport: function () {
    try {
      var st = BbsPlaytimeState();
      if (st.hiddenAt >= 0) {
        return 0;
      }
      var s = st.seconds();
      return st.report(s) ? s : 0;
    } catch (e) {
      return 0;
    }
  },

  // 1 once after a new session started on the page (back/forward cache, or shown again after more than 30 minutes
  // hidden): Unity then counts from 0 again. Else 0.
  BbsPlaytimeTakeSegmentReset__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeTakeSegmentReset: function () {
    try {
      var st = BbsPlaytimeState();
      var r = st.segmentReset;
      st.segmentReset = 0;
      return r ? 1 : 0;
    } catch (e) {
      return 0;
    }
  }
});
