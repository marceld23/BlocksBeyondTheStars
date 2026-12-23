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
        /// landed ship (the anchor then in ship-local cells). <paramref name="photoFrame"/> puts it in a frame (#4584,
        /// <c>PhotoFrameStyles</c>; it then takes a photo frame, not a blank poster). The server checks everything again.</summary>
        public void SendPlacePoster(string frame, int x, int y, int z, int face, PosterPicture picture, int photoFrame = 0)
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
                Style = photoFrame,
            });
        }

        /// <summary>#4249: puts up a wooden sign with <paramref name="text"/> on face <paramref name="face"/> of the block at the
        /// anchor — a wall face, or 0 to stand it on top, its text looking along <paramref name="dir"/>. <paramref name="frame"/>
        /// as for a poster. <paramref name="style"/> is its look (#4258, <c>SignStyles</c>): 0 a wooden sign, 1..5 a holo sign
        /// in that colour (it takes a holo sign item). The server screens the text and checks everything again.</summary>
        public void SendPlaceSign(string frame, int x, int y, int z, int face, int dir, string text, int style)
            => Send(new PlacePosterIntent
            {
                Frame = frame ?? string.Empty,
                X = x,
                Y = y,
                Z = z,
                Face = face,
                W = 1,
                H = 1,
                Kind = BlocksBeyondTheStars.Shared.Posters.PosterKinds.Sign,
                Text = text ?? string.Empty,
                Dir = dir,
                Style = style,
            });

        /// <summary>#4249: writes <paramref name="text"/> on sign <paramref name="id"/> of <paramref name="frame"/> (its owner
        /// or an admin). #4258: <paramref name="style"/> is a holo sign's new colour (1..5); the server keeps the sign's own
        /// look for anything that would turn wood into holo or back, so a wooden sign sends 0.</summary>
        public void SendEditSign(string frame, int id, string text, int style)
            => Send(new EditSignIntent { Frame = frame ?? string.Empty, Id = id, Text = text ?? string.Empty, Style = style });

        /// <summary>#4337: hangs a screen (<paramref name="style"/>: <c>ScreenStyles</c> flat or holo) of
        /// <paramref name="w"/> × <paramref name="h"/> with its bottom-left backing cell at the anchor on wall face
        /// <paramref name="face"/> — or a 1 × 1 holo screen on face 0, standing on a projector and looking along
        /// <paramref name="dir"/>. It shows <paramref name="channel"/> (a <c>ScreenChannels</c> key) or, with an empty channel,
        /// <paramref name="photo"/>. The same intent on a hung screen (same anchor, face and size) changes what it shows.</summary>
        public void SendPlaceScreen(string frame, int x, int y, int z, int face, int dir, int style, int w, int h, string channel, PosterPicture? photo)
        {
            bool isPhoto = string.IsNullOrEmpty(channel);
            if (isPhoto && photo == null)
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
                W = isPhoto ? photo!.W : w,
                H = isPhoto ? photo!.H : h,
                Palette = isPhoto ? photo!.Palette : string.Empty,
                Pixels = isPhoto ? photo!.Pixels : string.Empty,
                Kind = BlocksBeyondTheStars.Shared.Posters.PosterKinds.Screen,
                Text = isPhoto ? string.Empty : channel,
                Dir = dir,
                Style = style,
            });
        }

        /// <summary>#4338: puts up an item frame (<paramref name="style"/>: <c>ItemFrameStyles</c> wall or pedestal) on face
        /// <paramref name="face"/> of the anchor block, showing <paramref name="item"/> (a full item key, empty for none) —
        /// one piece of it leaves the inventory. A pedestal (face 0) looks along <paramref name="dir"/>.</summary>
        public void SendPlaceItemFrame(string frame, int x, int y, int z, int face, int dir, int style, string item)
            => Send(new PlacePosterIntent
            {
                Frame = frame ?? string.Empty,
                X = x,
                Y = y,
                Z = z,
                Face = face,
                W = 1,
                H = 1,
                Kind = BlocksBeyondTheStars.Shared.Posters.PosterKinds.ItemFrame,
                Text = item ?? string.Empty,
                Dir = dir,
                Style = style,
            });

        /// <summary>#4585: hangs an empty pinboard (3 × 2) with its bottom-left backing cell at the anchor on wall face
        /// <paramref name="face"/>. <paramref name="frame"/> as for a poster.</summary>
        public void SendPlacePinboard(string frame, int x, int y, int z, int face)
            => Send(new PlacePosterIntent
            {
                Frame = frame ?? string.Empty,
                X = x,
                Y = y,
                Z = z,
                Face = face,
                W = BlocksBeyondTheStars.Shared.Posters.PinboardFormat.Width,
                H = BlocksBeyondTheStars.Shared.Posters.PinboardFormat.Height,
                Kind = BlocksBeyondTheStars.Shared.Posters.PosterKinds.Pinboard,
            });

        /// <summary>#4585: one change to a pinboard's notes (built by <see cref="PinboardDesk"/>). The server checks who may,
        /// screens a text and answers with the whole board.</summary>
        public void SendEditPinboard(EditPinboardIntent edit)
        {
            if (edit != null)
            {
                Send(edit);
            }
        }

        /// <summary>Takes poster <paramref name="id"/> of <paramref name="frame"/> down (the blank poster comes back).</summary>
        public void SendRemovePoster(string frame, int id)
            => Send(new RemovePosterIntent { Frame = frame ?? string.Empty, Id = id });
    }
}
