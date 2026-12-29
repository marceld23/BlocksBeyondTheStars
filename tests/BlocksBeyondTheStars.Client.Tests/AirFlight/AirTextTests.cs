// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>
/// The texts of flying over planets (#4794): every key exists in English and German with the same placeholders, every reason
/// a landing spot is refused has its sentence, and every kind of place that stands in the open has its name for the map.
/// </summary>
public sealed class AirTextTests
{
    private static readonly string[] CoreKeys =
    {
        "ui.admin.state_airborne", "ui.touch.pads", "ui.map.to_me", "ui.map.to_ship", "ui.map.whole", "ui.map.unknown_place",
        "ui.map.pan_hint", "ui.map.pan_hint_touch", "ui.map.pan_hint_pad", "ui.map.fog_legend", "ui.map.place.city",
        "ui.map.place.settlement", "ui.map.place.ruin", "ui.map.place.lodge", "ui.map.place.outpost", "ui.map.place.factory",
        "ui.map.place.banditcamp", "ui.map.place.spslab", "ui.map.place.sps_tower", "ui.map.place.monument",
        "ui.map.place.landmark", "ui.map.place.civ", "ui.map.place.rail_station", "ui.map.place.rail_ruin",
        "ui.map.place.wreck", "ui.map.place.giant_wreck", "ui.map.place.guardian_giant", "ui.key.air_ascend",
        "ui.key.air_descend", "ui.launch.title3", "ui.launch.orbit", "ui.launch.self", "ui.air.dive_ring",
        "ui.air.down_ring", "ui.space.land_how", "ui.space.fly_down", "ui.space.fly_down_land",
        "ui.air.dive_back", "ui.air.dive_wait", "ui.air.climb_ring", "ui.air.no_answer", "ui.air.hint", "ui.air.hint_short",
        "ui.air.hint_pad", "ui.air.hint_short_pad", "ui.air.height", "ui.air.speed", "ui.air.hover", "ui.air.act_land",
        "ui.air.land_here", "ui.air.land_legs", "ui.air.land_next", "ui.air.land_pad", "ui.air.searching", "ui.air.landing",
        "ui.air.landing_off", "ui.air.slow_down", "ui.air.pad_name", "ui.air.pad_line", "ui.air.pad_free",
        "ui.air.pad_taken", "ui.air.pad_locked", "ui.air.pad_own", "ui.pads.old_planet", "ui.pads.old_moon",
        "ui.pads.old_asteroid", "ui.pads.old_gas", "vega.hint.air_first", "vega.hint.air_pads", "vega.hint.air_wait",
        "vega.hint.air_back", "vega.hint.old_pads", "ui.vega.act.AirAscend", "ui.vega.act.AirDescend",
        "srv.flight.land_first", "srv.flight.busy", "srv.flight.entry_failed", "srv.flight.no_dive_here",
        "srv.flight.no_flight_here", "srv.flight.climb_higher", "srv.flight.spot_moved", "srv.flight.spot_gone_pad",
        "srv.flight.guide_spot", "srv.flight.guide_pad", "srv.flight.too_far", "srv.flight.reason.uneven",
        "srv.flight.reason.water", "srv.flight.reason.lava", "srv.flight.reason.tree", "srv.flight.reason.rock",
        "srv.flight.reason.thinroof", "srv.flight.reason.noground", "srv.flight.reason.structure", "srv.flight.reason.rail",
        "srv.flight.reason.pad", "srv.flight.reason.ship", "srv.flight.reason.built", "srv.flight.reason.strangersbase",
        "srv.flight.reason.city", "srv.flight.reason.people", "srv.flight.reason.pole", "srv.flight.reason.decksonly",
        "srv.flight.reason.nospot",
    };

    private static readonly string[] StoryKeys =
    {
        "story.vega.pads.puzzled", "story.vega.pads.service", "lore.site.tower_pads",
    };

    private static readonly Regex Placeholder = new(
        @"\{(?:key:)?[A-Za-z0-9_]+\}", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));

    private static Dictionary<string, string> Table(params string[] relative)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(
               File.ReadAllText(Path.Combine(new[] { ClientTestPaths.DataDir() }.Concat(relative).ToArray())))
           ?? new Dictionary<string, string>(StringComparer.Ordinal);

    private static Dictionary<string, string> Core(string code) => Table("locales", code + ".json");

    private static Dictionary<string, string> Story(string code) => Table("stories", "vega_protocol", "locales", code + ".json");

    private static string[] Missing(Dictionary<string, string> table, IEnumerable<string> keys)
        => keys.Where(k => !table.TryGetValue(k, out var text) || string.IsNullOrWhiteSpace(text)).ToArray();

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryText_Exists(string code)
    {
        Assert.Empty(Missing(Core(code), CoreKeys));
        Assert.Empty(Missing(Story(code), StoryKeys));
    }

    /// <summary>The first lesson about flying names a button of the cockpit; it must be called that in every language.</summary>
    [Fact]
    public void TheFirstLaunch_NamesTheButtonThatIsThere()
    {
        foreach (string file in Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "locales"), "*.json"))
        {
            string code = Path.GetFileNameWithoutExtension(file);
            string button = Placeholder.Replace(Core(code)["ui.launch.orbit"], string.Empty).Trim(' ', '(', ')', '\uFF08', '\uFF09');
            Assert.Contains(button, Table("stories", "tutorial", "locales", code + ".json")["story.tutorial.b6.launch.start"]);
        }
    }

    [Fact]
    public void EnglishAndGerman_HaveTheSamePlaceholders()
    {
        var en = Core("en");
        var de = Core("de");
        foreach (string key in CoreKeys)
        {
            Assert.Equal(Placeholders(en[key]), Placeholders(de[key]));
        }
    }

    private static string Placeholders(string text)
        => string.Join(" ", Placeholder.Matches(text).Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal));

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryLandingRefusal_HasItsReason_AndNoReasonIsLeftOver(string code)
    {
        const string prefix = "srv.flight.reason.";
        var wanted = Enum.GetNames<LandingRefusal>()
            .Where(n => n != nameof(LandingRefusal.None))
            .Select(n => prefix + n.ToLowerInvariant())
            .OrderBy(k => k, StringComparer.Ordinal);
        var written = Core(code).Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal);
        Assert.Equal(wanted, written);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryPlaceThatStandsInTheOpen_HasItsNameOnTheMap(string code)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "scan_structures.json")));
        var kinds = json.RootElement.GetProperty("shown").EnumerateArray().Select(k => k.GetString()!.TrimEnd(':')).ToList();
        Assert.True(kinds.Count >= 17, $"only {kinds.Count} shown kinds read");
        Assert.Empty(Missing(Core(code), kinds.Select(k => "ui.map.place." + k)));
    }

    [Fact]
    public void UpAndDown_HaveTheirBracketWord_InEveryLanguage()
    {
        foreach (GameLocale locale in Enum.GetValues<GameLocale>())
        {
            var table = Core(locale.Code());
            foreach (string action in new[] { "AirAscend", "AirDescend" })
            {
                Assert.Matches(@"^\[.+\]$", table[LineText.NeutralActionKeyPrefix + action]);
            }
        }
    }
}
