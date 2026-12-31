// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The structures of the current world as the server sent them (#4320): ship stations, points of interest, beacons and
    /// beams, lifts, speeders with the one the player drives, the monorail's lines and trains with the one the player rides,
    /// bases, landing pads per body, containers, data cubes, factories, landmarks with their sound emitters and the lively
    /// places — with the version counters the views rebuild on. Unity-free, so the rules run in the headless client tests
    /// (the <see cref="StoryClientState"/> precedent); GameBootstrap holds one instance per world session and forwards its
    /// members here under their old names. Arrival times are passed in from the rig's clocks; the crystal net keeps its own
    /// class (<see cref="ClientCrystalNet"/>) and the per-frame aim fields stay in the rig.
    /// </summary>
    public sealed class StructureClientState
    {
        /// <summary>The most one-shot speeder effects that wait for the view — never let a backlog grow.</summary>
        public const int SpeederFxCap = 24;

        public NetShipStation[] Stations { get; private set; } = Array.Empty<NetShipStation>();
        public NetPoi[] PlanetPois { get; private set; } = Array.Empty<NetPoi>();

        /// <summary>#4894: the mission boards of the settlements on the map (<see cref="PlanetPoiList.Boards"/>).</summary>
        public NetPoi[] MissionBoards { get; private set; } = Array.Empty<NetPoi>();

        public NetBeacon[] Beacons { get; private set; } = Array.Empty<NetBeacon>();
        public NetBeam[] Beams { get; private set; } = Array.Empty<NetBeam>();
        public NetLift[] Lifts { get; private set; } = Array.Empty<NetLift>();

        /// <summary>When <see cref="Lifts"/> last arrived (unscaled time) — a moving platform eases on from there.</summary>
        public float LiftsReceivedAt { get; private set; }

        public NetSpeeder[] Speeders { get; private set; } = Array.Empty<NetSpeeder>();

        /// <summary>Id of the speeder the local player drives ("" = on foot), from the authoritative player state.</summary>
        public string InSpeeder { get; private set; } = string.Empty;

        public NetRailLine[] Rails { get; private set; } = Array.Empty<NetRailLine>();
        public NetTrain[] Trains { get; private set; } = Array.Empty<NetTrain>();
        public double TrainsReceivedAt { get; private set; }

        /// <summary>#2113: the train frame the local player rides in ("" = on foot), and the seat.</summary>
        public string InTrain { get; private set; } = string.Empty;
        public int TrainSeat { get; private set; } = -1;

        /// <summary>Pending one-shot speeder effects (deploy shimmer / destruction burst), drained by the speeder view.</summary>
        public List<SpeederFx> PendingSpeederFx { get; } = new List<SpeederFx>();

        public NetBase[] Bases { get; private set; } = Array.Empty<NetBase>();

        /// <summary>The pads of the most recent landing pad list (item 38) — the pad chooser's slot.</summary>
        public NetLandingPad[] LandingPads { get; private set; } = Array.Empty<NetLandingPad>();
        public string LandingPadsBody { get; private set; } = string.Empty;

        /// <summary>The day fraction (0..1) the player arrives at when landing on <see cref="LandingPadsBody"/>.</summary>
        public float LandingPadsTimeOfDay { get; private set; } = 0.35f;

        /// <summary>#2740: every body's last pad list, keyed by body id — a list for one body never overwrites another's.</summary>
        public LandingPadLists LandingPadBook { get; } = new LandingPadLists();

        public NetContainer[] Containers { get; private set; } = Array.Empty<NetContainer>();
        public NetDataCube[] DataCubes { get; private set; } = Array.Empty<NetDataCube>();
        public NetFactory[] Factories { get; private set; } = Array.Empty<NetFactory>();
        public NetLandmark[] Landmarks { get; private set; } = Array.Empty<NetLandmark>();
        public NetSoundEmitter[] SoundEmitters { get; private set; } = Array.Empty<NetSoundEmitter>();

        /// <summary>Bumped whenever <see cref="Landmarks"/> / <see cref="SoundEmitters"/> are replaced, so the views rebuild.</summary>
        public int LandmarksVersion { get; private set; }

        public NetPlace[] Places { get; private set; } = Array.Empty<NetPlace>();

        /// <summary>Bumped whenever <see cref="Places"/> is replaced, so the views rebuild.</summary>
        public int PlacesVersion { get; private set; }

        /// <summary>The train the local player rides (null on foot, or when its train is not in the list).</summary>
        public NetTrain? RiddenTrain
        {
            get
            {
                if (string.IsNullOrEmpty(InTrain) || !RailRules.TryParseFrame(InTrain, out string trainId, out _))
                {
                    return null;
                }

                foreach (var t in Trains)
                {
                    if (t != null && t.Id == trainId)
                    {
                        return t;
                    }
                }

                return null;
            }
        }

        /// <summary>The local player's driven speeder (null if not driving, or when it is not in the list).</summary>
        public NetSpeeder? DrivenSpeeder
        {
            get
            {
                if (string.IsNullOrEmpty(InSpeeder))
                {
                    return null;
                }

                foreach (var s in Speeders)
                {
                    if (s != null && s.Id == InSpeeder)
                    {
                        return s;
                    }
                }

                return null;
            }
        }

        /// <summary>#2740: the pads of a body, or null when no list for it has arrived yet.</summary>
        public NetLandingPad[]? LandingPadsFor(string bodyId) => LandingPadBook.PadsFor(bodyId);

        /// <summary>#3070: the pad list of the body the player is on — before the first star map arrives only the world-entry
        /// list is there to go by.</summary>
        public NetLandingPad[]? CurrentBodyPads(StarMapData? starMap) => starMap != null ? LandingPadsFor(starMap.ActiveLocationId) : LandingPads;

        /// <summary>The ride of a player state update: the driven speeder and the train frame with the seat. True when the
        /// player just left a train — the rig sets the body down beside the wagon.</summary>
        public bool OnRide(string? inSpeeder, string? inTrain, int trainSeat)
        {
            InSpeeder = inSpeeder ?? string.Empty;
            bool leftTrain = InTrain.Length > 0 && string.IsNullOrEmpty(inTrain);
            InTrain = inTrain ?? string.Empty; // #2113
            TrainSeat = trainSeat;
            return leftTrain;
        }

        public void OnStations(ShipStations m) => Stations = m.Stations;

        public void OnPois(PlanetPoiList m)
        {
            PlanetPois = m.Pois;
            MissionBoards = m.Boards ?? Array.Empty<NetPoi>();
        }

        public void OnBeacons(BeaconList m) => Beacons = m.Beacons ?? Array.Empty<NetBeacon>();

        public void OnBeams(BeamList m) => Beams = m.Beams ?? Array.Empty<NetBeam>();

        /// <summary>The lifts, and when they arrived (unscaled time).</summary>
        public void OnLifts(LiftList m, float now)
        {
            Lifts = m.Lifts ?? Array.Empty<NetLift>();
            LiftsReceivedAt = now;
        }

        public void OnBases(BaseList m) => Bases = m.Bases ?? Array.Empty<NetBase>();

        public void OnFactories(FactoryList m) => Factories = m.Factories ?? Array.Empty<NetFactory>();

        /// <summary>#3494/#3497: the world's landmark silhouettes and sound emitters (an empty list clears the last world's).</summary>
        public void OnLandmarks(LandmarkList m)
        {
            Landmarks = m.Landmarks ?? Array.Empty<NetLandmark>();
            SoundEmitters = m.Emitters ?? Array.Empty<NetSoundEmitter>();
            LandmarksVersion++;
        }

        /// <summary>The current world's places (an empty list clears the last world's).</summary>
        public void OnPlaces(PlaceList m)
        {
            Places = m.Places ?? Array.Empty<NetPlace>();
            PlacesVersion++;
        }

        /// <summary>A landing pad list: the chooser's slot, and (#2740) the list of its body in the book.</summary>
        public void OnLandingPads(LandingPadList m)
        {
            LandingPads = m.Pads ?? Array.Empty<NetLandingPad>();
            LandingPadsBody = m.BodyId ?? string.Empty;
            LandingPadsTimeOfDay = m.TimeOfDay;
            LandingPadBook.Apply(m);
        }

        public void OnContainers(ContainerList m) => Containers = m.Containers;

        public void OnDataCubes(DataCubeList m) => DataCubes = m.Cubes ?? Array.Empty<NetDataCube>();

        public void OnSpeeders(SpeederList m) => Speeders = m.Speeders ?? Array.Empty<NetSpeeder>();

        public void OnRails(RailList m) => Rails = m.Lines ?? Array.Empty<NetRailLine>(); // #2113

        /// <summary>The trains, and when they arrived (the rig's double-precision clock).</summary>
        public void OnTrains(TrainList m, double now)
        {
            Trains = m.Trains ?? Array.Empty<NetTrain>();
            TrainsReceivedAt = now;
        }

        /// <summary>A one-shot speeder effect waits for the view; past the cap the oldest is dropped.</summary>
        public void OnSpeederFx(SpeederFx m)
        {
            PendingSpeederFx.Add(m);
            if (PendingSpeederFx.Count > SpeederFxCap)
            {
                PendingSpeederFx.RemoveAt(0); // safety cap — never let a backlog grow
            }
        }

        /// <summary>A world change: every world-scoped list goes — the new world re-sends its own, but only the lists it HAS,
        /// so a stale speeder would keep offering its board prompt (issue #412 M5). Queued effects would play at old-world
        /// coordinates. The stations, POIs, landmarks, places and pad lists are replaced by the new world's messages.</summary>
        public void ResetWorld()
        {
            Containers = Array.Empty<NetContainer>();
            Beacons = Array.Empty<NetBeacon>();
            Beams = Array.Empty<NetBeam>();
            Lifts = Array.Empty<NetLift>();
            Bases = Array.Empty<NetBase>();
            Factories = Array.Empty<NetFactory>();
            DataCubes = Array.Empty<NetDataCube>();
            Speeders = Array.Empty<NetSpeeder>();
            Rails = Array.Empty<NetRailLine>(); // #2113: per-world — the new world re-sends its lines and trains
            Trains = Array.Empty<NetTrain>();
            PendingSpeederFx.Clear();
            MissionBoards = Array.Empty<NetPoi>(); // #4894: a ship interior gets no list of its own, a planet sends it after the reset
        }
    }
}
