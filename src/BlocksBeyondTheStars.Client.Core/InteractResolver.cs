// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the interact key (E) does on foot right now (#3088) — one value the key handler acts on and the HUD's
    /// prompt line names, so the prompt can never promise something else than the key does.</summary>
    public enum InteractKind
    {
        /// <summary>Nothing — E does nothing here.</summary>
        None = 0,

        // ---- the aimed tier: what the crosshair rests on ----

        /// <summary>A person under the crosshair (nothing solid in front of them) — talk to them.</summary>
        AimedTalk,

        /// <summary>A trader under the crosshair within trading reach — "trade or talk?".</summary>
        AimedTrade,

        /// <summary>The own radio beacon — rename it.</summary>
        OwnBeacon,

        /// <summary>The own base core — its panel (name, residents, yield, focus).</summary>
        OwnBase,

        /// <summary>A base landing pad — its panel.</summary>
        BasePad,

        /// <summary>The core of the own boarded station — rename it.</summary>
        StationCore,

        /// <summary>A storage crate — its screen.</summary>
        Crate,

        /// <summary>A Crystal Net device E works (a switch, a button, a lift stop, a device with a menu).</summary>
        CrystalDevice,

        /// <summary>A bio lab in reach — its panel.</summary>
        BioLab,

        /// <summary>A bed, a crew bunk or a heal tank — the home spawn (and a bed lays the player down).</summary>
        SpawnBed,

        /// <summary>A chair- or bench-shaped cell — sit down.</summary>
        Seat,

        /// <summary>A mission board in reach (a world cell or a cell of the own ship, #3087) — the Missions tab.</summary>
        MissionBoard,

        /// <summary>A ship station under the crosshair (cockpit, workshop, cargo, …).</summary>
        LookedStation,

        /// <summary>A door under the crosshair: a hand door (open or close it), or any door a player built that the key or the
        /// blank in the hand is for (#4743).</summary>
        AimedDoor,

        // ---- the proximity tier: what stands beside the player ----

        /// <summary>A teleporter pad the player stands on or beside — the transporter.</summary>
        BeamPad,

        /// <summary>The nearest hand door — open or close it.</summary>
        NearDoor,

        /// <summary>A data cube in reach — download its minigame.</summary>
        DataCube,

        /// <summary>A claimable factory terminal — claim it.</summary>
        Factory,

        /// <summary>A net fragment in reach — recover it.</summary>
        NetFragment,

        /// <summary>A ship station within a few metres, whatever the crosshair rests on.</summary>
        NearStation,

        /// <summary>A trader within trading reach — "trade or talk?".</summary>
        Trade,

        /// <summary>The nearest person within talk reach — talk to them.</summary>
        Talk,

        /// <summary>#3171: the player stands on a lift platform — choose the floor (first of the proximity tier).</summary>
        LiftRide,

        /// <summary>#3345: a usable block under the crosshair (a rune stone, a Song Spindle) — the server's use of it. The last
        /// of the AIMED tier (appended so no stored value moves): anything else E works on the same cell comes first.</summary>
        UseBlock,

        /// <summary>#3394: the player's own robot companion under the crosshair (nothing solid in front) — talk to it. Of the
        /// AIMED tier, right after a person (appended so no stored value moves).</summary>
        AimedCompanion,

        /// <summary>#3398/#3399: the own robot under the crosshair while a weapon or a jetpack is held — give it to the robot
        /// (instead of talking). Of the AIMED tier, in the robot's place.</summary>
        GiveCompanion,

        /// <summary>#4143: a photo poster on the face under the crosshair — take it down. The LAST of the aimed tier (appended
        /// so no stored value moves): a poster hangs on a wall, and whatever that wall is (a door, a usable block, a station)
        /// keeps its own E.</summary>
        TakeDownPoster,

        /// <summary>#4194–#4196: a trade machine (vending, return, poster machine) under the crosshair — its trade screen. Of the
        /// AIMED tier, right after a crate (appended so no stored value moves).</summary>
        TradeMachine,

        /// <summary>#4197: an arcade machine under the crosshair — play its game. Of the AIMED tier, after the trade machines.</summary>
        ArcadeMachine,

        /// <summary>#4198: a parcel station under the crosshair — the player's own locker. Of the AIMED tier, after the arcade
        /// machine.</summary>
        ParcelStation,

        /// <summary>#4215: the tuning console of a city's garage under the crosshair, the player within its reach — the garage's
        /// screen (a module fitted to the parked ship). Of the AIMED tier, after the parcel station (appended so no stored value
        /// moves).</summary>
        TuningConsole,

        /// <summary>#4249: a wooden sign under the crosshair (its cell on the aim ray, before anything solid) — its screen: the
        /// text big, writing on it, taking it down. Of the AIMED tier, right before a poster: a hung sign is on a wall like a
        /// poster, and whatever the wall is keeps its own E (appended so no stored value moves).</summary>
        AimedSign,

        /// <summary>#4260: a vehicle workshop block under the crosshair — its window: build what stands in the box into the
        /// own speeder or boat, or reset a design. Of the AIMED tier, after the tuning console (appended so no stored value
        /// moves).</summary>
        VehicleWorkshop,

        /// <summary>#4337: a flat or holo screen under the crosshair — its dialog: for its owner or an admin the channel or the
        /// photo and taking it down; for anybody else what it shows and "Take down" (the server allows that where a poster
        /// would come down). Of the AIMED tier, in the sign's place. Appended so no stored value moves.</summary>
        AimedScreen,

        /// <summary>#4338: an item frame under the crosshair, for its owner or an admin — its dialog: put an item in, take it
        /// out, take the frame down. Of the AIMED tier, in the sign's place; a stranger's E at a frame does nothing (it holds
        /// somebody's item). Appended so no stored value moves.</summary>
        AimedItemFrame,

        /// <summary>#4340: a wardrobe under the crosshair (a world cell or a cell of a parked ship's hull) — the outfit screen.
        /// Of the AIMED tier, after the vehicle workshop. Appended so no stored value moves.</summary>
        Wardrobe,

        /// <summary>#4340: a toilet under the crosshair (a world or a hull cell) — it flushes (a sound on this client only).
        /// Of the AIMED tier, after the wardrobe. Appended so no stored value moves.</summary>
        Toilet,

        /// <summary>#4565: something to loot in reach (a salvage capsule, a cache, the own reward crate) — take it. The LAST of
        /// the proximity tier: a pad has no button of its own for looting and the use button is idle here, so it loots only
        /// where E would do nothing at all. Appended so no stored value moves.</summary>
        Loot,

        /// <summary>#4585: a pinboard under the crosshair — its dialog, for anybody (who may not write there reads it). Of the
        /// AIMED tier, right before a poster: it hangs flat on a wall like one. Appended so no stored value moves.</summary>
        AimedPinboard,

        /// <summary>#4583: a holo computer under the crosshair (a world or a hull cell) — its next display. Of the AIMED tier,
        /// after the toilet. Appended so no stored value moves.</summary>
        HoloComputer,

        /// <summary>#4587: a light switch under the crosshair (a world or a hull cell) — its lamps go on or off; one without
        /// lamps opens its list. Of the AIMED tier, after the holo computer. Appended so no stored value moves.</summary>
        LightSwitch,

        /// <summary>#4745: a lamp under the crosshair while the lamps of a light switch are pointed out
        /// (<see cref="LampPointing"/>) — E connects or disconnects it. Of the AIMED tier, before every other use of the block:
        /// the player asked for it. Appended so no stored value moves.</summary>
        PointedLamp,
    }

    /// <summary>
    /// The facts the interact pick is made from (#3088), gathered once per frame by the client's player rig: what the
    /// crosshair rests on (in reach) and what stands close by. Plain flags so the pick stays Unity-free and testable.
    /// </summary>
    public sealed class InteractFacts
    {
        /// <summary>A person under the crosshair, in talk reach and with nothing solid in front.</summary>
        public bool AimedNpc { get; set; }

        /// <summary>The person under the crosshair is a trader within trading reach.</summary>
        public bool AimedNpcTrades { get; set; }

        public bool OwnBeacon { get; set; }
        public bool OwnBase { get; set; }
        public bool BasePad { get; set; }
        public bool StationCore { get; set; }
        public bool Crate { get; set; }
        public bool CrystalDevice { get; set; }
        public bool BioLab { get; set; }
        public bool SpawnBed { get; set; }
        public bool Seat { get; set; }
        public bool MissionBoard { get; set; }

        /// <summary>A ship station under the crosshair (empty: none).</summary>
        public string LookedStation { get; set; } = string.Empty;

        public bool AimedDoor { get; set; }

        /// <summary>#4743: the aimed door hides what is behind it: it is shut, or the key or the blank in the hand is for it
        /// (<see cref="DoorLockState.GoesFirst"/>). The aim ray runs through doors, so a crate behind one is aimed at too.</summary>
        public bool DoorFirst { get; set; }
        public bool BeamPad { get; set; }
        public bool NearDoor { get; set; }
        public bool DataCube { get; set; }
        public bool Factory { get; set; }
        public bool NetFragment { get; set; }

        /// <summary>A ship station within the proximity reach (empty: none).</summary>
        public string NearStation { get; set; } = string.Empty;

        /// <summary>A trader within trading reach.</summary>
        public bool Vendor { get; set; }

        /// <summary>A person within talk reach.</summary>
        public bool TalkNear { get; set; }

        /// <summary>#3171: the player stands on a lift platform (<see cref="LiftRiding.StandingOn"/>).</summary>
        public bool OnLift { get; set; }

        /// <summary>#3345: the block under the crosshair is <c>usable</c> (its definition's flag) and in reach.</summary>
        public bool UsableBlock { get; set; }

        /// <summary>#3394: the player's own robot companion under the crosshair, in talk reach and with nothing solid in front.</summary>
        public bool AimedCompanion { get; set; }

        /// <summary>#3398/#3399: the held item is a piece of gear the robot takes (a weapon or a jetpack).</summary>
        public bool HoldsRobotGear { get; set; }

        /// <summary>#4143: a photo poster lies on the face under the crosshair (in reach).</summary>
        public bool AimedPoster { get; set; }

        /// <summary>#4249: a wooden sign's cell lies on the aim ray, in reach and before anything solid.</summary>
        public bool AimedSign { get; set; }

        /// <summary>#4337: a screen is under the crosshair, in reach (anybody's — a stranger's dialog only reads it).</summary>
        public bool AimedScreen { get; set; }

        /// <summary>#4338: an item frame the player may change (owner or admin) is under the crosshair, in reach.</summary>
        public bool AimedItemFrame { get; set; }

        /// <summary>#4585: a pinboard lies on the face under the crosshair (in reach).</summary>
        public bool AimedPinboard { get; set; }

        /// <summary>#4194–#4196: a trade machine (a block with a trade theme) is under the crosshair, in aim reach.</summary>
        public bool TradeMachine { get; set; }

        /// <summary>#4197: an arcade machine is under the crosshair, in aim reach, and holds a game.</summary>
        public bool ArcadeMachine { get; set; }

        /// <summary>#4198: a parcel station is under the crosshair, in aim reach.</summary>
        public bool ParcelStation { get; set; }

        /// <summary>#4215: a garage's tuning console is under the crosshair and the player stands within its reach
        /// (<see cref="TuningConsoleAim"/>).</summary>
        public bool TuningConsole { get; set; }

        /// <summary>#4260: a vehicle workshop block is under the crosshair, in aim reach.</summary>
        public bool VehicleWorkshop { get; set; }

        /// <summary>#4340: a wardrobe is under the crosshair, in aim reach (a world or a hull cell).</summary>
        public bool Wardrobe { get; set; }

        /// <summary>#4340: a toilet is under the crosshair, in aim reach (a world or a hull cell).</summary>
        public bool Toilet { get; set; }

        /// <summary>#4583: a holo computer is under the crosshair, in aim reach (a world or a hull cell).</summary>
        public bool HoloComputer { get; set; }

        /// <summary>#4587: a light switch is under the crosshair, in aim reach (a world or a hull cell).</summary>
        public bool LightSwitch { get; set; }

        /// <summary>#4745: the lamps of a light switch are pointed out, and one is under the crosshair.</summary>
        public bool PointedLamp { get; set; }

        /// <summary>#4565: the nearest container in reach is one E may loot (<see cref="InteractReach.UseLoots"/>).</summary>
        public bool LootNear { get; set; }

        /// <summary>Forgets every fact (the next frame gathers them anew).</summary>
        public void Clear()
        {
            AimedNpc = AimedNpcTrades = OwnBeacon = OwnBase = BasePad = StationCore = Crate = CrystalDevice = false;
            BioLab = SpawnBed = Seat = MissionBoard = AimedDoor = BeamPad = NearDoor = DataCube = false;
            Factory = NetFragment = Vendor = TalkNear = OnLift = UsableBlock = AimedCompanion = HoldsRobotGear = false;
            AimedPoster = AimedSign = TradeMachine = ArcadeMachine = ParcelStation = TuningConsole = VehicleWorkshop = false;
            AimedScreen = AimedItemFrame = Wardrobe = Toilet = LootNear = AimedPinboard = false;
            HoloComputer = LightSwitch = PointedLamp = DoorFirst = false;
            LookedStation = NearStation = string.Empty;
        }
    }

    /// <summary>
    /// THE interact pick (#3088): what E does, from <see cref="InteractFacts"/>. The rule is "aimed beats nearby": a thing
    /// under the crosshair wins over everything that merely stands close — a person you look at over the door beside you,
    /// a mission board in the cabin over the workshop station three metres away (Justus 2026-11-01: the prompt said
    /// "E: Workshop" at his ship's board, and "Talk to Vhaerk (E)" while E swung a door). Within each tier the order is the
    /// one E always had. The player rig acts on the result and the HUD names it, so the two cannot disagree.
    /// </summary>
    public static class InteractResolver
    {
        /// <summary>What E does with these facts.</summary>
        public static InteractKind Resolve(InteractFacts f)
        {
            if (f == null)
            {
                return InteractKind.None;
            }

            InteractKind aimed = ResolveAimed(f);
            return aimed != InteractKind.None ? aimed : ResolveNearby(f);
        }

        /// <summary>Whether the pick is a thing under the crosshair (the aimed tier).</summary>
        public static bool IsAimed(InteractKind kind)
            => (kind >= InteractKind.AimedTalk && kind <= InteractKind.AimedDoor) || kind == InteractKind.UseBlock
                || kind == InteractKind.AimedCompanion || kind == InteractKind.GiveCompanion || kind == InteractKind.TakeDownPoster
                || kind is InteractKind.TradeMachine or InteractKind.ArcadeMachine or InteractKind.ParcelStation
                    or InteractKind.TuningConsole or InteractKind.AimedSign or InteractKind.VehicleWorkshop
                    or InteractKind.AimedScreen or InteractKind.AimedItemFrame or InteractKind.Wardrobe or InteractKind.Toilet
                    or InteractKind.AimedPinboard or InteractKind.HoloComputer or InteractKind.LightSwitch
                    or InteractKind.PointedLamp;

        /// <summary>Whether the target names itself with a label in the world (a door, a data cube, a net fragment, a
        /// factory terminal) — the HUD's prompt line leaves it to that label.</summary>
        public static bool HasWorldLabel(InteractKind kind)
            => kind is InteractKind.AimedDoor or InteractKind.NearDoor or InteractKind.DataCube or InteractKind.Factory
                or InteractKind.NetFragment;

        /// <summary>Whether E talks to (or trades with) a person.</summary>
        public static bool IsPerson(InteractKind kind)
            => kind is InteractKind.AimedTalk or InteractKind.AimedTrade or InteractKind.Trade or InteractKind.Talk;

        /// <summary>#3474: whether someone is under the crosshair — a person or the own robot. Aboard a train this beats the
        /// wagon seat in reach: NPC passengers sit on seats, and E sat the player down (moving the passenger over) while the
        /// prompt said "talk".</summary>
        public static bool IsAimedAtSomeone(InteractKind kind)
            => kind is InteractKind.AimedTalk or InteractKind.AimedTrade or InteractKind.AimedCompanion or InteractKind.GiveCompanion;

        /// <summary>The aimed tier, in the order E always tried these — after the person under the crosshair, who has nothing
        /// solid in front of them and so stands before every block behind them, and the own robot companion (#3394), likewise.</summary>
        private static InteractKind ResolveAimed(InteractFacts f)
            => f.AimedNpc ? (f.AimedNpcTrades ? InteractKind.AimedTrade : InteractKind.AimedTalk)
                : f.AimedCompanion ? (f.HoldsRobotGear ? InteractKind.GiveCompanion : InteractKind.AimedCompanion) // #3398/#3399
                : f.AimedDoor && f.DoorFirst ? InteractKind.AimedDoor // #4743: before everything behind it
                : f.PointedLamp ? InteractKind.PointedLamp // #4745
                : f.OwnBeacon ? InteractKind.OwnBeacon
                : f.OwnBase ? InteractKind.OwnBase
                : f.BasePad ? InteractKind.BasePad
                : f.StationCore ? InteractKind.StationCore
                : f.Crate ? InteractKind.Crate
                : f.TradeMachine ? InteractKind.TradeMachine // #4194–#4196
                : f.ArcadeMachine ? InteractKind.ArcadeMachine // #4197
                : f.ParcelStation ? InteractKind.ParcelStation // #4198
                : f.TuningConsole ? InteractKind.TuningConsole // #4215
                : f.VehicleWorkshop ? InteractKind.VehicleWorkshop // #4260
                : f.Wardrobe ? InteractKind.Wardrobe // #4340
                : f.Toilet ? InteractKind.Toilet // #4340
                : f.HoloComputer ? InteractKind.HoloComputer // #4583
                : f.LightSwitch ? InteractKind.LightSwitch // #4587
                : f.CrystalDevice ? InteractKind.CrystalDevice
                : f.BioLab ? InteractKind.BioLab
                : f.SpawnBed ? InteractKind.SpawnBed
                : f.Seat ? InteractKind.Seat
                : f.MissionBoard ? InteractKind.MissionBoard
                : !string.IsNullOrEmpty(f.LookedStation) ? InteractKind.LookedStation
                : f.AimedDoor ? InteractKind.AimedDoor
                : f.UsableBlock ? InteractKind.UseBlock // #3345: after every older use of the aimed cell
                : f.AimedSign ? InteractKind.AimedSign // #4249: like a poster, never over the block it hangs on
                : f.AimedScreen ? InteractKind.AimedScreen // #4337: in the sign's place
                : f.AimedItemFrame ? InteractKind.AimedItemFrame // #4338: likewise
                : f.AimedPinboard ? InteractKind.AimedPinboard // #4585: on the wall, so whatever stands in front goes first
                : f.AimedPoster ? InteractKind.TakeDownPoster // #4143: never over the thing the poster hangs on
                : InteractKind.None;

        /// <summary>The proximity tier, in E's old order: a door before the stations (a door beside a market stall still
        /// opens, B47), a trader before a talk (traders stand right beside their stall). #3171: the lift platform the player
        /// stands on comes first — riding, the floor is what E is for (Lyxette: "standing on it I can't start anything").</summary>
        private static InteractKind ResolveNearby(InteractFacts f)
            => f.OnLift ? InteractKind.LiftRide
                : f.BeamPad ? InteractKind.BeamPad
                : f.NearDoor ? InteractKind.NearDoor
                : f.DataCube ? InteractKind.DataCube
                : f.Factory ? InteractKind.Factory
                : f.NetFragment ? InteractKind.NetFragment
                : !string.IsNullOrEmpty(f.NearStation) ? InteractKind.NearStation
                : f.Vendor ? InteractKind.Trade
                : f.TalkNear ? InteractKind.Talk
                : f.LootNear ? InteractKind.Loot // #4565: only where E is idle
                : InteractKind.None;
    }
}
