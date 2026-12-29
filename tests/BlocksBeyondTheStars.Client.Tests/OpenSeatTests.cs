// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The pilot's seat of an open cockpit, read from the hull's blocks (#4785, #4786): the ships that are declared open have one and no
/// other ship has, the eye is in free space with nothing of the ship in front of it, and who sits there when.
/// </summary>
public sealed class OpenSeatTests
{
    private const int FacingBow = 2, FacingStern = 0;

    private static GameContent Content => TestContent.Shared;

    private static (OpenSeat? Seat, VehicleCells Hull) Read(ShipDefinition ship)
    {
        var design = ShowcaseMotif.DesignFromLayout(Content, Content.GetShipLayout(ship.Layout)!, "test", ship.Key)!;
        var hull = new VehicleCells();
        for (int i = 0; i < design.Block.Length; i++)
        {
            hull.Put(design.X[i], design.Y[i], design.Z[i], new BlockId(design.Block[i]), design.Shape.Length > i ? design.Shape[i] : 0);
        }

        return (OpenSeat.TryFind(hull.Blocks, hull.Shapes, Content, out var seat) ? seat : null, hull);
    }

    public static TheoryData<string> OpenShips()
    {
        var keys = new TheoryData<string>();
        foreach (var ship in Content.Ships.Values.Where(s => s.OpenCockpit))
        {
            keys.Add(ship.Key);
        }

        return keys;
    }

    // ---------------------------------------------------------------- which ships

    [Fact]
    public void ExactlyTheShipsWithAnOpenCockpit_HaveASeat()
    {
        var open = new List<string>();
        foreach (var ship in Content.Ships.Values.Where(s => Content.GetShipLayout(s.Layout) != null))
        {
            if (Read(ship).Seat != null)
            {
                open.Add(ship.Key);
            }
        }

        Assert.Contains("star_dart", open);
        Assert.Equal(Content.Ships.Values.Where(s => s.OpenCockpit).Select(s => s.Key).Order(), open.Order());
    }

    /// <summary>The server decides by the layout, the client by the blocks it gets: they must mean the same seat.</summary>
    [Theory]
    [MemberData(nameof(OpenShips))]
    public void TheSeat_IsTheOneTheServerMeans(string key)
    {
        var ship = Content.GetShip(key)!;
        var seat = Read(ship).Seat!.Value;
        var meant = OpenCockpitRules.SeatOf(Content.GetShipLayout(ship.Layout)!)!;
        Assert.Equal((meant.X, meant.Y, meant.Z), (seat.X, seat.Y, seat.Z));
        Assert.Equal((0, 1), seat.Ahead); // toward the bow, the way the ship flies
    }

    // ---------------------------------------------------------------- the eye

    /// <summary>The near plane lies 0.2 blocks before the lens (0.1 at half the ship's size); its corners a little farther off.</summary>
    [Theory]
    [MemberData(nameof(OpenShips))]
    public void TheEye_HasFreeSpaceAroundIt(string key)
    {
        var (seat, hull) = Read(Content.GetShip(key)!);
        var eye = seat!.Value.Eye;
        const float reach = 0.4f;
        for (float dx = -reach; dx <= reach; dx += 0.1f)
        {
            for (float dy = -reach; dy <= reach; dy += 0.1f)
            {
                for (float dz = -reach; dz <= reach; dz += 0.1f)
                {
                    if ((dx * dx) + (dy * dy) + (dz * dz) <= reach * reach)
                    {
                        Assert.False(VehicleSolids.Contains(hull, eye.X + dx, eye.Y + dy, eye.Z + dz), $"{key}: a block at {dx:0.0}, {dy:0.0}, {dz:0.0} from the eye");
                    }
                }
            }
        }
    }

    /// <summary>Straight ahead, where the crosshair is, and everywhere above it no part of the own ship stands in the picture.</summary>
    [Theory]
    [MemberData(nameof(OpenShips))]
    public void NothingOfTheShip_StandsAheadOfTheEye(string key)
    {
        var (seat, hull) = Read(Content.GetShip(key)!);
        var eye = seat!.Value.Eye;
        for (int up = 0; up <= 40; up += 5)
        {
            for (int side = -50; side <= 50; side += 5)
            {
                double u = up * Math.PI / 180, s = side * Math.PI / 180;
                float x = (float)(Math.Sin(s) * Math.Cos(u)), y = (float)Math.Sin(u), z = (float)(Math.Cos(s) * Math.Cos(u));
                for (float along = 0.1f; along < 20f; along += 0.1f)
                {
                    Assert.False(VehicleSolids.Contains(hull, eye.X + (x * along), eye.Y + (y * along), eye.Z + (z * along)),
                        $"{key}: a block {along:0.0} ahead, {up} degrees up and {side} to the side");
                }
            }
        }
    }

    /// <summary>Nothing of the ship runs through the seated figure above its seat.</summary>
    [Theory]
    [MemberData(nameof(OpenShips))]
    public void TheHeadAndTheShoulders_AreInTheOpen(string key)
    {
        var (seat, hull) = Read(Content.GetShip(key)!);
        var s = seat!.Value;
        for (float up = 1.05f; up <= 1.7f; up += 0.05f) // below 1 is the seat's own cell
        {
            Assert.False(VehicleSolids.Contains(hull, s.X + 0.5f, s.Y + up, s.Z + 0.6f), $"{key}: a block {up:0.00} over the seat's floor");
        }
    }

    // ---------------------------------------------------------------- what counts as a seat

    private static VehicleCells Cockpit(int facing = FacingBow)
    {
        var hull = new VehicleCells();
        var wall = Content.GetBlock("iron_wall")!.NumericId;
        for (int z = 0; z < 6; z++)
        {
            hull.Put(1, 0, z, wall);
        }

        hull.Put(1, 1, 2, wall, ShapeCode.Pack(BlockShape.Chair, facing));
        hull.Put(1, 1, 4, Content.GetBlock("data_cache")!.NumericId);
        return hull;
    }

    private static bool HasSeat(VehicleCells hull) => OpenSeat.TryFind(hull.Blocks, hull.Shapes, Content, out _);

    [Fact]
    public void AChairThatFacesTheHelm_UnderTheOpenSky_IsTheSeat()
    {
        var hull = Cockpit();
        Assert.True(OpenSeat.TryFind(hull.Blocks, hull.Shapes, Content, out var seat));
        Assert.Equal((1, 1, 2), (seat.X, seat.Y, seat.Z));
        Assert.Equal((1.5f, 1f + OpenSeat.EyeHeight, 2.5f), seat.Eye);
        Assert.False(HasSeat(Cockpit(FacingStern))); // with its back to the helm nobody flies from it
    }

    [Fact]
    public void ARoof_NoLegRoom_OrASecondSeat_IsNoOpenCockpit()
    {
        var wall = Content.GetBlock("iron_wall")!.NumericId;
        var roofed = Cockpit();
        roofed.Put(1, 4, 2, wall);
        Assert.False(HasSeat(roofed));

        var narrow = Cockpit();
        narrow.Put(1, 2, 3, wall);
        Assert.False(HasSeat(narrow));

        var close = Cockpit();
        close.Put(1, 1, 3, Content.GetBlock("data_cache")!.NumericId);
        Assert.False(HasSeat(close));

        var two = Cockpit();
        two.Put(3, 1, 2, wall, ShapeCode.Pack(BlockShape.Chair, FacingBow));
        two.Put(3, 1, 4, Content.GetBlock("data_cache")!.NumericId);
        Assert.False(HasSeat(two));

        Assert.False(OpenSeat.TryFind(null, null, Content, out _));
    }

    // ---------------------------------------------------------------- who is seen when

    [Fact]
    public void TheOwnPilot_IsThereExactlyWhenThePlayerFliesAndLooksFromOutside()
    {
        Assert.True(OpenPilotRules.OwnShown(spacewalk: false, destroyed: false, firstPerson: false));
        Assert.False(OpenPilotRules.OwnShown(spacewalk: true, destroyed: false, firstPerson: false));
        Assert.False(OpenPilotRules.OwnShown(spacewalk: false, destroyed: true, firstPerson: false));
        Assert.False(OpenPilotRules.OwnShown(spacewalk: false, destroyed: false, firstPerson: true));
    }

    [Fact]
    public void AnotherPilot_IsGoneOnASpacewalkAndWhileTheShipFloatsParked()
    {
        Assert.True(OpenPilotRules.OtherShown(spacewalk: false, parked: false));
        Assert.False(OpenPilotRules.OtherShown(spacewalk: true, parked: false));
        Assert.False(OpenPilotRules.OtherShown(spacewalk: false, parked: true));
    }

    [Fact]
    public void InALandingOrALiftOff_ThePilotSitsInTheShotsFromOutside()
    {
        Assert.True(OpenPilotRules.TransitionShown(outside: true, toTheEyes: false, way: 1f));
        Assert.False(OpenPilotRules.TransitionShown(outside: false, toTheEyes: false, way: 1f)); // the camera is in the seat
        Assert.True(OpenPilotRules.TransitionShown(outside: true, toTheEyes: true, way: 0.2f));
        Assert.False(OpenPilotRules.TransitionShown(outside: true, toTheEyes: true, way: 0.8f)); // the player stands there
    }

    [Theory]
    [InlineData(28f, false, PilotDetail.Full)] // the own ship in the chase camera
    [InlineData(28f, true, PilotDetail.Full)]
    [InlineData(60f, false, PilotDetail.Full)]
    [InlineData(60f, true, PilotDetail.Simple)]
    [InlineData(150f, false, PilotDetail.Simple)]
    [InlineData(150f, true, PilotDetail.None)]
    [InlineData(300f, false, PilotDetail.None)]
    public void TheFigure_GetsSimplerWithTheDistance_SoonerOnAWeakDevice(float blocks, bool weak, PilotDetail expected)
        => Assert.Equal(expected, OpenPilotRules.DetailAt(blocks, weak, PilotDetail.None));

    [Fact]
    public void AtTheEdge_TheFigureKeepsWhatItHas()
    {
        const float justPast = OpenPilotRules.FullBlocks * 1.05f, wellPast = OpenPilotRules.FullBlocks * 1.15f;
        Assert.Equal(PilotDetail.Full, OpenPilotRules.DetailAt(justPast, false, PilotDetail.Full));
        Assert.Equal(PilotDetail.Simple, OpenPilotRules.DetailAt(justPast, false, PilotDetail.Simple));
        Assert.Equal(PilotDetail.Simple, OpenPilotRules.DetailAt(wellPast, false, PilotDetail.Full));

        const float gone = OpenPilotRules.SimpleBlocks * 1.05f;
        Assert.Equal(PilotDetail.Simple, OpenPilotRules.DetailAt(gone, false, PilotDetail.Simple));
        Assert.Equal(PilotDetail.None, OpenPilotRules.DetailAt(gone, false, PilotDetail.None));
    }

    /// <summary>What a frame of the flight asks for leaves nothing behind for the garbage collector.</summary>
    [Fact]
    public void AFrame_AllocatesNothing()
    {
        var seat = new OpenSeat(1, 2, 8, 0f);
        float sum = Frame(seat, 1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        sum += Frame(seat, 1000);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated == 0, $"{allocated} bytes in 1000 frames");
        Assert.True(sum > 0f);
    }

    private static float Frame(OpenSeat seat, int frames)
    {
        float sum = 0f;
        for (int i = 0; i < frames; i++)
        {
            sum += seat.Eye.Y + seat.Ahead.Z + (int)OpenPilotRules.DetailAt(i, true, PilotDetail.Full);
            sum += OpenPilotRules.OwnShown(false, false, false) && OpenPilotRules.OtherShown(false, false) ? 1f : 0f;
        }

        return sum;
    }

    // ---------------------------------------------------------------- the landing camera

    [Fact]
    public void TheCockpitShotOfALanding_IsTakenFromTheSeat()
    {
        var pose = TransitionCockpit.AtSeat(new OpenSeat(1, 2, 8, 0f));
        Assert.True(pose.AtHelm);
        Assert.Equal((1.5f, 2f + OpenSeat.EyeHeight, 8.5f), (pose.X, pose.Y, pose.Z));
        Assert.True(pose.DirZ > 0.98f && pose.DirY < 0f);
    }
}
