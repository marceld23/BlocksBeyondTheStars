// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// How the client reads the gear mask since #4917, guarded as source text: other players are dressed in the worn part only,
/// their lamp needs both lamp bits, and the titanium look is never read from the titanium bit alone. Plus the two questions
/// "does worn gear have a rocket / a wing". The mask itself is tested in <c>GearLookRoomTests</c>.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class GearMaskWiringTests
{
    private static string ScriptsDir => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string name) => File.ReadAllText(Path.Combine(ScriptsDir, name));

    [Fact]
    public void OtherPlayers_AreDressedInTheWornPart_AndTheStatesComeFromTheWholeMask()
    {
        string remotes = Script("RemotePlayers.cs");
        Assert.Contains("GearLook.Worn(m.Gear);", remotes);
        Assert.Matches(@"if \(worn != r\.Gear\)\s+\{\s+r\.Gear = worn;\s+r\.Avatar\.SetGear\(worn\);", remotes);
        Assert.DoesNotContain("SetGear(m.Gear)", remotes);
        Assert.Matches(@"bool lampOn = [\w.]+GearLook\.Has\(m\.Gear,\s+[\w.]+GearLook\.Lamp \| [\w.]+GearLook\.LampLit\);", remotes);
        Assert.Matches(@"Has\(m\.Gear, [\w.]+GearLook\.LyingInBed\)", remotes);
        Assert.Matches(@"Has\(m\.Gear, [\w.]+GearLook\.CarryingOverhead\)", remotes);
    }

    [Fact]
    public void NoScript_ReadsTitaniumFromTheBitAlone_OrTheGearFromTheSign()
    {
        foreach (string file in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            string name = Path.GetFileName(file);
            Assert.False(text.Contains("_gearMask >= 0", StringComparison.Ordinal), $"{name}: a mask with the bed bit is negative");
            foreach (string bit in new[] { "TitanHelmet", "TitanChest", "TitanLegs", "TitanBoots" })
            {
                int all = text.Split("GearLook." + bit).Length - 1;
                int asked = text.Split("GearLook.IsTitan(mask, GearLook." + bit + ")").Length - 1;
                Assert.True(all == asked, $"{name}: {bit} is also a style bit, ask GearLook.IsTitan");
            }
        }
    }

    [Fact]
    public void AnUnknownStyle_FallsBackToTheClassicPiece()
    {
        // Each slot draws the plain piece when its set builder knows no such style; every cube goes into _gear, which the next
        // change empties.
        string avatar = Script("PlayerAvatar.cs");
        Assert.Contains("!BuildHeadSet(GearLook.HeadStyle(mask))", avatar);
        Assert.Contains("!BuildChestSet(GearLook.ChestStyle(mask))", avatar);
        Assert.Contains("!BuildLegsSet(GearLook.LegsStyle(mask))", avatar);
        Assert.Contains("!BuildBootsSet(GearLook.BootsStyle(mask))", avatar);
        string sets = Script("PlayerAvatar.GearSets.cs");
        Assert.Equal(2, sets.Split("default:\n                    return false;").Length - 1);
        Assert.Matches(@"if \(style != GearLook\.StyleGuardian\)\s+\{\s+return false;", sets);
        Assert.Matches(@"if \(style != GearLook\.StyleRessaw \|\| _kneeL == null \|\| _kneeR == null\)\s+\{\s+return false;", sets);
    }

    [Fact]
    public void TheWornRocketAndWing_AreAskedFromTheWornSlots()
    {
        var content = TestContent.Shared;
        foreach (var (item, thrust, wing) in new[] { ("jetpack", true, false), ("glider", false, true), ("helmet", false, false) })
        {
            var state = new PlayerClientState();
            Assert.False(state.WearsThrust(content) || state.WearsWing(content));
            state.OnInventory(new InventoryUpdate { Equipment = new[] { new NetItemStack { Slot = 4, Item = item, Count = 1 } } }, false, content, (_, _) => true);
            Assert.Equal((thrust, wing), (state.WearsThrust(content), state.WearsWing(content)));
            Assert.Equal((thrust, wing), (state.WearsThrust(null), state.WearsWing(null))); // before the content is there

            // The answer is kept until the worn gear changes: every player in the air asks in every frame.
            long before = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(state.WearsThrust(content) == thrust && state.WearsWing(content) == wing);
            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
            state.OnInventory(new InventoryUpdate { Equipment = Array.Empty<NetItemStack>() }, false, content, (_, _) => true);
            Assert.False(state.WearsThrust(content) || state.WearsWing(content), item + " is off again");
        }
    }
}
