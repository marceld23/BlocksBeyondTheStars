// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4667 (a player on their first day: "the legend shows a rocket for my ship, on the map there is a ring"): your own ship is
/// the rocket on the map, in the legend, on the compass and on the flight radar, nothing else is, and the map draws it over
/// the pad it stands on. The scripts cannot load headless, so the drawing order is held as source text.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class MapSymbolsTests
{
    private static readonly string Scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string file) => File.ReadAllText(Path.Combine(Scripts, file));

    private static int At(string source, string what)
    {
        int at = source.IndexOf(what, StringComparison.Ordinal);
        Assert.True(at >= 0, "not found: " + what);
        return at;
    }

    [Fact]
    public void TheOwnShip_IsDrawnAfterEveryPad()
    {
        string map = Script("WorldMap.cs");
        int refresh = At(map, "private void Refresh()");
        int pads = At(map, "DrawLandingPads(poiLines);");
        int onTop = At(map, "DrawOnTop();");
        int end = map.IndexOf("private string WeatherToggleLabel()", refresh, StringComparison.Ordinal);
        Assert.True(refresh < pads && pads < onTop && onTop < end);
        Assert.DoesNotContain("Marker(", map[onTop..end]);         // nothing comes after it
        Assert.DoesNotContain("Game.ShipPosition", map);            // and the ship is not drawn anywhere before it

        string top = Script("WorldMap.OnTop.cs");
        int body = At(top, "private void DrawOnTop()");
        int trader = top.IndexOf("MarkerLabel(p.X, p.Z, p.Name, tcol);", body, StringComparison.Ordinal);
        int stations = top.IndexOf("foreach (var s in Game.Stations)", body, StringComparison.Ordinal);
        int ship = top.IndexOf("DrawOwnShip();", body, StringComparison.Ordinal);
        int player = top.IndexOf("MapSymbols.PlayerIcon", body, StringComparison.Ordinal);
        Assert.True(body < trader && trader < stations && stations < ship && ship < player, "trader, stations, own ship, player");
    }

    [Fact]
    public void AFarShip_IsPinnedToTheMapsBorder_LikeItsPad()
    {
        // The pad's ring was pinned there and the ship was not drawn at all: the ring without a rocket once more.
        string top = Script("WorldMap.OnTop.cs");
        string ship = top[At(top, "private void DrawOwnShip()")..];
        Assert.Contains("OwnShipCol, \"▣\", MapSymbols.OwnShipIcon, pinned: 28f);", ship);
        string marks = Script("WorldMap.Marks.cs");
        Assert.Contains("pinned: 22f);", marks[At(marks, "private void PadMarker(")..]);
        string view = Script("PlanetMapView.cs"); // #4799: the map moves its marks itself
        Assert.Contains("mark.PinnedScale > 0f && MapEdge.Pin(ref u, ref v);", view[At(view, "private void MoveMark(")..]);
    }

    [Theory]
    [InlineData(0.5f, 0.5f, 0.5f, 0.5f, false)] // where you stand
    [InlineData(0f, 1f, 0f, 1f, false)]         // just inside, in a corner
    [InlineData(1.5f, 0.5f, 0.97f, 0.5f, true)] // far to the east
    [InlineData(0.5f, -3f, 0.5f, 0.03f, true)]  // far to the south
    [InlineData(-1.5f, 2.5f, 0.03f, 0.97f, true)] // over a corner
    [InlineData(2.5f, 1.5f, 0.97f, 0.735f, true)] // the direction stays: half as far north as east
    public void MapEdge_PinsWhatIsOutside_InItsDirection(float u, float v, float expectedU, float expectedV, bool outside)
    {
        Assert.Equal(outside, MapEdge.Pin(ref u, ref v));
        Assert.Equal(expectedU, u, 3);
        Assert.Equal(expectedV, v, 3);
    }

    [Fact]
    public void TheRadarsMiddle_IsTheShipAtTheHelm_AndYouOnASpacewalk()
    {
        Assert.Equal(MapSymbols.OwnShipIcon, MapSymbols.RadarCentreIcon(onSpacewalk: false));
        Assert.Equal(MapSymbols.PlayerIcon, MapSymbols.RadarCentreIcon(onSpacewalk: true));
        string radar = Script("SpaceRadar.cs");
        Assert.Contains("ShowCentre(Game.InEva);", radar[At(radar, "private void LateUpdate()")..]);
        Assert.Contains("UiKit.Icon(MapSymbols.RadarCentreIcon(onSpacewalk));", radar);
        Assert.DoesNotContain("MapSymbols.OwnShipIcon", radar); // the rocket comes from the rule above alone
    }

    [Fact]
    public void Map_Legend_Compass_AndFlightChart_ShowTheSameRocket()
    {
        Assert.Contains("(MapSymbols.OwnShipIcon, \"ui.map.your_ship\", OwnShipCol),", Script("WorldMap.cs"));
        Assert.Contains("_compassShip = Blip(comp.transform, WorldMap.OwnShipCol, 18f, MapSymbols.OwnShipIcon);", Script("HudUi.Compass.cs"));
        Assert.Contains("UiKit.Icon(\"" + MapSymbols.OwnShipIcon + "\")", Script("SpaceMap.cs")); // the flight chart had it already
    }

    [Fact]
    public void ATrader_AndAHunterCamp_AreNoRockets()
    {
        const string giant = "map_mark_danger"; // #3676: nearly the camp's red, so the camp may not share its sign
        var icons = new[] { MapSymbols.OwnShipIcon, MapSymbols.TraderShipIcon, MapSymbols.HunterCampIcon, MapSymbols.PlayerIcon, MapSymbols.MissionBoardIcon, giant };
        Assert.Contains("GuardianGiantCol, \"" + giant + "\")", Script("WorldMap.GuardianGiants.cs"));
        Assert.Equal(icons.Length, icons.Distinct().Count());
        string folder = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons");
        Assert.All(icons, i => Assert.True(File.Exists(Path.Combine(folder, i + ".png")) && File.Exists(Path.Combine(folder, i + ".png.meta")), i));

        string map = Script("WorldMap.cs"), compass = Script("HudUi.Compass.cs");
        Assert.Contains("TraderShipPoi => (\"⚖\", TraderShipCol, MapSymbols.TraderShipIcon),", map);
        Assert.Contains("(MapSymbols.TraderShipIcon, \"ui.map.kind_trader_ship\", TraderShipCol),", map); // the legend explains it
        Assert.Contains("(MapSymbols.HunterCampIcon, \"ui.map.kind_hunter_camp\", HunterShuttleCol),", map);
        Assert.Contains("HunterShuttlePoi => (\"⚠\", HunterShuttleCol, MapSymbols.HunterCampIcon),", map);
        Assert.Contains("_compassTrader = Blip(comp.transform, WorldMap.TraderShipCol, 16f, MapSymbols.TraderShipIcon);", compass);
        Assert.Contains("_compassHunterCamp = Blip(comp.transform, WorldMap.HunterShuttleCol, 14f, MapSymbols.HunterCampIcon);", compass);
        Assert.DoesNotContain("\"map_ship\"", map);
        Assert.DoesNotContain("\"map_ship\"", compass);
    }

    [Fact]
    public void VegasHint_NamesTheSymbolTheCompassShows()
    {
        var loc = TestContent.Shared;
        Assert.Contains("rocket", loc.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.English).Get("vega.hint.ship_far"), StringComparison.Ordinal);
        Assert.Contains("Rakete", loc.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.German).Get("vega.hint.ship_far"), StringComparison.Ordinal);
        foreach (string key in new[] { "story.tutorial.b2.home.start", "story.tutorial.b2.home.hint_compass" }) // #4836: the training said "square"
        {
            Assert.Contains("rocket", loc.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.English).Get(key), StringComparison.Ordinal);
            Assert.Contains("Rakete", loc.CreateLocalizer(BlocksBeyondTheStars.Shared.Localization.GameLocale.German).Get(key), StringComparison.Ordinal);
        }
    }
}
