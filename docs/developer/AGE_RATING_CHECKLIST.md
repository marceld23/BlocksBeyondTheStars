# Age-Rating Readiness Checklist (IARC / PEGI / USK / ESRB)

Groundwork for #1226 so the first real questionnaire — which only becomes possible through a
participating storefront (Google Play, Microsoft Store/Xbox, Nintendo eShop, PlayStation Store, Meta
Quest, Epic; Steam runs its own content survey) — can be filed in an afternoon when the storefront step
(roadmap H4) arrives. Until then the game publishes its **own statement**: see
[docs/user/PARENTS.md](../user/PARENTS.md); no PEGI/USK logo may be shown before a real certificate exists.

## Expected outcome (our honest self-assessment, not a claim)

| System | Expected | Driver |
|---|---|---|
| PEGI | **7** | Non-realistic violence against fantasy/sci-fi characters; mild fear (dark caves) |
| USK | **6** | Abstrahierte Kampfhandlungen ohne Blut, freundliche Präsentation |
| ESRB | **E10+** (possibly E) | Fantasy violence, mild |
| IARC interactive elements | **Users Interact · User-Generated Content** | Chat/voice + names/builds online |

## Questionnaire answers, prepared

**Violence**
- Combat targets: wildlife creatures, robots/drones, cartoon "bandits" (humanoid). A beaten bandit beams away
  in a teleport column — chased away, never killed (`GameServerBandits` reports it as "fled"; the client's
  beam-out, #2154); creatures break apart into sparkles, robots into parts (`FxDefeat`), no
  corpses persist, no blood or gore anywhere, no violence against realistic humans.
- Player combat: hand weapons exist in every world (the never-enforced per-world `WeaponMode` switch was removed
  2026-09 — whether a world has weapons is not configurable); planet robots (`PlanetEnemies`), bandits,
  space NPCs and UFOs are each switchable Off in the world options (wildlife abundance down to Off); `ShipWeapons` default **Off**. Allies can never harm each other even with PvP-style rules on.
- Player death: respawn in the med-bay; no loot stealing by other players.

**Fear / horror** — dark caves, one spooky ruin archetype, hostile robot "Guardian" boss. Tone stays
family-adventure; no jump-scare design, no horror imagery. The buried G.D.S. ruins (#3334, #3342) carry rare
blocky decoration — an empty diving helmet, a broken robot guardian head and, rarest, a cartoon *creature* skull (never a
human one) — with no corpses, no blood and no story of anyone hurt (the G.D.S. logs: everyone got out).
Their glowing liquid, Ressaw, hurts slowly like the toxic water and is shrugged off with the diving suit.
The lost civilizations' ruins (terrain generation 43, #3644, #3645) are ruins without horror: nothing of a
person is left — the Grand Technicians' "remains" on the sea floor are **machine parts** (a white eye that looks asleep
and a few carved stones), never bodies or bones, and their mural shows them flying about happily. Their
glowing **red fluid is harmless** (it never hurts; since #4924 a pump picks it up like any other fluid, and it is shown as a
steady glow that never drips or splashes). One **small Grand Technician can wake** there (#4924): a friendly machine with
floating stones and a blinking red eye that hums, gives air and talks. It is **woken, never "revived"**; no text speaks of death,
blood or an injured being, it has no weapon, nobody can attack it, and the waking scene has no fright in it. The ratings below
stay as they are. The Labyrinth Builders leave only walls
and statues; a labyrinth on an airless or toxic world asks the player to watch the suit tank, but nobody is trapped (walls
can be mined, climbed or jetpacked over). No den and no enemy belongs to either people.

**Language** — no profanity in shipped content (EN/DE + machine locales); chat is user content, see below.

**Sex / nudity / drugs / alcohol / tobacco / gambling** — none. Arcade minigames award in-game knowledge
only (no wagering, no chance-based rewards; VoidSolitaire is a card layout, not gambling). The festival
day calendars (#3315, the Advent calendar) put a few random everyday materials behind each door — free, a
fixed number per door, seeded per player so they never re-roll, never bought and never staked; the
special rewards (a HUD decoration, a skin, a companion) are fixed doors. This is a surprise gift, not a
loot box: answer "no" to "random items" questions, which ask about purchases.

**Digital purchases** — none. No in-game purchases, no DLC, no ads, no loot boxes. (Answer "no purchases"
everywhere; the game itself is free.)

**Online interaction (the "Users Interact" block)**
- Free-text chat: yes (text; voice is push-to-talk, listening on by default for LAN games and off on
  hosted worlds, host can disable server-wide).
- User-generated content shared with others: names (player/base/beacon/creature/crew/marker), block
  builds, paint designs, photo notes.
- Controls that exist in-game (list these in the questionnaire's "safety measures" field):
  chat/name content filter with operator levels incl. Strict (#1207, names + AI text #1221), anti-spam
  auto-mute (#1208), `/report` for every player incl. browser guests with operator inbox (#1222), local
  `/mute` (#1209), operator `/silence` (#1223), voice chat push-to-talk + host kill-switch, no join codes
  (crews invite online players only, #1216),
  official hosted worlds carry a moderated report inbox.
- Location sharing: **no**. Personal information: **no** (pseudonymous player name only, no e-mail).

**Data collection (store data-safety forms)**
- Collected: self-chosen player name; hosted-world session data; bug-report text + technical logs
  (user-initiated). No analytics SDK, no advertising SDK, no third-party tracking.
- Optional AI NPC backend processes in-game dialogue text when a host enables it; template fallback
  without it.

## Still open before filing

- [ ] Pick the storefront (decides which questionnaire actually runs) — roadmap H4.
- [ ] Screenshot/video set of combat "at its worst" for the reviewer (bandit fight, Guardian).
- [ ] Verify the browser (glitch.fun) build's chat path matches the answers (guest `/report` exists, #1222).
- [ ] Legal entity / contact for the certificate (JuMaVe Games contact address).
- [ ] Re-read PARENTS.md against the shipped feature set at filing time (rules drift).
