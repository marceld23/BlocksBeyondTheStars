// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>What VEGA keeps for later on the guided path (#4871): <c>holdHints</c> and <c>holdCourses</c> of
/// <c>data/guided_path.json</c>. A held hint is not burned and a held course not offered, so both come later by themselves.</summary>
internal sealed partial class GuidedPathSystem
{
    public bool HoldsHint(PlayerSession s, string hintId) => false;

    public bool HoldsCourse(PlayerSession s, string courseId) => false;
}
