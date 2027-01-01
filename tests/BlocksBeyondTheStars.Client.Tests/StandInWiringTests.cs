// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4911/#4916: where the controller asks the rules (<see cref="StandInGround"/>, <see cref="SwimRules.HoldDepth"/>) —
/// the rules are tested headless, this holds the places that call them.</summary>
public sealed class StandInWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string Method(string text, string head)
    {
        int from = text.IndexOf(head, System.StringComparison.Ordinal);
        Assert.True(from >= 0, head);
        int to = text.IndexOf("\n        }\n", from, System.StringComparison.Ordinal);
        return text.Substring(from, to - from);
    }

    [Theory]
    [InlineData("private void Move()")]
    [InlineData("private void ApplyGravityOnly()")] // a menu is open
    public void WalkingAndStandingBehindAMenu_AskTheRule_FirstAndLast(string method)
    {
        string body = Method(Script("PlayerController.Movement.cs"), method);
        int begin = body.IndexOf("_standIn.Begin(_controller.isGrounded", System.StringComparison.Ordinal);
        int limit = body.IndexOf("_standIn.Limit(ref move);", System.StringComparison.Ordinal);
        int moved = body.IndexOf("_controller.Move(move", System.StringComparison.Ordinal);
        Assert.True(begin > 0 && limit > begin && moved > limit);
        int guard = body.LastIndexOf("if (", limit, System.StringComparison.Ordinal); // a rider on a train and a body in zero-g have other rules
        Assert.StartsWith("if (StandInMayCarry && !inWater && ", body.Substring(guard), System.StringComparison.Ordinal);
        Assert.Contains("UpdateFloorWait(_controller.isGrounded);", body); // the spawn hover ends on real ground only
    }

    [Fact]
    public void TheSpeeder_HoversOnOverMissingGround_AndItsSlowDownIsNoCrash()
    {
        string drive = Script("PlayerVehicleDrive.cs");
        Assert.Contains("groundShare = Player.StandIn.Drive(SpeederHoverHeight, transform.forward * _speederSpeed, ref groundY);", drive);
        Assert.Contains("Mathf.Abs(_speederSpeed) * groundShare;", drive);
    }

    [Fact]
    public void AStandInLanding_IsNoFall_AndNoPlaceToBeRescuedTo()
    {
        Assert.Contains("&& _standIn.LandingIsReal;", Script("PlayerController.Movement.cs"));
        string footing = Script("PlayerController.Footing.cs");
        string guard = Method(footing, "internal void GuardAgainstFallingOut(");
        Assert.True(guard.IndexOf("if (_standIn.Missing)", System.StringComparison.Ordinal)
                    < guard.IndexOf("_lastSafeGround = transform.position;", System.StringComparison.Ordinal));
        Assert.Contains("_standIn.Reset();", Method(footing, "internal void SnapTo(Vector3 pos)"));
        string snaps = Method(Script("PlayerController.cs"), "private void TakeServerSnaps()");
        Assert.Contains("ForgetGround();", snaps); // another world: the old one's safe place is gone
        Assert.Contains("_hasSafeGround = false;", Method(footing, "private void ForgetGround()"));
    }

    [Fact]
    public void ADiverBehindAMenu_KeepsTheDepth()
    {
        string text = Script("PlayerController.Movement.cs");
        Assert.Contains("HangBehindPanel(inWater);", Method(text, "private void ApplyGravityOnly()"));
        string body = Method(text, "private void HangBehindPanel(bool inWater)");
        int water = body.IndexOf("SwimRules.HoldDepth(", System.StringComparison.Ordinal);
        Assert.True(water > 0 && water < body.IndexOf("_verticalVelocity -= _effGravity", System.StringComparison.Ordinal));
    }

    /// <summary>A chunk that is being rebuilt keeps its old collision: it stays known, or every edit under the feet would slow
    /// the walk.</summary>
    [Fact]
    public void KnownGround_IsGroundThatEverHadItsCollision()
    {
        string chunks = Script("GameBootstrap.ChunkStreaming.cs");
        Assert.Contains("public bool GroundKnownAt(Vector3 scenePos) => _colliderAppliedGen.ContainsKey(ChunkAtScene(scenePos));", chunks);
        Assert.Contains("view.Bake.Rebuilt(", chunks);
        Assert.Contains("view.Bake.Started(collider);", chunks);
        Assert.Contains("HandOverCollider(", chunks);
        Assert.Contains("HandOverCollider(", Script("GameBootstrap.ChunkPipeline.cs")); // the browser's cooks as well
    }
}
