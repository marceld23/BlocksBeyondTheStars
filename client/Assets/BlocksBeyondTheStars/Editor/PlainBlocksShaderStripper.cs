// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.EditorTools
{
    /// <summary>
    /// Leaves out the versions of the block shader that no device ever draws: the short one of Low and Potato
    /// (<see cref="GameLook.PlainBlocksKeyword"/>) together with the traced light, which is High's alone, and in the browser the
    /// short one altogether, because there every version is short already.
    /// </summary>
    public sealed class PlainBlocksShaderStripper : IPreprocessShaders
    {
        private const string BlockShader = "BlocksBeyondTheStars/BlockAtlas";
        private const string TracedKeyword = "_SCREEN_SPACE_IRRADIANCE";

        public int callbackOrder => 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (shader.name != BlockShader)
            {
                return;
            }

            var plain = shader.keywordSpace.FindKeyword(GameLook.PlainBlocksKeyword);
            var traced = shader.keywordSpace.FindKeyword(TracedKeyword);
            bool browser = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL;
            for (int i = data.Count - 1; plain.isValid && i >= 0; i--)
            {
                var keywords = data[i].shaderKeywordSet;
                if (keywords.IsEnabled(plain) && (browser || (traced.isValid && keywords.IsEnabled(traced))))
                {
                    data.RemoveAt(i);
                }
            }
        }
    }
}
