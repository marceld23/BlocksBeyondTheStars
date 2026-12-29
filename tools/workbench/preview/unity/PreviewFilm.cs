// Preview tool (tools/workbench, never part of the game): plays the game's own intro film step by step and photographs it with its captions.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>The whole screen as a picture: the film's cameras into one texture, the overlay canvases over it. An overlay canvas
    /// goes to the screen only, so its canvas is handed to a second camera with the same size; the elements stay as they are.</summary>
    internal sealed class ScreenPicture
    {
        private static readonly Vector3 Aside = new Vector3(0f, -20000f, 0f); // where no film camera sees the canvases

        private readonly RenderTexture _scene, _screen;
        private readonly GameObject _root;
        private readonly Camera _ui;
        private readonly Canvas _back;
        private readonly HashSet<Canvas> _taken = new HashSet<Canvas>();

        public ScreenPicture(int w, int h)
        {
            _scene = Shot.Target(w, h, msaa: true);
            _screen = Shot.Target(w, h, msaa: false);
            _root = new GameObject("PreviewScreen");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            var go = new GameObject("PreviewUiCamera");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = Aside;
            _ui = go.AddComponent<Camera>();
            _ui.enabled = false;
            _ui.orthographic = true;
            _ui.orthographicSize = 5f;
            _ui.nearClipPlane = 0.1f;
            _ui.farClipPlane = 100f;
            _ui.clearFlags = CameraClearFlags.SolidColor;
            _ui.backgroundColor = Color.black;
            _ui.allowHDR = false;
            _ui.allowMSAA = false;
            _ui.targetTexture = _screen;
            var data = _ui.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;

            var picture = new GameObject("Picture");
            picture.transform.SetParent(_root.transform, false);
            _back = picture.AddComponent<Canvas>();
            _back.renderMode = RenderMode.ScreenSpaceCamera;
            _back.worldCamera = _ui;
            _back.planeDistance = 90f;
            _back.sortingOrder = -32000;
            var image = new GameObject("Image").AddComponent<RawImage>();
            image.transform.SetParent(picture.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.texture = _scene;
            image.material = new Material(Shader.Find("Unlit/Texture")); // the texture's alpha is no transparency
        }

        private IEnumerable<Camera> FilmCameras()
            => Camera.allCameras.Where(c => c != _ui && (c.targetTexture == null || c.targetTexture == _scene)).OrderBy(c => c.depth);

        /// <summary>Every frame: new cameras and canvases of the film get this picture's size before they lay anything out.</summary>
        public void Adopt()
        {
            foreach (var cam in FilmCameras())
            {
                cam.targetTexture = _scene;
            }

            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (canvas != _back && canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = _ui;
                    canvas.planeDistance = 10f;
                    _taken.Add(canvas);
                }
            }
        }

        public void Render()
        {
            foreach (var cam in FilmCameras().ToList())
            {
                cam.Render();
            }
        }

        public void Save(string folder, string name, string row, string column)
        {
            Canvas.ForceUpdateCanvases();
            _ui.Render();
            Shot.Save(_screen, folder, name, row, column);
        }

        public void Dispose()
        {
            foreach (var cam in Camera.allCameras.Where(c => c.targetTexture == _scene))
            {
                cam.targetTexture = null;
            }

            UnityEngine.Object.Destroy(_root);
            _scene.Release();
            _screen.Release();
        }
    }

    internal static class PreviewFilm
    {
        /// <summary>A shell that never wakes up: the film asks it for texts, settings, content and the phase only.</summary>
        public static AppShell SleepingShell(PreviewDriver d)
        {
            var host = new GameObject("PreviewShell");
            host.SetActive(false);
            var shell = host.AddComponent<AppShell>();
            shell.SetSettingsForTest(d.Settings);
            var locale = GameLocaleExtensions.Parse(d.Settings.Language);
            Reach.Set(shell, "Content", d.Content);
            Reach.Set(shell, "Localizer", d.Content.CreateLocalizer(locale));
            Reach.Set(shell, "ContentReady", true);
            Reach.Set(shell, "Phase", ShellPhase.Intro);
            UiKit.Localize = shell.L;
            return shell;
        }

        public static IEnumerator Run(PreviewDriver d)
        {
            string quality = Args.Value("-bbtsQuality");
            d.Apply(quality != null ? (QualityPreset)Enum.Parse(typeof(QualityPreset), quality, true) : QualityPreset.High);
            string aspects = Args.Value("-bbtsAspects") ?? "16:9,4:3,21:9";
            foreach (string aspect in aspects.Split(','))
            {
                var (w, h) = aspect switch
                {
                    "4:3" => (1440, 1080),
                    "21:9" => (2520, 1080),
                    _ => (1920, 1080),
                };
                yield return Play(d, aspect, w, h);
            }
        }

        /// <summary>One showing of the film in one shape of screen.</summary>
        private static IEnumerator Play(PreviewDriver d, string aspect, int w, int h)
        {
            var shell = SleepingShell(d);
            var film = new IntroCinematic(shell);
            var screen = new ScreenPicture(w, h);
            film.BeginReplay();
            bool wide = aspect == "16:9";
            string folder = Path.Combine(d.Out, wide ? "intro" : "intro_" + aspect.Replace(':', 'x'));
            bool fallback = string.Equals(Args.Value("-bbtsEnding"), "short", StringComparison.OrdinalIgnoreCase);
            if (fallback)
            {
                folder += "_short";
            }

            if (d.Only.Length == 0)
            {
                Shot.Fresh(folder); // a film that has changed must not leave old seconds between the new ones
            }

            d.EachUpdate = film.Update;
            d.EachLateUpdate = screen.Adopt;
            yield return null;
            yield return null;
            var watch = new FilmWatch(film);
            if (fallback)
            {
                Debug.Log("[Preview] short ending: " + (watch.DropStage() ? "the stage was taken away" : "this film has no stage"));
            }

            yield return d.Until(() => !watch.Waiting(fallback), 180f, aspect + " film's maps and stages", watch.Hold());
            var times = Times(d.Only, watch, wide);
            float length = watch.Total;
            Debug.Log($"[Preview] film {watch.Total:0.0} s, {times.Count} pictures at {aspect}, clock {watch.Clock}");
            int next = 0;
            float last = -1f;
            while (shell.Phase == ShellPhase.Intro && (next < times.Count || (watch.HoldAt is { } fork && watch.Now < fork + 0.2f)))
            {
                float now = watch.Now;
                if (!Mathf.Approximately(watch.Total, length))
                {
                    // The film has chosen its ending: from here on its other half is planned.
                    length = watch.Total;
                    times = Times(d.Only, watch, wide);
                    next = times.FindIndex(t => t >= now - 1e-3f);
                    next = next < 0 ? times.Count : next;
                    Debug.Log($"[Preview] film now {length:0.0} s, {times.Count - next} pictures to come");
                }

                if (now < last - 0.01f)
                {
                    break; // it began again: over
                }

                last = now;
                bool take = next < times.Count && now >= times[next] - 1e-3f;
                if (take || (next < times.Count && now >= times[next] - (3.5f * PreviewDriver.Step)))
                {
                    screen.Render(); // the frames before a picture too: what looks back at the last frame has one
                }

                if (take)
                {
                    string shot = watch.ShotAt(now);
                    if (now - times[next] > 1.5f * PreviewDriver.Step)
                    {
                        Debug.LogWarning($"[Preview] WARNING the picture for {times[next]:0.00} s shows {now:0.00} s");
                    }

                    screen.Save(folder, string.Format(CultureInfo.InvariantCulture, "s{0:00.0}_{1}", times[next], shot).Replace(' ', '_'),
                        shot, string.Format(CultureInfo.InvariantCulture, "{0:0.0} s  {1}", times[next], shot));
                    while (next < times.Count && times[next] <= now + 1e-3f)
                    {
                        next++;
                    }
                }

                // A stage that is still being built must not run into its cut (unless the short ending is wanted).
                if (watch.Waiting(fallback) && watch.HoldAt is { } hold && now >= hold - 0.2f && now < hold)
                {
                    yield return d.Until(() => !watch.Waiting(fallback), 180f, "the landscape before its cut", watch.Hold());
                }

                yield return null;
            }

            Debug.Log($"[Preview] {aspect}: ended at {last:0.0} s, picture {next} of {times.Count}");
            d.EachUpdate = null;
            shell.GoTo(ShellPhase.MainMenu);
            film.Update(); // takes its rig down
            yield return PreviewDriver.Frames(3);
            foreach (var left in UnityEngine.Object.FindObjectsByType<CinematicFrame>(FindObjectsInactive.Include))
            {
                UnityEngine.Object.Destroy(left.gameObject); // the new film's frame opens over the menu for a moment: not over the next showing
            }

            screen.Dispose();
            d.EachLateUpdate = null;
            UnityEngine.Object.Destroy(shell.gameObject);
            yield return PreviewDriver.Frames(3);
        }

        /// <summary>Two pictures a second, or the asked seconds ("7.5") and stretches ("12-20"); the other shapes get one per shot.</summary>
        private static List<float> Times(string[] only, FilmWatch watch, bool wide)
        {
            var all = Enumerable.Range(1, Mathf.FloorToInt((watch.Total - 0.1f) * 2f)).Select(i => i * 0.5f).ToList();
            var picked = new List<float>();
            foreach (string o in only)
            {
                var ends = o.Split('-').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                picked.AddRange(ends.Length == 1 ? new[] { ends[0] } : all.Where(t => t >= ends[0] && t <= ends[1]));
            }

            if (picked.Count > 0)
            {
                return picked.Where(t => t < watch.Total).Distinct().OrderBy(t => t).ToList();
            }

            return wide ? all : watch.Middles();
        }
    }

    /// <summary>The film's clock, length and shots, found by their shape: today's film has a <see cref="CinematicTimeline"/> of legs, the
    /// new one a timeline of shots with names.</summary>
    internal sealed class FilmWatch
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] ClockNames = { "_elapsed", "_clock", "_time", "_now", "_t", "_seconds" };

        private readonly IntroCinematic _film;
        private readonly FieldInfo _clock;

        public FilmWatch(IntroCinematic film)
        {
            _film = film;
            _clock = ClockNames.Select(n => typeof(IntroCinematic).GetField(n, All)).FirstOrDefault(f => f != null && f.FieldType == typeof(float))
                ?? throw new MissingFieldException("IntroCinematic has no clock the preview tool knows (" + string.Join(", ", ClockNames) + ")");
        }

        public string Clock => _clock.Name;

        public float Now => (float)_clock.GetValue(_film);

        /// <summary>Keeps the film's clocks where they are now (its own, and the one its fade-in goes by), for as long as the action is
        /// called every frame.</summary>
        public Action Hold()
        {
            var clocks = typeof(IntroCinematic).GetFields(All).Where(f => !f.IsStatic && !f.IsInitOnly && f.FieldType == typeof(float))
                .Select(f => (Field: f, Value: f.GetValue(_film))).ToList();
            return () => clocks.ForEach(c => c.Field.SetValue(_film, c.Value));
        }

        /// <summary>The film as it stands now: the new one may change its ending while it plays, so it is asked anew.</summary>
        private object Timeline
        {
            get
            {
                object found = null;
                foreach (var f in typeof(IntroCinematic).GetFields(All))
                {
                    object v = typeof(object).IsAssignableFrom(f.FieldType) && !f.FieldType.IsValueType ? f.GetValue(f.IsStatic ? null : _film) : null;
                    if (v != null && Reach.TryGet(v, "Total", out var total) && total is float && v.GetType().GetMethod("At", All) != null)
                    {
                        found = f.IsStatic ? found ?? v : v; // the one in use before a fixed one
                    }
                }

                return found ?? throw new MissingFieldException("IntroCinematic has no timeline the preview tool knows");
            }
        }

        public float Total => (float)Reach.Get(Timeline, "Total");

        public string ShotAt(float t)
        {
            object at = Reach.Call(Timeline, "At", t);
            if (Reach.TryGet(at, "Item2", out var shot) && shot != null && Reach.TryGet(shot, "Id", out var id))
            {
                return (int)Reach.Get(at, "Item1") + 1 + " " + id;
            }

            return "leg " + ((int)Reach.Get(at, "Item1") + 1);
        }

        /// <summary>The middle of every shot.</summary>
        public List<float> Middles()
        {
            var middles = new List<float>();
            float start = 0f;
            string name = ShotAt(0.01f);
            for (float t = 0.05f; t <= Total; t += 0.05f)
            {
                string at = t >= Total - 0.05f ? null : ShotAt(t);
                if (at != name)
                {
                    middles.Add(Mathf.Round((start + t) * 10f) / 20f);
                    (start, name) = (t, at);
                }
            }

            return middles;
        }

        /// <summary>The second at which the new film chooses its ending (IntroFilm.Fork); none in today's film.</summary>
        public float? HoldAt
        {
            get
            {
                var type = typeof(CinematicTimeline).Assembly.GetType("BlocksBeyondTheStars.Client.Film.IntroFilm");
                return type != null && Reach.TryGet(type, null, "Fork", out var fork) && fork is float f ? f : (float?)null;
            }
        }

        /// <summary>Takes the film's landscape away, as its own fork does when that is not ready: the film ends in orbit.</summary>
        public bool DropStage()
        {
            var f = typeof(IntroCinematic).GetField("_stage", All);
            object stage = f?.GetValue(_film);
            if (stage == null)
            {
                return false;
            }

            Reach.Call(stage, "Leave");
            f.SetValue(_film, null);
            return true;
        }

        /// <summary>Whether something the film shows is still being made: the globe's map (in a set of the film's), or a stage that has
        /// a "Ready".</summary>
        public bool Waiting(bool withoutStages)
            => Parts(_film).Any(part => MapMissing(part) || Parts(part).Any(MapMissing)
                || (!withoutStages && Reach.TryGet(part, "Ready", out var ready) && ready is false && !Failed(part) && !Parts(part).Any(Failed)));

        /// <summary>A landscape that will not come: the film goes on without it, as in the game.</summary>
        private static bool Failed(object part) => Reach.TryGet(part, "Failed", out var failed) && failed is true;

        private static bool MapMissing(object part) => Reach.TryGet(part, "MapReady", out var map) && map is false;

        /// <summary>The game's own objects one object holds in its fields.</summary>
        private static List<object> Parts(object owner)
            => owner.GetType().GetFields(All)
                .Where(f => !f.IsStatic && !f.FieldType.IsValueType && f.FieldType != typeof(AppShell) && f.FieldType.Namespace?.StartsWith("BlocksBeyondTheStars", StringComparison.Ordinal) == true
                    && !typeof(Delegate).IsAssignableFrom(f.FieldType))
                .Select(f => f.GetValue(owner)).Where(v => v != null && !(v is UnityEngine.Object u && u == null)).ToList();
    }
}
#endif
