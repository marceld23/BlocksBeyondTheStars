// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client.EditorTools
{
    /// <summary>
    /// Keeps the indirect light's shader passes out of the builds that do not carry the light (#4361, ADR 0023). Unity's
    /// light reads every surface's normal from a <c>DepthNormals</c> pass, so the game's opaque shaders got one. Only
    /// the lit renderer ever draws it; in a build without that renderer (Linux, macOS, the browser) it would be dead
    /// weight in the download and in the shader compile. Unity strips its own share (the light's <c>Meta</c> pass and
    /// keyword variants) by itself; this removes ours.
    /// </summary>
    public sealed class IndirectLightShaderStripper : IPreprocessShaders
    {
        private const string ShaderPrefix = "BlocksBeyondTheStars/";
        private static readonly ShaderTagId LightMode = new ShaderTagId("LightMode");
        private static readonly ShaderTagId DepthNormals = new ShaderTagId("DepthNormals");

        public int callbackOrder => 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (data.Count == 0 || IndirectLightBuild.BuiltInto(EditorUserBuildSettings.activeBuildTarget)
                || !shader.name.StartsWith(ShaderPrefix, System.StringComparison.Ordinal))
            {
                return;
            }

            if (shader.FindPassTagValue((int)snippet.pass.SubshaderIndex, (int)snippet.pass.PassIndex, LightMode) == DepthNormals)
            {
                data.Clear();
            }
        }
    }
}
