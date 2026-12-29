// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The suit headlamps' shader globals (#3229–#3234; the maths is in <c>Headlamp.hlsl</c>). One calm LED white for every
    /// lamp, a narrow hotspot with a faint reflector ring and a soft spill, windowed inverse-square falloff. The own lamp is
    /// published by <see cref="PlayerController"/> (from the helmet, after the camera has moved), the other players' lamps by
    /// <see cref="RemotePlayers"/>; <see cref="AllOff"/> darkens both (space, the menu, a world change).
    /// </summary>
    public static class Headlamp
    {
        /// <summary>The lamp's reach (m): the falloff window closes here. #4330 cave report: 40 (was 30) — the far wall
        /// of a big cave got almost nothing.</summary>
        public const float Range = 40f;

        /// <summary>Linear intensity: 1 m in front of the visor the hotspot is ~4.7, at 3 m ~3.2, at 8 m ~1.0, at 18 m ~0.22
        /// (before albedo). #3965: raised from 22 to 30; #4330 cave report: 70 with the wider
        /// <see cref="SourceRadius"/> — about as bright as before at 3 m, half as bright at 1 m (less glare on near
        /// rock), twice as bright from 8 m on and ~2.7× at 18 m. #4368: 80 — a wider beam, a little brighter with it.</summary>
        public const float Intensity = 80f;

        /// <summary>The LED's colour, sRGB: a calm, very slightly cool white (#3229: no halogen yellow).</summary>
        public static readonly Color LedSrgb = new Color(0.93f, 0.97f, 1f, 1f);

        /// <summary>Half angles of the beam (degrees): the spill's outer edge, the hotspot's edge and its core.
        /// #4368: 42 / 16 / 7 (were 34 / 12 / 5) — a wider cone.</summary>
        public const float SpillDegrees = 42f;
        public const float HotspotDegrees = 16f;
        public const float CoreDegrees = 7f;

        /// <summary>The spill's brightness relative to the hotspot. #4368: 0.28 (was 0.2).</summary>
        public const float SpillLevel = 0.28f;

        /// <summary>The source radius of the falloff (m): keeps rock right in front of the visor from burning out and
        /// flattens the falloff over the first metres. #4330 cave report: 4 (was 1.6).</summary>
        public const float SourceRadius = 4f;

        private static readonly int PosId = Shader.PropertyToID("_Sc_LampPos");
        private static readonly int DirId = Shader.PropertyToID("_Sc_LampDir");
        private static readonly int ColorId = Shader.PropertyToID("_Sc_LampColor");
        private static readonly int ShapeId = Shader.PropertyToID("_Sc_LampShape");
        private static readonly int RemotePosId = Shader.PropertyToID("_Sc_RLampPos");
        private static readonly int RemoteDirId = Shader.PropertyToID("_Sc_RLampDir");
        private static readonly int RemoteCountId = Shader.PropertyToID("_Sc_RLampCount");

        private static readonly Vector4[] RemotePos = new Vector4[HeadlampRules.MaxRemoteLamps];
        private static readonly Vector4[] RemoteDir = new Vector4[HeadlampRules.MaxRemoteLamps];

        /// <summary>The own lamp is lit this frame (eye adaptation, motes, the volumetric beam and the shadows read it).</summary>
        public static bool LocalLit { get; private set; }

        /// <summary>Where the own lamp sits and the unit axis it shines along, as last published (valid while
        /// <see cref="LocalLit"/>): the eye adaptation measures how far the beam runs before it meets a block.</summary>
        public static Vector3 LocalPosition { get; private set; }

        public static Vector3 LocalAxis { get; private set; } = Vector3.forward;

        /// <summary>How many other players' lamps the shaders get this frame.</summary>
        public static int RemoteCount { get; private set; }

        /// <summary>Any lamp lit — the own or another player's.</summary>
        public static bool AnyLit => LocalLit || RemoteCount > 0;

        /// <summary>The LED colour × intensity as uploaded (linear when the project renders linear).</summary>
        private static Color LedUpload(float a)
        {
            var c = ShaderColor.Srgb(LedSrgb) * Intensity;
            c.a = a;
            return c;
        }

        /// <summary>The beam shape and the arrays' size. The arrays are uploaded at full length on the first call: Unity
        /// fixes a global array's size on its first set.</summary>
        private static void PublishShape()
        {
            Shader.SetGlobalVector(ShapeId, new Vector4(
                Mathf.Cos(HotspotDegrees * Mathf.Deg2Rad), Mathf.Cos(CoreDegrees * Mathf.Deg2Rad), SpillLevel, SourceRadius * SourceRadius));
            Shader.SetGlobalVectorArray(RemotePosId, RemotePos);
            Shader.SetGlobalVectorArray(RemoteDirId, RemoteDir);
        }

        /// <summary>Lights the own lamp at <paramref name="position"/> along <paramref name="axis"/> (a unit vector).</summary>
        public static void PublishLocal(Vector3 position, Vector3 axis)
        {
            PublishShape();
            Shader.SetGlobalVector(PosId, new Vector4(position.x, position.y, position.z, Range));
            Shader.SetGlobalVector(DirId, new Vector4(axis.x, axis.y, axis.z, Mathf.Cos(SpillDegrees * Mathf.Deg2Rad)));
            Shader.SetGlobalColor(ColorId, LedUpload(1f));
            LocalPosition = position;
            LocalAxis = axis;
            LocalLit = true;
        }

        /// <summary>Lights the ground under a flying ship with the own lamp's globals (<see cref="LandingLight"/>); the suit lamp is dark
        /// in the air. <see cref="LocalLit"/> stays off: the light is far from the eye, so neither the eyes nor the dust and the beams at
        /// the visor go by it. <paramref name="power"/> = its strength relative to the suit lamp.</summary>
        public static void PublishLanding(Vector3 position, Vector3 axis, float range, float power)
        {
            PublishShape();
            Shader.SetGlobalVector(PosId, new Vector4(position.x, position.y, position.z, range));
            Shader.SetGlobalVector(DirId, new Vector4(axis.x, axis.y, axis.z, Mathf.Cos(LandingLightRules.ConeDegrees * Mathf.Deg2Rad)));
            Color led = LedUpload(1f) * power;
            led.a = 1f;
            Shader.SetGlobalColor(ColorId, led);
        }

        /// <summary>The landing light goes off; a suit lamp that is lit again keeps the globals.</summary>
        public static void ClearLanding()
        {
            if (!LocalLit)
            {
                ClearLocal();
            }
        }

        private static readonly int BounceId = Shader.PropertyToID("_Sc_LampBounce");
        private static readonly int BounceDirId = Shader.PropertyToID("_Sc_LampBounceDir");

        /// <summary>The own lamp's scattered light (#4359; <see cref="HeadlampScatter"/> follows the beam and sets it):
        /// the spot the beam lights sends a share of that light back into the room. <paramref name="source"/> is that
        /// spot, a little off the block, <paramref name="normal"/> the lit face's outward normal,
        /// <paramref name="strength"/> its strength relative to the beam (0 = none; the shaders only read it while the
        /// own lamp is lit) and <paramref name="softRadius"/> the radius (m) that keeps surfaces right beside the spot
        /// from burning out.</summary>
        public static void PublishBounce(Vector3 source, Vector3 normal, float strength, float softRadius)
        {
            Shader.SetGlobalVector(BounceId, new Vector4(source.x, source.y, source.z, Mathf.Max(0f, strength)));
            Shader.SetGlobalVector(BounceDirId, new Vector4(normal.x, normal.y, normal.z, softRadius * softRadius));
        }

        /// <summary>Darkens the own lamp; the colour stays for the other players' lamps.</summary>
        public static void ClearLocal()
        {
            Shader.SetGlobalColor(ColorId, LedUpload(0f));
            LocalLit = false;
        }

        /// <summary>The other players' lit lamps this frame (at most <see cref="HeadlampRules.MaxRemoteLamps"/>, nearest
        /// first): positions and unit axes, paired by index.</summary>
        public static void PublishRemotes(IReadOnlyList<Vector3> positions, IReadOnlyList<Vector3> axes)
        {
            int n = Mathf.Min(positions.Count, HeadlampRules.MaxRemoteLamps);
            for (int i = 0; i < HeadlampRules.MaxRemoteLamps; i++)
            {
                if (i < n)
                {
                    var p = positions[i];
                    var d = axes[i];
                    RemotePos[i] = new Vector4(p.x, p.y, p.z, Range);
                    RemoteDir[i] = new Vector4(d.x, d.y, d.z, 0f);
                }
                else
                {
                    RemotePos[i] = Vector4.zero;
                    RemoteDir[i] = Vector4.zero;
                }
            }

            PublishShape();
            Shader.SetGlobalFloat(RemoteCountId, n);
            if (!LocalLit)
            {
                Shader.SetGlobalVector(DirId, new Vector4(0f, 0f, 1f, Mathf.Cos(SpillDegrees * Mathf.Deg2Rad))); // the spill edge is shared
                Shader.SetGlobalColor(ColorId, LedUpload(0f));
            }

            RemoteCount = n;
        }

        /// <summary>Every lamp dark: the own one and the other players' (space, the menu, leaving a world).</summary>
        public static void AllOff()
        {
            ClearLocal();
            Shader.SetGlobalFloat(RemoteCountId, 0f);
            RemoteCount = 0;
        }

        /// <summary>The lamp's position on the helmet from the eye (first person): a little right of and above it.</summary>
        public static Vector3 HelmetFromEye(Transform eye)
        {
            var o = HeadlampRules.HelmetOffset;
            return eye.position + (eye.right * o.X) + (eye.up * o.Y) + (eye.forward * o.Z);
        }

        /// <summary>The beam axis from a lamp at <paramref name="lampPos"/>: toward the point <see cref="HeadlampRules.AimDistance"/>
        /// ahead of the eye, so the hotspot meets the crosshair at a working distance.</summary>
        public static Vector3 AimFrom(Vector3 lampPos, Vector3 eyePos, Vector3 eyeForward)
        {
            var axis = eyePos + (eyeForward * HeadlampRules.AimDistance) - lampPos;
            return axis.sqrMagnitude > 1e-6f ? axis.normalized : eyeForward;
        }
    }
}
