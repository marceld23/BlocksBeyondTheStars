// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Client.Festivals;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the player knows of the universe as the server sent it (#4320): the star map with its derived lookups, missions,
    /// the world rules with the festivals that began while online, alliances, crew, markers, notes, the scanner reports, the
    /// discovery and enemy ledgers of the Codex, the explored maps, the wiki's discovery state and the wallet. Unity-free, so
    /// the rules run in the headless client tests (the <see cref="StoryClientState"/> precedent); GameBootstrap holds one
    /// instance per world session and forwards its members here under their old names. The lines and sounds a change causes
    /// stay in the rig: the methods return what happened.
    /// </summary>
    public sealed class KnowledgeClientState
    {
        /// <summary>#3003: the most festival banners that wait at once (the achievement banners' cap).</summary>
        public const int FestivalBannerQueueCap = PlayerClientState.AchievementBannerQueueCap;

        private readonly WalletTracker _wallet = new WalletTracker();

        private StarMapData? _shownLocMap;
        private string? _shownLocFor, _shownLoc, _shownLocOriginal = string.Empty;

        public StarMapData? StarMap { get; private set; }
        public MissionList? Missions { get; private set; }
        public ServerRules? Rules { get; private set; }

        /// <summary>#3003: festivals that began while this player was online (keys), for the HUD's celebration banner.</summary>
        public Queue<string> FestivalsBegan { get; } = new Queue<string>();

        public AllianceList Alliances { get; private set; } = new AllianceList();
        public CrewList Crew { get; private set; } = new CrewList();
        public NetMarker[] Markers { get; private set; } = Array.Empty<NetMarker>();
        public NetNote[] Notes { get; private set; } = Array.Empty<NetNote>();

        /// <summary>Bumped on every note list — the open editor rebuilds only when the server answered.</summary>
        public int NotesVersion { get; private set; }

        public PlanetScanResult? LastPlanetScan { get; private set; }
        public int PlanetScanVersion { get; private set; }
        public ScanResult? LastScan { get; private set; }
        public float LastScanAt { get; private set; }
        public bool LastScanFromShip { get; private set; }
        public OreScanResult? LastOreScan { get; private set; }
        public float LastOreScanAt { get; private set; }

        /// <summary>The first-scan ledger: <c>kind:key</c> → the display name captured at scan time (#484).</summary>
        public Dictionary<string, string> Discoveries { get; } = new Dictionary<string, string>();

        /// <summary>Where each discovery was made (#1843): ledger key → (body name, system name); absent when unknown.</summary>
        public Dictionary<string, (string Body, string System)> DiscoveryWhere { get; } = new Dictionary<string, (string Body, string System)>();

        /// <summary>#3611: a giant wreck's coined name → its ship class key, from this session's space readouts.</summary>
        public Dictionary<string, string> GiantWreckClassByName { get; } = new Dictionary<string, string>();

        /// <summary>The enemies this player has met (#2971).</summary>
        public HashSet<string> EnemiesMet { get; } = new HashSet<string>();

        /// <summary>Persisted explored-map cells per body (#1113), keyed by body id.</summary>
        public Dictionary<string, ExploredMapData> ExploredMaps { get; } = new Dictionary<string, ExploredMapData>();

        /// <summary>Explored cells seen live this session on the current body; cleared on a world change.</summary>
        public HashSet<int> SessionExploredCells { get; } = new HashSet<int>();

        /// <summary>The cells of each body's map the player has seen from the air (#4799), one bit per cell of the grid of
        /// <see cref="ExploredMaps"/>, keyed by body id. Empty with a server that does not know flights over planets.</summary>
        public Dictionary<string, byte[]> SeenFromAir { get; } = new Dictionary<string, byte[]>();

        /// <summary>Moves with every word about explored or seen ground — an open map looks again then.</summary>
        public int GroundVersion { get; private set; }

        /// <summary>The wiki's discovery state as JSON (<see cref="RebuildWikiState"/>).</summary>
        public string WikiStateJson { get; private set; } = "{}";

        /// <summary>The wallet (epic #4243): the credits the player holds. Only the server changes it.</summary>
        public int Credits { get; private set; }

        public void OnStarMap(StarMapData m) => StarMap = m;

        public void OnMissions(MissionList m) => Missions = m;

        public void OnAlliances(AllianceList? m) => Alliances = m ?? new AllianceList();

        public void OnCrew(CrewList? m) => Crew = m ?? new CrewList();

        public void OnMarkers(MarkerList? m) => Markers = m?.Markers ?? Array.Empty<NetMarker>();

        public void OnNotes(NoteList? m)
        {
            Notes = m?.Notes ?? Array.Empty<NetNote>();
            NotesVersion++;
        }

        /// <summary>An explored map arrived: kept under its body id; one without a body is dropped.</summary>
        public void OnExploredMap(ExploredMapData m)
        {
            if (!string.IsNullOrEmpty(m.BodyId))
            {
                ExploredMaps[m.BodyId] = m;
                GroundVersion++;
            }
        }

        /// <summary>Ground seen from the air: the whole map of a body, or — with <see cref="SeenFromAirData.Added"/> alone — what is
        /// new on it. A message without a body or with a size no body has is dropped.</summary>
        public void OnSeenFromAir(SeenFromAirData m)
        {
            long cells = (long)m.Cols * m.Rows;
            if (string.IsNullOrEmpty(m.BodyId) || m.Cols <= 0 || m.Rows <= 0 || cells > ExploredMap.MaxBytesPerBody * 8L)
            {
                return;
            }

            int size = ExploredMap.ByteSize(m.Cols, m.Rows);
            var sent = m.Cells ?? Array.Empty<byte>();
            var added = m.Added ?? Array.Empty<int>();
            bool onlyNew = sent.Length == 0 && added.Length > 0;
            if (!onlyNew || !SeenFromAir.TryGetValue(m.BodyId, out var map) || map.Length != size)
            {
                map = new byte[size];
                Array.Copy(sent, map, Math.Min(sent.Length, size));
                SeenFromAir[m.BodyId] = map;
            }

            foreach (int cell in added)
            {
                ExploredMap.SetBit(map, cell);
            }

            GroundVersion++;
        }

        /// <summary>#2140: the last planet-scanner report, and a counter that moves with every report.</summary>
        public void OnPlanetScan(PlanetScanResult m)
        {
            LastPlanetScan = m;
            PlanetScanVersion++;
        }

        /// <summary>A handheld or ship scan readout arrived at <paramref name="now"/>; <paramref name="fromShip"/>: while piloting (#2247).</summary>
        public void OnScanResult(ScanResult m, float now, bool fromShip)
        {
            LastScan = m;
            LastScanAt = now;
            LastScanFromShip = fromShip;
        }

        /// <summary>#3611: a giant wreck in space names its ship class in a trait — the Codex names the class from here.</summary>
        public void NoteGiantWreckClass(ScanResult m)
        {
            if (GiantWreckText.IsSpaceReadout(m.Kind, m.SubjectKey) && !string.IsNullOrEmpty(m.Subject)
                && GiantWreckText.ShipKeyFromTraits(m.TraitKeys) is { } shipClass)
            {
                GiantWreckClassByName[m.Subject] = shipClass;
            }
        }

        /// <summary>#4087: a terrain-scanner pulse at <paramref name="now"/>; null after a world change.</summary>
        public void ShowOreScan(OreScanResult? scan, float now)
        {
            LastOreScan = scan;
            LastOreScanAt = now;
        }

        /// <summary>A world change: the last terrain pulse goes.</summary>
        public void ClearOreScan() => LastOreScan = null;

        /// <summary>A world change: the markers and the live-explored cells are per body.</summary>
        public void ClearMarkers() => Markers = Array.Empty<NetMarker>();

        /// <summary>Takes the discovery ledger: the join's full snapshot replaces the old one (and this session's wreck classes,
        /// #3611 — another world's wrecks may carry the same coined names); a delta adds. Returns the lines of the lost
        /// civilizations a delta found (#3642), in order — <paramref name="text"/> is null without a localizer.</summary>
        public List<string> OnDiscoveryLog(DiscoveryLog m, GameContent? content, Func<string, string?>? text)
        {
            if (m.Full)
            {
                Discoveries.Clear(); // the join snapshot replaces whatever a previous session left
                DiscoveryWhere.Clear();
                GiantWreckClassByName.Clear();
            }

            var found = new List<string>();
            var entries = m.Entries ?? Array.Empty<string>();
            var names = m.Names ?? Array.Empty<string>();
            // Where each was found (#1843) — parallel arrays an older server leaves empty, so index-guard.
            var bodyNames = m.BodyNames ?? Array.Empty<string>();
            var systemNames = m.SystemNames ?? Array.Empty<string>();
            for (int i = 0; i < entries.Length; i++)
            {
                Discoveries[entries[i]] = i < names.Length ? names[i] ?? string.Empty : string.Empty;

                string bodyName = i < bodyNames.Length ? bodyNames[i] ?? string.Empty : string.Empty;
                string systemName = i < systemNames.Length ? systemNames[i] ?? string.Empty : string.Empty;
                if (bodyName.Length > 0 || systemName.Length > 0)
                {
                    DiscoveryWhere[entries[i]] = (bodyName, systemName);
                }

                if (!m.Full && text != null && CivilizationText.NewDiscoveryLine(entries[i], Discoveries[entries[i]], content, text) is { } line)
                {
                    found.Add(line);
                }
            }

            return found;
        }

        /// <summary>Takes the enemy ledger (#2971): the join's full snapshot replaces the old one; returns the enemies a delta
        /// met for the first time, in order.</summary>
        public List<string> OnEnemyLog(EnemyLog m)
        {
            if (m.Full)
            {
                EnemiesMet.Clear(); // the join snapshot replaces whatever a previous session left
            }

            var met = new List<string>();
            foreach (var key in m.Keys ?? Array.Empty<string>())
            {
                if (EnemiesMet.Add(key) && !m.Full)
                {
                    met.Add(key);
                }
            }

            return met;
        }

        /// <summary>Takes the world rules. #3003: a festival that begins while we are online waits for the celebration banner
        /// (capped); the first rules of a session announce nothing — VEGA greets those.</summary>
        public void OnServerRules(ServerRules m)
        {
            if (Rules != null)
            {
                foreach (string began in FestivalCard.Began(Rules.ActiveFestivals, m.ActiveFestivals))
                {
                    if (FestivalsBegan.Count < FestivalBannerQueueCap)
                    {
                        FestivalsBegan.Enqueue(began);
                    }
                }
            }

            Rules = m;
        }

        /// <summary>Takes the balance of an inventory update. True when it is a change to announce (#4236): not the session's
        /// first balance, and different from the last one; <paramref name="previous"/> is the balance before it.</summary>
        public bool ObserveCredits(int credits, out int previous)
        {
            Credits = credits;
            return _wallet.Observe(credits, out previous);
        }

        /// <summary>A new session: the next balance is the baseline again.</summary>
        public void ResetWalletBaseline() => _wallet.Reset();

        /// <summary>The mission with this id from the last mission list (active first, then available), or null.</summary>
        public NetMission? FindMission(string missionId)
        {
            if (Missions == null || string.IsNullOrEmpty(missionId))
            {
                return null;
            }

            foreach (var list in new[] { Missions.Active, Missions.Available })
            {
                if (list == null)
                {
                    continue;
                }

                foreach (var mission in list)
                {
                    if (mission != null && mission.Id == missionId)
                    {
                        return mission;
                    }
                }
            }

            return null;
        }

        /// <summary>True if THIS player has landed on the body.</summary>
        public bool HasLandedOn(string bodyId)
            => StarMap?.LandedBodyIds != null && Array.IndexOf(StarMap.LandedBodyIds, bodyId) >= 0;

        /// <summary>True if THIS player has entered the system.</summary>
        public bool KnowsSystem(string systemId)
            => StarMap?.KnownSystemIds != null && Array.IndexOf(StarMap.KnownSystemIds, systemId) >= 0;

        /// <summary>True if THIS player may read the system's name: they entered it, or a rumour named it to them (#4926). Its
        /// bodies show only once they entered it (<see cref="KnowsSystem"/>).</summary>
        public bool KnowsSystemName(string systemId)
            => KnowsSystem(systemId) || (StarMap?.NamedSystemIds != null && Array.IndexOf(StarMap.NamedSystemIds, systemId) >= 0);

        /// <summary>True if THIS player has a commissioned space station orbiting the given host body.</summary>
        public bool HasMyStation(string bodyId)
            => StarMap?.MyStationBodyIds != null && Array.IndexOf(StarMap.MyStationBodyIds, bodyId) >= 0;

        /// <summary>The name of THIS player's (first) base on the given body, or null if they have no base there.</summary>
        public string? MyBaseName(string bodyId)
        {
            if (StarMap?.MyBases == null)
            {
                return null;
            }

            foreach (var b in StarMap.MyBases)
            {
                if (b.BodyId == bodyId)
                {
                    return b.Name;
                }
            }

            return null;
        }

        /// <summary>#2996: every base THIS player founded on the given body, in the server's order.</summary>
        public List<NetMapBase> MyBasesOn(string bodyId)
        {
            var result = new List<NetMapBase>();
            foreach (var b in StarMap?.MyBases ?? Array.Empty<NetMapBase>())
            {
                if (b != null && b.BodyId == bodyId)
                {
                    result.Add(b);
                }
            }

            return result;
        }

        /// <summary>#2996: the travel screen's base badge — "Base here: Home" for one base, "3 bases here" for several, or
        /// null without one.</summary>
        public string? MyBasesLabel(string bodyId, Func<string, string> localize)
        {
            var bases = MyBasesOn(bodyId);
            if (bases.Count == 0)
            {
                return null;
            }

            if (bases.Count == 1)
            {
                return localize("ui.map.base_here") + (string.IsNullOrEmpty(bases[0].Name) ? string.Empty : ": " + bases[0].Name);
            }

            return localize("ui.map.bases_here").Replace("{n}", bases.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>#2952: the location line as the player reads it — their own names where they gave one. Cached per star
        /// map and location line.</summary>
        public string ShownLocationName(string locationName)
        {
            if (!ReferenceEquals(_shownLocMap, StarMap) || _shownLocFor != locationName)
            {
                _shownLocMap = StarMap;
                _shownLocFor = locationName;
                _shownLoc = PlaceNameDisplay.ShownLocation(StarMap, locationName, out _shownLocOriginal);
            }

            return _shownLoc ?? string.Empty;
        }

        /// <summary>#2952: the generated location line when <see cref="ShownLocationName"/> differs from it, else empty.</summary>
        public string ShownLocationOriginal(string locationName)
        {
            _ = ShownLocationName(locationName);
            return _shownLocOriginal ?? string.Empty;
        }

        /// <summary>#2952: the body with this id on the last star map, or null.</summary>
        public NetBody? FindMapBody(string bodyId)
        {
            if (StarMap?.Systems == null || string.IsNullOrEmpty(bodyId))
            {
                return null;
            }

            foreach (var system in StarMap.Systems)
            {
                foreach (var body in system.Bodies ?? Array.Empty<NetBody>())
                {
                    if (body.Id == bodyId)
                    {
                        return body;
                    }
                }
            }

            return null;
        }

        /// <summary>Rebuilds <see cref="WikiStateJson"/> for the wiki's discovery-gated Systems &amp; Worlds chapters: only
        /// systems the player has entered and bodies they have landed on are included.</summary>
        public void RebuildWikiState(string languageCode)
        {
            var sb = new System.Text.StringBuilder(512);
            sb.Append("{\"lang\":\"").Append(languageCode).Append("\",\"systems\":[");
            var systems = StarMap?.Systems ?? Array.Empty<NetStarSystem>();
            var knownSys = new HashSet<string>(StarMap?.KnownSystemIds ?? Array.Empty<string>());
            var landed = new HashSet<string>(StarMap?.LandedBodyIds ?? Array.Empty<string>());

            bool firstSys = true;
            var worlds = new System.Text.StringBuilder(512);
            bool firstWorld = true;
            foreach (var sys in systems)
            {
                if (sys == null || !knownSys.Contains(sys.Id))
                {
                    continue;
                }

                if (!firstSys)
                {
                    sb.Append(',');
                }

                firstSys = false;
                sb.Append("{\"id\":\"").Append(JsonEscape(sys.Id)).Append("\",\"name\":\"").Append(JsonEscape(sys.Name)).Append("\"}");

                foreach (var body in sys.Bodies ?? Array.Empty<NetBody>())
                {
                    if (body == null || !landed.Contains(body.Id))
                    {
                        continue;
                    }

                    if (!firstWorld)
                    {
                        worlds.Append(',');
                    }

                    firstWorld = false;
                    worlds.Append("{\"id\":\"").Append(JsonEscape(body.Id))
                          .Append("\",\"name\":\"").Append(JsonEscape(body.Name))
                          .Append("\",\"type\":\"").Append(JsonEscape(body.PlanetType ?? string.Empty))
                          .Append("\",\"systemId\":\"").Append(JsonEscape(sys.Id))
                          .Append("\",\"systemName\":\"").Append(JsonEscape(sys.Name)).Append("\"}");
                }
            }

            sb.Append("],\"worlds\":[").Append(worlds).Append("]}");
            WikiStateJson = sb.ToString();
        }

        private static string JsonEscape(string? s)
        {
            if (s == null || s.Length == 0)
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(s.Length + 4);
            foreach (char c in s)
            {
                if (c == '"' || c == '\\')
                {
                    sb.Append('\\').Append(c);
                }
                else if (c == '\n')
                {
                    sb.Append("\\n");
                }
                else if (c >= ' ')
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }
    }
}
