// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The lean test world helper (#4300): every structure switch off, the starter ship and the named ones kept.</summary>
public sealed class LeanServerConfigTests
{
    [Fact]
    public void Lean_SwitchesEveryStructureOff_ButTheStarterShip()
    {
        var config = new ServerConfig { MaxPlayers = 3 }.Lean();

        Assert.True(config.PlaceStarterShip);
        Assert.Equal(3, config.MaxPlayers);
        Assert.Contains(nameof(ServerConfig.PlaceSettlements), LeanServerConfig.StructureSwitchNames);
        Assert.Contains(nameof(ServerConfig.PlaceGuardianGiants), LeanServerConfig.StructureSwitchNames);
        Assert.All(LeanServerConfig.StructureSwitchNames, name => Assert.False((bool)typeof(ServerConfig).GetProperty(name)!.GetValue(config)!, name));
    }

    [Fact]
    public void Lean_KeepsTheNamedSwitches()
    {
        var config = new ServerConfig().Lean(nameof(ServerConfig.PlaceSettlements), nameof(ServerConfig.PlaceLandmarks));

        Assert.True(config.PlaceSettlements);
        Assert.True(config.PlaceLandmarks);
        Assert.False(config.PlaceWrecks);
    }

    [Fact]
    public void Lean_RefusesAnUnknownName()
    {
        Assert.Throws<ArgumentException>(() => new ServerConfig().Lean("PlaceStarterShip"));
        Assert.Throws<ArgumentException>(() => new ServerConfig().Lean("Settlements"));
    }
}
