// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A combined view over the inventories a player may currently draw from: their personal
/// inventory plus, when aboard the ship, the cargo hold (technical requirements §15 — ship
/// cargo counts toward crafting when the player is inside the ship). Adds prefer the
/// personal inventory and spill to cargo.
/// </summary>
public sealed class MaterialPool
{
    private readonly GameContent _content;
    private readonly Inventory _personal;
    private readonly Inventory? _cargo;
    private readonly Inventory? _equipment;

    public MaterialPool(GameContent content, PlayerState player, ShipState ship)
        // #2110: an upgrade (tank II ← tank I) may consume the piece being worn
        : this(content, player.Inventory, player.AboardShip ? ship.Cargo : null, player.Equipment)
    {
    }

    private MaterialPool(GameContent content, Inventory personal, Inventory? cargo, Inventory? equipment)
    {
        _content = content;
        _personal = personal;
        _cargo = cargo;
        _equipment = equipment;
    }

    /// <summary>
    /// #3201: the pool a player-to-player trade counts, takes from and pays into — the backpack and, aboard, the hold, but
    /// never the worn gear. The #2110 rule that lets an upgrade recipe consume the piece being worn made a worn cloak,
    /// jetpack or tank tradeable once the backpack held a second copy, and nothing re-applied the gear effects after it
    /// left: the cloak kept running, oxygen stayed above the new maximum.
    /// </summary>
    public static MaterialPool WithoutEquipment(GameContent content, PlayerState player, ShipState ship)
        => new(content, player.Inventory, player.AboardShip ? ship.Cargo : null, equipment: null);

    /// <summary>#4839: what the player has on them, the worn gear included — what a mission board away from the ship takes, also
    /// asked while they are still aboard.</summary>
    public static MaterialPool WithoutHold(GameContent content, PlayerState player)
        => new(content, player.Inventory, cargo: null, player.Equipment);

    /// <summary>#4864: everything the player has with them and in the ship's hold, wherever they stand — for "do they still need
    /// it", never for taking something out.</summary>
    public static MaterialPool Everything(GameContent content, PlayerState player, ShipState ship)
        => new(content, player.Inventory, ship.Cargo, player.Equipment);

    /// <summary>
    /// #3503: a pool over a scratch inventory nobody holds — whatever is added to it is gone once it is dropped. Mining in
    /// observer / admin mode breaks the block through the normal path with this pool, so the moderation lever yields no items.
    /// </summary>
    public static MaterialPool Discarding(GameContent content) => new(content, new Inventory(36), cargo: null, equipment: null);

    /// <summary>
    /// #4214: the pool the tuning garage's mechanic is paid from — the backpack and the hold of the player's ship parked in
    /// the city (the caller has checked it stands within <see cref="TuningGarage.ShipRange"/>), never the worn gear. The
    /// player stands on foot in the garage, so the aboard rule of the plain constructor would leave the hold out.
    /// </summary>
    public static MaterialPool WithParkedHold(GameContent content, PlayerState player, ShipState ship)
        => new(content, player.Inventory, ship.Cargo, equipment: null);

    public int Count(string item) => _personal.CountOf(item) + (_cargo?.CountOf(item) ?? 0) + (WornFor(item)?.CountOf(item) ?? 0)
        + CountChanged(_personal, item) + CountChanged(_cargo, item) + CountChanged(WornFor(item), item);

    /// <summary>#4532: the worn gear, for an item crafting may take from it — never an installed body part: that sits in the
    /// body, not in a pocket.</summary>
    private Inventory? WornFor(string item) => _content.GetItem(ItemKey.Base(item))?.Body is null ? _equipment : null;

    // #2206: a tool or a piece of gear the bio lab changed carries the change in its key and is still that tool — an
    // upgrade recipe (tank II from tank I) takes it like a plain one. The rule (ItemMods.IsChangedVariant) is shared with
    // the client's craft gate, so the craft button answers what this pool answers (#2937).

    private static int CountChanged(Inventory? inventory, string item)
    {
        if (inventory is null)
        {
            return 0;
        }

        int total = 0;
        foreach (var stack in inventory.Slots)
        {
            if (stack is { IsEmpty: false } && Shared.Bio.ItemMods.IsChangedVariant(stack.Item, item))
            {
                total += stack.Count;
            }
        }

        return total;
    }

    /// <summary>Takes up to <paramref name="count"/> changed variants of an item out of an inventory; returns what is still missing.</summary>
    private static int RemoveChanged(Inventory? inventory, string item, int count)
    {
        for (int i = 0; inventory is not null && i < inventory.SlotCount && count > 0; i++)
        {
            if (inventory.Slots[i] is { IsEmpty: false } stack && Shared.Bio.ItemMods.IsChangedVariant(stack.Item, item))
            {
                int taken = System.Math.Min(stack.Count, count);
                inventory.Remove(stack.Item, taken);
                count -= taken;
            }
        }

        return count;
    }

    /// <summary>How many of an ingredient the pool holds (#2958): the item itself and, for a group ingredient (any log),
    /// every other member of its group (<see cref="GameContent.GroupMembersOf"/>).</summary>
    public int Count(ItemAmount need)
    {
        int total = Count(need.Item);
        foreach (var member in _content.GroupMembersOf(need))
        {
            if (member != need.Item)
            {
                total += Count(member);
            }
        }

        return total;
    }

    public bool Has(IEnumerable<ItemAmount> items)
    {
        foreach (var need in items)
        {
            if (Count(need) < need.Count)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Removes the listed amounts (personal first, then cargo). Caller must check <see cref="Has"/> first. A group
    /// ingredient (#2958) takes its representative first, then the other members in item order.</summary>
    public void Remove(IEnumerable<ItemAmount> items)
    {
        foreach (var need in items)
        {
            int remaining = RemoveItem(need.Item, need.Count);
            foreach (var member in _content.GroupMembersOf(need))
            {
                if (remaining > 0 && member != need.Item)
                {
                    remaining = RemoveItem(member, remaining);
                }
            }
        }
    }

    /// <summary>Takes up to <paramref name="count"/> of one item out of the pool; returns what is still missing.</summary>
    private int RemoveItem(string item, int count)
    {
        int remaining = count;
        int fromPersonal = System.Math.Min(remaining, _personal.CountOf(item));
        if (fromPersonal > 0)
        {
            _personal.Remove(item, fromPersonal);
            remaining -= fromPersonal;
        }

        if (remaining > 0)
        {
            int fromCargo = System.Math.Min(remaining, _cargo?.CountOf(item) ?? 0);
            if (fromCargo > 0)
            {
                _cargo!.Remove(item, fromCargo);
                remaining -= fromCargo;
            }
        }

        if (remaining > 0 && _equipment is not null)
        {
            int fromWorn = System.Math.Min(remaining, _equipment.CountOf(item));
            _equipment.Remove(item, fromWorn); // #2110: the worn piece goes last
            remaining -= fromWorn;
        }

        // #2206: plain pieces first, then one the lab changed — backpack, hold, worn.
        remaining = RemoveChanged(_personal, item, remaining);
        remaining = RemoveChanged(_cargo, item, remaining);
        return RemoveChanged(_equipment, item, remaining);
    }

    /// <summary>
    /// Total items this pool could not store since it was created (#600). Most callers hand out drops or craft
    /// outputs in a loop and have no use for a per-call leftover — they check this once at the end and warn the
    /// player, so a full backpack + full hold stops eating items unannounced.
    /// <para>
    /// This is the *after the fact* half of the story. Where the action can still be refused, prefer
    /// <see cref="CanFit"/> and never consume anything in the first place — or hand the leftovers to the
    /// ground via <see cref="TakeLeftovers"/> (#853), which loses nothing at all.
    /// </para>
    /// </summary>
    public int Overflow { get; private set; }

    private readonly List<ItemAmount> _leftovers = new();

    /// <summary>
    /// The item amounts <see cref="Add"/> could not store, merged per key — and clears them, so a caller that
    /// spills them onto the ground (#853) cannot spill the same overflow twice. <see cref="Overflow"/> keeps
    /// its running total for the warning path.
    /// </summary>
    public List<ItemAmount> TakeLeftovers()
    {
        var taken = new List<ItemAmount>(_leftovers);
        _leftovers.Clear();
        return taken;
    }

    /// <summary>
    /// True when every listed amount would fit (personal inventory first, then cargo when aboard).
    /// Dry-runs the adds against <b>clones</b> of both containers, so the answer accounts for stack
    /// top-up, empty-slot allocation and several outputs competing for the same free slots — exactly
    /// what <see cref="Add"/> would do, without mutating anything.
    /// <para>
    /// Callers that consume inputs before producing outputs MUST check this first: crafting with a full
    /// inventory used to destroy the output <i>and</i> the already-consumed inputs while still reporting
    /// success (reported by a player as "Items futsch" — crafted glass vanished, 24/24 slots occupied).
    /// </para>
    /// </summary>
    public bool CanFit(IEnumerable<ItemAmount> items)
    {
        var personal = _personal.Clone();
        var cargo = _cargo?.Clone();

        foreach (var add in items)
        {
            if (add.Count <= 0)
            {
                continue;
            }

            int maxStack = _content.MaxStackOf(add.Item);
            int leftover = personal.Add(add.Item, add.Count, maxStack);
            if (leftover > 0 && cargo is not null)
            {
                leftover = cargo.Add(add.Item, leftover, maxStack);
            }

            if (leftover > 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// #3082: how many more empty slots the listed amounts need — the same dry run as <see cref="CanFit"/> (top-ups and
    /// cargo included), but it keeps going and counts the stacks of whatever is left over. 0 = everything fits. This is
    /// the number the "no room for the reward" notice tells the player.
    /// </summary>
    public int SlotsShort(IEnumerable<ItemAmount> items)
    {
        var personal = _personal.Clone();
        var cargo = _cargo?.Clone();
        int missing = 0;
        foreach (var add in items)
        {
            if (add.Count <= 0)
            {
                continue;
            }

            int maxStack = System.Math.Max(1, _content.MaxStackOf(add.Item));
            int leftover = personal.Add(add.Item, add.Count, maxStack);
            if (leftover > 0 && cargo is not null)
            {
                leftover = cargo.Add(add.Item, leftover, maxStack);
            }

            missing += (leftover + maxStack - 1) / maxStack;
        }

        return missing;
    }

    /// <summary>
    /// Like <see cref="CanFit"/>, but dry-runs the removal of <paramref name="inputs"/> FIRST — the right
    /// question for a 1:1 exchange (dye/shape/paint), where the outputs may reuse the slots the consumed
    /// inputs free up. Plain <see cref="CanFit"/> answers "would it fit on top of everything I hold", which
    /// wrongly refuses a whole-stack transform in a full inventory. Caller still checks <see cref="Has"/>.
    /// </summary>
    public bool CanFitAfterRemoving(IEnumerable<ItemAmount> inputs, IEnumerable<ItemAmount> outputs)
    {
        var personal = _personal.Clone();
        var cargo = _cargo?.Clone();

        foreach (var need in inputs)
        {
            int remaining = DryRemove(personal, cargo, need.Item, need.Count);
            foreach (var member in _content.GroupMembersOf(need)) // #2958: a group ingredient's other members
            {
                if (remaining > 0 && member != need.Item)
                {
                    remaining = DryRemove(personal, cargo, member, remaining);
                }
            }
        }

        foreach (var add in outputs)
        {
            if (add.Count <= 0)
            {
                continue;
            }

            int maxStack = _content.MaxStackOf(add.Item);
            int leftover = personal.Add(add.Item, add.Count, maxStack);
            if (leftover > 0 && cargo is not null)
            {
                leftover = cargo.Add(add.Item, leftover, maxStack);
            }

            if (leftover > 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// #3191: true when the pool, after giving <paramref name="give"/> away, can store everything in
    /// <paramref name="take"/> — the question of a two-way swap (a trade). It runs the real <see cref="Remove"/> and
    /// <see cref="Add"/> on clones of the containers, so the answer counts every slot the give frees, every top-up and
    /// every changed or worn piece exactly as the swap itself will. Caller checks <see cref="Has"/> first.
    /// </summary>
    public bool CanExchange(IEnumerable<ItemAmount> give, IEnumerable<ItemAmount> take)
    {
        var copy = new MaterialPool(_content, _personal.Clone(), _cargo?.Clone(), _equipment?.Clone());
        copy.Remove(give);
        foreach (var add in take)
        {
            if (copy.Add(add.Item, add.Count) > 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The dry-run half of <see cref="RemoveItem"/> on cloned inventories: the backpack first, then the hold;
    /// returns what is still missing.</summary>
    private static int DryRemove(Inventory personal, Inventory? cargo, string item, int count)
    {
        int fromPersonal = System.Math.Min(count, personal.CountOf(item));
        if (fromPersonal > 0)
        {
            personal.Remove(item, fromPersonal);
            count -= fromPersonal;
        }

        int fromCargo = System.Math.Min(count, cargo?.CountOf(item) ?? 0);
        if (fromCargo > 0)
        {
            cargo!.Remove(item, fromCargo);
            count -= fromCargo;
        }

        return count;
    }

    /// <summary>
    /// Adds items, personal inventory first then cargo. Returns the amount that did not fit anywhere
    /// (0 = fully stored) and accumulates it into <see cref="Overflow"/> and <see cref="TakeLeftovers"/>.
    /// <b>A non-zero return means those items are not stored anywhere</b> — check <see cref="CanFit"/> up
    /// front where the action can still be refused, or take the leftovers and put them somewhere real (the
    /// ground, #853); ignoring the return destroys them.
    /// </summary>
    public int Add(string item, int count)
    {
        int maxStack = _content.MaxStackOf(item);
        int leftover = _personal.Add(item, count, maxStack);
        if (leftover > 0 && _cargo is not null)
        {
            leftover = _cargo.Add(item, leftover, maxStack);
        }

        if (leftover > 0)
        {
            Overflow += leftover;
            var known = _leftovers.Find(l => l.Item == item);
            if (known is null)
            {
                _leftovers.Add(new ItemAmount(item, leftover));
            }
            else
            {
                known.Count += leftover;
            }
        }

        return leftover;
    }
}
