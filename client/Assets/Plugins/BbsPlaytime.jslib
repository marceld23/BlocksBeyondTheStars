// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
//
// The browser half of the anonymous play-time report (Playtime.Browser.cs, PlaytimeRules in Client.Core). The records
// live in localStorage ("bbs.playtime.session" / "bbs.playtime.pending", the same JSON as the desktop files) — not in
// the IDBFS files, which are only durable after an FS.syncfs. Unity arms the page with the report address (with v and
// p) and the current seconds on every save; when the page goes away (pagehide) this script adds the time since and
// hands "&s=<seconds>" to navigator.sendBeacon. Queued: the session record goes. Not queued: it is written with the
// final seconds and the next start sends it late. "visibilitychange -> hidden" only writes the record. A page that
// comes back from the back/forward cache (pageshow, persisted) starts a new segment from 0 — its earlier part was
// already reported. Everything is guarded: localStorage throws in a third-party iframe with blocked storage (the game
// runs inside an iframe on glitch.fun) and the game must never notice.
mergeInto(LibraryManager.library, {
  $BbsPlaytimeState: function () {
    if (Module.BbsPlaytime) {
      return Module.BbsPlaytime;
    }

    var sessionKey = "bbs.playtime.session";
    var st = {
      url: null,
      base: 0,
      at: 0,
      ended: false,
      segmentReset: 0,
      hooked: false
    };

    st.now = function () {
      try {
        return performance.now();
      } catch (e) {
        return Date.now();
      }
    };

    st.seconds = function () {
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

    // The tab is being hidden (or closed — hidden comes first): keep the record current, send nothing.
    st.save = function () {
      if (st.url && !st.ended) {
        st.write(sessionKey, st.record(st.seconds()));
      }
    };

    st.onPageHide = function () {
      if (!st.url || st.ended) {
        return;
      }

      var s = st.seconds();
      var queued = false;
      if (s >= 1) {
        try {
          queued = !!navigator.sendBeacon(st.url + "&s=" + s);
        } catch (e) {
          queued = false;
        }
      }

      if (queued) {
        st.remove(sessionKey);
        st.ended = true; // nothing may write the record again until a new segment starts
      } else {
        st.write(sessionKey, st.record(s));
      }
    };

    st.onPageShow = function (e) {
      if (e && e.persisted) {
        // An earlier segment whose beacon was not queued waits as the pending record (only the youngest is kept).
        var left = st.ended ? "" : st.read(sessionKey);
        if (left) {
          st.write("bbs.playtime.pending", left);
        }
        st.base = 0;
        st.at = st.now();
        st.ended = false;
        st.segmentReset = 1; // Unity restarts its own count on the next poll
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
              st.save();
            }
          } catch (e) { }
        });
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

  // Stores a record; 1 when written. The session record is not written again once the page reported it.
  BbsPlaytimeWrite__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeWrite: function (keyPtr, textPtr) {
    try {
      var st = BbsPlaytimeState();
      var key = UTF8ToString(keyPtr);
      if (key === st.sessionKey && st.ended) {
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

  // Arms (or refreshes) the page-hide report: the report address with v and p, and the seconds so far.
  BbsPlaytimeArm__deps: ["$BbsPlaytimeState"],
  BbsPlaytimeArm: function (urlPtr, seconds) {
    try {
      var st = BbsPlaytimeState();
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

  // 1 once after the page came back from the back/forward cache (Unity then counts from 0 again), else 0.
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
