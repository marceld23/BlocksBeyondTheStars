// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The material of the blocks close to the player, on a desktop client on Medium and High (<c>NearSurface.hlsl</c>): the fine
    /// relief of sand, earth, rock, snow and wood, the calmer joints and the soft patches of open ground, and the wear of
    /// metal. Medium draws a short version of the relief and of the wear; the joints and the patches are the same there. Low,
    /// Potato, the browser and phones get zeros, and with them the plain faces they always had; so does
    /// <see cref="LookProbe.NearDetailOff"/>.
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>Measurement switches for single parts, like the ones of <see cref="LookProbe"/> (all off in play). The joints
        /// of flat ground stay as strong as those of a wall: <c>calmjoints=off</c>.</summary>
        public static bool CalmJointsOff;

        /// <summary>Open ground keeps one tone: <c>patches=off</c>.</summary>
        public static bool GroundPatchesOff;

        /// <summary>Metal keeps the one gloss of its block, without the brush, the wear and the scratches: <c>metalwear=off</c>.</summary>
        public static bool MetalWearOff;

        /// <summary>The patches' share right before the player; where the streamed blocks end they have the whole strength of the far
        /// land's, so the two meet.</summary>
        public const float GroundPatches = 0.5f;

        private static readonly int LookNearId = Shader.PropertyToID("_Sc_LookNear");
        private static readonly int LookNearFineId = Shader.PropertyToID("_Sc_LookNearFine");
        private static readonly int LookGroundId = Shader.PropertyToID("_Sc_LookGround");

        /// <summary>What the block shader draws of it at the slider's setting: x = the relief (candy keeps smooth faces), y = how calm the
        /// joints of flat ground are, z = the ground patches, w = the wear of metal (candy polishes it). All 0 = none.</summary>
        public static Vector4 NearVector => !FineLight || LookProbe.NearDetailOff
            ? Vector4.zero
            : new Vector4(
                Styled(1.25f, 1f, 0.25f),
                CalmJointsOff ? 0f : Styled(1f, 1f, 0.7f),
                GroundPatchesOff ? 0f : Styled(0.6f, GroundPatches, 0.4f),
                MetalWearOff ? 0f : Styled(1.2f, 1f, 0.4f));

        /// <summary>How open ground as a whole takes the light, near and far (<c>LookSurface.hlsl</c>): x = how far pale ground in full
        /// sun is held below white, y = a plain of crystal is drawn as one body of stone instead of a field of tiles. All 0 = none.</summary>
        public static Vector4 GroundVector => !FineLight || LookProbe.NearDetailOff ? Vector4.zero : new Vector4(1f, 1f, 0f, 0f);

        /// <summary>The block shader's version for the devices without the finer light: the same picture, but the compiler knows that
        /// everything of it is 0 and leaves it out. The browser has those zeros built in and is built without this version.</summary>
        public const string PlainBlocksKeyword = "BBTS_PLAIN_BLOCKS";

        /// <summary>This device and preset draw the blocks with the short version.</summary>
        public static bool PlainBlocks => !FineLight && Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Tells the block shader about it, every frame with the finer light.</summary>
        private static void PublishNearSurface()
        {
            if (Shader.IsKeywordEnabled(PlainBlocksKeyword) != PlainBlocks)
            {
                if (PlainBlocks) Shader.EnableKeyword(PlainBlocksKeyword);
                else Shader.DisableKeyword(PlainBlocksKeyword);
            }

            Shader.SetGlobalVector(LookNearId, NearVector);
            Shader.SetGlobalVector(LookGroundId, GroundVector);
            Shader.SetGlobalFloat(LookNearFineId, FxKit.Preset >= QualityPreset.High ? 1f : 0f);
        }
    }
}
