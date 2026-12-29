// Preview tool (tools/workbench, never part of the game): renders the game's own ships and films into PNG/JPG files without a window.
// preview.ps1 copies this folder into a worktree for one run and takes it out again.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>The -executeMethod entry: opens the launcher scene without its shell and enters play mode.</summary>
    public static class PreviewEntry
    {
        public static void Run()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene("Assets/Scenes/Launcher.unity");
            foreach (var shell in UnityEngine.Object.FindObjectsByType<AppShell>(FindObjectsInactive.Include))
            {
                shell.gameObject.SetActive(false); // in memory only: no menu, no news, no update check, no crash reporter
            }

            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                cam.gameObject.SetActive(false);
            }

            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (Args.Value("-bbtsPreview") == null)
            {
                return;
            }

            var go = new GameObject("PreviewDriver");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<PreviewDriver>();
        }
    }

    internal static class Args
    {
        public static string Value(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.FindIndex(all, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }
    }

    /// <summary>Runs one group. Its steps go on in the last LateUpdate of a frame, so a picture shows the finished frame.</summary>
    [DefaultExecutionOrder(32000)]
    internal sealed class PreviewDriver : MonoBehaviour
    {
        public const float Step = 1f / 30f;

        private readonly Stack<IEnumerator> _steps = new Stack<IEnumerator>();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private string _mainThreadError;

        public static PreviewDriver Instance { get; private set; }

        public GameContent Content { get; private set; }

        public ClientSettings Settings { get; private set; }

        public string Out { get; private set; }

        public string[] Only { get; private set; }

        /// <summary>Work for every frame, in the Update phase after the game's own components.</summary>
        public Action EachUpdate;

        /// <summary>Work for every frame, in the LateUpdate phase before a picture may be taken.</summary>
        public Action EachLateUpdate;

        public double Seconds => _clock.Elapsed.TotalSeconds;

        private void Awake()
        {
            Instance = this;
            ShaderUtil.allowAsyncCompilation = false;
            Application.runInBackground = true;
            Time.captureDeltaTime = Step;
            UnityEngine.Random.InitState(20261228); // the same picture on every run
            Out = Args.Value("-bbtsOut");
            Only = (Args.Value("-bbtsOnly") ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
            Directory.CreateDirectory(Out);
            if (!AppPaths.IsPortableRedirect && AppPaths.Root == Application.persistentDataPath)
            {
                Fail("the data folder is not redirected (-dataDir): refusing to run on the player's own data");
                return;
            }

            Debug.Log($"[Preview] data folder {AppPaths.Root}, pictures {Out}, device {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}");
            Content = ContentLoader.LoadFromDirectory(Path.Combine(Application.streamingAssetsPath, "data"));
            BlocksBeyondTheStars.WorldGeneration.Sources.SourceTemplates.Validate(Content, w => Debug.LogWarning("[Content] " + w));
            PreviewDrafts.Join(Content);
            _steps.Push(Group(Args.Value("-bbtsPreview")));
        }

        private IEnumerator Group(string what)
        {
            switch (what)
            {
                case "ships": return PreviewShips.Ships(this);
                case "npc": return PreviewShips.Npcs(this);
                case "giants": return PreviewShips.Giants(this);
                case "vehicles": return PreviewVehicles.Run(this);
                case "figures": return PreviewFigures.Run(this);
                case "faces": return PreviewFaces.Run(this);
                case "intro": return PreviewFilm.Run(this);
                case "buildings": return PreviewBuildings.Run(this);
                default: throw new ArgumentException("unknown group " + what);
            }
        }

        /// <summary>The game's settings as the player of this preset has them, silent, in the throwaway folder.</summary>
        public void Apply(QualityPreset preset)
        {
            var s = new ClientSettings { Preset = preset, Language = Args.Value("-bbtsLang") ?? "de", MasterVolume = 0f, MusicVolume = 0f, SfxVolume = 0f, VoiceVolume = 0f };
            Reach.TrySet(s, "PresetAuto", false);
            s.Apply();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            AudioListener.volume = 0f;
            Settings = s;
        }

        private void Update() => Guarded(EachUpdate);

        private void LateUpdate()
        {
            Guarded(EachLateUpdate);
            double limit = double.Parse(Args.Value("-bbtsTimeout") ?? "900", CultureInfo.InvariantCulture);
            if (Seconds > limit)
            {
                Fail($"no end after {limit:0} s");
                return;
            }

            if (_mainThreadError != null)
            {
                return;
            }

            try
            {
                while (_steps.Count > 0)
                {
                    var top = _steps.Peek();
                    if (!top.MoveNext())
                    {
                        _steps.Pop();
                        continue;
                    }

                    if (top.Current is IEnumerator inner)
                    {
                        _steps.Push(inner);
                        continue;
                    }

                    return; // next frame
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
                return;
            }

            Debug.Log($"[Preview] done in {Seconds:0} s");
            _mainThreadError = string.Empty;
            EditorApplication.Exit(0);
        }

        private void Guarded(Action work)
        {
            if (work == null || _mainThreadError != null)
            {
                return;
            }

            try
            {
                work();
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        private void Fail(string why)
        {
            _mainThreadError = why;
            Debug.LogError("[Preview] FAILED: " + why);
            EditorApplication.Exit(3);
        }

        public static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        /// <summary>Frames that hardly move the game's clock, until something that is made on worker threads is there.</summary>
        /// <param name="hold">Called every frame of the wait, e.g. to stop a film's own clock.</param>
        public IEnumerator Until(Func<bool> ready, float realSeconds, string what, Action hold = null)
        {
            double end = Seconds + realSeconds, start = Seconds;
            Time.captureDeltaTime = hold != null ? Step : 1e-4f; // a held film may let everything else run on
            while (!ready() && Seconds < end)
            {
                yield return null;
                hold?.Invoke();
            }

            Time.captureDeltaTime = Step;
            Debug.Log(ready() ? $"[Preview] {what}: ready after {Seconds - start:0.0} s" : $"[Preview] WARNING {what}: not ready after {realSeconds:0} s");
        }

        public bool Wants(string key) => Only.Length == 0 || Only.Any(o => string.Equals(o, key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Members by name: the tool has to compile against worktrees in which the private parts of the game differ.</summary>
    internal static class Reach
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static IEnumerable<Type> Line(Type t)
        {
            for (; t != null && t != typeof(object); t = t.BaseType)
            {
                yield return t;
            }
        }

        public static bool TryGet(object target, string name, out object value) => TryGet(target.GetType(), target, name, out value);

        public static bool TryGet(Type type, object target, string name, out object value)
        {
            foreach (var t in Line(type))
            {
                if (t.GetField(name, Any) is { } f)
                {
                    value = f.GetValue(f.IsStatic ? null : target);
                    return true;
                }

                if (t.GetProperty(name, Any) is { CanRead: true } p && p.GetIndexParameters().Length == 0)
                {
                    value = p.GetValue(p.GetMethod.IsStatic ? null : target);
                    return true;
                }
            }

            value = null;
            return false;
        }

        public static object Get(object target, string name)
            => TryGet(target, name, out var v) ? v : throw new MissingMemberException(target.GetType().FullName, name);

        public static T Static<T>(Type type, string name)
            => TryGet(type, null, name, out var v) ? (T)v : throw new MissingMemberException(type.FullName, name);

        public static bool TrySet(object target, string name, object value)
        {
            foreach (var t in Line(target.GetType()))
            {
                var f = t.GetField(name, Any) ?? t.GetField("<" + name + ">k__BackingField", Any);
                if (f != null)
                {
                    f.SetValue(target, value);
                    return true;
                }

                if (t.GetProperty(name, Any) is { CanWrite: true } p)
                {
                    p.SetValue(target, value);
                    return true;
                }
            }

            return false;
        }

        public static void Set(object target, string name, object value)
        {
            if (!TrySet(target, name, value))
            {
                throw new MissingMemberException(target.GetType().FullName, name);
            }
        }

        public static object Call(object target, string name, params object[] args) => CallOn(target.GetType(), target, name, args);

        /// <summary>The method of this name whose first parameters take <paramref name="args"/>; the others get their defaults.</summary>
        public static object CallOn(Type type, object target, string name, params object[] args)
        {
            foreach (var t in Line(type))
            {
                foreach (var m in t.GetMethods(Any).Where(m => m.Name == name).OrderBy(m => m.GetParameters().Length))
                {
                    var ps = m.GetParameters();
                    if (ps.Length < args.Length || (!m.IsStatic && target == null)
                        || args.Where((a, i) => a == null ? ps[i].ParameterType.IsValueType : !ps[i].ParameterType.IsInstanceOfType(a)).Any())
                    {
                        continue;
                    }

                    var full = new object[ps.Length];
                    for (int i = 0; i < ps.Length; i++)
                    {
                        full[i] = i < args.Length ? args[i]
                            : ps[i].HasDefaultValue && ps[i].DefaultValue != DBNull.Value ? ps[i].DefaultValue
                            : ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
                    }

                    try
                    {
                        return m.Invoke(m.IsStatic ? null : target, full);
                    }
                    catch (TargetInvocationException e) when (e.InnerException != null)
                    {
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                    }
                }
            }

            throw new MissingMethodException(type.FullName, name + "(" + args.Length + ")");
        }
    }

    /// <summary>A camera's picture as a file, and the list the contact sheets are made from.</summary>
    internal static class Shot
    {
        public static RenderTexture Target(int w, int h, bool msaa)
        {
            int samples = msaa && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a ? Mathf.Max(1, a.msaaSampleCount) : 1;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = samples, name = "Preview" };
            rt.Create();
            return rt;
        }

        /// <summary>A whole run replaces the last one: a picture that is no longer made must not look like a new one.</summary>
        public static void Fresh(string folder)
        {
            if (Directory.Exists(folder))
            {
                foreach (string old in Directory.GetFiles(folder, "*.jpg").Concat(Directory.GetFiles(folder, "index.tsv")))
                {
                    File.Delete(old);
                }
            }
        }

        public static void Save(RenderTexture rt, string folder, string name, string row, string column)
        {
            var before = RenderTexture.active;
            var plain = RenderTexture.GetTemporary(rt.width, rt.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, plain); // resolves the samples
            RenderTexture.active = plain;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(plain);

            var px = tex.GetPixels32();
            long sum = 0;
            int white = 0, black = 0;
            foreach (var p in px)
            {
                int l = ((p.r * 54) + (p.g * 183) + (p.b * 19)) >> 8;
                sum += l;
                white += l > 250 ? 1 : 0;
                black += l < 3 ? 1 : 0;
            }

            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), tex.EncodeToJPG(93));
            File.AppendAllText(Path.Combine(folder, "index.tsv"), string.Join("\t", name + ".jpg", row, column) + "\n");
            Debug.Log($"[Preview] {name} mean {(float)sum / px.Length:0.0} white {100f * white / px.Length:0.0}% black {100f * black / px.Length:0.0}%");
            UnityEngine.Object.Destroy(tex);
        }
    }
}
#endif
