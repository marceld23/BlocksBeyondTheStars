// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4799: the planet map is built once and only moved after that, leaves nothing behind, and tells a drag from a click.
/// The Unity scripts are read as text.</summary>
public sealed class PlanetMapViewWiringTests
{
    private static readonly string Map = ClientTestPaths.ScriptPartsText("WorldMap");
    private static readonly string View = ClientTestPaths.ScriptPartsText("PlanetMapView");
    private static readonly string Fog = ClientTestPaths.ScriptPartsText("PlanetMapFog");

    private static string Method(string source, string signature) => LandingPadChooserWiringTests.Method(source, signature);

    /// <summary>Every wheel notch used to build the whole screen again, picture and all.</summary>
    [Fact]
    public void TheScreen_IsBuiltOncePerOpening()
    {
        Assert.Single(Regex.Matches(Map, @"(?<![A-Za-z.])Build\(\);", RegexOptions.None, TimeSpan.FromSeconds(2)));
        Assert.Contains("Build();", Method(Map, "private void Open()"));
        foreach (string move in new[] { "public void OnScroll(", "public void OnDrag(", "private void ZoomAt(", "private void MoveLayers()", "private void MoveMark(" })
        {
            Assert.DoesNotContain("new Texture2D", Method(View, move));
            Assert.DoesNotContain("WorldMinimap.Request", Method(View, move));
        }
    }

    [Fact]
    public void EveryTextureMadeHere_IsDestroyed()
    {
        Assert.Contains("private void OnDestroy() => ReleaseLayers();", View);
        string release = Method(View, "private void ReleaseLayers()");
        Assert.Equal(2, Regex.Matches(View, "new Texture2D", RegexOptions.None, TimeSpan.FromSeconds(2)).Count);
        Assert.Contains("Destroy(_landTex);", release);
        Assert.Contains("Destroy(_weatherTex);", release);
        Assert.DoesNotContain("Destroy(_picture", View); // the planet's picture belongs to WorldMinimap
        Assert.Single(Regex.Matches(Fog, "new Texture2D", RegexOptions.None, TimeSpan.FromSeconds(2)));
        Assert.Contains("Destroy(_dots);", Method(Fog, "protected override void OnDestroy()"));
        Assert.DoesNotContain("new Texture2D", Map);
    }

    [Fact]
    public void OnlyHighAndMedium_AskForTheLargePicture()
    {
        Assert.Contains("PictureWidth(FlightTier tier) => tier == FlightTier.Desktop ? 1000 : 512;", View);
        Assert.Contains("private const int CoarseWidth = 256;", View); // the first look, at once
        Assert.Contains("Of(PictureWidth(_game.FlightTier))", View);
    }

    [Fact]
    public void ADrag_SetsNoWaypoint_AndNeitherDoTwoFingers()
    {
        string click = Method(View, "public void OnPointerClick(");
        Assert.Contains("e.dragging || _dragging || _pinching", click);
        Assert.Contains("(e.position - e.pressPosition).sqrMagnitude > limit * limit", click);
        Assert.Contains("private const float ClickPixels = 8f;", View);
        Assert.DoesNotContain("Picked", Method(View, "public void OnDrag("));
        Assert.DoesNotContain("Input.GetMouseButtonDown", Map);
    }

    [Fact]
    public void TheShip_IsNotOnTheMap_WhileItFlies()
    {
        Assert.Contains("private bool ShipStandsHere => Game.ShipPosition.HasValue && !Game.Airborne;", Map);
        Assert.Contains("if (!ShipStandsHere)", Method(Map, "private void DrawOwnShip()"));
        Assert.Contains("_toShip.interactable = ShipStandsHere;", Method(Map, "private void Refresh()"));
        Assert.Contains("_view.Move(_you, Game.PlayerPosition.x, Game.PlayerPosition.z);", Method(Map, "private void WatchOpenMap()"));
    }

    [Fact]
    public void APlaceSeenFromTheAir_IsAQuestionMark_WithoutAName()
    {
        Assert.Contains("(\"?\", UiKit.CyanDim, \"map_mark_question\")", Map);
        Assert.Contains("L(\"ui.map.unknown_place\")", Method(Map, "private void ListUnknownPlaces("));
        Assert.True(File.Exists(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", "map_mark_question.png")));
        Assert.Contains("Network.SeenFromAirDataReceived += m => _knowledge.OnSeenFromAir(m);", ClientTestPaths.ScriptPartsText("GameBootstrap"));
    }

    /// <summary>Inside a menu the triggers' mine and place are silent, so the map asks for them by themselves.</summary>
    [Fact]
    public void APad_MovesZoomsAndMarks_WithoutItsButtonsMeaningSomethingElse()
    {
        string keys = Method(View, "private void KeysAndSticks(");
        foreach (string control in new[] { "InputMap.PadScrollX()", "InputMap.PadScrollY()", "InputMap.PadDpadY() + InputMap.PadMenuTriggers()", "InputMap.Down(InputAction.Interact)" })
        {
            Assert.Contains(control, keys);
        }

        Assert.DoesNotContain("PadTriggerMineHeld", View);
        Assert.Contains("!UiKit.TextFieldFocused()", Method(View, "private void Update()")); // a marker's name is typed on the same screen
    }

    /// <summary>A button row that ends inside the panel: 840 wide from x 1010.</summary>
    [Fact]
    public void TheButtons_FitTheirRow_AndTheHintFollowsTheDevice()
    {
        var row = Regex.Matches(Map, @"UiKit\.AddFitButton\(root, ix(?: \+ (?<x>\d+))?, buttonsY, (?<w>\d+), 50,", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));
        Assert.Equal(6, row.Count);
        int end = 0;
        foreach (Match button in row)
        {
            int x = button.Groups["x"].Success ? int.Parse(button.Groups["x"].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
            Assert.True(x >= end, button.Value);
            end = x + int.Parse(button.Groups["w"].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.InRange(end, 1, 840);
        foreach (string key in new[] { "ui.map.to_me", "ui.map.to_ship", "ui.map.whole", "ui.map.pan_hint", "ui.map.pan_hint_touch", "ui.map.pan_hint_pad", "ui.map.fog_legend" })
        {
            Assert.Contains("\"" + key + "\"", Map);
        }
    }
}
