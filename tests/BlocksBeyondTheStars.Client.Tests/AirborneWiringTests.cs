// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4794: the places in the large Unity classes where flying over a planet takes over. Each row says in which method the line
/// stands, after what and before what: a hook on the wrong side of its question is there and does nothing. The scripts are read
/// as text (the UI wiring guards' pattern), without comments and with every run of blanks as one.
/// </summary>
public sealed class AirborneWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static readonly Regex Comment = new("//[^\n]*", RegexOptions.None, RegexTimeout);

    private static readonly Regex Blanks = new(@"\s+", RegexOptions.None, RegexTimeout);

    private static string ScriptsDir => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Code(string file)
        => Blanks.Replace(Comment.Replace(File.ReadAllText(Path.Combine(ScriptsDir, file)), string.Empty), " ");

    [Theory]
    // The flight owns the player's frame before anything can hold the body.
    [InlineData("PlayerController.cs", "private void Update()", "TickRest();",
        "if (Game != null && Game.Views.AirFlight is { } air && air.RunFrame()) { return; }", "HoldBeforeSpawn();")]
    // In the air a snap of the server waits.
    [InlineData("PlayerController.cs", "private void TakeServerSnaps()", "_lastWorldEpoch = Game.WorldEpoch;", "if (TakeAirArrival()) { return; }", "Game.ServerSpawn.HasValue")]
    // T, K and U of the walker rest in the air.
    [InlineData("PlayerInteractions.cs", "private void Update()", "if (Game.SpaceViewActive)", "if (Game.Airborne) { return; }", "Game.StationName")]
    // The word travels with the join, and the flight's messages are heard before it.
    [InlineData("GameBootstrap.cs", "private void TickConnect()", "if (Network.Connected)", "Network.FliesOverPlanets = true;", "Network.Join(")]
    [InlineData("GameBootstrap.Knowledge.cs", "private void WireKnowledge()", "Network.StarMapReceived +=", "WireAirFlight();", "Network.CrewListReceived +=")]
    // A world begins on foot or in the air.
    [InlineData("GameBootstrap.cs", "private void OnWorldReset(", "LocationId = m.LocationId", "Air.OnWorldReset(m.Airborne); World.Measure.Reset(m.Airborne);", "WorldLoadStarted?.Invoke();")]
    // The land built ahead takes over; a way through the clouds ends with an ordinary change of world.
    [InlineData("GameBootstrap.cs", "private void OnWorldReset(", "LocationId = m.LocationId",
        "if (Views.FarLand is { } land) { land.OnWorldReset(LocationId); } else { FarView?.ResetWorld(); } if (!m.Airborne) { Views.Entry?.TurnBack(); }", "World.Clear();")]
    // A pilot over a planet is outdoors.
    [InlineData("GameBootstrap.Space.cs", "public bool InOpenCockpit", "Aboard", "public bool InCabin => ShipShelter.InCabin(Aboard, InOpenCockpit || Airborne);", "LandedShipCovers(")]
    // Everybody asks for the far view in effect, not for the setting.
    [InlineData("GameBootstrap.ChunkStreaming.cs", "EffectiveChunkDistances()", "float desktopCull", "if (FarViewBlocksNow <= 0 && FogActive)", "return (desktopCull,")]
    [InlineData("LandmarkSilhouetteView.cs", "private void Update()", "Game.PlayerPosition;", "Mathf.Max(RangeWithoutFarView, Game.FarViewBlocksNow);", "foreach (var e in _entries)")]
    // A climb holds the space view until its clouds are closed.
    [InlineData("SpaceView.cs", "private void Update()", "if (Game.InSpace && !_active)", "if (Game.Views.Entry is { HoldsSpaceView: true }) { return; }", "Transitions.ClaimDeparture()")]
    // A dive leaves the space view without a descent.
    [InlineData("SpaceView.cs", "private void Update()", "if (!Game.InSpace && !Game.AwaitingRespawnConfirm)",
        "|| _shipDestroyed || Game.Views.Entry is { OwnsSpaceExit: true }) { Exit();", "_phase = Phase.Landing;")]
    // A dive flies the ship, behind a menu too.
    [InlineData("SpaceView.Flight.cs", "private void UpdateCruise()", "CruiseBeforeTheGates();", "if (Game.Views.Entry is { OwnsFlight: true }) { EntryFly(); return; }", "if (!FlightInputAllowed")]
    // The ring sees where the ship wanted to go, before the planet pushes it back out.
    [InlineData("SpaceView.Flight.cs", "private Vector3 FlyCruiseStep(", "_ship.transform.localPosition + move;", "Game.Views.DiveRing?.Note(this, pos, fwd);", "foreach (var ob in _keepOut)")]
    // No loading screen over a dive.
    [InlineData("WorldLoadingOverlay.cs", "private void Update()", "_armed = false;", "if (Game != null && Game.Views.Entry is { OwnsWorldChange: true }) { return; }", "transitions.OwnsArrival")]
    // No lift-off film over a climb.
    [InlineData("TransitionDirector.cs", "public bool ClaimDeparture()", "{", "if (Game == null || Cover == null || Game.Views.Entry is { OwnsWorldChange: true }) { return false; }", "switch (_stage)")]
    // The struts follow the landing film and hear of the thump.
    [InlineData("TransitionDirector.Touchdown.cs", "private void UpdateTouchdown(", "_stand.transform.SetPositionAndRotation(",
        "Game.Views.LandingGear?.FollowTouchdown(_stand.transform, _stageTime, DescendSeconds);", "if (t >= 1f && !_impact)")]
    [InlineData("TransitionDirector.Touchdown.cs", "private void Impact()", "_impact = true;", "Game.Views.LandingGear?.Touched();", "private void FinishTouchdown()")]
    // The flight's components belong to every world, and the prompts and views after them find them.
    [InlineData("WorldRig.cs", "public static GameObject Build(", "AddTransitionsAndLoading(root, boot, cam);", "AddAirViews(shell, root, boot, cam, pc);", "AddMenuTouchAndRemotes(")]
    public void EveryHook_StandsBetweenItsNeighbours(string file, string method, string before, string hook, string after)
    {
        string code = Code(file);
        int start = code.IndexOf(method, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{file} has no {method}");

        int first = code.IndexOf(before, start, StringComparison.Ordinal);
        Assert.True(first >= 0, $"{file}, {method}: no '{before}'");

        int at = code.IndexOf(hook, first, StringComparison.Ordinal);
        Assert.True(at > first, $"{file}, {method}: '{hook}' does not follow '{before}'");

        int last = code.IndexOf(after, first + before.Length, StringComparison.Ordinal);
        Assert.True(last > at, $"{file}, {method}: '{hook}' does not stand before '{after}'");
    }

    /// <summary>Every view of the flight is created with the world and registered under its name.</summary>
    [Theory]
    [InlineData("AtmosphereEntry", "Entry")]
    [InlineData("FarLandApproach", "FarLand")]
    [InlineData("FarSightView", "FarSight")]
    [InlineData("AtmosphereFlight", "AirFlight")]
    [InlineData("FlyingShipView", "FlyingShips")]
    [InlineData("FlightHud", "FlightHud")]
    [InlineData("DiveRing", "DiveRing")]
    [InlineData("LandingPadChooser", "PadChooser")]
    [InlineData("LandingRingView", "LandingRing")]
    [InlineData("LandingGearView", "LandingGear")]
    [InlineData("AirRumble", "AirRumble")]
    public void EveryViewOfTheFlight_IsCreatedAndRegistered(string type, string name)
    {
        string rig = Code("WorldRig.Air.cs");
        var created = Regex.Match(rig, $@"var (?<local>\w+) = (?:root|pc\.gameObject)\.AddComponent<{type}>\(\); \k<local>\.Game = boot;", RegexOptions.ExplicitCapture, RegexTimeout);
        Assert.True(created.Success, $"WorldRig.Air.cs does not create {type}");
        Assert.Contains($"boot.Views.{name} = {created.Groups["local"].Value};", rig);
        Assert.Contains($"public {type} {name} {{ get => Live(", Code("RigViews.cs"));
    }

    /// <summary>"Nobody walks or holds anything now" is <c>Game.InVehicle</c>. Who asks for the speeder alone forgets the pilot over a
    /// planet; only what belongs to the speeder itself may.</summary>
    [Fact]
    public void NoNewFile_AsksForTheSpeederDirectly()
    {
        var allowed = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["GameBootstrap.Airborne.cs"] = 1,    // InVehicle itself
            ["GameBootstrap.PlayerState.cs"] = 1, // the server's word
            ["GameBootstrap.Structures.cs"] = 2,  // the property and its source
            ["HudUi.Speeder.cs"] = 1,             // the speeder's own display
            ["PlayerController.cs"] = 2,          // the speeder's frame, the debug line
            ["PlayerVehicleDrive.cs"] = 2,        // the driving itself
        };

        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
        {
            string file = Path.GetFileName(path);
            int count = Regex.Count(Comment.Replace(File.ReadAllText(path), string.Empty), @"\bInSpeeder\b", RegexOptions.None, RegexTimeout);
            if (count > 0)
            {
                found[file] = count;
            }
        }

        var wrong = found.Where(f => f.Value > allowed.GetValueOrDefault(f.Key)).Select(f => $"{f.Key}: {f.Value} times").ToList();
        Assert.True(wrong.Count == 0, "use Game.InVehicle instead of Game.InSpeeder in " + string.Join(", ", wrong));
        Assert.Contains("if (!Game.InVehicle && _seatCell is null", Code("PlayerController.cs")); // behind a menu the ship is not pulled down
        Assert.Contains("if (Game != null && !string.IsNullOrEmpty(Game.InSpeeder)) { DriveSpeederFrame();", Code("PlayerController.cs"));
    }

    /// <summary>The two questions that name the driven speeder itself ask for the flight beside it.</summary>
    [Fact]
    public void TheBinocularsAndTheActionsOnFoot_RestInTheAir()
    {
        Assert.Contains("|| Game.DrivenSpeeder != null || Game.Airborne)", Code("BinocularOptic.cs"));
        Assert.Contains("private bool OnFoot => Game != null && !Game.SpaceViewActive && Game.DrivenSpeeder == null && !Game.Airborne", Code("ContextActionsUi.cs"));
    }

    [Fact]
    public void APilot_IsOutdoors()
    {
        Assert.False(ShipShelter.InCabin(aboard: true, openCockpit: true));
        Assert.True(ShipShelter.InCabin(aboard: true, openCockpit: false));
    }

    /// <summary>What the server worked out for the struts reaches the model the views read.</summary>
    [Fact]
    public void TheStrutsOfAParkedShip_ReachTheModel()
        => Assert.Contains("GearLegs = m.GearLegs, GearCells = m.GearCells, GearLadder = m.GearLadder,", Code("GameBootstrap.Space.cs"));
}
