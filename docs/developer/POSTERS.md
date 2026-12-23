# Photo posters

How camera photos become posters on a wall (epic #4138, #4140–#4145). The idea comes from the school club: Ben asked
for camera photos that can be hung up. Wooden signs with a player's text (#4249) are the board's second kind — see
§ "Wooden signs"; screens, item frames and pinboards followed, and a picture can hang in a photo frame. Player-facing
operation is in [USER_MANUAL.md](../user/USER_MANUAL.md) § "Posters" and the sections after it.

## What a poster is

A poster is an **entity of its own, not a block**. It lies flat on the side faces of existing blocks and occupies no
cell. That was a requirement ("really flat, applied onto a block face"), and it is also what makes the feature small:
the chunk mesher, the block descriptor and the block palette are untouched, and a poster works the same in a world
and aboard a ship, where neither paint designs nor item forms exist.

| Term | Meaning |
|---|---|
| **backing cell** | a block the poster lies on |
| **front cell** | the cell in front of a backing cell, where the viewer's side of the paper is |
| **anchor** | the backing cell at the bottom-left as seen from the front |
| **face** | the side of the backing blocks, numbered like `ShapeCode.FaceFromDirection`: 2 = +X, 3 = −X, 4 = +Z, 5 = −Z |
| **frame / scope** | where the cells are: a world, or one ship's local grid |

`PosterGeometry` (Shared) is the one place that turns anchor + face + size into cells. The server's validation, the
client's fit search and the client's quad all use it, so they cannot disagree about which wall a poster hangs on.
Posters hang on walls only (the four side faces).

## The picture

`PosterFormat` (Shared):

- **64 pixels per block face**, the size of a block texture tile; sizes 1×1, 2×1, 1×2, 2×2, 3×2, 2×3.
- A **palette of its own**, exactly 32 colours as 192 hex characters.
- **Pixels** as one symbol per pixel in the alphabet every player-drawn bitmap uses (`PaintPayload`, `0-9a-v`),
  row 0 at the top, exactly `w·64 × h·64` symbols. Symbol 0 is an ordinary colour.

Text and an exact length, for the reasons the world textures give: the dedicated server has no image library, every
registry payload in a save is text, and the browser's JSON path would base64 a byte array anyway. The server
validates a picture with a length and a charset check and never needs to understand it. A 3×2 poster is about 25 KB.

The **client** makes the picture (`Client.Core/Posters`): `PosterEncoder` crops the photo to the size's aspect,
downsamples by area average, cuts a 32-colour palette by median cut and maps every pixel to its nearest colour — no
dithering, which is what gives the pixel look. `PosterDecoder` is its inverse for the preview and the wall texture.

**The server cannot tell a game photo from any other picture.** A modified client can send anything. Everything
below — the rule, the caps, the owner on every poster, report and wipe — exists because of that.

## Server (`GameServerPosters*.cs`)

- **Board.** Each resident world carries a `PosterBoard`: posters by id and an index from cell to poster ids that
  covers backing and front cells, so a block write costs one dictionary lookup on a world with posters and nothing
  on one without. Ships standing on the world have a board each (`ShipPosterFrame`).
- **Hanging** (`PlacePosterIntent`) checks, before anything is consumed: the rule; the payload (a malformed one is
  dropped without a word); a 2 s pace; reach; every backing cell a solid full cube and no door; every front cell
  open; no other poster on those faces; base and factory protection like the paintbrush (a village's walls do take
  posters); the cap (64 per world, 16 per ship). Then one `poster` item is taken — nothing when the mode does not
  charge materials.
- **Taking down** (`RemovePosterIntent`): the owner, an admin, or anyone base protection does not stop. The blank
  poster goes back into the inventory.
- **Support loss** is hooked at the world's block-set events, so no caller knows about posters. A backing cell that
  stops being a solid full cube takes its posters off, whoever wrote it. A front cell only counts when a **player**
  built there: snow that settles in front of a poster covers it, and the picture is back when the snow melts.
- **Persistence:** table `poster`, key (scope, id), in SQLite, PostgreSQL (incl. the backup table list) and the
  in-memory browser save.
- **Lists:** `PosterList` in pages of at most 200 000 pixel characters, one page per tick — a message must stay far
  below the 1 MiB cap of the JSON path. A client with pages still waiting gets the whole list of that frame again
  instead of a single `PosterAdded` / `PosterRemoved`, so a first page's `Reset` cannot wipe a change.

### Aboard the own ship

A ship is not part of the world grid: it is one cell map parked at an origin, the same object on a planet and in the
walkable interior in space. Ship posters are modelled on the Crystal Net's ship frame: stored under the ship's store
id in **ship-local** cells, sent with the ship's structure id as `Frame`, loaded when the ship is placed and dropped
when it leaves. Only the owner hangs posters there. A wall cell removed on foot hands its posters back; posters whose
wall went any other way (combat, a redesign) are pruned when the ship is next placed — except that an item frame's
frame and item go back to its owner (see "Item frames" below). A self-built ship that grows
toward a negative axis shifts every local cell, and the poster rows move with it.

Not covered: the outer hull in the flight view and station hulls from outside.

## The rule and moderation (#4144)

`GameRules.Posters` (`PosterPolicy`): **Auto** (default) / **Off** / **Admins** / **Everyone**. Auto is Everyone,
except on an official hosted world (the server has a join-token secret), where it is Off: strangers meet there and
nobody can vouch for a picture. Off stops hanging; existing posters stay and can be taken down. Server switch
`posters`; edited in the world rules panel; on the wire as text (`ServerRules.Posters`, plus `PostersAllowed`
resolved for the player), empty from a server that predates posters.

`/reportposter` reports the nearest poster within six blocks (log, operator notification, the world's admin panel as
kind `poster`, the maintainers' inbox on hosted worlds). `/posterwipe Player|#id|all` removes posters of the current
world and of the ships standing in it; no item comes back.

## Client

- `ClientPosters` (Client.Core) mirrors the frames; `PosterPlacement.Fit` finds an anchor around the aimed face.
- `PosterPicker` — Place with the `poster` item on a wall: the newest photos of this world (`PhotoStore`), the six
  sizes, a preview of the encoded result. It does not hold the singleplayer world.
- `PosterView` — one quad per poster, 12 mm in front of the wall, a point-filtered texture of its own on the lit prop
  material the place signs use (`BlocksBeyondTheStars/LitColor`). No new shader, no tier switch: the same on High,
  Potato and in the browser. World posters hold a texture only within 96 blocks; ship posters are children of the
  ship's root. Like every prop on that material, a poster gets the scene's model light, not the per-voxel lamp light
  of the chunk mesh.
- Aiming at a poster offers **Take down** (`InteractKind.TakeDownPoster`, the last entry of the aimed tier, so
  whatever the wall itself offers comes first).

## Wooden signs (#4249)

A sign is the poster board's second kind: `Kind` on `StoredPoster` / `NetPoster` is `PosterKinds.Sign` (1). A picture
is 0, which is also what every row written before signs reads. A sign shares the board's cell index, support loss,
paged lists, the `poster` table and the ship frames, so everything above holds unless this section says otherwise. The
table gained the columns `kind`, `text` and `dir`; an older save gets them by `ALTER TABLE`. `SignFormat` (Shared) is the
one place that knows a sign's shape.

- **Shape.** Always 1 × 1 and without pixels. On a wall face (2..5) a sign hangs like a poster. On the top face (0) it
  stands on a post in the cell above, and `dir` is the way its text looks, as a wall face number. The client derives
  `dir` from the player's offset along the longer axis (`SignFormat.DirToward`).
- **Its one cell.** The cell a sign takes (`SignFormat.Front`) is its only front cell. A player building there, or the
  carrying block going away, takes the sign down and drops a `sign` item.
- **Text — cleaning and wrapping.** At most 60 characters, typed as one line: every input path is single-line (the
  keyboard, the pad's on-screen keyboard, the browser's touch prompt). Both sides run `SignFormat.Normalize`:
  - control characters and runs of white space become one space;
  - the text is cut at 60 characters without splitting a surrogate pair.

  `SignFormat.Wrap` breaks the text into at most four lines for the board. Only the client wraps.
- **Text — screening.** The server screens the text like chat (`ChatContentScreen` at the world's chat mode):
  - a blocked text is refused (`@srv.sign.text_refused`);
  - a masked text is stored masked — on a Safe-chat world it is refused instead;
  - an open-chat world does not screen.
- **Putting a sign up** (`PlacePosterIntent` with `Kind`, `Text`, `Dir`) checks, in order:
  1. the rule and the payload;
  2. the 2 s pace, shared with pictures;
  3. reach;
  4. a solid full cube under the sign that is not a door;
  5. an open cell in front, not taken by another picture or sign;
  6. protection;
  7. the sign cap: 200 per world and 32 per ship, apart from the picture caps.

  Then one `sign` item is taken.
- **Changing the text** (`EditSignIntent`, codec tag 376) is allowed for the owner, a world admin or the fleet admin.
  It uses the same pace and screen; an unchanged text does nothing. The new text goes out as a `PosterAdded` for the
  same id, and the client replaces the sign.
- **The rule.** `GameRules.Signs` (`SignPolicy`, server switch `signs`): **Auto** (default) / **Off** / **Admins** /
  **Everyone**.
  - Unlike posters, Auto means Everyone on an official hosted world too: a sign is a few words through the chat filter,
    not a picture nobody can check.
  - Off stops new signs and changes to the text; existing signs stay and can still be taken down.
  - On the wire the rule is `ServerRules.Signs` plus `SignsAllowed`. Both are empty from a server that predates signs,
    and the client then refuses with a line instead of sending an intent.
- **Moderation.**
  - `/reportsign` reports the nearest sign within six blocks, with its text in the report. In the admin panel it shows
    as kind `sign`.
  - `/signwipe Player|#id|all` removes signs; `/posterwipe` removes only pictures.
- **No protocol bump.**
  - An old client receives sign `NetPoster`s with an empty palette, fails to decode them as pictures and draws nothing.
  - An old server never sends `Signs` in its rules.
- **Client.**
  - `PosterView.Signs` builds the sign from primitive boxes: a board, plus a post when it stands. The board has a plank
    texture drawn in code; the text is a `TextMesh` on the world-text material. No collider, no new shader — the same on
    every graphics tier and in the browser.
  - `SignDialog` opens with Place while holding a sign, or with E at a sign. It shows a board preview with the board's
    own line breaks. For the owner or an admin it also offers a text field (`UiKit.AddInput`, so the pad's on-screen
    keyboard and the browser's touch prompt work) and *Take down*.
  - `SignAim` marches the aim ray cell by cell, because a standing sign is in open air, which the block aim walks
    through. Its result is `InteractKind.AimedSign`, just before a picture in the aimed tier. A whole cell is the
    target, so a thumb on a tablet and a pad's stick find it easily.

## Holo signs (#4258)

A holo sign is a wooden sign in another look: the same kind (`PosterKinds.Sign`), shape, text, pace, screen, rule,
report and wipe. What differs is one number and the item.

- **The style.** `Style` on `StoredPoster`, `NetPoster`, `PlacePosterIntent` and `EditSignIntent` (column `style` of
  `poster`, added by `ALTER TABLE` like `dir`). `SignStyles` (Shared) holds the table: 0 = wood, 1..5 = a holo colour
  (cyan, green, amber, magenta, white), `HoloRgb` gives the colour for the renderer, the dialog and the tests. A row or
  message without the field reads 0, so every older sign stays wooden; an unknown number is normalised to wood on
  placement and on load. No protocol or save-version bump: the fields are additive.
- **The item.** A holo sign takes one `holo_sign` (crafted at the workshop) and gives one back on take-down, on support loss
  and when an edit on foot aboard the own ship takes it down. `GameServer.ItemOf(kind, style)` in `GameServerPosters.cs` is the one place that maps kind and
  style to `poster` / `sign` / `holo_sign`; every take, give-back and spill goes through it. A placement whose item is
  missing is refused (`@srv.sign.no_item` or `@srv.sign.no_holo_item`) and takes nothing. Creative mode and instant
  build need no item.
- **Caps.** Wooden and holo signs count together against the sign caps (200 per world, 32 per ship).
- **The colour edit.** Whoever may change the text may change a holo sign's colour, with the text or alone.
  `GameServer.EditedSignStyle` keeps the material: a wooden sign never starts to glow and a holo sign never turns wooden
  (the 0 that an older client sends included), so the item it gives back never changes.
- **Client.**
  - `PosterView.HoloSigns` builds a near-black unlit plate where the planks were; around it, a slightly larger box with
    the `FxHolo` material (its face edges are the glowing frame). The text is in the glow colour on the unlit
    world-text material. Standing, it floats over a small projector (a low dark box with a thin glowing strip) instead
    of the post. Materials are cached per colour; without the effect shader the frame is four bars of an unlit colour.
  - It is **render-only**: the glow is the shader's own brightness, with `_Behind` 0 so nothing shines through walls.
    It adds no light source and nothing in the voxel light, and no other world system knows it glows.
  - Holding `holo_sign`, Place opens `SignDialog` for a new holo sign (starting cyan). For a holo sign the dialog shows
    the preview as a dark plate in the glow colour and, to whoever may write on it, a column of the five colours.

## Screens (#4337)

A screen is the poster board's third kind, `PosterKinds.Screen = 2`. Its fields:

- `Style` is the look (`ScreenStyles`: 1 flat, 2 holo).
- `Text` is a channel key from `ScreenChannels` (`system_map`, `weather`, `clock`, `fireplace`, `aquarium`), or empty
  for a photo.
- A photo carries `Palette`/`Pixels` exactly like a poster.

No new messages: placement reuses `PlacePosterIntent`, and switching the channel reuses `EditSignIntent`. No protocol
or save-version bump: the fields are the ones signs added.

- **Shape.** `BoardFurnishing.IsScreenShape` (Shared) accepts two shapes:
  - Either look on a wall face, in one of the six poster sizes.
  - A holo screen 1 × 1 on the top face, with a wall face as its `Dir`.

  A standing screen takes one cell like a sign. `PosterKinds.TakesOneCell` is the one place that says which kinds
  take one cell.
- **Server (`GameServerScreens.cs`).**
  - `HandlePlaceFurnishing` checks things in this order: shape, channel or photo rule, pace, board target (the world or
    the own parked ship), cells, cap. It takes the item last. `ItemOf` maps the screen to `flat_screen` or
    `holo_screen`.
  - A placement on the exact spot of an existing screen of that look retunes it, and no item moves. The photo tab of
    the dialog uses this.
  - `EditSignIntent` on a screen switches the channel (owner or admin only, `MayChangeFurnishing`). An empty or
    unknown channel is refused.
- **Who may.**
  - A channel screen carries no player content, so it goes up with posters off.
  - A photo follows the poster rule (`@srv.screen.photo_off`, `@srv.screen.photo_admins_only`).
  - Taking a screen down works like a poster: the owner, the admins, or anybody where they could build.
- **Caps.** `PosterKinds.CarriesPlayerPicture` decides what counts as a picture: a poster or a photo screen. Pictures
  count against the poster caps (64 per world, 16 per ship) and are what `/reportposter` and `/posterwipe` mean.
  Channel screens and item frames count together against `MaxFurnishingsPerWorld` (64) and `MaxFurnishingsPerShip`
  (16). Retuning from one family to the other re-checks the other family's cap.
- **Client.**
  - **Drawing.** `ScreenChannelArt` (Client.Core, no Unity) draws a channel into an RGBA buffer from a frame counter
    and a `ScreenChannelInput`: the clock, the weather and the system map. It is pure and deterministic, so it is
    tested headless.
  - **No signal.** A channel without its data (no time of day, no weather, no system), or an unknown key, draws the
    "no signal" card.
  - **One texture per channel and size.** `PosterView.Screens` shares one texture per (channel, size) between all
    screens. It redraws only while a screen within 24 blocks shows that channel. A photo screen owns its texture. Faces
    use the unlit `Sprites/Default` shader, so they glow but light nothing.
  - **Frame rate by tier.**

    | Setting | Frames per second |
    |---|---|
    | High, Medium | 4 |
    | Low | 2 |
    | Potato, WebGL | 1 |
    | Fewer effects (any tier) | 0 (a still picture) |

    The clock redraws only when its data changes (every 5 s).
  - **The dialog.** `PosterPicker`'s screen mode (`PosterPicker.Screens`) is the screen dialog: a channel tab with a
    live preview and a photo tab with the camera roll. A stranger sees it read-only, with *Take down*.
  - **The aim.** `InteractKind.AimedScreen` is appended after `VehicleWorkshop`. The resolver order is: sign, screen,
    item frame, poster.

## Item frames (#4338)

An item frame is the fourth kind, `PosterKinds.ItemFrame = 3`. It is always 1 × 1 and takes one cell like a sign. Its
fields:

- `Style` is the form (`ItemFrameStyles`: 1 wall, 2 pedestal on the top face, with `Dir`).
- `Text` is the **full item key** of the shown item (tags included, e.g. a painted block), or empty.

- **The item is real (`GameServerItemFrames.cs`).**
  - Placing takes the frame (`item_frame`) and exactly one piece of the shown item. A swap through `EditSignIntent`
    gives the old item back.
  - Taking the frame down, or mining its wall aboard on foot, returns the frame and the item to whoever did it
    (`GiveItemFrameBack`). Whatever does not fit the inventory spills at the feet, so a frame never refuses to come
    down.
- **A frame never loses its item.** Children put their best gem in a frame, and the game has no punishing mechanics.
  So whenever the server removes a frame for a reason its owner did not choose, the frame and the item go back to the
  **owner**, not to the spot (`ReturnItemFrameToOwner`). A drop at the spot would go to whoever mined the block.
  - The reasons: the block under it is gone on the world board (mined by anybody, burnt, flooded, blown up, stamped
    over), or the ship board is pruned at parking because the wall went another way (a rebuilt hull, combat).
  - **Owner online:** into the inventory. The overflow spills at the owner's feet, or is kept as below while the owner
    is in space or on another world.
  - **Owner away:** the items go into a waiting book (`FurnishingReturnSystem`, the named save blob
    `furnishing_returns`, kept across restarts). The next login pays them out, at the same moment as the poster refunds
    (`PayPendingFurnishingReturns`). An unreadable blob is set aside as `furnishing_returns_unreadable`, never
    overwritten.
  - A frame row without an owner (it cannot be placed that way) spills at its spot as a last resort.
  - `/posterwipe` never touches frames or channel screens (`PosterKinds.CarriesPlayerPicture`).
  - An item the player lacks is refused (`@srv.item_frame.missing_item`). So is an item that carries a record (a
    filled bag, a packed crate: `@srv.item_frame.not_showable`), since its contents live elsewhere.
- **Who may.** Only the owner, a world admin or the fleet admin changes a frame or takes it down
  (`@srv.furnish.not_yours`). A frame holds somebody's item, so the "anybody where they could build" poster rule does
  not apply. A frame goes up with posters off and counts toward the furnishings cap.
- **Screens keep poster parity.** A screen whose support is gone on the active world drops its `flat_screen` /
  `holo_screen` at the spot, like a poster drops its paper. A screen pruned from a ship board, and a photo screen
  removed by `/posterwipe`, give nothing back, as posters do.
- **Client.**
  - `PosterView.ItemFrames` builds a wall frame (a wooden box with a felt back) or a pedestal. The item's icon is drawn
    on an unlit transparent quad, with materials cached per item key.
  - **Icon retry.** A frame built before its icon could be resolved (the atlas or a generated picture not ready yet)
    stands empty and is noted in `IconRetryQueue` (Client.Core, tested headless). The queue says when to try again:
    after 0.5 s, then at doubling intervals up to 8 s, and never with nothing waiting. On such a moment the view
    resolves each waiting icon once. A frame whose icon is there now is dropped, and the reconcile builds it anew.
  - `ItemFrameDialog` (a `UiPanel`) shows the inventory grid to choose from.
  - `InteractKind.AimedItemFrame` comes after `AimedScreen` and is only offered to the owner or an admin
    (`ClientPosters.MayChange`). Strangers get no prompt.

## Photo frames (#4584)

A framed photo is **not a kind of its own**: it is a picture (`PosterKinds.Picture`) whose `Style` names a frame
(`PhotoFrameStyles`: 1 wood, 2 brass, 3 dark metal, 4 white; 0 a bare poster, which is what every older row holds).

- `ItemOf(kind, style)` maps a framed picture to the item `photo_frame`, so taking, giving back and spilling need no
  code of their own. The rule, the pace, the caps, protection, `/reportposter` and `/posterwipe` are the poster's.
- An unknown style becomes 0 in two places: when the row is made (`NewPoster`, and the item that is taken) and when it
  is loaded (`IsLoadablePoster`). So a style that maps to no item is never stored.
- An older client does not read the style of a picture and draws the bare picture. An older server ignores the field and
  asks for a blank poster.
- **Client.** `PosterPicker.Frames` is the photo picker with a row of four frames and the preview inside the frame.
  `PosterView.PhotoFrames` draws the picture smaller by `PhotoFrameStyles.Rim` on every side and four bars in that
  margin, inside the picture's own cells, so framed photos hang side by side.

## Pinboards (#4585)

A pinboard is the fifth kind, `PosterKinds.Pinboard = 4`: always 3 × 2 on a wall face, its own item `pinboard`, and
notes its players write.

- **The content is the entry's `Text`** — the column and the wire field a sign uses, so there is no new column, no new
  list and no new save version. `PinboardFormat` (Shared) writes it as lines of tab-separated fields: a head with the
  version `p1` and the next note id, one line per note, one per string. An untouched board is the empty text.
  `TryParse` takes only what `Write` would have written, byte for byte: limits, ids, places, colours, normalised texts.
  A row that does not parse is not loaded. The longest board is about 1.5 KB; a `PosterList` page counts `Text` as well as
  the pixels.
- **Limits:** 12 notes of 60 characters, 16 strings, five colours, a grid of 6 × 4 places. Twice as many places as notes,
  so a full board can still be rearranged. The author's name is kept with each note, because a report has to say whose
  words they are.
- **One change at a time.** `EditPinboardIntent` is one operation (`PinboardOps`: add, write, move, remove, connect,
  disconnect), applied to the server's own state (`Pinboard`). A client never sends a whole board, so two players at one
  board cannot wipe each other's notes. A new note for a place that was taken meanwhile goes to the next free one, a note
  moved onto another swaps places with it, removing a note removes its strings. Note ids are never handed out twice, so a
  late edit of a removed note is refused (`@srv.pinboard.note_gone`) instead of hitting a newer one.
- **Who may** (`GameServerPinboards.cs`): the sign rule (`GameRules.Signs`), reach, build protection and the shared 2 s
  pace decide, for the owner like for everybody else. Aboard a ship only its owner writes. Everybody reads. Taking the
  board down follows the poster rule. Texts go through the signs' screen (`ScreenBoardText`).
- **Caps:** `MaxPinboardsPerWorld` (24) and `MaxPinboardsPerShip` (6), counted apart from signs and furnishings.
- **Support loss** drops one `pinboard` at the spot, as a poster drops its paper; the notes are lost. A board pruned from a
  ship at parking gives nothing back, as posters and signs do.
- **Moderation:** `/reportsign` and `/signwipe` mean pinboards too. The report carries every note with its author.
- **Client.**
  - `PinboardDesk` (Client.Core, tested headless) holds the selection, the draft and one waiting change. A change asked
    for within the server's pace is sent when it is due, also after the dialog closed. When the board changes under an
    open dialog, the selection follows its note and typed words are never replaced.
  - `PinboardDialog` is a modal of shape A, laid out once and refreshed in place, so the text field keeps the focus.
    Nothing is dragged: select a note, press *Move* or *Connect*, pick the target. Esc / B leaves such a step first.
  - `PosterView.Pinboards` draws the board as one mesh with one shared material (cork and plain colours in a texture
    drawn in code) plus one `TextMesh` per note. No new shader, no collider, no tier switch.
  - `InteractKind.AimedPinboard` is appended after `Loot`. In the resolver it comes after the item frame and before the
    poster: it hangs flat on the wall, so whatever stands in front goes first.

## Paint designs at 64×64 (#4139)

Shipped with the posters: a block design is 64×64 (4096 symbols); 32×32 designs stay valid and show doubled as
before. The server folds a 4096 payload that is an exact doubling back to its 1024 form before the registry lookup
(`PaintDesignFormat.Canonical`), so an old design re-applied from the new editor keeps its id. The join list goes out
as several `PaintDesignList` messages. `Protocol.Version` is 13.
