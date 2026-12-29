// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4797: the pad list belongs to nobody — the flight in space hands it a canvas and lands where it says. The Unity
/// scripts are read as text.</summary>
public sealed class LandingPadChooserWiringTests
{
    private static readonly string Chooser = ClientTestPaths.ScriptPartsText("LandingPadChooser");
    private static readonly string Space = ClientTestPaths.ScriptPartsText("SpaceView");

    /// <summary>The order of a pick (#3152, #3635): the destination, the light of the hour there, the message, the descent.</summary>
    [Fact]
    public void InSpace_APick_NotesTheDestination_ThenAsks_ThenDescends()
    {
        string pick = Method(Space, "private void LandOnPicked(PadPick p)");
        int at = -1;
        foreach (string step in new[]
                 {
                     "_landDestBody = p.BodyId;",
                     "NoteDescentPad(p.BodyId, p.X);",
                     "SendLeaveSpaceToBasePad(p.BodyId, p.CellX, p.CellY, p.CellZ);",
                     "SendLeaveSpace(p.BodyId, p.PadIndex);",
                     "BeginEarlyDescent();",
                 })
        {
            int next = pick.IndexOf(step, StringComparison.Ordinal);
            Assert.True(next > at, step);
            at = next;
        }
    }

    [Fact]
    public void InSpace_TheViewOwnsTheList()
    {
        Assert.Contains("Game.Views.PadChooser.Open(id, _landTargetName, _ui.transform, LandOnPicked, ForgetLandChoice, Game.Views.DiveRing?.WayDown(this, id));", Space);
        Assert.Contains("internal bool _confirmLand => Game != null && Game.Views.PadChooser is { IsOpen: true };", Space);
        string cruise = Method(Space, "private void UpdateCruise()");
        int hold = cruise.IndexOf("if (_confirmLand)", StringComparison.Ordinal);
        Assert.InRange(cruise.IndexOf("Game.Views.PadChooser.Tick();", StringComparison.Ordinal), hold, cruise.IndexOf("TryHelmExitKeys()", StringComparison.Ordinal));
        Assert.Contains("PadChooser?.Cancel();", Method(Space, "private void Exit()")); // the ship lost while choosing
        Assert.Contains("PadChooser?.Cancel();", Method(Space, "private void Enter()"));
    }

    /// <summary>The list asks the server for pads and nothing else: over a planet the same pick must not leave space.</summary>
    [Fact]
    public void TheList_NeverLands()
    {
        Assert.DoesNotContain("SendLeaveSpace", Chooser);
        Assert.DoesNotContain("BeginEarlyDescent", Chooser);
        Assert.DoesNotContain("SpaceView", Chooser);
        Assert.DoesNotContain("CreateCanvas", Chooser);
        string pick = Method(Chooser, "private void Pick(PadPick pick)");
        Assert.True(pick.IndexOf("Close();", StringComparison.Ordinal) < pick.IndexOf("picked?.Invoke(pick);", StringComparison.Ordinal));
    }

    /// <summary>The way down without a pad stands on the map and already on the panel that waits for the pads; the owner hears that no pad
    /// was chosen before the ship goes down.</summary>
    [Fact]
    public void FlyingDownOneself_IsOfferedInBothPanels()
    {
        Assert.Contains("AddWaysOut(panel, pw,", Method(Chooser, "private void ShowPadLoading()"));
        Assert.Contains("AddWaysOut(panel, pw,", Method(Chooser, "private void AddLandMapFooter("));
        string ways = Method(Chooser, "private void AddWaysOut(");
        Assert.Contains("if (_flyDown != null)", ways);
        Assert.Contains("Cancel);", ways);
        string fly = Method(Chooser, "private void FlyDown()");
        Assert.True(fly.IndexOf("Cancel();", StringComparison.Ordinal) < fly.IndexOf("flyDown?.Invoke();", StringComparison.Ordinal));
        Assert.Contains("_flyDown = null;", Method(Chooser, "private void Close()"));
        Assert.Contains("IsGasWorld: true", Chooser); // only decks to land on there
    }

    /// <summary>Over a planet the mouse and the keys fly the ship: only a menu takes them, and only for as long as the flight lasts.</summary>
    [Fact]
    public void OverAPlanet_TheListIsAMenu()
    {
        Assert.Contains("Game.SetMenuOwner(this, true);", Method(Chooser, "private void HoldCursor()"));
        string release = Method(Chooser, "private void ReleaseCursor()");
        Assert.Contains("Game.SetMenuOwner(this, false);", release);
        Assert.Contains("Game.SetCursorOwner(this, false);", release);
        Assert.Contains("if (IsOpen && _overPlanet && !Game.Airborne)", Chooser);
    }

    [Fact]
    public void TheLineAboutTheOldPads_StandsOnlyWhereAPadIsFree()
    {
        Assert.Contains("if (!anyFree || !AddOldPadsLine(panel, communal.Count, pw, ph))", Chooser);
        Assert.Contains("OldPadsLine.KeyFor(body.Kind, planet, !string.IsNullOrEmpty(planet?.CityWorld), communalPads)", Chooser);
    }

    internal static string Method(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, signature);
        int end = source.IndexOf("\n        }\n", start, StringComparison.Ordinal);
        return source[start..end];
    }
}
