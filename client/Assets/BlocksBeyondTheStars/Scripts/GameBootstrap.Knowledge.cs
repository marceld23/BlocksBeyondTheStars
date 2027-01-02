// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// GameBootstrap's knowledge of the universe (#2912): star map, missions, rules, alliances, crew, markers, notes,
    /// planet scans, discoveries, explored maps and the wiki state. The mirrored state and its rules live in the Unity-free
    /// <see cref="KnowledgeClientState"/> (#4320); the members here forward to it under their old names.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The knowledge state (#4320). A field initializer, so it exists before <see cref="Start"/> runs.</summary>
        private readonly KnowledgeClientState _knowledge = new KnowledgeClientState();

        // Navigation, missions & rules (M23).
        public StarMapData StarMap => _knowledge.StarMap;
        public MissionList Missions => _knowledge.Missions;
        public ServerRules Rules => _knowledge.Rules;

        /// <summary>#3003: festivals that began while this player was online (keys), for the HUD's celebration banner. A
        /// festival on at join is VEGA's to announce, not the banner's.</summary>
        public Queue<string> FestivalsBegan => _knowledge.FestivalsBegan;

        /// <summary>The mission with this id from the last mission list (active first, then available), or null.</summary>
        private NetMission FindMission(string missionId) => _knowledge.FindMission(missionId);

        /// <summary>This player's alliance roster (mutual allies + pending requests), for the Alliances menu tab.</summary>
        public AllianceList Alliances => _knowledge.Alliances;

        /// <summary>This player's crew state (#1216): the crew they are in (empty CrewId = none) + open invites.</summary>
        public CrewList Crew => _knowledge.Crew;

        /// <summary>Map markers + live pings visible on the current world (#1217): own + shared-by-allies/crew.
        /// Replaced wholesale by every <see cref="MarkerList"/>; cleared on a world switch.</summary>
        public NetMarker[] Markers => _knowledge.Markers;

        /// <summary>This player's own notes (#1844), newest first. Replaced wholesale by every <see cref="NoteList"/>.</summary>
        public NetNote[] Notes => _knowledge.Notes;

        /// <summary>Bumped on every <see cref="NoteList"/> — the menu hashes THIS (plus the count) instead of the
        /// note text, so the open editor is only rebuilt when the server actually answered a save/delete.</summary>
        public int NotesVersion => _knowledge.NotesVersion;

        /// <summary>The Instant Travel world option: when on, the travel screen may quick-travel anywhere.</summary>
        public bool InstantTravel => Rules?.InstantTravel ?? false;

        /// <summary>True if THIS player has landed on the body (a quick-travel target when Instant Travel is off).</summary>
        public bool HasLandedOn(string bodyId) => _knowledge.HasLandedOn(bodyId);

        /// <summary>True if THIS player has entered the system (its bodies + mini map are revealed; else it is
        /// a single "hyperjump here" entry).</summary>
        public bool KnowsSystem(string systemId) => _knowledge.KnowsSystem(systemId);

        /// <summary>True if THIS player may read the system's name: entered, or named to them by a rumour (#4926).</summary>
        public bool KnowsSystemName(string systemId) => _knowledge.KnowsSystemName(systemId);

        /// <summary>True if THIS player has a commissioned space station orbiting the given host body.</summary>
        public bool HasMyStation(string bodyId) => _knowledge.HasMyStation(bodyId);

        /// <summary>The name of THIS player's base on the given body, or null if they have no base there.</summary>
        public string MyBaseName(string bodyId) => _knowledge.MyBaseName(bodyId);

        /// <summary>True if THIS player has founded a base on the given body.</summary>
        public bool HasMyBase(string bodyId) => MyBaseName(bodyId) != null;

        /// <summary>#2996: every base THIS player founded on the given body (several may share one), in the server's order.</summary>
        public System.Collections.Generic.List<NetMapBase> MyBasesOn(string bodyId) => _knowledge.MyBasesOn(bodyId);

        /// <summary>#2996: the travel screen's base badge — "Base here: Home" for one base, "3 bases here" for several, or
        /// null without one.</summary>
        public string MyBasesLabel(string bodyId, System.Func<string, string> localize) => _knowledge.MyBasesLabel(bodyId, localize);

        /// <summary>#2952: <see cref="LocationName"/> as the player reads it — their own names for the body they are on
        /// and its system where they gave one (<see cref="PlaceNameDisplay.ShownLocation"/>). LocationName itself stays
        /// the generated line: it keys the world's flora colours and looks.</summary>
        public string ShownLocationName => _knowledge.ShownLocationName(LocationName);

        /// <summary>#2952: the generated location line when <see cref="ShownLocationName"/> differs from it, else empty —
        /// shown small next to the player's own name, so friends still meet up on the place's real name.</summary>
        public string ShownLocationOriginal => _knowledge.ShownLocationOriginal(LocationName);

        /// <summary>#2952: the body with this id on the last star map, or null.</summary>
        public NetBody FindMapBody(string bodyId) => _knowledge.FindMapBody(bodyId);

        /// <summary>#2140: the last planet-scanner report (any body) and a counter that moves with every report, so the
        /// open star map / Ship tab rebuilds the moment it arrives.</summary>
        public PlanetScanResult LastPlanetScan => _knowledge.LastPlanetScan;
        public int PlanetScanVersion => _knowledge.PlanetScanVersion;

        /// <summary>Most recent handheld/ship scan readout for the HUD, and when it arrived (for auto-hide).</summary>
        public ScanResult LastScan => _knowledge.LastScan;
        public float LastScanAt => _knowledge.LastScanAt;

        /// <summary>#2247: <see cref="LastScan"/> came in while piloting — a ship-scanner readout. It was shown on the
        /// right-hand card, so the hand scanner's HUD panel must not replay it after landing.</summary>
        public bool LastScanFromShip => _knowledge.LastScanFromShip;

        /// <summary>#4087: the last terrain-scanner pulse (its finds and the oil echo) and when it arrived (<c>Time.time</c>) —
        /// shown by the HUD's terrain scan card; set by <see cref="OreScanView"/>, which draws the glowing markers. Null before
        /// the first pulse and after a world change.</summary>
        public OreScanResult LastOreScan => _knowledge.LastOreScan;
        public float LastOreScanAt => _knowledge.LastOreScanAt;

        /// <summary>#4087: opens the terrain scan card for a pulse — it replaced the two toasts (finds, then the oil echo).</summary>
        public void ShowOreScan(OreScanResult scan) => _knowledge.ShowOreScan(scan, Time.time);

        /// <summary>The player's first-scan ledger: <c>kind:key</c> → the display name captured at scan time
        /// (empty for entries scanned before the game recorded names). Mirrors the server's
        /// <c>PlayerState.Scanned</c>/<c>ScannedNames</c> and backs the Codex "Discoveries" chapter (#484) —
        /// before that the ledger never left the server, so a scan left no permanent record in the UI.</summary>
        public System.Collections.Generic.Dictionary<string, string> Discoveries => _knowledge.Discoveries;

        /// <summary>Where each discovery was made (#1843): ledger key → (body name, system name) as the server
        /// recorded them at scan time. Entries without a known site — scanned before the game recorded sites,
        /// or somewhere the galaxy cannot place — are simply absent, and the Codex shows no location line for
        /// them. Cleared together with <see cref="Discoveries"/> on the join snapshot.</summary>
        public System.Collections.Generic.Dictionary<string, (string Body, string System)> DiscoveryWhere => _knowledge.DiscoveryWhere;

        /// <summary>#3611: the ship class of each giant wreck in space this session scanned — its coined name → ship key, from
        /// the readout's class trait. The ledger records only the coined name, so the Codex names the class from here
        /// (until the next join snapshot; after that its line reads the space readout's sentence).</summary>
        public System.Collections.Generic.Dictionary<string, string> GiantWreckClassByName => _knowledge.GiantWreckClassByName;

        /// <summary>The enemies this player has met (#2971) — the Codex's "Enemies" chapter fills their entries. Mirrors the
        /// server's <c>PlayerState.EnemiesMet</c>.</summary>
        public System.Collections.Generic.HashSet<string> EnemiesMet => _knowledge.EnemiesMet;

        /// <summary>Persisted explored-map cells per body (#1113), as the server sent them on arrival —
        /// the planet map draws these as "remembered" ground under its live fog. Keyed by body id so an
        /// out-of-order WorldReset can never show another body's fog.</summary>
        public System.Collections.Generic.Dictionary<string, ExploredMapData> ExploredMaps => _knowledge.ExploredMaps;

        /// <summary>The cells of each body's map seen from the air (#4799), keyed by body id.</summary>
        public System.Collections.Generic.Dictionary<string, byte[]> SeenFromAir => _knowledge.SeenFromAir;

        /// <summary>Moves with every word about explored or seen ground.</summary>
        public int GroundVersion => _knowledge.GroundVersion;

        /// <summary>Explored cells seen live THIS session on the current body (cell indices, see
        /// <c>ExploredMap.CellIndex</c>) — chunks unload again behind the player, but a cell once streamed
        /// stays lifted on the map even before the server's next snapshot. Cleared on world change.</summary>
        public System.Collections.Generic.HashSet<int> SessionExploredCells => _knowledge.SessionExploredCells;

        /// <summary>Pre-built JSON of the player's discovered systems/worlds + language for the in-game wiki's
        /// discovery-gated chapters. Built on the main thread (so the loopback content server can read this
        /// immutable string race-free) whenever the star map, language or unlocks change.</summary>
        public string WikiStateJson => _knowledge.WikiStateJson;

        /// <summary>Current knowledge total, kept in sync via inventory updates (item 11 — shown in the trade UI).</summary>
        public int Knowledge => _player.Knowledge;

        /// <summary>The wallet (epic #4243): the credits the player holds, kept in sync via inventory updates. Only the
        /// server changes it.</summary>
        public int Credits => _knowledge.Credits;

        /// <summary>#4236: the wallet changed (old balance, new balance) — raised for every change the server sends after the
        /// session's first balance, so joining never announces the whole wallet. The HUD's pickup feed listens.</summary>
        public event System.Action<int, int> CreditsChanged;

        /// <summary>Takes the balance of an inventory update and raises <see cref="CreditsChanged"/> when it is a change.</summary>
        private void ObserveCredits(int credits)
        {
            if (_knowledge.ObserveCredits(credits, out int previous))
            {
                CreditsChanged?.Invoke(previous, credits);
            }
        }

        /// <summary>A new session: the next balance is the baseline again (called with the inventory baseline on a join).</summary>
        private void ResetWalletBaseline() => _knowledge.ResetWalletBaseline();

        /// <summary>Rebuilds <see cref="WikiStateJson"/> from the current star map for the wiki's discovery-gated
        /// Systems &amp; Worlds chapters: only systems the player has entered and bodies they have landed on are
        /// included. Cheap; called on the main thread when the map/language/unlocks change.</summary>
        private void RebuildWikiState() => _knowledge.RebuildWikiState(Localizer?.Locale.Code() ?? "en");

        /// <summary>Start's subscriptions for what the player knows: star map, explored maps, missions, alliances,
        /// crew, markers, notes, scans, discoveries and the server rules. Called once from <see cref="Start"/>,
        /// before the transport connects.</summary>
        private void WireKnowledge()
        {
            Network.StarMapReceived += m =>
            {
                _knowledge.OnStarMap(m);
                RebuildWikiState();
                // #3979: the maps of the map bodies the player now knows of (the Sol system) start loading in the browser,
                // so they are here before the player lands or the orbit globe bakes. A no-op where maps come from disk.
                PlanetMapFetcher.For(Content)?.Need(PlanetMapDemand.PlanetTypesOf(m));
            };
            Network.ExploredMapReceived += m => _knowledge.OnExploredMap(m);
            Network.SeenFromAirDataReceived += m => _knowledge.OnSeenFromAir(m);
            Network.MissionsReceived += m => _knowledge.OnMissions(m);
            Network.AllianceListReceived += m => _knowledge.OnAlliances(m);
            WirePvp(); // #2972: whom this player may hit, and duels
            WireCalendar(); // #3315: the festival day calendars and the cosmetics their doors unlock
            WireMelody(); // #3345/#3346: the server's melodies and the melody bar
            WireSoundersItems(); // #3352: the note-key minigame of a Song Disc
            WireAirFlight(); // #4790: flying over planets — the dive, the flight, the landing
            WireOtherSide(); // #3906/#3908: the other side — where the player stands, the gates, the sound blocks
            Network.CrewListReceived += m => _knowledge.OnCrew(m);
            Network.CrewInviteReceived += m =>
            {
                string t = Localizer?.Get("ui.crew.invite_from") ?? "{name} invites you to “{crew}”";
                ShowMessage(t.Replace("{name}", m.FromName).Replace("{crew}", m.CrewName));
            };
            Network.MarkerListReceived += m => _knowledge.OnMarkers(m);
            Network.NoteListReceived += m => _knowledge.OnNotes(m);
            Network.AllianceRequestReceived += m =>
            {
                string who = string.IsNullOrEmpty(m.RequesterName) ? m.RequesterId : m.RequesterName;
                ShowMessage((Localizer?.Get("ui.alliance.request_from") ?? "Alliance request from {name}").Replace("{name}", who));
            };
            Network.PlanetScanReceived += m =>
            {
                _knowledge.OnPlanetScan(m);
                if (!string.IsNullOrEmpty(m.BodyId))
                {
                    PlanetOverviews[m.BodyId] = m; // #2239: kept for the Map tab
                }

                if (m.KnowledgeGained > 0)
                {
                    LastMessage = string.Format(Localizer?.Get("ui.overview.knowledge_gain") ?? "+{0} knowledge", m.KnowledgeGained);
                }

                if (OpenOverviewOnNextPlanetScan)
                {
                    OpenOverviewOnNextPlanetScan = false;
                    PlanetOverviewCard.Show(this, m); // #2239: the flight scanner read a planet — what awaits there
                    // #2247: the first card says once what the colours mean and where the report lives on — "once"
                    // counting only a line that came up (#2462, B31: muted, it waits for a later card; #2551: dropped
                    // unseen after waiting behind other lines, too).
                    if (Settings != null && !Settings.PlanetCardHintShown && m.Rows != null && m.Rows.Length > 0)
                    {
                        var settings = Settings;
                        Views.Vega?.SayLocal("vega.hint.planet_card", () =>
                        {
                            settings.PlanetCardHintShown = true;
                            settings.Save();
                        });
                    }
                }
            };
            Network.ScanResultReceived += m =>
            {
                _knowledge.OnScanResult(m, Time.time, fromShip: SpaceViewActive && !InEva);
                if (LastScanFromShip)
                {
                    PlanetOverviewCard.ShowReadout(this, m); // #2247: the ship scanner's readouts open on the right
                }

                // #3611: a giant wreck in space names its ship class in a trait — the Codex names the class from here.
                _knowledge.NoteGiantWreckClass(m);

                if (m.FirstTime && m.KnowledgeGained > 0)
                {
                    // Localized (#484) — this toast used to be an English literal in the German build too.
                    LastMessage = string.Format(
                        Localizer?.Get("ui.scan.knowledge_gain") ?? "+{0} knowledge ({1})",
                        m.KnowledgeGained,
                        m.KnowledgeTotal);
                }
            };
            Network.DiscoveryLogReceived += m =>
            {
                // The join's full snapshot replaces the ledger, a delta adds (with the sites, #1843). #3642: a lost
                // civilization found says so — the Codex has a new page.
                var localizer = Localizer;
                System.Func<string, string> text = localizer != null ? k => localizer.Has(k) ? localizer.Get(k) : null : null;
                foreach (string found in _knowledge.OnDiscoveryLog(m, Content, text))
                {
                    LastMessage = found;
                    ClientAudio.Instance?.Sting("sting_site_found"); // the find's own musical accent
                }
            };
            Network.EnemyLogReceived += m =>
            {
                // The join's full snapshot replaces the list; a delta reports the first meetings.
                foreach (var key in _knowledge.OnEnemyLog(m))
                {
                    if (Content != null && Localizer != null)
                    {
                        // #2971: a first meeting says so — the Codex has a new page.
                        LastMessage = string.Format(Localizer.Get("ui.wiki.enemies.new"), Localizer.Get(Content.Enemy(key).NameKey));
                    }
                }
            };
            // #1071: rejections arrive as @srv.mission.* tokens — localize them instead of pushing the raw token at the player.
            // #2462 (B24): localized, named after the mission, and "complete" only on a real turn-in.
            Network.MissionResultReceived += m => LastMessage = m.Success
                ? MissionToast.Text(m, FindMission(m.MissionId), key => Localizer?.Get(key) ?? key, key => Localizer?.Has(key) ?? false)
                : ServerMessageText(m.Reason);
            Network.ServerRulesReceived += m =>
            {
                // #3003: a festival that begins while we are online gets the celebration banner (the first rules of a join
                // announce nothing — VEGA greets those).
                _knowledge.OnServerRules(m);
                LastMessage = Localizer != null // #3411: the rule words in this client's language
                    ? BlocksBeyondTheStars.Client.Core.HudStatusText.RulesLine(Localizer.Get, m.GameMode, m.Pvp)
                    : $"Mode: {m.GameMode} · PvP: {m.Pvp}";
            };
        }
    }
}
