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

    /// <summary>#4249: 0 a picture, 1 a wooden sign (<c>PosterKinds</c>). A sign is 1 × 1 with no picture: it hangs on the
    /// wall face <see cref="Face"/> of the anchor block or, with <see cref="Face"/> 0, stands on top of it. A client from
    /// before signs reads 0 and fails to decode the empty picture, so it draws nothing.</summary>
    public int Kind { get; set; }

    /// <summary>#4249: a sign's text, one line as typed (<c>SignFormat</c> breaks it for the board). #4585: a pinboard's whole
    /// content (<c>PinboardFormat</c>); a client from before pinboards skips the kind.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>#4249: the way a standing sign's text looks (2 = +X, 3 = −X, 4 = +Z, 5 = −Z); 0 for anything else.</summary>
    public int Dir { get; set; }

    /// <summary>#4258: a sign's look (<c>SignStyles</c>): 0 the wooden board, 1..5 a holo colour. A client from before holo
    /// signs never reads it and draws a wooden board. #4584: a picture's frame (<c>PhotoFrameStyles</c>, 0 none); a client
    /// from before frames draws the bare picture.</summary>
    public int Style { get; set; }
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

    /// <summary>#4249: 1 puts up a wooden sign instead of a picture — 1 × 1, no picture, <see cref="Text"/> as its text, on a
    /// wall face or (<see cref="Face"/> 0) standing on top of the anchor block, looking along <see cref="Dir"/>. The server
    /// screens the text like chat and takes a sign item, not a blank poster.</summary>
    public int Kind { get; set; }

    public string Text { get; set; } = string.Empty;
    public int Dir { get; set; }

    /// <summary>#4258: 0 a wooden sign (takes a <c>sign</c>), 1..5 a holo sign in that colour (takes a <c>holo_sign</c>) —
    /// <c>SignStyles</c>. #4584: for a picture 1..4 a photo frame (takes a <c>photo_frame</c>) — <c>PhotoFrameStyles</c>; a
    /// server from before frames hangs a bare poster.</summary>
    public int Style { get; set; }
}

/// <summary>"Write this on my sign" (client → server, #4249): the sign's new text. The owner and the world's admins may;
/// the server screens the text like chat and every client of the frame gets the sign again.</summary>
public sealed class EditSignIntent
{
    /// <summary>Empty for the world; otherwise the structure id of the player's landed ship.</summary>
    public string Frame { get; set; } = string.Empty;

    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;

    /// <summary>#4258: a holo sign's new colour (1..5). The server keeps a wooden sign wooden and a holo sign holo: a style
    /// that would turn one into the other (0 from a client from before holo signs, too) leaves the look as it is.</summary>
    public int Style { get; set; }
}

/// <summary>What an <see cref="EditPinboardIntent"/> does (#4585).</summary>
public static class PinboardOps
{
    /// <summary>Pin a new note (Text, Colour) to a place (Column, Row).</summary>
    public const int Add = 1;

    /// <summary>New Text and Colour for a note (Note).</summary>
    public const int Write = 2;

    /// <summary>Move a note (Note) to a place (Column, Row).</summary>
    public const int Move = 3;

    /// <summary>Take a note (Note) off, with its strings.</summary>
    public const int Remove = 4;

    /// <summary>Tie a string between two notes (Note, Other).</summary>
    public const int Connect = 5;

    /// <summary>Take the string between two notes (Note, Other) off.</summary>
    public const int Disconnect = 6;
}

/// <summary>"Change this on the pinboard" (client → server, #4585): exactly one small change (<see cref="PinboardOps"/>), which
/// the server applies to its own state — so two players at one board never overwrite each other's notes. Whoever may put up a
/// sign there may; a text is screened like a sign's, and every client of the frame gets the board again.</summary>
public sealed class EditPinboardIntent
{
    /// <summary>Empty for the world; otherwise the structure id of the player's landed ship.</summary>
    public string Frame { get; set; } = string.Empty;

    /// <summary>The board's id in its frame.</summary>
    public int Id { get; set; }

    public int Op { get; set; }

    /// <summary>The note's id on the board.</summary>
    public int Note { get; set; }

    /// <summary>The second note of a string.</summary>
    public int Other { get; set; }

    public int Column { get; set; }
    public int Row { get; set; }

    /// <summary>1..5 (<c>PinboardFormat.ColourRgb</c>).</summary>
    public int Colour { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>"Take this poster down" (client → server). The blank poster goes back into the inventory — for a sign, the
/// sign (#4249).</summary>
public sealed class RemovePosterIntent
{
    public string Frame { get; set; } = string.Empty;
    public int Id { get; set; }
}
