// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Multiplayer presence (M24): the server periodically broadcasts each player's position +
/// heading + avatar colours to the other players so clients can render them with nameplates,
/// and announces when a player leaves. Appearance is cosmetic; identity stays authoritative.
/// </summary>
public sealed partial class GameServer
{
    private const double PresenceInterval = 0.1; // ~10 Hz
    // #1530: a subject whose presence did not change is re-sent to a viewer only every this many beats
    // (0.5 s at 10 Hz) — the client hides an avatar after 3 s of silence (RemotePlayers.StaleHideSeconds),
    // so this keeps 6× headroom while a standing player costs a fifth of the traffic.
    private const int PresenceKeepAliveBeats = 5;

    // Per-world (routes through the active world) — see LoadedWorld.SincePresence for why a shared field starves worlds.
    private double _sincePresence { get => _worlds.Active.SincePresence; set => _worlds.Active.SincePresence = value; }

    /// <summary>#2672: burst of the per-player appearance token bucket (also its starting fill) — the join sends the face
    /// and all four body-paint parts in one frame, plus one to spare ("wear a saved outfit" re-sends them together).</summary>
    internal const double AppearanceBurst = 6.0;

    /// <summary>#2672: one appearance token comes back every this many seconds — the long-run rate of the old 2 s window,
    /// so alternating two valid paintings still costs at most one disk save + world-wide rebroadcast per 2 s.</summary>
    private const double AppearanceRefillSeconds = 2.0;

    /// <summary>
    /// #2672: the per-player appearance bucket on the server's uptime clock, shared by the face, every body-paint part
    /// and the tool look (so alternating edits can't dodge it). Before, one 2 s window was shared by all of them, and the
    /// join's burst (face + four parts in one frame) let only the face through — the other players never saw the body
    /// paint (#2425). Only an accepted change takes a token; an unchanged or malformed payload returns earlier.
    /// </summary>
    private bool TakeAppearanceToken(PlayerSession session)
    {
        double elapsed = _uptime - session.Throttles.AppearanceRefilledAt;
        session.Throttles.AppearanceRefilledAt = _uptime;
        if (elapsed > 0)
        {
            session.Throttles.AppearanceBudget = System.Math.Min(AppearanceBurst, session.Throttles.AppearanceBudget + (elapsed / AppearanceRefillSeconds));
        }

        if (session.Throttles.AppearanceBudget < 1.0)
        {
            return false;
        }

        session.Throttles.AppearanceBudget -= 1.0;
        return true;
    }

    private void HandleSetAppearance(PlayerSession session, SetAppearanceIntent intent)
    {
        session.SkinColor = intent.Skin;
        session.TorsoColor = intent.Torso;
        session.ArmColor = intent.Arms;
        session.LegColor = intent.Legs;
        session.Voice = Shared.Definitions.PlayerVoice.Sanitize(intent.Voice); // #3767: heard by the others on a hit and a fall
        if (intent.Hull != 0 && intent.Hull != session.HullColor)
        {
            session.HullColor = intent.Hull; // item 32 (0 = a client that didn't send one — keep the default)

            // Ship-as-object: a repaint while the ship stands on a pad re-announces the parked object, so everyone on the
            // world (incl. the owner) sees the new hull colour — through the hull relay's own bucket (#3196,
            // GameServerHullRelay.cs): at once for a few changes, then coalesced to one rebroadcast a second.
            RelayHullChange(session);
        }
    }

    /// <summary>Stores a player's custom pixel face (persisted, since it follows the player to any server they
    /// set it on) and relays it to the other players on the same world. Out of band from the 10 Hz presence
    /// stream — the bitmap is heavier and changes rarely.</summary>
    // The custom face is a square grid of palette indices, one hex char per pixel (client FacePalette).
    // The server treats it as opaque, but MUST bound and charset-check it: it is persisted to disk and
    // rebroadcast to every player, so an unvalidated blob is a memory/disk/bandwidth vector (audit
    // 2026-07-05). An empty string is allowed and means "no custom face".
    //
    // Two sizes are legal, not one: the editor moved from 16×16 to 32×32 (#840 — a player asked for finer
    // pixels), and faces drawn before that still arrive at 256 chars from older clients and older saves.
    // Accepting exactly these two keeps the bound tight while nobody's existing face is rejected.
    private const int FacePixelCountLegacy = 16 * 16;
    private const int FacePixelCount = 32 * 32;

    private static bool IsValidFace(string face)
    {
        if (face.Length == 0)
        {
            return true;
        }

        if (face.Length != FacePixelCount && face.Length != FacePixelCountLegacy)
        {
            return false;
        }

        return PaintPayload.IsValidSymbols(face);
    }

    private void HandleSetFace(PlayerSession session, SetFaceIntent intent)
    {
        var pixels = intent.Pixels ?? string.Empty;
        if (!IsValidFace(pixels))
        {
            return; // malformed (wrong length or non-hex) — drop it, never persist or relay
        }

        if (pixels == session.State.FacePixels)
        {
            return; // unchanged (e.g. the redundant on-join send) — no save, no broadcast
        }

        // Anti-spam: every accepted change is a disk save + a world-wide rebroadcast, so alternating two valid faces
        // must not be free. The appearance token bucket (#2672) lets the join burst through and holds the long run
        // at one change per 2 s.
        if (!TakeAppearanceToken(session))
        {
            return;
        }

        session.State.FacePixels = pixels;
        _repo.SavePlayer(session.State);
        BroadcastFace(session);
    }

    // Avatar body paint (#874): the face's siblings for torso/arms/legs/helmet. Same treatment — opaque
    // hex payload, but bounded to the part's EXACT expected length (concatenated 32×32 chunks; no legacy
    // size exists for paints) and charset-checked before it is persisted or relayed. The appearance token
    // bucket is shared across all appearance edits, so alternating face/torso spam can't dodge it.
    private static bool IsValidBodyPaint(int part, string pixels)
    {
        if (!BodyPaint.IsValidPart(part))
        {
            return false;
        }

        if (pixels.Length == 0)
        {
            return true;
        }

        if (pixels.Length != BodyPaint.ExpectedLength(part))
        {
            return false;
        }

        return PaintPayload.IsValidSymbols(pixels);
    }

    private void HandleSetBodyPaint(PlayerSession session, SetBodyPaintIntent intent)
    {
        var pixels = intent.Pixels ?? string.Empty;
        if (!IsValidBodyPaint(intent.Part, pixels))
        {
            return; // malformed (unknown part, wrong length or non-hex) — drop it, never persist or relay
        }

        if (pixels == session.State.GetBodyPaint(intent.Part))
        {
            return; // unchanged (e.g. the redundant on-join send) — no save, no broadcast
        }

        if (!TakeAppearanceToken(session))
        {
            return; // shared appearance anti-spam (see HandleSetFace)
        }

        session.State.SetBodyPaint(intent.Part, pixels);
        _repo.SavePlayer(session.State);
        BroadcastBodyPaint(session, intent.Part);
    }

    /// <summary>Sends one of a player's body paintings to every other joined player on the same world.</summary>
    private void BroadcastBodyPaint(PlayerSession subject, int part)
    {
        if (subject.Spectating)
        {
            return; // observers are invisible — nothing about them goes out (issue #487)
        }

        var msg = BodyPaintOf(subject, part);
        foreach (var viewer in _sessions.Values)
        {
            if (viewer.Joined && viewer.ConnectionId != subject.ConnectionId
                && viewer.CurrentLocationId == subject.CurrentLocationId && !HiddenFrom(viewer, subject)) // #3905
            {
                Send(viewer, msg);
            }
        }
    }

    private static PlayerBodyPaint BodyPaintOf(PlayerSession s, int part)
        => new() { PlayerId = s.State.PlayerId, Part = part, Pixels = s.State.GetBodyPaint(part) ?? string.Empty };

    // Player tool looks (#1963): the body paint's sibling for what is held. The look is bound to the PLAYER and a
    // base item key — not to the item instance: ~20 server rules compare exact item keys, so a look riding on the
    // key would break them, and a look must not be handed over with a traded tool. Same shared appearance
    // token bucket, same "validate, store, relay" path. Purely cosmetic — nothing on the server reads the model.
    private void HandleSetToolLook(PlayerSession session, SetToolLookIntent intent)
    {
        string itemKey = intent.ItemKey ?? string.Empty;
        string model = intent.Model ?? string.Empty;
        var item = _content.GetItem(itemKey);
        if (item?.Tool is null || itemKey != ItemKey.Base(itemKey))
        {
            return; // not a tool of this game (or a composed key) — never stored, never relayed
        }

        if (model.Length != 0 && !ToolLook.IsValid(model))
        {
            return; // malformed — drop it
        }

        var looks = session.State.ToolLooks;
        looks.TryGetValue(itemKey, out string? current);
        if (model == (current ?? string.Empty))
        {
            return; // unchanged (the redundant on-join send) — no save, no broadcast
        }

        if (model.Length != 0 && current is null && looks.Count >= ToolLook.MaxLooksPerPlayer)
        {
            Send(session, new ServerMessage { Text = "@srv.toollook.limit" });
            return;
        }

        if (!TakeAppearanceToken(session))
        {
            return; // shared appearance anti-spam (see HandleSetFace)
        }

        if (model.Length == 0)
        {
            looks.Remove(itemKey);
        }
        else
        {
            looks[itemKey] = model;
        }

        _repo.SavePlayer(session.State);
        BroadcastToolLook(session, itemKey);
    }

    private void BroadcastToolLook(PlayerSession subject, string itemKey)
    {
        if (subject.Spectating)
        {
            return; // observers are invisible (issue #487)
        }

        var msg = ToolLookOf(subject, itemKey);
        foreach (var viewer in _sessions.Values)
        {
            if (viewer.Joined && viewer.ConnectionId != subject.ConnectionId
                && viewer.CurrentLocationId == subject.CurrentLocationId && !HiddenFrom(viewer, subject)) // #3905
            {
                Send(viewer, msg);
            }
        }
    }

    private static PlayerToolLook ToolLookOf(PlayerSession s, string itemKey)
        => new() { PlayerId = s.State.PlayerId, ItemKey = itemKey, Model = s.State.ToolLooks.TryGetValue(itemKey, out var m) ? m : string.Empty };

    /// <summary>Test seam: runs the tool-look handler without a socket.</summary>
    public void SetToolLookForTest(PlayerSession session, string itemKey, string model)
        => HandleSetToolLook(session, new SetToolLookIntent { ItemKey = itemKey, Model = model });

    /// <summary>Test seam: runs the body-paint handler without a socket.</summary>
    public void SetBodyPaintForTest(PlayerSession session, int part, string pixels)
        => HandleSetBodyPaint(session, new SetBodyPaintIntent { Part = part, Pixels = pixels });

    /// <summary>Sends a player's face to every other joined player on the same world.</summary>
    private void BroadcastFace(PlayerSession subject)
    {
        if (subject.Spectating)
        {
            return; // observers are invisible — nothing about them goes out (issue #487)
        }

        var msg = FaceOf(subject);
        foreach (var viewer in _sessions.Values)
        {
            if (viewer.Joined && viewer.ConnectionId != subject.ConnectionId
                && viewer.CurrentLocationId == subject.CurrentLocationId && !HiddenFrom(viewer, subject)) // #3905
            {
                Send(viewer, msg);
            }
        }
    }

    private static PlayerFace FaceOf(PlayerSession s)
        => new() { PlayerId = s.State.PlayerId, Pixels = s.State.FacePixels ?? string.Empty };

    /// <summary>Exchanges custom appearance BOTH ways for a player entering a world (#982): they receive
    /// everyone else's face + body paintings, and everyone else receives theirs.
    ///
    /// Only the pull half existed, and only on join. Faces and paintings are out-of-band, one-shot messages
    /// filtered by world — so a player who joined (or travelled in) was the only one who saw the others
    /// correctly, while everyone already there kept rendering them as a blank default avatar until they
    /// happened to repaint themselves. Presence updates carry the colour scheme but not the pixel art.</summary>
    private void SyncAppearance(PlayerSession session)
    {
        SendExistingFaces(session);
        if (session.Spectating)
        {
            return; // observers are invisible — nothing about them goes out (issue #487)
        }

        if (!string.IsNullOrEmpty(session.State.FacePixels))
        {
            BroadcastFace(session);
        }

        for (int part = 0; part < BodyPaint.PartCount; part++)
        {
            if (!string.IsNullOrEmpty(session.State.GetBodyPaint(part)))
            {
                BroadcastBodyPaint(session, part);
            }
        }

        foreach (string itemKey in session.State.ToolLooks.Keys.ToList())
        {
            BroadcastToolLook(session, itemKey); // #1963
            Send(session, ToolLookOf(session, itemKey)); // #4912: so the client can take back a look the player gave up
        }
    }

    /// <summary>Sends the new player the custom faces AND body paintings of everyone already online on
    /// their world (one message per painted part — most parts are unpainted and cost nothing).</summary>
    private void SendExistingFaces(PlayerSession newcomer)
    {
        foreach (var other in _sessions.Values)
        {
            if (other.Joined && !other.Spectating && other.ConnectionId != newcomer.ConnectionId
                && other.CurrentLocationId == newcomer.CurrentLocationId && !HiddenFrom(newcomer, other)) // #3905
            {
                if (!string.IsNullOrEmpty(other.State.FacePixels))
                {
                    Send(newcomer, FaceOf(other));
                }

                for (int part = 0; part < BodyPaint.PartCount; part++)
                {
                    if (!string.IsNullOrEmpty(other.State.GetBodyPaint(part)))
                    {
                        Send(newcomer, BodyPaintOf(other, part));
                    }
                }

                foreach (string itemKey in other.State.ToolLooks.Keys)
                {
                    Send(newcomer, ToolLookOf(other, itemKey)); // #1963
                }
            }
        }
    }

    /// <summary>Public setter for local play / tests.</summary>
    public void SetAppearance(string playerId, int skin, int torso, int arms, int legs, int hull = 0)
    {
        if (FindSessionByPlayerId(playerId) is { } s)
        {
            s.SkinColor = skin;
            s.TorsoColor = torso;
            s.ArmColor = arms;
            s.LegColor = legs;
            if (hull != 0)
            {
                s.HullColor = hull;
            }
        }
    }

    /// <summary>FNV-1a over every wire field of a presence — equal hashes mean an identical message (#1530).</summary>
    private static ulong PresenceHash(PlayerPresence p)
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v) => h = (h ^ v) * 1099511628211UL;
        void MixText(string? s)
        {
            if (s == null)
            {
                Mix(0xFFFFFFFFUL);
                return;
            }

            foreach (char c in s)
            {
                Mix(c);
            }

            Mix(0x1FUL);
        }

        MixText(p.PlayerId);
        MixText(p.Name);
        Mix((uint)BitConverter.SingleToInt32Bits(p.X));
        Mix((uint)BitConverter.SingleToInt32Bits(p.Y));
        Mix((uint)BitConverter.SingleToInt32Bits(p.Z));
        Mix((uint)BitConverter.SingleToInt32Bits(p.Yaw));
        Mix((uint)p.Skin);
        Mix((uint)p.Torso);
        Mix((uint)p.Arms);
        Mix((uint)p.Legs);
        Mix((p.Stealthed ? 1UL : 0UL) | (p.Jetpacking ? 2UL : 0UL) | (p.Seated ? 4UL : 0UL) | (p.Climbing ? 8UL : 0UL)
            | (p.Gliding ? 16UL : 0UL) | (p.Roped ? 32UL : 0UL) | (p.Crouching ? 64UL : 0UL)); // #2435: the squat is a change
        Mix((uint)BitConverter.SingleToInt32Bits(p.Pitch)); // #2434: a nod of the head reaches the others while standing still
        Mix((uint)BitConverter.SingleToInt32Bits(p.RopeX)); // #2319: a new anchor is a change worth a beat
        Mix((uint)BitConverter.SingleToInt32Bits(p.RopeY));
        Mix((uint)BitConverter.SingleToInt32Bits(p.RopeZ));
        Mix((uint)p.Gear);
        MixText(p.Held);
        return h;
    }

    private PlayerPresence PresenceOf(PlayerSession s)
    {
        var p = s.State;
        var bed = LyingIn(p); // #4573: lying down, the others see the body in the bed, not where it stood
        var at = bed?.Middle ?? p.Position;
        return new PlayerPresence
        {
            PlayerId = p.PlayerId,
            Name = p.Name,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Yaw = bed?.HeadYawDegrees ?? p.Yaw,
            Skin = s.SkinColor,
            Torso = s.TorsoColor,
            Arms = s.ArmColor,
            Legs = s.LegColor,
            // A player flying up in SPACE or over the land keeps their world id but must not keep standing on the pad
            // as a frozen ghost — mark them stealthed (clients hide stealthed avatars + nameplates).
            Stealthed = p.Stealthed || OffGround(s) || s.Respawn.Fallen, // #3765: nobody sees the fallen
            Jetpacking = p.Jetpacking,
            Gliding = p.Gliding, // #2296
            Roped = p.RopeAnchor.HasValue, // #2319: the energy rope other players see
            RopeX = p.RopeAnchor?.X ?? 0f,
            RopeY = p.RopeAnchor?.Y ?? 0f,
            RopeZ = p.RopeAnchor?.Z ?? 0f,
            Seated = p.Seated,
            Climbing = p.Climbing && p.InTrain.Length == 0,
            Crouching = p.Crouching && !p.Seated && !p.Climbing, // #2435: a seat or a wall wins over the squat
            Pitch = p.Pitch,                                     // #2434: where the player looks
            Gear = GearMask(p) | (s.LampOn && WearsLamp(p) ? GearLook.LampLit : 0) | CarryBit(s) | (bed is null ? 0 : GearLook.LyingInBed), // #3234: switched on AND worn (#3339: any lamp); #3766
            Held = bed is null ? HeldItemKey(p) : string.Empty, // nobody holds a drill in bed
            FrameId = p.InTrain, // #2113: aboard a train — the wagon frame and the rider's offset in it
            LocalX = p.TrainLocalX,
            LocalY = p.TrainLocalY,
            LocalZ = p.TrainLocalZ,
        };
    }

    /// <summary>Worn-gear bitmask from the equipment slots (#2110) — the bits of <see cref="GearLook"/>, the same mask the
    /// client builds for its own body, so a piece looks the same on everybody. A piece the bio lab changed still counts
    /// as its base piece (<see cref="Wears"/>).</summary>
    private static int GearMask(PlayerState p) => GearLook.Mask(key => Wears(p, key));

    /// <summary>The item in the player's selected hotbar slot (shown in the avatar's hand), or empty.</summary>
    private static string HeldItemKey(PlayerState p)
    {
        int slot = p.SelectedHotbarSlot;
        if (slot >= 0 && slot < p.Inventory.SlotCount && p.Inventory.Slots[slot] is { IsEmpty: false } stack)
        {
            return stack.Item;
        }

        return string.Empty;
    }

    /// <summary>Sends the new player the presence of everyone already online. Observers are skipped: a
    /// newcomer must never learn that one is there (issue #487).</summary>
    private void SendExistingPresences(PlayerSession newcomer)
    {
        foreach (var other in _sessions.Values)
        {
            if (other.Joined && !other.Spectating && other.ConnectionId != newcomer.ConnectionId
                && other.CurrentLocationId == newcomer.CurrentLocationId && !HiddenFrom(newcomer, other)) // #3905
            {
                Send(newcomer, PresenceOf(other));
            }
        }
    }

    /// <summary>Broadcasts each player's presence to the others (rate-limited).</summary>
    private void TickPresence(double dt)
    {
        _sincePresence += dt;
        if (_sincePresence < PresenceInterval)
        {
            return;
        }

        _sincePresence = 0;

        // Presence is per-world: a player only sees others in the same world (the active cursor world,
        // since TickPresence runs once per occupied world).
        var joined = JoinedInActiveWorld().ToList();
        if (joined.Count < 2)
        {
            return; // nobody else to inform
        }

        // Interest management (AoI): only update a viewer about subjects near enough for them to actually see.
        // Beyond the streamed view distance (+ a margin) the remote avatar sits in unloaded/culled terrain, so
        // skipping it saves bandwidth + CPU and lets the player count scale past the small-coop default without
        // an O(players²) presence flood. Per viewer (#3213): each one's own view distance, so it can never be
        // tighter than what that client renders; a player straddling a world-wrap seam still counts as near.
        var aoiSq = PresenceAoiSquares(joined);

        // #1530: a change of the joined set (a join, a leave, a spectate toggle) forgets what every viewer has
        // seen, so the next beat is a full resend — a joiner or an un-spectating admin sees everyone at once.
        long signature = 17;
        foreach (var s in joined)
        {
            signature = unchecked(signature * 31 + s.ConnectionId * 4 + (s.Spectating ? 1 : 0) + (s.OtherSide ? 2 : 0)); // #3905: a crossing too
        }

        var world = _worlds.Active;
        if (world.PresenceViewerSignature != signature)
        {
            world.PresenceViewerSignature = signature;
            foreach (var s in joined)
            {
                s.Sync.PresenceSentTo.Clear();
            }
        }

        foreach (var subject in joined)
        {
            if (subject.Spectating)
            {
                continue; // observer: nothing about them is ever broadcast (issue #487)
            }

            // #1530: send on change + keep-alive. The presence is hashed per beat; a viewer who already holds
            // this exact presence and received it fewer than PresenceKeepAliveBeats ago gets nothing. Encoded
            // lazily and once per subject (the old per-viewer Send re-serialized it, O(players²) encodes).
            int beat = ++subject.Sync.PresenceBeat;
            var presence = PresenceOf(subject);
            ulong hash = PresenceHash(presence);
            byte[]? payload = null;
            var subjectPos = subject.State.Position;
            for (int v = 0; v < joined.Count; v++)
            {
                var viewer = joined[v];
                if (viewer.ConnectionId == subject.ConnectionId || HiddenFrom(viewer, subject)) // #3905: over there, unseen from here
                {
                    continue;
                }

                if (WrapDistSq(subjectPos, viewer.State.Position) > aoiSq[v])
                {
                    continue; // out of this viewer's area of interest
                }

                if (subject.Sync.PresenceSentTo.TryGetValue(viewer.ConnectionId, out var last)
                    && last.Hash == hash && beat - last.Beat < PresenceKeepAliveBeats)
                {
                    continue; // unchanged and recent — the client keeps rendering the pose it has
                }

                if (_objectTransport != null)
                {
                    _objectTransport.SendMessage(viewer.ConnectionId, presence, DeliveryMode.Sequenced); // #1531
                }
                else
                {
                    payload ??= NetCodec.Encode(presence);
                    SendEncoded(viewer.ConnectionId, payload, DeliveryMode.Sequenced); // #1534: never behind a chunk resend
                }

                subject.Sync.PresenceSentTo[viewer.ConnectionId] = (hash, beat);
            }

            if (subject.Sync.PresenceSentTo.Count >= joined.Count)
            {
                PruneDepartedViewers(subject.Sync.PresenceSentTo, joined); // #3051: trim, never wipe
            }
        }
    }

    /// <summary>Chunks the presence area of interest reaches past a viewer's view distance — a remote avatar walking in
    /// from the fog is already moving when it comes into sight.</summary>
    private const int PresenceAoiMarginChunks = 4;

    /// <summary>Reused per beat by <see cref="PresenceAoiSquares"/> (one entry per joined player, in the list's order).</summary>
    private double[] _presenceAoiSq = System.Array.Empty<double>();

    /// <summary>
    /// #3213: how far (squared, blocks) each of <paramref name="viewers"/> is told about other players: their OWN view
    /// distance as they stream it (<see cref="EffectiveViewRadius"/>, never less than the host's), plus
    /// <see cref="PresenceAoiMarginChunks"/>. It used to be the host's view distance for everyone — a desktop client at
    /// 8–16 chunks renders terrain out to 160–288 blocks, and other players froze or vanished there while still in plain
    /// sight beyond the host default's 128. Entry <c>i</c> belongs to <c>viewers[i]</c>; O(players) per beat.
    /// </summary>
    private double[] PresenceAoiSquares(List<PlayerSession> viewers)
    {
        if (_presenceAoiSq.Length < viewers.Count)
        {
            _presenceAoiSq = new double[viewers.Count];
        }

        for (int i = 0; i < viewers.Count; i++)
        {
            int chunks = System.Math.Max(_config.ViewDistanceChunks, EffectiveViewRadius(viewers[i]));
            double aoi = (double)(chunks + PresenceAoiMarginChunks) * WorldConstants.ChunkSize;
            _presenceAoiSq[i] = aoi * aoi;
        }

        return _presenceAoiSq;
    }

    /// <summary>#3051: drops the entries of viewers no longer joined in this world. It used to be a wipe above 64
    /// entries, which with 65+ players in a world fired every beat and resent every presence to every viewer. A
    /// change of the joined set already clears every map (<c>PresenceViewerSignature</c>), so this only ever trims
    /// leftovers — the entries of the viewers still here, and with them the send-on-change, survive.</summary>
    private static void PruneDepartedViewers(Dictionary<int, (ulong Hash, int Beat)> sentTo, List<PlayerSession> joined)
    {
        var here = new HashSet<int>();
        foreach (var s in joined)
        {
            here.Add(s.ConnectionId);
        }

        var gone = new List<int>();
        foreach (var conn in sentTo.Keys)
        {
            if (!here.Contains(conn))
            {
                gone.Add(conn);
            }
        }

        foreach (var conn in gone)
        {
            sentTo.Remove(conn);
        }
    }
}
