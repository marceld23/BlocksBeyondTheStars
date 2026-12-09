// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4152/#4155/#4165 — the incidents on the client: the <see cref="IncidentState"/> message reaches its event, the effect
/// tracker folds the server's on/off messages into the drive failure and the night of shooting stars (with the drive's two
/// sound cues), the world-options row cycles Off → Rare → Normal and sends the new word, and source guards that the Unity
/// side reads the tracker where the brief puts it (the helm's thrust, the shooting stars, the reset on a join).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class IncidentClientTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static IncidentState State(string id, string kind, bool active) => new() { Id = id, Kind = kind, Active = active };

    [Fact]
    public void TheMessage_ReachesItsEvent()
    {
        var transport = new RecordingClientTransport();
        using var client = new NetworkClient(transport);
        client.Connect("server", 0);
        IncidentState? got = null;
        client.IncidentStateReceived += m => got = m;

        transport.Deliver(State("12", IncidentEffects.ShipFault, true));
        client.Poll();

        Assert.NotNull(got);
        Assert.Equal(("12", IncidentEffects.ShipFault, true), (got!.Id, got.Kind, got.Active));
    }

    [Fact]
    public void TheDriveFailure_SwitchesOnAndOff_WithItsTwoCues()
    {
        var effects = new IncidentEffectsState();
        var on = effects.Apply(State("1", IncidentEffects.ShipFault, true));
        Assert.Equal(IncidentEffectsChange.ShipFaultOn, on);
        Assert.True(effects.ShipFault);
        Assert.Equal("incident_drive_fault", IncidentEffectsState.CueFor(on));

        Assert.Equal(IncidentEffectsChange.None, effects.Apply(State("1", IncidentEffects.ShipFault, true))); // a repeat
        Assert.Null(IncidentEffectsState.CueFor(IncidentEffectsChange.None));

        var off = effects.Apply(State("1", IncidentEffects.ShipFault, false));
        Assert.Equal(IncidentEffectsChange.ShipFaultOff, off);
        Assert.False(effects.ShipFault);
        Assert.Equal("incident_drive_restart", IncidentEffectsState.CueFor(off));
    }

    [Fact]
    public void AnEffect_HoldsWhileAnyIncidentKeepsItOn()
    {
        var effects = new IncidentEffectsState();
        Assert.Equal(IncidentEffectsChange.StarfallOn, effects.Apply(State("a", IncidentEffects.Starfall, true)));
        Assert.Equal(IncidentEffectsChange.None, effects.Apply(State("b", IncidentEffects.Starfall, true)));
        Assert.Equal(IncidentEffectsChange.None, effects.Apply(State("a", IncidentEffects.Starfall, false)));
        Assert.True(effects.Starfall);
        Assert.Equal(IncidentEffectsChange.StarfallOff, effects.Apply(State("b", IncidentEffects.Starfall, false)));
        Assert.False(effects.Starfall);
        Assert.Null(IncidentEffectsState.CueFor(IncidentEffectsChange.StarfallOn)); // the shower has no cue of its own
        Assert.False(effects.ShipFault);
    }

    [Fact]
    public void UnknownKinds_AndNothing_AreIgnored_AndClearForgetsAll()
    {
        var effects = new IncidentEffectsState();
        Assert.Equal(IncidentEffectsChange.None, effects.Apply(State("1", "rain_of_frogs", true))); // a newer server's effect
        Assert.Equal(IncidentEffectsChange.None, effects.Apply(null));
        Assert.Equal(IncidentEffectsChange.None, effects.Apply(State("2", IncidentEffects.ShipFault, false))); // off, never on

        effects.Apply(State("3", IncidentEffects.ShipFault, true));
        effects.Apply(State("4", IncidentEffects.Starfall, true));
        effects.Clear();
        Assert.False(effects.ShipFault);
        Assert.False(effects.Starfall);
        Assert.Equal(IncidentEffectsChange.ShipFaultOn, effects.Apply(State("5", IncidentEffects.ShipFault, true))); // starts clean
    }

    [Theory]
    [InlineData("Off", "Rare", "ui.worldopt.incidents_off")]
    [InlineData("Rare", "Normal", "ui.worldopt.incidents_rare")]
    [InlineData("Normal", "Off", "ui.worldopt.incidents_normal")]
    public void TheWorldOptionsRow_CyclesOffRareNormal(string current, string next, string valueKey)
    {
        Assert.Equal(next, IncidentRuleRow.Next(current));
        Assert.Equal(valueKey, IncidentRuleRow.ValueKey(current));
    }

    [Fact]
    public void SetWorldRules_CarriesTheIncidentsWord_AndLeavesItEmptyOtherwise()
    {
        var transport = new RecordingClientTransport();
        using var client = new NetworkClient(transport);
        client.Connect("server", 0);

        client.SendSetWorldRules(incidents: "Rare");
        client.SendSetWorldRules(friendlyVisitors: "On");

        var sent = transport.Sent.OfType<SetWorldRulesIntent>().ToList();
        Assert.Equal(2, sent.Count);
        Assert.Equal("Rare", sent[0].Incidents);
        Assert.Equal(string.Empty, sent[1].Incidents); // unchanged
        Assert.Equal("On", sent[1].FriendlyVisitors);
    }

    [Fact]
    public void TheUnitySide_ReadsTheTracker()
    {
        string boot = Script("GameBootstrap.SoundersItems.cs");
        Assert.Contains("Network.IncidentStateReceived += OnIncidentState;", boot);
        Assert.Contains("Network.JoinAccepted += _ => IncidentEffects.Clear();", boot);
        Assert.Contains("ClientAudio.Instance?.Cue(cue);", boot);

        string flight = Script("SpaceView.Flight.cs");
        Assert.Contains("bool driveDown = Game.IncidentEffects.ShipFault;", flight);
        int zero = flight.IndexOf("if (driveDown)\n", System.StringComparison.Ordinal);
        int throttle = flight.IndexOf("ApplyHelmThrottle(fwd);", System.StringComparison.Ordinal);
        Assert.True(zero > 0 && zero < throttle, "the thrust is zeroed before the helm, the boost and the flight step read it");

        Assert.Contains("Game.IncidentEffects.Starfall", Script("ShootingStars.cs"));
        Assert.Contains("SendSetWorldRules(incidents: IncidentRuleRow.Next(incidents))", Script("CraftingTechShipUI.Character.cs"));
        Assert.Contains("ui.admin.help_incident", ChatSlashCommands.AdminHelpKeys(hasAdminView: false, adminCallSupported: false));
    }
}
