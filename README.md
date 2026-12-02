# TLRP Resource Editor 3.0 (modded)

Display and change default values for the PC game **The Last Remnant**, apply them to the game through
`Binaries\winmm.dll`, and share them as mod files.

This is a further development of the TLRP Resource Editor 3.0 source (based on enceler's MIT-licensed editor, 2016),
made for the community modding job list. **Private repository**: the 3.0 base and `TLRPResourceEditor/winmm.bin`
(the in-game patcher DLL, no source) come from other modders.

## What this version adds

| Area | Tab | Status |
|---|---|---|
| Per-unit battle rank for enemy unions with several units | Enemies | Confirmed in-game |
| Mod sharing: `.tlrmod` files, load/merge, readable CSV export, auto-load of the installed winmm.dll | Start | Done |
| Guest union BR / stats | Guest Unions, Characters | Built, in-game test pending |
| Equipment focus BR levels: request steps per focus path, focus-question BRs, request cooldown | Equipment Focus | Built, in-game test in progress |
| Expanded mass BR import (default/second/third/bonus ranges, CSV template export) | Start | Built |
| Status effect durations (charm/aggression...) | Status Effects | Built |
| Characters' starting class, BR, stats and starting combat/mystic/item arts | Characters | Built, in-game test pending |
| Equipment stats | Equipment | Built |
| Save editor (stats, weapons, union totals, checksum fix) | Save Editor | Confirmed in-game |

Technical notes on every game table used (offsets, row layouts, how each was verified) are in
[`docs/FINDINGS.md`](docs/FINDINGS.md).

## Building

Requires Visual Studio 2022 Build Tools (MSBuild) and the .NET Framework 4.8 developer pack.
Run `build_editor.bat`; it writes `build_log.txt` and the program to `TLRPResourceEditor\bin\Release\TLRPResourceEditor.exe`.
On a fresh copy the script first downloads the NuGet packages into `packages/` (needs internet once).

## Using it

1. Point the editor at the game folder (Start tab). It loads the game's installed `winmm.dll` changes automatically.
2. Make changes on any tab.
3. Start tab, **Apply changes to game**, then start the game. The game only reads the mod when it starts.

Changes to characters only affect characters who have not joined yet; already-recruited characters are stored in the save.

## Files changed from the 3.0 source archive

Added:
- `TLRPResourceEditor/Data/ModFiles.cs`
- `TLRPResourceEditor/Data/SaveGame.cs`
- `TLRPResourceEditor/MassBrCsv.cs`
- `TLRPResourceEditor/Models/EquipmentFocus.cs`
- `TLRPResourceEditor/Models/GuestUnion.cs`
- `TLRPResourceEditor/Models/StartingArts.cs`
- `TLRPResourceEditor/Models/StatusEffect.cs`
- `TLRPResourceEditor/ViewModels/EquipmentFocusViewModel.cs`
- `TLRPResourceEditor/ViewModels/GuestUnionViewModel.cs`
- `TLRPResourceEditor/ViewModels/NotNullConverter.cs`
- `TLRPResourceEditor/ViewModels/SaveEditorViewModel.cs`
- `TLRPResourceEditor/ViewModels/StatusEffectsViewModel.cs`
- `TLRPResourceEditor/Views/EquipmentFocusView.xaml`
- `TLRPResourceEditor/Views/EquipmentFocusView.xaml.cs`
- `TLRPResourceEditor/Views/GuestUnionView.xaml`
- `TLRPResourceEditor/Views/GuestUnionView.xaml.cs`
- `TLRPResourceEditor/Views/SaveEditorView.xaml`
- `TLRPResourceEditor/Views/SaveEditorView.xaml.cs`
- `TLRPResourceEditor/Views/StatusEffectsView.xaml`
- `TLRPResourceEditor/Views/StatusEffectsView.xaml.cs`

Changed:
- `TLRPResourceEditor/Data/Changesets.cs`
- `TLRPResourceEditor/Data/Files.cs`
- `TLRPResourceEditor/MainWindow.xaml`
- `TLRPResourceEditor/MainWindow.xaml.cs`
- `TLRPResourceEditor/Models/Equipment.cs`
- `TLRPResourceEditor/Models/Unit.cs`
- `TLRPResourceEditor/TLRPResourceEditor.csproj`
- `TLRPResourceEditor/ViewModels/EquipmentViewModel.cs`
- `TLRPResourceEditor/ViewModels/StartViewModel.cs`
- `TLRPResourceEditor/ViewModels/UnitViewModel.cs`
- `TLRPResourceEditor/Views/EnemyView.xaml`
- `TLRPResourceEditor/Views/EquipmentView.xaml`
- `TLRPResourceEditor/Views/MapSpawnView.xaml`
- `TLRPResourceEditor/Views/MapView.xaml`
- `TLRPResourceEditor/Views/StartView.xaml`
- `TLRPResourceEditor/Views/UnitView.xaml`

---

## Original README (version 2.3, enceler)

### TLRP Resource Editor 2.3

Display and change default values for the PC game The Last Remnant.

* Released under the MIT Licence by enceler, 2016
* Requires C# 6, .NET Framework 4.5

### Libraries used:
  * mahapps.metro (http://mahapps.com/) for the metro-style interface (Ms-PL)
  * Fody (MIT)
  * Fody.PropertyChanged (https://github.com/Fody/PropertyChanged) for auto INotifyPropertyChanged (MIT)

The mahapps.metro library will be embedded in the binary when compiling to create a single-file program. Fody is only used at compile time.
Due to the licence used (GPL2), lzo decompression for assets has been temporarily removed.


### Project structure
    ./                             
        MainWindow.xaml             Entry point for the UI
    ./Data/
        Files.cs                    All filesystem-related operations: read tlr path, look for files, calculate file offsets
        Names.cs                    All string-table related operations: name tables and id-to-name mappings
        UPKFile.cs                  Currently not used; read and process upk/tlr files; extract textures and music
    ./Models/
        Equipment.cs                Table 127 (Equipment)
        Map.cs                      Process map files (spawns, interactions)
        Monster.cs                  Table 259 (Monsters)
        MonsterFormation.cs         Table 123 (Monster Formations)
        Unit.cs                     Table 260 (Friendly Characters) and 270 (Party Talk)
    ./Resources                     Embedded Resources, such as images
    ./ViewModels                    ViewModels used by the Views
    ./Views                         Views


### TO DO:
 * Add map image to map lists; show spawn directly on the map
 * Add details for "Flag"s in spawn rules; possibly display rules directly as a tree
 * Add detail window for automatic changes
 * Add ability to change all default values of all tables
 * Finally add string editor
 * Move all file-writing operations to a single location to remove duplicate code

The MIT Licence (MIT)
Copyright (c) 2016 enceler

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
