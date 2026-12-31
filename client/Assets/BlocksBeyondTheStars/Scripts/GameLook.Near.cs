// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The material of the blocks close to the player, on a desktop client on Medium and High (<c>NearSurface.hlsl</c>): the
    /// forms of sand, earth, rock, snow, ice, crystal and wood (<see cref="SurfaceForms"/>), the calmer joints and the soft patches of open
    /// ground, and the wear of metal. On Medium the forms end sooner and the wear is shorter; the joints and the patches are the same there. Low,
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

        /// <summary>What the block shader draws of it at the slider's setting: x = the forms (candy keeps smooth faces; 0 while there are none to show), y = how calm the
        /// joints of flat ground are, z = the ground patches, w = the wear of metal (candy polishes it). All 0 = none.</summary>
        public static Vector4 NearVector => !FineLight || LookProbe.NearDetailOff
            ? Vector4.zero
            : new Vector4(
                SurfaceForms.Shown ? Styled(1.25f, 1f, 0.25f) : 0f,
                CalmJointsOff ? 0f : Styled(1f, 1f, 0.7f),
                GroundPatchesOff ? 0f : Styled(0.6f, GroundPatches, 0.4f),
                MetalWearOff ? 0f : Styled(1.2f, 1f, 0.4f));

        /// <summary>How open ground as a whole takes the light, near and far (<c>LookSurface.hlsl</c>): x = how far pale ground in full
        /// sun is held below white, y = a plain of crystal is drawn as one body of stone instead of a field of tiles. All 0 = none.</summary>
        public static Vector4 GroundVector => !FineLight || LookProbe.NearDetailOff ? Vector4.zero : new Vector4(1f, 1f, 0f, 0f);

        /// <summary>The short version of the world's shaders for Low and Potato (blocks, water and glass, models, far land, sky and
        /// clouds): the same picture, but the compiler knows that what starts at Medium is 0 and leaves it out. The browser has those
        /// zeros built in and is built without this version.</summary>
        public const string PlainBlocksKeyword = "BBTS_PLAIN_BLOCKS";

        /// <summary>This preset draws with the short version. It hangs on the preset alone: the water's screen effects start at Medium on
        /// every device, and the short version has none.</summary>
        public static bool PlainBlocks => (FxKit.Preset < QualityPreset.Medium || LookProbe.FineBlocksOff) && Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Medium's version of the shaders for blocks, water and models (#4886): High's without the parts whose switches only
        /// High ever sets (<c>BBTS_HIGH_SWITCH</c>). Behind a branch that never runs those parts still kept their registers.</summary>
        public const string MiddleBlocksKeyword = "BBTS_MIDDLE_BLOCKS";

        /// <summary>This preset draws with Medium's version: a desktop client on Medium. High draws without a keyword.</summary>
        public static bool MiddleBlocks => HighDetails.DesktopClass && FxKit.Preset == QualityPreset.Medium && !PlainBlocks && !LookProbe.MiddleBlocksOff;

        /// <summary>Chooses the version, one of the two or neither, with every change of the preset (<see cref="ConfigureTier"/>) and
        /// every frame with the finer light, for the probe's switches.</summary>
        private static void PublishPlainBlocks()
        {
            bool plain = PlainBlocks, middle = MiddleBlocks;
            SetVersion(PlainBlocksKeyword, plain, on: false); // the old one off first: never both
            SetVersion(MiddleBlocksKeyword, middle, on: false);
            SetVersion(PlainBlocksKeyword, plain, on: true);
            SetVersion(MiddleBlocksKeyword, middle, on: true);
        }

        /// <summary>Switches a keyword that is not as <paramref name="wanted"/>, if that means switching it <paramref name="on"/>.</summary>
        private static void SetVersion(string keyword, bool wanted, bool on)
        {
            if (wanted != on || Shader.IsKeywordEnabled(keyword) == on)
            {
                return;
            }

            if (on) Shader.EnableKeyword(keyword);
            else Shader.DisableKeyword(keyword);
        }

        /// <summary>Tells the block shader about the material up close, every frame with the finer light.</summary>
        private static void PublishNearSurface()
        {
            PublishPlainBlocks();
            SurfaceForms.Keep(FineLight);
            Shader.SetGlobalVector(LookNearId, NearVector);
            Shader.SetGlobalVector(LookGroundId, GroundVector);
            Shader.SetGlobalFloat(LookNearFineId, FxKit.Preset >= QualityPreset.High ? 1f : 0f);
        }
    }
}
