// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>#4867: the guided path of <c>data/guided_path.json</c> and the planner that lists the parts of a target.</summary>
public sealed partial class GameContent
{
    private GuidedPathPlanner? _pathPlanner;

    /// <summary>The guided path; without the file it has no sections, and then nobody can be guided.</summary>
    public GuidedPathDefinition GuidedPath { get; private set; } = new();

    /// <summary>Lists what a target is made of. Built on first use, then kept.</summary>
    public GuidedPathPlanner PathPlanner => _pathPlanner ??= new GuidedPathPlanner(this);

    /// <summary>Installs the path file (called by the content loader); null means no path. Null lists of a hand-edited file
    /// become empty ones; everything else is checked by <see cref="Validate"/>.</summary>
    public void SetGuidedPath(GuidedPathDefinition? path)
    {
        path ??= new GuidedPathDefinition();
        path.Sections = NotNull(path.Sections);
        path.Quests = NotNull(path.Quests);
        path.Themes = NotNull(path.Themes);
        path.Secret = NotNull(path.Secret);
        path.HoldHints ??= new Dictionary<string, string>();
        path.HoldCourses ??= new Dictionary<string, string>();
        foreach (var s in path.Sections)
        {
            s.Chapters = NotNull(s.Chapters);
            s.Gear = NotNull(s.Gear);
            s.Gifts = NotNull(s.Gifts);
            s.Reward = NotNull(s.Reward);
        }

        foreach (var q in path.Quests)
        {
            q.Blueprints = NotNull(q.Blueprints);
            q.StartGifts = NotNull(q.StartGifts);
            q.Orders = NotNull(q.Orders);
            foreach (var o in q.Orders)
            {
                o.Build = NotNull(o.Build);
            }
        }

        foreach (var t in path.Themes)
        {
            t.Blueprints = NotNull(t.Blueprints);
        }

        GuidedPath = path;

        static List<T> NotNull<T>(List<T>? list)
            where T : class => list is null ? new List<T>() : list.Where(x => x is not null).ToList();
    }

    /// <summary>Only real blueprints, items, sections and quests, and no blueprint in two places. That EVERY blueprint has a
    /// place is a test of the shipped data, not a rule: a reduced content must still load.</summary>
    private void ValidateGuidedPath(List<string> problems) => new GuidedPathCheck(this, problems).Run();

    /// <summary>One check of the path file: remembers which blueprints have their place already.</summary>
    private sealed class GuidedPathCheck
    {
        private readonly GameContent _content;
        private readonly List<string> _problems;
        private readonly HashSet<string> _placed = new(StringComparer.Ordinal);
        private readonly HashSet<string> _sections;
        private readonly HashSet<string> _quests;

        public GuidedPathCheck(GameContent content, List<string> problems)
        {
            _content = content;
            _problems = problems;
            _sections = new HashSet<string>(content.GuidedPath.Sections.Select(s => s.Id), StringComparer.Ordinal);
            _quests = new HashSet<string>(content.GuidedPath.Quests.Select(q => q.Id), StringComparer.Ordinal);
        }

        public void Run()
        {
            var path = _content.GuidedPath;
            path.Sections.ForEach(Section);
            path.Quests.ForEach(Quest);
            path.Themes.ForEach(Theme);
            Place("secret", path.Secret);
            foreach (var hold in path.HoldHints.Concat(path.HoldCourses))
            {
                Reached($"hold '{hold.Key}'", hold.Value);
            }
        }

        private void Section(GuidedPathSection s)
        {
            Place($"section '{s.Id}'", s.Gear.Concat(s.Gifts));
            foreach (var r in s.Reward.Where(r => _content.GetItem(r.Item) is null || r.Count < 1))
            {
                Problem($"section '{s.Id}'", $"bad reward '{r.Item}' x {r.Count}.");
            }
        }

        private void Quest(GuidedPathQuest q)
        {
            string where = $"quest '{q.Id}'";
            Place(where, q.Blueprints);
            q.StartGifts.Concat(q.Orders.Select(o => o.Gives)).ToList().ForEach(k => Known(where, k));
            q.Orders.SelectMany(o => o.Build).Where(k => _content.GetRecipe(k) is null).ToList()
                .ForEach(k => Problem(where, $"unknown recipe '{k}'."));
            Reached(where, q.From);
        }

        private void Theme(GuidedPathTheme t)
        {
            Place($"theme '{t.Id}'", t.Blueprints);
            bool ok = t.Opens.StartsWith(GuidedPathTheme.SectionPrefix, StringComparison.Ordinal)
                ? _sections.Contains(t.Opens.Substring(GuidedPathTheme.SectionPrefix.Length))
                : t.Opens.StartsWith(GuidedPathTheme.QuestPrefix, StringComparison.Ordinal)
                    && _quests.Contains(t.Opens.Substring(GuidedPathTheme.QuestPrefix.Length));
            if (!ok)
            {
                Problem($"theme '{t.Id}'", $"cannot open with '{t.Opens}'.");
            }
        }

        private void Place(string where, IEnumerable<string> keys)
        {
            foreach (string key in keys)
            {
                Known(where, key);
                if (!_placed.Add(key))
                {
                    Problem(where, $"blueprint '{key}' already has a place.");
                }
            }
        }

        private void Known(string where, string key)
        {
            if (_content.GetBlueprint(key) is null)
            {
                Problem(where, $"unknown blueprint '{key}'.");
            }
        }

        private void Reached(string where, string id)
        {
            if (!_sections.Contains(id) && !_quests.Contains(id))
            {
                Problem(where, $"'{id}' is neither a section nor a quest.");
            }
        }

        private void Problem(string where, string what) => _problems.Add($"Guided path, {where}: {what}");
    }
}
