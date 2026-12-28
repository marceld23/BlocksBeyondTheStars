// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The first-person arm under a closed suit (#4747): while the chest piece of the DISTRU suit or the Ressaw diving suit is
    /// worn, sleeve, cuff and glove are the suit's — as on the figure in third person (<see cref="ClosedSuit"/>) — and not the
    /// player's arm colour or painting. <see cref="HeldItem"/> asks it for every suit hand it builds.
    /// </summary>
    internal static class SuitSleeve
    {
        private static GameBootstrap _game;
        private static object _readFrom; // the equipment array the style was read from — a new one per inventory update
        private static int _style, _shown;

        /// <summary>The session whose worn gear counts; null when it ends.</summary>
        internal static void Follow(GameBootstrap game)
        {
            _game = game;
            _readFrom = null;
            _style = _shown = 0;
        }

        /// <summary>Whether a closed suit covers the arms.</summary>
        internal static bool Worn => Style != 0;

        /// <summary>True once after the suit over the arms changed: the hand in view has to be built again.</summary>
        internal static bool TakeChange()
        {
            int style = Style;
            bool changed = style != _shown;
            _shown = style;
            return changed;
        }

        internal static Color ColorOf(HandForms.Cloth cloth)
            => ColorOf(cloth == HandForms.Cloth.Glove, cloth == HandForms.Cloth.Cuff);

        internal static Color ColorOf(HeldHands.Piece piece)
            => ColorOf(piece == HeldHands.Piece.Hand, piece == HeldHands.Piece.Cuff);

        private static Color ColorOf(bool glove, bool cuff)
        {
            var color = PlayerAvatar.SuitClothColor(Style, glove ? SuitCloth.Glove : SuitCloth.Suit);
            return cuff ? HeldItem.CuffShade(color) : color;
        }

        private static int Style
        {
            get
            {
                if (_game == null)
                {
                    return 0;
                }

                if (!ReferenceEquals(_game.Equipment, _readFrom))
                {
                    _readFrom = _game.Equipment;
                    _style = ClosedSuit.ChestStyle(GearLook.Mask(_game.Wears));
                }

                return _style;
            }
        }
    }
}
