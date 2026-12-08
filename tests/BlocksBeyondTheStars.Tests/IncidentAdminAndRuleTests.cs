// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4152 — the world rule "Incidents: Off / Rare / Normal" (default Normal in every preset and for an old save, live-editable
/// by the world admin, the launch option <c>--incidents</c>) and the admin command <c>/incident list | start &lt;key&gt; | stop</c>.
/// </summary>
public sealed class IncidentAdminAndRuleTests
{
    [Fact]
    public void TheRule_IsNormalByDefault_InEveryPreset_AndForAnOldSave()
    {
        Assert.Equal(IncidentFrequency.Normal, new GameRules().Incidents);
        foreach (string preset in ServerPresets.Names)
        {
            Assert.Equal(IncidentFrequency.Normal, ServerPresets.Get(preset)!.Incidents);
        }

        Assert.Equal(IncidentFrequency.Normal, JsonSerializer.Deserialize<GameRules>("{\"BaseVisitors\":true}")!.Incidents);
        Assert.Equal(string.Empty, new ServerRules().Incidents); // an older server: the client hides the row
    }

    [Fact]
    public void TheLaunchOption_SetsTheRule()
    {
        var config = new ServerConfig().Lean();
        Assert.Equal(new[] { "incidents" }, config.ApplyCommandLine(new[] { "--incidents", "rare" }));
        Assert.Equal(IncidentFrequency.Rare, config.Rules.Incidents);
        Assert.Equal(new[] { "incidents" }, config.ApplyCommandLine(new[] { "--incidents", "OFF" }));
        Assert.Equal(IncidentFrequency.Off, config.Rules.Incidents);
    }

    [Fact]
    public void TheWorldAdmin_SwitchesItLive_AndTheRulesSayIt()
    {
        using var w = new IncidentTestWorld("inc_rule_live");
        var admin = w.OnFoot("Admin");
        admin.State.Role = PlayerRole.WorldAdmin;

        w.Deliver(admin, new SetWorldRulesIntent { Incidents = "Off" });
        Assert.Equal("Off", w.Transport.To<ServerRules>(admin).Last().Incidents);
        w.Server.SetIncidentRollForTest(admin, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal("rule_off", admin.Incidents.LastRefusal);

        w.Deliver(admin, new SetWorldRulesIntent { Incidents = "rare" });
        Assert.Equal("Rare", w.Transport.To<ServerRules>(admin).Last().Incidents);

        w.Deliver(admin, new SetWorldRulesIntent { Incidents = "7" }); // nonsense leaves it as it is
        w.Deliver(admin, new SetWorldRulesIntent { Incidents = "Normal" });
        Assert.Equal("Normal", w.Transport.To<ServerRules>(admin).Last().Incidents);
        w.Server.SetIncidentRollForTest(admin, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void APlainPlayer_CannotSwitchIt()
    {
        using var w = new IncidentTestWorld("inc_rule_player");
        var player = w.OnFoot("Kid");
        player.State.Role = PlayerRole.Player; // the first player of a fresh local world owns it

        w.Deliver(player, new SetWorldRulesIntent { Incidents = "Off" });

        w.Server.SetIncidentRollForTest(player, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void TheAdminCommand_ListsStartsAndStops()
    {
        using var w = new IncidentTestWorld("inc_admin");
        var admin = w.OnFoot("Admin");
        admin.State.Role = PlayerRole.WorldAdmin;

        var listed = Lines(Run(w, admin, "list"), admin);
        Assert.Contains("@srv.incident.list_none", listed);
        Assert.Contains(listed, l => l.StartsWith("@srv.incident.list_keys:", System.StringComparison.Ordinal) && l.Contains("vega_hiccup", System.StringComparison.Ordinal));

        Assert.Contains("@srv.incident.unknown", Refusals(Run(w, admin, "start no_such_thing"), admin));
        Assert.Contains("@srv.incident.wrong_place:flight", Refusals(Run(w, admin, "start ship_fault"), admin));

        Assert.Contains("@srv.incident.started:vega_hiccup", Lines(Run(w, admin, "start vega_hiccup"), admin));
        Assert.Equal("vega_hiccup", Assert.Single(w.Server.OpenIncidentsForTest).Key); // no quiet check, no schedule
        Assert.Contains("@srv.incident.place_busy", Refusals(Run(w, admin, "start vega_hiccup"), admin));
        var open = Lines(Run(w, admin, "list"), admin);
        Assert.Contains("@srv.incident.list_header:1", open);
        Assert.Contains(open, l => l.StartsWith("vega_hiccup", System.StringComparison.Ordinal));

        Assert.Contains("@srv.incident.stopped:vega_hiccup", Lines(Run(w, admin, "stop"), admin));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Contains("@srv.incident.none_here", Refusals(Run(w, admin, "stop"), admin));
        Assert.Contains("@srv.incident.usage", Lines(Run(w, admin, "start"), admin));
    }

    [Fact]
    public void TheAdminStart_SkipsTheQuietCheck_ButNotThePlace()
    {
        using var w = new IncidentTestWorld("inc_admin_place");
        var admin = w.OnFoot("Admin");
        admin.State.Role = PlayerRole.WorldAdmin;
        admin.State.Health = 10f; // the schedule would wait — the admin does not

        Run(w, admin, "start vega_hiccup");
        Assert.Single(w.Server.OpenIncidentsForTest);
        Run(w, admin, "stop");

        w.Fly(admin);
        admin.State.InEva = true; // a spacewalk is no place for an incident
        Assert.Contains("@srv.incident.no_place", Refusals(Run(w, admin, "start vega_hiccup"), admin));
    }

    [Fact]
    public void EveryIncidentOfTheData_HasAHandler()
    {
        using var w = new IncidentTestWorld("inc_handlers");
        var keys = w.Server.IncidentHandlerKeysForTest;

        Assert.Equal(IncidentTestWorld.Content.Incidents.Select(d => d.Key).OrderBy(k => k), keys.OrderBy(k => k));
    }

    private static List<(int Conn, object Msg)> Run(IncidentTestWorld w, PlayerSession who, string arg)
    {
        int before = w.Transport.Sent.Count;
        w.Server.HandleForTest(who, new AdminCommandIntent { Command = "incident", StringArg = arg });
        return w.Transport.Sent.Skip(before).ToList();
    }

    private static List<string> Lines(List<(int Conn, object Msg)> sent, PlayerSession who)
        => sent.Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ServerMessage>().Select(m => m.Text).ToList();

    private static List<string> Refusals(List<(int Conn, object Msg)> sent, PlayerSession who)
        => sent.Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>()
            .Where(r => r.Action == "admin").Select(r => r.Reason).ToList();
}
