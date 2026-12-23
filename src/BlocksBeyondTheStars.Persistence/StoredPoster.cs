// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// One poster as it is stored (#4141, #4142): a camera photo hung flat on a wall. <see cref="Scope"/> is the frame it
/// lives in — a world's location id (world cells) or a ship's structure-edit store id (ship-local cells, so the poster
/// travels with the ship). <see cref="Id"/> is unique within its scope. The anchor (<see cref="X"/>, <see cref="Y"/>,
/// <see cref="Z"/>) and <see cref="Face"/> follow <c>PosterGeometry</c>; <see cref="Palette"/> and <see cref="Pixels"/>
/// follow <c>PosterFormat</c>. #4249: a sign is a row of <see cref="Kind"/> 1 with its <see cref="Text"/> and, standing, its
/// <see cref="Dir"/>; its size is 1 × 1 and its picture empty; #4258 adds its <see cref="Style"/> (wood or a holo colour). Also the row of the in-memory repository's snapshot.
/// </summary>
public sealed class StoredPoster
{
    public string Scope { get; set; } = string.Empty;
    public int Id { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public int Face { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public string Palette { get; set; } = string.Empty;
    public string Pixels { get; set; } = string.Empty;

    /// <summary>The player id of whoever hung it — what "the owner may take it down" and the wipe by name match.</summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>Display name of whoever hung it, as the client shows it.</summary>
    public string OwnerName { get; set; } = string.Empty;

    public long CreatedUnix { get; set; }

    /// <summary>#4249: 0 a picture, 1 a sign, … 4 a pinboard (<c>PosterKinds</c>). Rows written before signs read 0.</summary>
    public int Kind { get; set; }

    /// <summary>#4249: a sign's text (<c>SignFormat.Normalize</c>d); empty for a picture. #4585: a pinboard's whole content
    /// (<c>PinboardFormat</c>).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>#4249: the way a standing sign's text looks (a wall face number, 2..5); 0 otherwise.</summary>
    public int Dir { get; set; }

    /// <summary>#4258: a sign's look (<c>SignStyles</c>): 0 the wooden board, 1..5 a holo colour. #4584: a picture's
    /// frame (<c>PhotoFrameStyles</c>): 0 the bare poster. Rows written before holo signs read 0.</summary>
    public int Style { get; set; }

    /// <summary>A copy, so no caller aliases a repository's state.</summary>
    public StoredPoster Clone() => (StoredPoster)MemberwiseClone();
}
