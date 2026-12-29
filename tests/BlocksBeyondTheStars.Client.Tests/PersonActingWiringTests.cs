// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4780, #4781: the Unity side hands everything that happens to a villager to the rules, and shows all that comes out.
/// Pull requests never compile it, so the lines that matter are pinned here.</summary>
public sealed class PersonActingWiringTests
{
    private static string Script(string file) => File.ReadAllText(
        Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void AVillager_IsToldWhatHappens()
    {
        string src = ClientTestPaths.ScriptPartsText("NpcView");
        foreach (string call in new[]
                 {
                     "n.Acting?.Greets(m, gesture, text, WorldNow)", "ShowChat(m, n, text)", "ShowGesture(m)", "n.Acting?.Works(WorldNow)",
                     "n.Acting?.Says(text, face, opening, WorldNow)", "n.Acting?.SaysSilently(p.Length)", "_npcs[best].Acting?.Trades(m.Success, WorldNow)",
                     "Act(n, body, look ? player : default, noise)",
                 })
        {
            Assert.Contains(call, src);
        }

        // An AI upgrade of a bubble changes the words, never the face.
        string view = Script("NpcView.cs");
        Assert.True(view.IndexOf("NpcGreetingDecision.Upgrade", StringComparison.Ordinal) < view.IndexOf("n.Acting?.Greets(", StringComparison.Ordinal));
        Assert.DoesNotContain("SetLookYaw", src); // one place decides where a villager looks
        Assert.Contains("n.Acting = null;", Script("NpcView.Sounders.cs")); // a Sounder's hidden human figure takes no place from the others
        Assert.Contains("PersonSight(yaw, pitch, d.magnitude)", view); // somebody ill in bed is as far away as they are
        Assert.Contains("Game?.Views.Npcs?.DialogOver()", Script("NpcDialogUi.cs"));
    }

    [Fact]
    public void AVillager_ShowsWhatTheRulesSay()
    {
        string src = Script("NpcActing.cs");
        foreach (string call in new[] { "SetLookYaw(", "SetLookPitch(", "SetUpperBodyTurn(", "SetHeadTilt(", "Face.Glance(", "Face.SetMood(", "SetTurnStep(", "_avatar.Nod()" })
        {
            Assert.Contains("_avatar." + call.Replace("_avatar.", string.Empty, StringComparison.Ordinal), src);
        }

        Assert.Contains("private static readonly PersonGazeBudget Looking", src); // shared by the whole village
        Assert.Contains("private static readonly PersonReactionBudget Starts", src);
        Assert.Contains("SightLine.Clear(", src);
        Assert.Contains("s.Stands || _avatar.LooksUp || !s.Noise.Valid ? new PersonSight(0f, 0f, 1f) : s.Noise", src); // on a chair only the head goes to a bang
        Assert.Contains("speed = StepSpeed(_speedSmooth);", Script("PlayerAvatar.cs"));
    }

    [Fact]
    public void PlayersAndRobbers_ShowAFaceToo()
    {
        Assert.Contains("EmoteFace.Show(r.Avatar, m.Emote);", Script("RemotePlayers.Feel.cs"));
        Assert.Contains("EmoteFace.Show(avatar, emote);", Script("EmoteWheelUi.cs"));
        string robbers = Script("WorldEntities.Bandits.cs");
        Assert.Contains("hit ? FaceMood.Surprised : fighting ? FaceMood.Annoyed : FaceMood.Neutral", robbers);
        Assert.Contains("avatar.SetLookPitch(pitch);", robbers);
    }
}
