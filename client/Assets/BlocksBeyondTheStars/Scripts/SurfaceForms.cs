// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The forms of sand, earth, rock, snow, ice, crystal, bark and wood as one texture array for the block shader
    /// (<c>NearSurface.hlsl</c>, LOOK.md §4), there only while the finer light runs: 14 MB on the graphics card. Unity packs no array
    /// at run time, and its packed formats would leave a calm slope a handful of steps. The files are read and worked out off the main
    /// thread and handed over a layer a frame; until the last one is there, and where the files are missing, the blocks show the painted tile with its old grain.
    /// </summary>
    internal static class SurfaceForms
    {
        /// <summary>Measurement switch (off in play): <c>surfaceforms=off</c> draws the painted tiles with their old grain and no form.</summary>
        public static bool Off;

        private static readonly int FormsId = Shader.PropertyToID("_Sc_SurfaceForms");

        private static Texture2DArray _forms;
        private static Loading _loading;
        private static bool _missing;

        /// <summary>The shader may read the forms.</summary>
        public static bool Shown => _forms != null && !Off;

        /// <summary>Once a frame: loads the forms where they are <paramref name="wanted"/> and gives their memory back where they no
        /// longer are, as after a change of the preset. A texture that was lost is built again.</summary>
        public static void Keep(bool wanted)
        {
            if (!wanted || _missing)
            {
                Release();
                return;
            }

            if (_forms == null)
            {
                _loading ??= new Loading();
                Step();
            }

            if (_forms != null)
            {
                Shader.SetGlobalTexture(FormsId, _forms);
            }
        }

        private static void Step()
        {
            if (!_loading.Next(out string trouble))
            {
                return;
            }

            if (trouble != null)
            {
                _missing = true; // said once; the files do not come back while the game runs
                Debug.LogWarning("[SurfaceForms] The blocks keep the painted tile with its old grain: " + trouble);
                Release();
                return;
            }

            _forms = _loading.Take();
            _loading = null;
        }

        private static void Release()
        {
            _loading?.Drop();
            _loading = null;
            if (_forms != null)
            {
                Object.Destroy(_forms);
                _forms = null;
            }
        }

        private static string Folder()
        {
#if UNITY_EDITOR
            return Path.Combine(Application.dataPath, "..", "SurfaceForms"); // the tracked files: a fresh checkout needs no sync
#else
            return Path.Combine(Application.streamingAssetsPath, "surface_forms");
#endif
        }

        /// <summary>One run of loading. It owns its buffers, so a run that was given up may still finish its layer.</summary>
        private sealed class Loading
        {
            private readonly string _folder = Folder();
            private readonly byte[][] _mips = SurfaceFormMaps.NewLayer();
            private readonly float[] _room = SurfaceFormMaps.NewRoom();
            private Texture2DArray _array;
            private Task<string> _work;
            private int _layer;

            /// <summary>One step a frame; true when the run is over, with what went wrong or null.</summary>
            public bool Next(out string trouble)
            {
                trouble = null;
#if UNITY_WEBGL && !UNITY_EDITOR
                trouble = "the browser build has none"; // and no threads; it never asks
                return true;
#else
                if (_work == null)
                {
                    _array = NewArray();
                    _work = Start(0);
                    return false;
                }

                if (!_work.IsCompleted)
                {
                    return false;
                }

                trouble = _work.IsFaulted ? _work.Exception?.GetBaseException().Message ?? "?" : _work.Result;
                if (trouble != null)
                {
                    return true;
                }

                for (int m = 0; m < SurfaceFormMaps.MipCount; m++)
                {
                    _array.SetPixelData(_mips[m], m, _layer);
                }

                _layer++;
                if (_layer < SurfaceFormMaps.Names.Length)
                {
                    _work = Start(_layer);
                    return false;
                }

                _array.Apply(false, true);
                return true;
#endif
            }

            public Texture2DArray Take()
            {
                var done = _array;
                _array = null;
                return done;
            }

            public void Drop()
            {
                if (_array != null)
                {
                    Object.Destroy(_array);
                    _array = null;
                }
            }

            private Task<string> Start(int layer) => Task.Run(() => Work(layer));

            private string Work(int layer)
            {
                string file = Path.Combine(_folder, "form_" + SurfaceFormMaps.Names[layer] + ".bytes");
                if (!File.Exists(file))
                {
                    return file + " is missing";
                }

                byte[] height = File.ReadAllBytes(file);
                if (height.Length != SurfaceFormMaps.SourceBytes)
                {
                    return file + " has " + height.Length + " bytes";
                }

                SurfaceFormMaps.Fill(height, SurfaceFormMaps.Steepest[layer], _mips, _room);
                return null;
            }

            private static Texture2DArray NewArray()
                => new Texture2DArray(
                    SurfaceFormMaps.Size, SurfaceFormMaps.Size, SurfaceFormMaps.Names.Length, TextureFormat.RGBA32, SurfaceFormMaps.MipCount, true, true)
                {
                    name = "SurfaceForms",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    ignoreMipmapLimit = true, // the slopes are scaled to the first mip
                };
        }
    }
}
