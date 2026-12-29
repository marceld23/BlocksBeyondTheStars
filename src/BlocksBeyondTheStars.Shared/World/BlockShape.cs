// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The geometric FORM a placed building block renders + collides as. Like the dye tint, a shape is a
/// per-voxel modifier (stored alongside the block id), not a separate block type — the same material can
/// be placed as a cube, a sphere, a ramp, … The crafted item carries only the shape index in its key
/// (e.g. <c>"stone#s05"</c>); the placement ORIENTATION is decided from the player's facing at place time
/// and stored together with the shape in the per-voxel descriptor (see <see cref="ShapeCode"/>).
/// <see cref="Cube"/> (0) is the default — an unshaped, ordinary full block.
/// </summary>
public enum BlockShape : byte
{
    Cube = 0,
    Slab = 1,     // bottom half-height box
    Pyramid = 2,  // square base tapering to an apex (flat side down)
    Dome = 3,     // half-sphere (flat side down)
    Sphere = 4,   // full ball centred in the cell
    Ramp = 5,     // wedge: a sloped face from floor on one edge up to full height on the opposite edge
    Stairs = 6,   // two-step staircase rising along the facing axis
    Cone = 7,     // circular base tapering to an apex
    Cylinder = 8, // circular column, full height
    Panel = 9,    // thin quarter-height plate (floor/ceiling trim)
    Post = 10,    // slim square column centred in the cell (pillars, railings)
    Beam = 11,    // horizontal square bar spanning the cell (structural frames), yaw-oriented
    LowRamp = 12, // half-height wedge — a gentle incline (yaw-oriented like Ramp)
    QuarterCube = 13, // small 0.5³ cube in a cell corner (micro-detail; full orientation reaches all 8 corners)

    // Furniture forms (#805): every shapeable material can be formed into these, so a wooden and an
    // iron table are the SAME shape on different materials — no per-material block ids needed.
    Table = 14,   // full-cell top plate on four corner legs
    Chair = 15,   // seat + backrest (backrest toward +Z, yaw-oriented like Ramp/Stairs)
    Fence = 16,   // two posts + two full-width rails along X (yaw-oriented like Beam); rails meet across cells
    Sheet = 17,   // ultra-thin 1/16 plate (rugs, veneers) — the Panel's little sibling
    Pot = 18,     // small centred planter box with a rim (bowls, pots)

    // More furniture (#1846), allocated TOP-DOWN from the old 6-bit ceiling: player-designed forms are persisted
    // BY INDEX from ShapeCode.FirstCustom (19) upward, so appending 19, 20, … here would silently rename every
    // saved custom form. The two bed halves are STAMPED by the server on a placed bed, never chosen by the
    // player (they are not in the Shape picker); the bench is. Since #4334 the form field has 8 bits: newer
    // built-ins take the reserve at the top (ShapeCode.FirstReservedBuiltIn .. 255), handed out from 255 downward.
    BedFoot = 61, // foot half of the two-cell bed: mattress + footboard at local +Z (yaw-oriented like BedHead)
    BedHead = 62, // head half of the two-cell bed: mattress + pillow + headboard at local −Z; the foot lies at +Z
    Bench = 63,   // full-width seat + low full-width backrest toward +Z (yaw-oriented like Chair); benches join

    // Small ship parts drawn from 8³ bitmaps (#4765, BuiltInBitmapForms). Vent, antenna, pipe and light rest on a face.
    RunningLight = 239, // a flat dark housing with a glowing strip between two end caps
    PipeRun = 240,      // a round pipe along X on two feet, open to both cell sides, so pipes in a row are one pipe
    Antenna = 241,      // a foot, a short mast and a fork of two thin rods
    GunMuzzle = 242,    // the end of a barrel: the tube, then a square muzzle with a dark bore toward local +Z
    GunBarrel = 243,    // a dark collar at local −Z and a round barrel along Z over the whole cell
    HullVent = 244,     // a full plate with a rim and dark slits between three slats

    // The two corners of a ring of ramps (#4762), smooth like the ramp and yaw-oriented like it. They join a Ramp edge to
    // edge: every side of the cell they touch is a full square, a ramp's side triangle or open.
    InnerCornerRamp = 245, // low only over the (−X,−Z) corner: height = max(x, z); two full walls toward +X and +Z
    CornerRamp = 246,      // high only over the (+X,+Z) corner: height = min(x, z)

    // Furniture drawn from 8³ bitmaps (#4336, BuiltInBitmapForms), from the built-in reserve, handed out from 255 downward.
    // Backrest, back panel or wall side toward +Z like the chair; all yaw-oriented.
    WindowFrame = 247, // a frame around an open middle in the plane across the cell, with a sill
    Trough = 248,      // a low planter box over the full width; neighbours join into one long box
    Counter = 249,     // a full-width body on a set-back plinth under a top that overhangs at the front
    Bookcase = 250,    // full height: side walls, back panel, three boards
    Shelf = 251,       // two half-deep boards on small brackets against the back wall
    Stool = 252,       // a small seat on a post with a foot
    SofaRight = 253,   // the bench's seat and backrest with one armrest at the right end (seen from the front)
    SofaLeft = 254,    // the same with the armrest at the left end; benches go in between
    Armchair = 255,    // seat, backrest and two armrests
}

/// <summary>What the furniture forms mean to gameplay (#806 sitting, #1846 the two-cell bed): the one place
/// that knows which forms are seats and how the two bed halves find each other, shared by the client (sit on
/// E, stand up when the seat vanishes) and the server (place/mine the bed as a pair).</summary>
public static class FurnitureShapes
{
    /// <summary>True when a cell of this form can be sat on (E while aiming at it): the chair, the bench and the seats among
    /// the bitmap forms (armchair, both sofa ends, stool — #4336).</summary>
    public static bool IsSeat(int shapeIndex)
        => shapeIndex == (int)BlockShape.Chair || shapeIndex == (int)BlockShape.Bench
           || BuiltInBitmapForms.Of(shapeIndex) is { IsSeat: true };

    /// <summary>Every seat form, for the readers that ask the block store for seats by form index (the base index) —
    /// the same forms <see cref="IsSeat"/> accepts, so the two can never drift apart.</summary>
    public static IReadOnlyList<int> SeatForms { get; } = SeatFormList();

    private static int[] SeatFormList()
    {
        var seats = new List<int> { (int)BlockShape.Chair, (int)BlockShape.Bench };
        seats.AddRange(BuiltInBitmapForms.Seats);
        return seats.ToArray();
    }

    /// <summary>#3475: the heading (Unity yaw degrees: 0 = +Z, 90 = +X) of someone sitting on a chair or bench — away from
    /// its backrest, which stands toward the form's local +Z after its yaw (<see cref="ShapeCode.YawDirection"/>). False
    /// for any other form.</summary>
    public static bool TrySeatFacingYawDegrees(int descriptor, out float yawDegrees)
    {
        yawDegrees = 0f;
        if (!IsSeat(ShapeCode.ShapeOf(descriptor)))
        {
            return false;
        }

        var (x, z) = ShapeCode.YawDirection(ShapeCode.OrientationOf(descriptor));
        yawDegrees = (x, z) switch
        {
            (0, 1) => 180f, // backrest toward +Z: facing −Z
            (-1, 0) => 90f, // backrest toward −X: facing +X
            (0, -1) => 0f,  // backrest toward −Z: facing +Z
            _ => 270f,      // backrest toward +X: facing −X
        };
        return true;
    }

    /// <summary>The working bed's block key: the home spawn, the rest heal, a settler's home and an NPC's sleeping place all go
    /// by this block id.</summary>
    public const string BedKey = "bed";

    /// <summary>
    /// The bed of a ruin or a wreck (terrain generation 44, <see cref="WorldDescription.AbandonedBedsGeneration"/>): the
    /// working bed's look (its faces show the <see cref="BedKey"/> tile, in the same two-cell forms) but a block of its own,
    /// so no bed rule ever sees it — nobody can make a home there, rest there, and no settler or sleeper is drawn to it.
    /// Never crafted or placed by a player; mined, it yields a plain bed.
    /// </summary>
    public const string AbandonedBedKey = "bed_abandoned";

    /// <summary>Whether the block is a bed of either kind — the forms, the pair that falls as one piece, the stripped drop.</summary>
    public static bool IsBedBlockKey(string? blockKey) => blockKey is BedKey or AbandonedBedKey;

    /// <summary>True when the form is one half of the two-cell bed.</summary>
    public static bool IsBedHalf(int shapeIndex)
        => shapeIndex == (int)BlockShape.BedHead || shapeIndex == (int)BlockShape.BedFoot;

    /// <summary>
    /// The horizontal step from a bed half to its partner cell, read from the half's packed descriptor: the
    /// head's foot lies where its local +Z points after the yaw (<see cref="ShapeCode.YawDirection"/>), the
    /// foot's head the opposite way. False for anything that is not a bed half (the legacy one-cell bed
    /// included — it has no partner).
    /// </summary>
    public static bool TryBedPartnerOffset(int descriptor, out int dx, out int dz)
    {
        int shape = ShapeCode.ShapeOf(descriptor);
        if (!IsBedHalf(shape))
        {
            dx = dz = 0;
            return false;
        }

        var (x, z) = ShapeCode.YawDirection(ShapeCode.OrientationOf(descriptor));
        int sign = shape == (int)BlockShape.BedHead ? 1 : -1;
        dx = x * sign;
        dz = z * sign;
        return true;
    }

    /// <summary>The packed descriptor of the OTHER half of a bed: same yaw and up-face, the complementary form,
    /// no paint (the design rides on the item, not on the stamped halves). 0 for a non-bed descriptor.</summary>
    public static int BedPartnerDescriptor(int descriptor)
    {
        int shape = ShapeCode.ShapeOf(descriptor);
        if (!IsBedHalf(shape))
        {
            return 0;
        }

        int other = shape == (int)BlockShape.BedHead ? (int)BlockShape.BedFoot : (int)BlockShape.BedHead;
        return ShapeCode.Pack(other, ShapeCode.OrientationOf(descriptor), ShapeCode.UpFaceOf(descriptor));
    }
}

/// <summary>How much of the orientation a prop's rotate-key cycle may reach (#909). The cycle the player
/// walks must promise exactly what the placement will honour — offering a tip the server pins back to +Y,
/// or four quarter turns of a square plate nobody can tell apart, is worse than offering nothing.</summary>
public enum PropOrientation : byte
{
    /// <summary>Not a stamped prop — the item places a plain cube (or no block at all).</summary>
    None = 0,

    /// <summary>Quarter turns only; the up-face stays +Y (bed/campfire/rug/pot — a tipped bed would break
    /// its sit/heal/warmth checks).</summary>
    YawOnly = 1,

    /// <summary>The full 24 orientations, exactly like a shaped building block (the crafted staircase).</summary>
    Full = 2,

    /// <summary>The ladder's own five states: the four walls it can hug, plus free-standing. Yaw is
    /// meaningless (its plate is a square <see cref="BlockShape.Panel"/>) and the two vertical up-faces are
    /// the two a ladder has no use for.</summary>
    LadderMount = 3,

    /// <summary>The torch and the lantern (#2683): the block face they were placed against is the whole choice — a
    /// wall, the floor or (the lantern only) the ceiling, see <see cref="PropShapes.LightForm"/>. Nothing to cycle:
    /// the rotate key offers no states, so a held light is not "rotatable".</summary>
    LightMount = 4,
}

/// <summary>
/// The default FORM a prop block is stamped with on placement (#804/#807/#809, #909), so it reads as its
/// silhouette without the player using the Shape action. Shared between the server (stamp on place, strip
/// from the mined drop) and the client (the rotate key + placement ghost must treat these items as
/// rotatable even though their item key carries no shape suffix).
/// </summary>
public static class PropShapes
{
    /// <summary>The default shape index for a prop block key, or 0 (plain cube) for everything else.
    /// The ladder's default is its wall plate; see <see cref="LadderFreeStanding"/> for the other form it
    /// can be stamped with.</summary>
    public static int DefaultPlaceShape(string blockKey) => blockKey switch
    {
        "bed" => (int)BlockShape.BedHead,     // the head half; the server stamps the foot on the next cell (#1846)
        FurnitureShapes.AbandonedBedKey => (int)BlockShape.BedHead, // a ruin's bed: head + foot like the working bed
        "campfire" => (int)BlockShape.Slab,
        "campfire_off" => (int)BlockShape.Slab, // #2261: the unlit twin keeps the campfire's form
        "rug" => (int)BlockShape.Sheet,
        "flower_pot" => (int)BlockShape.Pot,
        "diya_lamp" => (int)BlockShape.Pot,    // #3024: the festivals' small clay oil lamp sits on the flower pot's form
        "ladder" => (int)BlockShape.Panel,     // thin plate hugging a wall (#803 meshed this, #909 stores it)
        "stairs" => (int)BlockShape.Stairs,    // the crafted staircase used to place as a full cube (#909)
        "stretcher" => (int)BlockShape.Table,  // the doctor's stretcher (2026-09): a flat top on legs
        "trapdoor" => (int)BlockShape.Panel,   // #2264: a hatch plate at the TOP of its cell (see TrapdoorClosed)
        _ => 0,
    };

    /// <summary>The props a save may hold as a plain cube nobody ever meant: placing one always stamps its form, none of them can
    /// be shaped, but a builder of the world once forgot it. Cities built before v2026.12.20 stored their flower pots that way
    /// (#4462, #4572), the lodges in the wild their campfire (#4721).</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<string> HealedWhenStored = new[] { "flower_pot", "campfire", "campfire_off" };

    /// <summary>#4572: the form (packed, as a cell keeps it) a STORED cell takes: a prop of <see cref="HealedWhenStored"/> without
    /// a form gets the one its placement gives it. Every other prop keeps what the save says — a rug laid into a floor and the
    /// beds of a giant wreck in a world older than the abandoned beds are plain cubes on purpose.</summary>
    public static int StoredShape(string? blockKey, int shape)
        => shape == 0 && (blockKey is "flower_pot" or "campfire" or "campfire_off") ? ShapeCode.Pack(DefaultPlaceShape(blockKey), 0) : shape;

    /// <summary>#2264: the closed trapdoor — a panel flipped to the top of its cell (up-face −Y), flush with the floor it
    /// is built into; <paramref name="yaw"/> remembers the hinge side (the geometry yaw whose local +Z is the hinge).</summary>
    public static int TrapdoorClosed(int yaw) => ShapeCode.Pack(BlockShape.Panel, yaw & 3, 1);

    /// <summary>#2264: the open trapdoor — the same panel folded up against its hinge side (an up-face pointing away from
    /// that wall, like a ladder's plate), so the rest of the cell is open to fall or climb through.</summary>
    public static int TrapdoorOpen(int closedDescriptor)
    {
        var (x, z) = ShapeCode.YawDirection(ShapeCode.OrientationOf(closedDescriptor));
        int upFace = (x, z) switch
        {
            (1, 0) => 3,  // hinge on +X: the plate hugs the +X wall, its up-face points −X
            (-1, 0) => 2,
            (0, -1) => 4,
            _ => 5,       // hinge on +Z
        };
        return ShapeCode.Pack(BlockShape.Panel, ShapeCode.OrientationOf(closedDescriptor), upFace);
    }

    /// <summary>#2264: back from an open trapdoor's descriptor to its closed one (the yaw rides along unchanged).</summary>
    public static int TrapdoorClosedFrom(int anyDescriptor) => TrapdoorClosed(ShapeCode.OrientationOf(anyDescriptor));

    /// <summary>The form a ladder takes when it hugs no wall: a slim pole through the cell. The mesher has
    /// always drawn a free-standing ladder this way; since #909 the choice can also be stored.</summary>
    public const int LadderFreeStanding = (int)BlockShape.Post;

    /// <summary>The one-cell bed every bed was before #1846: the form old saves still carry, and the one a
    /// cramped procedural room falls back to. Station templates and settlement modules carry authored head/foot
    /// pairs instead, and a ship cabin with no free cell beside its quarters keeps the marker's single cell
    /// (#1941). Still a bed for the home spawn and the heal check (those go by block id), still stripped from
    /// the mined drop.</summary>
    public const int BedSingleCell = (int)BlockShape.Slab;

    /// <summary>How far this prop's placement orientation may be steered.</summary>
    public static PropOrientation OrientationOf(string blockKey) => blockKey switch
    {
        "ladder" => PropOrientation.LadderMount,
        "stairs" => PropOrientation.Full,
        "torch" or "lantern" or "torch_off" or "lantern_off" => PropOrientation.LightMount, // #2683
        _ => DefaultPlaceShape(blockKey) != 0 ? PropOrientation.YawOnly : PropOrientation.None,
    };

    /// <summary>True when <paramref name="shape"/> is a form the SERVER stamps on this block key rather than
    /// player data. Such a form is stripped from the mined drop so it stacks with freshly crafted items —
    /// which matters most for the ladder, whose two forms (wall plate / free-standing pole) would otherwise
    /// split the stack into two item keys that both place as a plate anyway.</summary>
    public static bool IsStampedForm(string blockKey, int shape)
        => shape != 0
           && (shape == DefaultPlaceShape(blockKey)
               || (shape == LadderFreeStanding && blockKey == "ladder")
               // A bed's foot half and the legacy one-cell bed both drop as a plain "bed" (#1846) — a ruin's bed too.
               || (FurnitureShapes.IsBedBlockKey(blockKey) && (shape == (int)BlockShape.BedFoot || shape == BedSingleCell))
               // A torch or lantern on a wall, standing or hanging drops as the plain light (#2683).
               || (shape == LightMountShape && IsLightMountKey(blockKey)));

    /// <summary>The form + up-face a ladder is stamped with for a chosen mount face: an up-face pointing away
    /// from one of the four walls keeps the plate, anything else (no wall to hug) becomes the pole. Server and
    /// client run this same function so the placement ghost cannot promise the wrong silhouette.</summary>
    public static (int Shape, int UpFace) LadderForm(int upFace)
        => upFace >= 2 && upFace <= 5
            ? (DefaultPlaceShape("ladder"), upFace)
            : (LadderFreeStanding, ShapeCode.UpPlusY);

    /// <summary>
    /// Picks the wall a ladder hugs when the player let placement decide: the wall they aimed at wins
    /// (<paramref name="clickedFace"/>, -1 = none), otherwise the first one in <see cref="ShapeCode.WallFaces"/>
    /// order — the heuristic the mesher has used since #803, kept so a ladder placed by an old client, by
    /// worldgen or inside a ship layout lands exactly where it always did. Returns <see cref="ShapeCode.UpPlusY"/>
    /// when there is no wall at all, which <see cref="LadderForm"/> turns into the free-standing pole.
    /// <paramref name="hasWall"/> answers "is the cell on the far side of this up-face a wall the plate can
    /// hang on" for one of the four horizontal up-faces.
    /// </summary>
    public static int DeriveLadderMount(System.Func<int, bool> hasWall, int clickedFace)
    {
        if (hasWall is null)
        {
            return ShapeCode.UpPlusY;
        }

        if (clickedFace >= 2 && clickedFace <= 5 && hasWall(clickedFace))
        {
            return clickedFace;
        }

        foreach (int face in ShapeCode.WallFaces)
        {
            if (hasWall(face))
            {
                return face;
            }
        }

        return ShapeCode.UpPlusY;
    }

    // --- Torches and lanterns on walls and ceilings (#2683) ---
    // "When it is placed on a wall it should hang on the wall!" A light used to store no mount, so the mesher stood
    // every torch upright in the middle of its cell — one placed against a cave wall at head height floated in the
    // air. Like the ladder (#909), the face the player clicked is now stamped into the descriptor: the form index is
    // LightMountShape and the up-face says where the light is fixed (it points AWAY from that block, the way a
    // shape's up-face always does). A light without that form — placed before #2683, by worldgen, or by a client that
    // sent no face — stays exactly what it was: upright, with the old support reading.

    /// <summary>#2683: the form index a stamped torch or lantern carries. A slim <see cref="BlockShape.Post"/>, so a
    /// reader that knows nothing of the light path (a building-shape mesher, a footing rule) sees a thin stick, never a
    /// building form; the light's own mesher path draws it before any shaped-block code is reached.</summary>
    public const int LightMountShape = (int)BlockShape.Post;

    /// <summary>#2683: what <see cref="LightForm"/> answers for a light that cannot go where it was aimed — a torch
    /// against a ceiling (a flame would scorch it; the lantern hangs there on its chain).</summary>
    public const int LightRefused = -1;

    /// <summary>The torch and the lantern, lit or switched off by the Crystal Net (#2520) — the lights that mount on a
    /// face (#2683).</summary>
    public static bool IsLightMountKey(string? blockKey) => blockKey is "torch" or "lantern" or "torch_off" or "lantern_off";

    /// <summary>The lantern, lit or unlit — the one light that may hang from a ceiling (#2683).</summary>
    public static bool IsLanternKey(string? blockKey) => blockKey is "lantern" or "lantern_off";

    /// <summary>
    /// #2683: the descriptor a torch or lantern is stamped with when it is placed against <paramref name="clickedFace"/>
    /// — the up-face pointing from the block the player clicked into the placed cell, i.e. away from the support (the
    /// same value <see cref="ShapeCode.FaceFromDirection"/> gives for the step from the aimed block to the filled
    /// cell). <paramref name="holds"/> answers whether the block on the far side of an up-face can hold a light
    /// (<see cref="HoldsLight"/>). Server and client run this one function, so the placement ghost cannot promise a
    /// form the server then stamps differently.
    /// <list type="bullet">
    /// <item>a wall (2..5), the floor (0) or — the lantern only — the ceiling (1) that holds: that mount;</item>
    /// <item>a torch against a ceiling that holds: <see cref="LightRefused"/>;</item>
    /// <item>no face, or one whose block cannot hold a light (a plant, another torch, water): 0 — the unstamped light,
    /// upright as it always was.</item>
    /// </list>
    /// </summary>
    public static int LightForm(string blockKey, int clickedFace, System.Func<int, bool>? holds)
    {
        if (!IsLightMountKey(blockKey) || !ShapeCode.IsValidUpFace(clickedFace) || holds is null || !holds(clickedFace))
        {
            return 0;
        }

        if (clickedFace == 1 && !IsLanternKey(blockKey))
        {
            return LightRefused;
        }

        return ShapeCode.Pack(LightMountShape, 0, clickedFace);
    }

    /// <summary>#2683: the face a stamped torch or lantern is fixed to, as an up-face — 0 standing on the floor, 2..5 on
    /// a wall (the wall lies at the opposite offset), 1 hanging from the ceiling (a lantern) — or -1 for a light with no
    /// stamped form, which stands upright and keeps the old support reading. -1 for anything that is not a light.</summary>
    public static int LightMountOf(string? blockKey, int descriptor)
        => IsLightMountKey(blockKey) ? LightMountOf(descriptor, IsLanternKey(blockKey)) : -1;

    /// <summary>#2683: <see cref="LightMountOf(string?, int)"/> for a cell already known to hold a light (the mesher
    /// knows the block by its trait flags); <paramref name="lantern"/> says whether it may hang. A torch descriptor
    /// claiming the ceiling (a forged blueprint) reads as unstamped.</summary>
    public static int LightMountOf(int descriptor, bool lantern)
    {
        if (ShapeCode.ShapeOf(descriptor) != LightMountShape)
        {
            return -1;
        }

        int face = ShapeCode.UpFaceOf(descriptor);
        return !ShapeCode.IsValidUpFace(face) || (face == 1 && !lantern) ? -1 : face;
    }

    /// <summary>#2683: whether a block can hold a torch or lantern fixed to it — something solid a body would bump
    /// into: not air or a fluid, and not another slim prop (a plant, a torch, a ladder, a fire). The same reading the
    /// server's support rule has used since #2532 for "a wall that could be holding this torch".</summary>
    public static bool HoldsLight(Definitions.BlockDefinition? def)
        => def is not null && def.Solid && !def.Liquid && def.Key is not ("water" or "lava")
           && !Definitions.WalkThroughBlocks.IsProp(def.Key);
}

/// <summary>
/// Packs/unpacks the per-voxel SHAPE DESCRIPTOR: a single int carrying
/// <list type="bullet">
/// <item>bits 0..1 — the yaw orientation (0..3);</item>
/// <item>bits 2..7 — the LOW six bits of the form index;</item>
/// <item>bits 8..10 — the "up-face" (which cube face the shape's local +Y points to, 0..5);</item>
/// <item>bits 11..26 — the paint design id (<see cref="DesignOf"/>);</item>
/// <item>bits 27..29 — the cell of a form over several blocks (<see cref="CellOf"/>);</item>
/// <item>bits 30..31 — the two HIGH bits of the form index (#4334), so the form has 8 bits: 0..255.</item>
/// </list>
/// Stored in the chunk modifier store, persisted, and sent over the wire as one value, mirroring how the dye tint
/// travels as one int. Together up-face × yaw give the full 24 cube orientations. With a form of 64 or more bit 31
/// can be set, so a descriptor may be NEGATIVE as an int: "no shape" is <c>== 0</c>, never <c>&lt;= 0</c>.
/// BACKWARD-COMPATIBLE: every field was added on top of the ones before, and bits 30..31 were 0 in every descriptor
/// written before #4334 (a form had at most eight cells, so the old 4-bit cell field never reached bit 30) → old
/// descriptors read exactly as they always did, no save/wire migration. Symmetric shapes (sphere, dome, cube) ignore
/// orientation entirely; ramps/stairs/wedges/corners use it.
/// </summary>
public static class ShapeCode
{
    /// <summary>One past the LOW built-in range of <see cref="BlockShape"/> (0..18, <see cref="BlockShape.Cube"/>
    /// included) — the first index handed to player-designed forms, which is why it must never grow (#1846):
    /// newer built-ins live at the top of the field instead, see <see cref="FirstHighBuiltIn"/> and
    /// <see cref="FirstReservedBuiltIn"/>.</summary>
    public const int Count = 19;

    /// <summary>First index of the HIGH built-in range (<see cref="BlockShape.BedFoot"/> .. <see cref="BlockShape.Bench"/>),
    /// allocated top-down from the old 6-bit ceiling so saved custom-form ids stay where they are (#1846).</summary>
    public const int FirstHighBuiltIn = (int)BlockShape.BedFoot;

    /// <summary>Last index of the high built-in range (61..63) — the old 6-bit ceiling.</summary>
    public const int LastHighBuiltIn = 63;

    /// <summary>Largest form index the 8-bit form field holds (#4334).</summary>
    public const int MaxShapeIndex = 0xFF;

    /// <summary>First index of the RESERVE for future built-in forms (#4334): 150..255, handed out from
    /// <see cref="MaxShapeIndex"/> downward. A reserved index counts as built-in only once it is listed in
    /// <see cref="DefinedReservedForms"/>; until then a descriptor naming it is a plain cube everywhere.</summary>
    /// <remarks>The client's vehicles number a few forms of their own from this end (<c>VehicleForms</c>, #4771). They never leave the
    /// client; a new form of the game keeps taking the highest free index.</remarks>
    public const int FirstReservedBuiltIn = 150;

    /// <summary>Last index of the reserve for future built-in forms.</summary>
    public const int LastReservedBuiltIn = MaxShapeIndex;

    /// <summary>The reserved indices (<see cref="FirstReservedBuiltIn"/>..<see cref="LastReservedBuiltIn"/>) that name a
    /// built-in form in this build, highest first: the bitmap forms of <see cref="BuiltInBitmapForms"/> (#4336, #4765) and
    /// the smooth <see cref="BlockShape.CornerRamp"/> and <see cref="BlockShape.InnerCornerRamp"/> (#4762). An index
    /// not listed here is neither built-in nor a player form, so every reader treats it as an unknown form (a plain cube).</summary>
    private static readonly int[] DefinedReservedForms = ReservedForms();

    private static int[] ReservedForms()
    {
        var forms = new List<int>(BuiltInBitmapForms.Indices()) { (int)BlockShape.CornerRamp, (int)BlockShape.InnerCornerRamp };
        forms.Sort((a, b) => b.CompareTo(a));
        return forms.ToArray();
    }

    /// <summary>True when <paramref name="shapeIndex"/> lies in the reserve for future built-in forms — defined or not.</summary>
    public static bool IsReservedIndex(int shapeIndex)
        => shapeIndex >= FirstReservedBuiltIn && shapeIndex <= LastReservedBuiltIn;

    /// <summary>True when <paramref name="shapeIndex"/> names a built-in form (the cube included): the low
    /// enum range below <see cref="Count"/>, the high range 61..63, or a reserved index this build defines.
    /// Everything else in 0..255 is a player-form slot or an undefined reserved index.</summary>
    public static bool IsBuiltIn(int shapeIndex)
        => (shapeIndex >= 0 && shapeIndex < Count)
           || (shapeIndex >= FirstHighBuiltIn && shapeIndex <= LastHighBuiltIn)
           || (IsReservedIndex(shapeIndex) && System.Array.IndexOf(DefinedReservedForms, shapeIndex) >= 0);

    /// <summary>Every built-in form index except the cube, low range first, then 61..63, then the defined reserved
    /// forms — for tables that must cover all of them (labels, icons) without hard-coding the ranges.</summary>
    public static System.Collections.Generic.IEnumerable<int> BuiltInShapeIndices()
    {
        for (int i = 1; i < Count; i++)
        {
            yield return i;
        }

        for (int i = FirstHighBuiltIn; i <= LastHighBuiltIn; i++)
        {
            yield return i;
        }

        foreach (int i in DefinedReservedForms)
        {
            yield return i;
        }
    }

    /// <summary>The default up-face (local +Y points to world +Y): the original, pre-orientation behaviour.</summary>
    public const int UpPlusY = 0;

    /// <summary>Packs a form index (0..255) + yaw (0..3) + up-face (0..5) into one stored descriptor: the low six form
    /// bits at 2..7, the high two at 30..31 (#4334). Yaw is a quarter-turn count whose world meaning is
    /// <see cref="YawDirection"/>.</summary>
    public static int Pack(int shape, int yaw, int upFace)
        => (((shape >> 6) & 0x3) << 30) | ((upFace & 0x7) << 8) | ((shape & 0x3F) << 2) | (yaw & 0x3);

    /// <summary>Packs a form index (0..255) + a yaw orientation (0..3), up-face defaulting to +Y (compat overload).</summary>
    public static int Pack(int shape, int orientation) => Pack(shape, orientation, UpPlusY);

    /// <summary>Packs a shape + a yaw orientation (0..3), up-face +Y (compat overload).</summary>
    public static int Pack(BlockShape shape, int orientation) => Pack((int)shape, orientation, UpPlusY);

    /// <summary>Packs a shape + yaw + up-face.</summary>
    public static int Pack(BlockShape shape, int yaw, int upFace) => Pack((int)shape, yaw, upFace);

    /// <summary>The form index (0 = cube, 0..255) encoded in a packed descriptor: bits 2..7 plus bits 30..31 on top.</summary>
    public static int ShapeOf(int descriptor) => ((descriptor >> 2) & 0x3F) | (((descriptor >> 30) & 0x3) << 6);

    /// <summary>Returns the descriptor with its form index replaced — yaw, up-face, paint and cell stay.</summary>
    public static int WithShape(int descriptor, int shape)
        => (descriptor & ~(unchecked((int)0xC0000000) | (0x3F << 2))) | (((shape >> 6) & 0x3) << 30) | ((shape & 0x3F) << 2);

    /// <summary>The yaw orientation (0..3) encoded in a packed descriptor.</summary>
    public static int OrientationOf(int descriptor) => descriptor & 0x3;

    /// <summary>The up-face (0..5, which world face local +Y points to) encoded in a packed descriptor.
    /// 0 = +Y (default), 1 = -Y, 2 = +X, 3 = -X, 4 = +Z, 5 = -Z — matching the mesher's face order.</summary>
    public static int UpFaceOf(int descriptor) => (descriptor >> 8) & 0x7;

    /// <summary>True when the descriptor is an ordinary full cube (no custom geometry).</summary>
    public static bool IsCube(int descriptor) => ShapeOf(descriptor) == 0;

    /// <summary>True when <paramref name="shapeIndex"/> names a real (non-cube) BUILT-IN shape we can build.
    /// Player-designed forms live between the two built-in ranges — see <see cref="IsCustomShape"/>.</summary>
    public static bool IsValidShape(int shapeIndex) => shapeIndex > 0 && IsBuiltIn(shapeIndex);

    /// <summary>The world direction a yaw-oriented form's local +Z points to after <paramref name="yaw"/>
    /// quarter-turns — the SAME rotation the client mesher applies to the geometry (<c>BlockShapeGeometry.Yaw</c>:
    /// 0 = +Z, 1 = −X, 2 = −Z, 3 = +X; see also the ramp note in <c>MonumentGenerator</c>). Anything that
    /// reasons about where a form's front/foot/backrest ends up in the world must go through here, or its
    /// idea of the cell and the drawn geometry drift apart by a quarter turn.</summary>
    public static (int X, int Z) YawDirection(int yaw) => (yaw & 3) switch
    {
        1 => (-1, 0),
        2 => (0, -1),
        3 => (1, 0),
        _ => (0, 1),
    };

    /// <summary>
    /// The geometry yaw whose local +Z points where the PLAYER is looking, given the look direction as the
    /// quarter-turn index placement derives from the player's heading (0 = +Z, 1 = +X, 2 = −Z, 3 = −X — the
    /// Unity euler convention). That index is NOT a geometry yaw: the mesher's rotation runs the other way
    /// round for ±X (<see cref="YawDirection"/>), so a form stamped with the raw heading faces the player on
    /// N/S and away on E/W. The two-cell bed (#1846) routes its auto yaw through here so the foot always lands
    /// in the cell the player faces; other yaw-oriented forms keep the raw heading (a separate issue).
    /// </summary>
    public static int YawFacingForward(int headingQuarterTurns) => (headingQuarterTurns & 3) switch
    {
        1 => YawToward(1, 0),
        2 => YawToward(0, -1),
        3 => YawToward(-1, 0),
        _ => YawToward(0, 1),
    };

    /// <summary>The yaw that points a form's local +Z along a unit horizontal step — the inverse of
    /// <see cref="YawDirection"/>. A zero or diagonal step yields 0.</summary>
    public static int YawToward(int dx, int dz) => (dx, dz) switch
    {
        (-1, 0) => 1,
        (0, -1) => 2,
        (1, 0) => 3,
        _ => 0,
    };

    // --- Player-designed forms (#842) ---
    // The form field was 6 bits (0..63) until #4334 and is 8 bits (0..255) since. The values split into:
    //   0..18    built-in forms (frozen)          19..60   player forms (the original slots, ids stay valid)
    //   61..63   built-in: bed foot, bed head, bench   64..149  player forms (#4334)
    //   150..255 reserve for built-in forms, handed out from 255 downward (247..255: the bitmap furniture of #4336,
    //            245 and 246: the corner ramps of #4762, 239..244: the small ship parts of #4765)
    // A custom form rides through crafting, the item key, placing, persistence and mining with no format change
    // whatsoever: it is just another shape index registered per save (see CustomShape + the server registry).

    /// <summary>First shape index handed out to player-designed forms (one past the low built-in range).
    /// Persisted saves store custom forms BY this index, so it is frozen at 19.</summary>
    public const int FirstCustom = Count;

    /// <summary>Last index of the FIRST player-form range (19..60): right below the high built-in range.</summary>
    public const int LastLowCustom = FirstHighBuiltIn - 1;

    /// <summary>First index of the SECOND player-form range (64..149, #4334): right above the high built-ins.</summary>
    public const int FirstHighCustom = LastHighBuiltIn + 1;

    /// <summary>Last index of the second player-form range: right below the reserve for built-in forms.</summary>
    public const int LastHighCustom = FirstReservedBuiltIn - 1;

    /// <summary>How many player-designed forms one save can hold at a time: 42 + 86 = 128.</summary>
    public const int MaxCustomShapes = (LastLowCustom - FirstCustom + 1) + (LastHighCustom - FirstHighCustom + 1);

    /// <summary>True when the index names a player-designed form rather than a built-in one. Says nothing
    /// about whether that form is actually REGISTERED in this save — ask the registry for that.</summary>
    public static bool IsCustomShape(int shapeIndex)
        => (shapeIndex >= FirstCustom && shapeIndex <= LastLowCustom)
           || (shapeIndex >= FirstHighCustom && shapeIndex <= LastHighCustom);

    /// <summary>Every player-form index in the order the server hands them out: 19..60 first, then 64..149.</summary>
    public static System.Collections.Generic.IEnumerable<int> CustomShapeIndices()
    {
        for (int i = FirstCustom; i <= LastLowCustom; i++)
        {
            yield return i;
        }

        for (int i = FirstHighCustom; i <= LastHighCustom; i++)
        {
            yield return i;
        }
    }

    /// <summary>True when the packed descriptor carries a player-designed form.</summary>
    public static bool IsCustomDescriptor(int descriptor) => IsCustomShape(ShapeOf(descriptor));

    /// <summary>True when the form is drawn from an 8³ bitmap: a player-designed form (whose bitmap is in the world's
    /// registry, if it is registered) or a built-in bitmap form (<see cref="BuiltInBitmapForms"/>, #4336, whose bitmap
    /// is built in). Selects the geometry, collider, soft-edge and icon path; says nothing about registration.</summary>
    public static bool IsBitmapForm(int shapeIndex) => IsCustomShape(shapeIndex) || BuiltInBitmapForms.IsDefined(shapeIndex);

    /// <summary>True when <paramref name="shapeIndex"/> can be placed/crafted right now: either a built-in
    /// form, or a custom form that <paramref name="registered"/> confirms exists in this save. Passing a
    /// null predicate rejects every custom id (callers with no registry at hand see built-ins only).</summary>
    public static bool IsPlaceableShape(int shapeIndex, System.Func<int, bool>? registered)
        => IsValidShape(shapeIndex) || (IsCustomShape(shapeIndex) && registered is not null && registered(shapeIndex));

    /// <summary>True when <paramref name="upFace"/> is a valid up-face index (0..5).</summary>
    public static bool IsValidUpFace(int upFace) => upFace is >= 0 and <= 5;

    /// <summary>The unit direction an up-face points in — which is also the direction AWAY from the surface
    /// the shape's base rests on, so the supporting neighbour always sits at the opposite offset.</summary>
    public static (int X, int Y, int Z) FaceDirection(int upFace) => upFace switch
    {
        1 => (0, -1, 0),
        2 => (1, 0, 0),
        3 => (-1, 0, 0),
        4 => (0, 0, 1),
        5 => (0, 0, -1),
        _ => (0, 1, 0),
    };

    /// <summary>The up-face pointing along a unit direction, or -1 for anything that is not one of the six.
    /// Placement uses it to turn "the block face the player clicked" (the step from the aimed cell to the
    /// cell being filled) into the up-face that rests the shape on exactly that face.</summary>
    public static int FaceFromDirection(int dx, int dy, int dz) => (dx, dy, dz) switch
    {
        (0, 1, 0) => 0,
        (0, -1, 0) => 1,
        (1, 0, 0) => 2,
        (-1, 0, 0) => 3,
        (0, 0, 1) => 4,
        (0, 0, -1) => 5,
        _ => -1,
    };

    /// <summary>The four up-faces that lean a shape against a WALL, in the order placement falls back on
    /// when the player expressed no preference (unchanged from the ladder heuristic #803 shipped with).</summary>
    public static System.Collections.Generic.IReadOnlyList<int> WallFaces => WallFaceOrder;

    private static readonly int[] WallFaceOrder = { 2, 3, 4, 5 };

    // --- Paint design reference (bits 11..26) ---
    // Like the up-face field, the design id was added on top of the existing descriptor: bits 11+ were
    // always written as 0, so old saves/wire values read design 0 = "unpainted" → no migration. The id
    // references a world-level paint design (a 64×64 or legacy 32×32 pixel bitmap in the paint_design registry); the
    // bitmap itself never travels per block.

    /// <summary>Largest paint design id that fits the descriptor field (16 bits).</summary>
    public const int MaxDesignId = 0xFFFF;

    /// <summary>The paint design id (0 = unpainted) encoded in a packed descriptor.</summary>
    public static int DesignOf(int descriptor) => (descriptor >> 11) & 0xFFFF;

    /// <summary>Returns the descriptor with its paint design id replaced (0 clears the paint).</summary>
    public static int WithDesign(int descriptor, int designId)
        => (descriptor & ~(0xFFFF << 11)) | ((designId & 0xFFFF) << 11);

    /// <summary>The descriptor with any paint design stripped (what a mined block's drop keeps).</summary>
    public static int WithoutDesign(int descriptor) => WithDesign(descriptor, 0);

    // --- Cell of a form that spans several blocks (bits 27..29, #1961) ---
    // Again added on top: the bits were always written as 0, so every block placed before reads "cell 0" —
    // the anchor, which for a one-block form is the whole form. The field had four bits (27..30) until #4334; a
    // form never had more than CustomShape.MaxCells = 8 cells, so bit 30 was 0 in every save and became the
    // form's bit 6 (see ShapeOf). Every reader masks its own field, so persistence, chunk messages and
    // BlockChanged carry the cell unchanged.

    /// <summary>Largest cell index the field holds (three bits; <c>CustomShape.MaxCells - 1</c> must fit).</summary>
    public const int MaxCellIndex = 0x7;

    /// <summary>Which cell of its form a placed block is (0 = the anchor; always 0 for a one-block form).</summary>
    public static int CellOf(int descriptor) => (descriptor >> 27) & MaxCellIndex;

    /// <summary>Returns the descriptor with its cell index replaced (the form's high bits above it stay).</summary>
    public static int WithCell(int descriptor, int cell)
        => (descriptor & ~(MaxCellIndex << 27)) | ((cell & MaxCellIndex) << 27);

    /// <summary>The descriptor of the form itself — no cell, no paint: what an ITEM carries and what two blocks
    /// of the same form have in common.</summary>
    public static int WithoutCell(int descriptor) => WithCell(descriptor, 0);
}
