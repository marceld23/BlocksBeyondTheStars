// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's own figure in the Inventory's detail column (#4285): the Me tab's live preview rig, here dressed in the
    /// gear the player wears (#4286), beside the status rows — on every page while nothing is picked, and on the Suit page
    /// above the picked piece's details too (#4287). Also the one routine that brings the shared preview figure up to date
    /// from the settings for both tabs (#4288).
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        // The figure card and the status column beside it, in detail-column units (the column is 636 wide).
        private const float FigureCardW = 300f, FigureCardH = 482f, FigureImageW = 280f, FigureImageH = 420f;
        private const float StatusColX = 316f, StatusColW = 304f;

        /// <summary>The Inventory's detail column shows the figure: always while nothing is picked, and on the Suit page also
        /// above the picked piece's details (#4287) — there the figure is what the player dresses. Never on the Body page (#4535):
        /// it has a figure of its own in the list and a part picked at all times.</summary>
        private bool ShowsInventoryFigure => _mode == Mode.Inventory && _category != "body" && (string.IsNullOrEmpty(_selected) || _category == "suit");

        /// <summary>Desktop Potato and the browser / mobile class draw the preview at a third of the frame rate (#4285): the
        /// Inventory is the page the console opens on, so its figure is on screen far more often than the Me tab's.</summary>
        private static bool LightAvatarPreview => ClientSettings.FarViewLightDevice || FxKit.Preset == QualityPreset.Potato;

        /// <summary>The figure card (left: "Your figure", the live figure in the worn gear) and the status column (right) from
        /// <paramref name="y"/>. Returns the y below both.</summary>
        private float AddInventoryFigure(float y)
        {
            SyncAvatarPreview(wearGear: true); // #4286: in what the player wears, unlike the Me tab
            _avatarPreview.SetActive(true);
            UiKit.AddPanel(_detail, 0f, y, FigureCardW, FigureCardH, new Color(0.03f, 0.06f, 0.11f, 0.92f));
            var title = UiKit.AddText(_detail, 0f, y + 10f, FigureCardW, 26f, L("ui.settings.preview"), 18, UiKit.Cyan,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.FitLabel(title, 12, 18);

            var go = new GameObject("InventoryFigure", typeof(RectTransform));
            go.transform.SetParent(_detail, false);
            UiKit.Place(go, (FigureCardW - FigureImageW) / 2f, y + 48f, FigureImageW, FigureImageH); // 2:3, as the rig's texture
            var img = go.AddComponent<RawImage>();
            img.texture = _avatarPreview.Texture;
            img.raycastTarget = false;

            float statusBottom = AddInventoryStatus(StatusColX, y, StatusColW);
            return Mathf.Max(y + FigureCardH, statusBottom);
        }

        private string _avatarPreviewLook; // the look last put on the preview figure (see SyncAvatarPreview)

        /// <summary>Brings the shared preview figure up to date: the four colours, the face and ALL FOUR body paintings (#4288 —
        /// the Me tab's first visit showed no paintings until its list was rebuilt), and the gear: the worn pieces' look on the
        /// Inventory (#4286), none on the Me tab. Builds the rig on first use. Colours, face and paintings are re-applied only
        /// when they changed — a painting is baked into an atlas, and the Inventory's detail column rebuilds on every click.</summary>
        private void SyncAvatarPreview(bool wearGear)
        {
            EnsureAvatarPreview();
            _avatarPreview.RenderEvery = LightAvatarPreview ? 3 : 1; // follows a change of the graphics preset
            var s = Menu?.Settings;
            if (s != null)
            {
                var look = new StringBuilder();
                look.Append(s.SkinColor).Append('|').Append(s.TorsoColor).Append('|').Append(s.ArmColor).Append('|')
                    .Append(s.LegColor).Append('|').Append(s.FacePixels);
                for (int part = 0; part < BodyPaintKit.PartCount; part++)
                {
                    look.Append('|').Append(s.GetBodyPaint(part));
                }

                string key = look.ToString();
                if (key != _avatarPreviewLook)
                {
                    _avatarPreviewLook = key;
                    _avatarPreview.SetColors(s.SkinColor, s.TorsoColor, s.ArmColor, s.LegColor);
                    _avatarPreview.SetFace(s.FacePixels);
                    for (int part = 0; part < BodyPaintKit.PartCount; part++)
                    {
                        _avatarPreview.SetBodyPaint(part, s.GetBodyPaint(part)); // body paintings (#874)
                    }
                }
            }

            // The mask the in-world figure and every other player see (PlayerController.Gear); the avatar rebuilds its gear
            // cubes only when the mask changes.
            _avatarPreview.SetGear(wearGear && Game != null ? GearLook.Mask(Game.Wears) : 0);
        }
    }
}
