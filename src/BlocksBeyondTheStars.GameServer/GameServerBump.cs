// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Feedback;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>One compact sample of a player's recent state, kept in a short rolling history so a
/// <c>/bump</c> snapshot can show "the situation just before" alongside the situation now.</summary>
public sealed class BumpSample
{
    public double T { get; set; } // server uptime seconds at this sample
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Health { get; set; }
    public float Oxygen { get; set; }
    public float Energy { get; set; }
    public float Hunger { get; set; }
    public bool Aboard { get; set; }
}

/// <summary>
/// The <c>/bump</c> debug command: a player types <c>/bump &lt;description&gt;</c> in chat (works without
/// a comm radio) and the server writes a detailed JSON snapshot of their situation — player state,
/// environment, surrounding blocks, nearby entities (fauna, NPCs, players, doors, containers and, since #2555,
/// the planet machines and bandits with what they are doing), the training progress (active story-pack steps,
/// tutorial and VEGA hint milestones) and a short rolling history (the situation before) — to
/// <c>&lt;world&gt;/bumps/</c> so a developer can reproduce and fix the reported bug.
/// </summary>
public sealed partial class GameServer
{
    private double _uptime;
    private int _bumpCount;

    /// <summary>How far around the reporter the snapshot lists planet machines and bandits (#2555; 64 since #3207).</summary>
    private const float BumpMachineRange = 64f;

    /// <summary>The prefix of VEGA's once-hint milestones (<c>vega:hint:&lt;id&gt;</c>, <c>#2</c>…, <c>#done</c>).</summary>
    private const string VegaHintPrefix = "vega:hint:";

    /// <summary>Number of bump snapshots written this session (test hook).</summary>
    public int BumpsWritten => _bumpCount;

    private void SampleHistories(double dt)
    {
        _uptime += dt;
        foreach (var s in _sessions.Values)
        {
            if (!s.Joined)
            {
                continue;
            }

            s.SinceHistorySample += dt;
            if (s.SinceHistorySample >= 1.0)
            {
                s.SinceHistorySample = 0;
                var p = s.State;
                s.History.Add(new BumpSample
                {
                    T = Math.Round(_uptime, 1),
                    X = p.Position.X,
                    Y = p.Position.Y,
                    Z = p.Position.Z,
                    Health = p.Health,
                    Oxygen = p.Oxygen,
                    Energy = p.SuitEnergy,
                    Hunger = p.Hunger,
                    Aboard = p.AboardShip,
                });

                while (s.History.Count > 30)
                {
                    s.History.RemoveAt(0); // keep the last ~30 s
                }
            }
        }
    }

    /// <summary>The <c>/bump</c> bug report variant that carries an in-game screenshot (JPG bytes). Oversized
    /// images are dropped (anti-abuse) so a snapshot is still written, just without the picture.</summary>
    private void HandleBumpReport(PlayerSession session, BumpReport report)
    {
        // Rate-limit like chat so a snapshot (and its screenshot) can't be spammed per packet — the same slot clock (#3187).
        if (!TakeChatSlot(session))
        {
            return;
        }

        const int MaxImageBytes = 2 * 1024 * 1024; // 2 MB cap
        var image = report.Image;
        if (image != null && image.Length > MaxImageBytes)
        {
            _log.Info($"Bump screenshot from {session.State.Name} dropped ({image.Length} bytes > {MaxImageBytes}).");
            image = null;
        }

        string description = SanitizeBumpDescription(report.Description);
        HandleBump(session, description, image, report.ClientVersion, report.ReplyKey);
        FileFeedbackReport(session, description, report.FeedbackTitle); // #3508: the world's admins see the title field only
    }

    /// <summary>The other players a bump snapshot lists under <c>nearby.players</c>: within the radius, never an observer
    /// (#3504) — the snapshot can be forwarded to the report inbox, and an invisible admin is in nobody's report. In the same
    /// world only (#4897): positions are world-local, and every ship interior uses the same ones.</summary>
    private IEnumerable<PlayerSession> BumpNearbyPlayers(PlayerSession session, double r2)
        => _sessions.Values.Where(o => o.Joined && !o.Spectating && !HiddenFrom(session, o) && o.ConnectionId != session.ConnectionId
                                       && o.CurrentLocationId == session.CurrentLocationId
                                       && WrapDistSq(session.State.Position, o.State.Position) < r2);

    /// <summary>Test seam (#3504): the names a bump snapshot of this player would list as nearby players.</summary>
    internal IReadOnlyList<string> BumpNearbyPlayerNamesForTest(PlayerSession session)
        => BumpNearbyPlayers(session, 24.0 * 24.0).Select(o => o.State.Name ?? string.Empty).ToList();

    /// <summary>Whether a bump came from the feedback form (F1/F2, the Test Pilot), which marks its text with a prefix — not
    /// from a <c>/bump</c> typed into the chat.</summary>
    private static bool IsFormReport(string description) => description.StartsWith("[feedback] ", StringComparison.Ordinal);

    /// <summary>Bounds + cleans a client-supplied bump description before it is written to the log and a
    /// JSON snapshot: cap the length (a runaway paste can't bloat the file) and strip control characters
    /// including CR/LF, which would otherwise forge extra log lines (audit 2026-07-05).</summary>
    private static string SanitizeBumpDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return string.Empty;
        }

        // Above the F1 dialog's 4800-character description plus its "[feedback] " + title + " — " prefix, so a
        // full-length player report reaches the snapshot and the inbox twin uncut (the inbox itself caps at 5000).
        const int MaxDescriptionLength = 5100;
        string trimmed = description.Length > MaxDescriptionLength ? description.Substring(0, MaxDescriptionLength) : description;
        var sb = new System.Text.StringBuilder(trimmed.Length);
        foreach (char c in trimmed)
        {
            // Keep normal printable text + spaces; drop control chars (CR/LF/tab/ANSI/NUL).
            sb.Append(char.IsControl(c) ? ' ' : c);
        }

        return sb.ToString().Trim();
    }

    private void HandleBump(PlayerSession session, string description, byte[]? image = null, string clientVersion = "", string replyKey = "")
    {
        // Everything below reads through the ACTIVE world cursor — _world, _meta, _creatures, _npcs,
        // _generator. A bump can arrive while that cursor points at somebody else's planet (the tick loop
        // moves it per occupied world), and then the whole snapshot describes the wrong place: biome,
        // weather, gravity, the surrounding blocks, the "nearby" lists. Reports from a 2026-08-08 playtest
        // showed exactly that — every snapshot from one player carried location sys1-p6 while his own
        // currentLocation was sys1-p1. Point the cursor at the REPORTER's world for the capture and put it
        // back afterwards, so a report always describes where its author actually stood.
        string? restoreLocation = _worlds.Active?.LocationId;
        if (!string.IsNullOrEmpty(session.CurrentLocationId))
        {
            SetActiveWorld(session.CurrentLocationId);
        }

        try
        {
            CaptureBump(session, description, image, clientVersion, replyKey);
        }
        finally
        {
            if (!string.IsNullOrEmpty(restoreLocation))
            {
                SetActiveWorld(restoreLocation);
            }
        }
    }

    /// <summary>What a report says about a flight over a planet (#4790), the reporter's world being the active one: the ship's
    /// position is the player's. Null when the reporter neither flies there nor is on the way.</summary>
    private object? BumpFlightSnapshot(PlayerSession session)
    {
        var f = session.Flight;
        if (f.Phase == AirFlightPhase.None)
        {
            return null;
        }

        return new
        {
            phase = f.Phase.ToString(),
            airborne = f.Airborne,
            heightOverGround = f.Airborne ? HeightOverLand(session.State.Position) : (float?)null,
            speed = f.Speed,
            yaw = f.Yaw,
            ceiling = f.Ceiling,
            secondsInAir = f.Airborne ? Math.Round(_uptime - f.AirborneSince, 1) : 0,
            entry = f.Phase != AirFlightPhase.Entering ? null : new
            {
                body = f.EntryBodyId,
                x = f.EntryX,
                z = f.EntryZ,
                seconds = Math.Round(_uptime - f.EntryStartedAt, 1),
                coverClosed = f.CoverClosed,
                waitsFor = f.EntryReasonSent,
                stepsDone = _worldLoadSystem.Find(f.EntryBodyId)?.StepsDone,
                stepsTotal = _worldLoadSystem.Find(f.EntryBodyId)?.StepsTotal,
            },
            heldSpot = f.HeldSpot is null ? 0 : Math.Round(f.HeldSpotUntil - _uptime, 1), // seconds left
            reservedPad = f.ReservedPadIndex,
            reservedBasePad = f.ReservedBasePad is { } pad ? new { x = pad.X, y = pad.Y, z = pad.Z } : null,
            reservationSecondsLeft = _uptime < f.ReservedUntil ? Math.Round(f.ReservedUntil - _uptime, 1) : 0,
        };
    }

    private void CaptureBump(PlayerSession session, string description, byte[]? image, string clientVersion, string replyKey)
    {
        var p = session.State;
        // #1567: name the REPORTER's body, not the world cursor — after an in-flight hyperjump the arrival body
        // is not resident yet, SetActiveWorld above silently keeps the previous planet, and the old lookup then
        // labelled the report (and its environment) with the system the player had just left.
        var (systemName, planetName) = LocationNamesFor(p.CurrentLocationId);
        bool worldResident = string.IsNullOrEmpty(p.CurrentLocationId) || _worlds.IsLoaded(p.CurrentLocationId);
        float r2 = 24f * 24f;
        bool inSpace = InSpace(p.PlayerId);

        // Player inventory + suit ration dispenser + the worn gear (#2110), so a report is self-contained.
        var inventory = ItemList(p.Inventory);
        var rations = ItemList(p.RationStore);
        var equipment = ItemList(p.Equipment);

        // Planet surroundings + nearby entities are only meaningful on a surface/interior. While flying in
        // space the on-foot Position is stale, so we capture the space instance (ship flight pos + entities)
        // instead and leave the planet scans empty.
        var blocks = new List<object>();
        List<object> census = new();
        object? space = null;
        object creatures = new List<object>();
        object npcs = new List<object>();
        object others = new List<object>();
        object containers = new List<object>();
        object doors = new List<object>(); // #1773: a door is an entity, never a voxel — without this a doorway reads as a hole
        object machines = new List<object>(); // #2555: Guardian robots, scan-drones and bandits — a "Guardian" report was unresolvable

        if (inSpace && _playerInstance.TryGetValue(p.PlayerId, out var instanceId)
            && _spaceInstances.TryGetValue(instanceId, out var instance))
        {
            var pose = instance.PlayerPoses.TryGetValue(p.PlayerId, out var pp)
                ? pp
                : new SpacePlayerPose(instance.ShipPosition, p.Yaw, p.InEva);
            var sp = pose.Pos;
            // #2710: the other pilots of the instance live in the pose table, not in Entities — two friends who could not
            // find each other left a report that never said where the partner was. A spacewalker's ship floats on its own
            // (parkedShip), and a pilot walking inside the parked ship is listed at the hull (parked).
            var pilots = OtherPlayersInSpace(p.PlayerId, instance)
                .Select(o => new
                {
                    id = o.PlayerId,
                    name = o.Name,
                    x = o.X,
                    y = o.Y,
                    z = o.Z,
                    dist = (float)Math.Sqrt(new Vector3f(o.X, o.Y, o.Z).DistanceSquared(sp)),
                    eva = o.Eva,
                    parked = o.Parked,
                    parkedShip = o.HasShipPose ? new { x = o.ShipX, y = o.ShipY, z = o.ShipZ, yaw = o.ShipYaw }
                        : o.Parked ? new { x = o.X, y = o.Y, z = o.Z, yaw = o.Yaw }
                        : null,
                })
                .OrderBy(o => o.dist)
                .ToList();
            var ownShip = pose.Eva && instance.ShipPoses.TryGetValue(p.PlayerId, out var own)
                ? new { x = own.Pos.X, y = own.Pos.Y, z = own.Pos.Z, yaw = own.Yaw }
                : null;
            space = new
            {
                instanceId = instance.Id,
                kind = instance.Kind,
                shipX = sp.X,
                shipY = sp.Y,
                shipZ = sp.Z,
                yaw = pose.Yaw,
                eva = pose.Eva,
                floatingShip = ownShip, // #2710: on a spacewalk the pose above is the suit — this is where the own ship floats
                pilots,
                // #2737: friends flying near the system's OTHER bodies (other flight instances), converted into this frame
                systemPilots = SystemPilotsElsewhere(p.PlayerId, instance)
                    .Select(o => new
                    {
                        id = o.PlayerId,
                        name = o.Name,
                        near = o.AnchorBodyId,
                        x = o.X,
                        y = o.Y,
                        z = o.Z,
                        dist = (float)Math.Sqrt(new Vector3f(o.X, o.Y, o.Z).DistanceSquared(sp)),
                    })
                    .OrderBy(o => o.dist)
                    .ToList(),
                traders = BumpTraders(instance, sp),
                entities = instance.Entities
                    .OrderBy(e => e.Position.DistanceSquared(sp))
                    .Take(40)
                    .Select(e => new
                    {
                        e.Id,
                        kind = e.Kind.ToString(),
                        e.Name,
                        e.Hostile,
                        species = e.SpeciesId,
                        e.Hull,
                        e.HullMax,
                        dist = (float)Math.Sqrt(e.Position.DistanceSquared(sp)),
                        x = e.Position.X,
                        y = e.Position.Y,
                        z = e.Position.Z,
                    }).ToList(),
            };
        }
        else
        {
            int px = (int)Math.Floor(p.Position.X), py = (int)Math.Floor(p.Position.Y), pz = (int)Math.Floor(p.Position.Z);
            blocks = BumpSurroundings(px, py, pz);
            census = BumpCensus(px, py, pz);

            // #2753: with the drawn size, the footprint radius the spacing keeps and the sleep state — "animals inside each
            // other" can be checked from the snapshot (who overlaps by how much, and whether a sleeper is involved).
            creatures = _creatures.Where(c => WrapDistSq(p.Position, c.Position) < r2)
                .Select(c => new
                {
                    c.Id,
                    kind = c.Kind.ToString(),
                    species = c.SpeciesId,
                    c.Hostile,
                    x = c.Position.X,
                    y = c.Position.Y,
                    z = c.Position.Z,
                    size = _speciesById.TryGetValue(c.SpeciesId, out var csp) ? csp.Size * c.SizeScale : 0f,
                    footprint = CreatureFootprintRadius(c),
                    asleep = csp is not null && CreatureAsleep(c, csp),
                }).ToList();
            npcs = _npcs.Where(npc => WrapDistSq(p.Position, npc.Pos) < r2)
                .Select(npc => new { npc.Id, npc.Role, npc.Theme, x = npc.Pos.X, y = npc.Pos.Y, z = npc.Pos.Z }).ToList();
            others = BumpNearbyPlayers(session, r2)
                .Select(o => new { o.State.Name, x = o.State.Position.X, y = o.State.Position.Y, z = o.State.Position.Z }).ToList();
            doors = _doors.Where(d => WrapDistSq(p.Position, d.Pos) < r2)
                .Select(d => new { d.Id, d.Kind, d.PlayerBuilt, d.Open, x = d.Pos.X, y = d.Pos.Y, z = d.Pos.Z }).ToList();
            containers = _containers.Where(c => Dist2(p.Position, c.Position) < r2)
                .Select(c => new { c.Id, c.Kind, items = c.Items.Count, c.Position.X, c.Position.Y, c.Position.Z }).ToList();

            // #2555: the planet machines and bandits around (wider than the 24-block lists — a walking robot hunts from
            // 28 blocks, a drone fires from 16 at hover height): kind, hostile, where, what it is doing, water on its feet.
            machines = _planetEnemies.Concat(_bandits).Where(e => WrapDistSq(p.Position, e.Position) < BumpMachineRange * BumpMachineRange)
                .Select(e => new
                {
                    e.Id,
                    kind = e.Kind.ToString(),
                    e.Hostile,
                    x = e.Position.X,
                    y = e.Position.Y,
                    z = e.Position.Z,
                    e.Hull,
                    motion = MachineMotionWord(e),
                    water = MachineWaterWord(e),
                    banditPhase = e.IsBandit ? e.BanditPhase.ToString() : null,
                }).ToList();
        }

        // #2555: where the player stands in the basic training and which tips VEGA already gave — the active story-pack
        // steps (key "<pack>:<step>" → events counted) and the tutorial's and VEGA's hint milestones, names only.
        string tutorialPrefix = StoryPackKeys.Prefix(OfficialTutorialPackId);
        var tutorial = new
        {
            activeSteps = p.StepProgress.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new { step = kv.Key, count = kv.Value }).ToList(),
            milestones = p.Milestones
                .Where(m => m.StartsWith(tutorialPrefix, StringComparison.Ordinal) || m.StartsWith(VegaHintPrefix, StringComparison.Ordinal))
                .OrderBy(m => m, StringComparer.Ordinal).ToList(),
        };

        try
        {
            // Dev (running inside the repo) → <repoRoot>/bugreports/server/; installed → <world>/bumps as before.
            string dir = BugReportPaths.Resolve(Path.Combine(_repo.WorldDirectory, "bumps"));
            Directory.CreateDirectory(dir);
            _bumpCount++;

            // The dev folder is shared across worlds + sessions and _bumpCount resets each launch, so tag the
            // stem with world + UTC timestamp to keep files unique.
            string stem = $"bump_{SanitizeFileStem(_meta.WorldName)}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{_bumpCount:D3}";
            bool hasImage = image != null && image.Length > 0;
            string? imageName = hasImage ? stem + ".jpg" : null;

            var snapshot = new
            {
                timestampUtc = DateTime.UtcNow.ToString("o"),
                uptime = Math.Round(_uptime, 1),
                description,
                screenshot = imageName, // null when the client could not capture one
                world = _meta.WorldName,
                // locationId is the body this whole snapshot describes — the reporter's own, and the same
                // value as player.currentLocation. worldResident=false means the body has not been loaded yet
                // (in flight after a hyperjump): environment/surroundings below then describe nothing (#1567).
                // defaultJoinBody is the save's start body (was misleadingly called activeLocationId).
                location = new
                {
                    system = systemName,
                    planet = planetName,
                    locationId = p.CurrentLocationId,
                    worldResident,
                    defaultJoinBody = _meta.ActiveLocationId,
                    // planetType is the save's START type (kept for older inbox tooling); bodyPlanetType is the type of
                    // the body the reporter is on — a report from "varied" was really from "gamer_hills" (#2276).
                    planetType = _meta.DefaultPlanetType,
                    bodyPlanetType = worldResident
                        ? _worlds.Active.PlanetType
                        : ResolveLocationBody(p.CurrentLocationId)?.PlanetType ?? string.Empty,
                },
                player = new
                {
                    p.PlayerId,
                    p.Name,
                    x = p.Position.X,
                    y = p.Position.Y,
                    z = p.Position.Z,
                    p.Yaw,
                    p.Pitch,
                    p.Health,
                    p.Oxygen,
                    energy = p.SuitEnergy,
                    p.Hunger,
                    aboardShip = p.AboardShip,
                    station = CurrentStationName(p.PlayerId),
                    currentLocation = p.CurrentLocationId,
                    inEva = p.InEva,
                    aboveAtmosphere = p.AboveAtmosphere,
                    inSpace,
                    flight = BumpFlightSnapshot(session), // #4790: diving into or flying over a planet; null otherwise
                    role = p.Role.ToString(),
                    p.GodMode,
                    p.Fly,
                    p.Stealthed,
                    selectedHotbarSlot = p.SelectedHotbarSlot,
                    inventory,
                    rations,
                    equipment, // #2110: the worn gear by slot
                    otherSide = BumpOtherSideSnapshot(session), // #4024: over there or not, how, and the entry gate
                },
                tutorial, // #2555: active training steps + tutorial / VEGA hint milestones
                rules = BumpRulesSnapshot(), // the game mode and which enemies the world allows
                missions = BumpMissionsSnapshot(p), // the held missions: id, status, progress
                story = BumpStorySnapshot(session), // #3386: the world story, the finale, the player's track + cutscene ledger
                spaceHostility = BumpSpaceHostilitySnapshot(p.CurrentLocationId), // #3413: may ambient hostiles fly here, and why
                rails = worldResident && !inSpace ? BumpRailSnapshot(session) : null, // #3447: lines, trains, trips, the nearest base's stops and guests
                environment = worldResident ? BuildEnvironment(p.Position) : null, // the player's local biome weather; null while the body is not loaded (#1567)
                ship = new { _ship.ShipType, _ship.Hull, hullMax = _shipHullMax, _ship.Shield, shieldMax = _shipShieldMax, modules = _ship.Modules },
                surroundings = blocks,
                surroundingsCensus = census, // wider block-type histogram (terrain + voxel flora); empty in space
                nearby = new { creatures, npcs, players = others, containers, doors, machines },
                space, // ship flight position + nearby space entities when flying; null on a surface/interior
                historyBefore = session.History,
            };

            string file = Path.Combine(dir, stem + ".json");
            File.WriteAllText(file, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
            if (hasImage)
            {
                File.WriteAllBytes(Path.Combine(dir, imageName!), image!);
            }

            _log.Info($"Bump #{_bumpCount} captured for {p.Name}: \"{description}\"{(hasImage ? " (+screenshot)" : string.Empty)} -> {file}");
            if (!IsFormReport(description)) // #4850: the form thanks its reporter itself; a second line would cover that
            {
                Send(session, new ServerMessage
                {
                    Text = Localize(session.Locale, "srv.misc.report_saved").Replace("{number}", _bumpCount.ToString()),
                });
            }

            // Forward the snapshot to the report inbox when a crash-upload sink is configured: singleplayer
            // gets the key from the bundled launcher, fleet worlds from the WorldHost. The image rides along
            // as base64 so it shows in the ReportHost admin detail view — the client's F1 client-direct path
            // (#380) is best-effort and may not run for older/native builds, so this is the only reliable way
            // the picture reaches the inbox. The local file above stays the source of truth; this send is one
            // best-effort attempt with no retry queue.
            ForwardBumpSnapshot(description, p.PlayerId, p.Name, snapshot, hasImage ? image : null, imageName, clientVersion, replyKey);
        }
        catch (Exception e)
        {
            _log.Info($"Bump capture failed: {e.Message}");
            Send(session, new ServerMessage
            {
                Text = Localize(session.Locale, "srv.misc.bump_failed").Replace("{error}", e.Message),
            });
        }
    }

    /// <summary>Wraps a bump snapshot in the report inbox's wire shape (the same contract as
    /// <see cref="BlocksBeyondTheStars.Persistence.CrashReportWriter"/> uses for crashes — title/description
    /// up front, the snapshot verbatim in <c>reportJson</c>) and posts it through <see cref="CrashUploader"/>
    /// on a background task. When an <paramref name="image"/> is present it travels as a top-level
    /// <c>screenshot</c> node (base64 JPG), which the ReportHost decodes and stores like any F1 screenshot so
    /// it shows in the admin detail view. No-op when no sink is configured; never throws into the tick.
    /// The report's <c>gameVersion</c> is the reporter's client build (<paramref name="clientVersion"/>) when
    /// the client sent one — so the inbox shows the player's build, not the server's — and falls back to the
    /// server version for older clients / the text-only <c>/bump</c>. The reporter's <paramref name="replyKey"/>
    /// (#1359) is passed through when it is well-formed — the forwarded row then shares the direct upload's
    /// thread credential, so the inbox pairs the two rows and answers on either one reach the player; it is
    /// never derived here, because the only id the server holds is the public player name.</summary>
    private void ForwardBumpSnapshot(string description, string playerId, string playerName, object snapshot, byte[]? image, string? imageName, string clientVersion = "", string replyKey = "")
    {
        var sink = CrashUploader;
        if (sink is null || !sink.IsConfigured)
        {
            return;
        }

        string reportVersion = string.IsNullOrWhiteSpace(clientVersion) ? ServerVersionString : clientVersion;

        try
        {
            var wire = new
            {
                title = TruncateWire($"Bump [{_meta.WorldName}]: {(string.IsNullOrEmpty(description) ? playerName : description)}", 110),
                description = string.IsNullOrEmpty(description) ? "(no description)" : description,
                email = string.Empty,
                gameVersion = reportVersion,
                buildNumber = string.Empty,
                playerId = playerId ?? string.Empty,
                playerName = playerName ?? string.Empty,
                sessionId = string.Empty,
                platform = "server",
                clientTimestamp = DateTime.UtcNow.ToString("o"),
                replyKey = FeedbackReplyKey.IsWellFormed(replyKey) ? replyKey : string.Empty,
                // The screenshot (when the client sent one) as base64, matching the F1 wire contract the
                // ReportHost already decodes (ReportIngest.ExtractScreenshot reads screenshot.base64 +
                // mimeType). Null when there is no image → the ingest simply skips it. Oversized shots were
                // already dropped upstream (2 MB cap in HandleBumpReport); the ReportHost drops anything past
                // its own base64 cap, keeping the report either way.
                screenshot = image is { Length: > 0 }
                    ? new { fileName = imageName ?? "bump.jpg", mimeType = "image/jpeg", base64 = Convert.ToBase64String(image) }
                    : null,
                // No "kind" here on purpose: the ReportHost triages any reportJson.kind as category
                // "crash"; a bump is player feedback context, so it stays category "feedback" with
                // source "server" and the reportType marker for filtering.
                reportJson = new
                {
                    schemaVersion = 1,
                    reportType = "bump",
                    source = "server",
                    world = _meta.WorldName,
                    serverVersion = ServerVersionString,
                    snapshot,
                },
            };

            string json = JsonSerializer.Serialize(wire);
            _ = Task.Run(() =>
            {
                try
                {
                    sink.Send(json);
                }
                catch
                {
                    // one best-effort attempt; the local bump file remains the source of truth
                }
            });
        }
        catch
        {
            // forwarding must never break the local bump write or the tick
        }
    }

    /// <summary>The detailed non-air cells in a tight box around the reporter. #3101: a cell in a non-cube form carries the
    /// form, its yaw and its up-face — "teleported while walking along a wall" could not say which fence or panel the player
    /// was pressed against, because the snapshot listed block keys only.</summary>
    private List<object> BumpSurroundings(int px, int py, int pz)
    {
        var blocks = new List<object>();
        for (int dx = -4; dx <= 4; dx++)
            for (int dy = -2; dy <= 4; dy++)
                for (int dz = -4; dz <= 4; dz++)
                {
                    var cell = new Vector3i(px + dx, py + dy, pz + dz);
                    var id = _world.GetBlock(cell);
                    if (id.IsAir)
                    {
                        continue;
                    }

                    string key = _content.BlockById(id)?.Key ?? id.Value.ToString();
                    int descriptor = _world.GetShape(cell);
                    blocks.Add(Shared.World.ShapeCode.IsCube(descriptor)
                        ? new { x = cell.X, y = cell.Y, z = cell.Z, block = key }
                        : new
                        {
                            x = cell.X,
                            y = cell.Y,
                            z = cell.Z,
                            block = key,
                            shape = BumpShapeName(descriptor),
                            yaw = Shared.World.ShapeCode.OrientationOf(descriptor),
                            up = Shared.World.ShapeCode.UpFaceOf(descriptor),
                        });
                }

        return blocks;
    }

    /// <summary>A wider, compact census (block type → count) so terrain + voxel flora composition (trees/leaves/planted crops)
    /// is captured without listing every cell. NB: small client-side billboard undergrowth is procedural and not server voxel
    /// data, so it can't appear here. #3101: shaped cells count apart, as <c>key#Form</c> (<c>stone#Fence</c>).</summary>
    private List<object> BumpCensus(int px, int py, int pz)
    {
        var tally = new Dictionary<string, int>();
        for (int dx = -12; dx <= 12; dx++)
            for (int dz = -12; dz <= 12; dz++)
                for (int dy = -4; dy <= 8; dy++)
                {
                    var cell = new Vector3i(px + dx, py + dy, pz + dz);
                    var id = _world.GetBlock(cell);
                    if (id.IsAir)
                    {
                        continue;
                    }

                    string key = _content.BlockById(id)?.Key ?? id.Value.ToString();
                    int descriptor = _world.GetShape(cell);
                    if (!Shared.World.ShapeCode.IsCube(descriptor))
                    {
                        key += "#" + BumpShapeName(descriptor);
                    }

                    tally[key] = tally.TryGetValue(key, out var n) ? n + 1 : 1;
                }

        return tally.OrderByDescending(kv => kv.Value)
            .Select(kv => (object)new { block = kv.Key, count = kv.Value }).ToList();
    }

    /// <summary>#3101: a readable name for a cell's form — the built-in's name (<c>Fence</c>, <c>Panel</c>) or
    /// <c>custom:&lt;index&gt;</c> for a player-designed one.</summary>
    private static string BumpShapeName(int descriptor)
    {
        int shape = Shared.World.ShapeCode.ShapeOf(descriptor);
        return Shared.World.ShapeCode.IsBuiltIn(shape) ? ((Shared.World.BlockShape)shape).ToString() : "custom:" + shape;
    }

    private static string TruncateWire(string value, int max)
        => value.Length <= max ? value : value.Substring(0, max);

    /// <summary>Flattens an inventory's non-empty slots into a serialisable list (slot index + item + count).</summary>
    private static List<object> ItemList(BlocksBeyondTheStars.Shared.State.Inventory inv)
    {
        var list = new List<object>();
        var slots = inv.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } s)
            {
                list.Add(new { slot = i, item = s.Item, count = s.Count });
            }
        }

        return list;
    }

    private static string SanitizeFileStem(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "world";
        }

        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        return name;
    }

    private float Dist2(Vector3f a, Vector3i b) => (float)WrapDistSq(a, b); // longitude-wrap aware
}
