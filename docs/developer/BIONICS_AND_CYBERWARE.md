# Bionics and cyberware (#4531, #4539)

Parts a player installs in the own body. A part makes something the figure can already do a little better; **no part adds
an ability, a key or a button**. The branch opens late (after the clone tank) and is a place to spend late materials.

Player-facing description: [USER_MANUAL.md](../user/USER_MANUAL.md) § "Bionics and cyberware". This note is the
how-it-works for contributors.

## 1. The rules that hold it together

1. **Improvements only.** A new part improves an existing value. A part that would need a key belongs somewhere else.
2. **One part per place**, six places: eyes, breathing, nerves, skin, muscles, legs. Two parts that share a place (night
   eyes or eagle eyes) are the choice the system offers.
3. **Values never add up within the body** — the better one of each counts (`BodyStats.With`).
4. **Every part does something on its own, at once.** A bonus that needs a device comes on top, and the page names the
   missing device (`BodyPageModel.MissingDevices`). Eagle Eyes shipped without this and did nothing for a player without
   binoculars and radar scanner (#4540).
5. **Nothing makes a hazard free.** Every formula has a cap (§3).
6. **No advantage against other players** (§5).
7. **Nothing is lost.** Installing, swapping and removing cost nothing and can always be undone; a removed part goes to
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
| `eyes` | Eagle Eyes | `sight` 0.4, `zoom` 8, `radarRange` 80 | 0.75, 10, 96 |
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

**Buying (#4619).** The cyborg trader of a city's implant shop ([CITY_BUILDINGS.md](CITY_BUILDINGS.md) §12) sells the five
tier I **cyber** parts, one or two a day in turn. Buying and installing one needs no research, and teaches none. Bionic parts
and tier II are never for sale ([ECONOMY.md](ECONOMY.md), principle 2).

## 3. Formulas

All of them live in `BodyUpgrades` (Shared), so the server and the client compute the same number.

| Value | Formula | Cap |
|---|---|---|
| Heat, cold | `hazard × (1 − suit) × (1 − body)` | – |
| Corrosive air, toxic water, poisonous food | `damage × (1 − toxin)` | – |
| Oxygen use | `preparation × (1 − air)` | never below 0.45 |
| Cooldown of weapons and fists | `preparation × (1 − reflex)` | never below 0.65 |
| Melee | `preparation + body` | at most +40 % |
| Digging | pause between two hits `÷ (1 + preparation + body)` (`DigPaceFactor`) | at most +40 % |
| Finding places | `range × (1 + sight)` (`SightRange`) | – |
| Night sight | the stronger of preparation, lamp and eyes | – |
| Sprinting, climbing | stamina use `÷ (1 + sprint)` (`StaminaDrainFactor`); the running speed stays | – |

**Why heat and cold multiply.** The body acts on what the suit lets *through*. Added to the suit's value a skin would be
worth next to nothing beside the climate module (85 % of a possible 90 %).

**Why digging is a pause and not a harder hit (#4542).** Whole hits break a block. More power per hit only helps when it
saves a complete hit, and it hardly ever does: with a diamond drill, tier I saved one on 18 of the 128 blocks that take
several. A shorter pause works on every block. The rhythm belongs to the client (`GameBootstrap.DigPaceFactor`: hand and
drill on a planet, the held break, tools outside the ship); the server has never limited the mining rate, and
`SwingMiningPower` is the tool's power alone. The bio lab's mining preparation follows the same rule.

**The reflex booster shortens a cooldown.** A weapon whose `cooldown` is 0 fires at the client's click rhythm and gains
nothing. The texts say so.

**Zoom and radar range.** The zoom applies to both binoculars. The wheel always has three steps; the eyes widen them
(`OpticSteps`: 2 · 3.3 · 6, 2 · 4 · 8, 2 · 5 · 10). The radar range counts only with a **worn** radar scanner.

## 4. Server

- **Storage:** the parts lie in the `Equipment` inventory at the slots `EquipSlot.Eyes` … `BodyLegs`. The slots were
  appended, so an old save simply has none; no save-version change. `SuitEquipment.IsSuitGear` is false for them.
- **Install, swap, remove:** the existing equip and unequip intents. `EquipmentSystem` adds one gate for body places:
  near a heal tank, in an implant shop (within `ImplantShopReach` of the trader's post, whether the trader is there or not),
  or aboard an own ship with a `medbay` — otherwise `srv.body.need_heal_tank`.
- **Where can I change parts?** The station-affordance list the client already gets carries the word `body`
  (`BodyUpgrades.ChangePlace`) while the gate is open. The client must not read it as a crafting station
  (`BodyPageModel.CraftingStationInReach`).
- `BodyUpgradeSystem` (facade `GameServerBodyUpgrades.cs`, ADR 0019) adds up a player's parts and applies them;
  the callers are the temperature, toxic-world, oxygen, swing and mining code.
- **Finding places (#4540).** `BodyUpgradeSystem.FindPlace` is the one check for landmarks and civilization sites (80
  blocks), giant wrecks and SPS towers (100) and huts (40): the range is multiplied by the player's `sight`. When only the
  eyes made the find, that player gets `srv.body.eyes_found` with the place's name, at most once per place because a place
  is revealed once. The other effects of coming near (VEGA's hint, story events, a hut's resident) keep their distances.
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

- Each place has a symbol of its own (`BodyPlaceIcon`, #4546): eye, lungs, brain, flame and snowflake, biceps, running
  shoe. It shows while the place is empty; an installed part shows its picture. The tab carries the medical cross, the
  samples tab a test tube. `gen_bio_icons.py` and `gen_icons.py` in `tools/ai-assets` make them.
- Six cards around the figure, one line that says whether parts can be changed here, a summary of the body's values. Without
  the blueprint `bionics` that line names the blueprint instead — unless the player owns a part (`BodyPageModel.Usable`): a
  bought one needs no research.
- The detail pane shows the parts of the picked place, **now → after** for every value the part changes, and exactly one
  button: install, swap, remove, go to the recipe or go to the blueprint. When the button is off, the sentence above it
  says why.
- Heat, cold and poison are shown as a percentage of endurance, because the minutes differ from world to world. Air is
  shown in minutes.

There is no difference between the graphics presets: the page is plain UI and the parts change values, not pictures. The
installed parts are not visible on the figure.

The sound `body_install` ([SOUND_DESIGN.md](SOUND_DESIGN.md) §50) plays when a part went in.

## 7. Tests

`BodyUpgradeTests` (formulas, caps, gate, temperature, oxygen, poisonous food, digging, cooldown, duels, recipes and
blueprints), `LandmarkWorldTests` (what Eagle Eyes find, and the message),
`ImplantShopTests` (buying a part and changing it in the shop),
`BodyPageModelTests` (what the page shows and which button), and the content guards for categories, icons, economy and
texts.
