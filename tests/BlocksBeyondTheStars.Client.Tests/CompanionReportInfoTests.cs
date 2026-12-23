// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4581: a bug report says which companions the player has and what the game takes them for.</summary>
public sealed class CompanionReportInfoTests
{
    [Fact]
    public void TheReport_ListsEveryCompanionWithItsKindAndState()
    {
        var sent = new CompanionList
        {
            Companions = new[]
            {
                new NetCompanion { Name = "Latschuh", BodyPlan = "Robot", Kind = "robot", Roams = true, Following = true, KnockedOut = true, HomeBodyId = "sys6-p2" },
                new NetCompanion { Name = "Flocke", SpeciesName = "Mooshüpfer", Following = false, Present = true, HomeBodyId = "sys0-p1" },
            },
        };
        var received = Assert.IsType<CompanionList>(NetCodec.Decode(NetCodec.Encode(sent))); // over the wire, as the client has it
        var report = new Dictionary<string, object>();
        CompanionReportInfo.WriteTo(report, received);

        var list = Assert.IsType<List<Dictionary<string, object>>>(report["companions"]);
        Assert.Equal(new object[] { "Latschuh", "robot", true, true }, new[] { list[0]["name"], list[0]["kind"], list[0]["travels"], list[0]["knockedOut"] });
        Assert.Equal(new object[] { "Mooshüpfer", string.Empty, false, false, true, "sys0-p1" },
            new[] { list[1]["species"], list[1]["kind"], list[1]["travels"], list[1]["following"], list[1]["present"], list[1]["home"] });
    }

    [Fact]
    public void WithoutCompanions_TheReportHasNoNode_AndALongListIsCut()
    {
        var report = new Dictionary<string, object>();
        CompanionReportInfo.WriteTo(report, null);
        CompanionReportInfo.WriteTo(report, new CompanionList());
        Assert.Empty(report);

        CompanionReportInfo.WriteTo(report, new CompanionList { Companions = Enumerable.Range(0, 40).Select(_ => new NetCompanion()).ToArray() });
        Assert.Equal(CompanionReportInfo.MaxListed, Assert.IsType<List<Dictionary<string, object>>>(report["companions"]).Count);
    }
}
