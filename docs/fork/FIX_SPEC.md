# Fix spec: top 10 for a two-player story run

This is the work list for the `coop` branch. The ranking method and all other issues are in
[ISSUE_TRIAGE.md](ISSUE_TRIAGE.md). How each fix is verified is in [TESTING.md](TESTING.md). Background for agents is
in [AGENTS.md](../../AGENTS.md).

Snapshot: upstream `master` @ `62ef043a`, 2026-11-01. Line numbers refer to that commit and will drift, so search by
symbol name.

## How to read an item

- **Mode**:
  - **Adopt**: merge an open upstream PR as is.
  - **Adopt + fix**: merge it, then apply the listed corrections.
  - **Finish**: an upstream PR exists but isn't usable yet, so take it over.
  - **Build**: no PR exists; implement it ourselves.
  - **Verify**: reproduce on current master first.
- **Bites in**: when in a playthrough you'd first hit the bug (Start / Early / Mid / Late). Use it to schedule work
  ahead of where a playthrough is in the story.
- **Evidence tags**: *confirmed* = read in Nitrox code or decompiled game IL. *hypothesis* = plausible, must be checked
  before coding. *[asset]* = a value from Unity serialized data that the IL can't show.
- **Done when**: `dotnet build` + `dotnet test` pass, the item's automated check passes (see TESTING.md), and a line
  is added to the **Log** at the bottom.

## Priority and execution order

| Rank | Item | Issues | Bites in | Mode | Size |
|---|---|---|---|---|---|
| 1 | S1 Cyclops damage, leaks and fires persist | #2220 #2230 | Mid | Adopt + fix #2881 | M (merge + test) |
| 2 | S2 Items in charger / scanner-room / upgrade slots vanish | #2259 #2696 #2576 | Early–Mid | Build | M |
| 3 | S3 Precursor gun deactivation not seen by partner | #2640 | Late (story gate) | Build | S |
| 4 | S4 Creatures don't die for the other player | #2510 #1701 | Early → | Adopt #2902 + #2867 with fix | S–M |
| 5 | S5 Base leaks and flooding desync | #2769 #2808 | Mid | Adopt #2798 + Finish #2811 | S + M |
| 6 | S6 Player stuck "swimming" indoors (drowns) | #2712 #2306 | Mid–Late | Build | M |
| 7 | S7 Containers overfill, duplicate, or items respawn | #2495 #2494 #2047 #2691 | Early → | Build | M–L |
| 8 | S8 Battery duplication from empty tools | #2668 | Early | Adopt #2809 | S |
| 9 | S9 Player spawns outside the escape pod | #2898 | Start | Adopt #2899 | XS |
| 10 | S10 Scanner room isn't shared | #2410 #2046 #2151 #1425 | Early–Mid | Build | L |

Rank is severity × likelihood for our run. **Execution order is different, cheapest safe wins first:**

1. **Phase 0, baseline (before anything else):** S0.1 + S0.5 + S0.6 from TESTING.md. Verify the vehicle-movement
   regression #2761 is fixed on master (fix #2864 merged 2026-09-06). Set up world backups (done for every server
   start: `backups/server-starts/`, see [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M3).
2. **Phase 1, adopt batch + small builds:** S9 (#2899) → S5a (#2798) → S8 (#2809) → S4 (#2902, then #2867 with fix)
   → S3 (small build) → S7 step 1 (ghost cell entries; pure server logic, L1-testable). A playthrough can start on
   this build.
3. **Phase 2:** S1 (#2881). This is a **one-way save-format change**, so back up the world first.
4. **Phase 3, builds (after S0.4, the scenario runner):** S2 → S7 → S6 → S5b → S10.
   S3 must be in before a playthrough reaches the Disable-Gun terminal. S10 is the biggest and least urgent.

Merge-order facts from a trial merge of all candidate PRs on `62ef043a` (no build):
- Everything merges cleanly except **#2881 × #2899**, which both add a constructor parameter to
  `Nitrox.Server.Subnautica/Models/GameLogic/EscapePodManager.cs`. Keep both.
- **#2867 merges cleanly but breaks #2902 at runtime** (see S4).
- Network type indices come from type names, so **the server and both players must run the same build**.

---

## S0: Test rig (prerequisite, not a bug)

See [TESTING.md](TESTING.md#build-order-spec-item-s0). Minimum before Phase 1: S0.1 (one-command dual client through the
existing Debug-only `Nitrox.Launcher.exe instantlaunch --save <save> --players A B`), S0.5 (save → load round-trip test helper) and
S0.6 (`/report` bundle). Minimum before Phase 3: S0.4 (scenario runner).

**Status (branch `fix/s0-test-rig`, merged into `coop` on 2026-11-01):**
- S0.1 `tools/dual-client.ps1`, **run on the dev PC**: both players join in about 20 s, `-WaitForJoin` prints PASS, and
  `-Stop` cleans up. It needed two launcher fixes. Upstream's `instantlaunch` with two names refused to start the second
  game unless *Allow multiple game instances* was on. And all games shared one `Player.log`, so each now gets
  `Player-<name>.log`. Our docs also had the wrong argument syntax (it's `--save … --players …`).
- S0.5 `Nitrox.Test/Helper/SaveLoadRoundTrip.cs` plus `WorldServiceSaveLoadTest` (base with chargers and a scanner room).
  The charger test passes on current code, as expected: S2's root cause is client-side resync deletion, not the save
  format. So the test guards against future format changes; it doesn't reproduce S2. Finding: `BuildEntity`'s JSON
  constructor forces `SpawnedByServer = true` on load (same pattern as `ModuleEntity`, intended for simulation locks).
- S0.6 `/report` + F4 (client bundle on each player's PC, server bundle with a save snapshot on the server's PC),
  **verified in game** from both players. No packet ring buffer yet.
- S0.4 replaced by the **dev bridge** (branch `fix/dev-bridge`, 2026-11-02): Debug-only localhost control of each game
  and the server from the shell (`tools/bridge.ps1`), a desync detector (`bridge.ps1 diff`), and scenario scripts in
  `tools/scenarios/`. S3 and S8 pass in game, and both fail with their fix removed. See
  [TESTING.md](TESTING.md#the-dev-bridge-driving-games-from-the-shell).

---

## S1: Cyclops damage, leaks and fires persist (#2220, #2230), p/0

**Symptoms:**
- The Cyclops explodes despite high health.
- Health isn't full but there are no leaks to repair.
- Minor damage suddenly spawns 4 leaks and a fire.
- Repairs aren't kept after a restart.

**Root cause** (confirmed, upstream analysis on #2220 + code):
- `CyclopsMetadata.Health` is persisted through the metadata pipeline.
- The `CyclopsDamage` packet, which carries the active damage points, fires and sub-health, is only *relayed* by its
  server processor. Nothing is stored and nothing is sent to late joiners.
- The client rebuilds the whole damage set from each packet, so drift between players gets "caught up" in bursts.

**Plan: Adopt + fix [#2881](https://github.com/SubnauticaNitrox/Nitrox/pull/2881)**
(+972/−781, 50 files, CI green, active review, no formal approval yet). What it does:
- Fires and damage points become real persisted entities: `CyclopsFireEntity`, `CyclopsDamagePointEntity`,
  `CyclopsDamagePointMetadata`.
- The `CyclopsDamage` relay path is removed.
- Extinguishing is synced and throttled.
- The intro escape-pod fire and the extinguisher FX are also synced.

Fixes when merging:
1. Resolve the `EscapePodManager` constructor conflict with #2899 (keep both new parameters).
2. Add the missing `[ProtoInclude(<next free tag>, typeof(CyclopsDamagePointMetadata))]` on `EntityMetadata`. Our saves
   are JSON with type names so it works without it, but keep the model consistent.
3. Check upstream for new commits first (`git fetch upstream pull/2881/head:pr-2881`). The author asked for a group test
   on 2026-10-28.

**Save risk:** a world saved with #2881 refuses to load on a build without it ("restore a backup" error, no silent wipe).
**Back up the world before first use.** Test with a save that already has a damaged Cyclops.

**Automated check:**
- L3 scenario `CyclopsDamagePersists`: A rams the Cyclops (or applies damage through `LiveMixin.TakeDamage` on the
  sub). B asserts the same damage-point indexes and fires.
- A repairs one point. The server restarts. Both assert the persisted set and the health.

**Acceptance (during play):** after a session with Cyclops damage, relog. Leaks, fires and health match for both
players.

**Status (branch `fix/s1-s5b-cyclops-flood`, 2026-11-02):** #2881 merged with fixes 1 and 2 (tag 92). L1 and L3 pass. See the Log.
A Cyclops destroyed by damage (not covered by S1's scenario) is [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M1.

---

## S2: Items in charger, scanner-room and upgrade-console slots vanish (#2259, #2696, #2576)

**Symptoms:**
- Batteries and power cells in chargers are gone after a rejoin.
- Modules on a Seamoth docked in a moonpool disappear after "Resync base buildings".
- Scanner-room upgrade chips vanish after a server restart.
- Scanner cameras multiply in their slots after restarts.

**How it's modelled:**
- Equipment slots (charger, reactor, upgrade console, vehicle modules) → `InstalledModuleEntity(Slot, ClassId)`, parented
  to `Equipment.owner` (`NitroxClient/GameLogic/EquipmentSlots.cs`, `Helper/EquipmentHelper.cs`), spawned by
  `Spawning/InstalledModuleEntitySpawner.cs`.
- `ItemsContainer` contents (lockers, scanner-room upgrades) → `InventoryItemEntity` (`GameLogic/ItemContainers.cs`).
- The scanner room is a `MapRoomEntity` (id + cell).
- The server deletes entities only on an `EntityDestroyed` packet.

**Root cause A: resync deletes equipment on the server** (confirmed, code + IL):
1. `BuildingResyncProcessor.ClearBaseChildren` calls `Object.Destroy` on base modules and docked vehicles.
2. In vanilla, `Pickupable.OnDestroy` → `SetInventoryItem(null)` → `Equipment.RemoveItem`.
3. `Equipment_RemoveItem_Patch` → `EquipmentSlots.BroadcastUnequip` sends **`EntityDestroyed` for every non-player
   owner**.
4. So the server permanently deletes the batteries and modules. The client still shows them because it respawns from the
   pre-delete snapshot, and the loss only appears after a rejoin or restart.

**Root cause B: echo** (path confirmed, impact *hypothesis*):
- `EntityDestroyedProcessor.DestroyPickupable` calls `pickupable.OnDestroy()` **without** a `PacketSuppressor`, so every
  other client re-sends `EntityDestroyed`.
- That can delete an item the original player has just re-created somewhere else.
- `Entities.DestroyObject` (`CleanupExistingEntities` on force-respawn) has the same pattern.
- This may explain "batteries vanish after a plain logout, without Resync", which code reading alone doesn't explain.
  **Reproduce it.**

**Root cause C: scanner-room children are saved but never spawned** (confirmed):
- `InteriorPieceEntitySpawner.RestoreMapRoom` only sets the id.
- `BuildEntitySpawner` and `BuildingResyncProcessor.OverwriteBase` call it but never spawn the `MapRoomEntity`'s
  `InventoryItemEntity` children.
- So clients never see upgrades the server still holds. Deconstructing the "empty" room then really deletes them.
- Cameras (#2576, confirmed in IL): `MapRoomCameraDocking.Start` spawns a fresh camera unless `deserialized` is set, and
  only `OnProtoDeserialize` sets it. Nitrox never proto-deserializes, so each load adds cameras without ids.

**Plan: Build:**
1. `ClearBaseChildren`: inside `using (PacketSuppressor<EntityDestroyed>.Suppress())`, first detach every equipped
   `Pickupable` under the destroyed children and docked vehicles (`SetInventoryItem(null)` while suppressed), then
   destroy.
   - Alternative: skip in `BroadcastUnequip` when `pickupable.isDestroyed && BuildingHandler.Main.Resyncing`.
   - Avoid a global `isDestroyed` guard: legitimate consumption, such as the Cyclops decoy tube, may use that path.
     *Check it.*
2. Wrap `OnDestroy`/`SetInventoryItem` in `EntityDestroyedProcessor.DestroyPickupable` and in `Entities.DestroyObject`
   in the same suppressor.
3. `RestoreMapRoom`: after setting the id, apply metadata (S10) and
   `yield return entities.SpawnBatchAsync(mapRoomEntity.ChildEntities.OfType<InventoryItemEntity>().ToList<Entity>(), true)`.
   Pass `Entities`/`EntityMetadataManager` in from `BuildEntitySpawner` and `OverwriteBase`.
4. New `MapRoomCameraDocking_Start_Patch` (Prefix): set `deserialized = true` for rooms restored from server data. Give
   freshly built rooms' cameras deterministic ids (`mapRoomId.Increment()`, as `SetupBench`/`SetupWaterPark` do).

**To check in game first:**
- Where the `StorageContainer` sits under `MapRoomFunctionality` (decides how `InventoryContainerHelper.TryGetOwnerId`
  resolves the owner).
- That `Destroy` completes before `WaitForEndOfFrame` resumes.

**Automated check:**
- L1: unit tests for the server side are limited here. Use the save → load round-trip helper on a base with charger
  children and a map room with upgrades.
- L3 `BaseEquipmentSurvivesResync`: a base with a battery charger, power-cell charger, reactor and docked Seamoth with
  modules. A presses Resync inside, then outside the base. The server log shows **no `EntityDestroyed` for item ids**.
  Both rejoin and the server restarts: everything is still there.
- L3 `UnequipEcho`: A removes a battery while B is nearby. A rejoins and still has the battery.
- L3 `MapRoomUpgradesPersist`: 2 range upgrades and exactly 2 cameras after a restart. Take a camera out → after a
  restart, 1 docked + 1 in inventory.

**Overlap:** #2811 (S5b) also edits `BuildingResyncProcessor.cs` and adds a metadata type. Expect conflicts and a race
for the next `ProtoInclude` tag.

---

## S3: Precursor gun deactivation isn't applied for the partner (#2640), p/0, story gate

**Symptoms:**
- After one player disables the gun at the Quarantine Enforcement Platform terminal, the partner's launch button in the
  rocket says the gun is still active. Their terminal keeps opening and prompting.
- If the gun is disabled before the Sunbeam sequence finishes, the partner's client keeps running the shoot-down
  goals.
- The gun's animation looks wrong ("drinking in the water") during the Sunbeam event.

**Root cause** (confirmed in IL + Nitrox code):
- `PrecursorDisableGunTerminal.OnPlayerCinematicModeEnd` calls `StoryGoalCustomEventHandler.main.DisableGun()`, which
  sets `gunDisabled = true` and triggers the `gunDeactivate` goal. The goal reaches other clients through
  `StoryGoalExecutedClientProcessor` → `StoryGoal.Execute` → `NotifyGoalComplete`.
- **`gunDisabled` is only ever written in `Awake` and `DisableGun`**, so on the partner it stays `false` until a relog.
  Late joiners are fine because `StoryGoalInitialSyncProcessor` re-runs `Awake()`.
- `gunDisabled` is read by `LaunchRocket.OnHandClick`
  (`IsRocketReady && !launchStarted && (gunDisabled || forcedRocketReady)`), by the terminal hover/area code, and by
  the Sunbeam branch of `NotifyGoalComplete`.
- The server already persists the goal in `CompletedGoals`.
- Today the Nitrox terminal patch (`PrecursorDisableGunTerminal_OnPlayerCinematicModeEnd_Patch`) syncs only `firstUse`.

**Plan: Build (small, client only):**
1. New `NitroxPatcher/Patches/Dynamic/StoryGoalCustomEventHandler_NotifyGoalComplete_Patch.cs`: a **Prefix** that sets
   `__instance.gunDisabled = true` when `key` equals `__instance.gunDeactivate.key` (ordinal ignore-case).
   - Use the field, not a literal. The literal is probably `"Goal_Disable_Gun"`, but the field value is *[asset]*.
   - A Prefix makes the same call's Sunbeam branch take the cancel path, as in vanilla.
   - It covers remote goals, local schedules, `PlaySunbeamEvent` and the `goal` console command, and it's safe to run
     twice.
2. Optional: if the partner's terminal is open at that moment, close it (`SetOpen(false)`). **Built in
   [MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m)** (2026-11-02), with the server dropping
   `RadioSunbeam4` from its radio queue; not run in game yet.
3. Gun animation: *hypothesis only*. `PrecursorGunAim.LateUpdate` exits early when `target` is null, and `target` is
   only set in `PrecursorGunTarget.Start` if `PrecursorGunStoryEvents.main.gunAim` exists then. Load order, or Nitrox
   re-calling `PrecursorGunStoryEvents.Start()` from `StoryGoalInitialSyncProcessor`, may break it. Instrument `target`,
   the animator parameters and `VFXSunbeam.main` on both clients (`/sunbeam storystart|countdown|gunaim`) before
   changing anything.

**Automated check:**
- L1 can't cover this: `StoryGoalCustomEventHandler` is a MonoBehaviour that MSTest can't construct. If you extract the
  key comparison into a static helper, unit-test only that.
- **The real check is L3.** Scenario `GunDisableSyncs`: give A the cure goal (console `cureplayergoaltrigger` triggers `Infection_Progress5`,
  which is assumed to be the terminal's cure goal, *[asset]*). Teleport both near the terminal and A uses it. Assert
  `StoryGoalCustomEventHandler.main.gunDisabled` on B, and that `LaunchRocket.OnHandClick` on B passes the gun check.
  Don't use `forcerocketready`, which bypasses the check.
  **Built:** `tools/scenarios/S3-GunDisableSyncs.ps1`. Read at runtime: the terminal's `onPlayerCuredGoal.key` is
  `Infection_Progress5` and `gunDeactivate.key` is `Goal_Disable_Gun` (both `GoalType.Story`). No rocket in a fresh
  world, so the `LaunchRocket` click isn't exercised; the scenario checks the `gunDisabled` field it reads.
  **Since COOP_FEATURES_SPEC G1 (2026-11-03)** the terminal waits for both players, so the scenario writes
  `StoryGatesEnabled=False` into its world's `server.cfg` and still covers one player disabling the gun alone; with
  gates on, `G1-GunAndRocketTogether.ps1` covers it.

**Related:**
- [#2649](https://github.com/SubnauticaNitrox/Nitrox/pull/2649) (precursor proximity triggers react to remote players)
  complements this.
- **#2652 "Wait for all players"** (Tier 1) builds on S3.

---

## S4: Creatures don't die for the other player (#2510, #1701), p/1

**Symptoms:**
- A Reaper or Ghost killed by one player freezes for the other, then swims away alive.
- Things destroyed with a knife or Prawn drill (e.g. mushrooms) disappear only for the player who did it.

**Root cause:** only the player who *simulates* a creature runs its death path; a kill by the other player isn't
replayed. Separately, `LiveMixin` kills of non-creature entities don't send `EntityDestroyed` in most cases.

**Plan: Adopt [#2902](https://github.com/SubnauticaNitrox/Nitrox/pull/2902), then [#2867](https://github.com/SubnauticaNitrox/Nitrox/pull/2867) with a fix.**
- **#2902** (+171/−24):
  - A non-simulating player may run `OnKill`, which broadcasts the death. Receivers replay `OnKill` with packets and
    sounds suppressed.
  - The corpse position is sent in world space, and the death goes to all players, not only those who can see it.
  - Respawners are spawned only by the simulator.
  - No new packets or save changes.
  - Known gaps (from the author): no respawner when nobody holds the creature's lock; heat (cooked) kills.
  - It has no review yet and CI has never run on it.
- **#2867** (+11/−8) sends `EntityDestroyed` whenever `broadcastKillOnDeath || passDamageDataOnDeath`. Unfixed, it
  breaks things two ways:
  - It races #2902 for creatures: `EntityDestroyed` can arrive first and delete the partner's copy, so no corpse and no
    cooked fish.
  - It may fire for the **player's own** LiveMixin and delete the `PlayerEntity` and its inventory on the server.
    *Hypothesis*: vanilla needs `broadcastKillOnDeath` on the player, but this wasn't confirmed in game.
  - **Fix:** in `LiveMixin_Kill_Patch`, return early when the object has a `CreatureDeath` component (creature deaths go
    through #2902) or a `Player` component.
- **Later, not now:** [#2903](https://github.com/SubnauticaNitrox/Nitrox/pull/2903) (damage from both players adds up)
  contains #2902. It is large and unreviewed, and its tests have never run. Skip #2842; it's superseded and conflicts.
  **Taken in [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M5** (2026-11-02, not verified in game), with a fix for
  creature-on-creature bites; this item's scenario now passes the player as the kill's dealer.

**Automated check:**
- L3 scenario `CreatureDeathSyncs`: spawn a peeper/stalker near both players and kill it from the non-simulating
  client. Both should show a corpse, and the server's `query <id>` should show it dead or removed.
- Second case: knife a pickupable mushroom; it should be gone on both.
- **Regression check for the fix:** A dies (`/kill` or damage). `query <playerId>` still returns the player, and B still
  sees A after respawn.

**Acceptance:** during the playthrough, kill a big creature together. It dies for both players.

---

## S5: Base leaks and flooding desync (#2769, #2808)

**Symptoms:**
- After a restart, leaks repaired by one player are still leaking for the other, so both have to weld everything.
- A reconnecting player sees the flood level restart from zero.

**S5a, leaks: Adopt [#2798](https://github.com/SubnauticaNitrox/Nitrox/pull/2798)** (+17/−4, approved twice):
- `BaseLeakManager.EnsureLeak` records the leak id before looking up the cell. Before, a missing cell created a new
  orphan leak entity every tick.
- Repairs always clear their tracking entry.
- No save-format change.

**S5b, flood level: Finish [#2811](https://github.com/SubnauticaNitrox/Nitrox/pull/2811)**. Don't merge it as is:
- The rework the author described on 2026-09-03 was never pushed.
- As pushed, it reads every base's flood grid every frame (`BaseFloodSim.Update`, before the throttle), every client
  sends the full grid every 2 s, "more flooding wins" decides conflicts, and there is no lock or resync guard.
- It adds `BaseFloodMetadata` to base entities, which is a one-way save change.

Implement the described design ourselves (or adopt it if the author pushes it):
- Only the simulating/owning player sends, and only on change, throttled to 2 s, skipping the base's `Sum` check.
- Seed the flood state on rejoin from metadata.
- Put the extractor on `Base`.
- Add a `ProtoInclude`.

**Automated check:**
- L1: a unit test for the server `BaseLeakManager` repair path.
- L3 `BaseLeaksPersist`: damage the base hull, A repairs, restart, B sees no leak.
- L3 `BaseFloodResync`: let the base flood partly, B relogs, B's water level equals A's.

**Status (branch `fix/s1-s5b-cyclops-flood`, 2026-11-02):** S5b built (not #2811's code), tag 93. The S5a and S5b L3 scenarios pass. See the Log.

---

## S6: Player stuck "swimming" inside the Cyclops or precursor bases (#2712, #2306)

**Symptoms** (#2712, verified):
- Sometimes after entering the Cyclops the player keeps swimming and using oxygen, and can drown.
- The same happens inside precursor bases (e.g. past the Lost River waterfall entrance), and after rejoining inside an
  alien base (#2306).
- A server restart clears it, but it comes back at random.

**Vanilla mechanics** (IL):
- Swimming and oxygen loss inside a sub happen only when `Player.currentSub == null`: `IsUnderwater`, the walk/swim
  switch and `CanBreathe` all key off it.
- Hatch entry ends in `SetCurrentSub(sub, false)`. That call **silently does nothing** if the sub changed within the
  last 2 physics ticks (`CanChangeSub()`).
- The sub is cleared by `EnterExitHelper.Exit`, by `ValidateCurrentSub` (every 1 s, if the player is more than 35 m from
  the sub's origin) and by `OnPlayerPositionCheat`.
- Inside precursor bases the state is `precursorOutOfWater`. Only triggers set it, `OnPlayerPositionCheat` clears it,
  `waterPlaneOverride` takes priority, and nothing ever recomputes it.

**Nitrox defects:**
- *Confirmed:* `NitroxPatcher/Patches/Dynamic/Player_SetCurrentSub_Patch.cs` broadcasts the sub change in a **Prefix**,
  before vanilla's `CanChangeSub` check. The server and the partner record "inside" even when the local game rejected
  it, and nothing re-checks, which hides the mismatch.
- *Confirmed:* `NitroxClient/MonoBehaviours/Cyclops/NitroxCyclops.cs` makes the local player a child of the Cyclops
  (vanilla never does), and `CyclopsMotor.cs` turns off player collisions.
  - Precursor and room triggers (`PrecursorDoorMotorModeSetter`, `PrecursorMoonPoolTrigger`, `RoomLinks`,
    `DisableWaterRenderingVolume`, `PlayerSoundTrigger`) search the parent tree around whatever touched them.
  - So while the local player is inside a Cyclops, the hull, docked vehicles or a remote body (which carries a rigidbody
    and a trigger capsule, `RemotePlayer.cs`) can resolve to the *local* player and flip `precursorOutOfWater` /
    `waterPlaneOverride`.
  - Remote bodies can't change `currentSub` itself: base triggers need a `Player` component directly on the collider,
    and remote bodies have none.
- *Confirmed (#2306 / precursor):*
  - `PlayerPositionInitialSyncProcessor` restores the saved `InPrecursor` *before* the world finishes loading, so
    triggers firing during load can overwrite it.
  - `PrecursorTracker` takes its starting value after loading and never sends it, so the server keeps a stale value
    for the next join.
  - `PlayerTeleportedProcessor` calls `OnPlayerPositionCheat`, which forces the flag to false, and never applies the
    destination's value. Warping to a partner inside a precursor base leaves you swimming.

**Root cause:** *hypothesis, ranked.*
1. The local `currentSub` stays or becomes null while the player is physically inside: a rejected hatch entry or a
   later exit, never corrected.
2. Triggers reached through the Cyclops parenting flip the water flags.
3. Precursor-flag restore and teleport ordering.

Needs an instrumented two-player repro (step 3 of the plan helps).

**Plan: Build:**
1. `Player_SetCurrentSub_Patch`: record the old sub in a Prefix (`__state`) and broadcast in a **Postfix**, only if
   `currentSub` actually changed.
2. After `EnterExitHelper.Enter` (Postfix patch): if the target is a Cyclops hatch and `currentSub` isn't that sub, log
   a warning and call `SetCurrentSub(sub, true)`.
3. Log Cyclops exits (`SubRoot_OnPlayerExited_Patch`) at debug level with a stack trace, to catch the real trigger in the
   wild. The `/report` bundle (S0.6) will capture it.
4. In the precursor/room triggers listed above, skip the player branch when the collider belongs to a Cyclops subtree
   and isn't the local player's own collider. Keep the vehicle branch unchanged (Exosuit inside a Cyclops).
5. Precursor flag:
   - Restore `InPrecursor` *after* the world has loaded.
   - Send the current value once when `PrecursorTracker` starts.
   - Add `InPrecursor` to the `PlayerTeleported` packet (server `Models/Player.cs`, `WarpCommand`, `BackCommand`) and
     apply it after `OnPlayerPositionCheat`.
6. Drive-by bug, confirmed: `CyclopsPawn.cs` sets `Handle.layer = 1 << PLAYER_LAYER`, but `PLAYER_LAYER` is already
   shifted, so the pawn ends up on the wrong layer.

**Automated check:**
- L3 `InteriorStateHolds`: A enters and leaves the Cyclops by hatch about 50 times while B is inside, the sub is moving,
  and vehicles dock and undock.
  - A's `currentSub` matches the server's `SubRootId` (`query`).
  - Oxygen never drops inside.
- L3 `PrecursorRejoin`: A relogs inside an alien-base antechamber, and B warps to A inside a precursor base. Both are
  walking, not swimming.

**Risks:** forcing the sub could fire in the middle of a cinematic, so skip it while `cinematicModeActive`.

**Windowless docking (2026-11-02, `fix/s6-docking-suite`):** the wave-1 suite's S6 failure (1 of 5 docks) was a test-rig
difference, not a regression. The Cyclops bay docks only while its door animator is in the state `opened`, and
`PlayerCinematicController.EndCinematicMode` leaves that animator on `CullCompletely`, which freezes it for good in a
windowless game (nothing is ever visible). Fixed by the Debug, batch-mode-only `PlayerCinematicController_EndCinematicMode_Patch`.

---

## S7: Containers overfill, duplicate, or items keep respawning (#2495, #2494, #2047, #2691)

**Symptoms:**
- #2495 (verified): a Water Filtration Machine overflows (4 salt + 4 water instead of 2 + 2), and the overflow comes
  back after looting.
- #2494: storages overfill with message spam, and items sometimes disappear (e.g. big eggs in a Bioreactor).
- #2047 (2023, to verify): a wall locker duplicated food every time it was opened.
- #2691 (verified): resources float inside the base, respawn for one player when they approach, and differ between
  players. They appear to be items removed from the non-host player's inventory, appearing where that player stood.

**#2495, filtration overflow: root cause confirmed.**
- Nitrox has **no code for the filtration machine**, so every client near the base runs it.
- Each time it produces an item (IL), it:
  1. checks for room only in its *own* copy of the container,
  2. calls `Pickupable.Pickup`, so Nitrox's `Pickupable_Pickup_Patch` sends a `PickupItem` "by the local player",
  3. adds the item, which sends `EntityReparented(item, machine)` (`ItemContainers.cs`).
- Other clients apply the add with `UnsafeAdd`, which has **no capacity check** (`EntityReparentedProcessor`,
  `InventoryItemEntitySpawner`, `ItemContainers`).
- Two players therefore get 4 + 4, and the extras are persisted.

**#2494, bioreactor overfill / vanishing: root cause confirmed.**
- Each client's `BaseBioReactor.ProducePower` burns (removes and destroys) items on its own (IL), and Nitrox sends
  nothing.
- So items vanish on one client and come back on reload, while adds from the other client still overfill through
  `UnsafeAdd`.
- The source of the text spam wasn't found.

**#2047, storage duplication: likely stale.**
- The 2023 report is against 1.7.x, and that code path was replaced in `e95a78b2` (1.8.0.0).
- The "storage version" text isn't Nitrox's. It probably comes from vanilla `StorageContainer.CleanUpDuplicatedStorage`
  (*verify*).
- A related live risk remains: `UnsafeAdd` (IL) never removes the item from its previous container. On the receiving
  client, the source container (e.g. the partner's inventory copy) keeps a stale reference.

**#2691, floating resources respawn: server side confirmed.**
- The server's per-cell list of world items is in-memory and rebuilt only at startup (`WorldService`).
- Only `PickupItemPacketProcessor` removes items from it, and only while the item is still recorded as a world item.
- `EntitySpawnedByClientProcessor` (`AddOrUpdate` + `TrackEntityInTheWorld`) and `EntityReparentedProcessor` replace
  or move an item's record **without removing its old cell entry**.
- When a player loads a cell, `CellVisibilityChangedProcessor` re-sends everything on the list and forces it to spawn.
- So a world item that later moves into a container leaves a **ghost entry** in its old cell. That explains every
  symptom:
  - it respawns per player on approach,
  - pickups don't stick,
  - the count grows over a session,
  - a restart clears it.
- *Hypothesis:* the client action that first puts the item into the world where the non-host player stood. A suspect
  is `EntityReparentedProcessor` silently ignoring a move while the item is still spawning.
- #2665 is unrelated: it only touched the prefab cache.

**Plan: Build:**
1. **Ghost cell entries (#2691):**
   - Remove the old cell entry in `EntitySpawnedByClientProcessor`, and in `EntityReparentedProcessor` when an item is
     moved under a parent.
   - Make `PickupItemPacketProcessor` remove the entry by id, whatever the item is currently recorded as.
   - In `WorldEntityManager.GetEntities` (cell list), skip and log entries that no longer match the item's current
     record. This doubles as a diagnostic.
   - Add Nitrox.Test cases for these processors. **This part is pure server logic, so L1 covers it.**
2. **One producer per machine (#2495, #2494):**
   - Only the client holding a simulation lock on the machine or its base produces or burns (pattern:
     `WaterParkCreature_ManagedUpdate_Patch` for water parks).
   - Design how that lock is granted for base modules, including handover when the holder leaves.
   - Suppress `PickupItem` while the machine produces.
   - The bioreactor sends `EntityDestroyed` for each burned item (as `ItemsContainer_DestroyItem_Patch` does for
     crafting).
3. **Remote adds:**
   - Before `UnsafeAdd`, remove the item from its old container (`pickupable.inventoryItem?.container?.RemoveItem(pickupable, true)`).
   - Log a warning when the target container has no room.
4. **#2047:** mark it stale, unless a scenario reproduces it on current master.
5. **Found by L2 (2026-11-02), open:** the step-1 cleanup doesn't survive a restart for items whose record is still a
   `WorldEntity` (moved from the world straight into a container). On load, `WorldService` calls
   `WorldEntityManager.SetWorldEntities` with every non-global-root `WorldEntity`, parented ones included, so the item
   is back in its old cell and re-sent there. Repro: `GhostCellEntryTest.ItemReparentedIntoContainer_IsNotResentAsWorldEntityAfterRestart`
   (`[Ignore]`d until fixed). Items picked up first (`InventoryItemEntity`) aren't affected. Check whether other
   parented world entities (e.g. nested `PrefabPlaceholderEntity`, see Log "Findings (diff)" (2)) get cell entries
   after every restart too.

**Automated check:**
- L1: processor tests for ghost-entry removal (spawn into world → reparent into locker → the cell list no longer
  contains it).
- L3 `FiltrationNoOverflow`: 1–4 filtration machines with both players nearby. At most 2 + 2 each, on both clients, on
  the server, and after relog.
- L3 `BioreactorSync`: both clients add big eggs. Counts never exceed capacity and burned items are gone everywhere.
- L3 `NoFloatingLeftovers`: B moves a full inventory into a locker, and A leaves and returns. Nothing floats, and the
  server log shows no ghost warnings.

**Risks:**
- If the lock holder leaves without handing over the lock, production stops.
- `RemoveItem` on the old container notifies its listeners (planters, trash cans).
- Removing cell entries at the wrong moment could hide real world items.

A deconstructed loose constructable now leaves its cell through the same `TryDestroyEntity` path
([MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M1).

**See also:** [MULTINAUGHTICA_SPEC M8](MULTINAUGHTICA_SPEC.md#m8-crafting-from-base-and-cyclops-lockers-ml) takes locker
items for crafting as `EntityDestroyed`; the partner's container loses them through `Pickupable.OnDestroy` (checked in code).

---

## S8: Battery duplication from empty tools (#2668), p/0

**Symptom:** drop a battery-powered tool whose battery was removed, pick it up again, and it has a new full battery.
It repeats after relog.

**Root cause** (confirmed by upstream dev note + PR): when converting a picked-up tool to an `InventoryItemEntity`
(`NitroxClient` `Items.ConvertToInventoryItemEntity`), a tool with an empty battery slot is still serialized with the
default installed battery.

**Plan: Adopt [#2809](https://github.com/SubnauticaNitrox/Nitrox/pull/2809)** (+134/−13, approved by a maintainer, tested
across players by two people):
- Existing tools report only the battery actually in their slot.
- Dropping a tool records its battery.
- A "pending battery" table covers a battery from another player that is still spawning.

Follow-ups we can do ourselves:
1. Clear the static pending table on disconnect.
2. Trim the very long comments.
3. *Hypothesis to check:* `GetPrefabChildren` may also list the installed battery as a `PrefabChildEntity`, which would
   duplicate the id under the tool after drop/pickup. Inspect with `query <toolId>`.

**Automated check:** L3 `EmptyToolNoDupe`: A crafts a flashlight, removes the battery, drops the tool, B picks it up.
The flashlight has no battery and the battery count is unchanged. Also run `query` on the tool entity.
**Built:** `tools/scenarios/S8-EmptyToolNoDupe.ps1` (spawns the flashlight with `item flashlight` instead of crafting).

---

## S9: Player spawns outside the escape pod after initial sync (#2898)

**Symptom:** on a new world or a player's first join, the player can appear outside the escape pod. The log shows
`Game object required from id …` from `PlayerPositionInitialSyncProcessor`.

**Root cause:** a newly created escape pod isn't registered in `WorldEntityManager`'s cache, so the player's parent
(the pod) can't be resolved during initial sync.

**Plan: Adopt [#2899](https://github.com/SubnauticaNitrox/Nitrox/pull/2899)** (+3/−2, CI green, a draft only because
the description is empty):
- `EscapePodManager` registers new pods with `worldEntityManager.AddOrUpdateGlobalRootEntity`, which includes the old
  registry add.
- It only affects pods created during the current server run.
- It conflicts with #2881 on one constructor line (see S1).

**Automated check:** L3 `FreshWorldSpawnsInPod`: `instantlaunch` a brand-new save with A and B. Both are inside a pod
(`Player.main.currentEscapePod != null`) and there's no `OptionalEmptyException` in either log.

---

## S10: Scanner room isn't shared (#2410, #2046, #2151, #1425), p/1

**Symptoms:**
- Each player's scanner room highlights a different resource.
- Pings remain for outcrops that are already broken, or for resources that aren't there.
- Cameras aren't synced.
- Upgrades disappear on relog (that last one is S2).

**Synced today:** only that the room exists (id, cell) and live upgrade add/remove. There's a warning about it at
`NitroxClient/GameLogic/Bases/BuildingPostSpawner.cs`.

**Not synced** (confirmed):
- The selected `typeToScan` (set by `uGUI_MapRoomScanner.OnStartScan`/`OnCancelScan` → `StartScanning`).
- Cameras and their docked state.
- Camera piloting.
- Removals from `ResourceTracker`, which has no `OnDestroy` (IL). It unregisters only through `OnPickedUp`,
  `OnBreakResource` and similar callbacks, and those never run for remote destroys. The server also sends
  `EntityDestroyed` only to players who can see the cell (`EntityDestroyedPacketProcessor`).

**Plan: Build (minimum viable, in this order):**
1. **Upgrades on load:** S2 step 3. Do it first.
2. **Shared scan target:**
   - New `MapRoomMetadata { NitroxTechType TypeToScan; NitroxId[] DockedCameraIds }` with a new `ProtoInclude` tag.
   - `MapRoomMetadataExtractor : EntityMetadataExtractor<MapRoomFunctionality, MapRoomMetadata>`.
   - A processor that calls `StartScanning(type)` under `PacketSuppressor<EntityMetadataUpdate>`.
   - Postfixes on `uGUI_MapRoomScanner.OnStartScan`/`OnCancelScan` that call `Entities.EntityMetadataChanged`. Hook the
     UI, not `StartScanning`, because `Start` also calls it and that would echo.
   - No server change: the generic `EntityMetadataUpdateProcessor` stores it.
3. **Cameras:** on restore, spawn the docked cameras from metadata (with S2 step 4). `DockCamera`/`UndockCamera`
   postfixes update the metadata. Undocked cameras use the normal pickup flow.
4. **Ghost pings (#2046/#2151):**
   - In the client `EntityDestroyedProcessor`, call `ResourceTracker.Unregister()` on the object. If it isn't loaded,
     remove the id from every bucket in `ResourceTrackerDatabase.resources` and raise `onResourceRemoved`.
   - On the server, broadcast destroys of resource-tracked entities to **all** players, not only those who can see the
     cell.
   - *Hypothesis* for the single-player variant: `ResourceTracker` captures `prefabIdentifier.Id` in `Start` before
     Nitrox assigns its id.
5. **Out of scope:** camera piloting (#1425). `MapRoomCamera` isn't a `Vehicle`, so it would need a simulation lock and
   movement replication.

**Automated check:**
- L3 `MapRoomScanShared`: A selects titanium. B's room scans titanium and lists the same blips, and this holds after a
  rejoin and a restart.
- L3 `MapRoomPingsClear`: B breaks an outcrop that A's scanner shows, and it disappears from A's scanner.

**Acceptance:** during the playthrough, one player sets the scanner and the other uses it to find resources.

---

## S11: Players rejoin at an unrelated position after a restart: no game bug, a test-rig artifact

**Reported by:** the S1 and S7 workers, independently. After restarts in dual-client runs, players rejoined at random
near-surface spots (Alice at (-146, -3, 56) and (40, -4, -48), Bob at (132, -5, -88)).

**Findings** (2026-11-02):
- **The server's position path is correct.** `PlayerMovement` → `Player.Position` → `PersistedPlayerData.SpawnPosition`
  → `InitialPlayerSync.PlayerSpawnData`.
  - L2 `PlayerPositionPersistenceTest`: the last movement survives a save and restart and comes back on rejoin.
  - L3 `S11-QuitKeepsPosition.ps1`: quitting to the main menu doesn't change the stored position or sub. Tested both
    swimming and inside the escape pod. **PASS, 6 checks.**
- **Cause: culture-dependent number formatting in scenario scripts.**
  - On this PC (German culture), PowerShell's `-f` writes -53.74 as `-53,74`.
  - The dev bridge parsed that with `InvariantCulture`'s default styles, which allow thousands separators, so the player
    was teleported to -53 *quadrillion*.
  - The game then put the player at a random safe spot near the surface.
  - Reproduced by sampling the client and server position after such a teleport: the game jumped from
    (-5.4e16, -6.1e16, 378783) to (-51.0, 3.2, 43.8), and the server faithfully stored that.
  - The reported positions match that pattern (near the surface, all different).

**Fix (tooling):**
- The bridge parses numbers with `NumberStyles.Float` (`BridgeCommands.ParseFloat`, `BridgeReflection.ConvertArg`), so
  a comma-formatted number now fails loudly.
- `ScenarioHelpers.ps1` switches scripts to invariant number formatting.
- Earlier scenario results that involved computed teleports (some S2 steps use raw `-f`) may have run at the wrong
  spot. Re-check them in the next suite run.

## S12: A partner offline at cure time stays infected forever

**Cause** (confirmed in game code and an L2 test):
- The game changes infection only through story goals (`game:StoryGoalCustomEventHandler.cs:155-174`):
  - `Infection_Progress1`–`4` raise an existing infection to 0.25 / 0.5 / 0.75 / 1 (`InfectedMixin.IncreaseInfectedAmount`
    only raises a value above 0);
  - `Infection_Progress5`, the cure, removes it.
- Goals run only on the games that are online. A partner who was offline keeps their stale stats, which
  `PlayerInitialSyncProcessor.cs:118` restores on rejoin.
- Late joiners get completed goals without their listeners, so nothing ever cures them. The same gap applies to
  progress steps 1–4 missed while offline.

**Fix:**
- New `Nitrox.Server.Subnautica/Models/GameLogic/InfectionStory.cs` applies the game's own rules to the stored infection,
  based on the world's completed goals.
- `JoiningManager.SendInitialSyncAsync` runs it before building the join packet, and logs when it changes something.

**Verified:**
- L1 `InfectionStoryTest` (6 tests).
- L2 `OfflineInfectionTest`: Bob is infected (1.0) and offline, Alice completes `Infection_Progress5`, restart, Bob
  rejoins with infection 0. **Negative control:** without the `JoiningManager` change, the test fails with 1.0.

**Not verified in game:** the cure cinematic itself. The game-side cure for both players at once is planned in
COOP_FEATURES_SPEC G3 (with the solo lock, the cure won't happen while one player is offline anyway).

## S14: Aggressive creatures ignore players

**Report** (the players, upstream #2781): "AI fish that should be aggressive ignore players."

**Confirmed symptoms** (L3 `S14-CreatureAggro.ps1`, game 83031, Safe Shallows). A→B means Alice's game simulates the
creature and Bob is next to it, Alice 30–50 m away and invisible to creatures. Damage is what the victim's own game
applied.

| Case | Before (coop `f0ddf7bf`) | After |
|---|---|---|
| Stalker A→A (vanilla control) | bitten, 20 | bitten, 20 |
| Stalker A→B, B→A | chases the victim (target = victim, aggression 1), **0 damage**, also when the contact is forced | bitten, 20 |
| Stalker, both players next to it | chases Bob's body, bites **Alice** (2×) who is in the way, Bob 0 | Bob bitten, 20 |
| Biter / Sandshark / Bone shark A→B | targeted, **0 damage** (forced contact too) | bitten, 7 / 30 / 30 |
| Crash fish A→B | static Bob 3 m away **not targeted**; explosion next to him: **0 damage** | targeted, explosion 24–45 |
| Reaper A→B (aggression-synced leviathan) | bitten by his own game (80, and once killed) | unchanged: 80 |
| Bob's game holds the Stalker aggressive too | Bob's own game bites him | his own game doesn't; the simulator's bite arrives once |
| "Far": Alice spawns it next to Bob, leaves 400 m | lock moves to Bob, his game runs the AI, bitten | same |

**Root causes:**
- *Confirmed (IL + game):* only the simulating game runs a creature's AI (`Creature_ChooseBestAction_Patch`, and
  `AggressiveWhenSeeTarget_ScanForAggressionTarget_Patch` scans only with the lock). There, the other player's body is a
  valid target (it has an `EcoTarget` of type `Shark`, the player's own type *[asset, read in game]*) and gets chased,
  but `MeleeAttack.CanDealDamageTo` only bites a player that has a `Player` component, which a body hasn't. A body is
  invincible anyway.
- *Confirmed:* the other game never bites its own player: its copy of the creature has no aggression, because target
  and aggression are synced only for `AI.syncedCreatureWhitelist` (Reaper, Sea dragon, Sea treader, Ghost). For those,
  the bitten player's own game bites (this is why leviathans did hurt the partner).
- *Confirmed:* a crash fish explodes only in its simulator's game; `DamageSystem.RadiusDamage` passes no dealer and can't
  hurt a body. Its 4 m `AggressiveWhenSeePlayer` scan only looks at `Player.main`, and its long-range scan needs a
  target moving faster than 0.2 m/s *[asset]*, so a partner floating still next to it was never targeted.
- *Not a cause:* simulation following cells. When the simulator leaves, the lock moves to the player who still sees the
  cell and that game attacks normally.
- *Hypothesis for "passive on both sides":* with two players together, each creature is simulated by whoever loaded its
  cell first, so each player is safe from roughly half the creatures around them, and a creature chasing the partner's
  body often ends up idle.

**Fix** (branch `fix/s14-creature-aggro`), for creatures outside `syncedCreatureWhitelist` (`AI.AttacksPlayersFromSimulator`):
- `MeleeAttack_CanDealDamageTo_Patch` (new Prefix): the simulating game bites other players' bodies under the same
  rules as its own player (`canBitePlayer`, `RemotePlayer.CanBeAttacked`, vanilla's line-of-sight raycast). Games that
  don't simulate the creature don't bite their own player with it.
- `LiveMixin_TakeDamage_Patch`: damage that a simulated creature deals to a body is sent as the new
  `CreatureAttackedPlayer` (creature id, target session, raw damage, damage type). The hurt player's game applies it to
  the real player (`CreatureAttackedPlayerProcessor`), so its own reductions apply, and skips it inside a base or sub,
  or if it already saw the creature die.
- Server `CreatureAttackedPlayerProcessor`: relays it only to the target, and only from the creature's lock holder.
- `Crash_Detonate_Patch`: the exploding crash fish sends the same falloff damage to players in its radius.
- `AggressiveWhenSeePlayer_GetAggressionTarget_Patch` / `_OnMeleeAttack_Patch`: the nearest valid player, local or
  remote, is preferred, and biting a body starts the same "leave players alone" interval.
- Guards against new exposure:
  - No bite on a body that sits in a vehicle or the Cyclops chair, and the hurt player's game skips a bite while it is
    in a vehicle (the creature bites the vehicle; reasoning, not tested in game).
  - `Creature_IsFriendlyTo_Patch`: a creature friendly to the player (born in an alien containment) spares other
    players' bodies too. Vanilla only spares `Player.main` and vehicles, which before S14 meant a harmless chase.
- Leviathans keep their path. No save change. The protocol gains one packet, so all three must run the same build (as
  always).

**Verification:**
- L2 `CreatureAttackRoutingTest` (2 tests): the bite reaches only the bitten player, a non-simulator's bite and a bite
  on oneself are dropped, and a bite sent after the lock moved is dropped. Both fail with the lock check removed. The
  first test assumes the server handles one sender's packets in order: if it ever flakes, check that assumption first.
- L3 `S14-CreatureAggro.ps1`: **PASS, 65 checks** (one run, fixed build). Each case first waits up to 30 s for a natural
  bite. Wild AI is fickle (small fish, shinies, a teleported player getting no new trigger contact), so if none comes,
  the simulating game moves its creature next to the victim and runs the creature's own `MeleeAttack.OnTouch`
  (`Crash.Detonate`), as the mouth trigger would. Damage from anything but the case's creature (starvation, wild fauna)
  isn't counted. In the passing run, 9 of 11 hits were natural.
- The "Before" column comes from three pre-fix runs: two earlier, natural-only versions of the scenario (40 s windows)
  and the negative control below. A Reaper probe showed Bob's own game biting him.
- **Negative control** (client patches reverted, 6 cases): the vanilla control passes; A→B, B→A, Biter and Crash fish
  get no damage even with the forced contact; and Bob's own game bites him in the double-bite case. 7 checks fail.

**Not verified:** network latency; a player dying from a relayed bite. The creatures S14 didn't run and bites on
vehicles were covered later by COOP_FEATURES_SPEC D4 (vehicle bites fixed there; the gaps it found are S15).
Bites on *creatures* another player simulates: [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M5 (2026-11-02).

**Risks (fear factor and balance):**
- The partner is now exactly as exposed as the simulating player, which is vanilla danger for both players, not double.
  - Each creature still has one AI, bites once per contact, and keeps its bite interval and its pause after an attack
    (`AttackLastTarget.pauseInterval`).
  - It picks the nearest target, as in single player.
  - Damage numbers are solo numbers (Stalker 20, Biter 7, Sandshark and Bone shark 30, Reaper 80), reduced by the
    victim's own suit and difficulty.
- The bite is decided where the creature is simulated, using the victim's body position there (a few hundred ms old).
  A partner may be bitten while their view shows the creature about a metre away, or be hit by a bite they outran on
  their screen.
- Lost for the partner: feeding a held fish to an attacking Stalker (they get bitten instead), and the Crabsnake's
  grab cinematic and its extra cinematic damage (they get the plain bite).
- A creature befriended by one player (`CreatureFriend`, e.g. a fed Stalker) still treats the other player as prey,
  now with bites, as it would treat a stranger in the game.
- The Ampeel's electric touch already hurt the partner in their own game (it ignores aggression); now its bite does
  too. That is parity with the game, not double damage, but it's reasoning only.
- A creature that nobody simulates (e.g. the Bleeder, missing from `SimulationWhitelist.MovementWhitelist`, so it has
  no AI at all) can no longer bite a player whose own game made it aggressive by hurting it.

**Follow-ups (not done):**
- Bleeder: added to `MovementWhitelist` (COOP_FEATURES_SPEC B1, 2026-11-03); attaching to the partner is S15d (done 2026-11-03).
- `SeaDragonAttackTargetProcessor` sets `timeLastBite = Time.time` right before replaying `OnTouch`, so `CanBite`
  rejects the replayed non-lethal bite. *Hypothesis*, not tested.

## S15: Creature attacks other than a bite reach only the simulating player

**Found by** COOP_FEATURES_SPEC D4 (L3 `D4-ThreatParity.ps1`, game 83031, windowless). Since S14 every creature's
*bite* reaches the player whose game doesn't simulate it, and since D4 its bite on a vehicle does too. What's left are
the parts of an attack that act on `Player.main` only, or that create an object only in the simulating game. A→B means
Alice's game simulates the creature and Bob is the target.

| Part | Seen in game (A→B) | Cause (*confirmed* in decompiled 83031 + Nitrox code) | Fix idea | Size | Bites in |
|---|---|---|---|---|---|
| **a. Crabsquid EMP** on vehicles and held tools | Blast next to Bob's Seamoth: electronics disabled in Alice's game only; Bob's game: never. Control B→B: disabled in Bob's game | `EMPAttack` runs only in the simulating game and spawns `EMPBlast` there; `EMPBlast.OnTouch` calls `DisableElectronicsForTime` on that game's copy of the vehicle (not synced), and for a player it reads `Inventory.main` (the local one) | Simulating game: for a vehicle locked by another player, or a remote body, send `CreatureEmpHit(creatureId, targetId)`; the target's game calls `DisableElectronicsForTime` (vehicle) or on its held tool. Same routing as `CreatureAttackedVehicle` | S | Lost River, Lava zone |
| **b. Mesmer hypnosis** | Control A→A: pulled, `mesmerizedSpeedMultiplier` 0.78. A→B: no pull or hypnosis observed on Bob (the body's facing wasn't checked; the cause below stands on the code). The bite does reach Bob (30) | `PullCreatures` runs in the simulating game; `StartPerform` starts the screen effect only for a target tagged `Player`, and `Update` pulls the camera and slows only `Player.main`; on a body it moves the body's transform, which the next movement packet overwrites | Sync the action for the Mesmer (start/stop with target id, like `CreatureActionChanged` for the whitelisted creatures); the target's game runs `PullCreatures.Update`'s player part (speed multiplier, camera, pull) and the screen effect | M | Lost River, Mushroom forest |
| **c. Ranged attacks of non-leviathans**: Lava lizard's `LavaRock`, Warper's warp ball | Not provoked in game (time box: the lava lizard closed in and bit instead, 30). From code only | `RangedAttackLastTarget` casts only in the simulating game; Nitrox replays casts only for `AI.syncedCreatureWhitelist` creatures (`RangedAttackLastTarget_StartCasting_Patch`). The projectile exists in one game; `WarpBall.GetGameObjectToWarp` warps only `Player.main` (a body's rigidbody is kinematic and skipped), its damage passes no dealer | Lava rock: relay its hit on a body as `CreatureAttackedPlayer` (needs the rock's caster: `OnProjectileCasted`). Warp ball: send the warp (target position + 10 damage) to the warped player's game. Both need the projectile's hit hook, so read the `LavaRock` prefab's components first. Also: the creature a warp ball warps in (`WarpBall` instantiates it, `WarpedInCreature` removes it later) exists only in the simulating game and is never registered (code read during B1) | M | Lava zones; Lost River (the warpers themselves are shared since B1, 2026-11-03; the warp ball is still open) |
| **d. Bleeder** attaching — **done 2026-11-03** (branch `feat/4-s15d-bleeder-attach`) | Before: spawned bleeder, control A→A: attached, 5 per suck. A→B: never attached, 0 damage | The body *does* carry a `BleederAttachTarget` (it's a copy of the local player's body; D4 listed only the root's components), but its `player` still pointed at the local player, and `AttachAndSuck.OnCollisionEnter` is a collision callback while the body's collider is a trigger (`RemotePlayer.cs`, `isTrigger = true`), so no bleeder ever touched it. `SuckBlood` passes no dealer, so S14's relay would drop its damage. **(H) confirmed in game:** a copy the partner touched in their own game marked the partner's own target occupied for good (negative control: still occupied cases later) | **Built:** `BodyBleederTarget` on the body (one line in `RemotePlayer.SetupBody`) clears the target's `player` and takes the bleeder's touch on the trigger; `Bleeders.TryAttachToBody` sets the target as `OnCollisionEnter` does, with its checks on the body (not in a base, pod or Cyclops, not in a vehicle or at the helm, not downed). `AttachAndSuck_SuckBlood_Patch`: on a body the suck names the bleeder as dealer, so S14's `CreatureAttackedPlayer` carries it (T1's down rules apply in the victim's game). `AttachAndSuck_Update_Patch`: lets go when the body can't hold it (leash position, as the game does) or the local player is downed, and keeps a bleeder on a body on the Default layer (the game draws its own player's on Viewmodel). New packet `BleederAttachChanged` (bleeder, player, attached; no server processor, every other game needs it): the simulating game sends it at `StartPerform` and `SetDetached`; the other games mirror the attach on their copy (target fields, kinematic, collider off, `active`, `RemotelyControlled` paused), so vanilla `Update` puts it on that player and, on the local player, marks the game's own target: the arms fight it and `OnToolBleederHitAnim` → `Bleeder.OnHit` hurts the copy; its death goes out as any non-simulator kill. Any other detach of a copy on the local player (cannon, base, vehicle, downed, inside) is sent back and the simulating game lets go. `AttachAndSuck_OnCollisionEnter_Patch`: only the simulating game picks a target (fixes the (H)). **Verified:** L3 windowless `S15d-BleederOnPartner.ps1` **PASS (52 checks)**: the body's target exists and doesn't point at the local player; A→A mirrored on Alice's body in Bob's game (0.57 m); A→B latched (naturally, within 8 s at 1.5 m), Bob's game shows it on him (0.6 m) and his own target attached, 5 per suck with the bleeder as dealer, it follows him when he moves, 4 hits kill it in both games, nothing more; let go when Bob pilots a Seamoth and when he goes down; Bob touching a free copy leaves his target free. Negative control (fix reverted): 21 of 52 FAIL (no attach on Bob, 0 sucks, his own target stuck occupied from an earlier copy). No L2: the server only relays the new packet (default processor). **Not verified:** windowed look (the fight animation, the Default layer on the body, flicker of the mirrored copy); the hand-over when the lock moves while attached (vanilla `Evaluate` should pick it up, from code); cannons; a base entry (only the vehicle and downed rules ran; a base uses the same check); 3+ players; latency | M | Mushroom forest caves, Sparse Reef, Lost River (bleeder biomes in the game's loot distribution) |
| **e. Crabsnake grab** — **done 2026-12-11** (S23) | Before: A→B and B→A: plain bite, 20. The simulating player gets the grab cinematic and 20 + 15 *[asset]* | `CrabsnakeMeleeAttack.OnTouch` adds `cinematicAttackAdditionalDamage` and the cinematic only for a `Player` component | Optional: add the 15 to the relayed bite (no cinematic for the partner); a remote grab cinematic is R2/T1 territory | XS | Jellyshroom caves |

Not a gap (checked in game): Ampeel shock (it hurts whoever touches the eel in their own game, 15 Electrical, both
directions; its bite 30 is relayed), River prowler, Crabsquid and Lava lizard bites, Warper bite on an infected
player (23.5 at infection 0.5), and a Stalker born in a containment spares the partner even when touched.

**Priority:** a and d before the Lost River, b and c before the lava zones. None loses progress; each is a creature
that is safe for one of the two players, which is what D4 is about.

**a and d: implemented in [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M4** (2026-11-02, not verified in game): the
EMP blast is replayed at each game's copy of the Crabsquid; the victim's game takes the Bleeder's exclusive lock, and
world bleeders are simulated.

## S13: Cyclops movement and sync glitches

**Report** (players, unconfirmed): "Cyclops movement / syncing is strange and can cause glitches."

**How it was measured** (2026-11-02, branch `fix/s13-cyclops-movement`):
- Two new Debug-only bridge commands:
  - `record start|stop` samples an object every frame in `LateUpdate`: wall clock, pose, pose relative to the sub,
    rigidbody velocity, the replicator's `MaxAllowedLatency` and buffer, the pawn handle, and state changes (lock,
    replicator, kinematic, player mode, cinematic).
  - `input move x y z` holds the game's movement input, so a pilot drives through `SubControl.Update` (power, RPM,
    driven-vehicle packets) and a passenger walks through the Cyclops motor.
- Both games run on one PC, so their tracks share a clock. `tools/scenarios/S13Helpers.ps1` (C# via `Add-Type`) compares
  them:
  - **lag**: the time shift that best aligns the partner's track with the simulating game's;
  - **residual**: what's left after that shift;
  - stalled, jumping and backward frames.
- Setup: Bob spawns the Cyclops (he simulates it), and Alice pilots it. This is the case S6 never ran.
- Baseline: `coop` + tooling (runs 1 and 2, two probes). After the fixes: runs 4 and 5. Both games ran at 120 fps.

**Confirmed and fixed:**

| Glitch | Before | After | Root cause (confirmed) |
|---|---|---|---|
| **#2379:** the pilot leaves the helm with a key held. The partner sees her walk off, then snap back | Pawn walked 2.76 m on Bob's screen while Alice moved 0.5 m. Snap back 2.6 m, view error max 2.66 m | View error max 0.17 m | `Player.ExitPilotingMode` starts the release cinematic, which disables the controller. The Nitrox postfix then ran `ToggleCyclopsMotor`, which always re-enabled it. So the pawn walked during the animation, and `PlayerMovementBroadcaster` sends the pawn. The same applied to hatch and docking cinematics |
| A single long frame on the watching game (cells loading) keeps the partner's view of the sub further behind for 10+ s, then the sub skips forward | Forced 300 ms frame: `MaxAllowedLatency` 0.077 → 0.309 s, still there 15 s later. Natural 100–260 ms frames while driving: 0.346 s → lag 498 ms, 3.6–4.2 m behind at 7.2 m/s. 20 slow-motion frames after the bump. Lowering it later skipped the sub 0.98 m in 3 frames | 309 ms frame: 0.073 s stays, lag 210 ms, no stalls, residual 8–10 mm | `MovementReplicator.AddSnapshot` counted the time a packet waited for the next frame as network latency |
| **Helm hand-over while moving:** the sub stops dead for the new pilot and snaps back for the old one | At 5.4 m/s: new owner 5.38 → 0.05 m/s. Old owner coasted on stale physics for 0.5 s, then a 1.9 m backward snap, then 0.1–0.3 m per-frame jitter for about 1 s (leftover velocity against the replicator) | At 7.0 m/s: new owner 7.03 → 6.33 m/s. Largest backward step for the old owner 0.044 m | The replicated body is moved by its transform, so it has no velocity, and it lags by the replication delay. The new owner continued from that pose at rest |
| **A passenger who leaves the game inside a Cyclops that the partner then drives on** comes back in the water where the sub was | L2: z 68 instead of 268 (sub moved 200 m) | L2 passes, also after a restart. In game: Bob quit, Alice drove the sub 92 m on, restart: Bob is back inside, at the spot where he quit (23.6 m from the origin, at the helm), currentSub = the Cyclops, not underwater | The join payload used `Player.Position`, which only the player's own packets update. Inside a sub, the player entity is a child of the sub entity and follows it |

**Measured and fine (no change):**
- **Replication itself is smooth.** At 3–7 m/s, straight and turning, the partner's track matches the pilot's with
  5–22 mm RMS residual, 0 backward frames and 0–1 stalled frames per 600–1000 frames. The large steps all lined up with
  the watching game's own long frames.
- **The replicated sub's rigidbody** picks up at most 0.09 m/s during replication, so physics barely fights the
  replicator, except right after a hand-over (fixed above).
- **Passengers standing in a moving, turning sub:** 0.000 m drift in their own game. The partner sees them at the
  same spot.
- **A passenger walking** (4 directions, 12–15 s) doesn't fall through the floor (lowest local y −4.71 against −4.43 at
  the start). The partner sees them within 0.09–0.13 m, about 20 ms late.
- **Docked Seamoth** (Alice's, in the sub Bob simulates): 0 m drift in the bay in both games, at rest and while
  driving. The simulating game's sub doesn't move at rest (0.007–0.06 m in 10 s). The non-kinematic remote docked
  vehicle (`VehicleDockingProcessor`) pushes nothing.
- **Coasting with nobody at the helm**, simulated by the player who left it: both games agree where it comes to rest
  (0.01–0.12 m).
- **Terrain:** the sub hit rising ground about 100 m west of the spawn point in runs 2 and 3. The replicated residual
  stayed ≤ 5 cm.
- **#2832 (low FPS inside the Cyclops):** not reproduced on this PC, where both games stayed at their 120 fps cap inside the
  moving sub. A slower PC may still show it.
- **#2372 (NRE in `CyclopsPawn.MaintainPosition`):** not reproduced in any run or earlier log. `MaintainPawns` now skips
  pawns whose objects are gone (defensive).
- **Pilot after leaving the helm:** can walk (probe); the scenario's "no movement" was the console in front of the
  chair.

**Fix:**
- `CyclopsMotor.ToggleCyclopsMotor` leaves the player controller as it found it. Cinematics, locked mode and initial
  sync re-enable it when they end; all paths that disable it re-enable it (read in 83031). While the local player
  isn't in control, the local pawn follows the player (`CyclopsPawn.FollowRealObject`) instead of pinning them, so the
  broadcast position is where the player is.
- `MovementReplicator.AddSnapshot` subtracts `Multiplayer.PacketWaitBound` from the latency sample. That's the real
  time since the previous packet processing, which a packet waited at most in this game. The previous frame's
  `deltaTime` wasn't enough: the long frame can come before `Multiplayer.Update` in the same frame (run 3).
- `MovementReplicator.HandOverMotion`, called by `SimulationOwnership.TreatVehicleEntity` when this game takes over:
  it puts the body at the latest snapshot (carried forward by its age) with the snapshots' velocity and angular
  velocity. It skips disabled replicators (docked vehicles) and snapshots older than 0.67 s.
- `NitroxCyclops.SetReceiving` zeroes the sub's leftover velocity.
- `JoiningManager`: a returning player whose sub is a vehicle gets the position of their player entity (child of the
  sub's entity). Only vehicles: see the finding below.

**Verification:**
- L2 `CyclopsMovementTest` (3):
  - the lock follows the helm: Bob spawns, Alice pilots, Bob is denied, Alice downgrades, Bob takes over, Alice gets it
    back when Bob leaves;
  - pilot and passenger positions follow the sub;
  - passenger rejoin after the partner drove on, also after a restart. **Fails without the `JoiningManager` change**
    (z 68 instead of 268).
- `dotnet test`: 315 pass, 13 skipped.
- **L3 `tools/scenarios/S13-CyclopsMovement.ps1`: PASS, run 5, 63 checks** (fresh world, all fixes, `eb0a7033` + the
  rejoin-drive tweak):
  - lag 204–216 ms, residual 7–8 mm RMS, 0 stalled and 0 backward frames, while the sub drives at 4.4–7.3 m/s;
  - after a 313 ms frame, `MaxAllowedLatency` stays at 0.080 s;
  - #2379: view error max 0.14 m;
  - hand-over at 6.95 m/s: 5.97 m/s after, largest backward step 0.003 m;
  - passengers 0 m drift, walking error ≤ 0.12 m;
  - docked Seamoth 0 m in both games;
  - the rejoin after 92 m.
  
  Run 4 had the same results except the rejoin, where the sub hit the rising ground. Run 3 was with the first latency
  attempt (previous frame's `deltaTime`), which didn't work: `MaxAllowedLatency` still 0.36 s. The before numbers
  come from the same measurements on the baseline build (runs 1–2 and the two probes).
- **Negative controls:** the L2 rejoin test fails without the fix. In game, the baseline runs and probes are the
  before measurements for #2379, the latency and the hand-over (same scenario steps, same thresholds' quantities). No
  separate negative-control run: all three causes are confirmed in code and in the recorded tracks.

**Finding, not fixed:** a new player's `PlayerEntity` gets the escape pod as parent id but an unparented transform
(local = world). After a restart it's linked under the pod, so its derived position is wrong.
`PlayerPositionPersistenceTest` caught that when the rejoin fix wasn't limited to vehicles. Nothing reads it today.
**Fixed in [MULTINAUGHTICA_SPEC M2](MULTINAUGHTICA_SPEC.md#m2-story-and-progress-m)** (2026-11-02, L2
`NewPlayerEntity_KeepsItsWorldPositionAcrossRestart`).

**Not verified:**
- Two defensive lines added to `HandOverMotion` after run 5, not run in game:
  - the snapshot age is clamped at 0, because on two PCs the clocks can differ by more than the latency, and a
    negative age would have skipped the hand-over;
  - the replicator disables itself so its own `Update` can't put the delayed pose back before `Destroy` runs.
- Two-PC clock skew in general (the rig is one PC).
- A long frame on the *pilot's* game. It delays the watcher's view by design, and wasn't measured.
- The hull pushing a swimming player outside the sub (collisions with the local player).
- Entering or leaving through a hatch at speed (S6 ran 50 hatch cycles on a slowly moving sub).
- The partner's game crashing while inside: Debug builds use a 5-minute network timeout, so it wasn't run. A clean quit
  is covered by the rejoin step.
- Latency or packet loss (localhost only).
- Hand-overs of Seamoth or Prawn: `HandOverMotion` is in the shared `MovementReplicator`.

**Risks:**
- At a hand-over, the new pilot's view jumps forward by the replication delay × speed (about 1.4 m at 7 m/s) during
  their sit-down cinematic. Before, the old pilot saw a bigger jump backwards.
- The latency sample is now a lower bound. On a client below about 15 fps, the interpolation delay (133 ms) plus the
  50 ms margin may not cover the wait (estimated, not measured).
- `ToggleCyclopsMotor` no longer forces the controller on. A path that enters or leaves a Cyclops with the controller
  off and never turns it back on would leave the player frozen. None was found in the IL, and the rejoin and docking
  steps passed. Rerun S6 `InteriorStateHolds` at the next `coop` integration.

These runs used a world a few hundred seconds old. Snapshot times were floats of the world's active play time, which
step by 15.6 ms after 36 h of play: [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) M6 (doubles, and this scenario
in a world aged 40 h: `M6-AgedWorldMovement.ps1`, `S13-CyclopsMovement.ps1 -AgeWorldSeconds`).

## S13b: Walking in the Cyclops looks like a lower frame rate

**Report** (the two players, Cyclops era, 2026-12-06): "moving around in the Cyclops feels very odd / laggy, as if
we moved with a lower refresh rate and were glued to the surface". Asked to narrow it down, they picked: the view
steps while walking (turning stays smooth), and walking feels sticky. Driving and watching the partner weren't picked.

**Root cause (code, then measured):**
- `CyclopsMotor.Setup` made the player's rigidbody non-kinematic. `PlayerController` runs the active motor in
  `FixedUpdate` when the body isn't kinematic and in `Update` when it is (game:PlayerController.cs, `FixedUpdate` /
  `Update`). So the Cyclops motor moved the pawn on the physics tick only, 50 Hz while aboard
  (`Player_RequiresHighPrecisionPhysics_Patch` keeps the fixed step at 0.02 s, game:MainGameController.cs
  `UpdateFixedTimestep`), and `NitroxCyclops.Update` copied that to the player every frame. At 115–120 fps the view stood
  still on more than half the frames and jumped on the rest. The game's own walking (`GroundMotor`) is kinematic and runs
  every frame.
- "Sticky" has no separate cause in the numbers: speed, time to speed and stop distance were already identical to
  walking in a base. The stepping itself reads as heavy and laggy.
- `Player.wantInterpolate` was switched off aboard, presumably so the non-kinematic body didn't get interpolated
  (`Player.FixedUpdate`). That flag also decides a vehicle's interpolation when piloting starts
  (game:Vehicle.cs `OnPilotModeBegin`), so a Seamoth entered from the Cyclops' bay had none (code read, not measured).

**Fix:** `CyclopsMotor` keeps the body kinematic, as the game's walking does, so `PlayerController.Update` runs it
every frame with `Time.deltaTime`, and it copies the pawn to the player right after the move
(`CyclopsPawn.MaintainPosition`) instead of waiting for `NitroxCyclops.Update`. `Player.wantInterpolate` is no longer
touched. The pawn, the virtual Cyclops and the collisions are unchanged.

**Verification:** windowed `tools/scenarios/S13b-CyclopsWalkSmooth.ps1` (new; frame timing needs windowed games, AGENTS
§4). Per walk it records the player's local track every frame and compares the Cyclops with a base room (the game's
`GroundMotor`): top speed, time to 90 % of it, stop distance, jump height, and the share of frames in which the view
didn't move while walking at speed. Then it records the view standing and walking while the partner drives, while
piloting, and as a passenger while the other pilots (each checked to have moved at least 2 m).

| Case (both games at 112–120 fps) | Stalled frames, `coop` | After |
|---|---|---|
| Walking in a base room (reference) | 0 % | 0 % |
| Walking in the parked Cyclops | **57 %** | 0 % |
| Walking while the partner drives | **39–56 %** (two runs) | 0 % |
| Standing while the partner drives | 0 % | 0 % |
| Piloting; passenger while the other pilots | 7 % (run 1; run 2's sub didn't move) | 0 % |

Base vs Cyclops after the fix: speed 3.50 vs 3.50 m/s, time to 90 % speed 110 vs 110 ms, stop 0.135 vs 0.144 m, jump
0.94 vs 1.02 m (before: the same speed, time and stop; jump 1.05 m). `dotnet test`: 788 pass, 13 skipped.

Regressions on the fix: windowless S6 `InteriorStateHolds` PASS (14 checks, hatch cycles) and T4 `CyclopsCrew` PASS
(56); windowed S13 `CyclopsMovement` 59 of 60: every path, stall, hand-over, docked-Seamoth and passenger check passed
(a passenger walked 10.6 m in the moving sub without falling through, the partner saw him within 0.09 m). The 60th, the
rejoin after a restart, didn't run: Bob's game crashed in the NVIDIA driver while loading (`nvwgf2umx`, before
joining), as one baseline launch did.

On the merged `coop` (with T3 worn gear, T6, S18, S19), 2026-12-06: windowless `run-suite` S13 PASS (63 checks, the
rejoin inside the sub included), S6 PASS (14), T4 PASS (56); windowed S13b PASS (23; 0 % stalled frames in every case,
both games at 118–119 fps).

Merged `coop` on a copy of the players' save (rig 1, windowless, their two players): both boarded their own Cyclops,
walked (4.3 m), gave an item inside it, saved, restarted and came back inside, the item with the receiver, walking
again. PASS, 13 checks.

**Not verified:**
- "Sticky" was measured on a flat straight walk and a jump only: stairs and turning while walking weren't. A candidate
  for stairs, from code only: `CyclopsMotor.UpdateMove` takes `Position` before `Move()`, so `CheckGrounded` probes from
  where the pawn stood before this frame's move.
- The jump is about 8 % higher in the Cyclops than in a base, before and after; not investigated.
- S13's #2379 view error (the partner's view of a player leaving the helm with a key held) is 0.34–0.36 m with the fix
  (windowed and windowless) against 0.14–0.17 m in S13's runs; the threshold is 1.0 m. Plausibly the player now walks
  off at full speed every frame while the partner sees them a replication delay later; not investigated.
- Footstep sounds and the head bob, which read the motor's velocity, were not checked by ear or eye. Below 50 fps the
  motor now steps with the frame like the game's own walking (not measured).

## S16: Leviathans: the partner sees one elsewhere, or not at all

**Report** (a player on r/SubnauticaNitrox, upstream Nitrox): "Leviathans aren't synced, so when I see one my friend
doesn't, or sees it in a different place." S14 and COOP_FEATURES_SPEC D4 only tested bites with both players next to the
creature. The suggested workaround, server option `CreateFullEntityCache`, can't help (see the verdict below).

**How it was measured** (2026-11-02, branch `fix/s16-leviathan-sync`, game 83031, windowless): L3
`tools/scenarios/S16-LeviathanSync.ps1` finds a natural leviathan, makes both players invisible to creatures
(`NoAggression`, so it patrols), keeps both cameras on it (`hold <id> <s> None`) and records it in both games every frame
(`record`, now also tracking `active`, `remote` = moved by packets, and `lod`). `S13Analysis.Compare` gives the lag and the
error of the watching game's copy against the simulating game's: *mean/max error* is without a time shift, i.e. what a
player sees. A *snap* is a one-frame step over 1 m (a Reaper moves 0.2 m per frame at 25 m/s and 120 fps). Runs 1–3 on
`coop` (baseline), 4–7 with the fix below; replication itself is the same code in all of them.

Facts read in game (asset values): Reaper, Ghost (Lost River juvenile, same `GhostLeviathan` class) and Reefback have
`LargeWorldEntity.CellLevel` VeryFar, VeryFar and Far. VeryFar entities load in a box of about ±512 m per axis around a
player (clipmap level 3: 8 cells of 128 m), so a game keeps a Reaper loaded much further away than it renders it.
Reaper: `SwimRandom` every 2 s at 15 m/s, `StayAtLeashPosition` every 1 s at 25 m/s, leash 60 m. Ghost: every 4 s at 10
m/s, leash 55 m. Reefback: every 5 s at 1 m/s, leash 100 m.

| Case | Reaper (Crash Zone) | Ghost juvenile (Lost River) | Reefback (control) |
|---|---|---|---|
| **1. Both near, A simulates** (60 s; ghost/reefback 40 s) | Agrees within 2.6–3.1 m on average, at most 7.3–17.8 m; lag 114–206 ms; about 6 snaps a minute, the largest 6.7–16.6 m (runs 1–4) | 2.0 m mean, 5.6 m max, lag 212 ms, 2 snaps (5.2 m) | 0.8 m mean, 5.8 m max, 1 snap (5.7 m) |
| **2. B simulates, A watches** | 2.7–4.3 m mean, 8.3–26.7 m max, 5–16 snaps a minute up to 10.7 m | 1.3 m mean, 8.4 m max | — |
| **3. Hand-over** (the simulator leaves 1 km) | The lock moves to the one who stays within 0.5 s (the poll interval); largest step there 0.12–0.16 m; it keeps swimming (10–14 m/s). Run 1's 9.8 m "jump" was a snap 0.6 s *before* the hand-over | within 0.5 s, 0.09 m, keeps swimming | within 0.5 s, 0.12 m |
| **4. Late arrival** (A near for 30 s, B arrives from 1 km) | B's game spawns it 0.5–1.6 s after arriving, **1.7, 18.4, 34.2 and 23.2 m** from where A sees it, then snaps to A's path at the next packet (up to 36 m max error in the first 20 s). A coming back to B: 7.8–7.9 m | 8.2 m; 6.2 m the other way; up to 21 m in the first 20 s | 1.3 m |
| **5. Roaming** (its leash moved 600 m along x in the simulator's game; the simulator 150 m behind the start, the partner at the goal) | **Before:** the lock stayed with the simulator the whole time. Its game kept running the Reaper 750–780 m away (outside its loaded area) as an `OutOfCellEntity`, at level of detail Minimal and without terrain colliders there, while the partner next to it only watched. **After:** the lock moves to the partner when it is 556–579 m (per axis) from the simulator, and back when it swims home to its real leash | not run (cave) | not run |
| **6. Void ghosts** (Crater Edge, both players together at x 1900, y −300) | — | Each game spawns its **own** `GhostLeviathanVoid` (no NitroxId; 2 per game after about 50 s, at different places), each hunts only its own `Player.main`. The partner never sees the ghosts that hunt the other player. Only 2 "Couldn't find an id" warnings in a run, no log spam | — |
| **7. Rejoin** of the watching player | **Not run:** an instant-launched game can't rejoin without restarting everything (S7). From code it is case 4: the rejoining game spawns it at the server's record | | |

The watching game never lost a leviathan (no `active = False`, no destroy, no vanishing) in any of these cases.

**Root causes:**
- *Fixed (confirmed: L2 + in game, case 5):* **the lock stays with a player who no longer has the creature's cell
  loaded.** It moved only when that player's *own* cells unloaded (`EntitySimulation.FillWithRemovedCells`), which misses a
  creature that swims out of them first (`WorldEntityManager.EntitySwitchedCells` re-registers it and spawns it for
  players who gain it, but never touches the lock). Then either:
  - its batch isn't loaded in the simulating game: `LargeWorldEntity_UpdateCell_Patch` keeps it as an `OutOfCellEntity`
    (`PlayerSeeOutOfCellEntity`), so the server counts it as seen and that game runs it from far away (seen in case 5); or
  - its batch is loaded but the cell is asleep: the game deactivates it (`EntityCell.AddEntity` → waiter queue, read in
    83031), sends no packet, and the partner's copy stops where the last packet sent it. *From code, not provoked in game*;
    a stalker chasing the partner out of a level 0 cell (±56 m) is the likely place to see it.
  Not leviathan-specific: every simulated creature (and thrown item) leaves its simulator this way. **Gap left by the
  fix:** the server only learns of the crossing from a position packet, i.e. the next `GoTo` (1–5 s). In the asleep-cell
  branch the game deactivates the creature at its next `UpdateCell` (each entity about every 100 frames), which can come
  first; then the server keeps the old cell and owner, and the partner gets no spawn (S16f).
- *Confirmed (code + measurements), fixed in S16b below:* **the watching game runs its own copy and is only corrected when it is
  more than 5 m off.** `EntityPositionBroadcaster` sends a creature's pose only when its AI calls `SplineFollowing.GoTo`
  (Reaper every 1–2 s, Ghost 4 s, Reefback 5 s), never on a timer. The watching game feeds that target into its own
  `SplineFollowing`/`Locomotion` (`RemotelyControlled.UpdateKnownSplineUser`) and teleports only beyond 5 m
  (`TeleportIfTooFar`), to a pose that is already 100–300 ms old. So the copies drift apart up to 5 m between packets and
  then snap 5–17 m, often backwards along the path; even the 1 m/s Reefback snapped 5.7 m. The rotation is applied only
  with a snap.
- *Confirmed, fixed in S16b/c below:* **the server's record is as old as the last `GoTo`**, 5–11 m behind the Reaper in case 4, so a
  late arrival (or a rejoin) spawns it up to 34 m away, then sees it snap at the next packet.
- *Confirmed (game code + in game), not fixed (#2461):* **void ghosts are local.** `VoidGhostLeviathansSpawner` (a scene
  object in every game) instantiates `GhostLeviatanVoid` for `Player.main` alone, outside Nitrox's entity system, and the
  ghost destroys itself beyond 180 m of `Player.main`. Danger is at parity (each player is hunted by their own ghosts in
  their own game), but what each player sees differs completely.

**`CreateFullEntityCache` verdict:** no effect on any of this. `WorldService.CreateFullEntityCacheIfRequested` only runs
`WorldEntityManager.LoadAllUnspawnedEntitiesAsync` at server start, i.e. the same per-batch generation
(`LoadUnspawnedEntitiesAsync`) that `CellVisibilityChangedProcessor` otherwise awaits the first time anyone sees a cell of
that batch. Positions, locks and broadcasts never read it. At most it saves the first visitor a moment of batch
generation; leviathans spawned within 0.5–1.6 s of arriving without it.

**Fix** (S, server only, no protocol or save change):
- `EntitySimulation.TryHandOverFromBlindOwner`, called by `EntityTransformUpdatesProcessor` for each applied update: if
  the sender holds a transient lock on a cell entity whose cell they don't have loaded and another player does, the lock
  goes to that player (`SimulationOwnershipChange` to all). If nobody else has the cell loaded, the sender keeps it.
- `EntitySimulation.GetPlayerSimulatedEntities` (a player loads a cell): a transient lock held by a player who doesn't
  have that cell loaded is taken over by the player who does.
- "Has its cell loaded", not `Player.CanSee`: `CanSee` also counts out-of-cell entities, which is exactly the case seen in
  game. Exclusive locks (a piloted vehicle) and global roots are never moved.

**Verification:**
- L2 `CreatureLeavesSimulatorTest` (4): a creature swimming into a cell only the partner has goes to the partner and the
  old owner's late updates are ignored; the same while the old owner keeps it out of cell; nobody else there → the owner
  keeps it until a partner loads that cell, who then takes it over; a partner loading a cell the owner still has gets
  nothing. **Negative controls:** on `coop` the first two fail (no `SimulationOwnershipChange`); with "can see" instead of
  "has the cell loaded" the out-of-cell test fails.
- L3 `S16-LeviathanSync.ps1`, Reaper: run 3 (`coop`) is the in-game negative control for case 5 (lock kept 750–780 m
  away); runs 4 and 5 (fix): the lock moves to the partner at 556–579 m and back. The other cases are measurements:
  the error thresholds (5 m mean, 15 m max, 15 m spawn) were over on some runs because of the snaps and stale spawns
  above (planned, not fixed), so they are now printed as "info" and only fail with `-Strict`. PASS means what S16
  fixed: the lock follows the leviathan, no jump at a hand-over, the partner keeps it. That last script change came
  after the runs and was only parse-checked; with it, runs 4–7 would have passed except run 4's roam (the older roam
  checks, rewritten for run 5).
- `dotnet test`: 404 tests, 13 skipped, all others pass except one known flake per run (two runs: `DroppedOutOfSightTest`,
  which fails 2 of 8 times on `coop` too, and `ThreadSafeList/SetTest.ReadAndWriteSimultaneous`).

**Not verified:** the asleep-cell freeze in game (from code only), a Reaper *chasing* a player (`-Chase`, not run), the
Sea Dragon (none found within 250 m of the one Inactive Lava Zone spot tried), the Grand Reef adult ghosts (none found at two
spots), latency, a rejoin (case 7), windowed games. Level of detail: even with the camera on it, the leviathan was at
Full or Medium (Minimal for the far simulator in case 5), as a windowed game at that distance would have it;
`Locomotion` ignores the level of detail and `SplineFollowing` only steps less often.

**Risks:**
- A creature patrolling along the edge between two players' loaded areas can change hands repeatedly; each hand-over
  restarts its current action in the new owner's game. Seen once each way in runs 4–5 (out and back), no back-and-forth.
- The hand-over moves the entity's own lock only, not its simulated children (`GetSimulatableChildren`, e.g. creatures
  riding a Reefback); `FillWithRemovedCells` moves those, the new paths don't. Not seen in game.

### S16b/S16c: creatures where the partner sees them (done)

Branch `fix/s16bc-creature-replication` (on top of the S16 probe branch).

**Design:**
- **Packet:** new `CreatureMovements` (pose, velocity, angular velocity per creature, plus the sender's
  `TimeManager.RealTimeElapsed`), unreliable sequenced on the movement channel like `VehicleMovements`, at most 5
  creatures per packet (about 370 bytes, under LiteNetLib's 508-byte starting MTU; L1 checks it). It replaces the
  `SplineTransformUpdate` that was sent only from `SplineFollowing.GoTo` (patch removed).
- **Rate** (`CreatureMovementPolicy`, pure and unit-tested), from the simulating game, for living creatures only (corpses
  keep their own physics as before):
  - leviathan class (cell level Far/VeryFar: Reaper, ghosts, Reefback, Sea Dragon) a partner may have loaded: every 0.1 s;
  - other creatures within 30 m of a partner: every 0.2 s; within the partner's load range for their cell level: 0.5 s;
  - nobody else in range, or resting: every 2 s if it moved (keeps the server's record and cell fresh, like the old
    1–5 s `GoTo` packets did; the S16 hand-over runs off these too).
  "May have it loaded" is the per-axis distance to the partner's body against a range per cell level (100/180/340/620
  m, the game's ±64 m doubling per level plus a margin). A creature that just stopped is sent once more.
- **Server** (`CreatureMovementsProcessor`): as `EntityTransformUpdatesProcessor`: only the lock holder's poses count,
  the record and cell follow (S16c), each other player gets the poses of the creatures they can see, and the S16
  hand-over runs.
- **Watching game** (`RemotelyControlled.UpdateCreatureMovement`): dead reckoning instead of a buffered interpolation
  like S13's `MovementReplicator`, which shows a replication delay behind: 0.13 s plus latency is 2–5 m at a Reaper's
  15–25 m/s, more than the old mean error. The copy's target is the latest pose carried forward by its velocity and
  angular velocity for the time since it was taken (at most 1 s); in `FixedUpdate` its body gets the creature's
  velocity plus the error / 0.25 s (rotation / 0.2 s), so it keeps a real velocity for physics and
  `AnimateByVelocity` (the swim animation; animator `speed` 1 on the watched Reaper). Teleport only beyond 15 m (a new
  copy after a stale record, or one that slept). Its own movement can't fight it: `Locomotion` and `WorldForces` are
  off while poses come in, the swim path idles; both are restored when this game takes over (or not, for a dead
  creature). The pose's age is counted on the physics clock from the frame's start, so the catch-up steps after a long
  frame don't overshoot (they did by 3.4 m with the wall clock, and by 2–3 m when a packet was handled after a hitch in
  the same frame).

**Before/after** (L3 `S16-LeviathanSync.ps1 -Strict`, windowless, Crash Zone Reaper and a Reefback; before = the S16
probe's runs above, same code path for replication; after = runs 2, 4 and 5 on this branch; errors are what a player
sees, without a time shift; a *snap* is a step beyond what the original moved meanwhile, over one or two frames; the before snaps were raw one-frame steps, but the original moved only about 0.2 m per frame there, so they are the same quantity):

| Case | Before (S16 probe) | After |
|---|---|---|
| Reaper, both near, A simulates (60 s) | 2.6–3.1 m mean, max 7.3–17.8 m, about 6 snaps a minute up to 16.6 m | **0.32–0.37 m mean**, max 1.9–2.6 m outside frames over 100 ms (3.6 m including a forced 350 ms frame), **no snap** (largest step beyond the original 0.7 m) |
| Reaper, B simulates, A watches | 2.7–4.3 m mean, max 8.3–26.7 m, 5–16 snaps a minute up to 10.7 m | **0.37–0.51 m mean**, max 2.0–2.3 m; once 5.1 m (below), **no snap** (0.9 m) |
| Reaper, late arrival | spawned 1.7–34.2 m off, up to 36 m in the first 20 s | **spawned 0.6–1.5 m off** (0.5–1.1 s after arriving), 0.36–0.41 m mean, max 1.7–2.3 m, no snap |
| Reaper, hand-over (S16) | lock in 0.5 s, step 0.09–0.16 m | lock in 0.5 s, step 0.12–0.47 m, keeps swimming |
| Reefback, both near / late arrival | 0.8 m mean, max 5.8 m, a 5.7 m snap / spawned 1.3 m off | 0.007–0.05 m mean, max 0.6 m (a natural and a forced 350 ms frame included) / spawned 0.1–0.3 m off, 0.005 m mean |

**Bandwidth** (counters `EntityPositionBroadcaster.CreaturePacketsSent`/`CreatureMovementsSent`, read in each
measurement window): the simulating game sent 36–64 creature poses a second in 9–23 packets, about 2–5 KB/s of
upload, while it simulated 41–216 moving entities (around the Reaper and the Reefback; 10 of those poses a second are the Reaper's).
The server forwards only what the partner can see. The old `GoTo` packets (one per creature every 1–5 s) weren't measured.

**Verification:**
- L1 `CreatureMovementPolicyTest` (8): tiers, load ranges, resting and just-stopped creatures, period, and a full packet
  fits the smallest MTU.
- L2 `CreatureMovementsTest` (2): poses reach the partner who sees the creature with the sender's time, not a player 1
  km away; the record follows and a late arrival spawns it at the latest pose (S16c); poses from a player without the
  lock are ignored. `CreatureLeavesSimulatorTest` now moves the creature with `CreatureMovements`. **Negative control:**
  without the server processor, 5 of these 6 tests fail.
- L3 as in the table; the scenario now checks the snap (1.5 m), the max error outside frames over 100 ms and forces a
  350 ms frame on the watching game in `ab`/`ba`, and prints the send rate. Run 1 (the wall-clock age, a natural 353 ms frame) and run 3 (age
  from a packet handled mid-hitch) are the negative controls for the two clock fixes (snaps of 3.4 m and 2.2–3.0 m).
- Regressions: `S14-CreatureAggro.ps1` and `D4-ThreatParity.ps1` (see the log row).

**Seen, not fixed:** in the final run's `ba`, for about 1 s the copy stayed 4 m above the original (5.1 m apart, 0.09 m
over the 5 m check), held by what is probably the seabed in the watching game: the simulating player was a few hundred
metres away, where its game may lack terrain colliders (S16 case 5 saw that at 750 m). The copy can't follow through
terrain it collides with. A 350 ms frame on the watching game still shows the creature where it was when that frame
began, up to 5 m behind at the end of it (every object stands still during such a frame); the next frame catches up.

**Not verified:** case 5 (`roam`, the creature swimming out of the simulator's cells) wasn't run on this branch: it now relies on the 2 s far-tier poses reaching `CreatureMovementsProcessor` instead of the 1–5 s `GoTo` packets; the L2 `CreatureLeavesSimulatorTest` covers its server half with `CreatureMovements`. Packet loss and latency (localhost; a lost pose is replaced by the next one 0.1–0.5 s later, and the
copy keeps extrapolating for up to 1 s), two PCs (clock sync: an error in `RealTimeElapsed` shifts the copy by speed ×
error), many players, a Reaper chasing or grabbing (`-Chase` not run; S14's Reaper case bit), walking creatures (Sea
Treader, crabs; from code they take the same path), creatures in alien containment, windowed games.

**Risks:**
- Upload grows with the creatures near a partner: about 70 bytes per pose. A school of 30 fish within 30 m of a partner
  is 150 poses a second (about 10 KB/s). The tier distances are guesses for "the partner can see it".
- `Locomotion` is off on copies: anything in the game that reads it there (none found) would see it disabled.

**Planned (not built):**

| Item | What | Size |
|---|---|---|
| S16b Smooth creature replication | **Done** (above): poses every 0.1–2 s by tier, dead reckoning on the watching game | M |
| S16c Fresh spawn position | **Done** with S16b: the record is at most one send period old | S |
| S16d Shared void ghosts (#2461) | One game (the first player in the void, the lock holder) spawns them as entities (`EntitySpawnedByClient`, lock), the others get them as remote copies; `GhostLeviatanVoid.UpdateVoidBehaviour` and the spawner must consider every player in the void (nearest player as target and for the 180 m despawn, spawn count per group of players), and the despawn must be synced. Its bites on the partner then need S14's relay or the synced-creature path | M–L |
| S16e Leash changes | `Creature.leashPosition` only comes from spawn metadata (`StayAtLeashPositionMetadata`, Reaper, Sea Dragon, Ghost); game code that moves it (e.g. `OnDrop`) isn't synced, and `EntitySwitchedCells` re-sends the metadata, which resets a moved leash (from code; probably why a leash also moved in the partner's game in run 4 didn't hold). Low impact | XS–S |
| S16f Put to sleep without a packet | When `LargeWorldEntity_UpdateCell_Patch.EntityUpdated` deactivates an entity this game simulates (asleep cell), send its final pose (an `EntityTransformUpdates` with its position), so the server re-cells it and the S16 hand-over runs. Needs an in-game check (a stalker chasing the partner 60+ m from its simulator) | S |

## S17: The partner's Sea Emperor babies never visit their mother, so the partner gets no cure ball

Found for COOP_FEATURES_SPEC G3c (2026-11-03); an existing Nitrox bug. Fixed on branch `feat/4-g3c-cure`.

**Cause** (code and bridge reads, windowless):
- The game that simulates the incubator hatches the five babies as networked entities (`IncubatorEgg_HatchNow_Patch`);
  the partner's game plays the hatching with temporary babies and gets the networked ones as plain world entities.
- `SeaEmperorBaby_Start_Patch` sent a baby to its mother only when it had no parent, but `DefaultWorldEntitySpawner`
  (57-59) parents every spawned world entity to its cell root. So on the partner's game the babies never registered at
  the mother (`SeaEmperor.main.GetBabies()` empty), never played their visit, never left (`SwimToTeleporter`) and never
  dropped cure balls (`DropEnzymes`). Each game makes its own balls, without a Nitrox id, so the partner had none and
  was only cured by the relayed `Infection_Progress5`, without the cure scene.
- A baby that teleports away at the end (`SeaEmperorBaby.Teleport`) is destroyed without a packet, so the server kept
  all five and every later load of their cell brought them back.

**Fix:**
- `SeaEmperorBaby_Start_Patch` skips only babies in an egg (and temporary or non-networked ones);
  `SeaEmperorBabies.SendCopyToMother` gives a copy the id of the egg it came from (nearest attach point, its index in the
  incubator; the simulating game uses the same index), keeps it hidden while the local hatching of that egg still plays
  (that's where the temporary baby is), then sends it to the mother; it also goes, and ends the local hatching, as soon
  as the simulating game's baby has left its egg (at most 60 s). The visit, the leaving and the ball drops then run in
  the partner's game; where the babies are still comes from the simulating game, and a copy's visit ends at the latest
  when the simulating game's baby swims away. Needed because the egg and baby animators cull completely: their events
  fire only while that player looks (windowed run: a partner facing away never finished the hatching, and the
  simulating game's teleport removed his copies before they visited).
- `SeaEmperorBabyCinematicController_SetCinematicMode_Patch`: during a baby's cinematic its copy follows the local
  animation, not the simulating game's poses (which a still, kinematic baby sends only every 2 s).
- `SeaEmperorBaby_Teleport_Patch` sends `EntityDestroyed` from the simulating game; the other games play the teleport.

**Verified:** windowless `tools/scenarios/G3c-CureTogether.ps1` (with the cure gate of G3c), PASS (33 checks), with
only the simulating game's animation links (egg hatch end, visit end) driven through the bridge; the partner's game
follows by itself. Negative controls: the old patch, 7 of 17 checks fail (the partner's copies get no ids, never swim,
no visit, no enzymes, no ball); without the follow-the-simulating-game part, 7 of 20 fail. One windowed run, before that
part, failed 11 of 21 (see above).

**Not verified:** windowed after the fix (the real burps while the partner looks, how the copies look). Details in
COOP_FEATURES_SPEC G3c.

## S18: The crush-depth alarm and the crush creak play for both players

Playtest report (2026-12-06): "Crushing depth (e.g. Seamoth) plays for both players, not the one being crushed."
Decision: the crush alarm (voice line and subtitle) and the crush-damage creak are only for whoever is in that vehicle:
the pilot of a Seamoth or Prawn, everyone aboard a Cyclops. A partner elsewhere, or swimming next to it, gets none of it.
Fixed on branch `fix/crush-alarm-occupant`.

**Cause** (game code read, measured windowless with the bridge):
- Vehicles are global roots, so every game has every vehicle loaded and runs its crush logic, wherever its own player is.
- The alarm: `DepthAlarms.Start` adds a `ConditionRules` condition (can take crush damage and depth > crush depth) whose
  `WhenBecomesTrue` calls `crushDepthNotification.Play(crushDepth)`. `VoiceNotification.Play` does `Subtitles.Add` and
  `FMODUWE.PlayOneShot` with no check for who is aboard. The instances, read in game: Seamoth `WarningCrushDepth`,
  `event:/sub/seamoth/crush_depth_warning` (min interval 20 s); Prawn `CrushDepthNow`, `event:/sub/seamoth/crush_depth_update`
  (its prefab wires that line, interval 0); Cyclops `WarningCrushDepth`, `event:/sub/cyclops/AI_depth_warning_2` (20 s).
  These play outside `VoiceNotificationManager`, which already limits the Cyclops' other lines to `currentSub`.
- The creak: `CrushDamage.CrushDamageUpdate` (every `crushPeriod`, 3 s) calls `liveMixin.TakeDamage(damagePerCrush, ...)`
  and then `soundOnDamage.Play()` (`event:/sub/seamoth/crush_damage`, Seamoth and Prawn; the Cyclops has none). The
  sound whitelist relays that emitter (`true;true;50`), so each game played its own creak and the other game's relayed
  one: two per crush in both games (measured: 8 creaks in 10 s with 4 crushes, in the pilot's game and in the game of a
  partner 1.4 km away). The `No NitroxEntity found for event:/sub/seamoth/crush_damage` warning in the players' log
  (a loaded Seamoth's emitter starting before its id is set) means `FMOD_CustomEmitter_Start_Patch` didn't register that
  emitter for the relay at start (read in code, not reproduced); it isn't the cause of the report.
- **No double damage.** The game that doesn't simulate the vehicle runs `CrushDamageUpdate` too, but
  `LiveMixin_TakeDamage_Patch` skips `TakeDamage` on a vehicle or Cyclops without the local game holding its lock
  (`LiveMixinManager.ShouldApplyNextHealthUpdate`), and the health reaches it as metadata. Measured on `coop`, no-damage
  cheat off in both games: a piloted Seamoth at 230 m lost 20 HP every 3.0 s (200 to 60 in 19 s) in both games with Bob
  1.46 km away, and 20 per 2.9 s with Bob 5 m away; a Cyclops at its (lowered) crush depth lost 20 per 3 s with its
  lock holder 450 m away. That is `damagePerCrush` / `crushPeriod`, the single-player rate.

**Fix:**
- `NitroxClient/GameLogic/VehicleAudience.cs`: `IsLocalPlayerAboard(part)`: pilots that Seamoth or Prawn
  (`Player.GetVehicle`), or is aboard that Cyclops (`Player.currentSub`).
- `VoiceNotification_Play_CrushDepth_Patch` (Prefix on `VoiceNotification.Play(object[])`): an instance that is its
  object's `DepthAlarms.crushDepthNotification` plays only if the local player is aboard. No other voice line is touched.
- `CrushDamage_CrushDamageUpdate_Patch` (Transpiler, +1 instruction): `soundOnDamage.Play()` becomes
  `PlayForOccupants(soundOnDamage, this)`, which plays only if the local player is aboard and doesn't send it (each game
  with a player aboard plays its own). The damage is unchanged, also for an empty or parked vehicle, applied once by its
  simulator. The whitelist row for `crush_damage` is now unused for this emitter (left as it is).

**Verified:** see the Log.

**Not verified:** heard with sound (windowless games are muted; the checks read which events start and the subtitle
line). Whether `AI_depth_warning_2` and `crush_depth_warning` are 2D or 3D events wasn't read; it doesn't change the
fix. The Prawn and Cyclops checks lower the crush depth through the bridge (`SetExtraCrushDepth`, in both games) instead
of diving to 900 m and 500 m.

## S19: Vehicle and sub sounds that reach a player who isn't involved (#2549)

Same family as S18. Rule (design decision): voice lines and cockpit or interface (2D) sounds are for the people in the
vehicle; 3D sounds a bystander would hear nearby stay positional. Fixed: the worst offender, upstream #2549 ("docking a
Seamoth to the Cyclops plays for all players", verified upstream). Branch `fix/vehicle-sound-audience`.

**Method:** `tools/scenarios/S19-VehicleSoundAudience.ps1` (windowless). Alice does each action near a Cyclops on the
Grassy Plateaus while Bob floats about 560 m away (the moonpool: 720 m); per action, every sound Bob's game starts and
whether he can hear it (bridge `sounds` now reports `is3D`, `maxDistance`, `volume`, `audible`: 2D anywhere, 3D within
its maximum distance, volume not 0), plus the subtitle lines added by key, next to what Alice's game started.
`sounds trace <path>` gave the stack of the code that started a sound.

**Cause of #2549** (bridge trace and reads): the Cyclops' launch bay animator `cyclops_launch_bay_launch_cin` has an
`AnimationSound` whose two sounds are `event:/sub/seamoth/dock` and `event:/sub/seamoth/undock`, both **2D**. Animation
events of the bay's dock and undock clips call `AnimationSound.OnAnimationSound(n)` -> `Utils.PlayFMODAsset` ->
`FMODUWE.PlayOneShot`. `VehicleDockingProcessor` replays a partner's docking on the bay in every game
(`vehicle_docked_param` drives the animator), so the 2D dock sound played in Bob's game 560 m away (measured, trace:
`AnimationSound.OnAnimationSound`). Not relayed by Nitrox (whitelist `false`): each game's own bay animation plays it.

**Fix:** `AnimationSound_OnAnimationSound_Patch` (Prefix): a **2D** animation sound (`FMODEventDescriptions.Is3D`, the
event's FMOD description, cached) of an object in a Seamoth, Prawn or Cyclops plays only for a player aboard
(`VehicleAudience.IsLocalPlayerAboard`, which now also counts the pilot of a vehicle docked in that sub: undocking puts
the pilot in the vehicle while it is still in the bay). 3D animation sounds (the Prawn claw's `claw_punch`, 3D 20 m), the
partner's body animations and bases (not measured: the moonpool listed no `AnimationSound`) are untouched.

**Actions checked** (Bob 560 m away unless noted; verdict for Bob's game):

| Action | Bob's game | Verdict |
|---|---|---|
| Seamoth: get in | `enter_seamoth` 2D but at volume 0 (Nitrox scales it by distance, `SeaMothMovementReplicator`), `cyclops_door_close` 3D 20 m; welcome line only in Alice's | ok |
| Seamoth: sonar module (`OnUpgradeModuleUse`) | nothing (`sonar_loop` 3D 20 m, Alice's only) | ok |
| Seamoth: torpedo module select | nothing in either game. Firing not checked (`torpedo_fire` relayed 3D 100 m by the whitelist) | ok / not checked |
| Seamoth: perimeter defense (charge, release) | nothing audible (`pulse` relayed 3D 50 m) | ok |
| Seamoth: docks in the Cyclops | **`event:/sub/seamoth/dock` 2D** | **fixed** |
| Seamoth: undocks from the Cyclops | 3D only (`docking_hatch_close` 20 m, `docking_doors_close` 75 m, `storage_close` 20 m); the bay's 2D `seamoth/undock` never started in either game windowless (gated by the same patch) | ok |
| Seamoth: docks / undocks while Bob is aboard | Bob, aboard, hears `seamoth/dock` (as he should) | ok |
| Seamoth: get out | nothing | ok |
| Seamoth: power runs out | `seamoth_stop` 3D 20 m | ok |
| Prawn: get in, jump, get out | nothing (welcome line Alice's only; `jump` relayed 3D 90 m) | ok |
| Prawn: docks in / undocks from the Cyclops | 3D only; `dock_exo_cyclops` / `undock_exo_cyclops` (the cinematic's sound) Alice's only | ok |
| Cyclops: Alice boards alone | far: `outer_hatch_open` 3D 50 m, out of range. Bob 15 m beside the hull: `outer_hatch_open` (3D, in range) and `enter_hatch`, a 2D event that Nitrox relays only within its whitelist radius (20 m) at a volume scaled by distance (`FMODEventInstanceProcessor`); welcome line Alice's only (`VoiceNotificationManager` checks `currentSub`) | ok (positional) |
| Cyclops: helm, engine on/off, silent running, shield, sonar, decoy (button handlers) | far: nothing audible. Bob 15 m beside the hull: the shield state reached his game (`CyclopsShieldButton.active` true) and started `shield_on_loop` (3D, 9 m: quiet at 14 m) and `decoy_loop` (3D 30 m, heard at 29 m); no 2D sound, no subtitle (voice lines through `VoiceNotificationManager`; `sonar` not started outside, `CyclopsSonarButton_SonarPing_Patch` checks `currentSub`) | ok (positional) |
| Moonpool: Seamoth docks / undocks | 3D only (`impact_solid_soft`, `storage_open/close` 20 m); `base/seamoth_dock` Alice's only | ok |
| Moonpool: Prawn docks / undocks | 3D only (`storage_open/close`, `impact_solid_soft` 20 m); `dock_exo_moonpool` / `undock_exo_moonpool` Alice's only | ok |
| Vehicle hull damage / power voice lines | Seamoth and Prawn have none in code besides the welcome / no-power welcome (`Vehicle.EnterVehicle`, local player only, seen Alice's only) and the crush alarm (S18). The Cyclops' (`SubRoot.hullLowNotification` etc.) go through `VoiceNotificationManager`, left to the "Cyclops critical alerts" work | ok / out of scope |

Seen but out of scope: building the moonpool showed its PDA line `Goal_Moonpool` in Bob's game (story progress,
COOP_FEATURES_SPEC D5). Cyclops alerts to crew outside (creature attack, fire, hull) belong to the separate "Cyclops
critical alerts" work and were left alone.

**Not checked:** heard with sound; Prawn drill and grappling arm; torpedo firing; a bystander next to a Seamoth or Prawn
(only next to the Cyclops); animation sounds that windowless games don't start (the bay's `seamoth/undock` never fired;
other animators that cull may behave differently windowed).


---

## S20: Base bulkhead doors wipe the base's flood level

Found while comparing with the Nitrox-AI fork (`leondood1298/Nitrox-AI`, items S20–S24 are ported from it by hand, not
cherry-picked: its commits are large squashes).

**Cause (confirmed, Nitrox code and decompiled 83031):**
- `BulkheadDoor_SetState_Patch` sends `BulkheadDoorMetadata` on the nearest parent `NitroxEntity`. A door built into a
  base has none of its own, so that is the `Base`. The server's `EntityMetadataUpdateProcessor` replaces an entity's one
  metadata, so the base's `BaseFloodMetadata` (S5b) is gone and the flood level is lost on the next restart.
- `Base.cs` (`SpawnPiece` path for bulkhead faces) calls `BulkheadDoor.SetState` for every door on every geometry
  rebuild, so this also happens without anyone touching a door.
- On load, `BulkheadDoorMetadataProcessor` applied the state to `GetComponentInChildren<BulkheadDoor>()`, the base's
  first door, whichever door it was. A door's `onStateChange` sets the base face and recomputes the water flow
  (`Base.UpdateFlowDataForCellAndNeighbors`), so the wrong door changes how the base floods.

**Stopgap (branch `fix/bulkhead-door-base-stopgap`):**
- The patch skips a door whose entity is a `Base`. Doors in wrecks have their own entity and are unchanged.
- The server refuses `BulkheadDoorMetadata` sent to a `BuildEntity`, and drops one stored on a base by an older build
  when the world loads (`WorldService`, global roots). The client's processor ignores one on a `Base`. Such a base loads
  without flood data; its lock holder's game sends the levels again (`BaseFlooding`, `LastSent` starts empty).
- **Cost (until the proper fix below):** opening a base door no longer showed in the partner's game. It already only reached
  the partner's first door before. A door's state is still in the base's faces, which the next build operation saves.
- No save-format change.

**Proper fix (branch `fix/bulkhead-door-entities`), ported from Nitrox-AI:**
- `BulkheadDoorEntity` (`Entities/Bases`, `GlobalRootEntity` tag 60; theirs is 61): a door's own entity under the base,
  identified by its face relative to the base's anchor (as moonpools are), with the door's `BulkheadDoorMetadata`.
- `BulkheadDoorManager` (on the base, like `MoonpoolManager`): the first toggle of a door without an id gives it one
  and sends `BulkheadDoorRegistered`; later toggles are metadata updates on the door's id. It assigns the ids again
  after every `Base.RebuildGeometry` (the doors are new objects; the game restored their state from the faces).
- `BulkheadDoor_SetState_Patch`: a door in a base goes to the manager; a null `onStateChange` means the geometry is
  building the door (`Base.SpawnPiece` sets the state before it subscribes), not a player. Item 1's skip is replaced.
- Server `BulkheadDoorRegisteredProcessor`: the first registration of a face wins; a second one is answered with it.
- Building hooks (Nitrox-AI `bdbf88c6`): `BuildUtils.GetChildEntities` adds the doors (with their state now) to a base's
  entity; `BuildEntitySpawner` and `BuildingResyncProcessor` restore them; a deconstructed bulkhead's ghost takes the
  door's id, so the server removes the door with it (`BaseDeconstructable_Deconstruct_Patch`, also when another
  player's deconstruction is replayed).
- `BulkheadDoorMetadataProcessor` applies a state under the `EntityMetadataUpdate` suppressor and still ignores one on
  a `Base`; the server rule and the load cleanup from the stopgap stay.
- Nitrox-AI's `ReplayedSoundScope`, `IsRemoteCinematicActive` and `BuildingScenarioFixture` aren't taken: coop has no
  such scope, and the tests use coop's L2 harness.
- **Cinematic lock (checked in L3):** a door with its own id is a lockable entity, so its cinematic now asks for an
  exclusive lock (`CinematicLocks.UsesLock`). Bob closing door 1 and Alice opening it right after both went through the
  cinematic; the lock was given back.
- **Known gap:** a registration processed after the same bulkhead's deconstruction (two players at once) leaves a door
  entity for a face with no bulkhead. It is harmless in game (no door on that face to assign it to) and not sent back
  by `GetSavedDoors`, which keeps only faces that are bulkheads.
- **Save format: one-way.** `BulkheadDoorEntity` is a new entity type; a build without it can't load a world with one.

**Automated check:**
- Stopgap: L2 `BulkheadDoorOnBaseTest`: a door state sent to a base is neither stored nor relayed and the flood levels
  survive a restart and reach a late joiner; a wreck door keeps its state; a base saved with a door state loads with
  none. Negative control: without the server changes both tests fail.
- Proper fix: L1 `WorldServiceSaveLoadTest.BulkheadDoorsSurviveSaveAndLoad_NextToTheFloodLevels`. L2
  `BulkheadDoorEntityTest`: two doors keep their states next to the flood levels through a restart and reach a late
  joiner; a second registration of one door gets the first; a deconstructed bulkhead takes its door, and the bulkhead
  built again gets a new one. Both fail when the server doesn't store the registration.
- L3 `S20-BaseDoors.ps1`: four corridors, two bulkheads; each player opens a door (registration), Bob closes door 1 (lock
  path), Alice opens it again and closes door 2; the base floods; after a restart both games have door 1 open and door
  2 closed, the server's door ids and the same water, and a toggle from each player (lock path on doors that came with
  the join) reaches the other. **Not covered in game:** a geometry rebuild after the doors got ids (a window placed from
  inside got its ghost but never changed the base's faces windowless), deconstructing a bulkhead, bases merging, a resync.


---

## S21: Cyclops fires and breaches, small fixes (from Nitrox-AI)

Follow-ups to S1, ported by hand from Nitrox-AI (`Fires.cs`, `CyclopsFireEntitySpawner.cs`,
`CyclopsExternalDamageManager_CreatePoint_Patch.cs`); [MULTINAUGHTICA_SPEC.md](MULTINAUGHTICA_SPEC.md) listed most of
them as "S1 small deltas". Branch `fix/cyclops-fire-small-fixes`, made when coop still had #2881 at `ebf88434` (the
port was asked to skip the upstream sync). The upstream sync merged later the same day took #2881's final layout of
`Fires.cs` (file-scoped namespace) and re-applied these changes by hand; the `UpdateOvershield` change below is the same
as upstream's final.

- **a. A fire goes missing in one game** (confirmed, decompiled 83031). `Fire.Extinguished` destroys the fire's object
  4 s late, and `SubFire.CreateFire` only picks nodes with no child. When the lock holder's game already dropped a put-out
  fire and makes a new one at that node, the partner's spawner found the dying fire there and gave it the new id, so the
  new fire vanished 4 s later. Now the spawner destroys a put-out fire first and spawns the new one
  (`PrefabSpawnBase.SpawnManual` only spawns while `spawnedObj` is null).
- **b. A fire put out twice.** `Fires.Douse` called `Fire.Extinguished` for every health-0 `FireDoused`, also for a fire
  this game had already put out. `Extinguished` has no guard; for the escape pod's intro fire it runs
  `IntroLifepodDirector.ConcludeIntroSequence` (opens the PDA) again. Now only once.
- **c. A leaver's spray.** Other players' douse rates are kept per player and only cleared by their "stopped" packet.
  `DisconnectProcessor` now calls `Fires.ForgetPlayer`.
- **d. Extra breaches while a Cyclops loads** (hypothesis from Nitrox-AI). The lock holder's game could place a damage
  point (`CyclopsExternalDamageManager.Start`, or the `UpdateOvershield` patch) before the stored ones spawned, one too
  many. `CreatePoint` now waits while `Entities.SpawningEntities`. **Decision (with MULTINAUGHTICA_SPEC's parked item):
  `UpdateOvershield` keeps calling `CreatePoint`.** The game places points only in `OnTakeDamage` and `Start`, so
  the patch is the lock holder's catch-up for health that changed without `OnTakeDamage` in its game (synced from
  another game) and for points held back while spawning. Its order is now the game's own (`OnTakeDamage`: place a point,
  then set the leaks), as in upstream's final #2881. Cost: real damage while entities stream in opens its point up to
  1 s after spawning ends.
- **e. Two welders push a breach backwards.** `CyclopsDamagePointMetadata` fell through to the server's
  `default: return true`. Welding only raises a breach's health, so the server now keeps and relays it only when it rose
  (`CyclopsDamagePointMetadata.IsProgress`, as `RadiationMetadata.IsProgress`), and the client's processor ignores a
  lower one too, as the radiation one does. A breach that opens again after a repair is a new entity
  (`Cyclops.OnCreateDamagePoint` gives it a new id), so it starts over. Not taken: Nitrox-AI's `CyclopsDamagePointRepair`
  packet (adds up welds on the server).
- Not taken: `FireMetadata`/fire regrowth, extinguisher fuel, `CyclopsDamaged` hit replay, `CyclopsMetadataAuthority`,
  `FireExtinguisherHolders`, the `FireExSpray` patch.
- No save-format change.

**Automated check:**
- L1 `FiresTest` (rates add up per fire, `ForgetPlayer`), `CyclopsDamagePointMetadataTest` (the rule).
- L2 `CyclopsBreachWeldTest`: a stale weld is neither stored nor relayed, also after a restart; a breach repaired and
  opened again is a new entity whose welds are accepted; a Cyclops fire put out is gone from the Cyclops' children, also
  after a restart.
- L3 `S1-CyclopsDamagePersists.ps1`, extended: Bob douses a fire partly and Alice's shrinks too, he puts another out and
  it goes out for Alice and the server and stays out after the restart; after the restart the damage point count is
  unchanged. **The count check doesn't show (d):** the same run without the guard passed too (the race didn't happen).
  (a), (b), (c) and the per-frame douse rate path were not run in game; only the one-shot douse was.


---

## S22: Water filtration timers start over after a restart

The idea is from Nitrox-AI (`FiltrationMachineMetadata`); its producer logic is not taken. Branch `fix/filtration-timers`.

**Cause (confirmed, Nitrox code and decompiled 83031):** `FiltrationMachine.timeRemainingWater`/`timeRemainingSalt`
(840/420 s at the start, -1 when stopped) only live in each game. Nitrox never saved them, so a restart or both players
rejoining started every running item over: up to 14 minutes of filtering lost.

**Fix:**
- New `FiltrationMachineMetadata` (tag 98): the two timers on the machine's entity, which carried no metadata before.
- Coop's S7 producer stays: every game runs the timers, only the game holding the base's lock makes the items
  (`BaseModuleSimulation`, `FiltrationMachine_Spawn_Patch`). `FiltrationTimerSync` (`FiltrationMachine_UpdateFiltering_Patch`,
  once a second) sends the producer's timers at once when one starts, stops or starts over, otherwise when they changed and
  the last send is `BasePowerSync.MIN_INTERVAL_SECONDS` (5 s) old; not before the initial sync or during a base resync.
  The other games overwrite theirs (`FiltrationMachineMetadataProcessor`), also on spawn, which comes before the
  machine's `DelayedStart` (it only starts a timer that isn't running).
- Server: one case in `EntityMetadataUpdateProcessor`, `IsPowerProducer` (the lock on the machine's base), timers capped
  to 840/420 and at least -1 (`FiltrationMachineMetadata.Capped`).
- Fixed `FiltrationMachine_Spawn_Patch`'s comment that said base power isn't synced (it is since B3).
- **Save format: one-way.** A world saved with a filtration machine's timers has a `FiltrationMachineMetadata` that a
  build without it can't load. Saves are JSON keyed by type name, so older worlds load unchanged (machines start with no
  stored timers, as before).

**Automated check:**
- L1 `FiltrationTimerSyncTest` (when to send), `FiltrationMachineMetadataTest` (the cap).
- L2 `FiltrationTimersTest`: the lock holder's timers are stored, capped and relayed, another player's are not; they
  survive a restart and reach a late joiner. Fails with the server case removed.
- L3 `S7-FiltrationNoOverflow.ps1`, extended: with only the new producer in the game, a water is taken out at normal
  speed and its timer set to 300 s; the server stores it; after the restart both games go on from it.


---

## S23: A wounded creature is back at full health after a rejoin or a restart

Ported by hand from Nitrox-AI (which saves `CreatureMetadata.Health`/`TempDamage` on the server and applies them on
spawn). Branch `fix/creature-health-persists`. Both forks start from upstream #2903; coop keeps its own M5 (hand-over
grace, the Leviathan exception in `GetHitSource`, its own simulation checks) and its `LiveMixinManager`/`LiveMixin_*`
patches. Nitrox-AI's helpers (`IsSimulatedByAnotherPlayer`, `IsAwaitingSpawn`, `SimulationChanged`,
`MetadataUpdateResult`) are not taken.

**Cause (confirmed, Nitrox code):** since M5 the simulating player's `CreatureHealthChanged` is only relayed, never
stored, so every spawn of a creature (a rejoin, a restart, both players coming back to it) starts from the prefab's health.

**Fix:**
- The server keeps the last report: `CreatureHealthChangedProcessor` (after its simulator and grace checks) stores a
  `CreatureHealthMetadata` (tag 99): `Health`, `TempDamage` (cold and poison damage the creature heals back; now in
  the packet too) and **the creature's other metadata** (`Metadata`).
- **One metadata slot, both kept:** some creatures carry metadata already (cuddlefish, water park creature, Sea Treader,
  stay at leash). Instead of Nitrox-AI's `CreatureMetadata` base type with subtypes (which would change every existing
  creature metadata type), the health wraps the other one. The server wraps a game's metadata update for such a
  creature into what it stores (`CreatureHealthMetadata.KeepHealth`) and relays it unwrapped; the games unwrap on apply
  (`EntityMetadataManager.ApplyMetadata`). Only the server writes the wrapper (a game's is refused). Server code that
  reads a creature's metadata by type unwraps it (`EntitySimulation.FollowsItsHolder`, the dev bridge's dump).
- The games apply the stored health on spawn only (`Entities` → `CreatureHealthManager.ApplyStoredHealth`), written
  directly like a report; afterwards the simulator's reports are newer.
- **Crabsnake grab (S15e):** ported from Nitrox-AI's `CreatureAttackEffects` (its Crabsnake part only). The creature's
  game bites a body, which has no `Player`, so the victim's game decides the grab in `CreatureAttackedPlayerProcessor` as
  `CrabsnakeMeleeAttack.OnTouch` does (not coiled, not in an aquarium): the attack or kill cinematic and
  `cinematicAttackAdditionalDamage`.
- Not taken: creature infection, `SharedInfection`, `CreatureBites` and the other creature extras, the Reaper kill cinematic.
- **Save format: one-way.** A world saved with a wounded creature has a `CreatureHealthMetadata` a build without it
  can't load. Older worlds load unchanged.

**Automated check:**
- L1 `CreatureHealthMetadataTest` (wrap and unwrap), `CreatureHealthChangedProcessorTest` (invalid temp damage).
- L2 `CreatureHealthPersistsTest`: a hit from the player who doesn't simulate the Stalker (forwarded, reported by the
  simulator) is stored, sent to Bob when he rejoins and to Carol after a restart; a cuddlefish's metadata and its health
  are both kept in either order, also after a restart, and a game's attempt to write the wrapper is refused. Both tests
  fail without the server storage.
- L3 `M5-CreatureHealth.ps1`, new case `kept-AB`: Bob wounds Alice's Stalker, both go 600 m away until neither game has
  it, come back: both games spawn it wounded; after a restart of everything still wounded.
- L3 `D4-ThreatParity.ps1`, `crabsnake-AB`/`-BA` now check the grab: logged in the victim's game, and the bite hurts by
  the grab's extra damage too.


---

## S24: A story-opened door's tablet terminal offers an empty slot after a join

Reproduced first, then ported from Nitrox-AI `fdf9162b` (its `PrecursorKeyTerminal_Start_Patch` postfix only). Branch
`fix/tablet-terminal-after-join`. Not taken: Nitrox-AI's other `PrecursorKeyTerminal` and
`PrecursorDisableGunTerminalArea` patches (a partner walking in would open the terminal in your game, which breaks the
G1 story gate).

**Cause (decompiled 83031 + reproduced):** `PrecursorGlobalKeyActivator.OnEnable` finds its door's goal complete and
broadcasts `ToggleDoor`, which sets `PrecursorKeyTerminal.slotted` on the terminals under it. In multiplayer the
terminals are child entities of the door's root (`PrefabPlaceholderEntity`, e.g. the Quarantine Enforcement Platform's
`Precursor_Gun_BeachEntry_DoorTerminalsRoot`) and spawn after it, so they miss the message: after a join the door is
open but its terminals offer the tablet slot again.

**Fix:** `PrecursorKeyTerminal_Start_Patch` (Postfix): a terminal whose parent activator is already open in this game
is slotted. Only this game's own door state counts.

**Automated check:** L3 `S6-PrecursorRejoin.ps1 -Terminal` (or `-TerminalOnly`): Alice completes the gun beach door's
key (`PrecursorGunDoor`) with `StoryGoalManager.OnGoalComplete` (synced as a story goal); both games' terminals become
slotted; after both rejoin they must still be slotted. No L1/L2: it is all game-side.

---

## After the top 10 (Tier 1, in rough order)

| Issue | What | Notes from investigation |
|---|---|---|
| [#2508](https://github.com/SubnauticaNitrox/Nitrox/issues/2508) | Read PDA logs show unread again after relog | See detail below. |
| [#2652](https://github.com/SubnauticaNitrox/Nitrox/issues/2652) | "Wait for all players" at gun terminal and rocket | See detail below. |
| [#1811](https://github.com/SubnauticaNitrox/Nitrox/issues/1811) | Base power: stored power resets on rejoin; power only usable by its builder | Old (2022), verified. Reproduce on master. Hard if still true. |
| [#2168](https://github.com/SubnauticaNitrox/Nitrox/issues/2168) | Everyone freezes briefly when a player joins | PR #2825 is unreviewed and ships a binary AssetBundle. Skip it, or rebuild the bundle from the included shader source. Low impact with 2 players. |
| [#2250](https://github.com/SubnauticaNitrox/Nitrox/issues/2250) | Stalker tooth drops not synced | Teeth are needed for Enameled Glass (Cyclops). PR #2255 has changes requested. |
| [#2643](https://github.com/SubnauticaNitrox/Nitrox/issues/2643) | Precursor triggers ignore remote players | PR #2649; complements S3 and #2652. |
| [#2639](https://github.com/SubnauticaNitrox/Nitrox/issues/2639) | Player animation sync disabled | PR #2859. Nice for immersion. |

**#2508, PDA notifications:**
- Vanilla stores unread notifications per player (`NotificationManager`, serialized with the player). Nitrox never
  persists them (*confirmed*).
- The orange badges probably come from an initial-sync ordering issue (*hypothesis*): `PdaInitialSyncProcessor` can run
  before time is synced, so `PDALog.OnUpdate` re-notifies every entry when time jumps from 480 to now.
- Quick fix: `AddDependency<StoryGoalInitialSyncProcessor>()` in `PdaInitialSyncProcessor`.
- Full fix: about 8 files and 150 LOC, following the `RecipePinned` pattern. Patch `NotificationManager.NotifyAdd` and
  `NotifyRemove` for the Log and Encyclopedia groups, send a new `PdaNotificationChanged` packet, persist it per player,
  and restore it in `PlayerPreferencesInitialSyncProcessor`.
- It collides with the open refactor #2894.

**#2652, "Wait for all players":**
- Feasible, about 12–15 files and 400–600 LOC. It needs S3 and #2649 first.
- Gate `PrecursorDisableGunTerminal.OnPlayerCinematicModeEnd`'s `DisableGun()` and `LaunchRocket_OnHandClick_Patch`
  behind a server-side readiness service (`StoryEventReady` / `StoryEventReadyStatus` / `StoryEventStart` packets), with
  a `server.cfg` toggle and an admin override.

## Verify-first list (play-testing or bot runs, before planning)

- #2761 vehicle movement regression: probably fixed by #2864. **Phase 0.** From code and PR history (2026-11-01):
  #2864 (merge `c5eda87f`, in our base) is a maintainer's replacement for #2753, which was closed as "Superseded by
  #2864". The #2761 reporter had confirmed that #2753 fixed the symptom. #2864's author found the cause on the server: since
  #2314, `RealTimeElapsed` was coupled to game time, so the movement timestamps clients compare could shift. #2864
  decouples them again. That fits #2753's observation that it depended on join order. Upstream #2761 is still open and
  nobody has confirmed it in game on the current build. An in-game check on 2026-11-01 got as far as both players in one
  world with the dev console. It stopped there because the game ignores synthetic mouse-look, so a Seamoth can't be
  aimed at or driven by UI automation. **Still unverified in game:** do it with the S0.4 runner (A drives a Seamoth by
  script, B asserts its position), or watch for it in the first real session.
- Possible item or vehicle loss: #2768 (2nd Seamoth despawns 1st), #2448 (lockers vanish in Cyclops), #2538
  (eggs vanish in containment). For #2538, a probable cause was found in code: the egg is destroyed on the game of the
  player who doesn't hold the tank's lock. See COOP_FEATURES_SPEC P2.
- #2800 birds doubling per restart.
- Players rejoining at an unrelated position: **resolved, a test-rig artifact** (see S11).
- A partner offline at cure time staying infected: **fixed** (see S12).

See ISSUE_TRIAGE.md for the full verify list.

## Log

| Date | Item | Change | Verified by |
|---|---|---|---|
| 2026-11-01 | — | Spec created from upstream snapshot `62ef043a` | — |
| 2026-11-01 | Phase 1 | Branch `fix/phase1` (from `coop`, not merged into `coop` yet). All five PR heads were re-checked before merging: no new commits or review comments since the trial merge (#2899 `eefabc1e`, #2798 `029d320f`, #2809 `bb34919e`, #2902 `7efed983`, #2867 `ce7f689d`). Every step was built and tested on its own commit. | Each step: `dotnet build Nitrox.slnx` 0 errors (only the known DIMA001 + NU190x warnings), `dotnet test` all pass. Building needed `-m:1` (parallel builds hit file locks). `ThreadSafeList/SetTest.ReadAndWriteSimultaneous` failed once and passed 3/3 on rerun; it's a pre-existing flake. **No dual-client smoke test:** the S0 rig is still on the unmerged `fix/s0-test-rig` and hasn't had a first run yet. **Nothing in Phase 1 was verified in game.** |
| 2026-11-01 | S9 | Merged #2899 as is. No DI cycle: `WorldEntityManager` doesn't depend on `EscapePodManager`. | Build + test (256 pass). L3 `FreshWorldSpawnsInPod`: not run. |
| 2026-11-01 | S5a | Merged #2798 as is. | Build + test (256 pass). L1 `BaseLeakManager` test: not written (the fix is client-side MonoBehaviour code). L3 `BaseLeaksPersist`: not run. |
| 2026-11-01 | S8 | Merged #2809. Follow-up: `BatteryChildEntityHelper` clears its pending-battery table on `Multiplayer.OnAfterMultiplayerEnd`, the same hook `VirtualCyclops` uses. Didn't trim the comments, and didn't check the `GetPrefabChildren` duplicate-battery hypothesis. | Build + test (256 pass). L3 `EmptyToolNoDupe`: not run. |
| 2026-11-01 | S4 | Merged #2902, then #2867, then the fix in `LiveMixin_Kill_Patch`. Players return early: a `Player` component, `Player.main.liveMixin`, or a `RemotePlayerIdentifier`. For creatures (`CreatureDeath`), only #2867's new `broadcastKillOnDeath`/`passDamageDataOnDeath` case is skipped. **Deviation from the spec:** a full early return for creatures would also have dropped master's `destroyOnDeath` / `ShouldBroadcastDeath` path (e.g. the whitelisted Crash fish). #2902's `ReplayRemoteKill` skips those because it expects that `EntityDestroyed`. `GetComponent<CreatureDeath>()` assumes the component sits on the LiveMixin's own GameObject (`Kill` uses `BroadcastMessage`, which also reaches children): *[asset]*, unverified. Findings (Nitrox code): `Player.mainObject` carries the player's NitroxId (`PlayerInitialSyncProcessor`). Remote bodies carry the remote player's id and get their own `LiveMixin` (`RemotePlayer`). So unfixed #2867 could send `EntityDestroyed(playerId)`. IL: `LiveMixin.Kill` broadcasts `OnKill` for `passDamageDataOnDeath`/`broadcastKillOnDeath`. `Player.liveMixin` is a serialized field, so which GameObject holds it is *[asset]*; both checks are kept. Vehicles and the Cyclops already return earlier (`IsWhitelistedUpdateType`), so there's no double send for them. tornac1234's review question on #2867 (do these flags mean the object is destroyed?) is still open upstream. | Build + test (256 pass). L3 `CreatureDeathSyncs` and the player-death regression check: not run. |
| 2026-11-01 | S3 | New `StoryGoalCustomEventHandler_NotifyGoalComplete_Patch` (Prefix). Sets `gunDisabled = true` when `key` matches `gunDeactivate.key` (ordinal ignore-case). Verified in decompiled IL (game 83031): `NotifyGoalComplete(string)`; `gunDeactivate` is a `StoryGoal` with `key`; remote `StoryGoalExecuted` → `StoryGoal.Execute` → `StoryGoalManager.OnGoalComplete` (only for newly completed keys) → `customEventHandler.NotifyGoalComplete`. The method itself also compares against the literal `"Goal_Disable_Gun"`. Optional step 2 (close the partner's open terminal) and step 3 (gun animation) not done. | Build + test (258 pass, +2: target method exists, key comparison). L3 `GunDisableSyncs`: not run. |
| 2026-11-01 | S7 step 1 | `WorldEntityManager` now has an id → cell index. Registering in a new cell drops the old entry, and entries can be removed by id whatever the current record is (`StopTrackingEntity(NitroxId)`, `UnregisterWorldEntity(NitroxId)`, `SetWorldEntities` used by `WorldService` on load). `EntitySpawnedByClient`, `EntityReparented` (non-global-root entities), `PickupItem` and `TryDestroyEntity` remove entries by id. `GetEntities` skips and removes, with a warning, entries whose entity is gone or is no longer a cell entity. `GetEntities` does *not* check whether a record still lies in the same cell: children of moving global roots can legitimately drift. Steps 2–4 not started. | Build + test (270 pass, +12 in `WorldEntityCellTrackingTest`). With the processor changes reverted, 5 of them fail. L3 `NoFloatingLeftovers`: not run. |
| 2026-11-01 | S0.1, S0.5, S0.6 | Branch `fix/s0-test-rig`: `tools/dual-client.ps1` + instantlaunch fixes (second game, per-game Unity log), `SaveLoadRoundTrip` helper + 3 tests, `/report` + F4 bug bundle (client + server `report` command). #2761 assessed from code: probably fixed by #2864 | `dotnet build` + `dotnet test` (259 pass, 13 skipped). 3 dual-client runs that started the games (a 4th used the wrong syntax and started nothing): both joined every time, PASS; `/report` (both players) and F4 in game. #2761 **not** verified in game (mouse-look can't be automated) |
| 2026-11-01 | S0 merge | `fix/s0-test-rig` merged into `coop` on top of Phase 1. The only conflict was this Log table. | `dotnet build` + `dotnet test` on the merge (273 pass, 13 skipped). No dual-client run on the merged build yet, so Phase 1 is still not checked in game. |
| 2026-11-01 | Phase 1 smoke test | Dual-client run on merged `coop` (`962f7c51`, Debug, `-m:1`) with save `dual-client`. Run 1 started from an empty world. Both games were then closed, and the server saved the generated world when it hibernated (`EntityData.json` 10 MB). Run 2 restarted from that save with both players returning. | Both runs PASS (`-WaitForJoin`, both joined within about 30 s). Server log: no warnings or errors in either run, including no stale-entry warnings from the S7 `GetEntities` cleanup, and no batch respawn after the restart. Client logs: no exceptions. The only warnings are known startup noise plus two "Couldn't find an id" warnings. The Skyray warning appears in every pre-Phase-1 run too. The escape-pod Radio warning comes from `EscapePodMetadataProcessor` calling `pod.DamageRadio()` for a returning player; the Radio has no NitroxId, and Phase 1 doesn't touch that path. **Only joining and save/load were exercised.** None of the Phase 1 behaviour (kills, batteries, gun deactivation, leaks, pickups) was triggered in game. |
| 2026-11-02 | S0.4 dev bridge | Branch `fix/dev-bridge` (from `coop`). Debug-only (`#if DEBUG`) localhost TCP endpoint per game (named after the instant-launch player) and on the server; `tools/bridge.ps1` CLI; `bridge.ps1 diff` desync detector; `tools/scenarios/` with S3 and S8. Game commands: `state`, `teleport`, `look`, `console`, `chat`, `entity`, `find`, `get`/`set`/`call` (reflection, entity id or static path), `use` (`OnHandClick`), `screenshot`, `entities`. Server: any console command with its output, plus `entities` and `players`. `CommandService.ExecuteCommand` now returns the handler's task on the normal path too (before, callers such as `ServerCommandProcessor` couldn't await it). Decompiled game 83031 at `F:\nitrox\game-src\83031` (AGENTS.md §5.3). | `dotnet build Nitrox.slnx -m:1` (only NU190x/DIMA001 warnings), `dotnet test` 273 pass, 13 skipped. Release build (`Nitrox.Launcher -c Release -r win-x64`): no bridge types in any Nitrox DLL. Every command was used against two real games and the server (dual-client runs, save `dual-client` and fresh `bridge-scenario` worlds). |
| 2026-11-02 | S3 | L3 `GunDisableSyncs` (`tools/scenarios/S3-GunDisableSyncs.ps1`): Alice gets `Infection_Progress5` via `goal Story ...`, teleports into the terminal area (the terminal opens), uses the terminal through `OnHandClick`; the cinematic ends after about 15 s and calls `DisableGun`. | **PASS** on 3 runs (one by hand, two scripted, fresh world each): Bob's `gunDisabled` turns true within 2 s of Alice's. **Negative control:** with `StoryGoalCustomEventHandler_NotifyGoalComplete_Patch.cs` removed, the same scenario FAILS exactly as #2640 describes: Bob has `Goal_Disable_Gun` but `gunDisabled` stays false. Not covered: the `LaunchRocket` click (no rocket in a fresh world), optional steps 2-3. |
| 2026-11-02 | S8 | L3 `EmptyToolNoDupe` (`tools/scenarios/S8-EmptyToolNoDupe.ps1`): `item flashlight` → `EnergyMixin.Select(null)` (battery to inventory) → `Inventory.InternalDropItem` → Bob `use` (Pickupable.OnHandClick). | **PASS** on 3 runs (17 checks; a 4th run passed every S8 check but its final `diff` flagged a 0.01 battery-charge drift, which is why `diff` now treats numbers within 0.5 as equal): Bob's flashlight has no battery, server has 0 children under it, server battery count unchanged, `diff` clean for the flashlight and battery. **Negative control:** with #2809's four files reverted, it FAILS as #2668 describes: after Bob's pickup the flashlight has a new battery (new id, charge 100), the server stores it as an `InstalledBatteryEntity` and has 3 batteries instead of 2. The `GetPrefabChildren` duplicate-id hypothesis didn't show in this path (no duplicate child). Relog not exercised. |
| 2026-11-02 | Findings (diff) | First `bridge.ps1 diff` runs on a fresh world turned up three things to triage, none fixed: **(1)** escape pod metadata: in Alice's game `RadioRepaired` is true while the server and Bob have false (the radio isn't damaged in one player's game?). **(2)** Some nested `PrefabPlaceholderEntity` records (e.g. the `Bench` in `ExplorableWreck_KelpForest_17`, id `0ebe98e9-…`) have a bogus server `LocalPosition` (-782, 418, -1081 under a group at (67, -25, 394)), so the server puts them in a cell about 1.4 km away (-832, -1120, 320), while the game places them correctly. Possible source of S7-style ghost-cell entries; hidden from `diff` by a commented `$KnownNoise` entry. **(3)** Loose physics objects (ScrapMetal) end up about 30 m apart between the two games. | Seen in every fresh-world run. Not investigated further. |
| 2026-11-02 | S1 | Branch `fix/s1-s5b-cyclops-flood`. Merged #2881 at `ebf88434`, its newest head. The author's last comment says sear0M's fire-douse, `oldHPPercent` and overshield findings are addressed; the "two ids" and "killing blow" findings were declined. Conflict in the `EscapePodManager` constructor: kept #2899's `WorldEntityManager` and #2881's `IPacketSender`. Added `[ProtoInclude(92, typeof(CyclopsDamagePointMetadata))]`. Fixed `CyclopsDamagePointEntity.ToString`, which called itself `CyclopsFireEntity` (the server's `query` command prints it). LiveMixin: #2881 only touches `LiveMixin_AddHealth_Patch`, with a new `CyclopsDamagePoint` case before the `BaseCell` case. `LiveMixin_Kill_Patch` is untouched. Damage points (repaired via `AddHealth` → `OnRepair`) and fires (`Fire.Douse` sets health directly) never go through `Kill` (decompiled 83031). | `dotnet build` (only NU190x/DIMA001 warnings); `dotnet test` 281 pass. L1 `CyclopsDamagePointsAndFiresSurviveSaveAndLoad`. **L3 `S1-CyclopsDamagePersists.ps1`: PASS, 1 run, 48 checks.** The lock holder damages the Cyclops with `LiveMixin.TakeDamage` until a fire starts (2 damage points and 1 fire at 74 %). Both games and the server have the same point indexes and ids, the same fire and the same health. Bob welds a point (`LiveMixin.AddHealth`); it closes for Alice and the hull heals. After a save and a restart of the server and both games, the points, ids, fire and health are unchanged and the repaired point stays closed. **No in-game negative control** (coordinator rule): the cause is confirmed in code, and without #2881 the server stores no damage entities at all. Not covered: fire dousing, extinguisher FX, the intro escape-pod fire, a Cyclops destroyed by damage, latency. **Save format: one-way** (new entity types under the Cyclops; a build without them refuses the save). Back up the world first. |
| 2026-11-02 | S5a | No code change (#2798 is already in `coop`). | **L3 `S5-BaseLeaksPersist.ps1`: PASS, 1 run, 18 checks.** Alice builds a corridor with the scripted builder (`BaseHelpers.ps1`). The lock holder crushes the hull (`BaseHullStrength.totalStrength` < 0, then the game's own `CrushDamageUpdate`) until a cell is at 60 health. Bob and the server get the leak. After a restart, the server has the same leak id and both games still leak. Bob welds the leak; the server drops it and Alice sees it repaired. After a second restart, the hull is whole for both players and the server has no leak. **#2798's trigger was not reproduced:** neither game logged `Cell object not found`, so the cell object existed when the leak spawned. An in-game negative control would most likely pass even without #2798, so none was run (coordinator rule). Not covered: a base far from the joining player, many leaks, an L1 test for `BaseLeakManager` (a MonoBehaviour). |
| 2026-11-02 | S5b | Built from scratch; #2811 was only a reference. `BaseFloodMetadata` (grid size + `BaseFloodSim.cellWaterLevel`; an empty array means dry) on the base's `BuildEntity`, with `[ProtoInclude(93)]`. The extractor is on `Base`. Client `BaseFlooding`: only the holder of the base's simulation lock sends. Each frame it first checks a 2 s timer, so other frames cost one table lookup per base. It sends only when a cell's level changed by at least 0.01. It doesn't send during a building resync or before the server's levels are applied. Levels from the server are applied on spawn, rejoin and resync, deferred until the flood grid exists, and dropped if the grid size differs. The lock holder ignores later updates. `BuildingResyncProcessor`: one added line (apply the base's metadata after `SetupBase`). The first game run found an Autofac cycle (`BaseFlooding` → `Entities` → `EntityMetadataManager` → processor → `BaseFlooding`), so the client couldn't join. Fixed by sending through `IPacketSender`, and guarded by the new L1 test `ClientContainerResolvesAllPacketProcessors` (it fails on the cyclic version). | L1: `BaseFloodLevelsSurviveSaveAndLoad`, `BaseFloodLevelsTest` (5 tests), the container test. **L3 `S5-BaseFloodResync.ps1`: PASS, 1 run, 15 checks.** A crush leak floods the corridor to 1.0, then Bob welds it. 5 s later Alice and Bob are both at 0.89 and the server stores `BaseFloodMetadata`. After a save and restart, both players rejoin at 0.41 each instead of 0 (it drained during loading and the checks). **No in-game negative control** (cause confirmed: nothing stored the levels). Not covered: only a full restart was run, not one player relogging while the other stays; bases with several rooms or bulkheads; a base rebuilt between save and load (the levels are dropped and the base starts dry). **Save format: one-way** (new metadata type on bases), as for S1. |
| 2026-11-02 | Findings (diff) (1) | **Cause: the scenario rig, not Nitrox.** The Debug intro skip ends with `EscapePod.StopIntroCinematic` → `DamageRadio` (`LiveMixin.TakeDamage(80)`), and `DamageSystem.CalculateDamage` returns 0 while `NoDamageConsoleCommand` is on. `Start-ScenarioGames` turned that cheat on right after the join, so whichever game skipped its intro later kept a full-health radio. Fix: `Start-ScenarioGames` now waits until `uGUI.main.intro.showing` is false before turning on the cheats. | Fresh worlds in game: without cheats, both radios at 20. With the old timing, one radio at 100 (Bob in that run, Alice in earlier ones). With the fix, both at 20, and `diff` reports no escape-pod metadata mismatch. Findings (2) and (3) not investigated. |
| 2026-11-02 | S0.3 / L2 harness | Branch `fix/l2-server-harness`. `Nitrox.Test/Helper/Headless/`: `ServerHarness` runs the real server host in-process (free UDP port, temp save, `SaveAsync`/`RestartAsync`, DI access); `FakePlayer` does the real LiteNetLib join handshake with only `Nitrox.Model`. Server changes, no processor touched: `Program.CreateHostBuilder(..., interactive)` (tests leave out console input, launcher connection, dev bridge and the hosted status log, whose WAN lookup took about 6 s), save/log paths follow the server's own `--data-path`, pooled processor contexts no longer reused across servers in one process. Tests in `Nitrox.Test/Server/Headless/` (`TestCategory("L2")`): S7 step 1 in session, S7 pickup-then-store across restart, S9 join payload, S8 tool battery count across restart. **Finding:** the S7 cleanup is undone by a restart for items still recorded as `WorldEntity` (S7 plan item 5); that test is `[Ignore]`d. | `dotnet build Nitrox.slnx -m:1` (no new warnings), `dotnet test` 277 pass, 14 skipped (13 Linux-only + the ignored one), 11 s; `--filter TestCategory=L2` 4 pass, 1 skipped, about 6 s. Server start 0.5–0.6 s (first in a run about 1.2 s), restart about 1 s. **Negative control:** with the S7 step-1 processor lines reverted, the in-session S7 L2 test fails (the item comes back as an entry of its old cell), as do the 5 L1 tests. No game started. |
| 2026-11-02 | S2 | Branch `fix/s2-s10-equipment-maproom`. **Root cause A is already fixed upstream:** `Pickupable_OnDestroy_Patch` (#2322, June 2025) skips `Pickupable.OnDestroy` while `BuildingHandler.Resyncing`, which spans `ClearBaseChildren` and the frame wait, so step 1 was not built. **Root cause B:** `EntityDestroyedProcessor` already wraps `DestroyPickupable`/`DestroyObject` in the suppressor; only `Entities.DestroyObject` from `CleanupExistingEntities` (force respawn) was open, now suppressed (step 2). **Root cause C (built):** `RestoreMapRoom` applies the room's metadata and replaces/spawns its `InventoryItemEntity` children (a resync keeps the room, so existing items are cleaned up first; without that a resync doubled the upgrades locally, found in game). **Cameras (built):** `MapRoomCameraDocking_Start_Patch` sets `deserialized`; docked drones are spawned by `MapRoomCameras` from `MapRoomMetadata.DockedCameraIds`, or with ids room id +1/+2 for a room without metadata (new, or saved before this). Taking a drone (`MapRoomCamera.OnPickedUp`) or docking one updates the metadata. Remote clients now give a scanner room built as a new base the builder's id (`BuildingHandler.BuildBase`; before, the partner's room had no id). **Save format:** additive only (`MapRoomMetadata`, see S10); existing rooms get two drones once, with fixed ids. Bridge: `call` resolves `InventoryItem`/`Equipment`/`ItemsContainer` arguments; scenarios in `tools/scenarios/` with `BaseEquipmentHelpers.ps1` (building through `Builder`/`Constructable`, docked Seamoth). | `dotnet test` 291 pass, 14 skipped. L1: `ScannerRoomStateSurvivesSaveAndLoad`, `MapRoomCamerasTest`. L2 (`BaseEquipmentAndScannerRoomTest`): charger batteries survive a resync request, an unequip and a restart; scanner room children and metadata survive a restart and reach a late joiner (passes on the old server too: the server half was never broken). **L3, one PASS each:** `S2-MapRoomUpgradesPersist` (38 checks: 2 upgrades and exactly 1 docked drone after a resync and after a restart + rejoin, taken drone still in inventory), `S2-BaseEquipmentSurvivesResync` (all 40 functional checks pass: resync outside and inside, Alice logging out, restart; its final `diff` flagged the docked Seamoth's parent and stale `LightsOn`, unrelated, so the script now checks only the equipment), `S2-UnequipEcho` (22). **Negative control (game):** with the child spawning removed from `RestoreMapRoom`, `S2-MapRoomUpgradesPersist` FAILS as #2696 describes: after the restart both games show 0 upgrades while the server has 2. **Not reproduced:** module loss on resync (#2259, docked Seamoth modules + power cell), the echo, and "batteries gone after a plain logout": `IngameMenu.QuitGame` → `Application.Quit`, and Nitrox disconnects in `uGUI.OnApplicationQuit` before objects are destroyed; the server kept everything. **Not covered:** base chargers and reactors in game (placing a wall module inside a base through the bridge failed: teleporting doesn't set `currentSub`, and setting it made the player fall through the floor; they use the same `Equipment` path as the Seamoth modules), the camera negative control (cause confirmed in IL), drones re-docked after being dropped (metadata updates, but the dropped world entity also stays on the server), stalkers carrying a docked drone off (vanilla `OnShinyPickUp`, only on the simulating player, not synced). |
| 2026-11-02 | S10 steps 2–4 | Same branch. **Shared scan target:** `MapRoomMetadata { TypeToScan, DockedCameraIds }` (`ProtoInclude` 94) with extractor/processor; `uGUI_MapRoomScanner.OnStartScan`/`OnCancelScan` postfixes broadcast it. Found in game: a room is unpowered for a moment after each load, and `uGUI_MapRoomScanner.OnDisable` then cancels the scan, so every join reset it; that cancel is skipped in multiplayer (the cancel button still cancels for everyone). **Cameras:** step 3 as in S2. **Ghost pings:** `ResourceTrackerHelper` unregisters an object's `ResourceTracker`s before a remote destroy or force respawn, and removes the id from `ResourceTrackerDatabase` when the object isn't loaded (verified in game: `ResourceTracker.uniqueId` is the NitroxId, so the "captured before Nitrox sets the id" hypothesis doesn't hold for batch outcrops). The server sends `EntityDestroyed` to every other player, not only those who see the cell (it can't tell which prefabs carry a `ResourceTracker`); the client's "could not find entity" is now Debug. Camera piloting (#1425) out of scope. | L1 `EntityDestroyedPacketProcessorTest` and L2 `DestroyedOutcrop_ReachesPartnerWithoutTheCellLoaded`: both FAIL on the previous server processor. L2 scan target/metadata test (see S2). **L3, one PASS each** (run with `-NoLaunch` on the S2 games): `S10-MapRoomScanShared` (11 checks: Bob scans the same resource and lists the same 23 nodes, server stores it, still scanned by both after a restart + rejoin, Bob's cancel stops Alice's), `S10-MapRoomPingsClear` (11 checks: an outcrop Bob breaks leaves Alice's database and room, loaded and unloaded). The run before the `OnDisable` fix failed exactly there (scan `None` after the restart, server still `LimestoneChunk`). No in-game negative control for the client unregister (confirmed in IL: `ResourceTracker` has no `OnDestroy`). **Not covered:** scanner HUD blips, resources picked up by the partner in unloaded cells (same `CleanupExistingEntities` path, not run), power-dependent scanning. |
| 2026-11-02 | S7 step 2 | Branch `fix/s7-containers`. **Producer = holder of the base's simulation lock** (`NitroxClient/GameLogic/Bases/BaseModuleSimulation.cs`, same convention as `Trashcan_Update_Patch`). Bases are global roots, so the server already grants it (first joiner via `AssignGlobalRootEntitiesAndGetData`, builder via `TryClaimBuildPieceAsync`) and hands it over on disconnect (`CalculateSimulationChangesFromPlayerDisconnect`; every player can see a global root). `FiltrationMachine_Spawn_Patch`: other games skip `Spawn` (timers and power draw keep running); the producer's item is announced once as `EntitySpawnedByClient(InventoryItemEntity, parent = machine, no lock)` instead of `PickupItem` + `EntityReparented` (`Items.MachineProducingCount`, `Items.ProducedInContainer`). `BaseBioReactor_ProducePower_Patch`: other games return the requested power without burning (base power isn't synced, so the partner's base stays powered); the producer sends `EntityDestroyed` per burned item (transpiler replaces the `Object.Destroy` call). Read in decompiled 83031: `FiltrationMachine.Spawn/UpdateFiltering/TryFilter*`, `BaseBioReactor.Update/ProducePower`, `ItemsContainer.UnsafeAdd/HasRoomFor`. | Build + test (294 pass, 13 skipped). L2 `MachineItemsTest` (server side of both packets, across a restart). **L3 in game, one PASS each** on the new fixture `tools/fixtures/s7-machine-base` (a room with 2 filtration machines and a bioreactor, built through the bridge): `S7-FiltrationNoOverflow` (37 checks: 2 + 2 per machine on the server and in both games, never above 2 while running, after looting, lock handed over when the producer quits and the other game refills, after a restart) and `S7-BioreactorSync` (31 checks: only what fits goes in, 4 eggs burned by the producer are gone on the server and in both games, 1 egg after a restart, the burned ones don't come back). **No in-game negative control** (rig time; the causes are confirmed by code reading, not by a failing test). Not covered: a player rejoining without a server restart (quitting to the menu ends an instant-launched game), a base whose lock nobody holds. |
| 2026-11-02 | S7 step 3 | `ItemContainers.AddFromRemote`, used by all three mirror paths (`EntityReparentedProcessor`, `InventoryItemEntitySpawner`, `ItemContainers.AddItem`). **The planned extra `RemoveItem` isn't needed:** `new InventoryItem(pickupable)` → `Pickupable.SetInventoryItem` already force-removes the item from its old container (83031). That removal runs the old container's listeners, though, and `Equipment_RemoveItem_Patch` then sends `EntityDestroyed` for an item leaving a charger or module slot (an echo that deletes the item on the server; possibly an S2 cause). So every packet an add or removal can send is now suppressed while mirroring. A full target container logs a warning; the add still happens (the server already accepted it). | Build + test. In game (`S7-NoFloatingLeftovers`): Bob's 8 items moved into the escape pod locker show up only in the locker, in both games and on the server. The full-container warning and the equipment echo were not triggered in game. |
| 2026-11-02 | S7 step 4 (#2047) | **Stale.** Not reproduced: in `S7-NoFloatingLeftovers` both players opened and closed the escape pod locker 6 times, then again after a restart; the content stayed `Copper=4, Titanium=4` on the server and in both games. The "storage version" text from the report isn't in the 83031 source (`StorageContainer.CleanUpDuplicatedStorage` shows no message). | L3 `S7-NoFloatingLeftovers` PASS once (60 checks; also: no moved item outside a container after Alice quit and everything restarted, no stale-cell warning in the server log). Wall lockers weren't tested (placing one through the bridge failed); the pod locker is a `StorageContainer` too. |
| 2026-11-02 | S7 item 5 + diff finding (2) | **Item 5:** `WorldEntityManager.SetWorldEntities` (save load) now registers only records that are in a cell during a session (`BelongsInCell`: top level or inside a hierarchy of cell entities; not under a container, inventory or global root). `GhostCellEntryTest` restart case un-ignored. **Finding (2) has a different cause:** some prefab groups (e.g. `34d3f7a1-…` in the KelpForest wrecks) put placeholders under an intermediate object. The game spawns them under that parent; the server parented them straight to the group, so their position and cell were about 1.4 km off. The prefab cache now stores each placeholder's parent transform relative to the group root (whole `m_Father` chain, matrix-composed; cache v5 under a new file name so builds on one PC don't rebuild each other's cache), and `BatchEntitySpawner` (at creation, before the entity's own children) and `WorldService` (on load) link through it. Stored local transforms are unchanged: **no save-format or protocol change**, existing saves get the right cells on load. The placeholder `$KnownNoise` entry is removed. | L1 `PlaceholderTransformsTest` (3), `WorldEntityCellTrackingTest` +1; L2 `PlaceholderCellTest` (real wreck batch, before and after a restart). **Negative controls:** without the load filter `GhostCellEntryTest` fails; without the spawn link `PlaceholderCellTest` fails (Techlight 1398 m off), without the load link it fails after the restart (StarshipCargoCrate 1396 m off). In game: the Bench `0ebe98e9-…` is at (62.4, -39.0, 382.7) on the server and (62.443, -38.983, 382.709) in both games. Still in `diff`: one placeholder 1.6 m off with a different parent (`049368f2-…`), not investigated. Entity-slot placeholders still use the old one-level offset. |
| 2026-11-02 | S6 | Branch `fix/s6-swimming`. **Code:** `Player_SetCurrentSub_Patch` broadcasts from a Postfix, only when `currentSub` really changed. New `EnterExitHelper_Enter_Patch` forces the sub when a hatch entry didn't set it; when `Enter` runs during a cinematic it waits for the cinematic to end instead of skipping (IL: `PlayerCinematicController.OnPlayerCinematicModeEnd` sends the end message *before* `EndCinematicMode` when an end transform is used, so "skip while `cinematicModeActive`" would skip exactly that case). `SubRoot_OnPlayerExited_Patch` logs every non-base exit (distance to origin, cinematic, vehicle, stack trace, debug level). `PlayerTeleported` carries `InPrecursor` (warp: the target's, `back`: the stored one, `tp`: false), the client applies it after `OnPlayerPositionCheat`; server `Player.Teleport` updates `InPrecursor` and stores the origin's `SubRootId`/`InPrecursor` for `back` (it stored the *destination's* sub). `PlayerPositionInitialSyncProcessor` sets `InPrecursor` again after the world loaded; `PrecursorTracker` sends `InPrecursor` and `DisplaySurfaceWater` once at start. `CyclopsTriggerFilter` + Prefixes on `PrecursorDoorMotorModeSetter`, `PrecursorMoonPoolTrigger` (enter/exit), `DisableWaterRenderingVolume`, `RoomLinks`, `PlayerSoundTrigger` (enter/exit): skip colliders inside a Cyclops that aren't the local player's own (for the door setter this also skips the exosuit branch, only relevant for an exosuit docked in a Cyclops). `CyclopsPawn` drive-by: pawn layer index 19 instead of `1 << (1 << 19)` = layer 1 (TransparentFX). Dev bridge: `find:<Type>#<GameObject name>` targets. **Asset facts (read in game):** the Cyclops `EntranceHatch` calls `EnterExitHelper.CinematicEnter` from `onCinematicStart` (forced, so `CanChangeSub` can't reject a hatch entry); `InternalDiveHatch` calls `CinematicExit` from `onCinematicEnd`. `SubRoot.IsUnderwater` is always false for a Cyclops (IL), so swimming inside one needs `currentSub == null`. **Which root cause fires:** (1) *Cyclops, `currentSub` lost:* not reproduced. 50 hatch cycles (45 hatch, 5 Seamoth dock/undock) with Bob inside and the sub moving: 0 problems, 51 exit traces all from `EnterExitHelper.Exit` (46) or `OnUndockingComplete` (5), 0 heal warnings. #2712's own estimate is 1 in 25 entries, so the hatch path is unlikely to be the cause on its own; the exit logging is there to catch it in the playthrough. (2) *Triggers through the Cyclops parenting:* **confirmed** for Cyclops child colliders without their own PrefabIdentifier (the docking bay's): fed to the QEP moon pool trigger and a ForceWalk door trigger in Alice's game, they gave her the moon pool's water plane and `precursorOutOfWater` true while she stood in the Cyclops. Not via a remote body (it resolves to its own entity root), contrary to the spec's guess. (3) *Warp into a dry precursor room:* **confirmed** (`warp Bob Alice`, Alice behind the PCF main door: Bob Dive mode, underwater, in the air). (4) *#2306 rejoin:* **not reproduced** on coop (rejoin inside the PCF moon pool volume and behind the main door: both walk), so the restore-after-load and tracker changes are unproven defensive fixes. | `dotnet build` (only NU190x/DIMA001 warnings), `dotnet test` 289 pass, 14 skipped (+3 L1 `PlayerTeleportTest`, +1 L2 `PrecursorWarpTest`; both fail with the server half reverted). **L3 in game (1 PASS each, merged build):** `S6-InteriorStateHolds` (50 cycles, 14 checks), `S6-PrecursorRejoin` (30 checks: walk in, warp, `/back` + `/warp`, both relog, Cyclops colliders on precursor triggers, pawn on Player layer and grounded). **Negative controls (client fixes reverted, server kept):** `S6-PrecursorRejoin` FAILS at "after the warp" and "after /warp" (Bob Dive, underwater), relog still passes; Cyclops part FAILS 3 checks (docking bay collider → water plane + `precursorOutOfWater` true); with the fix restored the Cyclops part PASSES again (15 checks, `-CyclopsOnly`). Interior: no negative control possible (no repro). All patches applied without errors (no Harmony/patch errors in the client logs of these runs). **Not verified:** a Cyclops simulated by the *other* player while entering (Alice spawned it, so she held its lock in every cycle; the network-driven case is the most plausible untested path for cause 1), the `EnterExitHelper` heal (never fired), real walking through triggers (moves use `SetPosition` + the trigger's own `OnTriggerEnter/Exit`; `SetPosition` alone fires no triggers), the hull touching a trigger by physics, rejoin inside a Cyclops, `RoomLinks`/`PlayerSoundTrigger`/`DisableWaterRenderingVolume` effects, real pawn walking (only grounded checked). |
| 2026-11-02 | S4 | No code change. L3 `S4-CreatureDeathSyncs.ps1`: Peeper and Stalker spawned by Alice (she holds the lock), killed by Bob with `LiveMixin.TakeDamage(10000)` (no-damage cheat off for that call: `DamageSystem.CalculateDamage` zeroes all damage, creatures included, while it's on); acid mushroom (`destroyOnDeath` false, `broadcastKillOnDeath` true, so this is #2867's path) damaged to death by Bob; Alice killed with `Player.main.liveMixin.Kill()`. | **PASS, 1 run, 23 checks** (merged build, `-NoLaunch` on the S6 world): corpses (`IsAlive` false) in both games and still dead 5 s later, server entity gone for both creatures; mushroom gone in both games and on the server; Alice's PlayerEntity still on the server while dead and after respawn, Bob has her body within 5 m of her respawn point. Not covered: knife/Prawn-drill hits (damage called directly), heat kills, respawners. |
| 2026-11-02 | S9 | No code change. L3 `S9-FreshWorldSpawnsInPod.ps1` (new save `s9-fresh`); `ScenarioHelpers` gained `Get-LogMarks`/`Get-LogTextSince` (only the log text written during the run). | **PASS, 1 run, 19 checks:** both players have `currentEscapePod` and `Player.escapePod` true, 2.1 m from the pod, right after joining and 10 s later; the server has 1 pod; no `OptionalEmptyException` or "Game object required from id" in the run's part of `game[Alice/Bob]`, `Player-Alice/Bob.log` and the server log. |
| 2026-11-02 | S11 | Not a game bug. Cause: culture-formatted numbers (`-53,74`) in scenario scripts, accepted by the dev bridge as thousands-grouped, teleported players out of the world and the game reset them to random surface spots. Bridge now parses with `NumberStyles.Float`; `ScenarioHelpers.ps1` sets invariant culture. New L2 `PlayerPositionPersistenceTest`, L3 `S11-QuitKeepsPosition.ps1`. | L2 pass. L3 PASS (6 checks, 1 run after the fix); before the fix, the same run stored Alice ~570 m away and a sampling run showed the out-of-world teleport and reset. |
| 2026-11-02 | S12 | `InfectionStory.Reconcile` applies the game's infection rules for completed `Infection_Progress1-5` goals in `JoiningManager.SendInitialSyncAsync`. | L1 `InfectionStoryTest` (6), L2 `OfflineInfectionTest` pass; negative control (fix removed) fails with infection 1.0. Not run in game. |
| 2026-11-02 | S14 | Branch `fix/s14-creature-aggro`. New packet `CreatureAttackedPlayer` + server/client processors. For creatures outside `AI.syncedCreatureWhitelist`, the simulating game bites other players' bodies (`MeleeAttack_CanDealDamageTo_Patch` Prefix) and sends the damage (`LiveMixin_TakeDamage_Patch`); other games don't bite their own player with a creature they don't simulate; crash fish explosions are relayed too (`Crash_Detonate_Patch`); `AggressiveWhenSeePlayer` prefers the nearest player, local or remote. Leviathans unchanged. Read in decompiled 83031: `AggressiveWhenSeeTarget`, `AggressiveWhenSeePlayer`, `AttackLastTarget`, `MeleeAttack` (+ Reaper/Crabsnake/Shocker/Warper/SeaDragon subclasses), `LastTarget`, `Creature`, `EcoTarget`/`EcoRegionManager`, `Crash`, `ProtectCrashHome`, `DamageSystem`, `LiveMixin.TakeDamage`, `OnTouch`, `Player.CanBeAttacked`, `BehaviourLOD` (movement only, not AI). Asset values read in game: each creature's aggression scans, bite values (see S14). | `dotnet build Nitrox.slnx -m:1` (no new warnings), `dotnet test` 314 pass, 13 skipped (+2 L2 `CreatureAttackRoutingTest`, both fail without the lock check). **L3 `S14-CreatureAggro.ps1`: PASS, 65 checks** (11 cases, 9 natural bites, 2 forced contacts). **In-game negative control** (client patches reverted): 7 of 35 checks fail; the partner gets no damage even from a forced contact, and the victim's own game bites in the double-bite case. Follow-up commit (no bite through a vehicle hull, `Creature_IsFriendlyTo_Patch`): `dotnet test` 314 pass, and S14 re-run in game with stalker A→B, B→A, double-bite and crash fish: **PASS, 24 checks**. Not run: Crabsnake, Ampeel, Warper, Mesmer, Lava lizard, River prowler, Crabsquid, vehicles, containment-born creatures, latency. |
| 2026-11-02 | S13 | Branch `fix/s13-cyclops-movement`. New bridge commands `record` (per-frame tracks) and `input move` (held game input), `S13Helpers.ps1` (track comparison) and L3 `S13-CyclopsMovement.ps1`. Fixes: #2379 (`ToggleCyclopsMotor` no longer enables the controller during cinematics; the local pawn follows the player while not in control), replication latency excludes the local wait between packet processings (`Multiplayer.PacketWaitBound`), helm hand-over keeps the sub's pose and velocity (`MovementReplicator.HandOverMotion`, `NitroxCyclops.SetReceiving` zeroes leftover velocity), a passenger rejoins inside the sub that moved on (`JoiningManager`, vehicles only), `MaintainPawns` skips dead pawns (#2372, defensive). Not reproduced: passenger sliding or falling through, docked-Seamoth drift, physics fighting the replicator (outside hand-overs), #2832 FPS. | L2 `CyclopsMovementTest` (3; the rejoin test fails without the fix). `dotnet build` (only NU190x/DIMA001 warnings), `dotnet test` 315 pass, 13 skipped. **L3: PASS, run 5, 63 checks.** Before/after: #2379 partner view error 2.66 m -> 0.14 m; one 300 ms frame raised `MaxAllowedLatency` 0.077 -> 0.309 s for 15+ s (lag 498 ms, 3.6-4.2 m behind at 7 m/s, 0.98 m skip when lowered) -> stays 0.08 s, lag 208 ms; hand-over of a moving sub: new pilot 5.4 -> 0.05 m/s and 1.9 m snap back for the old one -> 6.95 -> 5.97 m/s and 0.003 m; rejoin after the sub moved 92 m: inside. Run 5 was on `eb0a7033`; two defensive lines in `HandOverMotion` came after it and weren't run in game (the snapshot age is clamped at 0 because two PCs' clocks can differ by more than the latency; the replicator disables itself so its own `Update` can't put the delayed pose back before `Destroy`). Not verified: hatch use at speed, a crashing partner (5-min Debug timeout), latency/loss, two-PC clock skew, Seamoth/Prawn hand-overs, a long frame on the *pilot's* game, the hull pushing a swimming player. |
| 2026-11-02 | Suite run (partial) | `tools/run-suite.ps1` on merged `coop` @ `41c4ab03` (S1–S14 all merged). Stopped on request after the first scenario. | **S6-InteriorStateHolds PASS (14 checks, 50 hatch cycles)**, i.e. S13's controller change didn't break hatch entry. The other 19 scenarios were **not run** on the merged build. |
| 2026-11-02 | Tooling: windowless games, parallel rigs | `dual-client.ps1 -Windowless` (Unity `-batchmode`, started without the launcher; `$env:NITROX_WINDOWLESS` reaches scenario restarts, `run-suite.ps1 -Windowless`) and `-Rig 1..9` (port 11000+n, `--data-path` data folder, own game folder of junctions + 270 MB copies; `tools/rig.ps1`, per-rig `game-lock.ps1`, `bridge.ps1 -Rig`). Instant launch takes `--instantlaunch-port`. Debug-only game changes for batch mode: `BehaviourLOD_CheckVisibility_Patch` (camera-frustum visibility, since `Renderer.isVisible` is always false), sound muted, bridge `screenshot` renders the main camera. `-Stop` waits and stops only the recorded processes; scenario helpers no longer wait for every Subnautica process to exit. | Measured: CPU 0.35–0.4 cores vs 1.5, GPU 0.3 % vs 9 %, RAM and VRAM unchanged (`-nographics` ignored), so RAM fits one two-player rig on the dev PC. S3 PASS windowless on rig 1; rigs 1 and 2 ran at once; LOD patch checked on creatures; screenshot checked; `dotnet build` clean, `dotnet test` 317 pass, 13 skipped. **S13 windowless: 3 runs, 2–5 of 63 path checks fail** when the observing game drops to 9–25 fps for seconds; not compared with a windowed S13 on the merged build, so S13 stays windowed. Other scenarios not run windowless. Details: TESTING.md "Windowless games and parallel rigs". |
| 2026-11-02 | S15 (new) | From COOP_FEATURES_SPEC D4's probe: creature attacks other than a bite (Crabsquid EMP, Mesmer hypnosis, lava rock and warp ball, Bleeder, Crabsnake grab) reach only the simulating player. Items with causes and fix ideas, no code. The vehicle bite gap D4 found is fixed in D4 (`feat/1-d4-threat-parity`) | L3 `D4-ThreatParity.ps1` windowless (EMP, Mesmer, Bleeder, Crabsnake in game; ranged attacks from code) |
| 2026-11-02 | S6 (suite, windowless) | Branch `fix/s6-docking-suite`. The wave-1 suite's S6 failure (Seamoth docked 1 of 5 times, windowless, `coop` @ `75b83cc8`) is a **windowless difference, not a regression**: the Cyclops bay needs its door animator in the state `opened` (`requiresAnimationStateForDocking`, read in game), and `PlayerCinematicController.EndCinematicMode` leaves it on `CullCompletely`, which freezes the state machine in batch mode (nothing renders), so after the first dock/undock cinematic it stayed in the launch state. New Debug, batch-mode-only `PlayerCinematicController_EndCinematicMode_Patch` sets `AlwaysAnimate` instead. S6 now waits for the doors to open and prints the bay's state (animator, docked/nearby vehicle, lock) when a docking try fails. No code from the wave-1 merges sets animator culling. | Before the fix, on `coop` @ `c1bf740c` windowless (`-Cycles 3 -DockEvery 1`): dock 1 docked, dock 2 failed 3 tries with the bay animator `CullCompletely` in the launch state; on those same games, switching it to `AlwaysAnimate` through the bridge took it to `opened` and the next try docked. After the fix: **S6-InteriorStateHolds PASS windowless (14 checks, 45 hatch cycles, 5 of 5 docks and undocks)**, no errors in Alice's Nitrox client log during the run. `dotnet build` clean, `dotnet test` 387 pass, 13 skipped. Not verified: S6 windowed on this build; the partner's cinematics (`RemotePlayerCinematicController` also ends on `CullCompletely`, so Bob docking after Alice undocked may still fail windowless); other cinematic-gated paths (moon pool). |
| 2026-11-02 | S16 (new) | Branch `fix/s16-leviathan-sync`. Probe of "leviathans aren't synced": L3 `S16-LeviathanSync.ps1` (natural Reaper, Lost River ghost, Reefback; bridge `record` now also tracks `active`, `remote`, `lod`). **Fixed:** a creature that swims out of its simulating player's loaded cells now goes to a player who has its cell loaded (`EntitySimulation.TryHandOverFromBlindOwner` from `EntityTransformUpdatesProcessor`, and a takeover when a player loads its cell); before, the simulator kept it, even 780 m away as an out-of-cell entity. **Measured, planned as S16b–f:** the partner's copy drifts up to 5 m and then snaps 5–17 m (packets only on `SplineFollowing.GoTo`, correction only beyond 5 m); a late arrival spawns a Reaper up to 34 m off (stale server record); void ghosts are per game (#2461). `CreateFullEntityCache` changes none of this | L2 `CreatureLeavesSimulatorTest` (4; two fail on `coop`, the out-of-cell one fails with "can see" instead of "has the cell"); L3 windowless: 3 baseline + 4 fixed runs, case 5 lock kept 750–780 m away before, moved at 556–579 m after; `dotnet test` 390 of 391 pass in each of two runs, 13 skipped (the failure was a known flake each time: `DroppedOutOfSightTest`, also flaky on `coop`, then `ReadAndWriteSimultaneous`). Not run: rejoin, chase, Sea Dragon, asleep-cell freeze in game |
| 2026-11-03 | S16b/S16c | Branch `fix/s16bc-creature-replication` (on `fix/s16-leviathan-sync`). New unreliable packet `CreatureMovements` (pose, velocity, angular velocity, sender time; ≤ 5 per packet) sent by `EntityPositionBroadcaster` at `CreatureMovementPolicy`'s rate (leviathans near a partner 0.1 s, other creatures 0.2/0.5 s, nobody near 2 s); server `CreatureMovementsProcessor` keeps the record and relays to players who see it; the watching game's `RemotelyControlled` dead-reckons the copy (velocity + error/0.25 s, physics clock from the frame's start, `Locomotion`/`WorldForces` off meanwhile). Removed: `SplineTransformUpdate` and `SplineFollowing_GoTo_Patch`. Scenario: snap = step beyond the original's movement, max error outside long frames, forced 350 ms frame, send counters. | L1 `CreatureMovementPolicyTest` (8), L2 `CreatureMovementsTest` (2) + `CreatureLeavesSimulatorTest` on the new packet; 5 of 6 fail without the server processor. `dotnet test` 400 of 401 pass, 13 skipped (the failure: known flake `ReadAndWriteSimultaneous`). **L3 windowless, Reaper:** mean error 2.6–4.3 m -> 0.32–0.51 m, snaps up to 16.6 m -> none (largest step beyond the original 0.9 m), late-arrival spawn up to 34 m -> 0.6–1.9 m; final run 18 of 19 `-Strict` checks (`ba` max error 5.09 m for 1 s, the copy held 4 m above the original, probably by terrain the far simulating game lacks). **Reefback:** PASS, 0.005–0.05 m mean, spawn 0.1–0.3 m. Upload 2–5 KB/s with 41–216 moving entities simulated. Two clock bugs found and fixed in game (overshoot after a long frame; age of a packet handled mid-hitch), and an NRE for poses reaching an inactive copy (`Awake` not yet run), which had aborted the rest of those packets. **S14 PASS (65), D4 PASS (95)** on the final build (an earlier S14 run, with the NRE, failed 4 checks: it picked up the previous case's stalker, and a crash fish went for a stalker). Not verified: latency/loss, two PCs, `-Chase`, walkers, containment, windowed |
| 2026-11-03 | S15d | Branch `feat/4-s15d-bleeder-attach`. A bleeder simulated by one game latches onto the partner: the body's own (copied) `BleederAttachTarget` takes the touch on its trigger, the suck carries the bleeder as dealer through S14's `CreatureAttackedPlayer`, it lets go when the body is inside, in a vehicle or downed. New `BleederAttachChanged` mirrors the attach on the other games' copies (the latched player's arms fight it, hits kill it for both; a detach of that copy goes back). Fixed the (H): a copy touched in the partner's game marked their attach target occupied for good. README fix table row | L3 windowless `S15d-BleederOnPartner.ps1` PASS (52 checks); negative control 21 of 52 FAIL (on the scenario's first revision; the latch-target check tightened after it only adds failures). Full test suite green (507). No L2 (server only relays). Windowed look, lock hand-over while attached, cannons, base entry: not run |
| 2026-11-03 | S17 (new) | Branch `feat/4-g3c-cure` (COOP_FEATURES_SPEC G3c): the partner's Sea Emperor babies never visited their mother, so the partner got no cure ball; and teleported babies stayed on the server. Fixed: `SeaEmperorBaby_Start_Patch` skips only babies in an egg, `SeaEmperorBabies` gives copies their egg's id and holds them hidden during the local hatching, `SeaEmperorBabyCinematicController_SetCinematicMode_Patch`, `SeaEmperorBaby_Teleport_Patch` | Windowless `G3c-CureTogether.ps1` PASS (33, only the simulating game driven): on the partner's game ids match, the copies are hidden during the hatching and swim when the simulating game's babies leave their eggs, play the visit by their own animation and end it when those babies leave, the visit starts, all five drop enzymes, one burps, the teleported babies are gone from the partner's game and the server; negative control 7 of 17 fail. One windowed run (before the copies followed the simulating game) failed 11 of 21: the partner faced away, his culled animators never ended the hatching, his copies were teleported away before their visit; the sync negative control reproduces it windowless (7 of 20 fail). Windowed re-check not run |
| 2026-11-03 | S17 | Windowed re-check on the merged build (with MULTINAUGHTICA M2, whose own baby fix was folded into this one): `G3c-CureTogether.ps1 -Natural` PASS, 33 checks |
| 2026-11-03 | S15d | With MULTINAUGHTICA_SPEC M5 merged: the latched player's hits are applied in the simulating game, whose `FleeOnDamage` (threshold 4; a punch does 3) makes the bleeder let go after two punches with 4 of 10 health, as in the game, where before M5 the copy took every hit and died. `S15d-BleederOnPartner.ps1` checks the knock-off and the same health in both games | L3 windowless PASS (53 checks) on `multinaughtica` @ `797dad49` |
| 2026-12-06 | S18 (new) | Branch `fix/crush-alarm-occupant`. Playtest report: the crush-depth alarm played for both players. `VehicleAudience.IsLocalPlayerAboard` (pilot of that Seamoth/Prawn, aboard that Cyclops); `VoiceNotification_Play_CrushDepth_Patch` plays a `DepthAlarms.crushDepthNotification` only for a player aboard; `CrushDamage_CrushDamageUpdate_Patch` (transpiler) plays the crush creak only for a player aboard and no longer relays it. Damage unchanged. No double damage (measured, see S18) | L3 windowless `S18-CrushAlarmOccupant.ps1`: **PASS, 59 checks** (fresh world): the alarm sound and subtitle only in the pilot's game (Seamoth with the partner 1.4 km away and 5 m away, the partner as pilot, Prawn) or the crew's (Cyclops: one aboard, then both); none for an empty Seamoth; one creak per crush (3–4 in 10 s) for the pilot, none in the other game; 20 HP per 3 s (Prawn 10) in both games, also empty. **Negative control** on `coop` (`-NoLaunch` on a probe world): FAIL, 27 of 59 (the partner got the alarm and subtitle, every game two creaks per crush; hull single rate); its Cyclops sound counts were void (a second Cyclops spawned into the probe's and flooded the sound buffer with impacts), its subtitle checks failed as expected. `dotnet test`: 789 pass, 13 skipped. Not heard with sound |
| 2026-12-06 | S13b (new) | Branch `fix/cyclops-walking`. The players reported walking in the Cyclops as a low frame rate and sticky. `CyclopsMotor` ran on the physics tick (non-kinematic body, `PlayerController.FixedUpdate`); now kinematic and every frame, the pawn copied right after the move, `Player.wantInterpolate` untouched. New windowed `S13b-CyclopsWalkSmooth.ps1` + `S13Analysis.Walk/StillFrames`. | Windowed S13b: stalled frames 57 % (parked walk) and 39–56 % (walking in the moving sub) -> 0 % in every case; speed, time to speed, stop distance equal to a base room before and after; PASS 23 checks. `dotnet test` 788 pass. S6 PASS (14), T4 PASS (56) windowless; S13 windowed 59/60 (the rejoin didn't run: driver crash at Bob's restart; then not enough RAM free for a rerun). |
| 2026-12-06 | S19 (new) | Branch `fix/vehicle-sound-audience` (on `fix/crush-alarm-occupant`). Probe of vehicle and sub sounds reaching an uninvolved player: 30 actions, one offender (#2549: the Cyclops bay's 2D `seamoth/dock` animation sound). `AnimationSound_OnAnimationSound_Patch` plays a 2D vehicle/sub animation sound only for a player aboard; `VehicleAudience` also counts the pilot of a vehicle docked there. Bridge `sounds`: `is3D`, `maxDistance`, `volume`, `audible`, `sounds describe`, `sounds trace`, subtitles by key (`Subtitles.Add`) | L3 windowless `S19-VehicleSoundAudience.ps1` (asserts by default since the merge; `-ReportOnly` only reports): **PASS, 65 checks** (nothing audible for Bob 560 m away in any action; Alice still hears `seamoth/dock` when she docks, Bob hears it when aboard). **Negative control** (patch file moved out, `-Only Seamoth`): FAIL, 1 of 22 (`seamoth/dock` audible in Bob's game). `dotnet test`: 789 pass, 13 skipped. Not heard with sound; Prawn arms and torpedo firing not checked |
| 2026-12-06 | S19 | Follow-up: the docking-sound gate narrowed to Seamoth, Prawn and Cyclops (bases keep the game's behaviour; none measured); S19 gained `-BobNear` (Bob 15 m beside the Cyclops hull: no 2D sound or subtitle may reach him, 3D and Nitrox's radius-limited relays may) and the Prawn's moonpool docking | L3 windowless: `-Assert -Only Seamoth,Cyclops,Moonpool` **PASS, 60 checks** (Prawn moonpool dock/undock: nothing audible 720 m away); `-Assert -BobNear -Only Cyclops` **PASS, 28 checks** (shield state reached Bob's game; he got only 3D `outer_hatch_open`, `decoy_loop`, `shield_on_loop` and the radius-limited relayed `enter_hatch`). `dotnet test`: 789 pass, 13 skipped |
| 2026-12-06 | Merge check | `coop` with S13b, S18, S19, COOP_FEATURES_SPEC T3 worn gear and T6 merged: `dotnet test` 797 pass, 13 skipped. Windowless `run-suite`: S6 PASS (14), S13 PASS (63, rejoin included), S18 PASS (59), S19 PASS (70), T3 GiveToGearedPartner PASS (71), T4 PASS (56), T6 PASS (40), T3 HandItemsOver 36 of 37 (the given flashlight's battery reads 99.1 % in both games vs 100 % on the server after the restart; fails the same on `coop` before these merges). Windowed S13b PASS (23). | Not run: the rest of the suite |
| 2026-12-11 | S20 (new) | Branch `fix/bulkhead-door-base-stopgap`. Stopgap: `BulkheadDoor_SetState_Patch` skips doors whose entity is a `Base`; the server refuses `BulkheadDoorMetadata` on a `BuildEntity` and drops one stored on a base at load; the client ignores one on a `Base`. Base doors no longer sync to the partner until the proper fix. No save-format change. | `dotnet build`, `dotnet test`. L2 `BulkheadDoorOnBaseTest` (2 tests) pass; both fail with the server changes reverted. Not checked in game: the patch no longer sending (client side). |
| 2026-12-11 | S21 (new) | Branch `fix/cyclops-fire-small-fixes`, ported by hand from Nitrox-AI. a: the fire spawner destroys a put-out fire still lingering at the node instead of taking it over. b: `Fires.Douse` puts a fire out only once. c: `Fires.ForgetPlayer` on disconnect. d: `CreatePoint` waits while entities spawn; `UpdateOvershield` keeps calling it (MULTINAUGHTICA_SPEC's parked item decided: kept), now in the game's order (upstream's final #2881). e: the server keeps and relays a breach's health only when it rose, and the client ignores a lower one. No save-format change. | `dotnet build`, `dotnet test`. L1 `FiresTest`, `CyclopsDamagePointMetadataTest`. L2 `CyclopsBreachWeldTest` (stale weld, re-opened breach, doused fire): the weld test fails with the server rule reverted; the doused-fire test passes on coop too (no bug there). **L3 `S1-CyclopsDamagePersists.ps1` windowless: PASS, 89 checks** (2 fires, 4 points; partial douse reached Alice, a fire put out stayed out after the restart, point count 3 → 3). Negative control for d (guard removed): also PASS (80 checks, 2 → 2), so d is unproven in game. Not run in game: a, b, c, the per-frame douse rate. |
| 2026-12-11 | S22 (new) | Branch `fix/filtration-timers`. `FiltrationMachineMetadata` (tag 98) with the water and salt timers; `FiltrationTimerSync` sends the producer's (base lock holder, S7) on start, stop, restart and every 5 s; the other games overwrite theirs; the server keeps only the lock holder's, capped to 840/420. Stale comment in `FiltrationMachine_Spawn_Patch` fixed. **One-way save change** (new metadata type). | `dotnet build`, `dotnet test` 823 pass. L1 `FiltrationTimerSyncTest`, `FiltrationMachineMetadataTest`. L2 `FiltrationTimersTest` (fails with the server case removed). **L3 `S7-FiltrationNoOverflow.ps1` windowless: PASS, 42 checks**: server stored 299 s, after the restart Alice 295 s and Bob 297 s (not 840). Not run in game: the live relay to the partner's game while both are in (L2 covers the server relay); a timer that stops for lack of power. |
| 2026-12-11 | S23 (new), S15e | Branch `fix/creature-health-persists`, ported by hand from Nitrox-AI. The server stores the simulator's `CreatureHealthChanged` (now with `TempDamage`) as `CreatureHealthMetadata` (tag 99), which wraps the creature's other metadata so neither is dropped; the games unwrap it and apply the health on spawn only. M5's grace and Leviathan exception kept. Crabsnake grab (S15e) in the victim's game (`CreatureAttackedPlayerProcessor`). **One-way save change** (new metadata type). | `dotnet build`, `dotnet test` 833 pass. L1 `CreatureHealthMetadataTest`. L2 `CreatureHealthPersistsTest` (2 tests, both fail without the server storage). **L3 windowless: `M5-CreatureHealth.ps1` PASS, 57 checks** (sum, hand-over, predator, crash blast unchanged; `kept-AB`: 180 of 300 in both games after leaving and returning and after a restart). **`D4-ThreatParity.ps1 -Only crabsnake-AB,crabsnake-BA` PASS, 16 checks**: each victim grabbed in their own game, 35 damage (20 + 15); the row above measured 20 before. A first M5 launch hung: both games deleted the same temporary save folder at start (`UserStoragePC.DeleteContainerAsyncImpl`, Bob's game never loaded), a launch race; the relaunch passed. Not checked: the cinematic seen on screen (windowless), a water park creature or Sea Treader with stored health in game. |
| 2026-12-11 | Upstream sync | Branch `sync/upstream-2026-12` (from `coop`): merged `upstream/master` @ `582afb54` (14 commits, 2026-11-14 to 2026-12-09). First merged #2881's final head `bf317290` (three review commits after our `ebf88434`; drops `InvokeHelper`), so the upstream merge only had to resolve what is ours. Kept ours: the #2881 files where upstream's squash equals that head (we hold it plus S1/M1/T6 follow-ups), #2921's gun patch (S3/M2 already covers it, as a Prefix, and closes an open terminal), #2933's `PlayerPingManager` (M9 `PingAim` already skips own body, vehicle and helm Cyclops; upstream's `RaycastHelper` change merged, no fork caller). `MainWindow.axaml`: TANDEM header with Avalonia 12's `Auto` row. **#2914 (C# 15, net11.0) reverted** on top: decided 2026-12-11 to stay on .NET 10 (needs SDK 11 here and the .NET 11 runtime on both players' PCs); to take it, revert `Revert "C# 15 (#2914)"` and update the `net10.0` paths in `tools/` and `docs/fork/`. #2919 removed LitJson: `SleepStatusUpdateProcessorTest` and `StoryGatesTest` read `en.json` with System.Text.Json. ProtoInclude ids unchanged (92-96), no duplicates. `NetSdkVersion` is upstream's 11.0.0 (#2908): NU1903 on System.Text.Json 11.0.0 (GHSA-jhxf-6qff-p2jg; 11.0.1 exists) | `dotnet build Nitrox.slnx` 0 errors (DIMA001 + NU1903 warnings only); `dotnet test` 804 pass, 13 skipped. Release `Nitrox.Launcher -c Release -r win-x64`: 0 errors. A copy of the real save `DenSoph1` (written 2026-12-06 by `coop`) loads on the merged server: 241,492 entities, 189 story goals, no warnings; its re-save only adds T6's `LastCyclopsId`. `PlayerHeldItemChangedProcessor` (merged without conflict) keeps #2881's coroutine retry and R2b's `SetArmState`. Windowless `run-suite`: M9 PingAim PASS (45), T6 PASS (40). S1, S3, S9, S18, G1, M1, D1, F2 **not run**: refused for RAM (about 6 GB free, WSL held 12 GB), then the rig was taken. Launcher UI (Avalonia 12) not looked at |
| 2026-12-11 | Upstream sync, merged | `sync/upstream-2026-12` merged into `coop` (with S20 to S23 and T1/D3 since the branch was cut). Conflicts only with S21: upstream's final #2881 moved `Fires.cs` to a file-scoped namespace and `CyclopsDamagePointMetadata.Health` to the top; took that layout and re-applied S21 (`GetRemoteDouseRate`, `SetRemoteDouseRate`, `ForgetPlayer`, extinguish once, `IsProgress`). ProtoInclude ids: no duplicates (EntityMetadata 92-96, 98, 99). | `dotnet build Nitrox.slnx` 0 errors (DIMA001 + NU1903 only); `dotnet test` 845 pass, 13 skipped (includes `FiresTest`, `CyclopsBreachWeldTest`). Windowless S1 **not run**: refused for RAM (8.5 GB free, needs about 10). |
| 2026-12-11 | S20 proper fix | Branch `fix/bulkhead-door-entities`, ported from Nitrox-AI: `BulkheadDoorEntity` (`GlobalRootEntity` tag 60) per base door, `BulkheadDoorRegistered` with server and client processors, `BulkheadDoorManager`, their `BulkheadDoorMetadataProcessor` and `SetState` patch (replaces the stopgap's skip; the server rule and load cleanup stay), building hooks from `bdbf88c6` (child entities, spawn, resync, deconstruction). **One-way save change** (new entity type). | `dotnet build`, `dotnet test` 836 pass (one run had `StoryProgressTest.GunDisabled_DropsTheSunbeamRadioMessage` fail under rig load; 3/3 alone and the next full run pass). L1 `BulkheadDoorsSurviveSaveAndLoad_NextToTheFloodLevels`. L2 `BulkheadDoorEntityTest` (2 tests, both fail without the server storing the registration). **L3 `S20-BaseDoors.ps1` windowless: PASS, 49 checks**: four corridors and two bulkheads built through the builder; each door registered on its first use from either game; Bob closed door 1 through its cinematic with the exclusive lock, Alice reopened it right after (lock given back); the base flooded with `BaseFloodMetadata` kept on the base; after a restart door 1 open and door 2 closed in both games and the same water (0.88 before, about 1.0 after, still leaking). No door needed the `SetState` fallback. Not checked: deconstructing a bulkhead in game, bases merging, a resync, the cinematic seen on screen. |
| 2026-12-11 | S24 (new) | Branch `fix/tablet-terminal-after-join`. Reproduced first: the Quarantine Enforcement Platform's beach entry door opened by its story goal (`PrecursorGunDoor`), then both players rejoin: its tablet terminals (child entities of the door root, spawned after its activator's `ToggleDoor` broadcast) offered the slot again. Ported Nitrox-AI `fdf9162b`'s `PrecursorKeyTerminal_Start_Patch` postfix only. No save-format change. | `dotnet build`, `dotnet test` 847 pass (`StoryProgressTest.GunDisabled_DropsTheSunbeamRadioMessage` failed in 2 of 4 full runs today, never alone: the test checks the radio queue right after `CompletedGoals`, which the processor fills first; pre-existing, M2). **L3 `S6-PrecursorRejoin.ps1 -TerminalOnly` windowless**: without the patch both games' terminals `slotted` false after the rejoin (reproduced); with it **PASS, 7 checks**. The rest of S6 not rerun (only wrapped in the `-TerminalOnly` switch). |
| 2026-12-11 | S20, S21, S24 coverage | Branch `fix/nitrox-ai-port-coverage`. `S20-BaseDoors.ps1`: after the restart both games' doors carry the server's ids, and Bob's and Alice's toggles (lock path on doors that came with the join) reach each other. `S6-PrecursorRejoin.ps1` runs its tablet terminal step by default (`-SkipTerminal`), so `run-suite.ps1` covers S24. S21's text no longer says coop lacks #2881's final head. | **L3 windowless on coop's code after the upstream sync: `S20-BaseDoors.ps1` PASS, 63 checks; `S1-CyclopsDamagePersists.ps1` PASS, 71 checks** (the re-applied S21: Bob's douse shrinks Alice's fire, the fire put out stays out, point count 1 → 1 after the restart). Release `Nitrox.Launcher -c Release -r win-x64`: 0 errors. A geometry rebuild after the doors got ids is still not checked in game. |
