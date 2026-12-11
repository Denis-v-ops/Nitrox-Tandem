# Co-op features spec: playing the story *together*

Subnautica is a single-player game about isolation, awe and fear. This spec adds what two people need to experience the
story **together** without turning it into a different game. It complements [FIX_SPEC.md](FIX_SPEC.md), which covers bugs.
This spec covers new features. How to build and verify them: [AGENTS.md](../../AGENTS.md),
[TESTING.md](TESTING.md).

Researched 2026-11-02 against `coop` @ `2edaf402` and the decompiled game 83031 (`F:\nitrox\game-src\83031`). The fear
and difficulty review (§2.1–§3, §8, the prices on T1/T2/F2), R2, the basics sweep and B items (§12), the wave-0
groundwork (§4) and the README rule (§13.1) were added the same day against `coop` @ `f0ddf7bf`. File
references are `path:line` in the repo; `game:` means the decompiled source. **(H)** marks an unverified hypothesis that
must be checked before coding.

## 1. Design decisions

The target is two players playing together **in the same room**, so voice chat is out of scope. Decisions from
2026-11-02:

| Question | Choice |
|---|---|
| Focus areas | Shared story moments, teamwork survival, finding & signalling, cozy home |
| Cozy home means | **Resting together** (benches, beds, visible animations); **pets & aquariums** |
| Partner visibility | **Subtle signal**: a faint beacon-like marker with name and distance; name tag only when close |
| Partner's signal | **Always on, but faint**: fades when close or in sight. In the deep it drops to "last contact" (D2, second round) |
| Running out of health | **Rescue window**: the player goes down; the partner revives with a first aid kit, or by hand at low health; oxygen keeps draining |
| Story beats that wait for both | **Disabling the gun, rocket launch, Sea Emperor & cure, Aurora drive core** |
| One player alone | **Solo is OK, but the story waits**: those beats stay locked until both are online |
| Teamwork | **Buddy breathing, hand items over, Cyclops crew roles** |
| Seamoth (one seat) | **Hitch a ride**: the partner holds on outside, still underwater, still using air |

Second round, on fear and difficulty (2026-11-02):

| Question | Choice |
|---|---|
| What balances all the safety features | **Hear each other** (D1), **the signal fades in the deep** (D2), **a distress call when downed** (D3) |
| Pricing the safety features | **Every help has a price** (§2.2): repeat downs shrink the rescue window, buddy breathing is slow and lossy, revives take time |
| The partner's discoveries | **Hear your own firsts** (D5): the partner's biome and location lines reach you silently and play when you get there yourself |
| Progression pace | **Keep vanilla numbers**: scans stay shared; no changes to fragments, resources or creatures |
| Together-plays | **Lights in the dark** (D6) |
| Distress where the signal has faded | **Pulses through**: the distress call shows the real position every few seconds, even in the deep |

Not chosen, so out of scope for now: voice chat, decorating together, notes for each other, discovery notifications,
freezing the world while one player is away, predators preferring a lone player, a Hardcore variant, more fragments for
two players, Overwatch (guiding the diver from the camera drone), dragging a downed partner.

## 2. Design principles: keep it Subnautica

1. **The partner is a signal in the dark, not an MMO HUD.** Use the game's own visual language: beacon markers, the hand
   reticle and its progress bar, PDA-style messages, existing sounds. **No new art.** Show the partner's state through
   sound and the world (pain, breathing, their light) before any marker.
2. **Danger stays dangerous, and every help has a price.** The rescue window is a chance, not immunity. Drowning, lava,
   heat and the Cyclops exploding still kill. A downed player keeps losing air. Every help in this spec has a cost, a limit or an
   escalation (§2.2). A help without a price doesn't ship.
3. **The deep cuts the line.** The deeper and darker it gets, the less you know about your partner: a faint marker in the
   shallows, only a last contact in caves and the deep, sound only up close. The players sit in the same room and can
   always talk, so in-game *information* is the lever. Without a marker they describe landmarks to each other and worry
   about each other, and that is the fun.
4. **Firsts belong to whoever is there.** Each player gets their own first time in a place. The partner's PDA never
   narrates it from across the map.
5. **Story beats are lived together, never spoiled.** One player can't trigger a major beat alone. Both see it at the
   same moment.
6. **Vanilla balance.** No changes to fragment counts, resources, creature stats or survival needs. Co-op's natural
   speed-up (shared scans, two inventories) is accepted: it only pays off when you split up, and being alone is where
   the fear is.
7. **Server-authoritative, no new dupes.** Every transfer (items, air, revives) is validated by the server. Reuse the S7/S8
   bookkeeping.
8. **Everything has a switch.** Server options in `server.cfg` for rules, client settings for presentation. The defaults
   follow the decisions in §1.
9. **Bilingual strings.** New texts go into `Nitrox.Assets.Subnautica/LanguageFiles/en.json`, and into `de.json` if it
   exists. A missing key fails the build (NXLZ001).

### 2.1 What a partner does to Subnautica

**What makes it work solo:**
- **A curiosity loop.** A radio call or signal leads to an expedition, the expedition to fragments, fragments to a
  blueprint, and the blueprint to the next depth. Depth is both the progression gate (vehicle depth modules) and the
  fear gauge.
- **Fear of the unknown, not combat.** You hear the Reaper before you see it. Darkness, limited air, and no weapon that
  solves a leviathan.
- **Isolation.** The PDA is your only companion. Empty lifepods and the Degasi logs tell of people who didn't make it.
- **Home and mastery.** A base, then a moving base (the Cyclops). But the deep never becomes safe.

**What a partner puts at risk:**
1. **Safety in numbers.** A friend nearby makes the dark less frightening. Co-op horror games win the fear back with
   separation, silence, and not knowing what the other player is facing.
2. **Too much information.** An always-visible marker, vitals bars and pings turn "where are you?" into a HUD.
3. **Remote narration.** Verified in code: the partner's PDA lines play on your game wherever you are (D5).
4. **Stacked helps.** Every feature in the first version of this spec made the game safer. Without prices, two players
   who stay together can hardly die.

**What a partner can add (why co-op can beat solo):**
- **Fear for someone else.** In co-op horror you fear for yourself *and* for your partner (HICSS 2024 study). D1–D3 turn
  that into play: you hear them get hurt, lose their signal, race to their distress call.
- **Roles.** One pilots and one runs sonar and shields (T4). One draws a leviathan and the other scans it (needs D4).
  One lights the way (D6).
- **Shared awe.** The big beats happen to both at the same moment (§5).
- **Needing each other.** Air from a buddy (T2), a ride (T5), a rescue (T1). Each has a price, so each stays an
  emergency.

**What Subnautica 2 does** (co-op from the start, Early Access since May 2026): it balances for single player first, and
co-op is optional. Leviathans decide which player to react to, so one can bait while the other scans. The one-seat
Tadpole has handles that companions hang on to (our T5). Scans are shared, and wearables have to be crafted by each
player. The coverage doesn't mention a revive.

Sources: [Inven: co-op in Subnautica 2](https://www.invenglobal.com/articles/22118/better-together-even-as-squid-bait-co-op-in-subnautica-2),
[Comicbook: co-op not at the expense of solo horror](https://comicbook.com/gaming/feature/subnautica-2-leans-into-co-op-gameplay-but-not-at-the-expense-of-solo-horror/),
[GameWatcher: impact on isolation and terror](https://www.gamewatcher.com/news/subnautica-2-developer-admits-it-wont-be-able-to-predict-multiplayer-impact-feelings-isolation-terror),
[HICSS 2024: fear in co-op survival horror](https://scholarspace.manoa.hawaii.edu/items/3f16df70-ddd8-47d8-8b58-a7698eee2d62),
[Game Developer: Cursed Companions postmortem](https://gamedeveloper.com/design/how-we-developed-the-co-op-horror-game-cursed-companions),
[GDC 2019: The Design of Subnautica](https://gdcvault.com/play/1025745/The-Design-of-Subnautica).

### 2.2 The price of each help

| Help | Price or limit | Item |
|---|---|---|
| Rescue window | Shrinks on repeat downs: 60 s → 30 s → none, until a sleep in a bed or 15 min without going down. A hand revive is a 6 s hold, a first aid kit 2 s. Air keeps draining. Lava, heat, drowning and the Cyclops exploding still kill; a crashfish explosion or a fire puts you down (decided 2026-11-03). At expiry, vanilla death drops your unsecured items where you died | T1 |
| Buddy breathing | Slow and lossy: the donor pays 2 for every 1 the receiver gets. Tank only; the donor keeps a reserve. It slows drowning, it doesn't refill | T2 |
| Partner signal | Faint in the shallows, only a last contact in caves and the deep | F1, D2 |
| Pings | Travel like the signal: when either player is in interference, a ping only shows within about 50 m of the sender | F2 |
| Hand items over | No equipped items; the receiver needs room. It allows nothing that dropping and picking up didn't already | T3 |
| Cyclops crew | Needs both of you in the Cyclops; the co-pilot does nothing else meanwhile | T4 |
| Hitch a ride | The hitcher's air drains, no tools, creatures can still target them, they let go when downed | T5 |
| Distress call | Only while downed; the position pulses every few seconds, it isn't a live track | D3 |
| Cyclops alerts outside | Only the sub's crew (who last stood in it), only within about 500 m, only the critical warnings: creature attack, fire, hull low, hull critical, abandon ship | T6 |

## 3. The journey: key moments and what co-op does to them

The story in play order. Use it to check that each beat keeps what makes it work solo, and to schedule features ahead
of where the players are.

| Beat | Solo, it feels like | Co-op today, and the risk | Items |
|---|---|---|---|
| **Lifepod 5, Safe Shallows** (start) | Waking in a burning pod; wonder; the first fabricator | Both start in the same pod (FIX_SPEC S9). Low risk | F1, F2, R1a |
| **First dives:** Kelp Forest, Grassy Plateaus, Crash Zone | The first Stalker; a Reaper heard near the Aurora before it's seen | Marker and vitals always shown; the partner's PDA chatter reaches you; creatures hurt both players since S14 (the rest: D4) | D1, D4, D5, F1 |
| **Aurora explosion** (seeded timer, early) | Countdown, shockwave, radiation | A world event both get at once; it may happen solo (G0) | — |
| **Radio calls, lifepods, the Degasi trail:** Floating Island, Jellyshroom Cave, Deep Grand Reef | Loneliness; the first dark cave | The partner's marker still shows in caves; logs are narrated remotely | D2, D5, D6 |
| **Inside the Aurora:** radiation suit, laser cutter, fires, Prawn bay, Cuddlefish egg, drive core | Claustrophobia, radiation | The drive core beat needs no presence today | G4, P1 |
| **Mountains:** the gun, the infection, the Sunbeam | Hope that rescue is coming, then the Sunbeam is shot down | The radio can be played solo today | G0 (radio lock) |
| **Vehicles and bases:** Seamoth, Prawn suit, Cyclops | Mastery; the Cyclops as a moving home | The Seamoth has one seat; non-pilots can't use the helm screen | T4, T5, R1a, R1b |
| **Lost River and the Disease Research Facility** | Peak dread: brine, skeletons, Ghost Leviathans | The marker shows the partner everywhere; warpers and bleeders are shared since B1; this is what the D items are for | D2, D3, D4, D6, T1, T2 |
| **Lava zones:** Alien Thermal Plant, Sea Dragon, Primary Containment Facility | Hostile and deepest; Prawn suit country | As the Lost River; T5 doesn't reach (Seamoth depth) | D2, D3, D4, T1 |
| **Sea Emperor, hatching, the cure** | Awe; a mother's plea; release | Telepathy plays for an absent partner; an online partner is cured remotely without the cinematic | G3 |
| **Disabling the gun** | Freedom | The terminal opens only once | G1 |
| **Neptune launch** | A bittersweet goodbye | A partner who isn't aboard is left behind | G2 |

## 4. Overview and order

Sorted by wave. "Needed by" is when the players first meet it in the story.

| ID | Item | Size | Wave | Needed by | Depends on |
|---|---|---|---|---|---|
| **A0** | Probe run: answer the (H) marks in one rig session, plus the bridge additions | S | 0 | — | — |
| **A1** | Shared plumbing: all options, saved player fields, `PlayerStats` flag | S | 0 | — | — |
| **A2** | Trial merge of PR #2859 (no build): list conflicts with R2, T1, T5, D1 | XS | 0 | — | — |
| **D4** | Threat parity: the creatures FIX_SPEC S14 didn't test hurt both players too | S probe (+ fixes) | 1 | **Early** | A0 |
| **B1** | Creature leftovers: Stalker teeth now; warpers and bleeders in wave 3 | XS (+ M + S) | 1 / 3 | Early / Lost River | — |
| **B2** | Building and crafting without loss or dupes | S–M | 1 | Early (first base) | — |
| **D5a** | Your own firsts, game side: the partner's biome and location lines stay silent for you | S | 1 | **Start** | — |
| **R2a** | The partner's pose and held item survive a rejoin | S | 1 | Start | — |
| **F1** | Faint partner signal + close-range name tag; marker rule slots for D2/D3 | S–M | 1 | Start | A1 |
| **D1** | Hear each other: pain and breathing from the partner's body | S | 1 | Early | A0 |
| **D6** | Lights in the dark: fixes from the A0 probe | S | 1 | Early | A0 |
| **T2** | Buddy breathing (slow, lossy) + the partner hand-target that T1 and T3 reuse | S–M | 1 | Early | A1 |
| **F2** | Context pings (danger / look / come here) | S | 1 | Start | — |
| **T4** | Cyclops crew roles | S | 1 | Mid (Cyclops) | A0 |
| **R1a** | Sleep status names the player still awake; eating and drinking sounds audible | S | 1 | Early | — |
| **D5b** | Your own firsts, server side: per-player heard set, so rejoins keep it | S–M | 2 | Second session | D5a, A1 |
| **T3** | Hand items over | S–M | 2 | Early | T2, S7 (merged) |
| **G0** | Story-gate foundation: roster, solo lock, ready/start, admin release | M | 2 | **Early** (drive core) | A1 |
| **G4** | Aurora drive core gate | M | 2 | **Early–mid** | G0 |
| **B4** | Aurora fires | M | 2 | Early–mid (Aurora) | A0 |
| **D2** | The deep cuts the line: the signal drops to last contact in caves and the deep | M | 2 | Early–mid (Jellyshroom Cave) | F1, A1 |
| **R2b** | The partner's arm states: tool use, PDA, surface swimming, jumping | M | 2 | Early | A2 |
| **T1** | Rescue window, with escalation | L | 3 | Early | T2, A1 |
| **D3** | Distress call while downed | S | 3 | with T1 | T1, F1 |
| **B3** | Base power synced and saved; nuclear reactor rods | L | 3 | Mid | — |
| **B5** | Wild fruit regrowth | S | 3 | Mid | A0 |
| **P2** | Containment eggs survive (#2538) + aquarium check | M | 3 | Mid | — |
| **P1** | Cuddlefish follows and plays with both | M | 3 | Mid | P2 helps |
| **G1** | Gun gate | S | 4 | Late | G0, S3 (merged) |
| **G2** | Rocket gate: launch together | S–M | 4 | End | G0 |
| **G3** | Sea Emperor, hatching and cure gates (offline-cure fix done: FIX_SPEC S12) | L | 4 | Late | G0 |
| **R1b** | See each other sit, sleep and use things (adopt PR #2859) | L | 4 | Any | A2 |
| **R2c** | The partner's tool effects: scanner, builder and welder beams | M–L | 4 | Early | R2b |
| **T5** | Seamoth hitch-a-ride | L | 4 | Early–mid | — |
| **B6** | Cosmetic leftovers: cannon beams, picture frames | S | 4 | Mid | — |
| **T6** | Cyclops alerts outside: the sub's critical warnings reach its crew outside, within 500 m | S–M | 5 | Mid (Cyclops) | — |

**Execution order:**

0. **Wave 0, groundwork (before any feature):** A0, A1, A2. They remove repeated work later: one rig session answers
   most (H) marks, one change breaks the serialization and save tests once instead of eight times, and the trial merge
   shows early where #2859 collides with our own `RemotePlayer` work.
1. **Wave 1, quick wins:** D4 first (if creatures can't hurt both players, no fear lever matters; FIX_SPEC S14 fixed it
   for the creatures it tested, D4 covers the rest), B1 teeth, B2, D5a (the first biome line comes minutes into a
   new game), R2a, F1, D1, D6, T2, F2, T4, R1a. F1, D1, D6 and R2a all touch `RemotePlayer`; build them on one branch
   (§13).
2. **Wave 2, before the first story gate in play:** D5b, T3, G0 + G4, B4, D2, R2b. The drive core comes early in the
   story, so G0 has to be ready by then, and B4 before the players go into the Aurora. D2 matters from the first cave.
3. **Wave 3:** T1 with D3, B3, B1 warpers and bleeders (before the Lost River), B5, P2, P1.
4. **Wave 4, before late game:** G1, G2, G3, R1b, R2c, T5, B6.
5. **Wave 5 (decided 2026-12-06):** T6.

R1b and T5 are the riskiest. Do them when everything else is stable. A2 decided (2026-11-02): R2b is built before #2859,
on its own (see R1b). Until T1 lands, the death penalty is plain vanilla, which fits principle 2.

### Wave 0 items

**A0: Probe run (S).** One dual-client session on the rig, one script (`tools/scenarios/A0-Probes.ps1`), answering the
(H) marks that only the game can answer. Each probe writes its finding into the item it belongs to.
- D4: the creatures S14 didn't run, through the extended `S14-CreatureAggro.ps1` (see D4).
- D6: the partner's flashlight, Seaglide and a flare at night at 20, 60 and 120 m (screenshots).
- D1: does the partner's breathing loop play on their body?
- D2: the real biome names at known spots (Jellyshroom Cave, Lost River, lava zones, Precursor facilities).
- R2: the partner body's animator values while scanning, building and opening the PDA.
- T4: can a standing player reach the Cyclops helm buttons?
- T1: does the `player_death` pose survive Nitrox's `AnimationController`?
- P2: does the partner see the aquarium fish?
- B4: does an Aurora fire's parent have a Nitrox id? B5: does a wild fruit plant regrow?
- F2: does `uGUI_Pings` reset a custom ping icon?
- Probes that need a late-game fixture (G2, G3) stay with their item.
- **Bridge additions, in one change:** `hold <id> <seconds>` (T1, T2, T3), a read of recently played FMOD events (D1,
  D3), a read of `PDASounds.queue` (D5), and the partner body's animator values if `get` can't reach them (R2).
- **Done 2026-11-02** (branch `feat/0-a0-probes`): bridge commands `hold`, `sounds`, `pdaqueue`, `animator`
  (TESTING.md, dev bridge section); `tools/scenarios/A0-Probes.ps1` run windowless. Findings are in D1, D2, D6, R2, T1,
  T4, B4 and B5 ("A0 probe"), F2 from code. Not probed: P2 (needs a base with an aquarium, left to P2), D4 (own item).

**A1: Shared plumbing (S). Done (2026-11-02, branch `feat/0-a1-shared-plumbing`).** One change that every later item
only reads:
- all server options from the table below, with their defaults, in `SubnauticaServerOptions` and, where the game needs
  them, `InitialPlayerSync`. They do nothing until their item lands; don't list them in the README before that;
  - **Sent to the game** in `InitialPlayerSync.CoopSettings` (stored in `LocalPlayer.CoopSettings`):
    `RescueWindowSeconds` (the `Kill` prefix must know 0 = off), `PartnerSignalInterference` and
    `SignalInterferenceDepth` (each game decides its own interference), `PartnerDiscoveriesSilent` (D5a mutes on the
    receiver). A later item that needs another option in the game adds a field to `CoopSettings`.
  - **Server only:** `StoryGatesEnabled`, `StoryGatePlayers`, `RescueEscalation` (the server sends the window with
    `PlayerDowned`), `BuddyBreathingEfficiency` (the server scales the oxygen).
- the saved player fields `downedUntil`, `downsSinceRest`, `lastDownedAt` (T1) and `heardGoals` (D5b), with one
  `SaveLoadRoundTrip` test and one check whether `SaveDataUpgrades` needs a step (they're additive);
  - On the server `Player` and in `PersistedPlayerData` (`PlayerData.json`): `double? DownedUntil`, `int DownsSinceRest`,
    `double? LastDownedAt`, `HeardGoals` (`ThreadSafeSet<string>`, saved as a `HashSet<string>`).
  - Times are seconds of `TimeService.ActiveTime`: it is saved (`RealTimeElapsed`), stops while the server sleeps with
    nobody online, and doesn't jump on sleep or time skips. Null means not downed / never downed. An absolute
    `DownedUntil` doesn't pause while only the downed player is offline: T1 must shift it on rejoin (or keep the
    remaining time) to get "paused while that player is offline".
  - No upgrade step: a save without the fields loads with null/0/empty (`PlayerDataSaveLoadTest`).
- an `Interfered` flag on the `PlayerStats` packet for D2, kept in memory on the server (not saved).
  - `Player.Interfered` on the server, set by `PlayerStatsProcessor` and relayed with the stats. The game sends false
    until D2 (`PlayerStatsBroadcaster`).

**A2: Trial merge of #2859 (XS).** Merge PR #2859 into a throwaway branch from `coop` without building, and list the
conflicts with this spec's planned edits to `RemotePlayer`, `AnimationController` and the escape pod. Record the list
in R1b. **Done 2026-11-02:** no textual conflicts; the coupling and the decision are in R1b ("A2 trial merge").

**New save-format tags:** `EntityMetadata` uses up to 96 (S1 = 92, S5b = 93, S10 = 94, P1 `CuddlefishMetadata` = 95,
B3 `PowerSourceMetadata` = 96, both taken). This spec reserves **97–99** for later features. Any new entity or
metadata type needs a `SaveLoadRoundTrip` test.

**Options this spec adds** (defaults follow the decisions in §1):

| Option | Default | Item |
|---|---|---|
| `StoryGatesEnabled` | true | G0 |
| `StoryGatePlayers` | `""` (all saved players) | G0 |
| `RescueWindowSeconds` | 60 (0 = off) | T1 |
| `RescueEscalation` | true | T1 |
| `BuddyBreathingEfficiency` | 0.5 (receiver gets half of what the donor pays) | T2 |
| `PartnerSignalInterference` | true | D2 |
| `SignalInterferenceDepth` | 300 (m) | D2 |
| `PartnerDiscoveriesSilent` | true | D5a |
| `CyclopsAlertRange` | 500 (m, 0 = off) | T6 |

Client settings: partner signal Off / Faint / Always (F1; "Always" also ignores D2), name tag range (F1).

---

## 5. Story gates (shared story moments)

### G0: Gate foundation, the roster and the solo lock — done 2026-11-02 (branch `feat/2-g0-g4-story-gates`)

**Goal:**
- A major beat starts only when both players are there and have each confirmed it.
- If one player is offline, the beat is locked and the game says why.
- Solo play stays possible for everything else.

**Today:**
- There is no gate.
- Story goals are world-wide: `StoryGoal_Execute_Patch` → server `StoryGoalExecutedProcessor` (stores the goal in
  `CompletedGoals`, relays it) → the partner runs `StoryGoal.Execute`, which fires every goal listener on the partner's
  game wherever they are (`game:Story/StoryGoalManager.cs:69-92`).
- **Template to copy:** `Nitrox.Server.Subnautica/Models/GameLogic/SleepManager.cs:22-49`. It keeps a ready set, broadcasts
  status, resets on disconnect, and shows its client message through `Log.InGame` (`SleepStatusUpdateProcessor.cs:15`).

**Design:**
- **Server `StoryGateService`** keeps ready sets per gate kind.
  - The roster comes from the new option `StoryGatePlayers = "Name1,Name2"` (comma-separated). If it's empty, all saved
    players count, but bot/test players would inflate that, so prefer the explicit list.
  - **Option `StoryGatesEnabled`** (default true for us).
- **Packets:**
  - `StoryGateReady(kind, ready)`: client → server.
  - `StoryGateStatus(kind, readyNames, missingNames, locked)`: server → all.
  - `StoryGateStart(kind)`: server → all.
- **Client pattern:**
  - Each gate is a Prefix that returns false and sends "ready".
  - On `StoryGateStart`, the client re-invokes the original method with a skip flag. The `skipPrefix` pattern already
    exists in `NitroxPatcher/Patches/Dynamic/Incubator_OnHandClick_Patch.cs:18-54`.
  - For click gates, the click itself proves presence, because the game only accepts clicks within range.
- **Ready is cleared** when the player leaves the area (where the game has an area exit), disconnects, or after a timeout.
- **Locked:** if someone on the roster is offline, the server answers `locked` and the client shows "Waiting for <name> to
  come online".
- **Admin command `storygate release <kind>`:** an escape hatch if one partner stops playing for good.
- **Time is not frozen** while solo. It drives day/night and every schedule, and shifting the Aurora and Sunbeam
  schedules is risky (`StoryManager.cs:119-124`). The Aurora explosion can happen solo; it's a world event, not a
  shared-moment beat.
- **Radio gate (decided):** block playing the `RadioSunbeam4` radio message while solo, so the Sunbeam countdown
  (2400 s, started by the radio, `game:StoryGoalCustomEventHandler.cs:63,122-126`) can't start without the partner.
  - Hook: the radio click goes through `Radio_PlayRadioMessage_Patch`. Answer "locked" with the absent partner's name.
  - It's a lock only, with no "both confirm" step: the message plays normally once both are online.

**Tests:**
- **L1:** the gate state machine as a plain class: ready set, roster parsing, locked logic, timeouts.
- **L2** (`ServerHarness` + 2 `FakePlayer`s):
  - both ready → `StoryGateStart` reaches both;
  - one ready → status 1/2 reaches both;
  - a disconnect clears ready;
  - solo with a roster → locked, naming the absent player;
  - option off → immediate start;
  - admin release works.

**Done 2026-11-02** (branch `feat/2-g0-g4-story-gates`, with G4):
- **Server:** `Models/GameLogic/StoryGates/`. `StoryGateState` is the state machine without networking (ready per gate
  and player with its time, release flag, `Evaluate` → `NONE`/`LOCKED`/`WAITING`/`START`); `StoryGateService` wraps it
  (lock, `ISessionCleaner`, sends status and start); `StoryGateRules` holds one rule per gate. `StoryGateReadyProcessor`
  feeds it. A status is only sent when it differs from the last one for that gate, so renewals don't flood.
- **Options** (`server.cfg`, server only): `StoryGatesEnabled` (default true; false = every gate starts as soon as one
  player asks) and `StoryGatePlayers` (default `""` = every saved player; recommended: the two names, e.g.
  `"Alice,Bob"`, so a test or guest player doesn't lock the story). Both are read at each ask, so `config` changes take
  effect without a restart (H: not tried).
- **Roster:** `StoryGatePlayers` split at commas, trimmed, case-insensitive; empty means every saved player
  (`PlayerManager.GetAllPlayers`, which includes the players loaded from `PlayerData.json`). A name on the roster that
  never joined counts as offline, so a typo shows up as "Waiting for *typo* to come online".
- **Rules** (`StoryGateRule`): every rule first needs the whole roster online (else `LOCKED`, naming who is offline).
  `ONLINE_ONLY` then starts at once (the radio lock). `ALL_READY`: every roster player sends ready within the timeout.
  `ONE_READY_ALL_PRESENT`: one player asks, every roster player must be inside the gate's `StoryGateArea` (a box, checked
  against the server's positions from `PlayerMovement`). A ready is dropped when it expires, its player leaves the
  gate's area, or disconnects. Players who aren't on the roster may ask, but are never waited for.
- **Option off:** every ready answers with `StoryGateStart` at once, so the game needs no copy of the option.
- **Admin:** `storygate status` (roster, who is online, each gate's rule and what it waits for) and
  `storygate release <kind>` (starts a waiting gate now, otherwise lets its next ask through; used up by that start, kept
  in memory only). For good, set `StoryGatePlayers` to one name or `StoryGatesEnabled=false`.
- **Game side:** `NitroxClient/GameLogic/StoryGates.cs` holds at most one moment per gate, sends ready (renewed at most
  once a second while an attempt goes on), shows the status through `Log.InGame` (shown again after 4 s if the player
  keeps trying) and runs the held moment on `StoryGateStart` with `IsPassing(kind)` true. A game that holds nothing
  ignores the start. Texts in en/de: `Nitrox_StoryGateOffline`, `..WaitingFor`, `..PartnerReady`, `..DriveCoreWait`,
  `..DriveCoreJoin`.
- **Radio lock:** `Radio_PlayRadioMessage_Patch` holds `Radio.PlayRadioMessage` while `pendingRadioMessages[0]` is
  `RadioSunbeam4` (compared like the game, ignoring case). Verified in `game:Radio.cs` and
  `game:Story/StoryGoalManager.cs:116-130`: the click only schedules `PlayRadioMessage`, and only
  `ExecutePendingRadioMessage` takes the message from the queue and completes `OnPlayRadioSunbeam4`; held, nothing is
  taken (also not from the server's queue, since `RadioPlayPendingMessage` isn't sent), so the message stays playable.
  `OnHandClick` already hid the HUD icon, so the patch pulses the pending messages to show it again. The partner's
  `RadioPlayPendingMessageProcessor` calls `ExecutePendingRadioMessage` directly and isn't gated. The admin `sunbeam`
  command and the `sunbeamcountdownstart` console command aren't gated either.

**API for G1–G3:**
1. Pick the gate's line in `StoryGateRules.For` (rule, ready timeout, area). The kinds already exist: `DISABLE_GUN`,
   `ROCKET_LAUNCH`, `SEA_EMPEROR`, `HATCHING`, `CURE` (all `ALL_READY`, 2 min, no area until their item sets one; G2's
   "aboard" is an area). New kinds are appended to `StoryGateKind` (it's sent over the network).
2. In the gate's Prefix: `if (!Resolve<StoryGates>().IsPassing(kind)) { Resolve<StoryGates>().Hold(kind, () => __instance.Method(args)); return false; }`.
   The re-run goes through the same Prefix, so whatever the patch did before (lock requests, packets) still happens once.
3. Where the game has an area exit (G1: `OnTerminalAreaExit`), call `Resolve<StoryGates>().Cancel(kind)`.
4. Gate-specific texts: add a case in `StoryGates.FormatStatus` and keys in en/de; otherwise the generic texts apply.
5. Tests: an L2 test of the gate's rule like `StoryGateTest`, and the item's scenario.

**Verified:** L1 `StoryGateStateTest` (roster parsing, ready set, lock, presence, timeout and renewal, area exit,
disconnect, release used up once, empty roster) and `StoryGatesTest` (each player's text). L2 `StoryGateTest`: one
ready → status to both, both ready → start to both, renewals unanswered, disconnect clears the ready and tells the
other, solo with a roster → locked naming the absent player until they're online, drive core presence, option off,
admin release (now and next ask). All six L2 tests fail with `StoryGateReadyProcessor` removed. Windowless:
`G4-DriveCoreTogether.ps1` (radio part below in G4).

### G1: Disabling the gun — done 2026-11-03 (branch `feat/4-g1-g2-gun-rocket`)
- **Gate:** a Prefix on `PrecursorDisableGunTerminal.OnHandClick` (`game:` 110-135), **only when `playerCured`**. The
  "access denied" path for an uncured player stays ungated. Clear ready on `OnTerminalAreaExit` (`game:` 191).
- **Why a hold is needed:** once `gunDisabled` is true, the terminal never opens again (`game:` 178). Without the gate, the
  second player can never use it.
- **Already in place:** our S3 patch syncs `gunDisabled`.
- **Tests:**
  - L2: the gate flow.
  - L3: both teleport to the terminal and use it; both cinematics start together; both have `gunDisabled`.
- **Size:** S.

**Done 2026-11-03** (branch `feat/4-g1-g2-gun-rocket`, with G2):
- **Rule: `ALL_READY`, no area** (`StoryGateRules.For`). Each player clicks their own terminal, so each game holds its
  own click and plays its own cinematic on `StoryGateStart`. `ONE_READY_ALL_PRESENT` was rejected: a game that holds
  nothing ignores the start, so the partner would get no cinematic. No server box is needed: the game only takes the
  click while the player is inside `PrecursorDisableGunTerminalArea` (`opened`, `game:PrecursorDisableGunTerminal.cs:112`,
  set by `OnTerminalAreaEnter`), and leaving it withdraws the click on the game side.
- **Hook:** `PrecursorDisableGunTerminal_OnHandClick_Patch` Prefix. It only holds a click the game would act on as
  cured: `playerCured && opened && usingPlayer == null && cinematicModeCount <= 0` (the same checks as `game:` 112-116).
  Everything else, including the uncured "access denied" click, runs as before. On start the held click runs again
  (`IsPassing`). `PrecursorDisableGunTerminal_OnTerminalAreaExit_Patch` calls `Cancel(DISABLE_GUN)` on every exit,
  not only in the game's `!gunDisabled` branch.
- **Both end with the gun disabled:** each game's `OnPlayerCinematicModeEnd` calls `DisableGun` →
  `gunDeactivate.Trigger()`. The second trigger is a no-op: `StoryGoalScheduler_Schedule_Patch` drops a goal that is
  already scheduled or complete (read in `game:Story/StoryGoal.cs:14-17`, `StoryGoalManager.cs:69-71`). S3's sync of
  the goal still sets `gunDisabled` on the partner.
- **Texts (en/de):** `Nitrox_StoryGateGunWait` ("Waiting for *name* to use the terminal too") and
  `Nitrox_StoryGateGunJoin` ("*name* is at the gun terminal: use it together to disable the gun").
- **Findings:** both cinematics started 0.2 s after the second click on both games (windowless). The terminal area's
  trigger sits at (361.9, -69.7, 1082.4); teleporting in and out fires it (enter and exit).
- **Not covered / (H):** a cured player whose partner isn't cured waits for good: the partner's click is the "access
  denied" path, which isn't held and sends no ready. That's story-correct (the gun only goes down for a cured player),
  and the partner's cure already reaches both games through the synced goal. The admin `storygate release disable_gun`
  is the way out. Not checked windowed (the message on screen, the partner's body in the animation, which comes with
  R1b).
- **Verified:** see G2.

### G2: Rocket launch together — done 2026-11-03 (branch `feat/4-g1-g2-gun-rocket`)
- **Gate:** a Prefix on `LaunchRocket.OnHandClick` (`game:` 352), *before* `SetLaunchStarted`.
  - Don't gate inside our transpiled `BroadcastRocketLaunch`: `launchStarted` is already true there, and
    `NitroxClient/GameLogic/Rockets.cs:38-41` returns early, so the first player to click would never launch.
- **Today:** `RocketLaunch` has no server processor, so it's just relayed (`DefaultServerPacketProcessor.cs:53`). A partner
  who isn't aboard (more than 5.55 m from the `AtmosphereVolume`, underwater, or in a sub, `Rockets.cs:53-58`) is left
  behind while the other player watches the credits.
- **Design:** "ready" = clicked launch while aboard. The server checks aboard from the player's position. Add a real
  `RocketLaunch` processor so it's no longer relayed before everyone is ready.
- **Note:** the transpiler instruction count in `PatchesTranspilerTest` would change if the gate went into the transpiler; it went into a Prefix, so it stays -8.
- **See [MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m)** (2026-11-02): rocket reports are
  merged on the server, and a launch for a rocket that isn't loaded is ignored instead of throwing.
- **Tests:**
  - L2: no relay before both are ready; aboard check from positions.
  - L3: both aboard, both get `launchStarted`. Needs a fixture with a built rocket.
- **Size:** S–M.

**Done 2026-11-03** (branch `feat/4-g1-g2-gun-rocket`, with G1):
- **Rule: `ALL_READY` plus the rocket's cockpit as the area**, not `ONE_READY_ALL_PRESENT`. Each player presses launch
  aboard, and each game launches its own player from its own held click. The partner no longer depends on the relayed
  `RocketLaunch` and its 5.55 m check in `Rockets.RocketLaunch`, which is the "left behind" failure itself. The area
  makes "ready" mean "aboard": a click only counts while the server's position of its player is in the cockpit box,
  so a player who presses launch and climbs down again isn't launched later from wherever they stand.
- **The area moves with the rocket:** `StoryGateService` adds `StoryGateRules.RocketCockpit(position, rotation)` of the
  server's `RocketBase` vehicle entity to the rule at each evaluation (the most built rocket if there are several, (H)).
  Without a rocket entity the rule stays plain `ALL_READY`. Offset measured in game: rocket at (-60.0, -0.05, 404.85),
  no rotation, its `AtmosphereVolume` at (-60.0, 35.1, 404.9), the launch lever at (-60.2, 38.8, 404.8), so the
  cockpit is 35.2 m straight up; the box is ±7 m across and ±6 m up and down. The server's record of the rocket
  matched the game's position (-60.0, -0.05, 404.85): the finished rocket is kinematic and doesn't drift.
- **Hook:** a Prefix on `LaunchRocket.OnHandClick`, in the existing `LaunchRocket_OnHandClick_Patch` next to its
  transpiler (unchanged, the delta in `PatchesTranspilerTest` stays -8). It only holds a click that would launch:
  `IsRocketReady() && !launchStarted && (gunDisabled || forcedRocketReady)` (`game:LaunchRocket.cs:352-357`); the gun
  warning and a rocket that isn't ready behave as before. On start the held click runs again; a player who isn't aboard
  any more (`Rockets.IsAboard`, the old check moved into its own method) stays behind instead of starting a launch
  without them.
- **Server `RocketLaunchProcessor`:** relays `RocketLaunch` only once the `ROCKET_LAUNCH` gate has started since the
  server started (or the gates are off); otherwise it's dropped with a warning. `StoryGateService.HasStarted` remembers
  each gate's start in memory (a launch can't be taken back). The partner's game ignores the relayed launch, since it
  already launched (`launchStarted`).
- **Texts (en/de):** `Nitrox_StoryGateRocketWait` ("Waiting for *name* to board the cockpit and press launch") and
  `Nitrox_StoryGateRocketJoin` ("*name* is ready for launch: board the rocket's cockpit and press launch too").
- **Fixture, windowless:** `spawn rocketbase` (synced as a vehicle by `NitroxConsole.SpawnVehicle`), the platform builds
  itself, then four times the real `RocketConstructor.StartRocketConstruction` with `nocost` (the synced path; with
  `Rocket.timeToConstruct` set to 2 s on the builder's game). The partner's game builds the stages from the rocket's
  metadata. `forcerocketready` on both games stands in for the preflight checks. About 2 min.
- **Not covered / (H):** the preflight checks weren't driven (`forcerocketready`), and neither the launch cinematic's
  end nor the credits were watched (the games are stopped seconds after the launch). Two rockets in one world: the
  most built one counts. Not checked windowed (the message on screen).
- **Verified (G1 + G2):** L1 `StoryGatesTest` (the gun's and the rocket's texts). L2 `GunAndRocketGateTest`: gun
  gate waits for both clicks and a withdrawn click doesn't count; a `RocketLaunch` isn't relayed before the gate
  starts; both clicks aboard start it, then the launch is relayed; a click from below the cockpit doesn't count and a
  click whose player climbed down is dropped (positions); gates off relays at once; the cockpit box. Windowless
  `tools/scenarios/G1-GunAndRocketTogether.ps1` PASS (29 checks): Alice's terminal click is held (no cinematic, gun
  active, server `WAITING ... waiting for Bob`), walking out withdraws it, her second click waits again; Bob's click
  starts both cinematics 0.2–0.3 s after it on both games, both end with `gunDisabled` and `Goal_Disable_Gun`; the
  rocket is built on both games, Alice's launch in the cockpit is held on both (server `ROCKET_LAUNCH ... in the rocket
  cockpit ... waiting for Bob`) while Bob stands on the platform 35 m below, Bob comes aboard and presses launch and
  both games start the launch 0.2 s later, both in the launch cinematic. **Negative control** (the two terminal
  patches, the launch Prefix and the server processor as on `coop`): 6 checks fail, 4 in G1 (Alice's cinematic starts
  alone at her click, the server waits for nobody, twice) and 2 in G2 (Alice launches alone while Bob is below and
  stays behind, the server waits for nobody). The later "both started" checks pass there too, because each player's
  own click still runs the game's own code; they aren't the discriminating ones. L2 under the same build:
  `RocketLaunch_IsNotRelayed_BeforeTheGateStarts` fails (the default processor relays it).

### G3: Sea Emperor, hatching and the cure — 3a and 3b done 2026-11-03 (branch `feat/4-g3-sea-emperor`); 3c done 2026-11-03 (branch `feat/4-g3c-cure`), verified windowed

Three beats. Size L in total. Planned as below; what was built and found follows.
- **See [MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m)** (2026-11-02): babies of the server
  now swim to the mother in the partner's game, teleported babies leave the server, the incubator metadata applies once.

- **3a, meeting the Emperor:** gate `PrecursorAquariumPlatformTrigger.OnTriggerEnter` (`game:` 46) until both players are
  inside the platform volume, then start the same animator state on both. The trigger won't fire again while a player
  stays inside, so the start drives the platform directly. The gate must not rely on the partner's game having played
  the `Emperor_Telepathic_Contact1-3` lines (D5a: "own firsts").
- **3b, hatching:** `Incubator.OnHandClick` (`game:` 126), in the existing patch before its lock request. Only the player
  carrying the enzymes hatches; the partner confirms by clicking the incubator; the hatching music plays for both.
- **3c, the cure:** `EnzymeBall.OnHandClick` (`game:` 85-108): both click a ball, then both cures start together, each with
  their own cinematic. The offline-partner part is FIX_SPEC S12 (done 2026-11-02).

**Fixture (read in game windowless 2026-11-03, game 83031):** no story goal is needed. The game's own teleport spots
reach everything: `warp aquarium` (320, -1466, -436) lies inside the platform's trigger (teleporting there fires it),
`warp incubator` (278, -1611, -371), `warp antechamber` (335, -1444, -470) is above the platform. The incubator is
powered with `item precursorioncrystal` and a click on its `CrystalTerminal`, hatched with `item hatchingenzymes`.
Without the no-oxygen cheat a player drowns down there within a minute (seen). Recipe in
`tools/scenarios/G3-SeaEmperorTogether.ps1`.

**3a built:**
- **The trigger:** a `BoxCollider` 50 x 15 x 70 m centred at (315.89, -1470.5, -438.566), turned 151 degrees about the
  vertical (read with the bridge; its axis-aligned `Collider.bounds` are far larger, x 277..355, z -481..-396, so the
  rotation matters: a point inside those bounds was outside the box by `BoxCollider.ClosestPoint`). `StoryGateArea` got an
  optional `YawDegrees` (0 = as before) and `StoryGateArea.Box(name, center, size, yaw)`; the rule is
  `StoryGateRules.AquariumPlatform`, checked against the measured points in L1. The trigger animates two animators
  (the Emperor `Leviathan_prison_rig`, `AlwaysAnimate`, and the moving platform) with the bool `at_platform`.
- **Rule:** `SEA_EMPEROR` = `ONE_READY_ALL_PRESENT` in the platform box, ready expiry 5 s.
- **Game side:** `PrecursorAquariumPlatformTrigger_OnTriggerEnter_Patch` lets through what the game wouldn't start anyway
  (already triggered, a trigger collider, not the local player) and, once the Emperor's first words are complete
  (`Precursor_Prison_Aquarium_EmperorLog1` = `SeaEmperor.onDialog1Goal.key`, read in game), everything: the meeting has
  happened (e.g. released for one player) and the platform plays as in single player. Otherwise it adds
  `SeaEmperorPlatformGate` to the trigger and returns false. That component checks twice a second whether the local
  player is inside the trigger's (turned) box: inside, it renews the ready (`StoryGates.Hold` with the new optional
  `repeatStatus: false`, so a player standing still isn't shown the status every 4 s); outside, it withdraws it. The
  renewal is needed because the server checks positions it got from `PlayerMovement`, which can arrive after the ready;
  a ready from a player the server still sees outside is dropped. On start, each game that holds runs
  `SeaEmperorPlatformGate.StartPlatform`, the body of `OnTriggerEnter` (`triggered`, `at_platform` on the animators,
  walls after 20 s, end after 34 s). A game whose trigger hadn't fired yet when the start came asks again when it fires,
  and the server starts it again at once (the other game holds nothing then and ignores it).
- **Texts** (en/de): `Nitrox_StoryGateSeaEmperorWait` "Waiting for *name* to join you on the platform…",
  `..SeaEmperorJoin` "*name* is waiting for you on the aquarium platform".
- **Findings:** the Emperor's animation events do fire in windowless games (its animator is `AlwaysAnimate`): the dialog
  goal completed about 27 s after the trigger. **Today (before G3):** the first player on the platform starts the
  Emperor alone, and the partner's game plays the Emperor's words wherever the partner is (Bob heard
  `Precursor_Prison_Aquarium_EmperorLog1` at the escape pod): the goal is relayed and the PDA line plays. With the gate
  both are on the platform when it plays. While held, the invisible walls (`precursor_prison_walls`) stay as they are
  before the Emperor comes.

**3b built:**
- **Rule:** `HATCHING` keeps `ALL_READY` (2 min, no area): the click proves presence. Either player may click first.
- **Game side:** `Incubator_OnHandClick_Patch` holds every click on an incubator the game would hatch now (powered, not
  hatched). On start, the player carrying the enzymes goes on as before (lock request, `IncubatorMetadata`, the game's
  own `OnHandClick` with its soundscape and music); a player without enzymes (the partner who confirmed) waits up to 20 s
  for the hatch to arrive through `IncubatorMetadataProcessor` and then plays the hatching soundscape at the incubator and
  the hatching music, which the game plays only for the clicker (`game:Incubator.cs` 140-141) and Nitrox doesn't relay
  (`hatch_music` and `hatch_eggs` are not whitelisted). If both carried enzymes, the one who loses the lock hears it the
  same way.
- **Texts:** `Nitrox_StoryGateHatchingWait` "Waiting for *name* to use the incubator too…", `..HatchingJoin` "*name* is
  ready to hatch the eggs: use the incubator too".
- **Bridge:** `Utils_PlayFMODAsset_Patch` records the 2D one-shots (`Utils.PlayFMODAsset(FMODAsset)`, which start their
  event themselves) in the bridge's `sounds` (Debug only), so the music is checkable.
- **Finding:** on the partner's game the hatch comes through `IncubatorMetadataProcessor`, which also calls
  `SetPowered(true)` again, so the partner hears the incubator's power-up sound a second time (seen; harmless, left).

**3c built** (branch `feat/4-g3c-cure`). Found first (bridge reads, windowless, and code): the partner's game never got a
cure ball, an existing Nitrox bug, now FIX_SPEC S17:
- Each game spawns its own cure balls: `DropEnzymes.SpawnCureBallAsync` instantiates the ball locally, without a Nitrox
  id; the partner sees none of the other game's balls (seen).
- The balls come from the babies after they visited their mother: `SeaEmperorBaby.SwimToMother` → `SeaEmperor.Update`
  (all 5 babies arrived, or 40 s) → `StartBabyInteraction` → each baby's cinematic → `OnCinematicModeEnd` →
  `SwimToTeleporter` sets `dropEnzymes.enabled` → `DropEnzymes.Update` every 7-13 s → the baby's `Burp_ball` animation →
  its animation events `SpawnCureBall`/`ReleaseCureBall`.
- On the partner's game the babies are the simulating game's networked copies, and `SeaEmperorBaby_Start_Patch` sent a
  baby to its mother only when it had no parent, but `DefaultWorldEntitySpawner` (57-59) parents every spawned world
  entity to its cell root. Seen on Bob's game: parent `CellRoot(Clone)`, `babyId` -1, no swim target,
  `DropEnzymes.enabled` false, `SeaEmperor.main.GetBabies()` empty. So the partner's babies never visited the mother and
  never dropped a ball, and the partner was cured only by the relayed `Infection_Progress5`, without the cure scene.

What was built:
- **The partner's babies** (S17): `SeaEmperorBaby_Start_Patch` skips only a baby in an egg (parent chain or an egg's
  `babyGO`), a temporary one and the game's own non-networked ones (`SeaEmperorBabiesSpawner`).
  `SeaEmperorBabies.SendCopyToMother` gives a copy the id of its egg (the egg whose attach point is nearest the spawn
  position, within 3 m; its index in `Incubator.eggs`, which the simulating game passes to `StartHatch`): the id picks
  the baby's place at the mother, its part of the visit and when it leaves. The five attach points are 5.4-16.4 m apart
  (read in game). While the partner's game still plays that egg's hatching (`HatchNow` invoked or the egg animation
  active) the copy stays hidden, since it sits in the same egg as the temporary baby a few seconds apart. It swims when
  that hatching ends, or as soon as the simulating game's baby left its egg (its poses show it swimming, over 1 m/s; in
  its egg it is kinematic and sends 0), which then ends the local hatching too (the temporary baby goes); at most 60 s.
  Then the visit, the leaving and the ball drops run in the partner's game; where the babies are still comes from the
  simulating game (`RemotelyControlled`), except during a baby's visit
  (`SeaEmperorBabyCinematicController_SetCinematicMode_Patch` turns the copy's `RemotelyControlled` off then: a still,
  kinematic baby sends its pose only every 2 s, and the copy would be put back to it every physics step). The visit
  ends with the partner's animation, or at the latest when the simulating game's baby swims away (after at least 10 s
  of visit; `SeaEmperorBabies.EndVisitWithSimulatingGame`).
- **Why the partner's chain follows the simulating game (windowed run, 2026-11-03):** the egg and baby animators cull
  completely (read in game: `CullCompletely`), so their animation events (hatch end, visit end, burp) fire only while
  that player looks at them. In the windowed run Bob faced away from the eggs: two of his five eggs were still hatching
  after 90 s, his copies waited the full 60 s and swam far behind Alice's babies, which had hatched, visited, left and
  teleported within about 100 s; the teleport then removed his copies before they had visited, so his game got no
  ball. Hence both links now also follow the simulating game. The burp stays an animation event: a partner who doesn't
  look at the leaving babies gets no balls from them, as in single player.
  `SeaEmperorBaby_Teleport_Patch`: a baby that teleports away at the end is destroyed on the server and in the other
  games (they play the teleport); before, the server kept all five.
- **The gate:** `EnzymeBall_OnHandClick_Patch` holds a click while the cure goal isn't complete (`playerCured`), rule
  `CURE` = `ALL_READY`, 2 min. `CureBallGate` (on the ball) withdraws the ready when the ball is gone or the player is
  more than 10 m from it; on the start each game runs `OnHandClick` on its own ball, if it is still there (else that
  player is cured by the partner's relayed goal, without the scene). Both cure scenes start together.
- **The relayed cure:** the first game to finish its cure scene completes `Infection_Progress5`, which is relayed and
  would zero the partner's infection while the partner's own scene still plays the infection fading.
  `StoryGoalExecutedClientProcessor` holds a relayed cure goal while this player's own cure cinematic plays
  (`CureBallGate.TryDeferRelayedCure`, at most 60 s) and drops it if the own scene completed the goal by then.
- **Offline partner** (S12): the cure is locked ("Waiting for *name* to come online"); `storygate release cure` lets the
  held click through, and the partner rejoins cured (S12).
- **Texts** (en/de): `Nitrox_StoryGateCureWait` "Waiting for *name* to take a cure ball too…", `..CureJoin` "*name* is
  ready for the cure: take a cure ball too".
- Windowless, the chain stops in both games at the animation events; the scenario calls them through the bridge on
  the simulating game only, so the partner's game has to follow by itself. The temporary babies the G3 run saw on Bob's
  game were that leftover; they go now when Alice's babies leave their eggs. A cure ball floats: it rose 0.4 m in 40 s.

**Tests:**
- L1: `StoryGateStateTest.AquariumPlatform_IsTheTurnedTriggerBox_AsMeasuredInGame` (the measured points, the
  antechamber outside, the box height), `Area_WithoutYaw_IsAxisAligned_TurnedMovesTheCorners`,
  `Rules_SeaEmperorNeedsBothOnThePlatform_HatchingIsAClick`, `Rules_CureIsAClickOnABall_InEachGame`;
  `StoryGatesTest.SeaEmperor_AndHatching_SayWhereAndWhat`, `Cure_AsksThePartnerToTakeABallToo`.
- L2 `StoryGateTest`: `SeaEmperor_StartsWhenBothAreOnThePlatform` (Alice on the platform, Bob in the antechamber →
  waiting for Bob; Bob on the platform and asks → start for both), `Hatching_WaitsUntilBothUsedTheIncubator_InAnyOrder`,
  `Cure_StartsWhenBothTookABall_ALonePlayerIsLockedUntilReleased` (one ball → status to both, the second → start to
  both; Bob gone → Alice's ball is locked naming Bob, `storygate release cure` → start).
- L3: windowless `tools/scenarios/G3-SeaEmperorTogether.ps1` **PASS (31 checks)**, 2026-11-03: Alice alone on the platform →
  her platform doesn't start, no `at_platform`, the server waits for Bob, after 28 s the Emperor's first words have
  played nowhere; Bob teleports onto the platform → both platforms start, `at_platform` on both Emperor animators, the
  dialog goal completes on both and Bob's game plays the line once, the walls drop on both; at the incubator Alice
  (enzymes) uses it alone → nothing hatches on either game, the enzymes stay, the server waits for Bob; Bob uses it → the
  eggs hatch on both, the enzymes are used up, both games play `hatch_music` (Bob once) and Bob's the `hatch_eggs`
  soundscape; then S12 in game: both infected, Bob quits, Alice takes a cure ball and is cured (`Infection_Progress5`,
  infection 0), after a restart Bob rejoins at infection 0 with the goal. **Negative control** (the trigger patch removed,
  `Incubator_OnHandClick_Patch` as on `coop`, `-SkipCure`): **14 of 26 checks fail** (the platform starts for Alice
  alone, no gate waits, the dialog completes on both games and plays on Bob's at the escape pod; Bob's own Emperor never
  gets `at_platform`, because his trigger restores itself as "done" from the relayed goal; the eggs hatch at Alice's
  click alone; Bob hears neither the music nor the soundscape). The first run failed one check: the line waited in Bob's
  PDA voice queue (the scenario now waits for it). The bridge `diff` shows the temporary babies on Bob's game as GHOSTs
  after the hatch (a windowless leftover, see 3c), not checked. **With 3c** (2026-11-03): **PASS (33 checks)**; the S12
  step now checks that Alice's cure waits, locked, while Bob is offline, then releases it.
- L3 3c: windowless `tools/scenarios/G3c-CureTogether.ps1` **PASS (33 checks)**, 2026-11-03, with only Alice's
  animation links driven (before the windowed run: PASS 32 and 30 with both games driven; earlier runs failed on the
  scenario itself: its infection check counted the cure scene's way out, it took the balls after their baby had
  teleported, and once a fish ate Alice's ball, so it now makes another). Alice carries the enzymes, so her game
  simulates the babies. On Bob's game each copy gets its egg's id (5 of 5 match Alice's) and is hidden while his game
  plays the hatching (5 of 5); when Alice's babies leave their eggs, his temporary babies go within 3 s and his copies
  show and swim to the mother (log: "its baby left the egg in the simulating game"); his Emperor starts the visit for all
  five at the same time as Alice's (21 s after the hatch end) and his copies play it by his own animation
  (`RemotelyControlled` off); when Alice's visit ends, his copies end theirs by themselves (all five within 5 s) and drop
  enzymes, one burps (`Burp_ball`), and his copies follow Alice's again (`RemotelyControlled` back on). Both infected, one ball each:
  Alice takes hers → no cure scene, still infected, the server waits for Bob; Bob takes his → both cure scenes play, both
  cured, neither game at infection 0 while its scene still played (In/Update), the relayed cure was held on both games
  (log). The babies teleport on Alice's game → gone on Bob's and on the server.
  **Negative control** (the S17 and gate code reverted to `integration/wave4`, run with the scenario before the two copy
  checks were added): **7 of 17 checks fail** and the run stops
  at the cure (Bob's copies get no ids, never swim, no visit, no enzymes, no burp, so Bob has no ball). An earlier
  negative run, whose scenario still ended the visit and made balls for babies that hadn't played it: **7 of 30 fail**,
  incl. the gate (Alice's cure starts at once, the server waits for nobody, Bob's game at infection 0 during his scene)
  and the server keeping all five teleported babies. **Negative control of the follow-the-simulating-game part**
  (`HasLeft` always false, i.e. the partner waits for its own animation events): **7 of 20 checks fail**, as in the
  windowed run: Bob's copies stay hidden and his temporary babies stay, his copies swim only after the 60 s, his visit
  never ends, no enzymes, no burp, no ball.
- L3 3c windowed (`-Natural`, the only windowed run, 2026-11-03, before the follow-the-simulating-game part): **11 of 21
  checks failed**. Bob's ids matched and his copies were hidden (5 of 5), but he faced away from the eggs: his hatching
  hadn't ended after 90 s (two eggs still hatching at the end), his copies gave up waiting after 60 s, and Alice's babies
  had hatched, visited, left, burped (Alice found a ball of her own) and teleported within about 100 s, which removed
  Bob's copies before they visited; Bob got no ball. (Some passes there were false: the visit check counted bridge
  errors; fixed.) This is what led to the follow part above.
- L3 3c windowed re-check (`-Natural`, 2026-11-03, on `integration/wave4` after the MultiNaughtica merge, so with
  the merged `SeaEmperorBaby_Start_Patch`): **PASS, 33 checks**.

**Not verified:** anything windowed: the Emperor's arrival on screen, the messages, the music heard. Two players
  reaching the platform in the same instant (each game holds, the first ask that finds both there starts both; code-read).
  A player who leaves the platform while held withdraws the ready (code-read; the L1 area tests cover the box). The real
  hand click on the incubator (the scenario uses the bridge's `use`, which calls `OnHandClick` as the local player).
  Two players both carrying enzymes (the lock loser hears the hatch through the metadata; code-read).
  **3c, not verified:** only through the scenario's checks, not looked at on screen: the
  real burps on the partner's game while he looks, how the copies look (shown when the simulating game's baby leaves
  its egg; the visit ended early by the simulating game's baby). The hatch and visit length windowed (the visit ended
  within about 100 s of the hatch on Alice's game; not timed further). The real
  hand click on a ball (the bridge's `use`). A player swimming away while held (the 10 m rule; code-read). A ball
  destroyed while held (code-read). The relayed cure arriving while the own scene is still In/Update (both scenes start
  and end together, so it arrived during the way out; the hold is code-read). The partner arriving after the hatch (the
  copies get the first free id; code-read). (H) A copy whose cell sleeps while it waits hidden stays hidden.
  (H) Alice's ball vanished once within seconds, likely eaten by one of the prison's infected peepers
  (`EnzymeBall.OnTriggerEnter` cures an infected creature and destroys the ball, game code); a held ball that is eaten
  withdraws the ready, so the player takes another.

### G4: Aurora drive core — done 2026-11-02 (branch `feat/2-g0-g4-story-gates`)
- **There's no single click.** Players weld many radiation leaks, and the last weld calls `LeakingRadiation.NotifyLeaksFixed`
  (`game:LeakingRadiation.cs:106-122`).
- **Today:** leak health is metadata, and the partner runs their own `NotifyLeaksFixed` through `LiveMixinManager.cs:146-153`.
  The beat needs no presence.
- **Rule (decided 2026-11-02):**
  - Gate only the **final** weld. When one leak is left, the welder doesn't finish it until both players are in the drive
    core room. The server knows positions (`PlayerMovementProcessor.cs:22`).
  - Message: "Wait for <name> to finish the repair together".
  - Hook: `Welder.Weld` (`game:` 38), or `LiveMixin.AddHealth` on a `LeakingRadiation` leak when it's the last one.
- **Goal key:** `leaksFixedGoal`, read it at runtime (H).
- **See [MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m)** (2026-11-02): a joiner's
  `radiationFixed` was set by one fixed leak (it skipped `leaksFixedGoal`); fixed, and stale leak health is dropped.
- **Tests:**
  - L2: the gate flow.
  - L3: a fixture after the explosion; the `fixleaks` console command (`game:LeakingRadiation.cs:130`) on all leaks but
    one; the last weld is held until B arrives.
- **Size:** M.

**Done 2026-11-02** (branch `feat/2-g0-g4-story-gates`, on G0):
- **Hook: `LiveMixin.AddHealth`**, in the existing `LiveMixin_AddHealth_Patch` Prefix, not `Welder.Weld`: `Weld` runs
  from an animation event (`Welder.OnToolUseAnim`), which windowless games don't fire, and `AddHealth` also catches the
  `fixleaks` console command. A heal is held when the target has a `RadiationLeak`, it is the only one of
  `LeakingRadiation.main.leaks` still leaking (the same count as `GetNumLeaks`, which decides in `NotifyLeaksFixed`
  whether the goal completes, `game:LeakingRadiation.cs:106-122`), and it would reach `maxHealth` with the same checks as
  `game:LiveMixin.cs:271-291` (alive or `canResurrect`). Held, `AddHealth` returns 0, so `Welder.Weld` uses no energy and
  shows no effect; welding below full health goes on as usual (the last leak sits at 90 % while it waits).
- **Rule:** `ONE_READY_ALL_PRESENT` with the area `StoryGateRules.DriveCoreRoom`. The welder's game renews the ready
  with each held heal (at most once a second, expiry 5 s), and each renewal re-checks the positions. So the leak seals
  when the partner arrives *while the welder keeps welding*; a welder who stopped welds once more.
- **On start** the welder's game runs the held heal again (`AddHealth(maxHealth)`): the leak seals, `NotifyLeaksFixed`
  completes the goal, and the patch's Postfix sends the leak's metadata; the partner's game seals it through
  `RadiationMetadataProcessor` → `LiveMixinManager.SyncRemoteHealth` → `AddHealth`, which runs its own
  `NotifyLeaksFixed`. **The remote path is never held** (`IsRemoteHealthChanging`): it applies what the server already
  accepted, and it can't complete the leak early because a held heal never sends a full-health metadata.
- **Findings (read in game, windowless):** the 11 leaks lie within x 849.9..881.5, y -16.0..2.7, z -7.7..18.9; the room
  box is that plus 6 m (x 844..888, y -22..9, z -14..25). The room is under water (`isUnderwater` true) and the game has
  no volume or biome of its own for it (`GetBiomeString` is `crashedShip` everywhere in the wreck). The leaks have
  `maxHealth` 100, `canResurrect` true, start at 0 and exist (with ids) before the explosion. `leaksFixedGoal.key` is
  **`AuroraRadiationFixed`**.
- **(H) left:** the box isn't checked against the room's walls: a player in a neighbouring corridor within 6 m of the
  box's edge counts as "in the room". If both players weld the last two leaks in the same instant, each game sees the
  other leak still leaking and neither is held; they're both in the room then anyway. The real welder (hold the
  button, `Welder.Weld`) wasn't driven; it reaches the same `AddHealth` (`Welder_Weld_Patch` swaps the call, then calls
  `AddHealth` itself for non-vehicles). Not checked windowed (the message on screen).
- **Verified:** windowless `tools/scenarios/G4-DriveCoreTogether.ps1` PASS (24 checks): Aurora exploded, 10 leaks healed
  and synced, Alice's heals on the last leak held at 90 % on both games with the goal incomplete while Bob is outside
  (server: `WAITING ... waiting for Bob`), Bob teleports in and the next heals seal it on both and complete
  `AuroraRadiationFixed` on both, the server stores it at 100; radio: `RadioSunbeam4` queued on both, Bob quits, Alice's
  `PlayRadioMessage` is held (message still queued, countdown not started, server `LOCKED ... waiting for Bob`), after
  both rejoin it plays and `OnPlayRadioSunbeam4` completes on both. **Negative control:** the same scenario with the two
  patches as on `coop` before G0 fails 9 checks (the last leak seals alone and completes the goal on both; the radio
  plays with Bob offline). The bridge `diff` reports every sealed leak as a METADATA difference because
  `RadiationMetadataExtractor` gives "now" as `FixRealTime` for a sealed leak; that's representation noise, so the
  scenario checks the server's record instead.

### Seeing each other in cinematics
Most of this is covered by R1b (adopting #2859). Story cinematics are first-person, so "together" means each player sees
their own cinematic **at the same moment**, which is what the gates do. The partner's body in the animation (e.g. at the
gun terminal) comes with R1b, where the object has a Nitrox entity. The enzyme ball has none (H).

---

## 6. Teamwork survival

### T1: Rescue window — done 2026-11-02 (branch `feat/3-t1-d3-rescue`)
**Goal:** at 0 health you go **down** instead of dying. Your partner has `RescueWindowSeconds` (default 60) to revive you:
- a **first aid kit** gives 50 health (`kFirstAidKitHealth`), after a 2 s hold;
- **holding the interact key** for 6 s gives about 20 health.

The window shrinks if you go down again soon (see **Price** below).

Oxygen keeps draining while down. Drowning, lava, heat and the Cyclops exploding still kill; a crashfish explosion or a
fire puts the player down like any other damage (decided 2026-11-03, §11).

**Today:**
- `LiveMixin.TakeDamage` sets health first (`game:LiveMixin.cs:214`), then calls `Kill` (`:259`). Kills during
  cinematics are put off and run later (`:257-265`, `:407-411`).
- `Kill` is also called directly: drowning (`game:Player.cs:2616-2621`), the Cyclops explosion
  (`CyclopsDestructionEvent.cs:131`), the `kill` command.
- `Player.OnKill` (`game:` 2110) disables camera and input, then runs `ResetPlayerOnDeath` after 5 s → `playerDeathEvent`
  → Nitrox's `PlayerDeathBroadcaster` (death beacon, `PlayerDeathEvent`). `KeepInventoryOnDeath` is handled by
  `Inventory_LoseItems_Patch`.
- The partner's body has an invincible `LiveMixin` and a trigger capsule on the Useable layer (`RemotePlayer.cs:422-430,516`).
  `GUIHand` can already target it within 2 m (`game:GUIHand.cs:85`, `Targeting.cs:77,139`).

**Design:**
- **One hook:** a Prefix on `LiveMixin.Kill` for `Player.main.liveMixin`.
  - It **lets the kill through** if the player is already downed, oxygen is about 0, `currentSub.subDestroyed` is true, the
    damage type is lava/heat (recommended), or the feature is off.
  - **Otherwise the player goes down:**
    - `health = 1`. It must stay above 0, or `SuffocationDie`'s `IsAlive()` check stops drowning from killing.
    - `invincible = true`, so other damage is ignored. `Kill` ignores invincibility, so the timer and drowning still work.
    - Input is locked as in `OnKill`, but the camera stays free.
    - `IsFreeToInteract` is blocked.
    - A pulsing suffocation-style fade, and a small countdown.
    - **Do not `FreezeStats`**: that would stop oxygen draining.
- **Server owns the timer:**
  - Packets: `PlayerDowned`, `PlayerReviveRequest(target, method, kitId?)`, `PlayerRevived(target, health)` (to all), and
    `PlayerRescueExpired(target)`.
  - It accepts a revive only from another player who isn't downed. The kit must be in the rescuer's inventory; the server
    removes it and sends `EntityDestroyed`.
  - If everyone is down, or nobody else is online, it expires at once.
  - On expiry the client turns off `invincible` and lets `Kill` through, so vanilla and Nitrox death run unchanged.
- **Partner UX:**
  - A "revive" action on the partner hand-target that T2 builds (no new component).
  - "Hold to revive" with the hand-target's hold progress: 6 s by hand, 2 s with a first aid kit in hand. Letting go or
    moving out of range resets the progress.
  - The server checks `PlayerReviveRequest` with T2's partner-interaction check, plus "target is downed".
  - The downed pose from the `player_death` animator trigger. **A0 probe (2026-11-02, windowless):**
    `AnimationController` doesn't override it: on B's copy of A's body the `Death` layer plays `quick_death`. But the
    clip plays **once** (about 1.2 s) and the layer goes back to its empty state; `player_death_drown` (`drown_death`,
    about 3.4 s), `_choke`, `_fire`, `_explosion` behave the same. So the trigger gives a collapse, not a held pose:
    hold the last frame on the downed body (e.g. `Animator.Play(state, deathLayer, 1f)` and keep re-applying it while
    downed, or stop that body's animator speed) and check the pose windowed (windowless bodies are
    `CullUpdateTransforms`: the state machine runs, the bones don't).
  - The downed player is heard (D1) and sends a distress call (D3).
- **Option `RescueWindowSeconds`:** 0 disables the feature. It's sent in `InitialPlayerSync`.

**Price (decided 2026-11-02, §2.2):**
- **Escalation** (option `RescueEscalation`): the server counts downs since the player last rested, in the player's saved
  record (`downsSinceRest`, `lastDownedAt`).
  - 1st down: the full window. 2nd: half (30 s). 3rd: no window; the kill goes through.
  - The count resets to 0 when a sleep completes with that player in bed (`SleepManager`), or after 15 min of real time
    without going down. The second reset matters early on: you can't sleep before the Aurora explodes
    (`game:Bed.cs:160`), and there's no bed before the first base.
  - The server sends the window length with `PlayerDowned`, so the client never decides it.
- **Revives take time in the open**: the hold times above. The rescuer can do nothing else while holding.
- **Death stays vanilla when the window runs out:** unsecured items drop where you died (`game:Inventory.cs:305-331`,
  `LoseItems` → `InternalDropItem`), so the partner can go and get them. Keep `KeepInventoryOnDeath` off. Check that those
  drops reach the partner and survive a restart (H).

**Decided (2026-11-02):**
- **Downed in a vehicle:** the pilot is ejected (`ToNormalMode`) next to the Seamoth or Prawn, so the partner can reach them.
  The Cyclops needs no ejection; a powered Cyclops is breathable.
- **Quitting while down:** you rejoin still down, with the remaining time.
  - The server keeps `downedUntil` in the player's saved record, so it survives a server restart.
  - It is cleared on revive or death, and the server's timer is paused while that player is offline.
- **Lava/heat kills** skip the downed state.

**Tests:**
- **L2:**
  - the timer expires;
  - a revive is only accepted from the partner;
  - the kit is removed for both;
  - everyone down → expires;
  - death clears the state;
  - escalation: the 2nd down gets 30 s, the 3rd no window; a completed sleep and 15 min without a down both reset it;
    the count survives a restart.
- **L3** (no-damage/no-oxygen cheats **off**):
  - lethal damage → downed;
  - B revives → A is up;
  - the timer runs out → death and beacon;
  - underwater, oxygen reaches 0 → death.
  - Hold to revive with the bridge's `hold <partnerId> 6` (added in A0); `use` only clicks once.

**Size:** L.

**Done (2026-11-02, branch `feat/3-t1-d3-rescue`, with D3):**
- **The kill hook:** a Prefix on `LiveMixin.Kill` (added to the existing `LiveMixin_Kill_Patch`) for `Player.main.liveMixin`
  asks `RescueWindow.TryGoDown`; the decision is `DownedRules.GoesDown` (pure). Kills go through when the player is
  already down (drowning, the timer), has less than 1 unit of air (`DownedRules.OUT_OF_AIR`; the game starts suffocating
  at exactly 0, `Utils.NearlyEqual` with a 0 operand is only true for 0), `currentSub.subDestroyed`, `DamageType.Heat`
  (what `TemperatureDamage` deals for hot water and lava contact), or `RescueWindowSeconds` is 0. Everything else goes
  down, `Explosive` (crashfish) and `Fire` (base fires, geysers) included: of the explosions only the Cyclops
  destruction kills outright (decided 2026-11-03: explosions and fire put you down, §11). **Heat while down:** `invincible` would ignore lava, so `LiveMixin_TakeDamage_Patch` turns
  heat damage on a downed local player into the kill.
- **Down:** health 1, `tempDamage` 0, `invincible`; a pilot is pushed out with `ToNormalMode` (fallback as
  `Vehicle.OnKill`, which also leaves the Cyclops helm); input locked as `Player.OnKill` does (PDA closed and ignored,
  quick slots ignored, `playerController.inputEnabled` false and `SetEnabled(false)`), the camera stays free; no
  `FreezeStats`. `Player.IsFreeToInteract` gets a Postfix (health 1 is alive, so it wasn't blocked by itself), which
  stops `GUIHand` targets, tools and held items. **Fade:** `Player.Update` → `SuffocationUpdate` writes overlay 0 every
  frame, so the pulse (0.35 to 0.75 over 2.5 s) is written in `LateUpdate` as `max(pulse, 1 - suffocationProgress)`.
  **Countdown:** `HandReticle` `Use` text, written every `Update` (`HandReticle.LateUpdate` clears its texts): "You're
  down · 42 s until a partner has to reach you" (en, de). **Air first (playtest 2026-11-05, fixed 2026-11-07):** a player
  who went down underwater drowned after 21 s while the countdown and the partner's distress text showed the 60 s window.
  The game now works out its air when it goes down (`DownedRules.AirSeconds`, the drain of `Player.GetOxygenPerBreath`:
  1/s, 1.5/s at depth class 2, 2/s at class 3, 1/s with a rebreather, none where it can breathe) and sends it with
  `PlayerDowned.AirSeconds`; the server passes it on (and what's left to a late joiner, not saved). Both countdowns show
  whichever runs out first, and the downed player's text says when it's the air: "You're down · 21 s of air left · a
  partner has to reach you before it runs out". The rules are unchanged: air still drains and drowning still kills.
- **Verified in the game code:** `SuffocationDie` kills only if `IsAlive` (health > 0, so health 1 lets drowning kill);
  `Kill` ignores `invincible` (only `TakeDamage` checks it); `TakeDamage` sets health before calling `Kill`, and a kill
  during a cinematic comes later from `ManagedUpdate` as `Kill()` (type `Normal`, also caught).
- **The server owns the window** (`RescueService`, a hosted service ticking every 0.25 s, plus `RescueRules`). The game
  can't decide the window in the Prefix (it doesn't know the escalation), so it always goes down and sends
  `PlayerDowned`; the server answers `PlayerDowned(player, window)` to everyone, or `PlayerRescueExpired` at once (3rd
  down, option 0, nobody else up). On `PlayerRescueExpired` the game turns `invincible` off and calls `Kill`: vanilla
  death and Nitrox's death beacon run unchanged. A game dying while down (drowned, lava) sends `PlayerRescueExpired`
  itself so the others stop showing the distress call; `PlayerDeathEvent` clears the window too. Safety nets in the game:
  no answer in 10 s, or 10 s past the window's end, and it dies.
- **Revive:** `ReviveAction` (priority 100) on T2's `PartnerHandTarget`: 6 s by hand → 20 health; 2 s when the rescuer
  **carries** a first aid kit → 50 health. **(H) answered, the spec changed here:** a first aid kit can't be held in
  hand: it isn't a hand item (`InventoryItem.isBindable` false, seen in game), so it never gets a quick slot and the game
  uses it from the inventory. Any kit in the rescuer's inventory counts. The server checks the pair with
  `PartnerInteractions` (`TargetMayBeDowned`, so a downed rescuer is refused), that the target is down and that the kit
  is a `FirstAidKit` `InventoryItemEntity` of the rescuer, destroys it and sends `EntityDestroyed` to everyone (the
  rescuer's game removes it from the inventory through `Pickupable.OnDestroy`), then `PlayerRevived(target, rescuer,
  health)`. **Priority:** revive outranks buddy breathing, so T2's "downed partner" branch is now unreachable (after a
  revive the partner is low on air and buddy breathing is offered); T3's give was already off for a downed partner.
- **Escalation** (`RescueEscalation`): `DownsSinceRest` counts downs that got a window or were refused by the
  escalation (not "nobody to help"); 1st full, 2nd half, 3rd none. Reset by a completed sleep (`SleepManager` keeps the
  sleepers from the start of the sleep and resets them after `SleepComplete`) or lazily at the next down when
  `LastDownedAt` is 15 min (of `ActiveTime`) ago. Admin command `rescue status` / `rescue rest <player>`.
- **Timer persistence:** `DownedUntil` stays a time of `ActiveTime`; every tick moves an offline downed player's
  `DownedUntil` on by the time that passed, so the window pauses while they're away and also across a restart (saved,
  and `ActiveTime` doesn't run while the server is down). On join the server sends the joiner every downed partner's
  window and, if the joiner quit while down, `PlayerDowned(joiner, left)` to everyone; the joiner's game goes down
  again. Nobody else up after the join, or the last player who is up leaves: the windows end, except while the server
  shuts down (`ApplicationStopping`), when everyone leaves in any order. **Verified for a restart** only with the downed
  player leaving first (L2); a restart with both online relies on that shutdown guard, which no test drives (the L2
  harness disconnects the players before it stops the host).
- **The downed body (partner's game):** `DownedPose` on the body triggers `player_death` and stops the animator
  (`speed` 0) once the `Death` layer's clip reaches normalized time 0.9 (if it was already left, `Play` at 0.9 first);
  revived: `speed` 1, the clip ends and the body gets up. `RemotePlayer.IsPoseLocked` (only `IsDowned` today) replaces
  the `UpdatePlayerAnimations = true` assignments, so #2859's cinematic lock folds into that test. **Deviation from A2:**
  `UpdatePosition` isn't skipped while down: the body must follow a pushed-out pilot and a moved body. Arm writes
  (`SetArmState`, R2b) aren't blocked: the animator is stopped, and the arms must be right after a revive. ~~The weak pain
  sound (`pain_no_tank_light`) plays from the body every 4 s through D1's `RemotePlayerSounds.PlayPain`.~~ Removed
  2026-12-11 (see D3, "Who is down, for each player"). The held light stays drawn (D6): nothing holsters it.
- **Tests:** L1 `RescueRulesTest`, `DownedRulesTest`; L2 `RescueWindowTest` (7 tests: the window runs out, revive only
  from a partner who can reach a downed target, the kit used up for everyone, nobody up / everyone down / the last one
  up leaves, death and "died while down", escalation 60/30/none with sleep and 15 min resets and the option off, paused
  while offline and kept across a restart when the downed player left first, with a late joiner told), all 7 fail without the three server processors.
  L3 windowless `tools/scenarios/T1-RescueWindow.ps1` **PASS (73 checks)**: 500 damage → down (alive, health 1,
  invincible, input locked, camera free, no interaction, fade 0.50, countdown, more damage ignored, air drains 42 → 39);
  Bob's game: downed partner, pose held (`quick_death` at 0.903, speed 0, still 2 s later), weak pain sound, distress
  marker; 3 s hold nothing, 6.5 s hold → 20 health, all unlocked, body moves, marker back; 2nd down 30 s window, kit →
  50 health, kit gone in Bob's game and on the server; 3rd down → death, respawn, death beacon; D3 at 400 m (below);
  window runs out → death and beacon; out of air while up → drowned without going down; down with 3 s of air →
  drowned before the window ended, server and Bob cleared. **Negative control:** the same scenario with the Prefix
  disabled FAILS (see Log).
- **Needs a windowed check:** how the fade and the countdown look, the held pose on screen (windowless bodies are
  `CullUpdateTransforms`), the pain sound's volume. **Not checked in game:** a downed pilot pushed out of a Seamoth or
  Prawn suit, a rejoin while down (L2 only), lava/heat while down, a sleep reset (L2 only), drops reaching the partner and
  surviving a restart after a death (vanilla `LoseItems`, still (H)).

### T2: Buddy breathing — done 2026-11-02 (branch `feat/1-t2-buddy-breathing`)
- **Today:**
  - `OxygenManager` (`game:` 11, 88, 104, 120) holds the lungs plus tanks.
  - The partner's oxygen arrives every 3 s in `PlayerStats` (`PlayerStatsBroadcaster.cs:9,33`).
- **Design:**
  - Hold interact on a partner whose oxygen is below about 30%, or who is downed. The donor needs a tank and keeps a
    reserve (stops at about 15 s of their own air).
  - Every 0.5 s: donor `RemoveOxygen(n)` → `OxygenShare(target, n)` → a **server processor** validates it, clamps it, and
    sends `n × BuddyBreathingEfficiency` **only to the target**. Without a processor, `DefaultServerPacketProcessor` would
    broadcast it.
  - The receiver calls `AddOxygen` with that amount.
  - Feel: the reticle progress bar plus a bubble sound from the remote player's emitter. No new HUD.
- **Build it once (T1 and T3 reuse it):**
  - **Partner hand-target:** one `IHandTarget` on the partner's body (`RemotePlayer.SetupBody`, `:404`) with pluggable
    actions (share air here, revive in T1, give in T3), the hold progress (`GameInput.GetButtonHeld` +
    `HandReticle.SetProgress`) and the reticle text. `GUIHand` can already target the body within 2 m
    (`game:GUIHand.cs:85`).
  - **Partner-interaction check on the server:** sender and target online, neither downed unless the action allows it,
    within about 2 m by the server's positions. `OxygenShare`, `PlayerReviveRequest` and `ItemGiveRequest` all use it.
- **Price (decided 2026-11-02, §2.2):** slow and lossy. With `BuddyBreathingEfficiency` 0.5 the donor pays 2 for every 1
  the receiver gets. Tune `n` in the L3 run so that buddy breathing *slows* drowning at depth without refilling: it buys
  time to reach air, it doesn't replace it. Without a Rebreather, deeper depth classes use 1.5× and 2× air
  (`game:Player.cs:2216-2237`), so tune at about 300 m.
- **Tests:**
  - L2: target-only delivery, the efficiency factor applied by the server, clamping, unknown target dropped.
  - L3: A's oxygen rises by about half of what B's falls.
- **Size:** S.
- **Done (2026-11-02):**
  - **Chosen `n` = 1 unit per 0.5 s** (`OxygenShare.MAX_AMOUNT`, the server's clamp per packet). Oxygen is in seconds of
    air at shallow depth; without a Rebreather a player uses 1/s down to 100 m, 1.5/s to 200 m and 2/s below
    (`Player.GetBreathPeriod`, `GetOxygenPerBreath`). The donor pays 2/s, the receiver gets 1/s at efficiency 0.5:
    below 200 m drowning is halved, in the shallows the receiver's air only holds. Measured windowless at 226 m:
    2.24/s alone, 0.91/s with a partner sharing.
  - The donor needs a tank (`OxygenManager.HasOxygenTank`) and stops at a reserve of 15 s of their own air at the
    current depth (at least 15 units). Offered when the partner's last `PlayerStats` shows less than 30 % air, or when
    they are down (`PartnerHandTarget.IsDowned`, set by T1). The reticle says why it can't share (no tank, reserve);
    its progress bar shows how much the donor can still give.
  - **Partner hand-target for T1 and T3:** `PartnerHandTarget` (`NitroxClient/GameLogic/Partner/`) on the body, added
    by one line in `RemotePlayer.SetupBody`. An action is a class deriving from `PartnerAction` (registered
    automatically): `IsAvailable(partner)`, `GetText`/`GetSubscript` (reticle lines), `OnHeld(partner, heldSeconds,
    deltaTime, out progress)` every frame the interact button stays held after a press on the body (return false to
    end the hold), `Priority` when several apply. A revive acts when `heldSeconds` reaches 6 s (2 s with a kit); a give
    acts on the first call. The hold resets when the button is released, the body isn't targeted for a frame, or the
    best action changes. Checked in game: `GUIHand` targets the body at 1.2 m in every frame of a bridge `hold`.
  - **Server check:** `PartnerInteractions.Check(sender, targetSessionId, rules, out target)` (`Models/GameLogic/`):
    both online, not the same player, neither downed unless `PartnerInteractionRules` allows it
    (`SenderMayBeDowned`, `TargetMayBeDowned`; "downed" = `DownedUntil` set), within `MAX_DISTANCE` = 4 m of each
    other's last reported position (the game's reach is 2 m from the camera; the server's positions lag and sit at the
    body's center). T1 adds "target is downed", T3 its item checks.
  - `OxygenShare(donor, target, amount)`: the server drops shares the check refuses, NaN or negative amounts, clamps to
    1 and sends `amount × BuddyBreathingEfficiency` (0 to 1) to the target alone, with the donor set by the server.
  - Feel: the player's breath bubbles (`event:/player/bubbles`) as a local one-shot, for the donor at the partner's body
    and for the receiver at their own; no new HUD.
  - Tests: L1 `PartnerInteractionsTest`; L2 `BuddyBreathingTest` (target alone, efficiency, clamp, refused shares, a
    downed target allowed and a downed donor refused), both L2 tests fail without the processor (default relay);
    windowless `tools/scenarios/T2-BuddyBreathing.ps1` PASS (21 checks), FAIL without the processor (the receiver got
    5 of 5).
  - Not checked: windowed (the reticle text and the bubbles heard); the hand target while a tool that overrides the
    hand is held (`PlayerTool.DoesOverrideHand`: no target, so no sharing then); a partner in a vehicle or the Cyclops.

### T3: Hand items over — done 2026-11-02 (branch `feat/2-t3-hand-items`)
- **Today:**
  - The partner's inventory already exists on both sides: `InventoryItemEntity` children of the `PlayerEntity`, mirrored
    into `RemotePlayer.Inventory` (`RemotePlayer.cs:96-98`).
  - A reparent to the local player already lands in the local inventory (`EntityReparentedProcessor`, `InventoryItemReparented`).
  - `ItemContainers.cs:33` deliberately sends nothing for remote-player containers.
  - The server's `EntityReparentedProcessor` checks neither ownership nor capacity.
- **Design:**
  - A "Give" action on T2's partner hand-target opens the vanilla two-panel transfer screen:
    `Inventory.main.SetUsedStorage(remote.Inventory)` + `PDA.Open(PDATab.Inventory)`, as the bioreactor does
    (`game:BaseBioReactor.cs:888-891`).
  - On the partner's container copy:
    - `isAllowedToRemove` = false, so nobody can take things;
    - `isAllowedToAdd` = false + send `ItemGiveRequest`, so nothing moves until the server agrees.
  - **Server checks:** T2's partner-interaction check, plus: the item's parent is the sender, it's an
    `InventoryItemEntity`, and it's not equipped.
  - **Server applies:** reparent, then `EntityReparented` to everyone. The receiving side uses S7's `AddFromRemote`.
  - Same id, never destroyed or respawned, so no dupes. A tool's battery (S8) moves with it (H).
  - Put away the held item first.
- **Tests:**
  - **L2 does most of it:** owner check, equipped items refused, late joiner sees the item under the receiver, both
    clients get the reparent, `SaveLoadRoundTrip`.
  - L3: give one item; both inventories are right; relog.
- **Size:** S (one-step) to M (with a capacity check on the receiving client).
- **Done (2026-11-02), size S:**
  - **Give** (`GiveItemAction`, priority -10, so buddy breathing wins when both apply; not offered while the partner is
    down): pressing interact on the partner sets the local copy of their inventory as the used storage and opens the
    PDA on the inventory tab, with the partner's body as the PDA's target (`BaseBioReactor.OnUse` does the same). Verified
    in game code: `PDA.Open` puts the held item away itself (`Inventory.ReturnHeld`) and closes when the target is
    gone; its range is raised to 3 m (`activeSqrDistance`). `uGUI_InventoryTab.OnClosePDA` clears the used storage.
    The panel is titled "Give to *name*" (the container's label, translated by the tab).
  - **How the add is intercepted:** the copy's `isAllowedToAdd`/`isAllowedToRemove` delegates. The game asks
    `AllowedToAdd(item, verbose: false)` to offer the click action (`Inventory.GetAllItemActions` → `Switch`) and
    `AllowedToAdd(item, verbose: true)` when it moves it (`IItemsContainer.AddItem`, from a click or a drag:
    `Inventory.AddOrSwap`, `uGUI_ItemsContainer.OnDrop`). Verbose false answers whether the item can be given; verbose
    true sends `ItemGiveRequest(item, target)` and returns false, so `AddItem` stops before it takes the item out of the
    source and nothing moves. `isAllowedToRemove` is false. Nitrox's own adds and removes on the copy (`UnsafeAdd`,
    `RemoveItem(forced: true)`) skip both delegates. The copy has no error sound, so the refusal is silent.
  - **Server** `ItemGiveRequestProcessor`: `PartnerInteractions.Check` (no downed player on either side, 4 m), then the
    item must be an `InventoryItemEntity` whose parent is the giver and not in the giver's `EquippedItems` (equipped
    items stay `InventoryItemEntity` children of the player; the slots are in `Player.EquippedItems`). It reparents
    the item to the target's player entity and sends `EntityReparented` to everyone. The giver's game moves the item
    into its copy of the target's inventory (`AddFromRemote` force-removes it from the local inventory), the target's
    game into its own. A refused request is only logged: nothing moved anywhere, so nothing needs undoing.
  - **Capacity: on the giver's game.** The server has no item sizes. `ItemsContainer.HasRoomFor` packs by tech type
    groups, not by position, so the copy gives the same answer as the partner's own inventory when it holds the same
    items. As built, the copy also held what the partner wears (only `PlayerMetadata` changes on equip), which was
    taken for a harmless "errs on no room"; with mid-game gear it filled the copy (fixed 2026-12-06, below). A race (the partner picks something up while the request travels) falls back to S7's warn-and-`UnsafeAdd`: an
    overfull inventory, no loss, no dupe. M (asking the receiving game first) wasn't needed for that.
  - Items given: same id, never destroyed or respawned; a tool's battery moves with the tool (server: child of the
    tool; game: child GameObject). Equipped items and items not in the inventory get "Take it off first" / nothing;
    no room: "*name* has no room for that" (en, de).
  - Tests: L2 `ItemGiveTest` (both games get the reparent, the battery rides along, a late joiner and a restart see the
    item under the receiver; refused: equipped, the partner's own item, a world item, an unknown item, out of range,
    self, unknown session, either player down); both tests fail without the processor (the default one only relays
    the request). Windowless `tools/scenarios/T3-HandItemsOver.ps1` PASS (37 checks): the hold opens the screen, a click
    and a drag move titanium and a flashlight with its battery, the equipped tank and taking an item back are refused,
    a restart keeps them with the receiver, no desync. Without the T3 code 21 of 37 fail (the moves happen only in the
    giver's game, the equipped tank included).
  - Not checked: windowed (the panel, its title and the messages on screen); a real mouse click and drag (the bridge
    calls the same game methods); the no-room refusal in game (code-read); a give while either player is in a vehicle
    or the Cyclops; Give isn't reachable while a tool that overrides the hand is held (as T2). The quick-slot binding
    of a given item isn't resent (`AddFromRemote` suppresses it): the giver's stale binding and the receiver's
    auto-binding are dropped at the next join. A refused give tells the giver nothing.
- **Fix 2026-12-06 (branch `fix/t3-give-worn-gear`): worn gear filled the give screen.** The two players reported,
  mid-game and wearing a lot of gear, that an item didn't move over or that the partner's side "is always full because
  of equipment".
  - **Reproduced** on a copy of their save (windowless, `dual-client.ps1 -Fixture`, both players' own inventories and
    gear). Player A's game showed player B's side with 25 items: B's 18 carried items plus the 7 B wears (rebreather,
    radiation suit and gloves, ultra glide fins, high capacity tank 3×3, compass, scanner room chip: 27 cells; sizes read
    with `TechData.GetItemSize`). 27 + 29 carried cells is more than 48, so `HasRoomFor` said no for any size, the game
    offered no move (`GetAllItemActions`: "Assign, Drop", no "Switch") and the click did nothing; no request was sent,
    as in their server logs. Their game logs show the same copy full at 19 to 24 items ("has no room ... adding it
    anyway"). The other way, B's copy of A (21 items, 6 worn) still had room for 1×1 (a titanium went through) but
    not for 2×2. Neither copy had stale items: their ids were exactly the server's children of the player.
  - **Second cause, in the save:** player A's entity carried `OxygenMetadata` instead of `PlayerMetadata`, so B's game
    didn't know what A wears at all (`RemotePlayer.Equipment` empty, A shown without gear). The player who joins first
    gets a transient lock on every global root entity nobody holds, their own player entity included
    (`EntitySimulation.AssignGlobalRootEntitiesAndGetData`; `SimulationOwnershipData.TryToAcquire` doesn't hand a held
    transient lock to a later joiner; code read, matches both runs). After a health change, `LiveMixin_TakeDamage_Patch` /
    `LiveMixin_AddHealth_Patch` send the metadata of a locked entity's GameObject, and
    `EntityMetadataManager.Extract(GameObject)` returns the first component with an extractor: on the player that is
    `Oxygen`, before `Player` (component list read in game). Seen in game: re-equipping put `PlayerMetadata` on the
    server, 5 damage to the first joiner replaced it with `OxygenMetadata 45`; damage to the other player changed nothing.
  - **Fix:** `RemotePlayer.WornItems`, a second container under the partner's body, holds the items their
    `PlayerMetadata.EquippedItems` lists; `RemotePlayer.Inventory` (the give screen's side and the room check) holds
    only what they carry. `ItemContainers.AddFromRemote`, through which every item reaches the copy (spawn, reparent),
    picks the container by id; a `PlayerMetadata` update moves items between the two. So the metadata may come before the
    items (a body spawned at join) or after them (an equip), and a given item the receiver puts on leaves the side. The
    server ignores any other metadata for a player entity (`EntityMetadataUpdateProcessor`) and rebuilds the joining
    player's `PlayerMetadata` from `Player.EquippedItems` (`JoiningManager`), which repairs saves like theirs.
  - **Verified:** L2 `PlayerWornItemsMetadataTest` (2 tests: oxygen for a player entity ignored and not relayed; a
    lost `PlayerMetadata` restored at join for the joiner, the players already there and later joiners), both fail
    without the server changes. Windowless `tools/scenarios/T3-GiveToGearedPartner.ps1` (Bob wears the same 7 pieces,
    gear + inventory 52 of 48 cells; a titanium clicked over, Bob's fins taken off, Alice's fins dragged over and put
    on, a restart, another titanium): PASS, 71 checks. On `coop` @ `2cc19c71` without the fix: FAIL, 26 of 39 (the copy
    holds 32 items instead of 25 and has no room, the click and the drag move nothing, so Bob never gets the fins to
    put on). `T3-HandItemsOver.ps1`: 36 of 37, the same one failing on `coop` without the fix (after the restart the
    given flashlight's battery reads 99.1 % in both games and 100 % on the server: it drains somewhere unrelated to this
    fix, follow-up). The copy of their save on the fixed build: each side lists exactly what the partner carries (18 and
    15 items, the worn ones in `WornItems`), room for 2×2 both ways, the server log shows the first joiner's lost worn
    items restored at join and his later oxygen updates ignored; gives both ways went through (a flare, a titanium and a
    2×2 creepvine piece that didn't fit before), no desync for them. `dotnet test`: 790 pass, 13 skipped.
  - Not verified: windowed (the panel on screen); a real mouse click and drag; the partner equipping while the give
    screen is open (the item should leave the panel, not checked); the client still sends the player's oxygen as
    metadata after a health change (now ignored by the server, not stopped at the source); the bridge `diff` still
    reports a METADATA mismatch for each player (it extracts the player's GameObject the same way, so the game side
    reads as oxygen).

### T4: Cyclops crew roles — done 2026-11-02 (branch `feat/1-t4-cyclops-crew`)
- **The game doesn't block it:**
  - No ability button checks piloting; they only check `currentSub`: sonar `game:CyclopsSonarButton.cs:71,95`, shield
    `CyclopsShieldButton.cs:47,64`, decoy `CyclopsDecoyLaunchButton.cs:46,69`, silent running
    `CyclopsSilentRunningAbilityButton.cs:39,56`, fire suppression `CyclopsFireSuppressionSystemButton.cs:54,76`, cameras
    `CyclopsExternalCamsButton.cs:28,45`.
  - The helm screen only fades for non-pilots.
- **Nitrox is the blocker:**
  - `CyclopsHelmHUDManager_Update_Patch.cs:15-22` forces the screen visible but stops non-pilots clicking it.
  - Shield, sonar and silent running are already synced as `CyclopsMetadata`. Decoy and fire suppression are synced as
    packets (`Cyclops.cs:36-72`).
  - Power use runs only on the client that simulates the sub, so it won't double.
- **Design:**
  - Let non-pilots click the helm screen.
  - Gate only engine, motor mode and horn behind `Player.main.isPiloting` (Prefixes).
  - The co-pilot stands behind the helm and runs abilities and cameras.
  - **First probe** (bridge or one game run): can a standing player reach the buttons?
    **A0 probe (2026-11-02, windowless + code): reach isn't the blocker.** Standing 0.8–2.5 m behind the pilot chair,
    the helm HUD is 1.4–3 m away. Its `uGUI_GraphicRaycaster` has `interactionDistance` 0 and no status delegate, so
    it's always enabled; `FPSInputModule`'s 3 m limit only applies to `uGUI_InputGroup` canvases (code). There
    `canvasGroup.interactable` is false and `hudActive` true: Nitrox's patch is the only block. Not shown: an actual
    click by a standing player with `currentSub` set (teleporting inside the sub clears `currentSub`; walk there with
    `input move` in T4's scenario).
- **Tests:**
  - L2: Cyclops state set by the player who isn't steering is stored and relayed.
  - L3: B toggles each ability and A sees it; power drains once.
- **Size:** S.
- **Done 2026-11-02** (branch `feat/1-t4-cyclops-crew`):
  - `CyclopsHelmHUDManager_Update_Patch`: the helm screen is interactable for everyone whose `currentSub` is the sub.
  - Prefixes: `CyclopsEngineChangeState.OnClick` only while `Player.main.isPiloting`, or under the
    `EntityMetadataUpdate` suppressor (`CyclopsMetadataProcessor.SetEngineState` applies the partner's engine change
    through `OnClick` on a passenger's game); it relays only when it ran. `OnMouseEnter` shows the engine hint only to
    the pilot. `CyclopsHornButton.OnPress` only for the pilot. Motor mode was already pilot-only
    (`CyclopsMotorModeButton_OnClick_Patch`, `hornObject`), unchanged.
  - `CyclopsSilentRunningAbilityButton.SilentRunningIteration` runs only in the game that holds a lock on the sub, like
    `ShieldIteration`.
  - `CyclopsDecoyLaunchButton_OnClick_Patch` took a `CyclopsHornButton` as `__instance` and relayed every click; it now
    takes the right type and relays only when a decoy left the tube.
  - Bridge `hold`: the hold starts on the frame after the command and its flags are computed on the first read, so
    `LeftHandButton` (updated from `BehaviourUpdateManager.Update`, before `UpdateBeforeInput`) sees the Down.
- **Findings (windowless, 2026-11-02):**
  - **`canvasGroup.interactable` was never the block.** The helm buttons are `EventTrigger` + `LeftHandButton`: the UI
    raycast hovers them, and `LeftHandButton` invokes `OnClick` on `GameInput`'s LeftHand down. Neither checks the
    CanvasGroup. On unfixed `coop` a standing player's click on the engine button (aim, then LeftHand, through the
    bridge) started the engine in both games, and the horn handler played the horn. So before T4 a crew member could
    already click every helm button, engine included; what T4 adds is the pilot-only gates and the power fix. The
    interactable change keeps the screen's state honest (and covers any `Selectable` on it).
  - Motor mode buttons (`EngineOnUI`) are active only while the engine runs. The horn button is under `Canvas_Horn`
    (`hornObject`), shown only to the pilot.
  - The fire suppression button isn't on the helm screen: its own panel, 4.4 m from the helm, a uGUI `Button` (mouse
    click), untouched by Nitrox. The scenario calls its handler.
  - **Silent running didn't drain once** (the spec's "power use runs only on the simulating client" held for shield
    and sonar only): unfixed, with Bob's silent running on, the sub lost 5 in 22 s, then 0 in 40 s, and the games
    disagreed (1190 vs 1195): both games consume and overwrite each other's battery charge. Fixed: 20 in 22 s
    (5 per 5 s iteration). Shield 200 and sonar 40 in 22 s (50 and 10 per iteration): once.
  - Known hole, not changed: sonar power is paid only with the exclusive lock (`CyclopsSonarButton_SonarPing_Patch`).
    With nobody at the helm the simulating game turns the sonar off (Normal mode, vanilla), and a crew member who
    doesn't simulate keeps pinging on their own game for free.
  - The bridge can't aim a pilot's camera (the UI raycast hit `LoadingScreen`), so the pilot's clicks are handler calls.
- **Verified:** L2 `CyclopsCrewTest` (a non-pilot's shield, sonar and silent running metadata stored, relayed to the
  pilot and in the join payload after a restart; decoy and fire suppression packets relayed). It passes on unfixed
  `coop` too: the server accepts `CyclopsMetadata` from anyone, so the server half needed no change. L3 windowless
  `tools/scenarios/T4-CyclopsCrew.ps1` PASS (56 checks): Bob stands at the helm with `currentSub` set (he took the helm
  and left it), Alice pilots and simulates; Bob clicks through the UI: engine stays off, speed unchanged, horn silent;
  silent running, shield and sonar on and off in both games, each paid once; decoy launched in both games, fire
  suppression (handler) in both; cameras and back. Alice starts the engine and changes the speed, Bob's game follows.
  Negative control on the unfixed patches: FAIL (helm not interactable, engine started by Bob in both games, horn
  played; the run stops there, the silent running drain was measured by hand on that build).
- **Not verified:** a real mouse click (windowed); fires doused by a crew member's suppression (no fire in the test);
  the decoy is a local object in each game, not a synced entity (unchanged).

### T5: Seamoth hitch-a-ride — done 2026-11-03 (branch `feat/4-t5-hitch-a-ride`)
- **The game has no towing.**
  - Vehicles attach the pilot through `EnterLockedMode`, which makes the game treat the player as not underwater
    (`game:Player.cs:1859-1862`), so no air is used. **Don't reuse it.**
- **Design (as specified):** the hitcher stays in Normal mode with the motor off and hangs on a handle on the hull;
  packets `PlayerHitched` / `PlayerUnhitched`; the other games hang the body on the same handle; the server keeps the
  hitch for late joiners, unsaved; let go on the Exit key, going down, the vehicle destroyed, docking, the pilot out.
  **Seamoth only (decided 2026-11-02).**
- **Risks named before:** physics fighting, terrain clipping, world streaming while dragged, doubled interpolation lag.
- **What was built:**
  - **Grab on:** the hull of a Seamoth a partner pilots offers "Hold on" (hand icon, interact button; subscript "Ride
    along outside: your air keeps draining, no tools", en and de) instead of "Enter", which the partner's lock refuses
    anyway: Prefix on `Vehicle.OnHandHover` (new), a branch at the top of `Vehicle_OnHandClick_Patch` before the lock
    request. Offered only when the option is on, it's a Seamoth, not docked, this game has a partner as its pilot
    (`RemotePlayer.Vehicle`), and the player is up, in Normal mode and not holding on already. The click asks the server
    (`PlayerHitched(vehicle)`, resent at most every 3 s) and the game grabs on only when the answer comes, so a refusal
    needs no undo. Not a `PartnerAction` on the pilot's body: that body sits inside the hull's colliders.
  - **The hitcher's game** (`SeamothHitch`, driven by `SeamothHitchDriver`): held item put away, quick slots ignored,
    `Player.IsFreeToInteract` false (the T1 Postfix also tests the hitch: no tools, no hand targets), the motor off
    (`playerController.SetEnabled(false)`; verified in game code: `UnderwaterMotor.SetEnabled(false)` makes the body
    kinematic and turns `detectCollisions` off, so nothing fights the Seamoth or snags on terrain). Mode stays Normal,
    so `UpdateIsUnderwater` uses the position and air drains at the depth's rate. **Deviation:** the player isn't
    parented to the handle; `LateUpdate` puts it on the handle every frame, after this game's copy of the Seamoth moved.
    A Seamoth destroyed in this game can't take the local player with it, and the camera's rotation stays free (no
    `ResetCamera` needed). "Let go" (Exit button, `HandReticle` Use line) is shown while holding on.
  - **Let go** (game side, checked every frame): the Exit key (`GameInput.GetButtonDown(Exit)` and the PDA not in use,
    as `Bench` does), going down (`RescueWindow.GoDown` releases first, so T1's input lock is the one a revive undoes),
    the Seamoth gone or dead, docked, or docking (`VehicleDocking` packet), the player dead, in another mode or a
    cinematic, or no pilot for 1.5 s. The game sends `PlayerUnhitched(position)`. Releasing gives the motor and quick
    slots back unless the player is down (T1 keeps them locked) or dead (the respawn does it).
  - **The other games** (`RemotePlayer.SetHitched`): the body is attached to the same handle (a child GameObject
    `NitroxHitchHandle` created on first use at a fixed local pose, so nothing about it is sent), kinematic like a
    pilot's body; its collider is a trigger, so it can't push the Seamoth. Movement packets only update where it looks
    while it hangs there. It isn't a cinematic (R1b's note): the animator keeps running and the lock backstop doesn't
    touch it. Let go: off the handle, placed where the hitcher's game let go. `ResetStates` lets go too, so death,
    disconnect, `Vehicle_OnKill_Patch` and `EntityDestroyedProcessor.DestroyVehicle` (both reset the players under a
    destroyed vehicle) take the body off before the Seamoth is destroyed. The pilot's game also lets go of the body when
    its docking starts (`VehicleDockingBay_OnTriggerEnter` Postfix), so the bay doesn't pull it in.
  - **Server** (`HitchService`, in memory): grants a hitch if the option is on, the sender is up and pilots nothing,
    the vehicle is a Seamoth that another online player pilots (`PlayerContext.DrivingVehicle`), nobody holds on to it
    yet, and the sender is within 8 m of it by the server's positions; then `PlayerHitched` to everyone, the hitcher's
    game included. It ends hitches itself and tells everyone: the pilot gets out (`VehicleOnPilotModeChangedProcessor`;
    T1 ejects a downed pilot with `ToNormalMode`, and `Vehicle.Update` sees the piloting state change on the next frame
    and calls `OnPilotModeEnd` (`game:Vehicle.cs:990-1001`), which Nitrox relays; the scenario's pilot-out step uses the
    same `ToNormalMode`), leaves the game (`ISessionCleaner`), the Seamoth docks
    (`VehicleDockingProcessor`) or is destroyed (`EntityDestroyedPacketProcessor`); the hitcher leaving just forgets
    it. The hitcher's own `PlayerUnhitched` is relayed to the others only if the server had them holding on, and sets
    the server's position. A joiner gets one `PlayerHitched` per hitch after the join (`JoiningManager`, after T1's
    replay).
  - **Deviation: the hitcher keeps sending `PlayerMovement`** (the spec said stop). Its position is where its own copy
    of the Seamoth carries it, so the server always knows where the hitcher is: the partner check (T1/T2/T3), D3's
    distress pulse and the rejoin position stay right, and a server-side release has a position to send. The other
    games ignore the position while the body hangs on the handle.
  - Option `SeamothHitch` (default true) in `server.cfg`, sent in `CoopSettings`.
- **Findings (windowless, 2026-11-03):**
  - **No doubled lag:** the body rides the Seamoth as each game has it, so on the pilot's screen it sits on the
    handle in every frame (0.000 m over 3032 frames of a 209 m drive). In the hitcher's own game it is on the handle in
    every sampled frame too (3011 frames). Where the two games have the hitcher differs by the Seamoth's own
    replication delay: 2–3 m while driving at about 11 m/s, 0.3 m once stopped.
  - **No physics fighting, no clipping problems seen** on the 209 m drive over the Grassy Plateaus (real Seamoth
    physics, `input move`), and streaming kept up (the hitcher's game loaded the cells along the way).
  - **Air:** 45 → 21 in 22 s while holding on at about 45 m (shallow class, 1/s plus the start).
  - **Handle pose** (measured): the Seamoth's left pod collider ends about 1.4 m from its origin; the handle is at
    (-1.9, 0.1, -0.3), the body 1.93 m from the origin. How that looks on screen is unchecked.
  - **The pilot's state in the partner's game can be stale** (seen once, not reproduced): right after a Seamoth docked
    in a Cyclops, Alice teleported out and got into a new Seamoth; Bob's game didn't have her as that Seamoth's pilot,
    so the hull offered "Enter" (refused by the lock) instead of "Hold on". Waiting for the docking cinematic to end
    before the next step made it go away in three runs. Suspected (H): a late `PlayerMovement` (unreliable channel)
    processed after `VehicleOnPilotModeChanged` runs `RemotePlayer.UpdatePosition`, whose `SetVehicle(null)` drops the
    pilot. That is upstream behaviour, not T5's; it would also hide the pilot's seated body. Left as is.
  - The Exit key doesn't get a pilot out of the Seamoth in a windowless game (the scenario uses `ToNormalMode`); it
    does release the hitcher.
- **Verified:**
  - L2 `SeamothHitchTest` (3 tests): granted to everyone (the hitcher's game included, the server's sender id) only for
    a Seamoth another player pilots, within 8 m, one hitcher; refused for 20 m away, the pilot herself, a Cyclops, an
    unknown id, a downed player, the option off, nobody piloting. A late joiner gets the hitch (and the pilot through
    `DrivingVehicle`); the hitcher's let-go is relayed with its position, not echoed, sets the server's position, isn't
    relayed twice; a later joiner sees none. Released by the server to everyone at the hitcher's position when the pilot
    gets out, the Seamoth docks, is destroyed, the pilot leaves; the hitcher leaving clears it. **All 3 fail without the
    two server processors** (the default processor relays the request to the others and never to the hitcher).
    `CoopPlumbingTest` checks the option reaches the game; `EntityDestroyedPacketProcessorTest` updated.
  - L3 windowless `tools/scenarios/T5-HitchARide.ps1` **PASS (72 checks)**: "hold on" offered on the hull, a GUIHand
    click holds on; Normal mode, motor off, no interaction, underwater; on the handle in both games; a 209 m drive
    (per-frame recordings in both games, above), air drains, no Seamoth position desync; Exit key → let go in both games,
    motor and interaction back, the body where he let go; pilot out → let go; docking in a Cyclops → let go before the
    bay, not in the Cyclops; a new Seamoth destroyed → let go, Bob's player and body survive, Alice too; a new Seamoth,
    500 damage → down (T1) and let go, motor stays locked by T1. **Negative control** (the option off by default, i.e.
    no hitch anywhere): 21 of 72 FAIL (no offer, never holds on, stays behind on the drive, no release reasons).
  - Regression windowless on this branch: T1 PASS (73), S6 PASS (14, `-Cycles 6 -DockEvery 2`, 3 docks).
- **Not verified:** anything windowed: how the body looks on the hull (pose, which way it faces; the remote body
  takes the Seamoth's orientation, the hitcher's own view doesn't turn with it), the reticle lines on screen, a real
  E key. A late joiner seeing a hitch in game (L2 only). Creatures going for a hitcher (code-read: the body keeps its
  `EcoTarget`s and the local player is a normal target). Riding through the surface (the hitcher would breathe there
  as any swimmer) or into a base moonpool (code path as the Cyclops bay: `VehicleDockingBay`). Riding while the
  partner's game holds a stale pilot state (above). Two hitchers (refused: one per Seamoth). The pilot going down while
  someone holds on (same `ToNormalMode` path as the pilot-out step, not run with T1). The hitcher dying while holding on
  (drowned: the game lets go on `!IsAlive` and leaves the motor to the respawn; not run).

### T6: Cyclops alerts outside — done 2026-12-06 (branch `feat/cyclops-alerts-outside`)
- **Decided by the players (2026-12-06):**
  - **Who:** a player who last stood in this Cyclops and is now outside it (swimming, in a Seamoth or Prawn suit, in a
    base), within about 500 m. Farther away you're on your own. Players aboard: vanilla, unchanged.
  - **Which:** only the critical warnings: creature attack, fire, hull low, hull critical, abandon ship. Not engine
    on/off, welcome, silent running, engine overheat, cavitation, decoy, speed, nor crush depth (another branch changes
    who hears crush and vehicle sounds).
  - **How:** the sub's own voice line plus a subtitle tagged with its name ("Cyclops 'Nemo': Warning: Fire
    Detected!", en and de).
- **The game plays them only aboard:** `VoiceNotificationManager.PlayVoiceNotification` returns unless
  `Player.main.currentSub == subRoot` (game:VoiceNotificationManager.cs:22, `TryPlayNext` :52 clears the queue too).
  The callers:
  - creature attack and fire from the helm, game:CyclopsHelmHUDManager.cs:127-138, only while `LOD.IsFull()` (:90) and
    the player is aboard (:125). The flags come from `OnTakeCreatureDamage` (:251, `SubFire.OnTakeDamage` sends it for
    Normal or Electrical damage above 0, game:SubFire.cs:404-411) and `OnTakeFireDamage` (:244, sent by
    `SubFire.FireSimulation` every 10 s while fires burn and the sub's LOD isn't Minimal, game:SubFire.cs:233-265);
  - hull low, hull critical, abandon ship from game:SubRoot.cs:793-806 (`OnTakeDamage`, one else-if chain against
    `oldHPPercent`, so one hit gives at most one of them);
  - the hull damage line (`hullDamageNotification`) from the helm too (CyclopsHelmHUDManager.cs:143-145): a reminder
    repeated while the hull is under 80 %, last in the helm's chain. **Left out:** it isn't one of the five, it's a
    standing state rather than an event, and "hull low" covers the danger;
  - overheat from game:SubFire.cs:172-190 (excluded).
- **Where the conditions come true (code):**
  - **Damage, and with it creature attack and the three hull lines, only in the game that holds the sub's lock.**
    `LiveMixin_TakeDamage_Patch` lets only the lock holder change a Cyclops' health (`LiveMixinManager`
    `ShouldApplyNextHealthUpdate`); a creature simulated elsewhere sends its bite there (`CreatureAttackedVehicle`, D4).
    The other games get the health through `CyclopsMetadata` (`SyncRemoteHealth`: a `TakeDamage` with a negative amount,
    which `SubFire.OnTakeDamage` ignores) and `SubRoot_OnTakeDamage_Patch` skips `OnTakeDamage` without a lock.
    (`CyclopsMetadataProcessor.SetHealth` already plays hull low, critical and abandon ship for a player aboard in the
    other games, through `PlayVoiceNotification`.)
  - **Fires start only in the lock holder's game** (`SubFire_CreateFire_Patch`); the others get them as entities. Every
    game with the sub's LOD above Minimal runs `FireSimulation`, so the fire flag is set in several games: no single
    source.
  - So creature attack only ever comes from one game, which can be the outside player's own (a lock holder outside the
    sub) or the partner's. **The alert needs a packet.**
- **Design:**
  - **Detect in the lock holder's game, whatever its player does:** a Postfix on `SubRoot.OnTakeDamage` (the Prefix
    keeps `oldHPPercent`) sends the hull line of the hit (`CyclopsAlertRules.HullAlert`, the game's chain) and, for
    Normal or Electrical damage above 0, creature attack (`IsCreatureAttack`, as `SubFire.OnTakeDamage`).
    `SubFire_CreateFire_Patch` sends fire when a fire breaks out. Packet `CyclopsAlert(cyclopsId, kind)`; `CyclopsAlerts`
    checks `isCyclops` and the lock before sending. Not hooked: the helm (it needs the player aboard and LOD Full, so a
    lock holder outside would never send) and `FireSimulation` (several games run it). Fire is told once per fire
    that breaks out, not every 10 s while it burns (the players aboard keep the game's repeat).
  - **Server** (`CyclopsAlertService`): the crew of a Cyclops is kept as `Player.LastCyclopsId`, set by `SubRootChanged`
    when the player's sub becomes a Cyclops (or when it stops being one, for a player a save put aboard before T6). A
    base, the water or a vehicle keep it; another Cyclops takes it over. **Saved** in `PlayerData.json` (additive
    nullable field, no upgrade step), so it survives a rejoin and a restart. An alert is taken only from the sub's lock
    holder (`SimulationOwnershipData`) and at most once per sub and kind in 5 s (a creature attack sends one packet per
    bite; a sub gives out only once, so abandon ship needs no exception), and goes to every online player whose last Cyclops it is, whose sub isn't it, and who is
    within `CyclopsAlertRange` (default 500 m, 0 = off) of the sub by the server's positions. The sender is included: a
    lock holder outside gets its own alert back.
  - **Who holds the lock of a parked Cyclops (code):** always an online player. The pilot takes an exclusive lock
    (`PilotingChair_OnHandClick_Patch`) and keeps a transient one after leaving the helm (`PilotingChair_ReleaseBy_Patch`)
    and the sub (`NitroxCyclops.OnLocalPlayerExit` releases nothing); a sub nobody piloted since the server started has
    the first joiner's transient lock (`EntitySimulation.AssignGlobalRootEntitiesAndGetData`); global roots are never
    revoked by cell visibility (`EntitySimulation`, `GlobalRootEntity` cases) and go to another online player when the
    holder leaves. So with both players outside, one of their own games is the sender. Its `FireSimulation` (fire
    damage and the fire flag) skips work while the sub's LOD there is Minimal (vanilla: far and out of view); damage
    and fires breaking out don't depend on LOD.
  - **Destruction replays don't send:** the games that didn't destroy the sub replay it through
    `EntityDestroyedProcessor.DestroySubroot` (`SubRoot.OnTakeDamage` with `DAMAGE_TYPE_RUN_ORIGINAL` at 0 health); the
    Postfix ignores that type, so a game that took the lock during the 18 s countdown doesn't send a late abandon ship.
  - **Game that receives it** (`CyclopsAlerts.Play`): nothing if the player is in that sub now (the game's own line plays
    there) or the sub isn't loaded. Otherwise as `VoiceNotification.Play`: the line's own `minInterval` (shared with the
    game's own plays of it), the subtitle `Nitrox_CyclopsAlertOutside` ("Cyclops '{0}': {1}", "Zyklop '{0}': {1}") with
    the sub's name (`SubRoot.GetSubName`) and the line's text (a sub nobody named: `Nitrox_CyclopsAlertOutsideUnnamed`,
    "Cyclops: {0}", "Zyklop: {0}"), and the voice event at the camera, not at the sub (out of earshot from outside).
    Lines are queued `voSpacing` (5 s) apart as the game does; abandon ship clears the queue and plays at once
    (game:SubRoot.cs:805-806). The AI voice events are marked not synced in Nitrox's sound whitelist
    (`SoundWhitelist_Subnautica.csv`), so they aren't relayed to anyone else.
- **Tests:**
  - L1 `CyclopsAlertRulesTest`: creature attack and the hull chain as the game decides them.
  - L1 `PlayerDataSaveLoadTest`: `LastCyclopsId` saved and loaded; a save without it loads with null.
  - L2 `CyclopsAlertsOutsideTest` (3 tests): reaches the crew outside at 100 m and the lock holder outside; not the
    crew aboard, 600 m away, or a player never aboard; only from the lock holder; once per kind in 5 s; the option off; the crew after a restart; another Cyclops takes the crew over, a base doesn't.
  - L3 windowless `tools/scenarios/T6-CyclopsAlertsOutside.ps1`.
- **Findings (windowless, rig 1, 2026-12-06):**
  - **Lock:** the pilot holds it (Bob at the helm), so his game is the one that sends.
  - **The lines, read from the sub** (text key, FMOD event, `minInterval`): creature attack `CreatureAttack`,
    `AI_attack`, 30 s; fire `FireDetected`, `AI_fire_detected`, 30 s; hull low `HullLow`, `AI_hull_low`, 1 s; hull
    critical `HullCritical`, `AI_hull_crit`, 1 s; abandon ship `HullAbandon`, `AI_abandon`, 1 s. Left out: the hull
    damage reminder `HullExternalDamage`, `AI_external_damage`, every 120 s while under 80 %; overheat 6 s, cavitation
    60 s. `voSpacing` 5 s. Every `event:/sub/cyclops/AI_*` event is marked not synced in the sound whitelist.
  - **The outside player's game has the Cyclops loaded** at 100 m and at 600 m (a global root), LOD Minimal while out of
    view. Its LOD doesn't matter: the receiving game plays the line itself.
  - **A new Cyclops has no name** (`GetSubName` is empty until someone names it at its name console), so a second text
    without the name ("Cyclops: Warning: Creature Attack!") instead of "Cyclops '':".
  - The game's own line for the player aboard starts at the sub's speaker, 23.9 m from the pilot's seat; the alert
    outside starts 0.2 m from the player. Collide damage on the Cyclops isn't scaled (ratio 1); a fire broke out after
    3 and 20 Collide hits below 80 % in two runs.
  - **Seen on unfixed `coop`:** nothing reaches a player outside at 100 m, whatever the alert.
  - **Gap aboard, not changed (code-read):** a crew member aboard whose game doesn't hold the lock gets hull low,
    critical and abandon ship through `CyclopsMetadataProcessor.SetHealth`, and fire from their own `FireSimulation`,
    but never creature attack: only the lock holder's game sees the damage. Players aboard stay as they were (the
    players' decision); a candidate follow-up is to send creature attack to them as well.
- **Verified:**
  - L1 `CyclopsAlertRulesTest` (3), `PlayerDataSaveLoadTest` (2, extended); L2 `CyclopsAlertsOutsideTest` (3): 2 of 3
    fail without `CyclopsAlertProcessor` (the default relay sends every alert to everyone else); the third covers the
    save and the crew rule.
  - L3 windowless `T6-CyclopsAlertsOutside.ps1` **PASS (40 checks)**: Bob pilots and holds the lock; Alice 100 m away,
    never aboard: no line, no subtitle. After she stood in the sub and left for 100 m: creature attack (unnamed:
    "Cyclops: Warning: Creature Attack!"), then, named Nemo, fire, hull low, hull critical and abandon ship each start
    once in her game where she listens, with "Cyclops 'Nemo': <line>". At 600 m: nothing; back at 100 m: the next one.
    Bob aboard: each line once (the game's own), never the tagged subtitle. **Unfixed `coop`: FAIL, 12 of 40** (every
    "reaches Alice" check, line and subtitle).
  - `dotnet build` green; `dotnet test`: 794 pass, 13 skipped.
- **Not verified:**
  - **A parked Cyclops with nobody aboard, its lock holder outside, ran only with fake clients (L2):** the game of an
    outside lock holder sending and getting its own alert back wasn't run in game; who holds the lock is code-read
    (above). In game only "the pilot aboard holds the lock" ran.
  - The L3 PASS and the `coop` FAIL ran before two later changes, which were checked by L1/L2 only: destruction replays
    (`DAMAGE_TYPE_RUN_ORIGINAL`) no longer send, and abandon ship lost its exception from the 5 s rule.
  - Heard with sound (windowless games are muted; the events start, so the check is the FMOD event and its position).
  - A real creature biting the Cyclops (the scenario's Normal damage is what a bite applies; `CreatureAttackedVehicle`
    lands on the lock holder's game too).
  - A player in a Seamoth, Prawn suit or base (only swimming was run; the server compares positions and the sub only).
  - The rejoin in game (L2 restart only); German text on screen; two subs at once.
  - The gap aboard above is code-read, not seen in game. The bridge `diff` showed MISSING rising from 9 to 18 as damage
    points and fires appeared, on both builds; not examined, not from this change.

---

## 7. Finding & signalling

### F1: Faint partner signal, close-range name tag — done 2026-11-02 (branch `feat/1-remote-player`)
- **Today:**
  - **The marker:** each remote player already has a `PingInstance` (a clone of `Signal.prefab`, labelled "Player <name>",
    in the player's colour, hidden from the beacon manager) (`PlayerModelManager.cs:68-89`). A per-partner show/hide toggle
    is stored on the server (`uGUI_PlayerPingEntry.cs:121-130`, `SignalPingPreferenceChangedProcessor.cs:9`).
  - **The game's own rendering is already faint:** the icon is hidden within `minDist`, fades in up to 0.5 alpha over
    `range`, and the label shows only when you look at it. All markers are hidden while sitting, in cinematics or in beds
    (`game:uGUI_Pings.cs:89-119,160,195,202-221`).
  - **The name tag** (`RemotePlayerVitals`: name + 4 vital bars) is **always** shown (`RemotePlayerVitals.cs:86-99,199-215`).
  - **Client settings exist:** `NitroxPrefs`, `NitroxSettingsManager.AddSetting` (toggle/slider/list).
- **Design:** a component on each remote body, updated about 4 times a second.
  - `minDist` is about 12 m, or "hide" while the partner is in line of sight and under about 25 m.
  - `range` is about 150 m, so the marker stays faint.
  - The name tag is only visible under about 12 m.
  - Depth goes into the label via `Ocean.GetDepthOf` (`game:Ocean.cs:51`).
  - **Settings:** partner signal Off / Faint / Always; a name-tag range slider.
  - **Never call `SetVisible`/`SetColor`** on these markers: `PingInstance_Set_Patches` would send
    `SignalPingPreferenceChanged` and overwrite the stored preference. Only change fields.
  - **In caves and the deep** the marker drops to a last contact (D2). Build the component so D2 and D3 can plug in a
    rule: "faint" (this item), "last contact" (D2), "distress" (D3).
- **Tests:**
  - L1: the visibility rule as a pure function.
  - L3: teleport to 5/30/200 m, read `minDist` and the name-tag state through the bridge, take screenshots.
- **Size:** S–M.
- **What was built:**
  - `PartnerSignal` (`NitroxClient/MonoBehaviours/PartnerSignal.cs`) on each partner's body, 4 times a second: distance
    from the local camera to the marker, line of sight under 25 m (`Physics.Linecast` against the terrain mask only, as
    `Creature.GetCanSeeObject` does: base walls don't block it), then sets `PingInstance.minDist`/`range` and the name
    tag. The marker is hidden by setting `minDist` to `float.MaxValue` (`uGUI_Pings` hides a ping closer than
    `minDist`); `visible` stays the player's own PDA toggle.
  - The rule slot: `PartnerSignalRules.Rules` (`NitroxClient/GameLogic/PlayerLogic/PartnerSignalRules.cs`), a list of
    `IPartnerSignalRule` with plain inputs (`PartnerSignalContext`: mode, distance, sight, name-tag range, the
    prefab's distances) and output (`PartnerSignalLook`: rule name, `minDist`, `range`, name tag). The first rule
    that answers wins; `FaintSignalRule` answers always and stays last. D2 and D3 insert theirs in front and extend the
    context (interference, downed).
  - Faint: hidden within 12 m, or while in sight under 25 m; else `minDist` 12, `range` 150. Off: hidden at any
    distance. Always: the signal prefab's own distances (`minDist` 10, `range` 5, read in game), so the marker is as it
    was before F1. The name tag follows its own range in every mode.
  - Name tag: `RemotePlayerVitals.SetNameTagVisible` switches its canvas (name and bars), independent of the
    creative-mode `SetStatsVisible`.
  - Label: "<name> · <depth> m deep" (`Nitrox_PartnerSignalLabel`, `Ocean.GetDepthOf` of the marker), only the name at
    the surface; set with `SetLabel`, which Nitrox doesn't sync, only when the rounded depth changes. It replaces
    "Player <name>"; nothing reads the label as a key (`TryGetKeyForPingInstance` uses the body's id).
  - Client settings, Options → Nitrox → "Your partner": partner's signal Off / Faint / Always (`NitroxPrefs.PartnerSignal`,
    default Faint) and name-tag range 0–50 m (`NitroxPrefs.NameTagRange`, default 12; 0 hides it). en + de.
- **Verified:** L1 `PartnerSignalRulesTest` (distances, sight, name-tag range, Off/Always, rule order). Windowless L3
  `tools/scenarios/F1-PartnerSignal.ps1` PASS (12 checks): at 5 m (in sight) the marker is hidden and the tag shows;
  at 30 and 200 m `minDist` 12, `range` 150, no tag; label "Alice · 59 m deep"; Off hides the marker at 30 m, Always
  uses 10/5; the setting is put back afterwards (`PlayerPrefs.DeleteKey`). No in-game negative control: the scenario
  reads fields the pre-F1 code never set (budget rule; L1 is the negative control).
- **Open:** screenshots of the faint marker and the tag (windowed only, not run). Whether the 150 m fade feels right is
  a play question. Line of sight ignores base walls and vehicles.

### F2: Context pings — done 2026-11-02 (branch `feat/1-f2-context-pings`)
- **Before F2:**
  - `PlayerPingCreated` carries session, text, position and id. The label is built in English on the sender side
    (`PlayerPingManager.cs:114`).
  - Limits: 250 m, 3 pings per player, 0.5 s cooldown, 10 s lifetime.
  - The server only relays it.
  - Nitrox key bindings fire on key-down only.
- **Design:**
  - Add a `PingKind` field; the **receiver** builds a translated label.
  - A tap picks the kind from the crosshair hit, which is already known:
    - aggressive creature → **Danger** (red Signal icon, 15 s);
    - pickupable/breakable/drillable → **Look** (that item's own `SpriteManager` icon, 10 s);
    - else → **Come here** (Beacon icon, until the partner arrives or 30 s).
  - A second key binding, "Ping: come here" (`KeyBindingManager.cs:11-17` + a language key).
  - A hold-radial menu comes later; it needs key-release wiring.
  - **Price (§2.2):** pings travel like the signal. If the sender or the receiver is in interference (D2), the receiver
    only shows the ping when they're within about 50 m of the sender. The receiver decides, so the server stays a relay.
- **Risk:** a custom icon may be reset when `uGUI_Pings` re-adds markers. Patch `uGUI_Pings.OnAdd` if so.
  **A0 (2026-11-02, from code, not checked in game): it is reset.** `uGUI_Pings.OnAdd` sets the sprite from
  `pingType`, and it runs for every ping when the component is enabled (`OnEnable` re-adds all); `OnIconChange` does
  the same. The game itself never toggles `uGUI_Pings`. Danger (Signal) and Come here (Beacon) are ping types, so they
  survive. Look (an item's sprite) needs a Postfix on `OnAdd` and `OnIconChange` that re-applies the sprite by ping id.
- **Built:**
  - `PlayerPingCreated` carries `Kind` (`PingKind`: ComeHere, Look, Danger) and `TargetTechType` instead of a text.
    Each game builds the label from `Nitrox_Ping_Danger/Look/ComeHere` (en, de) and the target's own name in its
    language. The sender's own copy is built the same way.
  - Kind selection (`PingTarget` reads the hit, `PingRules` decides, pure): a live `Creature` in the hit's parents is
    **Danger** when it has an `AggressiveWhenSeeTarget` aimed at the player's own `EcoTarget` type (read from
    `Player.main`, not assumed) or an `AggressiveWhenSeePlayer`, or an `AggressiveToPilotingVehicle`, or is a `Crash`.
    Otherwise a `Pickupable` (its tech type), `BreakableResource` (the outcrop's) or `Drillable`
    (`GetDominantResourceType`) is **Look**. Anything else is **Come here**, including peaceful creatures and dead
    ones.
  - Colours: Danger red, Look white (the item's sprite keeps its colours), Come here the sender's player colour.
  - Lifetimes 15/10/30 s. A "come here" ping ends when the partner is within 4 m: on the receiver its own player, on the
    sender any partner's body.
  - "Ping: come here" binding, default **H** (free in the game and in Nitrox), appended to `KeyBindingManager` so the
    existing button ids keep their place. The ping binding's own label key (`Nitrox_Settings_Keybind_Ping`) was missing
    and is added.
  - `uGUI_Pings_OnAdd_Patch` / `uGUI_Pings_OnIconChange_Patch` re-apply a player ping's icon **and colour**. The colour
    was reset too: `OnAdd` sets it from `colorIndex` (the game's default 49BEFF), so before F2 even the player colour
    of a ping was lost on a re-add. Applied only to objects with a `PlayerPing`, so F1's partner marker is untouched.
  - **Price:** `SignalInterference` (client service) keeps each partner's `PlayerStats.Interfered` and is the **D2
    hook**: `IsLocalPlayerInterfered()` returns false until D2 computes the rule there. `PlayerStatsBroadcaster` sends
    that value. Both sides are off when `PartnerSignalInterference` is off. The receiver measures to the sender's body
    (to the ping's position if the body isn't there).
  - The ping ray goes through the viewport centre (the crosshair) instead of `Input.mousePosition`.
  - Limits unchanged: 250 m, 3 per player, 0.5 s cooldown.
- **Findings:**
  - Read in game (windowless, `PingTarget.Describe`): Danger for Stalker, Sandshark, Biter, Blighter, Crash fish, Bone
    shark, Ampeel, Crabsnake, Mesmer, Warper, Lava lizard, Crabsquid, River prowler, Cave crawler, Bleeder, Reaper;
    Look for Peeper, Bladderfish, Boomerang; Come here for Gasopod, Jellyray, Rabbit ray, Sea treader, Reefback. Dead,
    every one of them stops being Danger.
  - Windowless games: a batch-mode cursor can't lock, so `MainGameController.Update` shows it every frame and during
    the scripts' `Update` `AvatarInputHandler.IsEnabled()` is false: `PlayerPingManager` refuses the ping as if a menu
    were open. The scenario calls `PlayerPingManager.instance.Update` from the bridge, between frames, where the cursor
    is hidden again. Other scenarios that depend on `AvatarInputHandler.IsEnabled()` in an `Update` will hit the same
    thing (worth a line in TESTING.md's batch-mode list).
- **Tests:**
  - L1 `PingRulesTest`: kind, aggression, lifetimes, the interference distance rule.
  - L2 `ContextPingTest`: kind and target reach B; nothing back to A (fails when the server sends to all).
  - L3 windowless `tools/scenarios/F2-ContextPings.ps1` (146 checks): Danger, Look and Come here on both games (kind,
    label, ping type, the sprite and colour the `uGUI_Pings` marker shows), the markers after `uGUI_Pings.OnDisable`
    + `OnEnable`, lifetimes on B, the "come here" key on a creature, arrival on both games, the four interference
    cases (`SignalInterference.ForceLocalInterfered`, Debug), and the creature table above.
  - Negative controls: without the two `uGUI_Pings` patches 12 checks fail (the Look marker shows the Signal sprite,
    every marker the default colour, also after the re-add); on unfixed `coop` the first step fails.
- **Not verified:** two different game languages at once (both test games run in English; the labels are compared
  with the game's own strings); the `OnIconChange` path (code-read only, the game changes no ping type of ours);
  interference from the real D2 rule (only forced); windowed rendering of the markers; drillables and breakables
  in game (code-read; only Pickupable was pinged); a ping on a creature in another player's vehicle or base. Windowed
  only, not run: the two key bindings themselves (the scenario calls `RequestPing`/`RequestComeHerePing`, which the
  bindings call; the bridge's `hold` doesn't fire `InputAction.started`), and Unity calling `PlayerPingManager.Update`
  (driven from the bridge in windowless games, see Findings). The dead Reefback is gone at once, so its row is
  reported, not checked.
- **Later:** a hold-radial menu needs key-release wiring.
- **Follow-up:** the aim (past the own vehicle and, at the helm, the Cyclops; 0.5 m minimum; the partner's body as a
  "Look! *name*" ping) is [MULTINAUGHTICA_SPEC M9](MULTINAUGHTICA_SPEC.md#m9-ping-aim-xss-follow-up-to-coop-f2).

### F2b: How a ping feels (branch `feat/f2-ping-feel`)
- **Before F2b:**
  - A ping is only a HUD marker (the game's beacon-style icon and a label). Nothing shows in the world.
  - Its sound is the Cyclops sonar (`event:/sub/cyclops/sonar`), fairly loud, played at the listener's own position, so
    it gives no direction.
  - A ping stays where it was placed: one on a creature is left behind when the creature moves.
  - No outline: the game has no highlight system to reuse (`game-src` has only `HighlightingRendererProvider`, a data
    holder, and `VoxelandHighlight` for terrain), so that part of the wish is left out.
- **Built:**
  - **Follow.** `PlayerPingCreated` carries `TargetId` (the creature, the item or the partner's body that `PingTarget`
    classified on; null for "come here", which marks a place) and `TargetOffset`, the ping in the target's local space.
    Each game follows its own copy (`NitroxEntity.TryGetObjectFrom`): the sender the object it hit, the receiver the one
    with that id, at the same spot on it. The ping isn't parented to the target; `PlayerPing.LateUpdate` copies the
    position. When the target is destroyed, unloaded or inactive (an item picked up into an inventory), or the receiver
    doesn't have it, the ping stays where it last was. A partner's body (`RemotePlayer.cs:175`) and that player's own
    `Player.mainObject` (`PlayerInitialSyncProcessor.cs:62`) have the same id, so the pinged player's ping follows
    themselves.
  - **In the world.** `PlayerPingPulse`, a child of the ping: a ring on a world-space canvas (a UI `Image` with the
    default UI shader, which every uGUI game has; the ring texture is drawn at startup, no asset bundle) that faces the
    camera, grows from 0.4 to 2.5 m and fades, and a point light (5 m, no shadows) that pulses with it. Danger red,
    otherwise the sender's colour (also when the marker shows an item's icon in white). Period: Danger 0.8 s, Look 1.4 s,
    Come here 2 s. Beyond 25 m from the camera the ring is scaled with the distance, so a far ping is still seen; within
    2.5 m of the camera (a ping on yourself) it shows neither ring nor light. The rules are in `PingRules`.
  - **Sound.** `event:/interface/ping` (the metal detector's short ping, D3's distress pulse uses it too), played
    `SOUND_DISTANCE` (4 m) from the camera toward the ping, at the ping when it is closer, so it is heard at any range
    and from its side. Volume 0.45 (Danger 0.6) near, half that at 250 m. A miss still plays the dive reel sound.
- **Tests:**
  - L1 `PingRulesTest`: pulse period per kind, phase, ring growth and fading, the ring's size at distance, the sound's
    distance and volume.
  - L2 `ContextPingTest`: the target id and offset reach the partner; none for a ping without a target.
  - L3 windowless `tools/scenarios/F2b-PingFeel.ps1`: which sound events FMOD places in 3D; Danger on a Stalker (both
    games follow it, ring, light and sound), the Stalker moved by the game that simulates it; Look on titanium, then
    picked up; Come here follows nothing; a ping at Bob follows him on both games, with no ring on his own camera.
- **Findings (windowless, 2026-12-11):** FMOD places `event:/interface/ping`, `event:/sub/cyclops/sonar`,
  `.../cyclops/interface_popup` and `event:/tools/scanner/scan_complete` in 3D; `event:/interface/select` is 2D. The
  ring's image renders with `UI/Default`. A ring hidden near the camera never had its colour set (it stayed white): the
  colour is now set when the ring is made.
- **Verified:** Debug and Release builds; `dotnet test` passes (L1, L2). L3 windowless `F2b-PingFeel.ps1` PASS (92
  checks, rig 1): both games follow the Stalker, also after the game that simulates it moved it 11 m (each ping within
  about 0.1 m of its offset on that game's copy), follow the titanium and stop at the spot when Alice picks it up,
  follow Bob (Alice's game his body, his game his own player, the same id); ring, light, colours and periods per kind;
  the sound 4 m from the camera toward the ping (cos 1), volume 0.57-0.59, 3D. **Negative control:** without the
  position copy in `PlayerPing.LateUpdate` the scenario FAILS 6 checks, exactly the follow ones. Regressions:
  `F2-ContextPings.ps1` PASS (145 checks, the dead Reefback row reported, not checked) and `M9-PingAim.ps1` PASS (45).
- **Not verified:** the look (windowless games don't render: whether the ring reads well underwater, a ring at the
  ground half hidden by it, the light's strength) and the loudness (no sound in batch mode); both need a windowed run
  and ears. Using the same sound as D3's distress pulse is a choice to revisit after listening:
  `event:/sub/cyclops/interface_popup` and `event:/tools/scanner/scan_complete` are 3D alternatives.
- **Changed for the pinged player:** a "Look! *name*" ping at a partner now follows them on their own game too, so its
  marker (hidden within `minDist` 5 m) never shows at the spot they left; they still hear it.

---

## 8. Dread: keeping it scary

These items balance the helps in §6 and §7 (principles 2–4). Most are small: sound switches, marker rules, probes.

### D1: Hear each other (S)
- **Goal:** you hear your partner get hurt, struggle for air or go down, positionally and only nearby (about 30 m). No HUD
  alert.
- **Today:**
  - Pain isn't synced. `PlayerDamageSounds.OnTakeDamage` (`game:PlayerDamageSounds.cs:21`) plays one of several emitters
    on the local player: with a tank, without a tank, above water without a mask, smoke. Radiation is silent.
  - `event:/player/damage` is off in `SoundWhitelist_Subnautica.csv:372`. The breathing loop and bubbles are on (20 m,
    `:364-365`), but breathing is a looping emitter on the local player (`game:BreathingSound.cs`). Whether either plays
    on the partner's body is (H).
  - Sounds on the player's own body need their own packet, as footsteps do (`FootstepSounds_OnStep_Patch` →
    `FootstepPacket`).
- **A0 probe (2026-11-02, windowless, `sounds` on both games):**
  - **Breathing: not heard** (in game and from code). `BreathingSound` starts its loop with
    `FMOD_StudioEventEmitter.StartEvent`, which Nitrox doesn't patch, so the breathing emitter `SetupPlayerSounds`
    puts on the partner's body is never played. A's game started `event:/player/breathing`; B's played nothing on A's
    body.
  - **Bubbles: heard, but not positional.** `event:/player/bubbles` reaches B as a 2D event instance
    (`FMODEmitterController.PlayEventInstance`, volume by distance). Seen once on each body in about a minute;
    the scripted 30 s window caught none, so the cadence is unknown.
  - **Pain: not synced** (confirmed). A played `event:/player/Pain_no_tank` and `event:/player/pain_no_tank_light`; B
    nothing. The paths can be read from the local emitters at startup: `painWithTank` `event:/player/Pain`,
    `painWithoutTank` `.../Pain_no_tank`, `painWithoutMask` `.../Pain_surface`, `painSmoke` `.../coughing` (all
    `.asset.path`), `painWithoutTankLight` `.../pain_no_tank_light` (FMODUnity emitter: `.Event`; the whitelist spells
    it `Pain_no_tank_light`, so match case-insensitively).
  - With a tank *equipped*, the game still chose "no tank": it counts tanks in the inventory
    (`GetPickupCount(TechType.Tank)`). Send the kind the local game chose rather than recomputing it.
- **Design:**
  - Postfix on `PlayerDamageSounds.OnTakeDamage` → `PlayerPainSound(kind)`, at most 2 per second. Nothing to persist,
    so the default relay is enough.
  - The receiver plays the same event on the partner's body, positional, silent beyond about 30 m. Read the event paths
    from the local player's emitters at startup (H: the asset field), so no paths are hard-coded.
  - **Downed:** a weak pain or breath sound every few seconds from the downed body, so a rescuer can follow it in the
    dark.
  - **Breathing:** the A0 probe showed the partner's loop doesn't play on their body, so drive the breathing emitter
    that `SetupPlayerSounds` already adds to the body from their underwater state (and tank).
- **Tests:**
  - L2: the relay.
  - L3: damage A through the bridge; B's game played the pain event on A's body (bridge `sounds 5 player/`,
    `remotePlayer` = A); nothing when B is 100 m away.
- **Done 2026-11-02** (branch `feat/1-remote-player`), pain and breathing; the downed sound waits for T1.
- **What was built:**
  - `PlayerDamageSounds_OnTakeDamage_Patch` (Postfix, local player only) sends `PlayerPainSound(session, kind)`, at
    most every 0.5 s. The kind comes from the game's own branches with the same inputs at the same moment
    (`TryGetKind`: damage, type, `isUnderwater`, `GetPickupCount(Tank)`), so it is the emitter the game just picked,
    including "no tank" with a tank only on the back. No server processor: the default relay forwards it (kept out of
    its debug log).
  - `RemotePlayerSounds` (`NitroxClient/MonoBehaviours/RemotePlayerSounds.cs`) on each partner's body. **Pain:**
    `PlayPain(kind)` plays the event at the body, silent beyond 30 m, and doesn't restart a kind that is still playing
    (as the game's `GetIsPlaying` checks). It is the hook for T1's downed sound. **Breathing:** every 0.25 s, like
    `BreathingSound.UpdateSound`: underwater (`is_underwater` from the partner's `AnimationChangeEvent`), not in a vehicle
    or the Cyclops helm, a tank equipped (`Tank`, `DoubleTank`, `PlasteelTank`, `HighCapacityTank` from the partner's
    player metadata; an approximation of `OxygenManager.HasOxygenTank`); within the whitelist's 20 m. Sets the `depth`
    and `rebreather` parameters as the game does. Own event instances, not the body's emitters: `FMOD_CustomEmitter.Play`
    is patched and would echo a packet.
  - Paths are read once from the local `PlayerDamageSounds` and `BreathingSound` (`.asset.path`; `painWithoutTankLight`
    `.Event`). Read in game: `event:/player/Pain`, `Pain_no_tank`, `pain_no_tank_light`, `Pain_surface`, `coughing`,
    `breathing`.
  - **Positional:** a 3D event is placed at the body (min 1 m, max 30 m or the breathing radius; the breathing loop
    follows the body every frame); a 2D event gets its volume by distance (`FMODSystem.CalculateVolume`), like bubbles.
    **`event:/player/breathing` is 2D** (read in game), so the breathing is heard by distance, not from a direction.
    Whether the pain events are 3D wasn't read (H); both cases are handled.
- **Verified:** L1 `PlayerDamageSounds_OnTakeDamage_PatchTest` (the branches), L2 `PainSoundRelayTest` (Bob gets the
  kind, Alice doesn't). Windowless L3 `tools/scenarios/D1-HearPartner.ps1` PASS: Alice with a tank 6 m from Bob; Bob's
  game starts `event:/player/breathing` on her body; she is hurt for 10 then 4 and Bob's game plays
  `event:/player/Pain_no_tank` and then `pain_no_tank_light` on her body, the events her own game played; at 100 m
  no pain and the loop stops (she still breathes). Negative control: the A0 probe, same steps without D1: nothing on
  her body in Bob's game.
- **Open:** how it sounds (windowed, with sound; windowless games are muted): volume, and the 2D breathing. Bubbles stay
  2D (unchanged). The downed sound (T1, through `PlayPain`) was removed on 2026-12-11 (D3, "Who is down, for each player").

### D2: The deep cuts the line (M) — done 2026-11-02 (branch `feat/2-d2-deep-cuts-line`)
- **Goal:** the partner's signal works in open water and drops to a **last contact** in caves, below 300 m, in the Lost
  River, the lava zones and Precursor facilities. Beacons and scanner rooms you build bring it back. (Decided
  2026-11-02.)
- **Rule** (a pure function, L1-testable): a player is **in interference** when
  - they are deeper than `SignalInterferenceDepth` (300 m, `Ocean.GetDepthOf`), **or** their biome name matches the
    interference list (caves, Lost River, lava zones, Precursor facilities),
  - **and** no relay covers them: a deployed beacon within about 150 m, or a powered scanner room within its scan range
    (300 m + 50 m per range upgrade, `game:MapRoomFunctionality.cs:84-86`).
- **Who decides:**
  - Each game decides it **for its own player** (`Player.main.GetBiomeString()`, `game:Player.cs:2645`) and sends it as
    the `Interfered` flag on `PlayerStats` (added in A1). That packet already goes out every 3 s and the server keeps
    the latest per player (`PlayerStatsProcessor`), so there's no new packet and a late joiner has it within 3 s. That avoids
    looking up the partner's biome in cells that aren't loaded.
  - Biome names come from game data, not code. Collect the real names at known spots through the bridge first.
    **A0 probe (2026-11-02, in game):** `GetBiomeString` is, in order, a special zone (`observatory`,
    `generatorRoom`, `crashedShip` inside the Aurora), the atmosphere-volume override (`Lifepod` in the pod, caves,
    Precursor rooms), else the 2D biome map by x/z. Read at known spots: Jellyshroom Cave (Degasi base, 258 m)
    `JellyshroomCaves`; Deep Grand Reef (503 m) `deepGrandReef`; Mushroom Forest cave `mushroomForest_cave_light`;
    Lost River `LostRiver_Junction` (791 m), `LostRiver_GhostTree` (622 m); Inactive Lava Zone `ILZCastleChamber`;
    Thermal Plant inside `Precursor_LavaCastleBase`; outside the Primary Containment Facility `LavaLakes`; Prison
    aquarium `Prison_Aquarium_Upper`; open water `safeShallows`, `GrassyPlateaus`, `CragField`, `bloodKelpTwo`
    (500 m). The full list (182 names, 145 without the `Sky*` ones) is `WaterBiomeManager.main.biomeSettings[].name`;
    it has `LostRiver_*` (20 names), `ILZ*`/`ilz*`, `InactiveLavaZone`, `LavaLakes*`, `LavaFalls`, `LavaPit`, `ALZ*`, `Precursor_*`,
    `PrecursorCave_*`, `precursorCache`, `Prison_*` and `*_Cave*` names for many biomes. **Case varies** between the map
    and the settings (`JellyshroomCaves` vs `jellyshroomCaves`, `GrassyPlateaus` vs `grassyPlateaus`): match by
    case-insensitive prefix (`LostRiver`, `ILZ`, `InactiveLavaZone`, `Lava`, `ALZ`, `Precursor`, `Prison`,
    `jellyshroomCaves`) plus "contains `cave`". Depth covers the rest (`deepGrandReef`, `bloodKelp*` below 300 m).
  - The link is cut when **either** player is in interference: someone in the Lost River loses their partner too.
- **Presentation** (fields only, never `SetVisible`/`SetColor`, see F1):
  - The marker freezes where contact was lost: point `PingInstance.origin` (`game:PingInstance.cs:12`) at a static proxy
    object.
  - The label becomes "<name> · last contact 2 min" via `SetLabel` (`:176`; Nitrox doesn't hook it).
  - A slow flicker of the frozen marker shows it's stale.
  - Up close nothing changes: the name tag still appears under about 12 m, and you see their light (D6) and hear them (D1).
  - Contact comes back as soon as neither player is in interference.
  - The client setting "Always" (F1) ignores interference.
- **Why relays:** a beacon line or a scanner room at a deep base becomes a lifeline you build, with the game's own tools.
- **Tests:**
  - L1: the rule (depth, biome, beacon distance, scanner range).
  - L2: state relay; a late joiner gets the partner's state.
  - L3: teleport B to 400 m: A's marker freezes and the label counts up. Place a beacon next to B: contact returns. Remove
    it and bring B back to 50 m: contact returns.
- **What was built:**
  - The rule, pure: `SignalInterferenceRules` (`NitroxClient/GameLogic/SignalInterferenceRules.cs`). Deeper than the
    option (strictly), or the biome starts with `LostRiver`, `ILZ`, `InactiveLavaZone`, `Lava`, `ALZ`, `Precursor` or
    `Prison`, or contains `cave` (all ignoring case; `jellyshroomCaves` is covered by `cave`). From the A0 list that
    matches every `LostRiver_*`, `ILZ*`/`ilz*`, `InactiveLavaZone`, `LavaLakes*`, `LavaFalls`, `LavaPit`, `ALZ*`,
    `Precursor_*` (the gun's rooms too), `PrecursorCave_*`, `PrecursorThermalRoom`, `precursorCache`, `Prison_*`,
    `JellyshroomCaves`/`jellyshroomCaves*`, every `*_Cave*`/`*_cave_*` and `FloatingIslandCaveTeleporter`. The
    `*_CaveEntrance` names match too, so the line drops at a cave mouth. Not matched: `Lifepod`, the Aurora
    (`crashedShip`, `CrashedShip_Interior_*`: not in the decided list), open water and wrecks. An empty biome (before the
    player's first `LateUpdate`) is no interference.
  - Relays: a beacon that is deployed (`BeaconManager` lists every beacon, also the ones in inventories and lockers:
    active and `!pickupable.attached`) within 150 m, or a scanner room in `MapRoomFunctionality.mapRooms` (the ones this
    game has loaded) that is powered (`powered`, or no power needed in the game mode) within its own `GetScanRange()`
    (`Mathf.Min(500, 300 + 50 × range upgrades)`, `game:MapRoomFunctionality.cs:272`), measured to the room.
  - `SignalInterference.IsLocalPlayerInterfered()` works it out from `Player.main` (position, `Ocean.GetDepthOf`,
    `GetBiomeString()`), at most every 0.25 s, and keeps why in `SignalInterference.LocalReason` (for the bridge, e.g.
    "relayed by beacon 3 m (depth 400 m > 300 m)"). `IsLinkCut(partner)` is local or partner.
  - The marker: `LastContactRule` goes in front of "faint" in `PartnerSignalRules.Rules` (room for D3's "distress" in
    front of it). It answers only in the Faint setting, when the link is cut and the partner isn't up close (within
    12 m, or in sight under 25 m: then "faint" answers, so up close nothing changes). Its look is faint (`minDist` 12,
    `range` 150) with `Frozen`, and the marker is gone for 0.5 s at the end of every 3 s (`minDist` hidden). The
    context gained `LinkCut` and `SecondsSinceContact`, the look `Frozen`.
  - `PartnerSignal` points `PingInstance.origin` at a scene-root object `last_contact_<name>` placed where the marker
    last followed the partner, and back at the body's own origin when contact returns. Contact is any refresh that
    isn't frozen (also up close, or with Off/Always). Distance, sight and name tag are measured to the body now, not to
    the marker. Label: "<name> · last contact 42 s", from a minute on "· last contact 2 min" (en + de), via `SetLabel`.
  - Server: `Player.Interfered` is reset when the player joins (`CreatePlayerData`) and leaves. A joining player gets
    each partner's latest `PlayerStats` (with `Interfered`) right after the pose replay, so a late joiner's marker is
    right before the partner's next stats (up to 3 s) and their vitals show at once.
  - F2's ping price now uses the real rule.
- **Verified:**
  - L1 `SignalInterferenceRulesTest` (depth 300 vs 300.01, the A0 names in and out, beacon 150 m, scanner range
    300/350/500 and power, either player), `PartnerSignalRulesTest` (frozen look, flicker phases, up close equals faint,
    Always and Off, rule order, label age).
  - L2 `DeepCutsLineTest`: the flag reaches the partner, a late joiner gets it at once with the stats, it's back to false
    after a disconnect and after a rejoin (a late joiner then gets false). Both tests fail without the server changes.
  - L3 windowless `tools/scenarios/D2-DeepCutsLine.ps1` PASS (34 checks): at 50 m the marker is faint and on Bob; at
    400 m (above Lifepod 29, `bloodKelpTwo`: depth decides) Alice's marker drops to the last contact, stays put while
    Bob moves 40 m on, the label counts up (0 s → 4 s), no name tag, the marker flickers (2 of 16 reads dark); a beacon
    spawned next to Bob ("relayed by beacon 3 m") brings contact back; picked up, contact is lost again; back at 50 m
    contact returns; in the Jellyshroom Cave at 258 m (`JellyshroomCaves`) the biome cuts the line; Alice at 400 m
    loses Bob and Bob loses Alice; Alice's setting Always shows Bob live.
  - Negative control: on unfixed `coop` the scenario FAILs (20 checks with an earlier revision whose two depth-label patterns were stricter; 18 expected now): the marker follows Bob 40 m at 400 m, no last
    contact anywhere.
- **Findings:**
  - Right after a teleport out of the lifepod, `GetBiomeString()` still said `Lifepod` at 50 m in Grassy Plateaus (the
    atmosphere override isn't cleared by a teleport). Harmless here; whether a Precursor teleporter leaves a stale
    override the same way is (H).
  - With a beacon in Bob's inventory, `get <bobId> PingInstance...` on Alice's game reaches the beacon's `PingInstance`
    under his body (`minDist` 10). The scenario reads the marker through `PartnerSignal`. `PartnerSignal` found the
    marker with the first `GetComponentInChildren<PingInstance>`, so a partner who joins carrying a beacon could, before
    the signal is attached, have had the beacon's ping taken as their marker (since F1, not seen in game). **Fixed:**
    `PartnerSignal` takes only the `PingInstance` on the object `PlayerModelManager.AttachPing` names
    `signal_<name>` (`PartnerSignalRules.MarkerObjectName`/`IsPartnerMarker`, both sides use the same name; L1
    `TheMarkerIsThePartnersSignal_NotACarriedBeacon`). The D2 scenario passed again with it (34 checks); joining while
    the partner already carries a beacon wasn't run in game (the selection is the pure function).
- **Not verified:** a scanner room in game (L1 only; also whether a scanner room reports `powered` in a game that
  doesn't simulate its base, B3); the frozen marker and its flicker on screen (windowed); a beacon thrown by the player
  (the scenario spawns one with the console, which also leaves it unattached); two game languages at once; the F2
  scenario wasn't re-run with the real rule (its spots are shallow open water).

### D3: Distress call (S, with T1) — done 2026-11-02 (branch `feat/3-t1-d3-rescue`)
- **Goal:** when your partner goes down, their marker becomes a distress signal you can follow, even where the signal
  has faded. It turns the rescue window into a race through the dark. (Decided 2026-11-02: it **pulses through**
  interference.)
- **Design:**
  - On `PlayerDowned`, every other client switches the partner's marker to the "distress" rule: full alpha at any
    distance, red (the `colorIndex` field; H that `uGUI_Pings` picks it up without `SetColor`), and the label
    "<name> · 42 s" counting down the server's window.
  - The position **pulses**: every 5 s the marker jumps to the partner's real position and stays there until the next
    pulse. It isn't a live track. Each pulse plays an existing short signal sound (pick one with the `SoundDebugger`, H).
  - Pulses ignore D2: a distress call always gets through.
  - It ends on `PlayerRevived` (back to the normal rule) or on death (Nitrox's death beacon, if
    `MarkDeathPointsWithBeacon` is on).
- **Tests:** L3, as part of T1: B goes down at 400 m; A's marker turns red, counts down, and moves only every 5 s.
- **Done (2026-11-02, branch `feat/3-t1-d3-rescue`, with T1):**
  - `DistressRule` first in `PartnerSignalRules.Rules` (before D2's `LastContactRule` and "faint"), from
    `PartnerSignalContext.Distress` (the partner has a window in `RescueWindow`). It applies in every mode, Off
    included, and through interference: `minDist` 3 m (the body is right there), `range` 1 m.
  - **"Full alpha" is 0.5:** `uGUI_Pings` lerps the icon alpha from `alphaMin` to `alphaMax` (0.5) over `range` beyond
    `minDist`, so a 1 m range gives the game's maximum from 4 m on. That is the brightest a marker gets.
  - **(H) answered: no.** `uGUI_Pings` reads `colorIndex` only in `OnAdd` (also when it is enabled again); the colour
    otherwise changes only through `PingManager.NotifyColor` → `OnColor`. `PartnerSignal` therefore calls
    `uGUI_Pings.OnColor(id, PingManager.colorOptions[2])` directly, as `PlayerModelManager` colours the marker, and sets
    `colorIndex` 2 for a re-add; at the end it puts back the old index and the player's colour. `SetColor` is never
    called (Nitrox would send it as the player's preference).
  - **Pulse:** every 5 s (the first at once) the marker's `origin` (a static object, as D2's last contact) moves to the
    body's position; a pulse also counts as contact for D2. **Sound (H answered):** `event:/interface/ping`, the metal
    detector's short ping (`LootSensor`), not on Nitrox's whitelist, so only the rescuer's game plays it.
  - Label "<name> · down · 42 s" (`Nitrox_PartnerSignalDistress`, en, de), the server's window counted down locally.
  - It ends with `PlayerRevived`, `PlayerRescueExpired` or the partner's death; the body keeps the pose until the death
    arrives.
  - **Verified:** L1 `PartnerSignalRulesTest` (D3 cases: every mode, distance and interference; rule order; pulse
    timing; label). L3 in `T1-RescueWindow.ps1`: Alice down at 400 m, Bob at 50 m with the line cut (D2): rule
    "distress" through the cut, colour index 2, label counting down; Alice moved 30 m: the marker stayed for 3.5 s, then
    the pulse put it on her; pulses at 3.8, 8.8 and 14.1 s; the ping played with each pulse; after the window ran out
    the marker went back to the normal rule.
  - **Needs a windowed check:** the red marker and its brightness on screen, the ping's volume.
- **Who is down, for each player (proposed 2026-12-11, branch `feat/downed-clarity`).** Playtest feedback: when one of
  the two was down, "the same sound plays for both of them", and neither could tell who was down or where the other
  was. Likely cause (H: read from the code, not heard; which sound the players meant isn't known): the only sound tied
  to a downed partner was the game's own player pain voice (`pain_no_tank_light`), played from the body every 4 s
  (T1/D1). The pain events are 2D (read in game 2026-12-11 with `sounds describe`: `Pain`, `Pain_no_tank`,
  `pain_no_tank_light` all `is3D` false), so it played without a direction and sounded like your own character being hurt. The rescuer got no message, and
  the downed player nothing about the partner. Proposed, for the players to confirm or veto (the body's silence, the help
  marker through D2 and over Off and the PDA toggle are design choices, not their decisions). D1's pain on ordinary
  damage is unchanged: a partner who is hurt still grunts in your game. Each role gets its own cues:
  - **The rescuer:** no pain voice from the body (`DownedPose` makes no sound). A message "Alice is down! 85 m away ·
    42 s to reach them" (`Nitrox_RescuePartnerDown`, `Log.InGame`), and the first pulse is a burst of 3 pings
    (`PartnerSignal.ALERT_PINGS`, 0.18 s apart), then one per pulse as before.
  - **The downed player:** their world should sound muffled while down (FMOD `snapshot:/LOWPASS`, unheard (H): if it is
    the game's own underwater filter, a second instance may change nothing). Started once the down is recorded and the
    server asked (never throws), stopped by every way out: revive, death, a new session,
    `Multiplayer.OnAfterMultiplayerEnd`. Their countdown names the nearest
    partner who is up and how far away they are ("You're down · 42 s · Bob is 85 m away", `DownedRules.NearestHelper`).
    Partners who are up show as **"help"** markers (`HelpRule`, after `DistressRule`): live, at full strength, in every
    mode and through interference (D2). No edge: a downed player can't move or act. They keep the partner's colour, so
    red still means "someone is down".
  - **The marker itself:** the game draws markers at 0.5 alpha at most, small at the screen edge, with the label and
    distance only while looked at. Distress and help markers are drawn at full alpha, full size at the edge (where the
    game's arrow points the way), with label and distance always on, and a short pop with each pulse
    (`PartnerMarkerEmphasis`, applied in a Postfix on `uGUI_Pings.UpdatePings`). They show even if the partner's marker is
    switched off in the PDA (the `visible` field only, put back afterwards; `SetVisible` would be sent as a preference).
  - **A revive:** "Bob revived you" / "You revived Alice" (a third player: "Bob revived Alice"), and the game's first aid
    sound (`event:/player/use_first_aid`) in the revived player's game only.
  - All new sounds are off Nitrox's sound whitelist, so they play only in the game that starts them.
  - **Verified:** build; L1 (`PartnerSignalRulesTest`: help rule in every mode and through interference, a partner who is
    down too stays red, emphasis only while someone is down, the pulse pop; `DownedRulesTest`: nearest helper); all 802
    tests pass. `T1-RescueWindow.ps1` step 2 and the first revive now assert each side's cues (no pain from the body,
    the message, 3 pings in Bob's game and none in Alice's, Alice muffled and Bob not, her countdown naming Bob, the help
    marker; after the revive the messages, the first aid sound only in her game, both markers back). **L3 windowless
    PASS (97 checks, 2026-12-11).** Read in game: `event:/interface/ping` is 3D (max 20 m; played at the camera, so it
    has no direction either), `snapshot:/LOWPASS` resolves, `use_first_aid` is 2D. **Negative control not run** (not
    enough free RAM for a second pair of games); by construction the new checks fail on `coop`: its body plays
    `pain_no_tank_light` (the old step asserted at least one), and `LastAlert`, `DownedAudioOn`, `AlertPingsPlayed`,
    `Emphasized` and the "help" rule don't exist there.
  - **(H) needs ears, windowed:** what `snapshot:/LOWPASS` sounds like (picked by name), the burst's feel, the first aid
    sound on a revive; how the full-strength marker looks at the screen edge.

### D4: Threat parity for the rest of the creatures (S probe, then fixes)
- **Question:** does a creature that A's game simulates actually hurt B? If not, one player is close to immune and no
  fear lever matters. It also decides whether "one baits, the other scans" works.
- **Today:** mostly answered by [FIX_SPEC S14](FIX_SPEC.md#s14-aggressive-creatures-ignore-players), merged into
  `coop`:
  - Before S14, a creature outside the four fully synced ones (Reaper, Sea Dragon, Sea Treader, Ghost Leviathan,
    `AI.cs:33-36`) never attacked the player whose game didn't simulate it: aggression from seeing a target only rose on
    the simulating game, and the partner's body has an invincible `LiveMixin` (`RemotePlayer.cs:516`). S14's scenario
    confirmed this.
  - Since S14, the simulating game bites the partner's body and sends the damage (`CreatureAttackedPlayer`); the other
    game no longer bites its own player with a creature it doesn't simulate; crash fish explosions are relayed;
    `AggressiveWhenSeePlayer` picks the nearest player, local or remote. Leviathans are unchanged.
  - **Tested in game:** Stalker (both lock directions, both players next to it, both games holding it aggressive),
    Biter, Sand Shark, Bone Shark, crash fish, and the Reaper (unchanged, it already bit). **Not run:**
    Crabsnake, Ampeel, Warper, Mesmer, Lava Lizard, River Prowler, Crabsquid, attacks on vehicles, creatures born in
    containment, latency.
  - **Warpers** are worse: each game spawns its own warpers and warp balls (`game:WarperSpawner.cs:31-34`, no Nitrox
    hooks), so each player meets different warpers in the Lost River. **Bleeders** are never simulated, so they do
    nothing for either player (H). Both are B1 (fixed 2026-11-03: a bleeder latches onto the partner since FIX_SPEC S15d; the warp ball stays open, S15c).
- **Probe:** extend `tools/scenarios/S14-CreatureAggro.ps1` with one case per creature on the "not run" list, both lock
  directions, plus a bite on a vehicle. Keep S14's method: wait for a natural bite, force the contact only as a
  fallback.
- **Done when:** every creature on the list either hurts both players or has a FIX_SPEC item.
- **Done 2026-11-02** (branch `feat/1-d4-threat-parity`). Scenario `tools/scenarios/D4-ThreatParity.ps1` (S14's
  helpers moved to `CreatureAggroHelpers.ps1`, shared by both), windowless. A→B = Alice's game simulates the creature,
  Bob is the target; "natural" = the creature attacked by itself, "touch" = the forced contact.

  | Creature / case | Hurts the partner? | Evidence | Outcome |
  |---|---|---|---|
  | Crabsnake A→B, B→A | Yes: bite 20, natural, both directions | In game | Partner gets no grab cinematic and not its extra 15 → FIX_SPEC S15e |
  | Ampeel A→B, B→A | Yes: shock 15 (Electrical) in the partner's own game, both directions; bite 30 relayed (A→B, natural) | In game | Its shock skips aggression and passes no dealer, so each game shocks its own player: parity |
  | River prowler A→B | Yes: bite 30, natural | In game | — |
  | Crabsquid A→B | Bite yes: 40. **EMP no**: the partner's Seamoth stays powered (disabled only in the simulating game; control B→B: disabled) | In game | FIX_SPEC S15a |
  | Lava lizard A→B | Bite yes: 30, natural (also when Bob started 15 m away with the lava shell on). Ranged lava rock: not provoked in the time box | Bite in game; ranged from code | Ranged → FIX_SPEC S15c |
  | Warper A→B (Bob infected 0.5) | Bite yes: 23.5, natural. Warp ball: no (it warps only `Player.main`) | Bite in game; warp ball from code | Warp ball → FIX_SPEC S15c, spawning is B1 |
  | Mesmer A→A (control), A→B | Bite yes: 30. **Hypnosis no**: control pulled and slowed (x0.78); no pull of Bob's body and no slowing of Bob observed (whether the body met the eye-contact check wasn't read); the code acts on `Player.main` only | In game + code | FIX_SPEC S15b |
  | Bleeder A→A (control), A→B | **No**: control attached (5 per suck); the partner's body has no attach point, 0 damage. World bleeders aren't simulated at all (B1) | In game | FIX_SPEC S15d (+ B1 whitelist) |
  | Stalker born in a containment, A→B | Spares Bob, also when touched (as intended) | In game | — |
  | **Bite on a vehicle**: Bone shark vs Seamoth, B→B (control), A→B, B→A | **Was no** (0 damage both directions: the simulating game may not change a vehicle it doesn't hold, the pilot's game never bites). **Fixed**: 30 per bite in the pilot's game, the simulator's game shows the new health, no double bite, pilot's body not bitten | In game + headless | Fixed on this branch (below) |

- **Fix (vehicles):** a creature's bite on a vehicle whose lock another player holds is sent from the simulating game as
  `CreatureAttackedVehicle` (`LiveMixin_TakeDamage_Patch`); the server relays it only from the creature's simulator
  and only to the vehicle's lock holder, whose game applies it and broadcasts the vehicle's health as usual. Games that
  don't simulate the creature no longer bite vehicles with it (`MeleeAttack_CanDealDamageTo_Patch`), as S14 did for
  players. Leviathans keep their path. No save change; one new packet (all three must run the same build).
- **Verification:** headless L2 `CreatureAttackRoutingTest.VehicleAttack_ReachesOnlyTheVehiclesLockHolder` (fails with
  the creature-lock check removed). In game: the vehicle cases fail without the fix (first run: 0 damage A→B and B→A,
  forced contact included) and pass with it; each lock direction once. On the fixed build, `D4-ThreatParity.ps1`
  passes in full (95 checks) and `S14-CreatureAggro.ps1` (its helpers moved) passes all 11 cases.
- **Later, [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M4** (2026-11-02, not verified in game): a crash fish blast
  next to the partner's vehicle is sent the same way, and a Reaper's grab of a vehicle shows in both games.
  **M5** (same day, not verified in game): both players' damage on a creature adds up, and a creature's bite or a crash
  fish blast on a creature the partner simulates reaches it.
- **Not run:** the Lava lizard's and Warper's ranged attacks (from code), Prawn suit and Cyclops bites (same code path
  as the Seamoth; whether any non-leviathan bites a Cyclops, `canBiteCyclops`, wasn't read), the Ampeel's shock on a
  partner's vehicle (no dealer, so not relayed; by reasoning the pilot's game shocks it locally, like the player
  shock), a world (not console-spawned) Bleeder, network latency.

### D5: Your own firsts (D5a S + D5b S–M)
- **Goal:** each player hears the PDA's biome and location lines when *they* get there, not when the partner does.
  (Decided 2026-11-02.) §1 rejected discovery notifications; this removes the shared narration that exists today.
- **Today (verified in code):**
  - Every story goal is relayed (`StoryGoal_Execute_Patch`). The partner runs `StoryGoal.Execute`
    (`StoryGoalExecutedClientProcessor`), which calls `PDALog.Add(key)` for PDA goals (`game:Story/StoryGoal.cs:31-49`).
  - `PDALog.Add` plays the voice line by default (`playSound = true`, `game:PDALog.cs:159-189`). So when A enters the
    Lost River, B's PDA describes it while B sits in the base.
  - Logs found in the world (`StoryHandTarget.OnHandClick` → `goal.Trigger()`) arrive the same way, as
    `StoryGoalExecuted`, and play too (until D5b). (`PDALogEntryAddProcessor` carries the pod radio and the `pdalog`
    command, not found logs; see "Found logs" below.)
- **D5a, game side (S, wave 1). Done (2026-11-02, branch `feat/1-d5a-own-firsts`); found logs were done in D5b.**
  - **Experiential goals** are the keys in `BiomeGoalData` and `LocationGoalData` (read at runtime from the trackers'
    `goalData`). Everything else syncs as today.
    - In game: 58 biome + 32 location goals, 69 distinct keys: 62 PDA, 13 Radio, 15 Story goals (counted with
      duplicates). Only **PDA** goals change; the Radio and Story ones (`Infection_Progress*`, `FindPrecursor*`) sync as today.
    - The PDA ones include more than places: `Emperor_Telepathic_Contact1-3` (location-triggered, 1200 s delay) and the
      Precursor logs on `LocationGoalData` (`Precursor_LostRiverBase_Log*`, `Precursor_Prison_*`), so each player
      hears those from their own visit too.
  - On the receiver, an experiential PDA goal completes **without** `PDALog.Add`: only
    `StoryGoalManager.main.OnGoalComplete(key)` (`ExperientialGoals`, `StoryGoalExecutedClientProcessor`). Side effects that
    hang off goal completion (unlocks, signals) still run, under the same packet suppressors as before.
    - `StoryGoal.Execute` (`game:Story/StoryGoal.cs:31-49`) is `OnGoalComplete` plus, for PDA goals, `PDALog.Add`
      whatever `OnGoalComplete` returns. `PDALog.Add` (`game:PDALog.cs:159-203`) stays silent only if the entry exists.
    - The silent path leaves this game's schedule alone. If both players were there, this player's tracker already
      scheduled the goal and removed it from its list, so the scheduled `Execute` is their only chance to hear it.
  - When B later gets there, B's own tracker fires. **Finding:** the game doesn't block it, but Nitrox did.
    - The game: `BiomeGoal.Trigger`/`LocationGoal.Trigger` check only biome or position and stay time.
      `OnGoalComplete` doesn't touch the trackers' lists; only the tracker removes a goal, after its own trigger.
    - Nitrox: `StoryGoalScheduler_Schedule_Patch` refused to schedule completed goals, so B's trigger was swallowed (L3
      failed there). Now a biome or location PDA line that isn't in this game's PDA log schedules anyway.
    - A partner's *delayed* line came as a `Schedule` packet and played from B's own scheduler. `ScheduleProcessor`
      now skips biome and location PDA lines (option on); the partner's `StoryGoalExecuted` completes it silently.
      Code-read only, not in L3 (the Kelp Forest line has no delay).
  - **(H) answered, from code:** the game keeps completed goals in the trackers after a load
    (`BiomeGoalTracker.Start`/`LocationGoalTracker.Start` copy all of `goalData`; the list isn't saved). Nitrox
    removes them on join (`StoryGoalInitialSyncProcessor.SetupTrackers`, `goals.RemoveAll(completedGoals.Contains)`).
    **For D5b:** filtering the initial PDA log isn't enough. `SetupTrackers` must keep the experiential PDA goals the
    joining player hasn't heard, and `SetScheduledGoals` must skip a partner's delayed ones, or B can't hear them after
    a rejoin.
  - **Found logs: the premise was wrong; done in D5b with a "found" flag.** `PDALogEntryAdd` doesn't carry found logs.
    It carries every `PDALog.Add` outside `StoryGoal.Execute`, which is the pod radio
    (`StoryGoalManager.ExecutePendingRadioMessage`) and the `pdalog` console command; it stays as it is, so the
    partner's radio messages still play. PDAs found in the world arrive as `StoryGoalExecuted` like any story goal
    (survivor PDAs are Encyclopedia goals, see D5b), and the receiver couldn't tell them apart, hence the flag.
  - Option `PartnerDiscoveriesSilent` (default true); false restores today's behaviour (L3 negative control). Before
    the initial sync, `CoopSettings` holds false, so packets processed then behave as today. (Since MULTINAUGHTICA_SPEC
    M2, story goals that arrive before the initial sync wait for it, so the option applies to them too.)
  - Within one session this gives the whole effect.
  - **Verified:** L1 `ExperientialGoalsTest` (classification, option off, other types, own trigger until heard).
    L3 windowless `tools/scenarios/D5a-OwnFirsts.ps1` PASS (14 checks). Alice reaches the Kelp Forest and hears
    `Goal_BiomeKelpForest` once. Bob's game completes the goal with no PDA entry, no started line and an empty
    `pdaqueue`. Bob then reaches it, gets the entry and hears the line once; Alice doesn't hear it again.
    Negative controls: `-OptionOff` fails 2 checks (Bob gets the entry and the line at once), and the build without
    the schedule fix failed 2 (Bob's own trigger swallowed). Not run: windowed games, delayed lines, location goals.
  - The `kelpforest` goto spot (75, -28, -95) is `safeShallows` on the biome map. (100, -30, 200) is `kelpForest`.
    After a teleport out of the pod, `GetBiomeString` reads `Lifepod` for a few seconds.
- **D5b, server side (S–M, wave 2). Done (2026-11-02, branch `feat/2-d5b-heard-goals`).**
  - **Why it's needed:** on join, the initial sync restores the whole PDA log silently with `PDALog.Deserialize`
    (`PdaInitialSyncProcessor.cs`, `RestorePDALog`). A line the partner triggered in an earlier session is then already
    in your log, so `PDALog.Add` finds it when you get there and stays silent. With daily sessions, most lines would
    be lost without D5b.
  - **Heard set:** `Player.HeardGoals` (saved, field from A1). `StoryGoal_Execute_Patch` flags a game's own execute of
    a biome or location PDA line (`StoryGoalExecuted.Experiential`, classified by `ExperientialGoals` from the game's
    goal data); `StoryGoalExecutedProcessor` adds it to the *sender's* set. A relayed goal never counts: the partner's
    game applies it under `PacketSuppressor<StoryGoalExecuted>` and sends nothing.
    - **Why a flag and not a server-side list:** the classification lives in the game's assets (`BiomeGoalData`,
      `LocationGoalData`), which the server doesn't load; the game already reads it for D5a. A hard-coded server list
      would be a second copy that can drift. The server needs no world-level list either: every biome or location line
      in the shared PDA log got there from someone's flagged execute, so the union of all players' heard sets holds
      them all.
  - **Initial sync:** `OwnFirsts.UnheardBy` = lines in any player's heard set that the joining player hasn't heard;
    `PdaManager.GetInitialPDAData` leaves them out of the joining player's PDA log (option off: nothing left out).
    The game then (option read from the packet's `CoopSettings`, because `PlayerInitialSyncProcessor` may run later):
    - `SetupTrackers` keeps a completed biome or location PDA goal in its tracker when it isn't in the PDA log the
      server sent (`ExperientialGoals.StaysInTracker`), so this player's visit still fires it; D5a's schedule rule then
      lets it play.
    - `SetScheduledGoals` skips pending delayed biome and location PDA lines, as `ScheduleProcessor` does in session.
      **Limit:** the server doesn't know whose trigger scheduled one, so a player's *own* pending delayed line is
      dropped on rejoin too; their tracker keeps the goal, so it fires again (delay restarted) the next time they're
      there. Read in game: the biome and location PDA lines with a delay are `Emperor_Telepathic_Contact1` and `2`
      (1200 s), `Goal_BiomeJellyCave2` (2800 s), `Emperor_Telepathic_Contact3` (10 s) and
      `Precursor_Prison_MoonPool_Log1` (3 s). An owner on `NitroxScheduledGoal` would fix it (a save-format
      addition); not done.
  - **Saves from before D5b:** every player's heard set is empty, so their existing log entries are in nobody's set and
    stay shared as before (no line re-heard, none recovered). Only lines heard from now on are per player.
  - **Found logs:** `StoryHandTarget.OnHandClick` only calls `goal.Trigger()`, which adds the goal to
    `StoryGoalScheduler.schedule`; the scheduler's `Update` executes it on a later frame (`game:Story/StoryGoal.cs`,
    `game:Story/StoryGoalScheduler.cs`). So `StoryHandTarget_OnHandClick_Patch` remembers the key of a PDA or
    Encyclopedia goal it scheduled, and `StoryGoal_Execute_Patch` sends `StoryGoalExecuted.Found` when it executes.
    - **Finding (read in game):** the survivor PDAs in wrecks and at lifepods are **Encyclopedia** goals, not PDA
      goals (`Wreck17_KelpForest_PDA1` → `InnerBiomeWreckLore2`, `Wreck15_SafeShallows_PDA1` → `InnerBiomeWreckLore1`,
      `EscapePod_3_PDA_SeaglideCompass` → `Lifepod3`; all without delay). `StoryGoal.Execute` plays them through
      `PDAEncyclopedia.AddAndPlaySound` (`game:PDAEncyclopedia.cs:142`): `Add(key, verbose: true)`, whose popup
      (`uGUI_PopupNotification.OnEncyclopediaAdd`) plays the entry's sound, plus `PDASounds.queue.PlayQueued`.
    - The partner's game (option on) completes the goal, then for an Encyclopedia goal `PDAEncyclopedia.Add(key,
      false)` and the databank's "new" marker (`NotificationManager` group Encyclopedia, what verbose adds besides the
      popup); for a PDA goal `PDALog.Add(key, playSound: false)` (`game:PDALog.cs:159`: no voice line or subtitles,
      timestamped now, with the log notification). Later joiners get them from the shared databank and PDA log as
      before. The finder's `PDAEncyclopediaEntryAdd` (verbose) comes after the goal and finds the entry there.
  - **Small effects:** after Bob hears a line Alice heard first, the server keeps Alice's timestamp, so Bob's entry
    shows her time after his next rejoin. A player who heard a partner's line while the option was off has no heard
    record for it and hears it again from their own visit once the option is on.
- **Tests:**
  - L1: classification of keys.
  - L2 (D5b): `heardGoals` per player, the initial-sync filter, `SaveLoadRoundTrip`.
  - L3 (D5a): A teleports into the Kelp Forest (an early biome line); B's PDA queue stays empty (bridge read of
    `PDASounds.queue`, from A0); B teleports there and hears it once. D5b adds (`D5b-OwnFirstsAfterRejoin.ps1`): B
    rejoins before going there, then still hears it once; A picks up a found PDA, B gets the entry without the line.
  - **Verified (D5b):** L1 `ExperientialGoalsTest` (flag, found types, `StaysInTracker`), `OwnFirstsTest` (the
    left-out set, option off). L2 `OwnFirstsRejoinTest`: only the sender's flagged execute is heard, the heard set
    survives a restart, a joiner who hasn't heard the line doesn't get it in the PDA log and one who has does, option
    off sends it, `Found` is relayed (fails without the server change). `PlayerDataSaveLoadTest` (A1) covers the saved
    set. L3 windowless `tools/scenarios/D5b-OwnFirstsAfterRejoin.ps1` PASS (21 checks): after a server restart Bob
    has the goal completed, no entry and the goal in his tracker; at the Kelp Forest he hears it once and Alice
    doesn't; Alice picks up the wreck PDA, Bob's databank gets it with no voice line started or queued. Negative
    control on the code before D5b: 5 checks fail (Bob gets the entry on rejoin, his tracker loses the goal, he never
    hears it; he hears Alice's found log). Not run: windowed games, delayed lines after a rejoin, location goals,
    PDA-type found logs (none seen in game), `-OptionOff` in game (covered headless).

### D6: Lights in the dark (S probe, then fixes)
- **Goal:** at night and in caves you see your partner's light from far off: the flashlight beam, the Seaglide light, a
  flare they threw. When it goes out, you notice. (Decided 2026-11-02.)
- **Today:**
  - The held tool is drawn on the partner's body (`PlayerHeldItemChangedProcessor.cs:82-108`). Its layer is set to
    `viewModelLayer` (H: does that hide its light or beam from your camera?).
  - Light toggles are synced: flashlight (`FlashLight_onLightsToggled_Patch` → `ToggleLights`), Seaglide
    (`Seaglide_onLightsToggled_Patch`), vehicles (`ToggleLights_SetLightsActive_Patch`). Flares have `FlareMetadata`.
- **Probe:** at night, A holds a lit flashlight, then a Seaglide, then throws a flare, at 20, 60 and 120 m from B. Take a
  screenshot from B each time. Also check a light that was switched on *before* the tool was drawn.
- **A0 probe (2026-11-02, windowless, light state read in both games):**
  - The layer isn't a problem: B's main camera renders the `Viewmodel` layer (8), where the partner's tool sits.
  - Flashlight at 20, 60 and 120 m: B's copy has `lightsActive` true and the same spotlight as A's (enabled,
    intensity 1, range 50). Switched off or on while put away and then drawn: B matches A both times. Seaglide: same
    state on both (lights off by default, range 40).
  - **Thrown flare: not synced in this run.** A's flare landed lit; 5 s later B still had it as A's inventory item,
    unlit, at A's position. The throw was started by calling `Flare.OnToolUseAnim` (the animation event a windowless
    game doesn't fire), then the game's own `Throw` → `Pickupable.Drop` ran. (H) until a windowed throw confirms it.
  - With the flashlight put away (first run), B's copy read `lightsActive` false while A's read true; once drawn
    they matched.
  - No screenshots: a windowless game crashed around a night screenshot (TESTING.md). Whether the light is still
    drawn at 60–120 m (culling) needs windowed screenshots.
- **Fixes from the probe**, for example the layer, the light state when a tool is drawn, or the culling distance. Keep
  vanilla light ranges; don't make lights brighter.
- **Downed:** a downed player's held light stays on. It helps the rescue, and it goes out when they die.
- **Flare fixed 2026-11-02** (branch `feat/1-remote-player`); the drawn-at-distance question stays open.
  - **Cause (verified in game, windowless):** `FlareMetadata` applies fine. Thrown 20 m from B, the flare burns in both
    games (lit, light on, out of A's hands in B's game). Thrown 120 m from B it lands in a cell B hasn't loaded:
    `EntitySpawnedByClientProcessor` sends the respawn only to players who `CanSee` the new cell, so B got nothing and
    his copy stayed unlit in A's inventory (A0's observation). When B swam over, the cell's spawn brought it in lit.
    Any item dropped or thrown out of the partner's loaded cells left the same copy in the dropper's inventory.
  - **Fix:** the server now sends `EntityDestroyed` to every other player who could see the item's previous record
    (an inventory or locker item, or a loaded cell) but can't see the new one. Their copy goes; the cell's spawn brings
    it back when they come near. Vanilla light ranges are untouched.
  - **The A0 throw, explained:** `Flare.OnToolUseAnim` only throws a flare that is *drawn*. A flare of a stack that has
    no quick slot (`GetSlotByItem` -1) can't be selected; called on it in the inventory, it lights up but never runs
    `Throw` (its `Update` doesn't run while inactive). The scenario picks a flare that has a slot and asserts it was
    thrown.
  - **Verified:** L2 `DroppedOutOfSightTest` (B without the cell gets `EntityDestroyed`, no spawn; B with the cell gets
    the force respawn and no destroy; fails without the fix). Windowless L3 `tools/scenarios/D6-ThrownFlare.ps1` PASS
    (14 checks: 20 m lit; 120 m gone from A's inventory in B's game; lit when B comes near). Negative control in game:
    the same run without the fix fails only the 120 m check.
  - **Open (windowed only, not run):** whether the flashlight, Seaglide light and flare are *drawn* for B at 60–120 m
    (culling, light range), with night screenshots. The downed light (T1). Seen, not changed: the destroy also makes the
    partner's scanner room forget a resource dropped out of their cells until the cell loads it again; and if their game
    is spawning a batch at that moment, `MarkForDeletion` could skip a spawn of the same id until the next cell load.

---

## 9. Cozy home

### R1a: Small comforts (S) — done 2026-11-02 (branch `feat/1-r1a-small-comforts`)
- **Sleep:** `SleepManager` already waits for everyone, but says only "{SLEEPING}/{TOTAL} players sleeping" (`en.json:96`).
  Name who's still awake: "Waiting for <name>…".
- **Eating and drinking:** the game has no eating animation, only a sound (`game:Survival.cs:187`). Those sounds are marked
  not synced in `SoundWhitelist_Subnautica.csv:376-378`. Turn them on with about a 10 m radius, so you hear your partner
  eat.
- **Tests:**
  - L2: sleep flow: A in bed, both see "1/2" with the right name; B in bed, sleep completes; a disconnect mid-wait.
  - L1: whitelist entries.
- **What was built:**
  - `SleepStatusUpdate` carries `AwakePlayerNames` (connected players not in bed, sorted). The client builds the text:
    new key `Nitrox_SleepingPlayersWaitingFor` ("{SLEEPING}/{TOTAL} players sleeping. Waiting for {PLAYERS}…", en +
    de); with nobody awake it keeps `Nitrox_SleepingPlayers`. The other 37 language files show the English line for the new
    key: `Language_LoadLanguageFile_Patch` loads `en.json` first as the fallback, so their files stay untouched.
  - `SleepManager` on disconnect: counts the remaining *joined* players (before: raw sessions, `NewSessionTotal`,
    which also counted someone still in the join queue) and leaves the leaver out explicitly, because the session
    cleaners run in no fixed order and `PlayerManager` may not have dropped them yet. It now also sends a status when
    the only sleeper leaves (before: nothing, so the last status still counted them in bed). The client shows nothing
    for a status with nobody in bed, so this keeps the packets consistent; the earlier "Waiting for…" line simply
    fades from the message log.
  - `event:/player/eat`, `drink`, `drink_stillsuit`: synced, 10 m, not global (the partner must be in the same base or
    vehicle, or both outside, like `bubbles`).
- **Findings (read, not guessed):**
  - `Survival.Eat` and `Survival.Use` play `TechData.GetSoundUse(techType)` through `FMODUWE.PlayOneShot` at
    `Player.main.transform.position`. The default is `event:/player/eat` (`game:TechData.cs:141`); the game's
    `Balance/TechData` (in `resources.assets`) overrides it with `drink` (water items, e.g. disinfected and big filtered water),
    `drink_stillsuit` and `use_first_aid` (first aid kit, left as is).
  - The whitelist flip is enough: `FMODUWE_PlayOneShotImpl_Patch` sends whitelisted paths as `FMODAssetPacket`; the
    server's `FMODAssetProcessor` forwards it to players within the radius and the same sub root, with the volume
    scaled by distance; the client's `FMODAssetProcessor` plays it at the eater's position via
    `FMODEmitterController.PlayEventOneShot` (`FMODUWE.GetEventImpl`, which isn't patched, so no echo).
  - Not changed, noted: the server's `FMODAssetProcessor` writes the scaled volume back into the shared packet inside
    its loop, so with three or more players a later recipient gets an already-scaled volume. Harmless for two players.
- **Verified:** headless. L2 `SleepStatusTest` (A in bed → both get 1/2 with `["Bob"]`; B in bed → 2/2, then
  `SleepComplete`; awake player leaves → sleeper sleeps; sleeper leaves → status 0/1) and `EatingSoundTest` (6 m: the
  partner gets the sound at the eater's position; 15 m: nothing). L1 `FMODWhitelistTest`, `SleepStatusUpdateProcessorTest`
  (text from `en.json`). Negative controls: with the old CSV the whitelist tests and `EatingSoundTest` fail; with the
  old disconnect early return the sleeper-leaves test fails; the other sleep tests need the new packet field to
  compile. **Not verified:** hearing the sound and seeing the message in a real game. No `tools/scenarios/` script was
  written and no game rig was run for this item, on purpose (headless-only build pass). The eating sound takes the same
  path as `bubbles` and `cold_damage` (volume scaled by distance on the server, then by FMOD on the client), so if it's
  too quiet in play, that's this shared path. Seen, not changed: `it.json` uses `{DORMENDO}/{TOTALE}` in
  `Nitrox_SleepingPlayers`, so Italian shows the placeholders unfilled.

### R1b: See each other sit, sleep and use things (adopt upstream PR #2859, L) — done 2026-11-03 (branch `feat/4-r1b-cinematics`)
- **Why it was off:** all remote-player cinematic sync patches had been in `#if false` since 1.8 (#2349 → #2287: benches
  broke and players got stuck after animations), so the partner didn't see you lie down or climb a hatch.
- **What was built:** upstream PR #2859 (head `3bc00d9a`) merged into `coop` (`--no-ff`; conflicts in `RemotePlayer`
  with T1/R2b and in `EntityMetadataUpdateProcessor` with B3, resolved in the merge commit), then fixed in separate
  commits:
  - **Hatch state per player name.** #2859 kept who has opened each escape pod hatch (`EscapePodMetadata`, two new
    lists) as session ids: connection indexes, reused, and written to the JSON save as `{"IsPlayer":true}`, read back
    as 0. The lists now hold player names (how the server keys saved players). The server doesn't trust the names a game
    sends: a non-empty list means "the sender used it", and the sender's name is added (`MergeEscapePodMetadata`), so a
    game can neither mark nor clear another player. Old saves load with empty lists (the JSON serializer passed the
    missing members as null; guarded in the constructor). No save upgrade needed: the lists are new.
  - **One pose lock.** `RemotePlayer.IsPoseLocked` is "downed (T1) or in a cinematic", and the body's
    `AnimationController` reads it every frame (`IsPoseLocked` delegate) instead of having `UpdatePlayerAnimations`
    assigned from it, so ending a cinematic can't unfreeze a downed body and a revive can't unfreeze a seated one. Only a
    cinematic skips `UpdatePosition` (T1 decided the downed body follows its player). `SetInCinematic` also zeroes the
    body's rigidbody velocity: the partner's game sends no movement during a cinematic, so the last velocity would carry
    the body off a bench seat, where it is placed once.
  - **Arm writes through `SetArmState`.** #2859's `cinematics_enabled` (bench, cinematic call, bed, bed initial sync)
    and the gun terminal's `using_tool_first` go through `RemotePlayer.SetArmState(..., cinematic: true)`, which always
    writes. The partner's own arm states (R2b's synced states, the held item's flags) are kept but not written while a
    cinematic holds the body, and written back when it ends (R2b sends on change only, so dropping one would leave the
    arms wrong afterwards). The downed pose holds none back (T1).
  - **Lock lifecycle** (`CinematicLocks`):
    - #2859 downgraded the lock on the entity above a controller to transient at *every* cinematic end, whoever had
      taken it: the Cyclops helm lock after the sit-down at the helm, the bench seat, the cuddlefish (P1). Now only locks
      the three cinematic patches took themselves are given back.
    - A bed side was downgraded when the lie-down ended, so the partner could lie on the same side. It now stays
      exclusive until `Bed.ExitInUseMode`.
    - Cinematics under a Cyclops, a base, a vehicle, a docking bay or a creature take no lock
      (`CinematicLocks.UsesLock`): those ids are the helm/simulation locks. As merged, a ladder, hatch or docked Seamoth
      in the Cyclops would have been denied while the partner steers (T4), and a base hatch would have locked the whole
      base and moved B3's power producer. The Cyclops' docking bay has an id of its own; its docking cinematic starts
      from `VehicleDockingBay.LateUpdate`, and the lock round trip held it back (seen windowless: S6 docked 1 of 5 times
      and undocked none; passes again with the exemption).
      Cinematics left to other systems (`PlayerCinematics`' blacklist: the intro, a reaper's grab, bench and chair) take
      none either: the intro is under the escape pod, so two new players would have competed for the pod's lock.
    - The start patch synced cinematics started for another player or none (`VehicleDockingBay.LateUpdate` starts one
      with `null`) and replayed them with `Player.main` after the lock: now only the local player's.
  - **Late joiner in bed.** `BedSleepInitialSyncProcessor` poses a partner already in bed from their bed-side lock in
    the join payload, but the server put only global root entities' locks there, and a side's id (`BedLockId`) is no
    entity: it never found one. The join payload now also carries the other players' exclusive locks on ids the server
    has no entity for (`EntitySimulation.AssignGlobalRootEntitiesAndGetData`), and the processor takes only exclusive
    ones (the transient lock left after getting up isn't a sleeper).
  - **Bed time skip.** #2859's bed patch let vanilla `EnterInUseMode` run: `DayNightCycle.SkipTime` sets the sleeper's
    `dayNightSpeed` to 79.2 until server time passes `skipModeEndTime` (396 game s) or the bed is left, and
    `ThermalPlant` (`game:ThermalPlant.cs:68`) and `FiltrationMachine` (`:234`) read it directly: 79× production in that
    game. Back to `coop`'s full replacement (no local skip; the server's `SleepManager` skips time for everyone).
  - **Bench** (found on the rig): `Bench_OnHandClick_Patch` sent "sitting down" after the lock even when the game then
    refused the sit (e.g. the player counted as in water); since #2859 that froze the partner's copy at the bench. Now
    it's sent only if the sit cinematic started, else the seat lock goes back to transient. #2859 put the copy at the
    seat's `player_target`, which in the watching game is in its rest pose (that game's seat isn't animated): 1.2 m below
    the sitter (measured). A bench cinematic now lets movement packets place the body (`SetInCinematic(followsMovement)`);
    the sitter's game sends where they sit once the sit-down cinematic ends.
  - `bridge.ps1 diff` leaves the pod's hatch lists out of the metadata comparison (each game reports only its own).
- **Findings and decisions:**
  - Dropped guard in `MultiplayerCinematicController.CallStartCinematicMode` ("local player occupies the animator"):
    kept dropped. Every pod hatch and ladder locks the pod's id, so two players can't be in pod cinematics at once; the
    second gets "Another player is interacting with that object" until the first is through (a few seconds, by design).
    For Cyclops and base hatches (no lock now) two players on one hatch at once could still share its animator (H).
  - #2642's review points: per-frame logging, the extra bed packets and the string session id are gone; the serializer
    covers the new packet field; the save test and per-pod state are now done (above).
  - Not changed (H, from #2859's author and #2642): direction changes while swimming look choppy; Cyclops movement
    stutters; bulkhead door, purple tablet in hand and Cyclops moonpool cinematics unchecked.
  - The intro patch (`uGUI_SceneIntro_IntroSequence_Patch`, upstream, not #2859) still writes `cinematics_enabled`
    straight onto the partner's animator; left alone.
- **For R2c (tool effects):** while a cinematic holds the partner's body, R2b's `using_tool` is held back by
  `SetArmState` and replayed afterwards: start tool effects from what `SetArmState` writes, or test `InCinematic`, so a
  beam doesn't play from a seated body.
- **For T5 (Seamoth hitch):** don't use `SetInCinematic` for a hitched body (it skips `UpdatePosition`, freezes the
  animator through `IsPoseLocked`, and `SimulationOwnershipChangeProcessor` clears it on the vehicle's lock changes).
  #2859's docking and undocking processors set it on the *pilot*, keyed on the vehicle's id, while docking; a hitched
  passenger needs its own handling there.
- **Verified:**
  - L1: `EscapePodHatchUseSurvivesSaveAndLoad` (failed on #2859's session-id lists: `IsPlayer` false after load),
    `EscapePodSavedBeforeR1b_LoadsWithNoHatchUse` (failed with null lists before the guard); `PacketsSerializableTest`
    covers `PlayerCinematicControllerCall.AnimationParameters` (no faker change needed).
  - L2: `EscapePodHatchUseTest` (rejoin under a new session id after another player joined, restart, forged and empty
    updates; fails with #2859's union merge: "Carol" kept); `CinematicLockTest` (per-side bed locks, the late joiner's
    payload, the side freed after getting up, fails without the server change; the cinematic call relayed with its
    parameters).
  - L3 windowless `tools/scenarios/R1b-SeeEachOtherSit.ps1` **PASS (41 checks, fresh world)** on the fixture `s7-machine-base`
    (Alice builds a bench and a bed in its room): sit down and stand up 10 times, each time Bob's copy is held in the
    cinematic with `cinematics_enabled` and `bench_sit`, within 0.5 m of where Alice sits (0.01 m), and lets go; Alice
    never stays in cinematic mode, and the copy follows her again afterwards (#2287). Bed: Bob sees Alice lie down
    (`bed_down_left`), no local time skip in Alice's game, Bob can't take her side, lies on the other one, both sleep,
    get up, both copies let go and follow again. Escape pod top hatch: Bob is turned away while Alice is on the ladder,
    then climbs; each copy is held during the other's climb. Windowless games fire no animation events, so a cinematic
    that doesn't end on its own is ended through the bridge (`OnPlayerCinematicModeEnd`); the room is narrow, so the
    scenario shifts the bed a few centimetres in both games until the game offers both sides. **Negative control** on
    `coop` (without #2859): 14 of 40 fail (no held pose or `cinematics_enabled` for the bed and the pod, Bob lies down on
    Alice's side, Bob isn't turned away at the ladder). Regression, windowless on this branch: S3 PASS (10), T1 PASS
    (73), T4 PASS (56), S6 PASS (14, after the docking bay fix).
- **Not verified:** anything windowed: how the poses look (bones don't move windowless), the bench seat height with
  the movement-placed body, the sleep fade, choppy swimming or Cyclops stutter. The escape pod's first-use hatch
  scenes (Debug builds skip the intro, which leaves both hatches used, H), so the per-player first use is covered by
  L1/L2 only. A late joiner arriving while the partner sleeps (L2 covers the payload, not the pose). The gun terminal
  (`using_tool_first`, `cured`) and story cinematics. Two players on one Cyclops or base hatch at once (no lock there,
  H). A real exit-key stand-up (the scenario calls `Bench.ExitSittingMode`).

### R2: The partner's body reads right (from the basics sweep, §12.1)

Principle 1 says the partner's state shows through the world. Today their body shows walking, swimming, equipment,
the held tool and vehicles correctly, but **only two animator values are synced**: `is_underwater` and
`player_infected`. Everything else comes from velocity, held-item packets and vehicle state. The local
`ArmsController.Update` is skipped on the partner's body (`ArmsController_Update_Patch.cs:9-22`), so nothing that it
sets ever reaches them.

- **R2a: Pose and held item survive a rejoin (S)** — done 2026-11-02 (branch `feat/1-remote-player`).
  - The server keeps only the *last* animation change, overwriting the one before
    (`Nitrox.Server.Subnautica/Models/Packets/Processors/AnimationChangeEventProcessor.cs:12`). After the infection reveal,
    a rejoining player can see the partner swimming while they stand in a base.
  - The held item isn't stored at all (server `PlayerHeldItemChangedProcessor.cs:9-14`), so the partner has empty hands
    until they switch items.
  - Fix: keep a map of animation type → state plus the held item id per player, and replay both on join. In memory
    only, no save change.
  - **What was built:** the server `Player` keeps `Animations` (type → state) and `HeldItem` (the latest draw packet;
    cleared on put-away of that item). Both are cleared when that player joins again: their game starts with empty
    hands and sends its underwater state anew. `JoiningManager` sends them to a player once their initial sync is done
    (`ReplayOtherPlayersPoseAsync`, after `PlayerJoinedMultiplayerSession`), as ordinary `AnimationChangeEvent` and
    `PlayerHeldItemChanged` packets: by then the game has the partner's body and inventory, and its usual processors
    apply them. No client change. The first-use flag isn't replayed (the first-use animation would play again).
  - **Finding (from code):** the infection reveal isn't a pose. The game plays it with `SetTrigger("player_infected")`
    once (`game:Player.cs:2409`); Nitrox relays it as `INFECTION_REVEAL ON`. Kept as the player's animation (before R2a
    too, when it was the last change), it would play again on the partner's body for every late joiner. It is now
    relayed live only, not kept in `PlayerContext.Animation` or the map.
  - **Verified:** headless. L2 `PartnerPoseReplayTest`: a late joiner gets the standing pose and the held flashlight
    (no first-use flag), no reveal, and the join payload's pose is the standing one; a put-away item isn't replayed; a
    rejoin starts empty. Negative controls: without the replay call both tests fail; with the reveal kept, the first
    fails. **Not verified in game:** the rejoin itself (B rejoins, A's body stands and holds the tool). The packets are
    the ones the game already applies live.
- **R2b: Arm states (M)** — done 2026-11-02 (branch `feat/2-r2b-arm-states`). Sync `using_tool`, `using_tool_alt`,
  `using_builder`, `using_pda`, `on_surface`, `jump` and `diving` (`game:ArmsController.cs:255-261,454-577`) as new
  `AnimChangeType` values, sent on change from a watcher like `UnderwaterStateTracker`. The partner then visibly scans,
  builds, welds, cuts, opens the PDA, swims at the surface (#2281) and jumps. No new packet; `PacketsSerializableTest`
  covers it.
  - Also call `ArmsController.Reconfigure(tool)` on the partner's body when a tool is drawn or put away, for aim and
    the two-handed grip (done; the aim checked windowless, the grip not, see below).
  - **A0 probe (2026-11-02, windowless, `animator` on both games):** with the PDA open, A's own animator has
    `using_pda` true, B's copy false. With the scanner or builder drawn, A has `holding_tool` true, B false;
    `holding_scanner`/`holding_builder` and `using_tool_first` do reach B (held-item packet). `using_tool` stayed false
    on A's *own* animator in the samples taken while A scanned a fish (the scan completed), so check the sender side of
    `using_tool` windowed before relying on it (H). Add `holding_tool` to R2b's list.
  - **What was built:**
    - Nine new `AnimChangeType` values: the seven above plus `holding_tool` and `diving_land` (written next to `diving`
      by the same `UpdateDiving`). `ArmStates` maps each to its animator parameter.
    - **Sender:** `ArmStateTracker` reads the local player's own arms animator in `LateUpdate`, i.e. whatever the game
      wrote there (`ArmsController.Update`, `ConditionRules`, the PDA), instead of recomputing the game's conditions.
      `ArmStateWatch` (pure) sends every state once after loading, then on change. An "off" is sent only after the value
      has been off for 0.15 s: a click tool sets `using_tool` for one frame (`GUIHand.usedToolThisFrame` is set on the
      button's down frame only, `game:GUIHand.cs:185,299`), so an on and an off would often reach the partner in the
      same frame and their animator would never see the on, and a flickering value would cost a packet per frame.
    - **Receiver:** `RemotePlayer.SetArmState(parameter, value)` is the **single entry point** for arm writes on the
      partner's body: the synced states and the held-item processor's `holding_<tool>` and `using_tool_first`. The
      `if (!InCinematic)` of #2859 and T1's downed-pose lock go there. A change of `holding_tool` or a `holding_<tool>`
      calls `ArmsController.Reconfigure` with the tool plugged into the hand (none while `holding_tool` is off, which
      the sender's game already turns off while the PDA is open).
    - **Server:** keeps the latest state per type for late joiners (R2a's map), except the infection reveal and the fall
      states `jump`, `diving` and `diving_land` (`AnimChangeTypeExtensions.IsReplayedToLateJoiners`). The join
      payload's pose (`PlayerContext.Animation`) is now the underwater state only; before, it was whichever type came
      last.
  - **Findings (from code unless said):**
    - `jump` is not a trigger: `ArmsController.Update` sets it every frame to `Player.GetPlayFallingAnimation()`, true
      while the player has been falling out of water for 0.45 s (`game:Player.cs:1642-1653,1660-1667`). Synced as a plain state.
    - `using_builder` has no writer in the game: `ArmsController.SetUsingBuilder` has no caller. Building shows as
      `using_tool` (`BuilderTool.GetUsedToolThisFrame` returns `isConstructing`). Synced anyway; it stays off.
    - `Reconfigure` is safe on the partner's body once `ArmsController.Start` has run (checked: the method touches the
      body's own IK, aimers and bleeder target, which `ArmsController_Update_Patch` already uses every frame). Its
      no-tool branch reads the *local* player's PDA (`Start` takes the local player), like the existing world-target
      reconfigure in that patch. The patch's world-target path calls `Reconfigure(null)`, which would drop a tool's IK
      if a vehicle or chair change came while a tool was out (tools are put away there; not handled).
    - Windowless (seen): opening the PDA puts the held tool away (`PDA.Open` → `Inventory.ReturnHeld`), so
      `holding_tool` and `holding_<tool>` go off on both sides. The scanner and builder have no hand IK targets; what
      `Reconfigure` changes for them is the right arm's aim (`rightAim.shouldAim`), which now matches on both sides.
      `using_tool` can't be produced on the sender windowless (`GUIHand.GetUsingTool` needs
      `AvatarInputHandler.IsEnabled()`, false without a locked cursor).
  - **Verified:** L1 `ArmStatesTest` (initial send, on-change, the off delay with a one-frame click and a flicker, the
    replay predicate). L2 `PartnerArmStatesReplayTest`: a late joiner gets the PDA, surface and holding states and not
    the fall; fails on the old processor. **L3 windowless `R2b-PartnerArms.ps1` PASS (45 checks)**: PDA, scanner and
    builder drawn (with the arm aim), surface, a 40 m fall into the sea (`jump` and `diving` seen on B's copy), and a
    rejoin of B with the PDA open at the surface. Tool use (`using_tool`, `using_tool_alt`, `using_builder`) was driven
    on A's own animator with her `ArmsController` off, since the game never sets it windowless. Negative control: on
    unfixed `coop`, 12 of 33 checks fail (no rejoin). **Not verified:** a real tool click or weld through input, how the
    poses look (bones don't move windowless), a fall onto land (`diving_land`), the two-handed grip of a tool that has
    hand IK targets, and a late joiner arriving while the partner has a tool out (the replay sends `holding_tool` before
    the held item; `SetArmState` recomputes the arms on either, from code). Needs a windowed run.
- **R2c: Tool effects (M–L)** — done 2026-11-03 (branch `feat/4-r2c-tool-effects`). Each tool plays its beam or sparks
  only for the local user (`game:BuilderTool.cs:362`, `Welder.cs:61`, `LaserCutter.cs:100`, `ScannerTool.cs:146`, the
  Seaglide propeller `Seaglide.cs:110-117`). Play them on the partner's body when R2b's `using_tool` turns on.
  - **What was built:** `RemoteToolEffects`, a component on the partner's body (one line in `RemotePlayer`; separate from
    B6's cannon beams). Each frame it reads the body's animator, i.e. what `SetArmState` wrote, and plays the effects of
    the tool plugged into the hand while `holding_tool` and `using_tool` are on (the scanner also on `using_tool_alt`),
    never while a cinematic holds the body (R1b keeps a `using_tool` from before the cinematic in the animator). The
    decision is pure (`RemoteToolEffectRules`); it stops the effects on the tool it started them on, also when the tool
    is put away or swapped.
    - **Scanner:** `scanBeam` on and the scan loop (`scanSound`). Not `ScannerTool.SetFXActive`: it also lays the scan
      overlay on the *local* player's scan target. `LateUpdate` is behind `isDrawn`, so nothing turns them off.
    - **Builder:** `BuilderTool.LateUpdate` is *not* behind `isDrawn`: on the partner's copy it runs every frame and
      turns the beams and the build loop off unless its `constructable` is set, which only the local player's building
      does. `BuilderTool_LateUpdate_Patch` (prefix) hands it the ghost the partner builds, and the game then draws the
      beams to random construction points, the nozzles, the sound and the bar as for its own player. The ghost: the one
      whose `ModifyConstructedAmount` from another game was applied last (`BuildingHandler.ProgressConstruction` notes it;
      the sender throttles it to every 0.1 s while building, also while taking apart), within 1 s and 30 m (the builder's
      reach). No such ghost, no beam (the sender also has none without a target).
    - **Welder and laser cutter:** `fxControl.Play(index)` with the index from the partner's `is_underwater` (the game
      reads the local player's), `StopAndDestroy(0)` to stop, only with `MiscSettings.flashes`. The welder's loop
      (`weldSound`) plays; the cutter's light goes on and flickers as in `LaserCutter.RandomizeIntensity`.
    - **Sounds:** `tools/scanner/scan_loop`, `tools/builder/loop` and `tools/welder/weld_loop` aren't in
      `SoundWhitelist_Subnautica.csv`, so they weren't relayed, and playing them on the copy sends nothing (the FMOD
      patches only send whitelisted paths). `tools/lasercutter/cut_loop` and `cut_end` are whitelisted; `cut_loop` is already
      relayed on the cutter's entity (`FMODASRPlayer.Play` → `PlayUI`, patched), so the copy doesn't play either. Whether
      `cut_end` (`Utils.PlayEnvSound`) is relayed wasn't traced (H).
  - **Findings:**
    - `ScannerTool.animator` and `BuilderTool.animator` are null in the prefabs (seen windowless, both games), so the game
      never animates those tools' own nozzles from code; nothing to sync there.
    - The welder's and cutter's effects are `spawnOnPlay`, `lateTime` and `fakeParent` emitters (`VFXFakeParent` on the
      tool's `SparkEmit`): each play spawns a new instance, `StopAndDestroy` removes it. On the partner's copy the
      instance sits at the tool's tip (measured 0 m), not at the world origin.
    - Decision: the welder's sparks and the cutter's beam play while the partner holds the button, also with nothing in
      front of them; the sender's game shows them only while it actually welds or cuts a target (`Welder.Weld`,
      `LaserCutter.LaserCut`, from an animation event). Their sound already plays while the button is held, so the
      partner hears the tool anyway; finding the target from the copy's aim isn't worth it for that.
    - **#2463** (a ray from the world origin while cutting a sealed door) is *not* shown fixed: it is seen by the cutting
      player, and windowless nothing renders. Suspect (H): `LaserCutObject.SetCutFxPosition` runs in every game that
      receives the door's metadata (`SealedDoorMetadataProcessor` calls `ActivateFX`) and moves the *local* player's
      `armsController.lookTargetTransform` to the door, and uses the local player to pick the door's front or back side.
      Needs a windowed check.
    - **Seaglide: not built.** It never sets `using_tool` (no `GetUsedToolThisFrame`); its `Update` isn't behind
      `isDrawn` and recomputes `activeState` from `usingPlayer` and the local input every frame, and while active it
      drains the battery (`UpdateEnergy`) and pushes `Player.main` (`FixedUpdate`, power glide). Spinning the copy's
      propeller would need its own signal (held Seaglide + the body's speed) and a patch that keeps the copy from
      draining the partner's battery. Its lights are already synced (`Seaglide_onLightsToggled_Patch`).
  - **Verified:** L1 `RemoteToolEffectRulesTest` (each tool on `using_tool`, the self-scan for the scanner only, other
    tools and a put-away tool play nothing, a cinematic stops them, the build target is the latest ghost within age and
    reach). **L3 windowless `tools/scenarios/R2c-PartnerToolEffects.ps1` PASS (76 checks):** tool use driven on Alice's own
    arms animator with her `ArmsController` off, as in R2b. On Bob's copy of her held tool: scanner beam and scan loop on
    and off, the self-scan beam; with `using_tool` on and nothing built, no builder beam; while Alice's game builds a
    corridor ghost frame by frame (`BuilderTool.Construct`), both beams on, the build loop playing, the target that ghost,
    and all off after; the welder's sparks (at the tip) and weld loop, and the cutter's sparks, light and no cut loop of
    its own, two rounds each; nothing after the tool is put away. Per-step `diff`: only the usual drifting scrap metal and
    a battery charge, also without the fix. **Negative control** (component not added): 36 of 76 checks fail (counted from the run's failure list) (every
    effect check; the "stays off" checks pass). `dotnet test` 532 pass.
  - **Not verified:** how any of it looks or sounds (windowless renders and plays nothing; the loops' 3D attenuation on
    the copy is FMOD's own, H); a real button press on the sender (windowless `using_tool` can't be produced, R2b); a
    cinematic or the downed pose while a tool is in use (L1 only); a partner taking apart a finished piece (the same
    packets, from code); three or more players building at once (each copy beams at the latest ghost in its reach, H).
- **Covered elsewhere:** hatches, the escape-pod ladder, beds, benches and story cinematics come with R1b (#2859: the
  receiving side already exists, only the three senders are `#if false`). Death has no animation for the partner
  (cosmetic). Precursor teleporters show the partner snapping away (cosmetic).
- **Tests:** L2: R2a's replay to a late joiner. L3: read the partner body's animator values through the bridge while A
  scans, builds and opens the PDA; rejoin B and check A's pose and held item.

## 10. Pets & aquariums

### P2: Containment eggs survive (#2538) + aquarium check (M) — done 2026-11-02 (branch `feat/3-p2-containment-eggs`)
- **Likely cause of #2538 (H, answered below: the mechanism was different):**
  - Containment tanks are global entities, so their simulation lock goes to whoever joined first.
  - Birth, hatching and growing are gated on that lock (`WaterParkCreature_BornAsync_Patch.CanBeBorn`,
    `CreatureEgg_Hatch_Patch`, `WaterParkCreature_ManagedUpdate_Patch`).
  - But the game **destroys the ripe egg on every player's game, unconditionally** (`game:CreatureEgg.cs:149-165`).
  - If the egg ripens on the game of the player who doesn't hold the lock, while the lock holder is away, the egg is
    destroyed there, no creature is born, and the server is never told.
- **Fix:** the player without the lock keeps the egg until the lock holder's hatch arrives. Lock handover for base modules
  follows the S7 step 2 rule (`BaseModuleSimulation`).
- **Aquarium:** fish are items in the aquarium's storage, and the swimming models are local copies
  (`game:Aquarium.cs:105-168`). So the partner sees them as long as the container owner resolves
  (`InventoryContainerHelper.cs:67-69`, H). **Verify only.** Not probed in A0 (2026-11-02): it needs a base with an
  aquarium and fish, more setup than the probe run's budget; do it in P2's scenario.
- **Tests:**
  - L2: lock owner of the tank; handover on disconnect.
  - L3: an egg ripens (fast-hatch cheat, `game:CreatureEgg.cs:129`) while only the player without the lock is near; it must
    not be lost. Reverting the fix must bring the loss back. B sees the aquarium fish.

**Done 2026-11-02** (branch `feat/3-p2-containment-eggs`):
- **(H) answered: partly wrong.**
  - Right: a tank (`InteriorPieceEntity`, a global root) gets its lock from whoever built it or joined first. Only that
    game hatches, breeds and grows (`CanBeBorn`, `CreatureEgg_Hatch_Patch`). The lock moves to the partner on disconnect
    (L2).
  - Wrong: "the lock holder is away". Every game runs the egg's timer: `CreatureEgg.UpdateProgress` runs every second
    through `InvokeRepeating`, and bases are always loaded. Seen windowless: with the holder 200 m away, the egg's
    progress kept growing in step on both games.
  - Wrong: "the server is never told". `CreatureEgg.Hatch` calls `liveMixin.Kill()`. Eggs have `destroyOnDeath` and
    `broadcastKillOnDeath` (read in game), so `LiveMixin_Kill_Patch` sends `EntityDestroyed`.
  - **Real cause:** a race between the games' once-a-second checks. If the game without the lock reaches progress 1
    first, it destroys its egg without a creature, and its `EntityDestroyed` removes the egg from the server and from the
    holder's game before the egg hatches there. No creature anywhere. This fits the reports: "one hatched, the other
    despawned", and an egg vanishing while both players were at the base.
  - **Second path:** deconstructing part of a stacked tank creates a new tank (`WaterParkDeconstructed`). Nobody claimed
    its lock until the next restart, so every game counted as "without the lock" and its eggs were always lost.
- **Fix:**
  - `CreatureEgg_Hatch_Patch` is now a skipping Prefix. A game without the tank's lock skips `Hatch` and keeps the ripe
    egg until the holder's `EntityDestroyed` and creature arrive. `UpdateProgress` keeps calling `Hatch` every second, so
    if the lock comes to this game, the egg hatches here.
  - `WaterParkDeconstructedProcessor` claims the split-off tank for the deconstructing player (`TryClaimBuildPieceAsync`,
    as for a new piece).
  - The S7 base-lock fallback (`BaseModuleSimulation`) wasn't needed: every tank now has its own holder whenever someone
    is connected.
- **Aquarium: verified, works today.** A puts a peeper in (`Inventory.AddOrSwap`). B's aquarium container holds it, and
  B's track shows the swimming peeper model.
- **Tests:**
  - L2 `ContainmentTankLockTest`: the tank's lock goes to the first player and moves to the partner on disconnect; the
    split-off tank gets a holder. The split test fails without the server fix.
  - L3 windowless `P2-ContainmentEggs.ps1` on the new fixture `tools/fixtures/p2-containment-base` (a room with a tank and
    an aquarium): PASS, 33 checks.
  - **Negative control** with the pre-fix build: 12 of 33 checks fail. The egg is gone from the server and from both
    games, and no cuddlefish exists.
- **Not verified, or known trade-offs:**
  - The split-off tank in game. Stacked tanks weren't built; the server half is covered by L2, and the game half is the
    same "without the lock" path.
  - A game without the lock no longer runs `KnownTech.Add`, so the "egg discovered" message may appear only on the
    holder's game. The tech itself syncs through `KnownTech_NotifyAdd_Patch`. Not checked in game.
  - Growing up (`WaterParkCreature_ManagedUpdate_Patch`) and breeding: unchanged. A game without the lock removes the baby
    locally without broadcasting (no `Kill`), and the holder sends the swap. Not tested in game.

### P1: Cuddlefish follows and plays with both (M) — done 2026-11-03 (branch `feat/3-p1-cuddlefish`)
- **Today:**
  - In the game, the cuddlefish befriends and follows the **local** player (`game:CuteFish.cs:81`,
    `CreatureFollowPlayer.cs:24-38`). It warps to within 40 m of them every 5 s (`CuteFish.cs:99-121`). Tricks only happen
    within 6 m and in view (`PlayAnimation.cs:20-42`).
  - In Nitrox, the AI runs only on the simulating player's game (`SimulationWhitelist.cs:45`,
    `Creature_ChooseBestAction_Patch`). That lock often belongs to whoever joined first and never moves
    (`EntitySimulation.cs:133-147`). So **it follows only one of you**.
  - Follow/stay and the farewell flag aren't synced or saved. Tricks aren't synced: creature action sync covers only four
    leviathans (`AI.cs:24-36`).
- **Design: last interaction wins.**
  - Playing with it or giving a command requests an **exclusive** lock (bench pattern), then drops back to a normal lock
    after the play scene (`Bench_ExitSittingMode_Patch.cs:30` pattern). It then follows whoever played with it last.
    The game's own "friend" logic needs no change.
  - New `CuddlefishMetadata` (**tag 95**) holds follow/stay and the farewell flag.
  - Only the simulating player runs the warp.
  - "Nearest player" handover is not recommended: the pet would bounce between you.
  - Visible tricks for the partner come with R1b (H).
- **Tests:**
  - L1: metadata round trip.
  - L2: an exclusive request moves the lock and keeps it after dropping back; handover on disconnect.
  - L3: B plays with it, and it follows B; follow/stay persists across a restart.

**Done 2026-11-03** (branch `feat/3-p1-cuddlefish`):
- **Findings (seen windowless):**
  - A released cuddlefish is a **cell entity**, not a global root: `Items.Dropped` records level Medium (its
    `initialCellLevel`), so the lock follows the cells a player sees. "Whoever joined first" (`EntitySimulation.cs:133-147`)
    only applies while it's in a tank. The tank-release path (hatch, pick up, drop in the water) gives the same entity as
    console `spawn cutefish`; the lock goes to the player who dropped it.
  - The game sets the friend to the local player on every game; on the lock holder's game the friend is that player
    (read via the bridge), so the friend logic needed no change.
  - `CuteFish.WarpToPlayer` (`InvokeRepeating`) ran on every game: the partner's copy jumped to the partner while the real
    one was with the holder.
  - A follow/stay command changed only the commanding game. After a stay and a long trip, the partner's game took the
    lock and its copy, still "following", followed the partner: the stay was lost.
  - The play scene ends by itself windowless (about 6 s); the command needs the right hand button while aiming at it
    (`bridge hold <id> 0.4 RightHand`, the cuddlefish held still with a kinematic rigidbody).
  - The lock fell to the partner when the holder outran the cuddlefish (teleport; a fast vehicle can do the same):
    its cell left the holder's loaded cells before their game warped it to them.
- **Fix:**
  - `CuteFishHandTarget.OnHandClick` (play) and the right hand branch of `OnHandHover` (command, farewell) first take an
    **exclusive** lock (bench pattern, `NitroxClient/GameLogic/Cuddlefish.cs`). When granted, the game starts the
    position broadcast (a lock granted on request doesn't), and once the hand target is idle again it drops back to a
    normal lock. A refused request (the partner is playing with it) shows the "deny" hand.
  - `CuddlefishMetadata` (tag 95): follow/stay, the farewell and the water park state (age, breeding; an entity holds one
    metadata, so `WaterParkCreatureMetadataExtractor` yields to it and `WaterParkCreature_ResetBreedTime_Patch` sends it).
    Sent after a command (`PlayCommandAnimation`) and on the farewell setter; the processor sets the fields and, outside a
    tank, the `followingPlayer` setter (inside a tank the setter would unparent it).
  - Only the simulating game runs `WarpToPlayer`.
  - Server (`EntitySimulation.FollowsItsHolder`): a following cuddlefish keeps its holder when its cell leaves their
    loaded cells; a staying one is an ordinary cell creature.
  - No "nearest player" handover; no strings added (the deny hand text exists).
- **Tests:**
  - L1 `WorldServiceSaveLoadTest.CuddlefishStateSurvivesSaveAndLoad`.
  - L2 `CuddlefishLockTest` (4): an exclusive request takes the lock, a normal request doesn't, the drop back keeps it,
    handover on disconnect; stay reaches the partner and survives a restart with the age; out of sight a following
    cuddlefish stays with its holder (fails without the server change), a staying one goes to the partner.
  - L3 windowless `P1-CuddlefishBoth.ps1`: PASS (33 checks). **Negative control** on the pre-P1 build: 14 of 33 fail
    (the lock stays with A after B plays, it follows A, stay not shared or saved, it doesn't stay after the restart).
    `dotnet test`: 394 pass, 13 skipped.
- **Not verified, or known limits:**
  - Windowed: the play scene and command animations, the deny hand, the tricks. The partner still doesn't see the tricks
    (creature actions aren't synced for it): R1b.
  - The farewell (needs a ready rocket) and the hatch-to-release path with the fix in place weren't run in game; the
    release path was probed on the pre-P1 build only.
  - Far from the cuddlefish, the partner's copy (kept loaded while it follows, cell level Global) stays where they last
    saw it, until they come back into range and the moves resume.
  - After a restart, the lock goes to whoever sees it first, not to who played with it last.

---

## 11. Design decisions (2026-11-02)

| Topic | Decision |
|---|---|
| G4 drive core | **The last weld waits.** Weld as you like; the final leak only seals once both players are in the drive core room. |
| Sunbeam radio | **Waits for both.** While one player is offline, the `RadioSunbeam4` message can't be played, so the Sunbeam arc never starts alone (part of G0). |
| T1 downed in a vehicle / quitting while down | **Eject + rejoin downed.** A downed pilot is pushed out of the Seamoth or Prawn. Quitting while down means rejoining still down, with the remaining time. |
| T5 vehicles | **Seamoth only.** |
| Fear levers (second round) | **D1 hear each other, D2 the deep cuts the line, D3 distress call.** Not chosen: predators preferring a lone player. |
| Pricing the helps | **Every help has a price** (§2.2): rescue escalation 60 s → 30 s → none, reset by a sleep or 15 min without a down; buddy breathing at half efficiency; revives are holds (6 s by hand, 2 s with a kit). Not chosen: "as specified", Hardcore pair. |
| The partner's PDA lines | **Hear your own firsts** (D5). |
| Progression pace | **Vanilla numbers.** Not chosen: more fragments for two. |
| Together-plays | **D6 lights in the dark.** Not chosen: Overwatch, dragging a downed partner. |
| Distress in interference | **Pulses through** every 5 s with the real position. |
| T1 explosions and fire (2026-11-03) | **Down, rescuable.** A crashfish explosion or a fire puts the player down like any other damage. Only the Cyclops' destruction, lava and heat, and drowning kill outright. |

## 12. Basics that must work (gaps found during this research)

These are bugs rather than features, but they are part of this spec (decided 2026-11-02), so the co-op build plan in §4
covers them. FIX_SPEC links here instead of duplicating them.

Earlier findings:
- **The partner offline at cure time stayed infected forever:** fixed (FIX_SPEC S12).
- **#2538:** probable cause found (P2).
- **Players rejoining at an unrelated position after a restart:** a test-rig artifact, not a game bug (FIX_SPEC S11).
- **Benches:** walking animations may fight the sitting pose (R1b).
- **The partner's PDA speaks your discoveries** wherever they are (D5). Not a bug in the code's terms, but it breaks
  principle 4.
- **Pain isn't audible for the partner:** `event:/player/damage` is off and the pain emitters aren't synced (D1).
- **Creatures didn't hurt the player who doesn't simulate them.** Fixed by FIX_SPEC S14 for the creatures it tested;
  the rest is D4.

### 12.1 Basics sweep (2026-11-02)

Three read-only code audits (no game runs) of what the partner sees and what survives a restart: the partner's body,
building and bases, and the world/story systems. Rows marked (H) are reasoned from code only.

**Fine today** (synced live and persisted): placing, building and deconstructing base pieces and furniture, including
in the Cyclops; Neptune rocket stages, elevator and preflight; signs, locker labels, beacon names, vehicle names and
colours; planters; aquariums and containment breeding (apart from #2538); water filtration; chargers; moonpool docking
and upgrade consoles; trash cans; Aurora keypads, doors, laser-cut seals and radiation leaks; Precursor keys, doors,
teleporters, terminals and blueprints; player stats and infection; escape pod and radio repair; the clock; vehicle
health and power; PDA, known tech and fragments; walking, swimming, equipment, held tools and vehicle poses on the
partner's body.
Correction ([MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m), 2026-11-02): Precursor doors
opened through a key's global goal and teleporter pairs weren't fine after a restart, nor for a partner who loaded them
first; both are fixed there, not verified in game yet.

**Gaps**, each an item below except two that live elsewhere: unprovoked creature attacks (fixed by FIX_SPEC S14 for the
creatures it tested; D4 covers the rest) and the partner's body (R2).

| ID | Gap | Impact | Size | Wave |
|---|---|---|---|---|
| **B1** | Creature leftovers: Stalker teeth, warpers, bleeders | Dupe; desync in the Lost River | XS + M + S | 1 (teeth), 3 (warpers, bleeders) |
| **B2** | Building and crafting without loss or dupes: non-empty storage, two builders on one ghost, fabricator pickup | Loss, dupe | S–M | 1 |
| **B3** | Base power synced and saved (#1811), nuclear reactor rods | Hurts co-op; free power; dupe | L | 3 |
| **B4** | Aurora fires | Desync inside the Aurora | M (probe first) | 2 |
| **B5** | Wild fruit regrowth | Minor | S (probe first) | 3 |
| **B6** | Cosmetic leftovers: repulsion and propulsion cannon beams, picture frames | Cosmetic | S | 4 |

#### B1: Creature leftovers (XS + M + S)
- **Stalker teeth (XS, done 2026-11-02):** `Stalker_CheckLoseTooth_Patch.cs:16-17` used `&&` where it needed `||`. When
  the id lookup succeeded, the ownership check never applied, so every game that ran `CheckLoseTooth` could drop (and
  register with the server) its own tooth for one bite. Fixed the operator; teeth are needed early (Enameled Glass).
  Which games call it, read in the game code: the shiny pickup (`game:CollectShiny.cs`, `OnShinyPickedUp`) only runs in
  the simulating game, because the other game skips `Creature.ChooseBestAction` and so never picks a shiny target; a bite
  (`game:MeleeAttack.cs` `OnTouch`, a trigger callback) can run in every game that has the stalker loaded, if that game's
  copy is aggressive enough (its aggression isn't synced; not checked in game). Scenario
  `tools/scenarios/B1-StalkerOneTooth.ps1` (windowless) calls `Stalker.CheckLoseTooth` 40 times with scrap metal in each
  game: the non-simulating game gives the server no tooth, the simulating game's teeth reach both games. Negative
  control: on the unfixed build the non-simulating game dropped 5 teeth (FAIL).
- **Warpers (M, done 2026-11-03, branch `feat/4-b1-warpers-bleeders`):** each game spawned its own warpers
  (`game:WarperSpawner.cs` `Update` instantiates one whenever it has none and its timer ran out; no Nitrox hooks), so
  each player met different, id-less warpers. Read in the game code: a `WarperSpawner` is a world entity
  (`WorldEntities/Creatures/WarperSpawner.prefab`, `TechType.WarperSpawner`; found in game as server-spawned level-1
  entities with NitroxIds, e.g. 8 within 250 m of -650 -495 -951); its warper (`Warper.prefab`) leaves through
  `Warper.WarpOut` (`game:WarpOut.cs`: after 10 s without a target, 30 s at most, or 10 damage; `WarperInspectPlayer`:
  `Player.main` closer than 3 m; the spawner's `OnDisable`), which destroys it 0.73 s later (`EndWarpOut`) and restarts
  the spawner's 20-23 s timer.
  - **Built:** `TechType.WarperSpawner` is on the server's utility whitelist, so the player who has its cell gets its
    lock. `WarperSpawner_Update_Patch` lets only that game run `Update`; the warper it spawns is registered
    (`EntitySpawnedByClient`, lock to the spawner) and marked as spawned in that game. `WarperEntitySpawner` (other
    games) links a warper that arrives within 4 m of a spawner without one to that spawner, as in the spawning game, and
    plays the warp-in. `Warper_WarpOut_Patch`: the game that simulates the warper sends `EntityDestroyed` when the
    warp-out *starts*; the other games play the same warp-out (`EntityDestroyedProcessor`: `WarpOut` on a living,
    active copy, else destroy and restart its spawner's timer). A spawner without a NitroxId spawns nothing. No new
    packet, no save change; warpers are ordinary `WorldEntity` records until they warp out.
  - **Findings on the way:** sending the warp-out at the end (`EndWarpOut`) left one warper about 5 s longer in one game
    (likely the lock moved during the animation, (H)). Registering through `Items.Dropped` didn't mark the warper as
    spawned in its own game: when the server sent it back (its cell visible again, at the edge of the loaded area) that
    game spawned a second copy with the same id ("Unregistering id ... failed" in the Unity log), whose warp-out then
    removed the warper from the server while the first copy stayed: ghosts in the diff. Fixed with `MarkAsSpawned`.
    Every client-spawned entity registered through `Items.Dropped` may have the same gap (not checked).
  - **Verified:** L2 `WarperSpawnerTest` (2 tests: a server-spawned spawner and bleeder get the first viewer's lock and
    the partner doesn't take it over; a registered warper reaches the partner once and its `EntityDestroyed` removes it
    everywhere; both fail without the whitelist lines). Windowless `tools/scenarios/B1-WarpersAndBleeders.ps1`: **PASS**
    (48 checks with 8 spawners, 42 with 6; every warper has an id, every one is in both games, none in one game only for
    more than 2.5 s within 100 m, new warpers after warp-outs, the partner's spawner knows each new warper, gone from
    the server after the warp-out, no warper ghost in the diff). **Negative control** (fix reverted): 17 of 40 checks
    FAIL (no spawner or bleeder has a lock; 721 and 969 id-less warper sightings, up to 6 and 8 at once in the two
    games). Full test suite green.
  - **Not verified / open:** the warp-out animation and effects in the partner's game (seen only as the object being
    gone within about a second); a warper beyond about 100 m can be in one game only, where the two games' loaded cells
    differ (seen at 150-166 m, not counted); a warper killed by a player removes its spawner's component in both games
    (`Warper.OnKill`), but the spawner likely comes back when the cell reloads, as the server still has it (reasoning,
    not checked; what vanilla does then is (H) too); the warp ball stays local (FIX_SPEC S15c, open); the creatures a
    warp ball warps in (`WarpBall` + `WarpedInCreature`) exist only in the simulating game (not checked in game, part of
    S15c); `WarperInspectPlayer` swims to `Player.main` only, so it inspects only its simulating player.
- **Bleeders (S, done 2026-11-03, same branch):** `TechType.Bleeder` is on the movement whitelist. Bleeders spawn in the
  game's loot distribution in `MushroomForest_CaveSand`, `SparseReef_Coral`/`DeepWall`, the Bones Field and the Ghost
  Tree lake (read from `EntityDistributions` in `resources.assets`; found in game near -726 -295 -726, the Sparse Reef
  vent). Verified in the same scenario: four natural bleeders each have a lock holder, run their AI there
  (`SwimRandom`/`AvoidObstacles`), move 2-11 m in 6 s and agree between the games; the negative control: no lock
  holder. A natural attach on the simulating player wasn't seen in 40 s at 3 m (D4's spawned bleeder did attach).
  **Attaching to the partner: done 2026-11-03 (FIX_SPEC S15d, branch `feat/4-s15d-bleeder-attach`).** The body's
  collider is a trigger, so the game's collision attach never saw it: the body's own (copied) `BleederAttachTarget`
  now takes the touch on the trigger in the simulating game, with `OnCollisionEnter`'s checks on the body's state; the
  suck names the bleeder as dealer, so S14's relay carries it; it lets go when the partner is inside, in a vehicle or
  downed. The other games mirror the attach on their copy (`BleederAttachChanged`), so the latched player's arms fight
  it and their hits kill it for both. Windowless `S15d-BleederOnPartner.ps1` PASS (52 checks), negative control 21 FAIL.
  Since MULTINAUGHTICA_SPEC M5 (merged 2026-11-03) those hits are applied in the simulating game, where the bleeder's
  `FleeOnDamage` makes it let go after two punches with 4 of 10 health: knocked off, as in the game, not killed. The
  scenario now checks that (53 checks).
  MULTINAUGHTICA_SPEC M4 (merged 2026-11-03) had the same whitelist line and another attach: the victim's game took the
  bleeder's exclusive lock when its copy accepted the contact. B1's line and S15d's attach were kept, M4's dropped.

#### B2: Building and crafting without loss or dupes (S–M, done 2026-11-02)
- **Non-empty storage (S, done):** when a module's constructed amount reached 0, the server removed the entity and its
  contents without checking (`BuildingManager.cs:129-133`). The game blocks deconstructing non-empty storage locally
  (`game:Constructable.cs:639-642`, chargers in `game:Charger.cs` `CanDeconstruct`), so a loss needs a game whose copy
  wrongly looks empty (H, not reproduced). Now the server refuses to remove a module that still has items
  (`InventoryItemEntity` or `InstalledModuleEntity` children), doesn't relay the 0 to the partner, and sends that game
  the module with its items again (`SpawnEntities` with `ForceRespawn`). The module stays at the last amount the server
  stored, so that game keeps the materials refunded for the last step (at most one resource), and the items are safe.
  Not used: `BuildingResync` for a single module: its client side destroys every other loose module it isn't sent and
  can't respawn a missing one (`BuildingResyncProcessor.UpdateEntities`; the respawn is fixed by
  [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M1). Headless: `StorageModuleDeconstructionTest`
  (locker with an item, charger with a battery; restart), fails without the check. Not checked in game: the respawned
  locker in the game that deconstructed it. Open (H): whether vanilla planters block deconstruction with plants in them
  (`StorageContainer.preventDeconstructionIfNotEmpty` comes from the prefab); the server now keeps a planter with plants.
- **Two builders on one ghost (S, confirmed in code and in game, done):** each game charges a resource when its own
  amount crosses a step (`game:Constructable.cs:268-281`), the partner's amount overwrites the local one
  (`BuildingHandler.cs:158`), and the cooldown is keyed by the ghost's id but checked by the parent's
  (`BuildingHandler.cs:142`, `BuildUtils.DeconstructionAllowed`), so it never applied. In game, two players building one
  corridor ghost (2 titanium) paid 4 titanium. Now the builder tool takes the object's exclusive lock first
  (`ConstructionLocks`, from `BuilderTool_Construct_Patch`, for building and deconstructing) and gives it back as a
  transient lock when the object is finished or after 1 s without building; while the partner holds it, building is
  refused with "Another player is interacting with that object" and retried after 1 s.
- **Fabricator pickup (S–M, confirmed in code and in game, done):** taking the finished item by hand wasn't locked
  (`game:GhostCrafter.cs:250-254`); both games show the finished item and `CrafterLogic.TryPickup` creates a new item. In
  game, two players clicking a finished knife at once got a knife each. Now the click takes the crafter's exclusive lock
  first (`GhostCrafter_OnHandClick_Patch`, refused: the deny hand), and the crafting player's automatic pickup keeps its
  lock until the item is taken (`GhostCrafter_OnCraftingEnd_Patch`) instead of dropping it before the pickup.
- **Tests:** L2 `StorageModuleDeconstructionTest`; L3 `tools/scenarios/B2-BuildAndCraftNoDupe.ps1` (windowless): both
  players build one corridor ghost at the same moment with real costs and pay 2 titanium between them, then both click
  the same finished knife in the escape pod's fabricator and get one between them (server too). Negative control on the
  unfixed client: 4 titanium paid and 2 knives (3 checks FAIL).
- **See also:** crafting from base and Cyclops lockers, [MULTINAUGHTICA_SPEC M8](MULTINAUGHTICA_SPEC.md#m8-crafting-from-base-and-cyclops-lockers-ml):
  a granted locker claim re-runs `GhostCrafter.Craft`, so the crafter lock above is taken as for any craft.

#### B3: Base power (L, done 2026-11-02)
- **Today (before B3):** base power wasn't synced and refilled to full on every load: `InteriorPieceEntitySpawner` and
  `ModuleEntitySpawner` said "TODO: Have synced/restored power" (#1811). Base oxygen depends on each game's own
  power state (`game:Player.cs:1434`), and S7 lets only the base's lock holder produce. So if the lock holder's game
  thinks the base is unpowered, filtration and the bioreactor stop for both players.
- **Done:** new `PowerSourceMetadata(Power)`, **tag 96**, on the solar panel, bioreactor and nuclear reactor entities;
  thermal plants already carry `ThermalPlantMetadata`, which got an optional `Power` (null in old saves and in the
  temperature-only updates every nearby game sends). `BasePowerSync` (client) ticks from `PowerSource.UpdateConnectionCallback`
  (`game:PowerSource.cs`, `InvokeRepeating` once a second): the **producer** (lock holder of the source's base, or of
  the source itself when it stands alone, a global root of its own) sends a value when it changed by ≥ 1 % of the
  maximum and the last send is ≥ 5 s old, and at once when the source becomes empty, non-empty or full (that's what
  turns a base's power, and its air, on or off). The fastest change is a nuclear reactor's 4.2/s of 2500, so a saved
  value is at most about 6 s or 1 % behind; an idle full base sends nothing. **The other games keep simulating** their
  copy (generation and consumption are not stopped, so their base never goes dark between updates) and overwrite it
  with each update. The server (`EntityMetadataUpdateProcessor`) takes power only from the lock holder of
  `ParentId ?? Id` and merges thermal updates (temperature still a ratchet, power kept when an update has none).
  Spawners use the stored value (`BasePowerSync.RestoredPower`), full when there is none: **old saves load as before.**
  The bridge's `diff` ignores `"Power"` values (they move between updates); scenarios check power themselves.
- **Nuclear reactor (S):** confirmed by code reading that every game with the base loaded removed rods and added
  depleted ones itself (`game:BaseNuclearReactor.cs` `Update`/`ProducePower`/`AddDepletedRodToEquipmentAsync`, no
  Nitrox patch; each swap was sent as `EntityDestroyed` + `PickupItem` + `EntitySpawnedByClient`, so each game added its
  own depleted rod). `BaseNuclearReactor_ProducePower_Patch`, like the S7 bioreactor fix: only the producer runs it;
  the other games return the requested energy while a rod is active.
- **Verified (read in game 2026-11-02):** the `PowerSource` sits on the module's own object for the solar panel (max 75),
  thermal plant (250), bioreactor (500) and nuclear reactor (2500). L1: `BasePowerSyncTest` (stored value, full when
  none, throttle), `WorldServiceSaveLoadTest` (`SaveLoadRoundTrip` of every kind, a pre-B3 thermal plant JSON without
  `Power` loads). L2 `BasePowerTest`: the lock holder's value is stored, relayed and in a late joiner's payload after a
  restart, the partner's is ignored, thermal temperature and power merge (fails with the old processor); a depleted
  rod's three packets leave one rod in the slot. L3 windowless `B3-BasePowerPersists.ps1` PASS (38 checks): the
  producer's drained bioreactor reaches the server and the partner, a rod is used up once, the stored charge and the
  rods are back in both games after a restart. **Negative control** on the unfixed build: 11 checks FAIL (no stored
  power, the partner's game about 300 apart, 2 depleted rods on the server and in both games, refilled to about 495 of
  500 after the restart). Not run in game: a thermal plant's or solar panel's sync (same code path; L2 covers the
  thermal merge), a lock handover between the games, night-time drain. Read, not run: a module on a base exterior
  stays under the base's transform when spawned (`ModuleEntitySpawner.MoveToGlobalRoot` → `game:LargeWorldEntity.cs`
  `Start` only reparents an object without a parent), so the client's lock id (`SubRoot`) matches the server's
  (`ParentId`).
- **Known gaps:** what a non-producer's game consumes itself (e.g. the partner's fabricator) isn't taken from the shared
  value (it is overwritten); the reactors' `_toConsume` (energy taken from the current rod/item) is neither synced nor
  saved, as before; a base saved at 0 power is really unpowered for both players after loading (correct, but new).

#### B4: Aurora fires (M, probe first)
- **Today (H):** the fire code takes its id from `fire.transform.parent`, which fits the Cyclops layout
  (`NitroxClient/GameLogic/Fires.cs:74,101`), and only `CyclopsFireEntity` is registered (`Entities.cs:81`). Aurora fires
  are probably local to each game.
- **Probe (A0):** does an Aurora fire's parent have an id? If not, create the fires on the server, the way the radiation
  leaks are created (`WorldService.cs:418`). Needed before the players go into the Aurora.
- **A0 probe (2026-11-02, windowless): yes.** After `/aurora explode`, the cargo room, generator room and Prawn bay had
  33, 24 and 40 `Fire` components. Each one's direct parent is an `Aurora_ExtinguishableFire_Small`/`_Medium`/
  `_Medium_Tall` world entity with a NitroxId (from the batch), so `Fires.cs`'s `fire.transform.parent` lookup finds an
  id; no server-side creation is needed. What's left for B4: whether dousing them is relayed, persisted on the server
  and kept after a restart (headless first: `FireDoused` / `EntityDestroyed` for these world entities).
- **Done (2026-11-02): nothing to fix, it already works.** Dousing an Aurora fire goes through the same path as a
  Cyclops fire: `Fire_Douse_Patch` → `Fires.OnDouse` sends `FireDoused` with the parent's id (health 0 once it's out);
  the server's `FireDousedProcessor` removes the entity from the registry and its cell and relays the packet; the
  partner's `Fires.Douse` calls `Fire.Extinguished`, which destroys the fire's parent 4 s later
  (`game:Fire.cs`, `Extinguished`). The fires come from the batch files, and the server saves which batches it has
  parsed (`WorldData.ParsedBatchCells`), so a removed fire isn't generated again on load; a late joiner only gets what
  the registry still has. Single player most likely behaves the same way, since the parent is destroyed (inferred from the code, not tested in single player). No new metadata, no
  save-format tag used.
- **Tests:** L2 `AuroraFireTest` with the real batch (fire class ids from `prefabs.db`): partner gets the packet,
  server drops the record, a late joiner and a rejoin after a restart don't get it, the untouched fires stay; fails if
  the server doesn't destroy the entity. Windowless `B4-AuroraFiresStayOut.ps1` PASS (12 checks): after
  `/aurora explode`, Alice douses a cargo-room fire (five small `Fire.Douse` calls as the extinguisher does per frame,
  then one that puts it out); it's gone in both games and on the server, and after a restart it stays out for both
  while the other 32 burn. On unchanged `coop`, so there is no failing negative control.
- **Not covered:** a half-doused fire's health isn't stored on the server, so after a restart or rejoin it is full
  again (whether these fires regrow anyway, `Fire.fireGrowRate`, wasn't read); the real extinguisher's aiming wasn't
  driven, only `Fire.Douse`.

#### B5: Wild fruit regrowth (S, probe first)
- **Today (H):** `FruitPlant_Update_Patch.cs:22-26` waits for a lock; planters get one, wild plants may not. Check which
  wild plants regrow in vanilla, then put them on the utility whitelist or let regrowth run when nobody holds a lock.
- **A0 probe (2026-11-02, code + game data + in game): wild fruit doesn't regrow in vanilla either, so B5 has nothing
  to fix.** `FruitPlant.Update` only regrows when `fruitSpawnEnabled`, which defaults to false and is set only by
  `OnGrown`, i.e. a plant grown in a planter (`game:FruitPlant.cs:14,64,85-95`). The world's batch cells carry no
  serialized `FruitPlant` (none of the 4582 `.bin` files in `SNUnmanagedData/Build18` names it), and in game every wild
  plant with fruit had `fruitSpawnEnabled` false and `timeNextFruit` -1 (9 creepvines near the pod, 5 lantern trees on
  the Floating Island). Planted fruit plants regrow through the planter lock already. Suggest dropping B5.

#### B6: Cosmetic leftovers (S) — cannons done 2026-11-03 (branch `feat/4-b6-cosmetics`); picture frames deferred
- **Before:** the propulsion cannon moved objects for the partner (`PropulsionCannon_GrabObject_Patch` takes the
  object's exclusive lock and sends its position) but the partner saw no beam; the repulsion cannon had no sync at all.
  Picture frames aren't synced (#2261).
- **Read in the game code:** the beam is turned on and off only by the `PropulsionCannon.grabbedObject` setter
  (`fxBeam`, `grabbedEffect`, the `grabbingSound` loop) and drawn by `PropulsionCannon.Update` while something is
  grabbed (its `VFXElectricLine`s go from the muzzle to the object's bounds centre). Every grab and let-go goes through
  that setter: `GrabObject`, `ReleaseGrabbedObject`, `OnShoot` (which sets it to null directly), the out-of-range release
  in `FixedUpdate`, loading from the inventory, `OnAmmoHandlerDestroyed`. `RepulsionCannon.OnToolUseAnim` (an
  animation event) sphere-casts 35 m and sets the velocity of each object it may push in `ShootObject`, only in the
  shooter's game, then plays `fxControl`, bubbles and a sound. The partner's game holds a real copy of the drawn cannon
  (held-item packet), so it has all of these objects.
- **Built:**
  - Packet `CannonEffect` (cannon item id, `PROPULSION_GRAB` with the object's id, `PROPULSION_RELEASE`,
    `PROPULSION_SHOT`, `REPULSION_SHOT`). No server processor: cosmetic, relayed by the default processor, not
    persisted, so there's no server half and no L2 test.
  - `CannonEffects` (client): the senders and `Apply`, which plays the effect on the partner's copy of the cannon. Kept
    apart so R2c (tool effects on the partner's body) can follow the same shape.
  - `RemotePropulsionBeam` on the copy draws the beam as `PropulsionCannon.Update` does and plays the grab loop. It
    never sets the copy's `grabbedObject`: that would run the cannon's attraction physics (`FixedUpdate`) towards a
    point in front of the partner's own camera and drain the copy's battery.
  - Hooks: a Postfix on the `grabbedObject` setter (grab and let-go), `PropulsionCannon.OnShoot` (shot) and
    `RepulsionCannon.OnToolUseAnim` (shot, only with charge, as the game).
  - **Repulsion push in both games:** `RepulsionCannon_ShootObject_Patch` does what a grab does: take the object's
    exclusive lock (a normal lock can't be taken from the partner, whose game usually simulates loose items in cells it
    saw first), then push it, send its position while it flies and keep a normal lock. If the partner holds it
    exclusively (grabbed with their cannon, piloting it), the shot pushes it in neither game. The partner's body is
    never pushed (it moves with their own game). The push comes one lock round trip after the shot (H: not noticeable
    on a LAN; not measured).
  - **Found and fixed:** after a propulsion shot the shooter's game kept the exclusive lock on the shot object, because
    `OnShoot` lets go without `ReleaseGrabbedObject` (the only place that gave the lock back), so the partner could never
    grab that object again. The setter Postfix now gives back the exclusive lock on anything the cannon lets go of
    (keeping a normal lock, so its position is still sent while it flies);
    `PropulsionCannon_ReleaseGrabbedObject_Patch` is gone.
  - **Not covered:** the Prawn suit's propulsion arm (same `PropulsionCannon` class, but no item id of its own; it would
    need the suit's id and arm side, as `ExosuitArmActionPacket` has); a late joiner doesn't see a beam that is already
    on; the first-use animation's beam to the hand; a repulsion shot that knocks off a bleeder plays no effect for the
    partner (its push is synced).
- **Verified:** `dotnet build`, `dotnet test` (PacketsSerializableTest and PacketProcessorTest cover the new packet).
  L3 windowless `B6-Cosmetics.ps1` **PASS (30 checks)**: Bob's copy of Alice's held cannon shows the beam and the glow,
  its lines end at the grabbed scrap in Bob's game (0.3 m), the copy grabs nothing itself, the beam goes off on release
  and on a shot; Bob's game plays both shots (log line); Bob can grab the scrap Alice shot; a repulsion shot at scrap
  that Bob's game simulates flies 7–9 m along Alice's aim in both games and ends at the same place; no desync for the
  scrap once it rests. **Negative control** on `integration/wave4` without B6: **9 of 30 fail** (beam, glow, beam end,
  both shot effects, Bob's grab after Alice's shot and his beam for her, the repulsion flight in both games).
  Scenario findings: scrap on the sea floor slides downhill by itself (an early version of the repulsion check passed on
  the unfixed build because of it), and a dropped item's lock can move to the other player with the cells, so the
  scenario holds the scrap still in open water and has Bob take its lock first. One early run's shot found nothing in
  Alice's game (no lock request, cause not found); the scenario fires a second time if the first doesn't move it there.
- **Not verified:** how the beam and the shots look and sound (windowless games render nothing to see and are muted);
  a real trigger pull (input and animation events don't run windowless: the scenario calls `GrabObject`, `OnShoot` and
  `OnToolUseAnim`).
- **Picture frames: deferred (decided 2026-11-03).** Not part of this spec for now; tag 97 stays reserved. Read PR #2840, its review and #2261:
  - The review (CHANGES_REQUESTED) has no body and two inline notes: the ProtoInclude tag, and whether image packets
    need their own network channel. No maintainer objection to the design. The substantive concerns are the PR
    author's own in #2261: any player can put any image on the host's disk and the partner's screen (abuse, consent),
    images as a size/DoS vector, and whether to persist at all. Those drove most of the 37 files: an AES file cipher
    with a key provider, a storage service with rate limits, OFF/SESSION/PERSISTED server modes, a per-client byte
    budget with a modal, a separate channel.
  - Between two players who trust each other most of that isn't needed, but a minimal core still needs choices the
    review leaves open: (1) where the image lives: in the frame's metadata (persisted and sent to a late joiner for free,
    but every picture bloats `GlobalRootData`/`EntityData` and the join payload by ~50–150 KB) or as files next to the
    save keyed by hash, as the PR does; (2) the size cap and resolution (the PR re-encodes to a capped JPEG); (3) how the
    partner's frame shows a picture that isn't in their own screenshots folder: the game draws frames only from
    `ScreenshotManager` (thumbnail, then the full file on approach, `PictureFrame.SetState`/`UpdateRoutine`), so either
    replace that state machine (the PR's `SetState` Prefix) or write the image into the partner's screenshots folder
    (it then shows up in their PDA gallery).
  - **Minimal core, if wanted (about a day):** `PictureFrameMetadata` (**tag 97, reserved, unused**) with the JPEG bytes,
    re-encoded and capped (e.g. 1024 px, 200 KB) in a `PictureFrame.SelectImage` Postfix; a metadata processor that
    decodes it into a texture; a `SetState` Prefix that uses that texture instead of `ScreenshotManager`; the server
    rejects oversized metadata; a `SaveLoadRoundTrip` test, an L2 late-join test and a windowless scenario (textures do
    load windowless, TESTING.md). It's cosmetic for the two-player story goal.

**Doc correction (done 2026-11-02):** AGENTS.md §6 said `Drillable_ManagedUpdate_Patch`'s transpiler may never run. It
does: the class overrides `Patch()` and applies it (`Drillable_ManagedUpdate_Patch.cs:42-46`), and
`PatchesTranspilerTest.cs:44` registers it. AGENTS.md now says so.

## 13. Definition of done (per feature)

Same as AGENTS.md §7, with one deliberate exception for build efficiency:
- a branch `feat/<id>-<slug>` from `coop`. **Exception:** items of the same wave that touch the same files may share one
  branch `feat/<wave>-<slug>` (e.g. F1, D1, D6 and R2a all edit `RemotePlayer`). AGENTS.md §7 says one item per branch;
  this spec deviates on purpose, because separate branches would conflict with each other in the same files;
- `dotnet build` + `dotnet test` green;
- headless tests for the server half; an in-game scenario for the game half (budget rules in TESTING.md). One rig
  session may run the scenarios of several items, but each item keeps its own negative control (the scenario fails
  without its fix);
- new strings in the language files;
- options documented in `docs/fork/PLAYING.md` (once it exists) or here;
- **the README updated** to showcase the feature (§13.1);
- a Log row at the bottom of this file.

### 13.1 README: showcase the features

The [README](../../README.md) is the fork's front page. It shows what playing together feels like and what Tandem
changes compared with Nitrox, grouped and short, not a list of code. Every feature that lands, and every change to this
spec that players would notice, updates it in the same branch:

- **README: one short bullet** under its group (the story waits for both of you; help each other, at a price; find each
  other and keep it scary; see each other), and a fix under its area in "Bug fixes". No tables in the README.
- **[PLAYING.md](PLAYING.md) carries the detail:** what you get, how to use it (key or interaction), its price or limit
  (§2.2), and the server option with its default.
- **Lead with the design idea.** Say why it's built this way: it stays scary, every help has a price, the big story
  beats wait for both of you, and every rule can be switched off in `server.cfg`.
- **Players' language.** No class names or file paths. Upstream issues and PRs only as links.
- **Keep it clean.** Remove dropped features and stale "planned" lines; keep "Planned" short.
- **Show it** where a picture helps: a screenshot or short clip from the dual-client rig (`tools\bridge.ps1` can take
  them), such as the faint partner marker or the distress call.

The README's "Planned co-op features" list was brought in line with this spec on 2026-11-02 (the design idea, the
prices, "keeping it scary"). On 2026-11-03 it was rewritten as grouped bullets after wave 4,
and the detailed feature table moved to PLAYING.md.

## Log

| Date | Feature | Change | Verified by |
|---|---|---|---|
| 2026-11-02 | — | Spec created from design decisions + feasibility research (3 read-only investigations) | — |
| 2026-11-02 | §2–§3, §8, T1, T2, F1, F2 | Fear and difficulty review: principles 2–4 and 6, analysis, price table, journey map, D1–D6, prices on T1/T2/F2, options table; second round of design decisions; README showcase rule (§13.1); basics sweep (§12.1) with R2 and the D4 update; gaps made items B1–B6 (§12); build-efficiency pass: wave 0 (A0 probe run, A1 shared plumbing, A2 #2859 trial merge), D5 split into D5a/D5b, shared partner hand-target (T2), D2 state on `PlayerStats`, shared branches per wave (§13) | Code and decompiled-game reads (cited inline) |
| 2026-11-02 | D4, §12, §13.1 | D4 rebased on FIX_SPEC S14 (merged): what S14 fixed and tested, the creatures left, the probe extends S14's scenario. AGENTS.md Drillable note corrected; README "Planned co-op features" rewritten per §13.1 and S13/S14 added to its fix table | FIX_SPEC S13/S14 entries; `Drillable_ManagedUpdate_Patch.cs`, `PacketSuppressorPatch.cs` read |
| 2026-11-02 | A2, R1b | Trial merge of #2859 into `coop` (not built): no conflicts, two overlapping files merge cleanly; its hatch state is keyed by session id and has no save test; coupling table per item; decision: build R2b before #2859 | `git merge --no-commit` of `pr-2859` (aborted); PR and #2642 review comments, decompiled `Bed.cs`/`DayNightCycle.cs` read; scratch Newtonsoft check of a `SessionId`-shaped struct |
| 2026-11-02 | A1 | Shared plumbing: the 8 co-op options in `server.cfg` (4 of them sent to the game in `InitialPlayerSync.CoopSettings`), the saved player fields for T1 and D5b, `Interfered` on `PlayerStats` | Headless: `PlayerDataSaveLoadTest` (save and load, old save without the fields), `CoopPlumbingTest` (L2: options reach the game, `Interfered` kept and relayed), `PacketsSerializableTest`; full suite green. No game run (no in-game behaviour yet) |
| 2026-11-02 | R1a | Done: the sleep status names who is still awake (names in `SleepStatusUpdate`, new en/de key); disconnect mid-wait counts joined players and updates when the sleeper leaves; eat/drink/stillsuit-drink sounds synced at 10 m. README co-op features table created | Headless: L2 `SleepStatusTest`, `EatingSoundTest`; L1 `FMODWhitelistTest`, `SleepStatusUpdateProcessorTest`; negative controls. Not in game |
| 2026-11-02 | A0 | Probe run: bridge `hold`, `sounds`, `pdaqueue`, `animator`; findings in D1 (breathing and pain not heard, bubbles 2D), D2 (real biome strings), D6 (light state matches; thrown flare not synced, H), R2 (`using_pda`, `holding_tool` missing), T1 (death clips play once, no held pose), T4 (reach fine; a click with `currentSub` set not shown), B4 (fire parents have ids), B5 (no wild regrowth in vanilla: drop), F2 (icon reset, from code). P2 not probed | `tools/scenarios/A0-Probes.ps1` windowless (two runs), game code, batch cell files |
| 2026-11-02 | B1 (teeth) | `Stalker_CheckLoseTooth_Patch` guard: or instead of and, so only the stalker's simulating game decides on a tooth | Windowless: `B1-StalkerOneTooth.ps1` PASS (11 checks); negative control on the unfixed build FAIL (5 teeth from the non-simulating game). Full test suite green. Not checked in game: how often a natural bite reaches `CheckLoseTooth` in the non-simulating game |
| 2026-11-02 | B2 | Server keeps a module that still holds items and sends it back to the deconstructing game; exclusive lock for building a ghost or module (`ConstructionLocks`); fabricator pickup by hand under the crafter's exclusive lock, automatic pickup keeps it until the item is taken | Headless: `StorageModuleDeconstructionTest` (fails without the check). Windowless: `B2-BuildAndCraftNoDupe.ps1` PASS (25 checks); negative control on the unfixed client FAIL (4 of 2 titanium paid, 2 knives). Full test suite green. Not checked in game: the respawned module after a refused removal; planters (H) |
| 2026-11-02 | D5a | Done: a partner's biome and location PDA lines complete silently (`OnGoalComplete` only); this player's own tracker still schedules them (Nitrox's "completed goals don't schedule" rule excepted) and a partner's delayed one isn't scheduled here. (H) answered: the game keeps them, Nitrox's `SetupTrackers` drops them on join (a D5b hook). Found logs not done: `PDALogEntryAdd` is the pod radio, found PDAs come as `StoryGoalExecuted`; decision needed. README row | L1 `ExperientialGoalsTest`; L3 windowless `D5a-OwnFirsts.ps1` PASS; negative controls: option off (2 checks fail), without the schedule fix (2 fail). Delayed lines and location goals code-read only |
| 2026-11-02 | D4 | Done: probe of every creature S14 didn't run plus vehicle bites (`tools/scenarios/D4-ThreatParity.ps1`, S14's helpers shared in `CreatureAggroHelpers.ps1`). Bites of Crabsnake, Ampeel, River prowler, Crabsquid, Lava lizard, Warper and Mesmer reach the partner; the Ampeel's shock hurts each player in their own game; a containment-born Stalker spares the partner. Fixed: a vehicle took no bites from creatures its pilot's game didn't simulate (new `CreatureAttackedVehicle`, relayed to the vehicle's lock holder). Not fixed, now FIX_SPEC S15: Crabsquid EMP, Mesmer hypnosis, lava rock and warp ball, Bleeder, Crabsnake grab. README fix table row | L3 windowless: first run 84 of 86 checks (the two vehicle cases failed: negative control); fixed build: full D4 PASS 95 checks, S14 PASS (all 11 cases, the two Alice-victim ones rerun after D4 left Alice in the Seamoth, now fixed in the scenario). L2 `VehicleAttack_ReachesOnlyTheVehiclesLockHolder` (fails without the creature-lock check); `dotnet test` 331 pass, 13 skipped. Ranged attacks, Prawn suit, Cyclops, world bleeders, latency: not run |
| 2026-11-02 | T2 | Done: buddy breathing (1 unit per 0.5 s from the donor's tank, half reaches the target via the server, 15 s reserve, offered below 30 % air or when down); the partner hand-target with pluggable actions for T1/T3; the server's partner-interaction check (online, not downed unless allowed, 4 m); en/de strings; README co-op table row | Headless: L1 `PartnerInteractionsTest`, L2 `BuddyBreathingTest` (fails without the processor). Windowless: `T2-BuddyBreathing.ps1` PASS (21 checks, incl. 2.24/s vs 0.91/s drain at 226 m); negative control without the processor FAIL. Full test suite green. Not checked windowed |
| 2026-11-02 | R2a | Done: the server keeps one animation state per type and the held item per player (in memory) and sends both to a player after their initial sync; the infection reveal is relayed but no longer kept as a pose | Headless: L2 `PartnerPoseReplayTest` with negative controls. The rejoin not run in game |
| 2026-11-02 | F1 | Done: `PartnerSignal` on the partner's body with a rule list (`PartnerSignalRules`, "faint" last); marker hidden within 12 m or in sight under 25 m, range 150; name tag only within its range; depth in the label; settings Off/Faint/Always and name-tag range (en + de) | L1 `PartnerSignalRulesTest`; windowless `F1-PartnerSignal` PASS. No screenshots |
| 2026-11-02 | D1 | Done (pain, breathing): `PlayerPainSound` from a Postfix on `PlayerDamageSounds.OnTakeDamage`, played on the partner's body within 30 m; the breathing loop on the body follows their underwater state and tank; paths read from the local emitters. Breathing is a 2D event | L1, L2 `PainSoundRelayTest`; windowless `D1-HearPartner` PASS; negative control: A0 probe. Not listened to |
| 2026-11-02 | D6 | Flare fixed: thrown out of the partner's loaded cells it stayed unlit in the thrower's inventory in the partner's game (no spawn sent); the server now sends those players `EntityDestroyed` for their stale copy. Metadata was fine | L2 `DroppedOutOfSightTest`; windowless `D6-ThrownFlare` PASS, fails the 120 m check without the fix. Lights drawn at 60–120 m: open (windowed) |
| 2026-11-02 | T4 | Done: the helm screen is interactable for the crew; engine and horn only for the pilot (engine still applies the partner's change); silent running paid only by the game with the lock; decoy patch type and relay fixed; bridge `hold` Down reaches `LeftHandButton`. Finding: the CanvasGroup never blocked the helm buttons (a standing player could already start the engine); silent running drained erratically in two games. README row | L2 `CyclopsCrewTest`; L3 windowless `T4-CyclopsCrew.ps1` PASS (56 checks); negative control on the unfixed patches FAIL (4 checks; silent running drain measured by hand). Not windowed, no real mouse click |
| 2026-11-02 | F2 | Done: `PingKind` + target tech type in `PlayerPingCreated`, labels built by each game (en/de); Danger/Look/Come here from the crosshair hit (creature aggression read from its components and the player's eco target type); "Ping: come here" on H; `uGUI_Pings` OnAdd/OnIconChange patches keep the icon and colour (the colour was lost on a re-add before too); price via `SignalInterference` (partners' `Interfered`, the local D2 hook returns false until D2). README row | L1 `PingRulesTest`; L2 `ContextPingTest` (fails with send-to-all); L3 windowless `F2-ContextPings.ps1` PASS (146 checks, creature table of 24 types); negative controls: without the patches FAIL (12 checks), unfixed `coop` FAIL. Not verified: two languages at once, real D2 interference, windowed markers, drillables/breakables in game |
| 2026-11-02 | G0 | Done: story gates (`StoryGateService`/`StoryGateState`/`StoryGateRules`, packets `StoryGateReady`/`Status`/`Start`, `StoryGateKind` with room for G1–G3), roster from `StoryGatePlayers` or every saved player, locked while a roster player is offline, readies cleared on timeout, area exit and disconnect, option off starts at once, admin `storygate status`/`release <kind>`; game-side `StoryGates` hold-and-resume API for G1–G3; Sunbeam radio lock (`RadioSunbeam4` stays queued while held); en/de texts; README co-op rows | L1 `StoryGateStateTest`, `StoryGatesTest`; L2 `StoryGateTest` (6 tests, all fail without `StoryGateReadyProcessor`); windowless `G4-DriveCoreTogether.ps1` radio part (lock across a quit and rejoin) PASS, fails without the radio hook. Full suite green |
| 2026-11-02 | G4 | Done: the heal that would seal the Aurora's last leak (`LiveMixin.AddHealth`) waits until every roster player is in the drive core room (box from the leaks' measured positions plus 6 m), then seals for both; remote health syncs never held. Goal key `AuroraRadiationFixed` (read in game) | Windowless `G4-DriveCoreTogether.ps1` PASS (24 checks); negative control with the coop hooks: 9 checks fail. L2 drive core presence test. Real welder button and the on-screen message not driven; room walls not measured (H) |
| 2026-11-02 | Wave 1 suite | `tools/run-suite.ps1 -Windowless` on merged `coop` (A0-A2, R1a, B1, B2, D4, D5a, R2a, F1, D1, D6, T2, T4, F2): **29 of 30 PASS**, incl. S13, S14 and every new feature scenario. **FAIL:** `S6-InteriorStateHolds`, Seamoth docking into the Cyclops 1 of 5 (hatch cycles 45/45 fine). Resolved: a windowless-only difference, not a regression (the bay's door animator stays culled after a cinematic in batch mode; Debug-only fix, S6 then 14/14 windowless, see FIX_SPEC S6). RAM during the run: free memory fell to 3.3 GB with one rig, so a second parallel rig doesn't fit | Suite logs in `LOCALAPPDATA/Nitrox/suite-runs/wave1` |
| 2026-11-02 | T3 | Done: Give on the partner hand-target opens the transfer screen with the partner's inventory copy; the copy refuses removals and turns an add into `ItemGiveRequest`; the server checks the pair, ownership, item kind and equipment, reparents and tells everyone; room checked on the giver's copy; en/de strings; README row | Headless: L2 `ItemGiveTest` (2 tests, fail without the processor). Windowless: `T3-HandItemsOver.ps1` PASS (37 checks); without the T3 code 21 fail. Full test suite green. Not checked windowed, no-room refusal code-read |
| 2026-11-02 | D2 | Done: each game decides its own interference (deeper than `SignalInterferenceDepth`, or a biome starting with `LostRiver`/`ILZ`/`InactiveLavaZone`/`Lava`/`ALZ`/`Precursor`/`Prison` or containing `cave`, case-insensitive; relayed by a deployed beacon within 150 m or a powered scanner room within its scan range) and sends it on `PlayerStats`; when either player is in interference the faint marker stays at the last contact (`origin` on a static object), flickers and reads "last contact 42 s / 2 min" (en, de); up close and with Always nothing changes; the server resets `Interfered` on join and leave and replays the partners' stats to a joining player; the partner marker is found by its `signal_<name>` object, never a carried beacon's ping. README row | L1 `SignalInterferenceRulesTest`, `PartnerSignalRulesTest`; L2 `DeepCutsLineTest` (fails without the server changes); L3 windowless `D2-DeepCutsLine.ps1` PASS (34 checks: 400 m, beacon, pocketed beacon, 50 m, Jellyshroom Cave, Alice deep, Always); unfixed `coop` FAIL (18 checks expected on the final script; 20 on an earlier revision). Marker selection: L1, D2 scenario re-run PASS. Not verified: scanner room in game, windowed look, thrown beacon, two languages, F2 scenario not re-run, joining while the partner carries a beacon |
| 2026-11-02 | D5b | Done: `HeardGoals` per player from the game's own flagged execute (`StoryGoalExecuted.Experiential`); the join payload leaves out lines another player heard and the joiner hasn't (`OwnFirsts`), the trackers keep them and pending delayed ones are skipped; old saves stay shared. Found logs resolved: a `Found` flag from `StoryHandTarget`; survivor PDAs turned out to be Encyclopedia goals, the partner gets the databank entry without the voice log. Limit: a player's own delayed line pending at a rejoin needs a new visit. README row | L1 `ExperientialGoalsTest`, `OwnFirstsTest`; L2 `OwnFirstsRejoinTest` (fails without the server change); L3 windowless `D5b-OwnFirstsAfterRejoin.ps1` PASS (21 checks), 5 fail on the code before D5b. Delayed lines, location goals, windowed not run |
| 2026-11-02 | Wave 1 suite | `tools/run-suite.ps1 -Windowless` on merged `coop` (A0-A2, R1a, B1, B2, D4, D5a, R2a, F1, D1, D6, T2, T4, F2): **29 of 30 PASS**, incl. S13, S14 and every new feature scenario. **FAIL:** `S6-InteriorStateHolds`, Seamoth docking into the Cyclops 1 of 5 (hatch cycles 45/45 fine); under investigation (windowless difference or regression). RAM during the run: free memory fell to 3.3 GB with one rig, so a second parallel rig doesn't fit | Suite logs in `LOCALAPPDATA/Nitrox/suite-runs/wave1` |
| 2026-11-02 | R2b | Done: nine arm states as `AnimChangeType` values (`using_tool`, `using_tool_alt`, `using_builder`, `using_pda`, `on_surface`, `jump`, `diving`, `diving_land`, `holding_tool`), sent from the local arms animator on change (off after 0.15 s); every arm write on the partner's body through `RemotePlayer.SetArmState` (single entry point for #2859 and T1), which also calls `ArmsController.Reconfigure` on a tool change; server replays them to late joiners except the fall states; join payload pose is the underwater state only. Findings: `jump` is a per-frame state, not a trigger; `using_builder` has no writer in the game; opening the PDA puts the tool away. README row | L1 `ArmStatesTest`; L2 `PartnerArmStatesReplayTest` (fails on the old processor); L3 windowless `R2b-PartnerArms.ps1` PASS (45 checks, incl. a rejoin; tool use driven on the sender's animator); unfixed `coop` FAIL (12 checks). Not verified: real tool input, the look of the poses, a fall onto land (windowed) |
| 2026-11-02 | B4 | Done, no code change: dousing an Aurora fire already reaches the partner, the server and late joiners and stays out after a restart (Cyclops fire path: `FireDoused` with the parent id, server destroys the batch entity, parsed batches are saved) | L2 `AuroraFireTest` (fails without the server destroy); windowless `B4-AuroraFiresStayOut.ps1` PASS (12 checks) on unchanged `coop`, so no failing negative control. Not covered: half-doused health after a restart, the real extinguisher aim |
| 2026-11-02 | B3 | Done: base power synced and saved (#1811). `PowerSourceMetadata` (tag 96) for solar panels and reactors, optional `Power` in `ThermalPlantMetadata`; `BasePowerSync` sends the lock holder's value (≥ 1 % change and 5 s, at once on empty/full), the other games keep simulating and take it over; server accepts power only from the lock holder and merges thermal updates; spawners restore the stored value (full when none, so old saves load as before); nuclear reactor rods swapped by the producer only (`BaseNuclearReactor_ProducePower_Patch`); `diff` ignores `"Power"`. README row | L1 `BasePowerSyncTest`, `WorldServiceSaveLoadTest` (round trip, pre-B3 JSON); L2 `BasePowerTest` (fails with the old processor); L3 windowless `B3-BasePowerPersists.ps1` PASS (38 checks); negative control on the unfixed build FAIL (11 checks). Not in game: thermal/solar sync, lock handover, night drain |
| 2026-11-02 | T1 | Done: at 0 health the player goes down (one `LiveMixin.Kill` Prefix; through when already down, out of air, sub destroyed, heat/lava, option off; heat kills a downed player too); health 1, invincible, pushed out of a vehicle, input locked, camera free, no interaction, pulsing fade, countdown, air keeps draining. The server owns the window (`RescueService`: 60/30/none, reset by a completed sleep or 15 min; nobody up → ends at once; paused while the downed player is offline, kept across a restart (L2: downed player left first; with both online only a shutdown guard, untested); rejoin still down), revive by hand 6 s → 20 or carrying a first aid kit 2 s → 50 (kit destroyed for all), expiry lets vanilla death run. Downed body holds the `player_death` pose, weak pain sound. (H): a first aid kit can't be held in hand (not a hand item), so any kit carried counts. Admin `rescue status|rest`. README row | L1 `RescueRulesTest`, `DownedRulesTest`; L2 `RescueWindowTest` (7 tests, all fail without the server processors); L3 windowless `T1-RescueWindow.ps1` PASS (73 checks); negative control with the Prefix disabled FAIL (35 checks). Full suite green. Not checked: windowed look (fade, countdown, pose), vehicle push-out, lava while down, rejoin while down in game |
| 2026-11-02 | D3 | Done: `DistressRule` before D2's last contact: full marker alpha (0.5, the game's maximum) at any distance, in every mode and through interference, red via `uGUI_Pings.OnColor` + `colorIndex` 2 ((H): `colorIndex` alone isn't picked up), "<name> · down · 42 s", moved to the real position every 5 s with `event:/interface/ping` ((H) answered); ends on revive, expiry or death. README row | L1 `PartnerSignalRulesTest` (D3 cases); L3 in `T1-RescueWindow.ps1` (400 m with the line cut: pulses at 3.8/8.8/14.1 s, marker stale between pulses, ping per pulse), fails with the T1 Prefix disabled. Windowed look not checked |
| 2026-11-02 | P2 | Done: (H) partly wrong. The holder being away doesn't matter: every game runs the egg timer. The cause is a race. When the game without the tank's lock ripens the egg first, `Hatch` destroys it without a creature and `LiveMixin.Kill` broadcasts `EntityDestroyed` (eggs are `destroyOnDeath`), so the egg is gone everywhere. A tank split off by deconstruction also had no lock holder. Fix: games without the lock skip `Hatch` and keep the ripe egg; the server claims the split-off tank for the deconstructing player. Aquarium: works, the partner sees the fish. | L2 `ContainmentTankLockTest` (split test fails without the fix). Windowless `P2-ContainmentEggs.ps1` on the new fixture `p2-containment-base`: PASS (33 checks); negative control with the pre-fix build: 12 fail (egg gone everywhere, no creature). Build + tests: 388 pass, 13 skipped, 1 failure that also happens on `coop` without this branch (`DroppedOutOfSightTest`). Not in game: stacked-tank split, the "egg discovered" message for the partner. |
| 2026-11-03 | P1 | Done: playing with the cuddlefish or giving it a command takes its lock as exclusive (bench pattern) and drops back to a normal lock, so it follows whoever played with it last; `CuddlefishMetadata` (tag 95: follow/stay, farewell, water park state); only the simulating game warps it; a following cuddlefish keeps its holder out of their sight (server). Findings: a released cuddlefish is a cell entity; each game's copy warped to its own player; a stay was lost when the partner's game took the lock. README row | L1 save/load; L2 `CuddlefishLockTest` (out-of-sight test fails without the server change); windowless `P1-CuddlefishBoth.ps1` PASS (33 checks); negative control on the pre-P1 build: 14 fail. `dotnet test` 394 pass. Not in game: farewell, tank release with the fix, anything windowed (animations, tricks: R1b) |
| 2026-11-03 | Wave 2 suite | `tools/run-suite.ps1 -Windowless` on `coop` @ `72ca17ae` (wave 2 merged: G0, G4, D5b, T3, D2, R2b, B4, S6 fix): 31 of 36 PASS. S1 (one desync reading) and S2-MapRoom (another run's game still held the patcher DLL) passed on re-run. S14 and D4 each missed one creature target-pick check (`sandshark-AB`, `crabsquid-AB`; the crabsquid one also misses on later runs): flaky AI target choice, follow-up. **T4 failed 14 of 56:** T3's Give opened the transfer screen when the crew member aimed past the pilot at the helm screen, so every helm click went nowhere; fixed (no Give while the partner pilots or sits in a vehicle), T4 then 56/56 | Suite logs in `LOCALAPPDATA/Nitrox/suite-runs/wave2` |
| 2026-11-03 | Wave 3 merge | Merged S16 + S16b/c (leviathan sync), B3, T1 + D3, P1 + P2 and the T4 fix; re-ran the affected scenarios windowless on the merged build: T1 73, B3 38, P2 33, S1 62, S2-MapRoom 38, S16 14 (incl. the roam case), S14 65/66 and D4 94/95 (the target-pick flakes above). **P1 failed 6 of 33** after the merge: S16's new out-of-cell hand-over skipped P1's keep-with-holder rule; fixed, P1 then 33/33. Build green, 505 tests pass. **T1 explosions (decided 2026-11-03):** a crashfish explosion or fire puts the player down (rescuable); only the Cyclops' destruction, heat/lava and drowning kill outright. §2, §2.2, T1 and §11 updated | Suite logs in `LOCALAPPDATA/Nitrox/suite-runs/wave3`, `wave3-fixes` |
| 2026-11-03 | B1 (warpers, bleeders) | Done: only the game that simulates a warper spawner (utility whitelist) spawns its warper, registers it and marks it spawned; the other games link it to their spawner; the warp-out is sent when it starts and played everywhere. Bleeders on the movement whitelist. Findings: a late warp-out packet, and a duplicate warper when the server sent one back to its own game (ghosts). Bleeder attach on the partner stays open (FIX_SPEC S15d, M: the body collider is a trigger), warp ball too (S15c) | L2 `WarperSpawnerTest` (2, fail without the whitelist); windowless `B1-WarpersAndBleeders.ps1` PASS (48 and 42 checks), negative control 17 of 40 FAIL. Full test suite green. Not checked: the warp-out effect in the partner's game |
| 2026-11-03 | G3 | 3a + 3b done, 3c not built: the Sea Emperor's platform waits until both players stand in its trigger box (measured: 50 x 15 x 70 m turned 151 degrees; `StoryGateArea` got an optional yaw), each game starts its own platform; the incubator hatches once both used it (carrier hatches, partner confirms and hears the soundscape and music). 3c: the partner's game never gets a cure ball (its copies of the babies never visit the mother: `SeaEmperorBaby_Start_Patch` skips any baby with a parent, and spawned entities sit under their cell root), so a "both click" gate would deadlock; findings and a plan (fix the baby chain windowed, then gate; fallback: a presence gate) in G3. Bridge `sounds` records 2D one-shots. README row | L1 area/rules/texts; L2 `StoryGateTest` Sea Emperor and hatching; windowless `G3-SeaEmperorTogether.ps1` PASS (31 checks, incl. S12 in game: cured offline, rejoins cured); negative control 14 of 26 fail. Windowed not run |
| 2026-11-03 | G1 + G2 | Done: the gun terminal and the rocket launch wait for both players' clicks (`ALL_READY`), each game plays its own cinematic / launches its own player from its held click. Gun: Prefix on `PrecursorDisableGunTerminal.OnHandClick` only when cured (denied path ungated), `Cancel` on every `OnTerminalAreaExit`. Rocket: Prefix on `LaunchRocket.OnHandClick` before `SetLaunchStarted` (transpiler unchanged, delta -8); the rule gets the cockpit box of the server's `RocketBase` entity (measured 35.2 m above the rocket's root, ±7/±6/±7 m), so a click only counts while aboard; new server `RocketLaunchProcessor` relays the launch only after the gate started. Texts `Nitrox_StoryGateGun*`, `Nitrox_StoryGateRocket*` (en/de) | L1 `StoryGatesTest`; L2 `GunAndRocketGateTest` (6 tests; the no-relay test fails without the processor); windowless `G1-GunAndRocketTogether.ps1` PASS 29, negative control 6 FAIL (4 G1, 2 G2). Not driven: preflight checks (`forcerocketready`), the credits; not checked windowed |
| 2026-11-03 | B1 (bleeders) / FIX_SPEC S15d | A bleeder latches onto the partner too: attach on the partner's body in the simulating game, suck relayed with the bleeder as dealer, lets go in a base, a vehicle or when downed; the attach is mirrored in the other games (arms fight it, hits kill it for both). Fixed a copy marking the partner's own attach target occupied for good. README rows updated | Windowless `S15d-BleederOnPartner.ps1` PASS (52 checks); negative control 21 of 52 FAIL; full test suite green. Windowed look and lock hand-over while attached not checked |
| 2026-11-03 | R1b | Done: upstream #2859 merged, then: hatch use keyed on the player name (server adds the sender only; old saves load); #2859's `InCinematic` folded into `RemotePlayer.IsPoseLocked` (read by the animation controller, not assigned); its arm writes through `SetArmState` (own states held back during a cinematic, replayed after); lock lifecycle (only the cinematic patches' own locks given back, bed side kept until getting up, no lock under a Cyclops/base/vehicle/docking bay/creature or for blacklisted cinematics, only the local player's cinematics); bed: no local time skip, late joiner gets bed-side locks; bench: no sit sent when refused, seat from movement. Findings: session ids don't survive a save; as merged the helm, docking and intro would compete for locks; the copy sat 1.2 m low. README row | L1 save/load (fails on session ids) + old save; L2 `EscapePodHatchUseTest`, `CinematicLockTest` (each fails without its fix); windowless `R1b-SeeEachOtherSit.ps1` PASS (41 checks), negative control on `coop`: 14 of 40 fail; S3, T1, T4, S6 PASS. `dotnet test` 510 pass. Not windowed: poses, seat height, first-use pod scenes |
| 2026-11-03 | R2c | Done: the partner's held scanner, builder, welder and laser cutter play their beam, sparks and sound while the partner's `using_tool` is on (not during a cinematic): `RemoteToolEffects` on the body; the builder beams at the ghost the partner's game last progressed (prefix on `BuilderTool.LateUpdate`, which otherwise turns the copy's beams off every frame); the welder and cutter effects use the partner's underwater state; only non-relayed loops play (the cutter's is whitelisted). Findings: the scanner's and builder's tool animators are null in the prefabs; the sparks sit at the tool tip; #2463 not shown fixed (suspect `LaserCutObject` moving the local look target, H); Seaglide not built (drains the battery, no `using_tool`). README row | L1 `RemoteToolEffectRulesTest`; windowless `R2c-PartnerToolEffects.ps1` PASS (76 checks), negative control (component off): 36 of 76 fail. `dotnet test` 532 pass. Not verified: looks and sounds (windowed), a real button press, a cinematic during tool use, #2463 |
| 2026-11-03 | T5 | Done: hold on to the hull of a Seamoth the partner pilots ("Hold on" on the hull, the server grants it), ride along outside as a swimmer (Normal mode, motor off, air drains, no tools), let go by the Exit key, when down, when the pilot gets out or leaves, when it docks or is destroyed. The hitcher is put on a hull handle every frame (not parented) and keeps sending movement; the other games hang the body on the same handle (no doubled lag). Server keeps hitches in memory for late joiners. Option `SeamothHitch` (true). README row added. Seen once: the partner's game can lose the pilot state after a dock (H, upstream movement race) | L2 `SeamothHitchTest` (3, fail without the server processors); windowless `T5-HitchARide.ps1` PASS (72 checks; 209 m drive, per-frame on the handle in both games); negative control (switch off) 21 of 72 FAIL; T1 (73) and S6 (14) still pass; full suite green. Windowed look not checked |
| 2026-11-03 | B6 | Cannons done, picture frames deferred: packet `CannonEffect` (grab, release, propulsion shot, repulsion shot; default relay, not persisted) played by `CannonEffects` on the partner's copy of the held cannon; `RemotePropulsionBeam` draws the beam without grabbing on the copy; a repulsion shot takes the object's exclusive lock before pushing it (as a grab), sends its flight and keeps a normal lock. Found and fixed: a propulsion shot kept the exclusive lock on the shot object (the partner could never grab it); the grab setter now gives it back on every let-go. Picture frames (#2840): review has only two nits; the open choices (where the image lives, cap, how the partner's frame draws it) are written down with a one-day minimal core for a decision; tag 97 stays reserved. README fix row | `dotnet test` 521 pass; L3 windowless `B6-Cosmetics.ps1` PASS (30 checks); negative control on the unfixed build 9 of 30 fail. Not verified: the look and sound (windowless), real trigger input, the Prawn suit arm (not covered) |
| 2026-11-03 | G3c + FIX_SPEC S17 | Done (branch `feat/4-g3c-cure`): the partner's copies of the Sea Emperor babies now visit their mother, leave and drop cure balls in the partner's game (S17: the Start patch skipped any baby with a parent; copies get their egg's id, stay hidden during the local hatching, follow their own cinematic; a teleported baby is destroyed on the server and the other games). The cure waits until both took a ball (`CURE`, `ALL_READY`), each with their own cure scene; a relayed cure waits for the own scene; offline partner: locked, `storygate release cure`. README rows | L1 rule + texts, L2 `Cure_StartsWhenBothTookABall_ALonePlayerIsLockedUntilReleased`; windowless `G3c-CureTogether.ps1` PASS (33, only the simulating game's animation links driven), negative controls 7 of 17 (old code) and 7 of 20 (partner waits for its own animation). One windowed run (before the follow-the-simulating-game fix) failed 11 of 21: the partner faced away, his egg and baby animators culled, his copies were teleported away before their visit; `G3-SeaEmperorTogether.ps1` PASS (33, S12 with the release). `dotnet test` 516 pass. Windowed re-check of the fixed partner chain not run |
| 2026-11-03 | Wave 4 suite | Full windowless suite on `integration/wave4` (before the MultiNaughtica merge): 40 of 50 passed. Failures: S3 (G1 now holds the gun terminal for both players; the scenario now runs with `StoryGatesEnabled=False`), S4 (death step changed on `coop` by MULTINAUGHTICA M5), and S7, S9, S10, B3, G4, P1, which ran while another session's game runs were up (S7 aborted on low RAM, G4 timed out joining); known flaky S14 (`reaper-AB` this time) and D4 (`crabsnake-AB`). After merging `coop` (M1–M9, `e31e5537`): build green, 784 tests pass; re-run of S3, S4, S7, S9, S10, S15d, B3, G3, G3c, G4, M2, M5, P1: 13 of 13 pass. Watch: the D2 headless test `InterferenceIsRelayed_AndALateJoinerGetsItAtOnce` fails now and then under parallel load (passes alone), R1b's pod-ladder step failed once (3 of 41) | Windowless suite + targeted re-run on the merged build |
| 2026-11-03 | G3c + FIX_SPEC S17 | Windowed re-check (`G3c-CureTogether.ps1 -Natural`, rig 0, windows) on the merged build (`integration/wave4` with MULTINAUGHTICA M1–M9): PASS, 33 checks. The earlier windowed failure (11 of 21, culled animators) is fixed by following the simulating game | Windowed scenario |
| 2026-11-07 | T1 air countdown | Playtest: down underwater, the countdown showed the window while the air ran out first (she drowned after 21 s). The downed game sends its seconds of air with `PlayerDowned`; both countdowns show the earlier deadline, with an "of air left" text for the downed player (en, de). No rule change | L1 `DownedRulesTest` (drain rate, deadline); L2 `RescueWindowTest.AirLeft_IsPassedOn_AndALateJoinerGetsWhatIsLeft`; windowless `T1-RescueWindow.ps1` (air countdown and Bob's label checks) |
| 2026-12-06 | T3 worn gear | Fix: the partner's side of the give screen held their worn gear (only `PlayerMetadata` changes on equip), so mid-game gear filled the 6×8 copy and the room check refused; worn items now go to `RemotePlayer.WornItems` by the ids in `PlayerMetadata.EquippedItems` (before or after the items arrive). Second cause: the first joiner's health changes sent the player's oxygen as their entity's metadata (transient lock on their own entity, `Extract(GameObject)` finds `Oxygen` first), wiping what they wear for the partner; the server ignores non-`PlayerMetadata` for a player entity and rebuilds it at join from `Player.EquippedItems` | Repro on a copy of the two players' save (copy 25 items for 18 carried, no room). L2 `PlayerWornItemsMetadataTest` (2, fail without the server change); windowless `T3-GiveToGearedPartner.ps1` PASS (71), unfixed `coop` FAIL (26 of 39); `T3-HandItemsOver.ps1` 36/37, the battery-after-restart check fails on `coop` too (follow-up); save copy on the fixed build: gives both ways incl. 2×2. 790 tests pass. Not windowed |
| 2026-12-06 | T6 | Done: a Cyclops' critical warnings (creature attack, fire, hull low, hull critical, abandon ship) reach its crew outside it within `CyclopsAlertRange` (500 m): the lock holder's game sends `CyclopsAlert`, the server passes it to the players who last stood in that sub (saved `LastCyclopsId`), aren't in it and are close enough, once per sub and kind in 5 s; their game plays the sub's own line at the listener with "Cyclops 'Nemo': <line>" ("Cyclops: <line>" unnamed), en/de; destruction replays in other games don't send. Hull damage reminder, overheat, cavitation and the rest left out. Found: a new Cyclops has no name; the outside game has the sub loaded at 600 m; a crew member aboard without the lock never hears creature attack (not changed). README and PLAYING.md rows | L1 `CyclopsAlertRulesTest`, `PlayerDataSaveLoadTest`; L2 `CyclopsAlertsOutsideTest` (2 of 3 fail without the processor); L3 windowless `T6-CyclopsAlertsOutside.ps1` PASS (40 checks), unfixed `coop` FAIL (12 of 40), both before the replay guard and the uniform 5 s rule (L1/L2 only). `dotnet test` 794 pass, 13 skipped. Not heard with sound; a lock holder outside (parked sub), vehicles, base and rejoin not run in game |
