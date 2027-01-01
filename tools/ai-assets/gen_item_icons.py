# Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
# SPDX-License-Identifier: AGPL-3.0-or-later
# This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
"""Generate content-styled inventory icons (Task 4) via OpenAI images.

Full-colour, centered, transparent-background object icons for every non-block item, ship module
and space tool — the menu/hotbar surface these by key (see IconResolver in the client). Materials
that map to a block already get their block-atlas tile, so they are intentionally NOT listed here.

One API call per icon; resumable (existing out/item_icons/item_<key>.png are skipped) and tolerant
of single failures. Files are named with an ``item_`` prefix so they sit alongside the cyan-line UI
icons in client/Assets/Resources/icons without colliding.

Usage:
    uv run gen_item_icons.py --dry-run            # list, no API calls
    uv run gen_item_icons.py --only creature_meat # one icon (style approval)
    uv run gen_item_icons.py                       # full batch (skips existing)
    uv run gen_item_icons.py --install             # copy out/item_icons -> client Resources/icons
"""
from __future__ import annotations

import argparse
import base64
import os
import shutil
import sys
import time
from io import BytesIO
from pathlib import Path

from dotenv import load_dotenv

OUT = Path("out/item_icons")

# The image model. gpt-image-1-mini (every icon up to 2026-11) is retired; 2026-12-01 the key offered gpt-image-2,
# gpt-image-2.5-flare|sunburst and gpt-image-2.6-flare|sunburst (#4121 used 2.6-sunburst). Override with --model.
MODEL = "gpt-image-2.6-sunburst"
CLIENT_ICONS = Path("../../client/Assets/BlocksBeyondTheStars/../..") / "client" / "Assets" / "Resources" / "icons"
# Resolve the client icons dir relative to the repo root regardless of CWD quirks.
CLIENT_ICONS = (Path(__file__).resolve().parents[2] / "client" / "Assets" / "Resources" / "icons")

# Full colour, single centered object, transparent — reads next to the block-texture material icons.
STYLE = ("a single video-game inventory icon, full colour, painterly sci-fi, one centered object, "
         "soft rim light, subtle shading, fully transparent background, no text, no words, no "
         "letters, no border, no background scenery")

# Non-block ITEMS (materials with a block get their atlas tile instead, so they are omitted here).
ITEMS = [
    # Processed materials & components
    ("iron_ingot", "a shiny grey iron metal ingot bar"),
    ("iron_plate", "a flat rectangular riveted iron metal plate"),
    ("copper_wire", "a neat coil of orange copper wire"),
    ("cable", "a bundle of insulated electrical cables"),
    ("carbon_composite", "a woven black carbon-fibre composite panel"),
    ("energy_cell_1", "a glowing blue rechargeable energy cell battery"),
    ("titanium_plate", "a flat brushed silvery titanium plate"),
    ("data_fragment", "a glowing translucent blue data crystal chip"),
    ("ai_memory_fragment", "a cracked dark crystal memory shard with faint amber circuit traces glowing inside"),
    ("access_code", "a small engraved metal access key-card chip with glowing amber circuit etching, an old industrial control code module"),
    ("ai_core_mk2", "a compact cubic ship AI computer core, brushed gunmetal housing with one glowing cyan ring eye"),
    ("ai_core_mk3", "an advanced spherical ship AI computer core, dark metal lattice with bright cyan energy seams"),
    ("plant_fiber", "a small bundle of dried green plant fibres"),
    ("paint_tool", "a handheld sci-fi paint sprayer tool with a small colour palette of bright paint pots attached"),
    ("blueprint_tool", "a handheld sci-fi surveying tool projecting a small glowing cyan holographic wireframe cube blueprint above it"),
    # Consumables (toxic ones are tinted green at runtime; base art stays natural)
    ("creature_meat", "a juicy grilled steak of meat on a small bone"),
    ("cooked_meat", "a golden-brown roasted meat joint on a small bone with rising steam wisps, freshly cooked over a campfire"),
    ("hearty_stew", "a steaming rustic bowl of thick brown meat and grain stew with red berries, wooden spoon"),
    # #3597: the pens' products and what they cook into
    ("egg", "a single smooth speckled cream-coloured alien farm egg, slightly larger at the bottom"),
    ("milk", "a small glass bottle of fresh white milk with a cork stopper, a drop on the rim"),
    ("wool", "a soft fluffy bundle of pale lavender alien wool, loosely tied with a thread"),
    ("fried_egg", "a fried egg in a small black skillet pan, bright yellow yolk, crispy white edges, light steam"),
    ("pancake", "a short stack of three golden fluffy pancakes on a small plate with a drizzle of red berry syrup"),
    # #4121: bread over the campfire, nutrient paste from the workbench.
    ("bread", "a round golden-brown rustic loaf of bread with a scored crust and a light dusting of flour"),
    ("nutrient_paste", "a small soft metal squeeze tube of purple-red berry nutrient paste with a white screw cap, "
                       "a little dab of paste at the open tip, a tidy sci-fi travel ration"),
    ("burger", "a big juicy hamburger: golden sesame bun, a dark grilled patty, a slice of melted yellow cheese and a green lettuce leaf"),
    # #4217: the Blocks Restaurant's fries — the bag is teal with a white band, never a real chain's red and yellow.
    ("fries", "a small teal-blue paper bag with a white band, filled with crispy golden-yellow french fries standing up out of the open top, no logo and no letters"),
    # #4589: the restaurant's dishes and sauces — a dish on a plate or board, a sauce in a small bowl or bottle.
    ("steak", "a thick seared beef steak with dark grill marks and a pinch of salt flakes on a small dark slate board"),
    ("ham", "a whole pink cured ham with a brown rind and a white bone end, two thin slices cut off in front of it"),
    ("roast_beef", "a tied roast beef joint, brown crust outside, three slices cut off showing the rosy pink inside"),
    ("roast_poultry", "a whole golden-brown crispy roast chicken with two drumsticks, glazed with a little orange-red sauce"),
    ("berry_sauce", "a small white porcelain sauce boat filled with glossy deep red berry sauce, one red berry beside it"),
    ("mushroom_sauce", "a small round brown clay bowl of creamy beige mushroom sauce with two mushroom slices on top"),
    ("fire_sauce", "a small slim glass bottle of bright orange-red hot sauce with a cork stopper and a tiny flame-shaped mark on a blank label, no letters"),
    ("veggie_burger", "a veggie burger: a rustic bread bun around a pale green-speckled vegetable patty, two sliced tan mushrooms on top of it, bright green salad leaves and a drip of orange sauce, a small green leaf stuck on top of the bun"),
    ("vegetable_plate", "a round white dinner plate with grilled orange pumpkin slices, tan mushroom halves, small red cherry tomatoes and green herbs"),
    ("tomato_noodles", "a round white dinner plate with a swirl of yellow spaghetti noodles under bright red tomato sauce with one green leaf on top"),
    ("steak_plate", "a round white dinner plate with a seared steak under creamy mushroom sauce and a thick slice of bread beside it"),
    ("roast_plate", "a round white dinner plate with three pink roast beef slices under deep red berry sauce and a thick slice of bread beside it"),
    # #4187: drinks — every one a glass or a mug, so a drink reads apart from a meal at a glance.
    ("berry_juice", "a small clear drinking glass filled with deep red-purple berry juice, two red berries and a green leaf resting at its base"),
    ("fruit_juice", "a small clear drinking glass of bright orange-yellow fruit juice with a slice of round fruit on the rim and a short straw"),
    ("milkshake", "a tall clear glass of creamy pink berry milkshake with a swirl of white foam on top, a red berry and a striped straw"),
    ("leaf_tea", "a rustic clay mug of steaming green leaf tea with two fresh green leaves floating on top, thin wisps of steam"),
    ("hot_cocoa", "a round white enamel mug of dark brown hot cocoa with a swirl of cream on top and rising wisps of steam"),
    # #4270 honey: the jar of the poisonous twin is the same picture without a colour — the client tints it green.
    ("honey", "a small round glass jar full of golden honey with a wooden honey dipper resting in it, a drop of honey running down the side"),
    ("toxic_honey", "a small round glass jar full of thick honey with a wooden honey dipper resting in it, a drop running down the side"),
    ("honey_bread", "a thick slice of rustic bread spread with glistening golden honey, one drop running over the crust"),
    ("honey_milk", "a round white enamel mug of warm creamy milk with a golden swirl of honey on top and rising wisps of steam"),
    # #4590: the restaurant's drinks.
    ("kids_punch", "a clear glass mug with a handle full of warm ruby-red fruit punch, small fruit pieces and red berries floating in it, thin wisps of steam"),
    ("star_lemonade", "a tall clear glass of pale yellow sparkling lemonade with ice cubes, a star-shaped slice of fruit on the rim and a straw"),
    ("comet_cola", "a tall clear glass of dark brown sparkling cola with ice cubes and rising bubbles, a small comet-shaped swizzle stick, no logo and no letters"),
    ("nebula_smoothie", "a round-bellied clear glass of thick smoothie swirling purple, pink and blue like a nebula, with tiny white sparkles and a wide straw"),
    ("iced_tea", "a tall clear glass of amber iced tea with clear ice cubes and a green leaf, drops of condensation on the glass"),
    ("algae_soup", "a steaming bowl of smooth bright green algae soup with a sprinkle of salt flakes"),
    ("mushroom_skewer", "three grilled tan mushroom caps on a wooden skewer stick, lightly charred"),
    ("berries", "a small cluster of round red berries with a leaf"),
    ("grain", "a small loose handful of ripe golden wheat grains with two short ears of wheat"),
    ("toxic_gland", "a glistening wet alien organ gland"),
    ("toxic_berries", "a small cluster of round berries with a leaf"),
    # Toxica-Maxima (#2066): the meat of a contaminated animal.
    ("toxic_meat", "a slab of raw red meat with a sickly glowing green sheen and dripping green veins"),
    # #2633 derelict stations: what their old supply crates hold — spoiled food (tinted green at runtime like the toxic
    # food) and the log entry someone left behind.
    ("spoiled_food", "an old dented sci-fi food ration tin with the lid peeled half open, the food inside gone grey and fuzzy with mould, a faded peeling label"),
    ("derelict_log", "a small worn sci-fi data log pad with a dim amber screen showing faint lines of handwriting, scuffed grey metal casing with a few scratches and a bent corner"),
    # Fruit trees (#2038): one icon per fruit shape and its toxic twin (the toxic ones stay uncoloured — the client tints them).
    ("fruit_round", "a single plump round red-orange apple-like fruit with a short stem and one small green leaf"),
    ("fruit_long", "a single long slender smooth green pod-like fruit with a short stem"),
    ("fruit_grape", "a small hanging cluster of round purple grapes with a short stem"),
    ("fruit_banana", "a single ripe yellow curved banana with a short brown stem"),
    ("toxic_fruit_round", "a single plump round apple-like fruit with a short stem and one small leaf"),
    ("toxic_fruit_long", "a single long slender smooth pod-like fruit with a short stem"),
    ("toxic_fruit_grape", "a small hanging cluster of round grapes with a short stem"),
    ("toxic_fruit_banana", "a single curved banana-shaped fruit with a short stem"),
    # The pumpkin (#3005): the fruit, its toxic twin (uncoloured, the client tints it), its seeds and the carved lantern.
    ("pumpkin", "a single plump round ribbed orange pumpkin with a short green stem"),
    ("toxic_pumpkin", "a single plump round ribbed pumpkin with a short stem"),
    ("pumpkin_seed", "a small heap of flat oval cream-white pumpkin seeds"),
    ("pumpkin_lantern", "a carved orange pumpkin lantern with a friendly smiling face glowing warm yellow from inside, kid-friendly, not scary"),
    # The festival decorations (#3024): a present, a paper lantern, a diya oil lamp and the marigold's seeds.
    ("gift_box", "a small wrapped gift box in white paper with a bright red ribbon and a bow on top"),
    ("paper_lantern", "a round red paper lantern with golden top and bottom caps and a short red tassel, glowing softly"),
    ("diya_lamp", "a small round terracotta clay oil lamp painted with white dots, with one tiny bright flame"),
    ("marigold_seed", "a small heap of thin dark slender marigold seeds with pale tips"),
    ("flower_seed", ("a small open paper seed bag with a few mixed flower seeds of different shapes spilling out, "
                     "a colourful drawn flower on the bag")),  # #4001
    ("bush_cutting", ("a short green leafy twig cutting with five or six small round fresh leaves and a cleanly "
                      "cut woody end at the bottom")),  # #4003
    ("emergency_ration", "a sealed silver foil ration food pack"),
    ("algae_ration", "a pressed rectangular bar of green cultured algae with a subtle sheen, sci-fi survival food"),
    ("medpack", "a white medical kit box with a red cross"),
    ("field_medkit", "a compact handheld medical injector gadget, white and green casing with a small red cross and a glowing green emitter tip"),
    ("stasis_projector", "a sleek handheld sci-fi stasis projector gun, dark metal with a glowing cyan crystal emitter and faint blue energy rings"),
    ("terrain_blaster", "a chunky heavy handheld sci-fi terrain blaster cannon, dark armoured metal with glowing orange energy vents and a wide barrel muzzle"),
    ("creature_translator", "a sleek handheld sci-fi creature translator device, dark rounded casing with a small glowing cyan screen and a soft concentric sound-wave emitter on the front"),
    ("weather_scanner", "a rugged handheld sci-fi weather scanner, dark casing with a small round barometer-style dial, a glowing amber readout showing a tiny cloud-and-lightning glyph, and a short antenna with spinning anemometer cups on top"),
    ("forage_bait", "a small tied bundle of leafy green plant forage and seeds"),
    ("meat_bait", "a raw red strip of fresh meat on a small metal hook"),
    ("nectar_lure", "a small glass vial of glowing golden sweet nectar with a cork stopper"),
    ("name_tag", "a small rounded blank pet name tag of pale metal on a short cord, with a tiny glowing cyan hologram projector chip on its face"),  # #3035
    ("poster", "a rolled paper poster, half unrolled, the open sheet showing a tiny pixel-art landscape picture with a planet in the sky, cream paper with curled corners"),  # #4145
    ("sign", "a small wooden signboard of two light brown planks nailed to a short square wooden post, the board blank and smooth with a darker wooden frame"),  # #4249
    ("holo_sign", "a small sci-fi holographic sign: a thin blank near-black rectangular plate with a bright glowing cyan frame, floating just above a low dark metal projector base with a thin glowing cyan light strip"),  # #4258
    ("flat_screen", "a thin flat wall television screen in a slim dark grey frame, its glowing face showing a simple bright picture of a tiny planet with a ring circling a yellow sun"),  # #4337
    ("holo_screen", "a sci-fi holographic screen: a translucent glowing cyan rectangle of light with faint scan lines and a small orbiting planet picture inside it, floating just above a low dark metal projector base with a thin glowing cyan light strip"),  # #4337
    ("item_frame", "a small square wooden display frame with a glass front and a light wooden border, an empty dark velvet backing inside, standing slightly turned"),  # #4338
    ("photo_frame", "a wooden picture frame with a brass inner edge and a glass front, holding a small colourful photo of a planet landscape under a starry sky, standing slightly turned"),  # #4584
    ("pinboard", "a wide cork pinboard in a wooden frame with four small blank paper notes in yellow, pink, blue and green held by red pins, two of them joined by a red string"),  # #4585
    ("storage_bag", "a sturdy sci-fi storage bag of woven green plant-fibre cloth with a drawstring top, a metal clasp and a small glowing cyan capacity light on its front"),  # #3099
    ("door_key", "a single sturdy old-fashioned metal door key lying diagonally, warm brass with a round ring handle and two chunky teeth, a small blank steel name tag hanging from the ring on a short chain"),  # #4620
    ("oxygen_tank_1", "a small cyan compressed oxygen gas canister"),
    # Suit / wearable components
    ("suit_teleporter", "a glowing belt teleporter device with swirling portal energy"),
    ("quantum_teleporter", "an upgraded belt teleporter device with violet quantum crystals and a glowing coordinate dial, swirling portal energy"),  # #2995
    ("oxygen_extractor", "a compact atmospheric oxygen extractor device"),
    ("stealth_suit", "a sleek dark stealth cloaking bodysuit"),
    ("armor_chest", "an armored chest breastplate"),
    ("armor_legs", "a pair of armored leg greaves"),
    ("helmet", "a space suit helmet with a tinted visor"),
    ("oxygen_tank_2", "a large high-capacity cyan oxygen tank"),
    ("oxygen_tank_3", "an oversized heavy-duty cyan oxygen tank with reinforced metal bands and a pressure gauge"),
    ("suit_lamp", "a helmet-mounted headlamp casting light"),
    ("suit_liner_1", "a neatly folded padded thermal suit liner undergarment, grey fabric with orange quilted insulation stitching"),
    ("suit_liner_2", "a folded high-tech silver insulation suit liner with layered quilted padding and thin embedded heat pipes"),
    ("suit_liner_3", "a sleek compact suit climate-control module with glowing orange and cyan thermal regulator coils and small vents"),
    ("jetpack", "a rocket jetpack backpack with twin thrusters"),
    ("radar_scanner", "a handheld radar scanner with a small dish"),
    ("comm_radio", "a handheld communications radio with an antenna"),
    ("system_radio", "an upgraded handheld communications radio with a taller dual antenna and a small glowing cyan signal display, brushed metal casing"),
    ("galaxy_radio", "a high-end handheld communications radio with a folding satellite dish antenna and bright glowing magenta-and-cyan signal rings, sleek dark metal casing"),
    # Tools
    ("advanced_scanner", "a sleek handheld scanner with a glowing blue screen"),
    ("mining_beam", "a high-tech handheld mining laser beam emitter"),
    ("basic_drill", "a handheld mining power drill"),
    ("titanium_drill", "a heavy-duty titanium mining drill"),
    ("hand_scanner", "a small handheld scanner device"),
    # #2536: the hand-made wooden tools — rough, primitive, no metal.
    ("wood_pickaxe", "a simple primitive wooden pickaxe, a rough brown wooden handle with a sharpened grey stone head lashed on with green plant-fibre cord"),
    ("wood_club", "a simple primitive wooden club, a thick knobbly brown log tapering to a grip wrapped in green plant-fibre cord"),
    ("wood_spear", "a simple primitive long wooden spear, a straight brown wooden shaft with a sharp grey flint stone tip bound on with green plant-fibre cord, shown diagonally"),
    # Weapons
    ("machete", "a steel machete blade with a grip handle"),
    ("scrap_pistol", "a crude makeshift sci-fi scrap pistol cobbled together from salvaged metal pipes, a taped grip, exposed wires and a short barrel, worn and improvised"),
    ("vibro_knife", "a glowing high-tech vibro combat knife"),
    ("plasma_sword", "a glowing energy plasma sword"),
    ("gauss_pistol", "a sci-fi gauss pistol"),
    ("laser_pistol", "a sci-fi laser pistol"),
    ("plasma_blaster", "a heavy sci-fi plasma blaster rifle"),
    # #4185 the energy bow (2026-12-03): no wooden bow — carbon limbs, a string of light and an arrow of light on it.
    # The first roll was a hair-thin upright bow (8 % of the tile); a chunky bow drawn on the diagonal fills the slot.
    ("energy_bow", "a chunky bold sci-fi recurve bow drawn large on the diagonal so it fills the whole image from the lower left corner to the upper right corner, thick dark carbon-fibre limbs with broad silver metal joints and a thick dark grip in the middle, a big glowing violet energy emitter at each limb tip, a thick brightly glowing violet string of pure energy stretched between the two tips, and one thick glowing violet arrow made of light nocked on the string and lying across the grip, strong violet glow, toy-like stylised shape, kid-friendly"),
    # Task 5 — refined metals / rare-earths (ingots + raw refined materials).
    ("gold_ingot", "a shiny yellow gold metal ingot bar"),
    ("silver_ingot", "a shiny metallic silver ingot bar"),
    ("aluminium_ingot", "a dull silvery aluminium ingot bar"),
    ("tin_ingot", "a dull pale silvery tin ingot bar"),
    ("nickel_ingot", "a greenish-silver nickel ingot bar"),
    ("cobalt_ingot", "a deep-blue cobalt ingot bar"),
    ("platinum_ingot", "a bright silvery-white platinum ingot bar"),
    ("lead_ingot", "a dull bluish-grey lead ingot bar"),
    ("zinc_ingot", "a bluish-silver zinc ingot bar"),
    ("tungsten_ingot", "a dark heavy tungsten ingot bar"),
    ("lithium", "a soft pinkish-white lithium metal nugget"),
    ("uranium", "a faintly glowing yellow-green uranium pellet"),
    ("neodymium", "a purple-grey rare-earth neodymium chunk"),
    ("sulfur", "a small heap of bright yellow sulfur powder"),
    # Task 5 — alloy / electronic components crafted from the new metals.
    ("steel", "a stack of brushed steel metal bars"),
    ("bronze", "a warm golden-brown bronze metal bar"),
    ("brass", "a bright yellow-gold brass metal bar"),
    ("circuit_board", "a green printed circuit board with gold traces and chips"),
    ("power_cell", "a glowing blue high-capacity power cell battery"),
    ("reactor_fuel", "a glowing green reactor fuel rod in a metal casing"),
    ("carbide", "a dark hard tungsten-carbide drill tip"),
    ("magnet", "a red horseshoe magnet with glowing poles"),
    ("light_alloy", "a lightweight brushed silver alloy plate"),
    ("radio_beacon", "a sci-fi radio beacon transmitter device, a slim metal mast on a tripod base with a glowing cyan antenna ring and a blinking status light"),
    ("thumper", "a sci-fi sand thumper device, a squat dark metal piston rig with a heavy hammer head on a wide riveted base plate, orange warning stripes and a small amber status light"),  # #2002 (2026-09-26)
    # #2058 Crystal Net (2026-09-27)
    ("crystal_conduit", "a sci-fi crystal conduit segment, translucent violet crystal rod in a dark metal frame with silver clamps"),
    ("crystal_switch", "a sci-fi wall switch device, dark metal plate with a chunky violet crystal lever and a green status light"),
    ("crystal_button", "a sci-fi push button device, dark metal plate with a large round orange crystal button"),
    ("step_plate", "a sci-fi floor pressure plate, brushed steel square with a violet crystal rim and corner rivets"),
    ("proximity_sensor", "a sci-fi motion sensor device, dark metal housing with a glowing cyan eye lens and antenna fins"),
    ("daylight_sensor", "a sci-fi daylight sensor device, dark metal frame around a pale yellow crystal solar cell with a sun emblem"),
    ("storage_sensor", "a sci-fi storage sensor device, dark metal box with a small crate icon screen and three level lights"),
    ("watcher", "a sci-fi watcher device, dark metal housing with one large violet crystal eye and a thin eyelid ring"),
    ("logic_block", "a sci-fi logic gate cube, dark metal with a glowing blue circuit-trace pattern and a gate symbol"),
    ("timer_block", "a sci-fi timer cube, dark metal with a glowing amber clock face and tick marks"),
    ("alarm_siren", "a sci-fi alarm siren device, dark metal base with a red warning lamp dome and a small horn"),
    ("chime", "a sci-fi doorbell chime, warm brass bell in a dark metal frame with a violet crystal striker"),
    ("horn", "a sci-fi signal horn, large brass horn bell on a dark metal box"),
    ("melody_block", "a sci-fi melody cube, dark metal with glowing pastel crystal keys like a tiny xylophone"),
    ("announcer", "a sci-fi announcer speaker box, dark metal with a violet crystal grille and a small radio dish"),
    ("fabricator", "a sci-fi automatic workbench machine with a small robotic arm over a work surface and a violet crystal window"),
    ("caller", "a sci-fi animal caller post with a brass whistle and a violet crystal tuning fork"),
    ("clone_tank", "a sci-fi cloning tank, dark metal frame around a glass cylinder of glowing teal fluid with bubbles"),
    ("auto_drill_1", "a sci-fi auto-drill mk1, compact dark metal rig with a single steel drill bit pointing down and one violet light"),
    ("auto_drill_2", "a sci-fi auto-drill mk2, heavier dark metal rig with twin steel drill bits, carbide edges and two violet lights"),
    ("auto_drill_3", "a sci-fi auto-drill mk3, massive dark metal rig with a wide diamond-tipped drill head and three violet lights"),
    ("matter_sender", "a sci-fi matter sender pedestal with an upward violet crystal emitter ring and cyan energy motes"),
    ("matter_receiver", "a sci-fi matter receiver pedestal with a downward cyan crystal collector ring and violet energy motes"),
    ("device_eye", "a sci-fi device eye sensor, a dark metal housing with one large round teal crystal lens like an eye and a thin brass rim"),  # #2092 (2026-09-27)
    # #2270 Crystal Net 2 (2026-10-04): moving blocks, the new devices and the remote control
    ("phase_block", "a pale grey stone block with faint glowing violet crystal veins, a few sparkles drifting off one edge as if it could dissolve"),
    ("trapdoor", "a small wooden trapdoor hatch in an iron frame with a ring handle and two hinges"),
    ("bridge_motor", "a sci-fi drawbridge motor, dark metal housing with a big geared winch drum and a short grey bridge plank sliding out"),
    ("piston", "a sci-fi piston block, dark steel housing with a polished steel push plate extended forward on a thick rod"),
    ("lift_motor", "a sci-fi elevator motor, dark metal machine with a large cable pulley, a heavy gear and a cyan up-down arrow sign"),
    ("lift_stop", "a sci-fi elevator call panel, dark metal post with a round glowing call button and small up and down arrow lights"),
    ("lift_gate", "a low sci-fi safety barrier segment, two short dark metal posts with yellow-and-black hazard stripes joined by three glowing amber energy beams, seen at a slight angle"),
    ("signal_display", "a sci-fi display screen block, dark metal frame around a glowing blue screen showing a white star symbol"),
    ("dice_block", "a white sci-fi dice cube with violet crystal pips in a dark metal rim, slightly tilted"),
    ("signal_sender", "a sci-fi signal transmitter, dark metal pedestal with a small antenna sending violet crystal waves"),
    ("signal_receiver", "a sci-fi signal receiver, dark metal pedestal with a small dish antenna catching cyan crystal waves"),
    ("environment_sensor", "a sci-fi weather sensor box with a thermometer, a tiny wind vane and an air gauge dial"),
    ("ship_sensor", "a sci-fi ship sensor panel with a glowing spaceship outline screen and a green hull integrity bar"),
    ("remote_control", "a chunky handheld sci-fi remote control, dark grey with one big round violet crystal button and a short antenna"),
    ("speeder", "a sleek futuristic single-seat hover speeder vehicle seen at a three-quarter angle, smooth silver-blue aerodynamic hull with an open cockpit seat, swept side pods and two glowing cyan engine thrusters at the rear, hovering"),
    ("boat", "a small sturdy open motorboat seen at a three-quarter angle, warm wooden plank hull with a rounded bow, a low metal rail, a single seat and a compact grey outboard motor at the stern, sitting on calm water"),
    # Materialvielfalt — new tiers + functional alloy sinks (non-block items only).
    ("diamond", "a brilliant cut clear pale-blue diamond gemstone with sparkling facets"),
    ("quartz", "a small cluster of clear white quartz crystal points with sharp facets"),  # #4274
    ("lapis_lazuli", "a rough deep ultramarine-blue lapis lazuli gemstone with small golden pyrite specks"),  # #4274
    ("diamond_drill", "a heavy-duty sci-fi mining drill tipped with a glittering blue industrial diamond bit"),
    ("polymer", "a coil of glossy dark synthetic polymer sheet, like industrial plastic"),
    ("alien_slime", "a small glossy blob of bright green alien slime with a soft glow and a few tiny bubbles"),  # #4445
    ("biofuel", "a small glass flask of glowing green-amber biofuel liquid with a cork stopper"),
    # #2106/#2107 oil (2026-09-27): the fluid pump gadget and the refinery lubricant.
    ("fluid_pump", "a handheld sci-fi fluid pump tool, a dark metal body with a wide suction nozzle, a small glass tank showing black oil and a cyan status light"),
    ("lubricant", "a small dark metal can of amber machine lubricant oil with a long thin spout and a drip of oil"),
    # #2110 the feet slot: the suit boots.
    ("boots", "a pair of sturdy sci-fi space-suit boots, dark grey armoured with thick rubber soles and small cyan ankle lights"),
    # #2192 wall climbing (2026-10-03): the two climbing modules.
    ("climbing_gloves", "a pair of sturdy sci-fi space-suit climbing gloves, dark grey with bright orange rubber grip pads on the palms and fingertips and a small cyan wrist-strap light"),
    ("climbing_claws", "a pair of armoured sci-fi space-suit climbing gloves with short curved steel claw spikes on every fingertip, dark gunmetal with orange grip pads and icy pale-blue glints on the claw tips"),
    # #2294–#2297 the suit package (2026-10-04): the titanium set, the spring boots, the glider and the suit battery.
    ("titan_helmet", "a sleek sci-fi space-suit helmet of brushed blue-silver titanium with a dark tinted visor, small cyan side lights and fine panel lines"),
    ("titan_chest", "a sci-fi armoured chest plate of brushed blue-silver titanium with layered overlapping plates, rivets and a small glowing cyan core light in the centre"),
    ("titan_legs", "a pair of sci-fi armoured leg plates of brushed blue-silver titanium with knee guards and thin cyan accent lines"),
    ("spring_boots", "a pair of chunky sci-fi space-suit boots with big shiny silver coil springs under the soles, dark grey with orange accents and small cyan ankle lights"),
    # #3862 (2026-11-20): boots for the titanium, guardian and obsidian sets.
    ("titan_boots", "a pair of sturdy sci-fi armoured boots of brushed blue-silver titanium plates with ankle guards and thin cyan accent lines, side view"),
    ("glider", "a compact sci-fi wing glider backpack with two unfolded bright orange fabric wings stretched over thin silver ribs, a dark grey harness in the middle"),
    ("suit_battery", "a compact sci-fi suit battery pack, a rounded dark metal cell with a glowing bright cyan energy window and a small clip, three green charge bars on its side"),
    # #2278 shock + energy gloves (2026-10-04): the two glove weapons, held in both hands.
    ("shock_gloves", "a pair of chunky sci-fi space-suit gauntlet gloves seen palm-forward, dark gunmetal plating with round glowing cyan shock emitter discs in the palms and a faint ring of cyan air ripple around them, small bright blue static sparks between the fingers"),
    ("shock_cuffs", "a pair of sci-fi police handcuffs, two rounded brushed-steel cuff rings joined by a short dark metal chain, a small glowing cyan-blue shock unit on each ring with a tiny crackle of blue static, friendly and clean, not menacing"),  # #4481
    ("energy_gloves", "a pair of armoured sci-fi power gloves clenched into fists, light grey and warm gold plating with glowing amber energy coils across the knuckles and small crackling golden electric arcs around the fists"),
    # #2237/#2240 the ship scanner (2026-10-04): the built-in scanner's hotbar icon, tier 3 and the two workbench parts.
    ("ship_scanner", "a sleek sci-fi spaceship sensor module: a slim white and gunmetal nose array with one glowing cyan lens, four small glowing cyan holographic corner brackets floating in front of it as if locking onto a target"),
    ("quantum_scanner", "an advanced sci-fi spaceship sensor array: a dark gunmetal module with a ring of small glowing white-gold lenses around a bright central crystal eye, faint golden holographic scan lines fanning out from it"),
    # #4433 the Guardian scanner (2026-12-17): the scanner a Guardian drone or UFO carries from the start.
    ("guardian_scanner", "an alien sci-fi spaceship sensor module: a dark charcoal-grey angular metal housing with red trim plates, one large glowing red crystal eye in the middle, a thin ring of small red lenses around it, loose black cables hanging from its back, faint red holographic scan lines fanning out from the eye"),
    ("sensor_lens", "a round polished crystal sensor lens set in a thin silver metal ring, glowing faint teal-green inside"),
    # #4531: bionics and cyberware — tier II is the same shape with gold
    ("cell_culture", "a small round glass culture dish with a softly glowing green colony of living cells in clear gel"),
    ("neurochip", "a tiny dark microchip with fine silver nerve-like branching threads growing out of its sides and a small cyan glowing centre"),
    ("symbiosis_core", "a fist-sized sphere, one half green living tissue and one half dark polished machine, joined by a glowing white-gold seam"),
    ("night_eyes_1", "a pair of round cybernetic eye lenses in slim dark metal rings, glowing deep violet, shaped like camera lenses"),
    ("night_eyes_2", "a pair of round cybernetic eye lenses in ornate gold metal rings, glowing bright violet and white, shaped like camera lenses"),
    ("eagle_eyes_1", "a single long telescopic cybernetic eye lens with a dark metal barrel and an orange glowing iris"),
    ("eagle_eyes_2", "a single long telescopic cybernetic eye lens with a gold metal barrel and a bright orange and white glowing iris"),
    ("hyper_lung_1", "a friendly stylised pair of smooth translucent light-blue lungs made of soft glass-like gel with small air bubbles inside"),
    ("hyper_lung_2", "a friendly stylised pair of smooth translucent light-blue lungs made of soft glass-like gel with many air bubbles inside and fine gold bands"),
    ("toxin_filter_1", "a small rounded green organic filter capsule with fine layered membranes and a dark metal ring at each end"),
    ("toxin_filter_2", "a rounded bright green organic filter capsule with fine glowing layered membranes and a gold ring at each end"),
    ("heat_skin_1", "a folded square swatch of smooth red-orange honeycomb-patterned material with a cool shimmer"),
    ("cold_skin_1", "a folded square swatch of smooth ice-blue honeycomb-patterned material with a warm shimmer"),
    ("climate_skin_2", "a folded square swatch of smooth honeycomb-patterned material, one half red-orange and one half ice-blue, with a gold edge"),
    ("reflex_booster_1", "a small slim cybernetic module shaped like a lightning bolt in dark metal with cyan glowing lines"),
    ("reflex_booster_2", "a small slim cybernetic module shaped like a lightning bolt in gold metal with bright cyan and white glowing lines"),
    ("synth_muscles_1", "a bundle of smooth red synthetic fibre strands held together by two dark metal clamps"),
    ("synth_muscles_2", "a thick bundle of smooth bright red synthetic fibre strands held together by three gold metal clamps"),
    ("cyber_legs_1", "a pair of sleek robotic lower legs with feet in dark metal and white plating with cyan joints"),
    ("cyber_legs_2", "a pair of sleek robotic lower legs with feet in gold metal and white plating with bright cyan glowing joints"),
    ("quantum_sensor", "a small sci-fi quantum sensor chip: a glowing white-gold crystal suspended inside a dark metal frame with fine golden circuit traces"),
    # #2113 the monorail (2026-09-27): the linker gadget, the cab and the three wagons as packable items.
    ("rail_linker", "a handheld sci-fi rail linker tool, a dark metal grip with two glowing cyan prongs and a small holographic link readout"),
    ("rail_cab", "a sleek sci-fi monorail cab wagon, pale silver-blue with a wide curved cyan windscreen, hovering slightly, side view"),
    ("wagon_seats", "a sleek sci-fi monorail passenger wagon with rows of seats behind large windows, pale silver with cyan trim, hovering slightly, side view"),
    ("wagon_sleeper", "a sleek sci-fi monorail sleeper wagon with bunk windows and warm cabin lights, pale silver with cyan trim, hovering slightly, side view"),
    ("wagon_bar", "a sleek sci-fi monorail bar wagon with a lit counter visible through wide windows, pale silver with amber and cyan trim, hovering slightly, side view"),
    ("bronze_gear", "a single toothed bronze mechanical gear cog with a warm golden-brown sheen"),
    ("brass_fitting", "a small polished brass pipe fitting coupling with threads"),
    ("matter_dust", "a small heap of softly glowing violet-grey crystalline matter dust, faint sci-fi energy sparkles rising from it"),
    ("camera", "a compact retro-futuristic handheld camera, dark rounded metal body with a large glassy cyan-tinted lens, a small shutter button on top and a glowing status light"),
    ("binoculars", "a pair of rugged sci-fi field binoculars seen from the front, dark gunmetal twin barrels with big glassy cyan-tinted lenses, a knurled focus wheel between them and a worn strap lug"),
    ("thermal_binoculars", "a pair of advanced sci-fi thermal binoculars seen from the front, dark armoured twin barrels with deep amber-orange infrared lenses, a small glowing red sensor module on top and orange status lights"),
    # #2210 the bio lab (2026-10-03): samples, the sampler, the seedling and the five preparation forms.
    ("bio_lab", "a sci-fi biology lab bench machine, dark metal body with a glass sample chamber of glowing green fluid, a small microscope arm and a teal status screen"),
    ("bio_sample", "a small sealed glass sample vial with a green leaf fragment floating in clear fluid, a teal metal cap and a tiny label"),
    ("mineral_sample", "a small sealed glass sample vial holding glittering grey-and-orange ore grains, a teal metal cap and a tiny label"),
    ("bio_sampler", "a handheld sci-fi sampling tool, a dark metal pistol grip with a thin needle probe, a small glass vial of green fluid on top and a teal status light"),
    ("seedling", "a small green plant seedling with two round leaves growing from a clump of dark soil in a tiny clear sci-fi pod"),
    ("prep_injector", "a small sci-fi medical injector pen, white and teal body with a glass window of glowing green fluid and a short needle tip"),
    ("prep_gel", "a small squeezable metal tube of glowing green gel with a teal screw cap and a blob of gel at the nozzle"),
    ("prep_bar", "a wrapped sci-fi energy bar, half unwrapped from silver foil, pressed green-brown plant bar with seeds"),
    ("prep_capsule", "two glossy medicine capsules, half teal and half white, lying side by side"),
    ("prep_coating", "a small round metal tin, open, filled with shimmering teal-green protective coating paste and a small brush"),
    # #4104 the Signal Pistol (2026-11-29): a stubby orange flare pistol with a little firework burst above its muzzle.
    ("flare_gun", "a stubby bright orange plastic flare pistol with a wide short barrel, a dark rubber grip and a small dark metal hammer, a glowing golden flare charge in the muzzle and a small colourful firework star burst of red, blue and gold sparks just above the muzzle, soft warm glow"),
    # #2317 the energy rope gun (2026-10-05): the grappling pistol, its rope leaving the muzzle.
    ("energy_rope_gun", "a compact sci-fi grappling pistol with a chunky dark gunmetal body, an orange grip, a round silver rope spool on its side and a short wide barrel from which a short glowing bright cyan energy rope with a small three-pronged hook shoots out, soft cyan glow"),
    # #3290-#3292 (2026-11-06): the guardian set from robot metal, the robber disguise and the flower set. #4502: the
    # player's Guardian gear glows blue (the escort wing's old light); the committed icons were recoloured from the red
    # originals by recolour_guardian_icons.py, these prompts keep a re-roll blue.
    ("guardian_plate", "a thick dark gunmetal-grey robot armour plate with bevelled edges and rivets and one small thin glowing blue light strip, salvaged from a sci-fi robot"),
    ("guardian_helmet", "a sci-fi armoured helmet of dark gunmetal-grey robot plates, open face, a brow ridge with one thin glowing blue visor slit and small sensor blocks over the ears"),
    ("guardian_chest", "a sci-fi armoured chest plate of dark gunmetal-grey robot plates with shoulder pads and one thin glowing blue light band across the chest"),
    ("guardian_legs", "a pair of sci-fi armoured leg plates of dark gunmetal-grey robot metal with knee guards, each knee with one small glowing blue dot"),
    ("guardian_boots", "a pair of sci-fi armoured boots of dark gunmetal-grey robot plates with heavy toe caps, each toe cap with one small glowing blue dot, side view"),
    ("guardian_sword", "a sci-fi energy sword seen diagonally, a chunky dark gunmetal hilt and crossguard and a wide solid brightly glowing blue hologram blade with a white-hot core and a strong blue glow"),
    ("guardian_spear", "a long sci-fi spear seen diagonally, a straight dark gunmetal shaft with a gold collar below a broad brightly glowing blue hologram spear blade with a white-hot core and a strong blue glow"),
    ("guardian_drill", "a handheld sci-fi laser drill, dark gunmetal body with a short emitter nozzle shooting a thin straight bright blue laser beam, a small blue light strip on top and a dark grip"),
    ("robber_cloth", "a neatly folded stack of dark charcoal-black sturdy cloth fabric with visible stitching"),
    ("robber_mask", "a black cloth face mask on its own (no face, no person) that covers nose and mouth, two round grey breathing-filter canisters on its sides and a small dark grille in the middle, kid-friendly, not scary"),
    ("robber_jacket", "a black jacket with a high turned-up collar and a grey zip down the front, front view, no person"),
    ("blue_blossom", "a single pretty bright blue bell-shaped blossom with a white centre and a short green stem with one leaf"),
    ("flower_wreath", "a round wreath of woven green leaves with eight pretty bright blue blossoms with white centres, seen from slightly above"),
    ("flower_bracelets", "a pair of green woven bracelets, each decorated with three small bright blue blossoms with white centres"),
    # #3294/#3295 (2026-11-06): the finale's reward and the friendly hunter robot built from it (light-blue lights, never red).
    ("robot_core", "a round sci-fi robot power core the size of a fist, a dark gunmetal casing with bolted segments and a bright glowing light-blue energy heart in the middle, soft light-blue glow"),
    ("hunter_robot", "a small friendly sci-fi robot folded up into a compact cube for carrying, dark gunmetal and grey plates, one wide glowing light-blue visor slit and a small light-blue reactor light, kid-friendly, cute, not scary"),
    # #3322 (2026-11-07): door 24 of the Advent calendar — ringing it calls Rudolpho, the alien reindeer.
    ("star_bell", "a small shiny golden bell with a little glowing golden star as its clapper peeking out below the rim, a red satin ribbon bow tied at the top, warm soft glow, cosy and festive, kid-friendly"),
    # #3343 (2026-11-07) the buried G.D.S. ruins: Ressaw (a milky glowing white liquid), its crystal, the diving suit, the
    # drill, the lamp and the conduit — milky white with the G.D.S. trim of gds_desert (deep purple, dark red) — and the
    # G.D.S. log found in the ruin crates (one icon for every seed, like derelict_log). The conduit keeps its own icon like
    # crystal_conduit; the other block items (ressaw_block and the three ruin props) show their block tile.
    ("ressaw", "a small sealed sci-fi glass canister filled with glowing milky white liquid with soft swirls, deep purple metal caps on top and bottom, a soft white glow"),
    # The first crystal and conduit came back as clear empty glass; asking for a solid milky core keeps the Ressaw look.
    ("ressaw_crystal", "a cluster of three chunky solid opaque milky white opalescent crystal shards glowing softly from inside, a faint pale violet sheen on the facets and a soft white glow around them"),
    ("ressaw_helmet", "a rounded sci-fi diving helmet with one large round glass visor, a milky white shell with a deep purple visor ring, small bolts and a thin dark red trim stripe"),
    ("ressaw_suit", "a sci-fi diving suit chest piece on its own, a milky white armoured torso with deep purple shoulder plates, thin dark red trim lines and a small round glowing white crystal light in the centre, front view, no person"),
    ("ressaw_leggings", "a pair of sci-fi diving suit leg pieces on their own, milky white armoured legs with deep purple knee guards and thin dark red trim lines, no person"),
    ("ressaw_boots", "a pair of sturdy sci-fi diving boots, milky white with deep purple soles and toe caps, thin dark red trim and small glowing white ankle lights"),
    # #4446 the DISTRU protective suit (Justus): a closed yellow hazmat work suit with black mask, backpack and boots.
    ("distru_helmet", "a closed bright yellow hazmat protective hood on its own, a black rubber breathing mask over the mouth with two short black tubes at the cheeks and a small rectangular glass eye strip above the mask, front view, no person, kid-friendly"),
    ("distru_suit", "a bright yellow closed hazmat protective suit torso on its own with darker yellow folds, a black backpack on the back and a grey hose running from the backpack over the shoulder, front three-quarter view, no person, kid-friendly"),
    ("distru_leggings", "a pair of bright yellow hazmat protective suit trousers on their own with darker yellow folds at the knees, front view, no person, kid-friendly"),
    ("distru_boots", "a pair of sturdy black rubber work boots with a bright yellow rim at the top, side view, no person, kid-friendly"),
    ("ressaw_drill", "a heavy-duty sci-fi mining drill with a deep purple metal body, dark red side rails and a glowing milky white crystal drill bit at its tip"),
    ("ressaw_lamp", "a helmet-mounted sci-fi headlamp module, a small deep purple metal housing with a round lens of glowing milky white crystal casting soft white light, thin dark red trim"),
    ("ressaw_conduit", "a sci-fi crystal conduit segment, a solid opaque milky white crystal rod glowing bright white from inside, held in a dark metal frame with silver clamps and thin deep purple trim"),
    ("gds_log", "a small old worn sci-fi data log tablet with a deep purple metal casing and dark red trim, a dim pale screen showing faint lines of strange glyphs, scuffed edges and a hairline crack in one corner"),
    # #3363 the Sounders story pack (2026-11-07). ONE song disc is generated; the story and socket discs
    # (item_song_disc_<name>) are colour variants of it made by recolour_song_discs.py (no model).
    ("song_disc", "a round flat disc of glossy black obsidian seen at a slight angle, fine spiral grooves winding from the rim to the centre and glowing faintly teal, a softly glowing round teal crystal set in the very centre, kid-friendly"),
    ("resonance_blaster", "a friendly hand-held alien music device like a small toy horn, a glossy black obsidian and pale teal body with a wide flared horn bell mouth at the front, a row of small glowing pastel crystal keys on top like a tiny xylophone and a rounded grip, side view, kid-friendly, not a gun"),
    ("obsidian_helmet", "an alien armour helmet of glossy black obsidian plates, open face, two long elegant ear-shaped fins sweeping up and backwards on its sides like big listening ears, thin glowing teal lines along the fins, kid-friendly"),
    ("obsidian_chest", "an alien armour chest plate of glossy black obsidian plates with rounded shoulder pads and one round empty disc socket ring glowing soft teal in the middle of the chest, thin teal lines, front view, no person"),
    ("obsidian_legs", "a pair of alien armour leg plates of glossy black obsidian with rounded knee guards and thin glowing teal lines down the sides, front view, no person"),
    ("obsidian_boots", "a pair of alien armour boots of glossy black obsidian plates with rounded toes and thin glowing teal lines along the sides, side view, no person"),
    ("song_spindle", "a small alien music artifact: a round black obsidian pedestal with thin glowing teal spiral grooves and a tall slender glowing pale teal and violet crystal spindle standing upright in its middle, soft glow"),
    # #3685: the memory core a defeated guardian giant leaves in each fighter's crate — the old builder's last order inside.
    ("guardian_giant_core", "a heavy fist-sized sci-fi machine memory core, a chunky hexagonal housing of grey riveted metal panels with a few rust spots, one round dim red glass lens glowing softly on its front, thin faint red circuit lines on its sides and two short cut cable stubs at the back, kid-friendly"),
    # #3912 the sky-lights and the other side (2026-11-21): the Service's hacking chip (blue-grey, blue contacts — "a USB
    # stick" in the player's idea), the sleeper's rusted sidearm and what a workshop rebuilds it into (dark robot metal,
    # red lines, a long barrel) and ECHO's memory core — the guardian giant core's sister with a soft blue light. The
    # crossing disc (item_song_disc_crossing) is a colour variant of song_disc, made by recolour_song_discs.py.
    ("hacking_chip", "a small chunky sci-fi data stick hacking chip seen at a slight angle, a brushed blue-grey metal body with fine engraved circuit lines and one tiny glowing blue status light, a short plug at its end with a row of bright glowing blue contact pins, kid-friendly"),
    ("guardian_plasma_rusted", "an old broken chunky sci-fi blaster sidearm with a long straight barrel and a rounded body in side view, toy-like stylised shape, rusted through, dull orange-brown corroded metal with flaking rust and a ragged hole eaten through the casing, a cracked dark dead emitter lens at the muzzle, no glow and no light anywhere, clearly broken and unusable, the whole object small and fully inside the image with a wide empty margin on every side, kid-friendly"),
    ("guardian_laser", "a chunky sci-fi laser blaster sidearm with a long straight slender barrel and a rounded body in side view, toy-like stylised shape, dark gunmetal-grey robot armour plates with bevelled edges and rivets, thin brightly glowing pure blue light lines running along the barrel and the body and a small glowing blue emitter lens at the muzzle, a dark grip, kid-friendly"),
    # #4446: the DISTRU-Corporation's atom blaster — yellow, with a green laser.
    ("atom_blaster", "a chunky sci-fi blaster pistol in side view, toy-like stylised shape, a bright yellow body with a black grip and a black rail on top, a short dark barrel ending in a brightly glowing green emitter tip, a soft green glow, kid-friendly"),
    ("echo_memory_core", "a heavy fist-sized sci-fi machine memory core, a chunky hexagonal housing of clean grey riveted metal panels, one round glass lens glowing soft calm blue on its front, thin faint blue circuit lines on its sides and two short cut cable stubs at the back, kid-friendly"),
    # #4504: the Guardian speeder (black, blue headlights, a blue laser at the bow) and its plan from an old SPS garage.
    ("guardian_speeder", "a sleek futuristic single-seat hover speeder vehicle seen at a three-quarter angle, a matte near-black armoured hull of angular robot plates, an open cockpit seat, two brightly glowing pure blue headlights at the front corners, a short dark laser cannon barrel with a glowing blue tip mounted at the nose, two small glowing cyan engine thrusters at the rear, hovering, kid-friendly"),
    # #4583: the holo computer (its block tiles are its four displays, so it needs a picture of its own).
    ("holo_computer", "a sleek futuristic desktop computer, a flat dark gunmetal console with a glowing cyan key deck and a thin upright transparent hologram screen between two glowing cyan projector bars, the screen shows a small ringed planet and stars, kid-friendly"),
    ("guardian_speeder_plan", "a rolled-out old technical blueprint sheet on blue paper with white line drawings of a small hover speeder vehicle seen from the side and from above, curled corners, slightly worn and dusty, a small round blue stamp in one corner, kid-friendly"),
    # #4918/#4919 (2027-01-01): the grav boots (spring boots' younger sister, a glowing sole instead of springs) and the rocket
    # hang glider (the jetpack's rockets with the glider's sail).
    ("grav_boots", "a pair of chunky sci-fi space-suit boots, dark grey armour with very thick soles that are one solid slab of brightly glowing turquoise light, a soft turquoise glow under them, no springs, side view, kid-friendly"),
    ("rocket_glider", "a compact sci-fi flying backpack: two slim silver rocket pods side by side with small orange flames at their lower ends, and between them a bright orange fabric hang-glider sail on thin silver ribs, half folded, sticking out to both sides, smooth pods without any numbers or markings, kid-friendly"),
    # #4920 (2027-01-01): a rifle for every fighting handgun, in the colours of the pistol's held model, and the part they share.
    ("scrap_rifle", "a long makeshift sci-fi rifle with a shoulder stock in side view, toy-like stylised shape, cobbled together from salvaged copper-brown pipes, a brown wooden stock and fore-end wrapped in tan cloth tape, brass clamps and a short flared grey metal muzzle, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("gauss_rifle", "a long sci-fi gauss rifle with a shoulder stock in side view, toy-like stylised shape, a dark grey body, two long parallel light silver rails as the barrel with a thin bright cyan line of light glowing between them, a row of copper coils around the rails, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("laser_rifle", "a long sleek sci-fi laser rifle with a shoulder stock in side view, toy-like stylised shape, a light silver-white metal body with bright red panels, a slender dark grey barrel with silver cooling rings and a small glowing red lens at the muzzle, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("atom_rifle", "a long chunky sci-fi atom rifle with a shoulder stock in side view, toy-like stylised shape, a bright yellow body and a bright yellow stock with a black grip and a long black rail on top, green glowing windows in its side and a long dark barrel ending in a brightly glowing green tip, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("plasma_rifle", "a long heavy sci-fi plasma rifle with a big shoulder stock in side view, toy-like stylised shape, a dark violet-grey body with light silver plates, glowing bright violet energy chambers along its side, warm brass rings around a long wide barrel with a glowing violet muzzle, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("guardian_rifle", "a long angular sci-fi laser rifle with a shoulder stock in side view, toy-like stylised shape, dark gunmetal-grey robot armour plates with bevelled edges and rivets, a long split two-pronged barrel with a thin brightly glowing pure blue light line between the prongs and a blue light strip along the body, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    ("rifle_frame", "an unfinished bare part for building, the skeleton frame of a toy-like sci-fi blaster rifle in side view: only a light silver metal stock with an open triangular cut-out, a black polymer grip and a long empty rail with round screw holes, no barrel, no muzzle, no light, drawn on the diagonal from the lower left to the upper right, the whole object fully inside the image, kid-friendly"),
    # #4923-#4930 (2027-01-01): the red fluid, the Language Memory and the Aquaris things - dark warm sandstone with simple carved
    # signs and a soft warm red glow, the stones floating apart. No hands, no handles; the fluid is light in a flask, never blood.
    ("gt_fluid", "a small round glass flask with a carved brown sandstone stopper, filled with a brightly glowing warm red liquid full of light, with lighter orange swirls and tiny golden sparkles in it like a magic potion, a soft warm red glow around it, friendly, no drips, no splashes"),
    ("language_memory", "a small alien memory device: a flat rounded tablet of dark warm brown sandstone with a ring of simple carved geometric signs (circles, crosses, plus signs) glowing soft warm red, a small green microchip with gold contacts set into its lower half and one upright pale blue crystal standing in a socket in its upper half, seen at a slight angle, kid-friendly"),
    ("aquaris_light", "three small rounded dark warm brown sandstone cubes floating in a loose triangle with clear gaps of empty space between them, each with one simple carved geometric sign on every face and bright warm light shining out of the carvings, a soft warm glow around each stone, nothing connects them, kid-friendly"),
    ("aquaris_ring", "exactly eight small chunky dark warm brown sandstone blocks floating in a perfect circle with clear gaps of empty space between them and an empty middle, each with one simple carved geometric sign glowing soft warm red, seen from the front, nothing connects them, kid-friendly"),
    ("aquaris_triangle", "exactly three big chunky dark warm brown sandstone blocks floating at the corners of a large triangle, one at the top and two at the bottom, with wide gaps of empty space between them and an empty middle, each with one large simple carved geometric sign glowing strong warm red, seen from the front, nothing connects them, kid-friendly"),
    # The first roll was a flat fan like a slice of pizza: ask for round rings in depth.
    ("aquaris_drill", "a round three-dimensional drill tip made of thirteen separate chunky dark warm brown sandstone cubes floating in the air: three round rings of cubes one behind the other on one axis, seen at a three-quarter angle so that each ring is an open ellipse with an empty middle, a wide ring of five cubes at the upper left, a smaller ring of four in the middle, a small ring of three, and one single pointed stone as the tip at the lower right, wide clear gaps of empty space between all stones, simple carved geometric signs glowing soft warm red, faint curved motion lines of warm light around it, no handle, no machine, kid-friendly"),
    ("aquaris_pump", "six small chunky dark warm brown sandstone blocks floating in a ring around one big round shining drop of clear blue water in the middle, clear gaps of empty space between all of them, each stone with one simple carved geometric sign glowing soft warm red, nothing connects them, kid-friendly"),
    ("aquaris_scanner", "six small chunky dark warm brown sandstone blocks floating in a ring around one friendly round glowing red lens eye with a small white highlight set in a thick round brown sandstone rim in the middle, the lens is a plain smooth camera lens with a dark round pupil and has no face, no mouth and no smile, clear gaps of empty space between all of them, each stone with one simple carved geometric sign glowing soft warm red, nothing connects them, kid-friendly"),
    ("aquaris_helmet", "the shape of an open-faced helmet made only of separate curved plates of dark warm brown sandstone that float a little apart, one dome plate on top, a brow plate and two cheek plates, clear gaps between the plates with soft warm red light shining through them, simple carved geometric signs glowing soft warm red, empty inside, no person, kid-friendly"),
    ("aquaris_chest", "the shape of a chest armour made only of separate plates of dark warm brown sandstone that float a little apart, two rounded shoulder plates, two breast plates and three belly plates, clear gaps between the plates with soft warm red light shining through them, simple carved geometric signs glowing soft warm red, no glow and no haze outside the stones, a clean cut-out edge, front view, no person, kid-friendly"),
    ("aquaris_legs", "the shape of a pair of leg armour made only of separate plates of dark warm brown sandstone that float a little apart, for each leg one long thigh plate, one round knee plate and one long shin plate, clear gaps between the plates with soft warm red light shining through them, simple carved geometric signs glowing soft warm red, front view, no person, kid-friendly"),
    ("aquaris_boots", "the shape of a pair of boots made only of separate chunky pieces of dark warm brown sandstone that float a little apart, for each boot a toe stone, a heel stone, a sole stone and an ankle ring of small stones, clear gaps between the pieces with soft warm red light shining through them, simple carved geometric signs glowing soft warm red, side view, no person, kid-friendly"),
]

# Ship MODULES (builder UI). Space-view laser/tractor reuse ship_laser_basic / tractor_beam.
MODULES = [
    ("cockpit", "a spaceship cockpit pod with a windshield"),
    ("reactor", "a glowing ship fusion reactor core"),
    ("life_support", "a ship life-support oxygen recycler unit"),
    ("quarters", "a ship crew quarters bunk module"),
    ("medbay", "a ship medical bay pod with a red cross"),
    ("workshop", "a ship workshop crafting bench with tools"),
    ("cargo_hold_basic", "a small stack of ship cargo crates"),
    # #4433 the small cargo bay of the Guardian drone (2026-12-17).
    ("cargo_hold_small", "one single small dark charcoal-grey ship cargo crate with red trim plates on its corners and one small glowing red status light"),
    ("cargo_hold_1", "a large ship cargo container module"),
    ("cargo_hold_2", "two large stacked ship cargo container modules with glowing cyan status strips"),
    ("cargo_hold_3", "a tall triple-stack of large ship cargo container modules bound by a heavy steel frame, glowing cyan status strips"),
    ("refinery", "a ship ore refinery smelter module"),
    ("detoxifier", "a ship chemical detoxifier purifier module"),
    # Toxica-Maxima (#2067): the decontaminator ship module (the placed block shows its own tile).
    ("decontaminator", "a ship decontamination module, a sealed steel rinse chamber with a round porthole of glowing green fluid, green-and-black hazard stripes and pipes"),
    ("transmuter", "a ship matter transmuter module, a dark hexagonal reactor housing with a glowing violet matter-reassembly core and faint energy arcs"),
    ("tractor_beam", "a ship tractor-beam emitter dish projecting a beam"),
    ("oxygen_generator", "a ship oxygen generator with a tank"),
    ("docking_module", "a ship docking clamp port ring"),
    ("jump_generator", "a glowing ship jump-drive warp generator coil"),
    ("radar_array", "a ship radar dish array"),
    # #2140: the planet scanner — surveys a world's ore veins from orbit.
    ("planet_scanner", "a ship planetary survey scanner module, a compact dark steel housing with a rotating sensor dome projecting a fan of glowing cyan scan lines down onto a small rocky planet with orange ore veins"),
    ("hull_plating", "layered reinforced ship hull armor plating"),
    ("shield_generator", "a ship shield generator projecting an energy bubble"),
    ("asteroid_breaker", "a ship-mounted asteroid mining cannon"),
    ("ship_laser_basic", "a small ship laser turret"),
    ("ship_cannon_1", "a ship cannon turret"),
    ("laser_cannon_2", "a heavy ship laser cannon turret"),
    # #3758/#3759 space combat (2026-11-17): four weapons with their own behaviour and two manoeuvre upgrades.
    ("missile_launcher", "a ship missile launcher pod, a dark gunmetal box rack with four round launch tubes, one orange-tipped missile half out of its tube on a small flame"),
    ("scatter_cannon", "a short wide ship scatter cannon with three stubby barrels side by side in a flared muzzle, glowing yellow at the tips"),
    ("ion_pulse", "a ship ion pulse emitter, a round dish of white metal with a pale blue crystal core and thin blue electric arcs jumping across it"),
    ("point_defense", "a small automatic ship defence turret, a compact dome with two thin barrels and one glowing green sensor eye"),
    ("afterburner", "a ship afterburner engine nozzle, a wide dark metal exhaust cone with a bright orange-white flame cone bursting out of it"),
    ("maneuvering_thrusters", "a cluster of four small ship manoeuvring thruster nozzles on a white block pointing in different directions, each puffing a short blue jet"),
]

ALL = [("item", k, d) for k, d in ITEMS] + [("item", k, d) for k, d in MODULES]


def main() -> None:
    ap = argparse.ArgumentParser(description="Generate content-styled inventory/module icons (Task 4).")
    ap.add_argument("--dry-run", action="store_true", help="list the manifest without calling the API")
    ap.add_argument("--only", metavar="KEY", help="generate just this one key (style approval)")
    ap.add_argument("--install", action="store_true", help="copy out/item_icons/*.png into the client Resources/icons")
    ap.add_argument("--model", default=MODEL, help=f"the OpenAI image model (default {MODEL})")
    args = ap.parse_args()

    if args.install:
        CLIENT_ICONS.mkdir(parents=True, exist_ok=True)
        n = 0
        for png in sorted(OUT.glob("item_*.png")):
            shutil.copy2(png, CLIENT_ICONS / png.name)
            n += 1
        print(f"[install] copied {n} icons -> {CLIENT_ICONS}")
        return

    manifest = [(p, k, d) for (p, k, d) in ALL if not args.only or k == args.only]
    if args.only and not manifest:
        sys.exit(f"--only {args.only}: no such key in the manifest")

    print(f"[item-icons] {len(manifest)} icons")
    if args.dry_run:
        for i, (prefix, key, desc) in enumerate(manifest, 1):
            print(f"  {i:2d}. {prefix}_{key:22s} {desc}")
        return

    load_dotenv()
    key_env = os.environ.get("OPENAI_API_KEY")
    if not key_env:
        sys.exit("OPENAI_API_KEY is not set.")

    from openai import OpenAI
    from PIL import Image

    client = OpenAI(api_key=key_env)
    OUT.mkdir(parents=True, exist_ok=True)

    done = skipped = failed = 0
    fails: list[str] = []
    total = len(manifest)
    print(f"[model] {args.model}, low, 1024x1024 — {total} images")

    for i, (prefix, key, desc) in enumerate(manifest, 1):
        out = OUT / f"{prefix}_{key}.png"
        if out.exists() and out.stat().st_size > 0:
            skipped += 1
            print(f"[{i}/{total}] {key}: skip (exists)")
            continue

        prompt = f"{STYLE}, of {desc}"
        ok = False
        for attempt in (1, 2):
            try:
                resp = client.images.generate(
                    model=args.model, prompt=prompt, size="1024x1024",
                    quality="low", n=1, background="transparent")
                raw = base64.b64decode(resp.data[0].b64_json)
                img = Image.open(BytesIO(raw)).convert("RGBA").resize((128, 128), Image.LANCZOS)
                img.save(out)
                done += 1
                ok = True
                print(f"[{i}/{total}] {key}: ok ({out.stat().st_size} bytes)")
                break
            except Exception as exc:  # noqa: BLE001
                print(f"[{i}/{total}] {key}: attempt {attempt} failed: {exc}")
                time.sleep(2)

        if not ok:
            failed += 1
            fails.append(key)

    print(f"\n[item-icons] done. generated={done} skipped={skipped} failed={failed} of {total}")
    if fails:
        print("[item-icons] failed: " + ", ".join(fails))
    print("[item-icons] next: review out/item_icons, then `uv run gen_item_icons.py --install`")


if __name__ == "__main__":
    main()
