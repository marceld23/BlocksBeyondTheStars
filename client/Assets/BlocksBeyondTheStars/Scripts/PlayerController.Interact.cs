// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Floating;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Interaction: the device-neutral applicability probes the touch layer and the Actions list poll, the mine / place
    /// click (<see cref="HandleInteract"/>) with the drill's sound and mine hits, looting and depositing at the
    /// nearest container, feeding animals, repairing the own ship or a wreck, gadgets (<see cref="UseGadget"/>), the
    /// crosshair ping (<see cref="PingAtCrosshair"/>) and the hotbar keys (<see cref="HandleHotbar"/>).
    /// </summary>
    public sealed partial class PlayerController
    {
        // ---- Applicability probes for device-neutral UI (#1042/#1043) --------------------------------
        // The touch layer and the context-actions list show a verb only while it would do something. Each
        // probe mirrors the precondition its verb's handler checks, so a button never offers a dead action.
        // They are cheap (a few list scans) and are polled once per frame at most.

        /// <summary>A lootable container is within loot reach (LootContainer applies) — #2726: not a cache that belongs to a
        /// village's people (the HUD says whose it is, the server refuses the take), so the Actions list does not offer it;
        /// #3294: nor someone else's owner-locked crate (the owner's own one is offered).</summary>
        public bool NearContainer => Game != null && !OverThere // #3906: no container prompt over there
            && InteractReach.NearestContainer(Game.Containers, transform.position.x, transform.position.y, transform.position.z,
                Game.Circumference, crateOnly: false) is { } nearest
            && string.IsNullOrEmpty(nearest.OwnedBy)
            && InteractReach.LockedFor(nearest, Game.LocalPlayerId).Length == 0;

        /// <summary>#2018: the selected hotbar item is food an animal would eat AND a begging animal is within
        /// <c>HerdRules.FeedProbeRange</c> (FeedCreature applies). The creature list arrives at 2 Hz, so the scan over it
        /// is cached for a quarter second — the probe is polled by the HUD, the touch button and the actions list every frame.</summary>
        public bool CanFeedCreature
        {
            get
            {
                if (Time.time >= _nextFeedProbeAt)
                {
                    _nextFeedProbeAt = Time.time + 0.25f;
                    _canFeedCreature = ComputeCanFeedCreature();
                }

                return _canFeedCreature;
            }
        }

        private float _nextFeedProbeAt;
        private bool _canFeedCreature;

        private bool ComputeCanFeedCreature()
        {
            if (Game?.Content == null || Game.Creatures == null || OverThere) // #3906: nothing is fed over there
            {
                return false;
            }

            string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
            _feedGivesLight = ComputeCanGiveLight(held); // #3366: a lamp in the hand and a Soundeling near — Feed hands it over
            if (_feedGivesLight)
            {
                return true;
            }

            if (string.IsNullOrEmpty(held) || !BlocksBeyondTheStars.Shared.Definitions.HerdRules.IsFoodForCreatures(Game.Content.GetItem(held)))
            {
                return false;
            }

            const float range = BlocksBeyondTheStars.Shared.Definitions.HerdRules.FeedProbeRange;
            float rangeSq = range * range;
            foreach (var c in Game.Creatures)
            {
                if (c.Begging && (Game.ScenePos(c.X, c.Y, c.Z) - Game.PlayerPosition).sqrMagnitude <= rangeSq)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A storage crate is within reach (DepositToCrate applies).</summary>
        public bool NearCrate => NearestContainerId(crateOnly: true) != null;

        /// <summary>H stows into the ship's cargo hold (#2138): aboard — in the landed
        /// cabin or the floating interior — with no storage crate in reach, the same server "stow all" as the
        /// Inventory tab's button. A crate in reach keeps H for itself. #2725: never as a guest in a docked friend's ship —
        /// its hold is the host's, and ours floats elsewhere.</summary>
        public bool CanStowToCargo
            => Game != null && (Game.Aboard || Game.LoadingPlanetType == "ship_interior") && !NearCrate && !Game.Visiting;

        /// <summary>A wreck is registered for repair (RepairWreck applies — the aim check happens on press).</summary>
        public bool NearWreck => Game != null && Game.Wreck != null && !OverThere; // #3906: no repair over there

        /// <summary>At the own ship's cockpit or console while the repair panel is up: RepairWreck repairs the SHIP here
        /// (#1561). Also what puts "Repair" into the Actions list for pads and touch, which have no R.</summary>
        public bool CanRepairOwnShip
            => Game != null && Game.ShipRepair != null && (Game.NearbyStation == "cockpit" || Game.NearbyStation == "console");

        /// <summary>The container G / H work on — the loot / deposit reach the server checks, seam-aware. The HUD's crate line
        /// names the same one (#2613: <see cref="InteractReach.NearestContainer"/> is the one picker for both).</summary>
        private string NearestContainerId(bool crateOnly)
        {
            if (Game == null || OverThere) // #3906: no loot and no deposit over there (the server refuses both)
            {
                return null;
            }

            var p = transform.position;
            return InteractReach.NearestContainer(Game.Containers, p.x, p.y, p.z, Game.Circumference, crateOnly)?.Id;
        }

        private void LootNearestContainer()
        {
            if (Game?.Network == null)
            {
                return;
            }

            string nearest = NearestContainerId(crateOnly: false);
            if (nearest != null)
            {
                // Success cue moved to the container-broadcast diff (#751): playing it here, before the
                // request even left, made a rejected/no-op loot sound exactly like a successful one.
                Game.NoteLootRequested(nearest);
                Game.Network.SendLootContainer(nearest);
            }
        }

        /// <summary>Stash loose materials into the nearest storage crate (Task 5 Stage 3b).</summary>
        private void DepositToNearestCrate()
        {
            if (Game?.Network == null)
            {
                return;
            }

            string nearest = NearestContainerId(crateOnly: true);
            if (nearest != null)
            {
                ClientAudio.Instance?.Cue("loot");
                Game.Network.SendDepositContainer(nearest);
            }
            else if (CanStowToCargo)
            {
                // The ship's cargo cell is a plain crate BLOCK, not a storage container — H used to do nothing
                // there. The server answers with what it stowed (or why nothing moved).
                ClientAudio.Instance?.Cue("loot");
                Game.Network.SendMoveCargoItem(toCargo: true, item: string.Empty, bulkAll: true);
            }
        }

        /// <summary>Keeps the mining loop alive while the player holds left-click: a drill cuts any block it is
        /// allowed to, while bare hands can only keep digging the soft, hand-mineable blocks (earth, sand,
        /// plants) — hard materials need a drill. (#128)</summary>
        private void HandleDrillAudio()
        {
            if (Camera == null || !InputMap.PrimaryHeld() || CarryHoldsHands) // #3766: no digging with a block held up
            {
                return;
            }

            if (OverThere || (Game.Views.Finale != null && Game.Views.Finale.PadHoldsBreach)) // #4570: RB breaches the core, it does not dig
            {
                return; // #3906: nothing is mined on the other side — no swing, no sparks, no intent
            }

            bool drill = HoldingDrill();
            // A weapon/scanner left-click is an attack/scan (handled as a tap in HandleInteract), never a mine hold.
            if (!drill && (HoldingWeapon() || HoldingScanner()))
            {
                return;
            }

            // Target via the voxel grid, NOT Physics.Raycast: right after a block breaks the chunk collider is
            // rebuilt, and a raycast against it can miss for a frame — which stalled the WHOLE drill (no tick, no
            // mine, no sparks) until it settled, then everything resumed. That stall was the "mining gets stuck,
            // then a block suddenly mines and the stuck ones work too" bug (B32). The voxel world never stalls.
            // Same fluid-aware target as the click (#1353): a tier-3 drill that needs two hits on lava used to
            // tap the lava cell and then, held, march through it to the rock behind — the lava never broke.
            // A parked-ship cell is a structure edit, which stays a per-click action (no hold-drilling hulls).
            // #1746: a player-built door is an entity standing in an AIR cell, so the voxel march never sees it —
            // test the doors first. One the ray reaches before any solid cell is the target, and it comes out by
            // hand (the server hands the item back), so the hand-mineable gate below does not apply to it.
            bool doorAimed = TryAimDoor(out var hitCell);
            var face = Camera != null ? -Camera.transform.forward : Vector3.up; // the struck face's normal (#2155)
            if (!doorAimed)
            {
                if (!AimTarget(out hitCell, out var placeCell, out var aimedShip, HeldToolFluidAim(), MineFurther) || aimedShip != null)
                {
                    return;
                }

                var toPlace = placeCell - hitCell;
                if (toPlace.sqrMagnitude == 1)
                {
                    face = toPlace;
                }

                // By hand, only soft hand-mineable blocks keep digging; hard blocks reject without a drill, so don't
                // hammer the server with a hold the server will only refuse (the initial tap already surfaces the hint).
                if (!drill && !IsHandMineable(hitCell))
                {
                    return;
                }
            }

            _hand.NoteDigging(Time.time, new Vector3f(hitCell.x + 0.5f + (face.x * 0.5f), hitCell.y + 0.5f + (face.y * 0.5f), hitCell.z + 0.5f + (face.z * 0.5f)));

            // #4673: the fist on a hard block has a slow rhythm — one swing and one puff of chips per hit, a rest in between.
            bool hardByHand = !drill && !doorAimed && FistWorksOn(hitCell);
            if (!hardByHand || Time.time >= _nextDrillMine)
            {
                TriggerSwing(); // keep the mining chop going while held
            }

            if (drill && !_heldPick) // #3763: the wooden pickaxe is a drill by its tool kind, but nothing in it whirrs
            {
                ClientAudio.Instance?.DrillTick(FloatCues.Digging(HeldFloatShape)); // #4928: a cone of stones hums instead
            }

            // #2155: chips, sparks, dust or the mining beam come off the STRUCK FACE in the block's own colour and the
            // drill's own look (data-driven fx) — they used to burst out of the middle of the solid block.
            string heldKey = Game.ItemInSlot(Game.SelectedHotbarSlot);
            if (Time.time >= _nextDrillSpark && Camera != null)
            {
                _nextDrillSpark = Time.time + (drill ? 0.07f : hardByHand ? HitPause(drill, hardByHand) : 0.09f);
                var look = drill ? FxLook.ForItem(Game.Content, heldKey) : new FxLook("hand", new Color(0.62f, 0.57f, 0.47f), Color.white, 0f, 1f, 0f);
                Game.Views.Mining?.DrillTick(look, hitCell, face, Muzzle(Camera.transform), drill);
            }

            // Hard blocks need several hits — keep sending mine attempts while held (the server accumulates
            // effort until the block breaks); soft hand-digging breaks in one but the loop lets you sweep along.
            if (Time.time >= _nextDrillMine)
            {
                SendMineHit(hitCell, drill);
                var faceCenter = new Vector3(hitCell.x + 0.5f, hitCell.y + 0.5f, hitCell.z + 0.5f) + face * 0.5f;
                if (Camera != null)
                {
                    SendFx(BlocksBeyondTheStars.Shared.Definitions.FxActionKinds.Mine, drill ? heldKey : string.Empty, Muzzle(Camera.transform), faceCenter, true);
                }
            }
        }

        /// <summary>Sends ONE mine attempt and arms the shared cooldown. Both mining paths — the click in
        /// <see cref="HandleInteract"/> and the hold loop in <see cref="HandleDrillAudio"/> — go through here
        /// (#965): they ran in the SAME Update, and because only the hold loop armed the cooldown, the first
        /// frame of every click sent the cell TWICE. The second intent hit air on the server, which answered
        /// with a ghost-block heal + a full chunk re-stream — roughly one per block mined.</summary>
        /// <returns>False when nothing was sent: the bare fist on a hard block (#4673) waits for its rhythm in a click
        /// too, or quick clicking would dig faster than holding the button.</returns>
        private bool SendMineHit(Vector3Int cell, bool drill)
        {
            bool hardByHand = !drill && FistWorksOn(cell);
            if (hardByHand && Time.time < _nextDrillMine)
            {
                return false;
            }

            _nextDrillMine = Time.time + HitPause(drill, hardByHand);
            Game.LastMineCell = cell; // so an "already empty" rejection can clear the ghost here (B32)
            Game.Network?.SendMine(cell.x, cell.y, cell.z);
            return true;
        }

        /// <summary>Seconds from one mining hit to the next: the tool's rhythm, or the bare hand's — slow on a hard block
        /// (#4673). #4542: shorter with muscles or a preparation.</summary>
        private float HitPause(bool drill, bool hardByHand)
            => (drill ? BlocksBeyondTheStars.Shared.Content.MiningRules.ToolHitSeconds
                : BlocksBeyondTheStars.Shared.Definitions.BareFistRules.HitSeconds(hardByHand)) * Game.DigPaceFactor;

        /// <summary>True when the block at a cell can be broken by bare hands — mineable and requiring no tool
        /// (earth, sand, plants). Hard materials declare a required tool and are excluded (#128) — except in a Hard Survival
        /// world, where the bare fist works on them too, at a price (#4621).</summary>
        private bool IsHandMineable(Vector3Int cell)
        {
            if (Game?.World == null || Game.Content == null)
            {
                return false;
            }

            var def = Game.Content.BlockById(Game.World.GetBlock(cell.x, cell.y, cell.z));
            return def != null && def.Mineable
                && (def.RequiredTool == BlocksBeyondTheStars.Shared.Definitions.ToolKind.None || FistKeepsHitting(def));
        }

        /// <summary>#4621: the server's own rule for the bare fist on a hard block, asked before a held button sends the next
        /// hit — the world is Hard Survival, nothing (or no tool) is in the hand, and there is health left to pay with.</summary>
        private bool FistKeepsHitting(BlocksBeyondTheStars.Shared.Definitions.BlockDefinition block)
            => FistWorksOn(block) && BlocksBeyondTheStars.Shared.Definitions.BareFistRules.KeepsHitting(Game.Health);

        /// <summary>Whether a swing now is the bare fist on a block that hurts it: a Hard Survival world, no tool in the hand,
        /// a block the fist may break although it asks for a drill.</summary>
        private bool FistWorksOn(BlocksBeyondTheStars.Shared.Definitions.BlockDefinition block)
        {
            var hand = Game.Content.GetItem(Game.ItemInSlot(Game.SelectedHotbarSlot) ?? string.Empty)?.Tool ?? BareHand;
            return Game.Rules?.DeathPenalty == nameof(BlocksBeyondTheStars.Shared.Configuration.DeathPenalty.Revive)
                && BlocksBeyondTheStars.Shared.Definitions.BareFistRules.Covers(hand, block);
        }

        private bool FistWorksOn(Vector3Int cell)
            => Game?.World != null && Game.Content?.BlockById(Game.World.GetBlock(cell.x, cell.y, cell.z)) is { } block && FistWorksOn(block);

        private static readonly BlocksBeyondTheStars.Shared.Definitions.ToolProperties BareHand =
            new() { Kind = BlocksBeyondTheStars.Shared.Definitions.ToolKind.None, Tier = 0 };

        private float _nextDrillSpark;
        private float _nextDrillMine;
        private bool _heldPick; // the selected item is held as a pick (#3763, set in RefreshHeldItem)

        /// <summary>True if the selected hotbar item is a drill (its primary action mines).</summary>
        private bool HoldingDrill()
        {
            string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
            return !string.IsNullOrEmpty(held)
                && Game.Content?.GetItem(held)?.Tool?.Kind == BlocksBeyondTheStars.Shared.Definitions.ToolKind.Drill;
        }

        /// <summary>True if the selected hotbar item places a block — the aim ray then stops at a fluid surface
        /// so the block can be set INTO the water/lava cell (#1310).</summary>
        private bool HeldItemPlacesBlock()
        {
            string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
            return !string.IsNullOrEmpty(held)
                && !string.IsNullOrEmpty(Game.Content?.GetItem(held)?.PlacesBlock);
        }

        /// <summary>Right-click use of a held gadget (item 36): sends the use intent at the aim point and plays
        /// the local effect + sound. The server validates suit energy + cooldown and applies the real effect.</summary>
        private void UseGadget(string key)
        {
            if (Game?.Network == null || Camera == null)
            {
                return;
            }

            if (key == BlocksBeyondTheStars.Shared.Definitions.FlareGunRules.ItemKey && FlareGunReloading())
            {
                return; // #4104: still reloading — say so instead of a press the server would swallow
            }

            // Aim point: the block under the crosshair, else a point a few metres ahead of the camera.
            // #2268: the remote control pairs with a receiver aboard a parked ship too — its march tests the ships.
            // #4915: a diver's fluid pump looks through the water for the oil or the red fluid in front of them.
            Vector3Int cell;
            bool aimed = key switch
            {
                "remote_control" => AimTarget(out cell, out _, out _),
                _ when BlocksBeyondTheStars.Shared.Content.MiningRules.IsFluidPump(key) => AimPump(out cell),
                _ => AimBlock(out cell, out _, includeFluids: true),
            };
            Vector3 target = aimed
                ? new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f)
                : transform.position + Camera.transform.forward * 5f;

            // The blueprint tool (#1117) is fully client-orchestrated (corner marking + its own intents) —
            // it never sends the generic gadget intent, and it needs an aimed BLOCK, not a point in the air.
            if (key == "blueprint_tool")
            {
                if (aimed)
                {
                    Game?.Context.Panel<BlueprintToolUi>()?.UseAt(cell);
                }

                return;
            }

            Game.Network.SendUseGadget(key, target);

            // #2151: only the device's own charge glow plays right away. The heal / freeze / blast / scan wave itself is
            // drawn when the server CONFIRMS the use (ActionFx with the outcome flag, see FxRemote) — a refused use
            // (no energy, cooling down) used to show the full effect anyway.
            var device = Muzzle(Camera.transform);
            FxGadgets.Intent(FxLook.ForItem(Game.Content, key), device);
            WorkStones(FloatStones.RemoteWorkSeconds); // #4928
        }

        /// <summary>R at the cockpit or the ship console while the repair panel is up: asks the server for the
        /// full repair (hull + breach cells, paid in metal — it answers with the material chat line when short).
        /// Returns false when nothing applies, so R keeps its wreck meaning everywhere else (#1561).</summary>
        private bool RepairOwnShipAtConsole()
        {
            if (Game?.Network == null || !CanRepairOwnShip)
            {
                return false;
            }

            Game.Network.SendRepairShip("all");
            return true;
        }

        /// <summary>Fills the targeted breach cell of a crashed wreck with the selected hotbar block (server validates).</summary>
        private void RepairWreckCell()
        {
            if (Game?.Network == null || Camera == null)
            {
                return;
            }

            string item = Game.ItemInSlot(Game.SelectedHotbarSlot);
            if (string.IsNullOrEmpty(item))
            {
                return; // need a block in hand to rebuild the hull
            }

            var ray = new Ray(Camera.transform.position, Camera.transform.forward);
            if (!Physics.Raycast(ray, out var hit, AimRayLength)) // #4027: past the figure in third person
            {
                return;
            }

            // Fill the empty cell against the hit face — the server checks it against the wreck's intact mask.
            var t = FloorVec(hit.point + hit.normal * 0.5f);
            if (!AimCellInReach(t.x, t.y, t.z))
            {
                return;
            }

            Game.Network.SendRepairWreck(t.x, t.y, t.z, item);
        }

        private void HandleHotbar()
        {
            if (Game == null)
            {
                return;
            }

            int pick = InputMap.HotbarSlotDown();
            if (pick >= 0 && pick < HotbarSlots)
            {
                SelectSlot(pick);
            }

            float scroll = InputMap.HotbarScroll();
            if (scroll > 0f)
            {
                SelectSlot((Game.SelectedHotbarSlot + HotbarSlots - 1) % HotbarSlots);
            }
            else if (scroll < 0f)
            {
                SelectSlot((Game.SelectedHotbarSlot + 1) % HotbarSlots);
            }
        }

        private void SelectSlot(int slot)
        {
            if (slot == Game.SelectedHotbarSlot)
            {
                return;
            }

            // #2525: the network client keeps the slot (Game.SelectedHotbarSlot reads it) and re-sends it on every join.
            Game.Network?.SendSelectHotbar(slot);
        }

        /// <summary>Sends a "look here" ping (#1217) at whatever the crosshair rests on: the aimed voxel when one
        /// is in reach, else a physics hit up to 60 m out, else a spot a dozen metres ahead — so pointing at a
        /// mountainside across the valley works, and pointing at the sky still pings something sensible. The physics ray is a
        /// world ray (<see cref="WorldRayMask"/>, #2926): it passes a giant's colliders like every other world ray, so a giant
        /// is no more a ping target than any other creature (none of them is) — a ping on its flank would hang in mid-air
        /// once it walked on.</summary>
        private void PingAtCrosshair()
        {
            if (Game?.Network == null)
            {
                return;
            }

            Vector3 at;
            if (AimBlock(out var cell, out _, includeFluids: true))
            {
                at = new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f);
            }
            else if (Camera != null
                     && Physics.Raycast(Camera.transform.position, Camera.transform.forward, out var hit, 60f, WorldRayMask, QueryTriggerInteraction.Ignore)
                     && hit.collider != _controller)
            {
                at = hit.point;
            }
            else
            {
                at = transform.position + transform.forward * 12f;
            }

            Game.Network.SendMarkerPing(at.x, at.y, at.z);
            Weapons?.Pulse(at, new Color(1f, 0.9f, 0.4f));
            Game.ShowMessage(Game.Localizer?.Get("hud.ping.sent") ?? "Ping!");
        }

        private readonly BlasterPadPush _blasterPadPush = new BlasterPadPush();
        private int _blasterPadPushFrame = -10;

        /// <summary>
        /// #3917: the pad's push of the Resonance Blaster on our side. The blaster in hand opens the melody bar, and the open
        /// bar holds the shoulders — <see cref="InputMap.SecondaryDown"/> drops the pad's place control then, so it is read
        /// here through <see cref="BlasterPadPush"/>: a short tap of the left shoulder alone, or the left trigger where the
        /// triggers are switched on, is one push. Read every frame of the on-foot update, before anything can return; a frame
        /// skipped (a menu, a carry, the ship) starts it over, so a press made meanwhile never fires later.
        /// </summary>
        private bool BlasterPadPushThisFrame()
        {
            bool continuous = _blasterPadPushFrame == Time.frameCount - 1;
            _blasterPadPushFrame = Time.frameCount;
            if (!continuous || OverThere || !InputMap.MelodyBarCapture || !HoldsResonanceBlaster())
            {
                _blasterPadPush.Reset(); // over there the blaster's pad hands are PalettePadHands' (OtherSideOwnsHands)
                return false;
            }

            bool dpad = MelodyBarInput.DirectionOf(InputMap.PadDpadX(), InputMap.PadDpadY()) != PadDirection.None;
            _blasterPadPush.Update(Time.deltaTime, InputMap.PadHeld(PadButton.Lb), InputMap.PadTriggerPlaceHeld(), dpad);
            return _blasterPadPush.Pushed;
        }

        private void HandleInteract()
        {
            bool padPush = BlasterPadPushThisFrame(); // #3917: every frame, so its tap and its trigger edge stay true
            if (Game?.Network == null || Camera == null || CarryHoldsHands) // #3766: both hands hold the block
            {
                return;
            }

            if (OtherSideOwnsHands())
            {
                return; // #3906/#3908: over there the hands only shape sound with the Resonance Blaster
            }

            bool mine = InputMap.PrimaryDown();
            bool place = InputMap.SecondaryDown() || padPush; // #3917: the push of a pad under the open melody bar
            if (!mine && !place)
            {
                return;
            }

            // Left-click with the optic raised puts it away instead of swinging at whatever the magnified
            // crosshair happens to cover — the natural "lower the binoculars and get to work" gesture.
            if (mine && _optic != null && _optic.Raised)
            {
                _optic.Lower();
                return;
            }

            // #2321: the energy rope gun shoots with the primary button, like every weapon (it is a pistol) — the one
            // gadget whose use is not the right click. The pull is the held secondary, read in Move().
            if (mine && HoldingRopeGun())
            {
                FireRope();
                return;
            }

            // Holding a scanner turns the primary action into a scan (select it in the hotbar, then aim + click).
            if (mine && HoldingScanner())
            {
                ScanTarget();
                return;
            }

            // Holding a weapon turns the primary action (left-click) into an attack — the same swing as F —
            // so a melee weapon like the machete actually hits creatures instead of trying to mine a block.
            // Gated by the weapon's swing cooldown so it can't be spam-clicked (the machete's 1.5s, etc.).
            if (mine && HoldingWeapon())
            {
                if (!HoldingDrawWeapon() && WeaponSwingReady()) // #4183: a draw weapon shoots on the release (PlayerController.Bow.cs)
                {
                    TriggerSwing(); // first: the gloves pick the punching hand the effect starts at (#2278)
                    AttackNearestEnemy();
                }

                return;
            }

            // Right-click a held consumable → eat/use it (no aiming needed); the server applies the effect and
            // the client plays an eat sound — or the drinking sound for a drink (#4187). Consumables don't place a
            // block, so right-click is free for this (B16). #4574: an energy cell is used up the same way.
            if (place)
            {
                string held = Game.ItemInSlot(Game.SelectedHotbarSlot);
                var hdef = string.IsNullOrEmpty(held) ? null : Game.Content?.GetItem(held);
                // #2202: a preparation of the bio lab is taken the same way. The FULL key goes out — its compound rides
                // in the key and the server finds the stack by it. (The coating is no consumable: it goes onto a tool.)
                if (hdef != null && !string.IsNullOrEmpty(hdef.TeachesBlueprint))
                {
                    Game.Network?.SendConsume(held); // #4504: a plan teaches its blueprint (the server answers either way)
                    ClientAudio.Instance?.Cue("ui_click");
                    return;
                }

                if (ConsumableRules.IsUsedFromTheHand(hdef))
                {
                    UseUp(Game, held, hdef);
                    return;
                }

                // Right-click the held suit teleporter → the destination picker (#1056): back to the ship, or
                // to an allied player on this body. (Until #1056 the click recalled instantly — the item had
                // no client-side trigger at all before #414 N17.) The server validates ownership, suit energy,
                // the cooldown and the alliance, and answers with a RespawnNotice snap (or a reject toast). #2994/#2995:
                // the picker lists this body's bases, pads, beacons and markers too; the Quantum Teleporter adds free points.
                if (BlocksBeyondTheStars.Shared.Definitions.TeleportRules.IsTeleporter(held))
                {
                    var teleporter = Game?.Context.Panel<TeleporterUi>();
                    if (teleporter != null) teleporter.Open(held == BlocksBeyondTheStars.Shared.Definitions.TeleportRules.QuantumTeleporterItem);
                    else Game.Network?.SendTeleportToShip();
                    return;
                }

                // Right-click the camera → photograph the current view (HUD-free), saved to disk locally.
                // Handled entirely on the client (no server round-trip), so it's intercepted before the
                // generic gadget path below.
                if (held == "camera")
                {
                    EnsureCameraTool().TryCapture();
                    return;
                }

                // Right-click the binoculars → raise the optic / step the magnification. Also client-only:
                // the zoom costs nothing and the thermal contacts are all drawn from state the client already
                // has, so there is nothing for the server to validate.
                if (held == "binoculars" || held == "thermal_binoculars")
                {
                    EnsureOptic().Step();
                    return;
                }

                // Right-click the paint tool on a block → open the 64×64 paint editor for that cell (#818).
                // World blocks only for now — parked-ship cells keep their hull paint (structure designs are
                // a follow-up); the server enforces solidity, reach and protection on Apply anyway.
                if (held == "paint_tool")
                {
                    if (AimTarget(out var paintCell, out _, out var paintShip) && paintShip == null)
                    {
                        Game.Views.PaintTool?.OpenFor(paintCell);
                    }

                    return;
                }

                // Right-click the shaping tool → the form editor (#845). Aimed at a block that already
                // carries a player-designed form it opens pre-loaded with THAT form, which is how forms are
                // copied off other people's builds; anywhere else it starts on an empty grid.
                // A stencil hands a form to whoever holds it: right-click puts it in their own library (#846).
                if (BlocksBeyondTheStars.Shared.State.ItemKey.Base(held) == "shape_stencil")
                {
                    Game.Views.ShapeTool?.UseStencil(held);
                    return;
                }

                if (held == "shape_tool")
                {
                    bool copied = AimTarget(out var formCell, out _, out var formShip)
                        && formShip == null
                        && (Game.Views.ShapeTool?.OpenForCell(formCell) ?? false);
                    if (!copied)
                    {
                        Game.Views.ShapeTool?.OpenNew();
                    }

                    return;
                }

                if (held == RopeRules.ItemKey)
                {
                    return; // #2321: the rope gun's right button reels in (held, see Move()) — never a second shot
                }

                if (held == NameTagItem)
                {
                    UseNameTag(); // #3035: name your companion
                    return;
                }

                if (held == PosterItem || held == PhotoFrameItem)
                {
                    UsePoster(framed: held == PhotoFrameItem); // #4143, #4584: the photo picker for the aimed wall (PlayerController.Posters.cs)
                    return;
                }

                if (held == PinboardItem)
                {
                    UsePinboard(); // #4585: an empty board on the aimed wall (PlayerController.Pinboards.cs)
                    return;
                }

                if (IsSignItem(held))
                {
                    UseSign(held); // #4249, #4258: the sign screen for the aimed wall or block top (PlayerController.Signs.cs)
                    return;
                }

                if (IsFurnishingItem(held))
                {
                    UseFurnishing(held); // #4337/#4338: a screen or an item frame (PlayerController.Furnishings.cs)
                    return;
                }

                if (BlocksBeyondTheStars.Shared.State.CarriedContents.IsBag(held))
                {
                    Game?.Context.Panel<BagUi>()?.Open(Game.SelectedHotbarSlot); // #3099: the bag in hand opens
                    return;
                }

                // Right-click a held gadget (item 36) → use it: the medkit heals around you, the stasis
                // projector + terrain blaster act at the aim point. The server validates energy + cooldown.
                if (hdef?.Tool != null && hdef.Tool.Kind == BlocksBeyondTheStars.Shared.Definitions.ToolKind.Gadget)
                {
                    UseGadget(held);
                    return;
                }
            }

            // Target the block under the crosshair by ray-marching the voxel world itself, not a Physics.Raycast.
            // The collider is a mesh that gets rebuilt right after every dig; a raycast against it can silently
            // miss a block that's clearly there (the rebuild's re-cook, a seam, or just its shorter reach) — which
            // is exactly the "I aim at the next block and nothing happens" bug (B32). The voxel grid is the source
            // of truth and always in sync, so this never silently fails when a block is in front of you.
            // Parked ship OBJECTS (ship-as-object) live outside the world grid, so the march tests them too.
            // Water/lava surfaces are targets too (#1310) — for a placeable item (the block displaces the fluid,
            // #851) and for a tool that can actually mine a fluid (a tier-3 drill: mining beam, diamond drill);
            // anything else keeps aiming through them, so a basic drill still reaches the rock under a pond.
            // #1746: a door the player built stands in an air cell the voxel march below cannot see. When the
            // aim ray crosses one before any solid cell, that door is the thing to mine. Mining only — a block is
            // still placed against real geometry, never "on" a door.
            if (mine && TryAimDoor(out var doorCell))
            {
                if (SendMineHit(doorCell, HoldingDrill()))
                {
                    TriggerSwing();
                }

                return;
            }

            // #2147: a right-click at a CLOSED door — the Minecraft habit; here doors open with E — builds nothing
            // behind it and says how this door opens instead. An open doorway stays free to build past (the door's
            // own cells are refused by the server either way, #2145).
            if (place && TryAimDoor(out int clickedDoor, out _)
                && Game.Views.Doors != null && !Game.Views.Doors.IsDoorOpen(clickedDoor))
            {
                ShowDoorHowTo(clickedDoor);
                return;
            }

            if (!AimTarget(out var hitCell, out var placeCell, out var aimedShip,
                    fluidSurfaces: mine ? HeldToolFluidAim() : PlaceFluidAim(), further: mine ? MineFurther : 0f)) // #4928
            {
                return;
            }

            if (mine)
            {
                if (aimedShip != null)
                {
                    // A parked ship's cell: a structure edit, not a world dig. The server enforces the rules
                    // (hull + modules protected; only player-added blocks come out again).
                    var l = ShipLocal(aimedShip, hitCell);
                    Game.Network.SendStructureEdit(aimedShip.StructureId, l.x, l.y, l.z, mine: true);
                    TriggerSwing();
                    return;
                }

                if (SendMineHit(hitCell, HoldingDrill())) // arms the cooldown too — see SendMineHit (#965)
                {
                    TriggerSwing();
                }
            }
            else
            {
                // Place the item in the selected hotbar slot — only if it actually places a
                // block (tools like the drill/scanner don't), so we don't spam server rejects.
                string item = Game.ItemInSlot(Game.SelectedHotbarSlot);
                var def = string.IsNullOrEmpty(item) ? null : Game.Content?.GetItem(item);
                if (def != null && !string.IsNullOrEmpty(def.PlacesBlock))
                {
                    // Placing INSIDE a parked ship furnishes the cabin: route to a structure edit (the
                    // block becomes part of the ship and persists with it), not a world place. Only when the
                    // aim ray hit THAT ship, though — the bounding box also covers the ground-level air ring
                    // around the hull, and rerouting a place that targets a world block (the ground beside a
                    // parked ship) made any block "unplaceable" there: a foreign ship answers none_here, the
                    // own hull no_anchor (#1023). Aiming at the ground → world place; the server still guards
                    // the real interior authoritatively.
                    var boundsShip = Game.LandedShipBoundsAt(placeCell.x, placeCell.y, placeCell.z, out var lp);
                    if (boundsShip != null && boundsShip == aimedShip)
                    {
                        // Furnishing a cabin sends the same orientation a world place would (#1943), so a bed
                        // built aboard lies the way its ghost showed instead of stamping as a cube.
                        bool shipOriented = PendingPlacement(item, hitCell, placeCell, out _, out int shipUp, out int shipYaw);
                        Game.Network.SendStructureEdit(boundsShip.StructureId, lp.X, lp.Y, lp.Z, mine: false, item,
                            upFace: shipOriented ? shipUp : _placeUpFace,
                            yaw: shipOriented ? shipYaw : _placeYaw, deviceDir: DeviceDirFor(def.PlacesBlock));
                        TriggerSwing();
                        return;
                    }

                    // Growing a ship CONSTRUCTION SITE (#948): aiming at the half-built hull but the target
                    // cell lies outside its current bounds — still a structure edit (the server re-anchors
                    // the grid and re-broadcasts), never a world place next to it.
                    if (aimedShip != null && aimedShip.StructureId.StartsWith("shipyard:", System.StringComparison.Ordinal))
                    {
                        var gl = ShipLocal(aimedShip, placeCell);
                        bool siteOriented = PendingPlacement(item, hitCell, placeCell, out _, out int siteUp, out int siteYaw);
                        Game.Network.SendStructureEdit(aimedShip.StructureId, gl.x, gl.y, gl.z, mine: false, item,
                            upFace: siteOriented ? siteUp : _placeUpFace,
                            yaw: siteOriented ? siteYaw : _placeYaw, deviceDir: DeviceDirFor(def.PlacesBlock));
                        TriggerSwing();
                        return;
                    }

                    // #2120: building onto your OWN ship past its design box grows the ship (the server keeps it within
                    // 15 × 15 × 15 and out of the ground) — but only from inside it: in the ship interior out in space,
                    // or standing within its cells on a planet. A wall built against the hull from outside stays a
                    // world block.
                    if (aimedShip != null && aimedShip.OwnerId == Game.LocalPlayerId && StandingInShip(aimedShip))
                    {
                        var el = ShipLocal(aimedShip, placeCell);
                        bool extOriented = PendingPlacement(item, hitCell, placeCell, out _, out int extUp, out int extYaw);
                        Game.Network.SendStructureEdit(aimedShip.StructureId, el.x, el.y, el.z, mine: false, item,
                            upFace: extOriented ? extUp : _placeUpFace,
                            yaw: extOriented ? extYaw : _placeYaw, deviceDir: DeviceDirFor(def.PlacesBlock));
                        TriggerSwing();
                        return;
                    }

                    var beaconLabel = Game?.Context.Panel<BeaconLabelUi>();
                    if (def.PlacesBlock == "radio_beacon" && beaconLabel != null)
                    {
                        // Name the beacon before placing it — the typed label travels with the place (item 37).
                        var cell = placeCell;
                        beaconLabel.Open(
                            Game.Localizer?.Get("ui.beacon.name_prompt") ?? "Name this beacon",
                            string.Empty,
                            label => Game.Network.SendPlace(cell.x, cell.y, cell.z, item, label));
                    }
                    else if (def.PlacesBlock == "beam_block" && beaconLabel != null)
                    {
                        // Name the beam block before placing it — the typed name travels with the place (teleporter pad).
                        var cell = placeCell;
                        beaconLabel.Open(
                            Game.Localizer?.Get("ui.beam.name_prompt") ?? "Name this beam block",
                            string.Empty,
                            label => Game.Network.SendPlace(cell.x, cell.y, cell.z, item, label));
                    }
                    else
                    {
                        // Send the orientation the ghost was showing (an explicit rotate-key state, or the
                        // client's own Auto answer — see PendingPlacement). An item with nothing to orient
                        // sends the raw override fields and lets the server derive, exactly as before.
                        bool orientable = PendingPlacement(item, hitCell, placeCell, out _, out int upFace, out int yaw);
                        Game.Network.SendPlace(placeCell.x, placeCell.y, placeCell.z, item,
                            upFace: orientable ? upFace : _placeUpFace,
                            yaw: orientable ? yaw : _placeYaw, deviceDir: DeviceDirFor(def.PlacesBlock));
                    }

                    TriggerSwing();
                }
            }
        }

        /// <summary>#2120: whether the player stands in their ship — anywhere in the ship interior out in space; on a planet
        /// inside the parked ship's design box, or on one of its cells (the floor of an extension built onto it).</summary>
        private bool StandingInShip(LandedShipModel ship)
        {
            if (Game.LoadingPlanetType == "ship_interior")
            {
                return true;
            }

            var p = transform.position;
            var local = ShipLocal(ship, new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(p.z)));
            bool inBox = local.x >= 0 && local.x < ship.Width && local.y >= 0 && local.y <= ship.Height
                && local.z >= 0 && local.z < ship.Length;
            return inBox || ship.Cells.ContainsKey(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(local.x, local.y - 1, local.z));
        }

        /// <summary>Uses up one of an item — eats, drinks or takes it, #4574: or recharges the suit with it. The one way in for the
        /// held item, the backpack's "Use" button and the hotbar's action ring. The full item key goes out (a preparation's
        /// compound rides in it). A full suit refuses an energy cell with a message from the server, so nothing hums then.</summary>
        internal static void UseUp(GameBootstrap game, string item, ItemDefinition def)
        {
            game.Network?.SendConsume(item);
            if (!ConsumableRules.IsEnergyCell(def) || ConsumableRules.SuitTakesEnergy(game.SuitEnergy, game.SuitEnergyMax))
            {
                ClientAudio.Instance?.Cue(ConsumableRules.CueFor(def));
            }
        }

        /// <summary>What the button for <see cref="UseUp"/> says: a preparation is taken ("Take"), an energy cell is used
        /// ("Use") — nobody swallows a battery.</summary>
        internal static string UseUpLabelKey(ItemDefinition def)
            => ConsumableRules.IsEnergyCell(def) ? "ui.use.block" : "ui.bio.use";

        /// <summary>A world cell mapped into a parked ship's structure-local grid (wrap-aware on X).</summary>
        private Vector3Int ShipLocal(LandedShipModel ship, Vector3Int worldCell)
            => new Vector3Int(
                BlocksBeyondTheStars.Shared.World.WorldConstants.WrapDeltaX(worldCell.x - ship.Origin.X, Game.Circumference),
                worldCell.y - ship.Origin.Y,
                worldCell.z - ship.Origin.Z);
    }
}
