// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The "Weltoptionen" overlay of the world picker: quick presets (Friedlich/Standard/Feindselig)
    /// over discrete sliders for creatures, enemies, flora, ore, structures, universe size, exotic
    /// worlds and the survival rules — plus an advanced page with a per-planet-type frequency list and the
    /// Stories page (#2472: main story, story pace, tutorial rule).
    /// Pure UI: it edits a <see cref="WorldCreationOptions"/>; the picker turns that into server CLI
    /// overrides at launch, and the server bakes them into the new save.
    /// </summary>
    public static class UiWorldOptions
    {
        /// <summary>View-local y of the shared footer button row (= panel y 842; the views sit at panel
        /// y 64). Every page places its bottom controls on this line so nothing overlaps or misaligns.</summary>
        private const float FooterY = 778f;

        /// <summary>The advanced page's scrolling planet-type list: view-local top and height of its viewport
        /// (from under the page note to 16 px above the footer) and the fixed row pitch inside it. The list
        /// scrolls instead of squeezing its rows (#1811: 37 types at a 40 px floor ran 68 px under the
        /// footer buttons); WorldOptionsLayoutTests holds these sums.</summary>
        private const float AdvancedListY = 86f;
        private const float AdvancedListH = 676f;
        private const float AdvancedRowPitch = 56f;

        /// <summary>The planet-type rows (#2970): slider row, share column and "Only this" button, two columns — the second
        /// column's button must end inside the 1580 px viewport (WorldOptionsLayoutTests).</summary>
        private const float AdvancedSliderW = 600f;
        private const float AdvancedShareW = 55f;
        private const float AdvancedOnlyW = 100f;
        private const float AdvancedSecondColumnX = 805f;

        /// <summary>The Stories page (#2472): column headers, the first choice row, the main-story choice rows (height and
        /// pitch; at most <see cref="WorldStoryOptions.MaxChoices"/>), the chosen story's description box under them, and the
        /// tutorial rule's rows (they start <see cref="StoriesTutorialOffset"/> under the list top, below the tutorial's own
        /// description). WorldOptionsLayoutTests holds these sums against the footer.</summary>
        private const float StoriesHeaderY = 96f;
        private const float StoriesListY = 130f;
        private const float StoriesChoiceH = 40f;
        private const float StoriesChoicePitch = 48f;
        private const float StoriesDescriptionH = 60f;
        private const float StoriesTutorialOffset = 46f;
        private const float StoriesTutorialH = 66f;
        private const float StoriesTutorialPitch = 74f;

        /// <summary>#3347: the side stories' switches under the tutorial rule — the gap above their header, the header's height,
        /// a switch row and its pitch (at most <see cref="WorldStoryOptions.MaxSideStories"/> rows).</summary>
        private const float StoriesSideOffset = 14f;
        private const float StoriesSideHeaderH = 30f;
        private const float StoriesSideH = 40f;
        private const float StoriesSidePitch = 46f;

        /// <summary>Builds the (initially hidden) overlay; returns its root for the caller to toggle.</summary>
        public static GameObject Build(AppShell shell, Transform root, WorldCreationOptions opt)
        {
            // Shared menu-modal chrome (#588): raising the tint alpha here used to be the "fix", but the panel
            // sprite bakes alpha 0.82, so it rendered 0.795 and the animated menu kept shimmering through.
            var (overlay, panel) = UiKit.AddModalOverlay(root, 160f, 90f, 1600f, 900f);
            UiKit.AddText(panel, 30f, 20f, 800f, 34f, shell.L("ui.worldopt.title"), 26, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);

            // Stacked views inside the panel: the main sliders, the advanced per-type list, the
            // authored-structure (template) controls and the Stories page (#2472). Each view owns a shared footer row (FooterY):
            // page-navigation on the left, ONE "leave this page" action bottom-right (Done on main,
            // Back on sub-pages) — so only a single page's controls are ever visible at once.
            var main = UiKit.AddPanel(panel, 0f, 64f, 1600f, 826f, new Color(0f, 0f, 0f, 0f)).gameObject;
            var advanced = UiKit.AddPanel(panel, 0f, 64f, 1600f, 826f, new Color(0f, 0f, 0f, 0f)).gameObject;
            var structures = UiKit.AddPanel(panel, 0f, 64f, 1600f, 826f, new Color(0f, 0f, 0f, 0f)).gameObject;
            var stories = UiKit.AddPanel(panel, 0f, 64f, 1600f, 826f, new Color(0f, 0f, 0f, 0f)).gameObject; // #2472
            advanced.SetActive(false);
            structures.SetActive(false);
            stories.SetActive(false);

            // The content's structure-template packs feed the pack picker; the option model translates the
            // disabled set into the enabled list the server wants at launch.
            opt.KnownPacks.Clear();
            if (shell.Content?.StructurePacks != null)
            {
                opt.KnownPacks.AddRange(shell.Content.StructurePacks);
            }

            var rebuilders = new List<System.Action>(); // slider refreshers, run after a preset is applied

            // ── Presets ─────────────────────────────────────────────────────────────────────
            void Preset(float x, string label, System.Func<WorldCreationOptions> make)
                => UiKit.AddButton(main.transform, x, 8f, 300f, 44f, label, () =>
                {
                    opt.CopyFrom(make());
                    foreach (var r in rebuilders)
                    {
                        r();
                    }
                });

            UiKit.AddText(main.transform, 30f, 16f, 200f, 28f, shell.L("ui.worldopt.preset"), 17, UiKit.TextCol, TextAnchor.MiddleLeft);
            Preset(240f, shell.L("ui.worldopt.preset_peaceful"), WorldCreationOptions.Peaceful);
            Preset(560f, shell.L("ui.worldopt.preset_standard"), WorldCreationOptions.Standard);
            Preset(880f, shell.L("ui.worldopt.preset_hostile"), WorldCreationOptions.Hostile);

            // ── Slider rows (two columns) ──────────────────────────────────────────────────
            string[] L5(string prefix) => Enumerable.Range(0, 5).Select(i => shell.L($"{prefix}.{i}")).ToArray();
            string[] L4(string prefix) => Enumerable.Range(0, 4).Select(i => shell.L($"{prefix}.{i}")).ToArray();
            var activitySteps = L5("ui.worldopt.aa");
            var freqSteps = L5("ui.worldopt.fr");

            float lx = 30f, rx = 820f;
            float ly = 78f, ry = 78f;

            // Row pitch. The hard constraint is `78 + headers + rows*RowH <= FooterY` — a column that
            // grows past that line does not scroll or clip, it slides UNDER the footer buttons, which
            // then swallow its clicks (#983: the 11th left row, "keep ship", was unreachable at 62).
            // 54 leaves both columns 22 px of air or more now that the right one has twelve rows (#4848).
            // WorldOptionsLayoutTests holds the sums, so the next added row fails in CI, not on screen.
            const float RowH = 54f;

            void Row(bool leftCol, string label, string[] steps, System.Func<int> get, System.Action<int> set)
            {
                float x = leftCol ? lx : rx;
                float y = leftCol ? ly : ry;
                AddSliderRow(main.transform, x, y, 740f, label, steps, get, set, rebuilders);
                if (leftCol) { ly += RowH; } else { ry += RowH; }
            }

            // A row that opens a sub-page instead of holding a slider (#2472): the label left, a summary of the sub-page's
            // choices right (refreshed with the sliders). Same height and pitch as a slider row — WorldOptionsLayoutTests
            // counts these calls as rows too.
            void LinkRow(bool leftCol, string label, System.Func<string> summary, System.Action open)
            {
                float x = leftCol ? lx : rx;
                float y = leftCol ? ly : ry;
                AddLinkRow(main.transform, x, y, 740f, label, summary, open, rebuilders);
                if (leftCol) { ly += RowH; } else { ry += RowH; }
            }

            // A row with a text box instead of a slider (#4082: the seed): the label where a slider row has its label, the box
            // over the slider and its value. Same height and pitch — WorldOptionsLayoutTests counts these calls as rows too.
            // Presets leave it alone (no rebuilder): they are about difficulty, not about which world is generated.
            void InputRow(bool leftCol, string label, string placeholder, int maxLength, System.Func<string> get, System.Action<string> set)
            {
                float x = leftCol ? lx : rx;
                float y = leftCol ? ly : ry;
                UiKit.AddText(main.transform, x, y, 280f, 40f, label, 16, UiKit.TextCol, TextAnchor.MiddleLeft);
                UiKit.AddInput(main.transform, x + 290f, y, 740f - 290f, 40f, get(), v => set(v),
                    placeholder: placeholder, maxLength: maxLength, fontSize: 16);
                if (leftCol) { ly += RowH; } else { ry += RowH; }
            }

            // Left column: the living world + threats.
            UiKit.AddText(main.transform, lx, ly, 700f, 24f, shell.L("ui.worldopt.col_life"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            ly += 34f;
            Row(true, shell.L("ui.worldopt.creatures"), activitySteps, () => opt.Creatures, v => opt.Creatures = v);
            Row(true, shell.L("ui.worldopt.planet_enemies"), activitySteps, () => opt.PlanetEnemies, v => opt.PlanetEnemies = v);
            Row(true, shell.L("ui.worldopt.space_npcs"), activitySteps, () => opt.SpaceNpcs, v => opt.SpaceNpcs = v);
            Row(true, shell.L("ui.worldopt.ufos"), activitySteps, () => opt.Ufos, v => opt.Ufos = v);
            Row(true, shell.L("ui.worldopt.bandits"), activitySteps, () => opt.Bandits, v => opt.Bandits = v);
            ly += 10f;
            UiKit.AddText(main.transform, lx, ly, 700f, 24f, shell.L("ui.worldopt.col_survival"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            ly += 34f;
            Row(true, shell.L("ui.worldopt.oxygen"), L4("ui.worldopt.o2"), () => opt.Oxygen, v => opt.Oxygen = v);
            Row(true, shell.L("ui.worldopt.hunger"), L4("ui.worldopt.hg"), () => opt.Hunger, v => opt.Hunger = v);
            Row(true, shell.L("ui.worldopt.hazards"), L4("ui.worldopt.hz"), () => opt.Hazards, v => opt.Hazards = v);
            Row(true, shell.L("ui.worldopt.death"), L4("ui.worldopt.dp"), () => opt.DeathPenalty, v => opt.DeathPenalty = v);
            var onOff = new[] { shell.L("ui.toggle.off"), shell.L("ui.toggle.on") };
            Row(true, shell.L("ui.worldopt.space_combat"), onOff, () => opt.SpaceCombat ? 1 : 0, v => opt.SpaceCombat = v == 1);
            Row(true, shell.L("ui.worldopt.keep_ship"), onOff, () => opt.KeepShip ? 1 : 0, v => opt.KeepShip = v == 1);
            // Auto-aim (#693) intentionally has NO creation row: the page is a fixed grid and both columns
            // are close to the footer line (see RowH). New worlds start with the server default (ON); the
            // world admin flips it live in the in-game world-rules panel, and scripts can pass
            // --auto-aim false at launch.

            // Right column: the generated world.
            UiKit.AddText(main.transform, rx, ry, 700f, 24f, shell.L("ui.worldopt.col_world"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            ry += 34f;
            Row(false, shell.L("ui.worldopt.flora"), freqSteps, () => opt.Flora, v => opt.Flora = v);
            Row(false, shell.L("ui.worldopt.ore"), freqSteps, () => opt.Ore, v => opt.Ore = v);
            Row(false, shell.L("ui.worldopt.settlements"), freqSteps, () => opt.Settlements, v => opt.Settlements = v);
            Row(false, shell.L("ui.worldopt.wrecks"), freqSteps, () => opt.Wrecks, v => opt.Wrecks = v);
            Row(false, shell.L("ui.worldopt.vaults"), freqSteps, () => opt.Vaults, v => opt.Vaults = v);
            Row(false, shell.L("ui.worldopt.stations"), freqSteps, () => opt.Stations, v => opt.Stations = v);
            Row(false, shell.L("ui.worldopt.wormholes"), freqSteps, () => opt.Wormholes, v => opt.Wormholes = v); // #2242
            Row(false, shell.L("ui.worldopt.exotic"), freqSteps, () => opt.Exotic, v => opt.Exotic = v);
            // Four steps since #3997 (24 / 36 / 48 / 64 systems, WorldCreationOptions.UniverseSystems): the whole galaxy
            // exists from the start and every player charts it; the old fifth step "Growing" (#1123) is gone.
            Row(false, shell.L("ui.worldopt.universe"), L4("ui.worldopt.size"), () => opt.UniverseSize, v => opt.UniverseSize = v);
            // #4078/#4082: the world's seed, optional — empty rolls a random world, a number or a word always makes the same
            // world (with the same options and terrain generation); the new-world form resolves it (WorldSeedInput). Here, on
            // the main page, because nobody looked for it at the bottom of "Hand-designed structures…".
            InputRow(false, shell.L("ui.worldopt.seed"), shell.L("ui.worldopt.seed_placeholder"), WorldSeedInput.MaxLength,
                () => opt.SeedText, v => opt.SeedText = v);

            // Stories (#2472, was the "Story" header + the storyline and pace sliders): ONE row "Stories: VEGA · Tutorial
            // Auto ›" that opens the Stories page — main story, pace and the tutorial's world rule. The page is a sub-page
            // because its choices never fitted this column; WorldOptionsLayoutTests holds the sums.
            ry += 10f;
            Row(false, shell.L("ui.worldopt.night"), L5("ui.worldopt.night"), () => opt.NightSkip, v => opt.NightSkip = v); // #4848
            System.Action refreshStories = null;
            LinkRow(false, shell.L("ui.worldopt.stories"),
                () => opt.Stories.Summary(shell.Content?.Stories, shell.L, key => HasText(shell, key)),
                () =>
                {
                    main.SetActive(false);
                    stories.SetActive(true);
                    refreshStories?.Invoke(); // a preset may have replaced the choices since the page was built
                });

            // ── Footer (main page): page navigation left, Done right ───────────────────────
            UiKit.AddButton(main.transform, 30f, FooterY, 560f, 48f, shell.L("ui.worldopt.structures_btn"), () =>
            {
                main.SetActive(false);
                structures.SetActive(true);
            });
            System.Action refreshAdvanced = null;
            UiKit.AddButton(main.transform, 620f, FooterY, 560f, 48f, shell.L("ui.worldopt.advanced"), () =>
            {
                main.SetActive(false);
                advanced.SetActive(true);
                refreshAdvanced?.Invoke(); // a preset may have replaced the per-type map since the page was built
            });
            UiKit.AddButton(main.transform, 1290f, FooterY, 280f, 48f, shell.L("ui.worldopt.done"), () => overlay.SetActive(false), "btn_continue");

            // ── Advanced: per-planet-type frequencies ──────────────────────────────────────
            System.Action backFromAdvanced = () =>
            {
                advanced.SetActive(false);
                main.SetActive(true);
            };
            refreshAdvanced = BuildAdvanced(shell, advanced.transform, opt, freqSteps, backFromAdvanced);

            // ── Authored structures: template-use sliders + pack picker ─────────────────────
            System.Action backFromStructures = () =>
            {
                structures.SetActive(false);
                main.SetActive(true);
            };
            BuildStructures(shell, structures.transform, opt, freqSteps, backFromStructures);

            // ── Stories: main story, pace, tutorial rule (#2472) ────────────────────────────
            System.Action backFromStories = () =>
            {
                stories.SetActive(false);
                main.SetActive(true);
                foreach (var r in rebuilders)
                {
                    r(); // the main page's Stories summary row follows the page's choices
                }
            };
            refreshStories = BuildStories(shell, stories.transform, opt, backFromStories);
            rebuilders.Add(refreshStories); // a preset resets the stories too

            // Esc / pad B (Back): a sub-page returns to the main page the way its own Back button does.
            overlay.AddComponent<OptionPages>().Pages = new[]
            {
                (advanced, backFromAdvanced), (structures, backFromStructures), (stories, backFromStories),
            };
            overlay.SetActive(false);
            return overlay;
        }

        /// <summary>
        /// Esc / pad B on the open overlay ("My worlds", <c>UiSaveSelect.CloseTopLayer</c>): an open sub-page goes back to
        /// the main page exactly as its Back button does; the main page closes the overlay as Done does.
        /// </summary>
        public static void Back(GameObject overlay)
        {
            if (overlay == null)
            {
                return;
            }

            var pages = overlay.GetComponent<OptionPages>();
            if (pages != null)
            {
                foreach (var (page, back) in pages.Pages)
                {
                    if (page != null && page.activeSelf)
                    {
                        back();
                        return;
                    }
                }
            }

            overlay.SetActive(false);
        }

        /// <summary>The overlay's sub-pages and the Back action of each (<see cref="Back"/>).</summary>
        private sealed class OptionPages : MonoBehaviour
        {
            public (GameObject Page, System.Action Back)[] Pages = System.Array.Empty<(GameObject, System.Action)>();
        }

        /// <summary>Whether this client has a text for <paramref name="key"/> (a pack may name keys an older locale table lacks).</summary>
        private static bool HasText(AppShell shell, string key)
            => shell.Localizer != null && !string.IsNullOrEmpty(key) && shell.Localizer.Has(key);

        /// <summary>The Stories page (#2472, synthesis §5.8): the world's main story (every installed world story, then "None
        /// (sandbox)") with the chosen one's description and its pace, and the tutorial's world rule (Auto / Short courses
        /// only / On request / Off — #2498 added the second — one explanation each). Creation-only like the rest of the panel: the choices become <c>--story</c>,
        /// <c>--story-density</c> and <c>--tutorial</c> (non-defaults only, <see cref="WorldStoryOptions.ToArgs"/>); a world
        /// admin can change the pace and the tutorial later in the in-game world rules. Returns a refresher that re-reads
        /// every control from <paramref name="opt"/>.</summary>
        private static System.Action BuildStories(AppShell shell, Transform parent, WorldCreationOptions opt, System.Action onBack)
        {
            var choices = WorldStoryOptions.MainStoryChoices(shell.Content?.Stories?.Values);
            opt.Stories.Normalize(choices);
            var stories = shell.Content?.Stories;
            bool Has(string key) => HasText(shell, key);
            var refreshers = new List<System.Action>();
            void Refresh()
            {
                opt.Stories.Normalize(choices); // a preset or an older pick may name a story this page does not list
                foreach (var r in refreshers)
                {
                    r();
                }
            }

            UiKit.AddText(parent, 30f, 4f, 1000f, 28f, shell.L("ui.worldopt.stories"), 18, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            var note = UiKit.AddText(parent, 30f, 34f, 1520f, 44f, shell.L("ui.worldopt.stories_note"), 14, UiKit.CyanDim, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Back in the shared footer slot, built first so the page can never trap the player.
            UiKit.AddButton(parent, 1290f, FooterY, 280f, 48f, shell.L("ui.menu.back"), onBack, "btn_back");

            // Left column: the main story — one choice per row (the list is data: every installed world story, capped
            // at WorldStoryOptions.MaxChoices so it always ends above the footer), its description, then the pace.
            float sy = StoriesHeaderY;
            UiKit.AddText(parent, 30f, sy, 700f, 24f, shell.L("ui.worldopt.main_story"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            sy = StoriesListY;
            foreach (string id in choices)
            {
                string choice = id;
                var btn = UiKit.AddButton(parent, 30f, sy, 740f, StoriesChoiceH, string.Empty, () =>
                {
                    opt.Stories.StoryId = choice;
                    Refresh();
                });
                var mark = UiKit.AddText(btn.transform, 14f, 0f, 30f, StoriesChoiceH, string.Empty, 18, UiKit.Ok, TextAnchor.MiddleCenter, FontStyle.Bold);
                var name = UiKit.AddText(btn.transform, 52f, 0f, 670f, StoriesChoiceH,
                    WorldStoryOptions.StoryName(choice, stories, shell.L, Has), 17, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.FitLabel(name, 11, 17);
                refreshers.Add(() =>
                {
                    bool chosen = opt.Stories.IsChosen(choice);
                    mark.text = chosen ? "●" : string.Empty;
                    name.color = chosen ? UiKit.Ok : UiKit.TextCol;
                });
                sy += StoriesChoicePitch;
            }

            var description = UiKit.AddText(parent, 30f, sy + 4f, 740f, StoriesDescriptionH, string.Empty, 14, UiKit.CyanDim, TextAnchor.UpperLeft);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            refreshers.Add(() => description.text = WorldStoryOptions.StoryDescription(
                opt.Stories.IsDefaultStory ? BlocksBeyondTheStars.Shared.Story.StoryRegistry.DefaultStoryId : opt.Stories.StoryId,
                stories, shell.L, Has));
            sy += 4f + StoriesDescriptionH + 8f;

            var paceSteps = new string[WorldStoryOptions.DensityNameKeys.Length];
            for (int i = 0; i < paceSteps.Length; i++)
            {
                paceSteps[i] = shell.L(WorldStoryOptions.DensityNameKeys[i]);
            }

            AddSliderRow(parent, 30f, sy, 740f, shell.L("ui.worldopt.story_density"), paceSteps,
                () => opt.Stories.Density, v => opt.Stories.Density = v, refreshers);

            // Right column: the tutorial's world rule — four choices (WorldStoryOptions.TutorialSteps), each with its one-line
            // explanation.
            float ty = StoriesHeaderY;
            UiKit.AddText(parent, 820f, ty, 700f, 24f, shell.L("ui.worldopt.tutorial"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            ty = StoriesListY;
            var tutorialPack = WorldStoryOptions.TutorialPack(stories?.Values);
            if (tutorialPack != null && Has(tutorialPack.DescriptionKey))
            {
                var desc = UiKit.AddText(parent, 820f, ty, 740f, 40f, shell.L(tutorialPack.DescriptionKey), 14, UiKit.CyanDim, TextAnchor.UpperLeft);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            ty += StoriesTutorialOffset;
            for (int i = 0; i < WorldStoryOptions.TutorialSteps.Length; i++)
            {
                int step = i;
                var btn = UiKit.AddButton(parent, 820f, ty, 740f, StoriesTutorialH, string.Empty, () =>
                {
                    opt.Stories.Tutorial = step;
                    Refresh();
                });
                var mark = UiKit.AddText(btn.transform, 14f, 0f, 30f, 36f, string.Empty, 18, UiKit.Ok, TextAnchor.MiddleCenter, FontStyle.Bold);
                var name = UiKit.AddText(btn.transform, 52f, 4f, 670f, 30f, shell.L(WorldStoryOptions.TutorialNameKeys[step]), 17,
                    UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.FitLabel(name, 11, 17);
                var hint = UiKit.AddText(btn.transform, 52f, 32f, 670f, 30f, shell.L(WorldStoryOptions.TutorialHintKeys[step]), 14,
                    UiKit.CyanDim, TextAnchor.UpperLeft);
                UiKit.FitLabel(hint, 10, 14);
                refreshers.Add(() =>
                {
                    bool chosen = opt.Stories.Tutorial == step;
                    mark.text = chosen ? "●" : string.Empty;
                    name.color = chosen ? UiKit.Ok : UiKit.TextCol;
                });
                ty += StoriesTutorialPitch;
            }

            BuildSideStories(shell, parent, opt, ty, refreshers, Refresh); // #3347: under the tutorial rule
            Refresh();
            return Refresh;
        }

        /// <summary>#3347: the side stories on the Stories page, under the tutorial rule — one switch each, on by default
        /// (<see cref="WorldStoryOptions.SideStoryChoices"/>: the festival stories follow the Festivals option instead); a story
        /// switched off never starts in the new world (<c>--disable-stories</c>).</summary>
        private static void BuildSideStories(AppShell shell, Transform parent, WorldCreationOptions opt, float ty,
            List<System.Action> refreshers, System.Action refresh)
        {
            var stories = shell.Content?.Stories;
            var sideStories = WorldStoryOptions.SideStoryChoices(stories?.Values);
            if (sideStories.Count == 0)
            {
                return;
            }

            ty += StoriesSideOffset;
            UiKit.AddText(parent, 820f, ty, 700f, 24f, shell.L("ui.worldopt.side_stories"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            ty += StoriesSideHeaderH;
            foreach (string id in sideStories)
            {
                string pack = id;
                var btn = UiKit.AddButton(parent, 820f, ty, 740f, StoriesSideH, string.Empty, () =>
                {
                    opt.Stories.SetSideStory(pack, !opt.Stories.SideStoryOn(pack));
                    refresh();
                });
                var mark = UiKit.AddText(btn.transform, 14f, 0f, 30f, StoriesSideH, string.Empty, 18, UiKit.Ok, TextAnchor.MiddleCenter, FontStyle.Bold);
                var name = UiKit.AddText(btn.transform, 52f, 0f, 560f, StoriesSideH,
                    WorldStoryOptions.StoryName(pack, stories, shell.L, key => HasText(shell, key)), 17, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.FitLabel(name, 11, 17);
                var state = UiKit.AddText(btn.transform, 620f, 0f, 100f, StoriesSideH, string.Empty, 16, UiKit.CyanDim, TextAnchor.MiddleRight);
                refreshers.Add(() =>
                {
                    bool on = opt.Stories.SideStoryOn(pack);
                    mark.text = on ? "●" : "○";
                    name.color = on ? UiKit.Ok : UiKit.TextCol;
                    state.text = shell.L(on ? "ui.worldopt.side_story_on" : "ui.worldopt.side_story_off");
                });
                ty += StoriesSidePitch;
            }
        }

        /// <summary>The advanced page: every selectable planet type with its own frequency slider.
        /// Untouched rows follow the data weights + the simple exotic slider; touched rows write the
        /// per-type override map (which replaces ALL weights server-side once any entry exists).
        /// Returns a refresher that re-reads every row from <paramref name="opt"/>.</summary>
        private static System.Action BuildAdvanced(AppShell shell, Transform parent, WorldCreationOptions opt,
            string[] freqSteps, System.Action onBack)
        {
            var rebuilders = new List<System.Action>();
            void Refresh()
            {
                foreach (var r in rebuilders)
                {
                    r();
                }
            }

            UiKit.AddText(parent, 30f, 4f, 1000f, 28f, shell.L("ui.worldopt.advanced_title"), 18, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            var note = UiKit.AddText(parent, 30f, 34f, 1520f, 44f, shell.L("ui.worldopt.advanced_note"), 14, UiKit.CyanDim, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Back sits in the shared footer slot (bottom-right = "leave this page" on every page) and is
            // built even when the page stays empty, so the sub-page can never trap the player.
            UiKit.AddButton(parent, 1290f, FooterY, 280f, 48f, shell.L("ui.menu.back"), onBack, "btn_back");

            var types = shell.Content?.Planets.Values
                .Where(p => p.Selectable)
                .OrderBy(p => p.Exotic)
                .ThenBy(p => p.Key, System.StringComparer.Ordinal)
                .ToList();
            if (types is null)
            {
                return Refresh;
            }

            // Default index = the type's data weight mapped onto the Frequency scale (display only).
            static int DefaultIndex(int spawnWeight) => spawnWeight switch
            {
                <= 1 => 1,  // VeryRare
                <= 4 => 2,  // Rare
                <= 9 => 3,  // Normal
                _ => 4,     // Frequent
            };

            // Two columns at a fixed pitch inside a scrolling viewport between the note and the footer. The type
            // count is data (37 selectable since #1793) and only grows, so the list scrolls rather than squeezing
            // its rows: a fitted pitch clamped at 40 px ran the left column 68 px under the footer buttons (#1811).
            var content = BuildAdvancedViewport(parent);
            int perColumn = Mathf.Max(1, Mathf.CeilToInt(types.Count / 2f));
            content.sizeDelta = new Vector2(0f, perColumn * AdvancedRowPitch);

            // #2970 (Justus: "if I put one at 100 %, all the others are at 0 %"): every row shows its share of the mix and
            // has an "Only this" button; the footer adds "All normal". The arithmetic is PlanetTypeMix (Client.Core, tested).
            var mixRows = types.Select(t => new PlanetTypeMix.Row(t.Key, t.SpawnWeight, t.Exotic)).ToList();
            var shareTexts = new Dictionary<string, Text>();
            void RefreshShares()
            {
                var shares = PlanetTypeMix.SharesPercent(opt.PlanetTypes, mixRows, opt.Exotic);
                foreach (var kv in shareTexts)
                {
                    kv.Value.text = shares.TryGetValue(kv.Key, out var pct) && pct > 0 ? pct + " %" : "–";
                }
            }

            const float FirstRowY = 4f;
            float x = 30f, y = FirstRowY;
            int row = 0;
            foreach (var p in types)
            {
                string key = p.Key;
                string label = shell.L(p.NameKey) + (p.Exotic ? " ◆" : string.Empty);
                AddSliderRow(content, x, y, AdvancedSliderW, label, freqSteps,
                    () => opt.PlanetTypes.TryGetValue(key, out var v) ? v : DefaultIndex(p.SpawnWeight),
                    v =>
                    {
                        opt.PlanetTypes[key] = v;
                        RefreshShares();
                    },
                    rebuilders);
                shareTexts[key] = UiKit.AddText(content, x + AdvancedSliderW + 5f, y, AdvancedShareW, 40f, string.Empty, 15, UiKit.CyanDim, TextAnchor.MiddleLeft);
                UiKit.AddButton(content, x + AdvancedSliderW + AdvancedShareW + 10f, y + 2f, AdvancedOnlyW, 36f, shell.L("ui.worldopt.only_this"), () =>
                {
                    PlanetTypeMix.OnlyThis(opt.PlanetTypes, mixRows, key);
                    Refresh();
                });

                y += AdvancedRowPitch;
                if (++row == perColumn)
                {
                    x = AdvancedSecondColumnX;
                    y = FirstRowY;
                }
            }

            rebuilders.Add(RefreshShares); // Reset, All normal, Only this and a changed exotic slider all land here
            RefreshShares();

            // Reset also moves the sliders back — before, the map was cleared but every row kept showing its override.
            UiKit.AddButton(parent, 30f, FooterY, 420f, 48f, shell.L("ui.worldopt.advanced_reset"), () =>
            {
                opt.PlanetTypes.Clear();
                Refresh();
            });
            UiKit.AddButton(parent, 470f, FooterY, 380f, 48f, shell.L("ui.worldopt.all_normal"), () =>
            {
                PlanetTypeMix.AllNormal(opt.PlanetTypes, mixRows);
                Refresh();
            });
            return Refresh;
        }

        /// <summary>The advanced page's clipped, vertically scrolling viewport (AdvancedListY..+AdvancedListH);
        /// returns its content, onto which rows are placed absolutely (top-left) like everywhere else on the
        /// page. The caller sizes the content's height from the row count.</summary>
        private static RectTransform BuildAdvancedViewport(Transform parent)
        {
            // The viewport's near-transparent hit graphic gives the wheel/drag something to hit between the rows.
            var content = UiKit.AddScrollViewport(parent, "PlanetTypeScroll", 0f, AdvancedListY, 1580f, AdvancedListH, out var scroll);
            content.sizeDelta = Vector2.zero;

            // Shows that the list continues below the fold; auto-hides if every type ever fits again.
            UiKit.AddInlineScrollbar(scroll);
            return content;
        }

        /// <summary>The authored-structures page: how readily hand-designed station/settlement templates are
        /// used in place of the procedural generator, plus a per-pack on/off picker. Empty pools ⇒ a note.</summary>
        private static void BuildStructures(AppShell shell, Transform parent, WorldCreationOptions opt,
            string[] freqSteps, System.Action onBack)
        {
            UiKit.AddText(parent, 30f, 4f, 1000f, 28f, shell.L("ui.worldopt.structures_title"), 18, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            var note = UiKit.AddText(parent, 30f, 34f, 1520f, 44f, shell.L("ui.worldopt.structures_note"), 14, UiKit.CyanDim, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;

            float y = 96f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.station_templates"), freqSteps,
                () => opt.StationTemplates, v => opt.StationTemplates = v, rebuilders: null);
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.settlement_templates"), freqSteps,
                () => opt.SettlementTemplates, v => opt.SettlementTemplates = v, rebuilders: null);

            // Galaxy & terrain layout (#1114): the three worldgen regimes every new world ships with.
            // They live here (not the main page — its fixed grid is full, see RowH there) as opt-outs;
            // creation-only, like the template sliders above.
            y += 72f;
            UiKit.AddText(parent, 30f, y, 700f, 24f, shell.L("ui.worldopt.col_galaxy"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 34f;
            var galaxyOnOff = new[] { shell.L("ui.toggle.off"), shell.L("ui.toggle.on") };
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.variance"), galaxyOnOff,
                () => opt.SystemVariance ? 1 : 0, v => opt.SystemVariance = v == 1, rebuilders: null);
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.belts"), galaxyOnOff,
                () => opt.AsteroidBelts ? 1 : 0, v => opt.AsteroidBelts = v == 1, rebuilders: null);
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.continents"), galaxyOnOff,
                () => opt.TerrainContinents ? 1 : 0, v => opt.TerrainContinents = v == 1, rebuilders: null);

            // Debris fields (#2353): how many systems hold one. Here, not on the main page — its grid is full
            // (WorldOptionsLayoutTests pins the footer clearance), and the wormholes already took the last row there.
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.debris_fields"), freqSteps,
                () => opt.DebrisFields, v => opt.DebrisFields = v, rebuilders: null);

            // Derelict stations (#2632): one near the start, otherwise rarely one to three in a system; Off removes them all.
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.derelicts"), freqSteps,
                () => opt.Derelicts, v => opt.Derelicts = v, rebuilders: null);

            // Giant ship wrecks (#3614): one in the start system, otherwise rarely one in a system and on about every 20th
            // planet of a new world; Off removes them all — in space and on the planets.
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.giant_wrecks"), freqSteps,
                () => opt.GiantWrecks, v => opt.GiantWrecks = v, rebuilders: null);

            // Guide towers (#3893): the ruin of a guide tower on about every sixth inhabited world of a new world, and
            // one for sure; Off removes them all.
            y += 62f;
            AddSliderRow(parent, 30f, y, 740f, shell.L("ui.worldopt.sps_towers"), freqSteps,
                () => opt.SpsTowers, v => opt.SpsTowers = v, rebuilders: null);

            // Landscape-variety package (#1644): the terrain generation is pinned to the newest one this launcher
            // knows (WorldCreationOptions.TerrainGeneration) — shown read-only so the panel says which landform
            // set the new world rolls; the classic set (0) stays a server-CLI escape hatch, not a slider.
            y += 62f;
            UiKit.AddText(parent, 30f, y, 280f, 40f, shell.L("ui.worldopt.terrain_generation"), 16, UiKit.TextCol, TextAnchor.MiddleLeft);
            UiKit.AddText(parent, 320f, y, 450f, 40f,
                shell.L("ui.worldopt.terrain_generation_value").Replace("{gen}", opt.TerrainGeneration.ToString()),
                15, UiKit.Cyan, TextAnchor.MiddleLeft);

            // Pack picker (right column): one toggle per pack; "on" = enabled = not in DisabledPacks.
            float px = 820f, py = 96f;

            // Asteroid fields (#4922): how many rocks one has. On this side, because the left column ends at the footer.
            AddSliderRow(parent, px, py, 740f, shell.L("ui.worldopt.asteroid_fields"), freqSteps,
                () => opt.AsteroidFields, v => opt.AsteroidFields = v, rebuilders: null);
            py += 72f;
            UiKit.AddText(parent, px, py, 740f, 24f, shell.L("ui.worldopt.packs_title"), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            py += 34f;
            if (opt.KnownPacks.Count == 0)
            {
                UiKit.AddText(parent, px, py, 740f, 40f, shell.L("ui.worldopt.packs_none"), 14, UiKit.CyanDim, TextAnchor.UpperLeft);
            }
            else
            {
                foreach (var pack in opt.KnownPacks)
                {
                    string p = pack;
                    Text label = null;
                    void Refresh() => label.text = (opt.DisabledPacks.Contains(p) ? "☐  " : "☑  ") + p;
                    UiKit.AddButton(parent, px, py, 56f, 36f, shell.L("ui.worldopt.packs_toggle"), () =>
                    {
                        if (!opt.DisabledPacks.Remove(p)) { opt.DisabledPacks.Add(p); }
                        Refresh();
                    });
                    label = UiKit.AddText(parent, px + 66f, py, 660f, 36f, string.Empty, 15, UiKit.TextCol, TextAnchor.MiddleLeft);
                    Refresh();
                    py += 44f;
                }
            }

            UiKit.AddButton(parent, 1290f, FooterY, 280f, 48f, shell.L("ui.menu.back"), onBack, "btn_back");
        }

        /// <summary>A row that opens a sub-page (#2472): one button over the row's 40 px with the label where a slider row
        /// has its label and the sub-page's summary (from <paramref name="summary"/>, refreshed with the sliders) on the
        /// right in the value colour.</summary>
        private static void AddLinkRow(Transform parent, float x, float y, float w, string label, System.Func<string> summary,
            System.Action open, List<System.Action> rebuilders)
        {
            var btn = UiKit.AddButton(parent, x, y, w, 40f, string.Empty, open);
            UiKit.AddText(btn.transform, 12f, 0f, 268f, 40f, label, 16, UiKit.TextCol, TextAnchor.MiddleLeft);
            var value = UiKit.AddText(btn.transform, 290f, 0f, w - 290f - 14f, 40f, summary(), 15, UiKit.Cyan, TextAnchor.MiddleRight);
            UiKit.FitLabel(value, 10, 15);
            rebuilders?.Add(() => value.text = summary());
        }

        /// <summary>A labelled discrete slider (whole steps) with the current step's name beside it.</summary>
        private static void AddSliderRow(Transform parent, float x, float y, float w, string label,
            string[] steps, System.Func<int> get, System.Action<int> set, List<System.Action> rebuilders)
        {
            UiKit.AddText(parent, x, y, 280f, 40f, label, 16, UiKit.TextCol, TextAnchor.MiddleLeft);

            var go = new GameObject("Slider", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UiKit.Place(go, x + 290f, y + 12f, w - 290f - 150f, 16f);

            var bg = UiKit.AddImage(go.transform, 0f, 4f, w - 290f - 150f, 8f, UiKit.SolidSprite, new Color(0.10f, 0.16f, 0.24f, 1f));

            var fillArea = new GameObject("Fill", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var fillRt = fillArea.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0.25f);
            fillRt.anchorMax = new Vector2(1f, 0.75f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            var fill = fillArea.AddComponent<Image>();
            fill.sprite = UiKit.SolidSprite;
            fill.color = UiKit.Cyan;

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(go.transform, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            // A horizontal Slider stretches the handle over the slider's full 16 px height, so y is ADDED to it:
            // 10 → a 26 px handle. The old 26 made it 42 px — taller than a row, so stacked handles merged (#1811).
            handleRt.sizeDelta = new Vector2(18f, 10f);
            var handle = handleGo.AddComponent<Image>();
            handle.sprite = UiKit.SolidSprite;
            handle.color = Color.white;

            var slider = go.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.minValue = 0;
            slider.maxValue = steps.Length - 1;
            slider.wholeNumbers = true;
            slider.value = Mathf.Clamp(get(), 0, steps.Length - 1);

            var valueText = UiKit.AddText(parent, x + w - 140f, y, 140f, 40f, steps[(int)slider.value], 15, UiKit.Cyan, TextAnchor.MiddleLeft);

            slider.onValueChanged.AddListener(v =>
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(v), 0, steps.Length - 1);
                set(idx);
                valueText.text = steps[idx];
            });

            rebuilders?.Add(() =>
            {
                int idx = Mathf.Clamp(get(), 0, steps.Length - 1);
                slider.SetValueWithoutNotify(idx);
                valueText.text = steps[idx];
            });
        }
    }
}
