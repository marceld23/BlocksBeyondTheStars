// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// In-game gameplay UI (M22), toggled with Tab: inventory + cargo, crafting, blueprint
    /// unlock (Tech) and ship-module build. A thin driver over the modern uGUI screen
    /// (<see cref="CraftingTechShipUI"/>): it owns open/close + the active tab and the character
    /// colour cycling; every action sends an authoritative intent the server validates. While
    /// open, the cursor is freed and the player controller pauses (via <c>GameBootstrap.MenuOpen</c>).
    /// </summary>
    public sealed partial class GameMenu : MonoBehaviour
    {
        public GameBootstrap Game;
        public ClientSettings Settings;   // for in-game character customization
        public PlayerAvatar Avatar;       // local avatar, recoloured live

        // Values match CraftingTechShipUI.Mode (the uGUI screen passes its mode index through SwitchFromUi).
        private enum Tab { Inventory, Crafting, Tech, Ship, Map, Missions, Character, Alliances, Story, Companions, Photos, Achievements }

        /// <summary>Which full-screen browser sub-screen (if any) replaces the tab view while the menu is open.
        /// The Wiki ("Codex") and the Arcade ("DataQubes") are sub-tabs of the console's Knowledge tab (#3671; header
        /// buttons before); their "Back to menu" returns to the tab the menu was on — the Knowledge tab's Creatures page.</summary>
        private enum BrowserScreen { None, Wiki, Arcade }

        private Tab _tab = Tab.Inventory;
        private BrowserScreen _browser = BrowserScreen.None;
        private bool _open;
        private bool _wasInSpaceView;
        private bool _hyperjumpHooked;
        private bool _typingPrev; // text field focused last frame (an Esc that unfocuses it clears isFocused the same frame)

        private void Update()
        {
            PumpAppearanceQueue(); // paced appearance sends drain even after the editor is gone

            if (Game != null)
            {
                // Close the menu when a transition animation begins so the player can see it:
                // a hyperspace warp (subscribed once) and a launch/landing flight sequence (from a
                // planet or a station, which flips SpaceViewActive on).
                if (!_hyperjumpHooked)
                {
                    Game.HyperjumpStarted += CloseForTransition;
                    _hyperjumpHooked = true;
                }

                if (Game.SpaceViewActive && !_wasInSpaceView)
                {
                    CloseForTransition();
                }

                _wasInSpaceView = Game.SpaceViewActive;

                // Esc/Tab while typing in a menu text field (crafting search, alliance picker …) must only
                // leave the field, not close the whole menu (#413 N5). The InputField may process the same
                // Esc first and clear isFocused before we run, so remember the previous frame's focus too
                // (same trick AppShell uses for the chat input).
                bool typing = UiKit.TextFieldFocused();
                bool typingRecent = typing || _typingPrev;
                _typingPrev = typing;
                if (HandleEditorCancel(typingRecent))
                {
                    return; // an in-world editor on the editor shell had the press (#3690)
                }

                // Full-screen menu/browser panes must be escapable before the app shell sees Esc
                // as "leave game", otherwise the player can get trapped behind overlapping modals.
                // MenuInputHandledThisFrame: a minigame round consumes B / Esc as its own Cancel (#1288) —
                // the host runs earlier in the frame (DefaultExecutionOrder) and marks the press.
                if (_open && InputMap.Down(InputAction.UiCancel) && !Game.ChatTyping && !typingRecent
                    && !Game.MenuInputHandledThisFrame)
                {
                    Game.MarkMenuInputHandled();
                    if (CreationSubmitDialog.OwnsCancel)
                    {
                        return; // the submit dialog (#1965) takes this press
                    }

                    if (_ui != null && _ui.CloseSlotPicker())
                    {
                        return; // the suit's slot picker (#2289) closes first; the menu behind it stays
                    }

                    if (_textureEditor != null)
                    {
                        CloseTextureEditor(); // back to the settings list, not out of the menu (#1959)
                        return;
                    }

                    if (_browser != BrowserScreen.None)
                    {
                        CloseBrowser(); // the Codex / DataQubes go back to the console, as their header's Back does
                        return;
                    }

                    SetOpen(false);
                    return;
                }

                // Don't let Tab open the menu while the death / ship-destruction prompt is up — only its
                // "Weiter" button proceeds. Also not while another modal owns the input (trade, beacon
                // naming, dock request …): stacking the crafting menu on top of those was the root of a
                // family of cursor-fights (#413) — the modal's own Esc/Tab handling closes it instead.
                // UiMenu toggles the menu: Tab on the keyboard, Start on the pad (#1198).
                // Nor under a cutscene (#2461): the menu (order 50) would open invisibly behind the cinematic's frame.
                // The taming panel is a HUD-level owner (#2530): the menu may open over it — to hand-craft the bait the
                // creature wants — and the panel steps aside until the menu closes again.
                if (InputMap.Down(InputAction.UiMenu)
                    && !Game.AwaitingRespawnConfirm && !Game.ChatTyping && !typingRecent
                    && !Game.MenuInputHandledThisFrame && (_open || (!Game.ScreenMenuOpen && !GameBootstrap.CutsceneActive)))
                {
                    Game.MarkMenuInputHandled();
                    SetOpen(!_open);
                    return;
                }
            }

            // Drive the uGUI screen (CraftingTechShipUI renders every tab; Wiki/Arcade are separate screens).
            if (!_open || Game?.Localizer == null || Game.Content == null)
            {
                _ui?.Hide();
                _wikiUi?.Hide();
                _arcadeUi?.Hide();
                return;
            }

            if (InWorldEditorUp)
            {
                // #3693: an editor on the shell (appearance, texture, the crafting tab's shape designer) covers the console —
                // its pad focus, tabs and shortcuts stand down until the editor's Back.
                _ui?.Hide();
                return;
            }

            if (_browser == BrowserScreen.Wiki)
            {
                _ui?.Hide();
                _arcadeUi?.Hide();
                EnsureWikiUi();
                _wikiUi.Show(_wikiChapter);
                _wikiChapter = null; // consumed by this one call (see the field)
                return;
            }

            if (_browser == BrowserScreen.Arcade)
            {
                _ui?.Hide();
                _wikiUi?.Hide();
                EnsureArcadeUi();
                _arcadeUi.Show();
                return;
            }

            _wikiUi?.Hide();
            _arcadeUi?.Hide();
            EnsureUi();
            _ui.ShowMode((CraftingTechShipUI.Mode)_tab);
        }

        // Public entry points used by station interactions (cockpit → map, etc.).
        public void OpenInventory() => OpenAt(Tab.Inventory);

        /// <summary>E at the ship's cargo station: the Inventory tab on the "Frachtraum" page (the hold's contents,
        /// capacity, "stow all" + "take all"), not the backpack.</summary>
        public void OpenCargo()
        {
            EnsureUi();
            _ui.RequestCategory("cargo");
            OpenAt(Tab.Inventory);
        }
        public void OpenCrafting() => OpenAt(Tab.Crafting);
        public void OpenMap() => OpenAt(Tab.Map);
        public void OpenTech() => OpenAt(Tab.Tech);
        public void OpenShip() => OpenAt(Tab.Ship);
        public void OpenMissions() => OpenAt(Tab.Missions);

        /// <summary>#3087: E at a mission board (and #3089 the quartermaster's "Show me the jobs"): the Missions tab on the
        /// jobs on offer there — the server scopes the list to the board the player stands at.</summary>
        public void OpenMissionBoard()
        {
            EnsureUi();
            _ui.RequestCategory("available");
            OpenAt(Tab.Missions);
        }

        /// <summary>Automation/capture hook (<see cref="ScreenshotDirector"/>): open/close the in-game menu exactly
        /// as the Tab key does (at the current tab), so a marketing shot can show the Tab menu over the cockpit.</summary>
        public void SetMenuOpen(bool open) => SetOpen(open);

        /// <summary>Codex chapter a deep link asked for (#1843), handed to the FIRST <c>WikiUI.Show</c> after
        /// <see cref="OpenWiki"/> and cleared — Show runs every frame while the Codex is open, so a sticky
        /// value would drag the reader back each time they clicked another chapter.</summary>
        private string _wikiChapter;

        /// <summary>Opens the in-game Wiki ("Codex") screen — an always-available menu point.
        /// <paramref name="chapter"/> deep-links to a chapter id ("discoveries"); null keeps the last one.</summary>
        public void OpenWiki(string chapter = null)
        {
            _wikiChapter = chapter;
            _browser = BrowserScreen.Wiki;
            SetOpen(true);
            Game?.Network?.SendUiTutorialEvent(BlocksBeyondTheStars.Shared.Story.GameEventKeys.UiCodexOpenId); // #2469: the Codex lesson
        }

        /// <summary>Opens the Arcade collection screen — an always-available menu point.</summary>
        public void OpenArcade() { Game?.MarkArcadeSeen(); _browser = BrowserScreen.Arcade; SetOpen(true); }

        /// <summary>Returns from a browser sub-screen (Wiki/Arcade) to the normal menu tabs.</summary>
        public void CloseBrowser() => _browser = BrowserScreen.None;

        /// <summary>Opens the dedicated vendor trade screen — buying and selling for credits at one counter, not the
        /// full crafting menu (B22). The two are mutually exclusive (see <see cref="SetOpen"/>). #2626: the screen is bound to
        /// the vendor NPC <paramref name="vendorId"/> the player chose (0 = the ship's own trade console, no vendor).</summary>
        public void OpenMarket(int vendorId = 0)
        {
            EnsureVendorUi();
            _vendorUi.Open(vendorId);
        }

        private VendorTradeUI _vendorUi;

        private void EnsureVendorUi()
        {
            if (_vendorUi != null)
            {
                return;
            }

            var go = new GameObject("VendorTradeUI");
            go.transform.SetParent(transform, false);
            _vendorUi = go.AddComponent<VendorTradeUI>();
            _vendorUi.Game = Game;
            _vendorUi.Menu = this;
        }

        private void OpenAt(Tab tab)
        {
            SwitchTo(tab);
            SetOpen(true);
        }

        private void SetOpen(bool open)
        {
            if (open)
            {
                _vendorUi?.Close(); // the vendor trade screen + the crafting menu are mutually exclusive
                _garageUi?.Close(); // #4215: so are the garage's screen and the menu
                _workshopUi?.Close(); // #4260: and the vehicle workshop's window
            }

            bool opening = open && !_open;
            _open = open;
            Game.SetMenuOwner(this, _open); // the cursor arbiter frees/locks from the owner set (#413)
            if (opening)
            {
                Game.Network?.SendUiTutorialEvent(BlocksBeyondTheStars.Shared.Story.GameEventKeys.UiMenuOpenId); // #2469: the menu lesson
            }

            if (_open)
            {
                // No UiNav here (#1198): this GameObject holds no uGUI controls at all. Every screen the menu
                // shows — CraftingTechShipUI's tabs, the Codex, the Arcade, the vendor trade — builds its
                // own UiKit.CreateCanvas SCENE-ROOT canvas and enables UiNav on that. The call that used to
                // sit here claimed it "covers every tab" while in fact it walked an empty subtree, which is
                // exactly why the pad could not reach the menu.
                SwitchTo(_tab); // refresh data for the current tab
            }
            else
            {
                Game.MenuTabKey = null; // the music director's "crafting/tech tab open" signal (#1174)
                _browser = BrowserScreen.None;
                CloseFaceEditor(); // the modal face editor is owned by the menu — don't let it linger after close
                CloseTextureEditor();
                _ui?.OnMenuClosed(); // #1072: a located station gets a through-wall marker once the menu is gone
                _ui?.Hide();
                _wikiUi?.Hide();
                _arcadeUi?.Hide();
            }
        }

        /// <summary>True while an editor on the <see cref="EditorShell"/> is up over the world or the console.</summary>
        private bool InWorldEditorUp => _faceEditor != null || _textureEditor != null
                                        || (EditorShell.Current != null && EditorShell.Current.isActiveAndEnabled);

        /// <summary>
        /// Esc / pad B while an in-world editor on the <see cref="EditorShell"/> is up (#3690): the texture and appearance
        /// screens over the console, the paint tool's and the shape tool's editors over the world. This is the ONE reader of
        /// the press for them: the shell closes the topmost layer (its dialog, the editor's picker or panel, the pad's canvas
        /// mode) and never the editor, which is left through its Back. A press that only left a text field does nothing.
        /// Returns false while no shell is up, so the menu's own Esc handling below stays the fallback.
        /// </summary>
        private bool HandleEditorCancel(bool typingRecent)
        {
            var shell = EditorShell.Current;
            if (shell == null || !shell.isActiveAndEnabled || Game.ChatTyping || Game.MenuInputHandledThisFrame
                || !InputMap.Down(InputAction.UiCancel))
            {
                return false;
            }

            Game.MarkMenuInputHandled();
            shell.HandleCancel(typingRecent);
            return true;
        }

        /// <summary>Switches tab and (re)requests server data for data-driven tabs.</summary>
        private void SwitchTo(Tab tab)
        {
            CloseFaceEditor(); // navigating to any tab dismisses the (Character-tab) face editor overlay
            CloseTextureEditor();
            _tab = tab;
            Game.MenuTabKey = tab.ToString().ToLowerInvariant(); // music director: crafting / tech beds (#1174)
            if (tab == Tab.Map)
            {
                Game.Network?.SendRequestStarMap();
                Game.Network?.SendUiTutorialEvent(BlocksBeyondTheStars.Shared.Story.GameEventKeys.UiMapOpenId); // #2469
            }
            else if (tab == Tab.Missions)
            {
                Game.Network?.SendRequestMissions();
            }
            else if (tab == Tab.Alliances)
            {
                Game.Network?.SendRequestAllianceList(); // refresh the roster (allies + pending) on open
                Game.Network?.SendRequestStarMap();      // the "find players" picker needs the online-player list
            }
            else if (tab == Tab.Story)
            {
                Game?.MarkStorySeen(); // opening the Journal clears its "new content" badge
                Game?.Network?.SendJournalRequest(); // #2471: the stories and live progress, fresh (an older server drops it)
            }
            else if (tab == Tab.Companions)
            {
                Game.Network?.SendRequestCompanions(); // refresh the companion roster on open
                Game?.MarkCompanionsSeen();            // clear the "new companion" badge
            }
            else if (tab == Tab.Achievements)
            {
                Game?.Network?.SendUiTutorialEvent(BlocksBeyondTheStars.Shared.Story.GameEventKeys.UiProgressOpenId); // #2479: the research course
            }
        }

        private CraftingTechShipUI _ui;
        private WikiUI _wikiUi;
        private ArcadeUI _arcadeUi;

        private void EnsureWikiUi()
        {
            if (_wikiUi != null) return;
            var go = new GameObject("WikiUI");
            go.transform.SetParent(transform, false);
            _wikiUi = go.AddComponent<WikiUI>();
            _wikiUi.Game = Game;
            _wikiUi.Menu = this;
        }

        private void EnsureArcadeUi()
        {
            if (_arcadeUi != null) return;
            var go = new GameObject("ArcadeUI");
            go.transform.SetParent(transform, false);
            _arcadeUi = go.AddComponent<ArcadeUI>();
            _arcadeUi.Game = Game;
            _arcadeUi.Menu = this;
            _arcadeUi.Settings = Settings;
        }

        private void EnsureUi()
        {
            if (_ui != null)
            {
                return;
            }

            var go = new GameObject("CraftTechShipUI");
            go.transform.SetParent(transform, false);
            _ui = go.AddComponent<CraftingTechShipUI>();
            _ui.Game = Game;
            _ui.Menu = this;
        }

        /// <summary>Switches the active tab from the uGUI screen (a main tab, a sub-tab, LB/RB, a jump). Also leaves any open
        /// browser sub-screen so a tab click always returns to the tab view.</summary>
        public void SwitchFromUi(int tab) { _browser = BrowserScreen.None; SwitchTo((Tab)tab); }

        /// <summary>Closes the whole menu from the uGUI screen's Close button.</summary>
        public void CloseFromUi() => SetOpen(false);

        /// <summary>Closes the menu (if open) when a launch/landing/hyperjump animation starts.</summary>
        private void CloseForTransition()
        {
            _vendorUi?.Close();
            _garageUi?.Close(); // #4215
            _workshopUi?.Close(); // #4260
            if (_open)
            {
                SetOpen(false);
            }
        }

        private void OnDestroy()
        {
            if (Game != null && _hyperjumpHooked)
            {
                Game.HyperjumpStarted -= CloseForTransition;
            }
        }

        // --- Character appearance (driven by the uGUI Character tab) ---

        /// <summary>Applies the edited colours to the local avatar, persists them, and tells the server.</summary>
        private void ApplyAppearance()
        {
            Avatar?.ApplyColors(Settings);
            if (Game != null)
            {
                Game.HullRgb = Rgb(Settings.HullColor); // keep the flight view's hull tint in sync (item 32)
                Game.HeldItemDirty = true;              // the first-person hand wears the arm colour (#1464)
            }

            Settings.Save();
            Game.Network?.SendAppearance(Rgb(Settings.SkinColor), Rgb(Settings.TorsoColor),
                Rgb(Settings.ArmColor), Rgb(Settings.LegColor), Rgb(Settings.HullColor), Settings.VoicePacked); // voice: #3767
        }

        /// <summary>Cycles the ship hull colour — called from the uGUI Ship tab's paint category (item 32).</summary>
        public void CycleHull()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.HullColor = AppearancePalette.Next(Settings.HullColor);
            ApplyAppearance();
        }

        /// <summary>Cycles a body colour (0=skin 1=torso 2=arms 3=legs) — the keyboard/controller path that
        /// predates the appearance screen's swatch grid.</summary>
        public void CycleAppearance(int which) => SetAppearanceColor(which, AppearancePalette.Next(GetAppearanceColor(which)));

        /// <summary>The current colour of a body part (0=skin 1=torso 2=arms 3=legs).</summary>
        public Color GetAppearanceColor(int which) => which switch
        {
            0 => Settings?.SkinColor ?? Color.gray,
            1 => Settings?.TorsoColor ?? Color.gray,
            2 => Settings?.ArmColor ?? Color.gray,
            _ => Settings?.LegColor ?? Color.gray,
        };

        /// <summary>Sets a body part's base colour — any RGB, not just palette entries: the colours travel as
        /// plain RGB, so the appearance screen's colour wheel is free to hand over whatever it likes.</summary>
        public void SetAppearanceColor(int which, Color color)
        {
            if (Settings == null)
            {
                return;
            }

            switch (which)
            {
                case 0: Settings.SkinColor = color; break;
                case 1: Settings.TorsoColor = color; break;
                case 2: Settings.ArmColor = color; break;
                default: Settings.LegColor = color; break;
            }

            ApplyAppearance();
        }

        private FaceEditor _faceEditor;

        /// <summary>True while the appearance editor overlays the Character tab — the tab screen's shoulder
        /// buttons stand down then (LB is the editor's fill modifier, #1409).</summary>
        public bool AppearanceEditorOpen => _faceEditor != null;

        /// <summary>
        /// Opens the appearance screen (#899): face, torso, arms, legs and helmet as tabs of ONE editor, each
        /// with its base colour beside the canvas it tints. It replaces nine separate Character-tab cards —
        /// four "cycle this colour" rows and five "open that editor" rows — which split apart two halves of
        /// the same decision and made choosing a skin tone a matter of clicking an arrow ten times.
        /// No-op if already open.
        /// </summary>
        public void OpenAppearanceEditor()
        {
            if (_faceEditor != null || Settings == null)
            {
                return;
            }

            var go = new GameObject("AppearanceEditor");
            go.transform.SetParent(transform, false);
            _faceEditor = go.AddComponent<FaceEditor>();
            _faceEditor.Localizer = key => Game?.Localizer?.Get(key) ?? key;
            _faceEditor.Subjects = AppearanceSubjects.Build(
                () => Settings.FacePixels, ApplyFace,
                part => Settings.GetBodyPaint(part), ApplyBodyPaint,
                GetAppearanceColor, SetAppearanceColor);
            _faceEditor.PreviewState = () => AppearanceSubjects.Snapshot(
                GetAppearanceColor, () => Settings.FacePixels, part => Settings.GetBodyPaint(part));
            _faceEditor.OutfitNames = OutfitNames;
            _faceEditor.OnWearOutfit = WearOutfit;
            _faceEditor.OnSaveOutfit = SaveOutfit;
            _faceEditor.OnRenameOutfit = RenameOutfit;
            _faceEditor.OnDeleteOutfit = DeleteOutfit;
            ConfigureTemplatesAndHud(_faceEditor); // #3318/#3319/#3321: unlocked skins, the HUD mode, the Submit button
            ConfigureAppearanceFrame(_faceEditor); // #3693: the shell frame and the Figure tab, as the menu's Avatar Designer
        }

        // ── outfits ──────────────────────────────────────────────────────────────────────────────
        //
        // Saved looks used to be a main-menu affair: you could keep eight of them in the Avatar Designer
        // and there was no way to put one on without leaving the world. They live in the same settings
        // file; the difference in here is that wearing one is immediate and has to reach everyone else,
        // which the appearance send queue above already paces (a whole outfit is five payloads, so the
        // last painting lands on other screens about ten seconds later — the local figure changes at once).

        private string L(string key) => Game?.Localizer?.Get(key) ?? key;

        /// <summary>The saved outfits' names, in order — the editor's outfit column asks for these.</summary>
        public List<string> OutfitNames()
        {
            var names = new List<string>();
            if (Settings?.Outfits == null)
            {
                return names;
            }

            foreach (var outfit in Settings.Outfits)
            {
                names.Add(outfit.Name ?? string.Empty);
            }

            return names;
        }

        /// <summary>Puts a saved look on: colours, face and all four paintings at once, each down its normal
        /// path so the figure, the settings file and the other players all end up agreeing.</summary>
        public string WearOutfit(int index)
        {
            if (Settings?.Outfits == null || index < 0 || index >= Settings.Outfits.Count)
            {
                return string.Empty;
            }

            var outfit = Settings.Outfits[index];
            Settings.ApplyOutfit(outfit);
            ApplyAppearance();                  // colours: figure + save + one message
            ApplyFace(outfit.FacePixels);
            for (int part = 0; part < BodyPaintKit.PartCount; part++)
            {
                ApplyBodyPaint(part, outfit.GetBodyPaint(part));
            }

            return L("ui.avatar.outfit_worn").Replace("{name}", outfit.Name ?? string.Empty);
        }

        /// <summary>Saves what the player is wearing under a name — overwriting the outfit that already
        /// carries it (case-insensitively), otherwise adding one up to the cap.</summary>
        public string SaveOutfit(string name)
        {
            if (Settings == null)
            {
                return string.Empty;
            }

            name = (name ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                return L("ui.avatar.need_name");
            }

            Settings.Outfits ??= new List<AvatarOutfit>();
            int existing = Settings.Outfits.FindIndex(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                Settings.Outfits[existing] = Settings.CaptureOutfit(Settings.Outfits[existing].Name);
                Settings.Save();
                return L("ui.avatar.outfit_updated").Replace("{name}", Settings.Outfits[existing].Name);
            }

            if (Settings.Outfits.Count >= ClientSettings.MaxOutfits)
            {
                return L("ui.avatar.outfit_limit").Replace("{max}", ClientSettings.MaxOutfits.ToString());
            }

            Settings.Outfits.Add(Settings.CaptureOutfit(name));
            Settings.Save();
            return L("ui.avatar.outfit_saved").Replace("{name}", name);
        }

        /// <summary>Renames the outfit the player last clicked (its pixels stay put).</summary>
        public string RenameOutfit(int index, string name)
        {
            if (Settings?.Outfits == null)
            {
                return string.Empty;
            }

            if (index < 0 || index >= Settings.Outfits.Count)
            {
                return L("ui.avatar.outfit_select_first");
            }

            name = (name ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                return L("ui.avatar.need_name");
            }

            int clash = Settings.Outfits.FindIndex(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
            if (clash >= 0 && clash != index)
            {
                return L("ui.avatar.outfit_name_taken").Replace("{name}", Settings.Outfits[clash].Name);
            }

            Settings.Outfits[index].Name = name;
            Settings.Save();
            return L("ui.avatar.outfit_renamed").Replace("{name}", name);
        }

        /// <summary>Drops a saved outfit. What the player is wearing is a separate copy, so deleting even the
        /// outfit they have on changes nothing about the figure — which is why this needs no confirmation.</summary>
        public string DeleteOutfit(int index)
        {
            if (Settings?.Outfits == null || index < 0 || index >= Settings.Outfits.Count)
            {
                return string.Empty;
            }

            string name = Settings.Outfits[index].Name ?? string.Empty;
            Settings.Outfits.RemoveAt(index);
            Settings.Save();
            return L("ui.avatar.outfit_deleted").Replace("{name}", name);
        }

        // ── texture editor in a world (#1959) ────────────────────────────────────────────────────

        private TextureEditor _textureEditor;

        /// <summary>True while the texture editor overlays the menu — the tab screen's shortcuts stand down.</summary>
        public bool TextureEditorOpen => _textureEditor != null;

        /// <summary>Opens the texture editor over the menu. Everything the main-menu editor can do works here too
        /// (paint, use for me, export, submit); a world admin additionally gets "publish for everyone".</summary>
        public void OpenTextureEditor()
        {
            if (_textureEditor != null || Game == null)
            {
                return;
            }

            var go = new GameObject("TextureEditor");
            go.transform.SetParent(transform, false);
            _textureEditor = go.AddComponent<TextureEditor>();
            _textureEditor.Shell = FindAnyObjectByType<AppShell>(); // settings + the palette list's icons
            _textureEditor.WorldHost = new WorldTextureHost(Game);
            _textureEditor.OnClose = CloseTextureEditor;
        }

        private void CloseTextureEditor()
        {
            if (_textureEditor != null)
            {
                Destroy(_textureEditor.gameObject);
                _textureEditor = null;
            }
        }

        /// <summary>What the running world adds to the editor: its content and the publish route.</summary>
        private sealed class WorldTextureHost : ITextureEditorWorldHost
        {
            private readonly GameBootstrap _game;

            public WorldTextureHost(GameBootstrap game)
            {
                _game = game;
            }

            public BlocksBeyondTheStars.Shared.Content.GameContent Content => _game.Content;

            public bool CanPublish => _game.CanPublishWorldTextures;

            public void Publish(string key, byte[][] frames, int fps) => _game.Network?.SendPublishWorldTexture(key, frames, fps);

            public void Unpublish(string key) => _game.Network?.SendRemoveWorldTexture(key);
        }

        /// <summary>Kept for the older entry points (and any host that only wants the face): the appearance
        /// screen opens on its face tab.</summary>
        public void OpenFaceEditor() => OpenAppearanceEditor();

        /// <summary>Tears down the pixel-face editor overlay if it is open. The editor builds its own canvas, so
        /// it must be destroyed when the menu closes or the player navigates away — otherwise it stays painted
        /// over the screen and can't be dismissed.</summary>
        private void CloseFaceEditor()
        {
            if (_faceEditor != null)
            {
                Destroy(_faceEditor.gameObject);
                _faceEditor = null;
            }
        }

        /// <summary>Opens the appearance screen on a body-paint part (#874 entry point, kept for callers that
        /// name a part). Parts are tabs of one screen since #899.</summary>
        public void OpenBodyPaintEditor(int part) => OpenAppearanceEditor();

        /// <summary>Applies an edited body painting: persists it locally, shows it on the local figure, and
        /// tells the server (which persists + relays). The face's sibling path (#874).</summary>
        public void ApplyBodyPaint(int part, string pixels)
        {
            if (Settings == null)
            {
                return;
            }

            Settings.SetBodyPaint(part, pixels ?? string.Empty);
            Settings.Save();
            Avatar?.SetBodyPaint(part, Settings.GetBodyPaint(part));
            if (Game != null)
            {
                Game.BodyPaintPixels[part] = Settings.GetBodyPaint(part);
                QueueAppearanceSend(part, Settings.GetBodyPaint(part));
                Game.HeldItemDirty = true; // rebuild the first-person hand with the new painting (#1464)
            }
        }

        /// <summary>Applies an edited pixel face: persists it locally, shows it on the local figure, and tells
        /// the server (which persists + relays it to other players). Called by the <see cref="FaceEditor"/>.</summary>
        public void ApplyFace(string pixels)
        {
            if (Settings == null)
            {
                return;
            }

            Settings.FacePixels = pixels ?? string.Empty;
            Settings.Save();
            Avatar?.SetFace(Settings.FacePixels);
            if (Game != null)
            {
                Game.FacePixels = Settings.FacePixels;
                QueueAppearanceSend(-1, Settings.FacePixels);
            }
        }

        // ── appearance send queue ────────────────────────────────────────────────────────────────
        //
        // The server accepts ONE appearance edit (face or any body painting) every 2 s per player and drops
        // the rest silently — sensible anti-spam when each card was its own screen, but the appearance screen
        // commits a part every time the player switches tab, so painting a torso and an arm in the same
        // half-minute used to mean the arm never reached anyone else. The pending payload per part is kept
        // (newest wins) and sent as the window opens; everything else — local figure, settings, preview — has
        // already been updated, so this only paces what goes on the wire.
        private const double AppearanceSendInterval = 2.1; // the server's 2 s + a margin for clock drift
        private readonly Dictionary<int, string> _pendingAppearance = new(); // -1 = face, 0..3 = body part
        private double _nextAppearanceSend;

        private void QueueAppearanceSend(int slot, string pixels)
        {
            _pendingAppearance[slot] = pixels ?? string.Empty;
            PumpAppearanceQueue();
        }

        /// <summary>Sends the next queued appearance payload if the rate-limit window is open. Called from the
        /// menu's Update, so a queue left behind by a closed editor still drains.</summary>
        private readonly Queue<(string Item, string Model)> _pendingToolLooks = new Queue<(string, string)>();
        private bool _toolLooksQueued;

        /// <summary>Tool looks (#1963) are edited in the main menu and announced once per world entry. They share the
        /// server's appearance throttle, so they ride this queue — after the face and the paintings, and only from
        /// a few seconds after the join, whose own face/painting sends may already have used the first window.</summary>
        private void QueueToolLooksOnce()
        {
            if (_toolLooksQueued || Game == null || string.IsNullOrEmpty(Game.LocalPlayerId) || Settings?.ToolLooks == null)
            {
                return;
            }

            _toolLooksQueued = true;
            foreach (var look in Settings.ToolLooks)
            {
                if (look != null && !string.IsNullOrEmpty(look.item) && !string.IsNullOrEmpty(look.model))
                {
                    _pendingToolLooks.Enqueue((look.item, look.model));
                }
            }

            if (_pendingToolLooks.Count > 0)
            {
                _nextAppearanceSend = System.Math.Max(_nextAppearanceSend, Time.unscaledTimeAsDouble + 2.5);
            }
        }

        private void PumpAppearanceQueue()
        {
            QueueToolLooksOnce();
            if (_pendingAppearance.Count == 0 && _pendingToolLooks.Count > 0 && Game?.Network != null
                && Time.unscaledTimeAsDouble >= _nextAppearanceSend)
            {
                var (item, model) = _pendingToolLooks.Dequeue();
                _nextAppearanceSend = Time.unscaledTimeAsDouble + AppearanceSendInterval;
                Game.Network.SendToolLook(item, model);
                return;
            }

            if (_pendingAppearance.Count == 0 || Game?.Network == null || Time.unscaledTimeAsDouble < _nextAppearanceSend)
            {
                return;
            }

            int slot = int.MaxValue;
            foreach (int key in _pendingAppearance.Keys)
            {
                slot = Mathf.Min(slot, key); // face (-1) first, then parts in order — a stable, boring order
            }

            string pixels = _pendingAppearance[slot];
            _pendingAppearance.Remove(slot);
            _nextAppearanceSend = Time.unscaledTimeAsDouble + AppearanceSendInterval;
            if (slot < 0)
            {
                Game.Network.SendFace(pixels);
            }
            else
            {
                Game.Network.SendBodyPaint(slot, pixels);
            }
        }

        private static int Rgb(Color c)
            => (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
    }
}
