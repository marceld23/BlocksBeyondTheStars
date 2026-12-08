// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Reflection;
using BlocksBeyondTheStars.Shared.Configuration;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The lean test world (#4300): a server start in a test spends almost all of its time stamping structures —
/// settlements, wrecks, ruins, camps, rail, landmarks … (0.3–18 s per start, measured). A test that needs none of them
/// switches them all off with <c>new ServerConfig { … }.Lean()</c>; the landing pads and the starter ship stay. A test
/// that needs one keeps it by name: <c>.Lean(keep: nameof(ServerConfig.PlaceSettlements))</c>.
/// </summary>
public static class LeanServerConfig
{
    /// <summary>Every structure switch: each <c>Place…</c> bool of <see cref="ServerConfig"/> but the starter ship, so a
    /// switch added later is covered without touching this file.</summary>
    private static readonly PropertyInfo[] StructureSwitches = typeof(ServerConfig)
        .GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(p => p.PropertyType == typeof(bool) && p.CanWrite
                    && p.Name.StartsWith("Place", StringComparison.Ordinal)
                    && p.Name != nameof(ServerConfig.PlaceStarterShip))
        .ToArray();

    /// <summary>The names of the switches <see cref="Lean"/> turns off.</summary>
    public static IReadOnlyList<string> StructureSwitchNames { get; } = StructureSwitches.Select(p => p.Name).ToArray();

    /// <summary>Switches every structure off except the ones named in <paramref name="keep"/> (their value is left as
    /// it is) and returns <paramref name="config"/>.</summary>
    public static ServerConfig Lean(this ServerConfig config, params string[] keep)
    {
        ArgumentNullException.ThrowIfNull(config);
        string? unknown = keep.FirstOrDefault(name => !StructureSwitchNames.Contains(name, StringComparer.Ordinal));
        if (unknown is not null)
        {
            throw new ArgumentException($"'{unknown}' is no structure switch of ServerConfig; known: {string.Join(", ", StructureSwitchNames)}.", nameof(keep));
        }

        foreach (var structure in StructureSwitches)
        {
            if (!keep.Contains(structure.Name, StringComparer.Ordinal))
            {
                structure.SetValue(config, false);
            }
        }

        return config;
    }
}
