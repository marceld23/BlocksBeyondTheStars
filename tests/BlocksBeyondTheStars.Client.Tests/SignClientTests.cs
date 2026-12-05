// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4249 — the client's half of the wooden signs: the poster mirror finds a sign by the cell it takes (and the picture
/// lookup ignores it), the aim march walks the ray cell by cell to the first sign before anything solid, and E at a sign
/// is an aimed thing of its own.
/// </summary>
public sealed class SignClientTests
{
    private const int Circumference = 6000;

    private static NetPoster Sign(int id, int x, int y, int z, int face, int dir = 0) => new()
    {
        Id = id,
        X = x,
        Y = y,
        Z = z,
        Face = face,
        W = 1,
        H = 1,
        Kind = PosterKinds.Sign,
        Text = "Hi",
        Dir = dir,
        Owner = "Ada",
    };

    [Fact]
    public void ASign_IsFoundByTheCellItTakes_HungOrStanding()
    {
        var store = new ClientPosters();
        store.Apply(new PosterAdded { Poster = Sign(1, 10, 5, 7, face: 3) });                   // on the −X face: cell (9, 5, 7)
        store.Apply(new PosterAdded { Poster = Sign(2, 20, 5, 7, face: SignFormat.TopFace, dir: 4) }); // on top: cell (20, 6, 7)
        Assert.Equal(2, store.SignCount);

        Assert.True(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(9, 5, 7), Circumference, out var hung));
        Assert.Equal(1, hung.Id);
        Assert.True(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(20, 6, 7), Circumference, out var standing));
        Assert.Equal(2, standing.Id);
        Assert.False(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(10, 5, 7), Circumference, out _)); // its wall
        Assert.False(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(20, 5, 7), Circumference, out _)); // its block
        Assert.False(store.TryFindSign("ship:ada", new Vector3i(9, 5, 7), 0, out _));

        // The picture lookup (E takes a picture down) never answers for a sign on the same face.
        Assert.False(store.TryFindAt(ClientPosters.WorldFrame, new Vector3i(10, 5, 7), 3, Circumference, out _));
    }

    [Fact]
    public void AcrossTheSeam_TheSignsSceneCellMatches()
    {
        var store = new ClientPosters();
        store.Apply(new PosterAdded { Poster = Sign(1, Circumference - 1, 5, 7, face: SignFormat.TopFace, dir: 2) });
        Assert.True(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(-1, 6, 7), Circumference, out _));
        Assert.False(store.TryFindSign(ClientPosters.WorldFrame, new Vector3i(-1, 6, 7), 0, out _));
        store.ClearWorld();
        Assert.Equal(0, store.SignCount);
    }

    [Fact]
    public void TheMarch_FindsTheFirstSign_BeforeAnythingSolid()
    {
        var sign = new Vector3i(3, 0, 0);
        var wall = new Vector3i(5, 0, 0);
        SignAimStep Step(Vector3i c) => c == sign ? SignAimStep.Hit : c == wall ? SignAimStep.Stop : SignAimStep.Pass;

        Assert.True(SignAim.FirstCell(0.5f, 0.5f, 0.5f, 1f, 0f, 0f, 6f, Step, out var hit));
        Assert.Equal(sign, hit);

        Assert.False(SignAim.FirstCell(0.5f, 0.5f, 0.5f, 1f, 0f, 0f, 2f, Step, out _));  // out of reach
        Assert.False(SignAim.FirstCell(6.5f, 0.5f, 0.5f, -1f, 0f, 0f, 9f, Step, out _)); // the wall comes first
        Assert.False(SignAim.FirstCell(0.5f, 0.5f, 0.5f, 0f, 0f, 0f, 9f, Step, out _));  // no direction
    }

    [Fact]
    public void TheMarch_VisitsEveryCellTheRayCrosses_ADiagonalOneToo()
    {
        var visited = new List<Vector3i>();
        SignAim.FirstCell(0.5f, 0.5f, 0.5f, 0.7071f, 0.7071f, 0f, 3f, c =>
        {
            visited.Add(c);
            return SignAimStep.Pass;
        }, out _);

        Assert.Equal(new Vector3i(0, 0, 0), visited[0]);
        for (int i = 1; i < visited.Count; i++)
        {
            var d = visited[i] - visited[i - 1];
            Assert.Equal(1, System.Math.Abs(d.X) + System.Math.Abs(d.Y) + System.Math.Abs(d.Z)); // face neighbours only
        }

        Assert.Contains(new Vector3i(2, 2, 0), visited);
    }

    [Fact]
    public void ASign_IsAnAimedThing_ThatOpensItsScreen_UnlessSomethingElseThereAnswers()
    {
        var f = new InteractFacts { AimedSign = true, TalkNear = true, NearDoor = true };
        Assert.Equal(InteractKind.AimedSign, InteractResolver.Resolve(f));
        Assert.True(InteractResolver.IsAimed(InteractKind.AimedSign));

        f.AimedPoster = true; // a picture on the wall beside it under the same crosshair cannot be, but the order is fixed
        Assert.Equal(InteractKind.AimedSign, InteractResolver.Resolve(f));

        f.UsableBlock = true;
        Assert.Equal(InteractKind.UseBlock, InteractResolver.Resolve(f));

        f.Clear();
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }
}
