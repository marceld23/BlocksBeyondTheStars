// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The aurora as still water shows it (LOOK.md §11). Its curtains are see-through, so the colour copy and the depth the water's
    /// mirror is marched through do not know them; where each hangs and how it glows goes to the water shader instead
    /// (<c>BbtsMirrorAurora</c> in WaterSurface.hlsl). Only on the presets whose water has a mirror.
    /// </summary>
    internal sealed class AuroraMirror
    {
        private const int Curtains = 3; // BBTS_MIRROR_AURORAS

        private static readonly int AtId = Shader.PropertyToID("_Sc_AuroraAt");
        private static readonly int SideId = Shader.PropertyToID("_Sc_AuroraSide");
        private static readonly int UpId = Shader.PropertyToID("_Sc_AuroraUp");

        private readonly Vector4[] _at = new Vector4[Curtains];   // xyz = the direction its middle stands in, w = its light, red
        private readonly Vector4[] _side = new Vector4[Curtains]; // xyz = the way along it, 1 = its whole width, w = green
        private readonly Vector4[] _up = new Vector4[Curtains];   // xyz = the way up it, 1 = its whole height, w = blue
        private bool _shown;

        /// <summary>One curtain of this frame, a quad seen from <paramref name="eye"/>; the alpha of <paramref name="glow"/> (sRGB) is its
        /// strength.</summary>
        public void Set(int curtain, Transform quad, Vector3 eye, Color glow)
        {
            Vector3 way = quad.position - eye;
            Vector3 dir = way.normalized;
            Vector3 size = quad.localScale;
            Color light = ShaderColor.Srgb(glow) * glow.a;
            _at[curtain] = With(dir, light.r);
            _side[curtain] = With(Vector3.ProjectOnPlane(quad.right, dir) * (way.magnitude / size.x), light.g);
            _up[curtain] = With(Vector3.ProjectOnPlane(quad.up, dir) * (way.magnitude / size.y), light.b);
        }

        /// <summary>Hands the curtains to the water, or takes them out of it when the sky shows none.</summary>
        public void Publish(bool visible)
        {
            visible &= FxKit.Preset >= QualityPreset.Medium;
            if (!visible && !_shown)
            {
                return;
            }

            if (!visible)
            {
                System.Array.Clear(_side, 0, Curtains); // the shader asks the first curtain's green whether there is an aurora
            }

            Shader.SetGlobalVectorArray(AtId, _at);
            Shader.SetGlobalVectorArray(SideId, _side);
            Shader.SetGlobalVectorArray(UpId, _up);
            _shown = visible;
        }

        private static Vector4 With(Vector3 way, float w) => new Vector4(way.x, way.y, way.z, w);
    }
}
