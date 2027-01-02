// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="AquarisSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019). Implemented in
/// <c>GameServerAquaris.cs</c>.</summary>
internal interface IAquarisHost : IServerHost
{
    /// <summary>Who is awake in this save — part of the saved world.</summary>
    List<AquarisRecord> AquarisAwake { get; }

    /// <summary>The bodies with the Grand Technicians' ruins (one in a galaxy; none in a world older than them).</summary>
    IReadOnlyList<string> AquarisHomes { get; }

    /// <summary>The NPCs of the active world.</summary>
    List<GameServer.ServerNpc> Npcs { get; }

    /// <summary>The figure of a record (not yet in the world's list).</summary>
    GameServer.ServerNpc NewTechnician(AquarisRecord record);

    void BroadcastNpcs();

    IEnumerable<PlayerSession> JoinedInActiveWorld();

    bool InAnyBaseZone(Vector3i cell);

    bool IsTechnicianEye(Vector3i cell);

    /// <summary>What a cell of the active world is to the figure; reads loaded chunks only.</summary>
    AquarisCell AquarisCellAt(Vector3i cell);

    /// <summary>Takes the eye's block away: the sea closes the hole where it touches it, else air stays.</summary>
    void OpenEye(Vector3i eye);

    /// <summary>Fills the red fluid of the big dwellings on the active world up again; how many cells it put down.</summary>
    int RefillTechnicianTanks();

    string BodyDisplayName(string bodyId);

    string Localize(string localeCode, string key);

    string UtcNowIso();

    /// <summary>Runs <paramref name="change"/> and saves the world's metadata and the player in one transaction.</summary>
    void SaveAquaris(PlayerSession? player, Action? change = null);

    void SavePlayer(PlayerSession player);

    void SendVegaLine(PlayerSession session, string lineKey, byte kind);

    /// <summary>Whether VEGA keeps her hints for later (muted, or held by the basic training).</summary>
    bool HintsHeld(PlayerSession session);

    void RaisePingAt(PlayerSession session, Vector3f at);

    void SendPlanetPois(PlayerSession session);

    /// <summary>Whether a settler's rumour led the player to the ruins (#4926).</summary>
    bool ToldTheWay(PlayerSession session);

    void CheatLog(PlayerState admin, string message);
}

/// <summary>What became of a Language Memory somebody held out (<see cref="AquarisSystem.GiveMemory"/>).</summary>
internal enum AquarisMemoryResult
{
    /// <summary>One was taken, and it speaks now.</summary>
    Given,

    /// <summary>Nobody is awake on this world.</summary>
    NotAwake,

    /// <summary>The player stands too far away.</summary>
    TooFar,

    /// <summary>It speaks already — nothing was taken.</summary>
    SpeaksAlready,

    /// <summary>The player carries none.</summary>
    NoMemory,
}

/// <summary>
/// The Aquaris (#4924, Justus' idea; canon C and C1 in docs/developer/LORE_STRUCTURE.md, the how-it-works in
/// docs/developer/CIVILIZATIONS.md): one of the small Grand Technicians that sleep in the sunken ruins can be woken. A player
/// pours <see cref="FluidToWake"/> red fluid on a single eye of the home world with one press of Use; only the eye's cell
/// changes, the cue <see cref="WakeSound"/> plays at it, and a small figure floats in the nearest free spot
/// (<see cref="AquarisSpots"/>). Every refusal is a friendly line and takes nothing. One is awake per save, for all players.
/// <list type="bullet">
/// <item><b>The figure</b> is an NPC of the look <see cref="Look"/>, never saved itself: once a second the system puts it back
/// from its <see cref="AquarisRecord"/> when it is missing, and moves it to a free spot when somebody walled it in. It hums
/// until it gets a Language Memory (<see cref="GiveMemory"/>); then it speaks, with everybody — each player has a talk of their
/// own in which it says what it is called, and after that it sells its plans (GameServerAquarisTalk.cs).</item>
/// <item><b>Round it</b> people breathe (<see cref="BreathesNear"/>) and nothing hunts them (<see cref="Shelters"/>); nobody
/// founds a base on top of it (<see cref="LivesNear"/>).</item>
/// <item><b>VEGA</b> says what an eye looks like, which ones are too big, and — with enough fluid in the bag — what to
/// press.</item>
/// </list>
/// <para>A world without these ruins and without somebody awake costs one comparison a tick. Before it told a player its name
/// (<see cref="TellName"/>) nothing that player reads has the word "Aquaris" or the name; the texts say Grand Technician. Built once in <c>GameServer.ConstructSystems</c> (ADR 0019); ticked
/// per occupied world.</para>
/// </summary>
internal sealed partial class AquarisSystem
{
    /// <summary>The look and the character id of the woken one — what its dialogs bind to and the client draws it by.</summary>
    internal const string Look = "aquaris";

    /// <summary>Its name for a player it has not told its own: what people call them.</summary>
    internal const string UnnamedKey = "civ.grosstechniker.beings";

    /// <summary>Its own name, once it told the player.</summary>
    internal const string NameKey = "npc.aquaris.name";

    internal const string EyeBlock = "gt_eye";

    internal const string FluidItem = "gt_fluid";

    /// <summary>The item that gives it a language.</summary>
    internal const string MemoryItem = "language_memory";

    /// <summary>The cue of the waking: played at the middle of the eye's cell, before anything else of it is sent. The client
    /// starts its waking scene on it.</summary>
    internal const string WakeSound = "aquaris_wake";

    /// <summary>Red fluid one waking takes.</summary>
    internal const int FluidToWake = 6;

    /// <summary>How far its air and its peace reach (blocks).</summary>
    internal const float CareRange = 8f;

    /// <summary>No base core closer to it than this (blocks).</summary>
    internal const float BaseDistance = 16f;

    /// <summary>Who counts as having seen the waking (and hears about it speaking).</summary>
    internal const float WitnessRange = 24f;

    /// <summary>This close a player has met it.</summary>
    internal const float MeetRange = 12f;

    /// <summary>How far VEGA looks for an eye round the player's head (cells).</summary>
    internal const int EyeHintRange = 4;

    /// <summary>The player has met it: it is on their map.</summary>
    internal const string MetMilestone = "aquaris:met";

    /// <summary>It told the player what its people call themselves.</summary>
    internal const string NamedMilestone = "aquaris:named";

    /// <summary>The life-support source beside it (<see cref="PlayerState.LifeSupportSource"/>): without and with its name.</summary>
    internal const byte AirSource = 7, NamedAirSource = 8;

    private const string HintMilestone = "vega:aquaris:";
    private const double BeatSeconds = 1.0;
    private const double MoveRetrySeconds = 30.0;

    private readonly IAquarisHost _host;
    private readonly IGameLogger _log;
    private readonly ConditionalWeakTable<LoadedWorld, Watch> _watches = new();

    /// <summary>What one loaded world knows: its figures (by record) and when a walled-in one looks for a place again.</summary>
    private sealed class Watch
    {
        public double Beat;
        public double MoveAt;
        public readonly Dictionary<AquarisRecord, GameServer.ServerNpc> Figures = new();
    }

    internal AquarisSystem(IAquarisHost host, IGameLogger log)
    {
        _host = host;
        _log = log;
    }

    /// <summary>Whether somebody is awake in this save.</summary>
    internal bool AnyoneAwake => _host.AquarisAwake.Count > 0;

    /// <summary>Whether somebody is awake and speaks.</summary>
    internal bool AnyoneSpeaks => _host.AquarisAwake.Exists(r => r.Speaks);

    internal static bool IsTechnician(GameServer.ServerNpc npc) => npc.Look == Look;

    /// <summary>What it is called for a player — over its head, in the talk, on the map: each learns the name in their own talk.</summary>
    internal string NameKeyFor(PlayerState p) => AnyoneSpeaks && p.Milestones.Contains(NamedMilestone) ? NameKey : UnnamedKey;

    // ---------------------------------------------------------------- the tick

    /// <summary>The active world's tick (1 Hz): the figures in their places, who meets them, VEGA at an eye.</summary>
    internal void Tick(double dt)
    {
        string here = _host.World.LocationId;
        var record = RecordHere();
        if (record is null)
        {
            DropFigures();
            if (!IsHome(here))
            {
                return;
            }
        }

        var watch = WatchHere();
        if ((watch.Beat += dt) < BeatSeconds)
        {
            return;
        }

        watch.Beat = 0;
        if (record is not null)
        {
            EnsureFigure(watch, record);
            MoveWhenWalledIn(watch, record);
            foreach (var s in _host.JoinedInActiveWorld())
            {
                if (OnFoot(s) && Near(record, s.State.Position, MeetRange))
                {
                    Meet(s);
                }
            }
        }
        else if (!AnyoneAwake)
        {
            foreach (var s in _host.JoinedInActiveWorld())
            {
                HintAtEye(s);
            }
        }
    }

    /// <summary>Nobody is awake here (any more: an administrator moved or reset it): no figure stays behind.</summary>
    private void DropFigures()
    {
        if (_watches.TryGetValue(_host.Worlds.Active, out var watch) && watch.Figures.Count > 0)
        {
            watch.Figures.Clear();
            _host.Npcs.RemoveAll(IsTechnician);
            _host.BroadcastNpcs();
            SendMarks();
        }
    }

    /// <summary>The map marks of the active world, to everybody there who may have one of it (<see cref="AppendPoi"/>) — or to all
    /// of them.</summary>
    private void SendMarks(bool toAll = false)
    {
        foreach (var s in _host.JoinedInActiveWorld())
        {
            if (toAll || s.State.Milestones.Contains(MetMilestone) || _host.ToldTheWay(s))
            {
                _host.SendPlanetPois(s);
            }
        }
    }

    private Watch WatchHere() => _watches.GetValue(_host.Worlds.Active, _ => new Watch());

    /// <summary>Who is awake on the active world, or null.</summary>
    internal AquarisRecord? RecordHere()
    {
        var awake = _host.AquarisAwake;
        for (int i = 0; i < awake.Count; i++)
        {
            if (awake[i].LocationId == _host.World.LocationId)
            {
                return awake[i];
            }
        }

        return null;
    }

    private bool IsHome(string locationId)
    {
        var homes = _host.AquarisHomes;
        for (int i = 0; i < homes.Count; i++)
        {
            if (homes[i] == locationId)
            {
                return true;
            }
        }

        return false;
    }

    private bool OnFoot(PlayerSession s) => !s.Spectating && !s.State.AboardShip && !_host.OffGround(s.State.PlayerId);

    /// <summary>The distance rule of everything round it: from the middle of its body to the middle of a player's.</summary>
    private bool Near(AquarisRecord r, Vector3f feet, float range)
        => _host.WrapDistSq(new Vector3f(r.X, r.Y, r.Z), feet) <= (double)range * range;

    /// <summary>Exactly one figure per record: the known one while it is in the world's list, else a new one in its place.</summary>
    private GameServer.ServerNpc EnsureFigure(Watch watch, AquarisRecord record)
    {
        if (watch.Figures.TryGetValue(record, out var known) && _host.Npcs.Contains(known))
        {
            return known;
        }

        _host.Npcs.RemoveAll(IsTechnician);
        var npc = _host.NewTechnician(record);
        watch.Figures.Clear();
        watch.Figures[record] = npc;
        _host.Npcs.Add(npc);
        _host.BroadcastNpcs();
        return npc;
    }

    /// <summary>Somebody built a wall through its place, or right round it: it floats to the nearest free spot. Without one it
    /// stays and looks again later. Only in loaded chunks.</summary>
    private void MoveWhenWalledIn(Watch watch, AquarisRecord record)
    {
        if (_host.Uptime < watch.MoveAt)
        {
            return;
        }

        var corner = AquarisSpots.Corner(new Vector3f(record.X, record.Y, record.Z));
        foreach (var cell in AquarisSpots.Box(corner))
        {
            if (_host.AquarisCellAt(cell) == AquarisCell.Unknown)
            {
                return;
            }
        }

        if (AquarisSpots.IsFree(_host.AquarisCellAt, corner) && AquarisSpots.IsRoomy(_host.AquarisCellAt, corner))
        {
            return;
        }

        if (AquarisSpots.Elsewhere(_host.AquarisCellAt, corner) is not { } better)
        {
            watch.MoveAt = _host.Uptime + MoveRetrySeconds;
            return;
        }

        MoveTo(record, AquarisSpots.Feet(better));
        _log.Info(FormattableString.Invariant($"The woken Grand Technician had no room and moved to ({record.X}, {record.Y}, {record.Z})."));
    }

    /// <summary>Puts it somewhere else on the active world: the record, the figure and everybody's map.</summary>
    private void MoveTo(AquarisRecord record, Vector3f feet)
    {
        int c = _host.World.Circumference;
        record.LocationId = _host.World.LocationId;
        (record.X, record.Y, record.Z) = ((float)WorldConstants.WrapX(feet.X, c), feet.Y, (float)WorldConstants.WrapZ(feet.Z, c));
        _host.SaveAquaris(null);
        Refresh(record);
    }

    /// <summary>The figure as the record says now (a new one: its place and name are fixed at the start), and the map.</summary>
    private void Refresh(AquarisRecord record)
    {
        var watch = WatchHere();
        _host.Npcs.RemoveAll(IsTechnician);
        watch.Figures.Clear();
        EnsureFigure(watch, record);
        SendMarks();
    }

    /// <summary>The player knows it now: it goes on their map.</summary>
    internal void Meet(PlayerSession session)
    {
        if (session.State.Milestones.Add(MetMilestone))
        {
            _host.SavePlayer(session);
            _host.SendPlanetPois(session);
        }
    }

    /// <summary>The map mark of whoever is awake on the active world, for a player who met it or was told that somebody sells
    /// plans there (#4926).</summary>
    internal void AppendPoi(PlayerSession session, List<NetPoi> pois)
    {
        if (RecordHere() is { } r && (session.State.Milestones.Contains(MetMilestone) || (r.Speaks && _host.ToldTheWay(session))))
        {
            string name = NameKeyFor(session.State);
            pois.Add(new NetPoi
            {
                Type = GameServer.CivilizationMapType,
                Name = _host.Localize(session.Locale, name == UnnamedKey ? "ui.map.technician_awake" : name),
                X = r.X,
                Z = r.Z,
            });
        }
    }

    // ---------------------------------------------------------------- what it does for people

    /// <summary>Whether the air of the woken one reaches a player of the active world.</summary>
    internal bool BreathesNear(PlayerState p) => AnyoneAwake && RecordHere() is { } r && Near(r, p.Position, CareRange);

    /// <summary>The life-support source beside it: without its own word for it until the player was told.</summary>
    internal static byte AirSourceFor(PlayerState p) => p.Milestones.Contains(NamedMilestone) ? NamedAirSource : AirSource;

    /// <summary>Whether a player of the active world is its guest: nothing hunts them there.</summary>
    internal bool Shelters(PlayerState p) => BreathesNear(p);

    /// <summary>Whether a base core here would stand on top of somebody awake.</summary>
    internal bool LivesNear(Vector3i cell)
        => RecordHere() is { } r && Near(r, new Vector3f(cell.X + 0.5f, cell.Y, cell.Z + 0.5f), BaseDistance);

    // ---------------------------------------------------------------- the waking

    /// <summary>The use of an eye block (the handler checked the reach and that the block is really there).</summary>
    internal void UseEye(PlayerSession session, Vector3i eye)
    {
        if (RefusalOf(session, eye) is { } text)
        {
            _host.Send(session, new ServerMessage { Text = text });
            return;
        }

        Wake(session, eye);
    }

    /// <summary>Why nothing happens at this eye, in the player's language — null when it wakes. Nothing is taken here.</summary>
    private string? RefusalOf(PlayerSession session, Vector3i eye)
    {
        string Say(string key) => _host.Localize(session.Locale, key);
        if (AnyoneAwake)
        {
            if (RecordHere() is { } here)
            {
                _host.RaisePingAt(session, new Vector3f(here.X, here.Y + 1f, here.Z));
                return Say("srv.gt_eye.awake_here");
            }

            return Say("srv.gt_eye.awake_there").Replace("{planet}", _host.BodyDisplayName(_host.AquarisAwake[0].LocationId), StringComparison.Ordinal);
        }

        if (!IsHome(_host.World.LocationId))
        {
            return _host.AquarisHomes.Count == 0
                ? Say("srv.gt_eye.no_home")
                : Say("srv.gt_eye.other_world").Replace("{planet}", _host.BodyDisplayName(_host.AquarisHomes[0]), StringComparison.Ordinal);
        }

        if (!IsSingleEye(eye))
        {
            return Say("srv.gt_eye.too_big");
        }

        if (_host.InAnyBaseZone(eye))
        {
            return Say("srv.gt_eye.in_base");
        }

        int have = session.State.Inventory.CountOf(FluidItem);
        return have >= FluidToWake
            ? null
            : Say("srv.gt_eye.need").Replace("{need}", FluidToWake.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{have}", have.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>A small one's eye is one block; the eyes of the giants are made of many that touch.</summary>
    internal bool IsSingleEye(Vector3i eye)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if ((dx != 0 || dy != 0 || dz != 0) && _host.IsTechnicianEye(new Vector3i(eye.X + dx, eye.Y + dy, eye.Z + dz)))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>It wakes: the cue, then the eye's cell, the fluid and the record in one transaction, then the figure.</summary>
    private void Wake(PlayerSession session, Vector3i eye)
    {
        var p = session.State;
        var feet = SpotAt(eye, p.Position);
        _host.BroadcastToWorld(new SoundFx { SoundId = WakeSound, X = eye.X + 0.5f, Y = eye.Y + 0.5f, Z = eye.Z + 0.5f });
        var record = NewRecord(feet, p.PlayerId);
        _host.SaveAquaris(session, () =>
        {
            p.Inventory.Remove(FluidItem, FluidToWake);
            _host.OpenEye(eye);
            _host.AquarisAwake.Add(record);
        });
        _host.SendInventory(session);
        EnsureFigure(WatchHere(), record);
        _log.Info(FormattableString.Invariant($"'{p.Name}' woke a Grand Technician on {record.LocationId} at ({eye.X}, {eye.Y}, {eye.Z})."));
        TellWitnesses(session, record, GameEventKeys.AquarisWoken, "vega.civ.grosstechniker.woke");
    }

    private AquarisRecord NewRecord(Vector3f feet, string wokenBy)
    {
        int c = _host.World.Circumference;
        return new AquarisRecord
        {
            LocationId = _host.World.LocationId,
            X = (float)WorldConstants.WrapX(feet.X, c),
            Y = feet.Y,
            Z = (float)WorldConstants.WrapZ(feet.Z, c),
            WokenUtc = _host.UtcNowIso(),
            WokenBy = wokenBy,
        };
    }

    /// <summary>Where it floats after waking at <paramref name="eye"/>: beside it, in sight of the player; else the nearest free
    /// place; else in the eye's own cell.</summary>
    private Vector3f SpotAt(Vector3i eye, Vector3f player)
    {
        int c = _host.World.Circumference;
        var head = new Vector3f(
            eye.X + (float)WorldConstants.WrapDeltaX((double)player.X - eye.X, c), player.Y + 1.5f,
            eye.Z + (float)WorldConstants.WrapDeltaZ((double)player.Z - eye.Z, c));
        var corner = AquarisSpots.NearEye(_host.AquarisCellAt, eye, head) ?? AquarisSpots.Elsewhere(_host.AquarisCellAt, eye);
        return corner is { } free ? AquarisSpots.Feet(free) : new Vector3f(eye.X + 0.5f, eye.Y, eye.Z + 0.5f);
    }

    /// <summary>The actor and everybody on foot close by: the event, VEGA's line, and they have met it.</summary>
    private void TellWitnesses(PlayerSession actor, AquarisRecord record, string eventKey, string? vegaKey)
    {
        foreach (var s in new List<PlayerSession>(_host.JoinedInActiveWorld()))
        {
            if (ReferenceEquals(s, actor) || (OnFoot(s) && Near(record, s.State.Position, WitnessRange)))
            {
                Meet(s);
                _host.RaiseGameEvent(s, eventKey, record.LocationId);
                if (vegaKey is not null)
                {
                    _host.SendVegaLine(s, vegaKey, 3);
                }
            }
        }
    }

    // ---------------------------------------------------------------- the language

    /// <summary>
    /// Hands the player's Language Memory to the one awake on this world: takes exactly one and lets it speak, in one
    /// transaction. Everything is checked again here — the dialog that offered it may be old. Nothing is taken unless the answer
    /// is <see cref="AquarisMemoryResult.Given"/>.
    /// </summary>
    internal AquarisMemoryResult GiveMemory(PlayerSession session)
    {
        if (RecordHere() is not { } record)
        {
            return AquarisMemoryResult.NotAwake;
        }

        if (!Near(record, session.State.Position, CareRange))
        {
            return AquarisMemoryResult.TooFar;
        }

        if (record.Speaks)
        {
            return AquarisMemoryResult.SpeaksAlready;
        }

        if (!session.State.Inventory.Has(MemoryItem, 1))
        {
            return AquarisMemoryResult.NoMemory;
        }

        _host.SaveAquaris(session, () =>
        {
            session.State.Inventory.Remove(MemoryItem, 1);
            record.Speaks = true;
            record.MemoryBy = session.State.PlayerId;
        });
        _host.SendInventory(session);
        _log.Info($"'{session.State.Name}' gave the woken Grand Technician a language.");
        TellWitnesses(session, record, GameEventKeys.AquarisSpeaks, null);
        return AquarisMemoryResult.Given;
    }

    /// <summary>It told this player what its people and it are called: from now on the texts may say so to them, over its head and
    /// on their map too. False when they knew it already.</summary>
    internal bool TellName(PlayerSession session)
    {
        if (!session.State.Milestones.Add(NamedMilestone))
        {
            return false;
        }

        _host.SavePlayer(session);
        _host.BroadcastNpcs();
        _host.SendPlanetPois(session);
        return true;
    }

    // ---------------------------------------------------------------- VEGA at an eye

    /// <summary>While nobody is awake: VEGA's words at a white eye close to the player, each once, one a second at most.</summary>
    private void HintAtEye(PlayerSession session)
    {
        var p = session.State;
        bool carries = p.Inventory.CountOf(FluidItem) >= FluidToWake;
        bool Open(string line) => !p.Milestones.Contains(HintMilestone + line);
        if (!OnFoot(session) || !(Open("eye") || Open("eye_giant") || (carries && Open("wake"))) || _host.HintsHeld(session)
            || EyeNear(p.Position) is not { } eye || _host.InAnyBaseZone(eye))
        {
            return;
        }

        string? say = !IsSingleEye(eye) ? (Open("eye_giant") ? "eye_giant" : null)
            : carries && Open("wake") ? "wake"
            : Open("eye") ? "eye" : null;
        if (say is null)
        {
            return;
        }

        p.Milestones.Add(HintMilestone + say);
        if (say == "wake")
        {
            p.Milestones.Add(HintMilestone + "eye"); // what it looks like is no news after what to do with it
        }

        _host.SavePlayer(session);
        _host.SendVegaLine(session, "vega.civ.grosstechniker." + say, 1);
    }

    /// <summary>The eye nearest to a player's head within <see cref="EyeHintRange"/> cells, a single one first.</summary>
    private Vector3i? EyeNear(Vector3f feet)
    {
        var head = new Vector3f(feet.X, feet.Y + 1.5f, feet.Z).ToBlock();
        Vector3i? best = null;
        int bestScore = int.MaxValue;
        for (int dx = -EyeHintRange; dx <= EyeHintRange; dx++)
        {
            for (int dy = -EyeHintRange; dy <= EyeHintRange; dy++)
            {
                for (int dz = -EyeHintRange; dz <= EyeHintRange; dz++)
                {
                    var cell = new Vector3i(head.X + dx, head.Y + dy, head.Z + dz);
                    int score = (dx * dx) + (dy * dy) + (dz * dz);
                    if (score >= bestScore || !_host.IsTechnicianEye(cell))
                    {
                        continue;
                    }

                    score += IsSingleEye(cell) ? 0 : 1000;
                    if (score < bestScore)
                    {
                        (best, bestScore) = (cell, score);
                    }
                }
            }
        }

        return best;
    }
}
