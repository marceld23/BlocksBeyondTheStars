// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A server on a memory save for the tests of loading worlds in steps (#4789), and a look at everything a load leaves
/// behind: the rows of the save, the entries of the metadata and the state of the world in memory.</summary>
internal sealed class WorldLoadArena : IDisposable
{
    private readonly MemoryWorldRepository _repo;
    private readonly HashSet<string> _lootBefore;

    /// <remarks>Seed 6: the home system has four moons to fly to.</remarks>
    /// <param name="setup">Changes the settings; without it the server places everything as a new world does.</param>
    /// <param name="save">Opens this save instead of a new one, as the next start of the server does.</param>
    /// <param name="through">What the server writes through instead of straight into the save.</param>
    public WorldLoadArena(Action<ServerConfig>? setup = null, MemoryWorldRepository? save = null, Func<IWorldRepository, IWorldRepository>? through = null)
    {
        _repo = save ?? new MemoryWorldRepository(new SaveGamePaths(Path.GetTempPath(), "bbts_worldload_" + Guid.NewGuid().ToString("N")));
        var config = new ServerConfig { WorldName = "worldload", Seed = 6, AutoSaveIntervalMinutes = 9999, ViewDistanceChunks = 1 };
        config.Rules.FreeSpaceFlight = true;
        setup?.Invoke(config);
        Server = new SvGameServer(config, TestContent.Shared, Transport, through?.Invoke(_repo) ?? _repo, Log);
        Server.Start();
        _lootBefore = Server.Metadata.GeneratedLoot.ToHashSet(StringComparer.Ordinal);
        Loads.StepBudgetMsForTest = 0; // one step per tick
    }

    public SvGameServer Server { get; }

    public RecordingTransport Transport { get; } = new();

    public CapturingLogger Log { get; } = new();

    public WorldLoadSystem Loads => Server.WorldLoadsForTest;

    public IWorldRepository Repo => _repo;

    public string Home => Server.Metadata.ActiveLocationId;

    public void Dispose() => _repo.Dispose();

    /// <summary>The n-th body of a kind that is not the home of the save, turned into a planet type. Nobody was ever there, so it
    /// is that world from its first load on.</summary>
    public string Body(CelestialKind kind, string planetType, int index = 0, string? systemId = null)
    {
        var body = Server.Galaxy.AllBodies()
            .Where(b => b.Kind == kind && b.Id != Home && !string.IsNullOrEmpty(b.PlanetType) && (systemId is null || b.SystemId == systemId))
            .ElementAt(index);
        body.PlanetType = planetType;
        return body.Id;
    }

    /// <summary>The calculation of a body, done at once: its load then begins with the steps, whichever test runs first.</summary>
    public string Calculated(string bodyId)
    {
        Server.BodyPrewarmForTest.Ensure(bodyId, waiting: false);
        Server.BodyPrewarmForTest.FinishNow(bodyId);
        return bodyId;
    }

    public string HomeSystem => Server.Galaxy.FindBody(Home)!.SystemId;

    /// <summary>From here on every step stops wherever it can, and a tick runs as many of the pieces as fit into this time.</summary>
    public void CutEverywhere(double tickMs)
    {
        Loads.SliceMsForTest = 0;
        Loads.StepBudgetMsForTest = tickMs;
    }

    /// <summary>Ticks until the load of a body is through, a player walking on meanwhile; returns the number of ticks.</summary>
    public int LoadInSteps(string bodyId, PlayerSession? walker = null, Action<int>? beforeTick = null)
    {
        Assert.True(Loads.Begin(bodyId));
        var clock = Stopwatch.StartNew();
        for (int tick = 0; clock.Elapsed < TimeSpan.FromMinutes(3); tick++)
        {
            if (Loads.Find(bodyId) is { Ready: true })
            {
                return tick;
            }

            beforeTick?.Invoke(tick);
            Tick(walker);
        }

        throw new Xunit.Sdk.XunitException($"'{bodyId}' was not loaded: {Loads.Describe()}");
    }

    public void Tick(PlayerSession? walker = null)
    {
        if (walker is not null)
        {
            var at = walker.State.Position;
            Server.MoveForTest(walker.State.PlayerId, at.X + 0.4f, at.Y, at.Z + 0.2f);
        }

        Server.Tick(0.1);
    }

    public void Tick(double seconds, double dt = 0.5)
    {
        for (double t = 0; t < seconds; t += dt)
        {
            Server.Tick(dt);
        }
    }

    // ------------------------------------------------------------------ what a load leaves behind

    /// <summary>Everything the load of a body has written, by section, in an order that does not depend on when it was written.</summary>
    public SortedDictionary<string, string> Look(string bodyId)
    {
        var look = new SortedDictionary<string, string>(StringComparer.Ordinal);
        LookAtSave(look, bodyId);
        LookAtMetadata(look, bodyId);
        var world = Server.ResidentWorldForTest(bodyId);
        Assert.NotNull(world);
        LookAtBlocks(look, world);
        foreach (var member in WorldDump.MembersOf(typeof(LoadedWorld)))
        {
            if (!MovesByItself.Contains(member.Name))
            {
                look["world." + member.Name] = WorldDump.Text(WorldDump.Read(member, world));
            }
        }

        return look;
    }

    /// <summary>Compares two looks and names what differs, with the first place that does.</summary>
    public static void AssertSame(SortedDictionary<string, string> expected, SortedDictionary<string, string> actual)
    {
        Assert.Equal(expected.Keys, actual.Keys);
        var different = new StringBuilder();
        foreach (var (section, text) in expected)
        {
            string other = actual[section];
            if (string.Equals(text, other, StringComparison.Ordinal))
            {
                continue;
            }

            string[] mine = text.Split(' '), others = other.Split(' ');
            different.AppendLine(CultureInfo.InvariantCulture, $"{section}: {mine.Length} / {others.Length} words");
            foreach (int at in Enumerable.Range(0, Math.Min(mine.Length, others.Length)).Where(i => mine[i] != others[i]).Take(6))
            {
                different.AppendLine(CultureInfo.InvariantCulture, $"    {at}: '{mine[at]}' / '{others[at]}'");
            }
        }

        Assert.True(different.Length == 0, different.ToString());
    }

    /// <summary>What follows the clock of the server and not the load: when the world was last used, the weather of the hour (it goes on
    /// over a body whose system somebody is in, loaded or not).</summary>
    private static readonly HashSet<string> MovesByItself = new(StringComparer.Ordinal) { nameof(LoadedWorld.IdleSince), nameof(LoadedWorld.Weather) };

    private void LookAtSave(SortedDictionary<string, string> look, string bodyId)
    {
        using var packed = new GZipStream(new MemoryStream(_repo.ExportSnapshotBlob()), CompressionMode.Decompress);
        foreach (var (table, rows) in JsonNode.Parse(packed)!.AsObject())
        {
            if (rows is not JsonArray list)
            {
                continue;
            }

            var mine = new List<string>();
            foreach (var row in list)
            {
                if (row is JsonObject o && BelongsTo(o, bodyId))
                {
                    o.Remove("EditedUtc"); // the wall clock
                    mine.Add(o.ToJsonString());
                }
            }

            mine.Sort(StringComparer.Ordinal);
            look["save." + table] = string.Join('\n', mine);
        }
    }

    private static bool BelongsTo(JsonObject row, string bodyId)
        => new[] { "Planet", "LocationId", "Scope", "Body", "BodyId" }.Any(name => row[name] is JsonValue value
            && value.TryGetValue(out string? text) && string.Equals(text, bodyId, StringComparison.Ordinal));

    private void LookAtMetadata(SortedDictionary<string, string> look, string bodyId)
    {
        bool Named(string text) => text == bodyId || text.StartsWith(bodyId + "|", StringComparison.Ordinal);
        foreach (var (name, value) in JsonSerializer.SerializeToNode(Server.Metadata)!.AsObject())
        {
            var mine = value switch
            {
                JsonArray list when name == nameof(Shared.State.WorldMetadata.GeneratedLoot)
                    => list.Select(v => v!.GetValue<string>()).Where(key => !_lootBefore.Contains(key)),
                JsonArray list => list.Where(v => v is JsonObject o ? BelongsTo(o, bodyId) : v is JsonValue t && t.TryGetValue(out string? s) && Named(s))
                    .Select(v => v!.ToJsonString()),
                JsonObject map => map.Where(entry => Named(entry.Key)).OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => entry.Key + "=" + entry.Value?.ToJsonString()),
                _ => null,
            };
            if (mine is not null)
            {
                look["metadata." + name] = string.Join('\n', mine);
            }
        }
    }

    /// <summary>The ground around the landing pads and the buildings, as a player would find it.</summary>
    private static void LookAtBlocks(SortedDictionary<string, string> look, LoadedWorld loaded)
    {
        var world = loaded.World;
        look["ground.facts"] = string.Join(' ', world.Circumference, world.Cratered, world.FrontierOreBoost.ToString("R", CultureInfo.InvariantCulture),
            WorldDump.Text(world.LandingPadFlats), WorldDump.Text(world.SiteFlats));
        var places = loaded.LandingPads.Take(2).Select(pad => new Vector3i(pad.CenterX, pad.CenterY, pad.CenterZ))
            .Concat(loaded.Settlements.Take(2).Select(s => s.Min));
        var text = new StringBuilder();
        foreach (var place in places)
        {
            for (int x = -12; x <= 12; x += 3)
            {
                for (int z = -12; z <= 12; z += 3)
                {
                    for (int y = -4; y <= 12; y++)
                    {
                        text.Append(world.GetBlock(new Vector3i(place.X + x, place.Y + y, place.Z + z)).Value).Append(' ');
                    }
                }
            }
        }

        look["ground.blocks"] = text.ToString();
    }
}

/// <summary>Writes any object of the server as text, down to its last number, so two worlds can be compared without a list of what
/// to look at: a new field of <see cref="LoadedWorld"/> is compared from its first day on.</summary>
internal static class WorldDump
{
    private const int MaxDepth = 12;

    /// <summary>Points in time on the server's clock, and what it numbers through all worlds: a load in steps comes later on it than one
    /// at once.</summary>
    private static readonly HashSet<string> OnTheClock = new(StringComparer.Ordinal)
    {
        nameof(SvGameServer.ServerNpc.BedlessSince), "NextLogicBeat", "NextSensorBeat", "HaltUntil", "TripSince",
        nameof(SvGameServer.ServerNpc.FurnitureGen),
    };

    /// <summary>Types that carry no state of their own here, or whose state is compared in another way.</summary>
    private static bool Skipped(Type type)
        => typeof(Delegate).IsAssignableFrom(type) || type == typeof(ServerWorld) || type == typeof(Random)
           || type == typeof(PlayerSession) || type.Namespace?.StartsWith("System.Threading", StringComparison.Ordinal) == true;

    internal static IEnumerable<MemberInfo> MembersOf(Type type)
    {
        const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        for (var t = type; t is not null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
        {
            foreach (var field in t.GetFields(Own).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                string name = field.Name;
                var property = name.StartsWith('<') ? t.GetProperty(name[1..name.IndexOf('>', StringComparison.Ordinal)], Own) : null;
                yield return property is not null ? property : field;
            }
        }
    }

    internal static object? Read(MemberInfo member, object owner) => member switch
    {
        PropertyInfo p => p.GetValue(owner),
        FieldInfo f => f.GetValue(owner),
        _ => null,
    };

    internal static string Text(object? value)
    {
        var text = new StringBuilder();
        Write(text, value, 0, new HashSet<object>(ReferenceEqualityComparer.Instance));
        return text.ToString();
    }

    private static void Write(StringBuilder text, object? value, int depth, HashSet<object> open)
    {
        if (value is null)
        {
            text.Append('-');
            return;
        }

        var type = value.GetType();
        if (Skipped(type))
        {
            return;
        }

        if (value is string || type.IsPrimitive || type.IsEnum || value is decimal or DateTime or Guid)
        {
            text.Append(value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString()).Append(' ');
            return;
        }

        if (depth > MaxDepth || (!type.IsValueType && !open.Add(value)))
        {
            text.Append('^');
            return;
        }

        if (value is IEnumerable list && value is not ITuple)
        {
            WriteList(text, list, depth, open);
        }
        else
        {
            text.Append('{');
            foreach (var member in MembersOf(type))
            {
                if (OnTheClock.Contains(member.Name))
                {
                    continue;
                }

                // Machines, bandits and animals are numbered through the whole server ("e12"), in the order they appear.
                if (type == typeof(CombatEntity) && member.Name == nameof(CombatEntity.Id))
                {
                    continue;
                }

                text.Append(member.Name).Append('=');
                Write(text, Read(member, value), depth + 1, open);
            }

            text.Append('}');
        }

        open.Remove(value);
    }

    /// <summary>Lists in their order; sets and maps sorted, their order means nothing.</summary>
    private static void WriteList(StringBuilder text, IEnumerable list, int depth, HashSet<object> open)
    {
        var parts = new List<string>();
        foreach (var item in list)
        {
            var part = new StringBuilder();
            Write(part, item, depth + 1, open);
            parts.Add(part.ToString());
        }

        var type = list.GetType();
        if (list is IDictionary || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(HashSet<>)))
        {
            parts.Sort(StringComparer.Ordinal);
        }

        text.Append('[').AppendJoin(',', parts).Append(']');
    }
}
