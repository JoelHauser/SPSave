# SPSave: Save & Resume Raid

An SPT mod that lets you save a raid, close the game, and pick up the same raid later: your gear, the world and the
bots come back where you left them.

> **SPT 5.0 port, not released yet.** This branch builds as 2.0.0 for SPT 5.0 and hasn't been tested in game. For
> SPT 4.1, use the [`main`](https://github.com/JoelHauser/SPSave/tree/main) branch and its releases. Support for SAIN,
> ABPS, Pit FireTeam, Raid Review and BossNotifier isn't in this build yet, and 4.1 saves can't be resumed on 5.0.

The rest of this page describes the 4.1 release.

**Version 1.1.0** for **SPT 4.1.6** (EFT 0.16.9.40743), solo PMC raids. Download it from
[Releases](https://github.com/JoelHauser/SPSave/releases).

## How it works

- **Save.** In a raid, press Escape and choose **SAVE & QUIT**. The raid is saved and checked, and the game closes.
- **Resume.** Start the game. The main menu shows EFT's own reconnect screen. **RECONNECT** loads the raid as you
  left it, and you're back in control as soon as the loading screen fades.
- **Abandon.** On the same screen, **LEAVE** ends the raid as Missing in Action: you lose the gear you took in, as
  with a normal MIA.
- **Saving in combat** is allowed, but it counts as dying: you're asked first, and the raid ends as **Killed** the
  next time you start the game. The button is not a way out of a fight.
- **Hard exit** (Alt-F4, crash) is the same as without the mod: the raid is lost and your profile stays as it was
  before the raid, unless autosave is on.
- **Autosave** (optional, **off by default**; F12 → Saving → "Autosave every (minutes)", 0-60): saves the raid in
  the background every few minutes, skipping fights, so after a **crash** RECONNECT carries on from the last autosave.
  Closing the game normally (Alt-F4, the window's X) still scraps the raid. Each autosave costs a short hitch (about
  0.1 s on Woods); the rest runs on a background thread.

While a save is waiting, your profile is locked (traders, flea, stash, hideout transfers, mail and other raids), so
gear can't be duplicated or lost between quitting and resuming. Extracting or dying at the end counts your XP, kills,
quests and stats once, across every session of the raid.

## What comes back

| Exactly | Rebuilt | Not restored |
|---|---|---|
| Your inventory, magazines, chambered rounds, durability, found-in-raid flags | Bleeds, painkillers and other effects with their timers | Bullets and grenades in flight |
| Health, energy, hydration | Your position, facing, stance and stamina | What a bot was doing at that moment |
| Looted containers, dropped items, bodies and their loot | Living bots, in their places with their gear (they start unaware of you) | BTR, airdrops, artillery, transits, seasonal events |
| Doors and switches | Later spawn waves (ones that already came don't repeat) | Sounds |
| Raid time left, time of day, weather | | |

## Compatibility

Works with SAIN (bots keep their personality), ABPS, ORBIT, Pit FireTeam (squadmates come back at their spots),
BossNotifier, Raid Review (both halves are one recorded raid) and Actually Found In Raid (found-in-raid ammo stays
found in raid). If your mods change between saving and resuming, you're told which ones before the raid loads. A save
from another game version can only be abandoned.

> **Don't remove or update mods while a save is waiting.** If the save holds items from a mod that's gone, the raid
> can't be rebuilt and is lost (your profile goes back to how it was before the raid). Finish or abandon it first.

## Install

Extract the release zip into your SPT folder. Both parts are required: the client plugin
`BepInEx/plugins/SPSave.dll` and the server mod `SPT_Runtime/user/mods/SPSave/SPSave.Server.dll`. Restart the server
after installing. Saves are kept in `SPSave\saves\` in your SPT folder; only the three most recent used-up saves are
kept.

Before uninstalling, resume or abandon any saved raid: otherwise your profile stays locked on the server. If that
happens, delete your profile's file in `SPT_Runtime/user/mods/SPSave/locks` with the server stopped.

## For developers

Design: [docs/DESIGN.md](docs/DESIGN.md). Test plans: [docs/TEST-PLAN.md](docs/TEST-PLAN.md). Licensed under
[MIT](LICENSE).

```
dotnet build src\SPSave -c Release -p:SPTPath="<SPT root>"
dotnet build src\SPSave.Server -c Release -p:SPTPath="<SPT root>"
dotnet run -c Release --project tests\SPSave.Tests
```

The client builds against the interop assemblies in `BepInEx\interop`: start SPT 5.0 once first. Add
`-t:PackageRelease` to the client build for a zip with both parts.
