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

    [Theory]
    [InlineData("PlayerTrainRider.cs", "transform.SetParent(wagon, true);", "Player.Avatar?.RideIn(wagon);")]
    [InlineData("PlayerTrainRider.cs", "transform.SetParent(null, true);", "Player.Avatar?.RideIn(null);")]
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
