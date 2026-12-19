// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The admin-mode cue (#4473): which states get a frame and a pill, that the player's own HUD-off key keeps a thin frame,
/// that a cutscene owns the picture, and that the client wires the cue instead of the old text-only badge.
/// </summary>
public sealed class AdminModeCueRulesTests
{
    [Theory]
    [InlineData(AdminModes.Invisible, false, false, AdminCueKind.Invisible)]
    [InlineData(AdminModes.Invisible, true, false, AdminCueKind.Invisible)]
    [InlineData(AdminModes.Visible, false, false, AdminCueKind.Visible)]
    [InlineData(AdminModes.Off, true, false, AdminCueKind.Spectator)]
    [InlineData(AdminModes.Off, true, true, AdminCueKind.None)] // a fallen player watching is no observer (#3765)
    [InlineData(AdminModes.Off, false, false, AdminCueKind.None)]
    public void Kind_FollowsTheAdminModeAndTheObserverState(byte mode, bool spectating, bool watchingFallen, AdminCueKind expected)
        => Assert.Equal(expected, AdminModeCueRules.Kind(mode, spectating, watchingFallen));

    [Fact]
    public void Frame_StaysThinWithTheHudOff_AndStepsAsideForAScene()
    {
        Assert.Equal(AdminFrameStyle.Full, AdminModeCueRules.Frame(AdminCueKind.Invisible, false, false, false));
        Assert.Equal(AdminFrameStyle.Thin, AdminModeCueRules.Frame(AdminCueKind.Invisible, false, hudOff: true, false));
        Assert.Equal(AdminFrameStyle.Thin, AdminModeCueRules.Frame(AdminCueKind.Visible, false, false, menuCoversScreen: true));
        Assert.Equal(AdminFrameStyle.Hidden, AdminModeCueRules.Frame(AdminCueKind.Invisible, sceneOwnsScreen: true, true, false));
        Assert.Equal(AdminFrameStyle.Hidden, AdminModeCueRules.Frame(AdminCueKind.None, false, false, false));
        Assert.True(AdminModeCueRules.ShowsPill(AdminFrameStyle.Full));
        Assert.False(AdminModeCueRules.ShowsPill(AdminFrameStyle.Thin));
        Assert.True(AdminModeCueRules.ThinEdge < AdminModeCueRules.FullEdge);
    }

    [Fact]
    public void Colours_AndLabels()
    {
        Assert.True(AdminModeCueRules.IsAmber(AdminCueKind.Invisible));
        Assert.True(AdminModeCueRules.IsAmber(AdminCueKind.Spectator));
        Assert.False(AdminModeCueRules.IsAmber(AdminCueKind.Visible));
        Assert.Equal("ui.hud.admin_visible", AdminModeCueRules.LabelKey(AdminCueKind.Visible));
        Assert.Equal("ui.hud.observer", AdminModeCueRules.LabelKey(AdminCueKind.Spectator));
        Assert.Equal("ADMIN — UNSICHTBAR", AdminModeCueRules.PillLabel("◆ ADMIN — UNSICHTBAR ◆"));
        Assert.Equal(string.Empty, AdminModeCueRules.PillLabel(null));
    }

    [Fact]
    public void TheHud_HandsTheBadgeToTheCue_AndTheChatFieldWarnsObservers()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        Assert.Contains("AdminModeCue.Attach(root, boot)", File.ReadAllText(Path.Combine(scripts, "WorldRig.cs")));
        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.DoesNotContain("RefreshObserverBadge", hud);
        Assert.DoesNotContain("\"ui.hud.admin\"", hud); // one badge, not two

        string cue = File.ReadAllText(Path.Combine(scripts, "AdminModeCue.cs"));
        Assert.Contains("AdminModeCueRules.Kind(", cue);
        Assert.Contains("AdminModeCueRules.Frame(", cue);
        Assert.Contains("GameBootstrap.PlayerHudOff", cue);

        string chat = ClientTestPaths.ScriptPartsText("ChatUi");
        Assert.Contains("ui.chat.send_hint_invisible", chat);
    }
}
