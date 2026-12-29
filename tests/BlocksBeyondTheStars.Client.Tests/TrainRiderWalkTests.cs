// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4466 — "in a train it looks as if you were walking or running" (a child's report of 2026-12-19): the avatar drove its
/// walk cycle from its motion in the world, and every rider travels through the world with its wagon. The walk is now
/// measured in the frame the figure rides in (<c>AvatarMotionProbe</c>), and all three ways a figure rides a train tell the
/// avatar its wagon. Checked as source text (the Unity scripts cannot load headless — the UI wiring guards' pattern).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class TrainRiderWalkTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheAvatar_ReadsItsWalkFromTheProbe_NotFromAWorldPositionOfItsOwn()
    {
        string avatar = Script("PlayerAvatar.cs");
        Assert.Contains("_motion.TryStep(pos, out var step)", avatar, StringComparison.Ordinal);
        Assert.Contains("public void RideIn(Transform frame) => _motion.SetFrame(frame);", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("_lastPos", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("_hasPrev", avatar, StringComparison.Ordinal);
    }

    [Fact]
    public void TheProbe_MeasuresInTheFrame_AndForgetsItsSampleWhenTheFrameChanges()
    {
        string probe = Script("AvatarMotionProbe.cs");
        Assert.Contains("_frame.InverseTransformPoint(worldPos)", probe, StringComparison.Ordinal);
        Assert.Contains("_frame.TransformPoint(_last)", probe, StringComparison.Ordinal);
        int set = probe.IndexOf("public void SetFrame(Transform frame)", StringComparison.Ordinal);
        int step = probe.IndexOf("public bool TryStep(", StringComparison.Ordinal);
        Assert.True(set >= 0 && step > set, "SetFrame comes before TryStep");
        Assert.Contains("_hasLast = false;", probe.Substring(set, step - set), StringComparison.Ordinal);
    }

    /// <summary>#4756: after a ride the body went to the scene root, survived the way back to the menu and stood in the next
    /// world as a second figure. It goes back to the rig, and the teardown takes it wherever it hangs. (The PlayMode twin
    /// <c>PlayerBodyTeardownPlayModeTests</c> runs it; that suite is opt-in, this guard runs in every PR.)</summary>
    [Fact]
    public void AfterARide_TheBodyGoesBackToItsRig_AndLeavesWithTheWorld()
    {
        string rider = Script("PlayerTrainRider.cs");
        Assert.Contains("private void Awake() => _home = transform.parent;", rider, StringComparison.Ordinal);
        Assert.DoesNotContain("SetParent(null", rider, StringComparison.Ordinal);

        // The rig gives the body its parent before the controller (and with it the rider) exists.
        string rig = Script("WorldRig.cs");
        int parent = rig.IndexOf("player.transform.SetParent(root.transform", StringComparison.Ordinal);
        int controller = rig.IndexOf("player.AddComponent<PlayerController>()", StringComparison.Ordinal);
        Assert.True(parent >= 0 && controller > parent, "the body is parented to the rig before its controller is added");

        int down = rig.IndexOf("public static void TearDown(GameObject root)", StringComparison.Ordinal);
        Assert.True(down >= 0, "WorldRig.TearDown takes the world down");
        string body = rig.Substring(down, 420);
        Assert.Contains("FindObjectsByType<PlayerController>(FindObjectsInactive.Include)", body, StringComparison.Ordinal);
        Assert.Contains("Object.Destroy(root);", body, StringComparison.Ordinal);

        string shell = Script("AppShell.cs");
        Assert.Contains("WorldRig.TearDown(_gameRoot);", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("Object.Destroy(_gameRoot)", shell, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PlayerTrainRider.cs", "transform.SetParent(wagon, true);", "Player.Avatar?.RideIn(wagon);")]
    [InlineData("PlayerTrainRider.cs", "transform.SetParent(_home, true);", "Player.Avatar?.RideIn(null);")]
    [InlineData("RemotePlayers.cs", "var aboard = wagon.TransformPoint(r.Local);", "r.Avatar.RideIn(wagon);")]
    [InlineData("RemotePlayers.cs", "var scene = Game != null ? Game.ScenePos(pos.X, pos.Y, pos.Z)", "r.Avatar.RideIn(null);")]
    [InlineData("NpcView.Train.cs", "!Trains.TryGetWagon(n.Frame, out var wagon))", "n.Avatar?.RideIn(null);")]
    [InlineData("NpcView.Train.cs", "var at = wagon.TransformPoint(n.RideLocal);", "n.Avatar?.RideIn(wagon);")]
    public void EveryWayOfRidingATrain_TellsTheAvatarItsFrame(string file, string anchor, string call)
    {
        string source = Script(file);
        int at = source.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(at >= 0, $"{file}: '{anchor}' not found — re-check #4466");
        // The call stands within a few lines of the place the figure is put into (or out of) the wagon.
        int from = Math.Max(0, at - 300);
        string near = source.Substring(from, Math.Min(source.Length - from, 700));
        Assert.Contains(call, near, StringComparison.Ordinal);
    }
}
