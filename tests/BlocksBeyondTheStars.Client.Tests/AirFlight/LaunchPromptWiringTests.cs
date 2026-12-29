// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4798: from the question in the cockpit to the lift-off and up into orbit. The Unity scripts are read as text.</summary>
public sealed class LaunchPromptWiringTests
{
    private static readonly string Prompt = ClientTestPaths.ScriptPartsText("LaunchPrompt");

    private static readonly string Start = ClientTestPaths.ScriptPartsText("SelfStart");

    private static readonly string Ring = ClientTestPaths.ScriptPartsText("ClimbRing");

    private static readonly string Flight = ClientTestPaths.ScriptPartsText("AtmosphereFlight");

    private static string Method(string text, string signature) => LandingPadChooserWiringTests.Method(text, signature);

    private static void InOrder(string text, params string[] steps)
    {
        int at = -1;
        foreach (string step in steps)
        {
            int next = text.IndexOf(step, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, step);
            at = next;
        }
    }

    [Fact]
    public void EAndEnter_GoIntoOrbit_EscOnlyPutsTheQuestionAway()
    {
        string update = Method(Prompt, "private void Update()");
        InOrder(update, "KeyGraceSeconds", "InputMap.Down(InputAction.Interact)", "Confirm();", "InputMap.Down(InputAction.UiCancel)", "MarkMenuInputHandled();", "Close();");
        Assert.DoesNotContain("Decline();", update);
        Assert.Contains("SendEnterSpace();", Method(Prompt, "private void Confirm()"));
        Assert.Contains("_onDecline?.Invoke();", Method(Prompt, "private void Decline()")); // the map, as before
        Assert.Contains("enter && !AnotherButtonIsSelected()", update); // Enter presses what the arrow keys chose
    }

    [Fact]
    public void TheThirdButton_AsksForTheLiftOff_OnlyWhereTheServerAllowsIt()
    {
        Assert.Contains("StartQuestion.Of(Game.CanFlyOverPlanets, BodyAllowsFlight())", Prompt);
        Assert.Contains("AtmosphereFlightRules.CanDiveInto(", Prompt);
        InOrder(Method(Prompt, "private void FlySelf()"), "Close();", "AirFlight.AskLiftOff();");
        Assert.DoesNotContain("\"ui.launch.yes\"", Prompt); // orbit is called orbit, with two buttons too
        InOrder(Method(Prompt, "public bool TryOffer("), "\"ship_interior\"", "Route: AirRoute.PadToAir", "return true;", "_overlay.SetActive(true);",
            "Game.SetMenuOwner(this, true);");
    }

    /// <summary>The Enter that presses "Fly yourself" must not open the chat: it would hold the controls of the ship that lifts off.</summary>
    [Fact]
    public void TheKeyThatAnswers_OpensNoChat()
    {
        foreach (string answer in new[] { "Confirm", "FlySelf", "Decline" })
        {
            InOrder(Method(Prompt, $"private void {answer}()"), "TakeKeyPress();", "Close();");
        }

        Assert.Contains("private void TakeKeyPress() => Game?.MarkMenuInputHandled();", Prompt);
        Assert.Contains("!Game.MenuInputHandledThisFrame", Method(ClientTestPaths.ScriptPartsText("ChatUi"), "private void HandleKeys()"));
    }

    [Fact]
    public void AskingForALiftOff_TakesEverythingBack_WhenNobodyLiftsOff()
    {
        InOrder(Method(Start, "internal void Ask()"), "BeginLiftOff();", "Route != AirRoute.PadToAir", "return;", "Measure.SetFlying(true,", "SendLiftOff();", "_dark.Close(FxKit.ReduceFlashes);");
        InOrder(Method(Start, "private void WatchAnswer()"), "if (Game.Airborne)", "_dark.Cut(FxKit.ReduceFlashes);", "Route: AirRoute.PadToAir", "Measure.SetFlying(false,", "_dark.Open();");
        Assert.Contains("Destroy(_frame.gameObject);", Method(Start, "private void OnDestroy()"));
    }

    /// <summary>The lift-off runs once per word of the server, and hands its speed to the model.</summary>
    [Fact]
    public void TheLiftOff_BeginsWithTheServersWord_AndHandsOver()
    {
        string drive = Method(Flight, "private bool DriveLiftOff(");
        InOrder(drive, "_liftOffSerial != Game.Air.PoseSerial", "Game.Air.Source == AirborneSources.LiftOff ? new LiftOffRun(", "_liftOff.Step(_pose, input, dt)",
            "if (_liftOff.Over)", "_model.Rising(_liftOff.Climb);", "return false;", "if (dt > 0f)", "FxCamera.Hold(", "return true;");
        Assert.DoesNotContain("deltaTime", drive);
    }

    /// <summary>The ring is a sign: it is there before anybody pushes, gone behind a menu, and leads to the place over the land.</summary>
    [Fact]
    public void TheSignAtTheTop_LeadsIntoOrbit()
    {
        InOrder(Method(Flight, "private void TickClimb("), "!OnOwnPath && !Landing", "Entry.Route != AirRoute.AirToSpace",
            "Game.Air.Ceiling - AtmosphereFlightRules.ClimbBand", "_climbRing.Step(", "Entry.BeginClimb(OrbitPoint.Above(");
        string late = Method(Ring, "private void LateUpdate()");
        InOrder(late, "_frame != Time.frameCount", "_offered = false;", "GameBootstrap.HudHidden", "_widget.Show(_ring.Fill", "_widget.Hide();");
        Assert.DoesNotContain("Fill > 0f", late);
        Assert.Contains("\"ui.air.climb_ring\"", Ring);
        Assert.Contains("new PressRing(patience: 0f)", Ring);
    }
}
