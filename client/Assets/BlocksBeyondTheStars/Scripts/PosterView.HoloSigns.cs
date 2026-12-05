// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Holo signs (#4258): the wooden sign's board in light. A near-black plate where the planks were, a glowing frame
    /// around it (the hologram shader <c>FxHolo</c> on a box a little larger than the plate: its face edges are the frame)
    /// and the text in the glow colour (<see cref="SignStyles.HoloRgb"/>) on the unlit, depth-tested world-text material.
    /// Standing, it floats over a small projector — a low dark box with a thin glowing strip — instead of the post; on a
    /// wall it lies flat like the wooden board. Every material is cached per colour and shared by all signs, so the sign's
    /// own teardown (<see cref="Free"/>) only drops its objects.
    /// <para>
    /// Render-only: the glow is the shader's own brightness (<c>_Behind</c> 0, so nothing shines through walls) — no light
    /// source, nothing in the voxel light, no world system knows it glows. Without the effect shader (a stripped build)
    /// the frame is four thin bars of an unlit colour.
    /// </para>
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>The glowing frame's margin around the plate, and how much deeper than the plate it is.</summary>
        private const float HoloFrameMargin = 0.03f, HoloFrameDepth = 0.012f;

        /// <summary>The projector a standing holo sign floats over: its box, and the glowing strip on top of it.</summary>
        private const float ProjectorW = 0.46f, ProjectorH = 0.08f, ProjectorD = 0.3f, StripW = 0.38f, StripH = 0.012f, StripD = 0.05f;

        private static readonly Color HoloPlateColour = new Color(0.025f, 0.03f, 0.045f, 1f);

        private static Material _holoPlateFallback;
        private static readonly Dictionary<int, Material> HoloSolidFallback = new Dictionary<int, Material>();

        /// <summary>The glow colour of a holo style, from the shared table (<see cref="SignStyles.HoloRgb"/>); the sign screen
        /// uses it too.</summary>
        internal static Color HoloColour(int style)
        {
            int rgb = SignStyles.HoloRgb(style);
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        /// <summary>Builds a holo sign's parts under <paramref name="root"/> (placed and turned like the wooden one): plate,
        /// frame, text and, standing, the projector.</summary>
        private static void BuildHoloSign(Transform root, NetPoster p, bool standing, float mid, float boardZ)
        {
            var colour = HoloColour(p.Style);
            var at = new Vector3(0f, mid, boardZ);
            AddBox(root, "Plate", at, new Vector3(BoardW, BoardH, BoardD), HoloPlateMaterial());

            // The frame is a little deeper than the plate; hung, its back stays flush with the wall like the plate's.
            float frameD = BoardD + HoloFrameDepth;
            var frameAt = new Vector3(0f, mid, standing ? 0f : 0.5f - (frameD * 0.5f));
            var holo = HoloFrameMaterial(p.Style, colour);
            if (holo != null)
            {
                AddBox(root, "Glow", frameAt, new Vector3(BoardW + (HoloFrameMargin * 2f), BoardH + (HoloFrameMargin * 2f), frameD), holo);
            }
            else
            {
                AddFrameBars(root, frameAt, frameD, HoloSolidMaterial(p.Style, colour));
            }

            if (standing)
            {
                AddBox(root, "Projector", new Vector3(0f, ProjectorH * 0.5f, 0f), new Vector3(ProjectorW, ProjectorH, ProjectorD), HoloPlateMaterial());
                AddBox(root, "Strip", new Vector3(0f, ProjectorH + (StripH * 0.5f), 0f), new Vector3(StripW, StripH, StripD),
                    HoloSolidMaterial(p.Style, colour));
            }

            // In front of the glowing frame's front face, so the frame's faint fill never lies over the letters.
            AddSignText(root, p.Text, new Vector3(0f, mid, frameAt.z - (frameD * 0.5f) - 0.004f), colour);
        }

        /// <summary>The fallback frame: four thin bars around the plate in the glow colour.</summary>
        private static void AddFrameBars(Transform root, Vector3 at, float depth, Material material)
        {
            const float t = HoloFrameMargin;
            float x = (BoardW + t) * 0.5f, y = (BoardH + t) * 0.5f;
            AddBox(root, "GlowTop", at + new Vector3(0f, y, 0f), new Vector3(BoardW + (t * 2f), t, depth), material);
            AddBox(root, "GlowBottom", at - new Vector3(0f, y, 0f), new Vector3(BoardW + (t * 2f), t, depth), material);
            AddBox(root, "GlowLeft", at - new Vector3(x, 0f, 0f), new Vector3(t, BoardH, depth), material);
            AddBox(root, "GlowRight", at + new Vector3(x, 0f, 0f), new Vector3(t, BoardH, depth), material);
        }

        /// <summary>The hologram frame of one colour (cached by <see cref="FxKit.Cached"/>), or null without the shader.
        /// Sharp edges, a faint fill, slow scan lines, nothing through walls.</summary>
        private static Material HoloFrameMaterial(int style, Color colour)
            => FxKit.Cached("BlocksBeyondTheStars/FxHolo", "sign-holo-" + style, m =>
            {
                m.SetColor("_Color", FxKit.Lin(colour));
                m.SetFloat("_Intensity", 1.8f);
                m.SetFloat("_EdgeWidth", 0.06f);
                m.SetFloat("_Fill", 0.04f);
                m.SetFloat("_LineDensity", 3f);
                m.SetFloat("_Behind", 0f); // a sign behind a wall stays hidden
            });

        /// <summary>The near-black plate (and projector box): unlit, so no lamp makes it grey; the lit prop shader in a dark
        /// tint when no unlit shader is there.</summary>
        private static Material HoloPlateMaterial()
        {
            var unlit = FxKit.Unlit(HoloPlateColour);
            if (unlit != null)
            {
                return unlit;
            }

            if (_holoPlateFallback == null)
            {
                _holoPlateFallback = new Material(LitShader()) { color = ShaderColor.Srgb(HoloPlateColour) };
            }

            return _holoPlateFallback;
        }

        /// <summary>A solid glow-coloured material (the projector's strip, the fallback frame): unlit, else lit and tinted.</summary>
        private static Material HoloSolidMaterial(int style, Color colour)
        {
            var unlit = FxKit.Unlit(colour);
            if (unlit != null)
            {
                return unlit;
            }

            if (!HoloSolidFallback.TryGetValue(style, out var material) || material == null)
            {
                material = new Material(LitShader()) { color = ShaderColor.Srgb(colour) };
                HoloSolidFallback[style] = material;
            }

            return material;
        }
    }
}
