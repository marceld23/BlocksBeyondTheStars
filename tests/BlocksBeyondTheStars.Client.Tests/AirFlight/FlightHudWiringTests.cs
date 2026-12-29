// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>What the pilot over a planet reads (#4794), and what the walker's display leaves to it. The scripts are read as text,
/// without comments and with every run of blanks as one.</summary>
public sealed class FlightHudWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    internal static string Code(params string[] files)
        => string.Join(" ", files.Select(f => Regex.Replace(Regex.Replace(
            File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", f)),
            "//[^\n]*", string.Empty, RegexOptions.None, RegexTimeout), @"\s+", " ", RegexOptions.None, RegexTimeout)));

    private static string Hud => Code("FlightHud.cs", "FlightHud.Layout.cs");

    /// <summary>The pad list and the rings hang on the canvas: it is never switched off, only the display's own group is.</summary>
    [Fact]
    public void TheCanvasStaysOn_AndOnlyTheOwnGroupGoes()
    {
        string hud = Hud;
        Assert.Contains("_canvas.sortingOrder = 11;", hud);
        Assert.Contains("public Transform Root => _canvas != null ? _canvas.transform : null;", hud);
        Assert.DoesNotContain("_canvas.enabled", hud);
        Assert.DoesNotContain("_canvas.gameObject.SetActive", hud);
        Assert.Contains("_group.transform.SetParent(root, false);", hud);
        Assert.Contains("_group.SetActive(show);", hud);
        Assert.Contains("Game.Airborne && !Game.MenuOpen && !GameBootstrap.HudHidden", hud);

        // Everything else hangs in the group, or it would stay behind a menu.
        Assert.Single(Regex.Matches(hud, @"SetParent\(root,", RegexOptions.None, RegexTimeout));
        Assert.DoesNotContain("SetParent(_canvas", hud);
    }

    /// <summary>A display that took a tap would swallow the pilot's stick.</summary>
    [Fact]
    public void NothingInIt_TakesATap()
    {
        string hud = Hud;
        Assert.Contains("UiHolo.AddPanel(rt, 0f, 0f, w, h, Dark).raycastTarget = false;", hud);
        Assert.DoesNotContain("raycastTarget = true", hud);
        Assert.DoesNotContain("AddButton", hud);
    }

    [Fact]
    public void NothingInIt_PulsesOrFlashes()
        => Assert.DoesNotMatch(new Regex(@"Mathf\.(Sin|PingPong|Repeat)|UiHolo\.(Flash|PlayReveal)|Time\.(time|unscaledTime)\b", RegexOptions.ExplicitCapture, RegexTimeout), Hud);

    /// <summary>Every sign has a drawing of its own: none is another one in a different colour.</summary>
    [Fact]
    public void EverySign_HasItsOwnShape()
    {
        string hud = Hud;
        foreach (string sign in new[] { "Wait", "Check", "Legs", "Cross" })
        {
            Assert.Contains($"case FlightSymbol.{sign}:", hud);
        }

        Assert.Contains("UiKit.Icon(\"map_pad\")", hud);
    }

    /// <summary>The keys come from the player's bindings, in the line's short form too, and touch shows none.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void TheKeysInTheLine_AreTokens(string language)
    {
        string hud = Hud;
        Assert.Contains("device == InputDeviceKind.Touch", hud);
        Assert.Contains("HudUi.PadLine(loc, _hintKey.Short ? \"ui.air.hint_short_pad\" : \"ui.air.hint_pad\")", hud);
        Assert.Contains("HudUi.ExpandKeyTokens(loc, loc.Get(_hintKey.Short ? \"ui.air.hint_short\" : \"ui.air.hint\"))", hud);
        var table = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", language + ".json")))!;
        foreach (string key in new[] { "ui.air.hint", "ui.air.hint_short", "ui.air.hint_pad", "ui.air.hint_short_pad" })
        {
            Assert.All(table[key].Split(" · "), part => Assert.StartsWith("{key:", part, StringComparison.Ordinal));
        }

        Assert.True(table["ui.air.hint_short"].Split(" · ").Length <= 4);
    }

    [Fact]
    public void TheWalkersKeys_RestInTheAir()
        => Assert.Contains("if (Game.SpaceViewActive || Game.Airborne || hintMode == ClientSettings.ControlsHintOff || device == InputDeviceKind.Touch) { return string.Empty; }",
            Code("HudUi.HintLine.cs"));

    /// <summary>The dial with north and the waypoint stays over a planet; only the way to the ship goes, for the pilot sits in it.</summary>
    [Fact]
    public void TheCompass_KeepsItsDial_AndLosesTheShip()
    {
        string code = Code("HudUi.Compass.cs");
        string refresh = code[code.IndexOf("private void RefreshCompass()", StringComparison.Ordinal)..];
        Assert.Contains("bool piloting = Game.SpaceViewActive && !Game.InEva;", refresh);
        Assert.Contains("var ship = Game.Airborne ? null : Game.ShipPosition;", refresh);
        Assert.Single(Regex.Matches(code, @"Game\.ShipPosition", RegexOptions.None, RegexTimeout));
        Assert.Contains("PlaceBlip(_compassWp, Game.Waypoint.HasValue,", refresh);
    }
}
