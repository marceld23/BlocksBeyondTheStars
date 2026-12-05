# Changelog

All notable changes to **Blocks Beyond the Stars** are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Versions are date-based (CalVer) `YYYY.MM.N` — year, month, release counter within the month
(e.g. `2026.7.2`; SemVer2-valid, so no leading zeros and never a fourth part — see
[ADR 0012](docs/developer/adr/0012-calver-date-based-versioning.md)). Releases up to
[0.9.1] followed [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Each release below mirrors its [GitHub release notes](https://github.com/marceld23/BlocksBeyondTheStars/releases);
the richer, screenshot-laden versions live there. `(#123)` references the pull request or issue.

## [2026.12.5] — 2026-12-05

**Signs you write on, grey masonry, and a speeder you build yourself.** You can put up **signs with your own text**
now — a wooden board, or a **holo sign** made of light in five colours. Two new building blocks, **Cut Stone** and
**Stone Bricks**, give you grey walls for towers and castles. At the new **Vehicle Workshop** you build your **speeder
or your boat out of blocks**, and from then on it looks the way you built it. And the trade screen of the last version
gets two fixes and two small helps.

ℹ️ **Compatibility:** three new blocks shift the block list — the **save version rises from 25 to 26**: a world is
converted the first time you open it (the game makes a backup first), and the previous version of the game can no
longer open it afterwards. The **terrain generation stays at 52**: your worlds keep their landscape and their cities,
and **everything new comes to every world, old and new**. The **network protocol stays at version 14**, but because the
list of blocks changed, game and server must both be on 2026.12.5: an older game is asked to update when it joins.

### 🪧 Signs with your own text (#4249)

- **A sign** is a small wooden board with your text: *"Shop"*, *"Welcome to my base!"*, *"Danger — lava!"*. You craft
  it **by hand**, without a blueprint: 1 wooden planks make two signs.
- **Put up:** hold the sign and press **Place** at a **wall** (it hangs there) or at the **top of a block** (it stands
  there on a post, turned toward you). The sign screen opens: type the text and press *Put up*.
- **Up to 60 characters.** The board breaks them into up to four lines by itself, and the preview shows exactly what
  the board will show.
- **Read, change, take down:** press **E** at a sign. The screen shows its text large — handy on a small screen.
  Whoever put it up, and the world's admins, can change the text there or take the sign down and get it back.
- Signs work on planets, in bases and **inside your own ship**. 200 fit in one world, 32 in one ship.
- **The text goes through the same filter as the chat:** some words are replaced with `***`, and some texts are
  refused. `/reportsign` reports the sign next to you, with its text, to the world's admins; they remove signs with
  `/signwipe`.
- **Who may put up signs** is a world rule (*Signs*: Auto, Off, Admins, Everyone). Auto means everyone. With Off, the
  signs that stand stay and can still be taken down.
- On a controller the text field brings up the on-screen keyboard; in the browser on a tablet it opens the tablet's
  keyboard.

### 💡 Holo signs (#4258)

- The same sign **made of light**: a dark plate with a glowing frame and glowing text. Standing, it floats over a small
  projector instead of a post.
- You craft it at the **workshop**, without a blueprint: 1 glass, 1 crystal and 1 circuit board make two.
- **Five glow colours:** cyan, green, amber, magenta and white. You pick one when you put the sign up, and you can
  change it any time later.
- It glows by itself, so you can read it at night. It is **not a lamp**, though: it does not light its surroundings.
- Everything else works as with the wooden sign, and both kinds count toward the same limits.

### 🧱 Cut Stone and Stone Bricks (#4259)

- Two grey blocks for walls, towers and castles. Both are made at the **workshop**, without a blueprint:
  **4 stone → 4 Cut Stone** (big, even blocks) and **4 Cut Stone → 4 Stone Bricks** (small bricks).
- Both can be **dyed**. Their joints sit on the grid the shapes are cut on, so a slab or a stair always shows whole
  stones.

### 🚤 The Vehicle Workshop: your own speeder or boat (#4260)

- **A new block**, crafted at the workshop without a blueprint (4 iron plates, 2 cables, 1 glass). **Behind it lies a
  build box**: 3 blocks wide, 3 high and 5 long. Aim at the block and the box is outlined in light — the yellow end is
  the front, the small red frame is the driver's seat.
- **Build your vehicle in the box** out of ordinary blocks. Then press **E** at the workshop and choose *Build from
  the box* for the **speeder** or the **boat**.
- **The blocks are used up** — they become your vehicle. From then on your speeder (or your boat) looks like your
  design: the one that is out right now and every one you deploy later. Each kind has its own design, and other
  players see it.
- **Change it or undo it:** build something new and press the button again — the blocks of the design before come
  back to you. *Reset* gives the vehicle its standard look and returns the blocks. What does not fit in your inventory
  lands on the ground at the workshop.
- **The rules:** at least 6 blocks; the two seat cells stay empty and the cell under the seat is filled; only whole
  building and terrain blocks **that a player placed**. Dyed blocks are fine, and the dye is kept. Cut shapes, painted
  blocks, machines, lamps, crates and doors are not — the game names the block that is in the way, and takes nothing
  until the whole box fits.
- **It changes the looks only.** Speed, energy, hull and handling stay the same, and you sit in the same spot.

### 🛒 Trade (#4247, #4248, #4250, #4251)

- **Fixed: the rows of the trade screen were cut off on the left** — and those of the tuning garage too.
- **Fixed: in Creative the trade screen said "not enough credits"** although buying costs nothing there. Every price
  shows as 0 now.
- **"Buys: …"** The first line of the Sell side says what this vendor buys (*"Buys: ores, metals"*), even while you
  carry none of it.
- **Every place seeks two goods a day now** instead of one: the day's pick as before, plus one everyday good from the
  cheaper half of what the place buys — at a miner that is salt, sulfur or silicate. Both pay their full value.
- "Max" on the Buy side stops at 64 packs, which is the most one purchase can hold. It used to show sums up to 99
  packs that were never charged.

### 🎯 Missions you post (#4252)

- When somebody completes a mission you posted, you get one and a half times your stake back. **If you were offline
  at that moment, the items of that return were lost** — only the credits waited for you. Now the whole return waits
  and comes at your next login.
- What finds no room in your backpack is no longer destroyed: it waits too, and the game tells you.

### 🌍 Languages (#4253–#4255)

- **French:** the trade console and the trade post no longer say "troc" (barter).
- **Ukrainian:** the medpack is "Аптечка", and a blueprint is "креслення" everywhere — ten texts used the Russian
  word.
- **Japanese and Russian:** the line about a completed mission said you had handed the items back. It now says they
  came back to you.
- All new texts of this version are in all 14 languages.

### 🔧 Under the hood

- **A sign is the poster board's second kind:** the same cell index, the same lists and the same table, with new
  columns for kind, text, direction and — for the holo sign — colour. Older saves get the columns when they are
  opened. The server screens every text before it stores it.
- **A holo sign's glow is drawn, not lit:** no light source, and nothing in the block light.
- **A vehicle design is a short text of block names**, saved with the player and copied onto the player's vehicles.
  The server reads the box, checks every block and takes them all — or refuses the whole build. Names instead of
  numbers: a design survives the next new block without a conversion.
- **The box never takes natural ground or blocks of a generated building**, and none in an area protected from you —
  so it cannot be used to mine without a tool.
- **The cut-off rows** came from the shared scroll list (`UiKit.AddScrollViewport`). A test now checks every screen
  that uses it.
- **The second sought good** uses the same flag on the wire as the first, and the "Buys" line is worked out from data
  the game already has — nothing new is sent.
- New: two block textures and two item icons (sign, holo sign). The Vehicle Workshop reuses the machine tiles.

Have fun building — and put up a sign for us!

## [2026.12.4] — 2026-12-05

**Credits — and new buildings in the cities.** The game has a currency now: **credits**. Every vendor, every trade
machine and your ship's trade console **sell** for credits and **buy** what you bring — at prices that move with the
day and with what was traded there. Swapping goods for goods at a vendor is gone. And the cities of new worlds get a
**town hall with a mayor**, a **clock tower** whose clock really runs, a **pharmacy**, a **tuning garage** that fits
modules to your ship, and — out in the open — the **Blocks Restaurant**, a house shaped like a bag of fries.

ℹ️ **Compatibility:** credits change how game and server talk — the **network protocol rises from 13 to 14**. An older
game cannot join a 2026.12.4 server and the other way round, so **everybody updates together** (whoever runs a server
of their own updates it with the game). Two new blocks shift the block list — the **save version rises from 24 to
25**: a world is converted the first time you open it (the game makes a backup first), and the previous version of the
game can no longer open it afterwards. The **terrain generation rises from 51 to 52**: the new buildings and the Blocks
Restaurant are in **worlds you create from now on**, while a world you already have keeps its cities exactly as they
are. **Credits come to every world, old and new** — every character you already have gets 100 credits once.

### 💳 Credits (#4227–#4243)

- **One currency.** Credits (short **Cr**) are a number that belongs to you. They are not an item: they take no slot,
  you cannot drop them, you **never lose them when you die**, and bandits never ask for them.
- **Every character starts with 100 Cr** — a new one, and once every character from before this update.
- **There is nothing to buy with real money.** Credits are earned and spent inside the game only.
- You see your credits at the top of the Tab menu and in the inventory's overview. *Settings → Display & HUD → Show
  credits* puts a small tile on the HUD (off by default). Every change shows for a moment above the hotbar
  (*"+35 Cr"*), and a purchase or a sale rings like a coin.

### 🛒 Buying and selling (#4230–#4235)

- **The trade screen is new.** Press **E** at a vendor and pick **Trade**: one side sells, the other buys. The top
  shows your credits and the **vendor's purse**.
- **Buying:** every row is a pack of one good with its price. Choose how many — the sum shows before you buy.
- **Selling:** the screen lists what you carry that this vendor buys, and the price for the next piece. Sell 1, 10 or
  all of it.
- **Every vendor has a trade** and pays best for its own goods — **70 %** of what they are worth: miners buy ores and
  metals, researchers and the sage buy data and rare finds, settlers and the shopkeeper farm goods, the arms dealer
  weapons and armour, the doctor and the pharmacist medical goods, and so on. The general trader and the travelling
  merchant buy almost everything, but at **50 %**.
- **Nobody buys** stone, sand, dirt or basalt — digging alone does not make you rich.
- **The machines work with credits too:** the vending machine, the order kiosk and the poster machine sell, and the
  **return machine pays credits** for junk.
- **Your ship's trade console** sells a little iron, titanium and lead ore and buys ores for half their value, so you
  can always turn ore into credits.
- The **flower discount** (wreath and bracelets) lowers what you pay, as before.
- In **Creative** buying costs nothing, and selling is switched off.

### 📈 What things are worth, and why prices move (#4228, #4229, #4231)

- **Iron ore is worth 10 Cr** — that is the yardstick. Everything you find has a set value.
- **What you craft is worth more than what went into it**, and the deeper its blueprint sits in the tech tree, the
  bigger the step: 15 % more for simple things, up to 2.6 times for the most advanced ones. Building things to sell
  pays off — the higher the tech, the more.
- **Every place has its own prices**, and they drift slowly over the in-game days, up to 15 % up or down.
- **Sell a lot of one good and every further piece earns a little less.** Buy a lot and it gets dearer as the stock
  runs low. Over the following in-game days stock and prices drift back to normal.
- **A vendor's money is limited.** Its purse is the most it can pay you: a hut in the wild 150 Cr, a village 400, a
  city 1000, a trade station 2500. An empty purse buys nothing; it fills up again over the next days.
- **Every place seeks one good a day** and pays its **full value** for it. Carrying goods from where they are cheap to
  where they are sought is a small trade route — and that is fine.
- **One market for everyone.** A place's stock and purse are shared by all players of the world. Only your ship's
  console is yours alone.

### 📘 Blueprints for credits (#4236)

- Now and then a vendor has **one blueprint** for sale — the **sage** every third day, a **visiting trader ship** on
  some visits.
- Buying it takes the place of the research **materials** only. You still need enough **knowledge** and the blueprints
  before it. Knowledge itself can never be bought.

### 🤝 Credits between players and in missions (#4237, #4238)

- **Trading with another player** can include credits: a row under your items sets how many you give.
- **Board jobs and bounties pay credits** on top of their item reward.
- **A mission you post** can carry credits as a reward beside your items — at most 200 Cr per mission and per in-game
  day. Once **somebody else** has completed it, you get one and a half times your stake back.

### 🏛️ New buildings in the cities (#4207–#4215, #4220)

Four buildings from sketches — three of them drawn by children. Each one stands in about six new cities out of ten,
and in Earth's big cities too.

- **Town hall:** a two-storey house on the plaza with two crossed flags in the city's colours. Inside sits the
  **mayor**. Press **E** to tell the mayor what you like, what bothers you and what is missing — it opens the feedback
  form, and your message goes straight to the people who make the game.
- **Clock tower:** a tower with a dial on each of its four faces. **The clock runs**: it shows the planet's time of
  day, and a ring round the dial has the colour of the season.
- **Pharmacy:** a shop with a green cross over the door. The **pharmacist** sells what a doctor sells — medpacks,
  field medkits, detoxifiers, beds and stretchers.
- **Tuning garage:** a hall with a wide gate and coloured roof lights, only in a city with a spaceport. At its
  **tuning console** the **mechanic** fits a module to your parked ship — **without blueprint and without a
  workshop**. Each garage offers four modules. It costs credits: one and a half times what the materials of building
  it yourself are worth.

### 🍟 The Blocks Restaurant (#4216–#4219)

- A new landmark in new worlds: a house in teal and white stripes with **golden fries** sticking out of the top.
- A keeper and three **order kiosks** sell **Fries** (a new food), a burger and two juices.
- **Blocks King** sells iced tea and berry juice now, in every world.
- The two restaurants do not like each other's food — and their keepers say so.

### 🔧 Under the hood

- **The wallet** is one number on the player, saved with the player and sent only to its owner. Every change goes
  through one grant and one spend function on the server; nothing a game sends ever carries a price.
- **Values** live in `data/market.json`: hand-set for what is found, grown or looted, worked out from the recipes for
  everything crafted (the cheapest recipe counts). A good without a value is not traded at all. A new vendor is one
  entry in that file.
- **No market simulation runs.** A place's stock and purse are worked out when somebody looks, from the last stored
  level and the time passed; only what differs from normal is stored.
- **The hundred barter trades are gone** — no recipe with the station "market" is left, and the content check refuses
  one.
- **No loop prints money:** a vendor never pays more than 70 % of what it charges while the discount is at most 25 %,
  buying and selling back cross the same price steps, and every payout comes out of a purse that refills slowly. Tests
  hold each of these.
- **Mayor, pharmacist and mechanic** are posts of their building, not professions: one person each, the same after
  every restart, with a bed in the house.
- **The clock** is drawn by the game from one point the server sends; the hands follow the HUD's time.
- **Two older bugs fixed on the way:** land animals standing on the sea bed (#4224), and a person's pet waiting on a
  roof (#4225).
- New: one HUD icon and one sound for credits, two machine fronts, the fries icon and three door signs. All new texts
  are in all 14 languages.

Have fun trading — and say hello to the mayor!

## [2026.12.3] — 2026-12-04

**Cities worth flying to, a bow of light, and something to drink.** In new worlds the settlements are bigger, and every
city has a **spaceport** with six landing fields and a **supermarket** with a shopkeeper and up to five machines — a
vending machine, a return machine, a poster machine, an arcade machine and a parcel station with a locker of your own.
The **Energy Bow** is the first weapon you draw: hold to draw, let go, and an arrow of light flies. And the bar that
milk fills is called **Food** now — with **six drinks** to make, and the warm ones keep you warm.

ℹ️ **Compatibility:** the five machines are new blocks and shift the block list — the **save version rises from 23 to
24**: a world is converted the first time you open it (the game makes a backup first), and the previous version of the
game can no longer open it afterwards. The **terrain generation rises from 50 to 51**: bigger settlements, spaceports
and supermarkets are in **worlds you create from now on**, while a world you already have keeps its settlements exactly
as they are. The Energy Bow, the drinks and the parcel station you can buy come to **every world, old and new**. The
**network protocol stays at version 13**, but because the list of blocks changed, game and server must both be on
2026.12.3: an older game is asked to update when it joins.

### 🏙️ Bigger settlements (#4189)

- In a new world a hamlet has about **5 buildings**, a village about **10**, a town about **18** and a city about **36**
  — whole streets of houses. A city used to have about sixteen buildings, and only three of them were houses.
- The number of people who live in a place stays as it was.
- About one new settlement in twenty is still built the old way; such a city has no spaceport and no supermarket.

### 🚀 The spaceport (#4190–#4192)

- **Every new city has one**, in a corner of the city: a paved apron with **six landing fields** — 17 × 17 blocks each,
  like every pad — with lanterns round the rim and green lights at the gate. A lane joins it to the streets.
- **Walk into the city once.** A message tells you that you found the spaceport. From then on the land chooser lists it
  as **"Spaceport of …"** with *Landing field 1* to *6*, and you can land on any free one. Each player finds a
  spaceport for themselves.
- A field is open to everyone who knows the port. Your landed ship holds its field like any pad, and a taken field
  shows who stands there.
- **Nobody builds on a field** and nobody digs its floor away, so a field can never be built shut.
- The planet's **trader ship** likes a spaceport: when you are near one, it lands on a free field there.

### 🛒 The supermarket and its machines (#4193–#4198)

Every new city has one supermarket: a hall with a glass front, a shopping-cart sign beside the door, shelves and a
**Shopkeeper** at the till — and three, four or five machines along the back wall. Aim at a machine and press **E**.

- **Vending machine:** sells what the shopkeeper sells, **also at night** when the shopkeeper sleeps.
- **Return machine:** takes junk back — scrap piles, scrap metal, rusted panels, broken machines and bones — and gives
  you iron ore, copper ore or carbon for it.
- **Poster machine:** blank **Posters** for plant fibre and berries, or for a piece of ore.
- **Arcade machine:** holds one minigame and lets you play it **without owning its data cube**. The prompt names the
  game, different machines hold different games, and your stars count as always.
- **Parcel station:** opens **your own locker** with **12 slots**. Put something in at one parcel station and take it
  out at any other — in another city, or at home: the shopkeeper and the vending machine trade a parcel station for
  4 **Iron Plate** and 1 **Circuit Board**, and you can place it wherever you like. Nobody else sees your locker. It
  does not open aboard a ship.
- There is still **no money** in the game: every machine trades goods for goods.

### 🏹 The Energy Bow (#4181–#4185)

- **A new weapon:** a bow with a violet **string of pure energy** that shoots **arrows of light**. Its blueprint comes
  after the **Laser Pistol**'s (110 knowledge), and you make it at the workshop from 4 carbon composite, 3 cables,
  2 energy cells and 2 crystals.
- **The first weapon you draw:** hold the fire control to draw the bow, let go to shoot. Nothing happens on the press
  itself.
- **The longer you draw, the harder and farther the arrow flies.** A full draw takes just under a second: **60 damage
  over 36 blocks** — as hard as the Guardian laser's shot, and farther than any other weapon. A quick tap is a weak
  arrow: 18 damage over about 11 blocks.
- You can **hold a full draw** as long as you like and wait for the right moment. Switching to another item, opening a
  menu or sitting down lets the string go slack without a shot.
- Every arrow uses 1 suit energy, however long you draw. The bow sets nothing alight.
- Three new sounds — the draw, the full draw and the shot — and a hint that explains the bow the first time you hold
  it. Other players see your arrows, and your robot can carry the bow (it does not draw: 36 damage a shot).

### 🥤 "Food" and six drinks (#4186–#4188)

- **The bar is called Food now.** "Hunger" was the wrong name for a bar that is full when you are fed — and that milk
  fills. The world option beside "Oxygen use" is called **Food use**. Only the name changed.
- **Six drinks**, none needs a blueprint:
  - **Berry Juice** — by hand: 2 Berries + 1 Water → 2.
  - **Fruit Juice** — by hand: 1 fruit of any kind + 1 Water → 2 (never a toxic fruit).
  - **Milkshake** — at the workbench: 1 Milk + 2 Berries → 2, or from the Blocks King.
  - **Leaf Tea** — at the campfire: 2 leaves of any kind + 1 Water → 2.
  - **Hot Cocoa** — from the shopkeeper at a market: 2 copper ore for 2 cups.
  - **Iced Tea** — by hand: 1 Leaf Tea + 1 Ice.
- You drink the way you eat, with a **drinking sound** of its own. Every drink fills the Food bar and goes into your
  suit's ration dispenser.
- **Warm drinks warm you, iced tea cools you:** Leaf Tea gives a *Cold Ward* for 2 minutes, Hot Cocoa a slightly
  stronger one for 3 minutes, Iced Tea a *Heat Ward* for 2 minutes. These wards are weak ones — about 15–19 % less
  strain on your suit, where a preparation from the bio lab reaches 40 %.
- With a drink in your pockets, VEGA's tip for an empty stomach says "press … to drink".

### 🔧 Under the hood

- **Settlement kits of generation 51** (`<tier>_grown_3` / `<tier>_grid_3`): boxes of 48 / 72 / 96 / 128 blocks, the
  houses' draw weight raised. Settlements that already stand replay their pinned plans.
- **The spaceport in the plan:** an apron of 59 × 40 blocks, seated in a corner of the city's box right after the road
  skeleton, with an apron road along its two inner sides so that no street is cut off, and a lane to the gate. Over 300
  seeds per kit every city got its spaceport and its supermarket.
- **Landing fields** are public pads addressed by their cell, stored once per save; which spaceports a player knows is
  kept with that player. One appended field on the wire, no new message.
- **Trade machines** are blocks with a `tradeTheme`: a player within reach trades that theme's market recipes without a
  vendor. A vendor in reach who sells the trade comes first, so a trade at the till still counts with the shopkeeper.
- **The arcade machine's game** is a pure rule over where the machine stands — nothing is stored. It draws from the 21
  games a data cube can hold; the Start Sequence stays the reward of its incident.
- **The parcel locker** is saved with the player and rides the crate screen's messages, so it needed no new message.
- **Draw weapons:** the game claims how long the bow was drawn, and the server grants no more than the time since that
  player's last arrow — then the ordinary shot path runs with the draw's damage and reach (#4203).
- **Drinks** are data plus a few item fields: a `drink` flag for the sound and VEGA's wording, and an effect a food or a
  drink can start through the bio lab's own system (#4202).
- **Tests:** the browser gateway's real-socket tests run on every pull request again. They had been failing now and
  then on a busy test machine with nothing wrong in the game, because they waited in the test runner's queue
  (#4177–#4180).
- Five machine fronts, one door sign, seven item icons and four sounds are new. All new texts are in all 14 languages.

Have fun exploring the new cities!

## [2026.12.2] — 2026-12-03

**Your photos on the wall, small surprises on the way, and small life that fits its world.** Photos you take in the game
now hang on your walls as **Posters** — an idea from Ben of our school club — and the designs you paint onto blocks have
four times as many pixels, at **64×64**. Now and then something small happens on your way: fourteen little
**incidents**, an idea from Marie of our school club, and with them a new friendly people, the **Tumblis**. The small
life of a world finally fits the world it lives on, with **27 new kinds** from the ladybug to the jellyfish, and the sea
is alive when you dive into it. And five things you reported are fixed.

ℹ️ **Compatibility:** your worlds stay exactly as they are — nothing is converted. The **network protocol rises from
version 12 to 13**, because block designs grew to 64×64: a game on 2026.12.1 can **no longer join** a server on
2026.12.2, and the other way round. The desktop version updates itself when it starts and the browser is always up to
date; if you run your own server, update it together with your game. The **save version stays at 23** and the **terrain
generation at 50**, and the list of blocks is the same. A world gets one new table for its posters the first time
2026.12.2 opens it. Posters, incidents and the new small life come to **every world, old and new**.

### 🖼️ Photo posters (#4138, #4140–#4145)

- **Hang your photos:** craft blank **Posters** by hand (3 **Plant Fibre** + 1 **Berries** → 2), hold one, aim at a wall
  and press Place. A picker shows the photos you took in this world with the **Camera**, six sizes — 1 × 1, 2 × 1, 1 × 2,
  2 × 2, 3 × 2 and 2 × 3 block faces — and a preview. **Hang up** puts the picture on the wall; Interact takes it down
  again and gives you the blank poster back.
- **Where:** on flat, solid walls of whole blocks — not on doors, floors or ceilings — out in the world, in your base and
  inside **your own ship**, where the posters travel with you. Up to 64 hang in one world and 16 in one ship.
- **A poster is not a block:** it lies flat on the wall and takes up no space. When its wall is mined, or someone builds
  right in front of it, it comes off and drops as an item. Snow that settles in front only covers it.
- **Who may hang them:** the new world rule **Posters** — Auto, Off, Admins or Everyone. Auto means everyone, except on
  the official hosted worlds, where strangers meet: there it means off. `/reportposter` flags the poster next to you,
  and admins take posters down with `/posterwipe`.
- A poster looks the same on every graphics tier and in the browser, and there are two new sounds for hanging one up and
  peeling it off.

### 🎨 Block designs at 64×64 (#4139)

- The **Paint Tool** opens a **64×64** pixel editor now, as fine as the game's own block textures. It was 32×32.
- The designs you already saved stay valid and look as before. Opened in the editor, each old pixel is a 2×2 square, so
  you can add finer detail.

### 🦋 Small life that fits its world (#4146–#4151)

The little animals that are only there to look at — butterflies, beetles, fish — come to every world, old and new.

- **Diving shows life (#4146):** the sea used to be at its emptiest when you dived into it — the water over your head
  counted as a cave roof, so no fish appeared. Now the water has a life of its own, the schools no longer all appear on
  one side of you, and a cave lake is alive too.
- **Every world its own small life (#4147):** 47 of the 58 kinds of world shared one list, so butterflies flew over
  glaciers, over Mars and over gas giants. Now a meadow world has butterflies, ladybugs and grasshoppers, a desert has
  scarabs, geckos and — at night — scorpions, a cold world snow fleas and frostwings, a fungal world walking mushrooms,
  an ember world glowing snails and cinder flies. A world without plants and animals, like Mars or Venus, has none. Rain
  brings out worms, snails and frogs, and frost sends the butterflies away.
- **15 new kinds on land and in the air (#4148):** Ladybug, Grasshopper, Gnat, Fluff Seed, Scarab, Sand Scorpion, Gecko,
  Small Frog, Sporeling, Snow Flea, Frostwing, Cinder Fly, Ember Snail, Shard Hopper and Glimmer Worm. Dragonflies, gnats
  and frogs keep to the water's edge.
- **12 new kinds in the water (#4149):** Jellyfish, Glow Jelly, Seahorse, Reef Fish, Krill, Shrimp, Small Eel, Lantern
  Fish, Pufferfish, Small Ray, Crab and Starfish. Schools swim in the open water and scatter when you swim into them,
  while crabs, shrimps and starfish walk the bed. A sea holds more than a pond, and in the dark — deep down, under the
  ice, in a cave lake — glowing jellies drift at any hour.
- Your **scanner** names all 27. Every graphics tier and the browser show the same kinds, and a world you already have
  keeps the small life and the colours it had.

### 🎲 Small surprises on the way: incidents (#4152–#4169)

Now and then something small happens: a short task that comes at random. You may follow it or leave it — nothing can be
lost, nothing hurts you, and there is never a time limit.

- **Fourteen incidents:**
  - *In flight:* a **drive failure** you put right with the new **Start Sequence**, the **lost cargo** of a trader ship,
    a **trader with a breakdown** who needs one energy cell, and a **stowaway** — a young animal in your cargo hold.
  - *On a planet:* the **Tumblis' crash landing**, a very old **survey probe** to repair, a **message in a bottle** with
    a treasure map, an **unknown signal** to tune in, and a **lost young animal** to bring back to its herd.
  - *Near a village:* a **kite in a tree** and a **night of shooting stars**.
  - *Elsewhere:* **VEGA has the hiccups**, a **glitch in your base core**, and a traveller's **lost suitcase** aboard a
    station.
- **The Tumblis:** a new friendly travelling people — small, with a big head, big eyes, mint-green skin and patchwork
  clothes. They cannot land, they tumble, and they are cheerful about it. Bring them the two or three materials their
  pod needs, and they leave you a present before it lifts off.
- **Start Sequence:** the 22nd minigame. Six switches light up in an order; press them in the same order, three rounds.
  A wrong press only shows the order again, and after two failed tries VEGA offers to do it for you.
- **When they come:** about one every 30–45 minutes of play, never in the first minutes and never in Creative mode — and
  never while you are busy: not in a fight, not with low health or oxygen, not during a cutscene, a launch, a landing or
  a jump, not during the basic training, not right after you made progress in a story and not inside a wreck.
- **How you notice:** VEGA tells you, sometimes with two buttons to answer, and a star marker shows the place on the map
  and the compass. Everybody at the same place sees the same incident and may help, and each player is rewarded once: a
  few knowledge points, sometimes a few materials.
- **World rule Incidents:** Normal (the default, also for the worlds you already have), Rare (about one every 60–90
  minutes) or Off. Admins can try one on purpose with `/incident`.

### 📬 From your reports (#4132–#4136)

- **Train rides (#4132):** the thing in your hand no longer bobs frantically while a train carries you. It still bobs
  when you walk down the wagon.
- **VEGA's continue key (#4133):** **N** now also works while the Tab menu (the inventory and its other tabs) or the bio
  lab is open — VEGA's line rises above that screen, so you can read on without closing it.
- **Machete and Vibro-Knife (#4134):** in first person your fist swallowed the handle and the guard, so both looked as if
  they had no handle. Now the handle runs on in front of the fist and the guard stands clear of it.
- **Wrecks have hardly any gravity (#4135):** with its systems dead, only a faint pull (0.2 g) is left aboard a derelict
  station or a wreck. You still walk the decks, but a jump carries you several blocks up. The Long Quiet, whose life
  support still runs, keeps its normal gravity.
- `/bump` now also lists the trader ships around you and what each of them is doing (#4136).

### 🔧 Under the hood

- **Posters** are entities of their own on the side faces of existing blocks — no block, no cell, no new shader. The
  client turns a photo into 64 pixels per block face with a palette of 32 colours; on the wire and in the save it is
  text of an exact length, so the server needs no image library. Five new messages (ids 365–369), the new table
  `poster` in SQLite, PostgreSQL and the browser save (#4171).
- **Protocol 13:** a 64×64 design is 4096 symbols, and the list of designs a joining player receives is split into
  several messages. Without the bump an older server would silently drop a 64×64 design and an older game would show
  such a block unpainted.
- **Incidents** are run by one director on the server: one open incident per place (a planet, a flight, a station, the
  inside of a ship), shared by everyone there, not saved and not in the Missions tab. No new block — what an incident
  puts on a planet is built from existing blocks — and one additive message (`IncidentState`, id 370). Six new sounds
  (#4174).
- **Data cubes** now draw from the first 21 minigames only, so adding a game no longer changes which game an existing
  cube holds. The Start Sequence therefore never comes from a cube: VEGA saves it to your **DataQubes** the first time
  you restart your drive.
- A timing test of the air simulation judges the typical step now, not the worst one — it went red once on a busy test
  machine with nothing wrong in the game (#4173).
- **Small life:** the rules moved out of the Unity assembly into `Client.Core` with 77 headless tests. It is client-only
  as before — nothing is simulated on the server, saved or synced. The new kinds are bodies of boxes and plates: no new
  textures, no new sounds (#4170).
- The Paint Tool's tooltip no longer claims that mining a painted block loses the paint — the block keeps its picture.
- All new texts are in all 14 languages.

Thank you to the children of our school club for their ideas, and to everyone who sends us reports!

## [2026.12.1] — 2026-12-01

**Five animals from the school club, and food you make yourself.** Two drawing sheets from our school club became five
new animals: Jafar's **Fünfbeinpferd**, a peaceful horse with five legs, and Ben's **Glitzerpferd**, **Hai-Schwein**,
**Kuh-Alien** and **Verrücktes Huhn**. They live on worlds you create from now on, each on a kind of world it likes and
in that world's own colours, and their names stay as the children wrote them, in every language. And you can now bake
**Bread** at the **Campfire** and press **Nutrient Paste** at the **Workbench**.

ℹ️ **Compatibility:** your worlds stay exactly as they are — nothing is converted. The **terrain generation rises from 49
to 50**: the five animals come with **worlds you create from now on**, and a world made before keeps exactly its animals,
pets and pens. Bread and Nutrient Paste come to **every world, old and new**. The **save version stays at 23** and the
**network protocol at version 12**, and the list of blocks is the same, so a game on 2026.11.37 can still join a server
on 2026.12.1 — but only 2026.12.1 knows the new animals and foods, so update to see them as they are.

### 🐴 The school club animals (#4122–#4128)

- **Where they live:** each animal turns up on roughly every second world of the kind it likes (the Glitzerpferd on far
  fewer), but never on Earth or on the **Flower Planet**, whose animals are chosen by hand. Every world dresses them in its
  own colours, and the **scanner** names what is special about each of them.
- **Fünfbeinpferd (#4123):** a peaceful horse with a mane, a long tail and **five legs** — the fifth in the middle under
  its belly, and it keeps in step at every pace. It grazes in herds on green, Earth-like worlds and neighs and snorts.
- **Glitzerpferd (#4124):** a rare horse that **glows**, with golden sparks twinkling around it (12 sparks on the desktop
  at High, 4 at Potato and in the browser — never an extra light). It lives alone or in pairs on green and flowery worlds.
  Come close **calmly** — don't mine for a while — and it leaves you a **Crystal**, each Glitzerpferd at most once every
  five minutes.
- **Hai-Schwein (#4125):** a pig with a pig's snout and **two shark fins** on its back. It lives at the shore and swims in
  the shallows, its fins cutting the water. It **guards its spot**: come closer than about four blocks and it **bites**
  (6 health a bite); walk away and it soon lets you go. With **Alien enemies (planets)** switched off it never bites.
- **Kuh-Alien (#4126):** a spotted cow with horns and **antennae with a little ball on each tip**. It grazes in herds, and
  a village **pen** of them gives **Milk**.
- **Verrücktes Huhn (#4127):** a colourful chicken that is **completely crazy**: it runs zigzags and little circles,
  sprints off for no reason, hops with flapping wings and crows at odd moments. Harmless — and a village **pen** of them
  gives **Eggs**.
- **Their voices:** ten new recorded calls — the horses neigh and snort, the Hai-Schwein grunts and squeals, and the
  Glitzerpferd chimes softly when its sparks twinkle.

### 🍞 Bread and Nutrient Paste (#4121)

- **Bread:** bake it at the **Campfire**, no blueprint needed: 3 **Grain** + 1 **Water** → 2 loaves. A loaf fills 40 of
  your hunger bar and heals 5 — the three grains eaten raw would fill only 30. The grocer at a market sells bread too.
- **Nutrient Paste:** press it at the **Workbench**, or aboard your ship at the **Workshop** module, so you can make travel
  food before a trip: 2 **Berries** + 1 **Water** → 2 tubes, each filling 30.
- Both go into your suit's **ration dispenser**, which feeds you automatically before you starve. The **Hearty Stew** stays
  the best meal.

### 🔧 Under the hood

- **Browser memory watcher (#4119):** the browser build's heap watcher had gone silent since the move to Unity 6.6 — it
  read a heap view the engine no longer exports, so no `[BBS-Heap]` line reached the console and the out-of-memory panel
  showed no peak. It now measures whichever heap view is there and warns once if none is (#4120).
- Generation 50 changes only which animals a new world hosts — no terrain chunk changes. The new creature traits
  (`SnoutStyle`, `DorsalFins`, `Antennae`, `Sparkles`) travel as additive fields, so there is no protocol bump; new body
  plan `Horse`, new gait `Crazy`. The new texts are in all 14 languages (#4129).

Thank you to the children of our school club for their drawings, and to everyone who sends us ideas and reports!

## [2026.11.37] — 2026-11-30

**Tools that sit right in the hand.** The **pickaxe** is now gripped at the end of its handle and shown from the side,
with its head across the handle; the **Plasma Sword** and the **Guardian Sword** stand upright in the fist instead of
pointing ahead like a spear. And the **Achievements** tab in the Logbook finally has its filters: **All**, **To do**,
**Done** and the eight categories, each with its tally, and a click on an achievement shows what it asks for and what
it pays.

ℹ️ **Compatibility:** your worlds stay exactly as they are — nothing is converted. The **save version stays at 23**, the
**terrain generation at 49** and the **network protocol at version 12**, and the list of blocks is the same, so a game
on 2026.11.36 can still join a server on 2026.11.37. Everything in this release comes to **every world, old and new**.

### ⛏️ Held items (#4112, #4113)

- **The pickaxe by its handle (#4112):** the first-person fist closed round the pickaxe's head, about 30 cm up from the
  handle's end, because the head's lower point was taken for a pistol grip. A pistol grip now has to hang close to the
  palm, so the fist sits on the end of the handle. The pickaxe is also turned to show its side: the head sits across the
  handle at a right angle, and the chop sweeps down and to the left. Guns, drills and gadgets keep their grips exactly
  as before; third person is unchanged (the figure already held the handle).
- **Swords stand upright (#4113):** the **Plasma Sword** and the **Guardian Sword** get a stance of their own. In first
  person the blade rises at 60° into the upper middle of the view, and the slash arcs from the upper right through the
  lower middle to the upper left; the hand stays in the drill's pose, only the sword stands up in the fist. In third
  person the sword stands at 75°, and escort guards carry the Guardian Sword the same way. Machete, vibro knife, club
  and spear stay as they were.

### 🏆 Achievements with filters (#4114)

- The **Logbook → Achievements** tab showed only "All" on the left, the list ignored the selection, and the detail pane
  asked you to pick an entry although nothing could be picked.
- **Left bar:** **All** (the progress block and every achievement), **To do**, **Done**, then a **Categories** heading
  with the eight categories in their usual order, each with its tally and a picture.
- **Detail pane:** a click on a row picks the achievement and shows its name, category, description, your progress and
  the **reward** with item pictures (three achievements pay no reward and show none).

### 🔧 Under the hood

- Which items stand upright is data: a new optional item field `heldStance` (`"upright"` on the two swords). It is
  purely cosmetic and the server never reads it. The new texts are in all 14 languages (#4115).

Thank you to everyone who sends us ideas and reports!

## [2026.11.36] — 2026-11-29

**A bang and a firework.** The **Blast Cube** is a cheap block you make by hand from starter materials: place it, press
**E**, and after three seconds of beeping it blasts a **crater 9 blocks across** — about every third block lands in one
pile, and other Blast Cubes in the crater go off with it. The **Signal Pistol** fires a rocket high into the sky, where it
bursts into a **big firework in random colours** that everyone nearby sees alike; your friends get a mark on their
compass, villagers stop to look up, and at **New Year** the villages light their own fireworks at night. Neither of the
two ever hurts anyone.

ℹ️ **Compatibility:** the Blast Cube is a new block and shifts the block list — the **save version rises from 22 to
23**: a world is converted the first time you open it (the game makes a backup first), and the previous version of the
game can no longer open it afterwards. Both new things come to **every world, old and new**. The **terrain generation
stays at 49** and the **network protocol at version 12**, but because the list of blocks changed, game and server must
both be on 2026.11.36: an older game is asked to update when it joins.

### 💥 The Blast Cube (#4096–#4101)

- **Made by hand**, no station and no blueprint: **1 sulfur ore + 1 carbon + 2 plant fibre → 2 Blast Cubes**. All three
  come with the starter drill.
- **Arming:** place it like a block, look at it and press **E** (the HUD shows "E: Arm"). Its red detonator lamp blinks
  and beeps for **three seconds**, faster towards the end — then it goes off and is used up. Fire, torches and lava
  never set it off. **Mine it while it beeps** and it is defused: you get it back.
- **The crater:** a sphere of **radius 4** — 9 blocks across, larger than the terrain blaster's — with a detonation of its
  own: a fireball, shock rings, flying rubble in the colours of the blasted ground, smoke and a scorched crater mark.
  **About every third block** drops its normal yield, all in **one pile**. **Hard blocks stay standing** (anything that
  needs a tool of tier 2 or more, such as titanium ore, diamond ore or obsidian), and so do water and lava.
- **Chain reaction:** another Blast Cube in the crater goes off by itself half a second later — at most eight per second
  in one world, so a long row rumbles off one after another. The terrain blaster sets a Blast Cube off too.
- **It never hurts anyone.** Players are never damaged or pushed. Hostile animals, planet machines and bandits within 6
  blocks are shoved away and dazed for about two seconds; companions, pets, peaceful animals and residents are left
  alone.
- **Where it works:** like the terrain blaster — ships, settlements, stations, protected structures, someone else's base,
  a busy landing pad and a locked crate are never touched, and a cube standing on such ground can't be armed. Not in
  space, on a station, inside a ship or as a guest aboard a friend's ship.

### 🎆 The Signal Pistol (#4104–#4108)

- **Made at the workbench**, no blueprint: **2 iron plates + 1 cable + 2 sulfur ore**.
- **Fire it with a right-click.** A signal rocket whistles up and bursts **36–46 blocks** high. It needs no ammunition:
  each shot costs **5 suit energy**, then the pistol reloads for **10 seconds**. The rocket always climbs steeply, even
  when you aim at the ground; under a roof or in a cave it pops harmlessly at the ceiling. It does not fire aboard a
  ship, on a station, in space or with your head under water.
- **Every burst is different:** a sphere, a chrysanthemum with light trails, a tilted ring, a golden willow that drifts
  down, a crackling glitter burst or a two-colour shell, in **1–3 bright random colours**. The land below lights up in
  its colour, and by day coloured smoke stays behind. **Everyone within about 320 blocks sees the same firework**, and
  the bang arrives later the farther away you stand.
- **A signal for friends:** your **allies and crew** on the same planet get a blinking **ping on their compass and map**
  at your spot for 30 seconds, and VEGA tells them who fired — however far away they are. Other players nearby only see
  the firework.
- **Villagers look up:** residents near a burst stop for a few seconds and look up at it, a hand shading their eyes.
- **New Year fireworks:** while the **New Year** festival is on (31 December and 1 January), the **villages launch their
  own fireworks at night** wherever a player is near.
- It never hurts anyone and changes no block. The firework follows the quality preset (about 170 stars with light trails
  on High, about 60 on Potato, no light trails in the browser); *Reduce flashes* dims the flash and the light, and
  *Reduced effects* halves the stars.

### 🔧 Under the hood

- The Blast Cube's numbers are data on the block (`data/blocks.json` → `blast`: radius, fuse, chain delay, loot share,
  hardest tier, shove radius). Its server side is `GameServerBlastCubes.cs`, and the terrain blaster now shares its
  protection rules with it (#4102). The crater was doubled from radius 2 to 4 the same day (#4103).
- The firework's pattern comes from one number the server rolls (`ActionFx.Seed`, an additive field), which
  `FireworkShow` in Client.Core turns into the same stars on every screen. The NPC gesture `LookUp` and the festival
  effect `fireworks` are new and additive too (#4109).
- New assets: the Blast Cube's tile and beep, the Signal Pistol's icon and three firework sounds. The new texts are in all
  14 languages.

Thank you to everyone who sends us ideas and reports!

## [2026.11.35] — 2026-11-29

**Clear readings and a dark deep sea.** The **Weather Scanner** and the **Terrain Scanner** no longer squeeze their
results into one line that ran off the screen: each shows a **card in the right column** that stays while the scanner
is in your hand — the weather reading with times that **count down**, the terrain scan with **every kind of deposit in
its marker colour**. And when you sink into a **deep sea trench**, the water now covers the sky: **no more stars below
you**, only the dark murk of the deep.

ℹ️ **Compatibility:** your worlds stay exactly as they are — nothing is converted. The **save version stays at 22**, the
**terrain generation at 49** and the **network protocol at version 12**, and the list of blocks is the same, so a game
on 2026.11.34 can still join a server on 2026.11.35. Everything in this release comes to **every world, old and new**.

### 🌦️ The weather reading as a card (#4086)

- Using the **Weather Scanner** used to put the whole reading into one long message line — so long that it stuck out of
  its box on both sides. Now the reading is a **card in the right column**: what the weather is doing **now**, one line
  for each coming change, the nearest front and the season.
- **The times count down.** When a change is due, its line becomes "Now".
- The card stays while the Weather Scanner is in your hand and for 20 seconds after you put it away. It closes by
  itself once no announced change is left, and it is hidden in the space view.

### 📡 The terrain scan as a card (#4087)

- The **Terrain Scanner**'s finds used to be a message that the oil echo replaced three seconds later, and it named at
  most four kinds. Now a **Terrain scan** card shows how many deposits are in range and **one row per kind** (up to six,
  then "+N more kinds"), each with a **dot in the colour of its marker** in the world.
- The **oil echo** is a line of its own on the card, and its distance follows you as you walk.
- Same rule as the weather card: it stays while the scanner is in your hand and 20 seconds after.

### 🌊 A dark deep sea (#4089)

- **No starry sky in a deep sea trench.** Hanging over a deep trench, you could look down into the sky and the stars: the
  trench floor is far below what the game draws, and the empty space there showed the sky. Now the water covers the open
  sky — looking down or ahead you see the murk of the deep, looking up the sky shows only as far as the water lets it.
  The stars go out under water; moons, clouds, the ring band, auroras and shooting stars fade with them.
- **Stations and space keep their stars.** In the flight view, on a station (also where you dig "down" there), on
  airless bodies and on foot in space nothing changes. Above water nothing changes either.

### 🔧 Under the hood

- The words of both cards come from `Client.Core/ScannerCardText`; the cards stack in zone E like the hand scanner's
  card (`HudUi.ScannerCards.cs`). Four new texts in all 14 languages, three old message texts removed; the Russian and
  Ukrainian title of the weather reading was reworded (#4086, #4087).
- The underwater sky cover is one formula on both sides (`UnderwaterView.SkyCover` and `Atmosphere.shader`), coloured
  like the murk's edge (#4089).

## [2026.11.34] — 2026-11-28

**Your world gets its own seed.** A new world no longer takes its landscape from its name: in the **World options**
you can now type a **seed** — a number or any word — and get exactly that world. Leave the box empty and the world is a
surprise. **My worlds** shows every world's seed with a **Copy** button, so you can give a world to a friend or make it
again. Under water, a **dense kelp patch no longer shows flat squares of a second water surface**, and the **trader's
screen shows a picture of every item**.

ℹ️ **Compatibility:** your worlds stay exactly as they are — no world is converted, and an old world keeps the seed it
was made with. The **save version stays at 22**, the **terrain generation at 49** and the **network protocol at
version 12**, and the list of blocks is the same, so a game on 2026.11.33 can still join a server on 2026.11.34.
Everything in this release comes to **every world, old and new**.

### 🌱 A seed of your own (#4078, #4079, #4082)

- **The name is only the world's label now.** Every new world is random, so two worlds with the same name are two
  different worlds. Before, the name decided the landscape: the same name always gave the same world.
- **The Seed box.** In **World options…**, on the main page, the right column (*Generated World*) has a new **Seed** row
  under **Universe size**. It is optional:
  - empty → a random world (the default);
  - a **number** (`4711`, `-4711`) → exactly the world of that seed;
  - any **word** (`Lyxette`, `Mars base`) → the world that word makes. A word is case-sensitive (`Erde` and `erde` are
    two worlds).
- **Your old worlds can be made again.** Worlds created before this update got their seed from their name. Type an old
  world's name into the Seed box and you get that same world again.
- The same seed gives the same world as long as the world options are the same and the game builds the same landforms
  (the page *Hand-designed structures…* shows the terrain generation). The difficulty presets never clear a seed you
  typed.
- The dice button **Random** beside the name box is gone, and the name box has the whole row. An empty box is random
  now anyway.
- **The seed in My worlds.** A world's details show its **Seed** beside the mode and the play time, with a **Copy**
  button. A world you have not played since this update shows "—" until you have played it once.

### 📨 Reports name the world (#4080)

- A bug report (**F1**, F2 in the browser) and an automatic crash report from inside a world now carry the world's
  **name and seed**, so we can make the same world and look at the problem there. A server's crash report names the
  seed too. The F1 form's privacy note says so.
- The reports of the test-pilot tasks stay anonymous and carry neither.

### 🌊 Kelp patches (#4075)

- **No second water surface inside a kelp patch.** Deep inside a dense patch, some kelp stalks counted as dry, and the
  water around them drew flat, see-through squares that floated in the sea. Now the water runs down every stalk, and
  the squares are gone.
- Those dry stalks were also a hidden air pocket: with your head in one, you could breathe. Now your suit air drains
  there too, as everywhere else in a kelp forest.

### 🖼️ Pictures on the trade screen (#4076)

- On a **trader's** screen, every item is a line of its own with its **picture** in front. An item you have too little
  of reads red on its own line, with the amount you hold.
- The *You get* side no longer runs under the **Trade** button.
- The **Tab** menu shows the same pictures: in a recipe's details (also on the **Market** page) and in a blueprint's
  costs.

### 🔧 Under the hood

- New worlds always pass `--seed` now (`Client.Core/WorldSeedInput` turns the box into a seed: a number as it is, a word
  through `WorldGenerator.StableHash`, `0` and too-long numbers as text). `RandomWorldName` is gone (#4078).
- The server's fallback stays: seed `0` still means "derive it from the world name", so dedicated servers
  (`server.json`, `--seed`, `BBS_SEED`), the playtest worlds and the tools work as before (#4078).
- `--seed` is written and parsed in the invariant culture. Before, a negative seed would have been refused under a
  culture whose minus sign is U+2212, such as Swedish (#4078).
- The `world.meta.json` sidecar carries `Seed` (`WorldSaveSummary`), written by the SQLite and PostgreSQL repositories
  (#4079).
- `JoinAccepted.WorldName` is a new appended field: an older server sends no name, and an older client ignores it. The
  client's crash report reads `WorldReportInfo.Current`, the server's crash report writes `seed` beside `world`, and
  the report inbox shows a **World** row (#4080).
- `WetCell` has a stalk rule: a non-full cell is wet when the non-full cell straight above it is wet, at most 16 cells up
  (`MaxStalkCells`). `IsWet` uses it, so the server's oxygen and the client's water probe agree with the mesher, which
  keeps the answer per cell for one build (`ChunkMesher.WetProp`) (#4075).
- `VendorTradeUI` and the Tab menu's `IngredientRow` draw the item picture through `IconResolver` (#4076).

Thank you to everyone who sends us ideas and reports!

## [2026.11.33] — 2026-11-27

A release made of your reports. **The sky sits behind the landscape again**: a planet's ring, the moons and the
planets no longer stand in front of far mountains and clouds. **Air fish and sky rays fly over a hill** instead of
gliding along its slope, and **every flying animal now casts a soft shadow** on the ground below it. In the **Ship
Editor** and the **Station / Village Editor**, **Submit** now notices when a build is still one of the game's own ships
or buildings, block for block, and a copy no longer forgets which ship or building it started from. And the
**DataQubes** start card shows its whole text, without a grey box behind it.

ℹ️ **Compatibility:** nothing changes for your worlds — no world is converted. The **save version stays at 22**, the
**terrain generation at 49** and the **network protocol at version 12**, and the list of blocks is the same, so a game
on 2026.11.32 can still join a server on 2026.11.33. Everything in this release comes to **every world, old and new**.

### 🌙 The sky behind the landscape (#4059, #4060)

- On a planet with a ring, **the ring's arc no longer juts up out of the middle of the landscape**. Every mountain in
  front of it now covers it, as far as the far view reaches.
- **Moons and planets in the sky** had the same bug: a setting moon stood in front of the hills, with its lower half
  over the landscape, and in front of distant clouds. Now they go down behind the mountains. Among themselves they keep
  their order, so a moon still passes in front of its planet.
- The sun, the stars and the nebula were already right. The space view and the cockpit hologram are unchanged. It looks
  the same on every graphics preset and costs nothing.

### 🐟 Flying animals (#4061, #4062)

- **Air fish and sky rays climb before a hill** and fly over it. Before, they followed the slope, so from above an air
  fish gliding up a mountainside looked as if it were climbing it. When the ground falls away, they hold their height
  and sink slowly. They still never lift themselves over a wall you built, and never through a roof.
- **A shadow under flying animals.** Every flying animal up to size 4 casts a soft dark spot straight below it, fainter
  the higher it flies, by day and by night. Now you can see how high it is. A bird sitting on the ground by day gets
  none, like an animal walking.

### 🚀 Submitting ships and buildings (#4064, #4065, #4067)

- **Submit** in the Ship Editor and the Station / Village Editor now tells you when a build is still one of the game's
  own ships or buildings, block for block: "This is still the game's ship “…”, block for block. Build something of your
  own into it first – then we'd love to see it!" One painted, added or removed block is enough, and so is a sign text
  or a device setting of your own in a building. Changing only the values, the name, the tier or the cabin size does not
  count.
- **A copy remembers where it started.** When you load a ship or a building from the game and save it as your own, the
  copy now keeps its link to the original. The link stays after you load the copy again, and it is in the exported file
  too, so we can see what you changed.

### 🕹️ DataQubes (#4069, #4070, #4071)

- **The start card shows its whole text.** A game's description, the record line and the help now wrap inside the card
  and fit their box. In German, 15 of the 21 descriptions ran out of the card. The game names in the list, the titles
  and the reward line stay on one line.
- **No grey box behind the start card.** The game area appears only once a round runs. The Song Disc game at a Song
  Spindle uses the same screen and is fixed with it.
- **VEGA no longer shines through the Codex and DataQubes.** When she says something while one of those screens is open,
  her line now sits above it and is readable. Before, it showed through as a faint ghost.

### 🔧 Under the hood

- The sky bodies and the ring band squeeze their depth into a thin band just in front of the far plane (new
  `SkyDepth.hlsl`). The ring band and the bodies' ring discs moved from queue 3001 to 2500 (#4059, #4060).
- Sky gliders look ahead on the generator's natural surface, never at real blocks, so a player's wall stays a wall. No
  protocol or save change (#4061).
- `tools/pull_submissions.py` flags a submission that is identical to a shipped ship or template
  (`IDENTICAL TO SHIPPED <key>`), so submissions from older versions are caught too (#4065, #4067).
- The editor's Submit checks for the modes that cannot be sent moved into their own method; no behaviour change (#4067).

Thank you to Lyxette for the climbing fish, to the player who sent us the very first ship, and to everyone who sends us
ideas and reports!

## [2026.11.32] — 2026-11-27

A release for the cockpit and for the desktop. **The hologram over your cockpit desk now shows the star system you are
in** — every planet on its orbit, its moons beside it, all of it travelling slowly — and the desk under it is lower, so
the map floats at eye height instead of under the ceiling. On the desktop **the world appears much faster**: the game
now builds the landscape with as many of your computer's processor cores as it has. Two reports from the intercity
train are in too — **the wagons have their lower wall back behind the benches**, and **plain glass is a little
clearer**.

ℹ️ **Compatibility:** nothing changes for your worlds — no world is converted. The **save version stays at 22**, the
**terrain generation at 49** and the **network protocol at version 12**, and the list of blocks is the same, so a game
on 2026.11.31 can still join a server on 2026.11.32. Everything in this release comes to **every world, old and new**.

### 🛰️ The cockpit shows your star system (#4054, #4055)

- The **hologram over the cockpit desk is the real system** now: the star in its own colour, every planet on its orbit
  ring, its moons beside it, an asteroid belt as a band, stations and wrecks as small dots. The bigger, brighter dot is
  where you are.
- **The planets travel** along their rings, each at its own pace and in its own direction, and the moons circle their
  planet. It is a time lapse — a real orbit takes hours.
- Before, the map showed the first five entries of the system at made-up distances, all turning together, and some of
  them drifted through the wall.
- **The desk is lower**, and the map floats just over it at eye height, leaning slightly toward you, so you look down
  onto the orbits. It used to hang right under the cabin ceiling.

### 🚆 The intercity train (#4040)

- The seat wagon had **no lower wall** behind its benches, the bar wagon none behind its benches, and the sleeper had a
  slit over each berth. The walls are closed again.

### 🪟 Clearer glass (#4041)

- **Plain glass is a little more see-through.** It stays frosted and clearly different from clear glass.

### 🖥️ Faster on the desktop (#4051, #4046)

- **The world appears faster.** The game builds the landscape with as many processor cores as your computer has,
  instead of four pieces per frame. On our test laptop, on High: the loading veil lifts after 11.3 seconds instead of
  13.1, the view is complete after 9.8 seconds instead of 17.6, and while you walk a new piece of the world appears
  after 0.2 seconds instead of 0.9 (and never later than 1.2 seconds, where it could take 9.5).
- **The far view** is complete sooner too (about 8 seconds instead of 10).
- **Less work for the processor** on Medium and High: grass, plants and tree crowns near you are now kept on the
  graphics card instead of being handed over again every frame.
- The picture is meant to be exactly the same. Low, Potato and the browser are unchanged.

### 🧭 Menus (#4039, #4043)

- On **My worlds → New world**, the button **World options…** no longer sits on top of the dividing line.
- **In the browser**, the main menu now says that the desktop version looks even prettier, with a link to it — the
  browser offers the Potato and Low graphics only.

### 🔧 Under the hood

- The performance probe measures the chunk work, the time until the world is complete and where the processor's time
  goes; it can run a rule the old way in the same build to compare (#4044, #4045, #4046).
- Measured and left alone: decoding world data on a second thread (0.02 ms per frame), and Graphics Jobs (a gain on a
  large machine, none shown on a small one) (#4047, #4049).
- The world generator's lookups, the far view's mask and the room scan no longer allocate memory on every call (#4052).
- The start option `-instanceArrays` makes grass, plants and crowns draw the old way, in case a graphics driver has
  trouble with the new one (#4046).

Thank you to everyone who sent a report from the train — and to everyone who sends us ideas and reports!

## [2026.11.31] — 2026-11-26

The school-club release. The children of our school club played on Wednesday and sent us their reports — and nearly
all of it is in: **on the other side nobody turns to look at you any more**, a **Soundi you win in a duel travels with
you to every world**, the **rugs in the giant wrecks lie flat**, a **setting for the third-person view** (the new
**High** view keeps your figure in the lower third of the screen), **flying off the water's surface** works again, and
the **mouse wheel keeps scrolling** over the gaps of a list. Ben wished for **bricks** — here they are — and the avatar
Jafar painted became the **Blue spacesuit**. And **Lyxette** asked where flower seeds come from: now their description
says so.

ℹ️ **Compatibility:** the new bricks shift the block list — the **save version rises from 21 to 22**: a world is
converted the first time you open it (the game makes a backup first), and the previous version of the game can no
longer open it afterwards. Everything in this release comes to **every world, old and new** — Soundis you won before
come along too. The **terrain generation stays at 49** and the **network protocol at version 12**, but because the list
of blocks changed, game and server must both be on 2026.11.31: an older game is asked to update when it joins.

### 🌫️ The other side (#4024)

- Over there nobody from our side notices you — and now you see that too: animals no longer turn their gaze to you,
  villagers and Sounders no longer turn their heads, and a monster beside you no longer lunges and snaps (it never
  could hurt you over there). The echoes and the Qualis that live on the other side still look at you.

### 🎵 Soundis that travel with you (#4025)

- A **Soundi you win in a duel travels with you to every world**: land somewhere else and it steps out beside you.
  **Leave at home** in the Companions tab makes it stay on its home world again.
- A travelling Soundi takes a companion place on every world — still six per world. If one of your worlds is already
  full, a newly won Soundi stays where you won it and tells you so; release a pet and it comes along.
- Soundis you won before this update come along too.

### 🛸 Flat rugs in the giant wrecks (#4026)

- The rugs in the battleship and the ark **lie flat on the floor** instead of standing there as blocks, the flower pots
  are pots, and the carrier's stretcher has its proper form.
- A giant wreck in space where you had already built or dug something may stay away for now; a wreck that already
  stands on a planet keeps its old rugs.

### 🎥 Your third-person view (#4027)

- A new setting in **Settings → Accessibility → Movement & view**: **High** (the new standard — the camera looks down
  at you from above and behind, so your figure stays in the lower third and you see what lies ahead), **Behind** (the
  old view, close behind your head) and **Over the shoulder**.
- In third person you now reach **as far in front of your figure as in first person** (8 blocks) — before, the
  distance was counted from the camera behind you.

### 🪽 Flying off the water (#4028)

- **Double-tap Space while you swim at the surface** and you lift off — that had not worked since the new swimming.
  Under water you still cannot start flying.
- The hint line shows "Space×2 fly" at the surface, and above the atmosphere it shows how to go up and down.

### 🖱️ Scrolling over the gaps (#4029)

- In the inventory, crafting, tech, ship and map tabs, the suit list, trade and the arcade, the **mouse wheel keeps
  scrolling** when the pointer is over a gap between entries.

### 🧱 Bricks and a blue spacesuit (#4031, #4032)

- Ben from our school club wished for stone that looks like bricks: **Bricks** are new — at the **workbench**, 4 stone
  and 1 dirt make 4. You can cut them into every shape and dye them.
- The avatar Jafar painted in the avatar editor and sent us is now the free skin template **Blue spacesuit**.

### 🌼 Where flower seeds come from (#4030)

- Lyxette asked, and now the **flower seed** description tells you: the **gatherers in the wilderness huts** trade them
  for berries (4 for 4), and sometimes the travelling merchant has some.

### 🔧 Under the hood

- **For admins:** `/tp` on its own lists **every** target of the world, however long the list — no more "… N more";
  the same for `/giantwreck`, `/landmark`, `/ressaw` and `/spstower`. The chat keeps the last 500 lines (was 200) (#4034).
- **Chat safety:** the filter for personal data in the chat no longer lets a phone number or address slip through
  when the server is busy — if its check cannot finish in time, the whole line is masked (or, in the safe chat
  mode, not sent) (#4036).
- A bug report now says whether you were on the other side (#4024).
- The giant-ship scripts write the survey fleet's tag themselves, so regenerating a ship no longer loses it (#4026).
- Both Bens of the school club are in the credits now (#4033).

Thank you to the children of our **school club** for their reports and wishes, and to **Lyxette** for the question
about the seeds — and thank you to everyone who sends us ideas and reports!

## [2026.11.30] — 2026-11-24

The red-planet release. **Mars is red now**: its ground is **Red Sand** over **Red Rock**, and **nobody ever built
anything there** — no ruins, monuments or wrecks. On Earth the **hover trains run around the cities** instead of through
their buildings, **Toronto is the end of the Atlantic Line**, and the new **Americas Line** runs from New York to Rio de
Janeiro. The **Earth's animals keep to the places they belong**: rabbits on the meadows, dolphins and whales out at sea,
and the big cities have pets too. And from **Lyxette**'s reports: **walls you carve out of rock stay flat**, and **dyed
flower seeds** let you plant **pictures out of flowers**.

ℹ️ **Compatibility:** Mars's two new blocks shift the block list — the **save version rises from 20 to 21**: a world is
converted the first time you open it (the game makes a backup first), and the previous version of the game can no
longer open it afterwards. Everything in this release comes to **every world, old and new**: Mars turns red wherever you
have not dug, the Earth's lines are laid anew, and the animals, the flat walls and the dyed seeds work everywhere. The
**terrain generation stays at 49** and the **network protocol at version 12**, but because the list of blocks changed,
game and server must both be on 2026.11.30: an older game is asked to update when it joins.

### 🔴 Mars, the red planet (#4018)

- Mars's ground is **Red Sand**, the rusty dust that covers the planet — you clear it by hand and it trickles down like
  sand — over **Red Rock**, which you drill like stone. Both drop themselves, so you can **build with them**, and both
  can be shaped and tinted like the other building blocks.
- Only the **poles** carry ice, the high **Tharsis volcanoes** are dark basalt, and the dry riverbeds are red too.
- **Nobody ever lived on Mars**: there are no ruins, monuments, rune stones, shrines, wrecks, vaults, camps or other
  buildings, only the scattered **net fragments**.
- If you visited Mars before this update, whatever already stands there stays, but no new ruins appear — and the
  ground everywhere you have not dug looks red now.

### 🚝 The Earth's hover trains (#4014, #4015, #4016)

- The lines now run **along the streets and around the cities, never through a building**. They no longer dip into
  the pavement or scrape through mountain rock, no pylon stands in lava, and every turn is a smooth curve.
- **Three lines**: the **Atlantic Line** (Berlin – Paris – London – New York – **Toronto**, now its last stop), the
  **Orient Line** (Paris – Cairo – Tokyo – Sydney) and the new **Americas Line** (New York – Rio de Janeiro). Like Paris,
  **New York has a hall for each of its lines** — change on foot.
- On a world that reached Earth before this update, **the lines are laid anew**: the old pylons and halls disappear,
  and the new ones are built as you come near. Whatever you built in a line's way stays — the train may run through it.

### 🐇 The Earth's animals where they belong (#4017)

- **Rabbits** live on the temperate meadows now (before, you met them almost only in the tundra), and **cats** keep to
  the temperate zone and the savanna.
- **Dolphins and whales** swim only out at sea — never in a lake or a river.
- The **big cities** keep six dogs and cats as pets (they had two), so you meet them walking beside their owners.

### 🌻 Lyxette's reports: flat walls and flower pictures (#4011, #4012)

- **Walls you carve out of rock stay flat** (#4011): on Medium and High, natural rock shows the terrain forms (grooves,
  ledges and steps), and they also grew on the walls of a room you had dug out of a mountain. Now the rock around a
  tunnel or a room you dug yourself stays a plain cube — in old worlds too.
- **Pictures out of flowers** (#4012): open the hotbar wheel on a stack of **flower seeds** and choose **Colour** (or
  the **Dye** action in the crafting menu) — the whole stack takes one of the 20 colours, free of charge. Every dyed
  seed grows into a **Sunblossom** whose blossom wears your colour, whatever the planet or the season. Picking it gives
  you the dyed seed back and nothing grows in its place, so you can rearrange a picture freely.

### 🔧 Under the hood

- The rail planner has new parts that route a line around the cities, pick all of its halls at once and round its
  turns (#4014); a rail test now also catches a section that a fast test machine stamps in one go (#4020).
- The chunk generation and the map share one rule for altitude snow, which a planet type can switch off (Mars does).

Thank you, **Lyxette**, for your reports about the carved room and the flower garden — and thank you to everyone who
sends us ideas and reports!

## [2026.11.29] — 2026-11-24

The home-system release. **Our own solar system is in the game**: **Sol** with its 21 real bodies, and **Earth, the
Moon, Mars, Venus and Mercury made from real maps** — the continents, seas, mountains and climate zones are where they
really are. On Earth stand **nine cities of the space age** with their landmarks, **hover trains** run between them,
**twelve real animals** live in their climate zones, and deep in the Amazon lie the **ruins of the SPS headquarters**,
where the first CORE lived. New worlds get a **hidden star map**: the whole galaxy is there from the start, and you
**uncover it by flying**. **Every planet has its own kind of year** now, with **opposite seasons in the north and the
south** on some of them. And from **Lyxette**'s reports: **rock and ores look natural again**, and the gatherers' market
sells **flower seeds, bush cuttings and bush saplings** for your garden.

ℹ️ **Compatibility:** Sol's headquarters and the bush sapling bring five new blocks — the **save version rises from 18
to 20**: a world is converted the first time you open it (the game makes a backup first), and the previous version of
the game can no longer open it afterwards. The **terrain generation rises from 48 to 49** (the Earth's animals, and wild
dogs and cats on other worlds) — that comes with **worlds you create from now on**. The **hidden star map** and the new
universe sizes are for **new worlds** too; an older world keeps the star map it was created with. **Every world, old or
new**, gets the new rock and ore textures, the garden seeds, the kinds of year and the hemispheres. The **network
protocol stays at version 12**, but because the list of blocks changed, game and server must both be on 2026.11.29: an
older game is asked to update when it joins.

### ☀️ Sol — our own solar system (#3970)

- In a world with the hidden star map, **Sol appears once you have flown to eight star systems**: faint signals come in
  from far out, and Sol is on your star map — and on your allies' — past the rim. In an older world whose galaxy
  **grows**, Sol appears after the galaxy has grown six times.
- **21 real bodies**: Mercury, Venus, Earth and its Moon, Mars with Phobos and Deimos, Ceres and Vesta, Jupiter with
  Io, Europa, Ganymede and Callisto, Saturn with its ring and Titan, Uranus, Neptune with Triton, Pluto and Charon. The
  gas giants look much bigger than the Earth in the flight view.
- Admins can call Sol at once with **`/sol`**, and any hand-made star system with **`/system <key>`**.

### 🌍 Planets from real maps (#3978, #3979)

- **Earth, the Moon, Mars, Venus and Mercury** are built from real maps: the Sahara is desert, the Amazon rain forest,
  Siberia boreal forest, Greenland ice — and the Moon and Mercury have their craters.
- One block is about 2.5 km, so a city covers a whole region and the mountains are much steeper than in reality.
- In the browser the maps load only when you fly there.

### 🏙️ Nine cities and the hover trains (#3983, #3985)

- **London** (the whole island), **Paris**, **Berlin**, **Cairo**, **Tokyo**, **Sydney**, **Toronto**, **New York** and
  **Rio de Janeiro** — each with its landing pad, its own colours and its landmarks: the Tech Eiffel Tower, the
  Brandenburg Gate, the pyramids of Giza, the Statue of the Stars and the G.D.S. Tower in New York, and more.
- Two **hover-train lines** on pylons across land and sea: the **Atlantic Line** (Berlin – Paris – London – Toronto –
  New York – Rio) and the **Orient Line** (Paris – Cairo – Tokyo – Sydney). Each has a **public train** that stops at
  every city and that anyone may ride; the boards show the next stops.
- Earth is the biggest world in the game: **the first landing there takes a while** (the game builds the cities once),
  later visits are quicker. We have not yet played it on every preset — tell us how it runs on your computer and in
  the browser.

### 🦁 Earth's animals (#3973–#3976)

- **Dogs, cats, rabbits, cows, sheep, chickens, monkeys, parrots, elephants, eagles, dolphins and whales**, each in its
  climate zone, with their own calls — and every animal looks a little different (a cat may be black, tabby, ginger or
  tortoiseshell).
- Tame dogs and cats with meat or milk; monkeys beg for bananas. Villagers keep dogs and cats, and the pens keep cows,
  sheep and chickens.
- In **worlds you create from now on**, dogs and cats also live wild on some other worlds with breathable air.

### 🏛️ The SPS headquarters (#3986)

- Deep in the **Amazon rain forest** lie the ruins of the **SPS headquarters**: the main building, a hangar with old
  ships, three levels of huge broken servers with the chamber where the first CORE lived, and a great hall with a fallen
  guardian giant. The nearest landing pad is a long walk away.

### 🗺️ The hidden star map — new worlds (#3997, #3998, #3999)

- **The whole galaxy is there from the start**, but your star map shows only what you have **charted** — at first your
  home system and at least two stars near it.
- Your map grows as you fly: the **first visit to a system** charts 1 to 4 nearby stars, a **radar array** charts two
  more with every hyperjump, **scanning a wormhole** charts its other end, and when **VEGA, the story, a villager or a
  mission names a place**, its system goes on your map. **Allies share their maps**, and you never get stuck.
- New **universe sizes**: **Small 24 · Normal 36 · Large 48 · Huge 64** star systems. The old "Growing" size is gone —
  a world that already grows keeps growing.
- For server hosts: a new world and a first `server.json` start with 36 systems and the hidden map; an existing
  `server.json` keeps its values (`--systems`, `--hidden-map`).

### 🌗 A year of its own on every planet (#3993–#3996)

- A planet has **four seasons**, only **summer and winter**, a **wet and a dry season**, **one season all year** or **no
  seasons**. Your **start planet always has all four**; the ship scanner's planet card shows the kind in its new
  **Seasons** row.
- On some planets — **Earth** among them — **north and south have opposite seasons**: winter in London is summer in the
  far south. Around the equator lie the **tropics** with only the wet and the dry season. The clock panel shows the half
  of the planet ("Winter · S"), and the seasons change gently as you travel.
- The wet/dry season of the forecast is part of the same year now, so it comes back at the same point of every year.
- In an older world your start planet keeps its four seasons; other planets may get a different kind of year.

### 🪨 Lyxette's reports: rock, flowers and bushes (#4000, #4001, #4003)

- **Rock and ores look natural again** (#4000): with the new look granite had lost its pink, white and grey mix and ores
  looked painted on. The 14 rocks, bedrock, obsidian and all 23 ores are redrawn as natural stone of up to three
  materials — in every world.
- **Flower seeds** (#4001): every seed grows into one of seven meadow flowers in this world's colours, so a bed comes
  out **mixed and colourful**. The same spot always gives the same flower.
- **Bush cuttings and bush saplings** (#4003): a cutting plants this world's wild bush at once; a sapling grows into a
  leafy bush without a trunk — plant a row of them for a hedge.
- All three are sold at the **gatherers' market**: 4 berries → 4 flower seeds, 4 plant fibre → 2 cuttings, 2 iron ore →
  2 bush saplings.

### 🔧 Under the hood

- Before Sol, the code was tidied so that hand-made star systems, map planets, places and rail lines are data and run
  through the same paths as everything else (#3969, #3971, #3972, #3977, #3980, #3984, #3987).
- Every screenshot in the README and the docs was taken again for the new look (#3990), and the Unity EditMode tests
  are green again after it (#4004). A timing test of the Earth's rail no longer fails on a single slow moment of the
  test machine (#4008).

Thank you, **Lyxette**, for your reports about the rock and the garden — and thank you to everyone who sends us ideas
and reports!

## [2026.11.28] — 2026-11-23

The finer-ground release. On **Medium and High** the natural ground is **no longer a field of smooth cubes**: rock,
earth, sand, snow and grass get **broken edges, steps, ledges, grooves and niches**, and flat ground carries **patterns
that suit its material** — joints and cracks in rock and ice, wind ripples in sand and snow. In the far view **floating
islands float again** with sky beneath them, **waterfalls fall from their rims**, and a house on an island stays on the
island. Besides: a **brighter headlamp**, **calmer crystal worlds**, and fixes from your reports — **Justus**'s drill
**holds still** while it mines and figures and animals are **a little less round**, and **Lyxette**'s flooded tunnel
**lets you sink to the bottom** again.

ℹ️ **Compatibility:** nothing to convert. The **save version stays 18**, the **terrain generation stays 48** and the
**network protocol stays at version 12**; the list of blocks is unchanged, so a 2026.11.27 game can still join a
2026.11.28 server and the other way round. Everything below shows up **in every world, old or new** — the ground forms
are only a different way of drawing the same blocks.

### 🪨 Finer ground (#3964)

- On **Medium and High** (desktop), part of the natural ground is drawn as a **form made of small cubes** instead of a
  smooth cube: **broken edges, steps, missing corners and a grass lip** on edges; **layered grooves, niches, ledges and
  chips** on cliffs and cave walls; **breakouts** on cave ceilings.
- **Flat ground carries patterns that suit its material**: flagstone joints and cracks on rock and ice, wind ripples and
  dips on sand, snow, ash and earth, shallow dips in grass. Some regions are rough, others calm, and every world has its
  own strength.
- It is **only how the ground is drawn**: walking, mining, aiming and building work on the same cubes as before.
  **Blocks you placed, painted, dyed or shaped stay smooth**, and so do ores and ground beside water or lava.
- **Low, Potato and the browser keep the smooth cubes** and pay nothing for it.

### 🏝️ Floating islands in the far view (#3958, #3959, #3960)

- In the distance every **floating island looked like a mountain** — a pale column from its top down to the ground.
  Now **islands float with sky beneath them**, on all three kinds of sky island and on both far-view levels (#3958).
- **Waterfalls** under the rims of pond islands **show in the far view too** (#3959).
- **A house built on an island** stays on the island when you see it from afar, instead of turning into a pillar (#3960).
- Arches and the caps of rock towers float the same way.

### 🧒 Justus's reports (#3961, #3962)

- **The drill holds still while it mines** (#3961): only the bit spins — no more bobbing up and down in first person,
  and in third person the arm holds the drill steady ahead. The pickaxe still chops.
- **Figures and animals are a little less round** (#3962): the soft edges of the new look stay, just less of them.

### 🏊 Sinking in a flooded tunnel (#3956)

- In a **fully flooded tunnel or underwater cave** you hovered under the ceiling instead of sinking slowly to the
  bottom: the game took the ceiling for the water's surface. Now only **open air above your head** is a surface — under
  a ceiling you sink slowly again, **Space** still rises and **Ctrl** still dives. An air pocket under a ceiling still
  lets you float at its waterline.

### ✨ Light

- **The headlamp is about a third brighter** (#3965).
- **Crystal worlds glow a little less**: their whole ground is crystal, and with the new look's wider light they nearly
  burnt out. The crystals still glow, just calmer.

### 🐞 Fixes

- **The Resonance Blaster has one name** in every language: in ten languages its blueprint had a different name from
  the tool in your inventory (#3952). The Chinese label of the quality preset lost a stray space.

### 🔧 Under the hood

- **PerfProbe** (the frame-time measuring tool) now skips the prologue's camera flight before it measures (#3954), and
  the frame cost of the new look was measured against v2026.11.26 on every preset and in the browser (#3947).
- The docs for custom shapes now say what the code does: which bits a multi-block form uses, that a save holds 42
  player forms, and that only a full cube seals a room (#3966).

Thank you, **Justus**, for your drill and rounding reports, and **Lyxette** for the flooded tunnel — and thank you to
everyone who sends us ideas and reports!

## [2026.11.27] — 2026-11-23

The new-look release. **The whole world looks new**: a **lower sun** that lights the sides of your blocks all day, a
**sky with a soft glow** round the sun and longer golden evenings, **calm, redrawn textures** on blocks with **softly
rounded edges**, **grass in clumps and plants that sway**, **tree crowns of real leaves, boughs and fronds**, **fur and
feathers** on the animals, rounded figures and tools, and **devices with a body inside their block**. The editors now
**show your work the way the world shows it**. Worlds you create from now on get **colours that answer their sky**,
**plants in groups** and — somewhere in every galaxy — **one red and one blue sun**. The story grows too: **the
sky-lights** in VEGA's story — old guide towers, a hacking chip, a sleeping guard and an **escort cruiser** boss — and
**the other side** in the Sounders' story, a grey world right beside ours where you build with sound. Besides: **figures walk with knees,
hips and ankles**, and **Justus's reports** bring a calm moon launch, swimming like an arrow and a much cooler boost.

ℹ️ **Compatibility:** the sky-lights bring six new blocks — the **save version rises from 17 to 18**: a world is
converted the first time you open it (the game makes a backup first), and the previous version of the game can no
longer open it afterwards. The **terrain generation rises from 46 to 48** (47: the guide towers; 48: the colour
harmony, the plant groups and the red and blue suns) — those come with **worlds you create from now on**; your existing
worlds keep their terrain, their colours and their stars. **Every world, old or new**, gets the new light, sky and
clouds, the textures, the soft block edges, the new shapes of plants, trees, animals, figures, tools and devices — that
is simply how the game draws now — and so do the escort cruiser, the other side, the lively figures and every fix. The
**network protocol stays at version 12**, but because the list of blocks changed, game and server must both be on
2026.11.27: an older game is asked to update when it joins.

### 🌅 Light and sky (#3927)

- The **sun's path leans**, so at noon it stands lower in the sky: the **sides of your blocks get sunlight all day**, and
  the world has more than "bright top, dark side".
- **Shadows take the colour of the sky**, and faces that look down get a little light bounced up from the ground.
- The **sky is a gradient** from the horizon to a deeper colour overhead, with a **soft glow round the sun**. The
  **golden hour lasts longer**, and the **sun and moons in the sky are larger**.
- **Animals, players, NPCs and doors stand in the world's real sunlight** — warm on the sun's side, with a bright rim
  against it — instead of a fixed studio light.
- The haze near **lava, crystals and glowing plants** takes on their colour. Outdoors the glow of bright light is
  stronger; aboard it stays as before.
- On **Medium and High** (desktop): lava, crystals and glowing plants **light up a whole cliff**, not only the blocks
  beside them, and the view **focuses on what is in the middle of the picture** — the background well behind it goes
  soft, a look into the distance stays sharp (off with *Reduced effects*).

### 🎨 Colours that belong to their world — new worlds (#3928)

- On a world created from now on, **plants, clouds, valley mist and water answer the sky** instead of being picked one
  by one: the tree crowns take one colour that matches the sky, the other plants follow the world's colour scheme, and
  clean water stays between sea-green and indigo.
- Every world has **a mood** — balanced, vivid, pastel, earthy or **gloomy** — and which moods a world can have depends
  on its kind of planet. **Arena Nigra is always gloomy.**
- **Plants grow in groups with clearings between them**, at about the same number of plants as before.
- The planet seen from space and the clouds you dive through when you land show the same colours.

### 🧱 Calm textures and soft blocks (#3929)

- **All 583 of the game's textures were redrawn** in a calm style: soft forms instead of busy pixel noise. The light now
  draws the grain, the texture gives the colour.
- **Every block face has softly rounded edges and a fine joint**; about a third of the joints almost vanish, so a floor
  reads as **stone slabs of different sizes** instead of a grid. Natural ground carries a fine grain.
- **Grass blocks show earth on their sides with the grass hanging over the top edge** — alien grass and mycelium too. A
  giant mushroom's cap has **gills** underneath, and a **geyser** looks like the ground beside it with a ring and a hole.
- Stone, dirt, sand, snow and the other ground blocks vary by small mirrored versions instead of cracks and speckles.
- **Your own textures stay exactly as you painted them** — texture packs and a world's own textures win over the new
  set and are not calmed.

### 🌿 Grass, plants and trees (#3930, #3931, #3932)

On **Medium and High** (desktop), near you:

- **Grass grows as dense clumps of blades** with a fringe at open edges, and also **under the plants**. Bare sand,
  earth, ash and salt carry patches of **dry tufts**, stony ground a few **round pebbles**.
- **Small plants are small bodies** — stems, leaves, blossoms and caps — that **sway in the wind**; water plants sway
  as if in a current, glowing plants glow, hanging plants hang from the ceiling. The **school club's plants** are bodies
  too. Farther away a plant becomes a picture again, now with the outline of its body (on the desktop also on Low).
- **Crystals are cut stones** with a foot, a wide girdle and a point, and a light of their own.
- **Tree crowns are clusters of small cubes with real gaps** that rock in the wind, with the leaf picture running across
  them; farther away they close into a crown with a painted cube pattern. **Conifers are cones of sloping boughs under a
  spire**, **palms carry long feathered fronds** and a rosette over the trunk — and they **keep that outline in the
  distance**. Strands hang from the underside of the crowns.
- On **Low**, crowns are closed blocks with the cube pattern and conifers and palms keep a simple form of their outline;
  on **Potato** they are plain leaf blocks and plants keep their painted pictures.

### 🦊 Creatures, figures and tools (#3933, #3934)

- On **Medium and High** (desktop), furry animals wear **felt, bristles, shag or strands**, feathered ones have **wings
  of real feathers, a tail fan and a crest**; every box of an animal has rounded edges, and standard animals have
  **three blunt toes**. Hides are calmer on every preset.
- **Butterflies, beetles, fish, snails** and the other smallest creatures are **small bodies with beating wings and
  wagging tails** that point where they go — on every preset. The ones that are lights (fireflies, wisps, glowing
  plankton …) stay glowing.
- **Your figure, the NPCs and every held tool have rounded edges**; barrels, shafts and handles are flattened at their
  edges, and **a drill's bit is a cone** — on every preset but Potato, where they stay plain boxes.

### ☁️ Clouds, water and the little things (#3935)

- **Clouds are heaps of round billows** on a flat underside, warm on the sun's side and darker underneath. On High the
  desktop game adds ten more low clouds.
- On **Medium and High**, **shallow water is clear**: you see the bed with a turquoise shimmer and the sun's moving web
  of light on it, and small ripples break the reflection into glitter.
- **A broken block splits into pieces of its own texture**; plants, torches and lanterns break into much smaller
  pieces, and pieces of a glowing block glow.
- Where a harvested plant regrows, **a small version of that very plant** stands and grows.

### 🛠️ Devices and ship stations (#3936, #3937, #3938)

- **25 devices and 3 crates have a body inside their block**: a workbench on legs, a forge with a fire niche and a
  chimney, tanks with a glowing column and a lid, desks with a key deck and a screen. The block still fills the whole
  cell for building, mining and aiming. On Medium and High their edges are soft.
- The **workbench, the three crates and the thumper now keep the direction you placed them in** — building beside them
  no longer turns them, and their top picture turns with them.
- A device you reshaped or painted keeps your look.
- Aboard, the **cockpit desk** is a body of its own with key decks and a tilted screen and **faces the pilot**; the lab
  and console **terminals face the side you stand on**, and the medbay capsule stands on a base.
- **Ceiling lamps aboard are separate bright lamps** with a lens and a rim — no more white glare.

### ✏️ Editors that show the world (#3939, #3940, #3941)

- The **texture editor** shows a block texture as a **wall of 3×3 real blocks**, drawn the way the world draws them, and
  follows your brush while you paint. Plants show as three crossed pictures, and textures the world colours get a
  **World colour** button. **As in the world / Pixels only** switches the preview in every editor.
- **Soft tools:** a soft brush, a smoothing brush, **Smooth all**, **Calm all**, **Make seamless** and **Brightness
  only** (for plants, leaves and bark, which the world colours itself). **Calm when saving** (0–100 %) calms what you
  save; your painting itself stays as you painted it.
- The **avatar designer** shows your figure in the world's light with its rounded edges.
- The **form editors** show a form with its block's texture, and a form can now use **five colour slots** — main,
  second, accent, dark and glow. On Medium and High your own forms get **soft edges** in the world.

### ⭐ A red and a blue sun in every galaxy — new worlds (#3942)

- Every galaxy created from now on holds **exactly one red and one blue sun**, **never in your start system** — and
  rarely one more. All other suns shine white to orange. Find them on the star map!

### 🖥️ Presets, the browser — and an honest word (#3946)

- The new look **has no switch: it replaces the old one**. Your **quality preset** (Settings → Graphics) decides how
  much of it you get — the user manual (§4 *The look of the world*) lists what each preset shows.
- **In the browser only Potato and Low are offered now**; a higher preset saved earlier is lowered when the game loads.
- Changing the preset while you play rebuilds the blocks around you when the change crosses Low. Figures and tools
  switch to or from Potato at the next start, and how far lava and crystals shine changes at the next world you enter.
- **An honest word:** the look is brand new, and how fast it runs has not been checked on every kind of computer yet.
  If the game runs slower for you than before, **choose a lower preset** — and please tell us with **F1** (**F2** in
  the browser).

### 🗼 The sky-lights — VEGA's story (#3891–#3903, #3915, #3917)

- On some worlds with inhabited settlements stand the ruins of **tall guide towers — the sky-lights** (worlds created
  from now on; the first such world of a new galaxy always has one, with a guard post).
- A tower's **relay console** shows its old records one by one. With a **hacking chip** — a rare drop of Hunters, or
  forged in the workshop from titanium and Guardian plates — **the tower's lamps turn from red to blue**, bottom to top,
  it plays its message and **reveals the world's landmarks, wrecks, old sites and other towers** on your map.
- At a guard post the chip opens the **capsule tank**: a guard of the escort wing steps out, tells of the red night and
  gives you the **Rusted Guardian plasma**. The workshop rebuilds it into the **Guardian laser**: a tap fires a shot,
  holding fires a beam that draws suit energy and stops at a 15 % reserve.
- **The escort cruiser** comes out of hyperspace: a big Guardian cruiser with two phases and a **mega laser that warns
  you first** — an aiming line and 2.8 seconds to get away. A **barrel roll**, distance or an asteroid saves your ship.
  It has a **boss bar and boss music**, comes once in the story and later, rarely, by itself. In a fight with several
  ships, a downed ship only sends its own crew home, and every pilot who fought gets the loot.
- The beaten cruiser stays as a **wreck you can board**: robots, chests, a crate for every fighter, and a bridge console
  the chip turns blue — where **VEGA's sister core ECHO** speaks once and says goodbye. Her memory core is a keepsake.
  The wreck has its **own scan card** and carries the scars of the fight: scorched plating, dark screens, loose hull
  plates.
- Three new VEGA missions — **The Sky-Light**, **The Sleeper** and **ECHO's Call** — **stay open** when your chapter
  moves on. A world without towers skips the first two and still offers the third.
- On a gamepad, the Resonance Blaster's push works on our side again: a short tap of LB or a pull of LT.

### 🌫️ The other side — the Sounders' story (#3904–#3912, #3914, #3916)

- With the **Crossing disc** in the socket of the obsidian chest plate, a **rune gate** — three or more rune stones
  close together — takes you to **the other side**: the same world, all in grey. Nobody on the real side sees you,
  enemies ignore you, and there is no hunger, no oxygen and no damage. Gates glow there as tall pillars of light, and
  the way back is a rune gate too. Leave the game over there and you come back at your gate.
- Over there you shape **sound blocks** with the **Resonance Blaster** (use key) and dissolve them again (mine key); the
  last tone you played on the melody bar picks the block's tone, and walking over them makes them sing. Only you and
  your allies can dissolve your blocks, and nobody can wall in another player.
- **Walled in without a blaster?** Hold the mine key on a sound block that touches you for two seconds of hits and it
  gives way; the controls line tells you when.
- Every gate carries a **crack** over there. Mend it with a short counter-voice game on the melody bar, and at a gate
  the world itself holds, **the real side blooms**: singing plants, a refilled relic cache and a small gift.
- Three new chapters — **The Threshold**, **Singing Softly** and **The Song from Over There** — continue the Sounders'
  story; if you finished chapter 8, chapter 9 starts by itself.
- **One name per thing:** the Sounders' words now read the same everywhere in Korean, Turkish, Chinese, German and
  Ukrainian.
- 13 new sounds, 5 icons, 4 textures, 6 blocks and 346 new texts in all 14 languages.

### 🚶 Lively figures (#3882–#3888)

- **Villagers no longer walk on stilts:** the knee gives after each step and folds as the leg swings forward, the arms
  swing with the opposite leg, and **every villager has its own pace, swing and bounce**. Standing, they shift their
  weight from one leg to the other.
- **Hips and shoulders move**: the hips dip and sway over the standing foot, the shoulders turn against them, the upper
  body leans into the pace, and a bow bends at the waist.
- **The foot rolls**: toes up at the heel strike, heel off at the push-off — boots follow.
- **Knees and elbows show** as small joints, clear of every armour plate.
- Androids and Guardians move more calmly, like the machines they are, on servo-coloured joints. Every villager strolls
  at a pace of its own (a child a little faster, machines in step).

### 🧒 Justus's reports (#3919–#3925)

- **Launching from a moon no longer flings your ship far away** (#3919): the planet now hangs at a proper distance
  beside its moon, and nothing in space may push your ship faster.
- **Holding W at the helm with a dialog open** (F1, a menu) no longer shows a burning engine, a trail and thrust on the
  readout while the ship stands still; the afterburner no longer roars behind the pause menu (#3920).
- **Space no longer opens the pause menu** after you closed the Tab menu; the gamepad's chat keyboard still works
  (#3921).
- **The scanner's frame stays on a drone** instead of stuttering around it after a hit (#3922).
- **Floating at the surface no longer turns the whole picture blue** in third person, and no longer uses up your
  oxygen: you float with your head above the water. Under water everything looks as before (#3923).
- **Swim like an arrow** (#3924): your figure now leans into the way it swims — upright treading water, almost flat in
  a swim, flatter in a sprint, head first in a dive — and other players see it too. The controls line names the swim
  keys while you swim, and VEGA's swim hint comes the first time you are chest-deep.
- **A much cooler boost** (#3925, from a Test Pilot report): a hot orange flame, an ignition burst at the nozzles, star
  streaks along your flight, a stronger widening of the view with a small shake and a pulsing boost bar. On Potato you
  keep the colour, the streaks, the view and the sound; *camera motion off*, *reduce flashes* and *reduced effects* each
  take their part away.

### 🐾 Animals (#3879, #3880, #3881)

- **Villagers' pets are small** now — a big species comes as a young one — so they no longer stand half through the
  walls of a shop (#3879).
- **A boxed-in animal no longer thrashes on the spot**: it looks for an open way, and if there is none it stands still
  for a moment and tries again (#3880).
- **Land animals wade out of deep water** instead of being trapped in it (#3881).

### 🐞 Fixes

- **Rain on the visor** now also beads in sleet, drizzle (thinner) and acid rain (green), and rain streaks and
  lightning fit the screen's resolution (#3944).
- A **running light** circles the empty player-name box in the main menu, so you see where to type (#3945).
- The grass carpet on High **flickers much less**.
- **Admin:** `/setweather` now holds everywhere on the planet for five minutes at full strength — a forced `rain` no
  longer turned into clouds in drier places (#3943).

### 🔧 Under the hood

- Save version 18 (six new blocks), terrain generation 48; two appended fields tell the client which location it is in
  — older peers drop them, so no protocol bump.
- The game look in one package: light, sky, textures, plants, creatures, devices, editors and the browser presets
  (epic #3948, #3927–#3946).

Thank you, **Justus**, for an evening full of reports — the moon launch, the pause menu on Space, the blue swim and
swimming like an arrow — and thank you to everyone who sent ideas, reports and Test Pilot notes: the sky-lights, the
other side and the calmer animals came from you!

## [2026.11.26] — 2026-11-21

The lively-places release. Villages and towns are **no longer alike**: every place has **its own colour**, stalls,
benches and lanterns on its plaza, signs beside its doors and often a landmark. Its **people go about their day** — on
errands, at work, on a bench in the evening, on market day — and **children and pets** live among them. A place now
**greets you with a banner and sounds like itself**. **Space stations get a purpose** — trade, mining or research —
with rooms, goods and missions of their own, and every station hums, blinks and keeps its traders moored. Besides:
**tall trees keep their crowns in the distance**, **swimming no longer bounces**, **armour covers the whole figure**,
and the **titanium, guardian and obsidian sets get boots**.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**. The **terrain generation rises to 46**: the new
villages, towns and stations come with **worlds you create from now on**; your existing worlds keep every settlement
and station block for block — but their people go on errands, their stations hum and blink, and the boots can be
built everywhere. The **network protocol stays at version 12**: players of the previous version can still play
together with this one; they miss what is new on their own screen (the banners, the door signs, the sounds, the
gestures, the new swimming and the armour's new look).

### 🏘️ Villages that are no longer alike (#3864, #3872)

- In a new world, villages and towns are built from **two or three kinds of every building**, about half of them
  **mirrored**, and every place has **its own colour** — on the roofs, the awnings over the doors and the market stalls.
- On the plaza stand **stalls, benches and lanterns** that light the square at night. A hamlet gathers round a
  **campfire** (a real one — you may cook at it), a village has its **well**, a green village a **pond with a plank
  jetty** and a lantern at its end. Crates, barrels and flower pots stand beside the doors, and many places have **one
  landmark**: a mill, a bell tower, a water tower, a light tower, a market hall, a clock tower, a glass dome — or, in
  an alien place, a crystal spire.
- A building that offers something hangs a **sign beside its door** — a mug for the tavern, a hammer for the workshop,
  a basket for the market — so you can read a street without opening every door.
- Places have **names of their own**, often after their landmark or their shape.
- About **one settlement in twenty** is still built from the houses older worlds know.

### 🧑‍🌾 People who go about their day (#3865, #3866)

- In **every world, old or new**, the people without a post now go on **errands** by day — to the stall, the notice
  board, the well, a bench, the edge of a field. The small line under a name says what somebody is doing. They nod to
  each other, some **sweep** in front of their house in the morning, the gardener carries the harvest to the market,
  the craftsman's hammer throws sparks, and the **animal keeper** walks over to the pen now and then. In rain or a
  storm everybody goes home.
- The **evening is longer**: people sit together from late afternoon and go to bed one by one; in a new village some
  spend a dry evening on the **benches of the plaza**. A town has a **night watch** who walks the streets with a
  lantern.
- Every third day is **market day**: travelling merchants set up at the plaza until the afternoon. When a calendar
  festival is on, the village meets on the plaza in the early evening and **dances**.
- A landed trader's pilot does not just stand beside its ship any more: near a settlement it walks to the market and
  back, out in the wild it **looks its ship over** and **sits on a crate** in front of it — and gets up as soon as you
  come close.

### 🧒 Children and pets (#3867)

- In the new villages a family house has a third, small bed: **children** live there. They play **tag** on the plaza,
  wave when you walk by and answer when you talk to them — they have no wishes and nothing to trade.
- In every world, one or two households of a settlement keep a **small tame animal** that walks along with its person.

### 🔔 A place you can hear and see (#3868)

- When you walk into a village, a town or aboard a station, a small **banner** names it: what kind of place it is, its
  name and what it offers — on market day and on a festival evening it says so.
- You **hear the place**: a quiet murmur on the plaza by day, the tavern in the evening, hammering at the workshop,
  water at the well, the market stall.
- From far away you can make out its **roofs, its lights and the smoke of its chimneys**. Indoors fine dust drifts in
  the lamplight, and the small creatures of the world keep to the place's gardens by day and to its lanterns at night.

### 🛰️ Stations with a purpose (#3869, #3870, #3871)

- A station first seen in a world created from now on is a **trade station**, a **mining station** or a **research
  station** — the banner says so when you come aboard, and so do the dock prompt and the star map. The station of your
  start system always trades; near asteroid fields mining stations are common. A **band in the station's own colour**
  runs along its walls and floors.
- Each purpose has **rooms of its own**: a bazaar hall and a customs office, an ore bay, a smelter and an assay office,
  a laboratory, an observatory and an archive. **The smelter's furnaces work** — stand beside one and smelt as at a
  forge of your own. From outside a trade station carries freight racks, a mining station ore hoppers, a research
  station radio dishes, and inside each is laid out its own way.
- The first trader of a mining or a research station runs the **station's own exchange** — its trade's goods at
  better rates than anywhere else. The **mission board** follows the purpose too: five delivery jobs on a mining
  station instead of three, three survey jobs on a research station instead of one.
- A research station keeps an **archive of samples**: open a sample's card (Tab → Inventory → Samples) and choose
  **Give one to the station archive** — it collects every species once and pays **1 to 5 data fragments**, more for
  rarer ones.
- **Aboard every station** (old worlds too) the deck **hums** — deeper the bigger the station — the hangar, the canteen
  and the rooms with equipment sound like themselves, console screens flicker (not with *Reduced effects*), and a
  **gong with a short announcement** tells everybody aboard when a trader docks or casts off and when the night rest
  and the day shift begin. A dock hand works in the hangar, and one of the crew makes the **rounds** from post to post.
- Outside, **position lights** blink on the hull and a small dish turns on top. A **trader that docks stays**: its ship
  lies moored beside the hangar while its pilot trades aboard, and then you can watch it cast off.

### 🌲 Whole trees in the distance (#3859)

- Giant trees and tall trees on high ground were **cut off flat** until you came close — the world sent too little of
  a far column. Now every column is sent up to the top of its tallest tree, so the crowns stand on the horizon too.

### 🏊 Swimming without bouncing (#3860)

- With Space and forward held, you used to **jump out of the water** every time your head broke the surface. Now you
  simply **float** at the surface, with or without Space; the little hop out onto the land only comes where a bank
  stands in front of you.
- Hold **Crouch** (Ctrl / C, pad B) to **dive**. Hold **Run** to **sprint swim** — faster, lying level in the water
  like a crawl stroke (it uses stamina like running), and other players see you swim that way too.

### 🛡️ Armour that covers the whole figure (#3861)

- A chest piece now also plates your **upper arms, forearms and waist**, a leg piece your **shins** — a full set covers
  most of your figure.
- Every set has **its own outline**: the titanium set a visor brim and two-tier shoulder pads, the guardian set cheek
  guards, short fins on the crown and stepped shoulders, the Sounders' obsidian set domed shoulders.

### 🥾 Boots for every set (#3862)

- **Titanium Boots** (a blueprint of their own after the boots), **Guardian Boots** (with the Guardian armour
  blueprint — a guardian giant's crate may hold a pair too) and **Obsidian Boots** (with the Sounders' obsidian
  blueprint) complete their sets. The obsidian set's quiet steps still need only helmet, chest and legs.

### 🔧 Under the hood

- Terrain generation 46 with settlement plan revision 2: mirrored lots, the place's colour, a dressing level, at most
  one landmark, a hand-made template as the heart of a planned settlement. 124 new settlement modules and eight
  landmark kinds are stored compact (about 0.4 MB instead of 4.8 MB) and expanded on load.
- Three new messages (`PlaceList` 358, `NpcEmote` 359, the archive intent 360) and two additive fields — older peers
  drop them, so no protocol bump.
- The kit editor has rows for the new kit fields (dressing, mirroring, colour, landmark, purposes).
- 16 new sounds and 18 new pictures (door signs and station emblems) for the places; 3 new item icons for the boots.
- Thank you for the reports that brought the trees, the swimming, the armour and the boots into this release!

## [2026.11.25] — 2026-11-20

The signpost release. A **Test Pilot** task now tells you what you are testing while you play: the card at the right
of the screen names the **task, the step and what to do about it**, **F4** opens the whole list straight from the
game, a **start card** introduces a task in its test world, and a banner says when **all steps are done**. In the
editors the list is **open when you enter**. Every open step can be closed with **"Did not work"**, and **seven tasks
were reworked** so the card no longer stands still in the middle of a task.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**, the **terrain generation at 45** and the
**network protocol at 12**. Players of the previous version can still play together with this one. **Seven Test Pilot
tasks need this version**: an older game no longer shows them until it has updated.

### 🧭 The Test Pilot card says what you are testing (#3846)

- While you work on a task in a world, the card at the right of the screen now reads **"TEST PILOT · STEP 2 OF 5"**,
  the **task's name**, the **whole text of the step** and a line that says what to do: *"The game notices this by
  itself."* or *"Done? Press F4 and tick it off."* Before, it showed one step's text and nothing else.
- A long step is **no longer cut off** — the card grows with its text. A step that counts ("Walk 50 metres") now
  **counts live** on the card; it used to stand at "0 of 50" until the step was done.
- When every step is closed the card **stays** and says **"All steps done"** with the way to the report. It used to
  disappear without a word.

### ⌨️ F4 opens your task (#3847)

- **F4** is the new **Test Pilot key** (rebindable under Settings → Controls). In a world it opens the task you are
  working on with all its steps — there you tick off what the game cannot notice. **F4 again, or Esc, takes you
  straight back into the game.** A singleplayer world waits meanwhile.
- In an editor F4 opens and folds the task's list. Without a task the key does nothing. On a gamepad the way stays the
  **Test Pilot** row of the pause menu, and the card says so.

### 🚦 A task says when it starts and when it is done (#3848)

- In the **test world** a task brings, a **start card** greets you once the world is up: the task's name, what it is
  about, how many steps it has and where you find them. **Let's go** starts it; the world waits behind the card.
- In **any other world** a line names the task that is running.
- When the game recognises your **last open step**, a banner says **"All steps done"** — only the report is missing
  then.

### 🛠️ In the editors (#3849)

- The task's list is **open the first time you enter** the editor — before, it hid behind a small chip that read
  "TEST PILOT 1/4". **Fold away** makes room; folded once, it stays folded.
- The chip says **"✔ Recognised by the game"** for a moment when the editor ticked a step for you (saved, opened …),
  and becomes **Write report** when every step is closed.

### 📋 On the Test Pilot page (#3850)

- A task in an editor has the button **Open: Ship Editor** (or whichever editor it is) — no more searching the main
  menu for the right one of seven.
- A task without a test world says that **any of your own worlds** will do.
- In a task's own test world the page no longer tells you to "leave this world first".
- **Put aside** takes a task off your screen (your ticks stay), **Take up** brings it back. Before, a task you had
  opened once kept its card in every world until its report was sent.

### ✋ "Did not work" for every step (#3851)

- A step the game recognises by itself had **no button at all**: if you did not find the key for a barrel roll, or no
  hostile machine to hit, the task could never be finished. Every open step now has **Did not work** — say in a
  sentence what happened and go on. Those are the reports that help the most.
- A step closed that way can be taken back with **Undo**; the game then recognises it again.

### 🧑‍🚀 Seven tasks reworked (#3852)

- **Barrel roll and boost**, **Through the night with the lamp**, **Throwing blocks** — and four of the six tasks that
  come later — now have one shape: first the things you **do**, which the game recognises by itself (putting the lamp
  on, the barrel roll, the boost, lifting and throwing a block, a hit on a hostile machine), then the questions only
  **you** can answer. A step that needs a key names it.
- Ticks you already made are kept. These seven tasks need this version of the game.

### 🔧 Under the hood

- The task validator warns about a hand-ticked step that stands before a recognised one in an in-game task — the shape
  the rework removed.

## [2026.11.24] — 2026-11-19

The landing release. A trader that lands is now **seen landing**: it flies to its planet and dives into the air,
glowing, instead of vanishing in a flash. Your figure can have a **second voice**, **rain makes rock slippery** to
climb, a block you lift sits **over your head in first person**, and VEGA tells you about the **radar scanner** the
first time something hits you. The **Test Pilot** page has its **first six tasks**, and **Join in** shows when tasks
are waiting. The **"look here!" ping** moved from C to the **period key**, so crouching no longer pings.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**, the **terrain generation at 45** and the
**network protocol at 12**. Players of the previous version can still play together with this one; they see a
landing trader simply disappear, and they hear your second voice as the first.

### 🛬 Traders you can see landing (#3824)

- A trader that is going to land on a planet or moon **flies to it** in the flight view — as close as you have to get
  to land there yourself — and **dives in**: it glows as it meets the air (over an airless body its engines fire) and
  gets smaller until the clouds take it. A line names the ship and the world: *"Trader … is landing on … — watch the
  ship dive in!"*
- Before, it flew to a random point in space and vanished with the same flash as a ship that jumps away, so you could
  not tell where it went. A trader that finds no free pad still flies on and warps out.

### 🗣️ A second voice for your figure (#3826)

- The character editor's **Figure** tab has **Voice 1 · Voice 2** above the pitch and age sliders. Voice 2 is a new
  recording in a woman's voice — all of the figure's grunts, breaths, the strain on a wall and the fall. A slider only
  plays a recording higher or lower; it cannot turn it into another person's voice, so the sliders work on either
  voice. Other players hear your hit and your fall in the voice you chose.

### 🌧️ Rain makes rock slippery (#3827)

- While it rains — rain, drizzle or acid rain, not snow — **rock, ore, metal and other hard blocks** turn slick where
  the rain reaches them. Your grip then lasts about **three blocks** on a normal planet and you slide back down; a
  slide never hurts. **Earth, grass and wood stay rough**, a wall **under a roof** stays dry, and **climbing claws**
  hold on a wet wall as on any other. The first slip says why.

### 🧱 Carrying a block, seen from your own eyes (#3828)

- In first person a block you lifted with **Q** sits at the **top of your view, held by both arms**; the middle of the
  view between them stays free, so you see what you aim at. Before, it sat right on the aim point.

### 📡 VEGA tells you about the radar scanner (#3825)

- The first time an animal, a machine, a robber or a giant hits you while you wear no **radar scanner**, VEGA says
  that there is one: worn in a suit module slot it shows enemies as red dots on your compass and pings when one comes
  close.

### 🧑‍🚀 Test Pilot: the first tasks (#3839, #3816)

- The **Test Pilot** page (main menu → **Join in**, or the pause menu; desktop versions) has its **first six tasks**:
  **Barrel roll and boost**, **Through the night with the lamp**, **Your first own ship**, **Walking, jumping,
  building**, **Throwing blocks** and **Your figure's voice**. Six more are prepared and come later.
- **Join in** shows when something is waiting: an amber frame with a light running around it and the number of new
  tasks; a still frame while a task is under way. Until you have opened the page once, the light runs without a number
  as an invitation. With reduced motion the frame stands still.
- A task step the game is meant to recognise but your version or the server does not know can now be ticked by hand —
  before, it could never be closed. A test world whose options reached past a slider's last step was not created;
  it is now. A report sent from inside a world carries your graphics settings, like an F1 report.
- Lifting and throwing a block, the barrel roll, the boost, dodging a heavy shot, an emote, and falling and being
  helped up in Hard Survival are now game events a task can recognise by itself.

### ⌨️ The "look here!" ping moved to the period key (#3821)

- The ping's stock key was **C** — and C also crouches, so every sneak sent a ping to your allies. The ping is now on
  the **period key** (`.`). If you had set your own key for the ping, it stays.

### 🔧 Under the hood (#3841)

- The report inbox writes task ids into its log without line breaks, so a crafted id can no longer forge a log line.

## [2026.11.23] — 2026-11-19

The test-pilot release. You can now **help test the game from inside the game**: the new **Test Pilot** page gives
you small playtest tasks — in a world or in one of the seven editors — with steps to tick off, a short report at the
end and a **badge** for every report. Tasks reach the game without an update. Besides that, the body's own
**healing pauses for five seconds after a hit**, "Crouch: press once" no longer flips in mid-air, the game takes
**start options** for the data folder and the home-network port, and fish stay in the water.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**, the **terrain generation at 45** and the
**network protocol at 12**. Players of the previous version can still play together with this one; on an older server
you tick off the steps the game would otherwise recognise by itself.

### 🧑‍🚀 Test Pilot (#3801)

- **Where:** main menu → **Join in** → **Test Pilot**, or the **Test Pilot** row in the pause menu. Desktop versions.
- **A task** says what it is about and how long it takes, and lists its steps. Some steps **the game recognises by
  itself** (entering space, breaking three asteroids, saving a ship in the editor); a step that counts shows how far
  you are. The others only you can judge: press **Done** — or **Did not work** and say in a sentence what happened.
  A step that did not work counts just as much; those reports help the most.
- **In a world** the current step stays on the screen as a small card at the right. **In an editor** a chip in the
  top-right corner shows how far you are and opens the list.
- **Test worlds:** a task can bring a world of its own, prepared for the test — the right planet, the right time of
  day, the item you need already in your hotbar, and no story in the way. Your own worlds stay untouched.
- **The report:** a few questions with stars or a choice, one line in your own words if you like, a nickname if you
  like. No e-mail address. From an editor you may send your ship, module, figure or drawing along.
- **Badges and ranks:** a sent report earns a badge; when the developers confirm it, the badge turns **gold** and you
  see their answer. Badges add up to four ranks — **Test Pilot Cadet** (1), **Test Pilot** (3), **First Test Pilot**
  (10) and **Chief Test Pilot** (25). They are a thank-you and give nothing in the game world; after a reinstall they
  come back.
- **Tasks come from our report inbox, not from a release** — a new task appears without an update, and one that
  turned out badly can be taken back the same way. The first tasks are being played through by us and are switched
  on over the coming days.
- **Quiet by default:** the game asks for tasks at a start only after you have opened the page once. The Codex has an
  article, and the portal's privacy text names the test reports — in all fourteen languages.

### ❤️ Health, crouching and music (#3793, #3794, #3795)

- **The body's own healing pauses for 5 seconds after a hit** — a bite, a blow, a fall, a crash, lava or fire. Before,
  2 health a second ran through every fight, so a weak attacker never moved the bar. Thin air, cold, heat, toxic air
  and hunger do not pause it, and heal tank, bed, food and medkits heal as before.
- **"Crouch: press once"** (Accessibility) only switches on the ground. A press in the air, in water or on a wall —
  where the key means *down* — no longer makes you land crouched or stand up unasked.
- The **"new planet" accent** plays once per session, on your first landing on a second world — not on every further
  one. The sunrise track still opens every world's first visit.

### 🚪 Start options (#3789)

- The game takes **`-dataDir <folder>`** and **`-hostPort <number>`** on the command line (for example in a
  shortcut), and a portable copy's `portable_data_dir.txt` may carry a **`port=<number>`** line. The port is the one
  singleplayer, hosting for the home network and the address on the host screen use.
- Both launchers pass these options on to the game, and they survive the restart after an update.

### 🐟 Creatures (#3788)

- **Fish no longer lie on dry floors** next to shallow water (Lyxette's report): water one block deep counted as
  water for the spawner but as a puddle for the swimmers, which then lifted the fish onto the nearest floor.

### 🏫 Credits (#3790)

- Michael Marx (head teacher) and Andreas Selders (teacher and IT officer) of KuBa West, the school that hosts the
  school club, are named in the school-club section.

### 🔧 Under the hood (#3792, #3797, #3799)

- A test that hangs in our build pipeline now names itself, and a test run that crawls ends by itself and says why.
  That found the cause: a test server nobody stopped stayed alive whole. A dropped server is now collected and its
  chunk workers end — the game itself is unchanged.

### 🌍 What's new in fourteen languages

- The *What's new?* notes of 2026.11.22 are available in all twelve community languages (#3787).

## [2026.11.22] — 2026-11-18

The follow-up release. Last release brought a lot at once — the game feel, space fights that move and eleven wishes
of one evening. We went through all of it again, line by line, and fixed what did not work as promised: most of all,
**on a Hard Survival world you can start again at your ship** after 60 seconds — that control did nothing before.
Throwing a block now works with a **gamepad and on a tablet**, the **ion pulse** no longer locks every other ship
weapon, and friends no longer **groan every half second** while you freeze.

ℹ️ **Compatibility:** no new blocks, no new texts — the **save version stays at 17**, the **terrain generation at 45**
and the **network protocol at 12**. Players of the previous version can still play together with this one.

### ⚔️ Hard Survival (#3777, #3778)

- **The restart at the ship works.** Alone (or when everybody has fallen) the banner counted down and then froze;
  **E** now starts you again at your ship.
- **The fallen really touch nothing:** a watching player no longer picks up drops, opens doors, sets off sensors,
  wakes sleeping animals or giants, or gets "rescued" out of rock — that rescue also wiped the banner.
- The game can be **paused** while somebody watches; jetpack and cloak switch off when you fall.
- **Brought back with a medkit** you stand up with **45** health (it was 90 by mistake), the hunger you fell with and
  an empty cold/heat meter.
- An admin who switches the world to another mode lets everybody who watches start again at once.
- A fallen player no longer sees the admin's observer badge, and the next ordinary death flashes and sounds again.

### 🧱 Throwing a block (#3779)

- **Gamepad and tablet:** lift and throw through the actions list; a tablet also shows **ATTACK** while the block is
  up.
- Under a **low ceiling** the block leaves your hands lower instead of vanishing into the rock above.
- It no longer slips through **thin floors**, and thrown off the edge of the world (a sky island, a gas sea) it drops
  at your feet — never lost.
- A second throw pressed too quickly no longer leaves the block "up" for the server and "down" for you.

### 🚀 Space combat (#3780)

- **Every ship weapon waits for its own cooldown.** After an **ion pulse** (5 s) the laser fires at once — before,
  every weapon waited, and the stun was over before you could shoot.
- An enemy silenced by the ion pulse **stops shooting** — it no longer looked as if the pulse did nothing.
- **No heavy shot without a warning** (a charge from before you left the helm lapses), and a cruiser charges only a
  little into the fight, not the moment you arrive.
- The roll's cooldown no longer shrinks with every roll; **roll and boost stay in step across the pause menu**.
- Each flight starts level; the charge glow ends with its ship; a missed heavy shot passes beside the hull; **Reduce
  flashes** covers all the new flashes. The manual's number of hull blocks a laser pulse tears out is corrected (two).

### 🧍 Figures and sounds (#3781)

- **No pain grunt every half second.** Damage that ticks (thin air, cold, fire) shows as a flinch but is heard only
  for a real blow.
- A **cloaked** player's gestures stay silent; **the killing blow gets its hit tick**; a defeated friend is seen
  sinking down for a second; **mouths move with voice chat**.
- **Sit down** and **get up** are two gestures — the others no longer see you sitting when you stand.
- A gesture or flinch no longer plays late after climbing or sitting, and the knees give only after a fall, not at the
  top of every jump.

### 🎮 Movement and controls (#3782)

- **"Crouch: press once"** (Accessibility) only sneaks now: chairs, train seats and beds stay, flight and spacewalks
  sink only while the key is held, ladders and ropes no longer let go by themselves.
- No **phantom step or jump** after closing a menu; the held item's sway is the same at every frame rate and rests
  behind menus; the jump sounds again in zero-g; walking on a ladder answers at once.

### 🖥️ Interface and settings (#3783)

- **Switching windows** no longer opens the pause menu behind the death screen, a cutscene, a menu or the chat.
- The **Potato** preset no longer runs an extra upscaling pass unless you lower the 3D resolution yourself.
- **Story text size** also reaches the speaker's box, the reading frame, banners and the credits.
- **Inventory:** scrolling on a slot no longer picks it, only the left button drags, a gamepad tooltip closes with
  its menu; the **pinned recipe** counts what you wear, like the crafting menu.
- The **Interface** slider covers all interface sounds; a quiet ping marks a **new message line**; the F10 hint shows
  with *Reduced effects* too; "Reset this page" resets the 3D resolution; no homecoming accent after a death; the
  stamina colour follows the colour-vision setting; the suit's chest panel is back on the preview figures.

### 🐾 Creatures and villagers (#3784)

- A **Soundrak** (and a Schuppenhund) bites the **nearest** player — with two players it only ever bit one.
- **Only weapons startle villagers** (a drill or a mining beam no longer does); a crowd rests **12 seconds** after a
  fright; a villager on a walk stops and looks too.
- The voice sliders' preview plays one breath at a time.

### 🌍 What's new in fourteen languages

- The *What's new?* notes of 2026.11.21 are available in all twelve community languages (#3775).

## [2026.11.21] — 2026-11-18

The feel-and-fight release. **The game answers you now**: walking, jumping and flying feel tighter, every button
clicks, there are 62 new sounds and an **emote wheel**. **Space fights are flown, not sat out**: a **barrel roll**, a
**boost**, enemies that circle and charge a heavy shot, four new ship weapons and enemy shields. And eleven wishes of
one evening from a young tester: a new world mode **Hard Survival**, **blocks you can throw**, a **voice** for your
figure, startled villagers and more.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**, the **terrain generation at 45** and the
**network protocol at 12**. Every world gets all of it; Hard Survival is a mode for **new** worlds (an admin can
switch a running world with `/gamemode hard`).

### 🎮 Game feel (#3738–#3748)

- **On foot:** a walk that starts and stops crisply, a short grace after stepping off an edge and a jump that is
  remembered when pressed a moment too early, steps that glide instead of popping, a camera that follows softly, a
  held item that trails the view and dips on a landing, and a tiny hold when your blow lands.
- **The ship:** it reaches top speed in under half a second and comes to a stop instead of drifting forever, slides
  along what it touches, banks into a turn, and the chase camera follows softly.
- **Sound:** 62 new clips — several takes for mining, melee, the weapons, jumping and landing, placing by material,
  an interface set, five musical accents and a sound for every emote; three tension tracks for dangerous moments;
  the music ducks under speech; new **Ambience** and **Interface** volume sliders.
- **Interface:** a visible click on every menu button, tooltips on inventory slots, **drag and drop** with the mouse,
  windows that fade out, a **gear comparison**, a recipe you can **pin to the HUD**, **HUD off** with F10; new
  settings for resolution, monitor, pause on focus loss and 3D resolution, story text size and backdrop, signal
  colours for colour-vision deficiencies, run and crouch as a switch.
- **Figures:** an **emote wheel** (hold or tap **P**, nine emotes) — villagers wave back; flinch, fall, swimming and
  landing poses, eased legs, faces that blink and talk, contact shadows. New Codex article *Emotes and Body Language*.

### 🚀 Space combat that moves (#3753–#3761)

- **Barrel roll** — **Space** (gamepad A, touch ROLL; steer left or right first to pick the side). For a moment every
  enemy shot misses; nimble ships can roll more often.
- **Boost** — hold **Left Shift** while thrusting (gamepad L3, touch BOOST). Much faster until the charge is empty;
  it refills by itself. Two small bars above the speed readout show when both are ready.
- **Enemies circle** you instead of standing still, and cruisers and raiders **charge a heavy shot** with a clear
  warning — roll just before it fires. Their steady fire is lighter in return.
- **Four new ship weapons**, each with its blueprint: a homing **missile launcher**, a **scatter cannon** (up to three
  targets), an **ion pulse** (drops a shield and silences the target) and a **point-defence turret** that fires by
  itself. Ship Cannon I hits harder (20 → 28) — it was weaker than the free starter laser.
- **Shields:** cruisers, raiders and the elite UFO carry one; intact stations are protected; abandoned stations and
  wrecks lose blocks to combat weapons.
- **Two upgrade modules:** an afterburner (longer boost) and manoeuvring thrusters (roll sooner). Each ship class has
  its own weapon damage, boost and roll values and a fitting start weapon; the ship pane shows them.
- New Codex article *Space Combat*.

### 🧒 Eleven wishes of one evening (#3750–#3752, #3763–#3770)

- **Hard Survival — a fourth world mode** (Creative stays). Extremely many machines and robbers and hard hazards; in
  return oxygen and hunger run down slowly. If you die on foot, you do not wake up at your ship: you have **fallen**
  and watch — flying freely, unseen, touching nothing — until **another player brings you back with a medkit** at the
  place where you fell. Playing alone, you can start again at your ship after 60 seconds; if everybody has fallen,
  all start again at once.
- **Carry a block over your head and throw it.** With a block in your hand, **Q** lifts one block with both hands;
  the attack control throws it. A robot, a robber or a wild animal it hits is hurt by the material — earth a little
  (4), stone more (7), metal the most (10). Pets, villagers and players are never hit, and the block always lies
  where it landed, to pick up again.
- **A voice for your figure.** The character editor has a **pitch** and an **age** slider with three quick buttons
  (Low · Middle · High). Your figure breathes, strains and grunts in that voice, and other players hear a hit and a
  fall in it. Four new voice clips.
- **Startled villagers.** A shot or a weapon's swing next to NPCs makes the nearest raise their hands, open their
  mouth wide and say a funny line. Speech bubbles and the message line got a readable plate.
- **The first skin made by a player ships as a free template:** the *Green spacesuit*. Templates can carry a face now.
- **The Soundrak really strikes.** Its 3 damage a second vanished in the natural healing; it now bites in chunks
  (12 every 2 seconds) like the Schuppenhund.
- **Sneaking past sleeping animals** no longer wakes them.
- **Worn armour no longer flickers** on the back and the hips.
- **The pickaxe is held and swung like a pickaxe**, and blades rest tipped up instead of pointing into the screen.
- **The giant wrecks of one world are different ships** instead of the same one several times.
- **Station crew is called "Crew"**, not "Trader" — only those who trade are called traders.

### 🔧 Also

- The portal's legal-notice example shows the correct street name (#3772).

### ⚠️ Known limits

- The numbers of the feel pass, of space combat, of throwing and of Hard Survival are first values — tell us with
  **F1** what feels wrong.
- On a German keyboard the emote wheel sits on **P** on purpose (Y and Z swap places there).
- A fallen player is not marked in the player list, and the place of death has no map marker — a pulsing light and
  the message line show it.

## [2026.11.20] — 2026-11-17

The lab-symbols release. **The bio lab speaks in pictures now**: every effect has its own icon in the colour of its
family, every preparation carries a badge, and a new **Reactions** page fills in as you mix. Seven places where a
property the lab showed did not really act are fixed, and **samples can be traded**. The main menu gets a
**Feedback** button.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 17**, the **terrain generation at 45** and the
**network protocol at 12**. Every world gets the symbols, the fixes and sample trading.

### 🧪 The bio lab in pictures (#3717–#3721)

- **An icon for every effect**, in the colour of its family: **Movement** blue, **Protection & healing** red,
  **Strength & work** yellow, **Survival** green and **Senses** violet — on the HUD's effect rows, in the sample lists,
  on the cards and in the Codex. A **side effect wears the icon of the effect it undoes**, in amber.
- **A badge on every preparation** in the hotbar, the backpack, crates and the inventory: two preparations of one
  family share a colour.
- **Clearer cards** in the lab and the inventory: a **strength bar**, the traits as small chips, and changed values with
  their icons.
- **Three rules the lab always used are shown for the first time:** what a substance is *made of* and how it is
  steadiest, which *stabiliser* works against it, and what *fits how it lives*.
- **Reactions:** a new lab page (and a Codex chapter) with a chart of the eight substance groups. A field fills in once
  you have mixed two analysed samples of those two groups — and the rule then holds for every species of them.
- The Codex promised strengths "from I to XV" — it is I to V, as the label always showed.

### 🔧 Effects that act where you expect them (#3723–#3730, #3732)

- **Range** can only be changed on guns now. On a blade it never did anything — no good as a gain, free as a drawback.
- **The Mining effect** also counts on asteroids, derelicts and stations.
- **A second effect that finds no room** is now named to you instead of vanishing silently.
- **An equally strong preparation** keeps the longer remaining time instead of cutting the running effect short.
- **The Ressaw lamp no longer wipes out a night-sight preparation:** the preparation keeps counting down underneath and
  is back when the lamp goes off.
- **A fighting bandit lets go** of a player under a stealth preparation.
- **The hunter robot** fights with the values of the weapon it really carries, lab changes included.
- **A seedling from a trade or a crate** knows its species right away instead of reading "Seedling" until the next join.

### 🤝 Trading samples (#3731)

- The trade window has a new section **Your samples**: offer samples from your sample case like items. They move from
  case to case when both sides confirm — all or nothing, and only if there is room on both sides. What you have
  analysed stays yours.

### 💬 A Feedback button in the main menu (#3715, #3716)

- The **Community** row in the main menu starts with **Feedback** and opens the feedback form — until now only the
  feedback key (F1, F2 in the browser) opened it there. The form reminds you that you can send feedback while playing
  too, with a picture of what you see.
- The Community row now lines up with the buttons above it, and its website button reads **Website**.

## [2026.11.19] — 2026-11-16

The fresh-look release. **Every menu, the HUD and every editor got a new layout**: one way to go back, one main
button per screen, a **Continue** button on the main menu, *My worlds* with a picture of where you last played, and
editors that keep your work — **automatic drafts, undo, and Esc never closes an editor by accident**. The menu now shows
the **thunderbolt in front of a ringed planet with its moon**, sharp for the first time, under the game's official logo.
**Guardian giants** lie fallen on rocky worlds — and some of them wake up. Under water the **helmet lamp casts a cone**,
the seas are clearer, and Windows no longer asks about the firewall when you play alone.

ℹ️ **Compatibility:** a new decor block for old beds — the **save version rises to 17** (worlds are upgraded on first
open; older versions can no longer open them afterwards) and the **terrain generation rises to 45**: the guardian
giants, the old beds in ruins and wrecks and the crater around the Grand Technicians' giant come with new worlds;
existing worlds keep everything where it is. Every world gets the new menus, the HUD, the editors, the lamp under water
and the fixes. The **network protocol stays at version 12**.

### 🧭 One layout for every screen (#3662–#3674)

- **Main menu:** a **Continue** button with your last world, its mode, when you played it and a small picture of it;
  then Singleplayer, one **Multiplayer** entry and Editors. Settings, Credits and Quit sit in a smaller row, your
  player name in a chip at the top right, and a "What's new?" card beside the festival card.
- **Back is always the arrow at the top left.** The power icon now only means *Quit*, the bin means *Delete*.
- **My worlds:** your worlds on the left, the chosen world on the right with a **picture of where you last played**,
  its mode and playtime. A new world starts from mode cards that say what each mode does. **Open to friends** replaces
  the separate host screen.
- **Multiplayer:** one screen with three tabs — official worlds, join a server (with your **recently joined
  servers**), and host on your network.
- **Settings:** categories with icons, a description of every setting, "Reset this category", and a new choice for
  the controls line at the bottom right (short, full or off).
- **Console:** eight main tabs instead of sixteen; Missions, Journal and Achievements live under *Logbook*, Codex,
  Creatures and DataQubes under *Knowledge*, Character, Photos and Alliances under *Me*.
- **HUD:** VEGA speaks from the bottom left, and the opened chat docks in the same place instead of jumping across the
  screen. Messages appear at the top centre; the cards on the right stack neatly and no longer slide under each other.
  In space, hull and shield sit in the vitals panel.
- **Gamepad:** every dialog keeps the focus, B closes one layer at a time, and the first button is never *Back* or
  *Leave*. **Touch:** the touch controls and the HUD no longer cover each other, and every button is at least 44 px.

### ✏️ Editors that keep your work (#3687–#3696)

- **One frame for every editor:** Back, the title and "Not saved yet" at the top, undo and redo, load, new and one
  **Save** button that says where your work goes.
- **Automatic drafts:** leave an editor and the next time it asks *Continue your draft?*
- **Esc and B never close an editor by accident** — they close the open field or window first. Every delete asks first.
- **Undo everywhere:** the ship editor, the station and village editor, the texture, appearance, shape and tool
  editors. The village editor hides its developer parts behind **Advanced** and works with a gamepad now.
- The appearance editor looks the same in the menu and in the console.

### 🌍 The first thing you see (#3705, #3706)

- **A live scene from the game itself:** the **thunderbolt** in front of a varied world with clouds, a **ring** and a
  small **ice moon** — behind the title, the main menu, the loading screen and the intro film. Small computers draw it
  without the moon.
- **Sharp at last:** a blur meant for the pause menu was switched on behind the main menu and the intro all along.
- **The official logo** — the rocket and the lettering — on the title, the menu, the loading screen, the launcher, the
  installer and the browser loading page. Linux gets a loading window too.

### 🤖 Guardian giants (#3676–#3686)

- **Fallen giants** lie on about every third rocky planet (new worlds) — hunter robots as tall as towers, built from
  blocks. About one in four can **wake up**: its eye flickers, its lights come on, and it rises from its own blocks.
- **A boss fight:** stomps, a jump attack with a red landing ring, a visor laser you can hide from, thrown rocks, two
  Guardian robots it calls for help, and a rage phase. Leave, and it walks back and lies down again. Defeated, it gives
  every fighter a crate with guardian plates, a missing guardian blueprint or its **memory core**.
- **In VEGA's story:** the new chapter-4 mission **The Fallen Giant**, a Codex entry, the achievement **Guardian Giant
  Slayer**, ten new sounds and its own fight music.
- **The Sounders' Song:** the **Bridge Song** is played letter by letter with the next key glowing, a wrong tone no
  longer clears your melody, and the chamber and spindle hints are clearer.
- **Story scenes** play where they belong and no longer pile up: an overtaken scene is skipped (the Journal keeps it).

### 🌊 Under water and on the trains (#3656–#3660, #3697–#3702)

- **The helmet lamp casts a cone under water** (High preset), and drifting specks show its light on every preset.
- **Clearer seas:** ocean and rainbow-sea worlds let you see 30 m under water — in existing worlds too.
- **The Grand Technicians' giant** sits in a crater instead of a deep shaft, with remains of its robots around the tank.
- **Trains:** animals no longer climb into a halted wagon, a train stops and honks before a creature on the track
  (even a titan), and the benches are no longer under the window glass.
- **Giant wrecks in space** are marked *Wreck* instead of a screen-sized "Friendly" ring.
- The **Singer Statue** on Soaniri is now a light-blue Sounder with four arms, a golden microphone and the tablet with
  the note.

### 🐞 Fixes

- **No firewall question for singleplayer and joining** (#3707): the game's own server only listens on your computer.
  **Hosting** checks the firewall before the world starts and offers **Allow now** — it needs an administrator, so ask
  a grown-up (#3708).
- **Black screen after E at a station during a spacewalk** (Justus).
- **A story step skipped with a full backpack lost its item** — the Sounders' story could no longer go on (Justus).
- **Old beds in ruins and wrecks** look old and no longer work as a home or a place to rest (Justus' idea).
- **Browser games on a self-hosted server** over plain `http://` loaded nothing — fixed (22 crash reports).
- **Admin:** `/tp civ` finds the lost civilizations' sites (landing on the seabed), `/tp giantwreck` names the ships and
  boards the wrecks in space, `/giant guardian` (#3654, #3655).

Thanks to **Justus** for the guardian giants, the Sounders reports and the spacewalk bug, and to everyone who sent a
browser crash report.

## [2026.11.18] — 2026-11-15

The wonders release. **The school club's giant buildings** are here — eleven of them, from a leaning tower and an old
city gate to a castle the Soundis live in and a restaurant shaped like a burger. **Giant ship wrecks** lie crashed on
planets and drift in space: a carrier, a battleship, a cruise liner, a terraforming ark and an alien crystal squid.
**Lost civilizations** left their ruins behind: the Vanished People's Grand Technicians deep under the sea of one ocean
world, and the Labyrinth Builders' mazes on toxic and airless moons. New worlds also get **river valleys**, **villages
that grow along a road** with fields, gardens and animal pens, and **longer train lines** with departure boards. And
Lyxette's fish and landing-pad reports are done.

ℹ️ **Compatibility:** new blocks for the giant buildings and the lost civilizations — the **save version rises to 16**
(worlds are upgraded on first open; older versions can no longer open them afterwards) and the **terrain generation
rises to 43**: the new buildings, valleys and villages come with new worlds, existing worlds keep every building where it
is. Every world gets the giant wreck in its start system, the departure boards, the new fog and cloud colours and the
fixes. The **network protocol rises to version 12** — game and server must both be on 2026.11.18: the desktop game
updates itself at start, the browser is always current, and the official worlds are already updated.

### 🏛️ The school club's giant buildings (#3529–#3549, #3577)

- **Eleven giant buildings** from the school club's list: the **Leaning Tower**, the **Porta Nigra**, the
  **Portasseum**, the **Old Mine** with three levels of tunnels, the **Golden Bird Gate**, the **Eifelnyde** (an iron
  lattice tower on a stepped pyramid) and the **Suspension Bridge** stand as ruins on planets with air; the **Soundi
  Statue** and the **Blocks King** burger restaurant (with a burger keeper, on inhabited planets) stand intact.
- **Soaniri** always carries the **Castle of Soaniri** — a ruin the Soundis live in — and the **Singer Statue**, whose
  choir grows louder as you come closer.
- **Ruins that break like the real thing:** lattice towers lose their top, the bridge loses a piece of its span; the
  bridge only stands where it really spans water or a valley.
- **Protected buildings:** the three intact giants (the two statues and the Blocks King) cannot be mined or built over;
  every design now chooses **Auto**, **Protected** or **Open**, and admins may always build.
- **New blocks:** travertine, blackened sandstone, green copper and the burger's lettuce, tomato and sesame bun — all
  craftable at the workbench. Four new sound loops: the mine's drip, the arena's wind, the castle and the choir.
- **Editor:** a **Protection** choice in every *Use as* form, ruin zones with their own strength, the seat option and
  Codex descriptions.
- The Soundi Statue carries no letters — the Sounders write in sound, not in our alphabet.

### 🚀 Giant ship wrecks (#3605–#3627)

- **Five giant ships nobody can build** — up to 256 blocks a side, each one a wreck that looks different in every world:
  a **carrier** with a flight deck and hangars full of parked ships, a **battleship** built around one giant cannon you
  can walk through, a **cruise liner** with glass domes, pools and cabins, and the rarer **terraforming ark** (greenhouses
  with trees and a pond) and an alien **crystal squid**. Their crews got away safely long ago.
- **On planets** (new worlds): crashed on about every twentieth planet, airless moons included — with chests, a far
  silhouette, a map marker, a VEGA line, a Codex entry and a scan.
- **In space** (every world, old ones too): one drifts in the start system, rarely more elsewhere (world option **Giant
  ship wrecks**). Dock and board it like a derelict station — there is no air aboard, and falling out is a spacewalk.
- **Editor:** *Use as → Giant ship* with planet and space wreck previews.
- Also fixed: the free starter ship could be crafted.

### 🗿 Lost civilizations (#3638–#3649)

- **The Vanished People:** the **Grand Technicians** lived on one single ocean world in each galaxy — everything they
  left lies **under water**: a giant dwelling with a white eye, sunken cities, small ruins, a glowing red liquid, a wall
  picture and **air pockets** where you can catch your breath on the way down.
- **The Labyrinth Builders:** one to three **mazes** per galaxy on toxic or airless bodies — walls twenty blocks high,
  narrow and wide passages, a plaza in the middle and statues with big square heads.
- **Discovery:** a map marker, a new Codex group **Lost civilizations**, a scanner readout, VEGA lines and rumours from
  settlers on other worlds. 15 new blocks (glyph stones, dark sandstone, mural tiles, maze stones and more).
- Civilizations are **data**: a new people needs no code, and the structure editor opens and saves their buildings.
- **No admin view in singleplayer:** the pause menu's **Admin** button, **F8** and **Call an admin** are gone where you
  play alone.

### 🏘️ Grown settlements (#3583–#3602)

- **Villages that grow:** about half of the new villages grow along a road — street, green, round, crossroads and
  riverside villages; a quarter are ordered but lived in, a quarter keep the classic grid. Doors face the road, a path
  leads to every house, the market and the tavern stand at the square.
- **On slopes** every house gets its own terrace and the roads climb one block at a time — no more plinth walls.
- **Farms at the edge:** fields that regrow in about four minutes, gardens, greenhouses and **pens** with two or three
  tame animals that fill their crate with **eggs, milk or wool**. New: **fried egg**, **pancakes**, a **rug** and a bed
  from wool; the grocer sells eggs and milk.
- The corners between the houses keep their trees and are free to dig; houses, roads and farms stay protected.
- **The G.D.S. city grew:** an irregular outline, shifted districts, a wall with corner towers along it and a suburb
  outside every gate.

### 🏞️ Land that fits together (#3555–#3573)

- **River valleys:** the ground eases down toward every river — brooks, rivers and lakes get a floor and gentle slopes
  instead of a cut in the plain; lava rivers carve half as deep.
- **Better sites:** villages look for water, monuments for a hill, bandit camps for a hollow; every site's ground is
  levelled by the world itself, and trees, rocks and caves keep out of it.

### 🚆 Rail & sky (#3629–#3636)

- **Longer and more train lines** in new worlds: up to 2000 blocks (was 960), on more worlds; no more half-cut trees
  along the track. On a long line the public train runs faster.
- **Departure boards** at every stop of a public line: the destination and "Next train in 1:20", "Train is here" or
  "Train arriving".
- **Fog** takes the colour of the world's own mist instead of plain grey, and the **clouds on landing and take-off** are
  lit like the planet's sky — darker at night and in a storm.

### 🐟 Lyxette's reports (#3551, #3552, #3554)

- **"The thing with the fish doesn't quite work yet":** water life stays in its water — a fish under a walkway moves into
  the open water, a fish in a raised pond stays there, and a stranded fish no longer sleeps or wanders on land. A grown
  water clone is released into the water beside its bio tank.
- **"A bit impractical":** flying home without picking a pad now lands on your **Only me** pad first, then **Me +
  allies**, then **Everyone** — so the public pads stay free for the merchants.

### 🦌 Animals and performance (#3575, #3579–#3582)

- **Creatures live in their own biome again** in every world — before, more than half of them showed up in the wrong
  one.
- **Lighter on memory:** walking far on one planet no longer piles up memory; the browser frees long sounds after you
  travel to another place; the bundled server uses more workers on strong computers.
- Behind the scenes: the test matrix grew from 10 to 12 runners (#3650).

## [2026.11.17] — 2026-11-12

The builder release. **Room for giant buildings:** the school club's list of giant buildings — a leaning tower, a city gate,
a mine with caverns, a castle the Soundis live in, a burger restaurant — gets its framework: one giant per planet on about
every third, mostly as a ruin that falls apart differently on every planet, with hidden chests, animal dens, sounds and a
far silhouette. **Every building in the editor:** the structure editor can now generate every kind of building the game
places (26 of them), and in new worlds ruins collapse properly, wrecks are the real crashed ship and nothing is stamped
into anything else. **The admin view (F8):** who plays and where, an event log, direct chat, every report of the world,
and an invisible jump to any player — plus **Call an admin** for everyone. And Lyxette's train reports are done.

ℹ️ **Compatibility:** new blocks for the giant buildings — the **save version rises to 14** (worlds are upgraded on first
open; older versions can no longer open them afterwards) and the **terrain generation rises to 38**: the new building
rules apply to new worlds, existing worlds keep every building exactly where it is. The network protocol stays at
**version 11**, but game and server must be on the same version: the desktop game updates itself at start, and the
browser is always current.

### 🏛️ Giant buildings — the framework (#3483–#3500)

- **One giant per planet**, on about every third planet with air, never on asteroids; authored in the town editor
  (*Use as → Landmark*, a room of 256 blocks a side) and stored compactly.
- **Ruins that never look the same twice:** one shared ruin pass (crumbling, erosion, collapse, smashed glass, cave-ins,
  settling, rubble, overgrowth) driven by each planet's own seed; *keep* cells stay standing.
- **Inside:** hidden chests with fixed items or a loot table, animal dens that keep their pack, sounds that swell as you
  walk up, underground tunnels and caverns sealed against water and lava.
- **Seen from afar:** a coarse silhouette beyond the streamed chunks; tall buildings stream up to their top.
- **Discovery:** on the map within 80 blocks, a VEGA hint, scanning gives knowledge and a Codex entry.
- New blocks `mine_track`, `mine_cart`, `dripstone`, burger bun / patty / cheese; the `burger` meal. Three small samples
  ship for admins (`/landmark`); the school club's buildings follow as content.

### 🏗️ One way into the world for every building (#3510–#3524)

- **Every kind in the editor:** *Generate* now offers all 26 generators — settlements, ruins, cities, monuments, bandit
  camps, lodges, outposts, SPS labs, factories, rail stations and ruins, wrecks, text tablets, landmarks, the G.D.S. ruin,
  stations, derelicts, vaults, the unique sites, the Sounders' buildings, the guardian core, hunter camps — with their
  settings, a seed reroll and *intact / as in the world*; the result is editable.
- **Generator entries:** *Use as → Generator entry* puts a generator with its settings into the same pool as hand-built
  designs, with a weight.
- **Stamping panel and previews:** what happens when a design is placed (foundation, materials, furnishing, turning, ruin,
  chests, residents), plus turn, material and ruin previews; tools a target ignores are hidden.
- **Ship editor:** saved ships go to your user content and fly as traders and bandits in your worlds (crafting them stays
  off unless a server enables it).
- **New worlds (terrain generation 38):** fallen settlements, monuments, the buried G.D.S. ruin and SPS labs crumble with
  the shared ruin pass (nothing floats); settlement templates may turn and stand as ruins; chests, sounds and dens work in
  village and station designs; station designs resolve material placeholders; **wrecks are the real ship layout** —
  cockpit, cargo bay, open doors — and can still be repaired and claimed; one footprint registry keeps every building
  clear of every other.
- **Fixed in every world:** the guardian-core chamber was rebuilt on every server start; a second chest could appear
  after a reload; moved data cubes vanished; the number of camps, factories and villages, a village's size and whether
  it is a ruin, and the wreck's ship were re-rolled on every load — a new template could turn an inhabited village into a
  ruin. All of them are written down now.
- Placement numbers of 20 kinds live in `data/structure_types.json` (defaults = the old values).

### 🛡️ The admin view (#3502–#3509)

- **F8** or **Admin** in the pause menu: invisible, no damage, free flight; leaving returns you to where you started.
  No cheats needed.
- **Players:** everyone online on every planet — role, position, health, state; **Jump** (across planets too),
  **Follow**, **Chat**, **Silence**, **Kick**.
- **Log:** PvP defeats (world-wide), deaths with their cause, joins and leaves, reports, moderation, admin actions.
- **Chat:** write to a player directly; players answer with **/r** (no private messages between players).
- **Reports:** every report of the world — players, paint, forms, textures, the F1 title, and the new **Call an admin**
  (**/admin** text or the pause-menu button).
- On official hosted worlds the owner gets the view without invisibility, jump, follow or coordinates — child safety.

### 🚃 Lyxette's reports (#3471–#3478, #3480, #3481)

- Wagons have real bench seats, sleeper berths and a bar bench; standing up puts you into the aisle; you lie down in a
  berth; **E** talks to passengers aboard; sitting faces away from the backrest.
- No fish stuck in player floors; the gardener harvests pumpkins and tree fruit and works the fields around the base;
  blocks under see-through blocks no longer draw black.
- **Soft distance** is one switch for the texture softening and the blur — off gives the sharp far view back — and storms
  no longer smear it.

## [2026.11.16] — 2026-11-10

The ride-along release. **Ride on the giants:** land on a sky giant, a leviathan or a sandworm and it carries you
along — the colossus, the arachnids and the Soundrak shake you off after a few seconds, and all giants move smoothly
now. **Trains you can really use** (Lyxette's reports): your base's station may be 96 blocks from the foundation stone —
or anywhere along your chain of power relays — a station beside a village counts for the village and your base, trains
halt **centred** on the stop post, F puts you on the platform even a step higher, there is no "Stabilisiere Position"
pause any more, and you can **jump off a moving train** like in the Wild West. Seat, sleeper and bar wagons finally look
different. Also new: a gentle **soft distance** on worlds with air, and **Justus' story lines** moved to the black
screen with the planet name, where they belong.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13** and the **terrain generation stays at 36**, so your
worlds stay exactly as they are. The network protocol stays at **version 11**, but game and server must be on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🐋 Ride on the giants (#3466, #3467)

- **Ride along:** land on a giant's back — from a jetpack, a glider or a cliff — and it carries you: you move and turn
  with it, walk around on it and can even open the inventory up there.
- **Who carries you:** the **sky giant**, the **leviathan** and the **sandworm** let you stay as long as you like (when a
  sandworm or a leviathan dives, you drop off). The **colossus**, the **arachnids** and the **Soundrak** shake you off
  with a jolt after a few seconds — their backs are no hiding place from their own attacks.
- **Jumping off** a moving giant keeps most of its speed for a moment; a fall from high up hurts as anywhere.
- **Smooth giants:** giants far away moved in jerks — the sky giant most of all. They now get the same fine-grained
  movement updates as the animals near you, however far away they are.

### 🚉 Stations, getting off and jumping off (#3457, #3458, #3459, Lyxette's reports)

- **Bigger reach:** a station belongs to your base when it is within **96 blocks** of the foundation stone (was 48) — or
  within **24 blocks** of a **power relay** of your base's relay chain, so a large spaceport reaches its station.
- **Beside a village:** a station right next to a village counts for **both** — the village's people keep riding from
  it, and it is your base's station too, so visitors come by train.
- **Waiting on the platform:** you count as home for a visitor by train when you are near your base, near one of its
  relays, or waiting at its station.
- **Getting off:** **F** puts you on a real standing spot outside the door — on the ground or on a platform up to about
  a block higher than the wagon floor. **Walking into the door** of a halted train gets you out too. And the
  "Stabilisiere Position" pause after leaving a train is gone.
- **Wild-West jump-off:** walk out of the door — or press F — while the train runs, and you leap off with part of its
  speed and slide a few blocks. The jump itself never hurts.
- `/bump` reports now show, for every stop, the village and the base it belongs to, and for the nearest base its relays
  and the distances to the nearest station.

### 🚃 Trains halt centred, wagons look their part (#3463, #3464, Lyxette's report)

- **Centred halts:** a train on autopilot now halts **centred on the stop post**, whichever way it runs — put the post in
  the middle of your platform and the whole train stands beside it. Near the end of a line it stops just short of the
  end, so no wagon hangs past it.
- **Wagons that look their part:** the seat wagon has wooden benches along its walls, the sleeper glowing bunks two high,
  the bar wagon a wooden floor and its counter. (The furnishing had vanished into the wagon walls.) The aisle stays free,
  so you still walk through the train from wagon to wagon.

### 🌫️ Soft distance on worlds with air (#3461, #3462)

- **Calmer far away:** on worlds with air, distant block textures soften a little toward their colour inside the haze, so
  the far landscape stops flickering when you move — on every quality preset, in the browser too, together with
  *Distance haze & sun rays*.
- **Soft distance:** on Medium and up (not in the browser) the far part of the haze also gets a very slight blur — the
  mountains read as far away. It has its own switch, **Settings → Graphics → Soft distance**, and is off with
  *Reduced effects*.
- **Always sharp:** the sky, the sun, the stars, the moons and planets above you, rain and snow and the labels over
  creatures. Airless moons, asteroids and the crystal world stay crisp to the horizon.

### ⏳ The story where it belongs (#3460, Justus' idea)

- **Justus' story lines** now appear on the **black screen with the planet name** while a world starts — in place of
  "Loading world…": a new line every one and a half seconds, and "You awaken!" the moment the world is ready. Nothing
  waits for the story. Landings and stations still say "Loading world…" and "Entering station…".
- The loading-bar screen is back to a plain "Loading…"; in the browser the bar still creeps on while the world starts.

## [2026.11.15] — 2026-11-10

The rail-travel release. **Villagers ride the train now:** they travel between towns on the intercity line or on your
own line, sit in the wagons next to you, and friendly visitors arrive at your base's stop by train instead of appearing out
of nowhere (Lyxette's idea). **Trains got faster and smoother** — they accelerate gently, cruise faster on long legs (up
to 24 blocks per second), slow down for sharp bends and brake softly into every stop. Also new: **Soaniri's animals,
bugs and Sounders are light blue and light green everywhere**, wild animals stay out of villages, **Justus' story
lines** greet you in big letters on the loading screen, and **the Linux AppImage starts again**.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13** and the **terrain generation stays at 36**, so your
worlds stay exactly as they are. The network protocol stays at **version 11**, but game and server must be on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🚆 Villagers travel by train (#3445, #3446, #3447)

- **Passengers:** villagers can board a train while it waits at a stop, sit on a seat or stand in the aisle, and step off
  at their destination. Players always come first — sit on a villager's seat and it moves over.
- **Trips between towns:** now and then, by day, a villager without a job takes the train from its town to another town on
  the same line, visits the town square for a few minutes and rides home again. Works on the generated intercity line and
  on your own lines when a Rail Stop stands in or next to a town (or next to your base).
- **Visitors by train (Lyxette's idea):** when your base has a stop on a line to a town at least 150 blocks away, your
  visitors come from that town by train, step off at your stop, walk over to say hello and take the next train home.
  Without a train they still walk in as before.
- **Your settlers ride too:** your base's residents sometimes take the train to the connected town and come back.
- **"Villagers ride along" switch** on the Monorail cab panel (on by default) — turn it off and nobody new boards your train.
- **Safe by design:** if a train is stowed, a line is torn down or a trip takes too long, the villager simply goes home —
  never stuck, never lost, never twice. Vendors, guards and other villagers you look for stay at home.
- **For admins:** `/railtrip [town]` starts a trip now, `/guest` calls a visitor to your base; `/bump` reports now include the
  rail lines, trains and passengers.

### 🚄 Faster, smoother trains (#3444)

- **The three settings are top speeds now: 8, 16 and 24 blocks per second** (were 4, 8 and 12). New cabs start at 16.
- **Speed by distance:** a short hop in town stays gentle, a long leg between stops gets fast (the full 24 from about 150
  blocks on).
- **Smooth ride:** the train accelerates gently, slows down for sharp bends and steep hilltops and brakes softly into every
  stop — no more jolt or jump back at the platform. Gentle curves and gentle hills keep the full speed. A stop that a fast train can no longer reach gently is passed and the train halts at the
  next one.
- The cab panel shows the current speed.
- Fixed: an autopilot train told to go at a stop no longer stops again at the same stop right away.

### 💙💚 Soaniri in light blue and light green (#3448, #3449)

- **Every animal on Soaniri** wears light blue, aqua and mint now — the animals that are different on every world too, with
  fur and soft skin instead of crystal plates, and markings that stay blue and green. The Soundi stays exactly as it is.
- **The little critters** (butterflies, beetles and friends) are light blue and green on Soaniri as well.
- **Fixed:** the villagers of Mirun and the Eldest had human skin and settler clothes — they are real Sounders now, light
  blue and green with their woven sashes, and the Eldest is the tallest of them.

### 🏘️ No wild animals in villages (#3453)

- **Fixed:** wild animals could appear on the roofs of village houses and wander through the lanes. Land animals no longer
  spawn in villages and lodges and turn away at the edge of a town — hostile ones too, so towns are safe ground; birds may
  still fly over it. An animal that is already inside can always walk out. Your pets and companions still follow you into
  town.

### 🐧 The Linux AppImage starts again (#3451, #3452)

- **Fixed:** every Linux AppImage up to v2026.11.14 stopped at once with "Permission denied" — the launcher inside the
  AppImage had lost its execute bit during packaging. The release build now restores it and checks every program inside
  the finished AppImage before it ships. Thanks to Mathias (maTzko13), who sent the cause and the fix along with his report.

### ⏳ Story lines on the loading screen (#3450, Justus' idea)

- In the browser the loading bar no longer sits at 100 % while the world is still starting.
- While a world starts, big letters above the loading bar tell a tiny story: *The Sounders come and go… Humans travel into
  space… Settlements are built in space… Everything begins… Everything ends… You awaken!* — and "You awaken!" is always the
  last line before the game starts.

## [2026.11.14] — 2026-11-09

The every-language arcade release. **The arcade games now show their words in every language:** in Russian, Ukrainian,
Japanese, Korean and Chinese some words on the game screens were simply blank — among them the two buttons of the
Sounders' decoding game and the Alien Glyph Decoder's question. They are now drawn with the game's real font, and the German
words got their umlauts back.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13** and the **terrain generation stays at 36**, so your
worlds stay exactly as they are. The network protocol stays at **version 11**, but game and server must be on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🕹️ Arcade words in every language (#3382)

- **The words on the game screens use the real font now.** The arcade games drew some words with a tiny pixel font that
  only knows the letters A–Z — so in ru, uk, ja, ko and zh those words came out blank.
- **Fixed in:** the Sounders' decoding game ("word again", "letter again", the known letters, the round and the messages,
  the note names), the Alien Glyph Decoder (the question, the meanings, the countdown), Reactor Balance, Signal Tuner,
  Cargo Sorter and Asteroid Breaker.
- **German words keep their umlauts:** "ENTSCHLÜSSELUNG", "KÜHLUNG", "STABILITÄT", "QUALITÄT".
- Letters, symbols and numbers that belong to the puzzles themselves keep their pixel look.

## [2026.11.13] — 2026-11-08

The calm-home release. **Your home system is home again:** a world that started in a pirate haven no longer sends extra
drones and raiders at you there, and after the ending it is calm, as promised. **Ressaw stings the moment you touch it**,
and **a broken Ressaw block's Ressaw now flows out** across the floor and down over edges instead of appearing as a
fixed puddle. The melody bar is no longer hidden under VEGA's strip, the controls line fits on the screen, and the
"What's new?" dialog closes with "OK". Thank you, Justus, for the report from your home system!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13** and the **terrain generation stays at 36**, so your
worlds stay exactly as they are. The network protocol stays at **version 11**, but game and server must be on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🏠 Your home system is calm (#3436)

- **The system your world started in never counts as a pirate haven or an empty system.** A world starts on the first
  planet of its kind, and that is not always in the first star system — such a start could land in a pirate haven: three
  drones and raider ships at home from day one, and they stayed after the ending.
- **At home you now meet the usual two drones** before the ending, and **none after it**; no raider ships wait at home.
  The planets, stations and camps of your home system stay exactly as they are.
- **Drones flying around you at the moment of the win disappear at once** (outside pirate havens), like the machines on
  the planets always did.

### 🧪 Ressaw (#3432, #3433)

- **Ressaw stings from the first touch**, wading or diving — the 3-second grace is gone. The full diving suit still keeps
  it out, and the "environmental hazards off" switch and Sandbox still protect you.
- **A broken Ressaw block's Ressaw flows out:** it spreads across the floor and falls down over edges and through holes,
  a few cells at most, and then stays. The Ressaw pools of the ruins stay still.

### 🎵 HUD and menus (#3430, #3431, #3434, #3435)

- **The melody bar is no longer hidden under VEGA's strip:** while it is open, VEGA's objective chip and the slot-action
  badge step aside, so the round counter, the tones and the Stop button are fully visible again.
- **The controls line fits on the screen** in every language; under the melody bar it leaves out the hotbar part.
- **"What's new?" closes with "OK"** instead of "Back".
- **The System Check box in the main menu** is as wide as the menu below it.

## [2026.11.12] — 2026-11-08

The light-blue release. **Soaniri, the Sounders' home world, is now light blue and light green** — the Soundraks, the
Soundelings, the Sounders, the chime moss and every singing plant — and its plants stay green through autumn. **The
Soundraks are dangerous from the start:** they scream a warning, then they attack. **Your ship no longer flies through
asteroids** — it stops at the rock and slides along. On Soaniri you **no longer get set back** when you walk into a singing
plant, **skipping parts of the Sounders' story no longer leaves you stuck**, and **the melody bar spells ORNEMIS for you**,
two notes per letter. Thank you, Justus, for your reports from Soaniri!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13** and the **terrain generation stays at 36**, so your
worlds stay exactly as they are (the new colours show everywhere at once). The network protocol stays at **version 11**,
but game and server must be on the same version: the desktop game updates itself at start, and the browser is always
current.

### 🎨 A light-blue and light-green Soaniri (#3423)

- **The creatures:** the Soundraks are light blue with a mint belly, the Soundelings come in six light-blue and
  light-green pastels, the Sounders wear light blues and greens with deeper sashes, and the Qualis glow aqua-mint.
- **The plants:** the chime moss is light green with aqua clumps; the chime reeds, bell blooms, harp vines and echo
  flowers have light-green stalks and leaves with light-blue bells, tips and strands.
- **The wild plants** on Soaniri pick light greens and **stay green in autumn and winter** — the red reeds in the report
  were autumn colouring random plants.

### 😱 The Soundraks are dangerous (#3424)

- **From the start, on every world:** a Soundrak that notices you within about 11 blocks screams a warning. Still that
  close 2.5 seconds later, it charges and bites.
- **Back away and it lets you go.** In Peaceful and Creative it only screams.
- The calm disc, the quiet steps of the obsidian set and the Resonance Blaster calm it as before. The scan and VEGA warn
  you, and the planet overview rates Soaniri's animals as dangerous.
- The Soundis, Soundelings and Sounders stay friendly.

### 🎵 The Sounders' story without dead ends (#3425, #3426)

- **Skipping a part hands you what you would have found:** the Song Spindle and the first Song Disc, the later discs,
  the blueprints, a Resonance Blaster and the obsidian chest piece, and the note letters of the discs you skipped — each
  once, and only while the story is still ahead of you. A save that is already stuck heals the next time you join.
- **A wrong disc on the spindle:** VEGA tells you which disc the story needs, and where to look when you don't have it.
- **The melody bar spells the song:** for the Song of Return and the Bridge Song it shows every letter with its two notes
  (`O = F E · R = G D · …`) and lights up the letter you are at. The story texts now say clearly that every letter is
  **two** notes.

### 🚀 Rocks you cannot fly through (#3420)

- **Your ship stops at the surface** of asteroids, debris fragments and the wreck and slides along it instead of flying
  into the rock.
- **Ram damage counts how fast you hit the real surface** of the rock; there is no ram while you are out on a spacewalk.

### 🐛 Fixes

- **No more set-backs on Soaniri** (#3422): walking into a chime reed, bell bloom, harp vine or echo flower snapped you
  back to your last safe spot — the game thought you were stuck in a wall. Open phase doors and switched-off force fields
  did the same; both are fixed too.

### 🛠️ For admins

- **`/ressaw`** (#3421) takes you inside the nearest buried G.D.S. ruin on any planet; `/ressaw 2` goes to the second
  nearest, `/ressaw list` lists them. It needs cheats on; worlds created before terrain generation 35 have none.

## [2026.11.11] — 2026-11-08

The conversation release. **Now you can really talk WITH your hunter robot**: ask it how it is, let it tell you something,
or let it ask *you* — it remembers your answers and comes back to them later. You can also tell it to wait or to follow
you. **Rune stones now stand in small shrine ruins** with an altar in the middle, a full ring of eight is a singing shrine
of its own, and VEGA shows you the way to the next one. **The Ressaw lamp finally turns night into day** for whoever wears
it, with the moon and the stars still in the sky. After a hyperspace jump, **stations, asteroids and wrecks look right
again**. Thank you, Justus, for fourteen reports in one morning!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13**. The **terrain generation rises to 36**: only worlds
you create from now on get the rune shrines, your existing worlds stay exactly as they are. The network protocol stays at
**version 11**, but game and server must be on the same version: the desktop game updates itself at start, and the
browser is always current.

### 🤖 Talk with your robot (#3405–#3408)

- **Press [Use] at your own robot** and a small conversation opens, like with the people in villages and stations: its
  name in its light blue, a greeting, and four answers to pick (click, or the keys **1**–**4**).
- **How are you?** — it tells you how it feels right now: after a fight, when you are hurt, with the weapon or jetpack you
  gave it, at night, in a storm, on a cold, hot, poisonous or windy world, out on an airless asteroid, or with your pets
  around.
- **Tell me something!** — its own stories: about the old network, its brothers, the humans … every one once before any
  comes again.
- **Ask me something!** — now the robot asks *you*: "What is a song?", "May I stay with you?" and four more. You pick one of
  three answers, it reacts to exactly that answer — and **it remembers it**. Later it tells you what it made of your answer.
- **Wait here! / Follow me!** — it stays on its spot (until you travel to another world) or follows you again.
- While you talk it stands still; walk away and the conversation closes.

### 🗿 Rune shrines and the way to the singing shrines (#3415, #3416)

- **Rune stones come in small shrine ruins** (new worlds): a worn floor of ancient bricks, an altar in the middle, a ring
  of rune stones around it, broken pillars, sometimes an arch and a data cache. You find one about every 150 blocks.
- **A full ring of eight stones is a singing shrine** — the Sounders' story accepts it wherever the Shrine of the Eight
  Voices is asked for. The story now speaks of *singing shrines*; the Shrine of the Eight Voices is the oldest and biggest.
- **VEGA shows the way:** the shrine steps mark the nearest complete rune shrine on your world. Without one, VEGA names the
  world and the system of the Shrine of the Eight Voices, sets your flight target once you are in its system and marks it
  on its world. If you cannot reach it, the story lets you use a ring of rune stones instead.
- **Every Sounders marker comes at once** instead of after six minutes — "I marked it" is now true when VEGA says it.
- Titas, Valuma and KuBa-W keep their lone rune stones.

### 🔦 The Ressaw lamp turns night into day (#3414)

- With the Ressaw lamp on, **the world around you looks like day**: the ground, the sky, the fog, the clouds and every
  creature are lit — as promised when the lamp came.
- **The moon and the stars stay** in the sky (they even shine a little brighter), and only you see the daylight; other
  players see your lamp's beam as before. The night-sight potion from the bio lab works the same way.

### 🚀 After a jump: stations, asteroids and wrecks (#3409, #3410)

- **After a hyperspace jump (or a wormhole) everything looks right again:** stations showed an old placeholder model,
  asteroids were invisible (you could scan them, but not hit them), and the system's wreck was a brown box — until you
  landed and launched again. Since September every jump in flight did that.
- **The wreck's scan card says what it is:** "Wreck · Lavoo — break it down with the mining laser to salvage it" plus its
  contents.

### 🐛 Fixes

- **The knees bend the right way** (#3412): sitting, crouching and walking, the shins folded forward. Now they bend back
  like real knees, and a crouching figure stands on the floor.
- **No more English in a German game** (#3411): "Boarded …", the rules line after joining and the "Hyperjump → …" /
  "Arriving at …" lines are translated.
- **Bug reports (F1)** say whether machines may fly around in space at your place, and why (#3413).

## [2026.11.10] — 2026-11-08

The talking-robot release. **The hunter robot you build from the Guardian core's heart now talks** — press **[Use]** at
it and it tells you what it remembers, misses its brothers, asks you funny questions, chats with VEGA and sometimes speaks
up on its own. You can **give it a weapon it fights with** and **a jetpack, so it follows you up any cliff** (just no
armour — that was the wish). The finale's last scene now plays right where you win the argument duel, the machines that
are left behave the way the ending says, and admins can finally type every test command — `/festival` included, the way
to try the Advent calendar early. Companions no longer get stuck in the ship's floor after a landing, and the figure's
forearms bend the right way. Thank you, Justus, for six reports in one evening!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 13**, and the terrain generation stays at **35**. Your
worlds open as they are. The network protocol stays at **version 11**, but game and server must be on the same version:
the desktop game updates itself at start, and the browser is always current.

### 🤖 Your robot talks — and gets upgrades (#3394–#3396, #3398, #3399)

- **Talk to it:** aim at your own robot and press **[Use]**. It answers in VEGA's window under **its own name** (in its
  light blue): it is sorry for what the old network did to the SPS, it misses the scan drones, guardians, tank spiders
  and hunters, and it asks you things — what a song is, why people build houses, what dreams are.
- **VEGA and the robot talk to each other:** every now and then VEGA asks it a question and it answers.
- **It speaks up by itself:** now and then, while it follows you and nothing attacks, it says something on its own. These
  lines are quiet together with VEGA's hints.
- **Give it a weapon:** hold a weapon (a pistol, a blaster, a sword, gloves …) and press **[Use]** at your robot. It
  carries the weapon in its hand and fights with it — stronger and with the weapon's reach. A second weapon swaps the
  first one back into your backpack.
- **Give it a jetpack:** hold a jetpack and press **[Use]** at it. From now on it flies after you when you climb a cliff,
  jump up a roof or fly with your own jetpack, and walks again when it lands.
- **Take it back** any time in the robot's entry of the **Creatures** tab; switching the robot off or a knock-out gives the
  gear back too. Nothing gets lost.

### 🎬 The Guardian finale's last scene (#3386–#3388)

- **The stand-down plays where you win.** After the argument duel the closing scene waited for you to be back at your
  ship — 24 blocks above the core chamber — and looked like it never came. Now it plays right there in the chamber as
  soon as no machine is close. If something still holds it back, VEGA says once: "I have something important to show
  you — as soon as you are safe."
- **The words match what happens:** after the win only a few stray machines still roam (that is the plan, the galaxy gets
  calmer, not empty) — the closing lines now say so instead of promising that every machine stands down.
- Bug reports (**F1**) now carry the state of the world's story and which story scenes you have seen, so a report like
  "the cutscene did not come" can be answered right away.

### 🛠 Admin commands (#3389–#3393)

- **`/festival` works in the chat now** (it went out as a plain chat line before): `/festival christmas` switches
  Christmas on for the world — with the **Advent calendar**, every door open — `/festival halloween`, `/festival hanami` …
  work the same way, `/festival` alone says what is on and `/festival calendar` goes back to the real date. `/shapewipe`
  works too.
- **`/help admin` lists every command** now: the creature summons (`/arachnid`, `/biped`, `/hound`), `/creatures`,
  `/basewalls`, `/ai`, the wipe commands for published paintings, textures and shapes, and the full forms of `/settime`,
  `/setweather` and `/cutscene`. Plain `/help` names `/mute`, `/unmute` and the report helpers. A new test makes sure no
  command can go missing from the chat or the help again.
- **`/gotocore`** now really drops you next to the Guardian core, and **`/sounders tower`** really stands you on the
  Choir Tower — both only moved you on the server before.
- **`/tp ancient`** takes you to a buried G.D.S. ruin.

### 🐛 Fixes

- **Companions no longer stand in the ship's floor after a landing** (#3397): your robot (and every pet that follows you)
  now waits beside the ship.
- **The forearms bend forward** (#3401): standing, walking, sitting, on a ladder and in a punch the forearms bent
  backwards — most visible on the big figure of the character editors.

## [2026.11.9] — 2026-11-07

The singing-stones release. **A second story runs next to VEGA's: The Sounders' Song** — the notes on the old rune stones
are the script of a vanished music people, and a trail of melodies, Song Discs and Echoes leads to their hidden home world,
where a little **Soundi** joins you. Our school club brought a whole wave of ideas: an **Advent calendar** with a Christmas
skin, HUD lights and **Rudolpho**, an alien reindeer with a glowing nose; a **HUD frame** you design yourself; Jafar's
asteroid **KuBa-W** with three huge stone tablets and the **Schuppenhund**, a scaly hound of the dry worlds. Justus' ideas
dug up **buried G.D.S. ruins flooded with glowing Ressaw** and let you **run** — with one stamina for running and climbing.
And Milan's report made the respawn screen hold you still. Thank you, Justus, Jafar, Ben, Milan, Theo and the whole school
club!

ℹ️ **Compatibility:** new blocks — the **save version goes from 11 to 13**. Your worlds are converted on the first load,
automatically; after that, don't open them with an older version again. The terrain generation goes from **32 to 35**:
only **new worlds** get KuBa-W, the Schuppenhund and the buried ruins — your existing worlds never change. The Sounders'
Song plays in existing worlds too. The network protocol stays at **version 11**, but game and server must be on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🎵 The Sounders' Song — a second story (#3344–#3368)

- **It starts at a rune stone:** aim at one of the stones with painted notes (monuments, ruins, the Singing Shrine) and
  press **[Use]** — it sings a word. Rune stones always sing; with the story running, every word goes into the new
  **Song Archive** in your Journal. You can start the story early in the Journal or switch it off there, and a new world
  can leave it out (**Stories → Side stories**). VEGA tells it, for every player on their own.
- **Eight chapters:** answer the **Singing Shrine** by playing its tunes back, decode **Song Discs** on a **Song Spindle**
  in a real note alphabet (two tones make a letter), build the Sounders' hidden blueprints, question the four **Echoes**
  with melodies, play the **Song of Return** — and a hidden star system appears on your star chart. Land on **Soaniri**,
  meet the Eldest in the village of Mirun, help Roll and the Young Voices at the Choir Tower and sing the **Bridge Song**.
  No fight anywhere, and a wrong note never punishes you.
- **The reward:** win a **Soundi** in a sing duel — you name it ("Muffin" is the suggestion) and it travels with you.
- **New things:** the **Resonance Blaster** pushes and stuns with sound and opens sound chambers under the old
  monuments; **obsidian armour** walks quietly and takes a Song Disc in the chest socket (hear the Echoes, calm wild
  Soundraks, or glow softly); the **melody bar** (keys 1–8, gamepad and touch) and two new voices for the melody block —
  a Sounder voice and a Sounder choir.
- **A new world, Soaniri:** chime moss meadows, singing plants that answer your melodies, the ruin city Ornasa, and new
  creatures: Soundis, Soundraks, the nocturnal Qualis and the Soundelings, who carry light into the dark.
- **Several companions:** pick who follows you. The others stay home or wait on board, and the **Creatures** tab shows them.
- 16 new scenes, new sounds and music, and two Codex articles without spoilers. Admins test it with `/sounders`.
- The lore, the creatures and the names come from Marcel, Justus and the school club (the Sounder sketches by Theo and a
  classmate).

### 🎄 The Advent calendar and your own HUD frame (#3314–#3323)

- **An Advent calendar** for everyone who celebrates Christmas: from 1 December, one door a day at your own midnight. It
  **waits** — missed doors stay open until 6 January, with no streak. The doors hold materials (different for every
  player, so you can trade) and three specials: **door 6** a Christmas skin, **door 12** Christmas lights for your HUD,
  **door 24** the star bell that brings **Rudolpho** — an alien reindeer with branching antlers and a red nose that
  lights up caves. Open it from the Character tab.
- **Design a HUD frame:** the character editor now switches between "Character" and "HUD frame". The frame sits around
  your view in first person, third person and space flight. You can submit skins and frames right from the editor.
- An idea from Ben of the school club.

### 🏚️ Buried G.D.S. ruins flooded with Ressaw (#3333–#3343)

- Justus' "Old Cities": **underground ruins of purple and red metal** under the G.D.S. city and, rarely, under a vent
  tower on other worlds — flooded with **Ressaw**, a glowing liquid that burns after a few seconds. Ressaw blocks crack
  and leak when you come close.
- Crates hold the four pieces of the **Ressaw diving suit** (the full set protects you in Ressaw) and **G.D.S. logs**
  that tell what happened. There is **Ressaw crystal ore**, a **Ressaw drill** stronger than the diamond drill, a
  **Ressaw lamp** that turns night into day, and **Ressaw conduits** that let a crystal net grow to 512 cells.
- New worlds only (terrain generation 35).

### 🏃 Running and stamina (#3373–#3377)

- Hold **Left Shift** to **run** at one and a half times your walking speed for about 8 seconds. Running and wall
  climbing share **one stamina**, shown as a small bar under the crosshair while it is not full. It comes back slowly
  at rest; when it runs out you simply walk on — nothing hurts, and running costs no food.
- On a gamepad, click the left stick while moving; on touch screens there is a **RUN** button. Justus' idea.

### 🪨 KuBa-W — Jafar's asteroid (#3306–#3313, #3330)

- Jafar from our school club designed a **small asteroid with air to breathe**, a pale-green sky, meadows and many
  animals. It exists **exactly once in every new galaxy** and has two landing pads and **three huge stone tablets**:
  "KuBa West Trier", "JuMaVe Games" and the initials of everyone in the club. The tablets cannot be destroyed, and you
  can scan them.
- The "Exotic worlds" option no longer rounds the rarest landmarks away on "Very rare".

### 🐕 The Schuppenhund (#3325–#3329)

- Jafar's second idea: a **scaly hound** with upright ears, a mouth full of teeth and three claws on every foot. It
  lives alone on dry worlds (deserts, savannas, salt flats and more), barks, charges from close by and bites hard —
  but it is a little slower than you, so walking away and hiding still work. VEGA warns you once. New worlds only.

### 🛟 The respawn screen holds you still (#3369–#3371)

- Milan found it: with a home spawn set, the screen that asks where to come back let the mouse turn the camera, and a
  click on its buttons also mined the block under the crosshair. Now your body stays completely still until you choose,
  and the server ignores anything a waiting body tries to do.
- Milan joins the credits — for this report and for the backstory written together with Justus.

## [2026.11.8] — 2026-11-07

The fog-and-robot release. **Every world now has a mist of its own** — fog drifts in wisps, you can climb a peak into the
clouds and look down on a sea of clouds, and geysers, vents and volcanoes give off **real smoke and steam**. Justus' ideas
came true: **guardian armour, a robber disguise and flower jewellery** that gets you a discount at traders, a **reward crate
after the finale** and a **friendly hunter robot** that follows you to every world. Ben's reports fixed the **ship that floated
after a re-join** and made **every cube material shapeable** — wooden stairs included. New desktop installs **pick their
graphics preset on their own**, and the **lift explains how it is built**. Thank you, Justus and Ben, for the ideas and reports!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 11**, the terrain generation at **32** and the network
protocol at **version 11** (the new fog values and the trader discount are additive). Saves gain two columns for
owner-locked crates on the first load, automatically. As always, keep game and server on the same version: the desktop
game updates itself at start, and the browser is always current.

### 🌫️ Fog, clouds and smoke (#3269–#3277)

- **A mist of each world's own:** how much mist there is, its colour, how wispy it is and how often fog comes are decided
  by the world itself. About four in ten worlds have white or grey mist, the others a tint of their planet family — always
  bright. Gas giants are always hazy, in amber, rose, lilac or teal.
- **Fog wisps:** the ground fog drifts with the wind in banks and gaps instead of hanging like an even veil.
- **Cloud fog on high peaks:** climb a mountain into the cloud layer and you stand in the clouds, seeing 15 to 40 metres.
  On a clear day there is none, with clouds it is patchy, in rain, storm or fog it is closed. From above you look down on
  a **sea of clouds** (Medium and up, desktop).
- **Fog banks in the air:** large soft banks float over the valley floors and drift with the wind (not in the browser
  and not on Potato).
- **The weather's own colours:** fog, dust storms, sand storms and ion storms now really tint the haze — before, their
  colours never arrived. Festival fog tints the mist, and cloud shadows now drift with the wind instead of against it.
- **Real smoke:** soft puffs lit by the sun, warm at first and cooling as they rise — campfires too.
- **Geysers and vents** steam all the time and erupt at random every 8 to 40 seconds: water vents throw droplets,
  volcanic vents ash and embers, with a hiss you can hear. A geyser no longer leaks memory with every eruption.
- **Volcanoes smoke:** a tall column, bent by the wind, rises from every crater and can be seen from far away.
- Three new switches under **Settings → Graphics → Atmosphere effects**: "Fog wisps drifting in the wind", "Cloud fog on
  high peaks" and "Fog banks in the air".
- Gameplay: how often fog comes now differs from world to world, and "summits are wetter" starts at the cloud layer.

### 🤖 Justus' ideas: guardian gear, a robot friend and more (#3288–#3295)

- **Guardian gear:** scan drones, guardian robots, hunters and tank spiders drop **Guardian Plates**. From them you build
  the **Guardian Armour** (helmet, chest plate and leg plates — as strong as titanium, with red lights), the **Guardian
  Sword** with a red hologram blade, and the **Guardian Laser Drill**, a thin red laser that takes blocks apart one by one.
- **Robber disguise:** robbers drop **Robber Cloth** — sew a **Robber Mask** and a **Robber Jacket**. Wear both, and a lone
  robber looks you over and walks on.
- **Flower jewellery:** bellflowers give a **Blue Blossom**. Weave a **Flower Wreath** (10 % off at traders) and **Flower
  Bracelets** (15 %, 25 % together with the wreath). The discount works for your allies and crew within 32 metres too;
  the trader shows it. Two trade loops that made money out of nothing are closed (copper ↔ silicate, meat ↔ iron).
- **A reward for the finale:** shut down the Guardian core and a crate with a **Robot Core** appears next to every player
  of the world — only you can open it. Players who are offline get theirs on their next visit.
- **Your own hunter robot:** the Robot Core and some titanium ore become a **Hunter Robot** at the workshop — a friendly
  companion with light-blue lights. It follows you to every world, helps against machines and wild beasts, never needs
  food and never attacks players or settlers. If it is knocked out, its parts wait in a crate only you can open.
- **Guardian UFOs:** Justus asked whether the UFOs are aliens. They are machines of the old exploration network that the
  Guardian core turned into hunters — the world option and the Codex now call them **Guardian UFOs**.
- **Rune stones in the colours of their biome:** rune stones (with Justus' own music-note design) and ancient bricks take
  one of eight palettes from the biome they stand in, and a monument's rune glow follows them.

### 🧱 Ben's reports: the floating ship and wooden stairs (#3286, #3287)

- **The ship no longer floats:** a staircase built right beside the parked ship lifted it five blocks into the air on the
  next join. The ship now only looks at the ground under its own hull. Ships that already float sink back on the next load.
- **Every cube material takes a form:** wooden planks, logs and plant stems, the metal blocks, wall and scrap blocks, ice,
  obsidian and the rest of the terrain — and glass, which stays see-through as stairs, ramps or any other form.

### 🎚️ The graphics preset sets itself (#3279–#3284)

- A **new desktop install** starts on Medium and measures how fast your computer is, like the browser already did. It
  reads the graphics card's own frame time. **High** comes only after the game has measured a real world on Medium on
  the same graphics card, and it switches at the next start, never during play. Existing installs keep their preset, and
  picking a preset by hand ends the measuring for good. On battery or without a real graphics card it never steps up.
- If a world runs below 25 frames per second for half a minute, a hint says once per session that a lower preset or a
  shorter view distance helps — it never changes a setting by itself.
- A settings file lost in a crash is now restored from its backup instead of starting from scratch.

### 🛗 The lift explains how it is built (#3297–#3302)

- The rule was explained nowhere: the platform rests **on top of** the lift motor. For a level entry, dig a 3×3 pit one
  block deep and set the motor into the middle of its floor; every lift stop stands at least two blocks higher than the
  motor. The manual, the item texts, VEGA's hints and the Codex (with a new picture) now say so.
- The game tells you when something is off: a motor set on the ground (the platform would be a step or two too high),
  a lift stop that stands too low, or a lift that has only its bottom floor so far.

## [2026.11.7] — 2026-11-06

The dark-caves release. **Caves, dug tunnels and nights are dark again** — take the suit lamp or a torch; tree shade and
houses keep their look, and a new setting helps if it is too dark. The **chat opens as a big window** in the middle of the
screen. **Ships, towns, stations and skins can be submitted** from the editors, just like textures. **Rail pylons link
straight across the planet's seam**, a **penned pet stays in its pen**, the **landing and lift-off scenes never put the camera
inside buildings**, the **world list opens at once** even with hundreds of worlds, the loading screen **says what the world
is doing**, and **every editor text fits** in all 14 languages. Thank you, Lyxette, for the reports!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 11**, the terrain generation at **32** and the network
protocol at **version 11**. The light of covered places is re-baked on load (nothing in your save changes). As always, keep
game and server on the same version: the desktop game updates itself at start, and the browser is always current.

### 🌑 Dark caves, tunnels and nights (#3265)

- **Underground is dark:** a tunnel you dig or a cave you walk into used to be lit like the shade under a tree — every
  place up to six blocks under the surface got the same light. Now only the nearest opening lets light in: it fades over
  the first eight blocks from a cave mouth, and deeper inside it is dark — never pitch black, outlines stay faintly
  visible. The suit lamp, torches and glowing cave plants light it up.
- **The eyes adapt less:** the automatic eye adaptation used to brighten every dark scene almost back to dusk. Underground
  it now helps only a little and slowly (about five seconds), at night above ground even less — nights are darker and
  feel like night. Tree shade and houses by day look as before.
- **Creatures and players** in a cave or at night no longer glow as if in daylight; cave water and glass no longer mirror
  the noon sky; a lit camp in a cave stays cosy, and your own base stays dimly cosy without lamps.
- **New setting "Visibility in the dark"** (Settings → Graphics) for anyone who finds it too dark.
- **VEGA** reminds you of the lamp and torches from three blocks of rock overhead.

### 💬 A big chat window (#3264)

- Press **Enter** and the chat opens as a large, half-transparent window in the middle of the screen — twice as wide,
  with 200 lines of history, a scrollbar and a "New messages ↓" marker. After a command like `/help` it stays open so you
  can read the answer; **Esc** closes it.
- While it is closed, new messages still appear in the small strip on the left. The window makes room for VEGA when she
  speaks, and with a gamepad it sits above the on-screen keyboard.

### 🚀 Submit ships, towns, stations and skins (#3262)

- The **Ship Editor**, the **Station Editor**, the **Town Editor** and the **Avatar Designer** have a **Submit** button, like the
  texture editor: your creation goes to the developers with a preview picture; after a review it can come into the game
  for everyone. Everything is checked by a person first, and you choose whether your nickname is shown.
- The avatar export now keeps your face and body paint; editor texts no longer tell you to run developer tools.

### 🚆 Rails and fences (#3256, #3257)

- **Straight pylon lines across the planet's seam** — where the world wraps around — reported "too sharp" and refused
  to link (Lyxette). Fixed, including the train's path over the seam.
- A new pylon now also links to the **nearest free line end** when it cannot link to the one you placed last — fill
  gaps, extend the other end. When nothing is in range, the game tells you to use the **Rail Linker**.
- **Energy fence:** the texts now explain it properly — a gapless ring, edge to edge, one block high is enough, no
  power needed, an energy gate as the entrance. Your **own pet stays in its pen** instead of jumping after you.

### 🎬 Landing and lift-off between buildings (#3258)

- On a pad between buildings, the cinematic camera could end up inside a wall and everything around the ship vanished.
  The scenes now check every camera spot and path against the blocks first, pick a free one (also high above the roofs),
  and switch to the **cockpit view** for exactly the part where buildings are in the way.

### ⏳ Faster start (#3259, #3260, #3261)

- **Singleplayer** opens the world list at once, even with hundreds of saved worlds (it used to freeze the menu for
  seconds); while the list is read, "Loading worlds…" spins.
- The **loading screen says what the world is doing** — "Searching for landing sites…", "Building settlements…",
  "Settlers are moving in…" — and the game prepares its graphics while the world is being built.

### 🔤 Editor texts that fit (#3263)

- No button text in the editors is cut, broken mid-word or squeezed to tiny letters any more — in all 14 languages. The
  texture editor's tools sit three to a row, the town editor's values have room, hints wrap, and default names and
  error lines are translated.

## [2026.11.6] — 2026-11-06

The sound-and-light release. **Every sound is levelled and mixed anew**: animals rustle, call to each other and fall
silent in a storm, your steps follow your pace, the ship hums like a place, flight roars in layers, and space sounds like
space. The **suit lamp is a real light** now — a calm LED beam that fades with distance, glints on wet rock, shows its beam
in fog and lights up the other players' lamps too. **Lifts reach 256 blocks** — a space elevator — and ride smoothly.
**Clouds no longer jump**, gales blow real grit, many ranges grew from 48 to 64 blocks, and a long list of server fixes
makes reconnects, trades, crates and public worlds safer. Thank you, Lyxette and Justus, for the reports!

ℹ️ **Compatibility:** no new blocks — the **save version stays at 11**, the terrain generation at **32** and the network
protocol at **version 11**. Server messages now carry their ranges as numbers, so a new game on an older self-hosted
server shows a raw `{name}` in four messages. As always, keep game and server on the same version: the desktop game
updates itself at start, and the browser is always current.

### 🔊 Sounds that make the world feel alive (#3237–#3249)

- **Levelled and mixed:** every sound effect is levelled to its kind, so mining stone, the scrap pistol, a landing or
  drizzle are no longer near-silent next to loud neighbours. The master volume no longer counts twice, and the flight
  engine follows the **Effects volume** slider. Sounds carry as far as their size (a click stays close, a launch carries far),
  a roof muffles what happens outside, and only a few creatures, footsteps and players sound at once.
- **Your body:** steps follow your pace (sneaking, walking, running) with three takes per surface that never repeat back
  to back, and five new surfaces — wood, leaves, shallow water, grating and crystal. A landing sounds as hard as the fall.
  Water splashes in and out, swim strokes, bubbles and a gasp after a long dive; a light breath and heartbeat when it gets
  tough. Other players' steps can be heard.
- **Space:** on airless bodies and on a spacewalk there is no wind and no weather, only a soft suit hum; far sounds come
  muffled, what you touch sounds clear, and the **suit thrusters** puff. No sonic boom where there is no air.
- **Animals:** the nearest animals step, flap, slither, splash and graze — never more than a few at once. Herds answer an
  **alarm call**, content animals hum, the young beg, there is a **dawn chorus**, a hush in rain and storm and a burst of
  calls when the storm ends. In combat each species uses its own voice. When it is quiet, the planet's species call from
  far away. New voices: ethereal, insect, biped and spider calls.
- **The ship as a place:** its hum comes from its design, modules sound where they stand, the hull ticks while it cools
  after a landing, creaks below 30 % and drums in the rain; a parked ship can be heard from outside.
- **Flight:** a layered engine (idle, thrust, afterburner), manoeuvring puffs, cockpit and outside sound, other ships'
  engines with a Doppler sweep and their shots, a shield-recharge sound and hits that sound as heavy as they are.
- Sounds that were never played now are: decontamination, the ship's weapon, the auto-drill, doors opening and closing,
  NPC acknowledgements and the animals' idle calls. 73 new sound clips.

### 🔦 The suit lamp is a real light (#3229–#3234)

- A calm, slightly cool **LED beam**: a bright 12° centre with a soft spill instead of light across the whole screen. It
  fades with distance like real light (rock 10 m away is about ten times darker than at arm's length), comes from the
  helmet and **glints** on glossy faces and water. The flat cone in front of the camera is gone.
- In caves dust drifts in the beam; your eyes adapt to the lamp, so the dark around it reads a little darker.
- **Third person** and the speeder's chase camera light from your avatar's helmet, and the lamp glows.
- On the **High** preset the beam shows in fog and dusty caves and ends at the wall it hits, and blocks cast **lamp
  shadows** — switch them in **Settings → Graphics → Details (High) → Suit lamp shadows**.
- **Other players' lamps** light the world around them too (the nearest four).

### 🛗 A space elevator (#3204, #3205, #3220)

- **Lifts reach 256 blocks.** The platform starts gently, speeds up to 12 blocks a second and slows down before the stop:
  short rides keep their old pace, the full height takes about 23 seconds instead of 85. A block in the shaft stops the
  platform below it with an amber light instead of refusing the ride. A floor needs two free blocks above the platform.
- Lift stops and motors no longer count against your crystal-network limit.
- An **open lift gate** is now a sill on the floor — only its bottom rail stays — instead of looking like a second
  platform. The gate is hip-high, not knee-high.

### 🌦️ Calm clouds and real gale grit (#3202, #3203, #3212, #3215)

- **Clouds no longer jump** or whirl when the weather or the wind changes; they drift steadily and the weather eases
  over a few seconds. Rain and snow follow the wind's direction.
- **Gales** blow thin streaks of grit instead of large brown squares: white spindrift on ice, rust on red deserts, darker
  at night, never under a roof. The gale chip shows 〰.
- Only dry sand worlds get sandstorms; archipelagos, coral and rainbow seas get rain.

### 📏 Wider ranges (#3206–#3211, #3213, #3214)

- Many reaches grew from **48 to 64 blocks**: base pad reach and discovery, blueprint copies, docking and ship visits, the
  rail linker, the radar, the bio sampler, VEGA's points of interest, `/bump`, the drone's sky scan and more. Texts now
  name the real number in every language.
- The world around you streams in full columns a little further (a host setting), crystal networks, lift shafts and
  your base stay loaded while you are on the same planet, and other players are seen as far as your view distance.
- Base walls are checked in the background in larger bases; hints, Codex and tutorial no longer say "up to 48".

### 🧭 HUD and board jobs (#3217–#3219, #3227)

- The right-hand column is tidy: the compass captions no longer show through the clock, the weather and festival chips
  get their own row, and the playtime uses two lines. No language runs off the screen any more.
- **Base board jobs** now tell of a neighbour's or visitor's need — the toolmaker next door, the beekeeper down the road,
  the lighthouse keeper on the cliffs — instead of your own base.

### 🛡️ Fair and safe on every server (#3186–#3201, #3221–#3226, #3250)

- **Reconnecting** while the old connection still hangs no longer rolls back or duplicates items, and a failed save can
  no longer lock you out with a ghost session. A body waiting for the respawn choice is not killed again.
- **Trades** check both sides first and refuse when something wouldn't fit instead of destroying it; worn gear is never
  traded, and only one trade or invitation runs at a time.
- Mining a filled transport crate is saved in one step; an open crate screen no longer empties when something changes on
  another world.
- Every new ship gets its own id — no ship is overwritten after a keel was dismantled. Keel sites and **parked ships**
  can't grow into a foreign base, a landing pad, a station, a factory, another ship or the ground.
- Chat, `/report` and `/bump` keep working on servers that run for weeks. Far-away block edits are refused before the
  world is touched (`@out_of_reach`). `/tp` and `/goto` refuse impossible targets.
- **Public worlds:** oversized packets are dropped, connections that never join are closed after 30 seconds, slow
  browser connections can't pile up memory, hull-colour changes are throttled, and a dropped browser connection is closed
  properly on Linux servers too.

### 🌍 Languages

- All new and changed texts in all 14 languages.

## [2026.11.5] — 2026-11-05

The floor-picker release. **Lifts take you to the floor you choose**, devices show the **names** you give them, and a
**lift gate** keeps everyone out of the empty shaft. Drawbridges no longer crumble like mined rock. **Traders land at your
Market base** and say where they parked, and they **land and lift off like your own ship**. Painting your avatar leaves
**no blue gaps**, brush strokes have no holes, board jobs **tell a story**, and there are **wooden planks** in three sorts.
Many of these came from Lyxette, from Ben, Marie and Justus of the school club, and from Verena — thank you!

ℹ️ **Compatibility:** five new blocks — the **save version rises to 11** (block ids shift; worlds of 2026.11.4 are
converted when they first open, and an older game should not open them afterwards). The terrain generation stays at
**32** and the network protocol at **version 11** (new fields only). As always, keep game and server on the same version:
the desktop game updates itself at start, and the browser is always current.

### 🛗 Lifts: choose the floor, give names, a gate at the shaft (#3171, #3172, #3174)

- **Choose a floor:** press **E** on the stop where the platform waits — or simply **E** while you stand on the
  platform. A list of the lift's floors opens (the highest on top, yours lit); **Go** takes you there, up or down.
  **Name** gives a floor a name that the list shows. A stop where the platform already waits now says so instead of
  doing nothing.
- **Names you can see:** a device's name is now shown when you look at it and as the title of its menu. It is saved with
  Enter and when you close the menu, not only with **Save**; an empty field removes it.
- **Lift Gate:** a knee-high energy barrier you place on a floor beside the shaft (workshop, lift blueprint: two from a
  crystal, two iron plates and a cable). The lift opens it while the platform waits at that floor and closes it when the
  platform leaves; it never closes on anybody. One block high, so the call button across the shaft stays in reach.

### 🌉 Machines move blocks, they don't mine them (#3173)

- A **drawbridge** going in and out, a **piston**, melting snow and the lift clearing its shaft no longer show the mining
  crumble and its sound. A block you break by hand still crumbles. Lamps switching no longer knock.

### 🛬 Traders at your Market base (#3175–#3177)

- A Market base's free landing pads on **Me + allies** or **Everyone** now take traders (never *Only me*). If none is
  free, a trader only uses a public pad within about **250 blocks** of the base — otherwise it does not come this time,
  and **VEGA tells you once why**: your own ship stands on the pad, it is built over, it is set to *Only me*, another ship
  holds it, or the base has no pad.
- **Honest messages:** when a trader lands away from you, the message, the radio hail and VEGA say **how far and which
  way** instead of "nearby". Without a Market base a trader still takes the nearest free pad, however far.
- Weather **snow** and **water** on a pad no longer count as "built over".
- **Traders land like your ship:** a glint with a **contrail** crosses the sky after "look up!", then the hull sinks on
  its engine fire, swirls up dust and vents steam. It lifts off heavily and climbs away with a boom. Other pilots' ships
  land and launch the same way.

### 🎨 Painting without gaps (#3178, #3179)

- The tops of the shoulders, the wrists, a bent elbow and the cuff in first person no longer show the **blue base
  colour** — they take the colours of your painting.
- **Fast brush strokes** no longer skip pixels, and the outer pixel row is as easy to hit as the others — in the face,
  body and block painters.

### 📜 Jobs with a story (#3180)

- Delivery jobs on the boards tell **who needs it and why**, and the giver **thanks you** when you hand it in and says what
  came of it — 56 stories for stations, settlements, your base and the ship's radio. A station's job no longer speaks of a
  "settlement". On servers with the AI helper, it tells the same story in its own words.

### 🪵 Wooden planks (#3181)

- **Wooden planks**, **light wooden planks** and **mahogany planks** — four from one log, by hand, under *Blocks & Walls*.

### 🧰 Ship modules from Crafting (#3182)

- The Crafting category is now called **Ship parts**. It points to the **Ship tab**, where modules like the jump generator
  are built, with a button that takes you there; a search also lists matches in the other tabs.

### 🌍 Languages

- All new texts in all 14 languages.

## [2026.11.4] — 2026-11-04

The landing release. **Landing, lift-off and docking are one continuous scene**. There is no black loading screen and no
hard cut any more: your ship dives through the clouds and settles on its pad, and you lift off in the very hull you
stood in. After a hyperjump you no longer see the old planet for a moment. Lyxette's spaceport gets fair rules: a
**trader never lands on a pad you built over**, an **energy fence guards the air above it**, and the **jets scare the
animals off the pad**. **Lifts come back down** from the bottom floor and say why they don't come. No more **frost in a
closed room**, and the HUD calls snow "Snow". On top, a **security update** of the game engine.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 10**, the terrain generation at **32** and the network
protocol at **version 11**, so worlds and servers of 2026.11.3 keep working. As always, keep game and server on the
same version: the desktop game updates itself at start, and the browser is always current.

### 🚀 Landing, lift-off and docking without a cut (#3140–#3142, #3151–#3154, #3158, #3159)

- **Landing:** the camera flies with your ship as it turns belly-first and dives at the surface. In an atmosphere a
  glowing bow shock builds in front of the hull, in the colours of the world you are diving into. The sky turns from
  black to the planet's colour, the ship punches into the clouds, and below them it sinks onto its pad: dust in the
  colour of the ground, a thump, steam. Then the camera glides back into your eyes.
- **Lift-off:** the ship you stood in fires its engines on the ground, rises heavily with a swirl of dust, tips its nose
  up and climbs into the clouds with a vapour cone and a boom. The flight view opens above the clouds while the sky
  fades to black.
- **Stations:** you watch the approach from beside the hangar mouth with its guide lights running, and the hangar
  doors close behind you. Undocking opens them on your ship sliding out.
- **Esc** (or the pad's cancel) skips the part on the ground. **Camera motion (bob/shake)**, **Screen shake** and **Reduce
  flashes** are respected. Seven new sounds come with it.
- **The pad chooser opens at once:** on **E**, a panel with a spinner shows right away and says that a first approach
  to a world searches its landing pads first. The map replaces it as soon as the pads are there. The descent starts the
  moment you pick a pad.
- **Nothing left over:** the scanner's target frame no longer hangs in the landing scene, and your suit lamp no longer
  shines in the lift-off shot.
- **A closed door:** in flight and in the landing and lift-off scenes, the ship's hatch is now the closed door it is on
  the ground, not a blue energy field.

### 🌌 Hyperjump without the old planet (#3139)

- After a hyperjump to a new world you sometimes stood on the old planet for a moment before the new one appeared. The
  server now builds the destination first and only then ends the flight; the jump tunnel stays until the new world is
  ready.

### 🛬 Fair rules at the spaceport (#3146–#3149)

- **No trader in your building:** a landing pad with a block somebody placed in its landing square is **built over**.
  Traders skip it, the automatic pick skips it, and a hand-picked landing there is refused. The land chooser and the
  map say "built over". Torches, flowers and the pad's own ground don't count, and a ship that is already parked never
  moves.
- **For world admins:** you may build on a pad anyway. The first block on each pad gets a one-time hint that ships can
  no longer land there.
- **The Energy Fence guards the air:** flying animals can no longer fly over a closed fence, and no wild flier appears
  over the closed yard of a base that uses energy fences. A closed **Energy Gate** counts as wall.
- **The jets scare the animals:** when a ship (yours or a trader's) lands or lifts off, the wild animals near the pad
  run away for a few seconds. Pets, clones and giants stay calm, and nobody gets hurt.

### 🛗 Lifts that come (#3161–#3163)

- A **Lift Stop** on the **bottom floor** now calls the platform back down — before, it belonged to no lift and
  pressing it did nothing.
- **Snow never settles in a lift shaft**, and snow that already lay there is swept away for the ride. Before, a winter
  drift under the platform blocked the whole lift.
- A lift that can't come **says why**: the stop is not beside a shaft, the motor has no stops yet, or a block stands in
  the shaft (and how high). A lift needs **no crystal conduits** — pressing is enough.

### ❄️ Weather where it belongs (#3164, #3165)

- **No frost in a closed room:** the snow cap and the wet gloss showed faintly on floors under a roof. Under a roof
  your floor now stays dry; only the open sky gets wet and white.
- The HUD's weather next to the temperature names **what actually falls**: **Snow** on a freezing world instead of
  "Rain" (also Sleet, Hail, Sandstorm, Ash fall).

### 🌍 Languages (#3114, #3143)

- In the twelve community languages, all 251 block and item names that read differently in two places now agree, and
  the Codex lost its English leftovers.

### 🔒 Security

- The game engine moves to **Unity 6000.6.8f1**, Unity's patch for two industry-wide issues: a compromised certificate
  authority (eMudhra) and a flaw in the Brotli compression library. There is no known attack on the game. Windows and
  browser players were not affected — the update closes the gap on Linux and macOS. (#3167)

### 🙏 Thanks

- **Lyxette** found the trader parked in his spaceport tower, wished for an energy fence against the big fliers, asked
  how the lift works and spotted frost in his closed room. Thank you!

### 🛠️ For tinkerers

- **Pull requests:** seamless transitions + hyperjump + locales #3145 (issues #3139–#3143, #3114), spaceport #3150
  (#3146–#3149), landing follow-ups #3157 (#3151–#3154) and #3160 (#3158, #3159), lifts and weather #3166
  (#3161–#3165), Unity 6000.6.8f1 #3168 (#3167), langgraph 1.2.14 #3156.
- **Transitions:** `TransitionDirector` (touchdown / lift-off / camera), `TransitionCover`, `TransitionGate`
  (Client.Core); `BeginEarlyDescent` / `AbortDescent`; `ShipHatchDoor` and `DoorView.CloneDoorsWithin` for the doors in
  the scenes. How it works: `docs/developer/SEAMLESS_TRANSITIONS.md`.
- **Hyperjump order (#3139):** `HandleTravel` builds the destination world before `SpaceClosed`;
  `ServerConfig.TransitLaunchTimeoutSeconds` 6 → 15 s.
- **Built-over pads (#3146):** `IWorldRepository.HasPlayerBuiltBlocks`, the additive field `NetLandingPad.BuiltOver`
  (an older client reads it as occupied). Fence airspace (#3148): `BlockedByEnergyFence(from, to, airborne)`.
- **Lifts (#3161–#3163):** `StopBelongsTo` counts the bottom floor; `InLiftShaft` in the snow pass;
  `ClearWeatherSnowInShaft`; `srv.lift.*` messages. Weather surface (#3164): `BBTS_SHADE_FLOOR`, pinned to
  `ChunkMesher.ShadeFloor`. HUD chip (#3165): `WeatherLook.ChipState`.
- **Docs:** USER_MANUAL, SEAMLESS_TRANSITIONS, MOVING_BLOCKS, BASES_AND_TELEPORTS, NPC_TRADER_SHIPS, ADVANCED_GRAPHICS,
  VFX, ADR 0015.
- **For hosters:** no save, protocol or terrain change. The WorldHost image was rebuilt (shared code changed) and rolls
  with this release; the AI backend gets a dependency update (langgraph 1.2.14). The report inbox is unchanged.

## [2026.11.3] — 2026-11-02

The star-chart release. **Planets seen from space lose the seam at their poles**, the **galaxy chart learns to zoom**,
and the chart of the whole galaxy moves into your **landed ship's navigation** — pick a star there, name places in
flight, and **set a destination** before you even take off. **Every galaxy now has its blue and its red stars**, a
**red dwarf** among them. Plus Lyxette's reports: the grass tufts stay off what you built, and a parked ship no longer
hovers after a winter night. Justus asked for the other hand when a gun is reloaded — it's there.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 10**, the terrain generation at **32** and the network
protocol at **version 11**, so worlds and servers of 2026.11.2 keep working. Every star system takes its new star colour
on the next start. As always, keep game and server on the same version: the desktop game updates itself at start, and
the browser is always current.

### 🪐 Planets without the seam (#3127, #3128)

- Seen from space, every planet and moon showed a **seam at its pole**: the map's colours ran into one point in jagged
  wedges. The planets now use a **globe of their own** — rounder at the rim too — and the poles get **caps in the
  planet's own colour**, so nothing pinches any more. The clouds thin out over the caps. The bodies in a planet's sky
  look the same.

### 🗺️ The galaxy chart (#3129–#3133)

- **Zoom:** in flight (**M** → **Hyperspace**) the mouse wheel zooms in where the pointer is, dragging moves the map, and
  the buttons **− / + / Centre / All** do the same with a pad or by touch. Names that would cover each other wait until
  you zoom in — even two stars almost on top of each other come apart.
- **In the landed ship:** on **Tab → Map** a switch **System | Hyperspace** shows the whole galaxy above the list. Click a
  star and its system is picked — its worlds, their details and the hyperjump work from there.
- **Set as destination:** pick a world, station or wreck of your system before the launch, and after take-off the radar
  already shows the way — the autopilot (**P**) flies you over.
- **Naming in flight:** the flight chart shows **"Your own name — only you see it"** and the colour mark for a planet or
  moon you have landed on and for a system you know. The new name shows at once — on the chart and in the land prompt.
- A renamed system now shows your own name in the list of systems and in the flight chart's title too.

### 🌈 Stars in every colour (#3123–#3125)

- The colours are **dealt per galaxy**: of every four systems, one star shines **blue**, one **orange or red** and two
  white or yellow — no more galaxies with only pale stars. A grown frontier keeps its colours.
- New: the **red dwarf**. Under it a world is a little dimmer and glows red. The blues and reds are stronger, and the
  white wash on stars, skies and clouds is lighter.

### 🌱 Grass tufts where they belong (#3118–#3121)

- Since the last update the small **grass tufts** were visible — and grew on everything. Now they grow **only on
  natural grass, earth and mud**: never on anything you (or anyone) built, and only **under the open sky** — no more
  tufts in tunnels or under roofs. The little grey boxes (pebbles) are gone.
- At night the tufts are lit like the ground around them, torches included — no more black crosses.
- Don't want them? **Settings → Graphics → Ground details (grass tufts)**.

### 🔧 Fixes from the reports (#3134, #3135, #3137)

- **Reload with both hands:** when you take out a gun, your free hand comes up, racks the slide and drops away again.
  Other players see your figure lift its left arm to the gun. (#3134)
- **A ship hovering after loading:** a winter blizzard laid snow under and inside a parked ship; on the next load the
  ship stood on the drift one block too high, and when the snow melted it hung in the air — with its pilot inside the
  raised floor. Weather snow no longer counts for where a ship rests, no snow settles inside a parked ship or where
  someone stands, and a player loaded inside the ship's floor is lifted onto it. (#3135)
- Quitting the game while flying no longer sent a crash report. (#3137)

### 🙏 Thanks

- **Lyxette** reported the tufts on his farm, his roof garden and his rock floor — six reports in one night — and the
  ship hovering over his fields. **Justus** wanted the second hand on the gun. Thank you!

### 🛠️ For tinkerers

- **Pull requests:** navigation charts and the evening's reports #3136 (issues #3127–#3137), star colours #3126
  (#3123–#3125), ground details #3122 (#3118–#3121).
- **Globe (#3127/#3128):** `GlobeMeshData` (Client.Core, 48 × 24, per-segment pole vertices) → `FxKit.GlobeMesh`;
  `PlanetGlobeCaps` blends the rows from 62° to 72° latitude into the average colour of those rows, on a copy made by
  `WorldMinimap.RequestGlobe` — the landing map keeps the raw map. The map now reads unmirrored, like the landing map.
- **Charts (#3129–#3133):** the zoom math lives in `Shared/World/GalaxyChartLayout` (`GalaxyChartView`, zoom about a
  point, a clamp that pins zoom 1 to the fitted chart, the zoom limit from the closest star pair, label de-overlap);
  `GalaxyChartWidget` + `GalaxyChartStars` serve the flight chart and the travel screen; `PlaceDetailRows` /
  `PlanetMarks` are the shared place rows; "Set as destination" sets `SpaceWaypointId`.
- **Star colours (#3123):** `Shared/World/StarColors` deals the classes per block of four procedural systems; the star
  map, the planet sky and the ship interior all ask `GameServer.StarColorOf`.
- **Ground details (#3118):** `ChunkData` keeps a bitset of edited cells; the chunk stream carries it as the additive
  `ChunkDataMessage.EditRuns`. `ClientSettings.GroundDetails` is the new switch.
- **Ship height (#3135):** `PadSurfaceY` skips weather and festival deposits; the snow pass skips parked hulls and
  players' cells; `EnsureSafeSpawn` lifts feet inside a hull floor.
- **Docs:** USER_MANUAL, PLANET_VIEW_AND_WEATHER, MULTIWORLD_AND_SYSTEM_FLIGHT, HELD_ITEMS, ADVANCED_GRAPHICS.
- **For hosters:** no save, protocol or terrain change; the WorldHost image was rebuilt (shared code changed) and rolls
  with this release. The AI backend and the report inbox are unchanged.

## [2026.11.2] — 2026-11-02

The tank-spider release — Justus' twelve reports of 1 November, and a lot more. **Two new enemies**: the **tank spider**
puffs up its pressure tank when you come too close and bursts — it hurts, but it never breaks a block — and the **hunter
shuttle** is a poor fighter in space that runs away and, if it escapes, lands a **robot camp** on a planet. A **transport
crate** keeps everything inside when you mine it, and a **storage bag** carries up to 1000 things. Bases get **landing
pads**, the Crafting, Blueprints and Ship tabs get **categories** where a thing can sit in several, and the **High**
graphics preset becomes desktop-class: sharper shadows, depth on rock and metal, a grass carpet with meadow flowers,
reflections in rooms and sunbeams you can see.

ℹ️ **Compatibility:** two new blocks (the base landing pad and the transport crate), so the **save version goes up to
10**: your save is converted the first time you open it, and after that an older version can no longer open it. The
terrain generation stays at **32** and the network protocol at **version 11**. Every star system gets its own star colour
on the next start. As always, keep game and server on the same version: the desktop game updates itself at start, and
the browser is always current.

### 👾 Two new enemies (#3096, #3097)

- **The tank spider** — a mechanical Guardian spider with a brass pressure tank instead of a body. Come within three
  blocks and it stops: for a second and a half the tank **swells, hisses and glows** — that's your warning to run. Then
  it bursts: up to 30 damage close by, less towards the edge, and a push away. **A wall between you and it is cover**, and
  **it never breaks a block**. Shoot it from afar and it just pops. It turns up now and then among the robots on a planet,
  one at a time — never in peaceful or Creative worlds.
- **The hunter shuttle** — a small Guardian shuttle that may warp into a flight. Its gun is weak and it would rather run:
  hurt it, or let it wait too long, and it flees — you have eight seconds to shoot it down. If it gets away, it **lands
  on a planet** and builds a **robot camp** a few hundred blocks from your base: its hull, a **hunter** on guard and two or
  three glowing **Guardian bays** that keep sending robots while you are near. Mine every bay and the camp is finished —
  with loot in the shuttle's hold. VEGA marks the camp on your planet map.
- Both have a **Codex** entry with a picture, and their own sounds.

### 📦 Carry your things (#3098, #3099)

- **Transport crate** (workshop): it works like a storage crate — but **mine it and everything inside stays packed**. It
  shows as *Transport Crate · filled*; carry it anywhere and **place it again to unpack** it.
- **Storage bag** (workshop): holds **up to 1000 items** of any kinds. Open it from the inventory (**Open the bag**) or
  hold it and use it. Bags and packed crates don't go inside. A filled bag or crate can't be thrown away by accident.

### 🛬 Landing pads at your base (#3068–#3074)

- Build a **base landing pad** (workshop: 6 stone, 3 iron plates, 1 cable) within reach of your base core — up to four per
  base, 17 × 17 blocks, so every ship fits. Press **E** on it to name it and choose **who may land**: only you, you and
  your allies, or everyone.
- In space, the **landing map** shows one marker per base with its pads; pick a pad and you land right on it. Landing
  without a pick takes your own free pad. Merchants coming to a **Market** base use its public pads.
- A brand-new world prepares its landing places a good deal faster on its first start.

### 🗂️ Categories everywhere you build (#3102–#3112)

- **One shared set of categories** for Crafting, Blueprints, the Ship tab and the inventory — **Equipment**, **Building &
  Base** and **Supplies**, with *Travel & Transport*, *Tools*, *Crystal Net*, *Garden & Animals*, *Storage & Cargo* and more.
  **A thing can be in several**: *Travel & Transport* lists every way to get around (boat, speeder, monorail, jetpack,
  glider, teleporters …), *Crystal Net* everything its blueprints let you build.
- Every **search box** also finds by category ("Crystal" lists the whole Crystal Net); the Blueprints tab has a search box
  now, the Ship tab lists modules by kind, and the cargo hold gets search, a category filter and sorting.
- **Links between the tabs:** a blueprint's *Unlocks* are buttons to the recipe, module or ship; recipes have **Go to
  blueprint**; an item shows **Needed for** — what you can make with it.

### ✨ High details (#3054–#3066)

- On the **High** preset on a desktop, each with its own switch under **Settings → Graphics → Details (High)**: **sharper
  shadows** to 150 m, **depth on rock, ore, brick and metal** (parallax), a **grass carpet** with **meadow flowers** in the
  world's colours, **reflections** inside ship and base rooms, **scorch marks and craters**, a **further far view**
  ("Maximum") and **sunbeams** you can see, even dust in a room's light.
- Steel, metal panels and iron now shine like metal; tufts and pebbles appear again in player builds (they were invisible)
  and stay out of caves.

### 🌟 Stars and grass (#3075–#3078)

- **Every star has its own colour** — from blue-white to red-orange — in flight right after a jump and inside your cabin;
  before, you kept seeing the star you left. The day sky takes a little more of its star's tint.
- The **grass carpet** is calm now: the strands no longer flicker and crawl.

### 🔧 Fixes from Justus' reports (#3081–#3095, #3100)

- **Walking into a fence** two blocks high no longer "digs you out" onto the roof. (#3081)
- **A reward that doesn't fit** in your pockets now arrives as soon as you make room — no restart needed. An orange
  banner says what's waiting and how many slots to free, and every reward banner lists the items. (#3082)
- **Halloween pumpkins are a real search** now: one at a time, farther away, and a picked field stays empty. Festival
  pumpkins are always the edible kind. (#3083, #3084)
- **The energy fence looks like a fence**: rails top and bottom, glowing beams across, and you can see through the gaps —
  a row of fence blocks is one fence now. (#3085)
- **Mission boards:** look at one and press **E** to see its jobs. A board **in your own ship works** — take cargo jobs
  and hand them in on board. The base quartermaster can open the jobs for you ("Show me the jobs!"), and the lumberjack
  and the Miner, Market and Radio residents have their own things to say. (#3087–#3090)
- **What E does is what the prompt says**: look at a person to talk even beside a door, and "open crate" shows only for
  the crate you aim at. (#3088)
- **Sentry posts:** a crystal conduit with no switch on it no longer silences the turret, and when a switch holds it off
  the HUD says so. The texts now say clearly: power comes from the base core and power relays — crystal conduits only
  switch. (#3091)
- **The watcher** also notices when the device in front of it changes — a switch flipped, a lamp turned on, a door
  opening, a sentry starting to shoot — and its menu explains what it does. (#3092)
- The **Codex** uses the same names as the blocks, in all 14 languages. (#3093)
- **Robbers** look like the other people now — the villagers' hair, no beard, a cloth mask. (#3094)
- **Drills, guns and blades** show off when you take them: the drill does a test spin (its bit spins while mining too), a
  gun a quick reload, a blade a twirl. Robots left alone look at their hands or roll their shoulders. (#3095)
- A crate blasted away with the terrain blaster drops its contents. (#3100)
- **Screelit's metal panel**: Justus repainted the metal panel without its rivets in the texture editor — it's the game's
  metal panel now. (#3086)

### 🧭 Smaller things (#3046, #3048–#3052)

- Voice chat sent only about a third of what you said; now all of it gets through. (#3048)
- Quitting the game during a scene no longer sent a crash report. (#3046)
- Servers: a flood of save requests saves once, a crowd of 65+ players no longer floods the network, and an admin watching
  as an observer no longer shows up on everyone's star map. (#3049, #3051, #3052)

### 🙏 Thanks

- **Justus** sent twelve reports in one afternoon — two new enemies, a carry crate, a bag, the fence, the board and his
  own metal panel came out of them. Thank you!

### 🛠️ For tinkerers

- **Pull requests:** Justus' reports #3115 (issues #3081–#3101), build categories #3113, base landing pads #3080, stars and
  grass #3079, High details #3067, scaling findings #3053, the cutscene crash #3047.
- **Save version 10** (`base_pad`, `transport_crate`): block ids shift; saves are remapped on first open. Protocol stays
  11 — new message tags 314–317 and additive fields (`AchievementRewardDeferred.SlotsNeeded`, `NetCombatEntity.Inflating`,
  `NetCrystalDevice.Held`, `NpcDialogState.ActionMissions`, `FarTerrainWorldInfo`).
- **Carried contents (#3098/#3099):** a filled item's key carries `#h<id>`; the record lives in the container table under
  the pseudo-location `carried` (no schema change) — docs/developer/CONTAINERS_AND_CARRIED_STORAGE.md.
- **Crystal Net (#3091/#3092):** `CrystalNetwork.Driven` — a net without a source leaves sentries, spouts and heal tanks on;
  the watcher compares device states per beat (`GameServerCrystalWatchers`), and its arrow face is no wire any more — a
  watcher whose only conduit sat on its arrow side needs re-wiring.
- **Interaction (#3088):** `InteractResolver` + `NpcAim` (Client.Core) decide E and the prompt together.
- **Festivals (#3083):** `festivals.json` spawns gain `interval` and `budget`; `PlayerState.FestivalSpawnsLaid`.
- **Categories (#3102):** `data/categories.json` + `ContentCategories` (Shared).
- **Energy fence (#3085):** a clipped opaque cube (`TraitCutoutCube`), gaps baked by `tools/ai-assets/bake_fence_alpha.py`.
- **Docs:** USER_MANUAL, CRYSTAL_NET, FESTIVALS, NPC_ROUTINES, BASES_AND_TELEPORTS §7–§8, SPACE_COMBAT_CONCEPT, HELD_ITEMS,
  ADVANCED_GRAPHICS, the new CONTAINERS_AND_CARRIED_STORAGE. New textures, icons and sounds are listed in NOTICES.md.
- **For hosters:** the WorldHost image was rebuilt (shared code changed) and rolls with this release; set new `BBS_WH_*`
  values in your `.env` — the fleet compose forwards all of them now (#3050). The AI backend and the report inbox are
  unchanged.

## [2026.10.33] — 2026-10-31

The seasons release — Justus' ideas, all of them. **Every planet with air now has spring, summer, autumn and winter**: the
leaves turn amber and red in autumn, a cold winter brings frost, the blossoms open in spring, and plants grow back faster
or slower with the season. **Every base gets a focus** you can switch for free — **Market**, **Miner**, **Lumberjack** or
**Radio centre** — and travelling merchants now come only to a Market base. A **name tag** gives one of your companions a
name that floats above it as a hologram, and the **Codex's enemy list** shows every enemy from the start, each with a
**picture** drawn from the game's own model.

ℹ️ **Compatibility:** no new blocks — the **save version stays at 9**, the terrain generation at **32** and the network
protocol at **version 11**. Worlds keep their year from now on (the clock is saved). One change you may notice at once:
**travelling merchants and trader ships no longer come to every base** — give a base the **Market** focus and they come
again, more often than before. As always, keep game and server on the same version: the desktop game updates itself at
start, and the browser is always current.

### 🍂 Four seasons (#3041, #3042)

- **Spring, summer, autumn and winter** on every world with air, each lasting **five days of that planet** (about 40 to
  75 minutes). Every planet is at its own point of the year, so the next world may be in a different season. The clock
  panel names the season beside the day bar, and the weather scanner's reading mentions it.
- **Warmth:** summer is up to **8 °C warmer**, winter up to **8 °C colder**, spring and autumn in between — on a cold
  world a winter can bring snow and a light **frost** on the tops.
- **Plants:** in **spring** picked plants grow back faster and the **blossoms open**; in **autumn** the **leaves turn
  amber, orange and red** and the grass goes straw-coloured; in **winter** plants grow back slowest and look pale.
- The year runs on between sessions: the game now saves its clock, so a restart no longer starts every season — and the
  wet and dry seasons — over.

### 🏠 One focus per base (#3036–#3040)

- Press **E** at a base core: a row of five buttons above the yield sets the base's **focus** — free, any time.
- **None** — as before: the core gathers the world's common ores. **No travelling merchants come.**
- **Market** — travelling merchants come by, twice as often, and sometimes **two at once**: the second brings one trade's
  goods, and once both stand at your base they **trade with each other** ("Market day!") and stay a little longer. Trader
  ships also land near a Market base.
- **Miner** — dig a **shaft below the core**: the deeper it goes, the faster the core gathers (up to **three times**), and
  once the shaft reaches a vein's depth, that ore joins — **rare ores too**. The core shows how deep you are and which ore
  comes next.
- **Lumberjack** — a free resident becomes the **woodcutter**: it fells trees around the base — never inside a base and
  never a tree a player planted or built — and plants a sapling for each one. The core gathers **wood**.
- **Radio centre** — in the base's star system you hear **every trader call** even without a radio, and about every
  twenty minutes the radio catches an **old distress call** that names a space wreck you have not found yet and marks it
  for your ship.

### 🏷️ Name tags (#3034, #3035)

- The **name tag** (by hand: 1 polymer + 1 crystal): use it on one of **your** companions, type a name — and from then on
  the name floats above the animal as a **hologram**, cyan and softly flickering over a small projector ring. A wild
  animal cannot wear one; tame it first.
- Right after a tame, a small window now asks for the new companion's name.

### 👾 The enemy list (#3031, #3032)

- **Codex → Enemies** shows **every enemy from the start** with its health, damage, loot and a tip — no more "???". The
  ones you have met carry a green **✓ met**.
- Every enemy has a **picture** beside its entry, drawn by the game from the enemy's real model.
- The **hunter** — the toughest Guardian on the ground — finally looks like it: a head taller than the robots, with a
  visor, shoulder plates, a glowing reactor on its back and blades on its forearms.

### 🧭 Smaller things (#3030, #3033, #3034)

- **Show coordinates** (Settings → Comfort & wellbeing) now puts the **X · Y · Z** line right under your health, oxygen, energy and
  hunger bars.
- With a private name on a planet, the location panel showed a stray `</alpha>` behind it. Fixed.
- Companion name tags now hide while a scene hides the HUD, and companion names lose stray control characters.

### 🙏 Thanks

- All of this comes from **Justus'** reports of 30 October — thank you!

### 🛠️ For tinkerers

- **Pull request:** everything above is PR #3043 (issues #3030–#3042).

- **Base focus (#3036–#3040):** `Shared/Definitions/BaseFocus`; the focus is kept in the core's yield store
  (`BaseYieldStore.Focus`, metadata JSON). `YieldIntent` gains the action `focus`; `YieldStatus` gains `Focus`, `Depth`,
  `NextOre`, `NextOreDepth` and `NoTrees`; `NetBase` gains `Focus` — all additive. The Miner reads the shaft from the
  lowest owned block edit under the core zone (`TryGetPlayerBlockEditBounds`). The Lumberjack uses the job `lumberjack`
  on the shared `NpcWorkSystem` chop plan. Merchants and the trader-ship pull count Market bases only.
- **Seasons (#3041/#3042):** `Shared/World/PlanetSeasons`; `WorldMetadata.SystemTimeDays`; `planets.json` field
  `seasonTemperature` (default 8, 0 = none); `WorldEnvironment.Season`, `SeasonProgress` and `SeasonWarmth` (additive).
  The client sets the shader global `_Sc_Season` (`FloraAccent.hlsl`, `ScatterLit`) — no chunk re-mesh.
- **Name tag (#3035):** item `name_tag`; `SetCompanionNameIntent.UseNameTag`; `TamedCreature.NameTag` →
  `NetCreature.NameTag`.
- **Enemy portraits (#3032):** `EnemyPortraitRig` renders each kind once into a small RenderTexture — nothing is added to
  the download.
- **Docs:** USER_MANUAL (bases, companions, seasons, Codex, HUD), BASES_AND_TELEPORTS §7, CREATURE_TAMING,
  PLANET_VIEW_AND_WEATHER §2a. One new item icon (OpenAI) — see NOTICES.md.
- **What's new? (#3029):** the 2026.10.32 notes in the twelve community languages.
- **For hosters:** the WorldHost image was rebuilt (shared code changed) and rolls with this release. The AI backend and
  the report inbox are unchanged.

## [2026.10.32] — 2026-10-30

The lantern release. **You choose your festivals now**: by default the big festivals of the whole world plus the
festivals of your own language, or all of them, only yours, none — or you tick them one by one in the new **My
festivals** list. The festive mood keeps to a festival's **first days**, so the special days feel special again (about
forty a year instead of one in every two). **Halloween** and **Christmas** get **challenges of their own** — sixty
pumpkins, and twenty-five different fir trees to scan — and four **festival decorations** arrive: the **gift box**, the
**paper lantern**, the little **diya lamp** and **marigolds** to plant. A short **jingle** greets each festival,
**Orthodox Christmas** joins the calendar, pumpkins no longer grow on your lawn, and the "More festivals" list no longer
hides behind the menu's buttons.

ℹ️ **Compatibility:** the decorations are new blocks, so the **save version goes up to 9**: your save is converted the
first time you open it, and after that an older version can no longer open it. The terrain generation stays at **32** and
the network protocol at **version 11**. As always, keep game and server on the same version: the desktop game updates
itself at start, and the browser is always current.

### 🎁 My festivals (#3021, #3022)

- **You choose which festivals you celebrate.** By default these are the **big world festivals** — New Year, Lunar New
  Year, Carnival, Holi, Eid al-Fitr, Easter, Hanami, Midsummer, the Mid-Autumn Festival, Halloween, Día de los Muertos,
  Diwali, Hanukkah and Christmas — **plus the festivals of your language**. **Settings → Comfort & wellbeing → My
  festivals** switches between **Big festivals + my language**, **All festivals**, **Only my language** and **None**;
  **Choose festivals…** (or **More festivals** on the menu card) lists every festival with its explanation and a
  **Celebrate** switch.
- Your choice holds for every world you play and takes effect at once. It decides the menu card, the chip, the mood,
  VEGA's greeting, the challenges and the pumpkins around you. A festival the world admin switches on by hand
  (`/festival <key>`) is for everybody.
- **Fewer festive days:** the mood — petals, lamplight, fog, snow caps, the festive tune — now shows on a festival's
  first days only (the whole Halloween week, Advent's Sundays). The menu card and the chip still show the whole festival.
  With the default choice that is about forty festive days a year instead of 163.
- When two festivals meet, **Halloween** and **Christmas** lead the chip and the mood.

### 🎄 Halloween's and Christmas' own challenges (#3023)

- **Halloween:** harvest sixty pumpkins — and, if you like, put up three pumpkin lanterns.
- **Christmas:** find and scan **twenty-five different fir trees** on the cold worlds. Every tree counts once, however
  many of its needles you scan — and, if you like, put up ten lights. Two new achievements count your fir trees: **Fir
  finder** (25) and **Forest ranger** (100).
- The **harvest festivals'** challenge now counts every plant you harvest — berries, grain, fruit, mushrooms,
  pumpkins — so it works on every green world. **Pumpkins** also grow at **Sukkot** and the **autumn equinox** now.
- Each challenge still runs once, and its present is a decoration — now often one of the new ones.

### 🏮 Festival decorations, jingles and Orthodox Christmas (#3024–#3026)

- **Gift box** — a present in white paper with a red ribbon; dye the paper any colour. Made by hand from plant fibre and
  wood.
- **Paper lantern** — a round lantern with a warm light inside, like at the Lantern Festival or a lantern walk. Plant
  fibre and a torch.
- **Diya lamp** — a small clay oil lamp, like the rows of lights at Diwali. Dirt and a torch.
- **Marigolds** — bright orange flowers, planted from **marigold seeds** on grass, soil, a hydroponic tray or in a flower
  pot; the seeds come from the gatherers' market and from every marigold you harvest.
- Each festival now greets you with a short **jingle** when it begins (Halloween has its own).
- **Orthodox Christmas** (7 January) is in the calendar, with its explanation in all fourteen languages.

### 🛠️ Fixes (#3017, #3020)

- **The "More festivals" list** drew its own button and the menu's bottom bar ("What's new?", "Join in") over itself,
  and they stayed clickable through it. Fixed.
- **Pumpkins** no longer grow on ground a player laid or dug, in villages, or right beside a player, a villager or an
  animal.
- In the **browser**, switching festivals off had no effect on your own world. Your festival choice now works there too.
- The marigold of Día de los Muertos is the **Tagetes**: eight languages named the calendula instead — corrected, also in
  Día de los Muertos' explanation.

### 🙏 Credits

- **Jafar** from the school club "Building Games with AI" is now in the credits — in the game and in the README.

### 🛠️ For tinkerers

- **My festivals (#3021):** Shared `FestivalSelection` (presets `BigAndLanguage`, `All`, `Language`, `None`, `Custom`)
  over the new `festivals.json` fields `big` and `locales`; the selection rides on the join (`JoinRequest.FestivalPreset` /
  `FestivalCustom`) and on the new `SetFestivalPrefsIntent` (tag 313, served while the singleplayer pause holds the
  world). `ActiveFestivalsFor(session)` drives each player's `ServerRules.ActiveFestivals` (now that player's list in
  priority order, plus `FestivalForced`), VEGA's greeting, the story predicates and the spawner. The bundled host no
  longer gets `--festivals off` from the client; the operator override stays for operators.
- **Core days (#3022):** `effects.coreDays` / `coreWeekday` and `FestivalCalendar.IsCoreDay`; `priority` in
  `festivals.json`.
- **Challenges (#3023):** packs `festival_halloween` and `festival_christmas` with `world:festival_halloween|christmas`;
  a festival's `pack` keeps it out of its theme pack. New story events `scan:tree` (the trunk's foot is the tree's
  identity, `PlayerState.ScannedTrees`) and `harvest:any`; achievements `conifer_25` / `conifer_100` on
  `scan_tree:conifer`.
- **Decorations (#3024):** `gift_box`, `paper_lantern`, `diya_lamp` (the flower pot's form), `flora_marigold` (an
  *authored* catalog species — in no world roster and no greenhouse, so world generation does not change) and
  `marigold_seed`; block ids shift → save version 9 with the usual remap.
- **Guards (#3020):** the spawner asks `HasPlayerBlockEdits` for the box around a candidate, skips settlements and keeps
  two blocks from bodies; `scan:block` / `scan:tree` count only a loaded cell within reach that holds the named block.
- **Docs:** docs/developer/FESTIVALS.md, ADR 0020 addendum, USER_MANUAL "Festivals", SOUND_DESIGN §24. Nine new
  ElevenLabs jingles, four tiles and four icons (OpenAI) — see NOTICES.md.
- **What's new? (#3016):** the 2026.10.31 notes in the twelve community languages.
- **For hosters:** the WorldHost image was rebuilt and rolls with this release. The AI backend and the report inbox are
  unchanged.

## [2026.10.31] — 2026-10-30

The festival release, just in time for Halloween week. The game now knows **fifty-two festivals of the real calendar**
from all over the world, with a card in the main menu, a short explanation for each, VEGA's greeting and a festive mood
in the worlds. **Pumpkins** grow around you at Halloween — every one its own colour — and become seeds or a **pumpkin
lantern**, and each festival brings a small **challenge** with a decoration present. Nothing is ever missed, because the
world admin can switch on any festival at any time. You can now
found **several bases on one world**, and every **base core and station gathers resources** for you while you are away.
Other players' bases show up once you **find** them, and the **planet scan lists the settlers**. The planet map shows
**real coordinates**, the **suit teleporter** jumps to your bases, beam blocks, beacons and markers, and the new
**Quantum Teleporter** jumps to any point you type in. **Net fragments from the last planet no longer haunt the next
one**. The 2026.10.30 **"What's new?" notes are now in all fourteen languages**. Thanks to Lyxette and Justus.

ℹ️ **Compatibility:** the pumpkin brings new blocks, so the **save version goes up to 8**: your save is converted the
first time you open it, and after that an older version can no longer open it. The **terrain generation goes up to 32**
for new worlds only — wild pumpkins grow on the green worlds of a new world; your existing worlds keep their planets and
get pumpkins at festival time, the festivals, several bases and the base yield right away. The network protocol stays at
**version 11**. As always, keep game and server on the same version: the desktop game updates itself at start, and the
browser is always current.

### 🎃 Festivals from all over the world (#3001–#3007)

- The game now knows the **festivals of the real calendar**: fifty-two of them from many cultures, side by side —
  **Halloween**, **Día de los Muertos**, **St. Martin's Day**, **Diwali**, **Hanukkah**, the **Lunar New Year**,
  **Hanami**, the **Mid-Autumn Festival**, **Loy Krathong** and many more. Each comes with a short explanation of what
  people do and where, written for children.
- **Where you see it:** a **card in the main menu** ("Today: ✦ Halloween", or "In 3 days: …", with the explanation —
  **More festivals** lists the next sixty days), a **chip** next to the weather while a festival is on, **VEGA's
  greeting** once per festival each year, and a **banner** when a festival begins while you play.
- **The mood:** petals, lamplight, a warm or dusky tint, a soft fog, snow caps on the roofs, shooting stars and a
  **festive tune** of its own. It only decorates and never changes the rules of the game.
- **Nothing to miss:** the calendar only picks the default. The world admin — in singleplayer that is you — can
  switch on any festival at any time with **`/festival <key>`** (for example `/festival hanami`), hand back to the
  calendar with `/festival calendar`, or switch festivals off with `/festival off`. **Settings → Comfort & wellbeing**
  has **Festivals (calendar)** and **Festival mood**.
- **Pumpkins (#3005, #3006):** during the harvest festivals — Halloween week, Erntedank and the two Thanksgivings —
  **pumpkins** grow around you, orange, yellow, green, white or blue-grey, every one its own colour. They vanish again
  after the festival unless you harvest them. A pumpkin is a filling fruit: cut it into **pumpkin seeds** and plant them
  on grass, soil or a hydroponic tray, or carve it with a torch into a **pumpkin lantern**, a warm light you can dye.
  On the green worlds of a new world, pumpkins also grow wild all year.
- **Festival challenges (#3007):** while a festival is on, VEGA offers a small task in the Journal — harvest sixty
  pumpkins, place thirty lights, plant twenty-five plants, dye ten things, scan five worlds, build three campfires, eat
  ten treats or craft twenty-five things. Finishing it pays a **decoration present** (pumpkin lanterns, coloured lamps,
  light strips, flower pots, rugs, torches), never a power-up. The pumpkin harvest also has three achievements.

### 🏡 Several bases per world, and what they gather (#2996–#2999, thanks to Lyxette and Justus)

- Lyxette dreamed of a little empire of his own across a planet. Justus decided how it should work: more bases, yes —
  owning a whole planet, no, because a beautiful planet must not be taken away while its builder is offline.
- **Several bases (#2996):** you can now found **up to 5 bases** on one planet, moon or asteroid field (the new world
  rule **Bases per world** sets 1 to 12). Bases may touch. Up to 32 residents live with you on one body, across all
  your bases.
- **Found, not just seen (#2997):** other players' bases show on your planet map only **once you have found them** —
  by coming within 48 blocks or with a Quantum planet scan. Your own and your allies' bases always show. Colours: your
  own teal, allies green, found bases amber with the owner's name.
- **Settlers in the planet scan (#2998):** the scan lists who has built bases and stations on a world, the one with the
  most bases first.
- **Base yield (#2999):** every **base core** and **player station** now gathers resources over time, even while you are
  away — 6 an hour, plus 2 for each resident or crew member, up to 64. Open the core with **E** and press **Collect**.
  Bases gather the planet's common ores, stations orbital salvage. The world rule **Base yield** sets Off, Half,
  Normal or Double.

### 🧭 Coordinates and teleporter places (#2993, #2994, #2995)

- **Coordinates (#2993):** the planet map now shows the world's real block coordinates (**X · Y · Z**) — before, it
  could print a wrong position once you had walked once around the world. **Settings → Comfort & wellbeing → Show coordinates**
  adds a line under the clock, and the chat command **`/pos`** tells you where you are.
- **More places for the suit teleporter (#2994):** besides your ship and your allies, it now jumps to your own and your
  allies' **bases**, **beam blocks**, **radio beacons** and **map markers** on this world, nearest first. Markers work
  on ground you have explored.
- **The Quantum Teleporter (#2995):** a late upgrade of the suit teleporter. It also jumps to **any point of the
  planet**: type its X- and Z-coordinates or pick your map waypoint. It costs 20 energy and recharges for a minute, and
  it never drops you into lava. Beam blocks stay the cheap way to travel.

### 👻 Net fragments and data cubes where they really are (#3009, #3010, thanks to Lyxette)

- Lyxette built a stone platform up to a net fragment hanging in the air over an asteroid. The screen read
  **"E: Recover net fragment"**, but pressing E did nothing: the fragment was a ghost left over from the body he had
  visited before.
- **After a trip (#3009):** net fragments, data cubes and factories of the body you left no longer linger at their old
  spot. Each body shows only its own.
- **The E hint (#3010):** the hint now appears exactly when E can reach the fragment or cube (it used to show a little
  too early), and a refused pickup puts the fragment back where it really is instead of failing without a word.

### 🛠️ For tinkerers

- **Festivals (#3001–#3004):** server and client run the same `FestivalCalendar` over the bundled `data/festivals.json`
  (fixed, weekday and dated windows, eight themes, per-festival effects), so nothing is fetched online. New world rule
  `Festivals` with `FestivalPick`, the operator override `--festivals` / `BBS_FESTIVALS` (never saved), additive
  `ServerRules` fields, the admin command `/festival`, story conditions `world:festival_any` and one per theme, and the
  new music mood `SynthMood.Festive`. A content test turns red on 1 January of `datesThrough` as the reminder to add the
  next year's movable dates. See ADR 0020 and `docs/developer/FESTIVALS.md`.
- **Pumpkin, spawns and challenges (#3005–#3007):** `flora_pumpkin` is a solid wild species from terrain generation 32
  with a colour palette (`FloraPalettes.Pumpkin`, mesher `TraitPaletteFlora`, no stored tint); new blocks shift the block
  ids → save version 8 with the usual remap, goldens re-pinned. `GameServerFestivalSpawns.cs` places a festival's
  `spawn` block near players on the weather-snow pattern, with the `weather_deposit` table as its ledger: cleanup when
  the festival ends (own cells only), and a harvested deposit never regrows. Eight theme packs
  `data/stories/festival_<theme>/` with `festival` achievements; new story event `scan:block` fires once per cell per
  player (`ScanIntent` names the aimed cell, `PlayerState.ScannedCells`), the hand scanner is throttled to two scans a
  second.
- **Teleports and bases (#2993–#2999):** new messages `TeleportToPointIntent` (310), `YieldIntent` (311) and
  `YieldStatus` (312); everything else is additive fields, so the protocol stays at 11. The server resolves every
  teleporter place by kind and cell or marker id (`TeleportRules`). The yield is a lazy wall-clock store in
  `WorldMetadata.BaseYields` with no tick cost; discovery is a per-recipient filter of the base list, saved in
  `PlayerState.DiscoveredBases`. New world rules `BasesPerWorld` (`--bases-per-world`) and base yield (`--base-yield`).
  New developer doc `docs/developer/BASES_AND_TELEPORTS.md`, Codex article *Your Bases*.
- **Ghost views (#3009, #3010):** net fragment, data cube and factory ids are per world and restart at 1, so
  `NetFragmentView`, `DataCubeView` and `FactoryView` kept an old body's coordinates for a known id. All three now wipe on
  `WorldReset` and rebuild an id whose record moved (the `DoorView` pattern of #1429). The prompts use the same `Reach`
  (3.2 m) as E and the server; a refused fragment pickup re-sends the player's `NetFragmentList`. New EditMode test
  `WorldScopedViewsEditModeTests`.
- **For hosters:** the WorldHost image was rebuilt and rolls with this release; it forwards the new optional
  `BBS_WH_FESTIVALS` (empty = the calendar, `off` = none, a festival key = that one on every world) as `BBS_FESTIVALS`
  to each world. The AI backend and the report inbox are unchanged.

## [2026.10.30] — 2026-10-28

The roof-garden release, made from Lyxette's four reports of one evening — one of them a picture of his roof garden
with the new fruit trees and a bathing pond on a floor of clear glass. **You no longer fall through a glass floor**
when you step into water on it. **A bed a villager is sleeping in stays theirs**, and **every tavern now keeps a guest
bed** for travellers. **Lead is now available in every world**: any trader and your ship's console sell it for iron
ore, and a new world's home system always holds lead and uranium. The 2026.10.29 **"What's new?" notes are now in all
fourteen languages**. Thanks to Lyxette.

ℹ️ **Compatibility:** the **save version stays 7** and the network protocol stays at **version 11**. The **terrain
generation goes up to 31** for new worlds only: existing worlds keep their planets and asteroids as they are, and the
new lead trade works there right away. As always, keep game and server on the same version: the desktop game updates
itself at start, and the browser is always current.

### 🪟 A glass floor holds under water (#2984, thanks to Lyxette)

- Lyxette built a pond on a roof with a floor of **clear glass** so you can look into the room below — and fell
  through the glass as soon as he stepped into the water. A see-through block only got its solid side toward air, so
  glass with **water, a torch or a plant** on it had nothing to stand on there.
- Glass, and every other see-through block you can stand on, now **holds you from every side**, whatever sits next to
  it. Panes of glass side by side still look seamless.

### 🛏️ Beds and guest beds (#2985, #2986, thanks to Lyxette)

- **One bed, one sleeper (#2985):** pressing **E** on a bed a villager is already sleeping in no longer lays you down
  next to them. You get *"Someone is already sleeping here."* and stay on your feet — just like a chair someone is
  sitting on.
- **Guest beds in the tavern (#2986):** Lyxette's idea. Every **tavern** now keeps a **guest bed** for travellers where
  its room has space. No villager ever sleeps in it, so you can always rest there and make it your home spawn. The bed
  comes as the last piece of the room: the rest of the tavern's furniture stays where it was, and villages keep the
  same number of residents.

### ⚛️ Lead in every world (#2987, #2988, thanks to Lyxette)

- Lyxette asked: *"Lead? From where, if I can't mine it?"* His home system had no world that grows lead, and no trader
  there sold it — but the **jump generator's reactor fuel** needs lead. So you could get stuck in your first system.
- **A trade for every world (#2987):** **every trader** and **your ship's trade console** now sell **1 lead ore for 5
  iron ore**. This works at once in the worlds you already play. The lead ore description now names all four kinds of
  world it grows on, the **badlands** included.
- **The home system carries lead and uranium (#2988):** in a **newly created world**, the home system always holds
  **lead and uranium** on one of its planets, moons or asteroid fields, so the jump generator is in reach. **Metallic
  asteroids** now grow lead too.

### 🛠️ For tinkerers

- **Collision (#2984):** `ChunkMesher` recorded collision faces only for the faces it drew, and a see-through solid drew
  its faces only toward air. The collision face now goes toward every neighbour that does not hold the player up itself
  (`SeeThroughNeighbourOpensCollider`). New EditMode test `ChunkMesherSeeThroughColliderEditModeTests`; the mesher golden
  is re-pinned.
- **Beds (#2985, #2986):** the client checks for a lying NPC in either bed half (`ui.rest.bed_taken`). A tavern room's
  bed is marked `guest_bed` by `FurnishAuthoredRooms`; the server leaves it out of `SettlementBeds` and treats it as
  taken in every NPC bed search (`LoadedWorld.GuestBeds`).
- **Lead (#2987, #2988):** new themeless market deal `market_iron_to_lead`. Terrain generation 31:
  `OreVein.MinTerrainGeneration` gates a vein by generation (a gated vein goes last in its list, so every other vein
  keeps its seed), metallic asteroids grow lead, and `UniverseGenerator.EnsureStartSystemJumpOres` retypes one other
  body of a fresh world's start system to an ordinary type of its own family when a jump ore is missing. Generation 30
  and older are unchanged bit for bit. See WORLD_GENERATION §48.
- **For hosters:** the WorldHost image was rebuilt for the shared-model changes and rolls with this release; the AI
  backend image is unchanged.

## [2026.10.29] — 2026-10-27

The garden release, made from one wish of Lyxette's: more saplings for his garden. There is now a **sapling for every
tree you can grow fruit on** — round fruit, long fruit, grape cluster and a banana palm — plus a **fir**, the **Fifi
plant** and a **young giant mahogany**. A fruit sapling is made by hand from its fruit, so whatever a tree in your
garden bears, you can plant more of it. And **new worlds grow several kinds of fruit at once**, with every tree bearing
its own. The 2026.10.28 **"What's new?" notes are now in all fourteen languages**. Thanks to Lyxette.

ℹ️ **Compatibility:** seven new sapling blocks, so the **save version goes up to 7**. Your worlds are converted the
first time you open them, but **after that an older game can no longer open them**. The **terrain generation goes up to
30** for new worlds only: existing worlds keep their wild trees as they are, and the new saplings work there too. The
network protocol stays at **version 11**. As always, keep game and server on the same version: the desktop game updates
itself at start, and the browser is always current.

### 🌱 A sapling for every tree (#2977–#2980, thanks to Lyxette)

- **Fruit trees (#2977):** Lyxette wished for "one or two more saplings — apple trees, or the Fifi tree with the
  grapes". There are now four **fruit-tree saplings**: **Round Fruit**, **Long Fruit**, **Grape Cluster** and the
  **Banana Palm Sapling**. You make one by hand from **1 of the fruit, 1 log and 2 plant fibre**. The tree always bears
  **3 to 5 of its fruit**, on every world, whatever the wild trees there grow. The banana grows into a small palm.
- **Fir (#2978):** when you clear **pine needles**, you now and then find a **Fir Sapling** instead of the common one. It
  can also be made by hand (**1 log, 1 pine needles and 2 plant fibre → 2**) and grows into a small fir with rings of
  needles.
- **Fifi plant (#2979):** the "tree with the grapes" is the Fifi plant, and its "grapes" are Fifi berries. The **Fifi
  Plant Sapling** comes **only from the leaves of a Fifi plant**, so you find it where the plant grows, but you can take
  it anywhere and plant it there. It grows the plant with its yellow leaves, glowing blossoms and berries.
- **Giant mahogany (#2980):** clearing **giant tree leaves** now and then gives a **Giant Mahogany Sapling**. Give it a
  **free 2×2 patch of ground** around it and **plenty of room above**, and after about five minutes a **young giant**
  grows from it, with a thick trunk of the same mahogany as the old giants. So the wood for your patches grows back.
- Every sapling is planted like the old one: on soil, grass or mud with room above it, on a planet or in a sealed
  station hall.

### 🍎 Several fruits on every world (#2976)

- So far each new world grew just one kind of fruit per kind of tree. **New worlds now grow at least three of the four
  tree fruits**, and **every tree decides for itself** which one it bears. Each fruit keeps its own colour on that
  world, so you can tell them apart from a distance.
- This changes the trees of new worlds only. On a world you already play, the wild trees stay as they are; plant a
  fruit sapling to bring in the fruit you miss.

### 🛠️ For tinkerers

- **Saplings:** `SaplingCatalog` (Shared) lists every kind with its block, item, tree shape, tree blocks, fruit and
  growing time; `SaplingTrees` (WorldGeneration) holds the pure tree shapes; `GameServerSaplings` grows them on the
  server (the sapling code moved out of `GameServerFlora` and works per kind; a base counts every kind). Seven new blocks
  `flora_sapling_*` and items `sapling_*`, with seven new OpenAI tiles.
- **Fruit:** terrain generation 30 (`MultiFruitGeneration`) activates at least three fruit shapes
  (`FloraGenerator.EnsureSeveralFruits`) and picks the fruit per tree (`FruitRules.FruitForTree`, shared by world
  generation and the server); the colour belongs to the fruit (`TintForShape`). Generation 29 and older are unchanged
  bit for bit.
- **Save version 7:** the block ids shift with the seven new blocks; the save remap converts block edits, regrowing
  flora and the ship hull. A client with a different block set is refused at join, so there is no protocol bump.
- **For hosters:** the WorldHost and report-host images were rebuilt for the shared-model changes and roll with this
  release; the AI backend image is unchanged.

## [2026.10.28] — 2026-10-25

The duel release, made from four wishes in one day's reports. Players can now **fight each other on foot** — but only
when the world says so: the world admin picks **Off, Duels only, Crew vs crew or On**, and a **Friendly fire** switch
decides whether allies can hit each other. **Nobody loses anything** to another player, and **nobody dies in a duel**.
The **Codex has an Enemies chapter** that fills in as you meet each kind. The **giant tree is now mahogany**, so a trunk
you mined by accident can be patched seamlessly. Builders in **Sandbox and Creative** go **back to their ship without
waiting**, and the planet-type page got **"Only this"**, **"All normal"** and a **% share** per row. Thanks to Lyxette and
Justus.

ℹ️ **Compatibility:** nothing changes for saves. The **save version stays 6**, the **terrain generation stays 29** and
the network protocol stays at **version 11**. There are no new blocks — the giant trunk just drops itself now. As always,
keep game and server on the same version: the desktop game updates itself at start, and the browser is always current.

### ⚔️ PvP and duels — players against players (#2972, thanks to Justus)

- **Off unless the world wants it:** Justus wanted to switch weapons and friendly fire on and off in the world settings.
  The switches already existed, but nothing used them: players could not hurt each other at all. Now the world admin
  sets **PvP** in **Tab → Character → World rules**: **Off** (the default) · **Duels only** · **Crew vs crew** (players
  of different crews) · **On**. **Friendly fire** next to it decides whether allies and crew mates can hit each other too
  (default off). Both can be changed live.
- **How it works:** look at another player with a weapon (or your fists) and attack as you would a machine. The crosshair
  turns red only on a player you may hit right now.
- **Safe places:** nobody can be hit aboard a ship, in a space station, in space or on a spacewalk, in a speeder or train,
  in god mode or in Sandbox/Creative, or in their first 10 seconds after joining or after being defeated.
- **Kid-friendly:** a player defeated by another player **keeps every item**, whatever the death penalty says, and
  respawns at the heal tank; everybody reads *"X defeated Y"*.
- **Duels:** the **Alliances** tab has a **Duels** section with a **Challenge** button for every online player. The other
  player can accept or decline. **Nobody dies in a duel:** whoever goes down first loses, gets straight back up and both
  read who won. **Give up** ends it, and so do leaving or 5 minutes.
- PvP is set in the game, not on the world-creation page, which has no room left for it.

### 📖 Codex → Enemies (#2971, thanks to Justus)

- **A tablet with all the enemies:** Justus wished for a page with every enemy, from UFOs and spaceships to drones, with
  damage, health and names. The **Codex** now has an **Enemies** chapter: space drones, UFOs, cruisers and raider ships in
  space, and scan drones, Guardian robots, hunters and robbers on the ground. Each entry shows the enemy's **health**,
  **damage** (and its stronger kind's), its **loot**, what it is and **a tip how to beat it**.
- **Meet it to fill it in:** an entry reads **???** until the enemy has come within weapon reach of you, on foot or in
  your ship. The first meeting says *"New Codex entry: …"*. The numbers are the game's own, so they are always right.
- **Side fix:** robbers' close-range damage now uses each robber's own strength.

### 🌳 The giant tree is mahogany (#2968, thanks to Lyxette)

- **Patch it seamlessly:** Lyxette wanted wood in different colours, above all a dark mahogany from the giant tree,
  because a trunk part mined by accident could not be repaired without a different colour showing. Mining a **Giant
  mahogany trunk** now gives **two Giant mahogany logs**, which place the same trunk again — same colour, same grain.
- **One colour everywhere:** the giant tree's bark is the same dark red-brown on every planet. Common trunks keep their
  planet's own colour, and the pale birch stays light.
- **Any recipe:** a giant mahogany log is a log like any other, so every wood recipe takes it.

### 🏗️ For builders and world makers (#2969, #2970, thanks to Justus)

- **Back to my ship without waiting (#2969):** in a **Sandbox** or **Creative** world, or when the world admin set you to
  Creative, the 3-minute wait on **Back to my ship** is gone. Use it as often as you like.
- **Planet types & frequency (#2970):** Justus wanted to set how common each planet type is, and to put one at 100 % so
  only that kind appears. The page, now called **"Planet types & frequency…"**, shows each type's **share of the planets
  in %**. **Only this** on a row leaves just that type, **All normal** gives an even mix, and **Reset** goes back to the
  game's own mix. Your home planet stays a varied world. This applies to new worlds.

### 🛠️ For tinkerers

- **Enemy data (#2971):** `data/enemies.json` (9 kinds, tiers normal/elite/camp) is what the server builds every drone,
  UFO, cruiser, raider ship, Guardian machine and robber from (`GameServer.NewEnemy`); the built-in `EnemyCatalog`
  defaults equal the old constants, and a test pins the file to them, so balance is unchanged. Meetings are
  `PlayerState.EnemiesMet` (persisted) and `EnemyLog` (NetCodec 306); the chapter is drawn by `EnemyCodexText`
  (Client.Core).
- **PvP (#2972):** `PvpRules.Refusal` holds the rule table; `GameServerPvp` adds the guards and duels;
  `GameServerSwing` (cooldown, energy, damage) was extracted from `AttackCombatEntity`. `Respawn.SparedByPvp` keeps a PvP
  defeat free of loss. New messages `PvpTargets` (307), `DuelIntent` / `DuelNotice` (308/309); an older peer drops them,
  so no protocol bump.
- **Wood (#2968):** `giant_log` is now an item of the `logs` group that drops itself ×2; `FloraTints.Mahogany` is fixed.
- **Planet mix (#2970):** `PlanetTypeMix` (Client.Core) computes the shares and the two shortcuts.
- **For hosters:** the WorldHost and report-host images were rebuilt for the shared-model changes and roll with this
  release; the AI backend image is unchanged.

## [2026.10.27] — 2026-10-25

The backpack release: a small fix from a playtest on the evening of the explorer release. When something you mine tops up
a stack in your **backpack**, the game now **tells you where it went** instead of leaving the hotbar unchanged. The
2026.10.26 **"What's new?" notes are now in all fourteen languages**.

ℹ️ **Compatibility:** nothing changes for saves. The **save version stays 6**, the **terrain generation stays 29** and
the network protocol stays at **version 11**. There are no new blocks. As always, keep game and server on the same
version: the desktop game updates itself at start, and the browser is always current.

### 🎒 Your find is in the backpack (#2964)

- **What happened:** after cutting a pale birch, the **Pale wood log** seemed never to arrive, even with a free
  quick-bar slot. Nothing was lost. A find first tops up a stack of the same thing you already carry, and that stack
  was in the backpack. The hotbar stayed as it was, and the pickup icon still flew into it.
- **Now:** the pickup row above the hotbar reads **"+1 Pale wood log · in your backpack"** whenever the item has no stack
  on the quick-bar. The first time it happens, **VEGA tells you once** where your find went and how to put it on the
  quick-bar (it stays quiet if you have switched VEGA's hints off). The manual explains where a find goes.

### 🌍 What's new? in every language (#2227)

- The 2026.10.26 entry of the in-game **"What's new?"** feed now reads in all twelve community languages, not only in
  German and English (#2963).

### 🛠️ For tinkerers

- **Backpack hint (#2964):** `InventoryDiff.OnlyInBackpack` (Client.Core) drives the feed suffix `hud.pickup.backpack`.
  The server's `GameServerBackpackHint.cs` raises the once-only advisor hint `vega.hint.backpack_pickup`. Its once-flag
  is `vega:hint:backpack_pickup`.
- **For hosters:** the release ships the usual dedicated-server image; WorldHost, report-host and AI backend images are
  rolled as built on `main`.

## [2026.10.26] — 2026-10-24

The explorer release. You can now give the **systems, planets and moons you have visited a name of your own** — only you
see it. **Every kind of tree drops its own wood and leaves**, and every wood recipe takes any log. Jellyfish no longer
**jump back and forth over a frozen sea**, frozen seas and snowy peaks **show as ice and snow in the far view**, and the
**Field Medkit says why** when nobody near you is hurt. Lamp light no longer **stops at a chunk border** after you build,
guardian drones stay **out of your tunnels**, and land animals no longer stand **on your spaceport floor right after
loading**. Thanks to Lyxette, Justus and Jonah, who is now in the credits.

ℹ️ **Compatibility:** nothing changes for saves. The **save version stays 6**, the **terrain generation stays 29**, the
network protocol stays at **version 11**, and there are no new blocks — four tree blocks just drop their own items now. As always, keep game and server on the same version: the
desktop game updates itself at start, and the browser is always current.

### 🪐 Your own names for the places you discover (#2952)

- **Name it:** Justus wished for planet names of his own — "you are the explorer, after all!" A system you have entered
  and a planet or moon you have landed on can now get **your own name** in **Tab → Map** ("Your own name — only you see
  it"; leave it empty for the original name).
- **Everywhere you look:** the name shows on the map list and detail (with the real name small underneath), the flight
  chart, the radar, the scanner, the target lock, the HUD location, the loading screen, the planet map and the arrival
  message. Names are private and stored with your player, up to 24 characters each.

### 🌲 Every tree its own wood (#2958)

- **Own items for every tree kind:** cutting a pale birch-like tree gave the standard **Wood Log**, and the second and
  third kinds of leaves and the blossom crowns gave plain **Leaves**. They now drop **Pale wood log**, **Leaves (kind 2)**,
  **Leaves (kind 3)** and **Blossom leaves**, which place their own block again.
- **Any log will do:** all 18 wood recipes, the field kitchen's research and the firewood wish take **Logs (any kind)** —
  the standard log is used up first. The crafting, research and vendor lists show the group, and VEGA's tips and the
  missing-materials line count it too.

### ❄️ Frozen seas and the far view — thanks to Justus and Jonah (#2955, #2956)

- **Calm jellyfish over a frozen sea (#2955):** two jellyfish over a deep frozen tundra sea seemed to blink — they jumped
  between the ice and the seabed every tick, because the game did not look through the ice to the water's real top. They
  now float calmly over the ice, and they spawn over it instead of under it. An open deep sea got the same fix.
- **Ice in the far view (#2956):** the **Far view** drew every frozen sea, pond and river as open water, and far
  mountains had no snow. Frozen water now shows as ice, and far land wears the same snow and ice as the near chunks.

### 🩹 The Field Medkit says why (#2957)

- When everyone in reach is at full health, the **Field Medkit** is refused with "Everyone near you is already healthy
  — the medkit only heals injuries." It no longer costs energy or starts its cooldown for nothing. The manual has a
  medkit paragraph now.

### 💡 Light, drones and animals — thanks to Lyxette and Justus (#2950, #2951, #2960)

- **Lamp light crosses chunk borders (#2951):** after you built near a lamp, its light could stop dead at a chunk
  border. Placing, mining or recolouring a lamp, or opening and closing cells in its reach, now redraws every chunk the
  light reaches. Loaded chunks with lamps refresh their neighbours too.
- **Guardian drones stay out of your tunnels (#2950):** Lyxette raised the ground of his spaceport by five or six blocks
  and found a guardian drone patrolling inside his tunnels, its body in the roof. A drone now measures from the real
  ground, never flies or gets knocked into blocks, and a buried drone is lifted out. A drone whose spot lies under a roof
  or a floating platform now appears on top of it.
- **No animals on your floor after loading (#2960):** land animals still stood on Lyxette's walled spaceport, but only
  right after he loaded the world. The first animals were placed before the ground around you was loaded, so the game
  could not see your floor. They now wait for the ground (at most six seconds), so the floor rules hold from the first
  animal on.

### 🖥️ Menus

- **System Check in line (#2953):** the main menu's **// SYSTEM CHECK** box and title sit on the menu column's line, and
  the loading screen and the save/host screen's title follow the same lines.

### 🙏 Credits

- **Jonah** is now in the README and the in-game Credits — his F1 reports calmed the jellyfish over the frozen sea and
  taught the medkit to say why.

### 🛠️ For tinkerers

- **Recipe groups (#2958):** an item can belong to a group (`ItemDefinition.Group`), and a recipe ingredient, a research
  cost or a wish can name one (`{ "item": "wood_log", "group": "logs" }` — the item is the representative, used up
  first). `MaterialPool`, `CraftGate` and `BlueprintResearch` are group-aware; the content validator rejects unknown
  groups, a representative outside its group and two ingredients drawing on one item. `tools/merge_recipe.py` writes the
  group of an editor recipe's log. Items are stored by key, so no save-version change.
- **Private place names (#2952):** `PlayerState.PlaceNames`, `SetPlaceNameIntent` (NetCodec 305), and per receiver
  `NetBody.CustomName` / `NetStarSystem.CustomName`; the generated `Name` stays every key.
- **Light reach (#2951):** `ClientWorld.LightReachThrough` + `LightReach.ChunksTouched` (Client.Core) decide which chunks
  an edit re-meshes.
- **Creatures (#2955, #2960):** `FluidRestY` rests a fluid probe on an ice lid (`GameServerCreatureIceLid.cs`); the first
  fauna batch after a join or landing is queued (`QueueFaunaSeed`) until the spawn ring's ground is loaded
  (`GameServerFaunaSeed.cs`). Drone clearance lives in `GameServerDroneClearance.cs`.
- **For hosters:** the WorldHost and report host images were rebuilt for the shared-model changes and roll with this
  release; the AI backend image is the same as in 2026.10.25.

## [2026.10.25] — 2026-10-24

The housekeeping release. Lyxette's reports bring **64 Power Relays** for the rim of a big spaceport, **torch light that
no longer shows up as tiles**, a **sky ray that keeps its wings out of the walls**, big animals that stop with their
**head outside a wall**, and crawlers that no longer climb **tree crowns**. The crafting card now **counts the gear you
wear**, prompts **no longer stay over the main menu** after you leave a world, the main-menu buttons show their
**icons** again, and **long space flights no longer pile up memory**. The portal handles account deletion, privacy and
large save uploads properly. Under the hood the whole game was tidied up — without changing how it plays.

ℹ️ **Compatibility:** nothing changes for saves. The **save version stays 6**, the **terrain generation stays 29**, the
network protocol stays at **version 11**, and there are no new blocks. As always, keep game and server on the same
version: the desktop game updates itself at start, and the browser is always current.

### ⚡ Power, light and animals — thanks to Lyxette (#2879–#2881, #2943–#2945)

- **64 Power Relays per base (#2879):** Lyxette finished a 95 × 95 spaceport and wanted **Sentry Posts** on its rim,
  but 32 relays did not reach that far. A base now carries **64 relays**. The chain is also only walked again when it
  changes, instead of every ten seconds — a big chain no longer costs a hitch, which mattered most in the browser.
- **Torch light without tiles (#2881):** a torch-lit floor looked like a grid of block-sized tiles, because each face
  had one light value for all four corners. Every corner now gets its own value, so the light falls off smoothly
  across the floor. Chunk building did not get slower.
- **A sky ray's wings respect blocks (#2943):** a sky ray slept next to a roof with its wings four blocks deep in the
  concrete. Its whole wing disc now counts: it rises over a roof beside it, turns at a wall, and never spawns with its
  wings in a wall.
- **Big animals stop with their head outside a wall (#2944):** a big land animal used to stop with its head inside a
  wall. It now checks the way to its head. Hills, stairs and walking along a wall still work.
- **Tree crowns carry fliers only (#2945):** a crawler could climb up a tree crown that reached the ground, and a
  land animal could be lifted onto a crown. Now only animals that fly use leaves as ground. Birds still perch in the
  crowns, and an animal already on a crown climbs down.
- **The manual answers more (#2880):** how fast hunger drops on each setting (a full bar lasts about 9 / 5½ / 3⅓
  minutes on Slow / Normal / Fast), what pauses the world (Esc, F1/F2, a report reply, cutscenes), and that a **Sentry
  Post** runs on base power.

### 🎒 Crafting, menus and building

- **Worn gear counts for crafting (#2937):** wearing oxygen tank I left the **Oxygen Tank II** card grey, although
  the server would have accepted the craft. The card now counts the gear you wear and tools changed in the bio lab,
  just like the server, and it checks the room for a ×N order the way the server does.
- **Prompts go with the world (#2936, #2925):** when you left a world, up to 14 screens stayed behind invisibly —
  launch and vendor prompts, the respawn prompt, an NPC dialog, the trade screen, an open star chart and others. An
  open launch prompt could even stay over the main menu. They are now cleared with the world.
- **Main-menu icons are back (#2924):** fifteen menu and system-check icons were imported in the wrong shape, so the
  buttons showed no icon. They show their icons again.
- **Smaller menu fixes (#2926):** after a "name taken" retry the name field shows the new name; in the browser the
  "New world?" question and the name prompt open on top of the other panels; the fleet notices wait while the world
  rules or a password prompt are open.
- **Board hint and ping (#2926):** the hint to board your parked vehicle now uses the real boarding reach, and the
  crosshair ping only hits what the other world rays hit.
- **Building at the edges (#2927):** the second half of a bed and the extra cells of a multi-cell form now refuse a
  doorway and water just like the first cell, and the "don't wall yourself in" check also works west of the world
  seam.

### 🚀 Space

- **Long flights stay light (#2938):** every drone, UFO, raider, pod or drop in space got its own materials and
  textures, and despawning freed neither until you returned to the menu. They are now freed with the object, so a
  long flight no longer grows memory. Everything looks the same.

### 🌐 Portal and reports (hosted worlds)

- **"Not your world" instead of a server error (#2919):** a signed-in player who is not a world's owner got a server
  error on the owner-only actions. They now get a clear refusal.
- **Deleting your account deletes everything (#2920):** your rescue codes are now erased with your account, and the
  privacy page lists them among the data we keep.
- **Reply keys stay in the inbox (#2921):** the report inbox's admin export and read API no longer carry the key that
  lets a reporter read their replies.
- **Save uploads up to the full limit (#2922):** a save upload between 30 and 50 MB was cut off before the portal
  could check it. Uploads up to the portal's limit go through now.

### 🔒 Security

- **certifi 2026.10.23** for the AI backend drops the compromised emSign root certificates (#2940), and the asset
  tools use **Pillow 13** (#2939).

### 🛠️ For tinkerers

- **Code-health refactoring (#2883, #2884–#2915):** `GameServer` is one core plus 14 `*System` subsystem classes
  behind facade partials (ADR 0019); admin commands, block placement, intent dispatch and the tick order are tables;
  `PlayerSession` bookkeeping is grouped into components; the big client classes (`PlayerController`, `GameBootstrap`,
  `CraftingTechShipUI`, `SpaceView`, `HudUi`, `UiMainMenu`) are partial files by concern; 13 in-world panels share the
  `UiPanel` base (`Game.Context`), 19 rig views live in `RigViews` (`Game.Views`); `Messages.cs` is 26 domain files; a
  code-health ratchet keeps long methods and files from growing.
- **#2929 follow-ups:** `IServerHost` has 15 members (#2931); the crafting rules (`CraftGate`, #2932), the story client
  state (`StoryClientState`, #2933) and the cruise E-key rule (`CruiseInteractRules`, #2934) are tested Client.Core
  classes; one `ModelKit` replaces the copied model helpers (#2935). The extractions that would not pay off are
  recorded with their reopen triggers on #2929.
- **Contributions by ahmdkaml:** one shared `DrivenTransport` for the protocol and hardening suites (#2781, #2917) and
  one builder for the palette-remap SQL of SQLite and PostgreSQL (#2782, #2918). Thank you!
- **Story packs (#2927):** the validator prints cutscene numbers culture-invariant, still warns about leads on a
  player pack with a bad lead type, and treats a numeric tutorial reward of 0 as set (C# and
  `tools/validate_story_pack.py`).
- **Tests (#2923):** the PlayMode join test waits for the server's ready line; tests that set `BBS_*` variables share
  one collection.
- **Protocol:** the unused `WeatherForecastRequest` is retired; its tag 200 stays reserved, no protocol bump (#2928).
- **For hosters:** the WorldHost and report host images were rebuilt with this release; the AI backend image was
  already rolled with the certifi update.

## [2026.10.24] — 2026-10-21

The woodland release. New worlds grow **real forests**: **ten new tree shapes** from birch and oak to the tree fern
and the glowing lantern tree, **every kind of tree on a planet actually grows**, woods **mix several kinds**, and
crowns come in **three looks per world**. **Glowing plants are special again** — most worlds glow a little or not at
all. The **animals get eyes, horns, glow patterns and 16 new coat patterns**, and every planet dresses its fauna in its
own theme. Lyxette's reports bring **fire that leaves the tree trunks standing**, crates and beds that don't burn, and
**data cubes that go quiet** once you have their fragment. In the browser the **HUD stands the right way up** again.

ℹ️ **Compatibility:** the **save version rises to 6** (six new blocks: two more kinds of leaves, blossom leaves, a pale
wood log, the saguaro and the lantern fruit), the **terrain generation to 29** and the network protocol stays at
**version 11**. Existing saves are converted when they are first opened and keep their landscape; the new trees, the
mixed woods, the glow level and the rarer Fifi plant come on worlds created with 2026.10.24. The new crown and bark
looks, the animal looks, the softer glow by day, the fire rules, the data cubes and the browser fixes come to every
world, old saves included. Game and server must both be on 2026.10.24 — a server with another block set turns an older
game away at the door. An older game cannot open a save once 2026.10.24 has opened it.

### 🌳 Real forests on new worlds (#2848–#2856)

- **Ten new tree shapes (#2853):** **birch**, **oak**, **column**, **umbrella**, **blossom tree**, **tree fern**,
  **bottle tree**, **spiral**, **ball tree** and the **lantern tree** — it grows only on luminous worlds and carries a
  glowing **Lantern fruit** that is always edible and grows back after two minutes. The classic kinds come in shape
  variants of their own (#2854).
- **Every kind of tree really grows (#2848):** the first and last trees of a planet's list almost never grew — jungle
  trees made up 0.2 % of the jungle planet's trees, and deserts were 82–100 % dead snags. Now a jungle world grows about
  nine kinds of tree instead of four, and on a desert the dead snags fell from 84 to 16 %.
- **Mushroom and crystal trees (#2849)** finally grow — on alien grass, mycelium and crystal.
- **The saguaro (#2850)**, the tall desert cactus, is its own block now.
- **Mixed woods (#2852):** three in ten trees of a grove are of another kind.
- **Three crowns per world (#2851):** two more kinds of **Leaves**, **Blossom leaves** and a **Pale wood log**. Each kind
  has its own look, colour and scanner name — and a tree's fruit, leaves and trunk are always equally toxic (or not).
- **New textures (#2855):** 28 new ones — 14 leaf crowns, 4 blossom crowns, 5 barks, 3 pale barks, the saguaro and the
  lantern fruit. The new crowns and barks show up in every world, and the three leaf kinds of a world always look
  different. Neighbouring groves drift gently in colour (#2856).

### ✨ Glowing plants are special again (#2857–#2859)

- **A glow level per world (#2857):** glowing plants grew on almost every world. Now four in ten worlds have none, three
  a few, two the usual amount and one in ten is a luminous world. Crystal and ashen worlds always glow at least a little,
  and caves keep their **Glow Moss**, **Glow Threads** and **Prism Bloom**.
- **The Fifi plant (#2859)** with its glowing blossoms grows on about every third world instead of nearly all of them.
- **Softer by day (#2858):** plant glow fades in daylight, the **Frost Flower** no longer glows, and glowing plants cast
  light in their world's colour.

### 🦓 Animals with eyes, horns and patterns of their own (#2860–#2868)

- **Hides you can see (#2860):** almost half the hides looked like a flat colour in the game. Now every hide shows its
  pattern, coarse hides are drawn bigger, and fine hides no longer shimmer in the distance.
- **Fair choice (#2861):** glowing hides went to three in ten of all species. Now no hide is worn by more than about one
  species in sixteen, and winged animals choose from twelve hides instead of six.
- **Every planet has its fauna theme (#2868):** desert animals no longer wear coral and lichen. Each planet's theme comes
  from its plants, temperature and water, and each world has a favourite hide family and pattern group. A pet, a clone
  or a cross keeps the look of its home world.
- **Glow patterns (#2862):** glowing species shine in one of seven patterns — spot rows, freckles, veins, rings, side
  lines, blotches or glowing tips, each in a luminous colour.
- **16 new coat patterns (#2863):** giraffe, dalmatian, pinto, cheetah, jaguar, tabby, brindle, okapi, ladybird, poison
  frog, salamander, eye spots, tortoise, diamondback, chevrons and lengthwise stripes — 33 patterns in all. Small
  animals get a darker back.
- **Bold colours (#2864):** about one patterned species in five wears black, white or cream marks or warning colours.
- **Herds (#2865):** in a herd every animal has its spots in a different place.
- **Eyes (#2866):** ten eye looks — round, button, slit, goat, compound, ringed, double, star, oval and gleaming.
  Glowing species have a shining iris, and on small square heads the eyes sit in front of the face instead of inside it.
- **Horns (#2867):** five horn textures and a horn colour per species; fangs, tusks and teeth get a tone of their own.

### 🔥 Fire, crates and data cubes — thanks to Lyxette (#2872–#2874)

- **Trunks survive a brush fire (#2872):** Lyxette burnt off the bushes so they would not grow back — and the giant
  tree burned with them. Now the **Wood Log**, the **Pale wood log** and the **Giant tree trunk** no longer burn.
  Leaves, needles, fronds and plants still do, so a forest fire strips the crowns and leaves the trunks standing — a
  log house is safe too. The **Tainted Log** keeps burning.
- **Crates and beds don't burn (#2873):** the **Wood Box**, the **Bed** and the **Stretcher** no longer catch fire.
  A burnt crate left its contents behind under the ash, and a burnt bed left its foot end. The **Rug** still burns.
- **A recovered data cube goes quiet (#2874):** once its fragment is in your collection, a cube rests on the ground,
  its light is off, it stops humming and glows a faint steady green. Other players still see it live. It says
  "✓ Fragment already in your collection" now.

### 🖥️ The browser and the reports (#2843–#2846)

- **The HUD the right way up (#2843):** in the browser on some graphics cards the HUD stood upside down. It now checks
  which way its picture lies and turns it upright.
- **Screenshots are pictures again (#2845):** a screenshot from the browser came out as three squeezed copies of the
  frame. Reports now carry a clean picture.
- **Reports say how the frame was drawn (#2844):** a report now lists the graphics settings, so a display fault can be
  traced faster.
- **No animal over dug-away ground (#2846, Lyxette):** a sleeping animal floated over Lyxette's moat — animals stood at
  the height the ground had before it was dug away. Now they fall, the edge of the hole is a cliff for them, and a bird
  whose perch is gone flies off.

### 🫁 Air

- **A holed room notices at once (#2870):** on a busy server a room that had just sprung a leak could refill its air
  once more before it noticed. The check now finishes an ordinary room's refill in one go.

### 🌍 Texts

- The "What's new?" notes of 2026.10.23 are now available in the twelve community languages too (#2842).
- The new tree and block names and the data-cube texts are translated into all 14 languages.

### 🛠️ For tinkerers

- **Generation 29:** the grove pick flattens the grove value through a measured CDF table and weighs each palette entry;
  `GlowLevel` per world (`None`/`Low`/`Normal`/`Luminous`) drives the surface rosters, coverage and pick weights;
  older generations are bit-for-bit unchanged (`WorldGenerationGoldenTests`). Save version 6.
- **New blocks:** `tree_leaves_b`, `tree_leaves_c`, `blossom_leaves`, `wood_log_b`, `saguaro`, `flora_lantern_fruit`.
  Every tree kind is built from its leaf slot; toxicity is shared per tree. `docs/developer/WORLD_GENERATION.md` §46.
- **Creature looks:** `FaunaThemes` (override with `faunaTheme` in `data/planets.json`); `NetCreature.LookPlanet` and
  `LookSeed` are additive, name-keyed fields (no protocol bump) stamped into companions, clones and crosses;
  `LitColor._Glow` (default 0) in every `UnityPerMaterial` cbuffer. New tools `tools/ai-assets/heal_seams.py` and
  `gen_coat_tiles.py`.
- **Fire:** `TreeWood.Keys`, `wood_crate`, `bed` and `stretcher` lost `flammable`; the guard test
  `NothingThatCarriesState_Burns` keeps container and machine blocks out of the fire.
- **Browser:** `Visor.shader` pass 4 reads a HUD-orientation marker into a 1×1 probe; `reportJson.graphics`;
  `ReadbackPixels` (Client.Core) always reads RGBA32. The WebGPU dead ends are in `docs/developer/URP_MIGRATION.md`.
- **For hosters:** the WorldHost image was rebuilt with this release (Shared changed); the report host and the AI
  backend are unchanged.

## [2026.10.23] — 2026-10-20

The variety release. Plants and animals no longer look alike from planet to planet: **every planet grows its own
shapes** of leaves, bushes, grass, ferns and flowers, **twelve new bushes and plants grow side by side** on new worlds,
**blossoms and berries show colours of their own**, and **every planet's animals wear their own hides and coat
patterns**. In your hand, **tools are made of wood, metal, rubber or glass**, **every gadget has its own shape**, and
ore is a lump of stone instead of an empty fist.

ℹ️ **Compatibility:** the **save version rises to 5** (twelve new plant blocks), the **terrain generation to 28** and
the network protocol stays at **version 11**. Existing saves are converted when they are first opened and keep their
landscape; the new plants and the mixed meadows grow on worlds created with 2026.10.23. The new looks, colours, animal
coats and tools appear in every world, old saves included. Game and server must both be on 2026.10.23 — a server with
another plant set turns an older game away at the door. An older game cannot open a save once 2026.10.23 has opened it.

### 🌿 Every planet grows its own plants (#2832, #2834, #2835)

- **Plants in many shapes (#2832):** the leaves of the trees, the conifers' needles, palm fronds, giant leaves, bushes,
  plants, tall grass, ferns and flowers each come in several looks — 59 new ones: heart-shaped, feathery, lobed or
  willow-like leaves, round or spiky bushes, daisies, tulips, bells, poppies … Each planet grows one look of each kind,
  in its own colour, so the forest on the next planet really looks different.
- **Colourful blossoms and berries (#2834):** flowers, berry bushes, orchids, lilies, mushrooms and the other flowering
  plants show their blossoms, berries and caps in a colour of their own instead of the colour of their leaves — and the
  plants of one kind mix two or three colours across a meadow.
- **Grass that fits the planet (#2835):** the small grass tufts on the ground take the planet's grass colour instead of
  always being Earth green.

### 🌼 Twelve new plants, side by side (#2833)

- **New on worlds created from now on:** the **Redberry Bush**, **Blossom Bush**, **Feather Bush**, **Weeping Shrub**,
  **Needle Bush**, **Frostberry**, **Clover**, **Daisy**, **Thistle**, **Wild Herb**, **Foxtail Grass** and **Lupine**.
  The Redberry Bush and the Frostberry give berries (toxic on a world whose species is toxic — scan before you eat), the
  others plant fiber.
- **Mixed meadows:** a meadow is no longer one kind of plant in big patches — several species grow next to each other,
  while a glade still has a plant that sets its tone.

### 🐾 Every planet's animals look like their own species (#2829–#2831)

- **A planet's animals no longer repeat (#2829):** an animal's hide and build came from its place in the list, which is
  the same on every planet — the third animal of every world wore scales. Now every planet's animals get their own hides
  and builds, and four hides that never appeared show up too. An animal keeps its hide when it gets angry or tame.
- **Coat patterns (#2830):** stripes, tiger stripes, spots, rosettes, patches, speckles, marbling, scale bands, a saddle,
  a back stripe, an eye mask, tail rings, socks and more — 16 patterns in a second colour of the animal's own.
- **24 new hides (#2831):** wool, down, fine feathers, leather, armour plates, snake and lizard skin, fish scales, bark
  with moss, honeycomb, lichen and more — 49 in all. Head, legs and body may wear different hides, the skin no longer
  stretches over big animals, and every animal of a herd is a touch lighter or darker than the next.

### 🧰 The things in your hand (#2836–#2838)

- **Tools with materials (#2836):** every part of a tool, weapon or gadget is made of something — wood grain, brushed
  metal, a rubber grip, glass, glowing energy, crystal, leather, stone, bone or carbon — tinted in the part's colour. Your
  own tool designs get them too.
- **Every gadget has its own shape (#2837):** the binoculars have two tubes, the camera a lens, the field medkit is a
  case with a cross, the fluid pump has a hose, the paint tool is a brush, the weather scanner has an antenna … The 21
  gadgets used to look the same; the **Remote Control** finally shows the model it always had.
- **Ore in your hand (#2838):** iron, copper and the other ores and minerals lie as a small lump of their stone in your
  palm instead of an empty fist.

### 🌍 Texts

- The "What's new?" notes of 2026.10.22 are now available in the twelve community languages too (#2839).
- The new plant names and the texture editor's material names are translated into all 14 languages.

### 🛠️ For tinkerers

- **Flora looks:** `data/blocks.json` `"looks"` (`<block>_look<n>` texture keys); `FloraLooks.IndexFor(seed, location,
  block, n)`; `BlockTextureAtlas.SetLooks` repaints the block's own slot (variants follow, no re-mesh). A texture pack or
  world texture of the block wins; looks are publishable world textures and listed under their block in the texture
  editor. Art rules: `docs/developer/ART_BIBLE.md` §4.
- **Accents:** `"accent": true` → `FloraAccent.hlsl` (both pipelines); the plant's pick rides as 0.1/0.2/0.3 on its
  cutout code in TEXCOORD2.x (`ChunkMesher.AccentCodeAt`).
- **Generation 28:** `FloraCatalog` wave with `MinGeneration: 28`; `WorldGenerator.Flora` mixes 40 % of the columns
  (`MixedFloraShare`); `FloraForm` packs 7-bit catalog indices (bits 18/19, older forms decode unchanged); save version 5.
- **Creatures:** `Client.Core/Creatures` — `CreatureHides` (one table, temperament pools, per-part pick), `CreatureCoat`
  (seed from `VoiceSeed`, patterns, jitter), `CoatMasks`, `CoatBake`, `TiledCube`. `docs/developer/CREATURE_RIG.md`.
- **Held items:** `heldModel` parts take `"m"` (12 `held_*` tiles, publishable world textures); `HeldMaterialRules`
  (colour rule, metre UVs); Gadget is a shaped kind; ore lumps from the block tile. `docs/developer/HELD_ITEMS.md`.
- **Assets:** 108 new OpenAI tiles via `gen_textures.py` / `gen_creatures.py`; `bake_leaf_alpha.py` reads the look keys
  from `blocks.json`.
- **For hosters:** the WorldHost image was rebuilt with this release (Shared changed); the report host and the AI
  backend are unchanged.

## [2026.10.22] — 2026-10-19

The cosy release. The game got warmer and calmer: **your ship feels like home** — warm lamps, a warm evening light and
soft colours as soon as you are aboard or under a roof in your base — **rain drums muffled on the hull**, **a campfire
crackles and sparks**, **the night sounds like the world you are on**, and **you can lie down in a bed**. A new
**Cosiness** slider sets how strong it all is. On top: the picture outside is softer, torches finally light in their
own amber, and the hand scanner no longer flickers in your hand.

ℹ️ **Compatibility:** the **save version stays at 4**, the network protocol stays at **version 11** and the **terrain
generation stays at 27** — existing worlds keep their landscape. Game and server should both be on 2026.10.22 (the
server now tells blades from guns by their range, so the plasma sword hits as a blade only on a 2026.10.22 server).
Existing ships get the warm lamps on their next build; a lamp you changed yourself stays as you left it.

### 🛋️ The ship is home (#2813–#2816, #2818, #2824)

- **A warm home picture (#2813):** aboard your own ship — or under a roof inside your own base — the picture turns warm
  over a second or two. The planet's colours stay outside, shadows soften, and the harsh contrast of the world drops away.
- **Cabin light by the time of day (#2814, #2815):** the cabin glows warm white by day and amber in the evening — on a
  planet by the planet's sun, out in space by your own clock.
- **Warm lamps in the living rooms (#2816):** quarters, medbay, workshop and cargo hold get warm-white ceiling lamps; the
  cockpit and the console keep their cool working light.
- **Small things at home:** tiny warm motes drift near the lamps (#2818), and a vital that runs low beeps once instead
  of every few seconds — its bar keeps blinking (#2824).

### 🎚️ The Cosiness slider (#2820, #2822)

- **Settings → Graphics → Cosiness** (0–100 %, default 50 %): warmer colours, softer shadows and contrast, and towards
  100 % a little more glow around lamps. Strongest at home, gentle on calm worlds, weaker on harsh ones and in storms,
  and switched off when danger is close. It only changes how the game looks, never how it plays, and costs no frame
  rate — in the browser too. At 0 % you see the plain picture.
- **Glowing plants breathe (#2822):** glowing mushrooms and plants slowly brighten and dim, so a glowing forest moves
  like a slow wave at night. **Reduce flashes** holds them steady.

### 🌧️ Sound (#2805, #2806, #2817, #2825)

- **Rain on the hull (#2805):** under any roof — your ship, a house, a cave — you still hear rain, wind and thunder,
  muffled and quieter.
- **A campfire crackles (#2806).**
- **Nights that fit the world (#2825):** after dusk a quiet layer chosen by what the world is like — crickets where it is
  green and mild, frogs by the water on warm humid nights, a soft wind on cold or barren worlds, a low hum among fungus,
  soft chimes among crystal. Lava, ash, poisoned and airless worlds stay silent, and rain or storms take over.
- **Your hatch hisses shut (#2817)** behind you when it leads outside.

### 🛏️ Rest and campfires (#2821, #2823, #2826, #2819)

- **Lie down in a bed (#2823):** **E** on a bed, a crew bunk or at your ship's quarters lays you down — it still sets
  your home spawn. The view settles onto the pillow, the screen dims to a warm glow, the music turns quiet and VEGA wishes
  you a good night. Move, jump or press **E** to get up. It is just for the cosy moment: no time skip, no bonus.
- **Campfire sparks and smoke (#2821):** a lit campfire sends up sparks and a thin column of smoke; a block on top
  stops it.
- **Two new swatches (#2826):** the **Dye**/**Glow** palette has an amber and a warm white for cosy room lights (20
  colours).
- **A faint draught (#2819):** plants out of the wind — indoors, in caves, under a roof — stir gently instead of standing
  frozen.

### 🎨 A softer picture and calmer effects (#2803, #2804, #2807–#2811)

- **Softer contrast (#2803):** the softer contrast from an earlier release only ever reached the main menu; in the world
  it stayed much stronger. Now the world is as soft as intended.
- **Lamps in their own colour (#2804):** torches, lanterns and campfires light in their real amber instead of a pale
  yellow, and coloured lamps keep their colour.
- **Reduce flashes (#2807)** now also softens lightning — the screen and the landscape only brighten softly — and holds
  flickering lights steady (the emergency lamp of a damaged ship, engine and wormhole light). **Mute alarm sirens**
  (formerly *Mute crystal alarm sirens*) silences your ship's hull alarm too.
- **Ambient motes (#2808)** float only in the open air, follow the effects density, and match the world: spores, ash,
  frost, petals, seeds, sand or salt.
- **Photos (#2809)** carry the same colours and glow as the game; the **menu blur (#2810)** fades in and out; **Reduced
  effects (#2811)** applies at once, also from the pause menu.

### ✋ The item in your hand (#2798–#2800)

- **No more flicker (#2798):** the hand scanner's blue flickered into skin colour, depending on the angle — the hand and
  the scanner shared a surface. The hand now always sits just behind the item; four other items with the same hidden
  problem are fixed too.
- **Scanners have a handle (#2799):** the **Hand Scanner** and the **Advanced Scanner** are held by a handle below,
  like a drill.
- **The plasma sword is a blade (#2800):** it used to recoil like a gun because of the word "plasma" in its name. Now a
  weapon counts as a gun only when it reaches farther than a melee strike (6 blocks), so the **Plasma Sword** is swung —
  and the server treats it as a blade too.

### 🌍 Texts

- The "What's new?" notes of 2026.10.21 are now available in the twelve community languages too (#2797).
- The new texts (Cosiness, resting in a bed, VEGA's good-night lines) are translated into all 14 languages.

### 🛠️ For tinkerers

- **Cosy look:** `GameBootstrap.AtHome` → `Sky` home blend → `UrpScenePost.SetCozyContext`; `ClientSettings.Cosiness` ×
  `Sky.CozyPlaceTarget`, baked into URP's LUT (grading only); `_Sc_IndoorColor` cabin fill, `_Sc_CozyLight`;
  `ChunkMesher.DisplayLight` linearises block-light hues at the per-vertex bake; `UrpCameraClone` for photos and the clip
  recorder (`-cosiness <0..1>`, `scripts/clip-manifests/cozy-check.json`). Rules: `docs/developer/ART_BIBLE.md` §6a
  (corrected, #2812).
- **Client.Core:** `AmbientMotes`, `NightAmbience.Pick` (by world data and a scan around the player, never by name),
  `ShipHatch.OpensToOutside`; 5 new night loops (`night_{crickets,frogs,wind,hum,chimes}`, SOUND_DESIGN §23, NOTICES).
  The 10 weather beds have a WebGL-only *Decompress On Load* override for the muffled bake.
- **Server:** `PlaceInteriorLights` dyes the living rooms' lamp `WarmLampTint` (`FFD8A8`); one rule `MeleeRules.IsRanged`
  (range > `MeleeReach` 6) for the aim check, the strength factor, the FX fallback and the held item.
- **Held items:** `HeldHands.ClearOf` pulls hand faces 2 mm behind a same-facing item face; guard `HeldHandsTests` over
  every data model.
- **For hosters:** the WorldHost image was rebuilt with this release (Shared changed); the report host and the AI
  backend are unchanged.

## [2026.10.21] — 2026-10-19

The in-hand release. Whatever you hold now looks like itself: **a dyed, glowing, shaped or painted block looks exactly
like that in your hand**, **every item sits in a proper suit hand**, and **taking an item out or putting it away is
animated**. On top: plants on beaches and in the sea no longer stand as cut-out cards, **a base now houses up to 32
residents**, area tools leave factories alone, and the browser game keeps flowing water, fires and who built what
across a reload.

ℹ️ **Compatibility:** the **save version stays at 4**, the network protocol stays at **version 11** and the **terrain
generation stays at 27** — existing worlds keep their landscape. Game and server should both be on 2026.10.21. Browser
worlds keep flowing water, fires and block ownership from their next save on; older browser saves load as before.

### ✋ The item in your hand (#2776–#2778)

- **The block's own look (#2776):** a block in your hand shows its dye, glow, form and paint design — the same as it
  will look once placed. Forms that span several blocks and beds show every cell; beds, campfires, rugs, flower pots,
  ladders, staircases, stretchers and trapdoors appear in their placed form.
- **A suit hand for every item (#2777):** tools and weapons sit in a fist, blocks and vehicles on the open palm, small
  things between two fingers and plants by the stem — in your painted suit arm. In third person, players carry what
  they hold.
- **Holster and draw (#2778):** switching items lowers the old one and raises the new one, with a quiet gear sound. Fast
  scrolling only draws the last item, using an item cuts the move short, and with **Reduced effects** the switch is
  instant.

### 🌿 Plants and bases (#2772–#2775)

- **Plants the right way round (#2772):** the **Dry Shrub** and the **Berry Bush** on a light ground stood as
  ground-coloured cards with the plant punched out. Now the plant is the part you see.
- **Eight plants redrawn (#2773):** **Salt Grass**, **Snow Bush**, **Coral**, **Palm Plant**, **Orchid**, **Water Lily**,
  **Seagrass** and **Rock Flower** are one clear plant each now, standing on the ground instead of floating a little
  above it.
- **Up to 32 residents (#2775):** a base houses one resident more than it has beds — now up to 32 (it stopped at 5). The
  resident list at the **Base Core** scrolls. Thanks to Justus for the report!

### 🛡️ Fixes (#2783–#2789)

- **Area tools respect factories (#2784):** a powerful drill that clears a small radius no longer breaks the blocks of
  a factory next to the block you aim at.
- **Reach across the north–south seam (#2785):** a block just across the seam where the world wraps from north to south
  can be mined and built on like any other block next to you.
- **Browser game keeps more (#2787–#2789):** flowing water, fires and who placed which block are saved in the browser
  too. After a reload water keeps flowing, fires burn out, and crystal drills recognise your buildings again. Importing
  a save into a used browser world leaves nothing of the old world behind, and an alliance is stored only once.
- Removing a player form with `/shapewipe` no longer also answers "cheats are off" (#2783).

### 🌍 Texts

- The "What's new?" notes of 2026.10.20 are now available in the twelve community languages too (#2767).

### 🛠️ For tinkerers

- **Held items:** `Client.Core/HeldBlockLook`, `HeldHands` (grips `fist`/`palm`/`pinch`/`stem`, overridable per item
  with `heldGrip`), `HeldSwap`; `HeldItem.AttachHand`/`AttachBlock`. New doc `docs/developer/HELD_ITEMS.md`.
- **Flora bake:** `bake_leaf_alpha.py` gains `GROUND_KEY`, `DARK_GROUND`, `ROOTED` and `BAKE_ARGS` (a full run now changes no
  tile); `gen_textures.py` `ON_BLACK`; guard `BlockTileAlphaTests`. `BaseResidentCap` 5 → 32.
- **Server:** one `IsBreakProtected` list for area bursts and the crystal drill/laser; `WithinReach` measures Z with
  `WrapDeltaZ`; `PostgreSqlWorldRepository.Dispose` no longer clears every pool in the process; the browser snapshot
  gains `FluidCells`, `FireCells` and `BlockEditRow.Owner`/`EditedUtc` (additive, no save-version bump);
  `StoredAlliance.NormalizePair` is shared by all three repositories.
- **Code health (#2790–#2792):** `GameServerAlliances.cs` is diffable again (no raw NUL characters); dead members and
  orphaned doc comments removed; one shared test `RecordingTransport` with a ratchet guard.
- **Tests and tooling:** every SQLite connection opens unpooled (+ guard), the tutorial tests' air budget (#2768,
  #2769); HUD-free world screenshots and a new README gallery (#2765, #2766); refreshed CI shard weights.
- **For hosters:** the WorldHost image was rebuilt with this release; the report host only got unpooled SQLite
  connections (#2770); the AI backend is unchanged.

## [2026.10.20] — 2026-10-18

The tidy-up release. We went through every old bug and open question left on our list and tied them off in one go.
**Big animals no longer stand inside each other**, **a friend can be locked as a target anywhere in the star system**,
and on new frozen worlds **nothing sits on the seabed under the sea ice** any more. **The landing map shows the terrain
right away** instead of a dark panel, the **travel screen draws the real star system**, and **your gamepad rumbles**
(on Windows). On top: monorail rides without the jump, footsteps on your ship, blocks that show their real faces in your
hand, body paint that reads the way you painted it, and drops in space that survive a server restart.

ℹ️ **Compatibility:** the **save version stays at 4** and the network protocol stays at **version 11**. The **terrain
generation rises to 27**: frozen seas and station traders change only in **new** worlds; existing worlds keep their
landscape. Game and server should both be on 2026.10.20 — a far friend shows on your radar only when both are. Three
things change in existing worlds: torso and helmet paintings switch sides (they now appear the way you painted them on
the canvas), six old factory recipes are rebalanced, and an old self-built ship hull that a block-adding update before
v2026.10.4 left broken is repaired once when the world opens, with a backup first.

### 🐘 Animals keep their distance (#2753)

- **No more animals inside each other:** every wild animal on the ground keeps a body-sized distance from every other
  animal, of any kind. Awake animals step aside, sleeping ones shuffle apart without waking up, and new animals never
  appear inside another one.
- Big herds now spawn and roam a little more spread out, and herds of giant animals still arrive complete.

### 🗺️ The landing map shows the terrain again (#2758–#2762)

- **No more dark panel:** on worlds made since 2026.10.14 the landing-pad chooser showed only the pads at first and the
  terrain came late — or never, if you picked a pad quickly. The map now appears **at once** (first a coarse version with
  a small "Mapping the surface…" note, then the sharp one a moment later), and in the browser it finishes too.
- The landing map no longer waits behind the planet globes that are drawn when you fly into space.
- New worlds are also created a bit faster: the server's water checks take about a third less time, with exactly the
  same results.

### 🚀 Space and travel (#2737, #2745, #2748)

- **Lock a friend anywhere in the star system (#2737):** a friend can be locked as a navigation target at any distance —
  an arrow at the edge shows the direction and the distance. A friend who took off from another planet shows as "Flying
  near …" with a dimmer pink blip on the radar.
- **The travel screen draws the real system (#2745):** the small system chart shows every planet, moon, belt and station
  where it really is, instead of made-up orbits.
- **Drops in space survive a restart (#2748):** floating salvage is saved with the world and is still there after the
  server restarts.

### ❄️ Frozen worlds and stations — new worlds (#2738, #2739, #2756)

- **Nothing under the sea ice (#2738):** villages, camps, factories, ruins and other structures no longer sit on the
  seabed below the ice — they stand on dry land or on stilts above the ice. The starter wreck too (#2756).
- **Every station is its own (#2739):** a station's quartermaster and its extra traders now differ from world to world,
  and a station's mission chain has just one giver.

### 🎮 Controls, sounds and looks (#2741–#2744, #2746, #2750, #2755)

- **Gamepad rumble (#2746):** with **Vibration** switched on in the settings, hits, your own shots and swings,
  explosions, hits on your ship, hyperspace jumps, hard landings and broken blocks rumble the controller. This works on
  Windows; in the browser and on Linux the setting says it is not available.
- **Monorail without the jump (#2741):** when a train turns round at the end of the line, the wagons keep their places
  and riders simply ride on.
- **Footsteps on your ship (#2743):** walking, sneaking and ladders now work properly on a parked ship's roof and decks,
  and monorail wagons sound like metal.
- **Blocks show their real faces (#2744):** the block in your hand is no longer upside down, dropped blocks and the ship,
  station and settlement editors show each face, and machines, crates and logs get a proper cube icon in the hotbar,
  inventory and crafting.
- **Body paint reads as painted (#2750, #2755):** torso, arms, legs and helmet were drawn as a mirror image; now they look
  exactly like on the canvas, and your first-person hand wears your painted arm. ⚠ Paintings you already made on the torso
  or helmet switch sides.
- **Story hints stay (#2742):** a chapter's lead marker stays on the map until you follow it, and the berry step of the
  tutorial gets its marker.

### ⚙️ Balance and fixes (#2016, #2740, #2747, #2749, #2751, #2752)

- **Factory balance (#2016):** six old recipes that were far cheaper or dearer than the rest now match their refinery
  chain — iron plates, metal panels, steel, cables, energy cells and circuit boards.
- The **world map** keeps its landing-pad markers after a death, a heal tank or a return from a station (#2740).
- **Fire and bases** near the world's seam behave like everywhere else (#2747, #2752).
- **Old self-built hulls repaired (#2751):** a ship that an update before v2026.10.4 had scrambled is repaired once
  when the world opens — only when the old block set can be read without doubt, and always after a backup.

### 🌍 Texts

- All new and changed texts are available in all 14 languages.
- The "What's new?" notes of 2026.10.19 are now available in the twelve community languages too (#2736).

### 🛠️ For tinkerers

- **Animal spacing:** `Shared/Definitions/CreatureFootprint.Radius` mirrors `CreatureBuilder`; `GameServerCreatureSpacing.cs`,
  `HerdRingScale`; `/bump` lists size, footprint and sleep state.
- **Landing map:** the bake reads `SurfaceSummary.Pond` (`MapPondAt`, a superset of the real ponds) instead of
  `SurfacePondDepth`; `SurfaceHeightUncached` keeps the column's raw relief in a thread-static slot; `PlanetMapSchedule`
  (Client.Core) gives priority ≥ 20 a worker slot of its own. All world-generation goldens unchanged.
- **Wire and save:** additive `SpaceState.SystemPilots`, `NetSpacePlayer.AnchorBodyId`, `NetTrain.Facing`,
  `NetMarker.LabelArg`; the named blob `space:floating_salvage`; the one-time marker `save|hull_repair_2751` with a
  `pre-hull-repair_…` backup. No protocol or save-version bump.
- **Generation 27:** `WorldDescription.SeaIceWetGeneration`, `WorldGenerator.TryGetIceSurface`; station quartermasters
  and extra vendors world-seeded; generation ≤ 26 bit-identical.
- **Client:** `Client.Core/RumbleMixer` + Unity `PadRumble` (XInput), `FootstepSurface`, `LandingPadLists`,
  `SystemOrreryLayout`, `BlockCubeFaces`/`BlockCubeIcon`; `RailRules.Advance/CabRange/LeadArc`.
- The server logs one `Connection N closed.` line per closed connection (#2749).
- **For hosters:** the WorldHost image was rebuilt with this release; the AI backend and the report host are unchanged.

## [2026.10.19] — 2026-10-18

The visiting release. **Docking now means a visit:** dock with a friend in space and walk over into their ship.
**Friends finally see each other in space** — next to the same anomaly, on a spacewalk and on the radar — and a drop you
collected no longer keeps floating as a ghost. **Sandbox is really damage-free** now, also on a spacewalk. **Neighbours
who visit your base say where they live**, the base core lists who lives with you, and the **cargo hold** lets you take
a single stack. In villages the **villagers keep their supplies**, and **blocks you placed yourself** can be mined again.
Behind almost all of it are **Justus**, **Lorenzo** and **Lyxette**: Justus and Lorenzo played together and couldn't
find each other in space, and Lyxette built a huge base around a jungle village. Thank you! 🙏

ℹ️ **Compatibility:** the **save version stays at 4**, the **terrain generation stays at 26** and the network protocol
stays at **version 11**. Everything comes to your existing worlds. Game and server should both be on 2026.10.19; to
visit a friend's ship, both players need 2026.10.19. Two things change in existing worlds: a base built around a village
that counted the villagers' beds loses those extra residents on its first check (with the normal "moved out" news), and
supply caches in intact villages now belong to the villagers.

### 🤝 Visiting a friend's ship (#2722–#2725)

- **Docking means walking over.** In flight or on a spacewalk, **K** asks your friend to dock and **U** undocks. Once you
  are docked and your friend's ship floats parked (they stepped inside or are on a spacewalk), **E** takes you over into
  their ship. If your friend is at the helm, the game says so and E asks them to let you come over.
- **As a guest** you can look around, chat and trade (**T**), but not build, mine or use their ship's stations. **U**,
  the pause menu or walking out of the hull takes you back to your own ship, which waits parked where it floated. The
  host sees who is visiting and can send a guest home with **U**.
- **Guests go home first:** before the host's ship moves (the helm, a launch, a ship switch, an undock), every guest is
  brought back to their own ship.
- Docking now also works with a friend who walks around inside their parked ship.
- **Fixed:** after quitting while walking inside your floating ship, stepping out of the landed ship on the planet
  turned into a spacewalk, and other pilots saw a ghost ship (#2722).

### 👀 Together in space (#2707–#2711, #2720)

- **Ships on one side of the system were drawn very far away.** Every ship, trader, drone, raider and drop at a negative
  X position appeared billions of blocks off — that is why the kids couldn't see each other even next to the same
  anomaly. Fixed; this was very likely also behind the rare crashes when locking a target (#2428, #2450).
- **No more ghost drops (#2708):** collected drops, rescued pods and salvage capsules now disappear, and the pickup
  beam and the capsule effects play again.
- **A friend on a spacewalk (#2709)** shows as a figure in a space suit with their name, and their floating ship stays
  visible.
- **The radar shows other pilots (#2710)** as named blips, and at the rim when they are far away.
- **Docking and trading** only work when you are really together: both in flight in the same place, or both on foot in
  the same place (#2711, #2720). Before, trading didn't even check that you were on the same world.

### 🧸 Sandbox is damage-free (#2712)

- **No damage of any kind in Sandbox:** no suffocating (also on a spacewalk), no lava, fire, fall, hunger or weather
  damage. Animals, bandits, machines and giants leave you alone, enemies in space don't hunt your ship, and speeders and
  boats take no hull damage.
- Explorer and Creative keep all their rules. `/god` now also blocks fall damage and bad food.

### 🏡 Neighbours and residents (#2713–#2718)

- **Visiting neighbours say where they live** and where to hand in their wish, tell you when they walk home and, when you
  board your ship, walk off instead of vanishing in front of you.
- **A wish knows its village:** a gold heart on the map and compass points to the giver's village, and the mission shows
  "Village: X · 120 m" with a Navigate button. This also works for wishes you already hold.
- **Beds and residents:** the first settler's news says that every bed brings one more resident, and you get a message
  when a resident moves out because no bed is free.
- **Residents stay who they are:** name, face and memory belong to each resident, so rebuilding a bed or moving the base
  core no longer swaps people. A resident who moved out comes back when their bed does.
- **Who lives here:** **E** at the base core lists your residents — role, what they are doing, where they are and their
  bed.
- In multiplayer, base life now runs on every world with players, not just one.

### 🏘️ Villages and big bases (#2726–#2728)

- **Villagers keep their supplies:** living villages no longer offer "G: loot". Supply caches only appear in ruins, and a
  cache already saved in an intact village belongs to the villagers ("That belongs to the people of X.").
- **Blocks you placed in a village can be mined again.** The houses, the village floor and the plinth stay protected,
  and painting them doesn't change that.
- **A base around a village:** the villagers' beds and machines no longer count for your base, so your residents get
  your beds. A bed you place in a hut yourself still counts.

### 📦 Cargo hold and bigger stacks (#2729, #2730)

- **Take a single stack:** every card in the cargo hold has a **Take** button that moves exactly that stack into your
  backpack; with Shift it moves every stack of that kind. The detail pane offers "This stack", "All of this kind" and
  "How many?" (1, 5 or half). The crate screen moves the stack you clicked, and the game now tells you when your backpack is full.
- **Bigger stacks:** data fragments, food and baits now stack to **99** instead of 20. Medpacks stay at 20, AI memory
  fragments and access codes at 10.

### 🧑‍🚀 Spacewalks and the helm (#2702, #2703, #2705)

- **On a spacewalk beside a station, E at your own hatch takes you home.** A station or derelict only docks when you look
  at it or when your ship is out of reach. "Fly to your ship — N m" now measures to the hull.
- **Undocking** from a station you boarded on a spacewalk leaves your ship where it floated, instead of parking it against
  the station's hull.
- **Inside your floating ship, E at the cockpit takes the helm** instead of opening the map.

### 🌍 Texts

- All new and changed texts are available in all 14 languages, and the wiki article on alliances is reworded for visits.
- The "What's new?" notes of 2026.10.18 are now available in the twelve community languages too (#2701).

### 🛠️ For tinkerers

- **Ship visits** (`GameServerShipVisits.cs`): `VisitShipIntent` (NetCodec 304), `WorldReset.ShipOwnerId`,
  `DockStatus.CanVisit`, `MoveIntent.WorldId`; rules in `ShipVisitRules` (Client.Core). Visits are memory-only. See
  `docs/developer/MULTIWORLD_AND_SYSTEM_FLIGHT.md`.
- **Space sync:** `RemoteEntityInterpolator.NoWrap` (circumference ≤ 0 = straight lerp), `SpaceEntitySync.CollectStale`,
  `SpaceRadarMath`; `NetSpacePlayer` gains the ship pose and suit colours; one `PlayersTogether` check for docking and
  trade.
- **Damage gate:** `GameRules.PlayerTakesDamageFor`, a central `DamagePlayer` and `HostilesIgnore`.
- **Residents:** `BaseResidentRecord.Seed/Key/Face`, remembered departed residents, `RequestBaseResidentsIntent` /
  `BaseResidentList` (NetCodec 302/303).
- **Villages and cargo:** `NetContainer.OwnedBy`, `OwnedContainerRefusal`; `FromSlot`/`Count` on
  `MoveCargoItemIntent`, `FromSlot` on `MoveContainerItemIntent` (`CargoStackPicker` in Client.Core).
- All wire and save fields are additive: no protocol or save-version bump.
- **For hosters:** the WorldHost image was rebuilt with this release; the AI backend is unchanged.

### 🙏 Thank you

- **Justus** (as Layex) and **Lorenzo** (as Screelit) played together in a LAN world and reported that they couldn't
  see each other in space, not even next to the same anomaly or on a spacewalk, that a collected drop kept floating and
  that Sandbox still hurt. They wanted to be together in space — now they can even visit each other's ship. Thank you,
  Justus and Lorenzo 🙏
- **Lyxette** reported settlers who seemed to vanish after their small tasks, and then built a huge base around a jungle
  village: she asked whether looting there was intended, how to make the village part of her base, how to take a single
  stack from the hold, and for bigger stacks. Thank you, Lyxette 🙏

## [2026.10.18] — 2026-10-17

The pioneer release. **Player-like pioneers** now live in closed outposts out in the wild, with a pixel skin, a hidden
cellar and sometimes a rowboat at the shore. **Broken old stations** look like the classic stations from the beta again,
only wrecked, and there is no air aboard any more. **Animals, villagers, machines and bandits move smoothly**, your
**painted look** finally reaches the other players in multiplayer, **residents climb the stairs** to your upper floors,
and **torches hang on the wall**. And **new worlds are more varied**: planets of a system differ in size, sky colour and
gravity, and every world has its own mission boards. Behind most of it are **Justus** and **Lorenzo**: Justus reported
the missing body paint, the silent traders, the wrong station model and the residents who never came upstairs, and sent
the idea for the NPC bases; Lorenzo wanted torches on the wall. Thank you both! 🙏

ℹ️ **Compatibility:** the **save version stays at 4**. The **terrain generation rises to 26**: varied planet sizes,
colours and gravity only come to **new worlds**, your existing worlds keep every planet exactly as it was. Pioneer
outposts appear in new worlds and on planets you have never visited. Everything else also comes to your existing worlds.
The network protocol stays at **version 11**. Game and server should both be on 2026.10.18. The desktop game updates
itself on start, and the browser version is always current.

### 🧑‍🚀 Pioneer outposts (#2681, #2682)

- **Player-like NPCs with their own bases**, in new worlds and on planets you haven't visited yet, at most two per
  world: a closed house of stone, earth, iron or steel with a (decorative) base core, crates, a bed and a door.
- **A cellar:** a ladder leads down to a small cellar with a crate. Sometimes the shaft is in a closet, sometimes it is
  hidden under a planter. By the water, a **rowboat** lies at the shore.
- **The pioneer** looks like a player with a **pixel skin**, never attacks you, hunts, mines or gathers near the outpost
  and is off exploring about one day in three. Talk to them to learn who they are; once you are friends they give you a
  present from their crates. You may look into their crates, but not take from them, and the outpost is protected.
- The outpost shows on your **map** once you come close or a villager tells you about it. Admins: `/tp outpost`.

### 🛰️ Derelict stations in the beta shape (#2674–#2676)

- **New wrecks look like the classic stations from the beta:** a boxy hub, four arms with pods, two big blue solar wings
  and a mast. Only wrecked: one wing half torn off, the mast snapped, the beacon dead, holes, rust and loose debris.
- **No air aboard and nobody lives there.** Your suit tank is your air, VEGA warns you on your first visit, and your
  ship fills the tank up again. A wreck you have already boarded keeps its old shape. The story site *The Long Quiet* is
  unchanged.
- From outside, wrecks now **spark, shed tumbling debris and flicker** their dead beacon.

### 🐾 Smooth motion (#2664–#2670)

- **Animals, villagers, machines and bandits move smoothly** instead of in little jerks: the game now plays their
  movement back with a short delay and follows the server's speed, and animals far away get a gentle buffer.
- **Smoother turns:** animals turn round instead of snapping, take one-block ledges in a running jump and slow down when
  boxed in; villagers walk straight lines instead of zig-zags and turn their body toward what they look at.

### 🏠 Residents on every floor (#2677–#2680)

- **Founding a base:** one bed or three machines anywhere inside your base now bring the first settler (before, the
  machines had to stand right next to the base core).
- **Residents climb your stairs** — also a staircase with a tight hole in the ceiling — and reach beds up to 16 blocks
  above the core. They take stairs, not ladders.
- **The game tells you about beds:** placing one says whether it counts ("residents 3/5"), founds the base, is outside
  your base or whether the base is full. The base core readout shows your residents.
- A resident who gets stuck is moved to their goal when nobody can **see** them, even if you are close by on another
  floor.

### 🎭 Multiplayer and talking

- **Your painted look reaches the others (#2672):** in a LAN or hosted world the other players now see your whole body
  paint, not only your face. Your look also arrives while the host has paused the game.
- **Traders talk to newcomers (#2673):** traders and quartermasters greet you with a short conversation even before
  they know you, and *Talk* always gets an answer, also right after trading.

### 🔥 Torches and lanterns on the wall (#2683)

- Place a **torch** on a wall and it hangs on the wall, slightly tilted, on a small holder. A **lantern** hangs on a
  wall bracket or from the ceiling on a chain. A torch can't hang from the ceiling (the game suggests a lantern).
- If the wall or ceiling holding it is mined, the light falls. Torches and lanterns already in your world stay as they
  are.

### 🎲 More variety (#2686–#2698)

- **New worlds (terrain generation 26):** the planets of a system now differ in **size**, **sky and water colour** and
  **gravity**, and each world has its own sizes — before, all planets of a system were the same size and every world
  matched. Your starting planet always stays roomy.
- **Mission boards** no longer repeat in a four-step pattern and differ from world to world. Two villages with the same
  name on different planets now have their own board, missions, news and people who remember you. Jobs you already
  hold stay exactly as they are; big-order progress starts afresh on the new boards.
- **Greenhouses** grow a real mix of crops, and **authored village buildings** are no longer "all or nothing". Villages
  you have already visited stay as they are.
- **Animals:** a herd is no longer a set of clones — sizes vary, with the occasional runt or giant; pack hunters spread
  out around their prey; taming wishes, gait and machine timing are no longer predictable patterns.
- In new worlds, a village's **trade and quest giver** also depend on its planet and the world.
- On **Titas**, new research stations are no longer placed under the frozen sea, so their landing pads are open to the
  sky (#2696).

### 🌍 Texts

- All new and changed texts are available in all 14 languages.
- The "What's new?" notes of 2026.10.17 are now available in the twelve community languages too (#2663).

### 🛠️ For tinkerers

- **`StableHashing`** (Shared): a well-mixed deterministic hash (FNV-1a + SplitMix64 finaliser). `WorldGenerator.StableHash`
  stays bit-identical forever; `StableHashing` outputs are pinned as known answers. See `docs/developer/WORLD_GENERATION.md`
  §43.
- **Terrain generation 26** (`HashVarietyGeneration`): world-seeded body sizes (`WorldConstants.CircumferenceFor(…, seed,
  generation)`), sent as the additive field `NetBody.Circumference` (0 = older server → classic formula, `BodySize` in
  Client.Core); start planet floor 9600; mixed tint families and gravity. Generation ≤ 25 is pinned bit-for-bit.
- **Settlement place keys** include the body (`settle_` + 9 digits); old name-only keys, memory, wishes and news move on
  world entry, and held board jobs keep their old ids and definitions. Placement records carry `HashRevision`.
- **Smooth motion:** buffered interpolation (`MotionInterpolator`, `ServerClockSync`), a creature motion stream
  (`CreatureMotionFrame`, tag 301) and smoothed NPC routes. See `docs/developer/ENTITY_MOTION.md`.
- **Derelicts:** `BetaStationGenerator`, `DerelictDecorPlan` (Client.Core); stored derelicts keep their legacy layout.
- **Pioneer outposts** are a lodge variant (`GameServerPioneers.cs`, `PioneerOutpostGenerator`); the pixel-skin pool is
  `data/pioneer_skins.json`, generated by `tools/gen_pioneer_skins.py` (which also imports a skin painted in the game).
- **Wall lights:** `PropOrientation.LightMount`, geometry shared by mesher and ghost (`LightMountGeometry`).
- MessagePack 2.5.302 → 2.5.303 (advisory GHSA-qhrr-8q5h-9q3h).
- **For hosters:** the AI backend now knows the pioneer role; update the AI service with this release.

### 🙏 Thank you

- **Justus** (as Layex and Screelit) reported the body paint that never reached the other player, the traders who
  wouldn't talk, the wrong model of the old stations and the residents who never came up to his upper floor, and sent
  the idea for player-like NPCs with their own bases. Thank you, Justus 🙏
- **Lorenzo** sent his very first F1 report from a cave: torches should hang on the wall. Now they do — and he is in the
  game's credits. Thank you, Lorenzo 🙏

## [2026.10.17] — 2026-10-16

The wilderness release. **People now live out in the open land**: huts with gatherers, miners, woodcutters and hunters,
and wanderers you meet along the way. **Broken old space stations** drift through the systems, with dark rooms
without air, crates full of salvage and old log entries, and guardian robots that wake up. And **every closed room of
your base now has air**, however many rooms you build and however big they are. Behind most of it is **Justus**: he
reported a doctor who sold the wrong goods, an upper floor without air and a base that didn't feed him, sent us the
idea for the broken stations and painted the new look of the rune stone. Thank you, Justus! 🙏

ℹ️ **Compatibility:** the **save version rises to 4** (a new block, the Guardian Bay). Your saves are converted
automatically the first time you open them with the new version. The **terrain generation rises
to 25**: huts and wanderers only appear in **new worlds**. The broken stations and everything else also come to your
existing worlds. The network protocol stays at **version 11**. Game and server should both be on 2026.10.17. The
desktop game updates itself on start, and the browser version is always current.

### 🛖 People in the wilderness (#2639–#2647)

- **Huts in the open land**, in new worlds: a small hut, well away from villages and camps, at most six per world (the
  *Settlements* world option sets how many). One or two people live there. By day they work, in the evening they sit
  by their campfire, at night they sleep in their bed.
- **Four trades:** the **Gatherer** picks wild plants and tends a fenced plot (the plants grow back), the **Miner**
  chips ore from a rock face that fills up again, the **Woodcutter** fells trees and plants a sapling, and the
  **Hunter** hunts with a bow.
- **What they offer:** they trade their own goods, give you tips (the nearest wreck, a bandit camp, the way to the
  village, a hidden cache once they know you), the gatherer warns you about this world's poisonous plants, and once you
  are friends they give you a present from their crate once a day. You may look into their crate, but not take from it.
- **Wanderers:** named travellers you meet in the open by day. They gather, prospect, hunt or chop wood near you, trade
  and talk, and move on. Each world has its own small group of them, so you meet the same people again.
- **Hunting is real, but rare and gentle:** only common, calm wild animals, never pets, companions, giants or animals
  in a base, a village or a pen, and never next to you. The animal sparkles away like when you defeat one, and the herd
  runs from the hunter.
- **Nothing digs endless holes:** a mined rock face fills up again after about ten minutes, felled trees grow back from
  a sapling, and nobody ever touches your blocks or plants.
- A hut shows on your **map** once you come close or a villager tells you about it. The hut, its yard and its rock face
  are protected like a village.

### 🛰️ Broken old space stations (#2632–#2636)

- **Derelict stations** drift through space: one is guaranteed in your starting system, and now and then there are one
  to three more in a system (world option *Derelicts*: off, rare, normal, frequent). They appear in existing worlds too.
- **Boxy old stations or classic ones, worn down:** breached rooms without air, sealed rooms with air and working doors,
  scorch marks, scrap and dead lights. Nobody lives or trades there; the old trading posts are broken.
- **Watch your air:** a room with a hole is open to space, and your suit tank drains there. Docking always sets you down
  in a room with air. If you fall out through a hole, you're on a real spacewalk right outside it, and **E** at a hole or
  a door takes you back aboard.
- **Crates** hold medpacks, rations, scrap and **Spoiled Food**, plus **Old Log Entries**: short notes from the people
  who once lived there (everyone got out in time). You can read them in your inventory and find them collected in the
  Codex.
- **Guardian Bay:** a new block that wakes a guardian robot or drone a minute after you board, then every five minutes,
  three at most. Mine the bay and it stops for good. Not in Peaceful or Creative, and not when machines are switched off.
- You can **mine** a derelict, from inside and from a spacewalk, and your changes stay. A broken trading post drops a
  working one.

### 🫧 Every closed room has air (#2649–#2654)

- **However many rooms, however big:** at your base, every closed room of airtight blocks has air, and the old limits
  of 64,000 air blocks per room and of how far from the core you may build are gone. The same holds for the stations
  you build.
- **Every door holds air:** wooden, hinged, sliding and energy doors, open or closed. So a room behind any door
  breathes, and so does an upper floor up the stairs.
- **Doors are bulkheads:** if a wall gets a hole, only that one room loses its air. The rooms behind its doors keep
  theirs, and nobody who lives in that room moves out because of it.
- **The base core stays your air machine:** a room belongs to your base when you can reach it from the core or through
  a door at your base, even a long chain of rooms far out. A closed hut far away from every base core has no air.
- **The game shows you the hole:** walk into a room that leaks and it names the opening, at its own height, for example
  a hole in a wall right where you stand. Only the players in that room get the warning.
- **The blue dome** over your base core now marks the start zone where you breathe before you have built a room. As
  soon as one closed room of your base has air, the dome fades away.
- Even a huge hall costs the server very little: the air is worked out in small steps, so nothing stutters.

### 🛏️ Beds that belong to someone (#2655–#2657)

- **Everyone keeps their own bed:** a new bed never makes the others swap. Whoever has waited longest gets the next
  free bed, and people take a bed you build within seconds, preferably in the room where they work.
- **At your base:** take a bed away and exactly the one who slept in it moves on. Build a bed again and the same person
  comes back, and moving a bed keeps its sleeper. Your residents also keep their jobs. Who sleeps where, and who does
  which job, stays the same after loading.
- **On your station:** the crew finds a bed anywhere aboard, first in the room of its post, and takes a bed you build
  later.

### 🩺 Trading and the doctor (#2626–#2630)

- **The trade screen stays with the trader you chose.** Before, the doctor's screen could show only a few general
  deals. Now it shows what that trader really sells, and the game and the server measure the distance the same way.
- Traders stand at their counter and face you when you come close. Each trade screen says what kind of shop it is, and
  lists the shop's own goods first.
- **The doctor treats you:** ask *"Can you treat me?"* and they heal you to full health, for free, once per in-game day.
- **More variety:** trader pilots who dock or land bring their own kind of goods, the travelling merchant sells a real
  mix, and an access code is on offer every third day.

### 🫃 A hint about food at your base (#2658)

- Your base gives you air, but no food. When you get hungry there, VEGA tells you once that a **Heal Tank** feeds you
  at home, and that you can eat something until then.

### 🎨 The rune stone

- The **Rune Stone** has a new look painted by Justus: blue-green music notes on the stone (#2631).

### 🌍 Texts

- All new and changed texts are available in all 14 languages.
- The "What's new?" notes of 2026.10.16 are now available in the twelve community languages too (#2625).

### 🛠️ For tinkerers

- **One air engine for bases and stations** (`AirEngine.cs`, `GameServerAirSpace.cs`). It fills vertical spans instead of
  single cells, time-slices fills to 2 ms per tick with the old result answering meanwhile, and has an emergency brake
  that never takes air away. A 100³ hall is 10,000 spans and about 1.7 MB. See `docs/developer/BASE_LIFE_SUPPORT.md` and
  **ADR 0018**.
- **Shared NPC bed assignment** (`GameServerNpcBeds.cs`): claims released on `BlockSet`, a furniture generation instead of
  a one-shot scan, a fair queue, and the base residents' plan saved in `WorldMetadata.BaseResidents`. See
  `docs/developer/NPC_ROUTINES.md`.
- **Wilderness folk:** a shared NPC work cycle (`TickNpcWork`) with four work cores, a refill registry
  (`WorldMetadata.NpcRefills`), the creature intent learned a non-player threat, `WorldFx` gained arrow fields, and new
  admin helpers `/tp lodge [n]` and `/wanderer`. See `docs/developer/WILDERNESS_FOLK.md`.
- **Derelicts:** new world option `Derelicts` (CLI `--derelicts`), the sealed-pocket air and gravity of player stations
  extended to derelicts, new block `guardian_spawner` (save version 4). See `docs/developer/DERELICT_STATIONS.md`.
- Trading: one shared stock and reach rule (`MarketStock` in Shared, `VendorReach` in Client.Core). No protocol change.
- **For hosters:** the AI backend now describes the four new jobs; update the AI service with this release.

### 🙏 Thank you

- **Justus** reported the doctor who sold the standard goods and the trader screens, the upper floor without air and
  the base that didn't feed him, sent the idea for the broken old stations with their holes, crates and robots, and
  painted the new rune stone. A big part of this release is his. Thank you, Justus 🙏

## [2026.10.16] — 2026-10-15

The leak-finder release. A small, quick follow-up to the village release, driven by **Lyxette**, who moved into a new
cave base on an ice moon the same morning and sent four reports: the **storage crates** and a **base resident** did not
react to **E**, and a big cave hall behind an Energy Door stayed without air. Both are sorted out. **Crates and people
at your base listen again**, and **a room that leaks now tells you where the air gets out** (#2612). On top come the
loose ends of the village release: conversations that end when you walk away, wishes you can hand over when a
neighbour visits, and F1 screenshots that show what you saw.

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain
generation at **24**, so your saves and worlds carry over. Game and server should both be on 2026.10.16. The desktop
game updates itself on start, and the browser version is always current.

### 📦 Crates and people at your base listen again (#2613 #2621)

- **Storage crates, base residents and villagers react to E again** wherever your base stands. Every world wraps
  around, and the line where it closes runs right through your home landing pad on every planet and moon, so a base
  built beside your ship sits on both sides of it. On the far side, **E** at a crate or a person did nothing, the
  "press E" hint didn't show, and aiming at your base core or a beacon could miss. All of that now works on both sides
  of the line. (**G** and **H** at a crate already worked.)
- **G at an empty crate says "The crate is empty."** Before, it did nothing, and you could not tell whether the crate
  was broken.

### 🔍 Air leaks with an address (#2614 #2615)

- **Walk into a room that should hold air but leaks, and the game tells you where the air gets out:** the block, its
  coordinates and how far above or below you, for example *"the air escapes through Sand at 30/130/0, 10 blocks above
  you"*. For an open hole, it names the opening. It speaks up when the spot clearly looks like a room (behind an
  Energy Door or under a roof), names the leak nearest to you, and repeats each reason at most once every five
  minutes.
- **Sand, snow, dirt and geyser vents never seal; ice does.** A cave ceiling of sand with the open sky above it lets
  the air out. Build a layer of stone, metal, ice or glass **under** the sand, and don't mine the sand itself: it
  slides down and opens a hole.
- **`/basewalls` names the leak too**, with the same block and coordinates, and no longer contradicts itself: the line
  that said "enclosed" while the air was leaking was about **animals**, and now says so.
- **Aim at your base core:** when other rooms have air but your spot doesn't, the readout adds *"/basewalls tells you
  why"*. VEGA's hint on airless worlds now lists ice as sealing and snow and geysers as leaking.

### 🏘️ Village life, the loose ends (#2616 #2617 #2618 #2622)

- **A conversation ends when you leave it.** Press **Esc** or *Leave*, or simply walk a few steps away: the panel
  closes and the person goes back to their day. While you talk, they stand still and look at you. Before, a
  conversation could stay open after you walked off, and after switching worlds a reply could even reach somebody
  else.
- **Hand over a wish at home:** when a villager with a wish **visits your base**, their **!** or **?** comes along. If
  you already carry what they asked for, press **E** and they take it right there, no walk to the village needed.
- **F1 screenshots show what you saw:** the HUD, the crosshair, on-screen hints, beacon and beam labels and light
  shafts are now in the picture, and the report form is not.
- On hosted worlds with AI texts, a villager's greeting no longer mentions what **another** player did (greetings are
  shared by everyone at the same friendship level), a villager who knows you no longer greets you like a stranger,
  and VEGA's chatter keeps to the world's AI line budget.

### 🌍 Texts

- The 12 new and 3 changed texts in this release are available in all 14 languages.
- Better names in some languages: the lantern block and its item now match in Spanish and Polish, the grocer is a
  grocer in Polish and Japanese, the lamps have their right names in Russian and Ukrainian, and the helmet lamp in
  Spanish (#2620).

### 🛠️ For tinkerers

- New `WorldConstants.SameCell` and a shared `InteractReach` in `Client.Core` (talk picker, crate lookup, base zone):
  every match between a server cell and a cell read off the client's scene goes through them. See
  `docs/developer/WORLD_WRAP.md` (#2613).
- NPC conversations live on the player session under one validity rule (same world, same NPC object, wrap-aware
  reach). The client sends a leave as `ChoiceIndex = -1` with the NPC id on the existing `NpcDialogChoiceIntent`;
  clients announcing the new `dialogclose1` feature get the server's close. No new message, no protocol bump (#2616).
- AI greeting requests are a pure function of their cache key (tier-representative standing, no per-player history);
  VEGA banter keys on its facts, takes the per-world AI line budget at VEGA priority, runs off the tick thread and
  drops answers with a stray placeholder (#2618).
- **For hosters:** the WorldHost forwards `BBS_WH_AI_LINES_PER_MINUTE` to every world as `BBS_AI_LINES_PER_MINUTE`
  (unset = the server default 4, `0` = written lines only). See `deploy/worldhost/.env.example` and
  `docs/developer/HOSTED_WORLDS.md` (#2619).
- The base air docs (`docs/developer/BASE_LIFE_SUPPORT.md`) describe the leak diagnosis: the sky column over every
  cell, searched outwards from the player, with a memo per column (#2614).

### 🙏 Thank you

- **Lyxette** moved into a new cave base on an ice moon and, within hours, reported the crates, the base resident and
  the airless hall behind the Energy Door, with screenshots and the exact spot. That led us to a bug that had been
  hiding at every home landing pad since the summer. Thank you, Lyxette 🙏

## [2026.10.15] — 2026-10-15

The village release. **The world greets you back.** Justus told us the game sometimes feels lonely: plenty of people
live in it, but nobody ever talks to you first. Now villagers **wave and say your name**, **talk to each other** about
the weather, a trader ship or what you did, **ask you for small favours**, **visit your base**, and **throw a festival**
once you have helped their village. NPCs speak with **wordless voices** like VEGA's, every villager can become **a
friend with a name**, and VEGA welcomes you back and cheers your achievements (#2589). The rest comes from a big round
of reports by **Justus**, **Bloody Mary** and **Lyxette**: bigger bases with air, life on the gas giant, wooden tools,
a speeder that crosses water, doors that keep the sea out, and much more.

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain
generation at **24**, so your saves and worlds carry over. **Village friendship moves from "everyone in the village"
to each person:** the villager named under **People you know** keeps the friendship you had, and everyone else in that
village starts as an Acquaintance at most. Most of the new life runs on the server, so update both the game and the
server. The desktop game updates itself on start, and the browser version is always current.

### 👋 The world greets you back (#2593 #2594 #2595 #2605)

- **Villagers wave and say hello when you walk past**, once a day each. Once they know you, they use your name; a
  Friend is really glad to see you. Somebody in the middle of a chat, asleep or on their way somewhere doesn't
  interrupt.
- **Your own base residents welcome you home** and tell you about their work: the gardener about the berries, the
  guard about the walls. Before, they greeted you like a passing pilot: "We don't get many visitors out here."
- **Traders and quartermasters greet you by name** once you are an Acquaintance or a Friend.
- **"You're back!"** A villager who knows you and hasn't seen you for 18 hours says so. **VEGA welcomes you back aboard** after you were
  out for a while, and after a long break she says hello when you start the game.
- **Speech bubbles wrap** long lines instead of running off the screen.

### 🗣️ Voices for everyone (#2592)

- **NPCs speak with wordless voices**, like VEGA: a short, friendly babble in no real language while their speech
  bubble shows. There are human and robot voices, each female, male or neutral, and every NPC keeps the voice that
  fits their look, with a pitch of their own.
- Short sounds on top: a happy hum after a trade, a call when danger is near, and now and then a quiet murmur.
- **Never a jumble:** only one NPC speaks at a time, the one you are talking to always goes first, a crowded station
  deck stays calm, and nobody talks over VEGA.

### 🤝 Friends with names (#2598)

- **Every villager remembers you on their own.** Before, the whole village shared one friendship, so talking to five
  people counted once. Now each person moves from stranger to **Acquaintance** to **Friend**, and you can see them all
  under **People you know**.
- Meeting someone new, chatting with them now and then or granting their wish helps quickly: a few visits make an
  Acquaintance, and a Friend takes a few play sessions.
- **Friends give you little presents** when you talk, such as berries, a fruit, a lantern or a flower pot, at most every
  30 minutes of play.

### 💬 The village talks (#2599 #2600)

- **Villagers chat with each other** in pairs, by day at work and in the evening at the tavern: about the rain, the
  stars, a trader ship that just landed, bandits in the hills and **what you did** ("Did you hear? Justus chased off
  the bandits!"). They turn to each other while they talk.
- **The village has news about you:** the Reporter's news and now also the **Innkeeper** ("What's the news?") tell of
  bandit camps you cleared, giants you beat, villages you helped and festivals.

### ⭐ Wishes (#2601)

- **Villagers ask you for small favours:** "Could you bring me 5 berries? I want to bake a pie!", "Show me a crystal!"
  or "Could you scan an animal so I know they're okay?". A gold **!** over a head means someone has a wish for you.
- Say yes, and the wish appears in your missions. A gold **?** shows when you have everything: talk to them again to
  hand it over, and you get a small gift and a friendlier villager.
- **No hurry:** wishes never run out. "Maybe later" is fine, and every player gets their own wishes.

### 🏡 Visitors and traders at your base (#2602 #2603)

- **Friendly visitors come by** while you are at home in daytime: a **neighbour** from the nearest village (the real
  villager, who is missing from the village meanwhile), a **Travelling merchant** with goods, or a lost **Traveller**
  who asks the way. They walk up to you, wave, chat and bring a small present or a wish. The world option **Friendly
  visitors** (on by default) switches them off.
- **Trader ships land even when nobody is flying**, now and then, on the free landing pad **nearest your base**. You
  hear "A trader ship is coming in to land — look up!" and see it set down. Before, traders only arrived while someone
  was out in space.

### 🎉 A festival for you (#2604)

- **Finish a village's four-part request chain and the village throws a festival**: when evening comes and you are
  there, the villagers gather in a circle on the square, cheer your name, a little tune plays, and the quartermaster
  hands you a gift. It waits for you, as long as it takes. Each village celebrates once.

### 📣 VEGA keeps you posted (#2596 #2597)

- **News from your base reaches you without a radio**, through VEGA: a new resident moved in, a trader ship landed
  nearby, your guard sends bandit scouts away. With a worn radio you still get the call. The "settler moved in" call no
  longer repeats after every restart, and scouts are announced only once.
- **"Achievement unlocked!"** shows as a golden banner at the top of the screen, and **VEGA praises you** ("Your builds
  keep getting better."). Several at once get one line, and achievements you already earned stay quiet when you log in.

### 🤖 On the official worlds: smarter NPC lines (#2590 #2591)

- On the official multiplayer worlds an AI writes the NPCs' lines in each person's own voice. **Every new line works
  with and without it**: the game always has its own written lines, which is what you get in singleplayer and in the
  browser.
- **Fixed: an NPC could greet you with another player's name** on the official worlds, and repeated the same sentence
  on every visit. Names are now filled in for each player, and NPCs vary their lines.

### 🌬️ Base air grows with your build (#2539–#2543)

- **One sealed room now holds up to 64,000 air blocks** (for example 40×40×40), four times as much as before. A
  bigger hall still gets no air, so split a huge cave into rooms with walls and Energy Doors. The chain of rooms has
  no limit.
- **The air reaches as far as you built or dug around the Base Core**: at least 48 blocks in every direction, up to
  192. Before, it always stopped at 48 blocks.
- **Allies share their air.** Your bases and your allies' bases on the same world count as one: a room linked to an
  ally's base breathes for all of you.
- **The game tells you why a room has no air**: too large, too far from the core, no longer airtight, or not
  connected. Everyone at the base hears it when a room loses its air, and walking into such a room tells you once.
  Before, the game only ever said "not sealed", even for Lyxette's perfectly closed cave hall. As the world's owner,
  type **/basewalls** in the chat to see the air at your spot and the reason.
- The air check also costs the server far less: a base nobody changes is not recalculated at all.

### 🪐 Life on the gas giant stays out of the gas (#2581 #2582 #2583 #2586)

- **Beetles, worms and spiders no longer crawl in mid-air** on top of a gas giant's gas sea. Crawling critters need
  real ground now, which also keeps them off ponds, lava lakes and oil pools.
- **The gas giant has its own small critters:** drifting gas-bags, wisps, spore-drifters after dark, and the frostmite
  on decks and islands. Before, butterflies and bees flew there at −120 °C.
- **Animals no longer burn up in the gas.** Their flying height was measured from the ground buried deep under the
  gas, so almost every animal burned within a second of appearing, again and again. Now they appear and fly above the
  gas, and walking animals never step into it.
- **Machines, robbers and base scouts** got the same fix. Drones now fly across open gas instead of stopping at it as
  if it were a wall. Walking machines only appear where an island or deck is nearby, so a gas giant has fewer of them,
  mostly drones.

### 🔩 Titanium plates aboard your ship (#2585)

- **Aboard a ship, crafting stations are ship modules.** A Forge built into the ship is only decoration; aboard, the
  ship's **Refinery** module makes Titanium Plates. Before, the crafting menu sent you to a Forge even aboard, so
  Justus could not make a single plate.
- Aboard, the crafting menu now **names the module** a recipe needs (modules are built in the **Ship** tab), and
  when you build a station block such as a Forge into a ship, **VEGA tells you once** which module does its job.
- **A refused craft says what is missing**: the module, the station, or the materials with what you have and need,
  such as "Missing: Titanium Ore (0/2)." Before, it only said "That didn't work."

### 🛰️ Your ship and station in space (#2587 #2588 #2606 #2607)

- **The blue field of your rear hatch sits exactly on the hatch** in the flight view. Before, leaves or blocks built
  around the stern stretched it past the hull.
- **The anomaly is labelled "Anomaly"**, no longer "???" like an unknown wormhole. Fly close to it or press **E** next
  to it, and a short line says that it is not a wormhole and how to scan it, or that you have read it already.
- **Docking at your own station puts you beside its core**, in a sealed room with air when there is one. Before, you
  arrived in the middle of the build's outline, even in empty space between two wings, and your ship's cockpit
  hologram and terminals floated inside the station.
- **Doors on your station are real doors.** A door you build on a spacewalk hangs in its doorway, opens and closes
  aboard, and mining it gives it back. Doors built as blocks before stay blocks and still count as the airlock.
- **The inside follows the outside:** every time you board, your station's inside matches what you built or removed on
  a spacewalk. Before, a wall you closed from outside only reached the inside after the world was reloaded, so the
  room had no air until then.
- **In through the door:** on a spacewalk, float up to one of your station's doors and press **E** to come in right
  behind it.
- You now see the **door preview** in the ship cabin and on station spacewalks, and a closed **Energy Door** shows its
  blue field out in space.
- A block you mine from your station on a spacewalk is now saved, and renaming a station no longer moves its inside
  after a restart.

### 🪓 Made by hand (#2536 #2544)

- **New wooden tools, made by hand anywhere:** the **Wooden Pickaxe** mines what the Basic Drill mines, only slower,
  and needs no energy. The **Wooden Club** and the **Wooden Spear** hit a little softer than the Machete; the spear
  reaches further. Without a drill, the mining hint now names the Wooden Pickaxe.
- **The boat can be made by hand, too**, from 10 Wood Logs and 6 Plant Fibre, no workshop needed. The crafting list
  calls it **Wooden boat**, next to the workshop's **Boat**; both make the same boat.
- **Ladders can be made from wood**, not only from carbon.

### 📋 Crafting and Blueprints lists (#2545 #2563 #2566)

- **"Researchable now"** replaces the "Enough knowledge" filter on the **Blueprints** tab. It keeps only the blueprints
  you can research right now: prerequisites done, enough knowledge and all research materials at hand. Before, the
  filter checked knowledge only.
- **The Crafting list is sorted A–Z in your game language** within each group (craftable first, then missing
  materials, and so on). The Blueprints tab and the Sandbox's **All items** page sort the same way.
- **Long descriptions no longer run into the list of materials** below them, in Crafting, Inventory, Blueprints and
  the Ship tab.

### 🏠 Back to my ship (#2558 #2559 #2560)

- **"Back to my ship" works from the pause menu after a fight.** The 10 seconds after the last hit now run out while
  the pause menu is open. Before, the paused singleplayer world also stopped that clock, so a menu opened right after
  a hit refused every click.
- **During a fight the button counts down** ("Back to my ship — fight, 7 s left"), and while a robber waits for your
  answer it says so. The menu stays open when the trip is refused and shows the reason under the buttons.
- **Hungry with food in your pocket?** VEGA now names the food you carry and how to eat it: select it in the hotbar and
  press the right mouse button.

### ⚔️ Fights (#2533 #2562 #2564 #2565)

- **The hit marker points at the real attacker** and follows it as it moves, with a small arrow when it is above or
  below you. The attacker blinks red for a moment. Before, the marker pointed at the nearest enemy, which was not
  always the one biting you.
- **A creature that bites from a few blocks away now lunges and makes its sound.** Before, bites from 3 to 5 blocks
  away drained your health in silence.
- **You shoot and hit through leaves, plants, torches and ladders**, even standing inside a tree. Walls and glass still
  stop your shots. Enemies still can't see you through foliage, so a bush stays cover.
- **No more endless camera wobble.** On slow computers (below about 15 frames per second) a weapon's kick could shake
  the view up and down without stopping. It now settles as it does at full speed.

### 💧 Doors, animals and robots at the water (#2552 #2553 #2554 #2561)

- **Doors keep water out.** Water and lava never flow through a doorway, whether the door is shut or open, so a door at
  the bottom of your base holds back the sea, a river or a bog. A stream that ran through a door before dries up by
  itself; water already standing in a room stays until you fill it in.
- **Snow from the weather no longer lands on water.**
- **Flying animals keep their height above a pond's surface.** Before, some got stuck in the pond floor.
- **Land animals no longer walk along lake beds** between kelp and seagrass, and none appear there. Fish now swim among
  the water plants.
- **Walking Guardian robots stay out of deep water.** They wade through water one block deep, but deeper water stops
  them, so a moat two blocks deep keeps them out (hovering scan-drones fly over it). A robot that ends up in deep water
  walks out, one stuck in a flooded pit with no way out is removed, and robots never appear standing in water.

### 🧭 VEGA and the basic training (#2537 #2548 #2549 #2550 #2551 #2570)

- **VEGA's first line points to the right place:** your current goal sits right below her text. Before, she spoke of a
  bar at the top that does not exist.
- **The walk-away step is clearer:** walk **40 m** from the ship (the compass's "Ship … m" counts along), VEGA tells you
  when you are far enough, then find your way back.
- **Advanced tips wait for the training.** What crystal is good for, and that ruins or wrecks are nearby, now come after
  part 5 of the basic training, and rock too hard for your drill after part 3. Without the training, VEGA tells them
  right away as before.
- **VEGA's tips come at the right moment.** A tip about what you are doing right now waits at most about 30 seconds,
  then waits for the next fitting moment. The training's next instruction goes ahead of waiting tips, and story lines
  are never dropped. Before, a wall-climbing tip could show up minutes later inside the ship.
- **VEGA's goal flag stays.** When she marks the goal of a task you are stuck on, it shows as a violet flag on the map
  (**M**) and on the compass ("Goal 85 m") until the task is done or skipped. Before, she said "Follow the pulse!" and
  the mark was gone after 30 seconds.
- **The story counter** in the task line ("VEGA: Find the net fragment …") counts toward VEGA's next story beat (for
  example 2/8) and disappears after the last one. Before, it showed numbers like 8/204.

### 🦎 The Creature Translator (#2530)

- **The taming panel can be used again.** On desktop the cursor never came free, so you could not answer. Now click a
  button or press **1** to **4**, **Esc** stops, and gamepad and touch work. **Tab** still opens the menu, for example
  to craft the bait.
- **The panel names the bait** a creature wants and how to make it.
- **Raw food works a little:** without crafted bait, raw creature meat, berries or fruit count as half a bait, so two
  bites make one step. Crafted bait is used first.
- A taming attempt always ends with a message when the creature dies, wanders off or is tamed by someone else, so you
  are never left frozen.

### 🛵 Speeder and boat (#2535 #2578)

- **The Hover Speeder drives over water**, across lakes and seas. Lava, oil and a gas giant's gas sea still stop it.
  Getting off over water drops you into the water, and on a deep sea a leviathan hears it like a boat. It still
  unfolds only on dry ground.
- **The key hint on the speeder and boat panel is easier to read** ("F: Exit"): bigger, bold and bright, with the key
  in colour. Warnings such as an empty energy cell show in amber. Before, it was the smallest, dimmest text there.

### 📻 Radio and voice chat (#2567 #2568 #2569 #2579)

- **A radio works only while you wear it** in a module slot of your suit (**Inventory → Suit**). Holding it in your
  hand does nothing, and the game now says so. Before, every text said you only needed to have one.
- **The Radio page under Alliances** shows the radio you wear and how far it reaches, or a warning with a
  **Wear …** button that puts a radio from your backpack into a free slot.
- **Push-to-talk moved to Caps Lock.** It shared **V** with **Toggle camera**, so talking flipped the view. A saved V
  moves to Caps Lock once, and the key picker offers only keys no other control uses.
- **Voice chat is easier to find:** the radio page and the actions list show "Hold Caps Lock: talk". Without a worn
  radio, holding the key shows "No radio worn — nobody can hear you". Before, it showed "Talking…" while nobody heard
  a word.
- **A damaged voice packet no longer trips up the game.** It is skipped and voice chat goes on.

### 👀 What you see (#2531 #2534 #2556 #2571)

- **Sleep "Zzz", health bars, nameplates and "press to use" hints no longer show through walls.** A hill, a cave wall
  or a house wall hides them; glass, water and leaves don't. Beacons, thermal vision, ore-scan markers and player names
  still show through, as meant.
- **Everything you hold is a little model:** the speeder and the boat as small vehicles, plants and lamps as they stand
  in the world, and every other item as its inventory picture made solid. Before, many items showed nothing in your
  hand, and the boat looked like a tool.
- **The frame around the block you aim at is a thin, softly shimmering blue line**, easy to see at night and on snow.
  It still turns orange while you mine. **Reduce flashes** or **Reduced effects** keep it still. Before, it was nearly
  black and vanished in the dark.
- **Weather symbols** (☀ ☁ ☂ ⚡ ❄) show properly. Before, they appeared as empty boxes.

### 🌱 Plants and lamps need ground (#2532)

- **Dig away the block under a plant, a sapling, a torch or a lantern and it falls.** A wild plant is gone; fruit, a
  sapling, a bred plant, a torch or a lantern drops for you to pick up. A torch or lantern with a wall beside it or a
  block above it stays. Before, they floated in the air.
- A picked plant whose ground you dig away no longer grows back in mid-air.

### 🖌️ Textures and notes (#2575 #2576 #2577)

- **Submitting a texture works.** In the texture editor's **Submit to the developers** dialog, the three consent boxes
  showed no text, so no texture could ever be sent. Now each box shows its full sentence in every language.
- **Submit explains itself:** pressed with a box still empty, it sends nothing, says "Tick all three boxes first – then
  you can submit." and marks the empty boxes in amber.
- **Notes get buttons for bold and colour** (**Tab → Journal → Notes**): **B** for bold, eight colours and **Plain**.
  Select text to style it, or click without a selection to style what you type next. Before, you had to know the
  § codes.

### 🌍 Texts

- The 304 new and 26 changed texts in this release are available in all 14 languages.
- In English, the radio page under Alliances is now simply called **Radio** (it read "Radio (Funk)").

### 🛠️ For tinkerers

- **Village life** is documented in the new `docs/developer/VILLAGE_LIFE.md`; greetings, chatter, deed news and the
  festival phase in `docs/developer/NPC_ROUTINES.md` §12–15, the NPC voices and their voice budget in
  `docs/developer/SOUND_DESIGN.md` §9 (#2589).
- New data files: `data/village_life.json` (chatter topics, friend gifts, festival) and `data/wishes.json` (wish
  templates), both validated at load (#2600 #2601 #2604).
- **AI backend 0.4.0:** a new `POST /npc-lines` endpoint for every new NPC and VEGA line, with placeholder tokens,
  strict checks and a per-world budget (`aiLinesPerMinute` / `BBS_AI_LINES_PER_MINUTE`, default 4); `/npc-line` now
  receives `{player}` instead of the name. Older backends keep working: the game uses its written lines (#2590 #2591).
- `NpcGreeting` carries `GreetingId`, `Kind` and `Gesture`; `NpcStandingList` the wish markers; `ServerRules` the
  `FriendlyVisitors` option — all additive, no protocol bump (#2593 #2601 #2602).
- 18 new ElevenLabs sound clips `npc_voice_*` (prompts in `tools/ai-assets/gen_batch.py`, listed in `NOTICES.md`).
- New doc `docs/developer/BASE_LIFE_SUPPORT.md` explains the base air: budget, reach, partner groups, the reasons and
  the cost guards (#2539–#2543).
- Data: a recipe may carry its own `nameKey` / `descriptionKey` (#2544), a vehicle a `hoverOverWater` flag (#2535), and
  the tutorial pack has `gates.holdHints` and an optional step `midKey`, checked by `tools/validate_story_pack.py`
  (#2549 #2550).
- The F1 `/bump` snapshot lists nearby planet machines and bandits (what they do, whether they stand in water) and the
  player's training progress (#2555).
- Two new Always-Included shaders: `BlocksBeyondTheStars/WorldText` for world labels (#2531) and
  `BlocksBeyondTheStars/FxOutline` for the selection frame (#2556).
- A 4.8 KB subset of Noto Sans Symbols 2 (OFL, listed in `NOTICES.md`) joins the font fallbacks for the weather
  symbols (#2571).
- New fields on existing contractless MessagePack messages: the last hit and the fight countdown on
  `PlayerStateUpdate`, `NetCreature.SpeciesSize`, the hatch cells and `OwnerId` on `SpaceShipDesign`, and story markers
  on `NetMarker`. No protocol bump; older peers ignore them.
- Station doors built on a spacewalk are stored in the existing structure-edit store under the station's id, so the
  save version stays (#2607). ADR 0017 has an addendum: doors are walls to water and lava (#2561).

### 🙏 Thank you

- **Justus** told us the game sometimes feels lonely, and this release is the answer. He also sent nineteen reports in two days: from the gas giant, his half-flooded base, his ship and his station.
  His wishes brought the wooden tools, a speeder that crosses water, shots through leaves and buttons for notes. Thank
  you, Justus 🙏
- **Bloody Mary** started a brand-new world and wrote down what a new player trips over: the training's order, VEGA's
  goal, the attacker you can't find, the A–Z list, the blueprint filter, an animal stuck in a pond floor, the dark
  selection frame and a voice crash. Thank you, Bloody Mary 🙏
- **Lyxette** walled in a huge cave hall and asked why it had no air ("Yes, the cave IS airtight."). Now big bases
  breathe. Thank you, Lyxette 🙏

## [2026.10.14] — 2026-10-13

The water release. **Water now knows where it comes from.** The sea, rivers, waterfalls and every water block you
place never run dry, but **ponds and lakes above the sea hold only what they hold**: open one and it drains slowly
through the gap, plug the gap and it stops. **A stream runs at most about seven blocks** from its source, so it no
longer floods valleys and cave systems. **New worlds seal their water** as well: caves keep clear of ponds and rivers,
and every pond has one flat surface (#2515 #2516). Most of the rest comes from **Lyxette's** latest round of reports:
protected ground after a station visit, drones that never stopped coming, a screen that flashed red at every scratch,
swaying torches, wild animals in the base, and more (#2524).

ℹ️ **Compatibility:** the network protocol stays at **version 11** and the save version at **3**, so your saves carry
over. **The terrain generation moves to 24**, but only new worlds use it: existing worlds keep their land block for
block. The new water rules apply to every world, though. **Most ponds in an existing world have an open side, so they
drain when you touch them**, and a channel you once dug from a pond no longer gets endless water from it. Water you
placed yourself stays endless. The water, animal, drone and station fixes run on the server, so update both the game
and the server. The desktop game updates itself on start, and the browser version is always current.

### 💧 Where water comes from (#2515)

- **The sea never runs dry**, and neither does anything at or below the sea level, **rivers**, natural
  **waterfalls**, the **Waterfall Spout** or a water block you place yourself. Water you placed before this version
  is recognised once when the world loads, so it stays endless too.
- **Ponds and lakes above the sea hold only what they hold.** Open one and it drains slowly through the gap, down to
  the gap's height, with a short stream running out, and the water seeps away. Put a block into the gap and the
  draining stops.
- Dig a hole under a pond and the pond fills it from the top. Wall a pond in and fill it with sand, and the water is
  gone for good.
- **A stream runs at most about seven blocks from its source**, however many steps, shafts or cave floors lie below
  it. It no longer floods valleys and cave systems. For a tall cascade that keeps pouring, use the Waterfall Spout.
- **Lava flows end the same way**, about seven blocks from their source.
- **Old floods draw back.** Water that had flooded an area in an existing world loses its supply when the world loads
  and recedes.

### 🏞️ Sealed water in new worlds: terrain generation 24 (#2516)

- **Caves and tunnels keep clear of ponds, lakes and rivers**, so breaking into a cave no longer lets a lake pour in.
- **Every pond has one flat surface** at the height of its lowest rim, and no pond stands higher than the ground beside
  it.
- **Rivers no longer run higher than their banks.**
- As a result, new worlds have fewer and flatter ponds. Existing worlds keep their land exactly as it was.

### 🛰️ Station protection stays on the station (#2514)

- After you docked at a space station, **"This station is protected"** could block mining and building on natural
  ground inside a large invisible box, on every planet. On Lyxette's start planet the box covered the home pad. The
  station's protection now applies on the station only. None of this was saved, so a restart already cleared it.

### 🤖 Drones keep their pace (#2517)

- **Planet drones no longer come back every 15 seconds.** After a world loads, machines still arrive quickly until the
  planet has its usual number. After that, a destroyed machine is replaced at the normal, slower pace. Before, if you
  shot every machine as soon as it showed up, the quick pace never ended.

### ❤️ Calmer damage feedback (#2518)

- **Damage shows as red at the edge of the screen**, as strong as the share of your health it took. Steady small
  damage, such as a scan drone, a bite or lava, pulses the edge about twice a second.
- **Only a real hit** (5 % of your health or more) flashes the whole screen red and gives the view a light shake.
  Before, every little bit of damage flashed the whole screen and shook the view at full strength, many times a
  second.
- **Screen shake** and **Camera motion** moved from Settings → Controls to **Settings → Comfort & wellbeing**, next
  to Reduce flashes and Reduced effects.

### 🔥 Torches and wind (#2519 #2520)

- **Torches and lanterns no longer sway in the wind.** Before, they did, even deep underground.
- **Plants out of the wind stand still:** in caves, indoors, under a roof or under a thick canopy. Kelp, seagrass and
  other plants under water keep swaying with the current.
- **Torches and lanterns no longer sit on a dark or beige square.** Only the torch or lantern itself is drawn. A torch
  or lantern that has gone out now looks the same way too, instead of showing as a full block.

### 🐾 Wild animals stay out of your base (#2521)

- **No ground animal spawns on a floor you built**, base or no base: any solid block you placed counts.
- **A wild animal that gets in anyway**, through an open gate or a gap, **leaves while nobody is looking at it**. If it
  is on your floor, in your walled yard or in your sealed rooms, it is gone when you turn back.
- **This includes wild animals in a pen on your base floor.** Tame them to keep them. Your pets, bio-lab clones and an
  animal you are fighting, feeding, calling or taming always stay. Fliers, cave dwellers and water animals are not
  sent away.

### ⛏️ The tool in your hand (#2525)

- **After a restart, the tool shown in your hand is the tool you mine with.** Before, the game showed the first
  quick-bar slot but still mined with the slot you had picked last time. The game now reports your selected slot
  every time you join a world or move to another one.
- **"Not strong enough" only appears when the right kind of tool is too weak.** If you hold the wrong thing (a block,
  a weapon or nothing at all), the message says **"You need this tool in your hand for that: Basic Drill"**. If you
  carry a fitting tool, the message also tells you where it is. VEGA explains tool tiers only when a tool really is
  too weak.

### 🌱 Starting a world and F1 (#2522 #2523)

- **"Random world" uses the name you typed**, with a random seed. Before, it always made `world_<number>`. It still
  does that when the name box is empty, says `new_world` or holds the name of a world you already have.
- **F1 works in the main menu**, and also on the world list, Settings, Credits and the Editors overview, so you can
  report a problem right away, even before a world is loaded. The menu form attaches a screenshot of the menu and
  basic technical data, but no world data. Answers from the developers open in the main menu too.

### 🌍 Texts (#2513)

- German: nine texts in browser dialogs and error messages wrote umlauts as "ae", "oe" or "ue" ("Loeschen",
  "beschaedigt"). They use real umlauts now.
- The seven new or changed texts in this release are available in all 14 languages.

### 🛠️ For tinkerers

- The water model is documented in **ADR 0017** (`docs/developer/adr/`), including the water classes and the settle
  rules (#2515).
- Saves get a new `fluid_source` table for the water players placed. The server creates it on its own and fills it
  once from the existing edits, on SQLite and PostgreSQL alike.
- `tools/ai-assets/bake_prop_alpha.py` bakes a hard alpha mask into prop tiles such as the torch and the lantern
  (#2520).
- A new test catches German texts that write umlauts as "ae", "oe" or "ue" (#2513).

### 🙏 Thank you

- **Lyxette** came back with a fresh world and an old one, and every report from that round is fixed here. Thank
  you, Lyxette 🙏

## [2026.10.13] — 2026-10-13

The story release. **The game now tells its stories in separate storylines.** The **basic training** is a tutorial of
its own in six short parts, and **18 short courses** teach the rest of the game when the moment fits. **VEGA's story**
runs as its own storyline in nine chapters, and its big moments are **staged as real scenes** with camera flights. The
new **Journal** tab shows where you are in each storyline and lets you start, skip or replay any part. On top of that,
the menu tab with your character is now called **Character**, world admins can **pause the main story** without
anyone losing progress, the **Codex** reads in all 14 languages, and hints, buttons and the Codex name **the keys and
gamepad buttons you actually use** (#2459, follow-ups #2485).

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain generation
at **23**: your saves and worlds carry over unchanged, including your VEGA progress. Before the server updates an older
save, it now keeps a copy of it in the world's backups. An older game can still join a 2026.10.13 server and gets the
old tutorial there; the Journal, the short courses and the main-story switch need the game and the server on
2026.10.13, so update both. The desktop game updates itself on start, and the browser version is always current.

### 🎓 Basic training and short courses (#2463 #2466 #2469 #2473 #2479 #2480 #2481 #2482 #2487 #2488 #2498 #2499)

- **The basic training is a tutorial of its own now**, in six parts with 40 short steps. Every step works the same
  way: VEGA explains something, you try it, and the game checks that it worked.
- **18 optional short courses** cover the rest of the game: research, flying, stations and trade, the navigator, the
  workshop and titanium, the ship builder, your homestead, station building, the crystal workshop, factories, animal
  friends, the garden and the lab, neighbours, defence, travelling, playing together, the creative tools and exploring.
  VEGA offers a course when it fits what you are doing.
- **VEGA asks first.** After her welcome she asks once whether you want the training: **"Let's go"** or **"I know the
  game — skip"**. A course offer comes with **"Start now"** and **"Later"**; hold <kbd>N</kbd> or click to start, tap
  <kbd>N</kbd> for later.
- **Skipping the basic training** suggests the short courses that match instead.
- **New world option "Short courses only":** no basic training at the start, but VEGA still offers the short courses.
  The switch in the settings is now called **"Tutorial & courses"**.
- **"Restart tutorial" works again.** Before, it did nothing.
- An older game version on a 2026.10.13 server gets the required tutorial parts again, so VEGA's story starts there too.
- In the homestead course, a closed cave or a sealed room no longer counts as a fenced-in yard: the yard needs open sky.

### 📓 The Journal and the new world's Stories page (#2462 #2471 #2472 #2500)

- A new **Journal** tab in the menu lists every storyline you follow: the basic training, the short courses and VEGA's
  story.
- You can **start, skip, replay or restart** any part there and switch single courses on or off. If a step gets stuck,
  skip it in the Journal.
- **"Start the story now"** begins VEGA's first chapter straight away, without the basic training.
- A course you have already done says so, instead of offering steps you have long finished.
- **Creating a world** has a new **Stories** page: which story the world tells, how fast it unfolds, and whether new
  players start with the basic training. A world admin can change all three later in the world rules.

### 🤖 VEGA's story in nine chapters (#2460 #2462 #2465 #2470 #2475 #2476 #2490 #2491 #2492 #2493)

- **VEGA's story is its own storyline for the whole world**, with nine chapters, leads and story missions. The
  prologue opens the game; chapter 1 follows the basic training or starts right away with "Start the story now".
- The story still moves on with what everyone does in the world and never waits for one quest to be finished.
- **Joining a world where the story is already further along:** what happened before you arrived is told as one short
  recap.
- **A new player on an older multiplayer, arcade or LAN world** now gets the prologue and the tutorial. Before, they
  counted as a veteran and got neither.
- **The Guardian system no longer disappears from the star map** after a restart.
- An operator watching a world, an admin's silent jump and every new guest name no longer push the story forward.
- The list of story moments is no longer lost when you rejoin, and mission messages are translated.
- If your station is put into service while you are offline, you hear about it the next time you join.
- A story marker whose target is out of reach for a moment is set again a little later instead of being lost.

### 🎬 Story scenes (#2461 #2467 #2468 #2474 #2477 #2478 #2494 #2495 #2496 #2497)

- **VEGA's big moments are staged as scenes:** chapter openings with camera flights, the real heal tank in "What You
  Are", the Guardian system revealed on the star map, the finale, and a duel dialogue with its own answer buttons. The
  basic training uses short title cards, and three new chapter sounds play at the big turns.
- **Skipping works everywhere:** <kbd>Esc</kbd>, the gamepad's B button or the on-screen Skip button. Before, only Esc
  worked.
- **<kbd>N</kbd> moves the text on**, and a scene ends about a second after its last line, instead of waiting out its
  full length.
- VEGA's voice crackles in her speaker box, and the background sound gets quieter under cards and scenes.
- The flight HUD and the radar hide during big scenes such as "Lift-off!", and the ending hides the HUD and holds the
  controls until it is over.
- Cards dim only the world; the HUD and the crosshair stay bright.
- A card you missed during a flight comes back as a banner after landing, and **"Watch again"** lists the ending once.

### 🧑‍🚀 The Character tab and the main-story switch (#2505 #2506)

- The menu tab with your character, "People you know" and the world options is now called **Character**. The
  **Settings** screen in the main and pause menu (graphics, sound, controls, language) keeps its name.
- **World admins can switch the main story** between VEGA and **None** in the world rules of the Character tab. Leaving
  a running story asks first, and everyone online gets a message.
- **With "None", nothing of VEGA runs:** no lines, leads or missions, no net fragments, and the Guardian system is off the
  map. Everyone's VEGA progress is kept, so the story continues where it stopped once you switch back.

### ⌨️ Key names that match your controls (#2502 #2503 #2507)

- Hints, flight and spacewalk lines, buttons, server messages and item and block descriptions no longer name fixed
  keys. They show **the key you bound**, the matching button on your gamepad, or "ACT" on a touch screen.
- **The gamepad's flight and spacewalk lines** are built from your pad's real buttons, with Xbox, PlayStation or
  Nintendo names and your trigger setting.

### 📖 The Codex in all 14 languages (#2508)

- All 40 Codex articles are now in every language of the game, translated and then checked by hand.
- The Codex names your own keys and buttons too, like the rest of the game.

### 🌍 Texts (#2501 #2508)

- In the 12 community languages, about 675 texts now use **one name per thing**. For example: the Ukrainian matter
  forge and matter dust no longer read like a swear word, Polish no longer calls the forge a refinery, the Turkish
  matter forge no longer has three names, and the Chinese detoxifier no longer shares the decontaminator's name.
- The five texts that still said "tech tree" now say **Blueprints**, like the tab.

### 🛡️ Hosted worlds and the arcade (#2464 #2486 #2500)

- **A guest on a glitch.fun arcade world no longer becomes the world's admin.** Before, whoever joined a fresh arcade
  world first got admin powers. Arcade worlds now turn such powers back into a normal player at the next join. On
  worlds from the portal, only the owner becomes admin.
- **An uploaded save from a newer game version** is refused with a clear message, and a world that needs a newer server
  says so instead of failing to wake up. Official Worlds shows a **"needs a server update"** label on such a world.
- A world that runs a story your game does not know yet shows a one-time notice.

### 🛠️ For tinkerers

- **New storylines are data only:** a story pack is a folder of JSON files with chapters, steps, texts and scenes, and
  needs no C#. `docs/developer/STORY_PACK_AUTHORING.md` explains how to write one, and `tools/validate_story_pack.py`
  checks it (#2483).
- A broken story pack is skipped and logged instead of stopping the server from loading the rest (#2489).
- Self-hosters: the new server option `BBS_NO_PLAYER_ADMINS` / `--no-player-admins` turns player admins back into
  players at join (#2486). See `docs/developer/SELF_HOSTING.md`.
- The tests on every pull request finish sooner: the world-generation caches no longer wait on one shared lock, and the
  two longest settlement tests are split up (#2455 #2456).

## [2026.10.12] — 2026-10-10

The voyage release. **Travelling from the map is a real trip now:** when your ship is parked on the ground and you pick
another world on the map, the ship **takes off, warps to another star system if it has to, and lands** on the world
you chose. Before, the screen just cut to the new place (#1614). **Water got quicker and calmer at the same time:** it
runs about twice as fast, a pond you add water to grows to its new size, and the flood near the first landing spot of
every world that never came to rest is gone (#2447 #2448 #2449). Ahmed (ahmdkaml) built the server side of the trip and
the map's lock earlier and is co-author of this part.

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain generation
at **23**: your saves and worlds carry over unchanged. Water that already flooded an area in an existing world stays
where it is (the game cannot tell it apart from water you placed), but it comes to rest now. The full take-off, warp
and landing needs the game and the server on 2026.10.12, so update both. The desktop game updates itself on start, and
the browser version is always current.

### 🚀 Travelling from a parked ship (#1614)

- **Pick a world on the map while your ship is parked on the ground** and travel there: the ship **takes off**, the
  **hyperspace warp** carries you across if the world lies in another star system, and the ship **lands** on the world
  you picked, just like a landing you fly yourself.
- **You don't steer during the trip.** The controls come back once you stand on the new world.
- **"Hyperjump to this system" from a parked ship** takes off first now, then warps and leaves you **in flight** in the
  new system. Before, it could hang in the take-off and never jump.
- A jump you start while you are already flying (system chart, Hyperspace tab) still warps straight away, as before.
- If the trip cannot finish, for example because the landing is refused, you get the controls back in flight instead
  of being stuck.

### 💧 Water that flows and settles (#2447 #2448 #2449)

- **Water runs about twice as fast:** placed water spreads about seven blocks in a second and settles shortly after the
  last block you place. **Lava keeps its slow pace** of one block every half second, so a breached crater still gives
  you time to step back.
- **Adding water to a pond makes it grow.** Before, water placed into a pond that had already come to rest left the
  pond as it was.
- **The endless flood near the start is fixed.** Every world wraps around, and the line where it joins up lies close to
  where you first land. Water poured near that line never came to rest and kept spreading. It settles now like
  everywhere else.

### 🎯 Target lock (#2450)

- **A lock on a ship that seems impossibly far away is released** instead of pointing at nowhere, and the game writes a
  short note about it into its log. If you send an F1 report after that happens, the note tells us which ship caused
  it, so we can find out why a ship ends up there at all. The crash this used to cause was already fixed in 2026.10.11.

### 🌍 Texts

- Korean: the map button **"Hyperjump to this system"** read "move the focus to this system". It now says hyperjump.

### 🛠️ For tinkerers

- The ten parallel test jobs on every pull request get an even share of the work again, so the slowest one no longer
  runs into the time limit.

### 🙏 Thank you

- **Ahmed (ahmdkaml)** built the server half of the trip from the map and the map's lock for unvisited worlds in other
  systems. The take-off, warp and landing in this release build on that, and his credit line now names it, in the game
  (all 14 languages) and in the README.
- **dr-Tikool** sent the crash report that showed the far-away lock still needed a safety net.

## [2026.10.11] — 2026-10-10

The playtest release. **One afternoon of two-player Sandbox, twenty-eight reports, one update.** Justus and Aasim
played together on 2026.10.10 and pressed F1 at everything that bothered them. What came out of it: **a real crate
screen** where you move stacks by click, **ships that stay visible** while their pilot walks around inside them,
**avatars that nod and crouch**, **a gas giant in almost every system** of new galaxies, **suit energy that never runs
out in Sandbox**, and a handful of crash and glitch fixes (#2441). Repairing your ship got clearer too: the game now
says where the hull plates come from and how to start the repair from wherever you stand (#2423 #2424).

ℹ️ **Compatibility:** the network protocol stays at **version 11** and the save version at **3**: your saves and worlds
carry over unchanged. The terrain generation moves from **22 to 23**. Only galaxies created from now on get the extra
gas giants; existing worlds keep their planets exactly as they are. The crate screen, the parked-ship view and the
crouching and nodding avatars need the game and the server on 2026.10.11, so update both. The desktop game updates
itself on start, and the browser version is always current.

### 📦 A real crate screen (#2436)

- **Press E at a storage crate or wood box** and a screen opens: **what is in the crate at the top, your backpack below.**
  Click a stack to move it across; hold **Shift** while clicking to move every stack of that kind.
- **Anything goes in by hand now:** blocks and ores, but also food, medpacks, tools and weapons. A crate's filter
  (*What belongs in here?*) can name them too, so a food crate or a tool crate works.
- **H** stays the quick sweep for loose materials and blocks and never takes your tools or food. *Store all materials*
  and *Take everything out* (**G**) sit as buttons on the screen.

### 🧑‍🚀 Playing together (#2431 #2434 #2435 #2440 #2433)

- **A parked ship stays visible.** When a pilot gets up and walks around inside the ship in space, everyone else still
  sees it floating there, engines off, labelled *Name · parked*. Before, it simply vanished.
- **Heads nod and bodies crouch.** Other players' heads follow where they look up or down, and crouching shows as a
  squat. Your own avatar in the third-person view does the same.
- **No more ships stuck inside each other at take-off.** When several ships launch into the same orbit, each one now
  rises a little to the side of the ships already out there.
- **Fewer beards:** about two in three of the faces you meet are clean-shaven now (it was two in five).

### 🪐 A gas giant in almost every system (#2437, terrain generation 23)

- In galaxies created from now on, **almost every system with two or more planets has a gas giant on its outermost
  orbit**, and a system with four or more planets sometimes gets a second one just inside it. Before, only about one
  system in four had one, and some galaxies had none at all.
- The planet you start on, the first planet with breathable air and the galaxy's landmarks never turn into gas giants.
- **The system chart shows gas giants in amber and a bit bigger** than the other planets, visited or not.

### 🔧 Repairing your ship (#2423 #2424)

- **Hull plates come from the workbench, not from a factory.** The crafting list showed two identical *Iron plate*
  cards, and the factory one often came first. Now a factory recipe says **· Factory terminal** on its card and sorts
  behind the workbench version unless a factory terminal is in reach. The repair panel names the bench behind each
  material: *Iron plate ×10 · Workbench*.
- **The repair panel tells you what to do from where you are.** On foot: go inside the ship to the cockpit or the
  ship console and press **R**. At the helm: press **R**. In the pilot seat: press **F** to step inside first. On a
  gamepad it says *Actions (L3) → Repair (ship / wreck)*, and on touch you tap the button.
- **The cockpit and the console say "Repair ship (R)"** while your ship needs it, and pressing R anywhere else tells
  you where to go instead of doing nothing.
- **Gamepads can start the repair** from the Actions list at your own cockpit or console now.
- A hull dented **in flight** now shows its current damage at the helm. Before, the panel still showed the damage from
  the last landing.

### 🐞 Fixes from your reports (#2428 #2429 #2430 #2432 #2438 #2439)

- **A crash when locking a ship that had flown absurdly far away** is fixed. The server now also ignores a ship
  position that far out, so one ship gone astray can no longer crash every pilot who locks onto it.
- **F1/F2 report screenshots and chat photos were upside down** since 2026.10.10 on Windows and Linux. They are the
  right way up again.
- **Sandbox: suit energy no longer runs out.** The battery stays full, so nothing is refused for lack of energy.
- **Standing on a carpet, a plate or a slab** no longer teleports you back to where you stood before. The fall guard
  thought you were stuck inside a block.
- **A ladder on an east or west wall** no longer shows its picture turned sideways.
- An error when quitting the game while a target was locked is fixed.

### 🌍 Texts (#2420 #2227)

- Ukrainian: two Russian words slipped into the Ukrainian texts (the touch **Jump** label and a hyperjump line on the
  map). Both are Ukrainian now.
- Everything new is in all **14 languages**, and the 2026.10.10 "What's new?" texts arrived in the twelve community
  languages (#2227).

### 🛠️ For tinkerers (#2444)

- The automated test run on every pull request is split across ten parallel jobs instead of six, so a check finishes in
  about seven or eight minutes again.

### 🙏 Thank you, Justus and Aasim

Almost everything in this release started as an F1 report from your two-player afternoon, including the upside-down
screenshots, which only showed up because you sent so many of them. Three of your reports still need a bit more
information from you, and we are on them. **Aasim** is in the credits now, in the game (all 14 languages) and in the
README.

## [2026.10.10] — 2026-10-09

The atmosphere release. **The air and the weather now leave their mark on every world.** Mist gathers in the valleys
around dawn and dusk, cloud shadows drift over the land, leaves and grass sway in the wind, rain leaves the ground
wet and glossy, snow caps the roofs and rocks, your eyes adapt when you step into a cave, lava, crystals and glowing
plants light their surroundings, and under water the view closes in with dancing light and rising bubbles (#2408).
The game runs on **Unity 6.6** now, and the browser version starts on **WebGPU** where the browser offers it. Climbing
changed too: **hold Jump to hold on, let go to slide down** safely, and a two-block wall goes in one jump (#2384). And
the water surface, which the new mist had almost swallowed, reads clearly again (#2410).

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain
generation at **22**: your saves and worlds carry over unchanged. Everything in this release lives in the game itself,
so all the new effects show on your existing worlds too. The desktop game updates itself on start, and the browser
version is always current. Servers do not need to change for this release; to be safe, game and server should both
be on 2026.10.10.

### 🌫️ Living air and light (#2393 #2406 #2394 #2395 #2396 #2400)

- **Mist in the valleys:** around dawn and dusk and in fog weather, mist gathers in the low ground and burns off toward
  noon. Looking toward a low sun, the haze glows golden. Caves and interiors stay clear.
- **One haze for everything:** creatures, ships, scattered rocks, particles and clouds now fade into the distance like the
  terrain does. Before, a ship far away stood razor-sharp in a hazy landscape.
- **Cloud shadows** drift over the land with the wind.
- **Eyes adapt to the dark:** a cave starts dark and resolves after a few seconds; stepping back into daylight dazzles
  for a moment. Nothing flashes, it is a slow ramp.
- **Flickering torchlight:** the light of torches, campfires and lanterns breathes; lamps and crystals stay steady.
  **Reduce flashes** keeps every light steady.
- **From orbit and at night:** planets with air show a lit atmosphere rim with a warm terminator and a dark night side,
  shooting stars cross the night sky now and then (sometimes as a meteor shower), and very rarely a distant ship blinks by.

### 🌧️ Weather that leaves a trace (#2397 #2398 #2399)

- **Wind in leaves and grass:** tree crowns, plants and grass tufts sway, gently on a calm day, hard in a storm.
- **Wet ground and snow caps:** rain darkens and glosses the open ground and it dries again over minutes; snowfall caps
  the upward faces, roofs included, and the snow melts when it warms up.
- **Rain splashes** where drops meet the ground near you. Rain, snow, hail and ash fall as soft drops and flakes instead
  of little cubes.

### 🌊 Deeper water and caves (#2401 #2402 #2407 #2403)

- **Under water** the view closes in to a few metres in the water's own colour, sunlight dances on the sea floor, and
  bubbles rise past your visor.
- **Light shafts** reach into cave mouths, pits and gaps in the canopy when you stand in the shade and the sun is up.
- **Lava and crystals light caves:** lava, crystal blocks and the glowing flora cast a quiet light of their own. A lava
  lake glows at its shores, a crystal cavern in its colours. Mine the rock off a buried lava or crystal face and it
  lights up at once.
- **Soft particles:** dust, mist and smoke no longer cut a hard line into the ground (Medium and up).

### ⚙️ Your choice: the "Atmosphere effects" settings (#2404 #2392 #2391)

- **Settings → Graphics → Atmosphere effects** sets them all at once: **Off**, **Some** (the cheap ones, which is what the
  browser's Low preset gets), **All**, or **Custom** with one switch per effect. The expensive ones (cloud shadows,
  light shafts, the lava and crystal light, soft particles, the underwater light patterns) need the **Medium** preset or
  better regardless of the switch. **Reduced effects** makes the eye adaptation gentler.
- The switch that used to be called "Volumetric fog" now says what it always did: **Distance haze & sun rays**. The
  "Reflections" switch, which did nothing, is gone.
- **Hot worlds on Low:** the heat shimmer used to draw a grey panel over the view on the Low and Potato presets (the
  browser's default). It now shows only where the preset can draw it.

### 🖥️ Unity 6.6 and WebGPU in the browser (#2389 #2390)

- The game is built on **Unity 6000.6** now (it was 6000.4). Nothing changes in how you play; the newer engine is what
  makes the browser's WebGPU path possible.
- **The browser version starts on WebGPU** where the browser has it (current Chrome and Edge, for example) and falls
  back to WebGL 2 everywhere else. If something looks wrong, add `?bbsGpu=webgl2` to the address to force the old path.
  Screenshots for the F1/F2 reports and the chat work on both.

### 🧗 Climbing: hold Jump to hold on (#2384 #2385 #2386 #2387)

- **Hold Jump to hold on.** Jump at a wall, keep pushing towards it and **hold Jump** (Space, pad (A), touch JUMP): you
  grab on. On the wall, Jump is your grip: push towards the wall to climb up, pull away to climb down, move along it
  sideways, or hold only Jump to hang still (mining from the wall keeps working). **Let go of Jump and you slide down**
  at a safe speed, no grip spent, and a new press stops the slide. Crouch still drops you off. With a jetpack and suit
  energy, holding Jump keeps you flying; when the tank runs empty at a cliff, the held Jump grabs the wall instead of
  letting you fall.
- **Two-block walls in one jump.** Pressed against a wall, the first airborne moment used to grab and kill the jump, so a
  two-block step became a slow crawl. Now a jump that falls short of a ledge pulls you over it as soon as the edge is
  in reach, a ledge the jump clears is simply landed on, and a tall wall is grabbed at the top of the jump.
- **"No room" message.** Pushing up at an edge where the pull-up is refused (no room above the edge, or the edge gives
  no hold) now says so once instead of leaving you hanging in silence.
- The manual's climbing section, the keyboard, pad and touch tables, VEGA's climbing hint and the Codex article were
  rewritten to match, in all 14 languages.

### 💧 The water surface reads again (#2410 #2411 #2412 #2413 #2414 #2415 #2416 #2417)

- After the atmosphere package, the sea at dusk was a flat haze where sea and shore were one: the new valley mist lay
  on the water at full strength, and the water hazed its reflection a second time. The water now hazes its own colour
  once, the mist counts at half strength on water, and the sky's sheen on the surface is a little stronger, so the sea
  reads from the shore and you still look into the water from above.
- The **world's water colour continues to the horizon** now, the rainbow sea's bands included. Before, the far sea was
  always classic blue past the loaded chunks.
- Rain and snow no longer leave wet patches or snow caps on the seabed under the shallows, and under water the old
  screen wash is thinner now that the water has its own haze.
- The clip recorder no longer leaves its test worlds in the singleplayer list (#2417).

### 🛠️ For tinkerers (#2405)

- The clip recorder can pin the time of day, the weather and a pose (a cave, a shore, under water, dense flora, a lava
  lake), and ships a standing manifest of look-check scenes, so a change of the look can be compared on the same seed
  before and after. See `docs/screenshots/README.md`.

### 🌍 Texts (#2227)

- Everything new is in all **14 languages**. The 2026.10.9 "What's new?" texts arrived in the twelve community
  languages (#2227).

## [2026.10.9] — 2026-10-07

The black-gold release. **Oil is now something you can find.** On new worlds, black **tar seeps** with an oil puddle
show where a pocket lies below, and the pockets hold about twice as much oil. On every living world, the **terrain
scanner** now listens for oil and pings the nearest pocket on your compass (#2377). Lubricant can also be refined from
**biofuel**, on every world. And from your reports: VEGA's debris-field tip works again, the flight recorder in a debris
field has a name and a shape you can see, and fruit no longer leaves see-through holes in tree crowns.

ℹ️ **Compatibility:** the network protocol stays at **version 11** and the save version at **3**: your saves and
worlds carry over unchanged. The terrain generation moves from **21 to 22**. Only worlds created from now on get the
tar seeps and the fuller oil pockets; existing worlds regenerate exactly as before. The oil echo and bio-lubricant work
on existing worlds too. To get everything new, game and server should both be on 2026.10.9. The desktop game updates
itself on start, and the browser version is always current.

### 🛢️ Oil you can find — generation 22 (#2377 #2370 #2371 #2372 #2373 #2374 #2375)

- **Tar seeps:** on worlds created from now on, about **three oil pockets in eight** reach the surface. You see a black
  **tar patch** with a small **oil puddle** in the middle, and under it a column of soft tar runs straight down to the
  pocket. Dig along the black trail. Nothing grows or is built on a seep, so it stays easy to spot.
- **Fuller pockets:** the pockets were flat by mistake. They now reach their full height, up to ten blocks of oil
  instead of four, and hold about twice as much oil as before.
- **The terrain scanner's oil echo:** on a living world, every scan pulse also listens for oil. The nearest pocket
  within **800 m** that still holds oil gets a **ping** on your compass and map and a violet marker. A second message
  tells you how far away it is and how deep ("Oil echo: a pocket about 420 m away, about 70 blocks down"). A pocket
  you have pumped dry stops answering. This works on existing worlds that already have oil pockets too.
- **Bio-lubricant:** no oil in sight, or a world from before oil existed? The refinery now also makes lubricant from
  **3 biofuel + 1 carbon**. Crude oil stays the cheaper way (1 oil + 1 carbon → 2 lubricant). Lubricant is what the
  jump generator, the better drills, the speeder, the fabricator and the clone tank need.
- **Codex:** a new article, **Oil and Lubricant**. *Prospecting & Ore* now gives depths that match the real worlds,
  the Planets chapter shows which world types hold oil, and the planet scan says "40–120 blocks underground".
- **Gas giants** no longer promise oil. They never had any; the planet scan now says so.

### 📨 From your reports (#2368 #2363 #2364 #2365 #2366 #2367 #2379)

- **VEGA's debris-field tip** never showed: the line that explains debris fields broke before it reached a single
  2026.10.8 player. It works now, and the tips log shows the right key names instead of raw placeholders. Thanks to
  **Hadewin** for the crash report that found it.
- **The flight recorder** in the middle of a debris field was a near-black box you could hardly see against space.
  It is now bigger and has a glowing copper line. The target lock calls it **Flight recorder**, and once a field is
  salvaged out, VEGA tells you that the box stays and cannot be salvaged. Loot floating free shows as **Loot** on the
  lock instead of a technical name. Thanks to **Layex** for the "what is this?" report with a screenshot.
- **Fruit x-ray:** looking past a fruit hanging under a tree crown showed the sky through the leaves. The crowns are
  closed again around fruit and berries. Thanks to **Justus** for spotting it.

### 🛡️ Fair play for gadgets (#2376)

- The **fluid pump**, **terrain blaster**, **stasis projector**, **creature translator**, **sampler** and the rail
  tools now only work on what you can actually reach, the same 8 blocks as mining. Before, a modified game could pump
  a pocket on the other side of the map or freeze an animal far away. Normal play never hits the limit, and a use
  that is out of reach costs no energy.

### 🌍 Texts and more (#2378 #2227)

- Everything new is in all **14 languages**. The Chinese texts now give the gas giant one name everywhere, and the
  Japanese texts give the Crystal Net one name everywhere. In Polish, tar is now „Smoła“.
- The 2026.10.8 "What's new?" texts arrived in the twelve community languages (#2227).

## [2026.10.8] — 2026-10-06

The spectacle release. New worlds grow **far-out terrain**: fields of crossing stone arches, thin pillar islands
with a meadow and a waterfall on top, table mountains joined by rock bridges, cave portals you can fly into and
daylight halls with a forest under a hole in the ground, and fossils of giants surfacing from the sand — plus four
planet types where one of these is the whole landscape (#2331). In space, many systems now hold a **debris field**
with wreckage, a flight recorder and sealed salvage capsules, salvage pays once per galaxy, destroyed ships leave
wreckage, and **raiders fly real ships** (#2351).

ℹ️ **Compatibility:** the network protocol stays at **version 11** and the save version at **3**: your saves and
worlds carry over unchanged. The terrain generation moves from **20 to 21**, and only worlds created from now on get
the spectacle terrain and the four new planet types; existing worlds and galaxies regenerate exactly as before.
Debris fields do appear in existing galaxies too, without moving any planet, station or wormhole. To get everything
new, game and server should both be on 2026.10.8. The desktop game updates itself on start, and the browser version
is always current.

### 🏞️ Spectacle terrain — generation 21 (#2331 #2332 #2333 #2334 #2335 #2336 #2337 #2338 #2339 #2340 #2341 #2342 #2343)

- **Arch lands:** dry rock worlds grow fields of three to seven stone arches crossing at different heights, rows of
  arches end to end, double-decker arches, and now and then a fallen one with its rubble between the pillars.
- **Pillar islands:** thin stone towers 40 to 90 blocks tall, alone or in pairs, with balconies on the way up and a
  crown island on top — a meadow with a pond and an endless waterfall, snow or ice when the crown stands high enough.
  The climbing gloves stop under a balcony, the rope gun pulls you over its edge: every pillar is a climbing puzzle.
  Data caches, trees, boulders and rare ore wait on the balconies and crowns.
- **Bridge mesas and impossible tables:** table mountains of one height joined by rock decks (one in three broken),
  and tables with a roof that reaches past their walls, a ring over empty air, a second table on top, a tilt or a few
  gates through the base; a quarter of the big tables hides a rock shelter at the foot of the wall.
- **Wave rocks:** ridges that curl over the ground with a sheer front and air below the lip.
- **Cave portals and daylight halls:** karst mountains open in mouths a ship fits through, and halls hide under the
  ground with the sky in their roof — a forest and often a lake on the floor, and a walk-in tunnel from outside.
- **Fossils:** a sauropod skeleton lying on its side, a giant skull you can walk into, a serpent's spine winding over
  the ground. They are made of bone and carry no runes — **scan the bones where they lie** and the find pays like
  reading a monument (Codex → Discoveries → Monuments). Dry worlds show bone layers in their cliffs and fossil ridges
  with ribs standing as a vault, now and then a giant with ribs forty blocks tall.
- **Four planet types** carry one family as their whole landscape: **Arch Lands**, **Pillar World**, **Hollow World**
  and the **Ossuary World**. Every galaxy created from now on has each of them at least once, outside the start
  system, and new galaxies hold more of the unusual planet types than before.
- The far view shows sky islands and crowns from a distance, and landing pads and buildings keep clear of anything
  above them or hollow below them.

### 🛰️ Debris fields and salvage (#2351 #2352 #2353 #2354 #2355 #2356)

- Many systems hold a **debris field**: a cloud of wreckage around a still-ticking **flight recorder**, listed on
  the travel screen, copper on the radar and the system chart (**M**, click to set a waypoint), and a fly-to of its
  own. Fly close and the recorder tells what broke here — a freighter's spilled cargo, a shipyard's scrap, a broken
  satellite, alien wreckage or an old battle.
- The **mining laser** or an EVA pick breaks the eight to twelve **fragments** for scrap metal, plating, cabling and
  the like (they drift back in on your next visit, like belt rocks). The **tractor beam** pulls in the one or two
  sealed **salvage capsules** — energy cells, circuit boards, data fragments — which pay **once per galaxy**.
- **Salvage pays once** at the space wreck too: what you carve off stays carved, even after a restart, and a wreck
  stripped to its last plate is gone for good — the travel screen then says *salvaged*. Fixed on the way: an EVA
  pick could mine a wreck to nothing **without paying its salvage**.
- Inside a field, drifting rubble **taps your shield** every few seconds while you move — never the hull — so take
  it slow. A ship without shields just hears the clank.
- **Combat debris:** destroyed drones, saucers, cruisers and raiders leave two or three fragments you can carve
  like any debris.
- How many systems hold a field is a world option (**Debris fields**, advanced page: off · very rare · rare ·
  normal · frequent). Existing worlds use *normal*.

### 🏴‍☠️ Raiders fly real ships (#2357)

- Raiders no longer fly a plain wedge: each one flies **one of the known ship classes** in near-black plating with
  a rust-red band — mostly the small hulls, now and then a big hauler — and turns toward where it is going. The
  bigger the hull, the more hits it takes.
- Shoot one down and its ship **breaks apart** into wreckage you can carve for scrap. A ship coming apart is a
  machine — never a person (see the parents' guide).
- A defeated pilot's own ship is the one that goes dark now, not the first ship in the area.

### 🔊 Sounds (#2358)

- Three new sounds: the clank of rubble on your shield, the pull of a salvage capsule and a raider's warp-in.

### 🌍 Texts and more (#2359 #2227 #2350 #2349)

- Everything new is in all **14 languages** — the planet names and descriptions, the recorder's stories, the fossil
  finds and the world option. The 2026.10.7 "What's new?" texts arrived in the twelve community languages (#2227).
- The manual's life-pod entry was corrected: fly within about 14 units and the survivor comes aboard — no tractor
  beam is needed.
- For hosts and developers: `scripts/make-test-world.ps1 -Sandbox` now creates the same Sandbox the create-world
  panel does, with blueprints, ships and the creative kit (#2350), and the README's feature list caught up with the
  last two months (#2349).

## [2026.10.7] — 2026-10-05

The grappling release. A new tool, the **energy rope gun**, shoots a glowing rope at a cliff and reels you up, across
a gap or out of a hole (#2317). On foot, the pause menu now has **"Back to my ship"** for when you have wandered too
far (#2286). In space, **asteroids** join the target lock, so mining works on a gamepad and a tablet too (#2326). And
after the last playtest, drills and scanners no longer hit like weapons, the starting Laser Cannon reaches further, and
bandits follow you across the world's seam.

ℹ️ **Compatibility:** the network protocol stays at **version 11**, the save version at **3** and the terrain
generation at **20**: your saves and worlds carry over unchanged. To get everything new, game and server should both be
on 2026.10.7. The desktop game updates itself on start, and the browser version is always current.

### 🪢 The energy rope gun (#2317 #2318 #2319 #2320 #2321 #2322 #2323)

- A new held tool: **left click** (pad RT, touch MINE) shoots a glowing **energy rope** at a solid block up to
  **24 blocks** away. **Hold the right mouse button** (pad LB, touch PLACE) and the rope reels you in.
- Where you arrive depends on what you hit: on **top of a block** you land on it, on the **side of a cliff** with
  free space above the rope pulls you over the edge (no climbing gloves needed), and anywhere else you **hang** on the
  rope. Let go of the button and the winch holds you; **crouch** drops the rope, **jump** hops off.
- It never hurts: no damage to anything, never on creatures or players, and when you let go high up the fall is
  softened. It costs 3 suit energy per shot.
- The rope snaps when its anchor gets too far away or something blocks the line. Switching the quick-bar slot,
  water, vehicles, trains, seats, the ship and space all drop it.
- The rope glows, pulses towards you while it pulls and fizzles when it lets go, with sounds of its own. The crosshair
  turns mint over a block the rope can hold, and other players see your rope.
- Craft it in the **workshop** after researching it in the **Suit** branch, right after the climbing gloves. VEGA
  explains the controls the first time a rope holds.

### 🏠 "Back to my ship" (#2286)

- The pause menu has a new button on foot: **Back to my ship** takes you straight aboard your landed ship.
- It recharges for **three minutes** (the button counts down), and it does not work in the middle of a fight, while
  you are falling, or when your ship is not landed on this world. Each refusal tells you why.
- Worlds can switch it off in the world options (next to the starter teleporter). It is on by default and off on
  dangerous worlds.

### 🪨 Asteroids in the target lock (#2326 #2327 #2328)

- **Target ahead** now works on a gamepad (**L3**) and a tablet (**⋯ → Target ahead**), so every pilot can lock a
  rock, not just with the right mouse button.
- **Shoot an asteroid** with nothing locked and the lock picks it up. When a rock is destroyed and no enemy is left,
  the lock moves on to the **nearest rock** your laser can reach, so you can mine one rock after the other.
  The frame says *In range* or *Too far — fly closer*.
- With a laser that can mine selected, the **three nearest rocks** within its reach join the target cycle (**T**)
  after the enemies. While an enemy attacks you, only enemies count.

### ⚔️ Weapons fight, tools dig (#2306 #2284 #2307)

- A drill, a scanner or a gadget in your hand now hits like a bare fist. Before, a titanium drill was a strong weapon
  that cost nothing; now weapons are the upgrade for a fight.
- The **Laser Cannon** your ship starts with reaches **60** instead of 45, so you can hit back at enemies that
  shoot from range.
- **Bandits** no longer get stuck at the world's seam, the place where a walk around the planet closes the loop,
  and the shock gloves' push works there too.

### 🗺️ The map and other systems (#1614)

- The map no longer offers to travel to a world in **another star system** you have never landed on, even with
  Instant Travel on. It shows how to get there instead: hyperjump into its system first, then fly there and land.
  Contributed by **ahmdkaml** — thank you! 🙏

### 🧪 Sample filters (#2324)

- The filter buttons above the samples (in the bio lab and on *Inventory → Samples*) are now as wide as their words,
  so long names like "Lagerstätten" no longer break in the middle.

### 🌍 Texts and more

- Everything new is in all **14 languages**. The 2026.10.6 "What's new?" texts arrived in twelve more languages
  (#2227), and the map's hint text was updated in the twelve community languages too.
- Behind the scenes, an editor test that had been out of date since September was brought back in line (#2312).

## [2026.10.6] — 2026-10-05

The suit-up release. Your **suit** gets its own page: the worn pieces sit around a **figure**, and a click on any
slot shows everything that fits, from your backpack or, aboard, straight from the **cargo hold** (#2298). Six new
pieces join it: a **titanium set**, **spring boots** that jump higher, a **glider** for the back and a **suit
battery**, and the suit now has **four module slots**. Next to the quick-bar a small **gear strip** shows your lamp,
jetpack, glider and stealth suit, the stealth suit finally switches on (**B**), and the radar scanner shows nearby
creatures and players on the compass. Also new: **shock and energy gloves** you swing with both hands, a **target
lock** in space, a way down from summits that poke above the atmosphere, and a sample case that keeps its overview.

ℹ️ **Compatibility:** the network protocol goes to **version 11**, so game and server must both be on 2026.10.6. An
older game cannot join a 2026.10.6 server, and the server says so. The save version stays at **3** and the terrain
generation at **20**: your saves and worlds carry over unchanged, and the suit grows its two new module slots by
itself on the first start. The desktop game updates itself on start, and the browser version is always current.

### 🧑‍🚀 Your suit as a figure (#2288 #2289 #2293)

- The Inventory's **Suit** tab shows what you wear around a **figure**: head, chest, legs and feet on one side, back,
  tank and liner on the other, and the modules below. The **Backpack** tab is just your backpack and quick-bar now.
- **Click any slot**, empty or not: a list shows every piece that fits, what it does ("Armour +20 %", "Jump +60 %"
  …) and where it lies, in your **backpack** or, while you are aboard, in the ship's **cargo hold**. Pick one to put
  it on, or **Take off** the one you wear. Nothing fitting yet? The button jumps straight to the recipe.
- **Four module slots** instead of two, so the lamp, a radio, the climbing gloves and the oxygen extractor all fit at
  once.
- Under the figure, *Can be used actively* lists the worn gear you switch or fly yourself, with your real keys.
- A new pilot starts with the suit lamp already worn, and the suit teleporter stays a quick-bar tool.

### 🪂 New gear: titanium, spring boots, glider, suit battery (#2294 #2295 #2296 #2297)

- **Titanium helmet, chest plate and leg plates** (tier 2, blueprints after the iron pieces): more armour and more
  warmth. The full set reaches the armour cap of 75 %, and the plates shine blue-silver on your figure.
- **Spring boots** (blueprint after the boots): you jump about **60 % higher** and land softer, and the coils under
  your boots stretch on the jump and squash on landing.
- **Glider** (back slot, instead of the jetpack): while falling, **hold Jump** and the wings unfold. You glide forward
  slowly and steer where you look, with no suit energy at all. It needs air, so it stays folded on airless worlds and
  in space. Other players see your wings.
- **Suit battery** (module): **150 suit energy** instead of 100 for the jetpack, the cloak and the climate control.
- Every new piece has its own icon, look and sounds.

### 💡 Active gear at a glance (#2290 #2291 #2292)

- A small **gear strip** right of the quick-bar shows each worn piece you use yourself, the lamp, the jetpack, the
  glider and the stealth suit, with its state, its key and your suit energy. On a tablet, tap it to switch the lamp
  or the cloak. It takes none of the nine quick-bar slots, so the tool in your hand stays where it is.
- The **stealth suit** could be built and worn but never switched on. Now **B** turns the cloak on and off
  (rebindable; on a pad and a tablet it is in the Actions list). You shimmer faintly in third person.
- The **radar scanner** finally does what it says: while you wear it, the compass shows creatures within 48 m
  (hostile ones red, the rest green) and other players (cyan), with a soft blip when a hostile comes close.
- Pressing L or B without the lamp or the stealth suit tells you to put it on, instead of doing nothing.

### 🧤 Shock and energy gloves (#2278 #2279 #2287)

- **Shock gloves** push an enemy away by up to five blocks and daze it for a moment. **Energy gloves** hit hard with
  quick left-right jabs. Both are worn on **both hands**, in first person and on your figure.
- Other players now see and hear every melee swing and punch.
- While you climb a wall you see **both hands** climb hand over hand, climbing gloves included.

### 🎯 Target lock in space (#2277 #2283)

- **T** steps to the next target (hold to clear it), **R** locks the nearest enemy, the right mouse button the target
  ahead; on a pad LB and R3, on a tablet the TARGET button.
- A frame names the target, shows its distance and whether it is in range, and an arrow at the screen's edge points
  to it when it is out of view. Weapons, the tractor beam and the scanner use the lock, and short sounds confirm it.

### 🏔️ Summits above the atmosphere (#2276)

- Some mountains reach above a planet's atmosphere. Up there your suit now **sinks gently** instead of floating
  forever, a message names the controls, and on the way back down the suit brakes the fall until you land.

### ⚔️ Fairer fights (#2280 #2281 #2282 #2285)

- Bare fists are weaker (5 damage, a short pause between punches), your companions and pets can no longer be hit by
  accident, and enemies in space chase the pilot nearest to them.
- **Feed** (Q) can be put on another key.

### 🧪 The sample case keeps its overview (#2299 #2300 #2301 #2302)

- In the bio lab and on *Inventory → Samples*, every sample says what it holds, sorted by plants, animals and
  deposits. Filters by kind and by **effect family** help you find the right one.
- You can **throw samples away** when the case is full; the research book keeps what you learned.
- The bio lab and nine more dialogs open with a short fade.

### 🎮 Dialogs and the gamepad (#2303)

- Pad B closes an NPC conversation and a crate's filter, and Esc on a dialog no longer also opens the pause menu.

### 🌍 Texts

- Everything new is in all **14 languages**. Some gear descriptions in seven languages still said a piece works in
  your backpack; they now say it works while you wear it. The 2026.10.5 "What's new?" texts arrived in twelve more
  languages (#2275).

## [2026.10.5] — 2026-10-04

The tinkerer release. The **Crystal Net** grows up (#2251): blocks now **move** — secret doors, trapdoors, bridges
that lay themselves out, pistons and a **lift you ride** between floors. New devices show symbols and text, roll the
dice or answer a remote control, and the net now runs **aboard your own ship** as well. Machines you left running
catch up when you come back, stations and crystal vaults have circuits of their own, and only you and your alliance
may use your devices. And after the last playtest, the ship scanner shows its results where you can see them, and
the bio lab arrives much earlier, also as a **ship module**.

ℹ️ **Compatibility:** the network protocol goes to **version 10**, so game and server must both be on 2026.10.5. An
older game cannot join a 2026.10.5 server, and the server says so. Twenty new blocks raise the save version to
**3**: your saves carry over and are updated once on the first start (a backup is taken first), and after that an
older game refuses them instead of breaking them. The terrain generation stays at 20, so worlds look the way they
did. The desktop game updates itself on start, and the browser version is always current.

### 🚪 Blocks that move (#2264 #2265 #2266)

- **Phase block** — a wall block that turns into shimmering air while its wire is ON: a secret door. Phase blocks
  side by side open together, and you can dye them to match your wall.
- **Trapdoor** — a hatch in the floor. ON folds it open and you drop through (the fall never hurts), OFF closes it.
- **Bridge motor** — while ON it lays a bridge the way its arrow points, one plank at a time, 2 to 12 blocks long.
  OFF takes it back in.
- **Piston** — pushes up to four blocks one step. Set it to **sticky** and it pulls the first one back again. It
  never moves crates, devices, doors or someone else's base.
- **Lift** — a lift motor at the bottom of a 3×3 shaft and a **lift stop** on each floor. Press a stop and the
  platform comes to you; stand on it and it carries you up or down.
- Moving blocks **never hurt anyone and never close onto anyone**: they wait until the way is clear.

### 💡 New devices and more machines on the wire (#2261 #2262 #2263)

- **Display** — shows a symbol while ON and another while OFF, a short text of your own, or a **counter** of how
  often its wire switched on.
- **Dice block** — lets a pulse through only now and then (one in 2, 3, 4 or 6) and sparkles when it does. A
  button, a dice block and a lamp make a little lucky game.
- **Signal sender and receiver** — a receiver repeats its sender anywhere on the same world, with no wire in between.
  The **remote control** switches a paired receiver from wherever you stand.
- **Environment sensor** — switches ON when there is no air, it is too hot or too cold, a storm blows or the air is
  toxic, and inside your base when an enemy is in or your alliance is at home.
- More blocks listen to the net: the **force field** (a whole field wall switches together), the **energy fence**,
  the **campfire**, the **forge**, the **heal tank** and the **flower pot**. A bed and a seat report when someone
  lies or sits there.
- The **fabricator** also makes the recipes of a station block right beside it: next to a forge it smelts, next to
  a campfire it cooks. Every machine now takes from and fills crates on **any side**.

### 🧭 Building circuits is easier (#2267)

- A block with an arrow points the way you look while you place it, so look **steeply up or down** and it points up
  or down. Placed it wrong? Its menu has a **Turn** button.
- The network under your crosshair is outlined, so you see at a glance what belongs together, and devices can carry
  a **name**.
- Every player can use at most half of a world's networks and sensors, so nobody gets locked out.

### 🔐 Your devices, your alliance (#2252 #2253 #2254 #2256)

- Only the owner and the owner's **alliance** may use a device or change its settings. Anyone else sees a lock
  instead of the key.
- Doors remember who built them, so a stranger's wire can no longer lock your door, and "only me" sensors count your
  alliance too.
- Paired devices (matter senders, beam pads) keep their partner after a reload, and old pairs are moved over once.

### 🚀 The net in your own ship (#2268 #2255)

- Conduits, switches, buttons, sensors, logic, timers, lamps, phase blocks, trapdoors, displays and signal devices
  now work **in your own ship**, and the ship's own doors follow its wires. Lock a hatch, light a corridor.
- The new **ship sensor** switches ON when the hull is damaged or low, the shield is empty, or the ship has landed
  or docked.
- The circuits run while the ship is parked (landed, or with you aboard in space) and rest in flight. Everything
  else stays decoration aboard, and VEGA tells you so the first time.

### ⏳ Machines catch up while you were away (#2269)

- Drills, fabricators and other machines that were running when you left **catch up** for a while when you come
  back (one hour by default, a world rule), and VEGA tells you what they did.

### 🏛️ Circuits out in the world (#2260)

- Every station's arrival hall has a **light switch**, and so does the flat in a settlement.
- One in three fresh **crystal vaults** hides a small puzzle: two hidden switches, a secret door and a bonus niche
  behind it.
- Pre-built circuits belong to the world: everyone may use them, only an admin re-wires them. World builders get a
  **device tool** in the structure editor.

### 🏆 Discovering the net (#2257 #2258 #2259 #2270)

- First-time hints when you mine your first crystal and build your first circuits, loading tips, and a settler
  who gives you eight conduits to start with.
- A new radio mission chain, **Crystal workshop** (six steps), and **nine achievements**.
- The Codex can show **pictures** now: six circuit diagrams and four new Crystal Net articles.
- New block textures, icons, sounds and effects for everything new.

### 🔭 The ship scanner shows what it found (#2247)

- Every scan result now opens as a **card on the right**: planets and moons with their overview, every other object
  with what it is, its traits and its danger.
- **Hold to scan** is obvious now: an empty ring appears when the brackets lock on, the line under the target says
  what to hold, and if you let go too early it says *Keep holding until the ring is full*.
- The target stays locked while the ring fills, even if an asteroid drifts through the reticle.
- The old surface scan no longer sticks at the bottom left during flight.

### 🧪 The bio lab, sooner and aboard (#2248 #2249 #2250)

- **Bio Lab** is a starting blueprint now (no other one needed), and **Synthesis** and **Lab Tuning** follow right
  after it. So **improving tools and gear** (the lab's Change tab) arrives early in the game.
- New **Bio lab ship module**: with it fitted, use your ship's workshop and pick *Bio lab*, landed or out in space.
- The Change tab marks the coating as optional, lists the materials you carry that work on the chosen piece, and
  says when you have to take worn gear off first. VEGA explains the lab once, and a new Codex article,
  **Improving Items**, walks you through it.
- A blueprint's detail pane now lists under **Unlocks** what researching it opens: items, ship modules, the next
  blueprints and new functions.

### 🔧 Fixes

- The drill laser's beam no longer throws players who stand beside the device every half second.
- A pre-built switch that should start ON now starts ON.
- The airlock mission's text says clearly what to do, in every language.

### 🌍 Translations (#2271)

- Every new text is in all 14 languages: the new devices and moving blocks, the scanner card, the bio lab hints, the
  Codex articles and the mission chain.
- The "What's new?" notes for 2026.10.4 arrived in the twelve community languages (#2246).

Full details of every change are in the pull requests: #2246, #2272 and #2273.

## [2026.10.4] — 2026-10-04

The discovery release. Everything you harvest now carries something of its own, and the new **bio lab** finds out
what: it turns samples of plants, animals and ore into **preparations** with real effects, changes your tools and
gear, and grows and crosses animals and plants (#2212). Out in space, **every ship now has a scanner**: hold it on a
planet and you see what waits down there before you land. Life pods and anomalies finally look like something, and
rare **wormholes** link two star systems, with no jump generator needed. The "What's new?" window speaks all 14
languages now, too.

ℹ️ **Compatibility:** the network protocol goes to **version 9**, so game and server must both be on 2026.10.4. An
older game cannot join a 2026.10.4 server, and the server says so. The terrain generation stays at 20, so worlds
look the way they did. Saves carry over, and a save now remembers which version wrote it, so an older game refuses
a newer save instead of breaking it. The desktop game updates itself on start, and the browser version is always
current.

### 🧪 The bio lab (#2200 #2201 #2202 #2203 #2204 #2205 #2206 #2207 #2208 #2209 #2210 #2211)

- **Samples.** Harvest a plant, fell a tree, mine ore or defeat an animal and you get what you always got, **plus a
  sample** of that species. Samples go into their own **sample case** in the inventory, so they never clutter your
  backpack.
- **The sampler** takes a sample from a living animal without hurting it, even from a giant.
- **The bio lab** is a new block for your base or station. It has three pages:
  - **Analyse** shows what a species carries: one of **19 effects** (speed, jump, shield, night sight, heat ward,
    stealth and more), how strong it is, how rare and how long it lasts.
  - **Mix** turns samples into **preparations**: injectors, gels, bars and capsules. A second sample can make an
    effect stronger, weaker or turn it into another one. There are no recipes to look up. The same things always
    give the same result, and your handbook in the Codex remembers every mix you tried.
  - **Change** makes a drill, a weapon or a piece of suit gear better with a material and a coating. A big change
    has a small price, and you can always wash it off.
- **Where to look:** what a species carries follows from where it lives. What survives beside a lava lake protects
  from heat, and the strongest things live where it is hard to get, so travel pays.
- **Up to three effects at once**, shown under your vitals. A catch is always mild: never damage.
- **Cloning from samples:** the clone tank grows animals from your samples, also on other worlds, even on an airless
  moon. **Crossing** two species makes a brand-new, always friendly one, and two plant samples breed a plant with a
  **new form** that you grow from a seedling in your base.

### 🛰️ The ship scanner (#2243: #2237 #2238 #2240)

- **Every ship has a scanner** now, in the last slot of the flight hotbar next to the laser and the tractor beam.
  Point the nose at something and **hold fire**: brackets lock on, a ring fills, and the scan sweeps over the target.
- It reads planets, moons, asteroids, stations, wrecks, life pods, raiders and Guardian machines. Every first scan
  pays a little knowledge.
- The asteroid survey and the relay survey missions can be finished again, now that the scanner reads what they
  ask for.
- **Upgrade it in two steps:** the **Deep scanner** reaches twice as far and shows which ores a world holds. The new
  **Quantum scanner** finds rare ores and hidden data caches, and when you hold it at empty space it sweeps the whole
  system and pins everything on your radar. Each comes with a blueprint and a new workshop part: the sensor lens
  and the quantum sensor.

### 🪐 What waits down there (#2239)

- Scan a planet or moon from flight and a card opens: **air, temperature, gravity, weather, water, lava, plants,
  animals, machines, terrain** and how dangerous it is. Now you know whether to bring heat protection before you land.
- The same overview is in the Map tab and the Ship tab, for every ship, not only with the old planet scanner.

### 🌀 Wormholes (#2242)

- Some systems hold a **wormhole**: a glowing tear in space that links two star systems. Fly up to it, press **E**
  and you come out next to the other end. It works **both ways** and needs no jump generator.
- Where one leads stays a mystery until you fly through or scan it. Known pairs show on the galaxy chart.
- Wormholes are rare (about one pair in a normal galaxy) and never lead into the story's special places. How many a
  new world gets is a world option.

### 🛟 Life pods and anomalies (#2241)

- A **life pod** is a small orange capsule now, with a blinking beacon and someone waving behind the porthole. Fly
  close and your tractor pulls it aboard.
- An **anomaly** is a shimmering bubble with glitching blocks around it, and only the ship scanner can read it.
- Both show on the radar and on the system chart, instead of the old red cube.

### 🔧 Fixes (#2214 #2215 #2216 #2217 #2218 #2219 #2220 #2221 #2225 #2226 #2233 #2235 #2236)

- The clone tank's list follows your sample case by itself, a finished cross waits when the case is full, and
  clones from samples move on worlds without wildlife (#2214 #2215).
- The bio lab: washing a toxic sample is part of the experiment and shows up front, empty preparations are refused,
  and the lab cannot be used from inside the ship or from space (#2216). A giant needs no stasis for the sampler,
  only courage (#2217). Heat- and cold-sensitive effects read the air you are really in (#2218).
- A bio lab or another machine block built into a ship is allowed, as decoration, and VEGA says so once (#2219).
- Self-built ships keep their hull when a new update adds blocks (#2221).
- With two worlds loaded at once, each world now runs on its own animals, plants and terrain, and two boarded
  stations no longer share one timer (#2226 #2235).
- Leaving the inside of your own ship after you took out its engine or door no longer strands you on the planet:
  you stay aboard and the game says what is missing (#2233).
- A sentry post with a roof right above it no longer goes blind (#2236).

### 🖥️ For server hosts (#2220 #2222 #2223)

- `/settime` really sets the local time, `/setweather` takes every weather, and `/give` says what did not fit
  (#2220).
- The game and the server compare their block sets when you join, so a mismatched pair refuses each other instead
  of showing wrong blocks (#2222).
- Every host now keeps **rotating backups**: one after every 60 minutes of play, the newest five kept, plus one
  before any block update of a save (#2223).

### 🌍 Translations (#2227 #2224)

- The **"What's new?"** window shows the release notes in your language, in all 14 game languages, for every
  release so far (#2227).
- The French texts now use one name for each thing (the flowerling, the helmet visor, the sandworm).
- Every new text is in all 14 languages: the bio lab, the scanner, the overview card and the wormholes, plus new
  Codex articles about the scanner and wormholes.

Full details of every change are in the pull requests: #2213, #2228, #2229, #2230, #2231, #2232, #2234 and #2244.

## [2026.10.3] — 2026-10-03

The climbing release. Until now, a cliff was the end of the road unless you had a ladder, a jetpack or a stack of
blocks with you. Now **you can climb any solid wall** on planets, moons and asteroids (#2195): jump at it, keep
pushing, and climb up, down and sideways. Your grip tires, and you feel it rather than read it off a bar. Climbing
gloves and claws take you further. Tree crowns no longer stop you either: you **walk through leaves, needles and
fronds** the way you walk through grass, while the trunks stay solid. And in the browser, the first start after an
update is calm again: no more ghost images, and a new world waits for the game data instead of failing.

ℹ️ **Compatibility:** the network protocol stays at version 8 and the terrain generation stays at 20, so saves and
worlds carry over as they are. You can climb on every world, old and new. An older game version can still join a
2026.10.3 world, but it can neither climb nor walk through tree crowns, so update anyway. The desktop game updates
itself on start, and the browser version is always current.

### 🧗 Climbing walls (#2188 #2189 #2190 #2191 #2193)

- On planets, moons and asteroids you can climb **any solid wall**: a cliff, a canyon wall, a tree trunk or the side
  of a house. Ladders work exactly as before.
- **Grab:** jump at the wall and keep pushing towards it. Walking along a wall never sticks you to it, and a
  one-block step is still simply jumped onto. A grab also catches a fall, so you take no fall damage.
- **On the wall:** push towards it or hold Jump to climb up, pull away from it to climb down, and move sideways along
  it. **Crouch lets go** (Ctrl/C, pad (B), touch DOWN). You stop at the side edge of a wall and under an overhang.
- **At the top** you pull yourself over the edge on your own. That also gets you over a **two-block wall**: run, jump
  and keep pushing.
- **Your grip tires**, and there is no bar for it: first you climb slower, then your view trembles and you breathe
  hard, and when it is gone you **slide down slowly**, never fast enough to hurt. Standing on the ground or on a
  ladder refills it in a moment.
- On a normal planet you get about 20 blocks up, on an asteroid about twice as far, and on a heavy world less.
- Rock, earth, wood and building blocks hold you. **Glass** is too smooth, **ice** needs claws, and **sand, snow and
  ash** tire your grip twice as fast.
- Mining, building and tools keep working while you hang on the wall, so a vein of ore in a cliff is in reach now.
- With a jetpack, holding Jump keeps you flying. Let go of Jump while you push at a cliff and you grab it instead of
  falling.
- There is no climbing in space, in zero-g, in water, in your ship or on a station.
- Other players see you climb hand over hand, facing the wall. Ladder climbers now climb for everyone else too,
  instead of showing a jump pose. Grabbing, straining and sliding have their own sounds.
- The first time you stand in front of a tall wall, VEGA tells you how it works, and the Codex has a new article on
  climbing.

### 🧤 Climbing gloves and claws (#2192)

- The **climbing gloves** (Suit research, crafted at the workshop) make your hands tire much more slowly.
- The **climbing claws** are made from the gloves. Your grip lasts more than twice as long, and ice, sand and snow
  hold you like rock.
- Wear them in a **module** slot. Other players see them on your hands.

### 🌳 Walk through tree crowns (#2184)

- You now walk, jump and fall **through tree crowns**: leaves, pine needles, palm fronds, the giant trees' leaves and
  the Fifi plant's leaves, just like through grass and ferns.
- **Trunks stay solid**, and so do the giant trees' branches. You can still climb a trunk.
- Crowns still look the same, and you can still hide in one.
- Birds and other flyers now weave through every kind of crown. Before, they bounced off pines and palms.
- Mining and placing leaves work as before.
- One side effect: the giant cactus of the very first worlds is built from leaves, so you can walk through it too.

### 🌐 A calm browser start after an update (#2185 #2186 #2187)

- After an update, the browser downloads the game data again. During that time the menu could leave **ghost
  images**: a closed "What's new?" window, the loading screen and dialogs drawn on top of each other on a black
  background. That is gone.
- Starting a **new world** before the data was in ended, after a long wait, in "The world could not be started in
  this browser". The game now waits behind the loading screen, which reads "Loading game data…" with a count and a
  bar that follows the download.
- The game data now travels **compressed**, so the download after an update is much smaller and faster.

### 📖 Codex (#2182)

- The Codex holds in-game information only now. The lines naming whose idea a planet, a plant or the monorail was
  are gone from the descriptions. Every name is still in the credits.
- The Rainbow Planet's description said its islands float in the sky. They float on the sea, and the Codex says so
  now.

### 🌍 Translations

- Every new text is in all 14 languages: climbing, the gloves and claws, VEGA's climbing hint and the loading line
  (#2194 #2186).

Full details of every change are in the pull requests: #2183, #2196, #2197 and #2198.

## [2026.10.2] — 2026-10-02

The forecast release. Until now, the planets you saw from your ship were painted guesses: most of them had no clouds at
all, and what you saw had little to do with the world below. Now **the planets in the flight view are the worlds you
land on**, with their real ground and their **live weather** (#2179). A storm is a dark cloud mass you can spot from
orbit, lightning flickers in it, and when you land there, you land in that storm. The landing map tells you the
weather at every pad, so you can pick a sunny one. On some new worlds you can also stumble on the **ruin of an old
monorail station**, with a wagon to sit in and salvage for a line of your own. And the engine plumes finally come out
of the engines, not out of the rear door.

ℹ️ **Compatibility:** the network protocol stays at version 8, so saves carry over as they are. The terrain generation
rises to **20**: worlds created from now on can have an abandoned station, while existing worlds keep their terrain and
never grow one. Your ships pick up their real engine nozzles on their own when they load, and they need no repair for
it. An older game version can still join a 2026.10.2 world, but it shows no weather from space or on the maps, so
update anyway. The desktop game updates itself on start, and the browser version is always current.

### 🌦️ Weather you can see from space (#2173 #2174 #2175 #2177)

- Every planet and moon of your star system keeps its **weather running** while you fly. It no longer starts fresh
  when you arrive, so the weather you see from orbit is the weather you land in.
- A **storm** is a dark cloud mass over the region where it rages, and lightning flickers in it on the planet you are
  close to. A **front** is a band of cloud.
- A **blizzard** is white, **acid rain** sickly green and **ash** dark. Sandstorms and spore clouds take the colours of
  the ground and the plants below.
- An **ion storm** makes the rim of the atmosphere shimmer, **meteor showers** draw streaks, and fog and heatwaves
  change the haze around the planet.
- The lit side of a planet is its **real day side**, so a pad on the dark side means you land at night.
- Lightning from orbit follows **Settings → Comfort → Reduce flashes**.

### 🗺️ Weather on every map (#2176 #2178)

- The **landing map** (L in flight) shows the planet's live weather, with drifting fronts marked "◀ front ▶". Every pad
  says the weather waiting there, for example "⚡ Storm" or "☀ Clear". **☁ Weather: on/off** switches the layer, and the
  game remembers your choice.
- The **system chart** (M in flight) and the system view of the travel screen show a small weather glyph on every
  planet of the system you are in (☁ ☂ ⚡ ❄ …).
- The **planet map** (M on foot) has a weather layer (☁ button, remembered) with the fronts crossing your area, plus
  the weather where you stand.

### 🪐 Planets that look like the worlds below (#2170 #2171 #2172)

- From orbit, a planet shows its **real ground**: each region's own soil, snow and ice on cold peaks and frozen seas,
  the world's own water colour and its own plant colours. Airless moons show their craters.
- **33 of the 51 planet kinds** had no clouds from space at all, and an airless crystal world had a cloud cover. Every
  world's clouds now come from the world itself.
- Your home planet's plants had a different colour from orbit than on the ground. They match now, and the haze around
  every planet takes the colour of its own sky.
- The day and night band on the landing map showed the wrong time of day for a planet another player was already on.
  It shows that planet's real time now.
- With players on several worlds at once, the planets circled their star too fast. They keep one steady pace now.
- The planet maps are painted in the background, so flying up to a planet no longer makes the game stutter. A planet
  shows its plain colour for a moment until its map is ready.

### 🚉 Abandoned monorail stations (#2166)

Justus' first idea for the trains was "Verlassene Bahnhöfe!" ("abandoned stations!"). It became the working intercity
line back then. Now the abandoned version is here too:

- On some new worlds, the **ruin of an old monorail station** stands out in the open country. The roof has partly
  caved in, the skylight is broken, the lamps are dark, and plants push through the cracked platforms.
- On the track bed sits an **old wagon** with broken windows and a bush growing on its roof. Its benches are still
  inside, and you can sit on them.
- Beyond the hall, the dead line runs on with one standing pylon stump and one toppled across the old embankment.
- Look for the **salvage** in the wagon and on a platform: old line parts, and sometimes salvaged **rail pylons** or a
  **rail stop**, enough to start a line of your own.
- **Station notices** tell a little of the station's story: a timetable, a lost-and-found tag and the driver's last log.
- VEGA mentions an abandoned station when you are near one. It is not on the map, so you have to find it yourself.
- Like every ruin, it is not protected: mine whatever you like. There is at most one per world, and never on gas,
  airless or void worlds.

### 🚀 Engine plumes on the engines (#2162)

- The engine plumes from the last update came out of the middle of the stern, which on most ships is the **rear
  door**. Now every engine has its own plume, and bigger engines have bigger ones.
- The starter ship's rear nozzles are real **engine nozzles** now, with a dark housing and a glowing ring, and so are
  the engines of every other ship layout. Ships you already have get them on their own.
- Other players' ships show their plumes at their engines too, in flight and when they land or take off.

### 🗞️ "What's new?" in front of the menu (#2163 #2164 #2165)

- In the browser, the **"What's new?"** window that opens after an update could end up **behind** the main menu: the
  logo covered its title, the buttons covered the text, and clicks went to the menu. It now always opens in front, and
  so does the update notice.
- With a **gamepad**, the selection stays inside the open window and no longer wanders off to menu buttons hidden
  behind it.

### 🌍 Translations

- Every new text is in all 14 languages: the weather layers and the abandoned station with its notices (#2166 #2176).

### 🙏 Thanks

To **Justus**, whose "abandoned stations!" finally got their ruins (#2166).

Full details of every change are in the pull requests: #2167, #2168, #2169 and #2180.

## [2026.10.1] — 2026-10-02

The sparks release. Until now, almost every shot, scan and drill hit looked the same: a little cube that blinked and
was gone. Now **every weapon, scanner, drill and gadget has an effect of its own**, on foot and in flight (#2159).
Plasma bolts light up the cave walls, the terrain scan rolls over the rock like a wave and makes the ores glow through
it, mined blocks crack and burst into chips of their own colours, your ship trails engine plumes and jumps through a
tunnel of light, and you see the other players' shots and drilling too. Defeat stays friendly: creatures break apart
into sparkles, robots fall to parts and bandits beam away. And a school-club report about a door that "won't open"
fixed the **doors**: nothing builds into a doorway any more, and the game tells you how a door opens.

ℹ️ **Compatibility:** the network protocol stays at version 8 and the terrain generation at 19, so saves and worlds
carry over as they are. An older game version can still join a 2026.10.1 world, but it shows neither the other
players' effects nor the new door hints, so update anyway. The desktop game updates itself on start, and the browser
version is always current.

### 🔭 Scanners you can see (#2153)

- The **terrain scanner** sends a wave rolling over the rock, and the ores it finds glow through the ground as ghostly
  cubes when the wave reaches them.
- The **hand scanner** shows a fan of light, a hologram box with a sweeping scan line and little data sparks.
- The **weather scanner** fires a probe beam into the sky, the **translator** sends out sound-wave rings, and the
  **binoculars** show a range readout.
- The ship's **planet scanner** sweeps over the planet, and the resources it finds light up on the globe.
- **Beam pads** show a column of light when someone teleports.

### 🔫 Weapons and hits (#2154)

- Every weapon has its own shot: a slug, a rail shot with rings, a layered laser beam, a plasma ball that lights up the
  walls around it, and glowing ribbons for a melee swing.
- Shots leave the gun barrel now, not the middle of the screen.
- A target flashes white when it is hit, and a marker around the crosshair shows where damage came from.
- Muzzle flashes, plasma bolts and explosions light up the ground and the walls nearby.
- Defeat stays kid-friendly: creatures break apart into sparkles, robots fall to parts, bandits beam away.

### ⛏️ Mining and building (#2155)

- A block you mine shows cracks, and the mining beam glows hot on it.
- Chips fly off the face you hit, in the block's own colours, and every drill looks a little different.
- A broken block bursts apart and leaves a small gem to pick up; a placed block lands with a pop.
- Mining on a spacewalk has the same effects.

### 🚀 Space combat and flight (#2156 #2157)

- The four ship weapons look different from each other, and enemy fire shows up as bolts.
- Your **shield** is a hexagon bubble that ripples where it is hit, is tinted by its strength and shatters when it
  breaks.
- A damaged hull throws sparks and smokes below half strength; enemy ships explode and asteroids break apart.
- Every engine nozzle has its own **plume**, with a trail and a glow, and other ships have plumes too.
- **Space dust** streaks past to show your speed, and the **hyperjump** is a tunnel of light.
- Traders warp in and out as streaks of light, the tractor beam is a visible cone, and your hull is lit by the star of
  the system you are in.
- Coming in to land glows with re-entry heat, a launch leaves cloud wisps behind, and ships landing on the surface
  show engine fire and a ring of dust.

### 👥 Playing together (#2158)

- Other players see your shots, swings, drilling, scans and gadgets now, and you see theirs.
- Gadgets (medkit, stasis, blaster, terrain scanner) show their effect only once the game has accepted the use, so
  nothing flashes for an action that did not happen.

### ⚙️ Comfort settings (#2152)

- **Settings → Controls → Screen shake** (0–100 %) sets how hard hits, weapon kicks and explosions rattle the view.
  **Camera motion** off still stops all of it.
- **Settings → Comfort → Reduce flashes** turns big full-screen flashes into a soft glow, for light-sensitive eyes.
- **Settings → Comfort → Reduced effects** draws fewer particles and calmer screen effects. Lower graphics settings
  use fewer particles on their own.

### 🛠️ Fixed along the way (#2151)

- The ore markers of the terrain scanner were hidden behind the terrain. You see them through the rock now.
- The lights of beam pads, emergency lamps, landing engines, data cubes and glowing creatures did not shine at all.
  They do now.
- Motion blur works again, and several effects no longer pile up memory during a long session.
- The breaking sound matches the block's material, every kind of object you destroy in space has its own sound, and
  melee hits, drill impacts and the weapon charge are finally heard.

### 🚪 Doors that open (#2145 #2146 #2147 #2148)

Daimien from the school club built a house on a flower world, hung a door in it and reported: "The door won't open."
Nothing was broken in the browser. There were three ways a door you built could end up shut, and the game never said
how doors open. Doors still open with **E**:

- **Nothing builds into a doorway** any more. A right-click at a door used to drop the block in your hand into the
  opening behind it, or put a second door in the same spot that stayed shut while E opened the first one. The game
  refuses that now, and nothing is used up.
- **A flower is no door frame.** A flower in front of the gap used to turn the door sideways across the opening, so E
  seemed to close it. Only solid blocks count as walls beside a door now.
- **The game tells you how doors open.** A right-click at a closed door shows "Doors open with E" (or, for sliding
  and energy doors, that they open by themselves when you walk up). E works the door you are looking at first, and
  the door's label names the key and says whether it opens or closes.
- **The ship's hatch stays free.** Nothing can be built into your ship's doorways, the hatch included, whether the
  ship has landed or is in space. Before, a block could wall the hatch up while its door still "opened".

### 🌍 Translations

- Every new text is in all 14 languages (#2147 #2152).

### 🙏 Thanks

To **Daimien** from the school club for the door report (#2149): one sentence, four fixes.

Full details of every change are in the pull requests: #2150 and #2160.

## [2026.9.20] — 2026-09-30

The prospector release. Which ores does this planet hold, how common are they, and how deep do you have to dig? A new
**planet scanner** for your ship answers that before you land. The **cargo hold** fills with one key, the ship's
market stops offering food it cannot make, the scanners say what they really do, and the form editor's preview works
in the downloaded game again. And a gas giant has no rock floor any more: under its gas sea lies **dense, churning
gas** all the way down. Bloody Mary's first reports drove most of it.

ℹ️ **Compatibility:** the network protocol stays at version 8 and the terrain generation at 19, so saves carry over as
they are. The dense gas fills the depths of every gas giant, including those made with 2026.9.18 and 2026.9.19. Only
untouched natural cells under the gas sea change; anything you built is kept. The planet scanner needs a 2026.9.20
game and server, so an older game version should update before it joins a 2026.9.20 world. The desktop game updates
itself on start, and the browser version is always current.

### 🛰️ The planet scanner (#2140)

- A new ship module, the **Planet Scanner**. Research its blueprint at the cockpit (20 knowledge, no titanium needed)
  and build it in the Ship tab.
- Aboard, open the **Map**, pick a planet or moon of your star system and press **Planet scan**. The fitted module's
  detail pane scans the world your ship is at, too.
- The report shows the world's **ore richness** (lean, average or rich) and every **ore vein**: how common it is
  there, from which depth, and whether it needs a tier-2 drill.
- It also lists the extras: **oil pockets**, **data caches**, **rare ore lying on the surface**, **metals in deep
  craters**, and on a gas giant, that its ore sits only on the floating islands.
- The numbers come from the same rolls the terrain is generated with, so what it promises is really down there.

### 🔭 Scanners that say what they do (#2139)

- The **hand scanner** no longer claims to find resources. It shows what a block yields and which tool it needs, and
  names plants and creatures. VEGA's first scan lesson now points to the right quick-bar slot (2, not 3).
- If you dig a lot without an ore finder, VEGA points you once to the **terrain scanner's** blueprint and to the
  planet scanner.
- The terrain scanner's pulse **names its finds**, most common first: "12 deposits — iron ore ×8 · copper ore ×3 · …".

### 📦 The cargo hold in one key (#2138)

- Press **H** anywhere aboard (with no storage crate in reach) to move your loose materials and blocks into the hold.
  The stack in your hand stays, and so does spare suit gear.
- **E** at the cargo station opens the Cargo Hold page, with **Stow all** next to **Take all out**. The Inventory tab
  opens on your backpack grid.
- A line tells you what happened: how many stacks went in, that the hold is full, or that there was nothing to stow.
  Auto-stow on boarding stays quiet when there is nothing to do.

### 🛒 The ship's market (#2137)

- The ship's Crafting → Market page used to list every vendor's trades. The grocer's "3 silicate → 3 mushroom
  skewers" looked like a recipe you could make aboard, and then failed. The page now lists only what your ship's
  console trades (iron ↔ titanium); a vendor's goods are traded at that vendor. Trades read **Can trade** and
  **Trade** instead of *Craftable* and *Craft*.
- The vendor screen's trade buttons and the "Trade or talk?" prompt no longer share one label.

### 🎨 The form editor's preview (#2136)

- Painting a custom form with the shape tool broke the 3-D preview in every downloaded build since custom forms
  arrived: the preview stayed empty and the counters froze. It works again, and a new test catches a shader the
  build would drop before it ships.

### 🪐 The gas giant's depths (#2134)

- Sinking into a gas giant's sea no longer ends on bare rock. Under 8 blocks of gas lies **dense gas** all the way to
  the floor: dark, churning and nearly opaque.
- Dense gas burns faster than the gas above it (45 instead of 30 per second), and you sink through it.
- Your view fills with an amber haze in the gas and a dark churn in the dense gas, instead of water's blue.

### 🌍 Translations

- Every new text is in all 14 languages (#2143).

### 🙏 Thanks

To **Bloody Mary** for a first batch of reports (#2141): the wish for a resource scan, the cargo shortcut, the food
"recipes" in the ship, and the crash report that exposed the form editor. And to the playtest that found the rock
under the gas.

Full details of every change are in the pull requests: #2135, #2142 and #2143.

## [2026.9.19] — 2026-09-29

The intercity release. On new worlds, two towns are often joined by an **intercity monorail** now: a station at the
edge of each town and a **public train** that shuttles between them on its own — step in and ride, no ticket needed.
Your **ship grows**: build onto it on a spacewalk or keep building outward from inside, up to 15 × 15 × 15 blocks, hang
**real doors** in it and seal the new rooms to fill them with air. Machines and counters get **a front, sides and a
top of their own** and turn to face you when you place them, villagers grow **beards**, and a chair holds **one
sitter**. Justus' eight reports drove most of it — plus the fixes from the first rides on the hover train and the first
visits to the gas giant.

ℹ️ **Compatibility:** the network protocol stays at version 8, and saves migrate on their own. The intercity lines
belong to **new worlds** (terrain generation 19); the worlds you already have keep their terrain and their towns
exactly as they are. Everything else — the ship fixes, doors and extensions, seats, faces, block fronts, the VEGA tab
and the train and gas-giant fixes — works in old worlds too. Gas giants made with 2026.9.18 lose the water on their
islands as well; everything you built there stays. An older game version should update before it joins a 2026.9.19
world. The desktop game updates itself on start, and the browser version is always current.

### 🚉 The intercity monorail (#2125)

- On a **new world** with at least two towns or cities, six worlds in ten join the two closest ones with a monorail
  line: a **station** at the edge of each town — platform, benches, lamps and a skylit roof — and pylons along the
  way, the route cut cleanly through hills and forests.
- A **public train** (a cab and a seat wagon) runs back and forth on its own and waits about **30 seconds** at each
  station. Walk up and press **E** (or simply step in), press E beside a seat to sit down, and **F** gets you off.
  It belongs to everyone: no tickets, no ID cards, no vending machines — and nobody can steer it, stop it, pack it up
  or couple wagons onto it.
- Both stations show on the **world map** ("… Station"); the stations and the line's pylons can't be mined.

### 🚀 The ship in space (#2117 #2118 #2119 #2120 #2121)

- **"THE NOTHING! (again)"** — taking the helm again from inside your ship (or walking out through the airlock) and
  then landing on the same world could leave you standing in an empty void. The game now always knows which world
  lies under the flight, so a landing comes down on real ground.
- **"WHERE?"** — the flight picks up **where your ship floated**, pointing the same way, whether you come back from
  the cabin, the helm, the hatch or a spacewalk.
- **Doors on ships:** a door you build into your ship is a real door — you see it while placing, it opens and closes,
  it shows on the ship in flight, and mining it gives it back.
- **Growing your ship:** build onto the hull on a spacewalk, or keep building outward from inside, up to
  **15 × 15 × 15 blocks** in all. A new room counts as ship and has **air only when it is sealed** — airtight walls
  (glass counts) and a door in every opening; step into an open one and your helmet goes on, and a hint tells you
  why. Walking through the hatch into a sealed extension keeps you aboard; a spacewalk starts only when you leave the
  ship's blocks.
- **Repair** leaves your changes alone: cells you cut out on purpose and doorways you hung a door in are your ship's
  new shape, not damage.

### 🪑 One seat, one sitter (#2122)

- A seat somebody already sits on — another player or a villager — can't be taken any more ("Someone is already
  sitting there."), and villagers no longer sit down into you: they wait beside the chair and sit once you get up.
- Residents, professionals and station crew each get a **free chair** of their own instead of sharing one; when the
  tavern runs out of chairs, the others use a chair at home or spend the evening standing.

### 🧔 Faces and block fronts (#2123 #2124)

- Villagers lose the teal breathing strip that looked like a moustache. Instead everyone has a **face of their own**
  — clean-shaven, a moustache, a goatee, a beard or a full beard in their hair colour — and androids get a small
  **speaker grille**.
- **62 machines, counters, screens and Crystal-Net devices** get their own **front, sides and top** — a forge shows
  its fire on the front and bricks on the sides, a crate its lid on top, a workbench its tools on top and drawers on
  the sides — with 33 new textures for it.
- Blocks with a front **turn it toward you** when you place them. While you hold one, the preview shows an **arrow**
  on the front; **R** (Shift+R backwards) turns it before you place it. A watcher and a Device Eye still look the way
  you are looking.

### 💬 VEGA folds away (#2126)

- A VEGA message you leave alone for about **45 seconds** folds into a small **tab** beside the objective that shows
  how many messages are waiting, instead of covering the screen. **N** (pad **View**, touch **NEXT ▶**) or a click or
  tap on the tab opens it again — nothing is lost — and the Continue button can be clicked and tapped.

### 🚝 Hover train fixes (#2129)

- Riders **stay in the moving train**: in 2026.9.18 the first rides slid out at the back of the wagon, which on a
  raised line meant a long fall.
- **Stepping in boards:** walk through a door or jump into a wagon, even a moving one, and you ride along — no E
  needed. Walking through the open end into the next wagon keeps you aboard, and stepping off sets you down right
  where you stepped off.
- The line is a glowing **blue energy band** now, with pulses of light travelling along it, and a stop is an **amber
  glow** on the band instead of a plain block.

### 🪐 The gas giant's look (#2128)

- The gas sea is a **drifting haze** in amber and violet, streaked along the wind and deeper the further you look —
  instead of one gas tile repeated in a block grid with water's foam and shine.
- The floating islands are **bare rock**: no more ponds and waterfalls pouring from their rims on a −120 °C world
  that has no water.

### 🙏 Thanks

To **Justus** for eight reports in one go (#2127) — the two ship bugs, the doors, the extensions, the seats, the
beards, the block faces and the intercity idea — and to everyone who rode the first trains and flew out to the first
gas giants.

Full details of every change are in the pull requests: #2130, #2131 and #2132.

## [2026.9.18] — 2026-09-28

The ideas release. Five worlds' worth of ideas from the school club and from Justus, all in one version: **oil** under
the living worlds and a **fluid pump** to draw it, a **drill laser** that cuts a shaft straight down and fills a crate
with what it finds, a **monorail hover train** you build from pylons — a glowing energy line spawns between them — and
ride while **walking inside the moving wagons**, a real **inventory with equipment slots**, **gas giants** with floating
islands and sky cities, a **leviathan** under the deep seas and a **sky giant** drifting over the gas, worms that
finally **slither**, plus three whole planets: **Toxica-Maxima**, **Arena Nigra** and the **Fifi plant** groves, the
**bipeds** of Mini-Michi-Paul, and a round of Crystal Net fixes. New worlds land on **terrain generation 18**; every
existing world keeps its terrain, its animals and its chunks exactly as they were.

ℹ️ **Compatibility:** the network protocol moves to **version 8** — an older game version cannot join a 2026.9.18
world and must update first (the desktop game updates itself on start, the browser is always current). Saves migrate
on their own: your gear moves into the new equipment slots the first time you load, the backpack grows to 36 slots,
and nothing is lost.

### 🛢️ Oil, the fluid pump and the oil products (#2106 #2107)

- **Oil** lies underground on **living worlds** — in sealed, tar-rimmed pockets 40–120 blocks down, beside the caves
  and never in them, so no cave floods. It is a still liquid you sink into (and cannot breathe in), it burns, and a
  deposit is **finite**: what you pump out is gone.
- The **fluid pump** (a gadget, blueprint after the titanium drill) draws a cell of oil, water or lava into your pack;
  water and lava refill, oil does not. Oil can be placed again like any liquid.
- At the **refinery**, oil becomes **polymer** (three per cell) and, with carbon, **lubricant** (two per cell). The
  big drills, the mining beam, the diamond drill, the speeder, the clone tank and the fabricator now need lubricant;
  the beam block, the sentry post and the matter link need polymer. The starter tier stays oil-free. Oil is **not** a
  fuel.

### 🔦 The drill laser (#2108)

- A Crystal-Net machine: place it, give it a signal, and it lasers a **1×1 shaft straight down** — one block per half
  second, up to 128 deep — dropping ore and oil into the crate beside it. In "only ore" mode it vaporises the rock.
- It stops in front of water, lava, bedrock, a full crate and anything protected; the beam and the zap show and sound
  where it cuts. Two per builder.

### 🚝 The monorail hover train (#2113)

- **Pylons** you place spawn a glowing **energy line** between them: each pylon links itself to the last one you placed
  within 32 blocks if the line does not bend more than about 30°, stacked pylons lift the line, and a line that would
  run through solid blocks is refused ("Obstacle"). The **rail linker** couples two pylons by hand — a loop, a join,
  or (on two linked pylons) an uncouple. A pylon carries at most two links: no forks yet.
- The **monorail cab** appears on a line where you use it; **seat**, **sleeper** and **bar wagons** couple behind it
  (six at most). Press **E** beside a wagon to board and **walk around while it moves** — the wagon is your ground,
  wagon to wagon through the open ends — or sit down on a seat. E in the cab opens the panel: speed 1–3, halt / go,
  **autopilot**; F leaves. Allies may ride. An open line turns the train round at both ends, a loop keeps going.
- **Rail stops** beside the line halt an autopilot train for a few seconds; a Crystal-Net signal on the stop sends it
  off at once. Other riders are drawn inside the wagons exactly where they stand, on curves and across the world seam.
- The **rail dealer** (a new profession: post block, settlement building, dialogue) sells pylons, the linker, stops, the
  cab and the wagons; the *Monorail* blueprint crafts them (the wagons need polymer and lubricant).

### 🎒 Equipment slots and the grid inventory (#2110)

- The suit has **nine equipment slots** now — head, chest, legs, **feet**, back, tank, liner and two modules — and gear
  works **only while worn**. Old saves move their best pieces into the slots on the first load; worn gear survives a
  death.
- The backpack grows from 20 to **36 slots, laid out 9 wide** over the quick-bar; click a stack to pick it up, click a
  slot to put it down or swap. New: **boots** (fall protection, a little armour and insulation).

### 🪐 The gas giant and the sky giant (#2112)

- A world class with **no ground at all**: below is a bottomless sea of cold, toxic **gas** — fall in and you sink and
  die within seconds — and above it float **islands of rock** in up to three tiers, with **sky cities** on the lowest
  ones that hold a **pocket of breathable air**. Ships land on **metal decks** over the gas; everything outside the
  cities is −120 °C and toxic under a storm that never ends. Every animal there flies.
- New galaxies put a gas giant on the **lone giant** of a system and sometimes on the outermost orbit of others, most
  of them ringed; its banded cloud tops show from space.
- The **sky giant**, a sailer 40–80 blocks long with a row of sails, drifts slowly between the islands and calls now and
  then. It never lands and never strikes — a spectacle.

### 🌊 The leviathan (#2111)

- The largest form of water life lives under the **deep sea** of warm, living water worlds (oceans, coral seas,
  archipelagos, river lowlands). It hears **swimmers, boats and fish** through the water — a pier, a raft and the shore
  are silent — a wake rolls toward you, VEGA warns, and then it breaches or rears and strikes: a boat under its head
  takes heavy hull damage, whoever is on it is hurt, the fish in reach are swallowed. You can only hit it above the
  water. Achievement *Sea Tamer*.

### 🐛 Worms that slither (#2109)

- Marcel's finding on a sand sea: the small "worms" all walked. On new worlds a land species can roll the new **worm**
  body plan — legless, a chain of links running a wave, knee- to hip-high — and the legged slitherer is gone.

### 📦 Ground drops (#2105)

- Dropped blocks lie on the ground in their real texture again (no more half-purple cubes), and other items show
  their icon.

### ☠️ Toxica-Maxima — Justus' poisoned landmark planet (#2062 #2063 #2064 #2065 #2066 #2067 #2068 #2069 #2070 #2071)

- **One per galaxy at most:** a permanent acid storm under a fixed sky, **tainted** soil, stone and ores with green
  veins, dead snags of tainted wood, animals with glowing eyes that carry **contaminated meat**, and six to ten
  **factories** whose halls breathe (factory life support works on every world now).
- The **Decontaminator** (block, ship module, blueprint) washes tainted ore and meat clean with carbon; the factories
  do it without.
- Weather gains a **toxic storm** for every toxic world, acid damage keys on the rain's form, `/setweather` works again,
  and every new species since generation 15 rolls its own eye colour.

### 🏜️ Arena Nigra — Theo's black-sand planet and the hunting worms (#2073 #2074 #2075 #2076 #2077 #2078 #2079)

- **One per galaxy at most:** a sea of **black sand** over basalt, lava in the gorges, spires and badlands under a red
  sky and black clouds, ash storms, no flora — and the **Ignivermis**, three red-and-black sandworms with the sharpest
  hearing of any worm.
- **Worms hunt** on new sand-sea worlds: the animals walking the sand shake it like you do, a breach or a strike
  **swallows** every animal in reach and leaves a little meat. Companions and pets are never eaten.
- A Crystal-Net **chime**, **horn** or **alarm siren** on sea sand shakes it too — wire a lure to a switch or a clock.

### 🌸 The Fifi plant — Sophie's glowing groves (#2085 #2086 #2087 #2088 #2089 #2090)

- A plant as tall as a tree — green trunk, yellow leaves, **pink blossoms that glow and light up their surroundings** —
  in groves of three to six on every green world. Its **berries always grow back** two minutes after picking, and a
  placed blossom is a lamp.

### 🍌 Mini-Michi-Paul and the bipeds (#2080 #2081 #2082 #2083 #2084)

- A new **biped** body plan: upright two-leggers with arms and a big head, always peaceful, in groups. Every begging
  species now **loves one food**; two favourite meals from one player **tame** the animal that eats the second, and
  hurting one scatters its whole herd.
- **Mini-Michi-Paul** (Paul and Ben's idea): knee-high, yellow, in swarms on jungle and island worlds, tamed with two
  **bananas**, with its own gibberish calls ("meins, meins!").

### 💎 Crystal Net: the review fixes (#2091 #2092 #2093 #2094 #2095 #2096 #2097 #2098 #2099)

- **Devices only listen** now — a wired beacon no longer alarms itself, a hydro tray no longer harvests itself, paired
  beam blocks no longer throw you back, and two machines on one line no longer trigger each other. The new **Device
  Eye** reads a device's status (or whether a door is open) and drives the network behind it.
- Gates send the way you looked when placing them; **arrows** and amber **status lights** show it; an ON conduit shows
  a **travelling glow** away from its sources; the timer's delay is a real **delay line** that passes pulses.
- Clone tanks list the species you have scanned on **this** world, lamps come back right after a reload, a red / green
  lamp marks a locked or held door, and a handful of texts are fixed.

### 🙏 Thanks

To **Justus** for the idea reports that drove this release (oil, the laser, the gas planets, the inventory, the train —
and the drop bug), to **Theo**, **Sophie**, **Paul** and **Ben** from the school club for their planets and creatures,
and to everyone playtesting.

Full details of every change are in the pull requests: #2072, #2100, #2101, #2102, #2103 and #2115.

## [2026.9.17] — 2026-09-27

The crystal-net release. **Crystal becomes a signal line**: lay **crystal conduits** from a switch to a lamp and the
whole line glows while the signal is ON — one bit, ON or OFF, nothing hidden. **Doors lock and hold open on a signal,
lamps switch**, a **step plate** rings a **chime**, a **proximity sensor** wakes an **alarm siren** and turns the beacon
red on the map, a **daylight sensor** lights the square at night, and a **logic block** and a **timer block** combine
and shape signals. The wild part: a **Matter Sender** turns the contents of a crate into information and a paired
**Matter Receiver** turns it back into matter anywhere on the world — no wire between them. An **Auto-Drill** mines
the ground below itself into a crate, a **Fabricator** crafts one recipe per pulse, a **Caller** calls the animals
over, and a **Clone Tank** grows a wild animal of a species you have scanned.

ℹ️ **Compatibility:** the network protocol moves to **version 7** — an older game version cannot join a 2026.9.17
world and must update first. The desktop game updates itself on start, and the browser version is always current.
Saves migrate on their own; the Crystal Net works in **old worlds too** (every world, not only new ones). Your
existing lamps, doors and machines are untouched until you lay a conduit beside them.

### 💎 Crystal conduits and the first circuit (#2046 #2047 #2049)

- **Crystal Conduit**, **Crystal Switch**, **Crystal Button** and **Step Plate** — the whole first circuit sits behind
  one blueprint, *Crystal Net*, in a new tech category of the same name (after the comm radio).
- Everything a conduit touches is one **network**: ON as soon as any switch, plate or sensor on it says ON; the line
  **glows** while it is. Only ON and OFF — no signal strength, no colours, nothing to count.
- **Interact** does everything: look at a switch and press it to toggle, at a button to pulse, at any device with a
  menu to open it — keyboard **E**, gamepad **X**, touch **USE**. The device menu is an icon grid (modes) with a few
  cycling rows (reach, seconds, count, instrument) and lists for pairing; pad-navigable, closes with Esc / B / Close.
- Nothing runs while nobody is on the world: your base wakes up with you.

### 🚪💡 Doors and lamps on a signal (#2048)

- **Any door beside a conduit obeys the signal**: ON holds it open, OFF locks it shut (the latch refuses your hand and
  tells you why). No conduit beside it — a normal door again. A lock reads red on the frame, a held-open door green.
- **Every lamp beside a conduit switches** — white, red and green lights, strip lights, torches, lanterns — and goes
  dark as an unlit twin while the signal is OFF. Mine the conduit and an orphaned lamp lights up again on its own.

### 👁️ Senses (#2050)

- **Proximity Sensor** (anyone / players / only me / wild animals / tame animals / hostiles / settlers; reach near,
  mid, far), **Daylight Sensor** (ON by day or by night), **Storage Sensor** (crate full, empty, or holds enough of its
  filter item) and the **Watcher**, which pulses whenever the block in front of it changes — a mined block, a placed
  one, a crop that ripened. Blueprint *Crystal Senses*.

### 🔀 Logic and time (#2051)

- One **Logic Block** — AND, OR, NOT or XOR, picked in its menu. The face you looked at when placing it is the output,
  the other faces are inputs, and it never conducts straight through.
- One **Timer Block** — delay, clock, counter or toggle, with seconds and count in its menu. A clock plus a counter
  plus a few melody blocks is a tune. Blueprint *Crystal Logic*.

### 🔔 Sound (#2052)

- **Alarm Siren** (three sirens; wails and blinks while ON, and a beacon on the same network turns its map marker
  red), **Chime** (four), **Horn** (three), **Melody Block** (eight notes, four instruments) and the **Announcer**,
  which speaks a preset line — or your own — to you and your allies on the world. Blueprint *Crystal Sound*.
- Settings → **Mute crystal alarm sirens** for classrooms and sleeping siblings: the siren still blinks, only the
  wail goes quiet.

### 🔌 The devices you already have (#2053)

- A conduit beside a **beam block** beams whoever stands on it to the pad paired in its menu — no transporter panel —
  and the far pad pulses "someone arrived". A **radio beacon** raises the alarm on a signal and reports its owner
  within twelve blocks. A **sentry post** holds its fire while its conduit is OFF and reports "has a target". The
  **thumper** starts on a pulse, the **water spout** stops pouring while OFF, the **energy gate** lets animals through
  while ON, and a **hydro tray** harvests its crop into the crate beside it on a pulse.

### ✨ Matter through the beam (#2054)

- **Matter Sender** and **Matter Receiver**: name the receiver when you place it, pick it in the sender's menu, and
  every pulse beams one stack from the crate beside the sender into the crate beside the receiver — anywhere on
  this world, no conduit between them, honouring the far crate's filter. Held ON it sends a stack every two seconds.
  Free per shot; the pace is the limit. Blueprints after the beam block and the transmuter.

### ⛏️ Auto-Drill Mk1 – Mk3 (#2055)

- A **stationary quarry**: while its network is ON it mines the area below itself, layer by layer, into the crate
  beside it — **Mk1** 5×5 and eight deep, one block every two seconds; **Mk2** 7×7, sixteen deep, one per second,
  tier-2 ores; **Mk3** 9×9, thirty-two deep, two per second, every ore a mining beam takes.
- Its menu chooses **only ore** (the ground stays standing) or **everything** (a real pit). It stops in front of water
  and lava, never touches anything a player built or any protected place, pauses when its crate is full and lights
  up when it is done. Each tier upgrades the one before.

### 🛠️ Fabricator (#2056)

- An automatic workbench: pick one recipe in its menu, and every pulse crafts it once from the crates beside it into
  one of them. Needs the recipe's blueprint, exactly like a hand craft, and only crafts while you are on the world.

### 🐾 Caller and Clone Tank (#2057)

- The **Caller** brings the peaceful animals around — and your own companions — to the block for a while.
- The **Clone Tank** grows a **wild** animal of a species you have scanned or tamed on this world: one bait of its
  liking plus two matter dust, a minute of bubbling, and the animal is set free beside the tank. Only peaceful
  species, never a hostile one. Clones stay with their tank across a reload; mining the tank sets them free.
  Both work on planets, moons and asteroids (animals do not live on a station).

### 🎨 Look and sound, docs (#2058 #2059)

- Every device has its own block tile and inventory icon, the sirens, chimes, horns, drill, tank and whistle have
  their own clips, and the melody notes are synthesized in the game.
- The **Codex** has a new *Crystal Net* article (DE + EN), the user manual a full section, and the developer docs a
  design document plus ADR 0013.

## [2026.9.16] — 2026-09-26

The orchard release. **Trees bear fruit**: round fruit, long fruit, grape clusters and bananas hang under the crowns,
and every kind of tree on a world carries its own fruit in its own colour. Out on the grass, **big herds** roam — and
some of them have a nose for food: hold something tasty and they come **hopping over, circle you and beg**. Press
**Q** and throw them a piece. Far out in the galaxy waits a rare new kind of planet, the **toxic world**: nothing lives
on its ash and sulphur, the air may burn and the water may be poison — but rare ores lie right under your feet. And
light is finally real: a **glowing block shines itself**, and the **lantern, the campfire and the forge light up**
everything around them.

ℹ️ **Compatibility:** the network protocol stays at version 6, and saves migrate on their own. Fruit trees, big herds
and toxic worlds belong to **new worlds**; the worlds you already have keep their trees, their animals and their
planets exactly as they are. The new light, the giant sounds, the thumper's look and the factory recipes work
everywhere, in old worlds too. An older game version should update before it joins a 2026.9.16 world — it does not
know the fruit and would draw some blocks wrong. The desktop game updates itself on start, and the browser version is
always current.

### 🍎 Trees bear fruit (#2038 #2039 #2040 #2041 #2042)

- **About one tree in three hangs two to five pieces of fruit under its crown** — round fruit, long fruit,
  grape clusters or bananas. Every kind of tree rolls its own: all the broadleaf trees of a world carry the same fruit
  in the same colour, its conifers another, its palms another.
- **Pick it by hand** and it grows back on the same branch after two minutes, in the same colour — even after a
  restart. A tree you grow from a sapling bears fruit too.
- **Fruit is food — but it is poisonous exactly when its tree is.** Scan the tree before you eat. The detoxifier
  washes toxic fruit clean, just like toxic berries.
- A scan of pine needles or palm fronds now tells you about the tree they belong to.

### 🐑 Big herds that beg for food (#2018 #2019 #2020 #2021 #2022)

- **Some peaceful grazers now live in herds of six to twelve.** A big herd does not crowd out the other animals of
  the world.
- **About one in three kinds of gentle herd animal has a nose for food.** Hold something edible in your hand — berries,
  fruit, a ration, cooked meat — and a herd close by comes **hopping over**, circles you and calls excitedly. Put the
  food away or walk off, and they trot away again.
- **Press Feed to throw them one piece** — **Q** on the keyboard, the actions list (L3) on a gamepad, the **FEED**
  button on a touch screen. The herd rushes it, squabbles over it for a few seconds, and one of them gets it.
- A scan tells you which animals beg ("Comes running for food"), and VEGA explains the trick the first time. Sleeping
  herds ignore food, shy animals never beg, and poisonous food and taming baits do not count.

### ☠️ A new kind of planet: the toxic world (#2024 #2025 #2026 #2027 #2029 #2030 #2031 #2032)

- **A rare, exotic world of ash and sulphur.** Nothing grows or lives on its surface, and the air is never
  breathable. But the ground is rich: **rare ores lie just under the surface**, and on some toxic worlds they lie right
  on the ground.
- **Every toxic world rolls its own dangers.** On some the **air is corrosive**: out in the open your health slowly
  drops. Your ship, a station, a base or a sealed room keep it out, and the suit liners slow it down. On most the
  **water is poison**, and it looks it. VEGA scans every toxic world when you land and tells you what you are up
  against, and the toxic world has music of its own.
- Rarely, a little life hangs on in the caves. Nobody lives here: the settlements are empty ruins, and there are no
  bandit camps.
- **Fixed along the way:** toxic water no longer hurts in Creative mode or with environmental hazards switched off —
  that goes for Titas' yellow water too (#2028).

### 💡 Real light sources (#2036)

- **A glowing block now shines itself.** Blocks you colour with **Glow** (one crystal each) used to light only their
  neighbours and kept their old colour. Now they glow in their light colour, bright as a lamp, and you can see them
  at night and from far away. Glowing glass takes the colour and stays a frosted pane. This works in ships and
  stations too.
- **The lantern and the campfire finally light up their surroundings** — the campfire really lights the camp now. The
  **forge** glows with a dim, warm hearth, and a **beam block** softly lights the room in teal.

### 🔊 Giants that sound like giants (#2023 #2002)

- **The colossus and the sandworm have their own voices now**: the stomp, the worm bursting out of the dunes, its
  strike, its dive and its rumble — and the thumper's thump. The first time you land on a sand sea, VEGA warns you
  what the dunes carry.
- **The thumper gets its own look** — a squat piston rig with a heavy hammer, orange warning stripes and an amber
  light, in the world and in your inventory.

### 🏭 Factory bronze and brass need less copper (#2035)

- The factory's bronze and brass recipes now need **one copper ore instead of two** for the same three ingots — in
  line with the refinery. Thank you, **@Jay-Hu911** 🙏

## [2026.9.15] — 2026-09-25

The glowing-flowers release. Meet the **prism bloom**: a new flower that **glows — and every single one shines in a
colour of its own**. It lights up the ground around it, deep in caves and in bright little patches out in the open,
on every world that has plants. Down in the caves it has company: **glow moss** carpets the floor and **glow threads**
hang from the ceiling, and they light up the dark too — a cave is no longer bare, black rock. On the coldest worlds
the **frost flower finally blooms in the wild**. And out there, something **as big as a speeder walks on eight
legs** — the ones that sit perfectly still are waiting for you. Plus: the world picker **scrolls**, so if you have
more than nine worlds, the older ones are no longer lost.

ℹ️ **Compatibility:** the network protocol stays at version 6 and saves migrate unchanged. The new plants and the
arachnid belong to **new worlds**; the worlds you already have keep their plants and their animals exactly as they
are. An older game version should update before it joins a 2026.9.15 world — it does not know the new plants and
would draw some blocks wrong. The desktop game updates itself on start, and the browser version is always current.

### 🌈 The prism bloom — a flower in every colour (#2013)

- **A new flower that glows, and no two are alike.** Every prism bloom shines in its own colour, so a patch of them
  is a whole rainbow — and each one **lights up its surroundings**, casting its colour onto the ground and the rock
  around it.
- It grows **in caves** and, now and then, in **small bright clusters out on the surface** — on every world that has
  plants. Pick one and you get a crystal along with the fibre.

### ✨ Caves that glow (#2013)

- **Glow moss** spreads in soft carpets over cave floors, and **glow threads** hang down from the ceilings like
  curtains of light. **Both give off light** in the world's own colour — a cave full of them is no longer pitch black.
- **Caves are no longer bare.** The dark **cave cap** mushroom stands on cave floors, and the mushrooms from the
  surface grow down there too. Even a bare, airless moon has a good chance of green — and glow — in its caves.
- Pick a cave plant and it grows back, just like the plants up on the surface.

### ❄️ Frost flowers in the wild (#2013)

- **Cold worlds grow plants.** Until now every plant froze away the moment it got properly cold, so tundras, ice
  worlds and snowy mountain tops stayed completely bare. Hardy plants now hold on far into the frost, and snow and
  ice grow their own — among them the **frost flower**, which until now never grew in the wild. Pick one and it
  breaks into a crystal.

### 🕷️ The arachnid (#2009)

- **An eight-legged creature as big as a speeder**, with a body in two parts and eyes in twos, fours, sixes or
  eights — most of them with fangs. Every world rolls its own: its colours, its hide, its legs and **its head**. Half
  of them have a plain, boxy head; the others wear a **pyramid** — pointed, tall and thin, cut off flat or built in
  steps like a temple.
- **Some only wander. The others lie in wait.** An arachnid with a bad temper crouches flat, spreads its legs and
  keeps perfectly still — until you come within a few steps. Then it rushes you. A scan tells you which kind you
  have found, and VEGA warns you the first time you meet one.
- **It is really there**: you bump into its body, and your hits land where you aim. It is tough, it hisses and
  clicks in its own voice, and — with patience — you can tame one.
- It is rare: only about one kind of land animal in twelve is an arachnid. Admins can call one in with **`/arachnid`**.

### 📂 Every world in the list (#2010)

- **The world picker only ever showed nine worlds.** From the tenth on, your **oldest** worlds were simply missing:
  you could not play them or delete them, and "New world" claimed their names were already taken. The list now
  scrolls — with the mouse wheel, the scrollbar or a gamepad — and after you delete a world it stays where you were.
  With nine worlds or fewer it looks exactly as before. The same list is used for hosting a game.

### 🏭 The factory makes twice the polymer (#1993)

- The factory's polymer recipe now turns out **two polymer instead of one** for the same carbon and sulfur ore.
  A new check makes sure every factory recipe stays fair against the workshop route. Thank you, **@Jay-Hu911** 🙏

### 🙏 Credits (#2007 #2008)

- **@Jay-Hu911** joins the community contributors — in the README and in the in-game credits, in all fourteen
  languages.
- **Theo** joins the school club's children in the credits.

## [2026.9.14] — 2026-09-24

The giants release. The school club dreamed up **creatures as tall as a high-rise**, and here they are. A **colossus**
— a four-legged giant up to sixty blocks tall — roams the flattest, lightest moons. On a brand-new kind of planet, the
**sand sea**, a **sandworm** hunts by the vibration of your steps and bursts out of the dunes. A **thumper** lures it
away, or brings it in close enough to watch. The flowerling finally **shows its face** — and it means it now when you
dig in front of it. Under the hood, worlds **load up to eight times faster**, and a wall you knock down in a village or
the city **stays down**.

ℹ️ **Compatibility:** the network protocol stays at version 6 and saves migrate unchanged. The sand sea and the giants
belong to **new worlds** (terrain generation 9); the worlds you already have keep their planets and their animals.
The first time you open an existing world it writes down its landing pads and its buildings once, and loads faster
from then on. An older game version can still join a 2026.9.14 world, but it will not show the giants properly —
update to see them.

### 🏜️ A new kind of planet: the sand sea (#2000)

- **Half of the world is a sea of deep sand** — wide, rolling dunes, twenty-four blocks of sand with no caves beneath
  them, never flooded. Around the sea every world rolls its own coast: mountains, canyons, table mountains, lava
  fields or open water. **Rock islands** rise out of the sand here and there — and on rock you are safe.

### 🐛 The sandworm (#2001)

- **It hears you through the sand.** Walking, mining, drilling, a blast, a hard landing or a speeder all carry
  through the sand sea — **sneaking** barely does, and **rock, a landing pad or a floor you built are silent**.
- **You get a warning.** The sand ripples and rumbles as it comes, and VEGA tells you to get onto rock. Then it
  bursts out of the dunes in an arc — or rears up like a tower and strikes the spot it heard.
- **Every world rolls its own worm** — its length, its colours, its armour plates, the mandibles of its mouth, how
  keen its hearing is and how short its temper. It is very tough, and you can only hit it while it is out of the sand.
- It never moves a single block: the part of it under the sand is simply hidden by the sand.

### 🥁 The thumper (#2002)

- **Build one at the workshop** and set it down on the sand sea: it pounds the ground every two seconds for a minute
  and a half. The worm hears it from far away, comes for it and **swallows it whole**. Lure the worm away from you —
  or bring it in where you can watch it. On rock nothing hears it; mine it back to switch it off.

### 🦣 The colossus (#1999)

- **A four-legged giant, forty to sixty blocks tall**, and every one is different: gentle ones migrate and graze on
  treetops, shy ones walk away, some fight back when hit, and a few come looking for you. Backs of armour plates,
  spikes, crystals — or a small forest.
- **It only lives on the flattest, lightest moons** — and only on one in three of those. When you find one, you will
  see it from far away.
- **Before it stomps, a dark ring marks the spot.** Get out of it — or get under a roof or into a cave: a stomp never
  reaches inside.

### 🦶 Giants are really there (#1998)

- **You bump into them**: the legs of a colossus and the body of a worm are solid. Your hits land where you aim —
  on a leg, on the body — and you can scan them. Their footfalls throw up dust and shake the ground.
- A defeated giant is gone for a few days, then another one comes. There is an achievement for each.
- Admins can call one in for a look: **`/giant colossus`** or **`/giant sandworm`** (a worm needs a sand sea).

### 🌸 The flowerling shows its face (#1997)

- **Its face was hidden inside its head** — the friendly smile and the angry maw alike. Now you see the grin when it
  is calm, and when you dig in front of it the petals flush red, the jaw drops open and the teeth show.
- **And it means it now.** It used to get angry from sixteen blocks away but only came for you within eight — so from
  further off it just wandered away. Now it comes the whole way, keeps up the chase for longer and is a little faster
  (still slower than you walk). Digging right beside it wakes it at night, too.

### ⏱️ Worlds load much faster (#1987 #1988 #1989 #1990 #1994)

- **An ordinary world opens in about six seconds instead of fourteen**; the city world that took twenty-three
  seconds is ready in **about three**. The landing pads are worked out once and remembered, the network set-up runs
  alongside the world build instead of in front of it, and buildings are no longer rebuilt on every start.
- **The loading bar tells the truth** — it follows what the world is actually doing instead of a guess.

### 🧱 Buildings stay the way you left them (#1990)

- **A wall you knock down in a village, the city or a factory stays down.** These places used to rebuild themselves
  every time the world was opened. Now, like vaults and ruins, they are built once — what you do to them stays done.

### 🚪 City doors hang straight (#1986)

- **About one door in twelve in the city stood across its doorway**, twice as wide as the opening and reaching into
  the room behind it. Every city door now hangs in the wall it was cut into, exactly as wide as its opening.

### 🌐 Browser: no more white floor you fall through (#1991)

- Next to a landing pad the browser version sometimes drew a flat white patch of far-away terrain right where you
  stood — and you could walk through it. The distant-terrain patches now stay out of your immediate surroundings.

### 🙏 Credits (#1985)

- **Noah and Daimien** from the school club are now spelled correctly — in the credits and in the flower-fields
  planet description, in all fourteen languages.

## [2026.9.13] — 2026-09-21

The doorway release. The ship, station and town editors finally **show you what you are about to build**. Until
now every brush looked the same — one little green cube for a door, a bed, a campfire or a villager alike. Now the
ghost is the real thing: **the door the game will hang there**, facing the right way and as wide as the gap, **both
halves of a bed**, a campfire as a flat slab, a figure where a villager will stand. Out in the world, a door in your
hand shows a **hologram** of where it goes before you place it. Four kinds of village had a **wall where their front
door belonged** — they have real doors again. And the Japanese and Chinese descriptions of two oxygen tanks no longer
show a garbled code, thanks to a sharp-eyed report by **Camembert1001** 🙏

ℹ️ **Compatibility:** the network protocol stays at version 6 and saves migrate unchanged. Villages that already
stand in your world keep the doorway they were built with; villages in a fresh world, or in a part of the map nobody
has visited yet, get the working door. A template of your own with a door *block* in it is repaired into a real door
the first time you open it in the editor.

### 🚪 The editors show the real thing (#1975 #1976 #1977 #1978 #1980)

- **Doors look like doors.** The ghost shows the door the game will hang: which way it faces, how wide it gets (one
  to seven blocks — it fills the gap between two walls) and how tall it is. It turns **red, with a hint**, where a
  door cannot work: no wall beside it, or no room above it.
- **Beds come in two halves.** Placing a bed writes head and foot together, and removing one half takes the other
  with it. Where the foot would not fit, the bed is refused — the same rule as in the game.
- **Props get their proper form by themselves.** A campfire is a flat slab, a rug a thin sheet, a flower pot a pot,
  a ladder leans against the wall you clicked, stairs are stairs. The editors used to save all of them as full cubes.
- **Figures instead of cubes.** Villagers, traders and everyone else show as a standing figure; mission boards,
  chests, terminals, floor plates, the ship's hatch frame and the decor of the cockpit and the other ship stations
  show their outline — in the ghost and in the finished build. The port brush lights up the wall it paints.
- **Placed doors are drawn in the build**, so you see the finished doorway while you are still working on the room.

### 🧩 A form picker (#1979)

- The −/+ stepper that only reached the first nine forms is gone. Both editors open a **picker with every form the
  game knows** — table, chair, bench, fence, beam and the rest, with *Automatic* first — and it works with a gamepad.

### ✋ In the world: see the door before it goes in (#1981)

- **Holding a door shows a hologram** in the cell you aim at, already turned the way the door will stand — along
  the wall beside it, or towards you if there is none. No more guessing which way it will face.

### 🏘️ Villages have front doors again (#1982)

- **The river hamlet, the stone roundhouse, the stilt hamlet and the walled market had a wall where their door
  belonged.** The door had been saved as a door-coloured block instead of a real door, so it never opened. They are
  real doors now, and the doorways are high enough to walk through.
- **The editors' block list no longer offers door blocks**, because a door block is a wall — the door lives under
  the markers. The **station editor** keeps them, labelled **hull airlock**: the airtight block a station's outer
  hull really uses.
- A new check keeps it that way: no door blocks in a village, every door with a wall beside it and room above it.

### 🌐 Translations (#1973)

- **Japanese and Chinese: two oxygen-tank descriptions showed a raw `{count?100:100}` code** instead of the number.
  They show the number again. Reported by **Camembert1001**, who ran our Japanese texts through their own interface
  checker — thank you! You are in the in-game credits now.
- The translation checks now catch stray braces like these in every language, so this kind of mistake cannot slip
  through again.
- The new editor texts are in all fourteen languages, and the user manual explains how doors find their wall.

## [2026.9.12] — 2026-09-20

The paintbox release. This one hands you the brush. Three new editors in the main menu let you **paint every
texture in the game**, **build forms that fill several blocks** and **give your tools a look of your own** — and
whatever you make is yours straight away, on any installation, without waiting for an update (#1950). If you run a
world, you can **publish your textures to everyone playing in it**. And if you paint something you are proud of,
you can **send it in** — it may end up in the game for everybody. In the world itself nothing changes: the
shaping tool, its little editor and dyeing work exactly as before.

ℹ️ **Compatibility:** the network protocol stays at version 6 and saves migrate unchanged. An older client on a
newer server simply sees no world textures and no tool looks — nothing breaks. Everything you paint lives in your
own game folder, so an update never paints over it. The game can play animated tiles now, but the build still
ships none — that is a painting job, not a programming one.

### 🎨 The Texture Editor: repaint anything (#1952 #1955 #1956 #1957 #1962)

- **Paint any texture in the game.** Every block, the furniture, plants, animals, the ground, avatars — and the
  little icons your items have in the backpack. The editor lists what your game actually has; nothing has to be
  downloaded and no developer files are needed. Pencil, fill, lines, mirror, frames, undo.
- **See it before you keep it.** The preview puts your texture on a turning cube, on the real shape of the thing
  (both halves of a bed, for instance) or on crossed plant cards.
- **"Use it for me"** makes the texture yours on the spot — the world repaints itself while you watch, no reload.
  One switch in the options turns your whole pack off again.
- **Pass it on:** a share code for a single texture, or an export folder for the whole thing.
- **Doors, factory machines and the station terminal can be painted too (#1956).** They were coloured shapes that
  no texture could reach; now every part of them has a name the editor can open.
- **Textures can move (#1957).** Up to eight frames at four speeds — water, fire, a blinking lamp. The game plays
  them in the world, on every face that shows the block's own picture.
- ⚠ **A block texture can never be see-through.** That rule holds in the editor, on the server and again when a
  texture arrives from somebody else — nobody paints themselves an X-ray view of the ground.

### 🧱 The Form Editor, and forms that fill several blocks (#1960 #1961 #1969)

- **A real editor for your own forms**, in the menu: a big canvas per layer, undo, mirror, copy-the-layer-below,
  fill, and a library that finally shows every form you own, with duplicate and delete. It writes the same library
  the shaping tool in the world reads — forms you already made are all there.
- **Forms can now fill several blocks** — up to 3×3×3, eight cells. A table, an archway, a statue: build it as one
  piece, place it as one piece. It turns with you but never tips over, it costs one block of material per cell and
  gives all of them back, and if anything takes a single cell away — mining beam, fire, water, sand, a bomb — the
  whole form goes at once instead of leaving a stump. (On ships and stations a form is still a plain cube.)
- **Pick the preview material from a list (#1969).** A search field and a scrolling list with a picture in front of
  every name, sorted by the name you actually read, instead of clicking ◀ ▶ through thirty-one materials. The
  editor opens on stone and remembers the material you used last time.

### 🛠️ My Tools: your drill, your look (#1962 #1963)

- **Give your tools a look of your own** — drill, pistol, blade, scanner and the rest. A small three-dimensional
  canvas, fifteen colours, and any colour can glow.
- **The look belongs to you, not to the tool.** Everyone in the world sees it in your hand; if you hand the tool
  to someone else, they see their own look for it. Reach, damage and speed never change. Up to sixteen tools.
- **Every tool's shape is data now (#1962)**, so a tool can get a new model without a new build — and the same
  editor paints item icons.

### 🌍 World textures: paint for the whole server (#1958 #1959)

- **An admin can publish a texture into a world.** Everyone playing there gets it immediately and sees it again on
  every visit — a themed server can finally look like its theme.
- **In that world, the world wins** over your own pack. And **every player can switch world textures off** if they
  do not like what they see.
- **New world option — *World textures: Admins / Off*.** Off takes them away from everyone at once; nothing is
  lost, the world keeps them.
- **`/reporttexture <name>`** lets any player flag a texture they find unpleasant, and
  **`/texturewipe <name | player | all>`** lets an admin remove one texture, everything one player published, or
  the lot.

### 📮 Send your texture in (#1964 #1965 #1966)

- **"Submit to the developers"** sends a texture you painted to us, with three tick-boxes you confirm first: that
  you painted it yourself, that we may put it in the game, and that we may credit you. It travels with a
  **nickname you choose** — no name, no e-mail address, no location, nothing about your computer. What we do not
  use is deleted after twelve months.
- **If your texture goes into the game, you are credited** under exactly that nickname.
- **Bug reports say which textures you replaced (#1964)** — their names only, never the pictures — so a report
  about a strangely-looking block makes sense to us. The F1 hint no longer promises to save your position.

### 🧰 Underneath (#1951 #1953 #1954 #1967)

- **Room for new kinds of messages again (#1951)** — the space was genuinely full. Old clients ignore the new ones
  instead of stumbling over them, which is why this release needs no protocol bump.
- **The gamepad works in all three editors (#1954):** Start switches to the canvas, the stick walks a cursor,
  A/X/Y draw, the d-pad steps through layers and frames, RB undoes.
- **Our own texture tools can no longer paint over hand-made work (#1953)** — every tile records who made it.
- **All of it is translated into fourteen languages (#1967)**, and the user manual, the parents' guide and the
  privacy page have been brought up to date with it.

### 💬 Fixes (#1970)

- **An unlucky chat message can no longer take the word filter down with it.** The filter gives each of its
  patterns a time budget and skips one that runs long — except the skip could never fire, so the error escaped
  into the chat instead. It is caught where it happens now. (Old bug, found by the test machine.)

## [2026.9.11] — 2026-09-17

The quarters release. **Justus** played the shapeshifter update for an evening and sent four more reports, and all four
of them are in here. In a **Sandbox** world you can now craft **anything, without materials** — the world dialog had
promised that for a long time, the menu just never allowed it. The **sage's lectern became a computer terminal**, and
three other profession posts stopped looking like pictures of furniture. Your ship's cabin has a **real bed** you can
lie down in instead of a cube with a bed painted on it — and the small starter ship gets a **crew bunk** of its own.
Furniture you build **into** a ship keeps its shape now. And if your ship is shot out from under you, you **land on
solid ground** instead of hanging in the air. Thank you, Justus 🙏

ℹ️ **Compatibility:** the network protocol stays at version 6, saves migrate unchanged. Ship cabins get their new bed
the next time the ship is placed, so worlds you already have pick it up by themselves. Profession posts you have
already built keep standing and simply look different. The crew bunk is a new item with a recipe at the workshop.

### 🧰 Sandbox: craft anything, no materials (#1936 #1937)

- **The Craft button works in Sandbox.** The server has handed out free crafting for a long time, but the menu still
  checked your backpack first and greyed everything out with *"Materials missing"*. Now a Sandbox world crafts without
  blueprints, without materials, without a workbench or a factory standing next to you — and it hands you a **full
  stack** at once. The only thing that can still say no is a full backpack.
- **And a full backpack really says no** instead of quietly throwing the result away (#1937).

### 🖥️ The sage's terminal, and three posts that stopped being pictures (#1938 #1939 #1940)

- **The sage's lectern is a computer terminal now** — Justus asked what that block was supposed to be, and Marcel
  agreed it looked like nothing in particular. New look, new name (*Sage's terminal*) in all 14 languages. Posts you
  have already built keep standing.
- **The reporter's desk, the streamer's post and the quarry post** were little scenes with legs and a floor drawn on
  them, repeated on all six sides. They are cabinets and crates now.
- **Nobody stands on top of a profession post** any more — the residents used them as a step (#1940).

### 🛏️ A bed in the ship, and furniture that keeps its shape (#1941 #1942 #1943)

- **The bed in the ship cabin is a real bed** — two cells, head and foot, just like the bed you build in a house. It
  picks a free spot next to the marker, never in a doorway and never on the square where you appear after a respawn.
- **The starter ship gets a crew bunk (#1942).** The small box ship has no room for a two-cell bed, so it gets a bunk
  of its own: one cell, your home spawn with **E**, and a place to rest anywhere a full bed does not fit. You can
  craft it at the workshop.
- **Furniture you build into your ship keeps its form (#1943).** A bed, a campfire, a rug or a staircase built aboard
  used to turn into a plain cube the moment it was placed. Now it looks the way the placement ghost showed it — and
  mining one half of a bed takes the other half with it.

### 🚀 Losing your ship takes you home (#1945)

- **Shot down, and standing on the ground again.** If your ship was destroyed while you were walking around inside it,
  you were dropped onto the planet without the planet ever loading: no ground, no way back into the cockpit, hanging in
  mid-air under the wrong sky. Losing a ship is now a proper world change — you land on the ship's body, the wreck is
  parked where you can repair it, and you get the usual notice telling you what happened. (Justus hit this one live;
  reloading the world rescued him at the time.)

### 💬 Small fixes (#1934)

- **The chat banner fits its text.** While the chat box is open, the line *"You are in chat — Enter sends · Esc
  leaves"* ran out past both edges of its frame. It sizes itself to the sentence now, in every language.

## [2026.9.10] — 2026-09-16

The shapeshifter release. Almost everything in it began with **Justus**: in two days he sent more than twenty
reports — a crash, a ship that landed in a lava lake, a chat that swallowed `/help`, a station that was gone after a
restart — and a pile of ideas. Now the people of your worlds **have professions**: a doctor, a shopkeeper, an arms
dealer, a sage, an animal tamer, a blockfarmer, a streamer who wants a photo with you and a reporter who interviews
you. There are **two new planets**: **Titas**, a frozen world that exists only once per galaxy, and **Valuma**, calm
grass plains where one of the animals is not an animal — and you can even tame it. **Space stations look like
themselves** from the cockpit, block for block, and your ship docks in their hangar. Sandbox worlds get an **"All
items" page**, the world mode can be switched **with a chat command**, and every drill, pistol, blade and scanner
**looks different in your hand**. Thank you, Justus 🙏

ℹ️ **Compatibility:** the network protocol stays at version 6, saves migrate unchanged. Titas, Valuma and the lava
islands appear in **new worlds**; worlds you already have keep their landscape. New profession buildings appear in
newly generated villages and stations — the profession posts for your own base and station work everywhere. Existing
worlds get a station in their start system if it had none, and a station you already visited keeps its inside and
only gains its outside detail.

### 🧑‍⚕️ Eight new professions (#1910 #1911)

Justus sent eight ideas for people to meet in your worlds — here they all are.

- **Doctor:** medpacks, field medkits and an expensive detoxifier; a bed and a stretcher every other day.
- **Shopkeeper:** food — as long as you stand inside the shop.
- **Arms dealer:** cables, plates, energy cells and finished laser pistols or plasma blasters for diamonds and gold.
- **Sage:** data fragments and AI memory fragments, at a very high price.
- **Animal tamer:** baits and the creature translator, with a tame animal of the planet at their side.
- **Blockfarmer:** quarries outside the settlement by day and sells stone, sand, dirt and basalt.
- **Streamer:** a huge fan who comes by once a day and asks for a **photo together** — say "never" and they stop.
- **Reporter:** **interviews you** about what you have been up to, and anyone can ask "What's in the news?".
- **Where you meet them:** new villages and towns get a clinic, shop, armory, library, stable, quarry, studio or
  newsroom; new stations get the ones that make sense in space; the G.D.S. city has a services quarter. Research
  **Profession posts** and build them into your own base or station — a resident takes the job.
- **Talking to a vendor works again:** **E** now asks *Trade or talk?* instead of always opening the market, and a
  vendor's special goods only trade while that vendor stands next to you.

### ❄️ Titas — a frozen planet, once per galaxy (#1912)

Justus's planet, in two long reports.

- **Ten blocks of snow** over yellow sulfur stone, **toxic yellow water** under a sheet of ice, leafless dead forests,
  and **hot zones** with lava ponds in the middle of the cold.
- Your suit is not enough there: an **exposure meter** shows your cold (or heat) protection. Your ship, a station, a
  base, a campfire or digging deep fill it up again; VEGA warns you before it runs out.
- Abandoned **SPS research stations** hold salvage and log entries — without air, at −90 °C, and watched by the
  machines — Titas has far more of them than any other planet.

### 🌾 Valuma and the Sreekmakra (#1913 #1926)

- **Valuma** is a rare world of wide, flat grass plains where the animals never bite. But one of them is a
  **Sreekmakra**: it wears the shape of a local animal and changes it when nobody is looking. Hunt the animal it
  copies, or hit it, and it comes for you; beat it and it shows its true form. Stay too long and VEGA starts to feel
  watched…
- **Tame it** — Justus's follow-up idea: while it wears a disguise, tame it directly or tame any animal of the kind it
  copies, and it comes to you as a companion in its true form. Your scanner now reads its real name under the
  disguise. New achievement: *Shapeshifter's Friend*.

### 🛰️ Stations you can recognise (#1917 #1918 #1919 #1920 #1921 #1924 #1925)

- **What you see from the cockpit is the station you walk through** — its real hull at full size, with its module
  halls, windows and the glowing force-field mouth of its hangar. A colossal station is more than a hundred blocks
  across.
- **Solar wings, antenna masts and domes** on the outside, set per kit in the Station editor.
- **Docking at the hangar:** press **E** anywhere near the hull and the ship flies round and noses into the hangar;
  the autopilot takes you there too. The hull is solid — you can fly between its modules.
- **Your start system always has a station** — more than a third of new worlds started without one, and
  VEGA's docking lesson led nowhere. Justus found it (#1924).
- **Quit on a station, come back on the station** — instead of on the planet below. Also Justus (#1925).

### 🧰 Sandbox, world mode and chat (#1922 #1923 #1927 #1930)

- **Sandbox: All items** — a searchable page in the inventory with every item of the game: take one or a full stack,
  nothing has to be crafted (#1930).
- **`/gamemode explorer|creative|sandbox`** switches a running world's mode for everyone — world admins only, with
  cheats off too (#1927).
- **The chat scrolls back:** mouse wheel or PageUp/PageDown, so a long `/help` is no longer cut off, and the answer to
  a command stays visible even while VEGA is talking. Refused admin commands say why again (#1922).
- **`/tp city`** takes you to a city or town, and the German words `stadt`, `dorf` and `siedlung` work too (#1923).

### 🔨 Looks right, feels right (#1900 #1901 #1902 #1903 #1904 #1931)

From Justus's first reports of the week, plus a wish of Marcel's for the traders.

- **Every tool looks like itself in your hand** — each drill, pistol and blaster, the machete, vibro knife, plasma
  sword and the advanced scanner (#1931).
- **One bed is one bed:** beds, flower pots, campfires, rugs and ladders show their picture once instead of a copy on
  every side (#1900).
- **No more chairs in the doorway** of station cabins and village houses — door lanes stay clear (#1901).
- **No air pockets under water:** plants, ladders and shaped blocks in water are under water too — you swim through a
  kelp forest and your air runs down (#1902).
- **Shore foam follows the flood** instead of staying at the old coastline (#1903).
- **Trader ships stay longer,** wait while you are near and show up as a gold marker on the planet map and compass
  (#1904).

### 🐛 Fixes and safety (#1898 #1906 #1907 #1908 #1909 #1914 #1915 #1928)

The lava landing, the crash and the cut-off report were Justus's finds, too.

- **Never in the lava:** a landing pad over lava now stands on a basalt island. In older worlds a lava pad is marked
  orange-red, only used when every other pad is taken, and a ship saved on one is moved (#1908).
- **The rare crash when a text field got focus is fixed** — the chat box was the one field without protection (#1906).
- **Long F1 reports are no longer cut:** 4800 characters with a live counter — the old limit silently cut ideas off
  in mid-sentence (#1907).
- **No rude place names:** generated names are filtered, and names you give things refuse sexual terms (#1914).
- **Hand weapons are part of every world** — a world option for them existed on paper but never did anything; it is
  gone, and the parents' page says what a world *can* switch off: robots, bandits and other enemies (#1909).
- **The loading screen's text stays centred** in the browser and on any screen shape (#1898).
- **Every new text in all 14 languages** (#1915 #1928).

## [2026.9.9] — 2026-09-15

The neighbours release. Until now a settler stood next to your base core and that was all, a villager strolled
around houses with nothing inside, and a space station was one big hall. Now the people of your worlds **live
there**: every bed brings a resident, they **work by day, sit together in the evening and sleep in their own bed
at night**, walk real routes and open doors on the way, and they take on **jobs that bring you something** — a
gardener who harvests into your crates, a craftsman at the forge, a guard on the night shift. **Stations are docked
together from modules**, from small to colossal, with a cabin for every crew member and a canteen to meet in, and
**villages, towns and cities are built from furnished modules** in the material of their planet, with a bed for
everyone who lives there. Next to that: **notes** under the Story tab, a **bench and a proper two-block bed**,
**zero-g building** around your own station, a Codex that remembers **where you found** something, and the
**wreck you could not reach** finally shows up at the right height. Most of this began with **Lyxette's** reports
and questions — a morning of thirteen, her fortress and her wreck — and with ideas from **Justus**. Thank you
both 🙏

ℹ️ **Compatibility:** the network protocol stays at version 6, saves migrate unchanged. A village, city or station
that already stands in your world keeps its buildings — the new modular ones appear wherever one is built for the
first time. Residents, daily routines and jobs work in the worlds you already have.

### 🏡 Your base comes alive (#1851 #1865 #1866 #1867 #1868 #1869 #1895)

Lyxette asked where his settler should walk, whether a bigger base would draw more people, and what settlers
should actually *do*. This is the answer.

- **Every bed brings a resident.** Once your base has earned its first settler (three machines, as before), each
  bed inside the base adds one more, up to five. A resident claims a bed and a seat and moves out when the bed
  goes. *Inside* means the core zone, a walled yard, a sealed room or a closed hut with walls, a roof and a door.
- **A daily routine.** By day at work, in the evening on a chair or bench, at night lying in their own bed with a
  little "z z z" above them. Villagers and station crew do the same with the beds and seats in their houses and
  cabins. Talk to a sleeper and you get a sleepy answer.
- **They find their way.** Residents walk real routes around walls, up and down steps and through doors: sliding
  doors open for them, and a wooden door they swing open closes behind them. They walk around tables and chairs
  instead of climbing onto them, and across a rug instead of a block above it.
- **Jobs that bring something**, depending on what you built:
  - a **trading post** or **mission board** inside the base gets staffed — trade and base missions right at home
    (a post nobody can staff tells you why);
  - a **gardener** harvests ripe crops into a crate in the base and tends saplings so they grow faster;
  - a **craftsman** at a workbench makes plant fibre, and with a forge smelts iron ore from a crate into ingots;
  - a **guard** walks the inside of your wall on the night shift, radios you when scouts are watching, and sends
    scouts and robbers on their way. Guards never fight.
- **The sun is local.** Animals on the far side of a planet no longer sleep under a noon sun — creatures, residents
  and VEGA's night hints follow the time where they are. Aboard a station the lights dim at station night; the
  strip lights stay bright.
- A **"Talk to …"** prompt appears next to a person, and the name plate says what they are doing.

### 🛰️ Stations docked from modules (#1872 #1873 #1874 #1875 #1878)

After Marcel's playtest the stations were simply too small, unfurnished and without rooms for their crew.

- **Stations are assembled from modules** that dock at their ports — corridors, halls, hangars, cabins, a canteen,
  a bar, a market, a medbay and more: 43 modules in five kits from small to colossal, turned and fitted so no two
  stations need to look alike. Every joint gets a door, every vertical shaft a ladder.
- **A cabin for every crew member.** The crew works at its post by day, meets in the canteen or the bar in the
  evening and sleeps in its own cabin at night. Every room is furnished for what it is.
- **Everything looks the same after a reload** — a world remembers which modules its stations, villages and cities
  were built from.

### 🏘️ Villages, towns and cities from furnished modules (#1876 #1884 #1885 #1886 #1887 #1888 #1889 #1891)

- **New settlements are built from modules:** houses, a market, a notice house, a greenhouse, a **tavern** from
  villages up and a **workshop** from towns up — each for human and for alien settlements — plus a three-storey city
  flat and ten districts for the G.D.S. city. Houses with several storeys have real **staircases**, and every
  building people live in has a room with a bed.
- **Built from the planet.** Walls take the ground they stand on — sand, ice, grass — towns build in iron, and alien
  settlements get crystal trim.
- **A bed for every resident.** The beds of a settlement are its people: up to 6 in a hamlet, 10 in a village, 20 in
  a town, 32 in a city and 80 in the G.D.S. city. The shopkeeper, innkeeper, gardener and craftsman sleep nearest to
  their post, and in the evening the tavern fills up.
- **Crowded places stay light:** you only receive the people near you, not every resident of a city at once.
- The **Town templates** and **Station templates** world options now set how many places are complete hand-built
  templates (5 to 75 %); the rest are built from modules, and Off keeps the classic generator. Four of the classic
  templates now come with furnished rooms and beds.

### ✏️ Editor: build your own kits (#1877 #1890)

- In the Station and Town editors a template is either a **whole structure** or a **kit module**. The **Kits…** panel
  lists the shipped kits and your own, with their entries and a module picker, and saves a kit to your content.
- **Port brushes** paint doors, wide openings and ladders onto a wall, **Check seal** paints every leak red, and
  **Assemble** builds a preview of a kit from a seed.
- A **Planet materials** section in the palette (wall, accent, roof, floor and path follow the planet), a **Built for**
  switch (human / alien), and tavern, workshop, lounge and guardian markers.

### 📝 Notes, furniture, zero-g and the Codex (#1842 #1843 #1844 #1846 #1847)

- **Notes** under the Story tab — Justus's idea: up to 20 notes with a title, kept on the server like your map
  markers. §-codes colour a word or make it bold, and Preview shows how it will look.
- **A bench and a two-block bed** — Lyxette's wish. The bench is a seat that joins its neighbours; the bed now takes
  two cells, head and foot, and mines as one. Old one-block beds stay as they are. (Tables and chairs were already
  there, under the **Shape** action.)
- **Zero-g building** — Lyxette's wish: aboard your own station, **O** lets you float as long as you like to build on
  the outside. It is just for you and switches off when you leave, and there is no fall damage in the first seconds
  after gravity comes back.
- **The Codex remembers where you found something** — Justus's idea: a new discovery shows the planet and solar
  system of its first scan.
- **Grass you can make:** dirt and plant fibre by hand, and grass drops grass now — for Lyxette's station arboretum.

### 🐛 From Lyxette's reports (#1852 #1853 #1854 #1855 #1856 #1857 #1858 #1859 #1860 #1862 #1880 #1881 #1882)

Thirteen reports in one morning, then his fortress and his wreck — thank you, Lyxette 🙏

- **A large walled base is fenced in again.** Beyond a wall ring of about a hundred blocks animals spawned inside
  once more, and the green elephants were back. The fenced area now grows with what you build, a moat at least two
  blocks deep counts as a wall, floating land animals obey walls, and shut doors stop creatures (#1862).
- **Bandit scouts no longer appear inside your fortress** and no longer climb its walls (#1855).
- **Gas-sac animals no longer sink into the ground** again and again (#1854).
- **Double doors open together** with one press, without the extra post in the middle (#1852).
- **Waterfalls lost their diagonal glare stripes** (#1853).
- **Your station has the right sky:** the planet it orbits instead of a decorative moon, the right star colour, the
  system counts as visited and place names show up (#1856).
- **Trees grown on a station are visible from outside** (#1857).
- **Typing into the F1 report or any text field no longer triggers game keys** — no more moving, docking or
  switching views while you write (#1858).
- **The net-fragment objective names its planet,** the compass shows the distance, and the counter always fits
  (#1859).
- **Messages at the top go away after a few seconds** instead of staying up (#1860).
- **The wreck you could not reach.** It floated far above the ship while the radar drew it right in the middle. The
  radar now keeps height with ▲/▼ marks, a new **ALT** line shows your height, and VEGA explains the way: open the
  map, click the wreck, let the autopilot fly (#1880 #1881 #1882).

### 🎛️ Smaller things (#1840 #1845 #1871 #1892)

- **Doors and hatches react on the first click** after joining a large built-up world — the far view kept the server
  busy for about a minute on the G.D.S. city (#1871).
- A **"You are in chat"** banner below the crosshair while you type — Justus's idea (#1845).
- **Scan-drones stand out on asteroids** with red lit accents — Justus's report (#1840).
- **Every language is complete again:** 140 lines from the newest features existed only in English and German; they
  are now in all 14 languages, checked by hand (#1892).

## [2026.9.8] — 2026-09-13

The horizon release. Until now a planet ended where the loaded chunks ended: a wall of fog a few hundred
blocks out, and nothing behind it. Now there is a **world behind the fog** — mountains, valleys, coasts and
seas drawn all the way to the horizon, and on them the **cities, villages and your own builds**, exactly
where they stand. The **view distance slider goes to 16**, worlds fill in faster and in the order you look
and travel, the browser stops stuttering while it loads, and caves and interiors no longer cost you frames
for what you cannot see. Next to that, **villages are built from modules now**: a building you draw in the
Town editor can be a whole settlement or one house the generator places among its own — and **every room
gets furniture**, in every village, town and city, including the ones you already have. A **round of twelve
evening reports** from Justus and Lyxette closed out the day. Thank you both 🙏

⚠️ **Compatibility:** the network **protocol moves to version 6**. Older game versions cannot join a 2026.9.8
server (or host one for an older client) — the desktop game updates itself on start, the browser is always
current. Saves migrate unchanged; the far view works in every world you already have, and your existing
villages keep their layout under the new furniture.

### 🌄 The world beyond the chunks (#1813 #1815 #1820 #1821 #1822)

- **Terrain to the horizon.** Beyond the streamed chunks the planet continues as a low-resolution
  landscape drawn from the same generator — column for column what the real chunks will be when you get
  there, so nothing pops or shifts as you approach. A new **Far view** setting under Graphics: Off, 512 or
  1024 blocks. Desktop starts at 1024, browser and tablet at 512; it applies live, in 14 languages.
- **Your builds are out there too.** The far landscape shows what stands on the surface: a walled city,
  a village roof, the tower you raised last week. Change a block and the distant tile updates.
- **The haze reaches the far view.** With the far view on, the fog no longer closes in at the chunk edge;
  it ends at the far range, thin on thin-air worlds, denser where the air is dense, and weather still pulls
  it in. Airless worlds stay razor-sharp. Far view off keeps the fog exactly where it was.
- **View distance up to 16 chunks** (was 8), in singleplayer and on servers. First-run default on desktop is
  now 8; browser builds keep 4, phone and tablet 3. Players who set their own value keep it.
- **The view is a disc, not a square.** The corners of the old square lay outside the fog and were never
  visible, yet they were loaded, dropped and reloaded every ten seconds while you stood still. Gone.

### ⚡ Worlds load faster and in the right order (#1816 #1817 #1818 #1819 #1823 #1824)

- **Chunks are generated on worker threads** on servers and in singleplayer — two by default, and the next
  chunks are prepared while the current batch goes out. A dedicated server can set the count.
- **What is near you and where you are heading comes first.** Streaming and building both order the chunks
  by distance from you and then by where you are looking and moving, so the ground ahead of a fast ship is
  there when you arrive.
- **The browser stops stuttering while it loads.** Chunk building and collision cooking take a fixed few
  milliseconds per frame instead of whole frames; the ground under your feet always cooks first. The desktop
  build caps its uploads per frame too.
- **Caves and interiors cost you nothing you cannot see.** When you are underground or under a roof, only the
  chunks that could be visible from where you stand are drawn; the rest still cast their shadows.
- Two server fixes found on the way: the terrain cache that was wiped between every two chunks now survives,
  and water and lava far outside every player's range wait instead of waking whole chunks for nobody.

### 🏘️ Building modules and furnished rooms (#1826 #1827 #1828)

- **A template is a whole settlement or a part of one.** In the Town editor a new **Use as** stepper marks
  a template as a whole structure (as before) or a module: a house, market, notice board or greenhouse of
  6 × 6 blocks for hamlets, villages and towns, or a 32 × 32 district of the G.D.S. city. The size line shows
  the module envelope, and a template's pack and planet types filter it like before.
- **The generator mixes your modules in.** Each plot decides by a hash of tier, seed and place — a village
  on the same seed is the same village, and every plot that stays procedural is identical to before. Doors
  come from the module's door markers; a missing vendor, board or inhabitant is added over the centre; ruins
  decay a module like everything else. The **Town templates** world option sets how often
  (Rare = about one plot in seven, Off disables modules). Two example modules ship: a timber cottage for
  villages and a two-storey iron flat for towns.
- **Every room has furniture.** Bed, table and chair, a crate, a plant, a light, a market counter or a
  terminal, hugging the walls and leaving the resident's place, the door lane and the ladder corner free.
  Villages get wood, stone and torches; towns steel, crates and lights; alien ruins iron and data caches.
  A **room** marker in the editor furnishes an authored floor the same way.
- **Existing worlds get the furniture too** — on the next start, in the empty air of their protected rooms
  only. Layouts do not change under your blocks.

### 🐛 From your reports (#1829 #1830 #1831 #1832 #1833 #1834 #1835 #1836 #1837 #1838 #1839)

Justus sent eight reports from one evening, Lyxette four — thank you both 🙏

- **The mining glow no longer vanishes far from the ship.** On the far side of a world's seam the block you
  were digging showed no cracks and no light (#1829).
- **The Guardian core cannot be mined away.** The heart of the core was a light block you could break by hand
  and it never came back. The 3 × 3 core is protected now, with a message; the shell around it stays diggable
  (#1830).
- **Rejoining a save on the core body works like a fresh landing:** the breach hint, the shaft mark and the
  finale objective show up even when you were not there for the reveal (#1831).
- **No "Craft an item" inside the core chamber.** Once the Guardian system is revealed, the story objective
  wins over the tutorial chip (#1832).
- **Docking no longer puts you on the roof.** The spawn search now prefers a cell inside a sealed pocket of
  the station; the open, airless roof is the last resort (#1833).
- **Ruin pillars and glowing runes place as shapes again,** not as plain cubes, and the placement ghost
  shows the shape you will get (#1834).
- **Saplings grow on stations.** The check that made sure a sapling was not planted in the void looked at
  the crown instead of the roots (#1835).
- **No false "station is no longer airtight"** when you stand in a door cell or in the pond, and the banner
  clears once the station is sealed again instead of staying up forever (#1836).
- **Two-block openings, third time:** a lintel sitting in the next column could still wedge you on 2026.9.7.
  The step check now looks half a metre ahead along your movement, centre and shoulders (#1837).
- **No fall damage while flying** (#1838), and standing **on** lava now says lava, not "You take damage!"
  (#1839).

### 🎛️ World options (#1811)

- The **Planet type frequencies** list scrolls instead of running under the footer buttons — the last rows
  were unreachable — and the slider handles fit inside their rows instead of fusing into white columns.
  "Reset overrides" now actually resets the sliders on screen.

## [2026.9.7] — 2026-09-12

The city release. New worlds can roll a **lava desert with one gigantic walled city** on it — the only cool,
green place on a 55 °C planet, kept by the friendly machines of the **G.D.S.**, letters nobody in the game
will explain to you. It is Justus's idea, and it is the seventh generation of worlds. Next to it, the
**chat finally looks like it belongs on the HUD**: a holo window with outlined text, exactly as tall as the
lines in it, and it steps aside when VEGA is talking. **Starting a singleplayer world** no longer gives up
halfway or drops you behind a nameless dark curtain, the **ship menu and the menu screens boot** like the
rest of the interface, and a **round of player reports** took care of a rescue that yanked you out of your
own mine shaft, two-block doorways that still wedged you, and the crash that kept hitting the chat and
photo-note fields. Thanks to **Justus** and **Lyxette** for the reports 🙏

ℹ️ **Compatibility:** the network protocol stays at version 5, saves migrate unchanged. The city world reaches
**new galaxies only** — a world you already built in keeps exactly what it has.

### 🏙️ Generation 7: the city world (#1793 #1808)

Justus's idea, and rare: about one planet in three or four galaxies.

- **A lava desert.** Sand over sandstone, buttes carved by the wind, a lava sea and lava rivers, no water,
  no plants, no animals, 55 °C. You can breathe, but you will not want to stay outside.
- **One city, 256 blocks across.** A purple wall with a red band and four gates, streets in a grid, a
  landing plaza around the pad with lamps and guard posts, two markets, a hall, gardens with pools and
  trees, watch towers on the corners and houses of one to three storeys in between — every house tinted
  purple or red on its own.
- **Inside is cool.** Anywhere in the city under a roof it is 22 °C. The streets, the gardens and the plaza
  stay desert-hot, so a walk across town is still a walk across a desert.
- **The G.D.S.** Machines with a red stripe across the chest and self-lit red eyes walk their beat inside
  the walls and around the gates. They never fight anybody. Nobody in the city knows what the letters stand
  for, and they will tell you so.
- **Every room has a light in its ceiling** — houses, market shops, the hall, and the tower shafts all the
  way up the ladder. (Marcel's first walk through the city was in the dark; this is the fix. A city you
  already generated keeps its dark rooms — the city is built once, when the world is made.)

### 💬 The chat is a window now (#1795 #1799 #1806)

- **A holo window like VEGA's speech panel** sits behind the chat: same glow, same frame, and the text has
  the outlined look at 18 px instead of bare white letters over the world. It was unreadable on snow, sand,
  water and sky before.
- **It fits the lines.** The window grows upward with the text and no further, and it is simply **gone**
  when there is nothing to show — it fades in when a line arrives and out when the last one ages away.
  While you type, the input row is the bottom row of the window.
- **It yields to VEGA.** When a story line or the objective chip is up, the chat ends above them instead of
  drawing across them, and the input row stacks underneath. With VEGA quiet, nothing changes.
- **Opening the chat over an empty screen works again.** For a few hours on the way here, pressing Enter
  with no chat lines on screen gave you an input row that took no keys at all. Fixed before anybody outside
  saw it.

### ⏳ Starting a singleplayer world (#1797 #1800)

- **The game no longer gives up on your own world.** Building a fresh world takes longer than dialling a
  server across the internet — the client waited about fourteen seconds and then reported it could not
  connect. Now it waits for the world to say it is ready, up to two minutes, and starts the moment it is.
- **No more nameless dark curtain.** The progress bar used to race to 100 %, hand over to an anonymous
  "Loading world…" screen for ten to twenty seconds, and only then name the system and the planet. The bar
  covers the whole build now and creeps along while the world is made; the named screen takes over for the
  landing.

### 🎛️ The ship menu and the menu screens boot like the HUD (#1796)

- The three panels of the TAB menu are holo frames now and **boot on open and on every tab change** —
  header, then sidebar, list and detail wiping on one after another, with the content fading up behind.
- The main menu, settings, credits, editors and the save list do the same on the way in: the screen fades
  up, the elements rise in order, the frames wipe on. Instant if you have reduced motion switched on.

### 🐛 From your reports (#1788 #1789 #1790 #1791 #1792 #1804)

Justus sent five reports and a crash, Lyxette another crash — thank you both 🙏

- **Digging a deep shaft no longer teleports you back to the ship.** The rescue that catches you when you
  fall out of the world counted a fifty-block hole as "the void" and snapped you to the heal tank once a
  second. Every column ends on bedrock these days, so a cave, a cavern or a shaft you dug yourself is
  never the void any more (#1788).
- **Two-block-high openings let you through.** A doorway with exactly two blocks of headroom could still
  wedge you if you walked in off-centre or under a lintel sitting in the next column. The check now looks
  at the whole width of your suit, not one pillar under your feet (#1790).
- **The fourth caret crash is dealt with — properly this time.** Three earlier fixes cured the symptom
  next to it; this one is the cause. A text field that still had the cursor in it when a screen was
  switched off — the TAB menu closing for a hyperjump, for instance — kept blinking into nothing and threw
  twice a second until the game fell over. Every input field in the game now hands the cursor back when its
  screen goes away (#1791 #1804).
- **The reply dialog no longer follows you into the main menu.** A feedback reply left open while you
  returned to the menu stayed on screen and crashed when you pressed OK (#1789).
- **The way to the Guardian core.** VEGA says once, when you land on the last world, that the core sits
  under the one iron-ringed shaft marked on your map — not under the ship. The shaft has its own mark on
  the map, its own legend row, and the compass shows the distance to it (#1792).

## [2026.9.6] — 2026-09-12

The new-planets release. The school club's third wave of ideas is in the game: **four new kinds of
planet** — a Rainbow Planet of islands afloat on rainbow water, a Flower Planet guarded by one grinning
flower, a Scrap Planet you can strip for parts, and a Gaming Planet with a monitor, a keyboard, a mouse and
a PC tower the size of mountains — plus **Leni** the ice creature and the tree-sized **Paul flower**. Right
behind it comes a **sixth generation of animals**: rays that glide under water and hover in the sky, air
fish, hydras with up to three heads, creatures with two or three pairs of wings or fins, and **giant trees**
with trunks you can walk into. Water rolls **its own colour** on every new world now, and the rain matches.
Travel from a landed ship **takes off first** instead of teleporting, **saplings** grow into trees, the
avatar editor got a real **undo** and **outfits you can put on in the game**, and the browser worlds no
longer die on one oversized start-up. **Lyxette** sent another round of reports on 2026.9.5 and drove most
of the fixes below — thank you! 🙏 And the take-off half of the transit was **contributed by ahmdkaml**.

ℹ️ **Compatibility:** the network protocol stays at version 5, saves migrate unchanged. Every new planet,
creature, giant tree and water colour reaches **new worlds only** — a world you already built in keeps
exactly what it has, down to the block, and its water stays blue. One thing to know: the take-off transit
needs a matching client, so update the desktop game before you join a hosted world with it (an old client
gets a short free flight and is set down after six seconds).

### 🌈 The school club's planets, creatures and plants (#1756 #1757 #1758 #1759 #1760 #1761 #1762 #1763 #1764 #1765)

The third wave of ideas from the school club "Building Games with AI", built so that no existing world
changes. Marcel's first playtests sent two of the planets back for a second pass — both are in here too.

- **The Rainbow Planet** (Sophie's idea): almost all sea, rainbow water through and through, islands that
  float **on** the surface with kelp forests hanging from their undersides, a seabed of diggable sand,
  corals, algae and breathable air. The first version hung the islands in the sky and left the water blue;
  now every island floats at the waterline, deck above and keel below, and the water is rainbow down to the
  depths (#1757 #1758 #1759).
- **The Flower Planet** (Damian's idea): rolling hills of nothing but flowers — sunflowers, tulips,
  bluebells, orchids — and not a single tree. One creature lives here: the **flowerling**, a walking flower
  with a bloom for a head. It smiles as long as you leave the planet alone and brings a patient visitor
  berries and blocks; mine something in front of it and the smile becomes a mouth full of teeth (#1760).
- **The Scrap Planet**: fields of mineable scrap that drop a random find — parts, metal, now and then
  something better — plus more ruins and factories. A little stray scrap now turns up on every other solid
  world too (#1761).
- **The Gaming Planet** (Ben's idea): karst caves, PC desks, and a **monitor, a keyboard, a mouse and a PC
  tower the size of mountains**. The gear can be mined and placed, never crafted. After the first look
  ("too much meadow") it is gaming gear now: far fewer plants, a landmark every few hundred blocks, and
  house-sized towers in between (#1762).
- **Leni** (Lena's idea): an ice creature that lives only on snow and ice, always in pairs, hides, and gets
  angry when you mine near it — the first hand-authored creature, and the mechanism that lets more follow
  (#1763).
- **The Paul flower** (Lena's idea): a rare, tree-sized flower with huge leaves and toxic petals (#1764).
- The block atlas grew to 1024 tiles to make room for all of it (#1765).

### 🐟 Generation 6: rays, air fish, hydras, more wings and fins, and giant trees (#1778 #1779 #1780 #1781 #1782 #1783)

New worlds roll a sixth generation of body plans. Everything is procedural, so every world gets its own.

- **Rays**: flat discs that glide on a wave running along their wing panels, with a whip tail and eyes on
  top. A water ray hugs the sea bed; a sky ray hovers, swoops and banks, and never lands (#1778).
- **Air fish**: fish-shaped animals sculling through the air on their fins (#1779).
- **More than one head**: up to three heads side by side on a normal body — and on a titan, the **hydra**,
  a fanned neck for each head, every head breathing and calling on its own (#1780).
- **Two or three pairs of wings**, beating in dragonfly opposition or as a wave from back to front, and
  **two or three pairs of fins** (#1781 #1782).
- **Giant trees**: three to five times the size of a normal tree, with a trunk three to five blocks
  thick, radial branches carrying balls of leaves and a hollow crown — shaped by the biome as a giant
  broadleaf, conifer or jungle tree. They grow their own wood and leaves, **Giant tree trunk** and **Giant
  tree leaves**, and show up as their own species on a scan (#1783).

### 💧 Water in every colour, and rain to match (#1758)

- Every world with a real sea and an atmosphere now rolls its own water colour: classic blue most of the
  time, otherwise teal, green, yellow, violet or red, each a little different per world. **Old saves stay
  blue.**
- **The rain follows the water.** Rain, drizzle and sleet, the drops and streaks on your visor and the wash
  when you dive all take the world's colour; on the Rainbow Planet the rain cycles through the hues. Snow,
  hail, ash, sand, acid, meteors and spores keep their own look.

### 🚀 Travel from a landed ship takes off first (#1614, server half — contributed by ahmdkaml)

- Picking a destination on the map while your ship sat on a pad used to swap the world on the spot. Now
  the checks run on the ground, the ship lifts off with the full take-off sequence, and the server sets you
  down on the pad it reserved for you. A jump to another system from the surface takes off first, too.
- Cross-system travel from the ground only goes to bodies you have already landed on — as it always did
  from the map, but now it says so before the ship moves.
- The landing half — a real descent instead of a cut — is the next step of #1614.

### 🌱 Saplings that grow into trees, and leaves you can pick up (#1774)

- A **sapling** is a hand recipe now (one log and two fibre make two), and leaves drop one now and then.
  Plant it on dirt, grass or mud and after a couple of minutes it grows into a real tree — a four-to-five
  block trunk with a leafy crown — as soon as the column above it is free.
- **Tree, pine and palm leaves** drop themselves when mined and can be placed again.
- The sapling got its own tile instead of the bush placeholder it shipped with (#1785).

### 🎨 Avatar editor: an undo that keeps going, fill everything, and outfits in the game (#1737 #1738 #1739)

Three things Marcel missed in the avatar editor. The main-menu designer, the in-game appearance screen and
the block paint tool share one editor, so all three got them at once.

- **A real undo.** The old undo took back one stroke and nothing before it. Now there are 32 steps with a
  **Redo** beside them — `Ctrl+Z` / `Ctrl+Shift+Z` / `Ctrl+Y`, or **RB** on the pad. The history remembers
  which part you painted and switches the tab back for you, a slip of the colour wheel counts as one step
  you can undo, and both buttons grey out when there is nothing left to take back (#1737).
- **Fill everything.** One press paints the whole visible surface, whatever was on it before. An armed
  tool now shows on its own label, and the hint line under the buttons says what the next click will do
  (#1738).
- **Outfits in the game.** Your eight saved looks are no longer a main-menu affair: the outfit shelf is in
  the in-game appearance screen too. Click a row and you are wearing it — colours, face and all four
  paintings; other players see the change a few seconds later (#1739).
- **The helmet frame around your face can be painted** at last, the face plate covers the whole front of
  the head, and no rim of skin shows around a drawn face any more — Justus's report (#1776).
- Three colour bugs: other players' avatars now update when they change colours, in-game colours match
  what you picked in the menu, and body paint keeps every palette entry (#1777).

### 🛰️ Stations: air west of the origin, and crew that stays aboard (#1773 #1775)

- **A room built west of the station's origin line had no air and no gravity.** Every wall placed there
  landed on the far side of the station's wrapped grid, so the room never grew west and a door there never
  sealed. Fixed; existing stations tidy up their phantom cells on the next start.
- **Station crew walked over a low parapet into vacuum.** Crew now stays inside the sealed pocket of their
  post, treats a closed door as a wall, steps up only one block, and anyone found outside is set back home.

### 🔧 Lyxette's round on 2026.9.5 (#1745 #1746 #1747 #1748 #1749 #1750 #1752 #1753)

- **A waterfall curtain is a curtain again.** Side-by-side waterfall columns along a wall drew only the
  first cell; every column now renders, mist and all (#1745).
- **A door you built can be mined again.** The aim passed straight through door entities, so the click did
  nothing at all (#1746).
- **Cave creatures no longer spawn inside rooms you dug.** A shaped cave far from the base core counted as
  wild cave; any pocket carrying your block edits is off limits now (#1747).
- **Glowing blocks show through the distance haze** instead of fading exactly like rock (#1748).
- **Water surfaces no longer read as a mosaic of blocks.** Neighbouring cells used to pick different
  ripple directions and brightness; the ripples blend now, and a reed or a pillar standing in a lake no
  longer ends the lake (#1749).
- **Power relays: up to 32 per base**, twice as many as before (#1750).
- **Drop bundles follow the ground.** Mine the block under a bundle and it falls the next second; a bundle
  left floating by an old save lands as soon as somebody comes near (#1752).
- **Loot over lava or fire burns away** within a minute — nobody could reach it anyway (#1753).

### ☁️ Browser worlds: one start-up no longer eats a whole world's memory (#1740 #1741)

- A hosted world was killed a few seconds into every start, over four thousand times in two days, and the
  portal simply showed it offline. Loading one kind of planet briefly needed more memory than the whole
  world is allowed — a warm-up cost, not the world itself. Split up, the same world now starts with room to
  spare. On desktop the same warm-up was a short hitch on arrival on those planets; that is gone too.
- **The arcade no longer hands you a world it has given up on.** When the healthy world is full you get the
  "arcade full" notice instead of a join into a dead instance; a world that comes back is offered again.

### 🧪 For playtesters: a save that starts on the planet you name (#1767)

- `scripts/make-test-world.ps1 -Planet gamer_hills` creates a ready-to-play singleplayer world that starts
  on the planet you choose — the create-world panel never lets you pick that — so you can sit somebody in
  front of the Gaming Planet without rerolling worlds. `-List` shows every planet type.

### 🎓 Credits (#1770 #1771)

- **Every child of the school club, in one list**: Ben, Damian, Lena, Marie, Nikita, Noa, Paul and Sophie —
  in the README and the in-game Credits in all 14 languages, no more "first day" and "second wave". And the
  Rainbow Planet's inventor is **Sophie**, not Sophia.

### ✨ Under the hood (#1735 #1743)

- The stopwatch test that took the last release run down on its first attempt measures the code now, not
  the runner's load (#1735), and one slow server test was trimmed to stay under the fast-tier budget (#1743).

## [2026.9.5] — 2026-09-10

The big-build release. Almost everything below came from players who built **big** — a spaceport, a walled
compound, a perimeter far past what the game had ever been asked to cover — and found the game's helpers
stopping at the edge of a small base. So: a **power relay** that carries your base core's power out to the
far corner, a **waterfall spout** that pours water down without flooding the floor, **double doors** whose
two leaves finally swing apart instead of both the same way, and the wall check every base owner can now
run on their own build. Nobody gets stuck any more either — sealed inside your own hull, frozen by a rescue
that fired over and over, or unable to mine your own blocks under a parked ship. Hosted worlds in the
browser stay up instead of dying seconds after they start. And plants and animals got a careful
read-through: biome plants, calmer herds, crops that keep their own colour.

ℹ️ **Compatibility:** the network protocol stays at version 5, saves migrate unchanged. The new plant
rosters reach **new worlds only** — a world you already built in keeps exactly the plants it has.

### 🔌 Power runs where you build it — the Power Relay (#1714)

- A sentry post shoots 14 blocks, but it only worked within 8 blocks of your base core. On a compound of
  80×80 that made it useless: the posts you actually need, out on the perimeter, were decoration.
- The new **Power Relay** carries your core's power one zone further, and **relays chain** — core to relay
  to relay to post — so you can run a line into the far corner of any build. Sixteen relays per base.
- The sentry post's own description and VEGA's base-wall advice now say **"powered"** instead of "within 8
  blocks of the core", because that is what the rule really is.

### 💧 A waterfall that stays a waterfall — the Waterfall Spout (#1726)

- A builder levelled an ~80×80 spaceport, placed water for a waterfall, and got a flood: on stepped ground
  every step re-arms the spread, so the water crawled across the whole floor. That is exactly how water has
  always worked, and changing it would change every lake and every sea in every save.
- So there is a **new block** instead. The **Waterfall Spout** pours a column of water straight down from
  its underside — **only** down. The fall never spreads sideways, and the cell it lands in does not spread
  either, so you get a waterfall and not a puddle that eats your build. Hang it over an edge with open air
  beneath it; mine the block under the fall or the spout itself and the column dries up. Placed flat on
  solid ground it tells you so.
- It survives a reload: the column comes back as a waterfall, not as a flood.

### 🚪 Double doors that meet in the middle (#1729)

- Two doors placed side by side both swung the same way, which looks wrong for what is obviously one wide
  doorway. Now the game notices the pair by itself and hangs the right-hand leaf on the far post, so the
  two halves swing **apart** — a proper double door.
- It keeps up with your building: put a door next to an existing one and it becomes a pair on the spot,
  take one away and the other goes back to a single door. Three in a row pair at the end, sliding doors
  and mismatched pairs stay as they are, and doors on different floors or on opposite sides of a wall are
  left alone.

### 🧱 Checking your own walls, and lava that explains itself (#1727 #1728)

- **`/basewalls` is open to base owners now.** It answers the one question a builder cannot answer by
  walking the perimeter — *is there a gap somewhere, or is my compound simply bigger than the 48-block
  reach?* — and it used to be admin-only. It names your core, its exact position, and where the ring is
  open. It only ever reports bases **you** own.
- **Water that reaches lava now says what happened.** Placing water on lava by hand always explained
  itself, but a flood that found a lava trench on its own said nothing: the trench went dark, lava still
  glowed under the new rock, and it looked like the game had stacked a block on top of your lava. It had
  not — only the cells the water actually touched turn to rock. Now the game says so.

### 🆘 Nobody stays stuck (#1708 #1709 #1710)

- **Sealed inside your own ship?** There is a rescue for that now. Building yourself into your own hull
  used to leave you with no way out at all — the block rescue cannot see ship hulls, and the ship rescue
  needed two of them around you.
- **The rescue no longer freezes you in place.** Being dug out could leave the player hovering, frozen and
  unable to move: the rescue fired again every second and re-armed the short settle pause faster than it
  could ever run out. It fires once now, and lets go.
- **Your own blocks under a parked ship stay yours.** The guard that stops you mining the ground out from
  under a landed ship protected *every* block beneath it, including the floor you laid yourself — and told
  you a wooden door was ship hull while it did it.

### ☁️ Hosted worlds in the browser stay up (#1704 #1705 #1706 #1707)

- One hosted world died within seconds of every single start and was restarted over two thousand times in
  eighteen hours. The save itself was fine — loading it just needed briefly more room than the world was
  given, and the world was killed for space it was about to hand back. It now loads with room to spare.
- **A world that cannot start no longer restarts forever.** The keep-awake pass hammered every dead world
  every 30 seconds with no back-off and no giving up; now it waits longer between attempts and stops.
- **A world no longer dies on a busy port.** Claiming its network port got exactly one attempt, so losing
  a momentary race with a world that had just shut down killed it outright. It retries now.

### 🌿 Plants and animals: a read-through (#1715 #1716 #1717 #1718 #1719 #1720 #1721 #1722 #1723 #1724)

We measured the plant and animal generators against a full audit. Most of what it found had already been
fixed over the summer; here is the rest.

- **Biomes grow their own plants.** A world's plant roster only ever looked at the planet type, so a desert
  strip on a forest world drew from a thinned-down pool. Every biome now contributes its own plants.
  **New worlds only.**
- **Crops keep their own colour.** Plants you farm yourself were taking the world's plant tint, so your
  field came out the wrong colour for what you planted.
- **Calmer, better-placed animals.** A herd used to check only one spot for water and lava before it
  settled, so members could appear in places nothing should stand in. Spawn checks now look at the real
  world, herds check where each animal is actually going, and the game counts wild animals rather than your
  tame companions when it decides what to spawn next.
- Plus internal tidying with no visible effect: one shared list of tall plants, one shared world-seed
  formula, and a caching fix at the world seam.

### ✨ Smaller things (#1711 #1712)

- Cave creatures rest on the cave floor, not inside the rock above them (#1711).
- The scan panel no longer cuts off its fourth line (#1712).

### 🎓 Credits

- **Paul and Noa join the school-club block** in the README and the in-game Credits, in all 14 languages —
  Paul for the club's second wave of browser reports (#1708, #1709, #1713), Noa for testing one computer-room
  PC after another so the club knew which machines run the game.

## [2026.9.4] — 2026-09-08

The living-world release. Animals finally **walk** instead of sliding along the ground: every creature has
jointed legs now, with knees, ankles and feet that stay planted where they were set down, a stride that
matches how fast the body is actually moving, wings that fold at a wrist, tails and necks that ripple, fins
for the swimmers, and a jaw that opens when they call. They lie down to sleep, they blink, and they watch
you. And the landscape is finished: **terrain generation 3** rolls the last forty-odd landforms the world
builder never had — seamounts and icebergs, glaciers as real bodies of ice with crevasses and ice caves,
coral atolls and blue holes, meandering rivers with oxbow lakes, dripstone caves, slot canyons, nunataks —
plus **two new blocks** and **three new kinds of planet**. Water you dig and fill yourself now counts as
real water for everyone, lava burns whatever steps into it, and the sentry post finally defends you against
animals as well. **Lyxette** sent two more rounds of reports and drove most of the fixes below — thank you! 🙏

ℹ️ **Compatibility:** the network protocol stays at version 5, saves migrate unchanged. Every new landform,
block and planet type reaches **new worlds only** — a world you already built in keeps exactly the terrain
it has, down to the block.

### 🐾 Animals that really walk (#1674)

- **No more sliding.** A leg used to be a single box swinging at a speed that had nothing to do with the
  distance the body covered, so every animal in the game skated across the ground. The stride is now tied
  to the walking speed, which means a planted foot stays where it was put down while the body travels over
  it — the way a real animal moves.
- **Legs with knees and feet.** Hip, thigh, knee, shin and foot, with front legs folding back and hind legs
  forward (a four-legged animal whose knees all bend the same way reads as a table), and the sole staying
  flat on the ground. Legs sit at the body's real width instead of the middle of the belly, and they spread
  across the whole torso, so a long or a broad species is built the way it looks.
- **Six ways of walking**, picked from leg count, size and speed — a walk, a trot, a bound, the insect
  tripod, the wave a many-legged creature runs down its side, and a paddle — and the change from one to the
  next fades instead of popping. A giant's slow, heavy stride now simply falls out of how big it is.
- **Feet find the ground.** Each foot targets a real block, so legs follow slopes, steps and ledges instead
  of standing on one invisible plane, and the body leans with the ground it stands on.
- **Wings, tails, necks, trunks and tentacles move.** A wing folds at the wrist, back along the flank
  instead of flipping over the back; tails, necks, trunks and tentacles are chains now, so the motion
  travels outward as a wave — and a grazed titan bends its whole neck instead of nodding a head on a pole.
- **A face.** The jaw opens on every call and snaps on a bite (the voices have been coming out of sealed
  heads since they were added), animals blink, follow you with their eyes, lie down to sleep, and flick
  ears, swat tails and shift their weight when they have been standing around a while.
- **Fins.** Legless swimmers grow pectoral, tail and dorsal fins that beat as they swim and fold flat when
  they are washed ashore. Existing worlds keep exactly the species they had.
- **Distant animals cost less.** Nearby creatures animate in full, far ones less often, and the ones you
  cannot see at all stop animating entirely while still moving about their business.

### 🏔️ Terrain generation 3 — the landform package (#1688 #1689 #1690 #1691 #1692 #1693 #1694 #1695)

A landform audit measured the world builder against 84 real-world landforms and found 26 missing and 15
half-done. New worlds now roll them all.

- **Rock and desert:** slot canyons, arêtes and tooth rows, rock gates and mountain halls, desert pavement,
  petrified dunes, rainbow strata, labyrinths, stone forests, barchan dunes, frost polygons, obsidian
  fields and lava flows with glowing pockets (#1689 #1691).
- **Underground:** dripstone caves with stalactites and stalagmites, karst cathedrals, and rivers that run
  underground on karst worlds (#1688 #1690).
- **Rivers and wetlands:** rivers that meander, with oxbow lakes left behind, deltas and floodplains at the
  mouth, drowned river valleys, floating mats of plants, peat bogs and thaw ponds (#1692).
- **Coast and sea floor:** sea arches and blowholes, tidal islands you can walk to at low water, lagoons
  and atolls of coral rock, reef fields, blue holes, submarine canyons and deep trenches, and seamounts
  rising out of the deep (#1693 #1688).
- **Ice:** glaciers are real volumes of ice now, with crevasses, icefalls, moraines, ice caves and glacier
  gates; ice sheets carry nunataks — bare peaks poking through — and there are hanging valleys and
  icebergs adrift (#1694 #1688).
- **Two new blocks** to mine and build with, **peat** and **coral rock**, and **three new kinds of planet**:
  a coral sea, an ice cap and river lowlands (#1695).
- All of it is tied to the world's terrain generation number, so **existing worlds are untouched** — every
  old world still generates block for block the way it always did (#1688).

### 💧 Built water is real water — and fire burns everybody (#1697 #1698 #1700 #1701)

- **Animals no longer walk across a moat you dug yourself.** A player built a wide water trench around a
  spaceport and watched the attacking creatures stroll over the surface of it. Water the world was born
  with counted as water; water you place did not — so the animals were still walking on the ground that
  used to be there before you dug. Now they stop at the bank of any water, wade through the shallow kind,
  and a flying animal settles above the surface of a pool instead of falling asleep under it (#1697).
- **Lava and fire burn everybody now, not just you.** Animals, robbers and Guardian machines burn exactly
  as you do — a fire moat is a real defence, not only a wall. Tame companions never burn, creatures that
  live in lava are at home in it, and on a peaceful world nothing burns at all (#1700).
- **You can fight in the water.** Shooting at anything while swimming — or at anything swimming — always
  answered "no clear line of fire", because water blocked sight completely. Water now dims the view instead
  of ending it: a few blocks of it are see-through, a whole lake still hides what is behind it (#1698).
- **A wide water surface looks like one surface.** Big flat water read as a grid of blocks with hard edges,
  and a trench that changed width could ripple in one spot and lie still in the next. Both are smoothed
  out (#1701).

### 🛡️ Your sentry post defends you against animals too (#1699)

- It used to shoot only machines and robbers, while the game's own advice said to keep one for the fliers
  and cave animals that walls do not stop. Now it answers those as well, and never a tame animal. Put one
  down outside your base zone and it says so straight away; scanning a post shows how far it shoots and how
  close to a base core it has to stand.

### ⛏️ A tool that will not break a block says which one would (#1686)

- Aiming the starter drill at a machine block used to produce "Your current tool cannot mine this block."
  and nothing else — never which tool would work, never before the swing. Fifteen blocks gate this way, so
  the first wall a new player meets had no visible way through. Now the refusal names the tool
  ("Needs: Titanium Drill"), **every scan of a gated block carries a "Needs:" line** whether or not the
  tool in hand already clears it, and VEGA explains the whole idea once, the first time you are turned
  away. None of the rules changed — only what the game tells you about them.

### 🚀 Hyperjumps, landing pads and the compass (#1677 #1678 #1679 #1680 #1681 #1682 #1683 #1684)

- **A hyperjump from the cockpit really takes you to the new system.** Jumping between stars while flying
  left the old system's planets in the flight view: the landing list still offered the planets you had come
  from, and picking one jumped you straight back. The flight view rebuilds itself on arrival now, and the
  star chart reaches you before the flight does (#1677).
- **Two ships can no longer be parked on the same landing spot.** A player landed at position 1 and found a
  trader's ship standing inside their own, with no way out. Parking a ship now checks the ground itself
  instead of trusting the booking: an arriving ship takes the next free spot, a trader that finds the spot
  taken keeps flying, and a pilot who jumps between stars no longer carries the landing spot of the world
  they left (#1678 #1679).
- **A visiting trader takes its ship with it when it leaves.** Its parked hull could be left standing on a
  spot already reported as free, and a trader that never touched down could take an unrelated character out
  of the world with it (#1680).
- **Anyone caught inside a parked hull is set down beside it.** The rescue only knew about blocks, not about
  ships, so a player wedged between two hulls was teleported back into the same spot every second (#1681).
- **The compass points at your ship again.** The ship is marked by an arrow on the rim of the dial that
  points the way to it and stays readable however far away it is — the small square inside the dial keeps
  showing how close you are getting (#1682).
- Closing the feedback window no longer risks an error while a text field still has the cursor (#1683), and
  a planet's crashed wreck is pinned to where it was built, like every other structure, so its repair plan
  can never drift away from the hull lying in the world (#1684).
## [2026.9.3] — 2026-09-06

The landscape release. Every new world you create from now on rolls its own landscape — dune seas next to
badlands, fjord coasts under mountain country, glacier valleys, impact basins full of water, rock bridges,
hidden geodes, oases in the desert — and there are **eight new kinds of planet**, six new ancient relics
and dozens of small things to stumble over. **Existing worlds keep exactly the terrain they have.** Space
grew too: a new galaxy starts with twelve star systems, the flight chart shows every star, wrecks really
drift out there, and distances are in kilometres. The HUD has a new look, the view is wider, shade no
longer looks like a cave, and the speeder stays on land and comes back when you call it. **Lyxette** sent
his eighth and ninth rounds of reports and **ahmdkaml** contributed a first code fix — thank you both! 🙏

ℹ️ **Compatibility:** the network protocol stays at version 5, saves migrate unchanged. New landscapes,
volcanoes and ocean-landing rules reach **new worlds only** — nothing moves under a base you already built.

### 🏔️ New worlds: the landscape package (#1644 #1645 #1646 #1647 #1648 #1649 #1631 #1657)

- **Every new world rolls its own relief.** A planet type used to have one landscape; now a new world
  mixes one to three landscape styles as regions, with its own hill spacing, biomes that shape the ground,
  and rare whole-planet shapes (tilted, stepped, an equatorial ridge). Seven new styles join in, from
  island archipelagos and fjordlands to chalk downs and shattered rift country (#1645).
- **New kinds of mountains, holes and hidden places:** shield volcanoes, water-filled impact basins,
  U-valleys, yardang ridges, drumlins, granite domes, star dunes, mud volcanoes, sinkhole chains, maars,
  mushroom rocks, glacier tongues; rock bridges, wave-cut ledges and snow cornices; crystal geodes,
  underground lakes and layered strata beneath the surface (#1646).
- **Water where it was missing, and the ground tells its story:** marshes with reeds, oases with palms,
  hot springs, caldera lakes, maars, salt playas and glacial tarns; scree on steep slopes, ash around
  volcanoes, dry riverbeds, banded sandstone, moss on warm wet rock. **Five new blocks** to mine and build
  with: moss stone, tar, bone, sandstone and scree (#1647).
- **Things you meet every hundred blocks:** fallen logs, termite mounds, cairns, bone piles, ice boulders,
  coral, crystal clusters, meteorites, tar pools, and small ruins with the odd data cache; **seven new tree
  kinds** (baobab, mangrove, bamboo, saguaro, willow, mushroom and crystal trees) and giant ferns, crystals
  and cacti (#1648).
- **Eight new planet types** — red deserts, boreal forests, archipelagos, glacier worlds, meadows, ash seas
  with basalt continents, dust bowls and frozen seas — and **six new ancient relics**: a stone bridge, a
  watchtower, a tomb, a ziggurat, a fallen colossus and an aqueduct (#1649). The world-options page fits
  all 29 planet types again (#1657).
- **Volcanoes on every world with a lava core**, and volcanoes under the sea rise as smoking islands (#1631).
- Every new world carries a *terrain generation* number in its save, so all of this reaches new worlds
  only; existing worlds are byte-identical (#1644).

### 🏝️ Landing on ocean worlds (#1618 #1619 #1620 #1621 #1622 #1665)

- Landing pads now search in every direction for real land, and further on ocean worlds. Where only deep
  water remains, the pad raises a proper island — a level top, a gentle beach, a natural outline, some
  grass. Only shallow water still parks the ship on the seabed, and those pads are blue on the approach
  map with the depth written next to them. Your first landing prefers dry ground. **New worlds only**;
  older saves keep their pads exactly where they are.

### 🌌 Space: a bigger galaxy, a chart of every star, wrecks to salvage (#1615 #1616 #1617 #1603 #1604 #1605 #1599 #1600 #1601 #1664 #1663 #1638 #1584 #1582)

- **More stars.** A Normal galaxy starts with 12 star systems instead of 8 (Small 6, Large 20, Huge 32);
  Growing worlds start at 12 too, and dedicated servers default to 12. Existing saves keep their galaxy
  (#1615 #1616 #1617).
- **The flight chart has a Hyperspace tab** (M while flying, LB/RB on a pad): the whole galaxy as stars in
  their true colours, visited systems named, unvisited ones a **?**, the relay lanes drawn between them.
  Click a star to read about it and hyperjump straight from the chart. The finale system sits out past
  the frontier (#1603 #1604 #1605).
- **Kilometres and roomier systems.** Radar and chart say "830 km" instead of "83 m"; planets, moons and
  asteroids sit half as far apart again, so a system reads as a family rather than a huddle. The hop to
  the next planet takes a little longer (#1599 #1600 #1601).
- **Wrecks in space are real now.** Every wreck the travel screen has listed drifts in its system as a
  hull you can fly to, read on approach and cut apart with the mining laser for plating, cable, metal and
  data fragments (#1664). **Distant asteroids stay findable**: never smaller than a dot, named on the radar
  rim, and VEGA explains chart waypoints once (#1663).
- **Three space fixes from Lyxette:** a system you jumped into but never landed in can be jumped to again
  (#1638); a ship you switched into launches into the orbit it is really on, not your home system's
  (#1584); and the starfield is no longer painted over far-side moons (#1582).

### 🖥️ HUD and view: a new look, a wider view, shade you can see in (#1623 #1624 #1625 #1626 #1627 #1628 #1636 #1589 #1590 #1591 #1594 #1597 #1585 #1608 #1609 #1610 #1611 #1612)

- **The HUD's new look:** crisp text at any size, holographic panels, rings and bars with a soft glow,
  icons on the vitals rows, a hologram glow that glitches when you take damage (Medium graphics and up),
  and motion — ghost-trail bars, rolling numbers, toasts that slide in, a boot-up when you enter a world.
  Nothing moved on screen; the reduced-motion setting is honoured; the browser keeps its flat overlay and
  the glow runs on older tablets too (#1623–#1628 #1636).
- **A wider view.** First person now looks through 80° instead of the narrow 60° it silently used, with a
  50–100° *Field of view* setting under Controls and a held tool that keeps its size (#1589 #1590 #1591).
- **The compass explains itself:** "Ship 114 m" and "Waypoint 138 m" instead of bare numbers, a rotating
  **N** that marks north (the old ▲ only meant "ahead"), a VEGA tip when you wander far from your ship, and
  a Codex paragraph on finding your way (#1594 #1597). Hull and shield rows show value and maximum, so a
  fresh shield generator no longer looks dead while landed (#1585).
- **Shade is shade, not a cave.** The ground under trees and overhangs was lit like a cave; it now stays
  daylight with sun spots through the leaves, corners are less crushed, orange and red suns light the
  ground as well as a yellow one, and shadows fade out instead of ending in a hard line (#1608–#1612).

### 🛵 Speeder and boat (#1660 #1661 #1662 #1668 #1669 #1670 #1671)

- **The speeder stays on land**: it hovers reliably again, stops at the shore, hops free when stuck, and a
  wet driver is set back on dry ground (#1660).
- **A vehicle is never lost.** X at your landed ship's cockpit or console packs every speeder and boat left
  on this world back into your inventory; with no free slot it is parked beside the ship with a marker and
  the distance. The seat frees on respawn, and the HUD tells you where the vehicle is (#1661 #1668).
- **Parked vehicles are solid from every side** and you can stand on them; getting off puts you on firm
  ground beside the hull, or in the water if you leave a boat mid-lake (#1662 #1669 #1671).
- **"Board (E) · Pack up (X)" on screen** next to your own vehicle, with the right buttons on pad and touch (#1670).

### 🏘️ Ship, settlements and small fixes (#1586 #1658 #1659 #1583 #1634)

- **The shield is topped up after a repair** — once the hull is whole, the shield fills at once instead of
  waiting for the next flight. Contributed by **ahmdkaml** (#1586, PR #1606). 🙏
- **Settlers never make their home in water**, and trees are cleared out of village and station footprints
  (#1658 #1659).
- **The ground is solid when you drop fast** — collision is prepared ahead of a fast descent (#1583).
- **N continues a VEGA line right after the chat closes**, no click into the world needed (#1634).

### 🔩 Under the hood (#1642 #1640 #1641 #1652)

- The report inbox shows one conversation per report again — the two halves of a report no longer open
  separate threads (#1642). Two streaming tests wrap at the world's longitude seam so main stays green
  (#1640 #1641 #1652), and the world-generation golden test compares block names instead of ids.

## [2026.9.2] — 2026-09-05

The tune-up release. Nothing new to build or discover this time — instead the whole game went in for
service. We measured where the time really went, then fixed it, piece by piece: the game now draws
**three to four times as many frames per second** on the same computer, the small stutters while
walking are almost gone, hosted worlds idle quietly instead of churning, and a busy world sends far
less data to your screen. Nothing looks or sounds different — it is simply smoother, on the desktop
and in the browser. On top of that, **Lyxette** sent his seventh round of reports from his space
station, and every one of them is fixed here too. Thank you, Lyxette! 🙏

⚠️ **Compatibility:** the network protocol version moves to **5** (#1533 #1534 #1535). Updated servers
turn away older game versions at join with a clear "protocol mismatch" message — update the game
(desktop installs update themselves; the browser version is always current). Saves migrate unchanged.

### 🎓 Credits

- **Christopher Korb (K&K Multimedia) joins the school-club block** in the README and the in-game Credits,
  in all 14 languages — for the IT support behind the club.

### 🚀 Smoother on your screen (#1511–#1529 #1550–#1556)

- **Walking is smooth** (#1528 #1529 #1550 #1555). The tiny freezes every few seconds while you
  explore — the game tidying up memory behind the terrain — are almost gone. Standing still, they do not
  happen at all.
- **Less work per frame** (#1517–#1521). Lights, shadows, physics and screen effects now do only what
  you can actually see. The first rain, the first sunrise or a change of graphics preset no longer
  stutters, because the game prepares its shaders while the loading screen is up.
- **The sky and the jetpack got cheaper** (#1511 #1513). Stars and nebulae switch off by day when they
  are invisible anyway, and the jetpack's flames are two steady jets instead of a shower of sparks
  created anew every frame.
- **A quieter HUD** (#1512 #1516 #1552 #1554). Hints, the radar, the instruments and the outlined
  texts only redraw when something on them actually changed.
- **Less memory, quicker into the world** (#1522–#1525). Game content is loaded once per session
  instead of once per world, the block textures are shared between menu, editors and world, and the
  browser only re-packs your save when something changed.
- **Small savings everywhere** (#1514 #1551 #1553 #1556): weather and finale overlays cost nothing while
  they are not showing, creature materials no longer pile up over a long session, and the ground scatter
  and creature voices are generated without leaving litter behind.

### 🖥️ A calmer server (#1502–#1510 #1526 #1527 #1530 #1536)

- **The home pad no longer keeps the server busy** (#1502). Every world's home pad sits right on the
  map seam, and the server mistook everything across that seam for "far away" — so while you stood at the
  pad it threw out and rebuilt the terrain around you every ten seconds. Fixed; a resting server now
  rests.
- **Terrain is generated several times faster** (#1526 #1527). The pieces stacked above each other share
  their work, and trees, mushrooms and geysers are only computed where they can land. The worlds come out
  exactly as before — a new safety net checks that on every change (#1503).
- **Lakes, fires and snow no longer flood the database** (#1505 #1506). A breached lake used to save every
  single cell on its own; the steps now save in one go.
- **Only what changed goes out** (#1530). Other players' positions are sent only when they moved,
  creature lists once per tick instead of several times, and far-away villagers stand still instead of
  pathfinding for nobody.
- **Streaming and idling are smarter** (#1507–#1510 #1536): a view that is fully sent is not re-scanned
  every tick, plants regrow on a one-second clock, and the server is tuned for a small container.
- **For operators** (#1504): an optional log shows where the tick time goes.

### 📡 Leaner network — protocol 5 (#1531–#1535)

- **Creature and villager lists are a third of their size** (#1533), and inventory updates no longer
  re-send the unchanged blueprint list (#1535).
- **Terrain travels on its own lane** (#1534). Player positions no longer wait behind a lost piece of
  terrain — on a shaky Wi-Fi, other avatars and creatures stop stuttering when the world hiccups.
- **The browser game keeps its memory** (#1531 #1532). Singleplayer in the browser and the connection to
  hosted worlds copy each message once instead of three times — good news for tablets, where memory is
  what ends a session.

### 🛰️ Lyxette round 7 — stations, teleporter pads, ship repair, hyperjumps (#1558–#1568)

- **Your station's west wing is part of the station again** (#1558). One step west of the original core
  counted as thousands of blocks away: the suit floated, the air stopped and "drifted too far — pulled
  back to the pad" fired every second. Stations keep their own coordinates now.
- **Air and gravity follow the whole build** (#1559). Everything you built inside before the last update
  is folded into the station on boarding, doors count towards the hull, halls up to 64 000 cells breathe,
  and an oversized hall says so instead of blaming a hole in the hull.
- **Teleporter pads work after a station visit** (#1560). Leaving a station, respawning at home or being
  recovered to the ship dropped the pads, beacons, bases and map markers from your screen until the next
  landing — the pad kept glowing but ignored E. All of them come back now, and a pad shows "Press E:
  Transporter".
- **Repair your ship with R** (#1561). Stand at the cockpit or the ship console and press R; the panel on
  the right greys out and tells you what is still missing, and it is up to date after every landing.
- **Stow blocks in the ship's hold and set up a stone crate** (#1562). "Stow all" and the crate filter
  refused building blocks; the station container no longer vanishes after you leave.
- **The factory terminal says what it is** (#1563): decoration for your own halls — only the terminal of
  a found factory produces.
- **Bug reports carry your system info** (#1564): OS, CPU, RAM, GPU and driver, plus whether the last
  session ended without a clean shutdown; the manual explains what to send after a blue screen. A memory
  leak in the item-drop bundles is fixed.
- **Hyperjumps arrive with a name** (#1565 #1566 #1567). The HUD, the orbit view and the F1 form named
  the system you had left; landing on the arrival planet set you down on the OLD planet's terrain; and the
  world stopped simulating while you cruised the new system. All three fixed, and bug-report snapshots
  now name the body you are really at.
- **No sunburn above your own station** (#1568). Floating past the gravity box no longer applies the
  spacewalk heat.

### 🔧 Playtest fixes (#1577 #1579 #1580)

- **Water shows its bed again** (#1577). At Medium and above the water had turned milky and opaque —
  a side effect of the screen-effect savings above. You can see to the bottom again.
- **No more error lines when a ship is built** (#1579 #1580), and the weather now notes every change of
  rain or snow in the log, so a "no rain in this thunderstorm" report can be traced next time.

### 🛠️ For developers

- **A Development-build switch and an allocation report** (#1537) — the tools that found the savings
  above; what was measured and rejected is documented in #1536.

## [2026.9.1] — 2026-09-03

The school-club release. On 2 September the game-development club at the Kurfürst-Balduin
Realschule plus in Trier West had its first evening — and the kids did exactly what we asked: they
played, and then they told us honestly what was wrong. **Ben, Marie and Nikita** are the first club
members in the Credits; their reports are behind the landing, ocean, scanner and camera fixes below.
Right beside them, once again, **Lyxette** — our most diligent tester by a wide margin — sent in
two rounds of reports from his own space station and his walled base: **more than twenty issues in
two days**, and every single one of them is fixed here. Thank you both, club and Lyxette. 🙏

Protocol stays 3, saves migrate — including stations you built before this update.

### 🎓 Credits — the school game club

- **The club has its own credit block** (#1468 #1499) — *School club "Building Games with AI"* (Schul-AG „Spiele
  entwickeln mit KI“) — in the README and the in-game Credits screen in all 14 languages, directly
  above the community contributors. **Ben, Marie and Nikita** open it: their first club day produced
  the reports behind #1453–#1456, #1459 and #1462.

### 🎒 School playtest — landing safely, oceans, launching, the first lesson (#1448–#1450 #1453–#1456 #1458–#1464)

- **Landing keeps your feet on the deck** (#1450). The parked ships and the ground now arrive before
  you do, so a landing — or stepping into your ship — no longer drops you through the floor.
- **Beaming to a beacon no longer puts you in the floor** (#1449). You arrive two clear blocks above the
  pad, the ground under it is sent ahead, and the game waits for the real floor before it lets go.
- **The heal tank no longer freezes you for eight seconds in the browser** (#1462). A short
  "Stabilising position…" line explains the one-second wait that remains.
- **Ocean worlds get beaches** (#1453). Where a landing pad would sit in open sea, roughly three in
  five now rise on a small sand islet — a dry beach with a gentle slope into the water. The rest keep
  the dry seabed shaft, and the **approach map and world map now say "underwater · seabed"** for
  those pads (#1454), so nobody is surprised by walls of water.
- **E at the cockpit asks "Launch into space?"** (#1455). The only way off a planet used to be a
  button at the top of the map. Confirm with the button, E or Enter; "Not yet" opens the map as before.
  VEGA explains a seabed landing the first time it happens, and a first dive gets a swimming hint.
- **VEGA's tutorial runs in creative worlds too** (#1461). A creative world hands out every blueprint at
  once, which used to read as "a veteran save" — a school browser session never heard a single lesson.
- **Titans can be scanned** (#1458). The scanner only aimed at a creature's feet, which a ten-block
  titan never offered while you looked at its flank. It now hits the same body the attacks do, and the
  "LMB: scan" prompt only appears when there is something to read.
- **No more see-through slits at block edges** (#1459). Beside a torch, lantern, ladder, plant or
  leaf block a thin line of daylight showed along the edge of the wall. Gone.
- **The bed says what it does** (#1456). Aiming at a bed or heal tank shows "E: set home spawn ·
  heals slowly nearby"; the crew quarters no longer promise "sleep to skip time". All 14 languages.
- **Cameras stop at walls** (#1460). The third-person and chase cameras pull in instead of clipping
  into geometry, and the stuck-in-block guard also checks head height and blocks placed beside you.
- **The painted hand updates at once** (#1464) when you edit the arm painting or suit colours.
- **Updates no longer hang on "not responding"** (#1448). The restart into the updater happens off
  the main loop and the game quits itself, after a running singleplayer world has been saved.
- **Far less memory when returning to the main menu** (#1463) — the spike that could end a long
  browser session with an out-of-memory at the menu is an eighth of what it was.

### ☀️ Brighter days (#1457)

- **Worlds read brighter by day** (#1457). "The worlds feel dark and oppressive even at noon" — the
  club's browser verdict. Overcast skies dim the day less (swamp, ashen and fungal worlds, which
  never clear, no longer live in permanent dusk), shaded block faces get a touch more light, the
  vignette and extra contrast are eased, the browser's Low and Potato presets use a gentler colour
  finish, and the **brightness slider sits at the top of the graphics settings**.

### 🛰️ Your own space station — Lyxette's rounds 5 and 6 (#1469–#1478 #1480–#1489 #1493)

Lyxette commissioned a station from his own ship, built it out, walked its edge — and found
everything that was still missing. Player stations are now a proper place to live:

- **Drawn once, and it stays** (#1469 #1470). A station with a built hull no longer also shows the
  generic spinning placeholder, and the hull survives your next landing instead of vanishing until
  the next restart.
- **Your station is only in its own orbit** (#1480). It used to appear as a dockable contact in every
  orbit of the star system — floating in the next moon's rings at the wrong coordinates.
- **Stations built before this update are found again** (#1493). A station deployed by a ship that
  had never landed anywhere was keyed by its planet's *type*; those rows are re-keyed on first load.
- **What you build inside stays built** (#1481). Every block placed or mined aboard is written back
  into the station and persisted — a restart no longer resets your rebuilt interior. Doors built
  inside stay doors and count as airtight. (Blocks mined *before* this update come back once.)
- **The spawn never carves into your build** (#1493). Where you appear aboard is judged after the
  station is restored; if that spot is blocked, you appear at the nearest free cell instead of the
  game cutting a hole into your wall every start.
- **Sealed rooms have air** (#1473). A station breathes only inside a pocket enclosed by airtight
  blocks (glass counts), doors and the core. A hole means helmet on, with a one-time warning; a force
  field plugs it. The HUD shows "(station life support)" while you are sealed in.
- **Nobody falls off the edge for ever** (#1485). Step over the rim while building and the suit now
  floats — jump rises, crouch sinks, you drift to a stop and float back to the deck or build the
  outer hull from outside. Drift far enough away and the station pulls you back to the pad.
- **Crew on demand** (#1472 #1487). The two filler civilians appear only around a built vendor or
  mission board — and the post is staffed only while that room is sealed and breathable; a message
  tells you when it is not.
- **Windows show something** (#1474). The host planet fills the view at eye level, with a moon and
  a sibling world for the other walls.
- **A few smaller things**: station numbering no longer collides after a restart (#1478); "falling"
  while standing on the deck now writes a diagnostic line we can act on (#1488); tint, glow and shape
  of interior blocks are visible from a spacewalk (#1493).

### 🧱 Bases — walls that hold, wildlife kept out (#1451 #1452 #1482 #1483 #1495)

- **No wild animals within 24 blocks of a base core** (#1451) — a plain guarantee for every base,
  no wall needed. Contributed by **ahmdkaml** — thank you! The base-core text and the codex now name
  this rule first and keep the wall-ring rule for larger yards (#1495).
- **Walls stop the walking robots** (#1482). A walker used to stroll straight through a wall seven
  blocks high. Walkers now climb two blocks at most, drones hover over three, and a wall of four or
  more stops the scan-drones too.
- **`/basewalls` tells you why animals got in** (#1452). Lyxette had elephants on his walled pad.
  The new admin command names the nearest base core, reads your yard as sealed, enclosed or open,
  and lists the rules — which the base-core text, VEGA's hint and the codex now state honestly:
  walls at least two high and closed at feet level, an open wooden door is a gap while slide and
  energy doors always count, unloaded neighbouring areas read as open, cave dwellers ignore walls.
- **Torches burn in base air** (#1483). A sealed base room on an airless world refused a torch;
  breathable base air now counts as atmosphere.
- **`/creatures`** (#1489) lists every animal within 48 blocks with where it stands and whether it
  is on the ground — the tool that found the walking-robot bug.

### 📦 Cargo, salvage, codex, controls (#1471 #1475–#1477 #1484 #1486)

- **Cargo tiers explain themselves** (#1471). Tier I says "+24", and the Modules tab reads
  "72 slots = 48 + 24 · tier 1 of 3 · next: II (+32)". The German remove button is "Entfernen".
- **Space salvage is lossless** (#1475). Ore that does not fit floats at the rock, survives leaving
  and returning, and a ship without a tractor beam collects it by flying through.
- **The codex lists every ore per planet type** with its start depth — and says plainly when a
  type has no rare metals (#1476). The tractor beam's range comes from its module stat now (#1477).
- **No more accidental discards** (#1484). The inventory stops moving under your click when a
  message or the contact list refreshes, the list keeps its scroll position, the discard confirm
  names the item, and suit gear gets a Keep / Throw-away choice.
- **Sneak lets you look over the edge** (#1486). The edge-stop leaves your eye past the rim, so you
  can build the outer face of a wall from above without stepping off.

### 🙏 Thanks

- **Lyxette** — two rounds of reports in two days, more than twenty issues, every one reproducible:
  the whole station chapter, the base walls, the robots, the inventory, the sneak edge.
- **Ben, Marie and Nikita** from the school club — first evening, first reports, first Credits entry.
- **ahmdkaml** for the base-core spawn guarantee (#1451), his first code contribution.
- Everyone who pressed F1 on the desktop — the updater, beacon and menu-memory fixes came from your reports.

## [2026.8.26] — 2026-09-01

The headroom release. The last release made browser play on a tablet *smooth* — but tablets with
little memory could still crash right after the loading screen, because the browser simply wouldn't
give the game the memory it asked for. This release is all about fixing that: in the browser the
game now **needs noticeably less memory**, it **keeps track** of how much it uses (so crashes can
finally be diagnosed right on the device), and if a device really can't manage, it **says so
kindly** — with a clear, translated message instead of a wall of developer text. Playing on desktop
is completely unchanged.

Protocol stays 3, saves migrate.

### 📉 Less memory needed on tablets (#1436 #1437 #1438 #1440)

- **The world no longer piles up in memory (#1438)**: on phones and tablets the game now keeps only
  as much of the world loaded as your view distance actually shows. Before, terrain you had
  travelled past quietly stayed in memory far beyond what you could see — the main reason long
  sessions ran out. Raise the view distance and you get the wider horizon back; desktop is
  untouched.
- **The right amount of memory from the start (#1437)**: the game now reserves its working memory in
  one go at startup instead of growing it in dozens of small steps during the critical
  loading phase — exactly the moment weak devices used to give up.
- **Leaner networking (#1440)**: messages between game and server are processed with far fewer
  detours, which means less memory churn every single tick — especially noticeable in browser
  singleplayer.
- **Memory tracking (#1436)**: the game page now records how much memory is in use and remembers the
  peak — the foundation for the friendly crash messages below.

### 📦 A smaller download — measured, not guessed (#1442 #1443)

- **The browser version got smaller (#1443)** — a safe trim with no effect on how the game runs.
- **A much bigger trim was tested and rejected (#1442)**: it would have cut the download by a third,
  but a real in-game measurement showed it made the game three times slower — so it doesn't ship.
  The performance test rig now runs directly in the browser, so future decisions like this one can
  be measured instead of guessed.

### 🛟 Friendly messages when memory runs out (#1445)

- **A heads-up before it goes wrong**: on devices with little memory, the game now warns you before
  it even loads — "your device has little memory, close other tabs and apps" — with a **Start
  anyway** button.
- **Clear words instead of cryptic errors**: if the browser can't provide enough memory at startup,
  or the game runs out mid-session, you now see a plain, friendly message telling you what to do
  (close tabs, restart the browser, reload) instead of a developer stack trace. Translated into all
  14 languages the game speaks — and the measured memory peak is shown right in the panel, so a
  crash can be reported without any cables or debugging tools.

## [2026.8.25] — 2026-08-31

The tablet release. Browser play on a mid-range tablet (the house Galaxy Tab A8) stuttered from the
intro on, controls felt sluggish, and leaving the ship popped a fatal-looking browser modal for an
audio hiccup the game fully recovers from. This release gives the WebGL build a real **mobile
profile**: the device is classified by GPU family, the guess is corrected by ~15 s of real frame-time
measurement, touch behaviour is live from the first menu, and mobile budgets keep the world ticking
smoothly — while desktop browsers are never stripped down. The guiding principle throughout: touch
detection and performance tiering are separate concerns.

The rest came out of Justus' latest playtest — the first-person hand finally wears your painted arm
design (and no longer renders pitch black), the bare hand throws a real straight punch instead of
showing the clipped-open forearm, and landing on another world no longer leaves a stale door floating
in mid-air. Plus a hosting cleanup: WorldHost leaked ~1 GB of Docker volumes per world wake.

Protocol stays 3, saves migrate. Operators: the **worldhost image must be redeployed** for the
volume-leak fix (#1414).

### 📱 Tablet & browser — mobile profile, auto quality, touch from frame one (#1419 #1420 #1421 #1422 #1423 #1424 #1425 #1430 #1431 #1432)

- **The fatal-looking audio modal is gone** (#1419). Under memory pressure a tablet browser can fail
  to decode a music track ("EncodingError: unable to decode audio data"); the game already falls back
  to synth music, but Unity's JS error handler turned it into an "An error occurred running the Unity
  content" modal. The template now swallows exactly that error to the console — matching Chrome's,
  Firefox's *and* Safari's wording (#1431), at both interception points (alert override +
  `unhandledrejection`).
- **DPR and canvas guards** (#1420): the devicePixelRatio-1 cap now also fires for multi-touch
  coarse-pointer devices (iPadOS reports a desktop UA), while touch-screen laptops keep native DPR;
  `ApplyWindowMode` no-ops on WebGL — the template owns the canvas size.
- **The shell respects your preset** (#1421): the intro cinematic and menu background no longer force
  High post-processing and full-resolution SSAO on Low/Potato devices; Medium and up keep the High
  cinematic look.
- **Touch from frame one** (#1422): a touch latches at AppShell level and rescales the live
  EventSystem's tap-vs-drag threshold, so the menus behave touch-sized before any world is entered.
- **Auto quality calibration** (#1423): a new `BrowserDevice` start guess by GPU family (Mali /
  Adreno / PowerVR; "Apple GPU" + touch) and a new `AutoQualityCalibrator` that samples shell frame
  times for ~15 s and steps the auto-managed preset one notch per session; choosing a preset manually
  ends auto-management for good. Windows-on-ARM laptops and Chromebooks with mobile GPU names are no
  longer misclassified as tablets — the mobile branch requires touch support, and a Direct3D renderer
  string always classifies as desktop (#1432).
- **Mobile budgets** (#1424): WebGL Low means render scale 0.8 with HDR off; mobile first-run defaults
  are view distance 3 and synth music; and mobile skips the 45-second track prefetch (each decoded
  track is ≈ 80 MB of PCM).
- **Browser singleplayer smoothness** (#1425): the embedded server is capped at 2 ticks per frame
  with a 3 ms chunk-generation budget on mobile, and the prologue camera's terrain raymarch is cached
  across 3 frames. A review fix made that cache actually revalidate (#1430) — an int-overflow
  sentinel had silently disabled the prologue camera's terrain safety net on **every** platform.

### 👊 First-person hand and doors — playtest fixes (#1427 #1428 #1429)

- The first-person hand shows your painted arm design and no longer renders as a black silhouette —
  the viewmodel never received the appearance editor's arm painting and its materials lacked the
  avatar's ambient lift, so dark suit colours sank to pure black. (#1427)
- The first-person arm no longer looks cut off at the back when punching: the camera near plane
  clipped the forearm open and the generic tool jab swung that end into view; the bare hand now
  throws a straight punch of its own. (#1428)
- Landing on another body no longer leaves a stale door floating in mid-air while your ship's hatch
  goes doorless — door ids restart per world and the client recycled an old door object for the
  ship's hatch id; doors are now dropped on every world change and rebuilt when their record moved,
  and respawns restock the door list. (#1429)

### 🧹 Hosting (#1414)

- WorldHost leaked ~1 GB of anonymous Docker volumes per world wake — the image declared `/app/clients`
  + `/app/webgl` as VOLUMEs, every start downloaded the client installers into one, and `docker rm`
  ran without `-v`. Now `rm -v`, `BBS_FETCH_CLIENT=0` for hosted instances, and only saves + config
  are VOLUMEs; the VPS was pruned from 121 GB to 18 GB and a weekly prune guards the host. (#1414)

### 📄 Project

- The CLA gained a patent-termination clause and a moral-rights waiver and now names German governing
  law. Contributors are asked to re-sign on their next PR. (#1416)
- The README's localization row now says what is actually needed: all 14 locales are key-complete —
  contributions wanted are native-speaker polish, not missing keys. (#1418)

## [2026.8.24] — 2026-08-30

The drafting-table release. The three build editors — ship, station, town — stopped being empty
rooms with a palette. **Load** now lists every built-in ship and every built-in station and town
template next to your own designs, so you start from the game's Scout or a real outpost instead of
a blank grid; the station and town editors can **generate** a procedural layout for any tier and seed
and hand it to you as editable cells; the blocks you place wear their **real textures** instead of
flat colour; and a new **colossal** station tier sits above huge. Underneath, six things that made
the editors hard to use at all — palette rows the height of a wall, a double scrollbar, WASD typing
into the name box, a menu planet left behind in every editor, no wheel zoom, a grid you could not see.

The other half is the **gamepad**. Eight menu screens were walkable with a pad in theory and not in
practice: the crafting search box swallowed the stick, the slot pie could not be navigated, text
fields never showed focus, long lists scrolled the cursor out of the frame, and nothing told you what
the buttons did. Every one of those is fixed, the selection wears a cyan frame and clicks, LB/RB step
through the tabs, the right stick scrolls any pane, and the pause menu finally has a controller route.
Plus the loading spinners that orbited their own corner, an update download that shows its percentage,
credits that no longer vanish at the bottom, and two report-inbox repairs for the operator side.

Protocol stays 3, saves migrate. Operators: the **ReportHost image must be redeployed** for the inbox
fixes (#1378, #1380).

### 🏗️ Build editors — start from a real ship or template, real textures, procedural layouts, colossal (#1394 #1395 #1396 #1397 #1398 #1399 #1400 #1401 #1402)

- **Load lists the built-in designs** (#1394, #1395). The ship, station and town editors' LOAD button
  only knew your own exports. It is now a shared, scrollable picker with sections: every built-in ship
  with a layout, the built-in station and settlement templates, your usercontent templates and your
  export bundles — each row with size and cell count. Loading fills the room and the form, frames the
  camera and asks first when something is already placed.
- **A built-in template loads as a copy** (`<key>_2`, with a hint) (#1396): usercontent is *added* to the
  pool, so saving under the original key would only have cloned it.
- **The ship's interior is an explicit frame** (#1397): width / height / length are three steppers with a
  translucent cyan frame instead of the bounding box of every placed cell — the server treats those three
  numbers as the cabin; wings and engines sit outside it. The interior origin now sits at (8, 0, 8) in the
  room, so the negative-x/z exterior cells every shipped layout has can be represented.
- **Palettes gained the missing blocks** (#1398): console (ship), NPC and greenhouse (station), chest and
  data terminal (settlement); both loaders report skipped cells instead of dropping them silently.
- **Merging keeps what you did not touch** (#1399): `merge_ship.py` preserves `startModules` (the editor
  exports the loaded definition's list), `merge_structure.py` keeps `legacyPool` / `planetTypes` by
  starting from the existing entry; both replace in place. The settlement form carries `planetTypes`.
- **Real block textures in the room** (#1400): each block face gets its atlas tile, and the editor's
  vertex-colour shader multiplies an optional texture into the colour — face shading, dye and glow still
  apply, and every mesh without texture coordinates (creatures, doors …) renders as before. Stations,
  markers and non-block elements stay flat. Shaped cells map their geometry's unit tile into the atlas.
- **Generate** (#1401): the station and town editors run the game's own `StationGenerator` /
  `SettlementGenerator` on the client for the chosen tier and seed (Reroll; villages get a surface-block
  field) and load the result as editable cells — markers first, so a block never displaces the vendor.
  Palettes gained the marker ids the generators emit (spawn, sliding and hinged doors; greenhouse for
  settlements). A test guards every tier × three seeds against the 128³ room and the palette.
- **Colossal tier + size hints** (#1402): a colossal station tier above huge, and a "Procedural: …" line
  under the tier stepper reads the generators' own layout tables so you know what a tier produces.
- Locales: 29 keys EN/DE, the 12 community locales machine-topped-up. Docs: USER_MANUAL,
  SHIP_TYPE_EDITOR, STATION_SETTLEMENT_EDITOR.

### 🧰 Build editors — palette rows, scrollbar, typing guard, orphaned planet, wheel zoom, visible grid (#1386 #1387 #1388 #1389 #1390 #1391 #1393)

- **Palette rows were 100 units tall** (#1386): `UiKit.ScrollList` lays out without controlling child
  height, so every row and header sat at the RectTransform default. Rows and headers now set their size.
- **The trade dialog showed two scrollbars** (#1387): `UiKit.ScrollList` attaches its own auto-hide bar;
  the dialog's extra call is gone.
- **Typing a name moved the camera** (#1388): WASD / QE / Space / Ctrl / R / F are skipped while a text
  field is focused.
- **A menu planet floated in every editor** (#1389): the start-screen planet and moon were parented outside
  the backdrop root and survived its teardown. They travel with it now.
- **Wheel zoom and framing** (#1390): the mouse wheel dollies along the view (Shift ×3), the opening view
  frames the room, and **F** re-frames it — shared `EditorSceneKit` for all three editors.
- **A grid you can see** (#1391): one mipmapped procedural grid texture (minor line per cell, major every
  eight) replaces 258 sub-pixel cube lines, and the placement ghost is shared by both editors — the station
  and town editors finally show the target cell.
- The build-room hint line names wheel zoom and F in all 14 locales (#1393; ru/uk also spell out "middle
  button" for remove so it no longer collides with the wheel entry).

### 🎮 Gamepad — the menus are actually navigable now (#1404 #1405 #1406 #1407 #1408 #1409 #1410 #1411)

- **The crafting search box trapped the pad** (#1404). It was the one text field built by hand instead of
  through `UiKit.AddInput`, so it lacked the bridge that keeps a field deactivated while a pad is in hand:
  landing on it killed the stick, and because the game then read "typing", **(B)** and **Start** stopped
  working too. It now goes through the shared builder like every other field.
- **The slot-action pie (R3) could not be navigated** (#1405). Two causes: its four wedges are concentric
  rects told apart by rotation only, which uGUI's automatic navigation cannot score — the selection never
  left "Swap" — and a HUD button the mouse had clicked earlier stayed selected for ever, so the pie never
  claimed the pad at all and the stick drove an invisible cursor. The wedges are now wired as an explicit
  ring (a dimmed wedge falls through to its opposite), pop-ups clear a stale selection on open, and the
  selected wedge lifts to cyan.
- **VEGA lines can be dismissed on a pad** — they always could, on the button Unity calls "Back": the game
  now names it **View**, which is what is printed on every Xbox pad since the One (the hint reads
  "Continue · View"; Share on PlayStation, − on Nintendo). Likewise the menu button is now called **Menu**
  (☰, right of the Xbox logo) instead of "Start" — a player reading "Start" reached for the Xbox-logo button,
  which Windows' Game Bar owns, and found no way into the menus.
- **Text fields showed no focus at all** (#1406): a runtime-built `InputField` has no `targetGraphic`, so
  its tint never changed. Fields now light up like buttons — which is how you find the name box.
- **The selection scrolls into view** (#1407): moving down a long list (crafting, settings, the Codex …)
  now scrolls the pane so the highlighted row stays inside the frame.
- **A hint strip along the bottom** of every pad-navigable screen says what the buttons do — "(A) choose ·
  (B) back", "type" on a text field, plus the screen's own extras — in the glyph set you picked (#1408).
- **LB / RB step through the in-game menu's tabs** (#1409), landing the cursor on the new tab.
- **The selection wears a cyan frame and moving it clicks** (#1410) — on a wall of inventory tiles the old
  tint-only highlight was invisible, and the stick moved the cursor in silence.
- **Scrollbars left the navigation graph** (#1411): the stick can no longer park the cursor on an 8 px bar.
- **The right stick (and the d-pad) scroll any pane** — credits, What's new, a story page, the settings
  list. Text-only screens hold nothing the stick can select, so a pad could not read past the first
  screenful; the hint strip names "RS scroll" whenever a screen has something to scroll.
- **The pause menu is reachable on a pad.** Esc was keyboard-only and every stock pad button is spoken for,
  so Resume / Settings / Quit had no controller route at all. The Start screen's top strip now carries a
  **Pause menu** button, the dialog is stick-navigable, and **(B)** resumes.

### 📬 Report inbox — "mark done" and delete cover both rows of a report (#1380)

- **Marking a report done or deleting it always left one row behind.** The admin list shows the two rows
  every in-game F1 report produces (client-direct + the server's `/bump` snapshot) as one report, but the
  buttons acted on the one row you had opened: the other half stayed `new` — a lone row under the status
  filter — or survived a delete under its `Bump [world]: …` title. Even without clicking, a follow-up
  question or a player's answer moved only the keyed half. Status changes and deletes now cover the pair
  (detail page and `PATCH` / `DELETE /api/reports/{id}` alike — the buttons say "both rows", the API answer
  lists the `reportIds` changed), the reply-driven flips are mirrored onto the other half, and pairs left
  triaged apart settle on their most advanced state once at startup. Operators: redeploy the ReportHost image.

### 🌀 Spinners spin in place, the update download shows its progress, the credits scroll to the end (#1382 #1383 #1384)

- **Every loading spinner orbited its own corner** instead of turning in place — `Place()` pivots at the
  top-left and `Rotate()` turns around the pivot. The spinner is re-pivoted to its centre; the update notice,
  online status, manage-world and report dialogs all inherit the fix. (#1382)
- **The update download reports progress**: the notice reads "Downloading update… 2026.8.24 · 42 %" with a
  thin bar underneath, and the settings screen's status line carries the same percentage. Velopack's
  progress callback writes a volatile int from its download thread; the UI polls it per frame. (#1383)
- **Credits vanished when scrolled to the bottom**: the text's rect was only viewport-tall while its glyphs
  overflowed below, and `RectMask2D` culls by rect — past the first page, everything was culled. The rect
  now spans the whole scroll content. (#1384)

### 📬 Report inbox — the screenshot half of a pair shows the pair's conversation (#1378)

- **Opening a report from the admin list showed an empty conversation** although the developers had answered.
  The list links each pair to its richer half — the server's `/bump` row with the screenshot — and for reports
  filed before the reply channel that half carries no reply key (the #1359 repair blanks name-derived keys on
  purpose), so its page said "no in-game reply possible" while the answers sat on the client row behind the
  small `+1` link. Whichever half you open now, the page shows the pair's one thread and says where it lives;
  the reply form, `POST /admin/report/{id}/reply` and `POST /api/reports/{id}/replies` all write to the half
  that carries the key (the API answer names it as `reportId`), so an answer is never stored where no game
  can read it. Operators: redeploy the ReportHost image.

## [2026.8.23] — 2026-08-29

The menagerie release. Animals stopped sliding along the ground and started **moving like animals**:
a derived motion class per species — walker, crawler, flier, hoverer, swimmer — and real vertical
physics underneath it. Walkers jump a one-block ledge the way you do, crawlers and giants haul
themselves over without leaving the ground, two blocks is a wall, a drop is a fall with a terminal
speed, birds land to rest and take off when disturbed, hoverers never touch down at all. Nothing was
re-rolled, so every species in your world kept its identity — it just learned how it moves.

The other half of the release is a **conversation**. Since #618 you could send us a report with F1;
now we can answer it, in the game, in the world you sent it from — with a follow-up question if we
need one, and a "Fixed in version …" once the fix has shipped. And because a report should not need
an account to exist, the browser portal grew a **Play now** button: a name, one click, singleplayer
in the browser, no account, no hosted world.

Underneath both: **Lyxette's round 3.** Fifteen more reports from his singleplayer world — the compass
across the world seam, a ship blip that outlived the world it belonged to, crouching that stopped half
a block early, drop packets that hung in the air, wildlife spawning inside his walls, a ship that
parked in his own paved landing pad, water and lava you could not even aim at. All fifteen are in.
On top of that a full audit of everything merged this week (three rounds, ~35 further points), the
Guardian machines out of flat black and into grey circuit plating, and one long-standing oddity finally
explained: every cockpit canopy in the game was being rendered as **water**.

Protocol stays 3, saves migrate. Operators: the **ReportHost image must be redeployed** for the reply
channel, and the WorldHost image for the portal's solo entry.

### 🐾 Creatures move like animals — motion classes and real vertical physics (#1331, #1332, #1333, #1334)

- **Every species now has a motion class** — Walker, Crawler, Flier, Hoverer or Swimmer — derived from
  what the species already is, with no generator roll, so no creature in an existing world changed
  identity. The scan readout names the class.
- **Gravity, jumps and landings replace the old Y snap.** Until now a land animal was simply pinned to
  the surface height under it: no gravity, no jump, no landing. A pure vertical-motion state machine
  drives all of it now. A walker *jumps* a one-block ledge like the player does (launching before the
  step, not after it); a crawler or a giant hauls itself over the same step without leaving the ground;
  two blocks is a wall for both. Step off an edge and it is a real fall.
- **Fliers land.** A bird comes down to rest and to sleep, and takes off again when something disturbs
  it. **Hoverers never come down.** An amphibian swaps its class at the waterline. A winged land walker
  bounds in flat arcs instead of gliding.
- The client integrates the jump arc locally from additive network fields and runs a per-class animator —
  wings fold on the ground, legs tuck in flight, a landing squashes, a crawler undulates.
- Two long-standing gates fell out of the work: the water gate read the generator's pond *under* a real
  floor, so fauna was walled out of any platform built over water; and the swept body check sampled
  up-steps at the low Y, so land fauna could never climb a one-block step at all.

### 💬 The developers can answer your F1 report inside the game (#1327, #1328, #1329)

- **Every report now has a reply thread.** An answer shows up as a HUD line plus a window with the conversation
  and "Fixed in version …" once the fix shipped; when the developers ask a follow-up question, the same window lets you answer right
  there (up to three answers per report). The game only asks for replies while it remembers a report you sent
  in the last 90 days — a game that never sent feedback contacts nothing. Works on desktop, on play.bbts.de and
  in the glitch.fun arcade (where answers follow your Glitch install across releases). Operators get a
  conversation view + reply form on the ReportHost detail page and `POST /api/reports/{id}/replies` for scripts;
  reports sent by older game versions are answerable too (the reply key is derived from the stored player id).
- **A second answer on the same report shows up too (#1351).** Once you had acknowledged a reply, a later
  answer or follow-up question on that report stayed hidden until the next world restart; the game now
  tracks the individual replies it has shown, so every new one opens the window again.

### 🕹️ Play solo in the browser without an account (#1321, #1322, #1323)

- **Portal landing page:** play.blocksbeyondthestars.de now leads with a player-name field and **"▶ Play
  now"** — singleplayer in the browser, no account, no hosted world, no instance to wake. The account cards
  and the "playing with friends" steps follow below; *My worlds* links the same solo entry (also in its
  "no world yet" state). The name is remembered in the browser and handed to the game, because the browser
  world keys its player on it. All fourteen portal languages.
- **WebGL menu on a bare `/play` page:** Singleplayer comes first and the dead *Play* button (it could
  only dial 127.0.0.1) is gone; *Connect to a server…* stays as the manual fallback. Portal deep-links and
  glitch.fun keep their layouts.
- **No more silent "Explorer":** a `?singleplayer=1` start that knows no name first looks at the world it
  is about to restore — a world with exactly one player belongs to that player (second device, Glitch
  cloud save) and is adopted — and otherwise asks once, *"What is your name?"*. A deep-linked
  `player_name` is now persisted like a typed one, and the menu prefills its name field from the saved
  world when the settings are empty.
- **Docs:** README, user manual and the hosted-worlds notes no longer claim browser play is "online only".
- **The name lookup no longer eats the cloud save (#1355).** On glitch.fun the deep-linked start peeked at
  the cloud world to adopt its player name, and that peek marked the cloud version as "already synced" —
  so the boot right behind it fell back to the older local world. The peek is side-effect free now; the
  boot receives the newer cloud copy again.

### 🌊 Aim at water and lava — and blocks that fall (#1310, #1316, #1319)

- **A fluid is a thing you can point at.** Aiming stops at a water or lava cell you enter from outside it,
  as long as you hold something placeable or a fluid-capable tool (a tier-3 drill) — so you can finally fill
  a hole, cap a lava vent or scoop a fluid cell instead of the crosshair sailing straight through to the rock
  behind. A ray that *starts* inside a fluid still passes through, so swimming is unchanged.
- **Lava flows at half speed.** It now sits out every other fluid step, so a breached vent gives you time to
  react instead of racing you; the water quench still fires the moment lava wakes.
- **Sand, ash and snow fall.** Granular blocks settle instantly through air and sink one cell per step through
  a fluid (replacing it). They are only woken by something that actually happened — a block mined or placed,
  a blaster shot, a doused fire, a retracting fluid, or another falling block — so nothing churns in the
  background. Carved shapes survive the fall, dye, glow and paint travel with the block, ship interiors are
  untouched, and a block will not drop on a player standing in the landing cell: it waits.

### 🧱 Walled base areas keep the wildlife out (#1315)

- **Build a wall around your yard and the wildlife stays outside it.** Within a founded base's reach the
  server floods inward from the boundary of the base box through everything an animal could walk through
  (a shut door counts as a wall); anything the flood never reaches is enclosed, and no ground-bound species
  spawns there. Fliers, cave dwellers and hostile machines are deliberately not gated — a wall is not a roof
  and a fence does not stop a Guardian.
- The rule is told where you actually read it: in the base core's description, in VEGA's hint when you found
  a base, and in the Codex base article (EN + DE).
- **A sliding gate is a wall even while it stands open for you** (#1358): a proximity door opens only for
  players and closes on its own, so standing at your own gate does not let anything in.
- **Land animals around a base in a valley again** (#1347): the first version of the fill read natural terrain
  as masonry, so no land animal spawned in any hollow within 48 blocks of a founded base. The fill walks the
  terrain the way an animal does now — one block up or down is a step, two is a wall — so only real walls fence.
- The fence check works across the world's north–south seam, and the fill is refreshed when something changes
  inside the base box rather than on every spawn attempt (#1367).

### 🦌 Fauna respects what you built (#1320, #1314, #1325)

- **Nothing sleeps inside your wall any more** (#1320). A sleeping animal re-checks the cells its body occupies
  every tick and steps aside to the nearest clear spot — or despawns if it is boxed in completely. The ground
  probe demands a large species' real collision height in headroom and scans ±24 cells for actual ground before
  falling back to the terrain noise, and the "don't spawn in the parked ship" guard grows with the footprint of
  big animals, in every path that can move one (spawn, step, steer, push-out, placement sweep).
- **Nothing spawns inside a sealed room** (#1314). One reject list now covers the herd leader and every member
  of the herd, ending with the sealed-room check — so a herd cannot squeeze in behind its leader either.
- **No more monoculture** (#1325). Each species gets a share of the live creature cap (40 %, at least 3), herds
  spawn partially against it, a biome with fewer than two eligible species skips the native pass instead of
  filling the world with the one it has, and a species over its share sheds its farthest out-of-sight members.
- **An awake animal walled in by a block steps out** (#1357): only sleepers used to re-check their body cells,
  so a cathemeral grazer built into a wall stood in it for good. Every creature checks every two seconds now,
  and at once when a block is placed into it.

### 📦 Drops land, creature loot expires, and the hold says where the ore went (#1311, #1312, #1317)

- **A drop packet falls.** A drop that appeared in mid-air (a kill over a ravine, a block mined out from under
  itself) now falls up to 32 cells to the first cell with something solid or a fluid under it, instead of hanging
  where it was born. A packet created inside solid rock still surfaces upward first.
- **Creature loot has a lifetime.** Overflow from a kill spills as a loot packet that expires after five minutes
  — aged only while somebody is actually on the world, and checkpointed every 30 s so a quit does not reset the
  clock. Loot and mining packets never merge and have their own caps; **mining overflow stays immortal**, exactly
  as promised in #853.
- **The hold says where the ore went.** Banked asteroid ore and tractored salvage now raise one throttled,
  server-localized "+n Item → backpack / cargo hold" toast (EN + DE) instead of vanishing silently into storage.
- **Fresh creature loot no longer expires with an old bundle** (#1350): a kill next to an almost-expired packet
  merged into it and vanished with it seconds later; the merge restarts the five-minute clock.
- **A kill over a meadow leaves the loot in the grass, on the ground** — not floating a cell above it — and a
  quit or shutdown save writes every expiring packet's exact age (up to 30 s of ageing used to be lost) (#1367).

### 🛬 Touchdown on the real ground over a landing pad (#1318)

- **A ship no longer parks inside your own floor.** A 75-seed probe found no entombed pad spawn from generated
  terrain — pads are nudged flat and levelled to the median height. What the median ignored were the *real blocks
  a player built over the pad*: Lyxette paved his landing site, and ship and spawn ended up inside his own floor
  until the rescue dug him out. The pad surface is now the median raised over whatever really stands on the
  footprint (up to 8 cells) and never lowered, and every path uses it — ship placement, both pad spawns, the
  new-player spawn and the rescue fallback.
- **The dug-out rescue is readable.** The "we dug you out" / "we caught your fall" notice is mirrored into chat
  as plain localized text; the HUD toast has no lifetime and the next message simply overwrote it. It announces
  itself once per entombment rather than every second when the pad is walled in too (#1367).
- **`/tp pad N` lands on top of a paved pad**, and a months-old save no longer parks its ship on its own ghost
  hull for one session (#1367).

### 🧭 Compass wrap, stale ship blip, crouch edge, honest repair panel (#1307, #1308, #1309, #1313)

- **The compass honours the world's wrap** (#1307): across a longitude/latitude seam every blip — ship, waypoint,
  beacons, markers — flipped its bearing and the distance line jumped by a whole circumference (">3000 m" to a ship a
  few blocks away). Every marker is now measured against the same nearest-copy position all other world objects use.
- **No stale ship blip** (#1308): after leaving for a new world the compass kept pointing at the previous landing site,
  because nothing ever cleared the old placement. A world change clears it; a real placement re-arrives right after.
- **The ship blip survives dying** (#1346): a death in space, inside the ship or on another body respawned you
  at the heal tank without the HUD ship marker, distance, map marker and thermal blob — the client clears the
  marker on every world reset since #1308 and the two death-respawn paths never re-sent the placement.
- **Crouching reaches the edge** (#1309): sneaking stopped half a block before a drop, in the middle of the last block
  — building an outer wall face from its top needed scaffolding. The sneak probe is now a short look ahead plus this
  frame's step, so the capsule overhangs the edge the way sneaking does in every voxel builder.
- **An honest repair panel** (#1313): one missing hull cell on a full hull raised a "SHIP REPAIR" panel with a full
  Hull 100/100 bar and no word about what was wrong. With the hull full the panel now leads with the breach count and
  hides the bar; the bar and its numbers only appear while the hull itself is short. The missing cells are outlined on
  the parked ship in hologram blue while the panel is up, so you can walk straight to the holes (#1368).

### 🤖 The Guardian machines show their circuits (#1337, #1338)

- **Robots, scan-drones, space drones and UFOs are grey circuit-plated armour, not black silhouettes.**
  The planet robot and its hovering scan-drone rendered as an 8–18 % black shape (a flat 0.13 tint under the
  lit shader) and the space drone / UFO used the black `carbon` coal tile without the ambient lift the planet
  entities have had since #711 — hard to see against dark ground, caves and the night sky, and grimmer than the
  story needs. All of them now wear one new `enemy_robot` tile (#1338): dark-grey bolted panels with etched
  circuit-board traces, coarse enough to survive thin limbs, no lights. The glowing **red eyes, dome and threat
  lights stay** — red is still the Guardian signal (#601). The finale cruiser puts the same plating on its dark
  spine and engine blocks so the gauntlet reads as one machine family; its pale iron hull is unchanged.
- The tile carries its own brightness (the entity loaders do not lift tiles the way creatures do), so it was
  desaturated and lifted before bundling; without the tile the same greys render flat. The unused pre-retheme
  `enemy_hide` tile is gone. Lore docs no longer call the machines "black".

### 🪟 Cockpit glass is glass again — no more wobble on the canopy (#1372, #1373, #1374)

- **Every ship's cockpit canopy was being rendered as water.** A clear pane had a slow rippling warp on it,
  identical from inside and outside, and you could not really see through it. The clear-glass tile shipped with
  a fully transparent alpha channel — the image model answered "perfectly clear glass" with a see-through PNG —
  and the block shader reads a see-through tile as *"this face is water"*. So the canopy ran the whole water
  path: animated refraction, screen-space reflections, and an opaque final composite. Clear glass is now picked
  out of that branch explicitly, the tile ships opaque, and a test keeps block tiles from acquiring stray alpha.
- **Fire is flame-shaped again.** Fire's tile carries a real cutout, so it fell into the same water branch and
  came out as an opaque, warping square. Emissive blocks now take the energy-field path and keep their own
  silhouette.
- **Dyed glass and force fields no longer bob.** The water wave displacement read a dyed pane's blue channel as
  a wave height, so a blue-dyed pane physically sagged and oscillated. The displacement is gated on real water.

### ⏸️ The feedback dialog holds the world too (#1330)

- **F1 (F2 in the browser) now pauses like the Esc menu.** The player feedback dialog froze your controls
  but not the world: hunger kept draining, night kept falling and creatures kept hunting while you typed a
  bug report. Opening it now asks the server for the same hold the pause menu uses — in singleplayer the
  world stops right there (and saves, as every hold does); with others joined it only counts as "this
  player is in a menu" until everyone else is too (#973). Closing the form — Esc, Cancel or the auto-close
  after a successful send — lets the world run again. The screenshot is still taken before the hold, so it
  shows live play.
- Under the hood the Esc menu and the dialog share one `WorldHoldIntent` (intent, release and the 15 s
  keep-alive the server sweeps dead clients by), so the rule has exactly one copy — and a unit test.
- **F1 and Esc in the same frame no longer leave a stuck dialog** that held the world with no key able to
  close it (#1368).

### 🌊 Outline, held drill and placement ghost agree with the click on water and lava (#1353)

- **What you highlight is what you hit.** Since water and lava became aimable, the click stopped at a fluid
  but the selection box, the held drill and the slab/stair ghost still marched through it: aiming at lava
  with a mining beam showed no box (or one on the rock behind), a diamond drill held on lava never finished
  the cell (its second hit went to the rock behind), and a held slab showed no ghost over water. All three
  now ask for the same fluid-aware target as the click — and the tool check reads the definition of the
  fluid actually under the crosshair (water and lava separately) instead of assuming lava stands for both.
- **Doors and torches are no longer offered on water or lava** (#1368). The server refused a door in any fluid
  cell and a torch in water; the crosshair now skips those cells with such an item in hand instead of bouncing
  a reject toast.

### 📬 One F1 report, one inbox row — and answers that actually arrive (#1359)

- **The report inbox no longer lists every F1 report twice.** Each in-game report reaches the inbox on two
  paths by design (straight from the game, and as the server's rich `/bump` snapshot with the screenshot), and
  the admin list was meant to fold the pair into one row since #618 — but it compared a field the two halves
  never agreed on (the game sends the install token as its player id, the server the player name), so not one
  report ever paired. The list now recognises the halves by their shared reply key, or by player name for
  older builds.
- **A developer answer reaches you from either half.** The `/bump` snapshot now carries the same reply key as
  the direct upload, so an answer typed on the richer row (the one with the screenshot) arrives in-game like any
  other — before, it would have been stored under a key derived from your player name that your game never
  asks for. The inbox stops minting such name-derived keys for server rows (a public name must not unlock a
  thread) and clears the ones it had already made.

### 📮 Report inbox — polling for answers never blocks a real report (#1352)

- **A whole class behind one NAT can poll for developer answers and still send a bug report.** The reply poll
  shared the inbox's per-IP report limit (10/min), so 25 installs on one school network polling after world
  start ate the budget — and an F1 report from that network in the same minute was bounced (kept in the
  client's spool and re-sent later, but delayed). The reply routes now have their own per-install budget
  (`BBS_REPORTS_REPLY_PER_MINUTE`, 30/min per reply key); the per-IP limit guards report submission only.
  Operators: redeploy the ReportHost image.

### 📮 Report inbox leftovers — deleted reports are forgotten, the answer box stays, admin forms are guarded (#1369)

- **A report the developers deleted is no longer polled for three months.** The game asks the inbox about the
  reports it still remembers; the ones that are gone (deleted, expired, or filed by an older browser build under
  a key the game cannot read) are forgotten on the spot, and the polling stops once none are left.
- **The answer box no longer disappears when the developers re-file your report.** Whether you can answer now
  follows the conversation itself — the newest entry is a developer question you have not answered — instead of
  the report's status label, which an operator may change by hand.
- **The whole developer answer is readable** (#1368). The reply window used to cut a thread at 1,400 characters
  with no scrollbar and no hint; it now scrolls, however long the conversation gets, and shows developer and
  player text exactly as written (no stray `<b>` or `<color>` formatting from a tag someone typed). The HUD
  toast does the same.
- **Operators**: the admin forms carry a CSRF token (403 without it) and the JSON admin routes require a JSON
  content type; the detail page says "No in-game reply possible" for arcade reports filed before the reply
  channel existed (their reply key cannot match — answer those through the old channel). The ReportHost image
  also rebuilds when the shared reply-key code changes. Redeploy the ReportHost image.
- **Tooling**: `gen_textures.py` now applies the documented Guardian-plating post-process itself, so the tile can
  be regenerated reproducibly.

### 🌐 Portal — the French name field says what it means (#1354)

- **Locale text inside form attributes is encoded.** The solo-name field's placeholder *"Comment veux-tu qu'on
  t'appelle ?"* was pasted raw into a single-quoted attribute, so the French landing page showed a mangled
  field; the same pattern sat on the account, password, recovery-code and world-password fields. All of them
  go through a small attribute encoder now, and a test renders every portal page in all 14 languages and
  fails on the first attribute a translation breaks.
- **Browser solo entry** (#1368): the "What's your name?" prompt and the menu's name field are one and the same —
  Cancel no longer leaves the field empty while Singleplayer would have started with the name typed in the prompt;
  both cap at the server's 24-character limit so the name you keep is the name you play as; the prompt waits its
  turn behind the "What's new?" notes after an update instead of hiding under them; and the menu no longer
  re-reads the whole saved world on every rebuild just to find your name (a visible hitch with a large world).

### 🔒 Privacy page — what an in-game report stores, and how to have it deleted (#1329)

- The portal privacy page now describes the F1 (F2 in the browser) reports and the in-game reply channel in
  all 14 languages: what a report carries, that the reply key is a one-way hash of your installation (never
  your password or e-mail), that developer answers appear in the game and your typed answer is stored with
  the report, that reports stay until we delete them (no automatic expiry) and are not touched by deleting a
  portal account — and that an e-mail to the address on the page gets them removed.

### 🔧 Creature and physics polish from the week's audit (#1348, #1349, #1356, #1367)

- **Pets wait at a cliff** (#1348): a walker companion under a ledge it cannot jump hopped in place for as long
  as you stood above; a crawler companion levitated straight up the wall. Both now wait at the base (the leash
  still brings them along when you walk on); one-block steps are still taken.
- **Animals fall into a pit dug under them instead of rising through the ceiling** (#1349): the ground probe
  preferred the nearest floor in either direction, lifting a ground-floor animal onto the storey above.
- **No pop-out at the edge of view** (#1356): the crowding despawn shed animals 40 blocks out — in plain sight
  at larger view distances — and could remove a hunter mid-charge; it now respects the widest joined
  player's view distance and never sheds a creature that is hunting. The 70/110-block leash prune respects
  your view distance too (#1367).
- **Falling sand no longer rests on a tuft of grass, a torch or a flame** (#1367) — it crushes the prop (its drop
  lands on top of the settled block; a flame is put out) and falls on to the real ground. A doorway holds a
  falling block up like a player does; an animal the block lands on steps aside instead of being buried.
  **Weather snow that slid off a ledge still melts**, sand dropped on a thawing drift comes down with it, and a
  sand block you placed keeps your name after it has fallen (grief reports).
- **More creature physics** (#1367): a titan is no longer hauled onto a tree crown because of a tuft of grass in
  its column; a bird whose perch is dug away falls and takes off again; an animal never jumps into a low ceiling;
  falls have a terminal speed (no more 2.7-block snaps); walkers no longer step down onto lava; a swimmer beside
  a cliff overhang keeps swimming instead of steering out of its lake.
- **More still** (#1368): a winged giant no longer floats through its hop (the client uses the server's own
  ground-bird rule for the glide instead of "has wings"); a perched bird whose perch is dug away falls with its
  wings out, and the server reports the fall as such; and the per-creature animator lookup that ran every frame
  is done once.

### 🧪 Under the hood (#1362)

- The report-host test fixture no longer looks like an 80-second network stall. It was xunit's parallel queue,
  not I/O: one in-process ReportHost per test class, every request timed, and the loopback HTTP tests moved into
  a real-time-sensitive collection so the slow first Kestrel start stays off the fast-tier clock.
- **The browser build compiles again.** The WebGL report transport (#1339) parsed the inbox answer with
  `System.Text.Json`, which Unity's runtime does not ship; only the release-tag WebGL build compiles that file, so no
  PR build caught it. It reads the one field it needs with `JsonUtility` now (#1377).

## [2026.8.22] — 2026-08-26

The outfitter release — and, more than any release before it, **one player's release**. Between 25 and
26 August, **Lyxette** sent in four reports from his singleplayer world: nine bugs, a fall-through on a
beam pad, seven "why can I not see what my gear does?" observations and one honest question about lava
and water. That became 20 issues, and every single one of them is fixed or built in this release.

So: everything you carry finally says what it does. Suit gear has always worked from anywhere in the
backpack and nothing ever said so — now there is an **Inventory → Suit** tab that shows exactly which
passive gear is doing the work, and every piece of it ends its description with "Works while carried."
Ship modules stop pretending to be a build catalogue: fitted ones say **Fitted**, come first, are listed
per ship on the Fleet tab, and — new — can be **taken back out** at 50 % salvage. The crafting menu grows
a **Machines** tab so Blocks is blocks again, glass gets one rare, blueprint-gated **clear** exception
(and every cockpit's forward pane is made of it), water quenches lava on contact, your base core tells you
how much air it holds, and nobody stands inside anybody else any more.

Alongside Lyxette's twenty: the tech tree finally chains instead of standing in eight separate columns,
every workstation has at least three things to make, the game can run out of a portable folder, and a full
completeness audit of the deepening package closed seventeen more issues.

**Protocol stays 3** and saves migrate additively. This release adds **one new network message**
(uninstall a ship module, tag 234) and a few additive fields (a ship's fitted modules, the base core's air
counts) — an older client on a new server simply cannot remove modules and does not see the air readout.
Hosts: content data changes (blueprints, recipes, ship layouts, cargo module tiers) and two save-shape
rules move server-side (base settlers are keyed by base id and deduped on join; factory rosters are pinned
at first stamp), so update the server to hand out the new ladder.

### 🎒 Suit gear and ship modules you can actually see (#1270, #1271, #1268, #1269)

All four asked for by **Lyxette**.

- **Inventory → Suit.** A filter view of the backpack showing only suit gear (armour plates, oxygen tanks,
  thermal liners, scanners, the jetpack) — the gear keeps its normal slots, nothing is equipped or locked
  away. A status line sums it up: *Armour x % · Max. oxygen n · Insulation y %*, plus a one-line version on
  the Backpack tab. The four effects (armour stacks up to 0.75, best tank and best liner only, scan
  multiplier) now live in one shared `SuitEquipment` that client and server both read, so the number on the
  screen is the number the server uses. (#1270)
- **"Works while carried."** Twelve gear descriptions end with that sentence in all 14 languages, and the
  manual no longer claims the jetpack fires "if equipped" — there are no equip slots and never were. (#1271)
- **The HUD oxygen bar uses your real maximum.** It divided by a flat 100 regardless of the tank you were
  carrying. (#1271)
- **Ship modules: Fitted, and one place that says how much fits.** The Modules tab used to offer *Build* for
  a module already aboard (which the server then refused) and had no answer to "how much can this ship
  hold?". Now fitted modules come first with a **Fitted** badge, a fit summary explains the one-of-each rule
  and the salvage rate, and the **Fleet tab lists each hangar ship's fitted modules**. (#1268)
- **Uninstall with salvage.** Any non-mandatory module that is not part of the hull (workshop, medbay,
  quarters and the basic hold stay welded in) can be removed at the ship workshop for **50 % of its parts
  back**. A cargo expansion only comes out while the remaining hold still fits every stack — otherwise the
  button says so instead of eating your cargo. No transfer between ships yet. (#1269)

### 🔨 Building & crafting — a Machines tab, one clear glass, and lava that hardens (#1273, #1274, #1283, #1284)

All four from **Lyxette**'s reports as well.

- **A "Machines" crafting tab.** 21 device items (terminals, tanks, refiners, scanners, the sentry post and
  friends) moved out of Blocks into their own tab with its own icon. Factory housings, doors, lights, beds
  and the campfire stay under Blocks. (#1273)
- **`glass_clear` — the one exception to frosted glass.** Rarer and blueprint-gated (Production, 24
  knowledge): 2 glass + 1 polymer at the workshop makes 2 panes. It builds like glass — airtight, dyeable —
  but it is genuinely see-through (alpha 0.22, no frost) and it is not shapeable. Regular glass stays
  frosted by design. (#1274)
- **Every cockpit has a clear windscreen.** On all seven layout ships (and the box starter) the forward
  pane(s) — glass on or ahead of the cockpit row with nothing of the ship in front of it — are now
  `glass_clear`. Side and rear windows stay frosted, so the ship still reads as a ship from outside. (#1283)
- **Water quenches lava, from a bucket too.** Lyxette put a water block next to lava and watched the two
  sit there side by side forever: the #477 contact rule only ever fired for *flowing* fluid. Now lava
  hardens wherever water touches it — source lava to **obsidian**, flowing lava to **basalt** (his call) —
  on placement, on every woken cell, and where a lava tongue tries to flow in. Placed lava beside water
  hardens itself. (#1284)

### 🏠 Bases and the people in them (#1267, #1272)

Both from **Lyxette**, who could not find the sealed-room air system that had been in the game since #782.

- **The base core tells you how much air it holds.** Aiming at your own core shows *"Air: n cells in k
  sealed room(s)"* (or *"No sealed room yet"* with a hint), a **here: air** overlay, and the rename key. A
  VEGA once-hint fires when you found a core on a non-breathable world, door descriptions now say whether a
  hinge, slide or wooden door leaks, and there is a new Codex article, *Bases on Airless Worlds*. (#1267)
- **People keep their personal space.** NPCs nudge apart when they come closer than about 0.8 m to each
  other — settlers, traders, guards, standing NPCs included. Only creature flocks had separation before, so
  a settlement's residents used to stack into one another. (#1272)

### 🐞 Ten bugs from Lyxette's world (#1259 – #1266, #1275, #1276)

All played on v2026.8.21, Windows singleplayer:

- 🛏️ **Heal-tank head in the ceiling lamp.** Every layout ship put its heal tank *on* the medbay block, right
  under the #779 lamp — the starter was fine, the hauler was not. It now picks the walkway cell beside the
  medbay first. (#1259)
- 🚀 **Switching ships left the old hull/shield on the HUD** — the combat status was never re-sent. (#1260)
- 📦 **Cargo numbers were a lie, and there was no upgrade path.** `cargoSlots` in `ships.json` was dead data
  (the hold is the sum of the fitted modules), so the hauler advertised 96 and had 72. One number now
  (`StartCargoSlots`), plus two new tiers: **cargo_hold_2** (+32) and **cargo_hold_3** (+48) behind the
  matching expansions. (#1261)
- 👤 **Renaming a base spawned a duplicate settler** — the settler was keyed by a hash of the base *name*.
  Now keyed by the base id; existing saves are deduped on join. (#1262)
- 🔫 **A second weapon module was never selectable** — the space quick-bar stopped at the first one. Every
  fitted weapon gets its own entry now, labelled by module name. (#1263)
- 🧰 **Crates refused blocks.** They accepted only materials and components, so every placeable block
  bounced. (#1264)
- 🏭 **The Factory tab lit up but every craft failed** — the station gate accepted the craftable terminal
  *block* instead of the real factory terminal. (#1265)
- 🪟 **The glass tooltip promised a clear pane** for glass that is frosted by design. (Now there is a clear
  glass too — see #1274.) (#1266)
- 🛰️ **A fleet with one unreadable row silently dropped you back to ship one.** Ids are kept, a warning is
  logged and you get a *ship unavailable* notice. (#1275)
- ✨ **Beaming in could drop you through a one-block slab** whose chunk had not meshed yet — the settle
  release accepted any collider within 10 m; after a server floor snap the ground ray must now hit within
  1.6 m. (#1276)

### 🌱 Content — the tech tree chains up, every station has something to make (#1202, #1203)

- **Eight leaf blueprints now hang off a parent** instead of sitting in the tree unconnected (all
  cost-monotonic, nothing was removed), and three new research nodes were added whose unlock costs are
  material sinks in themselves: **Field kitchen** (10 knowledge), **Archaeology** (25) and **Bio-refining**
  (45). (#1202)
- **No more one-recipe workstations** — every station now offers at least three things. The campfire gets a
  kiln side (char wood → carbon, melt ice → water, boil salt, six torches from a log) and, behind Field
  kitchen, three real meals: **hearty stew**, **algae soup** and **mushroom skewer**. The algae tank refines
  (biofuel, plant fibre, polymer) and the detoxifier washes toxic berries edible, filters mud into water and
  turns mushroom parts into forage bait. Obsidian melts back into glass, ancient brick makes concrete and
  researchers buy rune stones — four items that previously had no use at all. (#1203)

### 💾 Portable data folder (#1285)

- An optional `portable_data_dir.txt` next to the game executable redirects the whole persistent-data root
  (settings, name token, singleplayer saves, user content, exports, spools, photos) to the folder it names
  — empty file = `userdata` next to the executable; relative paths anchor at the executable, `%ENV%` is
  expanded, `#` starts a comment. Without the file nothing changes; an unwritable target falls back to the
  default with a `Player.log` warning. Not for the browser build.

### 🔇 Moderation and map (#1290, #1293, #1294, #1295, #1296, #1297)

- **Mute from the Alliances tab** — every player row (Find players, Allies, Crew) carries a Mute/Unmute
  button; same list as Settings → Muted players and `/mute`. (#1290)
- **Shared map markers stay while their owner is offline** — the family meeting point no longer vanishes
  when the kid logs off; the list refreshes the moment an alliance forms or ends, a crew changes, or a
  player leaves the world (their pings go with them). (#1293)
- **Chat mutes survive a reconnect** — an automatic cool-down or an admin `/silence` is tied to the player,
  not the connection; `/unsilence` also works while the player is away. Still RAM-only. (#1294)
- **The chat screen catches social handles** — `@name` (3–32 characters) counts as personal information like
  phone numbers, e-mails and links: masked in Filtered, dropped in Safe. (#1296)
- **Feeding happens in person** — the companion must be on your world within six blocks; the Feed button
  greys out otherwise. (#1295)
- **Scouts at the gate need Bandits and Planet enemies** — with hostiles off the option is hidden and nobody
  comes. (#1297)

### 🔎 Completeness audit of the deepening package (#1287 – #1303)

A read-only audit of all 28 merged slices of epic #1197 — one reviewer per area over the implementing
commits, the issue acceptance bullets, a data cross-check and the tests — found four real bugs, a set of
unmet acceptance bullets, and test holes exactly where the bugs sat. This is the whole follow-up round:

- 🎮 **The pad reticle in pointer minigames was invisible** — the virtual cursor's disc was drawn at the
  corner for every position, so the nine pointer-driven arcade games were blind on a gamepad. (#1287)
- 🎮 **B / Esc in a minigame round no longer closes the whole Tab menu.** (#1288)
- ⌨️ **On-screen keyboard** masks password and PIN fields with bullets, accepts digits only in number fields,
  and hands focus back to the field it was opened from. (#1289)
- 📋 **SPS survey orders** — "travel to a system without a relay" now really excludes the system the order
  was taken in (the station's system was never resolved), and a chain step that is impossible on this world
  (no station with an open relay left to build on, hostiles off) is skipped instead of stalling the chain.
  (#1291)
- 🛡️ **Sentry kills count for the base owner** — a scout the sentry finishes still counts towards *Guard the
  homestead* and the base-defended tally; bandit and machine bounty steps progress too. (#1292)
- 🔧 **Disassembly** no longer turns campfire outputs (carbon, salt) back into wood or water, and an item that
  would salvage nothing is kept instead of vanishing. (#1298)
- 🏭 **Factory rosters are pinned** in the placement record at first stamp, so a growing recipe set only
  reaches factories stamped after the change; existing (and claimed) factories keep what they made. (#1299)
- ⚖️ **Factory balance** — `factory_diamond` takes 4 ore, `factory_light_alloy` 6 aluminium ore (never a
  better per-ore yield than the refinery route), and researchers pay 1 data fragment per uranium bar. (#1300)
- ⛵ **Boat** — "that isn't your boat" says *boat*, the ashore snap-back only returns you to a spot the boat
  was actually seen floating, and it arms the same post-teleport guard as other server moves. (#1301)
- 📖 **Docs** — `/report` works for browser guests, blocked chat lines do not ping the operator by
  themselves, voice is push-to-talk (listening on for LAN games, off on hosted worlds), and the manual links
  the parents page. (#1302)
- 🧪 **Tests** — every fix above carries its own, plus refill ×2 and "a haven keeps its raiders" (#1206), the
  validator problem string and the hostile-scan gate (#1205), the camp-sync target filter (#1212), name
  screening for station/beam/crew/marker (#1221), sentry vs. camp guard, boat unloaded-chunk and lava, and
  `MissionBoardTests` asserts instead of scanning seeds. (#1303)

The gamepad fixes still want an on-device pass (#1227).

### 🙏 Thanks

**Lyxette** — twenty issues in two days, every one of them precise enough to fix from the report alone,
and half of them things nobody on the inside had noticed were missing. This release is largely yours.

## [2026.8.21] — 2026-08-25

The deepening release — 26 slices of the feature-deepening package (epic #1197) plus the #1048
content-validation round and the latest player-report fixes, shipped in one go. Chat is safe for a
class of strangers (filter, anti-spam, mute, `/report` for browser guests, `/silence` for admins),
a gamepad reaches every menu, every text field and all 20 arcade games, missions grow chains and
survey jobs, beating the Guardian no longer empties the galaxy, your base gets a sentry post and
(opt-in) scouts at the gate, companions fetch, warn and bond, there is a boat, crews and shared map
markers, two cultivated crops, a second buyer for every ore, and the research tab is finally called
"Blueprints". A parents page says what the game contains.

**Protocol stays 3**, so old and new still connect, and saves migrate additively (crews, markers,
companion bond, boat kind, the new world rules). This release does add **seven new network messages**
(sentry tracer, companion feed, crews, map markers) — update client and server together to get all of
it; an older client on a new server simply does not see crews, markers or the sentry's shots. Hosts:
the chat filter and anti-spam run server-side with sensible defaults (`ChatMode` Filtered, operator
`--chat-filter` Mask) — nothing to configure unless you want Strict or Off.

### 🛡️ Chat safety — filter, anti-spam, mute, report, silence, and a page for parents (#1207, #1208, #1209, #1221, #1222, #1223, #1226)

- **Server-side content filter.** Every chat line runs through one screen that folds case, diacritics,
  leet, repeats and Cyrillic/Greek look-alikes, matches whole words (German compounds pass), and masks
  phone numbers, e-mails and links. New world rule **Chat mode** (Open / Filtered / Safe — default
  Filtered, family presets Safe) and an operator override `--chat-filter` / `BBS_CHAT_FILTER`
  (Off / Mask / Strict) plus `BBS_CHAT_*_WORDS` lists. Never silent: a blocked line tells the sender
  why, and the line itself is never logged. (#1207)
- **Anti-spam with a temporary auto-mute.** More than 6 lines in 10 s, or more than 3 filter hits in
  5 min, pauses that sender's chat for 10 minutes — told once, with the duration; the operator gets one
  ping; only chat pauses, the player keeps playing. RAM-only, gone on reconnect. (#1208)
- **Mute a player — text and voice.** `/mute <name>` / `/unmute <name>` in the chat box, and an *Unmute*
  list under Settings → Muted players. Purely client-side (the server is never told), checked before
  the voice decode so a muted speaker costs nothing; the same list hides the player in chat and in the
  Alliances tab's radio mirror. (#1209)
- **Screen names and AI text.** Base, station, beacon, beam-pad and companion names now run through the
  same screen as chat (a masked name is refused; a beacon or pad with a refused label is placed with
  an empty one instead of getting stuck), and every text from the AI backend is screened once at the
  provider — a refused text falls back to the authored line. (#1221)
- **`/report Player [note]` without an account.** The server handles the report itself — no portal
  session, no equipment — and attaches the reported player's last 10 relayed lines plus both arcade
  install ids, so glitch.fun guests on a public world finally have recourse. Capped at 3 per 10
  minutes. (#1222)
- **`/silence Player [minutes]` / `/unsilence`** for admins: a chat pause (default 10 min, at most a
  day) instead of only a kick, using the same mute the anti-spam does. Fleet admins cannot be silenced.
  (#1223)
- **For parents.** `docs/user/PARENTS.md` (+ `PARENTS.de.md`): what the game contains (mild sci-fi
  combat, no blood, bandits chased off, tools-only weapons by default, no purchases, ads or
  gambling), what online play involves, every built-in safeguard, the private-family-world
  recommendation and an honest PEGI 7 / USK 6 self-assessment — explicitly *not* a certified rating.
  `AGE_RATING_CHECKLIST.md` prepares the storefront questionnaire; the in-game house-rules Codex
  article gained the content profile. (#1226)

### 🎮 Gamepad — every menu, every text field, every minigame (#1198, #1211, #1218, #1219, #1220)

- **The Tab menu was unreachable by pad** — the stick navigation walked a canvas that held none of the
  11 tabs. Fixed, and the same gap closed in the Arcade, blueprint tool, beacon label, beam pad and
  both editors. Esc/B and Tab/Start are proper actions now (keyboard key fixed so nobody strands
  themselves in a modal, pad column rebindable), B backs out of the main menu, settings, world picker
  and editors, and in-game B stays crouch. The ship and face editors are fully pad-operable: Start
  swaps panels ↔ work surface, left stick flies, right stick looks, A/X/Y place/remove/turn. (#1198)
- **D-pad up/down and the triggers** are read at last: d-pad up opens the chat, d-pad down turns the
  held block, the triggers mine/place (ship off by default — the trigger axis is the one reading that
  differs between XInput, Proton and the browser), and holding LB/RB halves the look speed for
  precise aiming. (#1220)
- **On-screen keyboard.** With a pad in hand, A on any text field (63 of them, no screen opts in)
  opens a QWERTY grid with digits, umlauts and a symbol page; the result lands in the field as if
  typed. One press of B closes exactly one thing. (#1211)
- **Controller settings page.** Dead zone, pad look speed X/Y, invert Y, mine/place on the triggers,
  Xbox / PlayStation / Nintendo button names, and a vibration switch that honestly says it does
  nothing yet. Every default is what the code used before. (#1219)
- **All 20 arcade games on a pad.** D-pad/stick → arrows, A confirm, B cancel, X secondary, Y help,
  Start pause, Back restart — and for the nine pointer-only games a virtual cursor glides across the
  canvas with A to click and drag, no per-game code. The manual gained its first real Arcade section.
  (#1218)

### 📋 Missions & endgame — scan jobs, chains, and a galaxy that survives the finale (#1199, #1205, #1206, #1212, #1213)

- **The Scan objective lives.** Survey jobs on every settlement and station board (creature, block,
  flora, tree, monument, microfauna, asteroid, anomaly), knowledge as a mission reward, and objective
  rows that finally name their type and target ("Scan · any creature 2/3"). (#1205)
- **Mission chains.** Settlement and vendor chains with "Part 2 of 4", dialogue choices that hand you
  a mission, a big order every third turn-in, and a radio nudge. Additive schema, old saves untouched.
  (#1212)
- **Remnant Protocol.** Defeating the Guardian becomes a factor rather than a switch: half the planet
  cap, twice the spawn pause, scan-drones only, raiders and ambushes confined to pirate havens —
  the galaxy stays alive and the raider bounty stays earnable. (#1206)
- **SPS Survey Orders.** After the ending, station boards post a repeatable four-step relay-survey
  chain: scan two anomalies, visit a system the relay net hasn't reached, feed circuit boards into a
  station being converted, drive off three remnant machines. New objective type *Contribute*. (#1213)
- **Every village keeps its mission board** — the board plot is exempt from the plot-skip roll (new
  worlds only). (#1199)

### 🏠 Base life & companions — sentry post, scouts at the gate, fetch and bond (#1210, #1214, #1224, #1225)

- **Sentry post** (workshop, blueprint after the heal tank): a stateless turret that fires at the
  nearest hostile within 14 blocks with line of sight — no power, no ammo, nothing persisted. Never
  targets players, tame creatures, NPCs or a robber still talking, no-op on Creative/Peaceful. Counts
  as a machine toward your settler. (#1214)
- **Scouts at the gate (opt-in).** New world rule *Base visitors* (off everywhere, on in the
  dangerous preset, shown under the bandits slider): when you are home, two bandit scouts may walk
  up to the zone edge, stand a minute and leave — never inside, never taking anything. Fight one and
  you earn the *base defended* counter and the "Guard the homestead" bounty. Old saves stay off.
  (#1224)
- **Companion payoff.** A tame companion fetches dropped packets, warns of hostiles with an amber "!"
  (and a guard growl), stalls a robber, wards off bandits at high bond and, when penned, produces its
  species' drop every ten minutes. (#1210)
- **Feed & bond.** Feed any of the three baits (+5 bond, cap 100, 60 s cooldown); bond decays one
  point per real day down to 40. Tiers: 50 wider fetch, 70 the bandit ward, 90 a scouting hint every
  five minutes. Companions tab shows a bond bar with tier ticks and a Feed button that says why it is
  dimmed. (#1225)

### 🚤 The boat (#1215)

- A water vehicle as a second kind of the speeder system: workshop recipe **without a blueprint**
  (8 wood logs, 2 iron plates, 1 cable), handed out for free on an ocean-type start. Launch needs
  water ahead, it sits on the waterline with a bob and a wake, never burns fuel, and if you run it
  aground for ~3 s the server sets you back onto the last wet spot. Old saves need no migration.
  Boat item art, engine loop and splash generated with the project's own tools.

### 👥 Crews and shared map markers (#1216, #1217)

- **Crews.** A named group of up to 8 players whose membership implies alliance — bases, beam,
  factories, stations, teleporter all just work. Owner invites (online players only, no join codes),
  kicks, renames, disbands; anyone may leave; an owner leaving hands the crew to its longest-serving
  member. New *Crew* view in the Alliances tab, persisted in additive tables. (#1216)
- **Named map markers & ping.** Up to 8 markers per player per world with label, one of 8 icons, one
  of 6 colours and a *shared* flag visible to allies and crew mates on the same body; a *ping* (default
  **C**) pulses a "look here" for 30 s. Map pins, marker list with Navigate/Delete, compass blips.
  (#1217)

### 🌾 Two crops, and a second buyer for every ore (#1200, #1204)

- **Grain and mushroom bed** join the cultivated flora with seeds and hand recipes that close the
  harvest → sow loop; settlement greenhouses and station bays now grow one of several crops. (#1204)
- **Every ore has at least two consumers and two stations:** eight factory raw-ore recipes (light
  alloy, bronze, brass, power cell, carbide, magnet, diamond, reactor fuel), market barter for
  uranium, lead, silver and diamond, sinks for silver, bronze, brass and sulfur — recipes only, and a
  generalised economy test keeps it that way. (#1200)

### 📘 The "Tech" tab is now "Blueprints" — with your knowledge balance and an "Enough knowledge" filter (#1191)

- **Renamed.** The research tab in the ship interface (and the matching Codex chapter) is called
  **Blueprints** in every language — which is what the game has always called the things you research
  there. VEGA's tutorial line and the cockpit hint say so too.
- **Knowledge at a glance.** The tab's filter row shows your **knowledge points** and the **data fragments** you
  own; every card shows *Knowledge have/need*, and a node that only lacks knowledge now says **Knowledge
  missing** instead of "Materials missing".
- **"Enough knowledge" toggle.** Hides every blueprint your knowledge does not cover yet (and the ones already
  researched), so "what can I spend my knowledge on?" is one click. Client-only; saves and servers untouched.

### 🛠️ Player-report round: ship switch, base settler, macOS network fallback, credits (#1247, #1248, #1250, #1251)

- **Switching ships while landed** no longer leaves you inside the new hull's wall — you are moved to the new
  ship's heal-tank — and the cargo hold shows the new ship's contents at once instead of the old ship's until
  you stepped out and back in. Reported by **Lyxette**.
- **Base settler** — the settler who moves into your base now picks a free spot next to the core instead of a
  fixed one that could be inside something you built, and moves out again if you later build over it.
  Reported by **Lyxette**.
- **macOS** — the client pins its working directory at start-up and the network codec falls back to its JSON
  format if the MessagePack formatters cannot be built; before, a Mac launched from a folder the app may not
  read could not send a single network message. Reported by **sasas**.
- **Credits** — Bastian (Linux playtest), Lyxette and sasas join the Playtesters in the README and the in-game
  credits (all 14 languages).

### 🧪 Content validation, save hardening, CI and docs (#1048, #1187, #1188, #1190, #1194, #1196, #1228, #1232, #1254)

- Persisted inventory stacks are clamped to each item's max stack on load; recipes with amounts below 1
  or that consume their own output fail validation; unreadable user templates are reported instead of
  skipped silently; atlas bounds, stack size and surface rules are validated with migration tests; the
  corrupted-block-palette migration is covered. Closes the #1048 content-validation round
  (contributed by **ahmdkaml**).
- The machine locales caught up on 81 missing keys — every objective row in the mission log has a type
  label in all 14 languages again.
- README and CONTRIBUTING link the starter issues, show a .NET-SDK-only quickstart and say who signs
  the CLA when an AI agent wrote the code. (#1232)
- The PR test gate runs on 6 balanced shards with refreshed weights and a drift guard — tail shard
  7:36 → 5:07. (#1254)

## [2026.8.20] — 2026-08-22

The encore release. The soundtrack stops repeating itself — every track plays once before anything comes
around again, the score takes a breath between pieces, reacts to storms, predators, deep dives and the
star chart, and grows by eleven new tracks (51 in the library). In the browser, your singleplayer world
now survives a glitch.fun release and can finally be started over with a **"New world…"** button. And the
research toast says what it actually means while the early knowledge ladder gets some air.

**Protocol stays 3**, no new network messages, saves untouched. The only server-side change is data
(blueprint knowledge costs, #1184), so hosts should update to hand out the new ladder — older servers
and new clients still connect fine.

### 🎵 The music stops repeating itself (#1172, #1173, #1174, #1175, #1176)

- **Shuffle bags instead of coin flips.** Every track of a context now plays once before anything repeats,
  the all-round beds are blended into every planet's pool at a minority share (so a two-track biome no longer
  alternates A-B-A-B while still sounding like that biome), and the music remembers what it played recently
  across contexts. Dawn brings the sunrise track, night the nocturnal one — on every biome, not only the
  generic planets. (#1172)
- **The music breathes.** After a track ends on a planet, in space or aboard the parked ship, the score may
  rest for a minute or three — only wind, rain, the biome bed and the nearby waterfall remain — before the
  next piece fades in. The menu, loading screen, stations and the finale never go quiet. (#1173)
- **The music listens.** A storm pulls it down under the weather, a hostile creature close by ducks and
  darkens it, a long dive switches to the deep-water bed, the open star chart and the crafting / research
  tabs bring their own beds, and the first landing on a planet opens with the sunrise track. (#1174)
- **Eleven new tracks.** Third variants for the ice, desert, lava, toxic, ocean and cave planets, the
  station hub, the menu and the loading screen, plus a second dawn and a second night piece — composed with
  the ElevenLabs Music API (`tools/ai-assets/gen_music.py`); the library now holds 51 tracks, still streamed
  on demand. (#1175)
- **The Synth style is generative.** Instead of four fixed 10–24 s loops it now composes every piece fresh —
  mode, tempo, chords, arpeggios, timbre — 40–110 s long, and every ice planet still sounds like ice (its
  root and mode are fixed per biome). Every piece is levelled a few dB under the track library, so the Synth
  style is never the loud one. It is also what you hear when a track file is missing. (#1176)

### 🔬 The research toast says what it means — and the early knowledge ladder is no longer flat (#1184)

- **"Enough knowledge for: X"** replaces "New research available!" on the HUD toast (all 14 languages). The
  toast fires when a knowledge gain crosses a still-locked blueprint's threshold — prerequisites and research
  materials may still be missing, and the old wording read as "blueprint unlocked" (a fresh multiplayer
  session showed it burst after a few scans and two landings, although nothing had been researched).
- **26 blueprints that cost 2–10 knowledge now cost 4–24**, same relative order, spread so no knowledge
  value carries more than two root blueprints (`paint_tool` 4 … `oxygen_generator` 24). The ≥ 30 band from
  #862 is unchanged, every prerequisite chain still climbs. Banked knowledge and unlocked blueprints in
  existing saves are kept. Data + locales only.

### 🌐 Browser singleplayer survives a glitch.fun release — and can be started over (#1177, #1178, #1179, #1181)

- **"New world…" in the browser menu.** The one-world browser singleplayer could never be reset — the menu
  always continued the saved world (and with it, nobody could replay the first-spawn prologue). A new
  button next to Singleplayer asks for confirmation, then deletes the world saved in this browser and
  starts a fresh one. It holds: a reset marker keeps the new deployment-storage migration from adopting
  an older copy and keeps Glitch Cloud Save from restoring the cloud copy at boot — the fresh world
  replaces it on its first save. Name, settings and the cloud-version meta stay. Localized in all 14
  languages. (#1181)
- **Your world follows you to the next deployment.** Every build uploaded to glitch.fun is served from a
  new content path, and the browser's Unity storage is scoped to that path — so guests (players without a
  Glitch login) started every release on a fresh world. The client now adopts the singleplayer world (and
  its cloud-version meta) the previous deployment left behind in the same browser storage, as well as the
  settings (player name, language, intro flag). Best-effort and safe: never overwrites a world the current
  deployment already has, never deletes the old copy. Logged-in players keep getting their world from
  Glitch Cloud Save as before. (#1177)
- **The menu says where your world lives.** On glitch.fun a hint next to the Singleplayer button explains
  that the world is saved in this browser and that logging in on Glitch keeps it across updates and
  devices — localized in all 14 languages. (#1178)
- **Settings are flushed to IndexedDB immediately.** `ClientSettings.Save()` now syncs the browser file
  system after every write (shared `WebGlStorage` helper, also used by the world save), so the remembered
  name and settings no longer depend on a later world save happening to sync them. (#1179)

### 📚 Docs

- The on-demand music streaming from 2026.8.19 is now described everywhere the music library is
  documented (developer docs, sound design, user manual). (#1171)

## [2026.8.19] — 2026-08-22

The featherweight release — a small, focused follow-up to the constellation release. One thing
changes, and it changes the browser experience completely: the WebGL player's first visit drops
from **~208 MB to ~40 MB**, because the music library no longer ships inside the player data file
but is streamed track by track when it is actually needed. glitch.fun and the fleet's `/play` page
are the beneficiaries; desktop installers just get a little smaller.

No server or protocol change: **protocol stays 3**, no new network messages, saves untouched.
Hosts do not need to update for this one (but may).

### 🎧 The browser loads five times faster — music streams on demand (#1167)

- The WebGL first visit (glitch.fun and the fleet's `/play`) downloaded ~208 MB before the first
  frame — 164 MB of it the 40-track Suno music library baked into the player data file, even though a
  session hears three to five songs. The tracks now ship as plain MP3s next to the player and are
  **streamed the first time their context comes up**: the first visit shrinks to roughly 40 MB (10 s
  instead of ~50 s on a normal day, ~2 min instead of ~11 on a slow one), Glitch's "Syncing assets"
  bar no longer stalls at 92 % on one giant file, and the browser releases tracks it is no longer
  playing instead of keeping every decoded song in memory. A track starts a moment after you enter
  its context (instantly from disk on desktop); the next re-roll is prefetched while the current
  track plays. Desktop builds are unaffected apart from being a little smaller. (PR #1168)
- Browser follow-up found on the first glitch.fun test deploy: the browser hands a streamed clip
  over **before it is decoded** (length 0), which made the player think the track had already ended
  and immediately download a second one. Streamed tracks now wait until they are really decoded
  (60 s cap; a clip that never decodes is dropped from its pool like a missing file) — verified in
  headless Chromium against the glitch.fun CDN copy: one fetch, no re-roll. (PR #1169)

## [2026.8.18] — 2026-08-21

The constellation release — and the biggest one yet. One question drove it: *what keeps you playing
after hour five?* The whole progression epic (#1101, 28 issues, 14 feature PRs plus two audit
rounds) ships at once. Builders get missions, whole-build share codes and coloured light; explorers
get a map that remembers, a frontier that pays and three one-of-a-kind places; story players get
fragments they can actually find, characters who talk back, and an **ending**. And past the ending,
the relay network opens the true late game: convert your stations into relays, span jump lanes,
and watch the galaxy grow at the edge because *you* linked it.

**Protocol stays 3**, but this release adds seventeen new network messages (210–226: story
objectives, explored map, share codes, relationships, story resolution, relay network, dialogues)
— hosts and players should update **client and server together**. Saves are fully compatible: all
new state is additive, and placed structures now *pin* their template so existing worlds never
change shape under you.

### 🏆 Progress you can see (#1102, #1103, #1104, #1105)

- Late-game achievements join the tab, progress figures show how far along you actually are
  (tech %, journey stats), and the last knowledge faucets are wired up so every activity pays
  somewhere. Story beats award their bonus knowledge exactly once per save, tracked as milestones.
  (PR #1130)

### ⚗️ Every material earns its keep (#1106, #1107, #1108)

- **Reactor fuel is a build cost** of the big end-game builds — Thunderbolt (2), Hammerhead (3),
  Deathblock (4), the second laser cannon and the jump generator — so the reactor loop matters
  beyond the first fill. Every metal now has at least three uses (ten new recipes), and the
  fourteen prettiest interior-decor blocks (lights, strip lights, panels, machine blocks…) are
  finally craftable instead of admin-only. (PR #1131)

### 📖 The story lets itself be found (#1109, #1110, #1111, #1112)

- Story fragments now spawn inside structures with a **pity budget** — a dry streak raises the odds,
  so the six "pure luck" fragments are gone. A story objective chip on the HUD plus a proper story
  reader show where you stand; 26 environmental lore texts give runes, wrecks and ruins something
  to say; and NPCs carry story threads into their chatter. (PR #1132)

### 🗺️ The map remembers (#1113, #1114)

- Explored-map fog is **persisted per player**; star systems you have not visited show as
  *Unknown system* until you enter them (or build a radar array). Discovering a named place pays
  5 knowledge through the new Codex "Places" page. Space stations are back to normal frequency in
  new worlds, with opt-out toggles on the structures page. (PR #1133)

### 🔨 Builder goals (#1116, #1117)

- Settlement mission boards now post **Build missions** — build N lights, N blocks in your own base,
  or a specific block. And builds are shareable: the new **blueprint tool** copies a build into a
  share code you can paste anywhere (chat included); pasting validates every cell like hand
  placement, so no code smuggles blocks you could not place yourself. (PR #1134)

### 🧑‍🚀 Living NPCs (#1118, #1119, #1120)

- NPCs have identity and **relationship stages** — trade with the same vendor and they greet you as
  a regular. NPCs now **call you on the radio** ("📻 Name (Ort)"): missions, camp hints, story
  rumours, with a settings preference and a mission-tab section for active calls. And the world
  notices your base: three machine blocks attract settlers, traders prefer worlds where players
  actually live. (PRs #1135, #1157, #1163)

### 🎭 Per-player game mode (#1121)

- Survival and creative can mix in one world: the host plays survival while a kid plays creative.
  `/mode <player> survival|creative|world` (moderator-gated), the settings tab shows the roster to
  admins, and every rule the server answers is the *effective* mode of whoever is asking. (PR #1136)

### 💎 The frontier pays (#1122, #1123)

- The galaxy has **distance tiers** now: the further a system is from home, the richer its rare
  ores (up to ×1.6), plus an extra vault and monument out there. And with the new **Growing
  galaxy** world option, reaching the known edge makes new systems appear beyond it — the map
  is no longer finite. (PR #1138)

### 🎬 The ending (#1124)

- Finish the story and it actually *ends*: a resolution cinematic, a credits roll, and an epilogue
  that hands the galaxy over to the relay network. Joins catch up exactly once per save (old saves
  included), and the Story tab lets you watch the ending again. (PR #1139)

### 📡 The relay network — the loop closes (#1125)

- Any commissioned player station can be converted into an **SPS relay** — expensive (titanium,
  circuit boards, reactor fuel) and built co-op, with personal contributions counted. Two finished
  relays in range span a **jump lane**: jumps along it need no jump generator. Every new lane can
  grow the galaxy at both ends, relay systems see more traffic, and VEGA narrates what the network
  becomes. Achievements `relay_engineer` and `network_weaver`; Codex chapter "Relays".
  (PRs #1140, #1143)

### 🌈 Coloured glass & tinted lamps (#1126)

- Glass and every light fixture (torch, lantern, lamps, strip lights) join the **dye system** —
  and dyed lamps cast **coloured light**, on planets and aboard ships. Frosted glass stays frosted,
  just in colour. New Codex chapter "Colours". (Doors are entities and deliberately follow later.)
  (PRs #1144, #1163)

### 💬 Dialogues with choices — and faces you will meet again (#1127, #1128)

- Press **E on an NPC to talk.** Dialogues are node graphs with choices and real consequences —
  standing, gifts, story fragments, radio follow-ups — and your choices persist in the save. Two
  authored characters travel the galaxy with a fixed face: **Yara Senn** in settlements and
  **Sel-9** at station vendor counters. Settlers without a scripted dialogue at least greet you now.
  (PRs #1146, #1157)

### 🌌 One-of-a-kind sites & peaceful encounters (#1129)

- Three places exist **once per galaxy**: the Singing Shrine, the Sealed Observatory, and
  *The Long Quiet* — a named, boardable derelict with its own lore voice. Trusted NPCs share each
  legend exactly once; keep an eye on the ✶ map glyphs. In space, two peaceful encounters: fly
  close to a drifting **escape pod** to rescue its survivor, and **scan anomalies** for knowledge
  and lore. All of it family-mode safe. New Codex chapter "Mysteries". (PR #1147)

### 🏙️ Settlements & stations stop repeating (#1115)

- The settlement and station template pools grow from one each to **four each**. Placed structures
  pin the template they were built from, so existing worlds keep exactly the buildings they have —
  only newly generated sites draw from the bigger pool. (PR #1148)

### 🩹 Audit rounds: the epic held against its own spec (#1149–#1156, #1158–#1162)

- Two full audit passes over the epic before release, every finding fixed: Sel-9's promised radio
  call actually arrives; authored characters no longer clone into every slot of a place; Esc-skipping
  the ending no longer pops the quit dialog; the base-settler sweep can no longer delete NPCs in
  other worlds; the loot-crate, escape-pod, arcade and small-talk **reward farms are closed**
  (dialog rewards cooldown, arcade validates against the real game catalogue); a share code too long
  for chat is rejected with a message instead of silently truncated; and the vault milestone fires.
  (PRs #1157, #1163)

### 🛡️ Corrupted saves fail loudly, not weirdly (#1137, #1141, #1142)

- A corrupted player row is now **rejected on load with the stored data preserved** instead of
  half-loading into undefined behaviour; the affected player's join is refused with a localized
  message (all 14 languages) naming the problem; and a corrupted persistence init throws
  `InvalidDataException` instead of continuing on garbage. Thanks to community contributor
  **ahmdkaml**, now credited for "tests & hardening" in the README and in-game credits. (#1145)

### ⚡ SRP Batcher works again (#573)

- All URP shaders declare their material properties in a `UnityPerMaterial` cbuffer, so the SRP
  Batcher batches them again — fewer set-pass calls, smoother frames on planet surfaces. (PR #1100)

### 🐛 Codex: Guide and Items chapters render again (#1097)

- Codex → **Guide** ("Anleitung") and **Items** showed an empty pane. One uGUI `Text` held the whole chapter,
  and past ~16 250 characters uGUI refuses to build the mesh (`Mesh can not have more than 65000 vertices`)
  — nothing at all was drawn. German crossed that line on 2026-08-08, English with the 2026.8.17 articles;
  the Items chapter (195 items with descriptions) was over it in both languages.
- Chapters are now rendered as a column of Texts split at paragraph boundaries (`UiTextChunks`, ≤ 10 000
  characters each, unit-tested against the real `articles.json` in EN and DE). Scrolling covers the whole
  chapter as before; the articles and descriptions may keep growing.

## [2026.8.17] — 2026-08-16

The wayfinder release. Two things players kept asking — *why is this tab greyed out?* and *what
should I be doing right now?* — get answers in the game itself. The Tab menu names the **block** a
gated tab needs, shows how far away it is, and points the compass at it; VEGA adds throttled,
repeatable **context tips** — the lamp is off in the dark, rare ore is right there, a settlement is
over the ridge, an asteroid is in tractor range. Minigames pay knowledge in every world (not just
the one where you set your record), the July static audit is closed out with a handful of latent
client fixes, and the release pipeline itself got ~20 minutes faster.

**Protocol stays 3**, but this release adds four new network messages (station gates, station
locator, lamp state) — hosts and players should update **client and server together**; an old
host simply never shows the new gate rows and never gives the lamp tip.

### 🧭 The Tab menu names the block it needs — and where it is (#1070, #1071, #1072, #1073, #1074, #1075)

- **The server decides what is in reach.** Client and server used to disagree on "at a station":
  the client read only the *ship's* station markers and dimmed whole tabs, the server checked placed
  *world blocks* per recipe. So a base workbench left the Crafting tab dead, a forge recipe said
  "go to the workshop" (then the server refused: needs a forge), and the Tech tab's "lab" existed
  nowhere. The server now publishes the set of **stations in reach** (on join and whenever it
  changes); the client gates **per recipe** from it, Crafting dims only when *no* station is near,
  and the Unlock/Build buttons disable with a reason instead of a failing toast. Old hosts fall back
  to the previous heuristic. (#1070)
- **Every gate names the block, with its icon.** Dimmed tabs carry a station badge, the recipe detail
  pane shows *Station: 🔥 Forge ✓/✗*, reasons read "Needs a **Forge** nearby — or your ship's
  Refinery module", the footer lists what is in reach, and mission-board rejections are localized
  instead of the raw `@srv.mission.*` token. (#1071)
- **"Where is it?"** A gate row under the tab bar (moved out of the search box it used to overlap)
  shows *Workbench · 12 m ↗* live; **Show** sets the compass waypoint, **Craft one →** jumps to the
  recipe when none is nearby, and closing the menu drops an 8-second through-wall marker on the
  block. On the ship, the parked cockpit / workshop cell is the target. (#1072)
- **Blocks say what they are for.** Aim at a placed workbench, forge, detoxifier, matter forge,
  algae tank or campfire and the hint reads "Workbench — crafting: menu (Tab) → Crafting". The ship
  `console` marker no longer vanishes into the hull. (#1073)
- **Research happens at the cockpit.** Unlocking tech now requires being aboard within reach of the
  cockpit (the helm counts while flying; free-craft worlds and worlds without a parked ship skip
  the check). The phantom "lab" is gone; the Ship tab's gate is "aboard + workshop module" in
  wording and in code. (#1074)
- Codex guide *Stations & the Tab menu* (block → tab → function), VEGA's craft/unlock hints name
  the workbench and cockpit, user manual updated. 23 new locale keys, 8 removed, all 14 languages.
  Messages 206–208. (#1075)

### 🤖 VEGA context tips — rare, repeatable, situational (#1077, #1078, #1079, #1080, #1081, #1082)

- **A tip framework instead of one-shot hints.** Every tip has a dwell (the situation must hold for a
  few seconds), a per-tip cooldown (10–15 min), a hard repeat cap per save (2–4 times, then VEGA
  considers it learned), and a priority (safety > equipment > opportunity). All tips share one
  cadence per player — at least two minutes apart, quiet for the first minute after joining, LLM
  banter counts against it; a *first* safety hint still gets through. Reacting within 30 s (lamp on,
  ore mined, settlement entered) retires the tip early. Repeat counters live in the save as
  milestones — no schema change; the journal hides them. Repeats are muted by the same VEGA settings
  as banter and are dropped while the speech queue is busy. (#1077)
- **Equipment:** "It's dark — your suit lamp is on {key}", lamp missing, torch underground, eat now,
  medkit, wrong tool, scanner idle, speeder left far behind. Darkness is judged by the server (night,
  or a solid column above your head, and no torch/lantern/campfire/lava within 6 blocks). (#1078)
- **Materials + progression:** rare ore near (rarity ≤ 3 % in *this* planet's ore table, exposed
  blocks only), the ore you still need, data cache near, "you can craft that now", "you can afford
  that blueprint". Opportunity tips wait for the "scan" onboarding stage. (#1079)
- **Places + company:** settlement, ruin, factory, treasure, trader, tameable creature and other
  players nearby — with the same reveal gating as the planet map. (#1080)
- **Space:** asteroid in range (or "you have no tool for it"), station near, hull low, jump ready.
  (#1081)
- **Vitals repeat.** O₂, energy, hunger, cold and heat warnings repeat with a 15-minute cooldown, capped
  per save. (#1082)
- Under the hood: the lamp ON/OFF state was client-only — a new `SetLampIntent` (message 209) reports
  every effective change. Block probes are a 17³ box every 10 s per player, never the O(r³) scanner
  sweep. `{key:Action}` tokens in locale lines expand to the bound key / pad glyph / touch wording
  client-side (the old hard-coded "L" in the night hint uses it in all 14 locales). 26 new
  `vega.hint.*` keys.

### 🕹️ Minigames pay knowledge in every world (#1069)

- The Arcade only reported a run to the server when it beat your **local** personal best — but that
  best is per install, while the server's 5-knowledge-per-star ledger is per player *and per world*.
  A game mastered in one world never paid out in the next, on a friend's LAN server, or for a second
  player on the same PC (permanently for bounded-score games). Every **completed** run is now
  reported; the server dedupes, so a replay that earns nothing new is a no-op. The Arcade badge and
  the "Data fragment recovered!" toast fire only for games that unlock *after* joining, not on
  every join. The `data_fragment` item description no longer claims data cubes / scanning / taming
  yield the item (they pay knowledge; the item comes from caches, terminals, chests, stashes,
  pirates and bounty missions) — corrected in all 14 locales. (#1069)

### 🩹 Audit closeout: loud fallbacks and five latent client fixes (#427, #428)

- **Server: content problems fail loudly.** A `data/ship_layouts/*.json` cell that names an unknown
  block now fails the content load instead of silently stamping `iron_wall`; a mission template whose
  item is missing from content warns once before falling back. The last ten hard-coded server lines
  (three paint rejects, seven `/paintwipe` / `/shapewipe` admin lines) are localized in all 14
  languages. (#427)
- **Placed-lamp light crosses the wrap seams.** Light from lamps and torches stopped dead at the
  X = 0 / circumference and latitude seams of a planet — skylight and AO already crossed them, block
  light now does too. (#428)
- **Localization guards that could never fire** (`localized == key`) now use `Localizer.Has` — portal
  error codes, ban-notice reasons and the Codex VEGA log show a translation or a readable fallback
  instead of `[key]`. The wiki logs a warning when `articles.json` fails to load. (#428)
- **Shader safety net.** All 21 runtime `Shader.Find` shaders (plus the `Unlit/Transparent` /
  `Sprites/Default` fallbacks) are listed in the build script and always-included; the retired
  VolumetricFog GUID is gone from GraphicsSettings. The Built-in-RP fallback of `BlockAtlas` mirrors
  the URP bark branch, so `wood_log` no longer takes the player-dye recolour on a URP fallback.
  (#428)

### 🔧 Under the hood

- **Release pipeline ~20 minutes faster.** The release test gate ran the full suite on one runner
  (33–36 min, the Docker image queued behind it). It now uses the same 4-runner sharded matrix as PR
  CI (`tests.yml` as a reusable workflow; tier-aware shard weights), and the 19-minute
  `TryGetWaterSurface_LandsInsideGeneratedWater` test — which walked ~1 M columns and never asserted
  it had found a pooled river — takes its pooled columns from the routed river field, asserts it
  found some, and runs in ~2 s in the fast tier. Expected release wall time ~57 → ~35 min, main-push
  CI ~25 → ~10 min. (#1067)
- New tests: `StationAffordanceTests`, `ShipAiTests` (dwell / cadence / cooldown / cap / learned /
  first-safety bypass, vitals repeat, rare-ore probe), `VegaTextTests`, `LightSourcesWrapTests`,
  `ContentTests.Validation_DetectsUnknownShipLayoutCell`; protocol golden list covers messages
  206–209.

## [2026.8.16] — 2026-08-16

The rendezvous release. The suit teleporter finally asks *where to* — back to the ship as always, or
straight to an ally on the same planet, and admins land beside a player instead of inside them.
Factories stop being grey boxes: the machines have textures, sculpted housings and moving parts you
can watch. The Avatar Designer keeps several named outfits, the player-to-player trade window joins
the rest of the UI, touch and gamepad players can reach every verb (VEGA, EVA building, maps, the
context-actions list), and two small post-8.15 fixes — the clipped "craftable" tag and the broken
fleet world detail page — ride along.

### 📡 Suit teleporter: back to ship — or to an ally on this planet (#1056, #1055)

- **The suit teleporter now asks where to.** Right-click on the held device opens a small picker instead of
  recalling on the spot: **Back to ship** (what it always did), and below it every **ally** who is on the
  same planet right now, with their distance when they're in view. Pick one and you appear **beside** them.
  Ships stay private — the jump is refused while your ally is aboard theirs — and the server re-checks the
  alliance, the body, energy and the shared 30 s cooldown on every use. (#1056)
- **Hosts can hand it out.** New world rule **Starter teleporter for everyone** (world-rules panel, or
  `--starter-teleporter true`): every player who joins without a suit teleporter gets one, and switching it
  on gives one to everybody online. Off by default, so singleplayer progression is unchanged. (#1056)
- **`/tpp` lands you next to the player, not inside them.** The admin teleport copied the target's position
  exactly and left both of you overlapping; it now uses the same "land beside" spot finder as the ally jump.
  (#1055)
- Codex (*Getting Around*, *Alliances*) and the user manual describe the picker; the item and blueprint
  descriptions mention both destinations. Client and server both need this update (a new message).

### 🏭 Factories look like factories (#1050, #1051, #1052, #1053)

- **The machines have faces now.** The machine housing, its pipes and the production terminal had no
  texture at all — every one painted the same flat grey, so a factory was "a room with two big grey
  boxes". All three got real tiles. (#1050)
- **Authored block colours count.** A `color` set in `blocks.json` was ignored by the texture atlas
  whenever a block had neither a tile nor a hand-picked palette entry; it is now the fallback tint, so
  bedrock, the ship core/helm/engine markers and the factory blocks show their intended colours. (#1051)
- **You can see the machines run.** The press, flywheel and conveyor were drawn *inside* the pipe block
  on the roof — all you saw was a blinking light. They now hang on the front of the housing at proper
  size: a big rimmed flywheel spinning, a piston hammering onto an anvil, parts riding a belt between
  drive rollers. (#1052)
- **Housings are sculpted, not slabs.** Dark plinth course, glass inspection windows in the sides, an
  amber work strip on the floor in front, and exhaust pipes rising from the back corners into the
  ceiling. Existing worlds get the new look on next load. (#1053)

### 👕 Avatar Designer: save and switch between several outfits (#1047)

- The Avatar Designer now keeps up to **eight named outfits** — colours, pixel face and body paint — in a
  new **Outfits** panel: **Save outfit** stores your current look under the name you typed (or updates
  the outfit that already has that name), clicking one loads it back onto the rotating figure, **Rename
  selected** and ✕ do what they say. **Apply** is still the only button that changes your in-game avatar,
  so you can browse and tweak looks freely. Older settings files simply start with an empty list. (#1047)

### 🤝 Player trade window now looks like the rest of the game (#1058)

- The trade window between two players was the odd one out: a translucent panel with the world
  shining through, `−`/`+` buttons so small their glyphs vanished (and no finger could hit them),
  plain text rows without item pictures, and no way to cancel with **Esc** or the pad. It is now a
  proper dialog — dimmed backdrop, "Trade with {partner}", your inventory as icon cards with big
  `−`/`+` buttons, a clear **You give / You get from {partner}** summary with a `READY` /
  `waiting…` badge on each side, and a Confirm button that turns green while you wait for the other
  player. **Esc** (keyboard) or **B** (gamepad) cancels; the stick walks every control; touch targets
  are finger-sized. The incoming trade-request and docking-request prompts got the same treatment,
  and "Trade complete" is finally translated. (#1058)

### 🎮 Touch and gamepad reach every verb again (#1041, #1042, #1043, #1044)

- **VEGA can be advanced without a keyboard.** The ship AI's continue key was the raw **N** and nothing
  else — on a tablet or with only a pad in hand every line, and every story page after the first,
  stayed on screen forever. Continue is now a rebindable action: **N** on the keyboard, **Back/View** on
  the pad, a **NEXT ▶** button on touch, and the hint names whichever one you hold. (#1041)
- **Touch controls: rotate, EVA building, maps, attack, and a list for everything else.** New on-screen
  buttons: **ROTATE** (appears while a rotatable block is selected), **PLACE** and **DEPLOY** in EVA
  (you could not build in space by touch at all), **MAP** on foot and at the helm, **VIEW** on foot,
  **ATTACK** while a weapon is held (hold it on the Guardian core to breach). An **ACT** button opens a
  list of every verb that applies right now — trade / dock with the player beside you, undock, loot /
  stash, repair, lamp, thermal, stow the speeder, … — one tap each. Any tap now switches the HUD to
  touch hints. (#1042)
- **Gamepad: two stick clicks, and every menu walks.** **L3** opens the same context-actions list (the
  stock Xbox layout had only two free buttons for twenty unbound verbs), **Back** advances VEGA. The
  landing-pad chooser, trade and docking requests, the trade panel, the bandit demand, the planet map
  and the flight chart are stick-navigable now and **(B)** backs out of each — a pad-only pilot could
  not land before. (#1043)
- **Ship-systems bar cycles with the wheel / d-pad / touch ◄►.** Switching from the laser to the tractor
  beam needed a number key; the same scroll that cycles the hotbar now steps through the systems. (#1044)
- Under the hood: `InputAction.VegaContinue / PlanetMap / ContextActions`, `InputMap.InjectNextFrame`,
  `ContextActionsUi`; the planet map and the finale breach hold moved off raw key polls. Twelve community
  locales topped up (26 keys each).

### 🩹 Small fixes since 2026.8.15 (#1057, #1063)

- **The ingredient source tag no longer clips.** The right-aligned **craftable** / **raw resource** tag
  next to each crafting ingredient (new in 2026.8.15) ended 4 px past the detail pane's edge and read
  `craftabl|e`; it now ends clear of the pane and its scrollbar, and a source-guard test keeps every
  right-anchored detail text inside the viewport. (#1057)
- **Fleet admin: the world detail page works again.** Every hosted world with a save file showed
  *"Could not read the world save: misuse of aggregate function MAX()"* and three empty cards — a
  correlated sub-select the SQLite planner rejects since the save gained edit attribution. The
  "last editor" query is fixed (it now really names the *most recent* editor, not the highest player
  id), and a failing section reports on its own card instead of blanking players and structures. New
  `WorldInspectorTests` write real saves — attributed, legacy schema, sabotaged table, missing file.
  (#1063)

### 🔧 Under the hood

- **Community:** end-to-end server hardening tests through the real `PayloadReceived → OnPayload →
  NetCodec.Decode → dispatch` path — malformed payloads never escape, unjoined connections and hostile
  `MoveItemIntent` slots are rejected, duplicate `JoinRequest`s are dropped, the valid `ToSlot = -1`
  stow still emits its `InventoryUpdate`, and dispatch keeps serving valid requests after rejected
  input. Thanks @ahmdkaml! (#1046, #1049; part of #569)

## [2026.8.15] — 2026-08-15

The quartermaster release. Version 2026.8.14 was tagged hours before a three-player LAN evening —
this is everything that evening turned up, plus the storage feature it inspired. Crates can now be
told what belongs in them, VEGA shows newcomers the menu and the Codex, copper turns up where you
actually dig, and a long list of things that quietly broke the flow — the heartbeat kicking players
who sat in a menu, the see-through wall behind a torch, the craft button promising more than the
backpack could hold — are gone.

### 📦 Crates that know what belongs in them (#1032)

- Aim at a placed storage crate or wood box and press **E** to choose which items it accepts — an
  ore crate, a food crate, a fuel crate. The bulk **H** stash then only moves whitelisted stacks:
  walk your loot past a row of dedicated crates and it sorts itself. Selecting nothing (or *Allow
  everything*) keeps today's accept-all behaviour. (#1038)
- The filter is enforced by the server, dyed and re-formed variants of an allowed material still
  count as that material, and a stash the filter blocked completely says so instead of claiming the
  box is full.

### 🧭 VEGA shows newcomers around (#1015, #1016, #1011)

- After the opening lines VEGA now introduces the **Tab menu** (inventory, crafting, tech, map) and
  points at the **Codex** — the two discoveries new players most often missed. Both lines stay
  re-readable in the Story tab. (#1022)
- Crafting cost lists tag every ingredient as **craftable** or **raw resource**; for a craftable
  ingredient you are short of, its own recipe inputs are listed right beneath, scaled to the missing
  amount. (#1022)
- VEGA hints and story pages no longer vanish on a 25-second timer — a fully revealed page stays
  until you continue with **N**, however fast or slow you read. Esc still skips the prologue, and
  the settings toggle still mutes advisor hints. (#1018)

### ⛏️ Copper where you dig (#1024)

- Which ore a world offered you was a lottery: each vein's whole budget went into one smooth
  large-scale noise field, which necessarily concentrates the ore into few giant blobs. LAN verdict:
  "copper is too rare — and when you finally find it, it's a mountain."
- Shallow starter ores (iron, copper, silicate) now split their budget across **two scales**: half
  stays in the big mother-lode strikes that make prospecting worth it, half goes into a fine sprinkle
  of small veins that turn up wherever you dig. Median tunnel distance to the first copper drops from
  39–91 m to 25–41 m; tunnels finding *no* copper in 256 m drop from up to a quarter to 2–4 %. Deep
  rarities (diamond, uranium, …) keep the single field — a rare strike should stay a find. (#1028)
- ⚠ Like every worldgen change, ore positions shift inside *untouched* terrain of existing worlds;
  everything players built, mined or placed persists.

### 🚀 Ship rooms read as rooms (#1009, #1021)

- The station marker blocks aboard ships were generic world blocks — the workshop a stone block, the
  medbay ice, the quarters carbon, the cargo hold invisible against the hull. Each station is now
  the themed machine block whose world function already matches the room: **heal tank** in the
  medbay, **workbench** in the workshop, **bed** in the quarters, **crate** at the cargo hold.
  Existing saves pick the markers up automatically. (#1013)
- A wooden door built into a self-built ship ignored **E**: every landed-ship door was registered as
  an auto-sliding energy hatch. Doors now keep the kind you actually placed — wood and hinge doors
  swing by hand, slide and energy doors keep their proximity auto-open. (#1026)

### 🌍 Multiplayer: the world stays under your feet (#1030, #1020, #1008)

- **"I only see space": returning to an area another player kept loaded showed void terrain.** The
  client frees far-away terrain to keep memory bounded, but the server only forgot what it had sent a
  player when the area was far from *everyone*. With a partner standing there, coming back — by
  teleport, beam or on foot — streamed nothing: ship and animals rendered over a starfield. The server
  now also forgets per player, by that player's own distance, so a return always re-streams the ground.
  `/tpp` additionally refreshes your aboard-ship state and refuses targets that are in space or on
  another planet instead of copying their coordinates into the wrong scene. (#1036)
- **Dying near another player could respawn you inside *their* ship.** Deaths dealt by the world's AI
  (creatures, guardian machines, bandits, a destroyed speeder) — and the void-rescue teleport — resolved
  the respawn target through whichever player the server had served last, dropping the victim at the
  other player's heal tank (and it could even re-home that ship). Every death and rescue path now pins
  the dying player's own ship first. (#1027)
- **Another player's landing pad never showed as occupied on your world map.** The pad list was sent
  only once, on your own arrival: anyone who landed *after* you kept showing as a free, anonymous pad
  forever. Claiming or releasing a pad (landing, joining, leaving, observer mode) now republishes the
  pad list to everyone on the body. (#1027)
- **The 90-second heartbeat kicked players who were just sitting in a menu.** The client went
  completely silent behind crafting, map, trade, chat, the star map and the pad chooser — seven kicks
  in one 80-minute LAN evening. The position stream now keeps flowing (frozen in place) behind every
  menu, so the sweep only catches actually dead connections. (#1014)

### 🧱 Placing blocks near a ship works again (#1023, #1031)

- **"Sand and dirt cannot be placed."** The materials were innocent: *any* placement into a landed
  ship's bounding box — which includes the ground-level air ring around the hull, exactly where
  players spawn — was silently rerouted into a ship-structure edit and rejected. Placements only
  become structure edits now when the aim ray actually hits that ship; aiming at the ground always
  places a world block. Most likely this also explains the "painted block won't place" report. (#1025)
- **The wall behind a torch was see-through.** Torches, lanterns and ladders never fill their block
  cell, but the mesher treated them as sealing neighbours and culled the wall face behind them —
  visually *and* from the collider. They now count as open space for face culling, ambient occlusion
  and light, so the wall stays a wall. (#1035)

### 🛠️ Crafting & inventory polish (#1010, #1012, #1033)

- **The craft button no longer promises what your backpack can't hold.** With 24/24 slots full, a
  recipe showed green and clickable, and the refusal arrived as an easy-to-miss toast. The client now
  dry-runs the same fit check the server enforces and disables the button with the localized
  "inventory full" notice up front. (#1019)
- The Inventory tab's first sidebar entry no longer repeats "Inventory" — it is **Backpack** now
  (German: *Rucksack*), next to the unchanged Cargo Hold. (#1017)
- Selecting an empty hotbar slot shows your gloved **hand** instead of nothing — tinted to match
  your suit's arm colour, with the usual swing on a punch. (#1037)

### 🔍 The scanner scans what you aim at (#1005, #1004)

- **The scanner looked stuck on its last subject.** It picked the nearest creature within reach by
  pure distance — including one behind you or behind a wall — and a missed scan was silent, leaving
  the old readout pinned. Scans are now aim-gated (a 25° cone around your view; point-blank always
  passes), and an empty or rejected scan says so in a toast. (#1007)
- **A guard drone no longer fires laser bolts at you through solid rock.** The shots were always
  cosmetic — damage checked line of sight — but the client drew and voiced them regardless. Ranged
  attack effects now hold fire without a clear sight line. (#1006)

### 🗒 Honest descriptions (#1029)

- The forge's description promised *faster* smelting — crafting is instant, there is nothing to be
  faster than. It now states the forge's real advantages: more metal out of every ore than the
  workbench, and the ability to refine rare ores (titanium, tungsten, uranium, diamond, …) the
  workbench can't handle. Fixed in all 14 languages. (#1034)

### 🛠️ Behind the scenes

- The crate filter travels as one new additive intent message and an additive save column via the
  usual idempotent migration — old saves simply read as "allow everything". (#1038)

  ℹ Multiplayer: the wire protocol stays **3**. The fixes split roughly evenly between client side
  (heartbeat, placement rerouting, craft gating, torch wall, hand, VEGA timing) and server side
  (respawn, pads, terrain re-stream, doors, room markers, ore) — for the full effect, host and
  clients should both update.

## [2026.8.14] — 2026-08-14

The shipshape release. After the last two versions turned the game into something you play with other
people, we went back over every one of those multiplayer fixes line by line and checked them against
the code instead of against our memory of writing them. All of them hold. But the walk-through found
six seams where the new features stopped just short — a pause that stopped the clock without stopping
what people could do, space actions still measured from the wrong cockpit, an observer left in the void.
No new features here; this release makes the last two honest.

### 🛰 Every pilot acts from their own cockpit (#994)

- **"Out of range" while you were sitting right next to it.** An earlier fix gave each pilot their own
  flight simulation for collisions and damage — but the *actions* you trigger yourself still measured
  from whichever ship had reported its position to the server last. With two of you over the same
  planet, a shot at an asteroid in front of you could be rejected because your wingman was far away,
  and a tractor beam could reach out from somewhere you had never been.
- Firing (range **and** aim), salvage collection, tractor pulls, station boarding, EVA structure edits
  and the dock/interior return spots now all use the position of the pilot performing them. The passive
  tractor tick collects into each pilot's own hold.

### ⏸️ A held pause really holds (#995)

- **The pause stopped the clock, not the hands.** When everybody holds the world paused, the
  simulation stops — but the server kept accepting whatever players sent it. A stock client sends
  nothing while it is in the pause menu, so nobody noticed; a modified one could hold the world frozen
  for the full ten minutes, with hunger and enemies switched off, and mine and build the whole time.
- Gameplay intents are now dropped at the door while the world is held. Resume, chat, saves, admin
  commands and everything read-only stay live, so a pause still behaves like a pause.

### 👁 Watching admins survive a pause — and stop taking pads (#996)

- **An observer flew into nothing.** A watching admin does not block a group pause and does not count
  towards one — but the terrain stream was switched off with the rest of the world, so an observer who
  kept flying during a hold ran out of loaded world and into the void, for up to ten minutes.
  Observers keep receiving chunks while the world is held.
- **An observer no longer claims a landing pad.** Landing one on the body they were already at
  reserved a communal pad, parked a ship and marked them as aboard it. Spectators are now left out of
  pad occupancy at the single place it is derived, which also closes the same leak on the travel path.

### 🧑‍🚀 A newcomer's respawn point is their own (#997)

- **You could wake up inside the host's ship.** On a world configured without a starter ship, a new
  player's respawn anchor was read while the server still had the *previous* player's ship selected —
  so the host's heal tank was saved as the newcomer's spawn. This is the last echo of the origin-spawn
  bug fixed earlier; the default configuration was never affected.

### 🧹 A failed join cleans up after itself (#998)

- **A half-finished join left a ship behind.** If a join failed after the player's ship had already
  been parked, only the session was cleaned up — the ship stayed on the world as an ownerless prop
  nobody could fly or remove. The parked ship is now torn down with the failed join (deliberately
  without saving the half-restored state).

### ✨ Multiplayer polish (#999)

- **A nameplate no longer floats where a player used to be.** When a remote avatar is hidden because
  its updates stopped, its name tag went with it — before, the tag hung in mid-air for the three to
  ten seconds until the body was removed.
- **The star map stops claiming the pads are full** when the only pad left is the one reserved for
  *you* — the same fix the flight chooser already got.
- **The number keys in the pad chooser pick the pad on the label**, not the pad in that position in
  the list.
- **The server's chunk-stream rate cannot outrun the client any more:** it is clamped below what a
  client can absorb per frame, so a raised setting cannot manufacture the backlog the pacing exists to
  prevent.

### 🛠️ Behind the scenes

- Ahmed Mohamed Abdelhady Kamel's networking-test series continues: registering the same message type
  twice is now caught by a guard instead of silently keeping one of them (#993).
- The audit that produced this release is covered by tests: intents arriving during a hold, chunk
  streaming while paused, per-pilot space actions and the chunk-cap invariant under a raised setting.

  ℹ Multiplayer: the wire protocol is unchanged (**3**). Only the floating nameplate and the pad
  number keys are client-side fixes; everything else lives on the server, so **the host's version
  decides** whether the pause, space-action and observer fixes apply to a session.

## [2026.8.13] — 2026-08-13

The crewmate release. The last version put several players into one world for the first time; this one
is what the evenings after that turned up. Almost everything here is something that was *there* but
unreachable: a trade you could ask for but never accept, a break only one player was ever allowed to
take, paintwork nobody else could see, your own landing pad refusing you, a world rule hidden under a
button. Add a sea that stopped drawing surfaces that were not there, a world that fits in a quarter of
the memory, and a worlds portal that now speaks all fourteen game languages.

### 🤝 A trade request can finally be accepted (#981)

- **T did nothing — for both of you.** Asking a nearby player to trade told them "someone wants to
  trade" in the chat line, and that was the end of it: there was no window, no key and no way at all to
  say yes, so no player-to-player trade could ever be opened.
- An invitation now opens an **Accept / Decline** window, exactly like a docking request, and accepting
  opens the trade on both sides. The asker gets a confirmation that the request went out.
- The keys also stop swallowing themselves: T and K are offered as far as the server's trade range
  reaches, instead of one metre closer, where pressing them produced no reaction whatsoever.

### ⏸️ Multiplayer pauses too — once everybody is in the menu (#973)

- **A break is a break for the whole crew.** Until now only a player alone in a world could pause it;
  in multiplayer the Esc menu said "Paused" while hunger drained, creatures hunted and night fell
  behind it. Now the world stops as soon as **every** player is sitting in their pause menu, and runs
  again the moment one of them presses Resume.
- **The dialog tells you what it is waiting for** — "Paused 1/2 — waiting for: Severin" — instead of
  claiming a pause that is not running. In 14 languages.
- Nobody can pause a world out from under anyone else: it takes everybody. Watching admins in observer
  mode neither block a pause nor count towards one.
- **A friend whose game crashes mid-break no longer holds up the room.** Their name and slot are
  released on the usual budget, and a world where every paused client died wakes up instead of sitting
  frozen (follow-up to #964).

### 🎨 Other players wear their own paintwork (#982)

- **Everyone else looked like a factory-fresh suit.** A player's self-painted face and body paint were
  only ever sent *to* them when they arrived — nobody already in the world was told what the newcomer
  looks like, and nothing re-sent it when someone travelled, landed or boarded a station. Your friends
  only saw your artwork if you happened to repaint yourself while they watched.
- Appearance is now exchanged both ways on every arrival, so you see each other's work straight away.

### 🛬 You can land on your own pad again (#977)

- **"Pad 2 is occupied — by yourself."** Your landing pad stays reserved while you are up in space, so
  nobody parks a second ship on top of yours. But the chooser showed that reservation to *you* as
  taken, with your own name under it, and it only lets you click free pads — so the one pad your ship
  is actually standing on was the one place you could not land.
- Your pad is now drawn as yours, in cyan, and stays selectable — in the flight chooser and on the
  world map. Pads held by other players stay blocked exactly as before.

### 🔌 The join dialog offers the port you actually need (#978)

- **Joining a friend's world takes one number less.** "Join server" now prefills **31550**, the port a
  world hosted from inside the game listens on — the only kind of server this dialog is used for.
  Official worlds keep arriving with their own address from the Official Worlds menu.
- The hint next to the field still names the dedicated-server port (31415) for anyone typing in a
  server address by hand, and what you type is remembered for the next time the dialog opens.

### 🖥 Two things the host screen was keeping to itself (#983, #984)

- **A world rule you could not switch on (#983).** "Keep ship when destroyed" was drawn *underneath*
  the footer buttons of the world options page, which swallowed every click on it — the newest rule in
  the list was the one rule nobody could set. The rows sit tighter now and the whole column ends clear
  of the buttons again.
- **The host now sees the address to read out (#984).** Your own join address only ever appeared after
  worldgen had finished, in the chat scrollback — so the person hosting had to go looking for the very
  number everyone was waiting on. The host bar shows **"Your address: ip:port"** with a **Copy**
  button while the world is still generating.

### 🧑‍🚀 Admin commands finally accept player names with a space (#980)

- **`/tpp mincraft Fan` works.** Commands that take a player name only ever read the first word of it,
  so any name with a space came back as "target player not found" — as if that player did not exist.
  The name is now simply the rest of the line, for `/tpp`, `/where`, `/builds`, `/kick`, `/paintwipe`
  and the trailing name in `/give iron_plate 5 mincraft Fan`.
- **Capitalisation no longer matters** for `/tpp` and `/give`: `/tpp marcel` finds *Marcel*, the way
  `/where` and `/goto` always did. Quoted names (`/tpp "mincraft Fan"`) and the `@Name` habit from
  other games are accepted everywhere too.

### 🌊 Deep water stops growing ghost surfaces in the distance (#987)

- **No more water planes hanging in mid-water.** Far away, an ocean was only streamed up to a fixed band
  above its seabed, and the game drew that cut-off as if it were the water's surface — flat panes floating
  at odd heights, with thin glowing "waterfalls" running down their edges. Distant seas are now streamed up
  to their real waterline, so what you see out there is the actual surface.
- **Nothing fake at the edge of the loaded world either.** Water and glass no longer draw a face toward
  terrain that has not arrived yet, which also removes the brief flicker of a false surface while a new
  area streams in.

### 🧠 The world takes a quarter of the memory to look at (#966)

- **Chunk meshes are far lighter.** Every visible chunk was stored twice — once on the graphics card
  and once again in main memory — and each corner of every block carried a pile of full-precision
  numbers it never needed. Both are fixed: the spare copy is gone and the data is packed, so the
  terrain around you costs roughly a quarter of what it did. A long session at the largest view
  distance was reaching 1.8 GB; the terrain part of that is now a fraction.
- Nothing about how the world looks changes — same geometry, same lighting, same colours.

### 🌍 The worlds portal now speaks all fourteen game languages (#970)

- **play.blocksbeyondthestars.de is no longer German/English only.** Creating an account, making a
  world, setting a join password, reading the community rules — all of it now renders in every
  language the game itself ships. Pick yours from the globe in the page header, or from the list at
  the bottom of every page; the choice is remembered.
- **A first visit lands in your own language.** The browser's language preference is matched against
  all fourteen now, not just German and English.
- **The in-game rules screen follows.** The community rules are single-sourced with the portal, so
  the rules the client shows before signup arrive in the player's language too.
- **Browser play greets you in your language** — the loading screen behind `/play` is localized, and
  the portal's Play button hands your language to it.
- Impressum and Datenschutz keep their German bodies (they are the legally authoritative text) and
  now carry a plain-language summary in your own language above them.

### 🐞 Fixed

- **Landing back on the planet you launched from puts you back in your ship (#971).** Picking a
  different landing pad in the chooser parked the ship there but left *you* standing at the pad you
  launched from — often thousands of blocks away, so it looked like the ship had vanished. The
  touchdown now moves you with your ship, exactly as a landing on another planet already did.

### 🛠️ Behind the scenes

- Ahmed Mohamed Abdelhady Kamel's test series continues with the networking codec: every top-level
  message must be registered before it can be sent, and CI now fails when a new one is not (#979);
  a roundtrip and byte-flip fuzz suite pins the rule that a malformed packet must never take the
  server tick down (#989).
- The world options page grew a layout guard: a test reads the page's own source and fails with the
  arithmetic in the message when an appended row would run under the footer — the exact way #983
  went unnoticed.

  ℹ Multiplayer: the wire protocol is unchanged (**3**), but trade invitations, the shared pause and
  other players' paintwork are new messages — they only work when the client **and** the server run
  this version.

## [2026.8.12] — 2026-08-13

The shipwright release. Until now the ship you flew was one the game handed you; from this version
you lay a keel on a planet, build the hull block by block, and a shipwright's check at the helm
decides whether it is airtight enough to fly — and how it flies is whatever you built. The other
half of this release came out of a long LAN evening with a real crew: ghost ships that were never
there, pilots frozen mid-air, a landing that hung forever on "Reading landing pads…", and a game
that stopped dead the moment you alt-tabbed. All of that is fixed.

### 🚀 Build your own ship — keel to commissioning, anywhere on a planet (#948, #949, #950)

- **Lay a keel, build a ship.** The new blueprint-gated **ship keel** can be placed anywhere on a
  planet surface (no landing pad needed) and founds a construction site. Build the hull onto it block
  by block — up to **15×15 blocks, 15 high** — with a helm, at least one engine and a door.
- **Commission it at the helm.** Pressing E at the new **ship helm** checks the build the way a
  shipwright would: big enough, exactly one helm, an engine, a door, and an **airtight hull** (glass
  and doors seal; every gap is a no). Pass, and the build becomes your active ship, parked right where
  you built it — launch from the menu as usual.
- **It flies the way you built it (#949).** Hull strength grows with the hull, speed and handling come
  from engines versus weight: a light frame with spare thrust darts around, a brick with one engine
  limps. Re-edit your ship on foot any time — take the engine out and the launch check grounds it
  again until you put one back.
- **Half-built ships are safe.** The construction site survives rejoins, world trips and logouts (it
  is saved with your fleet); dismantling the last block returns the parts and cancels the build.
- **Under the hood:** ship hull edits are now saved **per ship** instead of one shared pile for the
  whole fleet, so switching ships no longer re-applies another hull's edits onto the wrong design.

### 🛰 Flying together actually works now (#954, #955, #956, #957, #958, #959)

A LAN evening with several players in one world turned up six separate faults. Every one of them is
fixed:

- **Ghost ships stopped haunting the sky.** Another player's ship was spawned as a static hull with
  no collision — a decoration that looked like a ship, sat where the ship no longer was, and could
  not be hit. Worse, when a friend switched ships, *your* hull was replaced by theirs. Remote ships
  are now their own thing, and switching a ship only changes your own.
- **Pilots stopped freezing in mid-air.** Remote players jerked and then hung motionless because the
  smoothing window was shorter than the interval the positions arrive in, and a single missing update
  deleted the avatar outright. Movement is smooth again, a short gap is ridden out, and a player who
  really is gone fades after three seconds instead of leaving a statue behind.
- **Damage lands on the right ship.** Collisions and hostile fire were computed once for the whole
  instance, so an asteroid one pilot hit could bill another pilot's hull, and shields regenerated for
  the wrong ship. Each pilot now has their own flight simulation.
- **"Reading landing pads…" no longer hangs forever.** Requesting the pads of the world you are
  already at could go unanswered, and the client waited on it with no way out — the flight was simply
  over. The request is always answered now, the client retries once and then tells you it timed out
  instead of locking up.
- **Landing back on the world you launched from shows the real world again.** The client used to keep
  its stale idea of the terrain, so blocks that had been mined were back and blocks that had been
  built were missing. A landing at your home body now resyncs the world, the ships parked on it,
  stations, doors and the weather.
- **Landing pads stay yours while you are in space**, instead of being handed to someone else the
  moment you launched.

### 🧊 Alt-tab, crashes and the ghost-block storm (#963, #964, #965)

- **Alt-tabbing froze the game.** The client stopped running the moment it lost focus, while the
  network connection stayed up and kept piling up messages — so switching to a browser for ten
  seconds meant coming back to a frozen client with a mountain of backlog to chew through. The game
  now keeps running in the background, and incoming data is paced across frames instead of arriving
  as one wall.
- **A crashed client can rejoin.** After a crash your old session lingered on the server — in one
  playtest for **22 minutes** — and rejoining with the same name was refused because "you" were
  already connected. Rejoining with the same name and your own player token now evicts the dead
  session, and sessions that go silent for 90 seconds are dropped on their own.
- **Mining no longer floods the world with ghost blocks.** Every click sent the mining action
  **twice**, and each stray hit could trigger a full re-send of the chunk — with several players
  mining, that storm was enough to make blocks reappear and vanish. One click is one hit now, and a
  chunk is re-sent at most once every ten seconds.
- **Two memory leaks closed:** the minimap and the shape-icon previews threw away their old textures
  without freeing them, and chunks far behind you were only unloaded while you were moving — stand
  still in a big world and nothing was ever released.

### 🎯 The hotbar's slot actions are findable — and work on pad and touch (#935, #940)

- **The feature had no tell at all.** Recolouring, reshaping and swapping a stack from the hotbar
  (new in the last release) was a middle-click that nothing on screen mentioned. Now the controls
  hint names it while the selected slot holds an item, and a small key badge floats over the selected
  cell — bright when colour or shape apply, dim when only swapping does.
- **The verb menu became a radial pie.** Swap, Colour, Form and Close sit as four quarter-ring wedges
  around the cursor; wedges that cannot apply to the held stack stay visible but inert.
- **Gamepad and touch reach it too.** On a pad, clicking the right stick opens the pie and the stick
  navigates the wedges; on touch, a "…" button beside the hotbar arrow opens it, and it only appears
  when the pie could actually open.
- **Mouse buttons read as words.** HUD hints showed raw engine names like `Mouse2`; they now print
  the localized short name in all fourteen languages.

### 🛡 Moderation: name screening, operator pings and visible paint reports (#938)

- **Offensive names are screened at every door.** The block list now sees through accents, spacing,
  punctuation and leetspelling, and a second, softer tier flags a borderline name for review instead
  of blocking it outright. The screen runs at the world list, at the join gate *and* on the game
  server itself, so a name cannot slip in through a side entrance.
- **The operator gets pinged.** Blocked and flagged joins, crash reports and player reports can now
  push a notification to the world's operator (opt-in, off by default for self-hosters).
- **Reported paintings and shapes reach a human.** `/reportpaint` and `/reportshape` used to end in a
  log line; they now travel to the same inbox as crash reports, with the offending image attached.

### 🐛 Fixes

- **"Host Game" worlds could not be joined with the prefilled port (#936, #960).** A world hosted from
  the game menu listens on **31550**, but the join dialog prefills the official-server default
  **31415** — so joining a friend's world with the untouched field silently timed out until someone
  guessed the number. The dialog now names both defaults next to the port field, in all fourteen
  languages, on Windows, macOS and Linux alike.
- **The browser version blamed the wrong thing when the arcade worlds were full (#936).** A full
  arcade showed the generic "could not start" error, which reads like a broken game. It now says the
  worlds are full — and that singleplayer is always open.
- **The hotbar's Swap and Colour panels covered their own buttons (#953).** The Back/Close row sat on
  top of the last row of backpack slots (two slots unreachable, their clicks stolen) and the stow
  button floated outside the panel entirely. Both panels grew; the slots kept their size, so the
  touch and gamepad targets from this release are unaffected.

### 🛠️ Behind the scenes

- Ahmed Mohamed Abdelhady Kamel's test series grew to twelve pull requests — this release adds
  deterministic randomness, noise generation, chunk modifiers and `BlockId` (#934, #944, #946, #947).
  His credits entry now describes the series instead of listing individual types (#951).
- A CodeQL log-forging alert on the join gate's world id was closed by routing it through the existing
  log sanitizer (#945).
- New regression tests lock in this release's multiplayer work: the LAN playtest faults, the reconnect
  and ghost-session rules, and the client's receive budget (which must stay above the server's own
  send budget, or it would manufacture the very backlog it is meant to pace).

  ℹ Multiplayer: the wire protocol is unchanged (3), but the fixes above only take effect when both
  the client **and** the server run this version.

## [2026.8.11] — 2026-08-11

The tempest release. Weather stopped being a coin flip and became something with a temper, a
direction and a price — and every creature the generator invents now has a voice of its own to be
heard over it. Closer to home: the paint editors grew a fill tool and twice the palette, the hotbar
learned to recolour and reshape a stack without opening a single menu, ladders keep the wall you
gave them, and the Esc key finally stops the world you can actually see.

### 🌦 Weather overhaul: episodes, wind, alien skies and real stakes (#900)

- **Every world used to have the same weather.** The weather randomiser was seeded from the save seed
  alone, so all worlds in a save ran the identical sequence in lockstep — and a restart replayed it.
  Each world now has its own.
- **Weather comes in episodes.** It builds, holds and fades instead of switching on and off, with its
  own strength each time, so no two storms are alike. Every world has its own temper: some flip
  between squalls, others brood under one sky for minutes.
- **The day and the season have a shape.** Storms build through the afternoon, mist gathers around
  dawn, and a slow wet/dry season rides on top of it all.
- **New weather:** drizzle, sleet, ground fog and whiteout fog, gales, blizzards and heatwaves — plus
  the genuinely alien: **acid rain** on toxic worlds, **ember fall** on volcanic ones, **spore blooms**
  in jungles and swamps, and **ion storms** and **meteor showers**. Airless moons and asteroids get
  weather for the first time; overcast worlds are no longer frozen under one grey sky.
- **Weather moves.** Fronts drift across the world, so you can watch a storm arrive and pass, and
  mountain tops sit in cloud and snow while the valley below stays clear.
- **It matters now.** Corrosive and falling weather drains your suit out in the open, so a roof is a
  real answer. Rain waters planted flora. Scanners lose range in blown grit and charged air. Animals
  hunker down. Snow settles on the ground and melts again when it warms up.
- **…and it can pay.** An **ion storm charges an exposed suit**, a **spore bloom** fattens the harvest
  — sometimes the right move is to walk into the bad weather. The new **weather scanner** reads what
  is coming before you set out.
- **Sights and sounds:** lightning lights the whole landscape now, thunder rolls in late from a
  distant strike, the sky's speed follows the real wind, a weather chip sits in the HUD in all
  fourteen languages, and there are seven new weather soundscapes.

### 🐾 Every generated species gets its own voice (#901, #902, #903, #904, #905, #906, #907)

- **The voice was never a generated trait.** The client picked a call sample by hashing the species
  id — and ids run `sp0`…`sp8` and repeat on every planet, so the whole game had about **nine voices
  per habitat, forever**, no matter how many worlds you visited. Combat cues were worse: a 6-slot
  bank keyed only on size and hostility, so every large hostile creature in the universe screamed
  out of the same five files.
- **Every species is now issued a voice genome**, derived from its world and from the body it
  already has: a base call, an optional second call layered behind it, a timbre treatment, a phrase
  of 1–7 pulses at its own spacing, a pitch contour across that phrase, and its own calling rate —
  from a 2.8-second chatterer to a drifter that speaks once every 55 seconds.
- **You can hear the body.** An **eyeless cave dweller** fires a rising train of 4–7 clicks, because
  it navigates by sound. A **titan** lets out one slow bellow every 14–30 seconds. A **medusa** is
  nearly silent — one drawn-out drone, half a minute apart. A **pack hunter** barks one or two short
  saturated bursts on a falling contour. Horns ring, gas sacs muffle, limbless bodies waver, skittish
  animals sound thin and quick. **Combat cues inherit the same timbre**, so a creature's roar
  belongs to that creature.
- **The scanner names the call** — "Calls in rapid clicks", "Calls in slow, deep bellows" — in all
  fourteen languages, making a voice as readable a trait as colour.
- **21 new recorded calls** top up the thin habitats (water had **five**), plus lava, air, amphibian
  and land; all 69 call assets now ship mono, which halves both memory and audio processing.
- Growing a call pool no longer re-rolls every existing species' voice in that habitat: rendezvous
  hashing moves roughly 1/N of them, and only ever *to* the new call.
- Existing worlds keep every trait they had — the voice seed is folded in without consuming a single
  step of the world generator's randomness.
- A leak had to be fixed first: the sample cache was a static dictionary that was never cleared or
  capped. Per-species bakes would have grown it by ~22 MB per planet visited, with no release point
  at all across interplanetary travel — the browser tab-crash failure mode from #423, appearing
  after 20–40 minutes of play with nothing useful in the log. It now clears on world teardown and
  keeps at most 64 bakes.

### 🎨 Paint editors: fill, a findable eyedropper, 32 colours and one Appearance screen (#899)

- **Fill tool + undo.** Click to flood an area with the current colour (right-click fills with
  "empty", Shift replaces that colour everywhere in the region). It cannot leak from one box face
  onto another. Undo takes the last fill, clear or stroke back — press it twice and the change
  returns.
- **The eyedropper found its shortcuts.** **Alt+click** or the **middle mouse button** picks up the
  colour under the cursor; fill, pick and undo now sit together as one tool row.
- **32 colours instead of 16.** The new half of the palette is shading partners — a lighter and a
  darker sibling for the hues you actually shade with, two more greys and a deep skin tone — and the
  colour wheel gained a brightness column so the dark tones are reachable. Every painting drawn
  before this keeps its exact colours.
- **The canvas stopped lying.** Unpainted pixels are drawn in the colour that will really show
  through: your skin, the part's tint, or a block design's paper white.
- **One "Appearance" screen.** Face, torso, arms, legs and helmet are tabs of a single editor, with
  the base colour for the part right beside the canvas it tints and a slowly turning figure showing
  the result — including the back you just painted. It replaces nine separate menu cards.
- **Any colour for skin and suit.** Base colours come from one shared 30-colour set (the in-game menu
  and the Avatar Designer used to offer different ones) — or from the colour wheel, which is not
  limited to the list at all.

  ⚠ Multiplayer: client and server must both be on this version (protocol 3).

### 🎒 Recolour, reshape and re-texture straight from the hotbar (#924)

- **Middle mouse on the selected hotbar slot** opens a small verb panel. **Swap** exchanges the stack
  with any backpack slot; for building materials, **Colour** dyes it, makes it glow, or applies one
  of your own saved paint designs, and **Form** offers the 19 built-in shapes drawn as silhouettes of
  that very material, plus your own designed forms. The whole stack converts and lands back in the
  same slot — no crafting screen, no walk to a bench.
- **Your own painted textures now travel with the item.** A painted stack shows its design in the
  hotbar and in the swap grid, places with that design, and **mining it back recovers the design into
  the drop** — the same round trip that dye and form already made.
- The key is rebindable (`HotbarAction`). There is no default gamepad button for it yet.

### 🪜 Ladders keep their wall, and the crafted staircase is a staircase (#909)

- **A placed ladder used to store no orientation at all**, so the client re-invented which wall it
  clung to on every mesh rebuild: ladders hugged a different wall than the one you aimed at,
  free-standing ladders silently turned into poles, and mining a wall next to a ladder flipped the
  whole column. Placement now pins the real mount, and **R** cycles Auto → the four walls →
  free-standing. Ladders already standing in saves, settlements and ship layouts behave exactly as
  before; only newly placed ones are pinned. A bonus: the wall behind a ladder stops being culled away.
- **The crafted staircase placed as a plain cube**, even though stepped geometry has existed for
  shaped materials for a long time. It now has real steps, a collider that matches them, and **R**
  turns it or tips it upside down.
- **Auto uses the face you actually clicked.** Building a ramp into a corner used to snap to
  whichever neighbouring surface a fixed scan order happened to reach first; the wall under the
  crosshair now wins — a floor still wins over a wall, so extending a floor by clicking the side of
  the last slab still lays the next one flat. Preview and result are now computed by the same code,
  so the ghost can no longer disagree with what you get.

### 🔤 Long button labels stay inside their buttons (#918)

- A localized label that is wider than its button — German "Farbe aufnehmen" in the paint editor,
  and others across the menus — used to run past the button's frame. Labels now shrink to fit, which
  is what they were always meant to do; menu tabs, the sidebar headings and the touch controls get
  the same treatment. Text that already fits looks exactly as before.

### 🐛 Fixes

- **Esc paused the server, but not the world you were looking at (#908).** The pause has been a real
  server-side hold since #612 — the client was simply never told about it. So behind the dialog you
  kept **falling**, creatures kept walking, calling and lunging, bandits kept attacking, settlement
  NPCs kept strolling, and the client's own day clock kept the sun moving and the clouds sailing. A
  single-player pause now stands the visible world still too. Music, the camera and UI animation stay
  live on purpose — a completely frozen image reads as a crash, not as a pause. Also fixed: an
  invisible admin observing a world used to count as a player, silently denying the only real player
  their pause.
- **The space HUD printed "Cargo: N" straight across the hull bar (#915).** The flight overlay and
  the on-foot HUD share one coordinate space, and the cargo line sat exactly where the vitals panel
  ends *on foot* — but the panel grows by a hull and a shield row the moment you are flying a ship.
  The readout now follows the panel's live bottom edge, so no future row can collide with it either.
  While there: **hull and shield became real gauges in the flight HUD**, in the same column and style
  as the suit's bars, and they carry the low-hull blink and warning cue with them — plus a guard the
  old panel lacked, so a ship without shields stops raising a shield alarm. The instrument line is
  back to `SPD/THR/HDG`. An EVA is unchanged.
- **Dyed, glowing, shaped or painted stacks showed a raw key instead of a name (#927).** A modified
  stack carries its modifier inside the item key (`snow#t8fd030`), and three UI surfaces looked that
  composite key up in the translation table, where it does not exist — so the hotbar caption, the
  pickup feed and the new slot-action panel printed `[item.snow#t8fd030.name]`. They now show the
  real name plus what was done to it: "Snow · dyed", "Snow · slab", "Snow · painted". Two of the
  three sites date back to the dye era and were only hidden by the hotbar caption's truncation.
- **The French credits screen was one long line.** Every line break in the French credits text was
  double-escaped, so the whole screen — family, contributors, playtesters, licences — ran together
  with visible `\n` markers instead of breaking into lines. The other thirteen languages were fine.

### 🛠️ Behind the scenes

- Ahmed Mohamed Abdelhady Kamel joins the credits for the first dedicated unit tests covering
  the core world types: `Vector3i`, `ChunkCoord` and the `Frequency` tuning invariants (#917,
  #921, #923, #926).
- More of the quiet foundations got test coverage: the server presets, the mission validator's
  contracts, and the localizer's key resolution, English fallback and active-locale precedence
  (#928, #930, #931, #932).
- Translation PRs get a faster, focused CI lane: a pull request that touches nothing but
  `data/locales/*.json` now runs exactly the test classes that read the locale tables (found by
  mutating every translated string and collecting what fails) instead of the full four-runner
  matrix. Pushes to `main` and releases still run the complete suite (#922).

## [2026.8.10] — 2026-08-10

The polyglot release. In one week the game went from four languages to **fourteen** — Dutch,
Brazilian Portuguese, Polish, Turkish, a finished Italian, plus Russian, Ukrainian, Simplified
Chinese, Japanese and Korean, each a complete 3048-key pass over every menu, block, recipe,
tooltip and story line. Getting the non-Latin five in meant teaching the client a font it never
had. Alongside that: your astronaut is now paintable head to boot, and the animals stopped
sounding like a copy-paste of themselves.

### 🌍 Fourteen languages (#881, #883, #884, #885, #886, #887, #888, #889, #891, #890, #892, #893, #895)

- **Ten new complete locales.** Nederlands, Português (Brasil), Polski, Türkçe, Русский,
  Українська, 简体中文, 日本語 and 한국어 each ship a full 3048/3048 main-table pass plus the
  68-key VEGA prologue story pack — and **Italiano is finally complete** (15.5 % → 100 %). All
  of them clear the settings picker's coverage gate, so they simply appear in the language list;
  the game also picks your OS language on first run. The LLM mission backend answers in the new
  languages too, and the content-error dialog speaks them before any locale file has loaded.
- **Italian keeps its human translation.** The top-up fills only missing keys, so the
  **473 keys hand-translated by [@alessandroquirino-lab](https://github.com/alessandroquirino-lab)
  survive bit-identically** — community review continues in #625.
- **A font pipeline for non-Latin scripts.** Rajdhani covers Latin only, so Cyrillic and CJK
  would have rendered as empty boxes. The UI font now carries a fallback chain: full Noto Sans
  for Cyrillic/Greek (620 KB) plus Noto Sans SC/JP/KR **subsets built from exactly the glyphs the
  translations use** — 794/812/196 KB instead of ~16 MB each, so the browser build grows by
  ~2.4 MB rather than ~50 MB.
- **Tone, not just words.** Every language got register instructions — informal "je/jij", "ty",
  "sen", "você", "ты"/"ти", Japanese です/ます, Korean 해요체 — and a homoglyph pass cleaned Latin
  lookalikes out of Cyrillic words. Dutch got a post-pass for the IJ digraph (IJzererts, not
  Ijzererts).
- **The translation tool got fast.** Chunks now translate concurrently (`--workers`), turning a
  full 61-request language pass from the better part of an hour into minutes — which is why ten
  languages fit into one release.
- Known limits: native-speaker review and an on-screen overflow check are pending for the new
  locales (CJK and Cyrillic strings run long), and chat characters outside the subset show
  placeholder boxes in the browser build (desktop falls back to OS fonts).

### 🎨 Paint your whole astronaut, not just the face (#874, #875, #882)

- The pixel editor that used to draw only your face now opens for **torso, arms, legs and the
  space-suit helmet**. Each face of the part is painted **full-size on the 512 px canvas** — the
  same 16 px cells as the face editor — with the part's other faces stacked beside it as live
  labelled tiles you click to switch to. The whole-part overview repaints while you draw.
- **Arms and legs are painted per limb**, not mirrored, so you can go asymmetric. Torso has no
  top, boots have no soles, and the helmet has no front — it's open, your face stays visible.
- Unpainted pixels fall through to the part's tint colour, so the existing colour pickers keep
  working underneath a painting, and an unpainted avatar looks exactly as it did before. Your
  paint is saved with your character and shown to everyone else in multiplayer.
- Fixed from the first playtest: painted parts rendered inside-out (hollow shell, near face
  missing) because the generated meshes' triangle winding was inverted.

### 🐾 The animals stopped repeating themselves (#876, #877, #878, #879, #880)

- **Every call is a little different now.** Idle, alert, attack, hurt and death cues jitter their
  pitch ±7 % and volume ±15 % around the species' voice — recognizably the same animal, never
  twice the same sound. Planet enemies jitter subtler (±5 %) — they are machines.
- **Animals answer each other.** Roughly one in five idle calls schedules a quieter reply half a
  second later from a slightly offset spot, so a herd reads as a conversation instead of a
  metronome.
- **26 new recorded calls**: a second take for all 22 signature calls, picked 50/50 at call time,
  plus four new voices for thin habitats — `burble` (water), `sizzle` (lava), `keen` (air) and
  `thrum` (caves).
- **Cave echo and underwater muffle finally work in the browser.** Unity Web silently ignores
  audio filter components, so both effects had simply never played on glitch.fun. They are now
  **baked into the sound itself** — a small Schroeder reverb with a 0.9 s tail and a 680 Hz
  low-pass, rendered once per clip and cached — which also makes the cave sound identical on
  every platform.

### 🐛 Fixes

- **HUD toasts speak your language again.** Five server notices — the space-zone return, trade
  window close, docking status, respawn notice and respawn options — printed the raw message key
  (`@srv.space.returned`) instead of the translated sentence.

### 🛠️ Behind the scenes

- The marketing screenshot set (DE + EN) was regenerated on the current continents worldgen, and
  the capture tool learned sandbox worlds, toast-free frames and a planet-aimed space shot.
- New `tools/wix-i18n/` tooling audits, creates and imports the website's translations, so
  blocksbeyondthestars.com can follow the game into all fourteen languages.

## [2026.8.9] — 2026-08-09

A small, sharp follow-up to the shaper release. The headline is pure building comfort: rotate
**any** block before you place it — furniture included — with a ghost preview hovering in the
world so you see exactly what a right-click will give you. Behind the scenes it closes two
long-hunted save/spawn bugs — the base you built beside your ship no longer vanishes on
reload, and fresh spawns stop waking up entombed at the world origin — and stretches the
research tree so knowledge stays worth hunting past the first evening.

### 🔄 Rotate any block before placing (#863, #866)

- **Furniture obeys the rotate key.** Beds, campfires, rugs and flower pots turn with **R**
  before placing, cycling Auto → four quarter turns → Auto. Yaw-only by design: the up-face
  stays pinned, so furniture turns but never tips — sitting, healing, warmth and home-spawn
  keep working exactly as before.
- **A ghost shows what you'll get.** A translucent hologram-blue preview of the held form
  hovers in the exact cell and orientation a right-click would place. It is built from the
  same geometry the world mesher uses, so built-in shapes AND your own custom forms preview
  true. Auto mode mirrors the server's derivation exactly; parked-ship cells get no ghost
  (structure edits have their own rules).
- **Rotation speaks human now.** The HUD toast says "Upright / Upside down / On its side ·
  90°" instead of axis-speak ("+X · 90°"), localized in EN/DE/FR/ES. And while a rotatable
  block is held, the controls hint appends "R rotate · Shift+R back" — the rotate key existed
  before but was undiscoverable in-game.
- **Shift+R cycles backwards.** One overshoot no longer costs a full lap through all 24
  orientations.

### 💾 The base beside your ship survives a reload now (#870, #871)

- "Singleplayer doesn't save my game" — build beside the starter ship, quit, reload: the
  build was gone. The save itself was written correctly and then **deleted on the next
  join**: a one-time migration meant to erase legacy stamped ship hulls ran on **every**
  placement of the landed ship (join, landing, respawn, ship switch …) and wiped all
  persisted block edits in a box around the parked ship — footprint plus a margin ring,
  and 8 blocks underground, exactly where a new player builds first (mined tunnels
  refilled too). Now new worlds never run that cleanup at all (they can't carry legacy
  hulls), and old saves clean **once per pad**, recorded in the world metadata — builds
  placed afterwards are safe forever. Also fixed on the way: the chunk re-stream after a
  cleanup skipped the box's max faces, the source of the lingering client-side ghost
  blocks.

### 🛬 Fresh spawns no longer wake up entombed at the world origin (#865, #867)

- On every join, the client streamed position reports **before** it had processed the
  server's spawn — from the scene-default transform near the world origin, falling through
  unloaded terrain. The server trusted them and overwrote the freshly computed ship spawn
  within ~100 ms; the buried-player rescue then found the player sealed in the origin column
  and dug them out into a random cave, up to 10,000 blocks from their ship. This was the
  root cause behind the void-fall reports on fresh worlds (#834). Fixed on both ends: the
  client now freezes entirely (no gravity, no input, no movement reports) until it has
  adopted its spawn, and the server arms a spawn-adoption gate after every authoritative
  placement — join, travel landing, respawns, rescues — dropping far-away ghost reports
  until the client proves it took the spawn. The server gate protects old clients too.

### 🔬 Research pacing: the tree unlocks like a journey again (#862, #864)

- The blueprint tree still unlocked too fast: knowledge thresholds were compressed (64 % of
  blueprints at 20 or less), so a normal first session on the starter planet knowledge-satisfied
  ~60 of 70 blueprints within 1–2 hours, leaving materials as the only brake. Thresholds are
  now stretched nonlinearly: starter blueprints (≤ 10) stay exactly where they are, the
  mid-tier moves ~×2.5 (15 → 40, 40 → 100), the top end ~×2.2 (100 → 220) — endgame now lands
  around 200+ knowledge, matching the story-beat thresholds that already assumed the larger
  scale. Data-only: prerequisite chains stay strictly monotonic, scan/tame/minigame income and
  story pacing are untouched, and banked knowledge plus everything already unlocked stays
  yours.

### 🎨 Six blocks got their real faces (#868, #869)

- Ladder, stairs, station core, trading post, mission board and storage container never had
  a real texture — the atlas painted a flat procedural colour tile, and the inventory,
  hotbar and crafting icons showed the same blank tile. All six now ship proper generated
  textures, fixing the item icons and the in-world block faces in one pass — the same
  treatment every other machine and furniture block already gets.

## [2026.8.8] — 2026-08-09

The shaper release: design your own block shapes in a 3-D editor and build with forms nobody
else has — then pass them on as stencils or share codes. Around that headline the update
clears a whole evening of playtest walls: you can finally dive (and build!) under water, a
full backpack no longer stops the drill, your ships survive leaving and reloading a world,
and creatures stopped walking through walls.

### 🧊 Eigene Formen — design your own block shapes (#842–#847)

- **The shaping tool** (workshop, cheap blueprint — the paint tool's twin): right-click and a
  **3-D form editor** opens. You draw one horizontal layer at a time with the layer below
  ghosting through, mirroring and copy-layer-below at hand, a **4³/8³ grid toggle**, a live 3-D
  preview built from exactly the geometry the world will render, and a detail counter that keeps
  a form inside the collision budget.
- **A form is a real shape.** Craft it onto any material through the normal 1:1 shape exchange —
  it places, mines, stacks and persists like any built-in ramp or panel, **collides exactly as
  it looks**, and its hotbar icon is its own silhouette. Up to 45 custom forms live per world,
  registered once and shared by everyone playing in it.
- **A "My forms" library that travels.** Saved forms live on your machine, world-independent —
  just like the paint library. Saving under the same name replaces, so refining a form doesn't
  leave a trail of near-duplicates.
- **Three ways to share.** Aim the tool at a block someone else shaped and the editor opens
  pre-loaded with their form, credited to its designer. Stamp a **stencil** and trade it as a
  normal item — right-clicking it files the form into your library. Or export a **share code**,
  a text snippet you can post anywhere; codes are fully validated on import.
- The **paint library** caught up on the same comforts: designs carry player-chosen names and a
  designer credit when copied off a block, and paint got the same export/import share codes.

### ⛏️ A full backpack no longer stops the drill (#853)

- Mining used to be refused outright once your backpack and cargo hold were full — the block just
  would not break. Now it always breaks, and whatever does not fit lands on the ground as a small
  block packet. Packets **stack**: further overflow joins the bundle already lying there instead
  of littering one per block, and an area drill's whole burst leaves a single packet. Walk near
  one with room to spare and it flows back into your inventory by itself — no key, no prompt.
  Packets survive saving and reloading, and a dyed or shaped block keeps its own stack inside the
  bundle. Defeated creatures drop their loot on the ground the same way instead of it being lost.
  (Mining out in space keeps the old refusal: there is no ground to drop onto, and the block
  simply stays put.)

### 🌊 Under water at last: dive down, build up (#858, #851)

- **You can actually dive now (#858).** Swimming down in deep water instantly bounced you back onto
  the surface, once per second, with "You were stuck in the rock — dug out." The rescue that frees
  players sealed inside blocks mistook every submerged swimmer (and every ladder climber, and anyone
  in a kelp forest) for a player entombed in rock, because water counted as a solid block in the game
  data. Water, ladders, torches and lanterns are now correctly non-solid, the rescue only triggers on
  blocks that can really trap a body, and it still frees players genuinely buried in stone. NPCs keep
  treating water as a wall — nothing wanders into ponds or spots you through a lake.
- **You can build under water (#851).** Every placement while swimming was refused with "Target is
  not empty" — the cell you aim at under water holds water, and the server only accepted air. A block
  now displaces water or lava, so underwater walls, pillars out of a lake and a dry room on the
  seabed are possible at all; water only yields to a tier-3 mining beam, so before this there was no
  way around it either. Doors and torches keep their refusal: a door lives in an air cell the water
  would flow straight back into, and a torch is an open flame.

### 🚀 Your ships survive a reload (#848)

- "I start a world, leave the game, load it again — and my ship is gone." Two save gaps, both
  data loss, both closed. The **landing pad** you parked on was never saved: a reload re-parked
  the ship on the first free pad — pads are spread across the whole globe, so the ship could end
  up thousands of blocks from where you stood. And only the **active** ship was saved at all:
  every other ship you crafted or claimed from a wreck was silently deleted by the next load,
  cargo included. Now the pad and the **whole fleet** persist, each ship with its own cargo, and
  crafting, claiming a wreck or switching ships saves immediately instead of waiting for the next
  autosave. Existing saves migrate automatically — the ship you had is still there.

### 🐾 Creatures respect walls now (#855)

- Creatures and insects could pass through walls and closed doors — a drone circling your base
  would drift straight through the wall, and butterflies fluttered through ceilings. Creature
  movement is now blocked by the world for **every habitat** (walkers, swimmers, fliers): body
  and path are checked the same way NPC movement already was, herds spawn outside walls instead
  of inside them, and a companion stopped by a wall catches up through a 24-block leash instead
  of clipping after you. The small ambient fauna got the same treatment: flies, hoppers and
  crawlers veer off at walls, stay out of ceilings, and crawlers sit on the surface instead of
  half inside the ground. Grass no longer counts as a wall for NPCs.

### 🎮 One evening's playtest, nine fixes (#833–#841)

- **Creative and Sandbox worlds fly (#836).** Double-tap **Space** to lift off, Space to rise,
  Ctrl/C to sink; collision stays on, so you can still land on things and build against them.
  Flight was there all along as the admin command `/fly`, which nobody ever found — a young
  playtester asked for it in capitals while sitting in a Creative world that technically had it.
  Both non-Explorer modes now say so, in the creation panel and in the on-screen controls hint.
  Existing Creative saves get it too, not just newly created ones.
- **Logs have growth rings (#837).** Blocks can carry a separate top/bottom texture, and the first
  one to use it is `wood_log`: cut ends show end grain instead of bark, tinted with the same
  per-world bark hue as the sides. The mechanism is what grass-on-top and crate lids will want next.
- **A finer face editor with real tools (#840).** Faces are drawn at **32×32** instead of 16×16 —
  four times the pixels, enough for an eye that isn't two dots. Every face drawn at the old size
  still works and is scaled up automatically. New **Pick colour** eyedropper takes the colour under
  the cursor, and a **colour wheel** lets you choose by dragging a point around a hue ring (it snaps
  to the palette — a face stores one hex digit per pixel, so 16 colours is the format's ceiling).
  Both the main-menu Avatar Designer and the in-game Character tab share the editor, so both gain it.
- **Hovering scan-drones actually hurt now (#833).** A drone's own AI holds a 4–10 block standoff
  ring and floats 4 blocks up, so it never came within the server's 4-block damage aura — it circled
  you firing a laser and was mechanically harmless, exactly as a player reported. Ranged machines now
  damage out to their firing range (16 blocks, matching the laser you can see), still blocked by
  cover, with the drone's damage lowered to 2/s to suit the longer reach.
- **No more hitting through walls, in either direction.** The wall check on player attacks only
  applied to weapons reaching over 6 blocks, so every melee weapon swung straight through cover — and
  a client that sent no aim data skipped the check entirely. Every attack is now sightline-gated, the
  same way enemy attacks already were.
- **Players are no longer sealed inside rock (#834).** A player restored inside solid blocks is dug
  straight up to the first gap with standing room, or moved to the ship/landing pad if the column has
  none. The void guards never caught this: they ask whether there is ground below you, and someone
  entombed at the world origin has stone in every direction. One report showed a player motionless at
  (0.5, −85.5, 0.5) for a whole session with 7550 stone blocks around him.
- **Sneaking holds at corners too (#839).** The sneak edge-stop tested the two axes separately, so
  walking diagonally off an outside corner passed both checks and dropped you anyway. "In Minecraft
  fällt man nicht runter wenn man sneakt aber hir schon."
- **World names are checked as you type them (#835).** Characters that cannot go in a save name are
  refused in the box instead of being silently rewritten three layers down, and Create now says
  plainly when the name is empty or already taken. A player typed `Minecraft Wo bin ich?:(` and could
  not tell whether his world had been created, or what it ended up being called.
- **NPCs read as different people (#841).** Five skin tones existed, but four of them sat in the same
  light tan band, so a settlement looked like one face repeated. The palette is spread across the
  range now — and a human NPC from an older server no longer falls back to robot grey.
- **Bug reports describe the right planet (#838).** A `/bump` snapshot read the world the server
  happened to be ticking rather than the reporter's own, so biome, weather, gravity and the
  surrounding blocks could all belong to somewhere else entirely.

### 🌐 Browser: the splash screens and the intro speak again (#831)

- In the WebGL build the studio splash, the title splash and the intro cinematic showed raw
  localization keys instead of their texts, because the localizer waited for the entire content
  download (30+ files, fetched one at a time, re-downloaded on every start) while those screens run
  on fixed timers. The locale files are now fetched first and the localizer is published
  immediately, the remaining files download in parallel, and an already-current cache is reused
  instead of refetched. The intro's voxel ship, which the browser build silently skipped when
  content hadn't arrived yet, is now built as soon as the content lands.

### 🛠️ Internal

- README and the contributor rules stopped calling the game bilingual: EN/DE/FR/ES ship complete,
  `en.json` + `de.json` are the mandatory pair every new key must land in, and everything else
  falls back to English per missing key (#830).

## [2026.8.7] — 2026-08-08

The homestead release: the update that makes your base a home. Blocks take painted 32×32
pixel art now, the hand-tier gets a bed, a campfire, chairs you can actually sit on and
ladders you can actually climb, and a founded base finally has air — the whole base zone is
a life-support field, and sealed rooms of airtight materials extend it as far as you care
to build. Fire became something you start and fight, not just something lava does to you.
And the game now speaks French and Spanish — every toast, minigame and server message
included.

### 🎨 Paint your blocks — your art on your walls (#817–#821)

- **The paint tool** (workshop, cheap blueprint): use it on any placed solid block and a
  **32×32 pixel editor** opens — the same editor the ship faces use, just finer. Paint,
  confirm, done: the design sits on the block, on plain cubes and every shape alike, and
  other players see it too.
- **A design library that travels with you.** Save designs locally and reuse them in any
  world and on any server — your gallery sign, your warning stripes, your kitchen tiles.
- **Designs are shared per world, Minecraft-map style**: identical art is stored once
  (up to 256 designs per save). Mining a painted block returns the plain block — paint is
  decoration on the world, not an item variant.
- **Moderation from day one**: `/reportpaint` files the nearest painted design for review,
  and admins can `/paintwipe` a player's designs — wiped art blanks everywhere, live and
  across restarts.

### 🛏️ Make yourself at home — bed, campfire, furniture (#803–#809)

- **The bed** (hand recipe: logs + fibre, no blueprint) — **E** sets your home spawn, and
  resting near it heals you. The researched heal tank stays the clear upgrade: it heals
  faster and also feeds and recharges.
- **The campfire** cooks: **cooked meat** fills you far better than raw and even heals.
  It also warms — cold nights near the fire read as comfortable — and it never spreads.
- **Sit on chairs.** **E** on any chair seats you, camera at seat height, look around
  freely; other players see you sitting. Every shapeable material now forms **tables,
  chairs, fences, sheets and pots** through the normal Shape action.
- **Ladders finally climb.** A placed ladder was a full solid cube — you could never reach
  it from the side, and settlement deck holes were plugged by their own ladder. Ladders now
  mesh as a thin wall plate you step into and climb; settlement upper storeys just work.
- **Storage & decor**: a hand-tier **wood box** (small: 8 stacks — the workshop crate stays
  unlimited), a **lantern**, a tintable **rug** and a **flower pot** with a world-tinted
  flower.

### 🫁 A founded base always has air (#782)

- The base protection zone is now a **life-support field**: stand anywhere inside it and
  your oxygen regenerates, even on toxic or airless worlds — *where you can build is where
  you can breathe.* Visitors breathe too; build protection still only binds to owners and
  allies.
- Works above the atmosphere line and under water (an underwater base zone is a dome), and
  ship cabins no longer drain past the atmosphere line either.
- On worlds without breathable air the HUD says so: a "Life support" toast on zone entry
  and the O2 bar names your base as the air source.

### 🚪 Sealed base rooms breathe — and the energy door holds the air in (#793, #794, #795)

- **Build rooms with air.** A room built at your base out of **airtight materials** — stone, metal,
  concrete, brick, glass, and yes, natural rock (dig a cave!) — now gets life support **beyond** the
  base's radius-8 air zone, as long as it is sealed and connected to the base. Dirt, sand, snow and
  plants leak, and so do shaped blocks — a ramp is not a wall.
- **The energy door is THE airtight door.** New craftable **Energy Door** (workshop, blueprint): the
  same walk-through blue field as the ship's hatch. You stroll right through it, the air stays in —
  and because the curtain always seals, an auto-opening door can never depressurise your room. Wooden,
  hinged and sliding doors deliberately don't hold air. Chain room after room, door by door, into a
  whole airtight outpost. The energy door is also placeable in the ship, station and settlement editors.
- **You can SEE the air now.** On worlds without breathable air every founded base shows a soft **blue
  shield dome** over its core, and the O2 bar names what keeps you breathing.
- **Breaking the seal warns you.** Mine a wall (or let a fire eat one) and everyone at the base gets a
  **"no longer airtight"** warning the moment the rooms fall back to suit oxygen — no more silent leaks.

### 🔥 Fire you can start — and put out (#784–#791)

- **Light it.** Swing a **torch** at a plant, a log or leaves and it catches. So does a shot from a
  **laser pistol or plasma blaster** — energy weapons set flammable terrain alight, kinetic ones
  (scrap/gauss pistol) don't. Until now the only fire in the game came from flowing lava.
- **Put it out.** Hit a flame and you stamp it out; you no longer need a bucket of water to fight a
  fire. **Rain and storms** douse fires under open sky — but a fire under a roof or in a cave keeps
  burning, and the ash-rain of a lava world won't help you at all. While rain falls on it, wet
  vegetation refuses to catch in the first place.
- **Fires stay fires, not wildfires.** Flames now creep and fray instead of advancing as a perfect
  wave, and a single fire only spreads so far from where it started — a forest burns, a continent
  doesn't.
- **Nothing you built can burn.** Ships, settlements, stations, factories and claimed bases never
  catch fire. Village greenhouses — wooden frames full of crops — could previously be burned down by
  a splash of lava.
- **The right things burn now.** Pine needles, palm fronds and mushrooms went up in smoke before…
  except they didn't: a burning pine kept its canopy, while kelp and coral burned underwater.
  Flammability is data-driven now, and it matches what you'd expect.
- **Fires survive a save.** Reloading a world mid-fire used to leave flames that burned forever
  without ever turning to ash. They now burn down exactly where they left off.

### 🌍 The game speaks French and Spanish now (#810–#816)

- **Français y Español**: complete translations of every one of the game's ~2,900 text keys,
  plus the story pack. The settings language control is a **real picker** now (with native
  names — "Français", not "French"), and community languages appear in it automatically once
  their translation passes 45% — Italian, you're next.
- **Every text surface is localizable now.** Server messages — join screens, trade, docking,
  repair, admin output, all of it — used to be hardcoded English; German players saw English
  toasts all over. 334 server messages and all 8 minigames now speak the player's language.
- **VEGA and the NPCs follow along**: AI-generated dialogue, banter and mission flavour answer
  in French and Spanish too.
- Wiki articles and What's new entries can carry French/Spanish text and fall back to English
  until translated; the web portal now greets browsers that ask for neither German nor English
  in English.
- For contributors: a new [translation guide](docs/developer/TRANSLATION_GUIDE.md) plus a
  machine-first-pass pipeline (`tools/translate_locale.py`) make the next language a much
  smaller mountain.

### ⬆️ Upgrades are real upgrades now (#798, #799)

- **Tier upgrades consume their predecessor** — the oxygen tank II is built *from* your
  oxygen tank I (and III from II), the advanced scanner from the hand scanner, vibro knife →
  plasma sword from machete → vibro knife, laser pistol → plasma blaster from gauss → laser.
  Upgrade recipes are re-priced as a discount against building from scratch, and every
  consumed item can always be re-crafted (the hand scanner got a cheap rebuild recipe).
- **The Mk3 AI core replaces the Mk2** when built into your ship, salvaging half the Mk2's
  build cost back into your pools — no more dead module hoarding.
- The starter drill and scrap pistol deliberately stay out of any chain: they are your
  zero-energy fallbacks and can never be consumed.

### ⛏️ Powered drills draw suit energy (#796, #797)

- The titanium drill and the mining beam always *declared* an energy cost — and never drew
  it. They now charge suit energy per swing, exactly as their descriptions promise; an empty
  suit rejects the swing with a clear message. The **basic and diamond drills stay
  energy-free** — the diamond drill's "needs no power" niche is real now, and a drained
  player is never locked out of mining.
- The mining beam's area sweep now respects tool tier per block — it can no longer sweep up
  ore the tool couldn't mine directly. Yields are untouched: upgrades buy speed, access and
  area, never more items per block.

### 🧰 The craft list puts buildable things first (#826)

- Crafting and ship-module lists used to show entries in data-file order — locked entries
  buried the next thing you could actually make. Both lists now sort **craftable now** →
  **blueprint unlocked, materials missing** → **blueprint locked**, with simpler recipes
  first within each group. The order doesn't reshuffle as you walk around a station, and
  when something becomes craftable it jumps to the top.

### 🛠️ Internal

- README, USER_MANUAL, DEVELOPER guide and the docs index caught up with everything the
  last month shipped (#825).

## [2026.8.6] — 2026-08-06

The lights-on release: a focused round of fixes. Every ship room is actually lit now — the
Hammerhead's dark aft compartments were the tip of an iceberg where no authored ship layout
contained a single interior lamp — the prologue's opening shot stopped flying the camera
through mountainsides, and two browser bugs that hit glitch.fun players on their very first
minute (singleplayer refusing to connect, joiners falling through unstreamed terrain) are gone.

### 💡 Lights on in every ship room (#776, #779)

- **Every room gets a ceiling lamp.** Multi-room ships were only lit where navigation-light
  glow happened to bleed in through a window: the Hammerhead's bridge was bright while its
  workshop and cabins stayed pitch black, and the Courier, Thunderbolt, Deathblock and Hauler
  interiors got no light at all — no authored layout contained a single interior lamp. Ship
  finishing now hangs a lamp below the ceiling of every station room; this covers all authored
  layouts, the starter ship and player-built ships, without touching the hand-tuned layout files.
- **Light crosses chunk seams now.** Ship hulls mesh in 16-block chunks and a lamp's light
  stopped dead at the seam, so even a lit room could go dark halfway. The whole hull's light
  sources now feed every chunk — in the landed ship, the flight view and the build preview alike.

### 🎥 The prologue camera respects the terrain (#777, #778)

- The first-spawn orbit around your landed ship flew a blind circle — on a mountainside part of
  the ring sat inside the slope and you looked straight through the terrain. The cinematic now
  scans the orbit ring before it starts: it raises the shot if the classic height is blocked,
  sweeps back and forth along the widest open arc instead of forcing a full circle, switches to
  a high crane shot in craters, and falls back to the dim+panel opening when nothing clears.
  A per-frame line-of-sight guard also catches terrain that streams in mid-shot.

### 🌐 Browser fixes — glitch.fun first minutes (#771–#774)

- **Singleplayer connects reliably** (#771, #772): clicking Singleplayer in the browser could
  bounce back to the menu with "Could not connect to the server" — the loading screen handed
  off while the in-process server was still booting. It now waits for the server to be up, and
  the boot-blocking cloud-save lookup times out sooner.
- **No more falling through the world on join** (#773, #774): joining a hosted world from the
  browser dropped you into the void once an 8-second spawn grace ran out, void rescue and all.
  Joiners now hover in place until the floor below has actually streamed in, then land.

### 🛠️ Internal

- New glitch.fun-only build + deploy workflow: a browser-facing fix can now ship to the store
  build on demand, without cutting a full release (#775).

## [2026.8.5] — 2026-08-05

The premiere release: the game opens like a film now. A watchable in-engine intro cinematic
runs before your very first menu, VEGA's prologue got a real staging — letterbox bars, a slow
orbit around your landed ship, a glitch flash as she boots — and she found her voice: radio
chatter crackles along while her lines type out. Story memories flash back with a cinematic
colour grade, and the HUD celebrates the moment your knowledge unlocks new research — a moment
that means something again, because the whole knowledge ladder was stretched so the tech tree
unlocks in waves instead of all at once. A nine-part playtest batch rounds it off, fixing
everything from titans biting through ruin walls to jittery NPC ships in space.

### 🎬 Curtain up — the game gets a real opening (#759–#762)

- **Intro cinematic**: a ~28-second space cinematic between the title splash and the menu —
  starfield and nebula reveal, a sun pan with a voxel fighter crossing, planet approach,
  white-flash hand-off. Rendered live in-engine with the game's actual art, so it always
  matches what you'll play. It runs once per install, any key skips it, and a new
  **"Watch intro"** button on the Credits screen replays it. Captions in English and German.
- **The prologue got a stage** (#754, #760): VEGA's three opening pages play through the normal
  speech panel now (proper width, paging, UI scale — the full-screen black dialog is gone),
  dressed with letterbox, a slow exterior orbit of your actually landed ship, a push-in, and a
  snap back to the pilot seat with a glitch flash as VEGA boots. Esc skips the whole narration.
- **VEGA has a voice** (#761): vocoder radio-babble accompanies every line she types —
  language-independent, so German and English sound equally alive, and it stops the instant
  the line completes or you skip.
- **Memory flashbacks** (#762): story recollections pulse a short cinematic look — light
  letterbox, cooler desaturated colours, a chroma/grain burst — without ever locking your
  controls.
- Fixed along the way: the world-flavour hint no longer jumps the queue ahead of the prologue
  (the reason the opening sometimes only started after pressing [N]), and VEGA lines no longer
  play out invisibly behind the loading screen.

### 🔬 Research announces itself (#763)

- When gathered knowledge pushes a blueprint over its research threshold, the HUD celebrates
  it top-centre: the blueprint's icon, **"New research available!"** and the blueprint's name,
  with a glow pulse, a shine sweep and a soft two-note chime. Respects reduced motion.
- Fixed along the way: achievement toasts were silently mute (their sound cue never existed) —
  they play a rising arpeggio now.

### 🧠 Research pacing — the tech tree unlocks in waves again (#767)

- **Every blueprint costs knowledge now**: the ladder runs from ~3–10 for early tools through
  ~15–40 mid-game up to 60–120 for the late tiers (Deathblock, AI core Mk3, matter
  resynthesizer). Previously the whole tree topped out at 24 knowledge and about half the
  blueprints — all ships included — were free, so everything unlocked almost at once.
- **Deeper prerequisites**: ships sit behind the docking module, cannons behind hull plating,
  the heal tank behind the field medkit, the jump generator behind the radar array, and more —
  the tree reads as real progression chains now.
- **Knowledge faucets capped**: arcade minigames pay per star *newly* earned on that game
  (replays pay nothing, improving your rating pays the difference), story beats award less,
  and taming a species you already tamed no longer trickles endless points.
- Existing saves keep their banked knowledge and everything already unlocked — the new upper
  tiers simply sit above most veterans' totals, so the research tab has surprises again.

### 🦋 Micro-fauna joins the Codex (#757, #752)

- Ambient critters (butterflies, fireflies, wisps, …) can now be scanned with the handheld
  scanner — 28 localized kinds, a new **Micro-fauna** discoveries chapter and a small knowledge
  award per first find. Thermal vision shows critters as small named contacts.
- **The wisp** (#752): the bat-like skyray was replaced by a small drifting glow orb whose
  colour is unique per world — look for it at night.

### Added

- **Low-vitals warning** (#753): any HUD bar (health, oxygen, energy, hunger, hull, shield)
  below 10 % blinks red and beeps until it recovers past 15 %.

### 🔧 Fixes

- Attacking animals no longer walk through the player: hunters hold at a size-scaled ring, roaming
  machines stop at bodies too, and big creatures barely lunge (#749).
- Titans no longer spawn half inside ruins or bite through walls — spawn and movement now check the
  actual body volume (#750).
- "G: loot" no longer shows where the key does nothing (flying/driving), a full backpack reports
  "inventory full" instead of silently no-opping, and the loot sound only plays on actual success (#751).
- The controls hint finally mentions jump and crouch (Space, Ctrl/C) (#755).
- NPC ships in space (traders, UFOs, raiders, other players) move smoothly: buffered interpolation on the
  client, bandit raiders broadcast their approach/leave movement, remote pilots refresh continuously, and
  patrol stop-go easing on the server (#756).

## [2026.8.4] — 2026-08-05

The shipyard release: four new ships joined the fleet — and every one of them started as a
pencil drawing on Justus' sketch pad. The Hammerhead brings the game's first true multi-room
interior, the Courier is the fastest thing in the sky, the Thunderbolt a mid-size gunship and
the Deathblock a slow armoured brick. There is finally a reason to hunt bandits, too: quest
givers put bounties on camps and raider ships. VEGA stopped cutting off her own sentences and
keeps a re-readable tips log, the HUD tells you what you just picked up, planets roll their own
cast of critters with 11 new alien species — and the machines stopped streaming in endless
reinforcements.

### 🚀 Four new ships — drawn on paper, built in blocks (#723, #727–#729)

All four new ship types were designed by Justus — with pencil and sketch pad — and translated
plan-for-plan into the game:

- **Hammerhead** (DE *Hammerhai*): a heavy gunship and the game's **first multi-room
  interior** — a wide 12-block bridge up front, a corridor running aft, workshop and sleeping
  cabins each behind their own interior door, stern airlock between the split engine block.
  Unlocks after the corvette + ship cannon.
- **Courier** (DE *Kurier*): the **fastest ship in the game** — an unarmed messenger with a
  glass nose, swept wings and a raised lookout. "Perfect for those who report battles instead
  of fighting them." Unlocks after the scout.
- **Thunderbolt** (DE *Blitzschlag*): a mid-size strike gunship — inset bridge, full-width
  workshop hall, flank cannons plus a long bow barrel.
- **Deathblock** (DE *Todesklotz*): the slowest, tankiest assault brick in the fleet — stepped
  brutalist silhouette, overhanging quarters, a cannon per flank and quad stacked engines.
  Unlocks after the Hammerhead.
- NPC traders picked the new types up automatically — you will meet them in the wild.

### ⚔️ Bounty missions — quest givers put a price on the bandits (#730, #731)

- **Camp bounty**: a settlement mission board on a planet with an uncleared bandit camp now offers a
  bounty to drive the bandits out. Accepting it marks the camp on your planet map; clear the camp
  (everyone holding the bounty gets credit — co-op friendly) and report back for a reward that beats
  the usual gather jobs.
- **Raider bounty**: station mission boards in pirate systems offer a bounty on the raider ship
  prowling the sector. While you hold it, the raider *will* show up on your next flight — no more
  hoping for the ambush dice. Drive it off and report back; the job is repeatable while the system
  stays pirate country.
- Bounties are only offered where the fight is winnable (they respect the Bandits/space-combat/ship-
  weapon world rules) and use kid-friendly wording throughout — bandits are chased away, never killed.
- The AI mission-text generator knows about bounty jobs now, so generated postings match the job
  instead of reading like a delivery.

### 🗣️ VEGA finishes her sentences — and you can re-read them (#736–#738)

- **No more cut-off speech**: long VEGA lines (German especially) were silently truncated at
  ~4 lines. The speech panel now splits long text into **pages** — [N] turns the page, a
  `(1/2)` indicator shows where you are, and the typewriter plays per page.
- **VEGA tips log**: every onboarding lesson and advisor hint VEGA ever told you is re-readable
  in the ship terminal's Story tab — dismissed a hint too fast? It's all there, in order, story
  pack or not.
- **A proper opening**: new games with a story pack begin with a short three-page text
  prologue — a small ship, no memory of who you are, then VEGA crackles awake. [N] advances,
  [Esc] skips.

### 🎒 You can see what you pick up now (#744, #745)

- **Pickup feed**: a small column above the hotbar announces what you just collected —
  `icon +n item name`, localized, newest at the bottom; repeat pickups merge and count up
  ("+7 berries") instead of stacking rows.
- **Hotbar stack counts**: every hotbar cell shows its stack size in the corner — no more
  opening the inventory to check if you have enough wood.

### 🦋 Every planet rolls its own critters — 11 alien species (#725)

- Butterflies, beetles and fireflies stopped being identical everywhere: each planet rolls a
  deterministic **species subset and colour palette** of its own — planet A's moths are
  consistently different from planet B's, and revisits look the same.
- **11 new alien species** on two new motion styles (parabolic hops and slow balloon drift):
  prismwings and crystal beetles on crystal worlds, embermites and ashhoppers on lava worlds,
  frostmites on ice, gasbags and sporedrifters in lush jungles, skyrays, sandskimmers,
  night-glowing plankton over water and cavemoths underground — crystal, lava and ice worlds
  stop being empty.
- Every individual rolls its own size (rare giants included), rain grounds the flyers and brings
  out worms and snails, and low gravity makes everything float a little floatier.

### 🤖 Enemy pacing — machines stop streaming in, space combat is opt-in again (#740, #741)

- **No more instant reinforcements on planets**: destroying a robot or scan-drone used to summon its
  replacement within a fraction of a second (the spawn timer silently banked time while the population
  was full). Refills now wait a slow, varied 20–45 s (plus a breather after each kill), so machine
  fights are encounters with quiet in between — not an endless stream.
- **Machines let go when you leave**: hostiles far from every player despawn instead of trailing you
  across the planet forever.
- **Space hostiles wait for you to come to them**: drones and UFOs could see farther than their own
  spawn distance, so the UFO started hunting your ship the moment you launched — every single flight.
  Their detection ranges now match the "you choose to fly out to them" design; park at the launch
  point and nobody bothers you.
- **Every flight stops replaying the same wave**: destroyed drones/UFOs stay gone across relaunches
  until the sector re-arms (~8 minutes), the wave sits on a different bearing each launch, and every
  4th flight runs quieter.

### 🔧 Fixes

- **Bandit hold-up dialog fits its text** (#734): long demand lines (the German "Wegzoll" lines
  especially) stuck out past both edges of the dialog — the line wraps now and the panel grows
  to fit.
- **Same seed, same rocks — really** (#719): the mineral-family roll for mineable space rocks
  keyed on the launch seed instead of the saved world seed, so desktop worlds all shared one
  pattern and hosted worlds re-rolled their rocks on relaunch. Every world now grows its own
  stable rock families, as promised.
- **Ambient sounds are stable across platforms** (#720): procedural audio seeded from a
  per-process hash could differ between runs and platforms; it uses a stable hash now.

## [2026.8.3] — 2026-08-04

The wonders release: planets stopped playing it safe. Terrain generation learned a whole
catalogue of spectacular landforms — a canyon that girdles the globe, crater chains with ejecta
rays, stone arches and sea stacks, tiered sky islands with endless waterfalls, cenotes, lava
tubes and caves that finally open to the surface — and about half of all new worlds now form
true continents with real oceans between them. Combat grew up alongside: enemies show health
bars, the crosshair does real aiming (with auto-aim as a world rule you can switch off), and
ship weapons finally respect their own cooldown and energy budget. Rounding it off: multi-biome
worlds draw from their whole biome pool instead of always the same entries, and NPCs stand on
the ground, step into the light and stopped being clones.

### 🏜️ Terrain wonders — the surface gets spectacular (#698–#703)

- **A world-girdling mega-rift**: a rare planet carries one canyon system that wraps the entire
  globe — a genuine "Valles Marineris" you can follow around the world.
- **Craters became events**: complex craters with central peaks and terraced walls, crater
  chains, and bright ejecta rays streaking away from young impacts.
- **Per-world terrain grain**: dune seas and mountain ranges now run in a consistent per-world
  direction instead of isotropic noise — deserts read as wind-swept, ranges as ranges.
- **Geological set pieces**: hexagonal basalt-column fields, travertine terrace pools,
  penitente ice-blade fields, salt polygons, ring-mountain calderas and whole-planet
  escarpments.
- **Hybrid worlds**: landform styles and archetypes can mix on one planet now, so a world can
  be canyon country on one face and dune sea on another.
- This is a **one-time reshape**: terrain you have not yet explored regenerates with the new
  formulas — already-built and explored chunks keep their exact shape.

### 🌊 Continents and true oceans — new worlds only (#704)

- Large planets (roughly half of them, the start world included) now split into **continental
  platforms and ocean basins**: domain-warped coastlines, a shelf falling away into deep sea,
  and the sea level flooding the basins — so beaches, rivers and landmarks react for free
  (a massif offshore becomes a volcanic island, a rift becomes an ocean trench).
- Lava-ocean worlds roll **basalt continents** in their magma seas.
- **Existing worlds are untouched** — continents apply only to newly created worlds (server
  flag `continents=off` opts a new world out).

### 🪨 Real overhangs: arches, sky islands, cenotes (#705–#707)

- The engine's strict one-surface heightfield learned **multi-band columns** — and the first
  tenants are **natural arches**, **sea stacks** off rocky coasts and **hoodoo** rock spires.
- **Multi-tier sky islands** stack floating layers with stalactite undersides and **endless rim
  waterfalls** pouring into the landscape below.
- **Cenotes** — sinkholes with overhanging lips and a pool at the bottom — and vast
  **underground mega-caverns** with their own lakes.

### 🕳️ The tunnel carver: caves finally reach the surface (#708, #709)

- A new deterministic **tunnel carver** threads worm-like passages through the rock — until now
  every cave was a sealed bubble; **cave mouths and skylight shafts** now genuinely open to the
  sky, so you can walk (or fall) into the underground.
- **Lava tubes** wind under volcanic terrain, waterfalls carve **plunge pools** where they
  land, and glacier worlds crack into **crevasse fields**.

### ⚡ …and generation stayed fast (#712)

- All of the above initially made every chunk pay for every wonder — a per-world wonder
  profile, per-cell tunnel caching and distance-first feature probes brought generation back
  near its old speed, with **bit-identical terrain** (verified by a hash sweep over every
  planet type).

### ⚔️ Enemy health bars, real aiming, honest ship weapons (#692–#694)

- **Every damageable enemy shows a health bar** — bandits, creatures, space hostiles, planet
  machines — green fading through amber to red (companions cyan), visible while in combat or
  under your crosshair, with distance fades matching the nameplates. A **hit marker** flashes
  when your shot lands. Client toggle in Settings.
- **The crosshair aims now**: whatever is genuinely under your crosshair is the target; the old
  magnetic lock — which could kill an enemy *behind your back* — only assists within a forward
  cone. **AutoAim is a world rule** (default on, so nothing changes unless you want it to):
  switch it off and only real crosshair hits (on foot) or boresight shots (in space) land,
  misses visibly striking the terrain.
- **Ship weapons play by their stats**: the server now enforces weapon cooldown and a
  reactor-fed energy pool — no more fire-rate cheating — and weapon range/cadence come from
  the fitted module (the tier-2 laser finally gets its longer range).

### 🌿 Multi-biome worlds use their whole biome pool (#696)

- Worlds rolled how *many* biomes they get but always took the *first* entries of their type's
  pool — so the pool's tail biomes never appeared anywhere, and the first one appeared
  everywhere. A seeded per-world shuffle now also decides *which* biomes make the cut
  (newly generated chunks only).

### 🧑‍🚀 NPCs: feet on the ground, faces in the light (#711)

- **No more hovering**: settlement folk, camp NPCs, bandits and enemies stand on the actual
  blocks (a leftover +0.5 offset from the worldgen overhaul), and settlement NPCs re-ground
  as they stroll — dig the floor out from under one and it drops.
- **Brighter**: avatar tint textures rendered at ~40 % of their authored brightness — they are
  normalised at load now, outfit palettes widened and lifted, and bandit/Guardian materials
  get the standard lighting lift.
- **No more clones**: per-NPC size variation, independent trouser colours, varied android
  chassis tones (only ~60 % of researchers are robotic now), and each NPC rolls a stable
  face and hair of their own.

## [2026.8.2] — 2026-08-03

The prospector release: space became worth mining. Asteroids gather in real belts you can see
on the flight chart, every mineable space rock now rolls its own size and mineral family —
water ice included — and EVA mining finally plays by planet rules: the right drill, real
hardness, and ore that never silently vanishes. The planets kept pace: star systems and worlds
carry proper names now, seas and larger lakes grew sandy beaches, and temperature turned from
a HUD number into a real survival pressure that drains your suit before it ever touches your
health. Rounding it off: a true Sandbox mode at world creation, flora that stopped growing in
identical rows, scrollbars you can actually see, and selection lists that finally speak your
language.

### ✨ Real asteroid belts (#683)

- **Asteroids now orbit in belts** (new worlds): all of a system's landable asteroids share 1–2
  orbit annuli — the outer belt just beyond the outermost planet, big systems sometimes a second
  inner belt — instead of scattering randomly across planet orbits. Existing worlds keep their
  layout untouched.
- **Belts are worth flying to**: every asteroid body carries a cluster of ship-laser-mineable rocks
  at its position, and launching *from* an asteroid surrounds you with a dense 9-rock field instead
  of the usual three.
- **The flight chart shows the belt as a belt**: one translucent band with its own label
  ("Asteroid belt" / "Asteroidengürtel") instead of a smear of stacked orbit rings.

### ✨ Planetary rings in more colours (#684)

- Ring systems now roll a seeded **material family** — icy white stays the norm, but dusty tan,
  rocky grey and a rare pale violet appear too — so two ringed planets under the same star no longer
  wear the same colour. Applies everywhere a ring is drawn (orbit view, surface sky, horizon band),
  including in existing worlds (same seed → same tilt and band pattern, just richer tints).

### 🪨 Every space rock is its own rock (#687)

- Mineable mini-asteroids were identical clones — the same r=2 sphere, titanium core, iron/copper
  shell. Now each rock rolls a seeded **mineral family**: stony (40 %, iron veins in rock), metallic
  (25 %, the classic titanium core), **icy (20 %, hand-mineable water ice around a rocky heart)**,
  carbonaceous (10 %) and rare crystalline (5 %) — mirroring the landable asteroid families.
- **Three sizes**: common pebbles (7 blocks), the classic mid rock (33) and rare boulders
  (123 blocks) with a core that grows with the rock. Shoot-down loot follows family *and* size —
  boulders pay out more.
- The **first rock of every field stays the classic metallic mid-size**, so each field still
  guarantees one titanium core. Fully deterministic per world seed; respawned rocks keep rolling.

### ⛏️ EVA asteroid mining plays fair (#685)

- During a spacewalk, any asteroid block fell to a **single bare-hand click** — no drill, no
  hardness check, titanium included — and with a full inventory the ore was silently destroyed.
  EVA mining now runs the same rules as planetside: drill kind and tier gate the block, hardness
  takes several timed hits, and a full inventory refuses the break (progress is kept, the block
  drops on the next hit once there is room).
- Client-side it feels like planet mining too: **hold-to-mine** at drill pace, and the aim marker
  warms from cyan to orange with your progress. Editing your *own* ship or station stays instant —
  that's construction, not prospecting.

### ✨ Star systems & planets got real names (#678)

- **Several system-name registries** instead of one pattern: coined proper names ("Tharion"),
  catalog designations ("HX-113"), two-part region names ("Ember Veil", "Korveth's Reach") and rare
  archetype-flavored names — pirate space sounds menacing, hub space busy.
- **Planets are designations with a hierarchy**: Roman numerals ("Tharion II"), exoplanet letters in
  catalog systems ("HX-113 b") — while landmark worlds (ringed planets, the Lone Giant, Twin Worlds,
  the Hub capital and your start planet) carry coined proper names flavored by their biome: ice
  worlds sound cold, lava worlds harsh. Twin Worlds share a name stem; moons letter after their
  planet ("Tharion II-a") or get short coined names of their own around landmarks.
- **No more baked-in English**: asteroid fields and wrecks are coined single words paired with the
  localized kind label on the map; a Hub's first station is a coined port ("Port Halvek").
- Names are unique per galaxy, profanity-guarded (EN+DE), and **retroactive**: they are display-only,
  so existing worlds keep every waypoint and simply wake up with better names — the underlying body
  layout is pinned byte-identical by a new regression test.

### 🏖️ Beaches along seas and larger lakes (#679)

- Coastlines grew **real sandy beaches**: a 1–3-block band of sand above the waterline plus a sandy
  shallow-water apron, with the varied topsoil giving a genuine 2–5-block deep sand layer. A
  large-scale coast mask keeps it natural — roughly half the shore is beach, alternating with bare
  rocky stretches, and beach width follows the slope (flat coast → wide beach, cliff → sliver).
- **Larger lakes and deep ponds** get shore rings too; small pools, 1-wide rivers and puddles stay
  as they are. Tropical shores grow the occasional palm.
- Planets can override the material via a new `beachBlock` data key (default sand); dry, airless
  and lava-sea worlds keep their coasts beach-free. Applies to newly generated terrain — coastline
  you have already explored keeps its current shape.

### 🌡️ Temperature is now a real survival hazard (#666–#671)

- The temperature reading stops being cosmetic: outside the suit's comfort band (−5…40 °C, with a
  grace margin) the suit's climate control **drains suit energy** — the further past the band, the
  faster — and only once the suit is empty does **slow exposure damage** set in (starvation-level,
  never a burst kill). Tuning anchor: an ice world costs you ≈ 10 minutes unprotected, ≈ 30 with
  the tier-2 insulation liner.
- **Shelter genuinely matters**: underground blends toward a steady cave temperature over ~24 blocks
  of depth, a roof over your head halves the severity, an open fire warms like a campfire (capped
  inside the comfort band), lava-adjacent spaces run hot and ice-walled rooms stay freezing.
- **Vacuum joined in**: on EVA and above atmosphere, a sun-tracking hull temperature (−150…+120 °C
  across the day curve) feeds the same math, and the HUD shows a temperature readout on spacewalks.
- The mechanic is the first real consumer of the `EnvironmentalHazards` world rule — Creative and
  Sandbox worlds stay exempt.

### 🏗️ True Sandbox mode at world creation (#662, #677)

- The new-world panel offers a third mode next to Explorer and Creative: **Sandbox** — free
  crafting at every craft/build/repair site, no oxygen or hunger drain, planet enemies and bandits
  off, cheats allowed, and all creative grants (blueprints, ships, starter kit) forced on. The mode
  is baked into the save, so it persists without any flags.
- Fixed the launch-week playtest bug where the creative starter kit **filled the whole backpack**
  and mining rejected every swing with "inventory full" (#677): the kit's materials now land in
  the starter ship's cargo hold, tools in the backpack — mining works from the first minute.

### 🌿 No two plants alike (#675)

- Flora of one species used to render as identical clones on a grid. Every plant now rolls
  **individual size** (a natural bell around the norm with rare outliers), a height-vs-width
  squash, a slight off-grid position and its own rotation — and an 8×8 patch pattern lets meadows
  form visible stands of taller and shorter growth.
- Purely visual and hash-deterministic from the world position: every client sees the same plants,
  saves and protocol untouched, applies to existing worlds. Player-built shapes stay exact.

### 🖱️ Scrollbars you can see (#664)

- The in-game ship-computer menu (all 12 tabs), the Codex and the vendor trade dialog scrolled
  only via mouse wheel with nothing showing that a list continues below the fold. All of them now
  show a thin auto-hiding scrollbar that vanishes when a page fits.
- The vendor dialog's offer list had **no scroll region at all** — long lists clipped past the
  panel. It scrolls properly now and keeps its position across a trade.

### 🌍 Selection lists speak your language (#672)

- Playing in German (or Italian), several in-game lists still showed raw English ids and enum
  names. Now localized: tech-tree categories, map body kinds and statuses, mission objective
  types, story-log chapter tags, the crafting "Max" button, the quality presets in Settings and
  the arcade "no record yet" line.

## [2026.8.1] — 2026-08-02

The wildlife release: this one belongs to the creatures. Every world's fauna rolls from a bigger,
more varied pool now — translucent medusae drifting over the treetops, elephant-scale titans
striding across the plains in small herds, fish that actually school. And everything out there
*moves* like it lives in the world: animals respect cliffs, water and the walls you build (pens
work now!), steer around obstacles instead of jittering against them, ease over slopes, bank into
turns, and scatter as a herd when you startle one. Water learned two lessons of its own — a flowing
stream no longer fossilises into permanent puddles when the server restarts, and shallow water
finally *looks* shallow. Rounding it off: the chat overlay stays out of your HUD's way and fades
when it has nothing to say, `/tp` finally works in singleplayer, and the Italian translation
passed the 20 % mark.

### 🦑 New creature kinds: medusae and titans (#637, #638, #640)

- **Medusae** — jellyfish that drift through air and water: a translucent pulsing bell over a
  glowing nucleus, 6–10 tapering tentacles hanging in a ring, usually bioluminescent, never
  hostile. About a quarter of all air- and water-dwelling species roll the new body plan, and each
  species keeps its own preferred hover altitude instead of the old fixed height.
- **Titans** — elephant- and giraffe-scale land megafauna, far beyond the old size cap: pillar
  legs, a stacked neck (giraffe) or a trunk (elephant), horns worn as ivory tusks. Titans are
  **huntable** — 3.5× the health, 3–6 drops — but a provoked titan genuinely bites back, so bring
  a plan. They need open, level ground to appear, notice you from further away, and stride with a
  slow, weighty cadence.
- **Bigger rosters** — species per world go from 3 to 5 (sparse worlds) and 6 to 9 (rich worlds),
  with a guarantee that every world gets ground *and* airborne wildlife, and water worlds get
  something swimming.
- **Existing worlds keep their fauna.** Known species keep their names, colours, temperaments and
  stats; some gain a new silhouette, and the new species join alongside them.

### 🐾 Herds, flocks and schools (#639)

- Species have a **social group size** now: titan herds of 2–4, schooling fish in 3–5, flocks of
  fliers, the occasional grazer pair — placed together at spawn and gently held together while
  they roam, so a herd reads as a herd instead of scattered loners.

### 🏞️ Creatures respect the terrain — and your walls (#648, #650, #651)

- **Cliffs are walls now.** A land animal no longer glides diagonally *through* a mesa face,
  never marches along the seabed fully submerged, and a water creature never beaches itself and
  roams dry land until it despawns.
- **Fauna reads the actual built world**, not just the generated terrain: player-built walls
  block, dug pits hold, ramps and floors carry. **You can pen animals with builds now.**
- **They steer.** A blocked creature probes detours to either side and follows the obstacle around
  — contour- and wall-following instead of bumping and re-rolling — and neighbours keep a
  size-scaled personal space, so groups flow instead of stacking.

### 🎞️ Motion that reads as alive (#652, #653, #654)

- Land walkers **ease over terrain** instead of snapping a block per step; fliers swoop smoothly.
  Bodies **pitch along their real motion** and airborne species **bank into turns** — hoppers
  keep their pop, because the pop *is* their gait.
- **Herd panic:** wound or startle one animal and its kin nearby bolt with it — or, for the
  brave species, turn on you together. Fleeing animals **jink** in a zig-zag instead of running a
  straight, aimable line.
- The client now **extrapolates creature motion** between server updates, so everything above
  moves crisply instead of stepping at the network rate.

### 💬 Chat that stays out of the way — and /tp in singleplayer (#636, #642)

- **The chat scrollback fades out** 12 s after the last message and comes back at full strength
  the moment anything happens. It moved into the free lane of the HUD — it no longer covers the
  scan panel, the left hotbar cells or the controls hint — follows the UI-scale setting, and hides
  itself while you pilot a ship. A **Chat display** comfort setting (fade out / always on / off)
  and a rebindable **J** key put you in charge.
- **`/tp` works in singleplayer now.** Admin cheats were unreachable in solo play — the bundled
  game now enables them for your own worlds (existing saves included), while guests on hosted
  worlds and dedicated servers stay gated as before. Server replies land in the chat scrollback,
  so `/tp` can actually show you its target list.

### 💧 Water behaves (#657, #658)

- **Flowing water survives a restart as flow.** The simulation's per-cell state was memory-only,
  so every restart froze transient tongues into permanent, never-receding one-block sheets. Flow
  state is persisted now: an orphaned stream retracts properly across restarts. (Sheets fossilised
  before this release stay — mine them away.)
- **Shallow water sits visibly below the bank** instead of flush with it, so a thin spread tongue
  no longer looks like a full basin standing a block high in the landscape. Lava stays flush on
  purpose — it is opaque and you stand on it.

### 🔊 Water sounds like water (#655)

- Every fluid-simulation step used to play the full block-placed knock — flowing water sounded
  like rhythmic hammering. Fluid transitions are silent now and feed the ambient brook/waterfall
  rush instead, which was always the intended water sound.
- Mining and placing cues are **positional 3D** now: full volume at your own hands, fading with
  distance, silent past 20 m — so another player building nearby no longer sounds like they are
  inside your helmet.

### 🇮🇹 Italian passes 20 % (#645, #646)

- **183 new keys** from [@alessandroquirino-lab](https://github.com/alessandroquirino-lab):
  the first half of all item names — tools, suit gear, weapons, ores, ingots and refined goods —
  and the last six block keys, completing `block.*` at 296/296. Coverage: 12.6 % → 20.6 %.
- The translation work keeps paying off in English too: the **beam block description** claimed to
  be "a glowing structural beam" — leftover concept text; it is the named teleporter pad, and now
  says so in English and German alike (caught by the translator, #646).
- The credits now thank the translator by name.

### 🛠️ Internal

- New `fluid_cell` persistence table in all three world repositories (SQLite, PostgreSQL,
  in-memory), restored on world load without forcing chunk generation.
- Block changes raise a typed `BlockChangeApplied` event, letting fluid audio and future systems
  distinguish simulation steps from player edits.
- A tamed companion silently lost its species' gait on cloning — fixed, and a reflection parity
  test now fails if a future species field misses the clone.
- Creature wire messages gain additive body-plan fields; the codec tag is unchanged, older
  clients simply render the standard body. No save migration anywhere in this release.
- Test suite at 1332 server + 154 client tests, all green.

## [2026.7.24] — 2026-07-30

The long-view release: on foot you can finally look into the distance. Binoculars zoom up to 6×, and
their thermal upgrade paints every energy signature — creatures, bandits, NPCs, lava, whole settlements —
straight through terrain and haze, each with its name and range. Closer to home, villages and cities now
keep a glass greenhouse of ripe berries you may walk into and harvest, and stations grow the same crop
in a hydroponics bay. The in-flight system chart stops reading as a random scatter of discs — it is
centred on its star now and draws the orbit each planet actually rides — and a click on it finally lands
where you made it. Rounding it off, two community contributions: the game speaks a third language,
Italian, translated from scratch by a player, and the portal website works with a keyboard and a screen
reader after a stranger took the time to write down what was broken.

### 🔭 Binoculars, and a thermal upgrade that sees through walls (#629, #630)

- **Binoculars** — a workshop tool (2 iron plates, 2 glass, 1 cable; blueprint 1 data fragment, 4 iron
  plates, 2 glass). Hold them and **right-click to raise the optic**, right-click again to step the
  magnification (**2× · 3.3× · 6×**), once more to lower it. A scope surround, a centre reticle and the
  magnification are drawn over the view, look sensitivity and head-bob are damped along with the zoom
  (at 6× an undamped mouse is unusable), and the optic drops itself when you switch item, open a menu,
  board a speeder or fly.
- **Thermal binoculars** — the upgrade: the workshop recipe *consumes* a plain pair (plus titanium,
  a circuit board and crystal), so you carry one optic, not two. Press **I** while looking through them
  and the world grades cold while **every energy signature lights up through terrain**: hostiles hot
  red-orange, wildlife amber (dimmer asleep, icy in stasis), your tamed companions green, NPCs
  cyan-white, other players white, lava deep orange, and settlements, factories, ruins, bases and your
  ship as magenta bearing columns. Each contact carries its **name and range** ("Bandit camp · 143 m").
- **This does not extend your view distance** — terrain only exists as far as the world is streamed
  around you, and that is where the haze ends. What the thermal mode buys you is *contacts*: they read
  straight through the fog, so you can tell what is out there before you walk into it. Anything past the
  streamed edge is drawn at that edge along its true bearing, with the real distance in its tag.
- Stealthed players stay invisible — the scope cannot defeat a stealth field. The reduced-effects setting
  drops the full-screen grade and keeps the contacts. The thermal key is rebindable in Settings → Controls.

### 🌱 Greenhouses in settlements and stations (#626, #627, #628)

- **Every village and city now keeps a greenhouse you can walk into and harvest.** A village grows berries
  in soil beds under a timber frame with a pitched glass gable, lit by a torch behind a hinged door; a town
  or city runs a **two-tier hydroponics bay** — iron frame, full glass shell, trays on the floor and on a
  rack above, ceiling grow lights that make it glow at night, and a sliding door. A city keeps 2–3, a town
  1–2, a village one. Beds run along the aisle, so walking in doesn't put you in the crops. Ruined
  settlements get the shattered shell.
- **Greenhouse berries are always safe to eat.** Wild plants roll toxic on about a third of all worlds —
  a village greenhouse would have grown poison. The cultivated crop never joins a world's wild flora, never
  turns toxic and keeps its ripe red on every planet. Wild flora keeps rolling toxic, as before.
- **You may pick a plant, but never dismantle a house.** Settlement and station blocks are protected from
  mining, which also made the berries unpickable — plants are now exempt, and a picked crop **regrows on
  its bed**, so a greenhouse is a renewable food source rather than a one-time raid.
- **Stations grow food too.** Space stations carry the same hydroponics bay, and plants aboard them now
  actually regrow (worlds without a planet surface skipped the whole growth cycle before).
- **Grow your own:** 3 berries make 2 **berry seeds** by hand, and a **hydro tray** (workshop: metal panel,
  glass, plant fibre) lets you farm without soil — plant a bed at your own base.
- **New worlds only** — settlements and stations are built when a world is created, so existing saves keep
  their current villages.

### 🧭 The flight chart reads as a star-system chart (#623)

- **The system chart (M in flight) is centred on its star now** and every planet — and every landable
  asteroid — rides a drawn **orbit ring in its own colour**. Until now the star was a dot shoved against
  the rim whenever the framing lost it, and the bodies read as a scatter with nothing to say they orbit
  anything at all. A planet with rings (#596) wears them here too, as an ellipse.
- **A click now lands where you made it.** Setting a nav waypoint on the chart put it somewhere else
  entirely, and clicking a body to target it practically never took — the chart read clicks half a chart
  away from where the markers live. Both directions of the projection now come from one place, so they
  cannot drift apart again. *(Present since the chart arrived in 2026.7.23.)*
- The chart also stopped zooming out for no reason (the oversized body you launched from was padding the
  fit), and that body finally shows its real planet colour instead of a stand-in pale green.
- Moons deliberately get no ring — they sit on ladder slots just outside their parent, where a ring would
  collapse into its disc. The surface planet map is untouched.

### 🇮🇹 Italian, the third language (#99, #582)

- **The game speaks Italian now** — well, the block names do. All 290 block names and descriptions were
  translated from scratch by [@alessandroquirino-lab](https://github.com/alessandroquirino-lab), the first
  community language in the game, and more key groups are on the way.
- **Anything not yet translated stays English**, key by key, so a language can grow one group at a time
  instead of having to be finished before it works at all.
- Italian is **not offered in the settings menu yet**: it appears there once enough of the interface is
  covered. Until then it loads for anyone who selects it by hand in `client_settings.json`.

### ♿ Portal website accessibility (#574)

- **Every form field on the portal now has a visible label** — account creation, sign-in, password
  recovery, player name, new world, feedback and player reports. Placeholders alone vanished as soon as
  you started typing, and screen readers could not tell two "account name" fields apart.
- **Status and error messages are announced** — the message line at the top of the page is a live
  region now, and a blocked action moves the cursor to the field that needs fixing.
- **Enter submits again** — each flow is a real form, so pressing Enter in the password field signs you
  in instead of doing nothing.
- **"Forgot your password?" is a proper button** that reports whether it is open and jumps into the
  recovery fields, and keyboard users get a clearly visible focus ring across the whole portal.

Found and reported by [@SpaleRuby](https://github.com/SpaleRuby) — thank you!

### 🛠️ Internal

- A locale-coverage tool (`tools/locale_report.py`) reports per-language and per-key-group translation
  progress, and CI now checks contributed locale files for invented keys, lost `{0}` placeholders and
  blank values — so a translator gets told by the machine instead of in review.
- `SystemChartLayout` (Shared) holds the flight chart's projection and its inverse together, covered by
  round-trip tests over real generated star systems.
- Greenhouses ship with 20 new tests, two of them end to end — harvest and regrow a crop in a real stamped
  village, and the same aboard a boarded station.
- Both binocular tools are purely client-side: no protocol change, no server validation, no suit-energy
  cost. The two new shaders are registered as always-included so they survive player builds.

## [2026.7.23] — 2026-07-30

The milestones release: the game finally tells you what you have achieved and what to try next.
16 achievements track live progress with real item rewards, torches and hand-crafted wooden doors
make a first base possible without a workshop, shaped blocks take the angle you choose, and some
planets now carry Saturn-like rings you can see from their own surface. A flight system chart with
nav waypoints and six-colour planet marks turn space into something you can navigate, and stacks
holding 1024 mean a mining run no longer ends with a full pack. Rounding it off, this release
closes the whole batch of playtest reports about **losing things**: a full inventory can no longer
destroy what you craft or mine, you cannot fall through the world anymore, and a 2-block-high
opening is walkable again.

### 🏆 Achievements with rewards and live progress (#614)

- **16 achievements across mining, building, crafting, exploring and survival** — from "mine 5 iron"
  to visiting your first other planet. Each one shows **live progress as a tally with a filled bar**
  ("3/5"), so the list doubles as a guide to what you could do next.
- **Earning one hands you an item** — a medpack, an energy cell, ore, a better tool. If your pack is
  full the unlock is *deferred*, not consumed: you are told to make room and it is awarded on the next
  step of progress, so a reward can never be dropped into nowhere.
- Progress and earned achievements are saved per player. Existing saves start at zero and settle on
  join — which also means achievements added later are paid out on your next login.

### 🔥 Torches and cheap wooden doors (#616, #611)

- **Torches: 1 wood log + 2 plant fibre at the hand station makes four.** No workshop, no metal, no
  research — lighting a first base is no longer a grind. Aim at a wall to mount one; it is a slim prop
  with **no collider**, so you walk past torches instead of bumping into them, and the flame flickers
  (neighbouring torches deliberately flicker out of step).
- **A torch needs air.** On a body with no atmosphere placing one is refused with a reason you can act
  on instead of leaving a dud that mysteriously gives no light. A toxic atmosphere is fine — you need a
  suit, the flame does not.
- **A wooden door from 4 wood logs at the hand station.** Both existing doors were deep in the tech
  tree (metal panels, a bronze gear, a workshop; the sliding one a circuit board on top). The wooden
  door swings by hand with E, reads in warm light wood so it is clearly not the metal one, and hands
  itself back when you mine it.

### 🪐 Planetary rings (#596)

- **Some planets now carry Saturn-like ring systems** — tilted, banded discs with seeded gaps and
  an icy tint, unique per planet. You see them from orbit while flying the system, on the discs of
  ringed neighbours in another world's sky (pale and sky-washed by day, like the real Moon), and —
  standing on a ringed planet itself — as a ribbon arcing across the sky: bold at night, a faint
  pale arc by day.
- Ring assignment is deterministic from the world seed (every player sees the same rings) and
  purely visual; rings are deliberately rare (~1 planet in 9; large and icy/crystal ones more
  often), but **the planet you start on always carries them** — the band across your home sky
  greets you from the first spawn. **Existing worlds gain rings too** — nothing else about your
  universe changes.

### 🧭 Flight system chart & nav waypoint (#597)

- **Press M while flying to open the system chart** — a top-down map of the current system drawn
  from the real flight positions: star, planets, moons, asteroids, stations, wrecks, hostiles, and
  your ship with its heading. The ship holds position while the chart is open; the key is
  rebindable in Settings → Controls.
- **Click to set a nav waypoint** — click a body or station to target it, or click empty space for
  a free waypoint. The space radar shows it as an amber marker with its own live distance readout,
  and the VEGA autopilot (P, AI Core Mk2) now flies to *your* waypoint instead of just the nearest
  station. The waypoint clears automatically when you travel — no stale markers in the next world.

### 🎨 Colour-marked planets in the star map (#613)

- **Mark planets in space, several at once, each in its own colour.** Until now the only marker in the
  game was the single planet-*surface* waypoint — one at a time, one colour, gone on travel. In the
  travel screen a body now takes a mark from a fixed **six-colour palette** (red, orange, yellow,
  green, blue, purple) — named and translated rather than a free colour picker.
- **One button cycles colour → next colour → off**, tinted in the current colour, so marking and
  recolouring need no extra controls. Marked bodies get a matching halo in the animated orrery (it
  tracks its planet along the orbit) and a coloured bullet with the colour's name in the body list.
- Marks are stored locally per world — your private notebook, never sent to the server.

### 🪜 Choose the placement angle for shaped blocks (#615)

- **The rotate key now walks the quarter turns first.** Stairs, slabs and every other shaped block used
  to derive their facing solely from the direction you were standing in, so getting the turn you wanted
  meant shuffling around — impossible when building into a corner or against a wall. Rotate now steps
  through the four quarter turns about the current up-face, then moves on to the next face, then back to
  Auto, and the HUD hint names both parts ("+Y · 180°").
- No world-format change and no save migration: the chunk and wire formats have always carried all 24
  orientations — only the control over the yaw was missing.

### ⏸️ The Esc menu really pauses a singleplayer world (#612)

- **Nothing stopped before.** The dialog was already titled "Pause" with a "Resume" button, but hunger
  drained, creatures kept hunting, night kept falling and the clock kept running while you read the
  menu. Opening the menu in singleplayer now genuinely holds the simulation.
- The hold is a server-side intent rather than a client freeze, because singleplayer runs the bundled
  server as a separate process — stopping only the client would have frozen the camera while the world
  carried on. Entering the hold also **saves**, which doubles as a safe point if the client never
  comes back. Multiplayer is unaffected.

### 🎒 Stacks hold 1024 instead of 99 (#603)

- **Bulk items stack to 1024 per slot.** Every block, ore, material and component (108 items) now fills a
  slot with up to 1024 instead of 99 — a backpack holds ~24,500 blocks instead of ~2,400, so long mining
  runs stop ending with a full inventory that silently eats what you dig.
- **Tools, weapons and equipment are unchanged** (still one per slot), and the deliberately scarce goods
  keep their small caps (medpacks 20, energy cells 50, access codes 10, food 16).
- **Crafting keeps up.** A single craft order accepts a full stack (was capped at 999), and the crafting
  screen's "Max" button now offers up to a full stack instead of stopping at 99.
- Existing saves need no migration: old 99-stacks simply keep filling past 99 as you pick items up.

### 🗑️ Throw unwanted items away

- **New "Throw away" button** in the Inventory and Cargo Hold tabs (#599). Until now nothing could actually
  be *removed* — the cargo hold, a storage crate and the ✕ on the quick-bar all just move an item somewhere
  else — so a stack of dirt you no longer want was carried around forever. It asks once before destroying,
  and clears every stack of that item at once.
- **Your starting equipment is safe.** The drill, scanner, suit lamp, machete and sidearm have no throw-away
  button and are refused by the server, so nobody can strand themselves without a way to dig or to see.
  Everything else — ores, blocks, food, better tools — can go.
- **A full backpack no longer eats things in silence** (#600). With inventory *and* cargo hold full, mined
  drops and craft outputs were destroyed without any message at all. You now get a warning instead — rarer
  now that stacks hold 1024, but no longer invisible when it does happen.

### 🛠️ Admin teleport by landmark, not by coordinates

- **`/tp` takes a target word.** World admins can jump to a landmark on the body they are standing on —
  `/tp ship`, `/tp village2`, `/tp pad1`, `/tp factory1`, plus `ruin`, `vault`, `wreck`, `camp`,
  `monument`, `treasure` and anything a player built here (`base`, `beacon`, `beam`, `station`).
  Targets are addressed by kind and a stable 1-based number rather than by their generated names, and
  the number can be written either way round: `/tp village2` and `/tp village 2` mean the same place.
- **`/tp` on its own lists what is here** — every resolvable target with the exact word to type and its
  distance, so the numbering is discoverable instead of guessed at.
- **Factories now show on the planet map.** They were tracked by the server but never drawn.

### 🧑 Bandits look like people again (#601)

- **No more red-eyed robbers.** The bandit's red headband sat across the top of the head and, at any
  distance, read as a pair of glowing red eyes — exactly the look of the Guardian machines. Bandits
  now have a real face (eye whites, pupils, brow), hair, and a **cloth mask over nose and mouth** as
  the "this one is a robber" cue.
- **Their gear stopped glowing Guardian red.** The energy blade, the blaster muzzle and the gunner's
  tracer shot are now cold blue — bought human tech, not alien machine.
- **Every bandit looks like a different person.** Skin tone, hair, mask and jacket colour all vary,
  so a raider camp is a group of individuals instead of one face copied four times.

### Fixed

- **A full inventory no longer destroys what you make or mine (#607).** Crafting with all slots
  occupied and no cargo hold in reach consumed the inputs, produced nothing and still showed a success
  message. Craft, dye, re-shape, disassemble, mission turn-in and picking a placed door back up now
  check for room *before* consuming anything and refuse with a clear message; mining leaves a block
  standing (loot included) rather than clearing the cell and dropping its drops into nowhere, and area
  mining skips such blocks instead of destroying the loot. Loot from something already destroyed warns
  you instead of vanishing silently.
- **You cannot fall through the world anymore (#608).** Placing a block into your own feet cell — which
  the game allows on purpose so pillar jumping works — could, in a fast fall, wedge the collider inside
  the new block and push it down through every block below, forever. You are now lifted onto the cell's
  top explicitly, which also covers another player filling the cell. On top of that, the last safe spot
  you stood on is remembered: being stuck inside solid geometry or dropping below the build band puts
  you back there (ladders and swimming excluded).
- **A 2-block-high opening can be walked through again (#609).** The 1.8 m capsule leaves ~0.14 m of
  headroom under a 2-block ceiling, and the auto-step sweep ate far more than that, so players got
  wedged in doorways they had built themselves. Step height is now capped to the headroom actually
  available — slabs and stair treads are still climbed in the open.
- **The craft toast is translated and names the item (#610).** It read "Crafted glass" in an otherwise
  German UI, showing the raw recipe key; craft failures no longer push raw English server text at the
  player either.
- **The admin report list shows one row per report (#617).** Every in-game F1 report reaches the inbox
  twice by design (client direct + the game server's richer snapshot), and the list counted both — a
  batch of 8 player reports appeared as 16 rows. Matching halves are now paired into one row: the
  player's own wording as the label, linked to the record that carries the screenshot and snapshot,
  with a "+1" chip to reach the other. Ingest and the read API are unchanged — a player report is
  never dropped.

## [2026.7.22] — 2026-07-29

The wayfinder release: the planet map becomes a real navigation tool and the world generator
stops losing villages. Map markers are redrawn as bold, backed, colour-true pictograms, waypoints
get their own compass icon with a live distance readout, and every structure a world rolls is now
guaranteed a home — with foundations that adapt to slopes, lakes (stilt villages!) and lava.
Rounding it off: menu dialogs are properly opaque again, and moons no longer hang as black
silhouettes in the daytime sky.

### 🗺️ Planet map you can actually read (#592)

- **Landmark markers are finally legible.** The world-map marker set (`map_*`) is regenerated as
  bold filled pictograms (the old thin-line icons lit as few as 1 % of their pixels), every marker
  now sits on a dark backing disc so it separates from any terrain colour, and markers are ~1.5×
  larger — and additionally scale with the UI-scale accessibility setting.
- **Marker colours mean something again.** The icons are pure white ink, so the tints show true:
  occupied landing pads are red (they rendered grey before), waypoints amber (they rendered green),
  and the legend shows each marker in its real on-map colour — with the full marker set listed,
  including the previously missing base icon.
- **Waypoints work as navigation.** The HUD compass shows the map-set waypoint as its own flag icon
  (no longer a tiny amber square identical to beacon blips) with its own distance readout, compass
  blip distance is log-scaled so approaching a target is visible (before, everything past ~37 m
  pinned to the rim), and a stale waypoint no longer survives travelling to another planet.

### 🏗️ Structure placement guarantee & terrain-adaptive foundations (#586)

- **What the world rolls, the world gets.** Settlements, ruins, factories, bandit camps, monuments,
  vaults, treasure chests and data cubes are no longer silently dropped when the terrain is dramatic:
  the placement search now escalates — classic dry-and-flat spots first, then widening best-fit rings —
  until every rolled structure has a home. (New worlds; existing worlds keep their exact layout.)
- **Foundations that fit the terrain.** The seat adapts to what it lands on: slopes get stepped terrace
  aprons instead of sheer foundation walls, rugged massif flanks get a cut-and-fill rock shelf, lakes
  carry **stilt villages** on pile platforms (and drowned ruins), lava plains may hold a dead city on a
  basalt plinth, and vaults under a water body rise as a diveable stone **well head**.
- **Placements are now pinned.** Where each structure landed is stored with the save at first stamp, so
  future placement improvements can never move villages, camps or vaults out from under their own blocks
  (previously the positions were re-derived from the seed on every load).

### Fixed

- Other planets and moons in the surface sky no longer read as dark silhouettes against the
  daytime sky: a sky-colour atmosphere wash makes them pale and sky-tinted by day (like the real
  daytime Moon), and their unlit night sides survive as a faint disc instead of vanishing to
  black. Airless worlds and the space view are unchanged. (#585)
- Menu dialogs (world options, account, settings, …) are properly opaque again instead of
  ghost-transparent, and they all share one consistent darkening scrim behind the panel — the
  menu behind a dialog no longer bleeds through the text. (#588)

## [2026.7.21] — 2026-07-29

The landforms release: worlds finally dare vertical drama. The regional terrain pool grows from
five to eight archetypes, a rare drama tail pushes peaks toward Y ≈ 280 under automatic snow,
table mountains, massifs and rift chasms land as far-visible landmarks, and three new planet
types join the galaxy. Below ground the build band opens to Y −2100 — the deep kilometre — with
ore density that ramps up and deep caves that stay partly open below the lava table. Existing
worlds reshape once (like the 0.9.0 overhaul); everything players built stays in place.

### ⛰️ Terrain extremes & landform variety (#576, #577, #578, #579)

> ⚠️ **One-time world reshape:** terrain is derived from the seed, so existing worlds change shape
> once with this release (like the 0.9.0 worldgen overhaul). Player-built blocks survive in place.

- Three new regional terrain archetypes join the blend pool: **plateau decks** (terraced mesa
  country), **extreme peaks** (sharpened crests far above the old ceiling) and **rift gorges** —
  and worlds now draw 2–8 archetypes instead of 2–5, so regions differ more. (#576)
- A **~6 % drama tail**: a small share of bodies rolls 1.9–2.6× relief instead of 0.9–1.5× — the
  rare world that reads genuinely extreme, with peaks toward Y ≈ 280 under automatic snow and ice.
  (#576)
- **Table mountains**: sparse flat-topped buttes with near-vertical walls on dry, rocky-reading
  worlds (dunes/mesa/canyon styles + savanna) — a climbable landmark with a dead-flat crown. (#577)
- **Massifs and rift chasms**: rare single giant mountains (+120–220, ridged flanks, iced summits,
  visible from very far) and deep straight gorges (50–130 blocks) that flood into fjord lakes where
  they dip under the sea. At most one landmark claims a column; everything stays seam-free and caps
  safely under the atmosphere line. (#578)
- Three new planet types: **Tablelands** (monumental grand-mesa terraces), **Badlands**
  (fine-ridged painted gully country) and the exotic **Karst** (sheer jungle towers with walkable
  crowns) — with DE+EN names and descriptions. (#579)

### ⛏️ The deep kilometre opens up (#580)
- The vertical build band now reaches **Y −2100** (was −512): even the deepest-rolled world
  foundation is reachable, so "dig to the bedrock" works on every world.
- Cave/ore calibration now samples the full depth band, deep caves below the lava table stay
  **partly open** (coherent molten regions instead of a uniform lava bath), and ore density ramps
  up to **+60 %** over the first ~600 blocks down — digging deep rewards instead of frustrates,
  while shallow starter veins stay exactly where they were.

### 🧹 Fixed
- Monuments: a body whose roll decided "no monuments here" never persisted that decision and
  re-rolled it on every load — the decision is now recorded like every other stamp. (#578)

## [2026.7.20] — 2026-07-28

The suit-up release: pilots finally look like astronauts — a proper spacesuit with an open helmet,
visor band, gloves and a life-support pack, while NPCs deliberately stay civilian so a suited
figure is always a real player at a glance. And a forgotten account password is no longer fatal:
rescue codes at signup, in-game password change and an operator reset path close the last gap in
account access. Also the first release the new startup update notice announces on its own.

### 🧑‍🚀 Player avatars now wear a spacesuit (#564)
- Your avatar (third-person, other players, the avatar editor and colour-menu previews) now reads
  as an astronaut: an open helmet with a raised dark-glass visor band, gloves, a neck seal and
  collar ring, a chest control panel and a life-support backpack with twin tanks. The suit tints
  with your chosen avatar colours, and your face — including a drawn pixel face — stays visible
  through the open visor. Settlement and station NPCs deliberately keep their civilian look, so a
  suited figure is always a real player at a glance.
- Fixed invisible head gear: the armor-helmet and helmet-lamp visuals had been buried inside the
  avatar's head since gear existed (a coordinate-space slip). The armor helmet now shows as an open
  face-guard shell over the suit helmet, the lamp sits visibly on its side, and the armor backpack
  replaces the suit's life-support pack while worn.

### 🧹 Fixed
- Portal website: the rules-consent checkbox rendered as a centered full-width block (the global
  input styling caught it) and its label wrapped awkwardly around the button — it is now an
  inline checkbox in a proper flex row, on both the signup card and the rules re-accept box. (#560)
- WorldHost: the admin password-reset log lines no longer include raw account ids (they log the
  account name instead, matching the signup log rule; CodeQL cs/cleartext-storage), and the API
  twin now resolves the account first so unknown ids take the refusal path too. (#561)

### 🆘 Rescue codes + operator password reset — a forgotten password is no longer fatal (#557, #558)
- **Rescue codes ("Rettungscodes")**: every new account gets 3 one-time codes at signup — shown
  exactly once with a big "write these on paper!" prompt (in-game and on the portal website). A
  code plus a new password resets a forgotten account password via the new "Forgot password?"
  button; codes are stored only as PBKDF2 hashes, survive sloppy typing (case/spaces/dashes),
  and can be re-issued from the Account panel (current password required — the old set is void).
- **Operator reset**: the `/admin` account lookup gained a "reset password" button — it shows a
  one-time readable temp password (never in a URL), signs out every session, and the next login
  lands the player directly in the change-password form until they pick their own. Developer
  accounts are excluded on every path, so admin credentials can never take over the operator.

### 🔑 Account access: change your password + clearer sign-in (#555, #556)
- **Change your account password in-game**: the Official Worlds → Account panel now rotates a known
  password (current one required; every other signed-in device is signed out). New endpoint
  `POST /api/account/password` — wrong-guess attempts share the failed-login budget, so a stolen
  session cannot brute-force its way to owning the account.
- **The sign-in form no longer causes lockouts**: signing out keeps the account name prefilled (it
  was blanked, and players then typed their *player* name and concluded the account was gone), the
  password field is labelled "account password" (it borrowed the world-password wording), and both
  the in-game and web signup say clearly that the account name is for signing in only — the player
  name stays a separate, freely changeable identity.

## [2026.7.19] — 2026-07-28

The constellation release — and the first under the date-based version scheme (`YYYY.MM.N`, see
[ADR 0012](docs/developer/adr/0012-calver-date-based-versioning.md)): after v0.9.1 comes
v2026.7.19, July's nineteenth release. Newly created worlds roll star-system archetypes from lone
giants to pirate havens, the installed client finally announces new versions by itself from an
official update feed, and the devblog release notes are readable in-game.

### 🌌 Star systems have character now (#546–#549)
- **Every system rolls an archetype** in newly created worlds: alongside the familiar mix there are
  **Lone Giants** (one oversized planet with 4–8 moons), **Swarms** (many small planets, hardly any
  moons), **Belts** (asteroid fields with barely a planet), **Hubs** (guaranteed stations and busy
  trade lanes), **Desolate** systems (empty, silent space), **Pirate Havens** (always lawless — no
  stations, more camps, more wrecks) and **Twin Worlds** (two like-sized planets on close orbits).
  The home system never rolls the hostile/empty archetypes, so a fresh start stays friendly (#546).
- **Planets genuinely differ in size now** (#549): archetypes bias the walkable circumference —
  giants reach 16000 blocks around, swarm dwarfs go down to 4000 (the classic band is 5000–12000) —
  and the orbit view, the sky and gravity all reflect it.
- **The inhabitants follow the archetype** (#547): trader traffic, pirate-space flags, bandit-camp
  odds, ambient drones/UFOs and wreck frequency all read the system's character; the previously dead
  **Danger** world option now scales hostile encounter odds globally. The synthesised fallback
  station only appears in the home system anymore — a Desolate system out there really has none.
- **The space view keeps up** (#548): moons stack on their own orbit rings around their true parent
  planet (a giant's 8 moons read as a family, not one crowded shell), and the from-the-surface sky
  sizes bodies by their real circumference, capped at the 14 most prominent.
- **Existing worlds are completely untouched**: variance only applies to worlds created from this
  release on (the galaxy re-derives from the seed, so changing counts on an old save would orphan
  visited worlds — bias 0 and the Standard archetype reproduce the old layout bit-for-bit).

### 📅 Date-based versions
- **The version scheme switches from SemVer to CalVer `YYYY.MM.N`** (year, month, release counter
  within the month) — this release is the first under the new scheme; v0.9.1 was the last SemVer
  release. The tag stays the single source of truth and the format stays SemVer2-compatible, so
  auto-updates keep working across the switch. The machine-wide MSI shows the year mapped down
  (`26.x.x`) in Apps & Features because Windows Installer caps its major version field at 255 —
  all other surfaces show the full version.
- **The MSI install wizard's finish page now shows a copyright line** (© year JuMaVe Games).

### 🔔 The game finally tells you about updates (#543)
- **Update notice on startup.** An installed client now quietly checks for a newer release while the
  splash screens play and, if one exists, offers it on the main menu: *Install now* downloads and
  restarts into the new version, *Later* dismisses the notice until the next launch. Can be turned
  off in **Settings → Software update**.
- **An official update feed exists now.** Release builds attach the Velopack feed files to the GitHub
  release, and the client's update server defaults to it — previously the feed was never published
  anywhere and the URL shipped empty, so even the manual "Check for updates" button could never find
  one. Self-hosters can still point the URL at their own server's `/updates` endpoint.
- Applies from this release onward: older installs (0.9.1 and before) don't carry the check yet, so
  they need one last manual download.

### 📰 "What's new?" in the main menu (#543)
- **The devblog release notes are readable in-game now** — a new bottom-bar button opens them,
  localized in German and English, newest first. After an update the notes open **once** by
  themselves, so you see what changed without hunting for a blog post.
- Sourced from the same posts the website devblog publishes; the game fetches the latest feed online
  and falls back to the notes bundled with the build when offline.

### 🔗 Fixed
- **The GitHub link in the "Join in" overlay actually opens now** (#544) — it was link-styled text
  with no click handler on every desktop platform. It's a real button now, joined by a second one
  that opens the game website in your language.
- **Settings: language and back are always visible now** — they used to be the last rows of the
  scroll list, so leaving the screen meant scrolling the whole way down first. They sit in a fixed
  footer under the list now.
- **The pilot-name field on the main menu stands out** — an accented backdrop and a bold label make
  the required first step obvious instead of a grey side note.

## [0.9.1] — 2026-07-27

The relics release: somebody was here before you. Ancient monuments now stand on worlds — and on
airless moons — with glowing runes worth scanning, asteroids finally come in five distinct families
with their own crater relief, stopping a hosted world saves it properly again, and the in-game chat
help stopped shouting HTML at everyone.

> ⚠️ **Existing asteroids change with this release.** An asteroid's family and crater relief are
> derived deterministically from the world seed and were never persisted, so asteroids in existing
> worlds change surface type and shape — the same one-time cut as the 0.9.0 worldgen overhaul.
> **Everything players built or mined is preserved**, though blocks placed on an old surface can end
> up floating above or buried under the new one.

### 🗿 Monuments: somebody was here first (#522–#527)
- **Five new relics** stand on the surface of a world: a half-collapsed **arcade** of arches, a
  free-standing **gate** that leads nowhere, a ring of **standing stones**, a weathered **obelisk**
  and a **rune altar**. Up to three per world, never two of the same kind.
- **They are the only structure that also stands on airless moons** — whoever raised them did not
  need air either, and nothing has weathered them since.
- **Glowing runes.** Every monument is carved with them. **Scan the runes where they stand** and you
  read the inscriptions themselves: worth far more knowledge than identifying a stone, with a lore
  line and a new **Codex → Discoveries → Monuments** entry. Each kind of monument pays once **per
  planet**, so the stone circle on the next world is worth the walk too.
- **New building materials.** Ancient Brick and Rune Stone are freely mineable — like ruins, what you
  clear stays cleared — and yours to build with. About one relic in three hides a small relic cache.
- **Fallen towns finally have a landmark again:** ruins now keep the broken version of their central
  feature — snapped column stumps, an arch springer jutting into nothing, toppled inscribed stones.
- A new world feature that ships in a later release can no longer be stamped on top of somebody's
  base: the placement check now skips any footprint that already holds player-built blocks.

### ☄️ Asteroids come in five families now (#515, #518)
- **Every landable asteroid used to be the same crystal-covered rock** — one hardcoded type with no
  biome list, so every column of every asteroid surfaced as crystal. Asteroids now roll one of
  **five families** per body: **stony** (the workhorse — stone, basalt and sand over shallow iron,
  silicate, copper and tin), **metallic** (nearly solid metal, with cobalt, tungsten, platinum and
  neodymium deep down), **icy** (−95 °C, volatiles instead of metals), **carbon** (soot-black,
  cave-riddled, uranium and diamond deep, the best data-cache odds) — and **crystalline**, yesterday's
  everywhere-look, now the rare find.
- **Craters have character per body.** Crater density, basin width, depth, rim height and how rolling
  the regolith in between is are now rolled from each body's own seed instead of five global
  constants — and airless **moons** share the same path, so they gain the same variance.
- Every family carries copper and silicate, so the cable progression can never strand you on a rock
  without them — a content test now guarantees it.

### 🛟 Stopping a hosted world saves it again (#519)
- **Stopping a world from the admin page silently lost everything since the last autosave.** The game
  server inside the container inherited an ignored interrupt signal (a POSIX shell rule for
  background jobs), so the polite shutdown never arrived and Docker hard-killed the world after its
  full grace period — on every admin stop, scheduled restart and image redeploy. The server now
  handles **SIGTERM** directly and drains + saves before exit. Idle shutdowns were never affected.
- **The admin page answers immediately** instead of hanging for the whole stop: both stop endpoints
  run the container stop off the request path. And for an instance that will not go down there is a
  new, clearly-labelled emergency **kill** button (no drain, no save — the lever of last resort).

### 💬 Chat help that speaks your language (#507)
- **`/help` no longer floods the chat with what looked like broken HTML.** Placeholders lost their
  angle brackets (`/give Gegenstand [Anzahl]` instead of `/give <item> [count]`, DE + EN), the player
  help is two short lines again, and the 509-character admin wall moved behind **`/help admin`**,
  split into readable grouped lines. Ten hardcoded English `usage:` lines became proper DE + EN
  locale strings.
- **Closed on the way: a chat rich-text hole.** Any player could type `<color=…>` or `<size=200>`
  and recolour or blow up everyone's scrollback — every line the chat log shows is now sanitized.

### 🛠️ The in-game content editors match the game again (#508–#514, #516, #517, #520)
- The Material and Item & Recipe editors had drifted from the game's data model: the crafting-station
  picker offered two stations that **do not exist** (exporting them made the game refuse to start)
  while three real ones were unreachable — it is now derived from the game's own station list. Ore
  depth bands reach the true 2 048 blocks, a live readout shows the share of rock a vein actually
  claims, materials gained the palette category and dyeable/shapeable flags, items gained their
  missing stats (area mining, cooldown, scan-knowledge multiplier, vendor theme), and typed item
  keys are checked against the live registry before export instead of failing later at startup.
- **The merge pipeline behind the editors was broken outright**: the recipe merge tool crashed on the
  game's own shipped recipe file (legal `//` comments), and both tools rewrote whole data files —
  merging one material produced a 5 000-line reformat. A new splice-based tool now lands each merge
  as a 1–3 line diff.

### 🔧 Under the hood
- A faulted browser-gateway request now gets an honest `500` instead of a torn-down socket, and the
  gateway no longer waits out a ~2-minute idle sweep on shutdown — which also means a stopping hosted
  world's process exits promptly instead of being parked by an idle browser connection. (#536)
- CI got a broad wall-clock pass: platform-correct Unity Library caches (the Windows build was
  restoring the WebGL cache), a saved WebGL cache on the release critical path, and the 10 GB cache
  budget reclaimed. (#528–#533)

## [0.9.0] — 2026-07-27

The frontier release: space got wilder. Every world now has its own face, seas and volcanoes are real,
bandits roam the frontier — and the family running the servers got real oversight tools to keep
everyone safe out there.

> ⚠️ **Existing worlds change with this release.** The world generator was overhauled from the ground
> up, and terrain that no player has touched regenerates under the new rules — coastlines, caves, ore,
> rivers and snow lines will differ from what you remember. **Everything players built or mined is
> preserved** (player edits always override the generator), and each body's planet *type* is now pinned
> so it can never change again. This is a deliberate one-time cut for much better worlds ahead.

### 🌋 Every world is now its own world (#466–#481)
- **Per-body identity.** Two jungle planets used to be the same jungle twice. Now every celestial body
  seeds its own terrain, plant and creature rosters, settlements, ruins and colours — the map preview
  in the menu shows the actual world you will land on.
- **Real seas and coasts.** Sea level is derived from each world's actual terrain, so jungle, swamp,
  savanna and varied worlds finally have oceans (measured, not guessed: ~20–27 % water) — and ocean
  worlds roll how much land they keep, from island chains to near-endless water.
- **Ore you can actually find.** Cave and ore generation is calibrated against each world's real rock
  distribution — the old constants sat so deep in the noise tail that "there is no ore" was literally
  true. Veins now reach 2 048 blocks deep, starter veins near the surface pay out double, and deep
  caves below the lava table fill with molten rock.
- **Rivers, waterfalls, volcanoes.** Rivers get real headwaters and run 2–3 blocks deep, waterfalls
  actually fire (~200 on a highland world), and watery worlds grow basalt volcanoes with molten
  summit craters, vents and hot springs. Water meeting lava chills into the new **obsidian** block.
- **Cold peaks, warm valleys.** Temperature now drops with altitude: dithered snow caps and tree
  lines on highlands, cold-faded flora, and the HUD thermometer reads your position — rain in the
  valley can be snow on the summit.
- **Living-world fixes.** Fauna spawning reaches its intended population (the old cap starved it),
  lava creatures can finally spawn on melt pools, amphibians hold the water surface — and mined
  ruins, claimed wrecks and looted vaults **stay** mined, claimed and looted across re-entry instead
  of resurrecting (which also closes a free-ship exploit).

### 🏴‍☠️ Bandits: hold-ups on foot, raider camps, pirate ambushes in space (#504)
- **Lone robbers now roam some worlds.** Rarely, a scruffy figure with a red bandana walks straight
  up to you — and demands about a third of your two biggest stacks (never your tools). You get a
  real choice with a 25-second timer: **hand it over** and the robber keeps its word and leaves you
  alone for a long while, or **refuse** (or attack, or just stay silent) and it fights. Players with
  empty pockets are not worth the trouble and are simply left in peace. Killing a robber wins its
  loot — including anything you paid it earlier. New world option **"Bandits"** (Off/Rare/Normal/
  Frequent/Extreme, default Normal on survival worlds, Off on peaceful/family presets), live-editable.
- **Bandit camps.** Some worlds carry a small raider outpost — log huts behind a palisade around a
  campfire, guarded by melee and gunner bandits that attack on sight but never chase far from camp.
  The reward is their stash (better loot than ruins). Camps are yours to raze: the blocks are
  unprotected, a demolished camp **stays** demolished, and once every guard is down the camp is
  permanently cleared — the guards never respawn.
- **Pirate space.** About a quarter of all star systems are bandit country. In those, a raider ship
  may warp in mid-flight, close in, and hail you with a cargo demand (drawn from your inventory
  **and** hold) — the same pay-or-fight choice, while you keep flying. Pay and it warps out for
  good; refuse or open fire and it fights like any hostile. Bandit ships only ever appear when the
  rules let you shoot back (space combat on + ship weapons usable), so an unkillable extortionist
  can never happen. Destroying one returns your goods.
- **VEGA teaches the rules BEFORE the first hold-up.** The first time you enter a flagged sector or
  land on a bandit world, the ship AI explains what bandits want and that paying is a safe, valid
  choice — afterwards you get short "pirate activity flagged" warnings on entry, always before any
  bandit shows up.

### 🛡️ Moderation that explains itself
- **A blocked player is told what happened, at the next sign-in.** Until now a banned account signed
  in completely normally — the world list loaded, everything looked fine, and the wall only appeared
  at *create world* or *join*, with no way to find out why. The sign-in (and a poll behind it, since
  a ban can land while someone stays signed in for weeks) now carries the state, and the game client
  and the portal show a proper screen: the reason, since when, until when, and what to do if you
  think it is a mistake. (#496)
- **Bans can be timeouts.** The admin panel offers 1 / 3 / 7 / 30 days or "until lifted", with the
  3-day timeout as the default — it ends by itself, so nobody has to remember to lift it, and the
  player can be told the day they are welcome back. Alongside the operator's own words there is now
  a canned reason (chat, griefing, cheating, name, other) that the player reads in their own
  language. A ban also ends the sessions that are running right now instead of letting the offender
  play on until they feel like logging off. (#496)
- **A deleted world no longer just vanishes.** When an operator deletes someone's world, the owner
  gets a message with the world's name and the reason typed into the admin panel — previously the
  world row was gone and there was literally nothing left to explain it with. (#496)
- **World owners can block and kick players from their own world.** *Manage world → Manage players*
  (in the game and on the portal) lists everyone who has played there and lets the owner kick them
  out right now or block them for good — enforced at the join grant, so it holds for every client,
  and matching on the account, so a rename does not get around it. The rest of the game is untouched:
  this is the small hammer next to the operator's fleet-wide ban. World admins also get
  `/kick <player>` in chat. (#497)
- **The operator can never be banned or kicked** — not by a world owner's ban list, not by a kick, not
  even from the admin panel. Oversight of worlds where kids play must not be something anyone can switch
  off, and an operator locked out of their own fleet would have nobody left to lift it. (#496, #497)
- A kick now says the truth: if the player is not in the world at that moment (or the world is asleep),
  the owner reads *"the player is not in this world right now"* instead of a "kicked ✓" that never
  happened. The block itself always holds — it decides the next join. (#502)

### 🪐 Room to fly between the worlds
- **Planets and their moons no longer huddle together in space.** Out in the flight view, every moon
  used to sit glued to the surface of its planet, and the odd pair of planets came out nearly
  touching — the view kept a flat 8-unit gap between any two bodies, whether they were pebbles or gas
  giants, and that gap is less than the distance the ship itself is held at. The gap now grows with
  the bodies, so a moon rides at a real altitude above its planet and neighbouring worlds read as
  separate places you fly *between*. Measured across 2 400 generated systems the typical clear space
  between two bodies went from 8 to 21 units, and moon-to-planet from 8 to 22 — while the time to
  cruise out to the system's farthest body is unchanged. A moon of the world you launched from could
  also end up stuck *inside* it; it can't any more (#493).

### 🔍 The UI got readable (#482–#484)
- **VEGA speaks up.** The ship AI's dialogue panel and the scan-result panel were sized for a
  magnifying glass; both grew properly, and scan results arrive in your language instead of raw keys.
- **A real "HUD size" setting.** Settings gains a live stepper that scales the whole in-game HUD —
  change it and watch it apply, no restart. Scanned discoveries also land in a new Codex
  "Discoveries" chapter, with the species names captured at scan time (every world names its own
  species, so the name has to be remembered when it is known).

### 👁️ Family oversight: the operator can check on any world (#487–#490, #495)
For a game whose players are mostly kids, the family running the servers needs to be able to look
after them — without disturbing anyone's game.
- **Observer mode.** A *fleet admin* (the operator of the installation — not the same as a world's
  owner) can enter any world invisibly with `/spectate`: no avatar, no nameplate, no parked ship, no
  claimed landing pad, no player slot used, ignored by creatures and NPCs, invulnerable, flying
  freely through walls. Muted by default (`/say` to speak deliberately); block *removal* stays
  possible as the one in-world moderation lever, and every action is logged.
- **Finding things.** `/players` lists everyone the world knows — online and offline, with their last
  position and when they were last seen. `/builds` lists named bases, beacons, teleporter pads and
  stations with owners. `/goto` jumps to a player (even on another planet — the old `/tp` never
  could), to a named build, or to raw coordinates.
- **A world-detail page for the fleet panel.** Each world on `/admin` links to a page showing its
  players, structures and **build hotspots** — clusters of changed blocks that reveal a house built
  without any registered base — each with a ready-to-paste `/goto` line.
- **Who built this?** Block changes now record who last changed each cell and when ("last editor
  wins" — no history is kept, and the table gains zero extra rows). Old cells stay anonymous;
  attribution starts with this release.
- **Any world, safely.** The operator reaches private and password-protected worlds too — the worlds
  kids actually play on. The power is double-locked: it needs a developer account (registered only
  with a secret code) *and* the operator's player name, which is auto-reserved so nobody else can
  ever claim it. A normal account sees none of this — not even the world list.

### 🛰️ Fleet operations
- **The fleet admin panel can delete worlds.** Every row on `/admin` gets a folded-away `delete…`
  control: type the world's name (checked on the server — there is no undo), then either `delete`,
  which stops the instance and drops it from the registry but leaves its saves recoverable on disk,
  or `purge saves`, which erases them including the archived copy. Both now also remove the world's
  container object — instances run without `--rm`, and a deleted world never wakes again to clean up
  its own leftovers, so until today every deleted world left one behind for good. Arcade worlds show
  `reset…` instead, because the glitch.fun pool refills itself (and its replacement worlds are now
  numbered from the highest name in use, so a reset can no longer produce two "Glitch Arcade 3").
  Scriptable twin for bulk cleanup: `DELETE /api/admin/worlds/{id}[?purge=true]`.

### 🌍 Worlds portal
- **The portal links to the game's website.** The shared footer carries a "Game website ↗" link on
  every page of play.blocksbeyondthestars.de, and the landing page repeats it in a line under the
  headline where first-time visitors actually look — German pages to the German site, English pages
  to `/en`. Self-hosters can point both elsewhere or drop the link entirely
  (`BBS_WH_WEBSITE_URL` / `_EN`, `-` = off).

### ❄️ Cold worlds freeze over
- **Water on cold worlds now generates frozen.** Below the freeze line a sea, pond or river carries
  a solid ice sheet — one to four blocks thick, growing with the cold — and in the deep cold
  (ice-type worlds) the whole body freezes through to the seabed. The waterline is walkable: no more
  diving into open water on a −38 °C planet. On merely-cold worlds (tundra, high mountain lakes on
  temperate planets) liquid water survives **under** the sheet — mine through the hand-diggable ice
  to reach the water, the kelp and the fish below, and take an oxygen reserve: under a closed sheet
  you dig your way back out. Mined ice stacks and crafts into water by hand (2 ice → 1 water, as
  before), so frozen worlds feed an algae tank just fine, and ice remains placeable as a building
  block. Ships treat thickly frozen seas as solid ground and may land on them. Freeze edges are
  noise-dithered, so partially frozen lakes with open patches appear right at the freeze line.
  ⚠️ *One-time world change:* existing cold worlds freeze retroactively on next load (player-built
  blocks are untouched). (#501, closes #494)

## [0.8.7] — 2026-07-25

The homestead release: player bases and space stations get their first real life support. A new heal tank block heals, feeds and recharges everyone nearby, doubles as a settable home spawn point, and dying now lets you choose whether to wake up at your ship or at your base — plus the ship's console and lab stations finally do something, and glitch.fun visitors see Singleplayer first.

### 🏠 Your base becomes a home
- **New block: the heal tank** (workshop recipe behind a research blueprint). Placed in a base or a player-built station, it slowly heals and feeds every player within a few blocks and recharges the suit — the only way to refill suit energy away from the ship (a code comment had promised "only refills at a heal-tank" for months while no such block existed). Deliberately simple and robust: the placed block itself is the whole machine — no wiring, no fuel, nothing extra to persist. (#464, closes #460)
- **Press E on a placed heal tank to make it your home spawn.** The spot is stored per player, remembers which planet or station it is on and survives save/load — deliberately separate from the ship's medbay respawn point, which the game rewrites on every landing and jump (the reason it could never hold a base). (#464, closes #461)
- **Dying now asks where you want to wake up.** With a home spawn set, the death screen offers *"wake up at &lt;your base&gt;"* vs *"wake up at your ship"* — including a full world transition if you died on another planet (your ship re-homes with you), or a re-board if your home is a space station. Without a home spawn everything behaves exactly as before. Fail-safes everywhere: an unanswered choice falls back to the ship after ~30 s, and so does a home whose tank was mined or whose station no longer exists — you can never be stranded. (#464, closes #462)
- Fixed along the way: dying while boarded on a space station left you flagged as *"in station"* forever afterwards — permanent free life support and a hunger bar that never drained again until relog.

### 🛠️ The ship's console and lab finally do something
- The **console** and **lab** stations in ship interiors showed a "Press E" prompt with a raw untranslated key — and pressing E did nothing at all (a silent server no-op). E on the console now opens the Ship tab (status + repairs — the cockpit without the helm, so still no launching from a console), E on the lab opens the Tech/research tab, both prompts are properly named in German and English, and any future unknown station id logs itself instead of failing silently. (#464, closes #463)

### 🕹️ glitch.fun: Singleplayer first
- On play.glitch.fun the main menu now leads with **Singleplayer**, and the shared-worlds entry moved to second place as **"Multiplayer (Arcade)"** — the first live store feedback showed visitors didn't discover that an instant in-browser singleplayer exists at all. The swap is gated to the glitch context; native builds and the fleet's own /play menu are unchanged. (#458)

## [0.8.6] — 2026-07-22

The new-player release: this cycle went back to the first ten minutes — the exact stretch where Severin's second handwritten playtest kept getting stuck — and fixed the whole first-run loop, from the mission text that ran off-screen to the hunger bar that emptied too fast. It also makes the ship/station/settlement build editors genuinely usable in both languages, and clears the last see-through holes and washed-out panels off ship hulls.

### 🚀 The first ten minutes finally hold together
The six fixes below all come from Severin's second playtest and land squarely in the new-player loop. (#456, closes #450–#455)
- **The mission objective text is no longer clipped.** The description drew with no word-wrap inside a masked scroll box, so the tail — the actual "dig straight down for iron" hint — ran off-screen. It now wraps and scrolls to its real height, in both languages. (#450)
- **"Station not available" now tells you _which_ station.** Trying to cook meat used to fail with a hard-coded English line that never said you needed a **detoxifier**, not the workbench you were standing at. The server now sends a machine-readable token the client localizes and names the exact station (DE + EN). (#451)
- **Diggable ore is more common and easier to reach on every planet.** The per-world richness multiplier was raised, `iron_ore` was added to ice planets (where it was simply absent — an iron mission there was impossible), and the surface layer is now uneven: its thickness rolls between one block and the planet's full topsoil depth per column, so in the thin patches ore-bearing stone surfaces within a block or two and shallow digging is sometimes rewarded. (#452)
- **Hunger is gentler and now tiered like oxygen.** The flat, fast drain (a full bar in ~200 s) became an Off / Slow / Normal / Fast setting, with Normal draining over ~330 s. The world-options screen gets a proper four-step row (DE + EN); old `hunger=true/false` saves still load. (#453)
- **Consistent headroom under two-block-high ceilings.** The player capsule's skin width was left at Unity's default, leaving almost no clearance, and a step-up sweep would randomly punch your head into the ceiling ("sometimes I get stuck, sometimes not"). Flat two-high tunnels now pass reliably, while slabs, stairs and ramps step up exactly as before. (#454)
- **Crouch / sneak.** Hold Ctrl or C on the ground to shrink down, walk slower, and stop at ledges instead of walking off them — which also lets you lean out and place a bridging block against a ledge's side face. You stay crouched under a low ceiling instead of popping up through it. (#455)

### 🧱 Build palettes you can actually read
- The ship, station and settlement **build editors** shipped with a flat ~150-row material list sorted by internal English id and dotted with random hash-coloured swatches, and much of the ship editor's UI was hard-coded English. The palette is now grouped under localized section headers (markers and ship parts first, then block categories — building, terrain, ore, flora, light, door, machine), sorted by each block's **localized** name, and each entry shows the block's **real procedural atlas tile** as its icon — whose average colour also tints the 3D placement preview, so builds preview in true material colours. The ship and structure editors are fully localized (shape names, size tiers, markers, statuses), the Save button sits on its own full-width row so its label never gets clipped, and search fields have a proper placeholder. Roughly 75 new locale keys, and a content test now fails the build if any block category is missing a translation. (#446)

### 🩹 Ship hulls and crash telemetry
- **The last see-through holes in ship hulls are plugged.** A full hull cube next to a shaped block (slab, ramp, stairs, sphere) had its shared face culled while the shaped cell didn't fill the gap — a hole straight into the interior, visible in flight, on landed ships, in the paint preview and on other players' ships. Builders never saw it in the editor, only after launch. Raised **greeble** hull panels also rendered near-white from a zero-area texture footprint (the same defect fixed for bevels earlier); they now sample the hull's own texel and read as proper darker plating. (#448, closes #420)
- **Crash reports upload whole, and a broken Arcade says so.** Crash bodies were written straight into the live spool, so a reader could catch a half-written file and upload truncated JSON — reports are now written to a temp file and atomically moved into place. And if the minigame catalogue fails to load, the Arcade used to claim you had "no data fragments yet" (wrong, and it hid the real problem); it now shows a distinct "Games couldn't be loaded" screen instead. (#449, closes #425)

## [0.8.5] — 2026-07-19

The audit release: a full static bug-hunt swept the whole stack — client, server and the hosted-worlds fleet — and this release ships the fixes. The headline for players: the locked-cursor family of bugs is gone for good, world changes no longer leave ghosts behind, touch players can't get soft-locked anymore, and a series of exploits and denial-of-service holes on the server side is closed.

### 🖱️ One owner for the cursor — the locked-cursor bugs are gone
- **A dock or trade request arriving while the Tab menu was open used to permanently lock the cursor** — the accept/decline panel sat invisible under the crafting menu, the cursor never came back, and every T/K/U interaction was dead until restart. That worst case was fixed first with a targeted patch, and then the whole family was closed for good: instead of ~12 panels each writing the shared "menu open" flag and forcing the cursor lock on their own (last writer wins), a single arbiter now derives the cursor state **every frame** from the set of open panels and overlays. (#407, #413)
- The same rework fixes the whole checklist of cousins: pause-menu **Resume** re-locks the cursor again; **Alt-Tab** re-locks reliably in every mode, including space flight; a ship destroyed while its landing-pad chooser was open no longer leaves a dead map floating over the on-foot world; the Esc that closes a dialog can no longer *also* pop the quit prompt; Esc/Tab while typing in a search or name field just leaves the field instead of closing the menu; opening a menu while driving a speeder holds the hover position instead of dropping you; the planet map closes on Esc and won't open over the death prompt; and the crafting menu can no longer stack over trade/beacon/dock dialogs. The freeze during settle/teleport also stops draining suit energy. (#413)

### 👻 World changes no longer leave ghosts behind
- Landing, boarding a station, hyperjumping or entering a ship interior used to carry stale state along: the old world's **robots kept growling and firing** on peaceful destinations, ghost map markers and speeder prompts lingered, and **frozen remote players** stood around with live trade/dock prompts. A world change now clears every world-scoped entity list and remote avatar; the new world re-sends what actually exists there. (#412)
- **Ship hatches stopped ghosting for other players**: a launched ship's hatch used to float in place (and a freshly parked ship's hatch stayed missing) for everyone else until some other door toggled, because door registry changes were never re-broadcast. They are now. (#412)
- **The client stopped leaking ~20 MB+ per menu↔world cycle.** Unity never garbage-collects procedurally created textures, materials and meshes on its own — and this single-scene game never asked it to. Atlas textures, chunk materials, ship/speeder preview meshes and the static icon caches are now freed on world teardown, followed by a full unused-asset sweep. Especially relevant in the browser, where repeated world-hopping could run a tab out of memory. (#423)

### 📱 Touch & browser: no more soft-locks and dead ends
- **Naming a beacon or beam pad soft-locked touch players** (tablets, play.glitch.fun): the modal only closed on a physical Enter/Esc, and every on-screen touch control was hidden behind it — reload was the only way out. The dialog now has proper on-screen Confirm/Cancel buttons. (#408)
- **A failed content load now explains itself and offers Retry.** A malformed data file used to freeze the shell with no message; a failed WebGL content download left a dead menu showing raw `ui.*` keys forever. Both now raise a bilingual error overlay with a working Retry, and a mid-session re-load failure keeps the working in-memory content instead of tearing it down. (#422)
- **Browser builds finally ship crash telemetry**: the crash uploader ran on a thread pool that never executes on WebGL, so browsers reported nothing while the local spool grew forever. Uploads now use the browser-native path and the spool is capped. (#421)

### 🚀 Teleports actually stick now
- Admin teleports (`teleport_to_location`, `teleport_to_player`) and the ship-recall teleport were **silently reverted** a moment after arrival — the position change travelled on a channel the client's own movement stream immediately overwrote. They now use the same snap channel as the void-fall rescue, so the move is authoritative (and doesn't flash the death screen). (#414)
- The craftable **suit teleporter** gained its missing trigger: right-click the held item to recall to your ship — the server validates device, energy and cooldown, and rejections surface as toasts. (#414)

### 🛟 Failing loudly instead of silently
- **A failed singleplayer launch no longer strands you in a void.** When the bundled local server couldn't start — antivirus blocking the fresh EXE, a broken update, the port already taken — the client sailed on into an empty, chunk-less world with no explanation (exactly the first-run experience that makes people quietly uninstall). It now returns to the menu with a clear notice (including an antivirus hint), and a mistyped multiplayer address gets a proper "connection failed" instead of an endless loading veil. (#409)
- **A corrupt settings file can no longer destroy your identity.** A truncated `client_settings.json` used to silently reset everything *including the PlayerToken* that backs your claimed player name — leaving you permanently rejected under your own name. Saves are now atomic with a rolling backup, the token is additionally mirrored to its own file that settings writes never touch, and the menu tells you whether settings were restored from backup or reset. (#410)
- **A failed chunk mesh build is retried instead of becoming a permanent hole.** The off-thread mesher swallowed exceptions and never re-queued the chunk — leaving an un-meshed 16³ hole with no collider. Failures now re-dirty the chunk (bounded retries) and log the fault. (#421)

### 🛡️ Server: exploits closed, hardening everywhere
- **Item duplication via trade offers is fixed**: an offer listing the same item twice (with only one stack owned) validated per entry and paid out per entry — a straight item-minting exploit. Offers are now merged per item id before validation, with overflow-safe sums. (#406)
- **Wrecked ships stay wrecked**: the "downed" state never survived a server restart, so any rejoin returned the wreck fully repaired and flight-ready for free. It now persists on every backend; old saves are unaffected. (#419)
- **The admin `/api` fails closed**: without an admin password on a non-loopback bind, every admin route (config, backups, missions, logs) used to run *unauthenticated* — a password-less public Docker deploy was open to full takeover. Such deploys now answer 401 with a hint; local dashboards keep working; the public portal/download pages are unaffected. (#411)
- **Rate limits can no longer be bypassed with a forged `X-Forwarded-For`**: the fleet's world host trusted the header from *anyone*, letting a single machine mint fresh rate-limit buckets per request (unlimited signup floods, login brute force). Only configured proxies are trusted now (`BBS_WH_TRUSTED_PROXIES`, sane private-range default), and logins get a per-account backoff on failures — the real owner with the right password is never locked out. (#418)
- **Protocol and transport hardening** (#424): re-sent join requests are dropped instead of rolling the player back to their last autosave and re-running the expensive join burst; joins pass a per-connection token bucket; browser WebSocket connections get a cap and a handshake window (no more slow-loris socket hoarding); incoming MessagePack decodes with untrusted-data limits; a hung Docker daemon can no longer wedge the fleet's join path; and every secret comparison (admin tokens, report keys, server passwords) is fixed-time.
- **Fleet resilience** (#415, #416, #417, #426): the world reaper and the hourly archive sweep no longer race a world that is just waking up (which could SIGKILL a live container or move its database out from under it); one bad request can no longer kill the browser gateway's accept loop (previously a silent browser-only outage until restart); two unbounded server-side caches now prune themselves; ship **docking now requires same world + proximity on both request and accept** (it's guest access, and range was never checked server-side); and per-connection socket resources are reliably released.

### 📸 Also in this release
- All 13 English marketing screenshots were regenerated against the current engine, and the unattended capture pipeline that produces them was repaired. (#405)

## [0.8.4] — 2026-07-18

The visual-fidelity release: a real twilight, name-tagged ships, and an end to the "black silhouette / see-through floor" rendering bugs — plus the Medium-preset ambient-occlusion work and the browser-feedback fixes from this cycle.

### 🌗 Day & night now flow through a real twilight / golden hour
- Crossing the day/night terminator on a planet — or just standing still while the local day advances — used to **snap** almost instantly to a dark, starry sky, with no visible dusk or dawn. `Sky.cs` now computes a smoothstepped twilight weight that peaks with the sun on the horizon: a warm golden-hour horizon glow (which the distance fog inherits) plus a warm amber cast on the block light, sun disc and god-rays at low sun angles. Because it's driven by sun **height**, the dusk length scales with each planet's `DayLengthSeconds` on its own — long day → long lazy dusk, short day → quick one, no per-planet tuning. Stars now **rise as the sun sinks past the horizon** instead of popping on a still-bright sky. Airless / space-sky bodies keep a hard terminator (no atmosphere → no scattering), which also sets those worlds apart. Client-visual only. (#393)

### 🏷️ Ships now show their pilot's name in flight
- Other pilots in a space instance were rendered as ships / EVA suits but carried **no name label**, so you couldn't tell who was who. A floating nameplate now rides over each ship or suit via the shared screen-label layer — the same path as the ground remote-players, with a radar-scale distance fade (90 → 140 m). Synthetic NPC-trader poses have empty names and get no plate. Client-only; the name was already on the wire. (#386)

### 🎨 A sweep of rendering fixes — colour is back
- **Creatures no longer render as flat black silhouettes** — wild or tamed, flying or ground. The species colour arrived correct on the client but was crushed to ~15% of its true value by a stack of multipliers (grayscale hide-tile × the 0.35 ambient floor × the 0.6 asleep-dim, worst in linear space). `LitColor` gains per-material `_Floor` / `_Fill` (defaults leave every other user — avatars, doors, ships, stations, held items — byte-identical), only `CreatureBuilder` raises them, and creature hide tiles are lifted toward near-white on load (they're multiply-tint detail maps, not dark albedo). Detail is preserved; only shadows rise. (#396)
- **Sky bodies no longer render as black discs by day.** From a planet surface the sun and every visible body share the upper hemisphere, so the camera sees the body's unlit far side ("new moon") — a dark disc against the bright day sky. A new `_DayLight` blend in `SkyBodyPhase.shader`, driven by the day factor, lifts back-lit bodies toward a fully front-lit disc by day (limb darkening keeps their round depth); at night and twilight the true crescent/phase is preserved. Defaults to 0, so space view and the menu background are unchanged. (#399)
- **Flora no longer shows a see-through "transparent floor".** The ground under cross-plant flora and at the base of solid flora (puffballs, cacti, crystal domes) showed a hole to the sky. The mesher was culling the ground-top face because `IsTransparent` lists only glass/fluids/fields — not flora/foliage — so the sealed face left a gap the thin billboard couldn't cover. Flora and foliage neighbours are now treated as non-occluding, mirroring the AO occluder exactly; tree crowns stay a thin shell. Render-only; verified across biomes with a regression test. (#382)
- **Edge-bevel corners stopped rendering white.** The render-only T0 edge bevel drew white triangles at exposed convex corners because every chamfer vertex shared one zero-area UV (`uv.center`), which samples a near-white cross-tile average on the mipmapped, gutter-less block atlas. Each bevel vertex now gets a real per-vertex UV projected onto the block's own tile, so the chamfer samples the block's own, correctly-lit texel. (#382)

### 🌅 Distant terrain no longer pops in at the horizon
- **The horizon stopped popping.** Distant terrain used to appear abruptly at the view edge because the fog ended *past* the streamed terrain (up to 1.6× the view radius) and the haze was capped at 60–75% opacity — so the outermost chunks were always partly visible when they streamed in. The fog now saturates fully at the view edge, and the server streams **one extra chunk ring beyond the fog line**, so the last ring is already loaded-and-hazed and simply fades in as you walk instead of materializing from nothing. (#388)
- **The world no longer assembles in front of you after loading.** The loading screen used to lift as soon as the single chunk under your feet had loaded, while the rest of the view was still streaming and meshing — so you watched the landscape build itself for a few seconds. It now holds until the streamed view has actually finished arriving and meshing (with the same hard time cap so it can never feel stuck). (#390)

### 🤖 Walking ground robots actually spawn now
- The planet Guardian machines come in two variants — a flying scan-drone and a walking three-eyed ground robot — but only drones ever appeared in playtests. The spawn mix keyed off the raw live count while the spawn guard only fires below the cap, so at the default cap the count was always 0 or 1 at decision time and every slot filled as a drone; robots only showed at Frequent/Extreme or with 2+ players. The mix now keys off how many drones are already alive, guaranteeing a walking robot even at cap 2 (steady state: 1 drone + 1 robot) while still converging on the intended ~2-in-5 drone ratio at larger caps. Server-only. (#398)

### 💾 Singleplayer quit saves your live position
- Native singleplayer quit hard-killed the bundled server before its graceful drain + save could run, so everything since the last 5-minute autosave was lost — and on reload you reappeared at the last **durable** checkpoint (often the landing pad at the ship's heal-tank), a few blocks above your ship, falling onto the hull. Quit now closes the server's stdin and the server drains + saves your live position on the tick thread (up to a 5 s wait) before exit, mirroring the existing SIGINT → save path; it falls back to a hard kill only if the server wedges. Flag-guarded, so dedicated/docker hosts are untouched, and WebGL (in-process) is unaffected. (#401)

### ⚡ Medium preset: ambient occlusion at half the cost
- Itemised the Medium preset's GPU cost on the reference laptop (Ryzen 9 7940HS / RTX 2000 Ada) with a new per-feature probe: **SSAO was the entire Low→Medium frame-time cliff** — everything else Medium switches on (depth/opaque copies, SMAA, ground scatter) sat within measurement noise. Medium now runs **SSAO at half resolution**: it keeps ambient occlusion but roughly halves the pass cost (~2.8 ms vs ~4–7 ms full-res across runs), recovering a few milliseconds per frame. **High is unchanged** (full-res SSAO). (#374)
- The main-light shadowmap also drops 4096 → 2048 below High — free on the reference GPU, a small win on weaker ones; High keeps 4096. (#374)
- The PerfProbe harness gained per-feature toggles (`-perfFeature ssao=off|half|full,depth=off,smaa=off,scatter=off,shadowmap=…,shadowdist=…`) so one preset feature's cost can be isolated in a single thermal session, plus an optional dense night scene (`-perfDense`: Extreme creature abundance at forced midnight) to measure the glowing-entity light cost for a future pass. (#374)
- Hosted worlds now cap chunk streaming — and the first-visit worldgen that happens inside it — at a per-tick wall-clock budget (default **25 ms**), so one player's fresh join or fast flight over new terrain can no longer stall the shared tick for everyone else in that world. At least one chunk always streams; the rest resume the next tick, nearest-first. Tunable via `BBS_WH_CHUNK_STREAM_BUDGET_MS` (0 = off); dedicated servers can set it directly with `--chunk-stream-budget-ms` / `BBS_CHUNK_STREAM_BUDGET_MS`. (#360)

### 🐛 Reports show the right version
- Bug reports and feedback in the report inbox showed the game version `1.0.0` for reports that came in through the server (a `/bump`, its feedback forward, or a server crash), because the dedicated-server build never stamped its version and defaulted to `1.0.0`. The server build now bakes in the release version, and a `/bump` additionally carries the reporting player's own client build so the inbox shows the player's version rather than the server's. (#389)
- The server-side `/bump` forward now also carries the **screenshot** into the report inbox (top-level base64 node matching the F1 wire contract), so a graphics-feedback bump no longer arrives image-less — a reliable path for the picture even on older/native builds where the client-direct upload may not run. (#381)

### 📮 Browser feedback fixes
- **Feedback in the browser no longer needs F1** — F1 opens the browser's own help, so the in-game feedback dialog now opens with **F2** in WebGL builds (F1 stays on desktop). The HUD and flight hints show the right key per platform. (#376)
- **Raw `ui.*` keys no longer stick in the browser UI.** On WebGL the locale files load asynchronously, so a screen built during that window (e.g. the main menu) could show untranslated resource keys and never refresh. Cached shell screens are now rebuilt once the language finishes loading, and the missing `ui.feedback.send` label was added. (#377)
- **Browser feedback actually reaches the inbox now.** The WebGL build was uploading an empty `{}` body (IL2CPP stripped the report type's metadata), so reports were silently dropped while the game said "queued". The type is now preserved, and a server rejection shows a real error instead of a false "saved, will retry". (#378)
- **The two admin inboxes now point at each other** — the fleet admin and the ReportHost admin each note what the other one holds, so in-game feedback isn't hunted for on the wrong page. (#379)

## [0.8.3] — 2026-07-17

The performance release: a measured pass over the whole stack — meshing, physics, graphics presets and the network wire. Every claim below comes from automated before/after captures on the same reference laptop (Ryzen 9 7940HS / RTX 2000 Ada); the tool that produced them ships in this release too.

### ⚡ Exploring no longer stutters
- **Chunk meshing stopped allocating.** Building a chunk's mesh used to create fresh geometry buffers every time — the garbage collector ran ~25 times per second during a walk on High, each one a small stop-the-world pause. The buffers are now pooled and reused (~1 collection/s), and the worst frame in a full minute of walking dropped from 61 ms to 26 ms — **zero frames above 33 ms remain**. (#368)
- **The collision mesh is greedy-merged:** coplanar block faces collapse into large rectangles (collision-only — the rendered world is untouched, and collision behaves identically). Far fewer triangles to cook means cheaper physics baking on desktop and a lighter single-threaded collider build in the browser. (#369)
- The HUD stopped rebuilding its texts every frame, and the entity views stopped allocating per frame. (#365)
- Net effect on High/VD8: **41 → 48 FPS** in the walking benchmark, with the hitches gone entirely.

### 🎚️ Quality presets that actually scale (Low: +35%)
- MSAA 4x and HDR were silently on for **every** preset — Potato and the browser included. Now they scale: MSAA off on Potato/Low, 2x on Medium, 4x on High; HDR off on Potato; Potato additionally renders the 3D view at 75% resolution while the UI stays pixel-crisp. (#370)
- The holographic visor HUD rendered a second full-screen camera into a texture every frame — on every preset. That pipeline now only runs on Medium+ with visor effects enabled; below that the HUD is the same clean flat overlay it always falls back to. Flipping the setting or preset in the pause menu switches live. (#370)
- Measured on the Low preset: **72 → 97 FPS** in the same walk, zero hitch frames.

### 🌐 Browser: world data ~20x smaller on the wire
- Terrain chunks now travel **run-length encoded**: the browser's JSON wire path shrinks from ~15–25 KB per chunk to usually a few hundred bytes, and an initial view fill drops from several megabytes to a fraction — faster arcade joins on glitch.fun, a faster first picture in browser singleplayer, and lighter server egress. Native clients get smaller payloads too. The server always sends whichever encoding is smaller, so worst-case terrain costs nothing extra. (#371)
- Browser singleplayer already streams world data under a per-frame time budget, and phone/tablet browsers render at a capped pixel density since this cycle's quick-wins round. (#365)
- ⚠️ **Compatibility:** the network protocol version moves to 2. Updated servers reject older game versions at join with a clear "please update" message — the desktop launcher updates automatically, and browser players always run the latest build. Singleplayer is unaffected (client and bundled server always match).

### 📮 Singleplayer feedback finally reaches us
- Crash reports from the bundled singleplayer server and the rich F1-feedback snapshots now flow to our own report inbox (release builds only — dev builds stay local), so "it broke in singleplayer" no longer disappears into a folder nobody sees. Your screenshot is only ever sent once, and the local file remains the source of truth. (#373)
- Fleet worlds forward the crash-report key to every world instance, so a crashed hosted world reports itself on its next start. (#364)

### 🔬 For the curious
- **PerfProbe** — the automated benchmark behind this release's numbers: `-perfProbe` boots a fixed-seed world, records a standing and a scripted-walk phase and writes frame-time/GC stats, so every future perf claim is one command away. (#367)
- The pull-request CI gate is back under five minutes. (#366)

## [0.8.2] — 2026-07-16

A small arcade-identity patch for glitch.fun, straight from the first post-launch live tests.

### 🕹️ glitch.fun: your arcade identity now survives updates
- Returning visitors were rejected with "The name '…' belongs to another player" — over their **own** name: the name-verification claim keyed on browser-local storage, which Glitch effectively resets with every deployment (each release is served from a fresh content path). The claim is now derived from the Glitch install itself, so the same install keeps its identity in every browser and across every update — no more lockouts after a release. (#345)
- The player-name field in the menu now actually does something on glitch.fun: the requested name is sent along to the arcade gateway (which keeps the stable 3-character install suffix, so custom names stay unique), instead of being silently ignored and overwritten. (#346)

## [0.8.1] — 2026-07-16

The glitch.fun edition's launch-day round: the first live tests turned up several arcade rough edges (all fixed here), and in-game feedback now works in the browser and flows to our own inbox.

### 📮 In-game feedback (F1): works in the browser, lands in our own inbox
- **The F1 feedback key now works in the WebGL player.** Browsers have neither the HTTP client nor the threads the old uploader used, so the browser build could never actually send feedback — it now posts through the proper browser path. (#342)
- **F1 works during space flight too** — it was silently blocked in the flight view; the dialog also restores your cursor cleanly on close (matters for the landing-pad picker). (#342)
- **Feedback never gets lost:** a failed send is spooled locally and retried on your next launches (a handful of times, then quietly parked — never deleted), with a clear "saved, will retry" note. (#342)
- Under the hood, player feedback and crash reports now go to **our own report service** (`reports.blocksbeyondthestars.de`) instead of the old third-party endpoint. Already-installed builds keep using the old one for now. (#342)

### 🕹️ glitch.fun: arcade joins actually work now
- The arcade session gateway validated a visitor's install **before** registering it with Glitch — but Glitch's contract requires create-then-validate, so every fresh browser session was rejected with "could not be verified" and nobody could enter the arcade worlds. The gateway now follows the required call order (create/resume first, then validate), with a regression test pinning the sequence. (#334)
- **CORS knew the wrong address:** Glitch serves the actual game files from its S3 content bucket, not from `play.glitch.fun` — so the browser refused to even send the arcade requests. The bucket origin is now part of the default allowlist. (#336)
- **The arcade never sleeps:** the pool worlds now run permanently — woken at startup, never idle-exiting, re-woken automatically if one crashes — so a store visitor lands in a running world instead of waiting out a cold world generation. (`BBS_WH_GLITCH_KEEP_AWAKE=false` opts tight hosts out.) (#336)
- Fleet side (no download needed): the arcade gateway env passthrough was fixed in deployment, so the gateway is actually switched on. (#330)

### 🕹️ glitch.fun: pick your mode — arcade or singleplayer
- The page used to jump straight into the shared arcade world, so nobody ever learned that a full **browser singleplayer** exists. glitch.fun now lands on the menu with two clear choices: **Play Online (Arcade)** and **Singleplayer** — still one click to play, but a chosen one. (#340)
- That menu also stops offering the generic browser actions that made no sense on Glitch: **Play** used to dial a meaningless default host and drop the player into an empty, serverless void, and **"Connect to a server…"** suggested picking a server — never the player's job on Glitch. The arcade button requests a session properly and the manual picker is gone. (#331)

## [0.8.0] — 2026-07-15

The glitch.fun edition: Blocks Beyond the Stars becomes instantly playable on [glitch.fun](https://glitch.fun) — shared arcade worlds you join with one click, plus full singleplayer that runs entirely in your browser and follows you across devices via cloud saves. (#326)

### 🕹️ Arcade worlds on glitch.fun (#322)
- A small pool of persistent **multiplayer arcade worlds that exist only on glitch.fun**: one click on the store and you are in — no account, no world creation, no password. The platform's `install_id` is validated server-side, you get a stable guest identity, and a sleeping world wakes on demand.
- These worlds never appear on our own portal (not in the public browser, not in any world list) — **the Baumhaus rule for our own platform is unchanged**: your worlds stay password + word-of-mouth only. The arcade is a separate playground under Glitch's platform accounts and rules; a devblog explains the amendment.
- Moderation without accounts: the operator can ban a Glitch install — banned installs get no new sessions and are live-kicked from a running world.

### 🌍 Singleplayer in the browser (#323)
- The **real authoritative game server now runs inside the WebGL page** — the same simulation the fleet and desktop run, pumped over an in-memory loopback instead of sockets. The browser menu has its Singleplayer button back, and `?singleplayer=1` deep-links straight into your world.
- One persistent world per browser: saved automatically every two minutes, when the tab goes to the background, and on exit — into the browser's own storage, as a compact snapshot of the whole world.
- Under the hood this retargets the server simulation to a Unity-consumable library (desktop singleplayer keeps its bundled server), adds a fully managed save backend (no native SQLite in WASM), and switches the in-browser wire to the JSON envelope — MessagePack's runtime formatters don't run under IL2CPP.

### ☁️ Cloud saves for logged-in Glitch players (#324)
- Playing on glitch.fun with a Glitch account? Your singleplayer world syncs to **Glitch Cloud Saves** and follows you to any device. Conflicts use Glitch's explicit resolve flow (the live session wins; nothing is silently overwritten), and guests simply stay local.
- The sync runs through our WorldHost as a relay, so the Glitch API credential never ships inside the public browser build; uploads are size-capped and rate-limited.

### 🚀 Releases now ship to glitch.fun automatically (#325)
- Every tagged release mirrors its WebGL build to glitch.fun through the platform's deployments API — same gating as the itch.io mirror (full test suite first, skipped cleanly on forks). One build serves both our portal's `/play` and the Glitch store.
- Small fix on the way: the browser menu's *My Worlds* button now always points at our worlds portal (on glitch.fun it used to be a dead link) — the door from the arcade to creating your own world with friends.

### ✅ Verification
- The suite grows to **1127 tests**, including 31 for the glitch gateway/registry (guest tokens, capacity, bans, heartbeat + save relay, CORS) and 7 for the browser persistence path (full mine→save→reload round-trip on the real server + client). An automated real-browser smoke test drives the in-browser world end-to-end: boot, join, durable save. (#326)

### ⚠️ Known limitations
- In-game player reports need a portal session and are unavailable for arcade guests and browser singleplayer (operator recourse: install bans, world stop/reset).
- The in-browser world runs with AI texts off (static lines) — the LLM backend is not reachable from a browser.

## [0.7.7] — 2026-07-14

A pure stability release: a full code audit of the game server and the Unity client turned up eight bugs — all fixed here, the risky ones with new regression tests. Highlights: your saves are now safe across future content updates, multi-world hosting got fairer and lighter, and long play sessions stop growing in memory. (#319)

### 💾 Saves are now safe across content updates
- Saved worlds stored every block as a numeric id derived from the sorted content list — adding a new block in a later update could shift those ids and silently decode your existing builds into the *wrong* blocks. Worlds now persist an id→block palette and remap all stored ids (block & structure edits, regrown flora, space structures) when the content set changes — atomically, on SQLite and PostgreSQL alike. (#318)

### 🛰️ Multi-world hosting: fairer, lighter, harder to freeze
- Presence updates, enemy sync and void-rescue checks each ran on a **single shared timer** for the whole server — with several occupied worlds, one world could starve all the others of those updates. Each occupied world now keeps its own cadence. (#315)
- A world now really unloads (and frees its memory) when its last player disconnects — before, the unload could silently do nothing and the world stayed resident. (#313)
- `/ai_mission` called the AI backend synchronously on the tick thread, so a slow LLM response froze the entire server for everyone. Mission generation now runs off-thread and the result is applied on a later tick. (#314)

### 🪐 Planets: flora variety restored
- The set of plants for a planet was resolved once — for the first planet visited after server start — and then reused everywhere, so every world grew that first planet's flora. Each planet now resolves its own subset, deterministic from the seed again. (#317)

### 🧠 Client: mesh memory leaks plugged
- Unity never frees procedurally-built meshes on its own — chunk re-meshing, chunk unload, world reset and ship/asteroid re-meshing each leaked their outgoing render/collision meshes. All of these now destroy the replaced meshes, so long sessions no longer creep up in memory. (#316)

### 🤝 Trading: the right cargo on both sides (security fix)
- Player-to-player trades (and the admin `give_item` command) now validate and swap each partner's items against that player's **own** ship cargo instead of the last ship the server happened to look at — an offer made while aboard someone else's ship no longer resolves against the wrong hold. (#319)
- **Security note** *(disclosed only after the official fleet was patched)*: the wrong-cargo lookup was player-reproducible and could be abused to **duplicate items** in multiplayer trades. The official hosted worlds already run v0.7.7 — if you host your own server, please update / pull the rebuilt Docker image promptly.

### ✅ Verification
- The full suite is now **1116 tests** (998 server + 118 client), including 5 new regression tests: block-palette remap, per-partner trade cargo, per-planet flora determinism, and world unload on disconnect. (#319)

## [0.7.6] — 2026-07-12

A small under-the-hood release: the entire server-side stack moves to .NET 10 LTS (with a security fix included), and a subtle singleplayer start-world bug is gone for good. (#307, #309)

### ⚙️ .NET 10 LTS (server stack)
- The game server, web portal/API, world host, launcher and tooling now run on **.NET 10 LTS** (supported until November 2028) instead of .NET 8, whose support ends this November. (#309)
- **Security:** the upgrade surfaced a known high-severity vulnerability in the SQLite native library we were shipping ([GHSA-2m69-gcr7-jv3q](https://github.com/advisories/GHSA-2m69-gcr7-jv3q)) — patched in this release.
- **No action needed for players** — the bundled singleplayer server and the launchers are self-contained and bring their own runtime. Self-hosters just pull the rebuilt Docker image; only local development now needs the .NET 10 SDK.

### 🪐 Singleplayer: start world can no longer get stuck on an old default
- The bundled singleplayer server used to read a `config/server.json` it once wrote next to its exe — a leftover file from an older version could silently pin outdated defaults, most visibly the start planet staying the old **rocky** world instead of the varied start worlds introduced in v0.7.x. The singleplayer host now always starts from current defaults and ignores any stale config. (#307)
- Official installers were never affected — this hardens portable-zip-overwrite setups and local builds. Dedicated servers are unchanged and keep their editable `config/server.json`.

### 📖 Docs
- The README now spells out the hosted-worlds friend flow up front: create your own world → set a join password → list it publicly so friends can find and join it. (#305)

## [0.7.5] — 2026-07-10

A small onboarding-and-trust release: newcomers now get the hosted-worlds model explained where they actually look, and Windows builds are moving to free, verified code signing. (#301, #302)

### 🌐 "Official Worlds," explained for first-timers
The game has **no open public servers** — everyone creates their own world, sets a join password, and lists it publicly so friends can find it. That rule was enforced everywhere but never spelled out for someone opening the menu for the first time. Now it is. (#301)
- **The signed-out Official Worlds screen** opens with a one-line explainer of how online play works: create your own world → set a join password → list it publicly → friends join with the password.
- **The public worlds list** now shows the note that was written for it but never displayed — these are worlds shared by other players, and you need the creator's password to join.
- **Creating a world** shows a friends hint right in the dialog: set a join password now, then list the world publicly under *Manage* so friends can find and join it.
- **The web portal landing page** gains a *"So funktioniert's / How it works"* card with the three steps and the no-open-servers rule, instead of just a one-line tagline before you log in.
- **The README and user manual** now state the model and the friends-join path up front.

### 🔒 Windows code signing (SignPath)
- Windows installers are moving to **free, verified code signing** through the [SignPath Foundation](https://signpath.org)'s open-source program, so Microsoft Defender SmartScreen stops flagging them as coming from an "unknown publisher." A new **CODE_SIGNING.md** documents exactly what is signed, from where, and by whom; the README security notice and SECURITY.md link to it. (#302)
- **During onboarding:** while the certificate is still being provisioned, some builds may remain unsigned and SmartScreen may still warn — the notice explains the one-time *More info → Run anyway* step until signing is fully live.

### 📓 Devblog
- We keep a **development blog** ([blocksbeyondthestars.com/blog](https://www.blocksbeyondthestars.com/en/blog)) with the story behind the game — it now has its own link in the README header row.

## [0.7.4] — 2026-07-08

A round of new-player and comfort fixes from a hands-on playtest by **Severin**, plus Official Worlds & portal polish. (#289, #290, #298, #299)

### 🎮 Comfort & controls
- **Pause menu on Esc** — pressing **Esc** in-game now opens a small pause menu (**Resume / Settings / Quit to main menu**) instead of jumping straight to a "leave the game?" prompt. You can finally reach **Settings — and the volume — without leaving your world**, and volume changes are audible immediately. (#291)
- **Settings apply live in a running world** — language now switches the live HUD/chat instantly (the world previously kept its own snapshot until re-entry), quality preset / VSync / FPS cap / lens flare / motion blur / volumetric fog / mouse sensitivity / invert-Y push straight to the running world, and the view-distance row honestly says it takes effect at the next world start (the server streams the radius it was started with). (#291)
- **Settings screen readability** — the window (main menu and in-game, it's the same screen) is wider (600 → 900), every label/control lines up on one shared column pair, and the section headers are now real headers: bold, uppercase, with a divider line and breathing room, so the long list finally scans. (#291)
- **Mouse no longer escapes after Alt-Tab** — tabbing out and back used to leave the cursor free to drift or click outside the window; the game now re-locks it on focus return during normal play. (#292)

### 🌊 Survival tweaks
- **Shallow water breaks your fall** — landing in even a single block of water now cushions the drop (like Minecraft), instead of only saving you when you were chest-deep. (#293)
- **Oxygen lasts longer** — suit-oxygen drain has been softened again across all rates (at Normal a full tank now lasts ~285 s on foot). (#294)

### 🧭 New-player guidance
- **The oxygen mechanic is finally visible** — on a breathable world the vitals bar now reads **"Oxygen (breathable)"** so you understand why it never drains here, and a one-time advisor line explains that space, water and toxic worlds will empty your suit tank. (#294)
- **Finding iron** — the starter mission and the mining tutorial now tell you iron sits just a few blocks underground, so "where's the iron?" has an answer. Ores in general — and iron in particular — are also a bit more common now. (#295)
- **The first minutes stay yours** — the guaranteed starter data cube no longer glows right beside your ship; it now sits a short walk off the landing pad (~20 blocks), so new players aren't pulled into a minigame before they've even looked around. (#296)

### 🙌 Credits
- **Severin** is credited as a playtester (README + in-game credits) for the feedback behind all of the above. (#297)

### 🖱️ Official Worlds & portal UX polish
Follow-up polish to the hosted-worlds flow (portal + in-game *Official Worlds* menu). (#289, #290)
- **Loading spinners** everywhere an action runs in the background — waking/playing, creating, stopping, deleting and uploading a save. The web portal now also gives stopping and deleting a progress state (button disabled + "Stopping…/Deleting…" → "stopped/deleted"); before, those looked like nothing happened until the list refreshed.
- **Play → clearer name handling in the game client**: if the chosen player name is reserved or not allowed, an in-place prompt lets you pick another name and retries the join, instead of a dead-end error you could only fix from the main menu.
- **"Play" (portal)** reads a prefilled, remembered player-name field instead of a pop-up prompt; the browser-play button is the clear primary action with the native host/port/token in an expander.
- **Official Worlds window** widened and laid out as a clean grid: the five action buttons share one uniform row, the per-world Play/Manage buttons line up with the columns above them, and the world **status** ("starting…", "running") gets its own wide column so it never hides behind the buttons.
- **One window for both world lists (game client)**: public worlds no longer open a second window. The *Official Worlds* screen now shows your own worlds and the public ones in a single scrollable view, split into clearly labelled **"My worlds"** and **"Public worlds"** sections (own worlds are filtered out of the public list).

## [0.7.3] — 2026-07-07

Find and join worlds other players are running, plus a round of interface fixes. (#287)

### 🌍 Public world browser
Hosted worlds used to be invite-only — there was no way to discover a world someone else made; you needed a link or token from its owner. Now there's an opt-in public list.
- Owners can list a world publicly with a per-world toggle — in the portal **and** in the game's **Official Worlds** menu — but **only once the world has a join password**, so a listed world is never wide open. Worlds stay private by default, and removing the password automatically un-lists the world.
- A new **"Public worlds"** section (portal card + in-game browse dialog) shows everyone's listed worlds; joining still asks for the owner-shared password, so discovery never means free entry.

### 🖥️ Interface fixes
- **Credits screen** — the contributor text now scrolls inside its panel (with a scrollbar) instead of spilling out the bottom and being covered by the Back button.
- **"Create world" (portal)** — the button now shows a "Creating…" → "Created 🚀" state and refreshes the list itself, so it no longer looks like nothing happened until you reload the page.
- **"Play" (portal)** — reads a prefilled, remembered player-name field instead of a pop-up prompt; clearer "waking…/ready" messages, with the browser-play button as the obvious primary action and the native host/port/token tucked into an expander.
- **Official Worlds** — the "View rules" button no longer crowds the panel's edge.

## [0.7.2] — 2026-07-06

Play the whole hosted-worlds flow without ever opening a browser, grow your own food, pen in your creatures, get treasure hints from villagers, and start new games somewhere friendlier — plus a round of UI polish.

### 🖥️ Play without a browser — full client-portal parity
Everything you could previously only do on the web portal now works inside the game's **Official Worlds** menu; for desktop players the website is optional. (#271, closes #268–#270, #272)
- **Sign up in-game** with the community rules shown and accepted right there. A new anonymous `GET /api/terms` single-sources the rules text with the `/rules` page (via a new `CommunityRules` class) so they can never drift, and an outdated-terms login opens a **re-accept flow**.
- **Create a world** (name + optional join password with a repeat check) and a **per-world manage dialog**: set/remove the join password, stop the world, or delete it behind a type-the-name confirmation.
- **Save backup round-trip without a browser** — download to / upload from `portal_saves/<worldId>-world.db` with an "Open folder" button (world must be stopped; the 50 MB cap surfaces server-side).
- **Feedback & ideas** form and **GDPR account deletion** (type-the-name confirm; erases the account, its worlds and saves) are both reachable in-game.
- **WebGL round-trip** — the browser client gains a visible "My Worlds / Account" button linking back to the worlds portal on the same origin (#272). It still never selects servers itself, so no portal features are duplicated in WebGL.
- **UI polish** — modal dialogs are now fully opaque everywhere (forms no longer shine through), the settings list scrolls, overlay notices wrap instead of clipping, the Play/Manage row buttons are wide enough for their labels, signup shows a proper "Password (at least 8 characters)" label, and the rules screen shows a friendly offline message + retry instead of silently dropping "accept" when the terms can't be reached.

### 🌱 Algae tank — grow food from water at a base
- New **algae tank** station block, the game's first food-producing machine (detoxifier station-recipe pattern, base-only). (#265, closes #261)
- Crafted at the workshop (2 metal panel + 3 glass, no blueprint); turns **1 water → 2 algae rations** (+30 hunger). A new hand recipe (2 ice → 1 water) feeds it.
- Dedicated bubbling craft cue, new block tile + ration icon, and full bilingual Codex coverage (survival-guide article + auto chapters).

### 🐾 Energy fence & gate — pen in creatures, companions and enemies
Wild creatures, companions and planet enemies never consult the voxel world for collision, so ordinary walls can't hold them. Two new blocks change that. (#266, closes #263)
- **`energy_fence`** — a solid emissive pylon that blocks players, NPCs *and* all fauna (workshop: 2 metal panel + 2 cable → 4).
- **`energy_gate`** — a non-solid membrane players and NPCs walk through but fauna bounce off; a door with no open/close state (workshop: 2 metal panel + 1 energy cell + 1 circuit board → 1).
- A new fauna fence sweep wires this into creature, companion and enemy movement — so a pen holds your own animals and the fence doubles as base defense. Flying creatures glide over normal-height fences (documented).
- New atlas tiles for both blocks plus an `energy_fence_hum` loop; DE+EN locales, taming wiki article and manual sections.

### 🗺️ NPC treasure hints
Settlement NPCs can now point you toward the crashed wreck and hidden caches. (#267, closes #262)
- On greeting there's a **35% chance to emit a hint** instead of the flavour line: the wreck (while unclaimed) for everyone; the nearest unlooted chest only once your relationship reaches "known".
- The reveal is **world-global and co-op friendly** — the POI is added to the map and broadcast to all joined players, and persisted in world metadata (no codec change).
- The spoken line is deterministic and localized DE+EN: an 8-way compass direction + distance, torus-wrap aware. Claimed wrecks and looted chests drop out automatically and are never re-hinted.

### 🪨 Friendlier start planet
- New games now start on a **hospitable planet** (varied) instead of toxic, plantless rocky; carbon ore was added to varied so the medpack/energy-cell chain still works. Only new worlds are affected — existing saves keep their persisted start type. (#264, closes #260)
- World generation is hardened: an unknown or unmatched start type no longer crashes world load (it falls back to the first breathable planet with flora).
- Fixed a latent bug this surfaced: breathable-surface health regen ran before the same-tick death check, so a 0-HP player was nudged to 0.2 HP and **never respawned**. No regen at 0 HP now.

### 🌐 Portal polish & security
- **Discoverable DE/EN language switcher** — a header "DE | EN" pill (the old switcher was invisible grey footer links), plus `Accept-Language` detection on first visit. Auto-detection sets no cookie; only an explicit choice persists. (#259)
- Resolved both open CodeQL alerts: the `bbs_lang` cookie now sets `Secure` + `HttpOnly`, and the `/admin/announce` handler logs the world id through the safe helper. (#259)

### 📚 Docs
- README now links to the game's website. (#264)

## [0.7.1] — 2026-07-06

This release is all about **playing together safely**: world creators can password-protect their worlds, server restarts announce themselves with an in-game countdown, reporting and feedback are easier to find (especially for kids), the portal got a kid-friendly rework, and the Play button finally launches the game right in your browser.

### 🔒 World join passwords
World creators can lock a hosted world with a password — perfect for "just my friends" worlds. (#255)
- Set, change or remove the password any time in the portal; new worlds can get one at creation (with a confirm field so no typos lock you out).
- Joining asks for the password — in the portal and in the game client (masked input). The world owner never needs one.
- Guess-proof: 10 wrong tries in 15 minutes puts a cooldown on that world, and sleeping worlds aren't even woken for wrong guesses.

### 🔧 Maintenance announcements
Server restarts no longer come out of nowhere. (#255)
- In-game countdown banner when a maintenance restart is scheduled, plus an acknowledgeable dialog and a proper "server is restarting" screen instead of a generic disconnect.
- New commands `//restart <minutes>` and `//cancelrestart` for world admins, a token-gated `/announce` endpoint, and an **Announce card in `/admin`** with a per-world graceful-restart button.
- Worlds finish the countdown, save, and stop cleanly — no more surprise kicks.

### 🧒 Kid-friendly portal & feedback
The web portal now reads like the family project it is. (#258)
- New **"Feedback & ideas" card** on the worlds page — kids and parents can send wishes directly, without filing a "report" against anyone; feedback lands in its own `/admin` queue, separate from player reports.
- Parental notice on the landing page, and "ask your parents first" is now the first community rule.
- Kid UX pass: create-account card comes first, the name field speaks plain words, a "write your password down!" warning replaces jargon, and the join prompt remembers your player name.
- Reporting is discoverable: rules and portal now point at the in-game Report button and `/report` command first.

### 🛡️ Easier reporting in-game
- New **`/report <name>` chat command** on official worlds — it attaches the last 10 chat lines as evidence. (#248)
- Every report now records **which world it happened in** — from the button, the command and the portal form. (#248)
- `/help` now leads with the commands for everyone (`/report`, `/bump`), and official worlds show a one-time chat tip pointing at both report paths (DE+EN). (#258)

### 🌐 Play in the browser, for real
- The portal **Play button now launches the game directly in your browser** — signed in, world picked, one click, playing — by deep-linking the WebGL client with a short-lived join token. (#256)
- Fixed the Play button doing nothing for returning players (a permission wipe ate the grant). (#256)
- The whole portal is now fully bilingual (DE/EN, `?lang=en` or the toggle) and finally shows the game logo and a favicon. (#256)

### 🛠️ Fixes & polish
- **Stopping a server during initial world generation now works** — previously the stop was ignored and the container was force-killed (exit 137); the generation grace period is also longer now. (#247)
- Admin server-health card shows the real host core count, so the load bar means what it says.
- Hardened the admin stop endpoint against log forging (CodeQL): world ids are sanitized before logging.

## [0.7.0] — 2026-07-05

A big visual glow-up with the **organic look overhaul**, plus **gamepad and touch controls**, hosted **Official Worlds** with a web portal, a fleshed-out in-game **Codex**, and a **browser client** that's actually playable end-to-end.

### 🎨 Organic look overhaul
A full presentation pass — all client-side, no save/world migration needed. (#192)
- Softer voxel surfaces (per-vertex + cavity AO, beveled convex edges). (#186)
- GPU-instanced grass tufts and pebbles on open ground. (#187)
- 3D mesh flora — leaning 3-plane plant rosettes; cacti, crystals and mushrooms are real shapes. (#188)
- Finer building shapes: panel, post, beam, low ramp, quarter cube. (#189)
- Fully orientable shapes (all 24 orientations, auto-orient, rebindable rotate key). (#190)
- Sparse raised plating on exposed ship hull faces. (#191)

### 🎮 Gamepad & touch controls (experimental)
The whole input epic (#193) shipped — inert on desktop keyboard+mouse.
- Gamepad/controller support behind a new input-abstraction layer (flight, EVA, menus, building). (#199)
- Pad rebinding in Settings with device-aware button glyphs. (#206)
- On-screen touch controls with localized labels (DE+EN). (#204, #206)
- Text entry on touch in the browser; menus navigable by pad focus-nav. (#206)
- ⚠️ On-device feel still being playtested (#201–#203).

### 🌍 Hosted Official Worlds (beta)
Player-created worlds hosted by us, joinable in one click — no port forwarding, no server setup. (#227)
- "Official Worlds" in the main menu; sleeping worlds wake on demand and idle worlds shut down cleanly.
- Web portal with privacy-minimal sign-up (name + password, no email), world create/manage, and save upload/download.
- Kid-friendly bilingual community rules + a beta notice; **DSGVO account self-deletion**. (#233)
- One-tap in-game **Report** button + portal report form; operators can review and ban, enforced at join.
- Optional AI backend runs containerized in the fleet (internal-only, OpenAI-compatible) and feeds NPC chatter. (#234)
- Basic-Auth `/admin` panel: live fleet overview, report queue, ban/unban, server-health card; public aggregate-only `/api/stats`. (#234, #246)
- Per-world memory/CPU/pids fences + a global cap on awake worlds. (#234)
- Fixed a stale container blocking every re-wake, found in the first real end-to-end test. (#235)
- Developer names protected against impersonation + a blocked-name filter. (#230)
- Worlds untouched for months are archived, not deleted, and restored transparently on join. (#230)
- Rate limits on signups, logins, save uploads and reports + Prometheus metrics. (#230)
- Self-hosting unchanged — everything inert by default. Fleet deploys from the repo via an approval-gated SSH workflow. (#229, #231)

### 🐛 Self-owned bug-report inbox
- New **ReportHost** service: a small Docker container that receives F1 feedback and crash reports (unchanged wire contract), stores them in SQLite with screenshots, and offers a filterable triage UI. (#227)
- One-click JSON bulk export honoring the current filters. (#234)

### 📖 Codex
- Every block, item and all 19 worlds now have bilingual (EN/DE) descriptions, plus 14 new guide articles. (#184)
- Codex is fully navigable again: working chapter links, list descriptions, correct scan names. (#178)

### 🌐 Browser client
The experimental WebGL path is now genuinely playable.
- Fixed falling through terrain on landing — chunks and colliders now build synchronously on WebGL. (#205, #207)
- One-click `/play` flow polished (required name, deep-linking, dark loading template, reliable touch). (#217–#222)
- WebGL builds no longer drag in the desktop updater (Velopack); dedicated WebGL attach workflow. (#151)

### 🛠️ Fixes & polish
- You can walk out of your ship again (nozzles moved, doorway cleared, hatch raised to 3 blocks). (#179, #211, #212, #214, #215)
- Deep water reads see-through — vertical depth, softer reflections and glint. (#213, #216)
- Helmet lamp switches off when you leave a planet. (#180, #182)
- Opaque world-options dialog with non-overlapping footer buttons. (#181, #182, #209, #210)
- All 27 Unity compiler/build warnings resolved — the client builds warning-clean.
- Game-input hardening on every server: packet-size caps, per-connection rate limiting, validated face data, voice frame-rate cap, control characters stripped from chat/labels. (#233)
- CI: two-tier test gate — fast PR checks, full suite on main + before release. (#208)

## [0.6.2] — 2026-06-29

Sharpens core gameplay, adds oxygen-tank tiers, seals a station/space exploit, and lays the groundwork for playing in the browser.

### 🎮 Gameplay
- Shaped blocks now have proper icons in hotbar, crafting and inventory. (#125)
- Ladders are climbable (forward/Jump up, back/Ctrl down). (#126)
- Auto-step onto slabs & stairs without jumping. (#127)
- Tool-gated mining — stone needs a drill (the starter kit grants one); soft blocks stay bare-handed. (#128)

### 🫧 Survival
- Oxygen Tank tiers I/II/III — worn components giving +50/+100/+200 max oxygen; only your best tank counts, Tank III gated behind titanium. (#133)
- Easier to climb out of water. (#133)

### 🌐 Browser client (experimental)
- Hosted WebGL client + optional PostgreSQL backend, servable from the dedicated-server Docker image. Contributed by **[@ProdigyView](https://github.com/ProdigyView) (Devin Dixon)**. (#116, #123)
- Slimmed browser start menu to name + Play. (#122)
- ⚠️ Not yet verified end-to-end — ships as experimental.

### 🛠️ Fixes & polish
- Sealed a station-to-space gap via a bounded flood-fill enclosure check. (#134, #135)
- Dev builds isolated under a separate pack ID. (#115)
- German localization fixes — thanks to **[@Maqbool61](https://github.com/Maqbool61) (Maqbool Ahmed)**. (#112)

## [0.6.1] — 2026-06-28

A focused follow-up to v0.6.0: an experimental macOS build, automatic crash reports, and one-click client downloads from your own server.

- 🍎 **Experimental macOS build** (`StandaloneOSX`, portable zip) — unsigned/un-notarized, not yet tested on real hardware; testers wanted ([#87](https://github.com/marceld23/BlocksBeyondTheStars/issues/87)). (#84, #105)
- 🐧 Native Linux client (new in v0.6.0) gains a one-click download from the server portal. (#83)
- 🛡️ **Automatic crash reporting** (server + client, opt-in, with a PII scrubber); the server tick is hardened so one bad event can't crash the world. (#103)
- ⬇️ The dedicated-server portal now hands out Windows, Linux (AppImage) and macOS clients directly. (#107)
- 👨‍👩‍👦 README, Code of Conduct, in-game Credits and Codex now state the kid-friendly intent. (#109)
- ⚙️ Faster, cleaner release CI (version resolved once and shared; Docker build decoupled; overlapping runs serialized). (#106)

## [0.6.0] — 2026-06-27

Our biggest update yet: claim your own factory, explore alien ruins — and play natively on **Linux**.

- 🎉 **First community contribution** — native Linux support by **[@corarona](https://github.com/corarona) (Cora de la Mouche)**. (#69)
- 🏭 **Factories** — rare industrial halls with animated machine bays and a production terminal that turns cheap materials into bulk output.
- 🏚️ **Ruins** — collapsed settlements you can mine, plus standalone treasure chests with richer loot.
- 🔑 **SPS access codes** — a rare item that lets you claim a factory as your own editable base, shared with allies.
- 🐧 **Native Linux client** — real `StandaloneLinux64` build as AppImage + Portable.zip; the Windows-only embedded browser (CEF) was removed so the Codex Wiki and Arcade run without it.
- 🛠️ Deeper crafting: new **Transmuter** station, the **Refinery** becomes full metallurgy, and the titanium/carbide deadlock is fixed.
- 🌍 Bigger in-game editors, longer view distance, smoother movement, downhill rivers/lava with waterfalls, brighter worlds, per-world named tree species.
- 📚 New factory/ruins docs (manual + Codex, EN/DE) and a canonical source-code URL (AGPL).

## [0.5.0] — 2026-06-25

A graphics-quality pass and a licensing/foundation cleanup.

- 🎨 Pro-look graphics quick-wins: in-game post + SMAA + SSAO + emissive glow. (#50)
- 🎨 Per-biome cinematic mood LUTs (#51), PBR-ish GGX specular + roughness-aware reflections on voxels (#52), and a global Brightness control. (#53)
- 💧 Soft water reflections + visible sky bodies (#55); clear water you can see into again. (#56)
- 📜 Relicensed **MIT → AGPL-3.0-or-later** + a Contributor License Agreement. (#59)
- 🧩 Native in-game Arcade + Wiki — removed UnityWebBrowser/CEF, unblocking Linux/macOS. (#58)
- ⚡ Runtime-quality pass: client perf, netcode area-of-interest & interpolation, input remapping. (#60)
- 🚀 Ship cargo hold is now actively usable — manual transfer, capacity, auto-stow. (#62)

## [0.4.2] — 2026-06-23

- 🍽️ **You no longer starve in the first few minutes** — starter food (5 berries + 2 rations), an "eat" onboarding objective, an earlier hunger warning, and clearer food descriptions. (#46)
- 🔫 **A fighting chance against early hostiles** — a weak ranged starter **scrap pistol**, fixed ranged weapons only firing at point-blank, and a 3D line-of-sight gate so enemies can't hit what they can't see. (#45)
- 🐧 **Linux/Proton: no more hard 30 fps lock** — VSync is now its own setting with a separate frame-rate cap. (#47)
- 📝 README intro reworked around the family-and-community project story. (#44)

## [0.4.1] — 2026-06-22

- 🚀 No more creatures trapped in your ship — the ship evicts wild creatures on landing (companions may still follow you aboard); same guard for planet enemies. (#43)
- 🛡️ You're truly safe once aboard — visible attacks (drone fire, robot claws, creature bites) now stop the moment you board. (#41)
- 🧭 Cleaner HUD in space — the planet compass and day/night–temperature–gravity panel hide while piloting (compass stays on during EVA). (#39)
- ⌨️ Feedback is now simply **F1** — the never-clickable bottom-right button is gone. (#42)
- 🎥 Automated in-game clip recorder (video + frame-synced audio) for marketing clips. (#40)
- 🐳 Docker Desktop local-test walkthrough in SELF_HOSTING. (#38)

## [0.4.0] — 2026-06-21

- 👥 **Raised the default player cap from 4 to 12** + a 12-player smoke test. (#19, #21)
- 📻 **Tiered radio reach + live voice chat.** (#30)
- 🐳 **Optional Docker image for the dedicated server.** (#26)
- 🧰 UI fix: split the in-game menu top bar into two rows so Close no longer overlaps tabs. (#35)
- ⚙️ CI hardening: PR build/test gate (warnings-as-errors, docs-only skip), format/lint/CodeQL checks, Actions pinned to SHAs, CodeQL compiles C# in manual build mode, release notes prepend the Docker pull command. (#16–#37)

## [0.3.2] — 2026-06-21

- 🚀 Explosion stays with no landing animation after ship destruction (#10); rear hatch shows a blue energy door in flight, not an open hole. (#11)
- 🛬 Landing flies the descent to the chosen planet, not the launch body. (#12)
- 👾 Floating scan-drones fire a ranged laser. (#13)
- 📸 Per-planet surface screenshots for variety (#8) with terrain-aware capture placement. (#14)
- 📝 README gains a Project Status section, table of contents and itch.io/releases links. (#6, #15)

## [0.3.1] — 2026-06-20

- 🧹 Release CI strips the Burst `_DoNotShip` folder and mirrors installers to itch.io. (#4)

## [0.3.0] — 2026-06-20

- 🔀 Require a pull-request workflow (repo public, `main` protected). (#1)
- 🔒 Patched langchain/langsmith/starlette security alerts in the AI backend. (#2)
- 🧹 Cleared analyzer warnings (nullable, async, dispose). (#3)

## [0.2.0] — 2026-06-20

- Early release. See the [full diff](https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.1.0...v0.2.0).

## [0.1.0] — 2026-06-20

- Initial public release.

[Unreleased]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.12.5...HEAD
[2026.12.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.12.4...v2026.12.5
[2026.12.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.12.3...v2026.12.4
[2026.12.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.12.2...v2026.12.3
[2026.12.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.12.1...v2026.12.2
[2026.12.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.37...v2026.12.1
[2026.11.37]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.36...v2026.11.37
[2026.11.36]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.35...v2026.11.36
[2026.11.35]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.34...v2026.11.35
[2026.11.34]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.33...v2026.11.34
[2026.11.33]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.32...v2026.11.33
[2026.11.32]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.31...v2026.11.32
[2026.11.31]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.30...v2026.11.31
[2026.11.30]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.29...v2026.11.30
[2026.11.29]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.28...v2026.11.29
[2026.11.28]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.27...v2026.11.28
[2026.11.27]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.26...v2026.11.27
[2026.11.26]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.25...v2026.11.26
[2026.11.25]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.24...v2026.11.25
[2026.11.24]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.23...v2026.11.24
[2026.11.23]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.22...v2026.11.23
[2026.11.22]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.21...v2026.11.22
[2026.11.21]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.20...v2026.11.21
[2026.11.20]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.19...v2026.11.20
[2026.11.19]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.18...v2026.11.19
[2026.11.18]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.17...v2026.11.18
[2026.11.17]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.16...v2026.11.17
[2026.11.16]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.15...v2026.11.16
[2026.11.15]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.14...v2026.11.15
[2026.11.14]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.13...v2026.11.14
[2026.11.13]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.12...v2026.11.13
[2026.11.12]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.11...v2026.11.12
[2026.11.11]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.10...v2026.11.11
[2026.11.10]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.9...v2026.11.10
[2026.11.9]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.8...v2026.11.9
[2026.11.8]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.7...v2026.11.8
[2026.11.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.6...v2026.11.7
[2026.11.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.5...v2026.11.6
[2026.11.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.4...v2026.11.5
[2026.11.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.3...v2026.11.4
[2026.11.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.11.2...v2026.11.3
[2026.11.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.33...v2026.11.2
[2026.10.33]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.32...v2026.10.33
[2026.10.32]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.31...v2026.10.32
[2026.10.31]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.30...v2026.10.31
[2026.10.30]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.29...v2026.10.30
[2026.10.29]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.28...v2026.10.29
[2026.10.28]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.27...v2026.10.28
[2026.10.27]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.26...v2026.10.27
[2026.10.26]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.25...v2026.10.26
[2026.10.25]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.24...v2026.10.25
[2026.10.24]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.23...v2026.10.24
[2026.10.23]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.22...v2026.10.23
[2026.10.22]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.21...v2026.10.22
[2026.10.21]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.20...v2026.10.21
[2026.10.20]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.19...v2026.10.20
[2026.10.19]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.18...v2026.10.19
[2026.10.18]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.17...v2026.10.18
[2026.10.17]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.16...v2026.10.17
[2026.10.16]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.15...v2026.10.16
[2026.10.15]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.14...v2026.10.15
[2026.10.14]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.13...v2026.10.14
[2026.10.13]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.12...v2026.10.13
[2026.10.12]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.11...v2026.10.12
[2026.10.11]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.10...v2026.10.11
[2026.10.10]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.9...v2026.10.10
[2026.10.9]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.8...v2026.10.9
[2026.10.8]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.7...v2026.10.8
[2026.10.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.6...v2026.10.7
[2026.10.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.5...v2026.10.6
[2026.10.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.4...v2026.10.5
[2026.10.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.3...v2026.10.4
[2026.10.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.2...v2026.10.3
[2026.10.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.10.1...v2026.10.2
[2026.10.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.20...v2026.10.1
[2026.9.20]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.19...v2026.9.20
[2026.9.19]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.18...v2026.9.19
[2026.9.18]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.17...v2026.9.18
[2026.9.17]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.16...v2026.9.17
[2026.9.16]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.15...v2026.9.16
[2026.9.15]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.14...v2026.9.15
[2026.9.14]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.13...v2026.9.14
[2026.9.13]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.12...v2026.9.13
[2026.9.12]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.11...v2026.9.12
[2026.9.11]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.10...v2026.9.11
[2026.9.10]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.9...v2026.9.10
[2026.9.9]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.8...v2026.9.9
[2026.9.8]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.7...v2026.9.8
[2026.9.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.6...v2026.9.7
[2026.9.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.5...v2026.9.6
[2026.9.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.4...v2026.9.5
[2026.9.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.3...v2026.9.4
[2026.9.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.2...v2026.9.3
[2026.9.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.9.1...v2026.9.2
[2026.9.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.26...v2026.9.1
[2026.8.26]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.25...v2026.8.26
[2026.8.25]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.24...v2026.8.25
[2026.8.24]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.23...v2026.8.24
[2026.8.23]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.22...v2026.8.23
[2026.8.22]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.21...v2026.8.22
[2026.8.21]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.20...v2026.8.21
[2026.8.20]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.19...v2026.8.20
[2026.8.19]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.18...v2026.8.19
[2026.8.18]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.17...v2026.8.18
[2026.8.17]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.16...v2026.8.17
[2026.8.16]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.15...v2026.8.16
[2026.8.15]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.14...v2026.8.15
[2026.8.14]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.13...v2026.8.14
[2026.8.13]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.12...v2026.8.13
[2026.8.12]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.11...v2026.8.12
[2026.8.11]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.10...v2026.8.11
[2026.8.10]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.9...v2026.8.10
[2026.8.9]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.8...v2026.8.9
[2026.8.8]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.7...v2026.8.8
[2026.8.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.6...v2026.8.7
[2026.8.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.5...v2026.8.6
[2026.8.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.4...v2026.8.5
[2026.8.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.3...v2026.8.4
[2026.8.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.2...v2026.8.3
[2026.8.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.8.1...v2026.8.2
[2026.8.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.24...v2026.8.1
[2026.7.24]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.23...v2026.7.24
[2026.7.23]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.22...v2026.7.23
[2026.7.22]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.21...v2026.7.22
[2026.7.21]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.20...v2026.7.21
[2026.7.20]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v2026.7.19...v2026.7.20
[2026.7.19]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.9.1...v2026.7.19
[0.9.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.9.0...v0.9.1
[0.9.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.7...v0.9.0
[0.8.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.6...v0.8.7
[0.8.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.5...v0.8.6
[0.8.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.4...v0.8.5
[0.8.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.3...v0.8.4
[0.8.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.2...v0.8.3
[0.8.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.1...v0.8.2
[0.8.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.7...v0.8.0
[0.7.7]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.6...v0.7.7
[0.7.6]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.5...v0.7.6
[0.7.5]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.4...v0.7.5
[0.7.4]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.3...v0.7.4
[0.7.3]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.2...v0.7.3
[0.7.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.1...v0.7.2
[0.7.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.7.0...v0.7.1
[0.7.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.6.2...v0.7.0
[0.6.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.6.1...v0.6.2
[0.6.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.4.2...v0.5.0
[0.4.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.3.2...v0.4.0
[0.3.2]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.3.1...v0.3.2
[0.3.1]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/marceld23/BlocksBeyondTheStars/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/marceld23/BlocksBeyondTheStars/releases/tag/v0.1.0
