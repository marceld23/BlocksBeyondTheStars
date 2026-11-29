// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Fireworks and the villages: villagers near a burst stop and look up at it (#4107) — awake ones only, once in a while —
/// and while a New Year festival is on, the villages launch fireworks of their own at night (#4108).
/// </summary>
public sealed class FireworkVillageTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    private const string Village = "Sparkleton";
    private const double Day = 0.40;
    private const double Night = 0.92;

    /// <summary>A base with its founding resident standing idle five blocks out.</summary>
    private static (NpcLifeWorld W, int NpcId, Vector3f Spot) ResidentWorld(string name)
    {
        var w = new NpcLifeWorld(Content, name);
        int baseId = w.FoundBase();
        w.Server.ScanBaseLifeForTest();
        int npcId = w.Server.BaseResidentsForTest(baseId).Single().NpcId;
        var spot = new Vector3f(NpcLifeWorld.Cx + 5.5f, w.Feet, NpcLifeWorld.Cz + 5.5f);
        w.Server.ConfigureNpcForTest(npcId, spot);
        w.Player.State.Position = new Vector3f(spot.X - 3f, w.Feet, spot.Z);
        return (w, npcId, spot);
    }

    private static NpcLifeWorld FestivalWorld(string name, string? festival)
    {
        var w = new NpcLifeWorld(Content, name, configure: c => c.FestivalsOverride = festival ?? "off");
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        return w;
    }

    // ---------------- #4107: looking up ----------------

    [Fact]
    public void ABurstOverhead_MakesAVillagerStopAndLookUpAtIt_OnceInAWhile()
    {
        var (w, npcId, spot) = ResidentWorld("fw_look");
        using var _ = w;
        var burst = new Vector3f(spot.X, spot.Y + 40f, spot.Z);

        Assert.Equal(1, w.Server.LookUpAtFirework(burst));
        Assert.Contains(w.Transport.Sent, s => s.Conn == w.Player.ConnectionId && s.Msg is NpcEmote { Gesture: NpcGestures.LookUp } e && e.NpcId == npcId);
        var (until, at) = w.Server.NpcLookUpForTest(npcId);
        Assert.True(until > 0, "the villager does not stop to look");
        Assert.Equal(burst, at);

        Assert.Equal(0, w.Server.LookUpAtFirework(burst)); // a show does not freeze a village: once per gap
        Assert.DoesNotContain(w.Transport.Sent, s => s.Msg is NpcGreeting); // only the look — no bubble, no voice
    }

    [Fact]
    public void ASleeper_OrABurstFarAway_MakesNobodyLookUp()
    {
        var (w, npcId, spot) = ResidentWorld("fw_look_not");
        using var _ = w;

        Assert.Equal(0, w.Server.LookUpAtFirework(new Vector3f(spot.X + FlareGunRules.NpcLookRange + 20f, spot.Y + 40f, spot.Z)));

        w.Server.ConfigureNpcForTest(npcId, spot, pose: 2); // asleep in bed
        Assert.Equal(0, w.Server.LookUpAtFirework(new Vector3f(spot.X, spot.Y + 40f, spot.Z)));
    }

    // ---------------- #4108: the New Year village fireworks ----------------

    [Fact]
    public void AtNewYear_AVillageFiresAtNight_ButNotByDay()
    {
        using var w = FestivalWorld("fw_newyear", "new_year");
        Assert.True(w.Server.FestivalFireworksOn);

        w.Server.SetLocalDayFractionForTest(Day, NpcLifeWorld.Cx);
        Assert.Equal(0, w.Server.FireFestivalFireworksNowForTest());

        w.Server.SetLocalDayFractionForTest(Night, NpcLifeWorld.Cx);
        Assert.Equal(1, w.Server.FireFestivalFireworksNowForTest());
        var rockets = w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId && s.Msg is ActionFx { ItemKey: FlareGunRules.ItemKey })
            .Select(s => (ActionFx)s.Msg).ToList();
        Assert.InRange(rockets.Count, 1, BlocksBeyondTheStars.GameServer.GameServer.FestivalFireworkMaxVolley);
        Assert.All(rockets, r => Assert.Equal(string.Empty, r.PlayerId)); // the village's own — nobody's shot
        Assert.All(rockets, r => Assert.True(r.ToY > w.Feet + 20f, "a village rocket burst too low"));
    }

    [Fact]
    public void AtNewYear_TheNightTick_LaunchesVolleys_WithoutTheFestival_Nothing()
    {
        using (var w = FestivalWorld("fw_tick", "new_year"))
        {
            w.TickAt(Night, 30.0, dt: 0.5);
            Assert.True(w.Server.FireworksLaunchedForTest > 0, "no village rocket in 30 s of a New Year night");
        }

        using (var quiet = FestivalWorld("fw_tick_off", null))
        {
            Assert.False(quiet.Server.FestivalFireworksOn);
            quiet.TickAt(Night, 30.0, dt: 0.5);
            Assert.Equal(0, quiet.Server.FireworksLaunchedForTest);
        }
    }
}
