// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Pinboards on foot (#4585): Place with a pinboard in hand hangs an empty one on the aimed wall at once — there is
    /// nothing to choose first — and E at one opens it (<see cref="PinboardDialog"/>) for anybody: who may not write there
    /// reads. The aim finds it with the posters (<see cref="GatherAimedPosterFact"/>), E goes the way of the screens
    /// (<see cref="OpenAimedFurnishing"/>). The server checks everything again.
    /// </summary>
    public sealed partial class PlayerController
    {
        private const string PinboardItem = "pinboard";

        /// <summary>Place with a pinboard in hand: it goes up where 3 × 2 fit around the aimed face, or one line says why
        /// not here.</summary>
        private void UsePinboard()
        {
            if (!AimTarget(out var hit, out var place, out var ship))
            {
                return; // nothing in reach: the click is a no-op, like a block place into the air
            }

            int face = ShapeCode.FaceFromDirection(place.x - hit.x, place.y - hit.y, place.z - hit.z);
            if (!PosterFormat.IsWallFace(face))
            {
                PosterToast("ui.pinboard.wall_only");
                return;
            }

            if (Game.Rules?.SignsAllowed != true)
            {
                PosterToast("ui.pinboard.not_allowed"); // the sign rule covers pinboards
                return;
            }

            if (!PosterFrameOf(hit, ship, ownShipOnly: true, out string frame, out var backing, out _))
            {
                PosterToast("ui.pinboard.own_ship_only");
                return;
            }

            Vector3i? anchor = Game.FitPoster(frame, backing, face, PinboardFormat.Width, PinboardFormat.Height);
            if (anchor == null)
            {
                PosterToast("ui.pinboard.no_room");
                return;
            }

            var a = anchor.Value;
            Game.Network?.SendPlacePinboard(frame, a.X, a.Y, a.Z, face);
        }
    }
}
