# SPSave (Save & Resume Raid): working notes for Claude

SPT client mod plus a small server mod: save a PMC raid, quit, resume it later. Player promises: docs/DESIGN.md.
Joel's priorities: zero cost during normal play; verified APIs only (decompile with `ilspycmd`, never guess member
names); never call anything release-ready before his in-game checks.

## SPT 5.0 port: branch `spt-5.0` (2026-12-22), version 2.0.0

This branch is for SPT 5.0 only (EFT 1.3.5, IL2CPP, BepInEx 6, .NET 10); 4.1 stays on `main`. Everything below this
section was written for 4.1: behaviour and rules still hold, member names and "passed in game" do not.

- **LEAVING OFF, TABLED 2026-12-24 (Joel):** 5.0 work waits until SAIN and the other mods SPSave supports (ABPS, Pit
  FireTeam, Raid Review, BossNotifier) are out for 5.0. No Forge upload or 5.0 Forge description until then. To pick up:
  1. Check which of them have 5.0 versions, and add each one's support back against its real 5.0 DLL (the files are kept
     but not compiled, see "Left out" below); 4.1 member names can't be trusted.
  2. Do the "Still to check in game" list, gear loss on LEAVE and Killed first: keeping gear would make LEAVE a free exit.
  3. Release that as the next 5.0 version, with the README and notes' "isn't in this version" lines updated.
- **Released 2026-12-24:** GitHub `v2.0.0` from `spt-5.0`, not Latest (notes docs/RELEASE-NOTES-2.0.0.md); Forge upload is
  Joel's. Installed in `H:\5PT` = release.
- **Passed in game 2026-12-24 (Factory):** save, RECONNECT, second save of a resumed raid, extract (Survived, kills and XP
  counted once), LEAVE = MIA, combat save = Killed. Logs and saves: `H:\SPTMods\_spt5\_backups\SPSave-test-20261224`.
- **Still to check in game:** gear lost on LEAVE and Killed (tested with no gear on), one-raid quest counters, Labs keycard,
  autosave, other maps, CLASSIFIED/ACCESS GRANTED covering a RECONNECT and LEAVE load.
- Two bugs that testing found, both from 1.3.5 changes the port missed:
  1. `Store(null)` picked the new `Store(TransitGlobalSettings, HealthInfo)`, which throws, so no health was saved. Now
     `Store()`, and a save without health is refused.
  2. `LocalTransitController`'s constructor always adds the player a `summonedTransits` entry with count 0;
     `ContinuedSession.Begin` left any entry alone, so each resume wiped XP, kills and one-raid counters. Now it swaps that
     entry out and back, and logs an error if the numbers change.
- Checked offline: 51/51 tests, SPT's IL2CPP analyzer, jitcheck, icallcheck, and all 27 patch targets and arguments
  against the interop assemblies, none inlined or sharing a native body. Not covered: whether each step works in a raid.
- Rerun those checks after any client change: `dotnet run -c Release --project tests\SPSave.Tests`, then `verify.sh` and
  `targetcheck.cs` in `H:\SPTMods\_spt5-study\tools\modulepatch` (its README.txt says how) and `icallcheck.cs` in
  `H:\SPTMods\SPTStudy\tools`.
- 5.0 fixes stay on this branch; `main` (4.1) changes only when Joel asks. 5.0 releases are never marked Latest.
- Build: `dotnet build src\SPSave -c Release -p:SPTPath=H:\5PT`; server `dotnet build src\SPSave.Server -c Release`;
  zip with both: `dotnet build src\SPSave -c Release -p:SPTPath=H:\5PT -t:PackageRelease`.
- **Left out, files kept but not compiled:** SAIN, ABPS, Pit FireTeam (client and server lock), Raid Review (both),
  BossNotifier, MenuPositionsPatch. No 5.0 versions existed to check against. Add each back when its mod is out.
- **If any patch fails to apply, saving and resuming are off** and a waiting save is kept (`SavePatch.Failed`).
- Save format: game objects go through the game's own JSON (`GameJson`), SPSave's own data through System.Text.Json
  (`Core/SaveJson.cs`). The old binary sections are gone; 4.1 saves are refused as another game build.
- Different from 4.1, because 1.3.5 inlines or changed the old target:
  - Labs keycard: patch on `LocationAccessRequirementsUtility.TryFindSatisfiedRequirement`, during a resume only.
    `TryGetUsedLocationItemRequirement` looks right but `Run` has it inlined.
  - Statistics and one-raid quest counters: a `summonedTransits` entry with an empty map list while each step runs
    (`ContinuedSession`), not an answer to `IsTransit`.
  - Raid clock: `_start`, `_escape` and `SessionTime` are set after `SessionRun` (4.1's `vmethod_6`).
  - Bot groups: `BotsGroup`'s constructor works out its enemies; nothing to pass or set.
  - Corpses carry no zombie flag; the game passes false for every death, and so does the save.
  - Server: `InraidCallbacks.SaveProgress` is gone, so no scav-save lock. New locks on the story quest and ending routes
    (`/client/quest/complete`, `/client/quest/fail`, `/client/ending/obtain`).

## State of 4.1 (2026-11-30)

- **1.1.2 is public** (GitHub release `v1.1.2`, notes docs/RELEASE-NOTES-1.1.2.md): Forge issue #3 (RECONNECT and
  LEAVE refused after a transit). Released before any in-game run (Joel's call); Forge upload is Joel's.
- **1.1.1** (GitHub release `v1.1.1`, notes docs/RELEASE-NOTES-1.1.1.md): Forge issue #2 (reconnect menu
  stuck on "Critical error"), no save after death/extract, F12 autosave interval applies within 30 s, BTR gunner
  left out, weather cache cleared per raid. Released before any in-game run of those fixes (Joel's call).
- **1.1.0** (GitHub release `v1.1.0`, MIT; Forge upload is Joel's; notes docs/RELEASE-NOTES-1.1.0.md).
  1.0.3 was a test build only, folded into 1.1.0: the Actually Found In Raid fix (issue #1), autosave (off by
  default) without the freeze, the Raid Review server crash fix, ABPS/SAIN found in their own assemblies. Joel
  released it before the remaining in-game checks below; they're still owed.
- GUID for client and server: `com.mybutthasarash.spsave`. The very first 1.0.0 build used `com.joelhauser.spsave`
  (`Plugin.OldGuid`, ignored by the mod-list check). `c-server` is an old copy of `main`; work on `main`.
- Installed in `H:\SPT4.1.X`: 1.1.2 client and server (= release).
- Passed in game: Factory, Customs and Woods (save, RECONNECT, second save of a resumed raid, LEAVE → MIA, combat
  save → Killed), SAIN/ABPS/ORBIT bots, Pit FireTeam squadmate, Menu Overhaul menus; Raid Review across a server
  restart (Customs, Factory), BossNotifier list from the save. 2026-11-16 (Woods): AFR found-in-raid ammo through
  SAVE & QUIT and RECONNECT (pocket, magazine, chamber, a killed PMC's body); autosave off by default, skipped in
  combat, locked mid-raid, Alt-F4 discards and unlocks, extract after an autosave retires and unlocks, Raid Review
  joined across saves and autosaves with no server crash; background autosave: capture frame 115-124 ms (was
  834-981), check slices ≤ 9.8 ms; Task Manager kill after an autosave → RECONNECT came back. How each step was
  reached: docs/HISTORY.md.

## Open work

- **RECONNECT and LEAVE refused after a transit (Forge issue #3, L1monat54; fixed in 1.1.2, unrun
  in game):** both use `method_27`, whose lobby checks (`method_54` access keys, `method_58` carry limits: many
  keycards 5 in a raid, 1 in the lobby) look at the server's profile, which after a transit holds loot from the earlier
  maps. `Game/ReadyChecksPatches.cs` skips them only for SPSave's own call; `SavedRaidMenu.StartFailed` turns the
  reconnect buttons back on when the start is refused (LEAVE had left them off). To test: transit with two of one
  limited keycard, SAVE & QUIT, relaunch, RECONNECT; again with LEAVE; a normal Ready must still refuse two.

- **Reconnect menu stuck on "Critical error" (Forge issue #2, leef_63401; fixed in 1.1.1, unrun in game):**
  `MainMenuShowOperation.Init` runs `MoveBrokenItemsToSortingTable` every menu load; an overlapping/out-of-bounds
  item sends a Move item event, the lock refuses it, `InventoryErrorHandler` shows "Critical error" and its close runs
  `AfterErrorHandler` → `Init` → same move: a loop. Fix in `Game/LockRefusalPatches.cs`: skip that move while
  `/spsave/status` says locked (the first menu after the raid does it), and any other "SPSave:" refusal becomes a
  warning notification (the queue is already Idle: `AbortQueue` runs before the event). leef's logs (Forge issue #2,
  decrypted from codepaste): the refused `items/moving` comes right after `repeatalbeQuests/activityPeriods`, before
  `/client/survey` (NewsHub.Init), so it is not the sorting-table move (that runs after) but almost certainly a
  `QuestFail` for a timed quest that ran out while the save waited (`ConnectConditionQuestTime`, sent at once; leef
  runs Halloween2026, whose operational tasks are six-hour sets; "Kept 4 expired repeatable quest sets"). The
  backstop catches it; its notification now says a change "such as an expired quest" waits.
- **1.1.1 code-review fixes (unrun in game):** `CaptureController.RaidRunning` (game `Started`,
  player alive) gates SAVE & QUIT (button hidden, refused again after the combat dialog) and autosave starts. A death
  or extract sets `Stopping` at once but ends the raid later (Killed: 5 s), and Save & Quit quit after 2 s, so a
  dead player could be saved, skipping the death. `AutoSaveLoop` now wakes every ≤ 30 s and compares against the
  last autosave, so an F12 interval change applies within 30 s (it used to sleep a whole interval).
  `WeatherNodesPatch.Last` is cleared in `CaptureController.OnDestroy` (it was never cleared, so a raid that never
  called `SetWeatherNodes` would have saved the last raid's weather; `LocalGame.vmethod_5` sets it on each load).
- **BTR gunner left out (Joel: fix it, 2026-11-28; in 1.1.1, unrun in game):** `RaidCapture.IsBtrGunner`
  skips `shooterBTR` at capture (report: "BTR gunner left out"); `BotRestore` also skips it in older saves.
  Seen 2026-11-16 (Woods): its saved spot was the BTR's off-map parking (1000, -1033, 1001), and the resume put it
  on foot at (581.9, -20.3, 353.8).

- **1.1.0 checks still owed in game:** a crash in the middle of an autosave (pending file ignored, the one before
  resumes); crash then LEAVE (MIA, Raid Review shows it); death right after an autosave; SAVE & QUIT after (and
  during) an autosave, then RECONNECT at the SAVE & QUIT moment; Alt-F4 while an autosave runs; F12 interval change
  mid-raid and back to 0; Streets capture frame; AFR removed (test 5: saves as in 1.0.2, no "marked again" lines);
  autosaves carrying on after a resume (the log lines after the crash resume never reached disk on 2026-11-16).
- **Issue #1 (Forge, CrossWrap):** fixed in 1.1.0 (`AmmoFoundInRaid`: capture lists found-in-raid ammo ids in
  `RaidState.FoundInRaidAmmo`; read-back, resume and Ready set them again; an ammo FIR difference only warns).
  AFR (RuKira, `com.rukiragaming.actuallyfir`) keeps the flag in a `ConditionalWeakTable` keyed by the live `Ammo`.
  Joel replies to CrossWrap.
- **Not yet seen in game:** Pit FireTeam recruits and boss allies; Interchange (power switch, Killa), Reserve (D2
  lever), Labs (keycard check at RECONNECT, no second keycard use), a big map (Streets, Lighthouse); the server's
  daily-quest freeze (`RepeatableQuestsFreezePatch`); zombies (`ZombieMidSessionPatch`; Joel won't test them).
- **Known gaps, accepted for now:** a mod removed while a save waits makes RECONNECT start a fresh raid (no
  duplication; better would be checking templates first and offering only LEAVE); the client mod removed while
  locked leaves the profile locked (fix: delete the lock file); a boss wave still in its `Delay` at save is lost;
  `Supports` escorts re-roll difficulty; small per-session stats (pedometer, session length) reset; the Halloween
  summoning state (`HalloweenEventController`) isn't saved. BTR, airdrops, artillery and transits don't come back.
  While an autosave holds the lock mid-raid, the server refuses item events (mods that sell or trade in a raid).
- **Fika:** not supported. What solo support would take: docs/FIKA-COMPAT.md (Joel: leave it for now).
- **To report to pitAlex** (Pit FireTeam): it records menu button positions the first time it sees the MenuScreen
  and makes MY SQUAD once as a copy of CHARACTER, so a reconnect-mode first menu breaks Menu Overhaul's layout.

## Decisions (Joel)

- Autosave is opt-in (F12, default off). A Task Manager kill counts as a crash (accepted hole).

- A save in combat resolves as Killed on next launch; Abandon (LEAVE) is MIA. Both load the raid behind a black
  screen and end it through the game's own `GameEnd`, so XP, counters and fail-on-death quests apply as normal. The
  raid is never shown; the stock results screens and trip back to the menu stay.
- A hard exit (Alt-F4, crash) scraps the raid like standard SPT. A save is used up when the resume finishes loading.
- Restored bots start fresh: no awareness seeding.
- All UI looks like stock EFT: the game's own screens, buttons, dialogs and text. Our own words only where EFT has
  none (dialog sentences, the SAVE & QUIT label). A combat save's reconnect screen offers only LEAVE.
- Saves live at the SPT root (`<SPT>\SPSave\saves\<profile>\raid.spsave`); only the lock lives on the server.

## Rules

- Capture is read-only: a failed save leaves the raid exactly as it was.
- Nothing per frame in normal play. Anything recorded during play needs a reason here: the weather nodes and the
  `Time.time` each wave scenario ran at, once per raid each (the game keeps no copy). Autosave (opt-in) is the one
  periodic cost: one capture frame per interval, the rest on a worker and in short main-thread slices.
- Off the main thread only data SPSave made (snapshots, bytes, parsed descriptors): never game objects, items or
  Unity calls.
- Every save is read back and checked (`RoundTrip`, `InventoryCheck`, `DuplicateCheck`); a save that fails is
  discarded and the raid carries on.
- Look up another mod's types in its own assembly; `AccessTools.TypeByName` scans every loaded type (a 955 ms save).

## How it works

- **Capture** (`CaptureController`, `RaidCapture`): `SAVE & QUIT` in the pause menu (`PauseMenuButtonPatch`, a clone
  of the stock LEAVE). Combat (`Core.CombatRule`) asks first and marks the manifest `ResolveAs = "Killed"`. Profiles
  and world loot are JSON (`ProfileCodec`, `WorldLoot`), bots, doors, clock, weather and waves in `state.json`; the
  file is written atomically (`Core.SnapshotFile`), read back, then the server lock is set before the game closes
  (no lock, no save). `SnapshotFile.Retire` moves used saves to `used\`, keeping the newest 3.
- **Autosave** (`CaptureController.AutoSaveRun`; F12 "Autosave every (minutes)", 0-60, default 0): a coroutine
  sleeps the interval, skips combat, Scav raids, a dead player and resume phases other than None/Live. One frame:
  `RaidCapture.Snapshot` reads the raid into data (inventories flattened with `InventoryDescriptor.OnJSONSerializing`,
  loot as `LootItemSerializer` records, which is what the game's `JsonConverterAdapter` writes). A worker
  (`Task.Run`): `RaidCapture.Serialize`, write `raid.spsave.pending`, read back, `RoundTrip.ParseOffMainThread` (no
  items built: `ItemFactory` isn't thread-safe). Later frames on the main thread: world loot rebuilt per entry in
  4 ms slices, the player rebuilt, compared with the capture; then `SnapshotFile.Promote` (pending → save, save →
  `.prev`) and the lock. A failed check deletes only the pending file (the last autosave and lock stay). A raid end
  (`RaidEndPatch`), `Application.quitting` (Alt-F4, window close; not a crash) or SAVE & QUIT first call
  `CancelAutosave` (waits for the worker, deletes the pending file; no lock after it). Alt-F4 then retires the
  autosave and unlocks; a raid end retires it as any save. Each autosave locks (a crash gives no later chance);
  `Manifest.AutoSave` marks it. Logs: `Autosaved …`, `Save steps (ms): …`, `Autosave timing: …`. A Task Manager
  kill looks like a crash (accepted).
- **Lock** (`src/SPSave.Server`): `LockStore` (one file per profile in `user/mods/SPSave/locks`), routes
  `/spsave/lock|unlock|status`, Harmony prefixes on the core's callbacks (a mod router can't refuse a request): item
  events, scav save, prestige, scav regeneration, `local/start` except the lock's map and raid side (from the lock's
  `serverId`, "map.Pmc stamp"), Pit FireTeam's gear and roster actions, repeatable-quest rotation. Refusals answer
  `PlayerInRaid` (503002). Unlocked at `local/end` and on profile wipe or removal.
- **Menu** (`SavedRaidMenu`, `MainMenuPatch`): with a save waiting, `TarkovApplication.MainMenu` gets a
  `reconnectAction`, so the menu is EFT's reconnect mode and RECONNECT opens the stock `ReconnectionScreen`. A save
  without a matching lock is discarded; a lock without a save is dropped. RECONNECT and LEAVE both start the saved
  raid by filling `raidSettings_0` and `raidSettings_1` (Local, PMC, map, time) and calling
  `MainMenuShowOperation.method_27`. Another game build offers only LEAVE (discards); changed or missing mods ask
  first (`Core.ModListCheck`).
- **Resume** (`ResumeSession`, `ResumePatches`): `LocalGameMatchingPatch` swaps `Session.Profile` for the saved one
  before the game preloads its prefabs (later leaves gear unloaded); `PrefabPathsPatch` adds corpse and bot bundles.
  The saved world goes into `BaseLocalGame.SpawnLoot`, saved FIR flags back after `GameWorld.SpawnLoot`;
  `SetSpawnedInSession(false)` and `RemoveUsedLocationKeycard` are skipped; `GameTimer.Start` gets the time played.
  `LocalGame.Create` postfix rebuilds the boss scenario and old waves from the save (`Waves`, trimmed by
  `Core.WaveTrim`), aligned to the raid clock after loading. Fresh spawns are held (`FreshSpawnGate`) for saves
  without waves and during a Killed/MIA ending. `vmethod_6` keeps entry point and session skill points, then `RaidRestore` places the player
  and restores effects, doors, weather (private `backendWeatherCurve`, since Forecaster rewrites `SetWeatherNodes`)
  and time. `BotRestore` spawns each saved bot (`BotCreatorClient.ActivateBot`, saved `BotsGroup`s). Statistics and
  one-raid quest counters carry over (`StatisticsPatches`, `ManageGameQuestsPatch`). `ReadyController` uses up the
  save, unlocks and shifts the timer by the loading fade once PreloaderUI's black overlay goes.
- **Ending** (`ResolveController`, `ResolveBlackout`): the same load, no bots spawned, `ResolveBlackout` holds the
  overlay black (replacing `Co_ShowBlackImage`) until `Stop`'s callback; Killed = `ActiveHealthController.Kill`,
  MIA = `Stop(MissingInAction)`.
- **Raid end** (`RaidEndPatch` on `LocalGame.Stop`): a normal end of a raid that has a save discards the save. The
  server merges everything at `local/end` (it *assigns* level, skills, stats, quests, XP from the client profile and
  replaces equipment only; the stash is never touched, hence the lock), so progress counts once if the final client
  profile is cumulative.

## Other mods

Compatibility code is reflection only, with every member checked against the installed DLLs.

- **Actually Found In Raid** (`AmmoFoundInRaid`, seen working 2026-11-16): its found-in-raid ammo flag lives outside
  the item, so saves list those ids and set them again after every rebuild; see issue #1 under Open work. SPSave never
  references the mod.
- **SAIN:** personalities pinned (`SainCompat`); SAIN takes on restored bots only after Ready. **ABPS:** PMC waves are
  boss waves; restored PMCs go into its cache (`AbpsCompat`). **ORBIT:** sleeping bots stay in
  `AllAlivePlayersList`, so they're captured. Details: docs/B2-COMPAT.md.
- **Pit FireTeam** (docs/PITFIRETEAM-COMPAT.md, `PitFireTeamCompat`): the squad is saved in `RaidState.PitFollowers`
  and respawned by Pit itself through its transit path (`PitSquadPatch`), then moved to saved spots. On Abandon or
  Killed, F12 decides: ShareYourFate reports squadmates lost, ComeHomeSafe doesn't. A missing member refuses saves
  with living followers.
- **Menu Overhaul + Pit FireTeam** (`MenuPositionsPatch`): after a reconnect-mode menu has shown, Pit's recorded
  button positions are cleared before each main menu Show, and MY SQUAD gets CHARACTER's `Background` (brush) state
  (`MatchSquadButtonBrush`), else its hover highlight sticks.
- **Halloween zombies** (off in SPT by default): `ZombieMidSessionPatch` marks the mid-raid spawn round done when the
  saved raid was past half time.
- **BossNotifier** (`BossNotifierCompat`, not yet seen in game): it lists bosses from `BossLocationSpawn.Init`, which
  first runs on the server's fresh roll that `LocalGame.Create` builds; after `Waves.Restore` its list is rebuilt from
  the saved rolls through its own postfix (2026-11-08: a Woods save without Goons announced Knight).
- **Raid Review** (`RaidReviewCompat` client, `RaidReviewContinuation` server): one raid across saves. The lock
  notes the profile's Raid Review raid and marks it exit `Left` (its cleanup deletes raids with no exit), and doesn't
  compile its positions (1.0.0-1.0.2 did; a packet after the flush reopened the file under Raid Review's timer
  compile, whose exception ended the SPT server: 2026-11-08 and 2026-11-16). A Harmony finalizer on
  `RaidPositionCompiler.Compile` logs any compile failure instead. The resume's `SessionManager.AddRaid` gets that id back, and the client moves Raid Review's stopwatch on by
  `RaidState.RaidReviewElapsedMs` right after its OnGameStarted postfix, so times follow on. At END the raid's
  `created_at`/`time` become the resume's (its purge keeps the last 30 by `created_at`). A save thrown away without a
  resume (`LockStore.Clear`, no resume START for that raid) gets `timeInRaid` from the lock's `raidReviewElapsedMs`.
  Seen working in game 2026-11-08 (Customs, server restart between the halves).

## Traps

- `GameWorld.SpawnLoot(initial: true)` marks every item found in raid and destroys containers missing from the loot
  list. Use `FullySearchedSearchController.Instance` for saved containers: others drop unsearched contents.
- Binary `ItemDescriptor`/`ProfileDescriptor` inventories store grids by index; a rig with an extra container shifts
  every grid's contents. Hence JSON (`FlatItem[]` by grid name) for profiles and world loot.
- The game's JSON `Vector3NullableSerializer` can't read back the null `PerfectPos` it writes (boss waves are copied
  field by field).
- `ProfileDescriptor` clones the pre-raid `Health`: set `Health = ActiveHealthController.Store()`. `Store()` keeps
  only `IRestorable` effects, so effect timers are captured from `ActiveHealthController.Effects` and rebuilt with
  `AddEffect<T>`. The in-raid health controller ignores `UpdateTime`, so time away doesn't heal.
- `ItemUiContext.ShowMessageWindow` in a raid accepts at once unless `forceShow: true`; in a raid `BattleUIScreen`
  disables `UIEventSystem`. Disabling the player to freeze it froze its animation.
- `method_27` ends with `raidSettings_0.Apply(raidSettings_1)`: set Local/PMC/map/time on both.
- EFT has its own `Paths`; use `BepInEx.Paths`. `Player` implements `IDissonancePlayer`: reference DissonanceVoip.dll.

## Workflow

- Install: `H:\SPT4.1.X` (SPT 4.1.6, EFT 0.16.9.40743; server folder `SPT_Runtime`). Repo
  https://github.com/JoelHauser/SPSave. The client build needs SAIN installed (compile-time reference); current SAIN
  releases: https://github.com/ArchangelWTF/SAIN (4.5.1 has the type names `SainCompat` uses).

  ```
  dotnet build src\SPSave -c Release -p:SPTPath="H:\SPT4.1.X" -p:DeployToSPT=true
  dotnet build src\SPSave.Server -c Release -p:SPTPath="H:\SPT4.1.X" -p:DeployToSPT=true
  dotnet run -c Release --project tests\SPSave.Tests
  dotnet run -c Release --project tools\SaveDump -- <raid.spsave> <out dir>
  ```

- A running SPT server locks `SPSave.Server.dll`: deploy it with the server stopped. The client copies while the
  game runs, but the game keeps the old one until restart.
- Logs: `BepInEx\LogOutput.log` and `Logs\log_<stamp>\` are overwritten by the next launch: read them before Joel
  relaunches. A crashed session's Unity log survives as `%USERPROFILE%\AppData\LocalLow\Battlestate Games\
  EscapeFromTarkov\Player-prev.log`. Server log: `SPT_Runtime\user\logs\spt\spt<date>.log`.
- Commit only when Joel asks. In PowerShell, pass commit messages with `git commit -F <file>`: a here-string with
  quotes failed silently once.
- Release: version in both csprojs, `Plugin.Version` and the server's `ModMetadata`; zip with .NET `ZipFile`
  (PowerShell 5.1 `Compress-Archive` writes backslash paths) holding `BepInEx/plugins/SPSave.dll` and
  `SPT_Runtime/user/mods/SPSave/SPSave.Server.dll`; `gh release create`. Forge page: docs/MOD-DESCRIPTION.md, plain
  Markdown (Forge prints Wiki.js tags like `{.is-warning}` as text).

## Layout

- `src/SPSave/Core`: save file format, combat rule, wave trim, duplicate and inventory checks, resolve rule, mod-list
  check. No Unity references; covered by `tests/SPSave.Tests` (plain .NET).
- `src/SPSave/Game`: everything that touches the game (capture, menu, resume, ending, other mods).
- `src/SPSave.Server`: the lock (net10.0).
- `tools/SaveDump`: validates a save and extracts its sections.
- docs: DESIGN.md (player promises), HISTORY.md (how each step was reached), TEST-PLAN.md (in-game checks per
  step), MOD-DESCRIPTION.md (Forge page), PITFIRETEAM-COMPAT.md, B2-COMPAT.md, FIKA-COMPAT.md, C-SERVER-API.md,
  C3-PLAN.md, STEP-A-RESULTS.md.
