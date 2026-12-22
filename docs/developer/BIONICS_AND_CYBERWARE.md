# Bionics and cyberware (#4531)

Parts a player installs in the own body. A part makes something the figure can already do a little better; **no part adds
an ability, a key or a button**. The branch opens late (after the clone tank) and is a place to spend late materials.

Player-facing description: [USER_MANUAL.md](../user/USER_MANUAL.md) § "Bionics and cyberware". This note is the
how-it-works for contributors.

## 1. The rules that hold it together

1. **Improvements only.** A new part improves an existing value. A part that would need a key belongs somewhere else.
2. **One part per place**, six places: eyes, breathing, nerves, skin, muscles, legs. Two parts that share a place (night
   eyes or eagle eyes) are the choice the system offers.
3. **Values never add up within the body** — the better one of each counts (`BodyStats.With`).
4. **Nothing makes a hazard free.** Every formula has a cap (§3).
5. **No advantage against other players** (§5).
6. **Nothing is lost.** Installing, swapping and removing cost nothing and can always be undone; a removed part goes to
   the backpack. Parts stay with the player on death like all worn gear.

## 2. Data

A part is an item with `equipSlot` set to a body place and a `body` object (`BodyPartDefinition`):

```json
{ "key": "hyper_lung_1", "category": "component", "equipSlot": "breathing", "maxStack": 1,
  "body": { "kind": "bionic", "tier": 1, "air": 0.25 } }
```

| Place (`equipSlot`) | Part | I | II |
|---|---|---|---|
| `eyes` | Night Eyes | `nightSight` 0.35 | 0.6 |
| `eyes` | Eagle Eyes | `zoom` 8, `radarRange` 80 | 10, 96 |
| `breathing` | Hyper Lung | `air` 0.25 | 0.4 |
| `breathing` | Toxin Filter | `toxin` 0.3 | 0.5 |
| `nerves` | Reflex Booster | `reflex` 0.1 | 0.15 |
| `skin` | Heat Skin / Cold Skin → Climate Skin | `heat` 0.3 / `cold` 0.3 | both 0.45 |
| `muscles` | Synthetic Muscles | `melee` 0.15, `mining` 0.1 | 0.25, 0.2 |
| `bodylegs` | Cyber Legs | `sprint` 0.4 | 0.8 |

`kind` is `bionic` (grown, needs cell cultures) or `cyber` (built, needs neurochips). It decides the label and the
materials and has no effect on the numbers.

**Adding a part:** the item with its `body` object, a recipe with a blueprint of the branch, an icon, the texts. No code
is needed as long as it improves one of the values above. The category "Body" (`data/categories.json`, rule
`bodyParts`) finds it by itself.

**Blueprints:** `bionics` (needs the clone tank and bio synthesis) → six branches (`cyber_eyes`, `bionic_breath`,
`bionic_skin`, `cyber_nerves`, `cyber_muscles`, `cyber_legs`), each of which also needs the suit or weapon blueprint it
builds on → `bionics_2` (Symbiosis) for all tier II parts. Together they cost 960 knowledge.

**Tier II** needs a `symbiosis_core`. There are two ways to one on purpose: the memory core of a defeated guardian giant
gives three, and because giants do not wake in every world there is a recipe without them. A tier II part is *not* made
from the tier I one.

## 3. Formulas

All of them live in `BodyUpgrades` (Shared), so the server and the client compute the same number.

| Value | Formula | Cap |
|---|---|---|
| Heat, cold | `hazard × (1 − suit) × (1 − body)` | – |
| Corrosive air, toxic water | `damage × (1 − toxin)` | – |
| Oxygen use | `preparation × (1 − air)` | never below 0.45 |
| Cooldown of weapons and fists | `preparation × (1 − reflex)` | never below 0.65 |
| Melee, digging | `preparation + body` | at most +40 % |
| Night sight | the stronger of preparation, lamp and eyes | – |
| Sprint | stamina use `÷ (1 + sprint)`; the running speed stays | – |

**Why heat and cold multiply.** The body acts on what the suit lets *through*. Added to the suit's value a skin would be
worth next to nothing beside the climate module (85 % of a possible 90 %).

The zoom applies to both binoculars (`OpticSteps`), the radar range only to a **worn** radar scanner: eyes replace neither.

## 4. Server

- **Storage:** the parts lie in the `Equipment` inventory at the slots `EquipSlot.Eyes` … `BodyLegs`. The slots were
  appended, so an old save simply has none; no save-version change. `SuitEquipment.IsSuitGear` is false for them.
- **Install, swap, remove:** the existing equip and unequip intents. `EquipmentSystem` adds one gate for body places:
  near a heal tank, or aboard an own ship with a `medbay` — otherwise `srv.body.need_heal_tank`.
- **Where can I change parts?** The station-affordance list the client already gets carries the word `body`
  (`BodyUpgrades.ChangePlace`) while the gate is open. The client must not read it as a crafting station
  (`BodyPageModel.CraftingStationInReach`).
- `BodyUpgradeSystem` (facade `GameServerBodyUpgrades.cs`, ADR 0019) adds up a player's parts and applies them;
  the callers are the temperature, toxic-world, oxygen, swing and mining code.
- **Wire:** no new message. `ServerRules.OxygenDrainPerSecond` is one new field, so the page can show minutes of air;
  0 (an old server, or a world without oxygen) hides that row.
- **Achievements:** the counters `body:installed`, `body:complete` and `body:tier2`.

## 5. Players against players

Muscles do not count against another player. The reflex booster is harder: the client paces its swings *before* it knows
what they hit, and a server with another rhythm would drop swings the game has already shown (#4526). So the cooldown is
the same for every target, and a hit on a player is scaled down by the same share the cooldown got shorter
(`BodyUpgrades.DuelMeleeFactor`). Damage per second stays what it is without the booster.

## 6. Client

The page is the inventory tab **Body** (`CraftingTechShipUI.Body.cs`); its logic is Unity-free in
`BodyPageModel` (Client.Core) and tested headless. The tab appears once the clone tank is researched, one step before
the branch, or as soon as the player owns or wears a part.

- Six cards around the figure, one line that says whether parts can be changed here, a summary of the body's values.
- The detail pane shows the parts of the picked place, **now → after** for every value the part changes, and exactly one
  button: install, swap, remove, go to the recipe or go to the blueprint. When the button is off, the sentence above it
  says why.
- Heat, cold and poison are shown as a percentage of endurance, because the minutes differ from world to world. Air is
  shown in minutes.

There is no difference between the graphics presets: the page is plain UI and the parts change values, not pictures. The
installed parts are not visible on the figure.

The sound `body_install` ([SOUND_DESIGN.md](SOUND_DESIGN.md) §50) plays when a part went in.

## 7. Tests

`BodyUpgradeTests` (formulas, caps, gate, temperature, oxygen, cooldown, duels, recipes and blueprints),
`BodyPageModelTests` (what the page shows and which button), and the content guards for categories, icons, economy and
texts.
