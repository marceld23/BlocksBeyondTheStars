// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// What the Guardian scanner (ship scanner tier 4, #4437) counts on a planet: <c>data/scan_structures.json</c>. The scan reads
/// the placement records the world pinned when somebody first stood on it (<see cref="WorldMetadata.Placements"/>) — it never
/// loads a world — and shows one row per <see cref="Shown"/> kind with the number of instances that stand there. The kinds the
/// player is meant to find stay out (<see cref="Hidden"/>), and so does any kind the file does not name: a new kind is hidden
/// until somebody decides it here.
/// <para>An entry ending in <c>:</c> matches every record kind with that prefix (<c>civ:&lt;key&gt;</c> …) and reads as the
/// prefix without the colon. Two kinds come from the settlement record: <see cref="CityKind"/> (its template starts with
/// <c>city:</c>) and <c>ruin</c> (pinned as ruined).</para>
/// </summary>
public sealed class StructureScanRules
{
    /// <summary>The scanner strength from which a planet scan counts the structures and the landing chooser marks the
    /// settlements — the Guardian scanner's.</summary>
    public const int Tier = 4;

    /// <summary>The kind a settlement record reads as when it is a composed city (its template starts with <c>city:</c>).</summary>
    public const string CityKind = "city";

    private const string SettlementKind = "settlement";
    private const string RuinKind = "ruin";
    private const string CityTemplatePrefix = "city:";

    /// <summary>Rules that show nothing (no file).</summary>
    public static StructureScanRules Empty { get; } = new(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

    public StructureScanRules(IEnumerable<string> shown, IEnumerable<string> hidden, IEnumerable<string> landingMap)
    {
        Shown = shown.Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.Ordinal).ToArray();
        Hidden = hidden.Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.Ordinal).ToArray();
        LandingMap = landingMap.Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>The kinds the scan lists, in display order (an entry ending in <c>:</c> is a prefix).</summary>
    public IReadOnlyList<string> Shown { get; }

    /// <summary>The kinds decided to stay out of the scan.</summary>
    public IReadOnlyList<string> Hidden { get; }

    /// <summary>The shown kinds (as <see cref="DisplayKind"/> words them) the landing chooser marks by name.</summary>
    public IReadOnlyList<string> LandingMap { get; }

    /// <summary>An entry as the scan words it: the prefix without its colon.</summary>
    public static string DisplayKind(string entry) => entry.EndsWith(":", StringComparison.Ordinal) ? entry.Substring(0, entry.Length - 1) : entry;

    /// <summary>The first entry of <paramref name="entries"/> that matches <paramref name="kind"/>, or null.</summary>
    private static string? Match(IReadOnlyList<string> entries, string kind)
    {
        foreach (string e in entries)
        {
            bool prefix = e.EndsWith(":", StringComparison.Ordinal);
            if (prefix ? kind.StartsWith(e, StringComparison.Ordinal) && kind.Length > e.Length : kind == e)
            {
                return e;
            }
        }

        return null;
    }

    /// <summary>Whether the file decides <paramref name="kind"/> (shown or hidden) — the test that keeps a new kind from
    /// slipping through undecided.</summary>
    public bool IsDecided(string kind) => Match(Shown, kind) is not null || Match(Hidden, kind) is not null;

    /// <summary>The kind a record reads as for the scan: the city and the ruined settlement first, then the record's own.</summary>
    private static string ScanKind(StructurePlacementRecord rec)
        => rec.Kind != SettlementKind ? rec.Kind
            : rec.Template.StartsWith(CityTemplatePrefix, StringComparison.Ordinal) ? CityKind
            : rec.Ruined == true ? RuinKind
            : SettlementKind;

    /// <summary>The display kind a placed record counts as, or null when it is not placed or its kind is not shown (hidden
    /// or undecided).</summary>
    public string? ShownKind(StructurePlacementRecord rec)
        => rec.Placed && Match(Shown, ScanKind(rec)) is { } entry && Match(Hidden, ScanKind(rec)) is null ? DisplayKind(entry) : null;

    /// <summary>Whether the landing chooser marks a shown display kind.</summary>
    public bool OnLandingMap(string displayKind) => LandingMap.Contains(displayKind, StringComparer.Ordinal);

    /// <summary>Whether anybody has been on <paramref name="location"/>: the first load of a body pins its structures (the
    /// counts and the placement records, a "none here" as well), so a body without either has never been loaded.</summary>
    public static bool Visited(WorldMetadata meta, string location)
    {
        string prefix = location + "|";
        return meta.StructureCounts.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal))
               || meta.Placements.Exists(r => r.LocationId == location);
    }

    /// <summary>The shown kinds that stand on <paramref name="location"/> with their numbers, in <see cref="Shown"/> order;
    /// kinds with none are left out.</summary>
    public List<(string Kind, int Count)> Count(IEnumerable<StructurePlacementRecord> records, string location)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var rec in records)
        {
            if (rec.LocationId == location && ShownKind(rec) is { } kind)
            {
                counts[kind] = counts.TryGetValue(kind, out int n) ? n + 1 : 1;
            }
        }

        var rows = new List<(string Kind, int Count)>();
        foreach (string entry in Shown)
        {
            string kind = DisplayKind(entry);
            if (counts.TryGetValue(kind, out int n) && !rows.Exists(r => r.Kind == kind))
            {
                rows.Add((kind, n));
            }
        }

        return rows;
    }

    // ---------------------------------------------------------------- loading

    private sealed class FileShape
    {
        public List<string>? Shown { get; set; }
        public List<string>? Hidden { get; set; }
        public List<string>? LandingMap { get; set; }
    }

    /// <summary>The rules of a file — <see cref="Empty"/> (nothing shown) when it does not exist or cannot be read (reported).</summary>
    public static StructureScanRules Load(string path, Action<string>? warn = null)
    {
        if (!File.Exists(path))
        {
            return Empty;
        }

        try
        {
            return Parse(File.ReadAllText(path), warn);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warn?.Invoke($"scan_structures.json could not be read ({e.Message}) — the Guardian scanner counts no structures.");
            return Empty;
        }
    }

    /// <summary>The rules a JSON text describes; a kind both shown and hidden is reported and stays hidden.</summary>
    public static StructureScanRules Parse(string json, Action<string>? warn = null)
    {
        FileShape? shape;
        try
        {
            shape = JsonSerializer.Deserialize<FileShape>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
        }
        catch (JsonException e)
        {
            warn?.Invoke($"scan_structures.json is not valid ({e.Message}) — the Guardian scanner counts no structures.");
            return Empty;
        }

        if (shape is null)
        {
            return Empty;
        }

        var rules = new StructureScanRules(shape.Shown ?? new List<string>(), shape.Hidden ?? new List<string>(),
            shape.LandingMap ?? new List<string>());
        foreach (string both in rules.Shown.Intersect(rules.Hidden, StringComparer.Ordinal))
        {
            warn?.Invoke($"scan_structures.json: '{both}' is both shown and hidden — it stays hidden.");
        }

        return rules;
    }
}
