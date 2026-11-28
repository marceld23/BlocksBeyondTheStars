// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4086/#4087 — the scanner cards in the HUD's right column. The weather reading used to be ONE toast line of ~170
/// characters ("Weather reading: Now: Clear • in 4 min: Rain • …") that ran out of the toast plate on both sides; the
/// terrain scan was a toast of the finds that a second toast with the oil echo pushed away. These tests pin the card's
/// lines against the real English and German tables, and a text guard keeps both readings off the toast.
/// </summary>
public sealed class ScannerCardTextTests
{
    private static Dictionary<string, string> Table(string code)
        => ContentLoader.ParseLocaleTable(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")));

    private static readonly Dictionary<string, string> English = Table("en");
    private static readonly Dictionary<string, string> German = Table("de");

    private static string En(string key) => English.TryGetValue(key, out var t) ? t : "[" + key + "]";

    private static string De(string key) => German.TryGetValue(key, out var t) ? t : "[" + key + "]";

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    /// <summary>Clear now, then rain in 4 min, a storm in 9 min and clear again in 15 min; a front 180 blocks off; the dry
    /// half of the year.</summary>
    private static WeatherForecast Reading() => new()
    {
        Current = "clear",
        CurrentEndsInSeconds = 240f,
        FrontDistance = 180.4f,
        SeasonWetness = 0.2f,
        Upcoming =
        {
            new WeatherForecastEntry { State = "rain", StartsInSeconds = 240f, DurationSeconds = 120f },
            new WeatherForecastEntry { State = "storm", StartsInSeconds = 540f, DurationSeconds = 180f },
            new WeatherForecastEntry { State = "clear", StartsInSeconds = 900f, DurationSeconds = 300f },
        },
    };

    [Fact]
    public void TheWeatherReading_IsOneLinePerPart_InEnglishAndGerman()
    {
        Assert.Equal(
            new[] { "Now: Clear", "in 4 min: Rain", "in 9 min: Storm", "in 15 min: Clear", "Front 180 blocks away", "Dry season · Winter (northern hemisphere)" },
            ScannerCardText.WeatherLines(Reading(), 0f, En, "winter", "ui.season.hemi.north"));
        Assert.Equal(
            new[] { "Jetzt: Klar", "in 4 Min: Regen", "in 9 Min: Sturm", "in 15 Min: Klar", "Front 180 Blöcke entfernt", "Trockenzeit · Winter (Nordhalbkugel)" },
            ScannerCardText.WeatherLines(Reading(), 0f, De, "winter", "ui.season.hemi.north"));
    }

    [Fact]
    public void TheTimes_CountDown_AndAnEpisodeWhoseTimeHasCome_IsTheWeatherNow()
    {
        // 200 s later: the rain is 40 s off, the storm 340 s (6 min), the clear sky 700 s (12 min).
        var later = ScannerCardText.WeatherLines(Reading(), 200f, En, "winter", "ui.season.hemi.north");
        Assert.Equal(new[] { "Now: Clear", "in 40 s: Rain", "in 6 min: Storm", "in 12 min: Clear" }, later.Take(4));

        // 300 s later the rain has begun: it is the weather now, and only the storm and the clear sky are still coming.
        var rain = ScannerCardText.WeatherLines(Reading(), 300f, En, "winter", "ui.season.hemi.north");
        Assert.Equal(new[] { "Now: Rain", "in 4 min: Storm", "in 10 min: Clear", "Front 180 blocks away" }, rain.Take(4));
        Assert.Equal(5, rain.Count);
    }

    [Fact]
    public void TheReading_IsOver_OnceNoAnnouncedEpisodeIsLeft()
    {
        Assert.False(ScannerCardText.WeatherReadingOver(Reading(), 899f));
        Assert.True(ScannerCardText.WeatherReadingOver(Reading(), 900f));

        // Without announced episodes the reading holds as long as the current weather.
        var calm = new WeatherForecast { Current = "clear", CurrentEndsInSeconds = 60f };
        Assert.False(ScannerCardText.WeatherReadingOver(calm, 59f));
        Assert.True(ScannerCardText.WeatherReadingOver(calm, 60f));
        Assert.False(ScannerCardText.WeatherReadingOver(new WeatherForecast(), 600f)); // nothing known to end: the linger rule decides
    }

    [Fact]
    public void TheSeasonLine_NamesTheWetOrDrySeasonOnce_InTheTropics()
    {
        Assert.Equal("Wet season (tropics)", ScannerCardText.SeasonLine(0.8f, En, "wet", "ui.season.tropics"));
        Assert.Equal("Regenzeit (Tropen)", ScannerCardText.SeasonLine(0.8f, De, "wet", "ui.season.tropics"));
        Assert.Equal("Wet season · Summer", ScannerCardText.SeasonLine(0.8f, En, "summer", string.Empty)); // no hemispheres
        Assert.Equal("Dry season", ScannerCardText.SeasonLine(0.2f, En, string.Empty, string.Empty)); // a world without seasons
    }

    [Fact]
    public void WithoutAFront_TheCardSaysSo_AndAComingEpisodeNeverReadsZeroSeconds()
    {
        var reading = Reading();
        reading.FrontDistance = -1f;
        Assert.Contains("No front nearby", ScannerCardText.WeatherLines(reading, 0f, En, string.Empty, string.Empty));
        Assert.Equal("1 s", ScannerCardText.Eta(0.2f, En));
        Assert.Equal("45 s", ScannerCardText.Eta(45f, En));
        Assert.Equal("10 min", ScannerCardText.Eta(600f, En));
    }

    [Fact]
    public void TheFinds_AreCountedByKind_MostCommonFirst_TiesInTheOrderOfTheNearestFind()
    {
        var kinds = ScannerCardText.FindsByKind(new ushort[] { 5, 7, 5, 9, 7, 5, 9 });
        Assert.Equal(new (ushort, int)[] { (5, 3), (7, 2), (9, 2) }, kinds);
        Assert.Empty(ScannerCardText.FindsByKind(null));
    }

    [Fact]
    public void TheCard_HasAtMostSixRowsOfFinds_TheLastOneForTwoOrMoreKinds()
    {
        Assert.Equal(0, ScannerCardText.KindsShown(0));
        Assert.Equal(6, ScannerCardText.KindsShown(6));
        Assert.Equal(5, ScannerCardText.KindsShown(7));
        Assert.Equal(5, ScannerCardText.KindsShown(10));
        Assert.Equal(string.Empty, ScannerCardText.MoreKindsLine(6, En));
        Assert.Equal("+2 more kinds", ScannerCardText.MoreKindsLine(7, En));
        Assert.Equal("+5 weitere Arten", ScannerCardText.MoreKindsLine(10, De));
    }

    [Fact]
    public void TheCountLine_ReadsNothing_AnExactCount_OrTheCappedCount()
    {
        Assert.Equal("Nothing in range", ScannerCardText.CountLine(0, false, En));
        Assert.Equal("12 deposits in range", ScannerCardText.CountLine(12, false, En));
        Assert.Equal("80+ Vorkommen in Reichweite", ScannerCardText.CountLine(80, true, De));
        Assert.Equal("Iron ore ×8", ScannerCardText.KindRow("Iron ore", 8));
    }

    [Fact]
    public void TheOilEcho_IsOneLineOnTheCard_RoundedLikeAHint()
    {
        Assert.Equal(string.Empty, ScannerCardText.OilLine(new OreScanResult(), 0f, 0f, En)); // a world without oil says nothing
        Assert.Equal("Oil echo: no oil pocket within 800 m.",
            ScannerCardText.OilLine(new OreScanResult { OilEcho = true, OilEchoRange = 800 }, 0f, 0f, En));

        var found = new OreScanResult { OilEcho = true, OilFound = true, OilEchoRange = 800 };
        Assert.Equal("Oil echo: a pocket about 420 m away, about 70 blocks down — the ping on your compass marks it.",
            ScannerCardText.OilLine(found, 423f, 70.4f, En));
        Assert.Equal("Oil echo: a pocket about 30 m away, at about your depth — the ping on your compass marks it.",
            ScannerCardText.OilLine(found, 30.4f, 1f, En));
        Assert.Equal("Oil echo: a pocket about 30 m away, about 5 blocks above you — the ping on your compass marks it.",
            ScannerCardText.OilLine(found, 30.4f, -5f, En));
    }

    [Fact]
    public void ACard_StaysWhileItsScannerIsInHand_AndLingers20SecondsAfter_NeverInTheSpaceView()
    {
        Assert.True(ScannerCardText.Shows(true, false, false, 20f));
        Assert.False(ScannerCardText.Shows(true, false, false, 20.1f));
        Assert.True(ScannerCardText.Shows(true, false, true, 500f));
        Assert.False(ScannerCardText.Shows(true, true, true, 0f));
        Assert.False(ScannerCardText.Shows(false, false, true, 0f));
    }

    [Fact]
    public void BothReadings_OpenTheirCards_NotTheToast()
    {
        string env = Script("GameBootstrap.Environment.cs");
        int start = env.IndexOf("private void OnWeatherForecast(", StringComparison.Ordinal);
        int end = env.IndexOf("private void ForgetScannerReadings()", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        Assert.DoesNotContain("LastMessage", env.Substring(start, end - start));
        Assert.Contains("Network.WorldResetReceived += _ => ForgetScannerReadings();", env);

        string ore = Script("OreScanView.cs");
        Assert.Contains("Game?.ShowOreScan(scan);", ore);
        Assert.DoesNotContain("ShowMessage", ore);

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("BuildScannerCards(root);", hud);
        Assert.Contains("RefreshScannerCards(loc);", hud);
        Assert.Contains("ScannerCardText.WeatherLines(", hud);
        Assert.Contains("ScannerCardText.CountLine(", hud);
    }
}
