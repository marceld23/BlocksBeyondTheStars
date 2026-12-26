// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BlocksBeyondTheStars.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// Menus on a screen that is not 16:9 (docs/developer/UI_LAYOUT.md § "Screens that are not 16:9"), measured with the real
    /// rects: a dim covers the screen and its stage sits in the middle, a grown panel and a docked footer keep their distance to
    /// the bottom, and on a 16:9 screen nothing differs from the plain <see cref="UiKit.Place"/> layout. One canvas is built and
    /// then resized through every shape, so the tests also pin that an open menu follows a resized window by itself.
    /// <para>The canvas is switched to world space with its scaler off: in screen space its size is driven by the Editor's game
    /// view, and there is none in a batch run. The PR checks do not run this suite; their part is the source guard
    /// <c>MenuScreenShapeTests</c>.</para>
    /// </summary>
    public sealed class MenuScreenShapeEditModeTests
    {
        private const float Eps = 0.01f;

        /// <summary>The menu canvas in its own units: 16:9, 16:10, 3:2, 4:3 and 21:9.</summary>
        private static readonly Vector2[] Screens =
        {
            new Vector2(1920f, 1080f), new Vector2(1920f, 1200f), new Vector2(1920f, 1280f), new Vector2(1920f, 1440f), new Vector2(2520f, 1080f),
        };

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly Vector3[] _corners = new Vector3[4];
        private bool _hadEventSystem;

        [SetUp]
        public void SetUp()
        {
            _hadEventSystem = Object.FindAnyObjectByType<EventSystem>() != null;
            ClientSettings.LoadNoticeKey = ""; // the main menu claims a pending settings-recovery notice — start without one
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            _spawned.Clear();
            ClientSettings.LoadNoticeKey = "";

            // CreateCanvas makes an EventSystem when none exists — leave the scene as we found it.
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (!_hadEventSystem && es != null)
            {
                Object.DestroyImmediate(es.gameObject);
            }
        }

        // ---- the helpers --------------------------------------------------------------------------------------

        [Test]
        public void TheFill_CoversEveryScreen_AndCatchesTheClicksThere()
        {
            var root = NewRoot();
            var fill = UiKit.AddScreenFill(root, UiKit.SolidSprite, Color.black);
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                var stage = fill.rectTransform.rect;
                AssertCovers(root, fill.rectTransform, DrawnQuad(fill), $"drawn at {Name(screen)}");

                var pad = fill.raycastPadding; // left, bottom, right, top; negative = larger than the rect
                var clicks = Rect.MinMaxRect(stage.xMin + pad.x, stage.yMin + pad.y, stage.xMax - pad.z, stage.yMax - pad.w);
                AssertCovers(root, fill.rectTransform, clicks, $"clicks at {Name(screen)}");
            }
        }

        [Test]
        public void TheFillsStage_Is1920By1080_InTheMiddleOfEveryScreen()
        {
            var root = NewRoot();
            var fill = UiKit.AddScreenFill(root, UiKit.SolidSprite, Color.black);
            // A panel in the middle of the 1920 × 1080 layout, on the stage's own coordinates.
            var panel = Element(fill.transform, 660f, 340f, 600f, 400f);
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                string at = Name(screen);
                var stage = In(root, fill.rectTransform);
                Assert.That(stage.Width, Is.EqualTo(UiKit.StageW).Within(Eps), at);
                Assert.That(stage.Height, Is.EqualTo(UiKit.StageH).Within(Eps), at);
                AssertCentred(stage, "the stage at " + at);
                AssertCentred(In(root, panel), "a panel on the stage at " + at);
            }
        }

        [Test]
        public void ADialog_SitsInTheMiddle_OnItsDim()
        {
            var root = NewRoot();
            var (overlay, panel) = UiKit.AddModalOverlay(root, 560f, 290f, 800f, 500f);
            var dim = overlay.GetComponent<UiScreenFill>();
            Assert.IsNotNull(dim, "a dialog's dim covers a screen of any shape");
            Assert.IsTrue(dim.raycastTarget, "it swallows the clicks behind the dialog");
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                AssertCovers(root, dim.rectTransform, DrawnQuad(dim), $"dim at {Name(screen)}");
                AssertCentred(In(root, (RectTransform)panel), $"dialog at {Name(screen)}");
            }
        }

        [Test]
        public void AGrownPanel_KeepsItsTop_AndItsDistanceToTheBottom()
        {
            var root = NewRoot();
            var panel = UiKit.GrowDown(Element(root, 420f, 236f, 940f, 730f));
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                AssertEdges(In(root, panel), 420f, 236f, 940f, screen.y - 236f - 114f, 114f, Name(screen));
            }
        }

        [Test]
        public void ADockedFooter_KeepsItsSize_AndItsDistanceToTheBottom()
        {
            var root = NewRoot();
            var footer = UiKit.DockBottom(Element(root, 90f, 990f, 560f, 56f));
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                AssertEdges(In(root, footer), 90f, screen.y - 90f, 560f, 56f, 34f, Name(screen));
            }
        }

        /// <summary>Inside a card that grows, <c>parentH</c> is the height the card was laid out with — two levels deep.</summary>
        [Test]
        public void InsideAGrownCard_AListGrowsAlong_AndAFooterStaysAtTheCardsBottom()
        {
            const float cardH = 730f, listH = 600f;
            var root = NewRoot();
            var card = UiKit.GrowDown(Element(root, 420f, 236f, 940f, cardH));
            var list = UiKit.GrowDown(Element(card, 14f, 14f, 912f, listH), cardH);
            var footer = UiKit.DockBottom(Element(card, 24f, 660f, 300f, 50f), cardH);
            var last = UiKit.DockBottom(Element(list, 8f, 560f, 200f, 30f), listH);
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                string at = Name(screen);
                float more = screen.y - UiKit.StageH; // what the screen has below the 16:9 layout
                AssertEdges(In(card, list), 14f, 14f, 912f, listH + more, cardH - 14f - listH, "the list at " + at);
                AssertEdges(In(card, footer), 24f, 660f + more, 300f, 50f, 20f, "the card's footer at " + at);
                AssertEdges(In(list, last), 8f, 560f + more, 200f, 30f, 10f, "the list's last row at " + at);
            }
        }

        [Test]
        public void AScrollList_GrowsWithItsViewport_AndKeepsItsContentAtTheTop()
        {
            var root = NewRoot();
            var content = UiKit.AddScrollViewport(root, "Rows", 434f, 250f, 912f, 702f, out var scroll);
            UiKit.GrowDown(scroll.viewport);
            content.sizeDelta = new Vector2(0f, 1600f);
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                string at = Name(screen);
                AssertEdges(In(root, scroll.viewport), 434f, 250f, 912f, screen.y - 250f - 128f, 128f, "the view at " + at);
                var rows = In(scroll.viewport, content);
                Assert.That(rows.Top, Is.EqualTo(0f).Within(Eps), at);
                Assert.That(rows.Width, Is.EqualTo(912f).Within(Eps), at);
                Assert.That(rows.Height, Is.EqualTo(1600f).Within(Eps), at);
            }
        }

        [Test]
        public void On16By9_NothingDiffersFromThePlainLayout()
        {
            var root = NewRoot();
            Resize(root, Screens[0]);
            var plain = Element(root, 420f, 236f, 940f, 730f);
            var grown = UiKit.GrowDown(Element(root, 420f, 236f, 940f, 730f));
            var docked = UiKit.DockBottom(Element(root, 420f, 236f, 940f, 730f));
            AssertSame(In(root, plain), In(root, grown), "GrowDown");
            AssertSame(In(root, plain), In(root, docked), "DockBottom");

            // The same inside a card, with the card's own height.
            var plainRow = Element(plain, 14f, 600f, 912f, 60f);
            var grownRow = UiKit.GrowDown(Element(grown, 14f, 600f, 912f, 60f), 730f);
            var dockedRow = UiKit.DockBottom(Element(docked, 14f, 600f, 912f, 60f), 730f);
            AssertSame(In(root, plainRow), In(root, grownRow), "GrowDown in a card");
            AssertSame(In(root, plainRow), In(root, dockedRow), "DockBottom in a card");

            var fill = UiKit.AddScreenFill(root, UiKit.SolidSprite, Color.black);
            AssertSame(In(root, Element(root, 0f, 0f, UiKit.StageW, UiKit.StageH)), In(root, fill.rectTransform), "AddScreenFill");
            AssertSame(In(root, Element(root, 560f, 250f, 800f, 580f)), In(root, Element(fill.transform, 560f, 250f, 800f, 580f)), "a child of the fill");
        }

        // ---- real pages ---------------------------------------------------------------------------------------

        /// <summary>The report itself, on real pages: every part that ends in the lowest part of the page — the community row, the
        /// reset link, each card — is as far from the bottom edge on every screen as on 16:9, and the top does not move.</summary>
        [TestCase("main menu")]
        [TestCase("settings")]
        [TestCase("my worlds")]
        public void APage_ReachesDownToTheBottom_OnEveryScreen(string page)
        {
            var root = BuildPage(page);
            Resize(root, Screens[0]);
            var (top, bottom) = Margins(root);
            Assert.That(bottom, Is.InRange(1f, 150f), $"the {page} fills a 16:9 screen");
            var low = PageParts(root).Select(p => (Part: p, In(root, p).Bottom)).Where(p => p.Bottom <= 150f).ToList();
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                var now = Margins(root);
                Assert.That(now.Top, Is.EqualTo(top).Within(Eps), $"the {page}'s top at {Name(screen)}");
                foreach (var (part, distance) in low)
                {
                    Assert.That(In(root, part).Bottom, Is.EqualTo(distance).Within(Eps), $"the {page}'s {part.name} at {Name(screen)}");
                }
            }
        }

        /// <summary>Every dim of a real page, the hidden dialogs' ones too, covers every screen.</summary>
        [TestCase("main menu")]
        [TestCase("settings")]
        public void APagesDims_CoverEveryScreen(string page)
        {
            var root = BuildPage(page);
            var dims = root.GetComponentsInChildren<UiScreenFill>(true);
            Assert.IsNotEmpty(dims, $"the {page} has a dim");
            foreach (var screen in Screens)
            {
                Resize(root, screen);
                foreach (var dim in dims)
                {
                    AssertCovers(root, dim.rectTransform, DrawnQuad(dim), $"{page} at {Name(screen)}");
                }
            }
        }

        // ---- set-up -------------------------------------------------------------------------------------------

        private T Track<T>(T obj) where T : Object
        {
            _spawned.Add(obj is Component c ? c.gameObject : obj as GameObject);
            return obj;
        }

        private RectTransform NewRoot() => FreeCanvas(UiKit.CreateCanvas("ScreenShapeTest").gameObject);

        /// <summary>A page on a shell that never ran Awake: no localizer (texts are keys), no player name, no last world.</summary>
        private RectTransform BuildPage(string page)
        {
            var shell = Track(new GameObject("ShellUnderTest").AddComponent<AppShell>());
            shell.SetSettingsForTest(new ClientSettings { LastWorld = "" });
            shell.PlayerName = "";
            return FreeCanvas(page switch
            {
                "main menu" => UiMainMenu.Build(shell),
                "settings" => UiSettings.Build(shell),
                _ => UiSaveSelect.Build(shell),
            });
        }

        /// <summary>Takes the canvas out of the Editor's game view, which would set its size: world space, no scaler.</summary>
        private RectTransform FreeCanvas(GameObject go)
        {
            Track(go);
            go.GetComponent<CanvasScaler>().enabled = false;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var root = (RectTransform)go.transform;
            root.localPosition = Vector3.zero;
            root.localScale = Vector3.one;
            Resize(root, Screens[0]);
            return root;
        }

        private static void Resize(RectTransform root, Vector2 screen)
        {
            root.sizeDelta = screen;
            Assert.That(root.rect.width, Is.EqualTo(screen.x).Within(Eps), "the premise: the test sets the canvas size");
            Assert.That(root.rect.height, Is.EqualTo(screen.y).Within(Eps), "the premise: the test sets the canvas size");
        }

        private static RectTransform Element(Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject("element", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return UiKit.Place(go, x, y, w, h);
        }

        private static string Name(Vector2 screen) => $"{screen.x:0} × {screen.y:0}";

        // ---- measuring ----------------------------------------------------------------------------------------

        /// <summary>How far an element's edges are from its parent's (or the canvas's) edges, and how large it is.</summary>
        private readonly struct Edges
        {
            public Edges(Rect outer, Vector2 min, Vector2 max)
            {
                Left = min.x - outer.xMin;
                Right = outer.xMax - max.x;
                Top = outer.yMax - max.y;
                Bottom = min.y - outer.yMin;
                Width = max.x - min.x;
                Height = max.y - min.y;
            }

            public float Left { get; }

            public float Right { get; }

            public float Top { get; }

            public float Bottom { get; }

            public float Width { get; }

            public float Height { get; }
        }

        private Edges In(RectTransform outer, RectTransform rt)
        {
            rt.GetWorldCorners(_corners); // 0 = bottom left, 2 = top right
            return new Edges(outer.rect, outer.InverseTransformPoint(_corners[0]), outer.InverseTransformPoint(_corners[2]));
        }

        /// <summary>The page's own top and bottom margin: those of its highest and its lowest part.</summary>
        private (float Top, float Bottom) Margins(RectTransform root)
        {
            var edges = PageParts(root).Select(p => In(root, p)).ToList();
            return (edges.Min(e => e.Top), edges.Min(e => e.Bottom));
        }

        /// <summary>The shown parts that are laid out on the canvas. Dims and layers stretched over the whole canvas say nothing
        /// about where the page ends.</summary>
        private static IEnumerable<RectTransform> PageParts(RectTransform root)
        {
            foreach (RectTransform child in root)
            {
                bool wholeCanvas = child.anchorMin == Vector2.zero && child.anchorMax == Vector2.one;
                if (child.gameObject.activeSelf && !wholeCanvas && child.GetComponent<UiScreenFill>() == null)
                {
                    yield return child;
                }
            }
        }

        /// <summary>The quad the fill really draws, in its own space — larger than its rect, so the rect does not tell.</summary>
        private static Rect DrawnQuad(UiScreenFill fill)
        {
            var populate = typeof(UiScreenFill).GetMethod("OnPopulateMesh",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(VertexHelper) }, null);
            Assert.IsNotNull(populate, "UiScreenFill draws its own quad");
            using (var mesh = new VertexHelper())
            {
                populate.Invoke(fill, new object[] { mesh });
                Assert.AreEqual(4, mesh.currentVertCount, "one quad");
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = new Vector2(float.MinValue, float.MinValue);
                var vertex = default(UIVertex);
                for (int i = 0; i < mesh.currentVertCount; i++)
                {
                    mesh.PopulateUIVertex(ref vertex, i);
                    min = Vector2.Min(min, vertex.position);
                    max = Vector2.Max(max, vertex.position);
                }

                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        /// <summary><paramref name="area"/>, in the space of <paramref name="owner"/>, leaves no part of the canvas free.</summary>
        private static void AssertCovers(RectTransform root, RectTransform owner, Rect area, string what)
        {
            Vector2 min = root.InverseTransformPoint(owner.TransformPoint(area.min));
            Vector2 max = root.InverseTransformPoint(owner.TransformPoint(area.max));
            Assert.That(min.x, Is.LessThanOrEqualTo(root.rect.xMin), what + ": the left edge");
            Assert.That(min.y, Is.LessThanOrEqualTo(root.rect.yMin), what + ": the bottom edge");
            Assert.That(max.x, Is.GreaterThanOrEqualTo(root.rect.xMax), what + ": the right edge");
            Assert.That(max.y, Is.GreaterThanOrEqualTo(root.rect.yMax), what + ": the top edge");
        }

        private static void AssertCentred(Edges edges, string what)
        {
            Assert.That(edges.Left, Is.EqualTo(edges.Right).Within(Eps), what + ": left and right");
            Assert.That(edges.Top, Is.EqualTo(edges.Bottom).Within(Eps), what + ": top and bottom");
        }

        private static void AssertEdges(Edges edges, float left, float top, float width, float height, float bottom, string what)
        {
            Assert.That(edges.Left, Is.EqualTo(left).Within(Eps), what + ": left");
            Assert.That(edges.Top, Is.EqualTo(top).Within(Eps), what + ": top");
            Assert.That(edges.Width, Is.EqualTo(width).Within(Eps), what + ": width");
            Assert.That(edges.Height, Is.EqualTo(height).Within(Eps), what + ": height");
            Assert.That(edges.Bottom, Is.EqualTo(bottom).Within(Eps), what + ": bottom");
        }

        private static void AssertSame(Edges plain, Edges other, string what)
            => AssertEdges(other, plain.Left, plain.Top, plain.Width, plain.Height, plain.Bottom, what);
    }
}
