// Preview tool (tools/workbench, never part of the game): the game's own figures in fixed poses, the player's own hand and a colour card.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.PreviewTool
{
    /// <summary>Every figure is the game's own <see cref="PlayerAvatar"/>, dressed by the same calls the game makes, frozen before its first
    /// frame and posed by hand: two runs of the same code give the same pictures, so a painted skin can be compared dot by dot.
    /// Without <c>-Only</c> the main figures stand in every pose and the others in two (about 60 pictures); a figure named with <c>-Only</c> is
    /// taken in every pose. <c>-Only hands</c> and <c>-Only card</c> take those alone.</summary>
    internal static class PreviewFigures
    {
        private sealed class Pose
        {
            public string Name, Label;
            public Vector3 Eye = new Vector3(1.5f, 1.45f, 2.9f), At = new Vector3(0f, 1.06f, 0f);
            public float Lens = 42f;
            public float ArmL, ArmR, ElbowL = -13f, ElbowR = -13f, Out = 5f, LegL, LegR, KneeL, KneeR, Pitch, Yaw, Roll;
            public float? OutL;
            public bool Always;
        }

        private static readonly Pose[] Poses =
        {
            new Pose { Name = "stand", Label = "steht", Always = true, LegL = -9f, LegR = -9f, KneeL = 18f, KneeR = 18f },
            new Pose { Name = "side", Label = "von der Seite", Eye = new Vector3(3.25f, 1.2f, 0.25f), LegL = -9f, LegR = -9f, KneeL = 18f, KneeR = 18f },
            new Pose { Name = "walk", Label = "geht", Always = true, Eye = new Vector3(3.0f, 1.3f, 1.2f), ArmL = -26f, ArmR = 24f, ElbowL = -34f, ElbowR = -14f, LegL = 24f, KneeL = 34f, LegR = -30f, KneeR = 8f },
            new Pose { Name = "reach", Label = "greift", Eye = new Vector3(1.9f, 1.7f, 2.1f), At = new Vector3(0.05f, 1.25f, 0.15f), Lens = 32f, ArmR = -35f, ElbowR = -90f, ArmL = -15f, ElbowL = -60f },
            new Pose { Name = "sit", Label = "Knie 90 Grad", Eye = new Vector3(2.7f, 1.2f, 1.6f), At = new Vector3(0f, 0.95f, 0.1f), ArmL = -30f, ArmR = -30f, ElbowL = -40f, ElbowR = -40f, LegL = -85f, LegR = -85f, KneeL = 88f, KneeR = 88f },
            new Pose { Name = "down", Label = "schaut nach unten", Eye = new Vector3(1.9f, 1.75f, 1.0f), At = new Vector3(0f, 1.66f, 0f), Lens = 30f, Pitch = 40f },
            new Pose { Name = "up", Label = "schaut hoch, Hand an der Stirn", Eye = new Vector3(-1.9f, 1.75f, 1.5f), At = new Vector3(0f, 1.62f, 0f), Lens = 36f, Pitch = -38f, ArmL = -141f, ElbowL = -104f, OutL = -14f },
            new Pose { Name = "cheer", Label = "jubelt", ArmL = -10f, ArmR = -10f, ElbowL = 0f, ElbowR = 0f, Out = 150f, LegL = -9f, LegR = -9f, KneeL = 18f, KneeR = 18f },
            new Pose { Name = "climb", Label = "klettert, von hinten", Eye = new Vector3(1.8f, 1.7f, -2.9f), At = new Vector3(0f, 1.2f, 0f), Lens = 48f, ArmL = -165f, ArmR = -125f, ElbowL = -12f, ElbowR = -55f, LegL = -8f, KneeL = 38f, LegR = -62f, KneeR = 95f },
        };

        private sealed class Figure
        {
            public string Key, Label;
            public bool Main;
            public Action<PlayerAvatar> Dress;
        }

        private static readonly List<Figure> Figures = new List<Figure>
        {
            new Figure { Key = "villager", Label = "Dorfbewohner, mittlere Haut", Main = true, Dress = a => Person(a, 0xC68642, 0x5C9950, 0x6B5C4A, 4) },
            new Figure { Key = "villager_light", Label = "Dorfbewohner, helle Haut", Dress = a => Person(a, 0xFFE0C4, 0x3D7EBF, 0x4A4E57, 2) },
            new Figure { Key = "villager_dark", Label = "Dorfbewohner, dunkle Haut", Dress = a => Person(a, 0x4A2A15, 0xECECEC, 0x3E4A5C, 0) },
            new Figure { Key = "child", Label = "Kind", Dress = a => { Person(a, 0xE8B98A, 0xE0B23C, 0x5C5346, 1); a.SetChildProportions(); } },
            new Figure { Key = "android", Label = "Android", Dress = a => { Machine(a, 0xBFC7CF, 0x8A63BF, 0x777C85); a.SetMachine(true); } },
            new Figure { Key = "guard", Label = "Waechter der Stadt", Dress = a => { Machine(a, 0x3A1F5C, 0x4B2A78, 0x2C1746); a.SetGuardianLook(); a.SetMachine(true); } },
            new Figure { Key = "police", Label = "Polizei, reparierter Waechter", Dress = a => { Machine(a, RepairedChassis, RepairedChassis, RepairedLegs); a.SetRepairedGuardianLook(); a.SetMachine(true); } },
            new Figure { Key = "robber", Label = "Raeuber", Dress = Robber },
            new Figure { Key = "firefighter", Label = "Feuerwehr", Dress = a => TownLife(a, TownLifeLook.FirefighterKey) },
            new Figure { Key = "waiter", Label = "Kellner", Dress = a => { a.Build(Rgb(0xD9A066), PlayerAvatar.WaiterWaistcoatColour, PlayerAvatar.WaiterShirtColour, PlayerAvatar.WaiterTrousersColour, hair: Hair(1), lowerFace: LowerFace.Moustache); a.SetWaiterLook(); } },
            new Figure { Key = "distru", Label = "DISTRU", Dress = a => { var suit = PlayerAvatar.DistruSuitColour; a.Build(suit, suit, suit, suit, lowerFace: LowerFace.Bare); a.SetDistruWorkerLook(); } },
            new Figure { Key = "cyborg", Label = "Cyborg", Dress = a => { Person(a, 0xA9713A, 0xC24B5A, 0x3E4A5C, 0); a.SetCyborgLook(12345); } },
            new Figure { Key = "tumbli", Label = "Tumbli", Dress = a => { a.Build(Rgb(0x9AD9C0), Rgb(0xE0B23C), Rgb(0xE0B23C) * 0.9f, Rgb(0x8A63BF), lowerFace: LowerFace.Bare); a.SetFace(TumbliLook.FaceFor(3)); a.SetChildProportions(); } },
            new Figure { Key = "player", Label = "Spieler", Main = true, Dress = a => a.Build(new ClientSettings()) },
            new Figure { Key = "player_armour", Label = "Spieler mit Brustpanzer", Dress = a => { a.Build(new ClientSettings()); a.SetGear(GearLook.Chest); } },
            new Figure { Key = "player_closed", Label = "Spieler im geschlossenen Anzug", Dress = a => { a.Build(new ClientSettings()); a.SetGear(Closed); } },
            new Figure { Key = "player_ressaw", Label = "Spieler im Ressaw-Anzug", Dress = a => { a.Build(new ClientSettings()); a.SetGear(Ressaw); } },
            new Figure { Key = "ml11", Label = "Besucher ML11", Dress = a => Visitor(a, AlienVisitorLook.Ml11) },
            new Figure { Key = "zorby", Label = "Besucher Zorby", Dress = a => Visitor(a, AlienVisitorLook.Zorby) },
            new Figure { Key = "blue_spacesuit", Label = "Vorlage blue_spacesuit", Dress = a => Template(a, "blue_spacesuit") },
            new Figure { Key = "sps_astronaut", Label = "Vorlage sps_astronaut", Main = true, Dress = a => Template(a, "sps_astronaut") },
            new Figure { Key = "christmas", Label = "Vorlage christmas, normales Gesicht", Dress = a => Template(a, "christmas") },
            new Figure { Key = "painted_armour", Label = "Vorlage mit Brustpanzer", Dress = a => { Template(a, "sps_astronaut"); a.SetGear(GearLook.Chest); } },
            new Figure { Key = "pioneer", Label = "Pionier", Dress = Pioneer },
        };

        /// <summary>The DISTRU suit in all four slots: the game's closed suit.</summary>
        private const int Closed = GearLook.Helmet | GearLook.Chest | GearLook.Legs | GearLook.Boots
            | (GearLook.StyleDistru << GearLook.HeadStyleShift) | (GearLook.StyleDistru << GearLook.ChestStyleShift)
            | (GearLook.StyleDistru << GearLook.LegsStyleShift) | (GearLook.StyleDistru << GearLook.BootsStyleShift);

        private const int Ressaw = GearLook.Helmet | GearLook.Chest | GearLook.Legs | GearLook.Boots
            | (GearLook.StyleRessaw << GearLook.HeadStyleShift) | (GearLook.StyleRessaw << GearLook.ChestStyleShift)
            | (GearLook.StyleRessaw << GearLook.LegsStyleShift) | (GearLook.StyleRessaw << GearLook.BootsStyleShift);

        private const int RepairedChassis = 0xE8EDF2, RepairedLegs = 0x24386B;

        private static PreviewDriver _driver;

        public static IEnumerator Run(PreviewDriver d)
        {
            _driver = d;
            if (d.Only.Length == 0)
            {
                Shot.Fresh(Path.Combine(d.Out, "figures"));
                Shot.Fresh(Path.Combine(d.Out, "hands"));
                Shot.Fresh(Path.Combine(d.Out, "card"));
            }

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
            typeof(PreviewVehicles).GetMethod("Ground", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { d, stage, "stone", null });
            yield return PreviewDriver.Frames(10);

            foreach (var figure in Figures.Where(f => d.Wants(f.Key)))
            {
                foreach (var pose in Poses.Where(p => p.Always || figure.Main || d.Only.Length > 0))
                {
                    var a = Make(figure.Dress);
                    Stand(a, pose);
                    stage.Look(pose.Eye, pose.At, pose.Lens);
                    yield return stage.Take(Path.Combine(d.Out, "figures"), $"{figure.Key}_{pose.Name}", figure.Label, pose.Label, 14);
                    UnityEngine.Object.DestroyImmediate(a.gameObject);
                }
            }

            if (d.Wants("hands"))
            {
                yield return Hands(d, stage);
            }

            if (d.Wants("card"))
            {
                yield return Card(d, stage);
            }

            stage.Dispose();
            yield return PreviewDriver.Frames(3);
        }

        internal static Color Rgb(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        internal static Color Hair(int tone)
        {
            var (r, g, b) = NpcLooks.HairTone(tone);
            return new Color(r, g, b);
        }

        /// <summary>A settler as the NPC view builds one, without the little differences of the seed.</summary>
        private static void Person(PlayerAvatar a, int skin, int outfit, int legs, int hair)
            => a.Build(Rgb(skin), Rgb(outfit), Rgb(outfit) * 0.9f, Rgb(legs), hair: Hair(hair), lowerFace: LowerFace.Bare);

        private static void Machine(PlayerAvatar a, int skin, int outfit, int legs)
            => a.Build(Rgb(skin), Rgb(outfit), Rgb(outfit) * 0.9f, Rgb(legs), lowerFace: LowerFace.Grille);

        private static void Visitor(PlayerAvatar a, string look)
        {
            a.Build(Rgb(0x58B84E), Rgb(0x9A9CA6), Rgb(0x9A9CA6), Rgb(0x9A9CA6), lowerFace: LowerFace.Bare);
            a.SetAlienVisitorLook(look);
        }

        internal static void Robber(PlayerAvatar a)
        {
            var jacket = new Color(0.32f, 0.24f, 0.16f);
            a.Build(new Color(0.78f, 0.60f, 0.45f), jacket, jacket, new Color(0.14f, 0.13f, 0.14f), hair: Hair(1), lowerFace: LowerFace.Bare);
            a.SetRobberMask(new Color(0.22f, 0.27f, 0.26f));
        }

        private static void TownLife(PlayerAvatar a, string key)
        {
            var work = TownLifeLook.For(key);
            var own = Rgb(0x5C9950);
            a.Build(Rgb(0xD9A066), PlayerAvatar.TownLifeColour(work.Torso, own), PlayerAvatar.TownLifeColour(work.Arms, own), PlayerAvatar.TownLifeColour(work.Legs, own), hair: Hair(3), lowerFace: LowerFace.Bare);
            a.SetTownLifeLook(work);
        }

        /// <summary>A player wearing a template of the appearance menu.</summary>
        private static void Template(PlayerAvatar a, string key)
        {
            Wearing(a, Worn(key));
        }

        private static void Wearing(PlayerAvatar a, AvatarOutfit look)
        {
            a.Build(look.SkinColor, look.TorsoColor, look.ArmColor, look.LegColor, spacesuit: true);
            a.SetFace(look.FacePixels);
            for (int part = 0; part < BodyPaint.PartCount; part++)
            {
                a.SetBodyPaint(part, look.GetBodyPaint(part));
            }
        }

        private static AvatarOutfit Worn(string key)
        {
            var look = new ClientSettings().CaptureOutfit("preview");
            AppearanceTemplates.ApplySkin(_driver.Content.Skins.First(s => s.Key == key), look);
            return look;
        }

        private static void Pioneer(PlayerAvatar a)
        {
            var s = PixelSkinTextures.Pool.SkinFor(7);
            a.Build(FacePalette.ColorOf(s.Skin), FacePalette.ColorOf(s.Torso), FacePalette.ColorOf(s.Arms), FacePalette.ColorOf(s.Legs),
                hair: s.Hair != 0 ? (Color)FacePalette.ColorOf(s.Hair) : (Color?)null, lowerFace: LowerFace.Bare);
            a.TextureCache = PixelSkinTextures.Shared;
            a.SetFace(s.FacePixels);
            for (int part = 0; part < BodyPaint.PartCount; part++)
            {
                a.SetBodyPaint(part, s.PartPixels(part));
            }
        }

        /// <summary>The player's own hands as the first-person view builds them: plain, with a template that leaves the arms plain and with a painted one.</summary>
        private static IEnumerator Hands(PreviewDriver d, FlightStage stage)
        {
            var plain = new ClientSettings().CaptureOutfit("preview");
            foreach (var (key, label, look) in new[] { ("plain", "ohne Bemalung", plain), ("blue_spacesuit", "Vorlage blue_spacesuit", Worn("blue_spacesuit")), ("sps_astronaut", "Vorlage sps_astronaut", Worn("sps_astronaut")) })
            {
                var settings = new ClientSettings();
                settings.ApplyOutfit(look);
                Reach.Set(stage.Game, "Settings", settings);
                HeldItem.HandTintResolver = () => settings.ArmColor;
                HeldItem.HandPaintResolver = () => settings.ArmPixels;
                var show = typeof(Viewmodel).GetMethod("ShowSuitColour", BindingFlags.NonPublic | BindingFlags.Static); // as the first-person view does
                var root = new GameObject("Hands");
                root.transform.position = new Vector3(0f, 1.2f, 0f);
                foreach (bool left in new[] { true, false })
                {
                    var arm = HeldItem.BuildCarryArm(root.transform, settings.ArmColor, left);
                    arm.transform.localPosition = new Vector3(left ? -0.16f : 0.16f, 0f, 0f);
                    show.Invoke(null, new object[] { arm });
                }

                var figure = Make(a => Wearing(a, look)); // behind the hands: the same colours on both
                figure.transform.position = new Vector3(0f, 0f, 1.5f);
                figure.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Stand(figure, Poses[0]);

                stage.Look(new Vector3(0f, 1.42f, -0.62f), new Vector3(0f, 1.2f, 0.02f), 45f);
                yield return stage.Take(Path.Combine(d.Out, "hands"), key, "Eigene Haende", label, 14);
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(figure.gameObject);
            }

            HeldItem.HandTintResolver = null;
            HeldItem.HandPaintResolver = null;
            Reach.Set(stage.Game, "Settings", d.Settings);
        }

        /// <summary>The same colour in three ways on the figures' own material: converted by the code as well (what painted figures and gear get), as
        /// it was chosen, and as a picture (which is how a painting shows it).</summary>
        private static IEnumerator Card(PreviewDriver d, FlightStage stage)
        {
            var colours = new[] { new Color(0.20f, 0.45f, 0.80f), new Color(0.85f, 0.68f, 0.55f), new Color(0.5f, 0.5f, 0.5f), new Color(0.33f, 0.30f, 0.38f) };
            var shader = Shader.Find("BlocksBeyondTheStars/LitColor");
            var cubes = new List<GameObject>();
            for (int i = 0; i < colours.Length; i++)
            {
                for (int way = 0; way < 3; way++)
                {
                    var m = new Material(shader) { color = way == 0 ? ShaderColor.Srgb(colours[i]) : way == 1 ? colours[i] : Color.white };
                    var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false, false);
                    tex.SetPixel(0, 0, way == 2 ? colours[i] : Color.white);
                    tex.Apply();
                    m.mainTexture = tex;
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.transform.position = new Vector3((i - 1.5f) * 0.5f, 1.6f - (way * 0.45f), 0f);
                    cube.transform.localScale = new Vector3(0.45f, 0.4f, 0.1f);
                    cube.GetComponent<Renderer>().sharedMaterial = m;
                    cubes.Add(cube);
                }
            }

            stage.Look(new Vector3(0f, 1.15f, 2.6f), new Vector3(0f, 1.15f, 0f), 40f);
            yield return stage.Take(Path.Combine(d.Out, "card"), "colours", "Farbkarte", "oben: doppelt umgerechnet, Mitte: gewaehlt, unten: gemalt", 14);
            cubes.ForEach(UnityEngine.Object.DestroyImmediate);
        }

        internal static PlayerAvatar Make(Action<PlayerAvatar> dress)
        {
            var a = new GameObject("Figure").AddComponent<PlayerAvatar>();
            dress(a);
            a.SetVisible(true);
            a.enabled = false; // posed by hand from here on
            return a;
        }

        private static Transform Part(Component a, string name) => a.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static void Stand(PlayerAvatar a, Pose p)
        {
            foreach (var (side, sign, arm, elbow, leg, bend) in new[] { ("Left", -1f, p.ArmL, p.ElbowL, p.LegL, p.KneeL), ("Right", 1f, p.ArmR, p.ElbowR, p.LegR, p.KneeR) })
            {
                Part(a, "Arm" + side).localRotation = Quaternion.Euler(arm, 0f, sign * (sign < 0f ? p.OutL ?? p.Out : p.Out));
                Part(a, "Arm" + side + "Elbow").localRotation = Quaternion.Euler(elbow, 0f, 0f);
                Part(a, "Leg" + side).localRotation = Quaternion.Euler(leg, 0f, 0f);
                Part(a, "Leg" + side + "Knee").localRotation = Quaternion.Euler(bend, 0f, 0f);
                var ankle = Part(a, "Leg" + side + "Ankle");
                var point = new Vector3(0f, -0.41f, 0f);
                ankle.localRotation = Quaternion.Euler(-(leg + bend), 0f, 0f);
                ankle.localPosition = point - (ankle.localRotation * point);
            }

            var head = Part(a, "Head"); // about the neck, as AvatarHead.Place does
            var neck = new Vector3(0f, 1.66f, -0.03f);
            head.localRotation = Quaternion.Euler(p.Pitch, p.Yaw, p.Roll);
            head.localPosition = neck + (head.localRotation * (head.localPosition - neck));
            Reach.Call(a, "PlaceShoulderCaps");
            Reach.Call(a, "PlaceChestPanel", p.Pitch);
        }
    }
}
#endif
