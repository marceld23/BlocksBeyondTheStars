// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3765 on the client: the new-world screen's modes and what they launch a world with, the mode
/// in the world list, and the fallen player's banner. The death rule itself is the server suite's (<c>FallenTests</c>);
/// here the banner's rule (<see cref="FallenBanner"/>) and the Unity wiring as source text (the scripts cannot load
/// headless — the <see cref="ClientQuirksWiringTests"/> pattern).
/// </summary>
public sealed class HardSurvivalWiringTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheBanner_WaitsForTheTeam_CountsDownAlone_ThenOffersTheShip()
    {
        // A team-mate still stands: no countdown, however long it takes.
        Assert.Equal(FallenRules.WaitForTeam, FallenBanner.SecondsLeft(FallenRules.WaitForTeam, 500f));
        Assert.Equal("ui.fallen.wait", FallenBanner.LineKey(FallenRules.WaitForTeam));
        Assert.False(FallenBanner.MayRestart(FallenRules.WaitForTeam));

        // Alone: the number the server sent runs down on the client, to zero and not below.
        Assert.Equal(48f, FallenBanner.SecondsLeft(60f, 12f), 3);
        Assert.Equal("ui.fallen.countdown", FallenBanner.LineKey(48f));
        Assert.False(FallenBanner.MayRestart(0.2f));
        Assert.Equal(0f, FallenBanner.SecondsLeft(60f, 75f));
        Assert.Equal("ui.fallen.restart", FallenBanner.LineKey(0f));
        Assert.True(FallenBanner.MayRestart(0f));

        Assert.Equal(60f, FallenBanner.SecondsLeft(60f, -3f)); // a clock that jumped back never adds time
    }

    [Fact]
    public void TheWorldList_NamesAHardSurvivalWorld()
    {
        Assert.Equal("ui.save.mode_hard", SavedWorld.ModeKeyOf(SavedWorld.ModeHard));
        Assert.Equal("ui.save.mode_hard", SavedWorld.ModeKeyOf("HARD"));
        Assert.Equal("ui.save.mode_sandbox", SavedWorld.ModeKeyOf(SavedWorld.ModeSandbox)); // the others unchanged
        Assert.Equal(string.Empty, SavedWorld.ModeKeyOf("something"));
    }

    /// <summary>#4834, #4835: the cards are the shared list of modes, and what a mode launches with comes from the shared table.</summary>
    [Fact]
    public void TheCards_AreTheOfferedModes_AndLaunchWithTheTablesRules()
    {
        Assert.Equal(new[] { WorldModes.Sandbox, WorldModes.Adventure, WorldModes.Explorer, WorldModes.Hard }, WorldModes.Offered);

        string create = Script("UiSaveSelect.Create.cs");
        Assert.Contains("private string _mode = WorldModes.Explorer;", create); // preselected
        Assert.Contains("new Button[WorldModes.Offered.Count];", create);
        Assert.Contains("string mode = WorldModes.Offered[i];", create);
        Assert.Contains("bool headStart = WorldModes.HasHeadStart(_mode);", create); // no free flight, no unlocks outside Sandbox
        Assert.Contains("Launch(world, headStart, headStart, headStart, _mode == WorldModes.Sandbox, WorldCreationOptions.ForMode(_mode, _worldOptions),", create);
        Assert.Contains("ModeCardW = MyWorldsLayout.ModeCardW", create);                  // four cards in the row of three: 4 × 229 + 3 × 10 = 946
        Assert.Equal(946f, (4 * MyWorldsLayout.ModeCardW) + (3 * (MyWorldsLayout.ModeCardStep - MyWorldsLayout.ModeCardW)));
        Assert.DoesNotContain("creative_line", create); // the Creative card is gone

        string options = Script("WorldCreationOptions.cs");
        Assert.Contains("WorldModes.Apply(rules, mode, WorldModes.Explorer);", options);
        Assert.Contains("o.PlanetEnemies = (int)rules.PlanetEnemies;", options);
        Assert.Contains("o.Bandits = (int)rules.Bandits;", options);
        Assert.Contains("o.SpaceNpcs = (int)rules.SpaceNpcEnemies;", options);
        Assert.Contains("o.Hazards = (int)rules.EnvironmentalHazards;", options);
        Assert.Contains("o.Oxygen = (int)rules.OxygenConsumption;", options);
        Assert.Contains("o.Hunger = (int)rules.HungerConsumption;", options);
        Assert.Contains("o.SpaceCombat = rules.SpaceCombat != SpaceCombatMode.Off;", options);
        Assert.Contains("o.HungerHarms = rules.HungerHurts;", options);
        Assert.Contains("if (ReviveOnDeath) Arg(\"death-penalty\", \"Revive\");", options);
        Assert.Contains("if (!HungerHarms) Arg(\"hunger-harm\", \"false\");", options);
        Assert.Contains("ReviveOnDeath = other.ReviveOnDeath; HungerHarms = other.HungerHarms;", options); // a copy keeps the rules
    }

    /// <summary>The options are indices into name tables; the table above works with the enums, so both must count alike.</summary>
    [Fact]
    public void TheOptionSteps_AreTheServersEnums()
    {
        string options = Script("WorldCreationOptions.cs");
        static string Steps<T>()
            where T : struct, Enum
            => "{ " + string.Join(", ", Enum.GetNames<T>().Select(n => "\"" + n + "\"")) + " }";
        Assert.Contains("Activity = " + Steps<AlienActivity>(), options);
        Assert.Contains("HazardSteps = " + Steps<HazardLevel>(), options);
        Assert.Contains("OxygenSteps = " + Steps<OxygenConsumption>(), options);
        Assert.Contains("HungerSteps = " + Steps<HungerConsumption>(), options);
    }
    [Fact]
    public void TheBareFist_KeepsHittingAHardBlock_WhileTheButtonIsHeld()
    {
        // #4621: the hold loop used to stop on every block that asks for a drill — the server's rule alone would have meant
        // one click per hit. It asks the server's own rule, and stops while a hit is still allowed (no pile of refusals).
        string interact = Script("PlayerController.Interact.cs");
        Assert.Contains("|| FistKeepsHitting(def));", interact);
        Assert.Contains("Game.Rules?.DeathPenalty == nameof(BlocksBeyondTheStars.Shared.Configuration.DeathPenalty.Revive)", interact);
        Assert.Contains("BareFistRules.Covers(hand, block)", interact);
        Assert.Contains("BareFistRules.KeepsHitting(Game.Health);", interact);
    }

    [Fact]
    public void TheBareFist_KeepsItsSlowRhythm_InAClickToo()
    {
        // #4673: both mining paths go through SendMineHit. A click on a hard block waits like the held button, and the hand
        // swings only when a hit goes out.
        string interact = Script("PlayerController.Interact.cs");
        Assert.Contains("if (hardByHand && Time.time < _nextDrillMine)", interact);
        Assert.Contains("if (SendMineHit(hitCell, HoldingDrill()))", interact);
        Assert.Contains("if (!hardByHand || Time.time >= _nextDrillMine)", interact);
        Assert.Contains("MiningRules.ToolHitSeconds", interact);
    }

    [Fact]
    public void AFallenPlayer_GetsTheBanner_NotTheDeathModal()
    {
        Assert.Contains("if (m.Fallen)", Script("RespawnPrompt.cs"));
        Assert.Contains("if (m.FallenAgain)", Script("DeathFx.cs")); // an update is no second death
        Assert.Contains("root.AddComponent<FallenView>();", Script("WorldRig.cs"));

        string view = Script("FallenView.cs");
        Assert.Contains("FallenBanner.SecondsLeft(_restartIn, Time.unscaledTime - _toldAt)", view);
        Assert.Contains("FallenBanner.MayRestart(left) && !Game.MenuOpen && !Game.ChatTyping && InputMap.Down(InputAction.Interact)", view);
        Assert.Contains("Game.Network?.SendRespawnChoice(false);", view);
        Assert.Contains("_sawSpectating && !Game.Spectating", view); // standing again ends it
        Assert.DoesNotContain("AwaitingRespawnConfirm", view);       // the watcher keeps flying: no gate, no cursor

        // The line is built by FallenBanner.Line — never by string.Format on the localized text (see the test below) —
        // and no stray RespawnNotice (a rescue teleport) may wipe the banner: only the state ends it.
        Assert.Contains("FallenBanner.Line(Tr(FallenBanner.LineKey(left)), left,", view);
        Assert.DoesNotContain("string.Format(", view);
        Assert.DoesNotContain("RespawnNoticeReceived", view);
    }

    [Fact]
    public void TheBannersLine_ExpandsItsControl_AndCountsDown_WithoutFormatting()
    {
        // The restart line is "{key:Interact}: start again at your ship". string.Format on it threw a FormatException
        // every frame once the countdown reached zero — before the press was read — so a lone player could never
        // restart. The real texts of both languages go through the line builder here.
        foreach (string code in new[] { "en", "de" })
        {
            var table = ContentLoader.ParseLocaleTable(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")));
            static string Expand(string text) => text.Replace("{key:Interact}", "[E]");

            string restart = FallenBanner.Line(table[FallenBanner.LineKey(0f)], 0f, Expand);
            Assert.StartsWith("[E]", restart);
            Assert.DoesNotContain("{", restart);

            string countdown = FallenBanner.Line(table[FallenBanner.LineKey(12.3f)], 12.3f, Expand);
            Assert.Contains("13", countdown); // whole seconds, rounded up
            Assert.DoesNotContain("{0}", countdown);

            string wait = FallenBanner.Line(table[FallenBanner.LineKey(FallenRules.WaitForTeam)], FallenRules.WaitForTeam, Expand);
            Assert.Equal(table["ui.fallen.wait"], wait);
        }

        Assert.Equal(string.Empty, FallenBanner.Line(null, 5f, null));              // no text yet: nothing, not a crash
        Assert.Equal("in 5 s", FallenBanner.Line("in {0} s", 4.2f, null));          // no expander: the number still goes in
        string restartText = "{key:Interact}: go";
        Assert.Throws<FormatException>(() => string.Format(System.Globalization.CultureInfo.InvariantCulture, restartText, 0)); // why the builder exists
    }

    [Fact]
    public void TheTexts_ExistInEnglishAndGerman()
    {
        foreach (string code in new[] { "en", "de" })
        {
            var table = ContentLoader.ParseLocaleTable(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")));
            foreach (string key in new[]
                     {
                         "ui.save.mode_hard", "ui.save.mode_hard_line", "ui.save.hard_hint",
                         "ui.save.mode_adventure", "ui.save.mode_adventure_line", "ui.save.adventure_hint", "vega.hint.hunger_harmless",
                         "ui.fallen.title", "ui.fallen.wait", "ui.fallen.countdown", "ui.fallen.restart",
                         "srv.fallen.announce", "srv.fallen.revived", "srv.fallen.you_revived", "srv.fallen.restarted",
                     })
            {
                Assert.True(table.TryGetValue(key, out string? text) && !string.IsNullOrWhiteSpace(text), code + ": " + key);
            }

            Assert.Contains("{0}", table["ui.fallen.countdown"]);
            Assert.Contains("{key:Interact}", table["ui.fallen.restart"]);
            Assert.Contains("{player}", table["srv.fallen.announce"]);
            foreach (string mode in WorldModes.All)
            {
                Assert.Contains(mode, table["srv.worldmode.usage"]);
                Assert.Contains(mode, table["ui.admin.help_gamemode"]);
                Assert.True(table.ContainsKey(WorldModes.NameKey(mode)), code + ": " + mode);
            }
        }
    }
}
