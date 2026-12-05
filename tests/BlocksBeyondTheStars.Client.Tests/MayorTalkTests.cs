// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4209 — E at a city's mayor opens the game's feedback form instead of a dialogue line (<see cref="MayorTalk"/>); when the
/// form cannot open, E is the ordinary talk. The Unity half is guarded as source text, the wiring guards' pattern.
/// </summary>
public sealed class MayorTalkTests
{
    [Fact]
    public void OnlyTheMayor_OpensTheForm()
    {
        Assert.True(MayorTalk.IsMayor(CityPosts.MayorNameKey));
        Assert.True(MayorTalk.IsMayor("npc.role.mayor"));
        Assert.False(MayorTalk.IsMayor("npc.role.doctor"));
        Assert.False(MayorTalk.IsMayor(string.Empty));
        Assert.False(MayorTalk.IsMayor(null));

        Assert.True(MayorTalk.OpensFeedback(CityPosts.MayorNameKey));
        Assert.False(MayorTalk.OpensFeedback("npc.role.guard"));
    }

    [Fact]
    public void AFormThatCannotOpen_LeavesTheOrdinaryTalk()
    {
        Assert.True(MayorTalk.OpensFeedback(CityPosts.MayorNameKey, formCanOpen: true));
        Assert.False(MayorTalk.OpensFeedback(CityPosts.MayorNameKey, formCanOpen: false));
        Assert.False(MayorTalk.OpensFeedback("npc.role.doctor", formCanOpen: true));
    }

    [Fact]
    public void TheKey_OpensTheFormAtTheMayor_ElseTalks()
    {
        string player = ClientTestPaths.PlayerControllerSources();
        Assert.Contains("if (!OpenMayorFeedback())", player);
        Assert.Contains("return feedback.OpenForMayor();", player);
        Assert.Contains("MayorTalk.OpensFeedback(npc.NameKey, feedback.CanLaunchInWorld)", player);

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("if (MayorOpensFeedback(npc))", hud);
        Assert.Contains("\"ui.mayor.interact\"", hud);

        string feedback = ClientTestPaths.ScriptPartsText("FeedbackUi");
        Assert.Contains("public bool OpenForMayor()", feedback);
        Assert.Contains("\"ui.mayor.feedback_intro\"", feedback);
        Assert.Contains("bool canLaunch = CanLaunchInWorld;", feedback); // the F1 key and the mayor share one gate

        string rig = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "WorldRig.cs"));
        Assert.Contains("boot.Views.Feedback = feedback;", rig);
    }
}
