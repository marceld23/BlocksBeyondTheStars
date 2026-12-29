// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>#4759: the models of the tools only people carry, from <c>data/people_tools.json</c>.</summary>
public sealed partial class GameContent
{
    private readonly Dictionary<string, PeopleToolDefinition> _peopleTools = new(StringComparer.Ordinal);

    /// <summary>Every people's tool by its key — empty when the file is absent (the client then draws the simple
    /// shapes).</summary>
    public IReadOnlyDictionary<string, PeopleToolDefinition> PeopleTools => _peopleTools;

    /// <summary>The people's tool with this key, or null.</summary>
    public PeopleToolDefinition? GetPeopleTool(string? key)
        => key != null && _peopleTools.TryGetValue(key, out var tool) ? tool : null;

    /// <summary>Installs the people's tools (called by the content loader). They are looks only, so a broken entry is
    /// reported and dropped, never a failed load: its tool keeps the simple shape.</summary>
    public void SetPeopleTools(IEnumerable<PeopleToolDefinition>? tools, Action<string>? warn = null)
    {
        _peopleTools.Clear();
        foreach (var tool in tools ?? Enumerable.Empty<PeopleToolDefinition>())
        {
            string? problem = tool is null ? "an empty entry"
                : string.IsNullOrEmpty(tool.Key) ? "an entry without a key"
                : _peopleTools.ContainsKey(tool.Key) ? $"'{tool.Key}' is defined twice"
                : tool.HeldModel is not { Count: > 0 and <= HeldModelPart.MaxParts } ? $"'{tool.Key}' needs 1 to {HeldModelPart.MaxParts} parts"
                : tool.HeldModel.Exists(p => p is null || !p.IsValid()) ? $"'{tool.Key}' has a part that cannot be drawn"
                : null;
            if (problem != null)
            {
                warn?.Invoke($"people_tools.json: {problem}; dropped.");
                continue;
            }

            _peopleTools[tool!.Key] = tool;
        }
    }
}
