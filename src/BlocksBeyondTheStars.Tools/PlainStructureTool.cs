// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BlocksBeyondTheStars.Client.Feedback;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Tools;

/// <summary>
/// The look check for a building somebody exported or submitted (#4820): <c>plain-structure &lt;bundle dir&gt; [--data dir]
/// [--based-on key] [--out file.json]</c>. A template holds the plain plan and new worlds lay their look over it, so a copy of the
/// finished building must not be merged as it is. Prints one JSON line for <c>tools/structure_plan.py</c>: <c>state</c> (<c>none</c>,
/// <c>worn</c>: the look of a shipped template is in it, <c>unclear</c>: only a part of it), the template, the counts and
/// <c>identicalTo</c> (the shipped template that is left without the look). <c>--out</c> writes the plain building when the state is
/// <c>worn</c>: the bundle's layout.json, landmark.json or civilization.json without the look.
/// </summary>
internal static class PlainStructureTool
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Bundle(string Dir, string File, StructureTemplate Build, string BasedOn, IReadOnlyList<StructureTemplate> Pool, bool Station);

    public static int Run(string[] args)
    {
        if (args.Length < 2)
        {
            throw new ArgumentException("Usage: plain-structure <bundle dir> [--data dir] [--based-on key] [--out file.json]", nameof(args));
        }

        var content = ContentLoader.LoadFromDirectory(Option(args, "--data", "data"));
        var bundle = Read(args[1], Option(args, "--based-on", string.Empty), content);
        var build = WornLook.AllCells(bundle.Build);
        var finding = WornLook.Find(build, bundle.BasedOn, bundle.Pool, bundle.Station, content);
        bool worn = finding is { IsWorn: true };
        var plain = worn ? finding!.Plain : build;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            State = finding is null ? "none" : worn ? "worn" : "unclear",
            Template = finding?.Key ?? string.Empty,
            LookCells = finding?.LookCells ?? 0,
            Found = finding?.Found ?? 0,
            OwnChanges = finding?.OwnChanges ?? 0,
            IdenticalTo = Shipped(plain, bundle.Pool),
        }, WriteOptions));

        if (worn && Option(args, "--out", string.Empty) is { Length: > 0 } outFile)
        {
            Write(bundle, plain, outFile);
        }

        return 0;
    }

    private static string Option(string[] args, string name, string fallback)
    {
        int at = Array.IndexOf(args, name);
        return at > 0 && at + 1 < args.Length ? args[at + 1] : fallback;
    }

    private static Bundle Read(string dir, string basedOn, GameContent content)
    {
        string At(string file) => Path.Combine(dir, file);
        StructureTemplate Template(string file) => JsonSerializer.Deserialize<StructureTemplate>(File.ReadAllText(At(file)), ContentLoader.JsonOptions)
            ?? throw new ArgumentException($"'{At(file)}' holds no template.", nameof(dir));

        foreach (string file in new[] { "landmark.json", "civilization.json" })
        {
            if (File.Exists(At(file)))
            {
                var t = Template(file);
                return new Bundle(dir, file, t, Base(basedOn, t.Key), file == "landmark.json" ? content.Landmarks : content.CivilizationTemplates, Station: false);
            }
        }

        if (!File.Exists(At("structure.json")) || !File.Exists(At("layout.json")))
        {
            throw new ArgumentException($"no structure.json with layout.json, landmark.json or civilization.json in '{dir}'.", nameof(dir));
        }

        var meta = JsonNode.Parse(File.ReadAllText(At("structure.json")));
        string named = meta?["basedOn"]?.GetValue<string>() ?? string.Empty;
        string key = meta?["key"]?.GetValue<string>() ?? string.Empty;
        bool station = meta?["kind"]?.GetValue<string>() == "station";
        return new Bundle(dir, "layout.json", Template("layout.json"), Base(basedOn.Length > 0 ? basedOn : named, key),
            station ? content.StationTemplates : content.SettlementTemplates, station);
    }

    /// <summary>The shipped template a build started from: the one it names, else its key without the <c>_2</c> the editor gives a copy.</summary>
    private static string Base(string basedOn, string key)
        => basedOn.Length > 0 ? basedOn : key.EndsWith("_2", StringComparison.Ordinal) ? key[..^2] : key;

    /// <summary>The first shipped template (in key order) that holds exactly these cells; empty when there is none.</summary>
    private static string Shipped(List<TemplateCell> cells, IReadOnlyList<StructureTemplate> pool)
    {
        var mine = ShippedTemplateMatch.Of(new StructureTemplate { Cells = cells });
        foreach (var t in pool.Where(t => !t.IsSource && TemplateBody.CellCount(t) >= mine.Count).OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            if (CreationCell.SameBuild(mine, ShippedTemplateMatch.Of(new StructureTemplate { Cells = WornLook.AllCells(t) })))
            {
                return t.Key;
            }
        }

        return string.Empty;
    }

    private static void Write(Bundle bundle, List<TemplateCell> plain, string path)
    {
        if (bundle.File == "layout.json")
        {
            var layout = new { Width = plain.Max(c => c.X) + 1, Height = plain.Max(c => c.Y) + 1, Length = plain.Max(c => c.Z) + 1, Cells = plain };
            File.WriteAllText(path, JsonSerializer.Serialize(layout, WriteOptions) + "\n");
            return;
        }

        var t = new StructureTemplate { Width = bundle.Build.Width, Height = bundle.Build.Height, Length = bundle.Build.Length };
        t.Cells.AddRange(plain);
        TemplateBody.Compact(t);

        // Only the body is new; every other field of the file stays as its author saved it.
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(bundle.Dir, bundle.File)))!.AsObject();
        file["palette"] = JsonSerializer.SerializeToNode(t.Palette, WriteOptions);
        file["rows"] = JsonSerializer.SerializeToNode(t.Rows, WriteOptions);
        file["cells"] = JsonSerializer.SerializeToNode(t.Cells, WriteOptions);
        File.WriteAllText(path, file.ToJsonString(WriteOptions) + "\n");
    }
}
