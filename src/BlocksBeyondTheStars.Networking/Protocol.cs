// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking;

/// <summary>Shared protocol constants for client/server compatibility.</summary>
public static class Protocol
{
    /// <summary>Bumped whenever the wire format or message set changes incompatibly.
    /// v2: ChunkDataMessage carries the run-length-encoded BlocksRle payload (older clients
    /// cannot decode it, so the join-time version check keeps them off newer servers).
    /// v3: the pixel-payload alphabet widened from hex to base32 (#899 — a 32-colour palette). An older
    /// server charset-checks against hex and would drop a face/body painting/block design containing any
    /// of the new symbols WITHOUT telling anyone; refusing the join says so plainly instead.
    /// v4 (#1533/#1535): MessagePack bodies above NetCodec.CompressionMinLengthBytes are LZ4 block arrays — a
    /// v3 reader hands the LZ4 ext block to the plain formatter and silently drops every entity list and
    /// chunk; and InventoryUpdate.BlueprintsUnchanged lets the server omit the unlocked-blueprint list, which
    /// a v3 client would read as "no blueprints" and grey out its whole tech tree.
    /// v5 (#1534): chunks and block changes travel as DeliveryMode.ReliableOrderedBulk — a second LiteNetLib
    /// channel (ChannelsCount = 2 on both peers; a v4 peer drops channel-1 packets) — so a lost chunk fragment
    /// no longer stalls presence, creatures and chat behind its resend. ChunkDataMessage, BlockChanged,
    /// WorldReset and JoinAccepted carry a WorldId, which lets the client order the two channels: world-stream
    /// messages of a world it has not been told about yet wait, those of the world it just left are dropped.
    /// v6 (#1821): FarTerrainTileRequest / FarTerrainTile — the far view asks the server for the persisted builds
    /// (cities, settlements, player builds) of distant tiles; a v5 server cannot decode the request.
    /// v7 (#2045): the Crystal Net — CrystalNetList / CrystalDeviceList / SetCrystalDeviceIntent / SoundFx, and
    /// NetDoor carries a Mode (normal / locked / held open); a v6 peer cannot decode the new lists.
    /// v8 (#2113): the monorail — RailList / TrainList / EnterTrainIntent / ExitTrainIntent / SetTrainIntent /
    /// StowTrainIntent, MoveIntent and PlayerPresence carry a moving frame (train + local offset) and
    /// PlayerStateUpdate the ridden train; a v7 client drops every rail line and train and would draw a rider at
    /// the wagon's origin instead of inside it.
    /// v9 (#2222): the bio lab added blocks. Chunks carry raw numeric block ids and the ids follow the sorted
    /// block keys, so a v8 client would draw every block behind the new keys as its neighbour. From v9 on the join
    /// carries a content fingerprint (JoinRequest / JoinAccepted.ContentFingerprint — the hash of the block
    /// palette) that both sides compare, so a later block addition needs no bump of its own; this bump keeps the
    /// clients released before the fingerprint off newer servers through the version check they already have.
    /// v10 (#2251): Crystal Net 2 — LiftList (the lifts), CrystalDeviceDelta (devices sent as changes), the Crystal Net
    /// lists and the device intent carry a frame (a ship's store id, empty = the world), PlaceBlockIntent a device
    /// direction (six ways); a v9 client could not decode the new lists and would never see a lift or a ship's net.
    /// v11 (#2289/#2293/#2296): the suit has eleven equipment slots (four module slots) — a v10 client sizes its worn row
    /// for nine and would lose the pieces in slots 9 and 10; EquipItemIntent.FromCargo wears a piece straight from the
    /// hold, which a v10 server would read as the backpack slot of the same index and put on the wrong item; and
    /// SetGlidingIntent / PlayerPresence.Gliding carry the glider.
    /// v12 (#3612): a structure design too big for one message (a giant wreck's hull) travels in PARTS of one
    /// SpaceShipDesign.Serial (PartIndex / PartCount) that the client joins (Client.Core.SpaceDesignAssembler) — a v11 client
    /// takes every part for the whole design and draws only the last one; and a station's mined or placed cell reaches the
    /// pilots outside as a StructureBlockChanged carrying its dye, glow and shape instead of a whole design, which a v11
    /// client meshes plain. Refusing the join tells such a player to update instead.
    /// v13 (#4139): block paint designs are 64×64 (4096 symbols) besides the legacy 32×32, and the join-time
    /// PaintDesignList comes in several parts. A v12 server length-checks for 1024 and would drop a 64×64 design
    /// WITHOUT telling anyone, and a v12 client ignores any other length and shows such a block unpainted — the
    /// silent loss version 3 was introduced against; refusing the join says "update" instead.
    /// v14 (epic #4243): credits. Vendors sell and buy for credits through MarketQuoteIntent / MarketTradeIntent instead of
    /// bartering through market recipes, which are gone from the data. A v13 client would open a vendor and find nothing
    /// to trade (its list is built from recipes), and a v13 server knows neither the wallet nor the new intents; refusing
    /// the join says "update" instead.
    /// v15 (#4334): the form index in the shape descriptor has 8 bits — bits 2..7 plus bits 30..31 on top, the cell of a
    /// multi-block form shrinks to bits 27..29 — so a world holds 128 player forms (19..60 and 64..149) and built-in forms
    /// can live at 150..255; the join-time CustomShapeList may come in parts. A v14 peer would read a form of 64 or more
    /// as a different form in a different cell and drop its registry entry; refusing the join says "update" instead.</summary>
    public const int Version = 15;

    /// <summary>The join refusal both sides use when the content fingerprints differ or one is missing (#2222):
    /// the server sends it as the <c>JoinRejected</c> reason, the client raises the same reason itself when the
    /// server's fingerprint does not match its own. A locale-key token — the client shows the text in the
    /// player's language ("please update").</summary>
    public const string ContentMismatchReason = "@srv.join.content_mismatch";

    public const int DefaultGameplayPort = 31415;
    public const int DefaultAdminPort = 31416;

    /// <summary>Longest player name the server keeps on join (anything longer is truncated, control characters
    /// stripped). Client name fields cap their input at this so the name a player typed — and stored in the
    /// settings — is the identity the server actually uses (#1368).</summary>
    public const int MaxPlayerNameLength = 24;
}

/// <summary>Network delivery guarantees, mapped onto transport channels.</summary>
public enum DeliveryMode
{
    /// <summary>Guaranteed, in-order delivery — for actions and world deltas.</summary>
    ReliableOrdered,

    /// <summary>Best-effort, may drop/reorder — for frequent position updates.</summary>
    Unreliable,

    /// <summary>Guaranteed, in-order delivery on its OWN queue (#1534): the world stream (chunks, block changes)
    /// stays ordered against itself but a lost chunk fragment no longer holds back everything else. Transports
    /// without channels treat it exactly as <see cref="ReliableOrdered"/>.</summary>
    ReliableOrderedBulk,

    /// <summary>Best-effort, never duplicated, arrives in order (an older packet behind a newer one is dropped)
    /// — for the presence beat (#1534): a lost fragment of a chunk on the reliable stream no longer holds every
    /// avatar pose behind its resend round trip. Transports without the distinction treat it as reliable.</summary>
    Sequenced,
}
