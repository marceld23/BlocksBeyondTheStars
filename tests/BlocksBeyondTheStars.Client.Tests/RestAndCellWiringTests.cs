// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Unity half of "others see you lying in bed" (#4573) and of the energy cells (#4574), guarded as source text, plus the
/// two values that cross the wire for it. The rules themselves are tested on the server (<c>BedRestTests</c>,
/// <c>EnergyCellTests</c>).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RestAndCellWiringTests
{
    private static string Script(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts" }
            .Concat(path).ToArray()));

    [Fact]
    public void LyingDown_CrossesTheWire_AndReadsAsStandingUpToAnOlderServer()
    {
        var intent = Assert.IsType<SetSeatedIntent>(NetCodec.Decode(NetCodec.Encode(new SetSeatedIntent { Lying = true, HasCell = true, X = -3, Y = 7, Z = 12 })));
        Assert.True(intent.Lying);
        Assert.False(intent.Active);
        Assert.Equal((-3, 7, 12), (intent.X, intent.Y, intent.Z));

        var seen = Assert.IsType<PlayerPresence>(NetCodec.Decode(NetCodec.Encode(new PlayerPresence { PlayerId = "p", Gear = GearLook.LyingInBed | GearLook.SpringBoots })));
        Assert.True(GearLook.Has(seen.Gear, GearLook.LyingInBed)); // the sign bit survives
        Assert.True(GearLook.Has(seen.Gear, GearLook.SpringBoots));
    }

    [Fact]
    public void TheOwnRest_IsReported_AndShownInTheThirdPersonView()
    {
        string rest = Script("PlayerController.Rest.cs");
        Assert.Contains("Game.Network?.SendLieDown(cell.x, cell.y, cell.z, untilMorning);", rest);
        Assert.Contains("Avatar.SetVisible(ThirdPerson);", rest);
        Assert.Contains("InputMap.Down(InputAction.ToggleThirdPerson)", rest);
        Assert.Contains("Avatar?.LayInBed(middle, _restPlace.HeadYawDegrees);", rest);
        Assert.Contains("Remotes.AnyLyingOn(cell.x, cell.y, cell.z) || Remotes.AnyLyingOn(other.x, other.y, other.z)", rest);

        // Getting up tells the server and takes the figure out of the lying pose, however the rest ended.
        int up = rest.IndexOf("private void PutRestBodyBack()", StringComparison.Ordinal);
        Assert.Contains("SendSetSeated(false)", rest.Substring(up, 700));
        Assert.Contains("Avatar.SetLying(false);", rest.Substring(up, 700));
        Assert.Matches(@"_restCell = null;\s+PutRestBodyBack\(\);", rest);
    }

    [Fact]
    public void ASleepingFriend_IsLaidIntoTheBed_WithoutSlidingThere()
    {
        string remotes = Script("RemotePlayers.cs");
        int lying = remotes.IndexOf("ShowLying(r, ", StringComparison.Ordinal);
        int push = remotes.IndexOf("r.Interp.Push(Time.timeAsDouble, r.Reported", StringComparison.Ordinal);
        Assert.InRange(lying, 1, push); // the old way there is dropped before the new place comes in
        Assert.Matches(@"if \(r\.Lying\)\s+\{\s+r\.Avatar\.LayInBed\(scene, yaw\);", remotes);
        Assert.Contains("r.Interp = new RemoteEntityInterpolator(InterpolationDelay);", Script("RemotePlayers.Feel.cs"));
        Assert.Contains("LayInBed(", Script("NpcView.cs")); // one placement for all three figures
    }

    /// <summary>#4574: hand, backpack and action ring use an item up in one place, which asks the shared rules.</summary>
    [Fact]
    public void AnEnergyCell_IsUsedFromTheHand_TheBackpackAndTheRing()
    {
        string interact = Script("PlayerController.Interact.cs");
        Assert.Contains("ConsumableRules.IsUsedFromTheHand(hdef)", interact);
        Assert.Contains("ConsumableRules.SuitTakesEnergy(game.SuitEnergy, game.SuitEnergyMax)", interact);
        Assert.Contains("ConsumableRules.IsEnergyCell(def)", Script("CraftingTechShipUI.Inventory.cs"));
        Assert.Contains("PlayerController.UseUp(Game, item, def)", Script("CraftingTechShipUI.Inventory.cs"));
        Assert.Contains("ConsumableRules.IsEnergyCell(HeldItemDef())", Script("HotbarActionUi.cs"));
        Assert.Contains("PlayerController.UseUp(Game, _item, HeldItemDef())", Script("HotbarActionUi.cs"));
    }

    /// <summary>The button borrowed the medicine's word at first: "Einnehmen" on a battery. Both buttons ask one rule now, and
    /// its word for a cell is there in every language.</summary>
    [Fact]
    public void AnEnergyCell_IsUsed_NotTaken()
    {
        Assert.Contains("ConsumableRules.IsEnergyCell(def) ? \"ui.use.block\" : \"ui.bio.use\";", Script("PlayerController.Interact.cs"));
        Assert.Contains("L(PlayerController.UseUpLabelKey(def))", Script("CraftingTechShipUI.Inventory.cs"));
        Assert.Contains("L(PlayerController.UseUpLabelKey(HeldItemDef()))", Script("HotbarActionUi.cs"));
        Assert.DoesNotContain("\"ui.bio.use\"", Script("CraftingTechShipUI.Inventory.cs"));
        Assert.DoesNotContain("\"ui.bio.use\"", Script("HotbarActionUi.cs"));

        string locales = Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales");
        foreach (string file in Directory.GetFiles(locales, "*.json"))
        {
            Assert.Matches("\"ui\\.use\\.block\": \"[^\"]+\"", File.ReadAllText(file));
        }

        Assert.Contains("\"ui.use.block\": \"Benutzen\"", File.ReadAllText(Path.Combine(locales, "de.json")));
    }
}
