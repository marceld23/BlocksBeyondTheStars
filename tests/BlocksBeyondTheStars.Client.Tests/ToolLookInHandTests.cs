// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4912: a player's own tool look comes back whole in the hand, is held where the tool has its handle, keeps a drill's
/// turning bit, and goes when the player gives it up.</summary>
public sealed class ToolLookInHandTests
{
    private static readonly HeldItemShapes.Rgb Tint = new(0.5f, 0.6f, 0.7f);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>A painting of <paramref name="boxes"/> single cells.</summary>
    private static byte[] Cells(int boxes)
    {
        var v = new byte[ToolLook.VoxelCount];
        int placed = 0;
        for (int i = 0; i < v.Length && placed < boxes; i++)
        {
            int x = i % ToolLook.SizeX, z = (i / ToolLook.SizeX) % ToolLook.SizeZ, y = i / (ToolLook.SizeX * ToolLook.SizeZ);
            if (((x + y + z) & 1) == 0)
            {
                v[i] = (byte)(1 + (placed % 15));
                placed++;
            }
        }

        return v;
    }

    private static List<HeldItemShapes.Part> InHand(string look, string kind = "Drill")
        => HeldItemShapes.Parts(kind, Tint, ToolLook.ToParts(look), HeldItemShapes.LookParts)!;

    [Theory]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(256)]
    public void ASavedLook_ComesBackWholeInTheHand(int boxes)
    {
        var canvas = new ToolLookCanvasModel();
        string look = ToolLook.Compose(Cells(boxes), 0);
        Assert.True(canvas.Load(look));
        Assert.Equal(boxes, canvas.PartsUsed());
        Assert.Equal(boxes, InHand(canvas.Encode()).Count);
    }

    [Fact]
    public void AnOfficialModel_KeepsItsLimit()
    {
        var model = ToolLook.ToParts(ToolLook.Compose(Cells(40), 0));
        Assert.Equal(40, model.Count);
        Assert.Equal(HeldModelPart.MaxParts, HeldItemShapes.Parts("Gun", Tint, model)!.Count);
    }

    /// <summary>The preview shows a look over the budget too, down to the last cell.</summary>
    [Fact]
    public void TheBuiltModel_LeavesNothingOut()
    {
        Assert.Equal(ToolLook.VoxelCount, HeldItemShapes.LookParts);
        Assert.Contains("HeldItemShapes.Parts(kind.ToString(), rgb, model, own ? HeldItemShapes.LookParts : HeldModelPart.MaxParts)", Script("HeldItem.cs"));
        Assert.Contains("HeldItem.Build(Spin, kind, tint, null, _tool.Key, model)", Script("ToolLookEditor.cs"));
    }

    [Fact]
    public void AMeshOfManyBoxes_StaysInside16BitIndices()
    {
        const int roundedBox = 216, plainBox = 24; // HeldTextures: a cube's vertices with and without rounded edges
        Assert.True(HeldMeshBudget.Fits(Enumerable.Repeat(roundedBox, 303)));
        Assert.False(HeldMeshBudget.Fits(Enumerable.Repeat(roundedBox, 304)));
        Assert.True(HeldMeshBudget.Fits(Enumerable.Repeat(plainBox, ToolLook.VoxelCount))); // the fallback always fits
        Assert.Contains("if (plain || !HeldMeshBudget.Fits(Array.ConvertAll(round, mesh => mesh.vertexCount)))", Script("HeldItemMerge.cs"));
    }

    [Fact]
    public void OnlyABigLook_OnAWeakDevice_HasPlainEdges()
    {
        Assert.False(HeldMeshBudget.PlainEdges(HeldModelPart.MaxParts, fineHands: false)); // every official model
        Assert.True(HeldMeshBudget.PlainEdges(HeldModelPart.MaxParts + 1, fineHands: false));
        Assert.False(HeldMeshBudget.PlainEdges(ToolLook.MaxParts, fineHands: true));
    }

    /// <summary>The fist stays at the standard tool's handle whatever is painted, and shares no face with the painting.</summary>
    [Fact]
    public void TheHand_HoldsAPaintedTool_LikeTheToolItIs()
    {
        foreach (var item in TestContent.Shared.Items.Values.Where(i => i.Tool != null && i.HeldModel is { Count: > 0 }))
        {
            var standard = HeldItemShapes.Parts("Gun", Tint, item.HeldModel)!;
            var wanted = HeldHands.PalmCentre(HeldHands.Fist(HeldHands.FistPoint(standard)));
            foreach (string look in new[] { ToolLook.Compose(Cells(200), 0), ToolLookTemplate.From(standard).Look })
            {
                var painted = InHand(look);
                var hand = HeldHands.ForLook(HeldGrips.Fist, standard, painted);
                Assert.True(Vector3.Distance(wanted, HeldHands.PalmCentre(hand)) < 0.006f, item.Key);
            }
        }

        string held = Script("HeldItem.cs");
        Assert.Contains("HeldHands.ForLook(tag.Grip, standard, parts)", held);
        Assert.Contains("HeldOwnLook.Mark(holder, kind, rgb, official)", held);
    }

    /// <summary>A drill recoloured from its template: the bit's boxes are beside the axis, one per colour, and turn all the same;
    /// the housing does not.</summary>
    [Fact]
    public void APaintedDrill_TurnsItsBit()
    {
        var standard = HeldItemShapes.Parts("Drill", Tint)!; // housing to z 0.17, bit 0.15 .. 0.33, 9 cm wide
        var v = new byte[ToolLook.VoxelCount];
        void Fill(int x0, int x1, int y0, int y1, int z0, int z1, byte color)
        {
            for (int y = y0; y < y1; y++)
            {
                for (int z = z0; z < z1; z++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        v[ToolLook.IndexOf(x, y, z)] = color;
                    }
                }
            }
        }

        Fill(2, 6, 3, 7, 0, 6, 3);   // the housing, to z 0.14
        Fill(3, 4, 4, 6, 6, 11, 8);  // the bit's left half red …
        Fill(4, 5, 4, 6, 6, 11, 10); // … the right one yellow
        var painted = InHand(ToolLook.Compose(v, 0));
        Assert.Empty(HeldDrillBit.SpinParts(painted)); // by its own boxes it has none
        var bit = HeldDrillBit.SpinParts(painted, standard);
        Assert.Equal(2, bit.Count);
        Assert.All(bit, i => Assert.True(painted[i].Position.Z > 0.14f));

        Fill(5, 8, 5, 6, 8, 9, 2); // a handle sticks out beside the bit: it stands still
        Assert.Empty(HeldDrillBit.SpinParts(InHand(ToolLook.Compose(v, 0)), standard));

        string spin = Script("HeldSpin.cs");
        Assert.Contains("HeldDrillBit.SpinParts(shapes, HeldOwnLook.StandardOf(held.transform))", spin);
        Assert.Contains("_bit[i].localPosition = rot * _bitPos[i];", spin); // round the drill's axis, not its own
    }

    [Fact]
    public void TheDrillsOfTheGame_TurnTheirBit_WhenTheyAreRecolouredFromTheTemplate()
    {
        int turning = 0, drills = 0;
        foreach (var item in TestContent.Shared.Items.Values.Where(i => i.Tool?.Kind == ToolKind.Drill && i.HeldModel is { Count: > 0 }))
        {
            var standard = HeldItemShapes.Parts("Drill", Tint, item.HeldModel)!;
            if (HeldDrillBit.SpinParts(standard).Count == 0)
            {
                continue; // the wooden pickaxe
            }

            drills++;
            turning += HeldDrillBit.SpinParts(InHand(ToolLookTemplate.From(standard).Look), standard).Count > 0 ? 1 : 0;
        }

        Assert.True(turning * 2 >= drills, $"only {turning} of {drills} painted drills turn");
    }

    [Fact]
    public void OnASpacewalk_TheOwnLookIsInTheHandToo()
        => Assert.Contains("SetHeldItem(k, t, bk, key, Game.LocalToolLook(key),", Script("Viewmodel.cs"));

    [Fact]
    public void ALookThatWasNotSaved_SaysSo_WithBothNumbers()
    {
        string editor = Script("ToolLookEditor.cs");
        Assert.Contains("L(\"ui.toollook.not_saved\"), _model.PartsUsed(), ToolLook.MaxParts)", editor);
    }

    /// <summary>"Back to the standard look" reaches the server: what it still holds for the player and the settings no longer have
    /// is taken back on the next world entry, before the looks that are announced.</summary>
    [Fact]
    public void ALookGivenUp_IsTakenBackFromTheServer()
    {
        string gone = ToolLook.Compose(Cells(3), 0), kept = ToolLook.Compose(Cells(5), 0);
        using var repo = new MemoryWorldRepository(new SaveGamePaths(Path.Combine(Path.GetTempPath(), "bbts_toollook_none"), "toollook_sync"));
        string playerId;
        using (var first = new ClientServerHarness(TestContent.Shared, repository: repo))
        {
            first.Join("Painter");
            playerId = first.JoinAccepted!.PlayerId;
            first.Client.SendToolLook("titanium_drill", gone);
            first.Client.SendToolLook("machete", kept);
            Assert.True(first.PumpUntil(() => repo.LoadPlayer(playerId)?.ToolLooks.Count == 2));
        }

        using var second = new ClientServerHarness(TestContent.Shared, repository: repo);
        var settings = new Dictionary<string, string> { ["machete"] = kept };
        var sync = new ToolLookSync(() => second.JoinAccepted?.PlayerId, item => settings.GetValueOrDefault(item, string.Empty));
        sync.Follow(second.Client);
        sync.Follow(second.Client); // every frame, subscribed once
        second.Join("Painter");
        Assert.Equal(playerId, second.JoinAccepted!.PlayerId);
        Assert.True(second.PumpUntil(() => sync.Waiting > 0));
        sync.Announce(settings.Select(s => (s.Key, s.Value)));
        Assert.True(sync.Announced);
        Assert.Equal(2, sync.Waiting);

        Assert.True(sync.TryNext(out string item, out string model));
        Assert.Equal(("titanium_drill", string.Empty), (item, model)); // the removal goes first
        second.Client.SendToolLook(item, model);
        Assert.True(sync.TryNext(out item, out model));
        Assert.Equal(("machete", kept), (item, model));
        Assert.False(sync.TryNext(out _, out _));
        Assert.True(second.PumpUntil(() => repo.LoadPlayer(playerId)!.ToolLooks.Count == 1));
        Assert.Equal(kept, repo.LoadPlayer(playerId)!.ToolLooks["machete"]);
    }

    [Fact]
    public void AnotherPlayersLook_IsNeverTakenBack()
    {
        using var h = new ClientServerHarness(TestContent.Shared);
        h.Join("Painter");
        var sync = new ToolLookSync(() => "somebody_else", _ => string.Empty);
        sync.Follow(h.Client);
        h.Client.SendToolLook("machete", ToolLook.Compose(Cells(3), 0));
        for (int i = 0; i < 10; i++)
        {
            h.Tick();
        }

        Assert.Equal(0, sync.Waiting);
    }
}
