// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    public static partial class UiKit
    {
        /// <summary>A plain colour field one can click: a coloured rectangle with a button on it (the colours of My Tools, the
        /// dyes of the Form Editor, the texture's own colours). <see cref="AddImage"/> makes pictures the pointer looks through —
        /// a button on one of those never hears a click or a tap, only the pad reaches it (#4899). This one catches the pointer.
        /// <paramref name="tint"/> = the field brightens under the pointer; off where its exact colour matters.</summary>
        public static Image AddSwatchButton(Transform parent, float x, float y, float w, float h, Color color, UnityAction onClick,
            bool tint = true)
        {
            var field = AddImage(parent, x, y, w, h, SolidSprite, color);
            field.raycastTarget = true;
            var button = field.gameObject.AddComponent<Button>();
            button.targetGraphic = field;
            if (!tint)
            {
                button.transition = Selectable.Transition.None;
            }

            button.onClick.AddListener(onClick);
            return field;
        }
    }
}
