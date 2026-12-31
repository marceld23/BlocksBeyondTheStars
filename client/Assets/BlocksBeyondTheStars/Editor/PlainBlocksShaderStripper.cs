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
    /// Leaves out the versions of the world's shaders that no device ever draws: the short one of Low and Potato
    /// (<see cref="GameLook.PlainBlocksKeyword"/>) and Medium's (<see cref="GameLook.MiddleBlocksKeyword"/>) together with the traced
    /// light, which is High's alone, or with each other, and in the browser both altogether, because there every version is short
    /// already. So a browser build has no variant more for the keywords.
    /// </summary>
    public sealed class PlainBlocksShaderStripper : IPreprocessShaders
    {
        private const string TracedKeyword = "_SCREEN_SPACE_IRRADIANCE";

        public int callbackOrder => 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            var plain = shader.keywordSpace.FindKeyword(GameLook.PlainBlocksKeyword); // not valid = a shader without a short version
            var middle = shader.keywordSpace.FindKeyword(GameLook.MiddleBlocksKeyword); // fewer shaders have this one
            var traced = shader.keywordSpace.FindKeyword(TracedKeyword);
            bool browser = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL;
            for (int i = data.Count - 1; plain.isValid && i >= 0; i--)
            {
                var keywords = data[i].shaderKeywordSet;
                bool isPlain = keywords.IsEnabled(plain), isMiddle = middle.isValid && keywords.IsEnabled(middle);
                bool isTraced = traced.isValid && keywords.IsEnabled(traced);
                if ((isPlain && isMiddle) || ((isPlain || isMiddle) && (browser || isTraced)))
                {
                    data.RemoveAt(i);
                }
            }
        }
    }
}
