// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;
/// <summary>
/// #4919, guarded as source text: where the movement step hands over to the rocket hang glider. Its rule is flown in
/// <see cref="RocketGlideTests"/>.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RocketGliderFlightWiringTests
{
    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    [Fact]
    public void TheAirborneStep_AsksTheRocketGliderFirst_ThenTheJetpackAndTheGlider()
    {
        string move = Script("PlayerController.Movement.cs");
        int rocket = move.IndexOf("if (FlyRocketGlider(h, v, panel: false, ref move,", System.StringComparison.Ordinal);
        int jetpack = move.IndexOf("else if (InputMap.JumpHeld() && CanJetpack() && _grav.JetpackMayFire(", System.StringComparison.Ordinal);
        Assert.True(rocket > 0 && jetpack > rocket);
    }

    [Fact]
    public void WhatEndsGoesOff_BeforeWhatStartsGoesOn()
    {
        Assert.Contains("SwitchFlight(jetpacking, gliding);", Script("PlayerController.Movement.cs"));
        Assert.Matches(@"if \(jetpacking\)\s+\{\s+UpdateGlide\(gliding\);\s+UpdateJetpack\(true\);\s+return;\s+\}\s+UpdateJetpack\(false\);\s+UpdateGlide\(gliding\);", Script("PlayerController.RocketFlight.cs"));
    }

    [Fact]
    public void BehindAPanel_TheSameRuleRunsWithNothingHeld()
    {
        string move = Script("PlayerController.Movement.cs");
        Assert.Contains("FallBehindPanel();", move);
        Assert.Contains("var move = MoveBehindPanel();", move);
        Assert.Contains("FlyRocketGlider(0f, 0f, panel: true,", Script("PlayerController.RocketFlight.cs"));
    }

    [Fact]
    public void GroundWaterLadderAndRope_StartTheNextFallAnew_AndATrainHasNoWing()
    {
        Assert.Contains("_glide.Held(transform.position.y);", Script("PlayerController.Movement.cs"));
        Assert.Contains("Rocket.Held(InputMap.JumpHeld());", Script("PlayerGlide.cs"));
        Assert.Contains("tied: _train.Frame != null", Script("PlayerController.RocketFlight.cs"));
        Assert.Contains("frame.Air = !tied && _player.Glide.AirHere();", Script("RocketFlight.cs"));
    }

    [Fact]
    public void WithGravBoots_TheirJumpComesFirst_AndAFlightOfTheWingIsNoBounce()
    {
        string step = Script("PlayerController.RocketFlight.cs"), move = Script("PlayerController.Movement.cs");
        Assert.Contains("Thrown = !_grav.JetpackMayFire(_verticalVelocity, JetpackMaxRise),", step);
        Assert.Contains("private bool RocketGliderCarries => _glide.Rocket.Carries;", step);
        Assert.Contains("bool carried = jetpacking || gliding || RocketGliderCarries;", move);
        Assert.Contains("_grav.Air(carried: Gliding || RocketGliderCarries || _reentryBrake, leftTheJump: Gliding || RocketGliderCarries);", move);
        Assert.Contains("public bool Carries => FlownNow && _rule.Carries;", Script("RocketFlight.cs"));
    }

    /// <summary>#4911: over missing ground the body is slowed, and a glide must not take that for a wall.</summary>
    [Fact]
    public void BothGlides_TakeTheSlowDownOverMissingGroundOut_BeforeTheyLookForAWall()
    {
        Assert.Contains("_rule.Share", Script("PlayerStandIn.cs"));
        string glide = Script("PlayerGlide.cs");
        Assert.Matches(@"GlideMomentum\.Kept\([^;]*_player\.StandIn\.Share\);", glide);
        Assert.DoesNotContain("actual.sqrMagnitude", glide);
        Assert.Matches(@"frame\.Actual = GlideMomentum\.Unslowed\([^;]*_player\.StandIn\.Share\);", Script("RocketFlight.cs"));
    }

    /// <summary>#4920: a rifle is in both hands, and the wing needs the left one.</summary>
    [Fact]
    public void ARifleUnderTheWing_IsInTheRightHandOnly()
    {
        string figure = Script("PlayerAvatar.cs");
        int wing = figure.IndexOf("PlaceWingArms();", System.StringComparison.Ordinal), rifle = figure.IndexOf("PlaceRifle(dt);", System.StringComparison.Ordinal);
        Assert.True(wing > 0 && rifle > wing, "the rifle's hold fades out over the wing's arms");
        Assert.Contains("|| _gliding ||", Script("PlayerAvatar.Rifle.cs"));
        Assert.Contains("&& !_hands.LeftOnGun;", Script("Viewmodel.Wing.cs"));
        Assert.Contains("public bool LeftOnGun => _hand != null && _away < 1f;", Script("RifleHands.cs"));
    }
}
