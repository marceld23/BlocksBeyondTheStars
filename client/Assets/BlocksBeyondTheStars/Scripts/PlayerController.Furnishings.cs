// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Screens (#4337) and item frames (#4338) on foot. Place with a flat screen on a wall, or a holo screen on a wall or the
    /// top of a block, opens the screen dialog (the photo picker's screen mode, <see cref="PosterPicker"/>); Place with an
    /// item frame on a wall or a block top opens <see cref="ItemFrameDialog"/>. E at a screen opens its dialog; E at an item
    /// frame opens it for its owner or an admin — for anybody else E does nothing there (the frame holds somebody's item).
    /// The aim finds a wall screen with the posters and a one-cell thing with the signs' march; the server checks the rule,
    /// the place and the owner again.
    /// </summary>
    public sealed partial class PlayerController
    {
        private const string FlatScreenItem = "flat_screen";
        private const string HoloScreenItem = "holo_screen";
        private const string ItemFrameItem = "item_frame";

        /// <summary>True for an item that puts up a screen or an item frame.</summary>
        private static bool IsFurnishingItem(string item) => item == FlatScreenItem || item == HoloScreenItem || item == ItemFrameItem;

        /// <summary>Place with a screen or an item frame in hand: its dialog for the aimed wall or block top, or one line
        /// that says why not here.</summary>
        private void UseFurnishing(string held)
        {
            if (!AimTarget(out var hit, out var place, out var ship))
            {
                return; // nothing in reach: the click is a no-op, like a block place into the air
            }

            int face = ShapeCode.FaceFromDirection(place.x - hit.x, place.y - hit.y, place.z - hit.z);
            bool frameItem = held == ItemFrameItem;
            bool standing = SignFormat.IsStanding(face);
            bool faceOk = PosterFormat.IsWallFace(face) || (standing && (frameItem || held == HoloScreenItem));
            if (!faceOk)
            {
                PosterToast(frameItem ? "ui.item_frame.no_ceiling" : held == HoloScreenItem ? "ui.screen.wall_or_top" : "ui.screen.wall_only");
                return;
            }

            if (Game.Rules == null || string.IsNullOrEmpty(Game.Rules.Posters))
            {
                PosterToast("ui.screen.unsupported"); // a server from before the poster board would drop the intent
                return;
            }

            if (!PosterFrameOf(hit, ship, ownShipOnly: true, out string frame, out var anchor, out _))
            {
                PosterToast("ui.screen.own_ship_only");
                return;
            }

            var feet = transform.position;
            int dir = standing ? SignFormat.DirToward(feet.x - (hit.x + 0.5f), feet.z - (hit.z + 0.5f)) : 0;
            if ((frameItem || standing) && !Game.SignFits(frame, anchor, face))
            {
                PosterToast(frameItem ? "ui.item_frame.no_room" : "ui.screen.no_room");
                return;
            }

            if (frameItem)
            {
                Game.Context.Panel<ItemFrameDialog>()?.OpenNew(frame, anchor, face, dir);
                return;
            }

            int style = held == HoloScreenItem ? ScreenStyles.Holo : ScreenStyles.Flat;
            Game.Context.Panel<PosterPicker>()?.OpenScreen(frame, anchor, face, dir, style);
        }

        /// <summary>A screen or an item frame the aim found (in reach): E opens a screen for anybody, an item frame only for
        /// its owner or an admin. The later find wins — the sign march finds what stands in front of the wall.</summary>
        private void NoteAimedFurnishing(NetPoster entry, string frame)
        {
            bool screen = entry.Kind == PosterKinds.Screen;
            if (!screen && !ClientPosters.MayChange(entry, Game.PlayerName, Game.Network?.HasAdminView == true))
            {
                return;
            }

            _facts.AimedScreen = screen;
            _facts.AimedItemFrame = !screen;
            _aim.PosterAimed = true;
            _aim.PosterId = entry.Id;
            _aim.PosterFrame = frame ?? string.Empty;
            _facts.AimedPoster = false; // a poster's E (take down) never stands in for the dialog
        }

        /// <summary>E at a screen, an item frame or a pinboard (#4585): its dialog.</summary>
        private void OpenAimedFurnishing()
        {
            if (!_aim.PosterAimed || Game.Posters == null || !Game.Posters.TryGet(_aim.PosterFrame, _aim.PosterId, out var entry))
            {
                return;
            }

            if (entry.Kind == PosterKinds.Screen)
            {
                Game.Context.Panel<PosterPicker>()?.OpenScreen(_aim.PosterFrame, entry);
            }
            else if (entry.Kind == PosterKinds.ItemFrame)
            {
                Game.Context.Panel<ItemFrameDialog>()?.OpenExisting(_aim.PosterFrame, entry);
            }
            else if (entry.Kind == PosterKinds.Pinboard)
            {
                Game.Context.Panel<PinboardDialog>()?.Open(_aim.PosterFrame, entry);
            }
        }
    }
}
