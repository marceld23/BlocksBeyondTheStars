// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Photo posters (#4143): the server's lists and changes, and the two intents. The client mirrors the posters in
    /// <see cref="ClientPosters"/>; the server decides where one may hang and when it comes off.</summary>
    public sealed partial class NetworkClient
    {
        /// <summary>One page of a frame's posters (the world, or a landed ship) — <c>Reset</c> on the first page of a full list.</summary>
        public event Action<PosterList>? PosterListReceived;

        /// <summary>A poster was hung (by anyone who sees the frame).</summary>
        public event Action<PosterAdded>? PosterAddedReceived;

        /// <summary>A poster came off — taken down, its wall gone, built over or wiped.</summary>
        public event Action<PosterRemoved>? PosterRemovedReceived;

        /// <summary>Hangs <paramref name="picture"/> with its bottom-left backing cell at the anchor, on the wall face
        /// <paramref name="face"/>. <paramref name="frame"/> is empty for the world, else the structure id of the player's
        /// landed ship (the anchor then in ship-local cells). The server checks everything again.</summary>
        public void SendPlacePoster(string frame, int x, int y, int z, int face, PosterPicture picture)
        {
            if (picture == null)
            {
                return;
            }

            Send(new PlacePosterIntent
            {
                Frame = frame ?? string.Empty,
                X = x,
                Y = y,
                Z = z,
                Face = face,
                W = picture.W,
                H = picture.H,
                Palette = picture.Palette,
                Pixels = picture.Pixels,
            });
        }

        /// <summary>Takes poster <paramref name="id"/> of <paramref name="frame"/> down (the blank poster comes back).</summary>
        public void SendRemovePoster(string frame, int id)
            => Send(new RemovePosterIntent { Frame = frame ?? string.Empty, Id = id });
    }
}
