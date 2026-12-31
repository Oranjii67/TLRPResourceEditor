# The Last Remnant Editor 3.0.4beta

Change enemies, characters, weapons, arts, formations and maps of the PC game **The Last Remnant**, apply the changes
to the game, and share them as mod files.

This is a further development of the TLRP Resource Editor 3.0 (based on enceler's MIT-licensed editor, 2016), made for
the community modding job list. The 3.0 base and `TLRPResourceEditor/winmm.bin` (the in-game patcher DLL, no source)
come from other modders.

**How to use it:** see [`docs/USER_GUIDE.md`](docs/USER_GUIDE.md).

## Pages

| Page | What it does | Tested in the game |
| --- | --- | --- |
| World map | Shows roaming monsters on the game's minimaps; add, swap and remove them | Adding: yes. Swapping: not yet |
| Field effects | Length of Timeshift and of the Provoke, Charm and Terrify auras | Not yet |
| Enemies and drops | Battle rank per unit, stats, drops, drop rates; change many enemies at once | Battle rank per unit: yes. The rest: not yet |
| Characters | Starting battle rank, stats, class and arts | Not yet |
| Guest unions | Battle rank and stats of guests | Not yet |
| Equipment focus | When characters ask for equipment and what they ask for | Not yet |
| Formations | Bonuses, positions, requirements | Not yet |
| Weapons and items | Stats, prices, special effects | Not yet |
| Arts | Cost, power, chances, effects | Not yet |
| Battle statuses | Length in turns | Not yet |
| Save game editor | Stats and weapons in an existing save | Yes |
| My changes | Mod files (`.tlrmod`), CSV list, enemy battle ranks as a spreadsheet | Done |

"Not yet" means: the written data was checked outside the game, but nobody has confirmed the effect in the game.

Not done from the job list: event encounters, spawn conditions, stopping automatic weapon upgrades, run speed fix.

Technical notes on every game table and file used (offsets, layouts, how each was verified) are in
[`docs/FINDINGS.md`](docs/FINDINGS.md).

## How changes reach the game

- Most pages: a list of changes inside `Binaries\winmm.dll`, which patches the battle data in memory when the game starts.
- World map: map files in `RushGame\CookedPC`. Field effects: `PLAN.u` and `PLANStartup.u`. Originals are kept as `.backup`.
- Save game editor: the save file itself; the previous version is kept next to it.

Pictures of characters, enemies and weapons are read from the installed game while the editor runs. No game files are
part of this project.

## Building

Needs Visual Studio 2022 Build Tools (MSBuild) and the .NET Framework developer pack.
Run `build_editor.bat`. It writes `build_log.txt` and the program to `TLRPResourceEditor\bin\Release\TLRPResourceEditor.exe`.
If the `packages` folder is missing, the script downloads the NuGet packages first (needs internet once).

## Licence and libraries

MIT, see [`LICENSE.md`](LICENSE.md). Original editor: Copyright (c) 2016 enceler.

- MahApps.Metro (Ms-PL) for the interface
- Ookii.Dialogs.Wpf for the folder dialog
- Fody, PropertyChanged.Fody and Commander.Fody (MIT), used only while building
- Vestris.ResourceLib for writing the change list into `winmm.dll`
