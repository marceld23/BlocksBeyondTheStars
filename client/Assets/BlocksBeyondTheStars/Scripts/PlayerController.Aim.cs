// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the crosshair points at: the held tool's fluid aim, the aimed-cell outline (<see cref="AimOutlineCell"/>),
    /// doors and their how-to hint (<see cref="TryAimDoor(out Vector3Int)"/>, <see cref="ShowDoorHowTo"/>) and the block
    /// aim behind mining and placing (<see cref="AimTarget"/>, <see cref="AimBlock"/>) with its fluid helpers. The walk
    /// along the ray itself is <see cref="AimWalk"/> (Client.Core), tested headless.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>Which fluid cells the aim ray may stop at (#1310, #1353) — a flag per fluid so the
        /// decision is taken against the definition of the fluid actually hit, not "lava stands for both".</summary>
        [System.Flags]
        private enum FluidAim
        {
            None = 0,
            Water = 1,
            Lava = 2,
            Liquid = 4, // a still liquid by block data (#2106: oil) — only the pump harvests it, no block displaces it
            Both = Water | Lava,
            All = Water | Lava | Liquid,
        }

        /// <summary>The fluids the selected hotbar tool can mine by the block data (kind + tier — the server
        /// applies the same rule, so the client never offers a target it would then reject) (#1310). Water and
        /// lava are checked separately: a tool that reaches one but not the other stops only at that one.</summary>
        private FluidAim HeldToolFluidAim()
        {
            string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
            var tool = string.IsNullOrEmpty(held) ? null : Game.Content?.GetItem(held)?.Tool;
            if (tool == null)
            {
                return FluidAim.None;
            }

            var aim = FluidAim.None;
            if (ToolMines(tool, Game.Content.GetBlock("water")))
            {
                aim |= FluidAim.Water;
            }

            if (ToolMines(tool, Game.Content.GetBlock("lava")))
            {
                aim |= FluidAim.Lava;
            }

            return aim;
        }

        private static bool ToolMines(BlocksBeyondTheStars.Shared.Definitions.ToolProperties tool,
            BlocksBeyondTheStars.Shared.Definitions.BlockDefinition fluid)
            => fluid != null && fluid.Mineable && tool.Kind == fluid.RequiredTool && tool.Tier >= fluid.MinToolTier;

        /// <summary>Both fluids when the held item places a block (the block displaces either, #851) — minus what
        /// the server refuses in a fluid cell (#1368, mirroring <c>HandlePlace</c>): a door is an entity that
        /// needs an air cell (never offered over water or lava — the block data's <c>door</c> category), and a
        /// torch is an open flame (not offered over water; lava is accepted). Without the gate the client
        /// aimed the door/torch at the fluid, the server rejected, and the player got a reject toast.</summary>
        private FluidAim PlaceFluidAim()
        {
            string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
            string placesKey = string.IsNullOrEmpty(held) ? null : Game.Content?.GetItem(held)?.PlacesBlock;
            if (string.IsNullOrEmpty(placesKey))
            {
                return FluidAim.None;
            }

            var block = Game.Content.GetBlock(placesKey);
            if (block != null && string.Equals(block.Category, "door", System.StringComparison.OrdinalIgnoreCase))
            {
                return FluidAim.None;
            }

            return block != null && block.Key == "torch" ? FluidAim.Lava : FluidAim.Both;
        }

        /// <summary>The cell the selection outline belongs on (#1353): the very target the next click would take
        /// — mine with the held tool (including the fluids it can mine) or place the held block (into a fluid) —
        /// so <see cref="MiningFx"/> highlights exactly what <see cref="HandleInteract"/> will accept. Parked-ship
        /// cells count; a menu or missing rig yields no cell.</summary>
        public bool AimOutlineCell(out Vector3Int cell)
        {
            if (Game == null)
            {
                cell = default;
                return false;
            }

            if (OverThere)
            {
                return OtherSideOutlineCell(out cell); // #3908: the cell the Resonance Blaster would shape — nothing else is mined or placed
            }

            return AimTarget(out cell, out _, out _, HeldToolFluidAim() | PlaceFluidAim(), MineFurther); // #4928: a drill places nothing
        }

        /// <summary>#1746: the base cell of a player-built door under the crosshair, when nothing solid stands
        /// between the camera and it. Doors are entities (<see cref="DoorView"/>) in air cells, so the voxel
        /// march in <see cref="AimTarget"/> walks straight through them — which is why mining a door did nothing
        /// (and, until #1710, answered as "ship hull"). The server removes a door for any of its cells
        /// (<c>RemovePlayerDoorAt</c>) and tells the player when a stamped door is protected instead.</summary>
        private bool TryAimDoor(out Vector3Int cell) => TryAimDoor(out _, out cell);

        /// <summary>As <see cref="TryAimDoor(out Vector3Int)"/>, also naming the door (#2147).</summary>
        private bool TryAimDoor(out int doorId, out Vector3Int cell) => TryAimDoor(out doorId, out cell, out _);

        /// <summary>… and how far along the aim ray it stands (#4743).</summary>
        private bool TryAimDoor(out int doorId, out Vector3Int cell, out float doorDist)
        {
            doorId = 0;
            cell = default;
            doorDist = float.PositiveInfinity;
            if (Game?.Views.Doors == null || Camera == null || Game?.World == null)
            {
                return false;
            }

            Vector3 o = Camera.transform.position;
            Vector3 dir = Camera.transform.forward;
            if (!Game.Views.Doors.AimDoor(o, dir, AimRayLength, out doorId, out cell, out doorDist)
                || !AimCellInReach(cell.x, cell.y, cell.z))
            {
                doorId = 0;
                return false;
            }

            // A wall, a hull or the ground in front of the door wins — only a door the ray reaches first counts.
            if (WalkAim(new AimCells(this, FluidAim.None, ships: true, fluidsAreBlocks: false), out var solid, out _)
                && AimCellInReach(solid.X, solid.Y, solid.Z))
            {
                if (!DoorAim.StandsBefore(doorDist, new AimRay(o.x, o.y, o.z, dir.x, dir.y, dir.z, AimRayLength), solid))
                {
                    doorId = 0;
                    return false;
                }
            }

            return true;
        }

        /// <summary>#2147: the door E works — the aimed door when it swings by hand (#4743: or takes the key in the hand) and is
        /// within the server's reach (3 blocks), else the nearest hand door, else 0. Distance alone used to swing the door
        /// beside the one you were looking at. #3088: <paramref name="aimedAt"/> is how far away the door under the crosshair
        /// stands (the aimed tier of the interact pick), infinite when it is just the nearest one (the nearby tier).</summary>
        private int TargetDoor(out float aimedAt)
        {
            aimedAt = float.PositiveInfinity;
            var view = Game?.Views.Doors;
            if (view == null)
            {
                return 0;
            }

            int nearest = view.NearestHinge(transform.position, 3f);
            if (nearest == 0 && !BlocksBeyondTheStars.Shared.State.DoorKeys.IsKey(Game.ItemInSlot(Game.SelectedHotbarSlot)))
            {
                return 0; // no hand door in reach, and no key for another one — spare the aim test
            }

            // The doorway counts, not the leaf: a door that opens by itself stands open for whoever is near (#4743).
            if (TryAimDoor(out int aimedDoor, out _, out float distance) && view.Locks.TakesPress(aimedDoor) && view.DoorWithin(aimedDoor, transform.position, 3f))
            {
                aimedAt = distance;
                return aimedDoor;
            }

            return nearest;
        }

        /// <summary>#2147: tells a player who right-clicked a door how it opens — a hand door with the interact key, an
        /// automatic one by walking up to it. Doors stay E-only; the hint replaces the block the click used to drop
        /// into the doorway behind it.</summary>
        private void ShowDoorHowTo(int doorId)
        {
            var view = Game.Views.Doors;
            var loc = Game.Localizer;
            if (view != null && (!view.IsHandDoor(doorId)
                || BlocksBeyondTheStars.Shared.State.DoorKeys.IsKey(Game.ItemInSlot(Game.SelectedHotbarSlot))))
            {
                // #4620: with a key in the hand, what E does with it at this door. #4743: a door that opens by itself says so,
                // or who locked it.
                Game.ShowMessage(view.Locks.HintFor(doorId, view.IsDoorOpen(doorId)));
                return;
            }

            Game.ShowMessage((loc?.Get("ui.door.use_key") ?? "Open doors with {key}.").Replace("{key}", view?.InteractKeyName() ?? "E"));
        }

        /// <summary>Like <see cref="AimBlock"/>, but the march also targets the cells of parked ship OBJECTS
        /// (ship-as-object): whichever solid cell the ray reaches first wins. <paramref name="ship"/> is set
        /// when the hit belongs to a parked ship — mine/place then route to a structure edit.
        /// With <paramref name="fluidSurfaces"/> (#1310) the ray also stops at a water/lava cell it ENTERS from
        /// a non-fluid cell — i.e. at the fluid's surface or side — and offers that very cell as both the hit
        /// and the place cell: a placed block displaces the fluid (#851) and a tier-3 drill mines it, which is
        /// what the block data has promised all along. Over an open lava lake the old march found no target at
        /// all. A ray that STARTS inside fluid (the player is swimming) keeps passing through, so building on
        /// the seabed from under water is unchanged. The flags say WHICH fluids stop the ray (#1353): a tool
        /// that mines lava but not water still aims through a pond to the seabed. <paramref name="further"/> is how much
        /// farther than <see cref="Reach"/> it goes (#4928, mining only).</summary>
        private bool AimTarget(out Vector3Int hitCell, out Vector3Int placeCell, out LandedShipModel ship, FluidAim fluidSurfaces = FluidAim.None,
            float further = 0f)
        {
            bool found = WalkAim(new AimCells(this, fluidSurfaces, ships: true, fluidsAreBlocks: false), out var hit, out ship, further);
            hitCell = new Vector3Int(hit.X, hit.Y, hit.Z);
            placeCell = new Vector3Int(hit.PlaceX, hit.PlaceY, hit.PlaceZ);
            return found && AimCellInReach(hit.X, hit.Y, hit.Z, further) && !DoorStopsFarDig(hit, further);
        }

        /// <summary>#4928: a door keeps the normal reach, so one that stands farther away is not mined. A drill with a longer reach
        /// stops at it all the same and never takes the wall behind it (<see cref="DoorAim.StopsFarDig"/>).</summary>
        private bool DoorStopsFarDig(in AimHit hit, float further)
        {
            if (further <= 0f || Game.Views.Doors == null)
            {
                return false;
            }

            Vector3 o = Camera.transform.position;
            Vector3 dir = Camera.transform.forward;
            var ray = new AimRay(o.x, o.y, o.z, dir.x, dir.y, dir.z, AimRayLength + further);
            Game.Views.Doors.AimDoor(o, dir, ray.Length, out _, out float door); // infinitely far without one
            return DoorAim.StopsFarDig(further, door, ray, hit);
        }

        /// <summary>Ray-marches the voxel grid (Amanatides &amp; Woo) along the aim ray and returns the first
        /// targetable block within <see cref="Reach"/> — <paramref name="hitCell"/> is the block to mine, and
        /// <paramref name="placeCell"/> the empty cell just before its hit face (where a placed block goes).
        /// Fluids (water/lava) are passed through, matching the collider (which excludes them). Cells are in the
        /// same space the dig intents use; the server + <see cref="ClientWorld"/> both wrap X, so the seam is fine.
        /// The part of a growth form drawn outside its cell counts as the plant (<see cref="AimWalk"/>). With
        /// <paramref name="includeFluids"/> the pump stones in hand aim farther (#4928).</summary>
        private bool AimBlock(out Vector3Int hitCell, out Vector3Int placeCell, bool includeFluids = false)
        {
            float further = includeFluids && Game != null ? PumpFurther : 0f;
            bool found = WalkAim(new AimCells(this, FluidAim.None, ships: false, includeFluids), out var hit, out _, further);
            hitCell = new Vector3Int(hit.X, hit.Y, hit.Z);
            placeCell = new Vector3Int(hit.PlaceX, hit.PlaceY, hit.PlaceZ);
            return found && AimCellInReach(hit.X, hit.Y, hit.Z, further);
        }

        /// <summary>The fluid the pump draws: for a diver the first OTHER fluid the ray meets through the water
        /// (<see cref="PumpAim"/>, #4915), else the first fluid or block, as before.</summary>
        private bool AimPump(out Vector3Int hitCell)
        {
            if (Game?.World != null && Camera != null)
            {
                Vector3 o = Camera.transform.position;
                Vector3 dir = Camera.transform.forward;
                var cells = new AimCells(this, FluidAim.None, ships: false, fluidsAreBlocks: true);
                float further = PumpFurther; // #4928: the pump stones draw from farther away
                var ray = new AimRay(o.x, o.y, o.z, dir.x, dir.y, dir.z, AimRayLength + further);
                if (PumpAim.TryOtherFluid(ref cells, ray, Game.Circumference, PumpDraws, out var hit)
                    && AimCellInReach(hit.X, hit.Y, hit.Z, further))
                {
                    hitCell = new Vector3Int(hit.X, hit.Y, hit.Z);
                    return true;
                }
            }

            return AimBlock(out hitCell, out _, includeFluids: true);
        }

        private bool PumpDraws(string key)
            => Game.Content?.GetBlock(key) is { } block && BlocksBeyondTheStars.Shared.Content.MiningRules.IsPumpable(block);

        /// <summary>One walk along the aim ray over <paramref name="cells"/>; <paramref name="ship"/> is the parked ship the hit
        /// cell belongs to. False without a world or a camera, and when nothing stops the ray.</summary>
        private bool WalkAim(AimCells cells, out AimHit hit, out LandedShipModel ship, float further = 0f)
        {
            hit = default;
            ship = null;
            if (Game?.World == null || Camera == null)
            {
                return false;
            }

            Vector3 o = Camera.transform.position;
            Vector3 dir = Camera.transform.forward;
            // #4027: in third person the ray runs past the figure, the reach is the body's.
            var ray = new AimRay(o.x, o.y, o.z, dir.x, dir.y, dir.z, AimRayLength + further);
            bool found = AimWalk.March(ref cells, ray, Game.Circumference, out hit);
            ship = found ? cells.Ship : null;
            return found;
        }

        /// <summary>The world as the aim ray sees it. <c>surfaces</c> = the fluids whose surface is a target, <c>ships</c> = the cells of
        /// parked ships count, <c>fluidsAreBlocks</c> = every fluid stops the ray like a block.</summary>
        private struct AimCells : IAimCells
        {
            private readonly PlayerController _player;
            private readonly FluidAim _surfaces;
            private readonly bool _ships;
            private readonly bool _fluidsAreBlocks;

            public AimCells(PlayerController player, FluidAim surfaces, bool ships, bool fluidsAreBlocks)
            {
                _player = player;
                _surfaces = surfaces;
                _ships = ships;
                _fluidsAreBlocks = fluidsAreBlocks;
                Ship = null;
            }

            /// <summary>The parked ship the cell asked last belongs to: once the walk has ended there, the one it hit.</summary>
            public LandedShipModel Ship { get; private set; }

            public AimCell At(int x, int y, int z, bool fromFluid)
            {
                Ship = null;
                var id = _player.Game.World.GetBlock(x, y, z);
                var fluid = id.IsAir ? FluidAim.None : _player.FluidKindOf(id);
                if (!id.IsAir && (_fluidsAreBlocks || fluid == FluidAim.None))
                {
                    return AimCell.Block;
                }

                if ((_surfaces & fluid) != 0 && !fromFluid)
                {
                    return AimCell.Surface;
                }

                if (_ships && !_player.Game.LandedShipBlockAt(x, y, z, out var ship, out _).IsAir)
                {
                    Ship = ship;
                    return AimCell.Block;
                }

                return fluid != FluidAim.None ? AimCell.Fluid : AimCell.Open;
            }

            public bool IsFluid(int x, int y, int z) => _player.IsFluidBlock(_player.Game.World.GetBlock(x, y, z));

            public string KeyAt(int x, int y, int z)
            {
                var id = _player.Game.World.GetBlock(x, y, z);
                return id.IsAir ? null : _player.Game.Content?.BlockById(id)?.Key;
            }
        }

        /// <summary>#4027: how far the aim ray runs from the camera — <see cref="Reach"/> in first person; in third person the
        /// spring arm on top, since the camera hangs behind the figure (only ~4.5 m in front of it were usable before).
        /// <see cref="AimCellInReach"/> keeps the reach itself the first person's.</summary>
        private float AimRayLength => ThirdPerson ? ThirdPersonRig.AimRayLength(Reach, _cameraBoomLength) : Reach;

        /// <summary>#4027: whether an aimed cell may be worked — always in first person (the ray's length is the reach); in third
        /// person only within <see cref="Reach"/> of the body, so the longer ray never reaches past what the server allows.</summary>
        private bool AimCellInReach(int x, int y, int z, float further = 0f)
        {
            if (!ThirdPerson)
            {
                return true;
            }

            Vector3 feet = transform.position;
            return ThirdPersonRig.CellWithinBodyReach(x, y, z, feet.x, feet.y, feet.z, Reach + further);
        }

        /// <summary>Water/lava are passed through when aiming (they have no collider — you swim/sink into them).</summary>
        private bool IsFluidBlock(BlocksBeyondTheStars.Shared.Primitives.BlockId id)
            => FluidKindOf(id) != FluidAim.None;

        /// <summary>Which fluid a block id is (one key lookup — the aim march calls this per cell).</summary>
        private FluidAim FluidKindOf(BlocksBeyondTheStars.Shared.Primitives.BlockId id)
        {
            var def = Game.Content?.BlockById(id);
            if (def != null && def.Liquid)
            {
                return FluidAim.Liquid; // #2106: oil — the ray passes through it like water unless the pump asks for it
            }

            return def?.Key switch
            {
                "water" => FluidAim.Water,
                "lava" => FluidAim.Lava,
                _ => FluidAim.None,
            };
        }
    }
}
