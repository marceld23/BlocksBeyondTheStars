// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4505–#4507: the Guardian train's client half. The Unity scripts cannot load headless, so the wiring is guarded as source
/// text (the UI wiring guards' pattern); the shared rules the scripts call are checked for real.
/// </summary>
public sealed class GuardianTrainWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheRig_AddsTheGuardianTrainView_AndTheEnemyLoop_LeavesItsPartsToIt()
    {
        string rig = Script("WorldRig.cs");
        Assert.Contains("root.AddComponent<GuardianTrainView>()", rig);
        Assert.Contains("guardianTrain.Trains = trains;", rig);
        Assert.Contains("if (GuardianTrainView.IsPart(e))", Script("WorldEntities.cs"));

        string view = Script("GuardianTrainView.cs");
        Assert.Contains("Game.Network.GuardianTrainStatusReceived += OnStatus;", view);
        Assert.Contains("Game.Network.GuardianTrainStatusReceived -= OnStatus;", view);
        Assert.Contains("fx.Kind != \"guardian_cannon\"", view);
    }

    [Fact]
    public void TheWagons_AreMeasuredPerItem_SoTheWideGuardianWagonHoldsItsRiders()
    {
        string trains = Script("TrainView.cs");
        Assert.Contains("RailRules.HalfWidthOf(view.Wagons[i].Item)", trains);
        Assert.Contains("RailWagonLayout.GridOriginOf(item)", trains);
        Assert.DoesNotContain("RailRules.WagonWidth * 0.5f", trains);

        string rider = Script("PlayerTrainRider.cs");
        Assert.Contains("RailRules.OutsideWagon(l, FrameItem())", rider);
        Assert.Contains("GuardianTrainRules.ClampChase(local, RailRules.TrainSpan(", rider);
        Assert.DoesNotContain("RailRules.ClampLocal(l)", rider);
    }

    [Fact]
    public void TheMap_TheLineAndTheBoards_KnowTheGuardianLine()
    {
        Assert.Contains("\"guardian_station\" =>", Script("WorldMap.cs"));
        Assert.Contains("line.Style == GuardianTrainRules.LineStyle ? GuardianGlow : LineGlow", Script("RailView.cs"));
        Assert.Contains("t.Kind != GuardianTrainRules.TrainKind", Script("StationBoardView.cs"));
    }

    [Fact]
    public void AChaser_IsHeldBesideTheTrain_NotInsideAWagon()
    {
        float span = RailRules.TrainSpan(GuardianTrainRules.Wagons.Length);
        var far = GuardianTrainRules.ClampChase(new Vector3f(50f, 40f, 500f), span);
        Assert.Equal(GuardianTrainRules.ChaseHalfWidth, far.X);
        Assert.Equal(GuardianTrainRules.ChaseHigh, far.Y);
        Assert.Equal(GuardianTrainRules.ChaseAhead, far.Z);

        // The start point beside the head is outside every wagon's box, inside the chase box.
        var start = GuardianTrainRules.ChaseStart;
        Assert.True(RailRules.OutsideWagon(start, GuardianTrainRules.HeadItem));
        Assert.Equal(start, GuardianTrainRules.ClampChase(start, span));
    }
}
