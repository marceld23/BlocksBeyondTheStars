// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// One poster as the client shows it (#4138): a camera photo hung flat on a wall. A poster is an entity of its own,
/// not a block — it lies on the faces of the blocks behind it and occupies no cell. Its place and its picture are
/// described by <c>PosterGeometry</c> and <c>PosterFormat</c> (Shared). Server-authoritative: the server owns
/// where it hangs, whose it is and when it comes off; the client only mirrors it.
/// </summary>
public sealed class NetPoster
{
    /// <summary>Id, unique within its frame (a world, or one ship).</summary>
    public int Id { get; set; }

    /// <summary>The anchor: the backing cell at the bottom-left as seen from the front — a world cell, or a
    /// ship-local cell when the list's frame names a ship.</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>The wall face it lies on (2 = +X, 3 = −X, 4 = +Z, 5 = −Z).</summary>
    public int Face { get; set; }

    /// <summary>Size in block faces.</summary>
    public int W { get; set; }
    public int H { get; set; }

    /// <summary>32 colours, six hex digits each.</summary>
    public string Palette { get; set; } = string.Empty;

    /// <summary>One symbol per pixel, row 0 at the top, <c>W·64 × H·64</c> symbols.</summary>
    public string Pixels { get; set; } = string.Empty;

    /// <summary>Display name of whoever hung it.</summary>
    public string Owner { get; set; } = string.Empty;
}

/// <summary>
/// The posters of one frame (server → client), in pages: a poster is some kilobytes of text, the browser path has
/// neither compression nor binary fields, and a single message must stay far below the 1 MiB cap.
/// </summary>
public sealed class PosterList
{
    /// <summary>Empty for the world the client is in; otherwise the structure id of a landed ship, whose posters
    /// are in ship-local cells.</summary>
    public string Frame { get; set; } = string.Empty;

    public NetPoster[] Posters { get; set; } = System.Array.Empty<NetPoster>();

    /// <summary>True on the FIRST page of a full list: the client forgets the posters it has for this frame.</summary>
    public bool Reset { get; set; }

    /// <summary>True on the last page (also on the single empty page of a frame without posters).</summary>
    public bool Final { get; set; }
}

/// <summary>A poster was hung (server → client, to everyone who sees its frame).</summary>
public sealed class PosterAdded
{
    public string Frame { get; set; } = string.Empty;
    public NetPoster Poster { get; set; } = new();
}

/// <summary>A poster came off — taken down, its wall gone, built over, or wiped (server → client).</summary>
public sealed class PosterRemoved
{
    public string Frame { get; set; } = string.Empty;
    public int Id { get; set; }
}

/// <summary>
/// "Hang this picture here" (client → server). The client has already turned a photo into the poster format and
/// found an anchor that fits; the server checks everything again — the world rule, the payload, reach, the wall,
/// what is in front of it, protection, the cap — before it consumes the blank poster.
/// </summary>
public sealed class PlacePosterIntent
{
    /// <summary>Empty for the world; otherwise the structure id of the player's landed ship.</summary>
    public string Frame { get; set; } = string.Empty;

    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public int Face { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public string Palette { get; set; } = string.Empty;
    public string Pixels { get; set; } = string.Empty;
}

/// <summary>"Take this poster down" (client → server). The blank poster goes back into the inventory.</summary>
public sealed class RemovePosterIntent
{
    public string Frame { get; set; } = string.Empty;
    public int Id { get; set; }
}
