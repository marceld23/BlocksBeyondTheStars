// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using BlocksBeyondTheStars.Shared.Content;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4749: the unlock banner says what was done, above the reward. The text is the achievement's own description, so every one of
/// them has to fit the banner in all 14 languages.
/// </summary>
public sealed class AchievementBannerTests
{
    /// <summary>What TextMeshPro adds per character and em to a bold HUD line (see StatusToastTextTests).</summary>
    private const float BoldTrackingEm = 0.085f;

    /// <summary>The smallest size a line may shrink to, as it looks at a HUD size of 100 %.</summary>
    private const float ReadableSize = 11.5f;

    /// <summary>The HUD sizes the settings offer (UiKit.UserScaleMin … UserScaleMax in steps of 0.1), and a phone's 125 %.</summary>
    private static readonly float[] HudSizes = { 0.8f, 0.9f, 1f, 1.1f, 1.2f, 1.25f, 1.3f, 1.4f, 1.5f, 1.6f };

    private readonly ITestOutputHelper _output;

    public AchievementBannerTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void TheBanner_SaysWhatWasDone()
    {
        var tables = Tables();
        Assert.Equal("Mine 10 blocks.", AchievementRewardText.WhatLine("first_blocks", k => Get(tables["en"], k)));
        Assert.Equal("Baue 10 Blöcke ab.", AchievementRewardText.WhatLine("first_blocks", k => Get(tables["de"], k)));

        // An achievement this client has no text for (another version's): no line, and never the raw key.
        Assert.Equal(string.Empty, AchievementRewardText.WhatLine("from_the_future", k => k));
        Assert.Equal(string.Empty, AchievementRewardText.WhatLine("from_the_future", k => "[" + k + "]"));
        Assert.Equal(string.Empty, AchievementRewardText.WhatLine("from_the_future", _ => string.Empty));

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("AchievementRewardText.WhatLine(key, Game.RewardText)", hud);
    }

    [Fact]
    public void EveryAchievement_HasItsText_AndFitsTheBanner_InEveryLanguage()
    {
        var failures = new List<string>();
        var smallest = new SortedDictionary<string, float>(StringComparer.Ordinal);
        foreach (var (locale, table) in Tables())
        {
            foreach (var achievement in TestContent.Shared.Achievements)
            {
                string what = AchievementRewardText.WhatLine(achievement.Key, k => Get(table, k));
                string reward = AchievementRewardText.RewardLine(achievement.Rewards, i => Get(table, $"item.{i}.name"), k => Get(table, k));
                if (what.Length == 0)
                {
                    failures.Add($"{achievement.Key} | {locale} | no description");
                    continue;
                }

                float widest = Math.Max(Width(what), Width(reward));
                foreach (float scale in HudSizes)
                {
                    foreach (var (screen, touch, canvasW) in Screens(scale))
                    {
                        var (centre, width) = AchievementBannerLayout.PlaceFor(widest, touch, canvasW);
                        float room = AchievementBannerLayout.TextWidth(width);
                        float size = AchievementBannerLayout.LineSize * Math.Min(1f, room / Width(what));
                        string where = $"{screen}, HUD {scale * 100f:0} %";
                        smallest[where] = Math.Min(smallest.GetValueOrDefault(where, AchievementBannerLayout.LineSize), size);

                        // A larger HUD draws the same units larger: what counts is the size on the screen.
                        float lineEnd = centre - (width / 2f) + AchievementBannerLayout.TextX + Math.Min(room, Width(what));
                        if (size * Math.Max(1f, scale) < ReadableSize || lineEnd > canvasW)
                        {
                            failures.Add($"{achievement.Key} | {locale} | {where} | {size:0.0} px, ends at {lineEnd:0} of {canvasW:0} | \"{what}\"");
                        }
                    }
                }
            }
        }

        foreach (var (where, size) in smallest)
        {
            _output.WriteLine($"{where}: smallest line {size:0.0} units");
        }

        Assert.True(failures.Count == 0, $"{failures.Count} text(s) do not fit the banner (say it in fewer words):\n" + string.Join("\n", failures.Take(40)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheLines_StandUnderEachOther_InsideTheBanner(int lines)
    {
        var rows = AchievementBannerLayout.RowsFor(lines);
        var texts = new List<(float Middle, float Size)>
        {
            (rows.Head + (AchievementBannerLayout.HeadH / 2f), AchievementBannerLayout.HeadSize),
            (rows.Name + (AchievementBannerLayout.NameH / 2f), AchievementBannerLayout.NameSize),
        };
        foreach (float top in new[] { rows.First, rows.Second }.Take(lines))
        {
            texts.Add((top + (AchievementBannerLayout.LineH / 2f), AchievementBannerLayout.LineSize));
        }

        // A glyph, accents and tails included, takes about its size in height.
        Assert.True(texts[0].Middle - (texts[0].Size / 2f) >= 4f);
        Assert.True(texts[^1].Middle + (texts[^1].Size / 2f) <= AchievementBannerLayout.Height - 4f);
        for (int i = 1; i < texts.Count; i++)
        {
            float gap = texts[i].Middle - texts[i - 1].Middle - ((texts[i].Size + texts[i - 1].Size) / 2f);
            Assert.True(gap >= 2f, $"line {i} stands {gap} under the one above it");
        }
    }

    [Fact]
    public void TheBanner_GrowsForALongLine_AroundItsUsualCentre()
    {
        Assert.Equal((768f, AchievementBannerLayout.Width), AchievementBannerLayout.PlaceFor(200f, TouchReservation.None, 1536f));
        var (centre, wide) = AchievementBannerLayout.PlaceFor(420f, TouchReservation.None, 1536f);
        Assert.Equal(768f, centre);
        Assert.True(AchievementBannerLayout.TextWidth(wide) >= 420f);
        Assert.Equal((768f, AchievementBannerLayout.MaxWidth), AchievementBannerLayout.PlaceFor(5000f, TouchReservation.None, 1536f));
        Assert.Equal((768f, AchievementBannerLayout.MaxWidth), AchievementBannerLayout.PlaceFor(5000f, TouchReservation.None, 0f)); // canvas not sized yet
    }

    /// <summary>At every HUD size, short line or long, the banner stands inside the canvas, right of the vitals and clear of the
    /// touch buttons beside it.</summary>
    [Fact]
    public void TheBanner_StaysInsideTheCanvas_AtEveryHudSize()
    {
        foreach (float scale in HudSizes)
        {
            foreach (var (screen, touch, canvasW) in Screens(scale))
            {
                foreach (float line in new[] { 0f, 5000f })
                {
                    var (centre, width) = AchievementBannerLayout.PlaceFor(line, touch, canvasW);
                    float left = centre - (width / 2f), right = centre + (width / 2f);
                    string what = $"{screen}, HUD {scale * 100f:0} %, line {line}: {left:0}..{right:0} of {canvasW:0}";
                    Assert.True(left >= AchievementBannerLayout.LeftEdge - 0.01f && right <= canvasW - AchievementBannerLayout.RightMargin + 0.01f, what);
                    Assert.InRange(width, AchievementBannerLayout.Width, AchievementBannerLayout.MaxWidth);
                    foreach (var control in touch.Controls)
                    {
                        bool beside = control.Bottom > AchievementBannerLayout.Top + AchievementBannerLayout.TouchRim
                            && control.Y < AchievementBannerLayout.Top + AchievementBannerLayout.Height;
                        Assert.False(beside && control.OverlapsX(left, right), what + $" runs under a button at {control.X:0}");
                    }
                }
            }
        }

        // The canvas width comes from the live HUD canvas.
        Assert.Contains("PlaceFor(hasWhat ? widest : 0f, HudZones.Touch, _canvas.rect.width)", ClientTestPaths.ScriptPartsText("HudBannerLines"));
    }

    /// <summary>A 16:9 screen with keys and one with touch, and a 4:3 tablet; with the width of the HUD canvas there.</summary>
    private static IEnumerable<(string Name, TouchReservation Touch, float CanvasW)> Screens(float scale)
    {
        yield return ("16:9", TouchReservation.None, TouchLayout.HudRefW / scale);
        var wide = TouchReservation.ForScreen(TouchCluster.OnFoot, 1920f, 1080f, scale);
        yield return ("16:9 touch", wide, wide.CanvasW);
        var tablet = TouchReservation.ForScreen(TouchCluster.OnFoot, 2048f, 1536f, scale);
        yield return ("4:3 touch", tablet, tablet.CanvasW);
    }

    private static string Get(Dictionary<string, string> table, string key) => table.TryGetValue(key, out var text) ? text : "[" + key + "]";

    private static float Width(string text)
        => text.EnumerateRunes().Sum(r => ((UiTextMeasure.Advance(r.Value) / 1000f) + BoldTrackingEm) * AchievementBannerLayout.LineSize);

    private static SortedDictionary<string, Dictionary<string, string>> Tables()
    {
        var tables = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(ClientTestPaths.DataDir(), "locales"), "*.json"))
        {
            tables[Path.GetFileNameWithoutExtension(file)] = ContentLoader.ParseLocaleTable(File.ReadAllText(file, Encoding.UTF8));
        }

        Assert.Equal(14, tables.Count);
        return tables;
    }
}
