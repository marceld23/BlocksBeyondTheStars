// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
//
// Tells the page whether the player is in a world (PageCloseGuard.cs); index.html then asks before it closes.
mergeInto(LibraryManager.library, {
  BbsPageCloseSet: function (inWorld) {
    try {
      window.bbtsInWorld = inWorld !== 0;
    } catch (e) {
    }
  }
});
