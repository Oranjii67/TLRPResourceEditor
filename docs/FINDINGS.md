# TLRP Resource Editor 3.0 – findings (2026-11-11)

## How the editor works
- Reads default values from `CookedPC/PLAN/Battle/PLAN_BTL_DT_US.upk` (table offsets hard-coded per language in `Data/Files.cs`).
- It does **not** rewrite game files. Edits are a list of changes (`Data/Changesets.cs`):
  `(table index, offset inside table, bytes)`, plus player speed and battle turbo.
- On "apply", it copies the embedded `winmm.bin` (a native proxy DLL, **no source included**) into the game
  folder as `winmm.dll` and stores the change list inside it as a resource. The game loads that DLL, which
  patches the tables in memory (see `Data/Memory.txt`).
- Consequence: any table the game has can be modded with **no change to winmm.dll** – only the editor UI
  and knowledge of the table layout are needed.
- Mod sharing already partly exists: "Import TLRMod winmm.dll" reads the change list back out of a winmm.dll.
  Missing: a standalone mod file and a human-readable export (CSV/JSON).

## Save file (`savegame18`)
- Header `SAVE`, version 1, size at 0x08, **SHA-1 at 0x0C = SHA-1 of bytes 0x20..end** (verified).
  So saves can be edited and re-signed.
- Layout notes in `Data/Savegame.txt`: table 237 Unions (8×84), table 245 Units (404×420), arts, etc.
  Guest/party units that already joined live here, so changing their defaults may need a new game or a save edit.

## Feature → where it likely lives
| Feature | Location (best guess from table names) | Status / difficulty |
|---|---|---|
| Per-unit BR in multi-unit enemy unions (main job) | `entry_monster_union`, 5 units × 48 bytes, each with its own BR ranges | **DONE – confirmed in-game 2026-11-11** (union [0] Jhana Fighter: unit 1 BR 50 was far stronger than unit 2) |
| Guest union BR/stats (P1) | `entry_party_set` (124) → `unit_battle_pc` (260) | **Built 2026-11-11**: "Guest Unions" + "Characters" tabs, edits via change list. Headless test OK; in-game test pending |
| Equipment focus BR (P2) | `unit_growth_aim_weapon`, `unit_growth_aim_accessory` | Table – feasible |
| Equipment request cooldown (P3) | maybe `define_battle_sys_aim_eq`, else exe | Unknown – investigate |
| Expanded mass BR import (P4) | `MassImportParser.cs` + `entry_monster_union` fields 2/3 + bonus | Easy |
| Timeshift/charm/fear/aggression length (P5) | `battle_status_unit`, `battle_status_union`, `battle_status_set` | Table – likely feasible |
| Add roaming monsters (P6), event encounters, spawn conditions | map `*_DATA_000.upk` (`Models/Map.cs`) | Editing existing: medium. Adding: hard |
| Starting arts/class/BR/stats | `unit_characters`, `unit_growth_skill`, `unit_growth_preset_param_lv`, table 257 | Partly done |
| Weapon/accessory effects & stats | `equipment_data` (127), `define_eqbind_effect` | Stats done; effects to map |
| Enemy drops & rates | `unit_battle_monster` (259), `define_battle_sys_drop_max`, `item_mons` | To map |
| Arts stats | `battle_action_data`, `battle_action_rank`, `unit_action_*` | Table – feasible |
| Formations | `battle_jin_data`, `battle_jin_formation` | Table – feasible |
| Disable auto weapon upgrade / manual equip for non-Rush | `unit_growth_aim_weapon` or exe | Unknown |
| Run speed fix | applied by `winmm.dll` (no source) | Needs DLL reverse-engineering or a rewrite |

## Guest unions (researched 2026-11-11)
- Source of column names: pollyzoid/tlr-resources `tabledump/*.csv` (every table, with field names/types).
- **`entry_party_set` (table 124)**: 357 rows grouped by event label (`Event_00`…`Event_08`,
  `Event_GUEST_EV0310_001`, `Event_GUEST_EV0720_001`, `quest_guest_01..`). Each row = one unit slot:
  `km_union_id` (which union), `km_union_jin` (formation), `km_unit_id` (slot 1–5),
  `km_guest_label` (row in table 260, -1 = empty).
- **`unit_battle_pc` (table 260)**, 404 rows × 232 bytes, at file offset 0xC78AEB (US). Verified in this install.
  `+5 km_party_guest`, `+12 km_base_lv` (= starting BR, 1 byte), `+16 hp`, `+20 ap`, `+25 str`, `+26 mgc`, `+27 spd`…
- Many guest slots use guest-only rows (`pt_set_ev01_01`…, `pt_set_EV0310_*`, `pt_set_EV0720_*`) → safe to edit.
  Others reuse main characters (David, Emma, Torgal, Blocter, Pagus, Emmy, Irina, Violet, Gabriel…) →
  editing those changes the character everywhere.
- The editor's Unit tab is hidden because `Models/Unit.cs` still writes straight into the .upk (2.x style)
  instead of using the change list. It also writes BaseRank as 4 bytes although the field is 1 byte.

## Save editor (built 2026-11-11)
- Saves: `%OneDrive%\Documents\My Games\The last remnant\RushGame\Save\savegameNN` (this PC).
- Table 245 `t_unit_param` at 0x3D9CC, 404 rows × 420 bytes, row = table-260 row. **Packed** layout (no padding),
  `km_add_impress` is 11 shorts. Verified offsets (row-relative): is_appear 0, party_member 1, union 8, class 9,
  HP level 18 / base(x100,int32) 19 / now(int16) 23, AP 29/30/34, AP charge base 36 now 38,
  Str 44/45(x100,int16)/47(byte), Int 52/53/55, Spd 60/61/63, Unique("idn") 68/69/71, tension base 121 now 123.
- Each stat has its own level; at creation all levels = the character's starting BR (km_base_lv).
- "Save Editor" tab: open save, edit value+level per stat, write → backup `savegameNN.backup-N` + SHA-1 fix.
  Round-trip test on a copy: only the edited bytes change, checksum valid.
  **Confirmed in-game 2026-11-11**: Rush shows HP 9999, AP 999 (+30), Str/Int 255, Spd 150 after loading the edited save.
- Editor limits: HP 9999, AP 999 (union caps), levels/BR 99, AP charge 50, Spd 150, other stats 255.
- **Battles read the formation copies** `km_*_jin` (row +145 hp, +147 ap, +149 ap charge, +151 str, +152 mgc,
  +153 spd, +154 unique; +155..158 atk/mys/def/mdef incl. weapon). Found 2026-11-11: union showed 669 HP =
  Rush's OLD 288 + Emma 381 because jin wasn't updated; the game refreshed jin later (menu/save). Save Editor now
  writes jin = new value + existing formation bonus. Weapon edits still rely on the game's refresh for +155..158.
  **Union totals**: battles start from save table 237 t_union_param (8 × 84 bytes @0x25C6C, packed):
  +0 enable, +12..21 member ids, +22/+24 HP base/now, +26/+28 AP, +30/+32 AP charge = plain sums of the members'
  jin values (HP cap 9999, AP cap 999). Verified on savegame18: unedited unions 1609/1308 HP reproduce exactly.
  Write Save now recomputes all active unions (repairs saves edited by older builds, e.g. Rush's union 950 → 9999).
  **Confirmed in-game**: after the refresh Rush's troop shows the high HP in battle. Weapon edit on an owned
  Broadsword (ATK/MYS/DEF/M.DEF 100) also confirmed in the equipment screen.
- Not yet: union table 237 (union HP/AP aggregates) – may be recalculated by the game; check in-game.

## Equipment focus (P2) and request cooldown (P3) – built 2026-11-11
- Table 95 `define_battle_sys_aim_eq` @ 0x6ACB80 (US), 4 bytes: forced_change_eq 10, **need_btl_count 10 (= cooldown)**,
  phy_shift 60, mgc_shift 60.
- Table 266 `unit_growth_aim_weapon` @ 0xCDADB8 (US), 903 rows × 100 bytes: +0 type (1 bal/2 phy/3 mys), +1..3 pad,
  then 16 steps × (int16 BR, int16 main id, int16 off-hand id). NOTE: file stores these as int16 although the
  tabledump says UCHAR. Paths = 3 consecutive rows. Same offsets (with the usual language delta) in all 6 languages.
- Table 260 links: +214 km_aim_weapon (first path row), +216/+218 accessory paths (table 265 = stat weights, not BR steps),
  +220/221/222 focus unlocked (bal/phy/mys), +223 km_end_of_the_rainbow (BR at which requests stop).
- "Equipment Focus" tab: request settings + per-character path editor (16 steps, equipment names shown).
  Headless test OK; in-game test pending. Paths can be shared (David's path 123 is used by 2 rows).

## Equipment stats – built 2026-11-11
- Table 127 `equipment_data` @ 0x78AB19 (US), 1515 rows × 128 bytes. Offsets matched column-by-column with the
  tabledump for all rows: namen 0, sortid 18, price 20, sell 24, break_cost 28 (uint32), no_sell 32, no_break 33,
  category 36, add_attribute 38 (Modifier; 1 = Slash), add_impress 40, ct 56, ATK 57, MYS 58, DEF 59, M.DEF 60,
  eva 61, m.eva 62, crit 63–66, critical_lv 68, eq_rank 109, eq_not_aim 110, focus weights 115–124.
- "Equipment" tab rebuilt on the change list (old one wrote to the .upk and mis-read prices/EquipStyle).
  Shows which characters' focus paths request the item. Headless test OK; in-game test pending.
- Owned weapons in a save keep their own stats (save table 242, 2 slots/character, ~80 values each:
  eq_label low word = item id; ATK/MYS/DEF/M.DEF as base/now/battle).
  **Save layout verified 2026-11-11** (packed, *_battle fields NOT stored, 120-byte stride @0x25F0C):
  label 0 (int32), exp 4, level 8, ATK base 9 (int16)/now 11 (byte), MYS 12/14, DEF 15/17, M.DEF 18/20,
  phy guard ratio 21/23, mgc guard ratio 24/26, crit on 27/28, crit success 29/30, crit def 31/32, crit def success 33/34.
  454 of 459 used slots in savegame01 equal the item's table stats (others upgraded/special).
  Character row (save table 245) +127 eq_id_main / +129 eq_id_sub = slot numbers.
  Save Editor now edits main/off-hand ATK/MYS/DEF/M.DEF + crit and can reset a slot to the item's table stats.
  Round-trip on a copy: only the edited bytes change. In-game test pending.
- Observation: Bluesteel eq_rank = 180 = its "At BR" step in Emma's path → path step values may be on the
  equipment-rank scale, not battle rank. Verify in-game.

## Mod files and auto-load – built 2026-11-11
- Startup loads the installed Binaries\winmm.dll change list before reading data (tabs show what the game uses).
- Start tab: Save Mod File (.tlrmod = same binary as the winmm.dll SETTINGS resource), Load Mod File
  (replace or merge; merge = loaded mod wins on conflicts), Export as CSV (one line per changed field with
  readable description, e.g. "[111] Combat Rapier: ATK"), Clear All Changes.
- Changesets now keeps a per-byte overlay so reads are correct for merged/imported blocks; Unfreeze accepts
  "Export Optimized" files (header byte 0xFF) which were previously rejected.
- Limitation: a block merged by Export Optimized shows as one CSV line (e.g. ATK+MYS as a 2-byte value).

## P4 expanded mass BR import – built 2026-11-11
- `MassBrCsv.cs`: CSV columns union, unit (1-5/all), monster, br_min, br_max, br2_from_player_br, br2_min, br2_max,
  br3_from_player_br, br3_min, br3_max, bonus_min, bonus_max, max_br. Blank = unchanged, +N/-N relative,
  separators , ; or tab, '#' comment lines, any column order. Errors reported per line; good lines still apply.
- Start tab: "Export BR Spreadsheet..." writes all 5454 enemy units with current values (template);
  "Mass Import Enemy BR" accepts .csv (new) or .br.py (old, unchanged behaviour).
- Fixed old importer crash when a .br.py names a unit slot the union doesn't have (code fix; not run).
- Headless test: every field lands on the right byte of entry_monster_union.

## P5 status effect durations – built 2026-11-14
- Table 85 `battle_status_union` @ 0x6A2699, table 87 `battle_status_unit` @ 0x6A7EF0 (US; usual language delta),
  64 rows × 80 bytes: +0 namen, +2 help, **+8 km_count = duration in turns**, +60.. behaviour flags.
- Durations in the game data: union 3 turns (provoke, no-deadlock, 14 stat buffs/debuffs), 5 turns (rows 5,6);
  unit: Enthralled 7, rows 9-12 = 9, several 1-turn effects. 0 = no fixed length (morale levels, paralysis...).
- Names: unit rows 0-58 via word_battle_status (file run @0x306472, 60 entries, entry = namen). Union rows have
  namen 65-128 which point past that run → labelled by behaviour flags (row 19 = provoke/aggression:
  union_logic_come_target; row 13 = enthralled union: act_target_change). Not confirmed in-game.
- **"Timeshift" is the slow-motion command feature** ("Press = to Timeshift, slowing the flow of time"), not a
  status; its length is not in these tables (likely exe/UE3 config). "Fear" has no status row named so; possibly
  morale-related or an art ("Terrify Aura" exists as an art name). Ask the poster what they mean.
- "Status Effects" tab: both tables, editable Duration, filter to rows with a duration. Headless test OK.

## Bugs noticed
- `Models/Equipment.cs` LoadData reads SortId/prices without adding the row offset (wrong values; display only).
- `Models/Monster.cs` ~L120–127: the "modified" check looks at `entry_monster_union` instead of `unit_battle_monster`.
- `Changesets.OptimizedFreeze` writes 0xFF in header byte 7, but `Unfreeze` requires 0 → optimized DLLs can't be re-imported.
- `Files.CalculateOffsets` is unfinished; new tables need their offsets (pollyzoid's tlr-resources should document the table directory).

## Environment
- .NET SDK present; no Visual Studio / MSBuild (the project is .NET Framework 4.5 WPF + Fody → needs VS Build Tools).
- The Last Remnant not found in the default Steam library.

## Focus-question BR ("which focus?" prompt) – found 2026-11-30
- Table 270 `unit_growth_party_talkmes` @ 0xD148F5 (US; offsets for all languages already in Files.cs), 57 rows × 136 bytes,
  C-aligned, no label stored (row starts at km_A_mes). Rows = characters (0 David, 1 Emma, 2 Blocter, 3 Pagus, 4 Torgal…).
- **+90 km_D3_btl_rank = BR of the 1st focus question, +113 km_D4_btl_rank = BR of the 2nd** (1 byte each).
  Each has 3 choices with aim_type 1/2/3 (Balanced/Combat/Mystic) at +100/+106/+112 and +122/+128/+134.
  +42 D1 / +66 D2 = mystic/item art questions (already in the editor's Talk class).
- Examples: Emma 8/36, David 18/56, Blocter 17/49, Torgal 17/52 – matches rekka-chaos "Focus 1/Focus 2" table.
  Verified 513 fields (57 rows) against pollyzoid tabledump in both live and backup_original .upk: 0 mismatches.
- Not in the editor yet: add FocusBR1 (+90) / FocusBR2 (+113) to `Models/Unit.cs` Talk class + UnitView/EquipmentFocusView.
- Also confirmed: table 266 step columns are named km_btl_rank_N in the tabledump → path steps ARE battle rank
  (values up to 250; BR is not capped at 99). The three paths of a character share the same BR steps.

## Starting arts and class – built 2026-11-30 (needs build + in-game test)
- Table 260 (characters): +10 km_chara_class (int16 → row of table 263 = class), +106/+108/+110 km_preset_act_arts/_magic/_item
  = id of the character's starting-art SET. The km_*skill_* level columns (+70..+95) are 0 for every character (unused).
- Starting-art sets: table 255 unit_action_arts @0xBECAAE (413 rows × 40 B, 16 slots), 257 unit_action_magic @0xBF5A02
  (518 × 24 B, 8 slots), 256 unit_action_item @0xBF1C44 (456 × 24 B, 8 slots). Row: +0 set id, +2/+3 BR min/max (always 0/255),
  +4 row count (first row of a set), +6 growth category, +8 action ids (-1 empty, packed, no gaps).
  Categories: 1 One-Handed, 2 Power Grip, 3 Dual Wield, 4 Two-Handed, 5 Quad Wield, 6 Dual Power Grip, 7 Dual Two-Handed;
  14 Invocations…20 Arcana; 21 Herbs…26 Traps. Every stored art is in its row's category (checked).
- Table 72 battle_action_data @0x5F5537, 2760 rows × 164 B: +0 namen, +12 sub_category, +14 weapon type, +44 growth category
  (verified all rows). Names: word table found at runtime by its "＠Actions dummy" label (entries: int32 len + UTF-16 + 0x96 bytes).
- Examples: Emma = Knee Splitter (1H) + Devil's Due (DW) + Restore; Torgal = Quad Slice + Fury Blow + Mystic Missile.
- Shared sets: empty placeholders arts 0/1, magic 98, item 165 are used by 169/207/262 entries → editor locks them;
  mercenary sets shared by up to 25. Editor shows who shares a set and can switch a character to another set.
- Offsets for 72/255/256 added to all 6 languages with the usual per-language delta.
