// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The fixed row of animals the recorder photographs for a look check: complete, the same on every run, and dressed exactly
/// as the server would send them.
/// </summary>
public sealed class SpeciesParadeTests
{
    private static readonly GameContent Content = TestContent.Shared;

    [Fact]
    public void TheRow_HoldsEveryKindItPromises()
    {
        var row = SpeciesParade.All(Content);
        Assert.Equal(row.Count, row.Select(e => e.Key).Distinct(StringComparer.Ordinal).Count());

        var land = row.Take(16).ToList();
        Assert.All(land, e => Assert.Equal((CreatureHabitat.Land, CreatureBodyPlan.Standard), (e.Species.Habitat, e.Species.BodyPlan)));
        Assert.Equal(8, land.Select(e => e.Planet).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(16, land.Select(Outline).Distinct().Count());

        Assert.Equal(
            new[]
            {
                "bird_1", "bird_2", "bird_3", "swimmer_1", "swimmer_2", "cave_1", "cave_2", "titan", "arachnid", "hound",
                "cat", "monkey", "glitzerpferd", "cow", "sheep", "hai_schwein", "kuh_alien",
            },
            row.Skip(16).Select(e => e.Key));
        CreatureSpecies Of(string key) => row.Single(e => e.Key == key).Species;
        Assert.All(new[] { "bird_1", "bird_2", "bird_3" }, key => Assert.True(Of(key).HasWings && Of(key).Habitat == CreatureHabitat.Air));
        Assert.All(new[] { "swimmer_1", "swimmer_2" }, key => Assert.Equal(CreatureHabitat.Water, Of(key).Habitat));
        Assert.All(new[] { "cave_1", "cave_2" }, key => Assert.Equal(CreatureHabitat.Cave, Of(key).Habitat));
        Assert.Equal(CreatureBodyPlan.Titan, Of("titan").BodyPlan);
        Assert.Equal(CreatureBodyPlan.Arachnid, Of("arachnid").BodyPlan);
        Assert.Equal(CreatureBodyPlan.Hound, Of("hound").BodyPlan);
        Assert.Equal(CreatureBodyPlan.Horse, Of("glitzerpferd").BodyPlan);
        Assert.Equal("au_cow", Of("cow").Id);
    }

    [Fact]
    public void TheRow_IsTheSameOnEveryRun()
    {
        string Dump() => string.Join('\n', SpeciesParade.All(Content).Select(e => e.Key + "|" + e.Planet + "|" + e.WorldSeed + "|" + e.Pose + "|" + Wire(SpeciesParade.ToNet(e))));
        Assert.Equal(Dump(), Dump());
    }

    [Fact]
    public void Pick_TakesNamedAnimals_AddsAuthoredOnes_AndNamesTheUnknown()
    {
        Assert.Equal(SpeciesParade.All(Content).Count, SpeciesParade.Pick(Content, Array.Empty<string>(), out _).Count);
        var row = SpeciesParade.Pick(Content, new[] { "titan", "Savanna_2", "rabbit", "no_such_animal" }, out var unknown);
        Assert.Equal(new[] { "titan", "savanna_2", "rabbit" }, row.Select(e => e.Key));
        Assert.Equal(new[] { "no_such_animal" }, unknown);
    }

    [Fact]
    public void AnAnimal_IsWrittenAsTheServerWritesIt()
    {
        // The server's mapping is internal to it; a trait that is added there must be added to the parade's copy.
        var server = typeof(BlocksBeyondTheStars.GameServer.GameServer).Assembly
            .GetType("BlocksBeyondTheStars.GameServer.CreatureWireMapping", throwOnError: true)!
            .GetMethod("WriteSpecies", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(server);
        foreach (var entry in SpeciesParade.All(Content))
        {
            int look = FaunaLooks.WorldLookSeed(entry.WorldSeed, entry.Planet);
            var expected = new NetCreature();
            server.Invoke(null, new object[] { expected, entry.Species, (entry.Planet, look), 4711 });
            var actual = new NetCreature();
            SpeciesParade.WriteSpecies(actual, entry.Species, entry.Planet, look, 4711);
            Assert.Equal(Wire(expected), Wire(actual));
        }
    }

    [Fact]
    public void AnAnimal_StandsCalmAndAwake_AtItsSpeciesSize()
    {
        foreach (var entry in SpeciesParade.All(Content))
        {
            var n = SpeciesParade.ToNet(entry);
            Assert.False(n.Hostile || n.Asleep || n.Frozen, entry.Key);
            Assert.Equal(entry.Species.Size, n.Size);
            Assert.Equal(entry.Pose == ParadePose.Fly, n.Airborne);
            Assert.Equal(entry.Pose == ParadePose.Perch, n.Perched);
            Assert.NotEqual(0, n.LookSeed);
        }
    }

    private static (int, int, bool, bool, bool, bool) Outline(SpeciesParade.Entry e)
        => (e.Species.Legs, e.Species.BodySegments, e.Species.HasWings, e.Species.Horns > 0, e.Species.HasCrest, e.Species.HasTail);

    /// <summary>Every property of a wire message, by name.</summary>
    private static string Wire(NetCreature n)
        => string.Join("; ", typeof(NetCreature).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead).OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => p.Name + "=" + Convert.ToString(p.GetValue(n), System.Globalization.CultureInfo.InvariantCulture)));
}
