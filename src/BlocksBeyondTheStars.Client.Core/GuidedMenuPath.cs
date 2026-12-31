// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One thing a running step asks for, with everything on the way to it.</summary>
    internal sealed class PathTargetWork
    {
        /// <summary>The target itself; null for a blueprint (it stands in <see cref="Research"/>) and for something found.</summary>
        public PathCard? Card { get; set; }

        /// <summary>The blueprint the step asks to research; null when it asks for something else.</summary>
        public string? AskedBlueprint { get; set; }

        /// <summary>The missing blueprints, the first one to research first.</summary>
        public List<string> Research { get; } = new List<string>();

        /// <summary>What researching them costs.</summary>
        public List<GuidedPlan> ResearchPlans { get; } = new List<GuidedPlan>();

        /// <summary>What the target itself is made of.</summary>
        public GuidedPlan OwnPlan { get; set; } = GuidedPlan.Empty;

        public IEnumerable<GuidedPlan> Plans => ResearchPlans.Append(OwnPlan);
    }

    /// <summary>
    /// The player's place on the guided path (#4869), read from the server's message, <c>data/guided_path.json</c> and what the
    /// player has: what the running steps ask for, what helps, which themes are open and why the rest comes later. All amounts
    /// come from <see cref="GuidedPathPlanner"/>.
    /// </summary>
    internal sealed class GuidedMenuPath
    {
        private const string ThemePlace = "theme:";

        private readonly PathMenuInput _input;
        private readonly GameContent _content;
        private readonly GuidedPathDefinition _path;
        private readonly int _section;
        private HashSet<string>? _asked;

        public GuidedMenuPath(PathMenuInput input)
        {
            _input = input;
            _content = input.Content;
            _path = input.Content.GuidedPath;

            // A section this client does not know (a newer server) counts as behind the player: no promise is better than a wrong one.
            int at = _path.Sections.FindIndex(s => s.Id == input.State.Section);
            _section = at < 0 ? _path.Sections.Count : at;
            Helpful = Researches(input.State.Helpful);
            Earlier = Researches(input.State.Earlier);
        }

        /// <summary>The blueprints of the section's gear the player can work towards: one that waits for something off the path
        /// (<c>ion_pulse</c> for the crystal workshop) is left out until that is known.</summary>
        public IReadOnlyList<string> Helpful { get; }

        /// <summary>The same for the sections before.</summary>
        public IReadOnlyList<string> Earlier { get; }

        /// <summary>The running steps, each once, the objective line's first.</summary>
        public IEnumerable<NetPathOrder> Orders
            => _input.State.Orders.Where((o, i) => o.StepId.Length == 0 || i == 0 || !_input.State.Orders.Take(i)
                .Any(b => b.PackId == o.PackId && b.ChapterId == o.ChapterId && b.StepId == o.StepId));

        public IEnumerable<GuidedPathTheme> OpenThemes => _path.Themes.Where(IsOpen);

        public bool Knows(string blueprint) => _input.Gate.UnlockedBlueprints.Contains(blueprint);

        /// <summary>Whether a blueprint has its place on the page "My path".</summary>
        public bool OnPath(string blueprint)
        {
            _asked ??= new HashSet<string>(Orders.SelectMany(TargetsOf).SelectMany(t => t.Research), StringComparer.Ordinal);
            return _asked.Contains(blueprint) || Helpful.Contains(blueprint) || Earlier.Contains(blueprint)
                || OpenThemes.Any(t => t.Blueprints.Contains(blueprint));
        }

        // --- what the running steps ask for ---

        public IEnumerable<PathTargetWork> TargetsOf(NetPathOrder order)
        {
            for (int i = 0; i < order.Targets.Length; i++)
            {
                int count = i < order.Counts.Length ? Math.Max(1, order.Counts[i]) : 1;
                yield return WorkFor(order.Targets[i], count);
            }
        }

        private PathTargetWork WorkFor(string word, int count)
        {
            var work = new PathTargetWork();
            AddMissing(GuidedMenu.BlueprintOf(word, _content), work.Research);
            var (kind, key) = PathTargets.Parse(word);
            if (kind == PathTargetKind.Research)
            {
                work.AskedBlueprint = key;
            }
            else
            {
                work.Card = CardOf(kind, key, count);
                work.OwnPlan = kind == PathTargetKind.Item && work.Card is null
                    ? Found(new ItemAmount(key, count))
                    : _content.PathPlanner.ForTarget(word, PiecesOf(kind, key, count), Have);
                foreach (var gear in work.OwnPlan.Parts.Where(p => p.Kind == PathPartKind.Gear && p.Missing > 0))
                {
                    AddMissing(_content.GetRecipe(gear.Key)?.RequiredBlueprint, work.Research);
                }
            }

            work.ResearchPlans.AddRange(work.Research.Select(b => _content.PathPlanner.ForTarget(PathTargets.Research(b), 1, Have)));
            return work;
        }

        /// <summary>A <c>craft:</c> target counts runs of its recipe, the planner counts pieces.</summary>
        private int PiecesOf(PathTargetKind kind, string key, int count)
            => kind == PathTargetKind.Craft && _content.GetRecipe(key) is { Outputs: { Count: > 0 } outputs }
                ? count * Math.Max(1, (outputs.Find(o => o.Item == key) ?? outputs[0]).Count)
                : count;

        private PathCard? CardOf(PathTargetKind kind, string key, int count) => kind switch
        {
            PathTargetKind.Craft when _content.GetRecipe(key) != null => new PathCard(PathCardKind.Recipe, key, count, isTarget: true),
            PathTargetKind.Item when GuidedMenu.MakerOf(key, _content) is { } made => new PathCard(PathCardKind.Recipe, made.Key, count, isTarget: true),
            PathTargetKind.Module when _content.GetShipModule(key) != null => new PathCard(PathCardKind.Module, key, count, isTarget: true),
            PathTargetKind.Ship when _content.GetShip(key) != null => new PathCard(PathCardKind.Ship, key, count, isTarget: true),
            _ => null,
        };

        private GuidedPlan Found(ItemAmount amount) => new GuidedPlan(Array.Empty<PathPart>(), new[]
        {
            new PathPart(amount.Item, amount.Item, string.Empty, amount.Count, Math.Min(amount.Count, Have(amount)), PathPartKind.Material),
        }, Array.Empty<CraftingStation>());

        private int Have(ItemAmount amount) => CraftGate.Owned(amount, _input.Gate);

        /// <summary>Adds a blueprint the player does not know, after the ones it builds on.</summary>
        private void AddMissing(string? blueprint, List<string> into)
        {
            if (blueprint is null || Knows(blueprint) || into.Contains(blueprint) || _content.GetBlueprint(blueprint) is not { } bp || !_input.Shown(bp))
            {
                return;
            }

            bp.Prerequisites.ForEach(p => AddMissing(p, into));
            into.Add(blueprint);
        }

        // --- what helps ---

        private List<string> Researches(string[] words)
        {
            var keys = words.Select(PathTargets.Parse).Where(t => t.Kind == PathTargetKind.Research).Select(t => t.Key).ToList();
            var near = new HashSet<string>(_input.State.Helpful.Concat(_input.State.Earlier).Select(w => PathTargets.Parse(w).Key), StringComparer.Ordinal);
            return keys.Where(k => _content.GetBlueprint(k) is { } bp && bp.Prerequisites.All(p => Knows(p) || near.Contains(p))).ToList();
        }

        private bool IsOpen(GuidedPathTheme theme)
            => Array.IndexOf(_input.State.OpenThemes, theme.Id) >= 0
               || (theme.Opens.StartsWith(GuidedPathTheme.SectionPrefix, StringComparison.Ordinal)
                   ? Reached(theme.Opens.Substring(GuidedPathTheme.SectionPrefix.Length))
                   : Array.IndexOf(_input.State.QuestsThrough, theme.Opens.Substring(theme.Opens.IndexOf(':') + 1)) >= 0);

        private bool Reached(string section) => _path.Sections.FindIndex(s => s.Id == section) <= _section;

        // --- why something is later ---

        /// <summary>For a card on the page "My path" whose blueprint is missing: from how much knowledge on, nothing more.</summary>
        public PathReason JustKnowledge(string blueprint)
            => new PathReason(PathReasonKind.None, 0, string.Empty, KnowledgeFor(blueprint, new HashSet<string>(StringComparer.Ordinal)));

        /// <summary>The group of "Later" a blueprint belongs to: the section, the project or the theme that has it.</summary>
        public (string Id, PathReason Reason) LaterPlace(string blueprint)
        {
            int knowledge = KnowledgeFor(blueprint, new HashSet<string>(StringComparer.Ordinal));
            PathReason Because(PathReasonKind kind, int chapter = 0, string nameKey = "") => new PathReason(kind, chapter, nameKey, knowledge);

            foreach (var section in _path.Sections.Where(s => s.Gifts.Contains(blueprint) || s.Gear.Contains(blueprint)))
            {
                if (!Reached(section.Id))
                {
                    var kind = section.Gifts.Contains(blueprint) ? PathReasonKind.ComesInChapter : PathReasonKind.HelpsFromChapter;
                    return (GuidedPathTheme.SectionPrefix + section.Id, Because(kind, section.Number));
                }

                string? first = _content.GetBlueprint(blueprint)?.Prerequisites.Find(p => !Knows(p));
                return (string.Empty, first is null ? Because(PathReasonKind.None) : Because(PathReasonKind.NeedsFirst, nameKey: "blueprint." + first + ".name"));
            }

            if (_path.Quests.Find(q => q.Blueprints.Contains(blueprint)) is { } quest)
            {
                string title = QuestTitleKey(quest);
                return title.Length == 0 || Array.IndexOf(_input.State.QuestsThrough, quest.Id) >= 0
                    ? (string.Empty, Because(PathReasonKind.None)) // the project is over and did not bring it
                    : (GuidedPathTheme.QuestPrefix + quest.Id, Because(PathReasonKind.ComesWith, nameKey: title));
            }

            return _path.Themes.Find(t => t.Blueprints.Contains(blueprint)) is { } theme
                ? (ThemePlace + theme.Id, Because(PathReasonKind.BelongsTo, nameKey: ThemeNameKey(theme)))
                : (string.Empty, Because(PathReasonKind.None));
        }

        /// <summary>The order of the "Later" groups: the chapters to come, the projects, the themes, and last the rest.</summary>
        public int OrderOfPlace(string place)
        {
            var places = _path.Sections.Select(s => GuidedPathTheme.SectionPrefix + s.Id)
                .Concat(_path.Quests.Select(q => GuidedPathTheme.QuestPrefix + q.Id))
                .Concat(_path.Themes.Select(t => ThemePlace + t.Id)).ToList();
            int at = places.IndexOf(place);
            return at < 0 ? int.MaxValue : at;
        }

        public static string ThemeNameKey(GuidedPathTheme theme) => "path.theme." + theme.Id;

        /// <summary>A project is a chapter of a story pack and bears its title. Without the pack in this client: the name of the
        /// theme that opens with it.</summary>
        private string QuestTitleKey(GuidedPathQuest quest)
        {
            if (_content.TryGetStory(quest.Pack, out var pack) && pack.Chapters.Find(c => c.Id == quest.Chapter) is { TitleKey: { Length: > 0 } title })
            {
                return title;
            }

            return _path.Themes.Find(t => t.Opens == GuidedPathTheme.QuestPrefix + quest.Id) is { } theme ? ThemeNameKey(theme) : string.Empty;
        }

        private int KnowledgeFor(string blueprint, HashSet<string> seen)
            => Knows(blueprint) || !seen.Add(blueprint) || _content.GetBlueprint(blueprint) is not { } bp
                ? 0
                : bp.Prerequisites.Select(p => KnowledgeFor(p, seen)).Append(bp.KnowledgeCost).Max();
    }
}
