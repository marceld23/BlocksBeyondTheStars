// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Photo posters on foot (#4143): Place with the blank poster in hand on a wall opens the photo picker for the aimed
    /// face (<see cref="PosterPicker"/>), and E at a poster takes it down (<see cref="InteractKind.TakeDownPoster"/>). The
    /// client only finds the face and the frame — the world, or the cells of the player's own landed ship; the server
    /// checks the rule, the wall and the reach again.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>The blank poster's item key.</summary>
        private const string PosterItem = "poster";

        /// <summary>#4584: the photo frame's item key — the same picker, with four frames to choose from.</summary>
        private const string PhotoFrameItem = "photo_frame";

        /// <summary>The cell the aim ray came from before it hit <see cref="_targetHit"/> — the step between the two names the
        /// face under the crosshair (read by <see cref="PublishAimState"/> every on-foot frame).</summary>
        private Vector3Int _targetPlace;

        /// <summary>Place with the blank poster (or, <paramref name="framed"/>, a photo frame) in hand: on a wall face the
        /// player may hang on, the photo picker opens;
        /// anywhere else one line says why not.</summary>
        private void UsePoster(bool framed)
        {
            if (!AimTarget(out var hit, out var place, out var ship))
            {
                return; // nothing in reach: the click is a no-op, like a block place into the air
            }

            int face = ShapeCode.FaceFromDirection(place.x - hit.x, place.y - hit.y, place.z - hit.z);
            if (!PosterFormat.IsWallFace(face))
            {
                PosterToast("ui.poster.wall_only");
                return;
            }

            var rules = Game.Rules;
            if (rules == null || string.IsNullOrEmpty(rules.Posters))
            {
                PosterToast("ui.poster.unsupported"); // a server from before posters would drop the intent
                return;
            }

            if (!rules.PostersAllowed)
            {
                PosterToast("ui.poster.not_allowed");
                return;
            }

            if (!PosterFrameOf(hit, ship, ownShipOnly: true, out string frame, out var backing, out _))
            {
                PosterToast("ui.poster.own_ship_only");
                return;
            }

            if (framed)
            {
                Game.Context.Panel<PosterPicker>()?.OpenFramed(frame, backing, face); // #4584
                return;
            }

            Game.Context.Panel<PosterPicker>()?.Open(frame, backing, face);
        }

        /// <summary>The frame a hit cell belongs to and the cell in that frame's grid: the world (a scene cell, which wraps)
        /// or a landed ship (ship-local, no wrap). With <paramref name="ownShipOnly"/> another player's ship — or the own
        /// one while visiting — is no frame to hang in.</summary>
        private bool PosterFrameOf(Vector3Int hit, LandedShipModel ship, bool ownShipOnly, out string frame, out Vector3i cell, out int circumference)
        {
            if (ship == null)
            {
                frame = ClientPosters.WorldFrame;
                cell = new Vector3i(hit.x, hit.y, hit.z);
                circumference = Game.Circumference;
                return true;
            }

            var local = ShipLocal(ship, hit);
            frame = ship.StructureId;
            cell = new Vector3i(local.x, local.y, local.z);
            circumference = 0;
            return !ownShipOnly || (ship.OwnerId == Game.LocalPlayerId && !Game.Visiting);
        }

        /// <summary>#4143: a poster on the face under the crosshair (in reach) — E takes it down. Read after the aimed blocks,
        /// so <see cref="InteractResolver"/> can rank it below everything the wall itself offers.</summary>
        private void GatherAimedPosterFact()
        {
            if (!_targetAimed || Game.Posters == null)
            {
                return;
            }

            int face = ShapeCode.FaceFromDirection(_targetPlace.x - _targetHit.x, _targetPlace.y - _targetHit.y, _targetPlace.z - _targetHit.z);
            if (!PosterFormat.IsWallFace(face)
                || !PosterFrameOf(_targetHit, _targetShip, ownShipOnly: false, out string frame, out var cell, out int circumference)
                || !Game.Posters.TryFindOnWall(frame, cell, face, circumference, out var poster))
            {
                return;
            }

            if (poster.Kind == PosterKinds.Screen)
            {
                NoteAimedFurnishing(poster, frame); // #4337: a wall screen opens its dialog (PlayerController.Furnishings.cs)
                return;
            }

            _aim.PosterAimed = true;
            _aim.PosterId = poster.Id;
            _aim.PosterFrame = frame;
            bool pinboard = poster.Kind == PosterKinds.Pinboard; // #4585: E opens it (PlayerController.Furnishings.cs)
            _facts.AimedPinboard = pinboard;
            _facts.AimedPoster = !pinboard;
        }

        /// <summary>E at a poster: ask the server to take it down (the blank poster comes back into the inventory).</summary>
        private void TakeDownAimedPoster()
        {
            if (_aim.PosterAimed)
            {
                Game.Network?.SendRemovePoster(_aim.PosterFrame, _aim.PosterId);
            }
        }

        private void PosterToast(string key) => Game.ShowMessage(Game.Localizer?.Get(key) ?? key);
    }
}
