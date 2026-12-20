# Information for Parents & Teachers

*Deutsche Fassung: [PARENTS.de.md](PARENTS.de.md)*

Blocks Beyond the Stars is a family project — designed by a father and his ten-year-old son so that
children can play it, alone or together with adults. This page says plainly what is in the game, what is
not, what online play involves, and which switches you as a parent, teacher or host control.

> **No official age rating yet.** IARC ratings (PEGI / USK / ESRB in one questionnaire) are issued through
> participating storefronts, which this game is not on yet — so what follows is our own honest statement,
> not a certified label. The groundwork for the first real questionnaire is prepared
> ([docs/developer/AGE_RATING_CHECKLIST.md](../developer/AGE_RATING_CHECKLIST.md)); our own assessment is
> that the content corresponds to **PEGI 7 / USK 6 / ESRB E** territory (mild fantasy violence), with the
> usual storefront notes "Users Interact" and "User-Generated Content" for online play.

## Content statement

*(This is the statement we also publish on the website and store pages.)*

**Blocks Beyond the Stars is a block-building space game for families.** You explore procedurally
generated planets, mine resources, craft gear, build ships and bases, tame creatures and play together.

- **Mild sci-fi combat, no gore.** Players can fend off aggressive wildlife, robots and cartoonish
  "bandits" with tools and sci-fi weapons. There is no blood, no gore, no death animations of people —
  defeated creatures simply break apart into sparkles and robots into parts; bandits beam away — they are
  **chased away, never killed**. A raider *ship* shot down in space breaks apart into scrap like a robot does —
  a machine coming apart, never a person. Bright flashes can be softened and the screen shake turned down (or
  off) in the settings.
  Hand weapons are part of every world; what a world decides is how much hostility there is — planet robots,
  bandits, space enemies and UFOs can each be switched **off** in the world options, and wildlife can be turned
  down to none. The same robot switch covers the few guardian robots the maintenance bay of an old derelict station or
  a giant ship wreck in space sends out (at most three at a time, and none once the bay is mined); every other station
  is enemy-free.
- **Police with "shock cuffs".** Some cities have a police station whose officer sells shock cuffs and posts
  "Wanted:" jobs. A hit with the cuffs knocks a robber over for two seconds, a second hit arrests him: a blue flash and
  sparks, and he beams away like a chased-off bandit. There is no damage, no blood and no prison scene; the cuffs
  arrest only robbers, and the police jobs exist only on worlds where bandits are switched on.
- **Player death is gentle.** Running out of air or health means waking up again in your ship's med-bay.
  Items are not lost to other players.
- **No horror.** Dark caves and a spooky ruin at most — the game's tone is curious, not frightening. The broken old
  "derelict stations" in space are empty and quiet (nobody lives there, nobody is hurt on the page — only their old
  guardian robots still patrol, like the ones on planets, and only where robots are switched on); their breached
  rooms simply have no air, so the suit's oxygen runs down until the player leaves or patches the hole. The same goes for
  the **giant ship wrecks** on planets and in space — a carrier, a cruise liner, a long-retired battleship whose big cannon
  is a tunnel to walk through, a greenhouse ark and a crystal "squid": they were abandoned long ago, nobody is hurt on
  the page, and their texts say the crews got away safely (or, for the alien squid, flew off nobody knows where).
- **No purchases, no ads, no gambling.** The game is free and open source. There is nothing to buy
  in-game, no advertising, no loot boxes, and the arcade minigames award only in-game knowledge points.
- **No personal data required.** Playing needs no e-mail address, no real name and no account beyond a
  self-chosen player name. See "Data" below.
- **Online play is optional.** Singleplayer works fully offline (and in the browser). Multiplayer is
  something you or your kids choose to join.

## Online play — what it involves

When playing on a multiplayer server, your child can meet other players. That means:

- **Text chat and optional voice chat with strangers** (on public servers). Nobody transmits by accident:
  **talking is push-to-talk** (hold a key), while *listening* is on by default on a local/LAN game and can
  be switched off in Settings → Voice. Public hosted worlds ship with voice off, and any server host can
  disable it entirely.
- **User-generated content:** players type names (for themselves, bases, beacons, creatures, crews, map
  markers), write short texts on wooden signs, build freely with blocks, and can paint designs. Anything
  typed or built can be seen by others on that server.

What protects players there — these are built into the game, not promises:

- A **chat and name filter** is on by default (server operators choose the level; "strict" is available
  for family servers, and every player-typed name and sign text goes through the same screen; on a
  strict world a sign with a filtered word is not put up at all). Who may put up signs is a world rule,
  and `/reportsign` flags a sign for the operators like `/report` does a message.
- **`/report`** lets any player — including kids on the free browser version — flag a player or message
  to the server operators with one command; on official servers reports land in a reviewed inbox.
  Nobody is auto-punished; a human looks at it.
- **`/mute <name>`** hides a player's chat and voice locally — the muted player is not told.
- Operators can **silence** a player server-wide, and hosts fully control their world's rules.
- **No join codes or friend codes** exist: groups (crews) can only be formed by inviting a player who is
  online in the same world at that moment.

**The safest setup for young children** is your own private world: host it on your own machine (LAN) or
rent nothing at all — the game ships with everything needed. See
[SELF_HOSTING](../developer/SELF_HOSTING.md), or simply play singleplayer. A private family world has
exactly the players you invited, and you hold every switch (robots, bandits and other enemies, voice, chat filter, visitors).
On Windows, singleplayer opens nothing to the network. Hosting a world for other computers needs a
one-time firewall permission from an administrator account; the game asks for it before the world starts
and says so in plain words, so a child is told to fetch a grown-up instead of clicking through a system dialog.

## Data

- **Accounts are pseudonymous by design.** No e-mail, no real name, no date of birth is asked for
  anywhere. A player name is all there is.
- The optional worlds portal stores that player name and technical session data needed to run hosted
  worlds; bug reports (F1/F2) contain the text the player types plus technical logs and are read by the
  maintainers.
- There is **no analytics/tracking SDK, no ad network** in the game.
- **A start count without an identifier.** When it starts, the game loads its "What's new?" page from our server
  and names the game version and platform. From that we only count how often the game was started per day,
  version and platform — no IP address, no identifier, not linked to any other data. A restart right after an
  in-game update is counted separately, not as a new start. If our server cannot be reached, the release notes come
  from GitHub. The portal's privacy policy has the details.
- **Play time without an identifier, can be switched off.** When it quits, the game reports how long it was open,
  with the game version and platform; in the browser it also reports while it is played and when the tab is left,
  each time with the length so far (a later report replaces the earlier one), and a break of more than 30 minutes in
  the background ends the session. If a report does not arrive, the duration goes along with the next start. We store only counts per day, version, platform and length range — no
  IP address, no identifier. To switch it off: Settings → "Send play time anonymously".
- **Sending in a texture.** Children can send 64×64-pixel textures they painted in the game to the
  developers. No real name, no e-mail and no location is asked for — the dialog asks for a *nickname* and says
  not to use the real name; the child confirms that they painted the picture themselves, that the developers
  may use it in the game, and that they are at least 16 **or that their parents agreed**. We look at every
  submission by hand before anything goes into the game; one we do not adopt is deleted after twelve months at
  the latest. If you do not want a submission to be used, write to us — we delete it, and a texture that has
  already shipped is removed with the next version.
- **Sending in a ship, a station or town, a character skin or a HUD frame.** The Ship, Station and Town editors and the
  character editor (Avatar Designer in the menu, *Appearance* in a world — skins and painted HUD frames) have the same
  *Submit* button with the same dialog: nickname instead of a real name (or none), an optional
  note, and the same three confirmations. What is sent: the design itself, a picture of it, its name and **every text
  inside it** (for example a ship's description or the labels on signs and devices), the nickname, the note, the game
  version and an anonymous id through which we can answer in the game — no e-mail, no real name, no location. A person
  reads every submission, including all of those texts, before anything goes into the game; names are never taken
  over automatically. What we do not adopt is deleted after twelve months at the latest; the same deletion request
  as for textures applies.
- **Textures other players made.** On a multiplayer world its administrators can replace textures for
  everyone there. *Tab menu → Character → Show this world's textures → Off* switches that off for your child's game, on
  every world.
- **AI-written character lines.** On the official hosted worlds, a language model (OVHcloud AI Endpoints, EU) words
  some short lines of the game's characters — greetings of settlers, remarks of the ship AI VEGA, flavour text on
  mission boards. What goes there is the game context of the moment: which character speaks, its job, the place and the
  situation (the portal's privacy policy lists it). **Chat messages are never sent**, and talking to a character means
  choosing answers, not typing free text. Every line has a written fallback, so the game works the same without it.
  Singleplayer does not use it, and every host decides for their own world (`BBS_AI_LEVEL=Off` switches it off).

## Time, money, fairness

- No energy timers, no daily-login mechanics, no pay-to-progress — the game does not use retention
  tricks. Progress is saved locally (or on the world's server) and waits for you.
- **A break reminder is on by default.** After 60 minutes of play the ship AI VEGA suggests a break ("Remember —
  there's a real world too") and repeats it every interval, more insistently each time ("Still going? The stars won't
  run away."), if play goes on. *Settings → Game → Play time → Break
  reminder* switches it off or sets the interval (15 to 240 minutes).
- The Advent calendar (December) is built the same way: a new door each day, but missed doors simply
  wait until 6 January — there is no streak, no bonus for coming back every day and nothing to lose by
  skipping days. Its materials are a free surprise (nothing is bought, nothing is staked).
- Multiplayer is cooperative by default. Allies cannot harm each other, even on servers where combat
  between players is enabled by the host.

## Questions or concerns

Open an issue on [GitHub](https://github.com/marceld23/BlocksBeyondTheStars/issues) or use the in-game
feedback key (**F1**, browser **F2**) — both land with the maintainers (a father playing this with his
own kids). We take "my child saw something inappropriate" reports seriously and act on them.
