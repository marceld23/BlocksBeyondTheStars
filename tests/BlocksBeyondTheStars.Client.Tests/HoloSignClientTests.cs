// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4258 — the client's half of the holo signs: the real <see cref="NetworkClient"/> puts one up with its colour against
/// the real server over the encoded wire, the poster mirror (<see cref="ClientPosters"/>) keeps the style the renderer and
/// the sign screen read, and a colour-only edit comes back to it.
/// </summary>
public sealed class HoloSignClientTests
{
    [Fact]
    public void TheMirror_KeepsASignsStyle()
    {
        var store = new ClientPosters();
        store.Apply(new PosterAdded { Poster = new NetPoster { Id = 1, X = 4, Y = 5, Z = 6, Face = 3, W = 1, H = 1, Kind = PosterKinds.Sign, Text = "Hi", Style = 4 } });
        Assert.True(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(3, 5, 6), 0, out var sign));
        Assert.Equal(4, sign.Style);
    }

    [Fact]
    public void AHoloSign_GoesUpWithItsColour_AndAColourOnlyEditComesBack()
    {
        var content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
        using var h = new ClientServerHarness(content, passObjects: false);
        var store = new ClientPosters();
        h.Client.PosterAddedReceived += store.Apply;
        h.Join("Signwright");
        string me = h.JoinAccepted!.PlayerId;
        var session = h.Server.Sessions.Values.Single(s => s.State.PlayerId == me);
        session.State.AboardShip = false;
        session.State.SuitEnergy = 100f;
        session.State.Inventory.Add("stone", 1, 64);
        session.State.Inventory.Add("holo_sign", 2, 16);
        var at = new Vector3f(0.5f, 201f, 0.5f); // up in the air, on the stone below
        session.State.Position = at;
        h.Server.PlaceBlock(me, 0, 200, 0, "stone");

        var cell = new Vector3i(0, 201, 0);
        h.Client.SendPlaceSign(string.Empty, 0, 200, 0, SignFormat.TopFace, 2, "Lab", 3);
        Assert.True(PumpAt(h, session, at, () => store.TryFindSign(ClientPosters.WorldFrame, cell, 0, out _)), "the sign never arrived");
        store.TryFindSign(ClientPosters.WorldFrame, cell, 0, out var sign);
        Assert.Equal((3, "Lab"), (sign.Style, sign.Text));
        Assert.Equal(1, session.State.Inventory.CountOf("holo_sign"));

        PumpAt(h, session, at, () => false, ticks: 25); // past the two-second pace
        h.Client.SendEditSign(string.Empty, sign.Id, "Lab", 5);
        Assert.True(PumpAt(h, session, at, () => store.TryGet(ClientPosters.WorldFrame, sign.Id, out var now) && now.Style == 5),
            "the colour never changed");
        Assert.Empty(h.Rejections);
    }

    /// <summary>Ticks while holding the player where the test put them (movement is the client's, and this one sends none).</summary>
    private static bool PumpAt(ClientServerHarness h, BlocksBeyondTheStars.GameServer.PlayerSession session, Vector3f at,
        System.Func<bool> until, int ticks = 30)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (until())
            {
                return true;
            }

            session.State.Position = at;
            h.Tick(0.1);
        }

        return until();
    }
}
