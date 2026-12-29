// Preview tool (tools/workbench, never part of the game): the stock face of the game's own figures in every mood.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>One picture per person: a column per mood, a row per distance. Every cell is cut out of the player's own picture: a head
    /// has as many pixels as it has at that distance on a 1080-line screen with the game's view angle of 80 degrees, so what cannot be
    /// read here cannot be read in the game. <c>talk_*</c> shows the five shapes of a talking mouth, the startle and two mixed moods.
    /// <c>-Only</c> takes people by name.</summary>
    internal static class PreviewFaces
    {
        private const int Cell = 200;

        /// <summary>The view angle in which a cell has the pixels per degree of the game's picture.</summary>
        private static readonly float Lens = 2f * Mathf.Rad2Deg * Mathf.Atan(Cell / 1080f * Mathf.Tan(40f * Mathf.Deg2Rad));

        private static readonly float[] Distances = { 1.5f, 3f, 8f };

        private static readonly (string Key, Action<PlayerAvatar> Dress)[] People =
        {
            ("light", a => Person(a, 0xFFE0C4, 0x3D7EBF, 2, 3, LowerFace.Bare)),
            ("middle", a => Person(a, 0xC68642, 0x5C9950, 4, 4, LowerFace.Bare)),
            ("dark", a => Person(a, 0x4A2A15, 0xECECEC, 0, 9, LowerFace.Bare)),
            ("dark_moustache", a => Person(a, 0x6B3F1E, 0xE0B23C, 1, 5, LowerFace.Moustache)),
            ("full_beard", a => Person(a, 0xE8B98A, 0x8A6A45, 6, 7, LowerFace.FullBeard)),
            ("child", a => { Person(a, 0xE8B98A, 0xE0B23C, 1, 2, LowerFace.Bare); a.SetChildProportions(); }),
            ("android", a => Machine(a, 0xBFC7CF, 0x8A63BF, 0x777C85)),
            ("guard", a => { Machine(a, 0x3A1F5C, 0x4B2A78, 0x2C1746); a.SetGuardianLook(); }),
            ("robber", PreviewFigures.Robber),
            ("teacher", a => { Person(a, 0xD9A066, 0x5C9950, 3, 6, LowerFace.Bare); a.SetTownLifeLook(TownLifeLook.For(TownLifeLook.TeacherKey)); }),
            ("cyborg", a => { Person(a, 0xE8B98A, 0x5C9950, 3, 1, LowerFace.Bare); a.SetCyborgLook(1); }), // seed 1: a robot eye on the right
            ("close_eyes", a => Person(a, 0xC68642, 0x3D7EBF, 4, CloseEyes(), LowerFace.Bare)),
            ("player", a => a.Build(new ClientSettings())),
        };

        /// <summary>The first face whose eyes sit as close as they come.</summary>
        private static int CloseEyes()
        {
            int seed = 1;
            while (FaceShape.For(seed, LowerFace.Bare).EyeX > 0.0905f)
            {
                seed++;
            }

            return seed;
        }

        public static IEnumerator Run(PreviewDriver d)
        {
            string folder = Path.Combine(d.Out, "faces");
            Directory.CreateDirectory(folder);
            d.Apply(QualityPreset.High);
            var stage = new FlightStage(d);
            var game = stage.Game;
            const float morning = 0.40f;
            game.SpaceViewActive = false;
            Reach.Set(game, "Environment", new BlocksBeyondTheStars.Networking.Messages.WorldEnvironment { TimeOfDay = morning, CloudDensity = 0.1f, AtmosphereDensity = 0.3f, FloraTint = 0x6FA84A, SkyColor = 0x7FB6EE });
            game.PlayerPosition = Vector3.zero;
            game.SetCaptureEnvironment(morning, "clear");
            game.RequestCaptureSnap();
            d.EachUpdate = null;
            var picture = Shot.Target(Cell, Cell, msaa: true);
            var before = stage.Camera.targetTexture;
            stage.Camera.targetTexture = picture;
            yield return PreviewDriver.Frames(20);

            var moods = (FaceMood[])Enum.GetValues(typeof(FaceMood));
            foreach (var (key, dress) in People.Where(p => d.Wants(p.Key)))
            {
                yield return Sheet(stage, picture, dress, moods.Select(m => (Action<AvatarFace>)(f => f.SetMood(m))).ToArray(), Path.Combine(folder, key + ".png"));
                if (key is "light" or "dark" or "full_beard" or "android" or "player")
                {
                    yield return Sheet(stage, picture, dress, Speech().ToArray(), Path.Combine(folder, "talk_" + key + ".png"));
                }
            }

            stage.Camera.targetTexture = before;
            picture.Release();
            stage.Dispose();
            yield return PreviewDriver.Frames(3);
        }

        /// <summary>The five shapes of a talking mouth, the startle, a greeting (a smile with the brows of a surprise) and somebody ill (tired
        /// with worried brows).</summary>
        private static IEnumerable<Action<AvatarFace>> Speech()
        {
            for (int i = 0; i < FaceExpressions.TalkShapes; i++)
            {
                int shape = i;
                yield return f => Reach.Call(f, "Put", FaceExpressions.Talking(shape));
            }

            yield return f => Reach.Call(f, "Put", FaceMotion.Startled);
            yield return f => f.SetMood(FaceMood.Smile, 1f, FaceMood.Surprised);
            yield return f => f.SetMood(FaceMood.Tired, 1f, FaceMood.Worried);
        }

        private static IEnumerator Sheet(FlightStage stage, RenderTexture picture, Action<PlayerAvatar> dress, Action<AvatarFace>[] shows, string file)
        {
            const int gap = 4;
            var sheet = new Texture2D(shows.Length * (Cell + gap), Distances.Length * (Cell + gap), TextureFormat.RGB24, false);
            for (int column = 0; column < shows.Length; column++)
            {
                var a = PreviewFigures.Make(dress);
                var head = a.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
                head.localRotation = Quaternion.Euler(0f, 9f, 0f); // a hair from the side, so the relief shows
                bool told = false;
                for (int row = 0; row < Distances.Length; row++)
                {
                    stage.Look(new Vector3(0f, 1.80f, Distances[row]), head.position, Lens);
                    if (!told)
                    {
                        shows[column](a.Face);
                    }

                    told = true;
                    for (int i = 0; i < 10; i++)
                    {
                        if (a.Face.Mood != FaceMood.Neutral)
                        {
                            Reach.Call(a.Face, "Pose", 0.05f, false, false); // a second and a half: the mood has come, no blink yet
                        }
                    }

                    yield return PreviewDriver.Frames(3);
                    stage.Camera.Render();
                    stage.Camera.Render();
                    var plain = RenderTexture.GetTemporary(Cell, Cell, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(picture, plain);
                    var active = RenderTexture.active;
                    RenderTexture.active = plain;
                    sheet.ReadPixels(new Rect(0, 0, Cell, Cell), column * (Cell + gap), (Distances.Length - 1 - row) * (Cell + gap));
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(plain);
                }

                UnityEngine.Object.DestroyImmediate(a.gameObject);
            }

            sheet.Apply();
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            UnityEngine.Object.Destroy(sheet);
            Debug.Log("[Preview] " + file);
        }

        private static void Person(PlayerAvatar a, int skin, int outfit, int hair, int seed, LowerFace lower)
            => a.Build(PreviewFigures.Rgb(skin), PreviewFigures.Rgb(outfit), PreviewFigures.Rgb(outfit) * 0.9f, PreviewFigures.Rgb(0x4A4E57), variantSeed: seed,
                hair: PreviewFigures.Hair(hair), lowerFace: lower);

        private static void Machine(PlayerAvatar a, int skin, int outfit, int legs)
        {
            a.Build(PreviewFigures.Rgb(skin), PreviewFigures.Rgb(outfit), PreviewFigures.Rgb(outfit) * 0.9f, PreviewFigures.Rgb(legs), lowerFace: LowerFace.Grille);
            a.SetMachine(true);
        }
    }
}
#endif
