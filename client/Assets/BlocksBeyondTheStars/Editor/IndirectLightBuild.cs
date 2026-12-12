// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client.EditorTools
{
    /// <summary>
    /// Puts Unity's real-time indirect light (Surface Cache GI; #4361, ADR 0023) into a player build — and takes it out
    /// of the project again afterwards. The light needs a URP renderer of its own: a copy of the High renderer plus
    /// Unity's renderer feature, which the gameplay camera uses while the light is on (<c>IndirectLight.cs</c> finds it
    /// in the URP asset by the feature's type). That renderer is not committed: it is made from the High renderer for
    /// each build, so it cannot drift from it, and a build for a platform without the light never contains it — Unity
    /// fails a build whose URP asset carries the feature for a target that does not support it (the browser), and
    /// strips the light's shader variants and resources from a build that does not carry it.
    /// <para>The light is built into the Windows player only: the one platform it was measured and seen on.
    /// <c>BBS_INDIRECT_LIGHT=0</c> builds a Windows player without it (a comparison build).</para>
    /// <para>The Editor's play mode runs without it unless you add it by hand
    /// (<c>BlocksBeyondTheStars → Indirect light</c>); remove it again before you commit.</para>
    /// </summary>
    public static class IndirectLightBuild
    {
        private const string PipelinePath = "Assets/Settings/BlocksBeyondTheStarsURP.asset";
        private const string HighRendererPath = "Assets/Settings/BlocksBeyondTheStarsURP_Renderer.asset";
        private const string LitRendererPath = "Assets/Settings/BlocksBeyondTheStarsURP_Renderer_IndirectLight.asset";
        private const string FeatureName = "SurfaceCacheGI";

        /// <summary>What <see cref="Prepare"/> changed, for <see cref="Restore"/>.</summary>
        public sealed class Session
        {
            internal byte[] Pipeline;
            internal DefaultMeshBufferTarget MeshBuffers;
        }

        /// <summary>True when a build for <paramref name="target"/> carries the light.</summary>
        public static bool BuiltInto(BuildTarget target)
            => target == BuildTarget.StandaloneWindows64
               && !string.Equals(Environment.GetEnvironmentVariable("BBS_INDIRECT_LIGHT"), "0", StringComparison.Ordinal);

        /// <summary>Call before the player build, after the High renderer has its final features: adds the lit renderer
        /// when the build carries the light. Null when it does not (then nothing was changed). Removes what an aborted
        /// build left behind either way.</summary>
        public static Session Prepare(BuildTarget target)
        {
            Remove(); // an aborted build may have left the renderer in the project
            if (!BuiltInto(target))
            {
                Debug.Log($"BlocksBeyondTheStars indirect light: NOT built in ({target}).");
                return null;
            }

            var session = new Session
            {
                Pipeline = File.ReadAllBytes(PipelinePath),
                MeshBuffers = EditorGraphicsSettings.defaultMeshBufferTarget,
            };
            Add();
            return session;
        }

        /// <summary>Call after the player build, whatever its result: the project is as it was before
        /// <see cref="Prepare"/>. Never throws — a failed clean-up must not turn a good build into a failed one.</summary>
        public static void Restore(Session session)
        {
            if (session == null)
            {
                return;
            }

            try
            {
                Remove();
                EditorGraphicsSettings.defaultMeshBufferTarget = session.MeshBuffers;

                // The build also wrote its shader-variant filters into the URP asset; back to the committed file.
                File.WriteAllBytes(PipelinePath, session.Pipeline);
                AssetDatabase.ImportAsset(PipelinePath, ImportAssetOptions.ForceUpdate);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"BlocksBeyondTheStars indirect light: the renderer could not be removed again: {e.Message}");
            }
        }

        /// <summary>Adds the lit renderer to this project, for the Editor's play mode. Unity's feature refuses to run in
        /// the Editor unless meshes keep raw buffers, so that project default changes too.</summary>
        [MenuItem("BlocksBeyondTheStars/Indirect light/Add to this project (do not commit)")]
        public static void Add()
        {
            // The rays read every mesh's buffers on the graphics card. (Static batching, which the feature also
            // refuses, is off for the desktop players in ProjectSettings.asset.)
            EditorGraphicsSettings.defaultMeshBufferTarget = DefaultMeshBufferTarget.Raw;

            var renderer = MakeLitRenderer();
            var pipeline = LoadPipeline();
            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            Debug.Log($"BlocksBeyondTheStars: indirect light added — renderer {list.arraySize - 1} of the URP asset, "
                + $"static batching {(PlayerSettings.GetStaticBatchingForPlatform(EditorUserBuildSettings.activeBuildTarget) ? "ON (the light will not run)" : "off")}.");
        }

        /// <summary>Takes the lit renderer out of this project again (the URP asset's list entry and the generated
        /// asset) and puts the mesh buffer default back. Does nothing when it is not there.</summary>
        [MenuItem("BlocksBeyondTheStars/Indirect light/Remove from this project")]
        public static void Remove()
        {
            var pipeline = LoadPipeline();
            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            bool changed = false;
            for (int i = list.arraySize - 1; i > 0; i--)
            {
                // The lit renderer is always the last entry; an empty last entry is one whose asset is gone.
                var data = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (data != null && AssetDatabase.GetAssetPath(data) != LitRendererPath)
                {
                    break;
                }

                list.DeleteArrayElementAtIndex(i);
                changed = true;
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }

            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(LitRendererPath) != null || File.Exists(LitRendererPath))
            {
                AssetDatabase.DeleteAsset(LitRendererPath);
                changed = true;
            }

            if (changed)
            {
                EditorGraphicsSettings.defaultMeshBufferTarget = DefaultMeshBufferTarget.None;
                AssetDatabase.SaveAssets();
            }
        }

        private static UniversalRenderPipelineAsset LoadPipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            return pipeline != null ? pipeline : throw new InvalidOperationException($"Indirect light: no URP asset at {PipelinePath}.");
        }

        /// <summary>A fresh copy of the High renderer with Unity's feature added.</summary>
        private static UniversalRendererData MakeLitRenderer()
        {
            if (!AssetDatabase.CopyAsset(HighRendererPath, LitRendererPath))
            {
                throw new InvalidOperationException($"Indirect light: could not copy {HighRendererPath}.");
            }

            AssetDatabase.ImportAsset(LitRendererPath, ImportAssetOptions.ForceSynchronousImport);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(LitRendererPath);
            if (data == null)
            {
                throw new InvalidOperationException($"Indirect light: {LitRendererPath} did not import.");
            }

            var feature = ScriptableObject.CreateInstance<SurfaceCacheGIRendererFeature>();
            feature.name = FeatureName;
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            EditorUtility.SetDirty(data);

            // The renderer keeps a second list with each feature's local file id; it must match the first.
            var so = new SerializedObject(data);
            var feats = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = feats.arraySize;
            for (int i = 0; i < feats.arraySize; i++)
            {
                var f = feats.GetArrayElementAtIndex(i).objectReferenceValue;
                if (f != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long localId))
                {
                    map.GetArrayElementAtIndex(i).longValue = localId;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return data;
        }
    }
}
