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
| Weapon/accessory effects & stats | `equipment_data` (127), `battle_specials_impress` (84) | **Built 2026-12-31**, in-game test pending |
| Enemy drops & rates | `unit_battle_monster` (259), `define_battle_sys_idodds` (98) | **Built 2026-12-31**, in-game test pending |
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
- Saves: `%OneDrive%\Documents\My Games\The last remnant\RushGame\Save\savegameNN`.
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
  unit: Petrification 7, rows 9-12 (Burned/Shocked/Frozen/Acid Burn) = 9, several 1-turn effects. 0 = no fixed length (morale levels, paralysis...).
- **Names corrected 2026-12-31**: the status word table starts at 0x3038C0 (129 entries, km_namen = index). Unit rows = entry row+1,
  union rows = entry row+65. The earlier names were shifted (unit row 8 "Enthralled" is really Petrification; Paralyzed/Silenced/
  Poisoned/Cursed/Enthralled/Decoy are UNION rows 5/6/7/11/13/19). Decoy (row 19, 3 turns) = aggression.
  Union Enthralled (row 13) has duration 0, so **charm length is NOT set by km_count**; where it comes from is still open.
- **"Timeshift" is the slow-motion command feature** ("Press = to Timeshift, slowing the flow of time"), not a
  status; its length is not in these tables (likely exe/UE3 config). "Fear" has no status row named so; possibly
  morale-related or an art ("Terrify Aura" exists as an art name). Ask the poster what they mean.
- "Status Effects" tab: both tables, editable Duration, filter to rows with a duration. Headless test OK.

## Bugs noticed
- `Models/Equipment.cs` LoadData reads SortId/prices without adding the row offset (wrong values; display only).
- (fixed 2026-12-31) `Models/Monster.cs`: the "modified" check looked at the wrong table, so loaded mods were not highlighted.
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

## Weapon/accessory effects - built 2026-12-31 (in-game test pending)
- The .upk stores each table's column list (id, offset, count, min, max, type, name, linked tables) in front of its rows, so
  layouts can be read from the file itself. Row labels (8 bytes each) follow, then the rows.
- **Table 84 battle_specials_impress** @ 0x67A75D (US, usual language delta), 1185 rows x 132 bytes (the tabledump layout gives 130;
  rows are padded to 132). All rows match the tabledump. +0 km_namen = text shown in game (word table 33 "Special Elements",
  @0x2CDF38), +4.. about 110 properties (see Fields in Models/EquipmentEffect.cs). Row 0 = no effect.
- Item -> effect: table 127 +40 km_add_impress = row of table 84. 451 rows are used by items, many shared (e.g. [Weapon] + 5: 57 items);
  61 of them also by battle arts (table 72) or formations (table 78).
- "Make own copy" uses empty placeholder rows (labels st_unit_effect/st_union_effect, rows 719-773 and 783-837 without text): 90 free.
- Item-only settings in table 127: +38 damage type (row of table 83; grades 20/50/100), +44 ushort element bits (1 flame, 2 thunder,
  4 frost, 8 acid, 16 venom, 0x4000 unknown (3 items), 0x8000 instakill), +48 km_set_status = row of table 317 (each row sets one status; -1 none).
  Checked against the game's own weapons: ice blades = Frozen, acid blades = Acid Burn, "Instakill" text = bit 0x8000.
- Some effect texts are labels only (e.g. "Extremely Rare", "Petrify"): the behaviour comes from +44/+48.
- Headless test OK (edit, own copy, reset, save/reload mod; only the intended bytes change).
- Source before this change: backup_original/src_before_effects.

## P5 re-read 2026-12-31: probably FIELD effects, not battle statuses
- Game help text (US .upk ~0x2490A0, harvesting "alert" events): "Rush is covered in a Terrify Aura / Charm Aura / Provoke Aura".
  Labels at 0x4083E0-0x408900: Provoke Aura, Charm Aura, Terrify Aura, and monster states Aggressive, Cowering, Vehement, Slow, Immobilized.
  So the bounty "timeshift / charmed / fear / aggression effect length" = Timeshift + Charm / Terrify / Provoke auras on the field map
  (inferred from the wording; poster has not confirmed).
- No column in the 320 battle tables holds these lengths. **Found 2026-12-31 in the script packages** (RushGame/CookedPC/*.u, UE3 v507/11,
  LZO1X-compressed; offsets below are in the unpacked file):
  - Timeshift = "SpecialRun". Gauge 1.0; `PLANStartup.u` Default__PlanRushPlayerController: fSpecialRunStaminaDec 0.14/s @0x14FEF (= 7.1 s),
    fSpecialRunStaminaHeal 0.07/s @0x1500B (= 14.3 s refill). DefaultGame.ini uses PLANStartup.PlanGameInfo -> this controller.
    RushGame.u RushPlayerController has 0.1/0.2, but these are overridden and not used.
  - Auras: `PLAN.u` PlanFieldAI_Actor.Gather_Accident_Enemy: Target_PC.AddBadCond(10|11|12, 20.0) @0x3D787/0x3D7A5/0x3D7C3.
    10 = Provoke (monsters -> State_of_Berserk), 11 = Charm (State_of_Charm), 12 = Terrify (cower). Applied to monsters in Player_Smell_Check.
    The length is how long Rush carries the aura; a monster already affected keeps its state until it loses him.
- winmm.dll only patches battle tables, so the **Field Effects tab** (Models/FieldEffects.cs, Data/ScriptPackage.cs) patches the two .u files
  itself (originals kept as *.u.backup). Not part of .tlrmod files. Tests on copies OK; not tested in-game: does the game accept the changed files?
- The old Status Effects tab is now called "Battle Statuses" (tables 85/87); probably not what P5 asks for.
- PLAN.u also has the field monster AI (spawn, roam, chase, respawn) - useful for P6 / spawn conditions.

## Enemy drops - built 2026-12-31 (in-game test pending)
- Table 259 unit_battle_monster (208 B/row, all 2344 rows match the tabledump): +140 gold (uint16), then slots
  Always +144, Common +152, Uncommon +160, Rare +168, Very rare +176: item (int32 = table<<16 | row, -1 none), +4 item LEVEL (int8), +5 amount.
  Weekly +184 / Daily +196: item, +4 level, +5 amount, +6 own chance %, +8 magazine needed (int16, key item row: 226-255 "<family> Weekly",
  256-285 "The Daily <family>"). The old view showed the level as "chance".
- Item tables: 127 equipment, 137 consumables, 138 components, 139 captured monsters, 136 key items (2 monsters only).
  Level used by the game: 99 for everything except weapons/shields (0).
- **Rates**: table 98 define_battle_sys_idodds @ 0x6AD0C1 (US, usual delta), 32 rows x 16 B: +0 chain, +2 exp bonus, +4 enemies defeated for next
  level, +6..+9 common/uncommon/rare/very rare %, +10 bonus rolls, +11 bonus items, +12 gold % (uint16). Base 45/30/15/3 = Fandom wiki "Monster Drops".
- What captured monsters split into is separate (table 139 item1-4, num, odds); not in the editor.
- Source before this change: backup_original/src_before_drops.

## Arts stats (bounty "Ability to modify arts", 120K)

Table 72 `battle_action_data`, 0x5F5537 (US), 2760 rows x 164 bytes. One row per art, tier (I-V) and version. All numeric columns match pollyzoid's tabledump. New files: `Models/BattleArt.cs`, `ViewModels/ArtStatsViewModel.cs`, `Views/ArtStatsView.xaml` (tab "Arts").

| Offset | Column | Shown as |
|---|---|---|
| 12 i16 | sub_category (table 68) | group filter: styles, mystic schools, items, Weapon Arts 21, Unique Arts 22, Monster 23/24 |
| 18 u16 / 20 i8 / 21 i8 | skill_type / skill_lv / skill_arts_direction | same art / tier / version |
| 66 i16 | add_attribute (table 83, -1 = weapon's) | Damage type |
| 68 i16 | add_impress (table 84) | Special effect |
| 72 bits | internal_attr 1 flame, 2 thunder, 4 frost, 8 acid, 16 venom | Element |
| 76 / 78 i16 | set_status (table 317) / reset_status (table 318) | Inflicts / Removes status |
| 83 / 84 / 85 u8 | cost_ct / cost_ap / act_range | Time cost / AP cost / Range |
| 86, 88, 90, 92 | use_item1, num, use_item2, num (table 137) | Uses item |
| 94 u16 | physics_power | Knockback force |
| 97 / 98 / 99 u8 | at_power / at_index / logic_power | Power / Power index / AI weight |
| 100 / 101 / 102 u8 | cr_rate / rg_rate / at_rate | Critical chance / RG rate / Effect chance |
| 104 u16 | moral_index | Morale change |
| 126-130 u8 | hit01-05_dmgrate | Damage per hit % |

Not confirmed in game: the meaning of at_rate (effect chance: 100 on buffs and cures, 20-50 on ailments), cost_ct, logic_power, at_index and rg_rate is read from the column names and values.
Status sets 37-50 (317) and 37-40 (318) combine several statuses.

## Formations (bounty "Ability to modify formations", 120K) - built 2026-12-31 (in-game test pending)

New files: `Models/BattleFormation.cs`, `ViewModels/FormationsViewModel.cs`, `Views/FormationsView.xaml` (tab "Formations").

**Table 78 `battle_jin_data`**, 0x66D1AD (US), 346 rows x 72 bytes, one row per level (I-III) and upgrade. All rows match pollyzoid's tabledump.

| Offset | Column | Meaning |
|---|---|---|
| 0 i16 | namen | word table "Formation" (31) |
| 4 / 5 u8 | jin_type / jin_lv | family (all upgrades of a line share it) / level 1-9 |
| 6 u8 | argument | 1 = rows 303-332 and 345: enemies, guests, summons |
| 8 i32 | need_daiji | key item that unlocks it (table 136 row, 306 = Melee Stance) |
| 12-24 u8 | need_hero01-13 | members needed: Special, Not Special, The Seven, Male, Female, Mitra, Yama, Qsiti, Sovani, Physical, Mystic, Speed, Recovery |
| 26 i16 | jin_formation | first of 5 rows in table 79 |
| 28 i16 | selected_front_ratio | % chance the front rank is targeted (100 = all front, 0 = all back) |
| 32 / 34 i16 | add_impress_1/2 | special effect (table 84), always equal; the editor writes both |
| 36 + 7*member | butsu_ap, butsu_ac, mgc_ap, mgc_ac, str, int, spd | percentages, 100 = normal |

Which traits a character has: table 264 `unit_emblem` (hero01-13), linked from table 262 `km_emblem_id`.

**Table 79 `battle_jin_formation`**, 0x6742E8 (US), 490 rows x 4 bytes, 5 per shape. +0 rank (0 front, 1 back), +1 square on a 5x5 grid (high half = row, 0 = front; low half = column). All levels of a formation share a shape.

The other languages use the same deltas as tables 72 and 84 (not checked against those files).
Not confirmed in game: that swapping the unlock key item makes a formation selectable, and how the game picks a level when several qualify.
Most rows of table 123 use formation 0 (Melee Stance), so editing it can affect enemies.

## Adding roaming monsters (P6, "Ability to add roaming monsters to maps", 100K) - built 2026-12-31, CONFIRMED IN GAME 2026-12-31

New files: `Data/LevelPackage.cs`, `Data/EnemySet.cs`, `Models/AddedMonsters.cs`, `ViewModels/AddMonstersViewModel.cs`, `Views/AreaDrawing.cs`, `Views/AddMonstersView.xaml` (tab "Add Monsters"). `ScriptPackage.Compress` packs a whole package.

**How the game places monsters**
- Level `MAP/FIELD/xxx/xxx_nnnn_MP1.tlr` holds markers: actors of class RushPawnFieldDummyE2s / E2l with `m_DummyID`, `Location` and two components.
- `PLAN/MAP/FIELD/xxx/xxx_DATA_000.upk`, object `xxx_ene_set` = the monster list. Each marker takes the FIRST row with its area, its id and a true condition
  (TLR.exe 0x11352390, called from 0x1161E9B0). One marker = one monster, so adding a monster needs a new marker and a new row.
- The number of rows comes from the size of the row block (0x11648050), so the list can grow.

**ene_set** (after a 32-byte property header): directory of (block, offset) pairs, 1 = columns (30), 2 = rows (80 bytes), 3 = texts, 4 = conditions.
Row: +0 area text, +4 condition offset, +8 marker id, +12 model text, +16 enemy group (km_entry_id of table 123), +20 name,
+40/44/48/52 spawn/roam/action/trigger state names of PLAN.u PlanFieldAI_Enemy, +62/64 spawn range min/max, +66 respawn seconds.
Conditions: 8-byte nodes {op, left, right, kind, int value}; op 1 =, 3 >, 4 >=, 5 <, 6 <=, 7 and, 8 or, 9 variable, 10 number.
Variable kind 0 no. 0 = story progress; kind 6 no. 136/137/138 = the random "seeds" 0-99; kinds 3, 6, 7, 8 with numbers 4180+ = flags.

**What the editor writes**
- Ids 163-193 for new markers: no level of the game uses them (used: 1-162 and 194-250). Up to 31 per area.
- Marker = copy of an existing marker of the level (3 exports), network index -1, added to Level.Actors. Texture2D, SoundNodeWave and StaticMesh
  objects contain their own file position and are corrected. Places offered are the RushFieldPathNodeMove points, +37 units height.
- Row = copy of one of the game's rows for that monster. Rows with rare/quest/special behaviour get Spawn/Roam/Action/Trigger_Basic(_Lift)_0.
- Files are written directly (winmm.dll only patches battle tables), originals kept as `*.backup`. Not part of .tlrmod files.

**Checked outside the game:** 250 monsters in 83 of 85 areas; 241,074 objects compared with an independent reader, only the intended bytes differ;
removing everything gives back the original files byte for byte. Not possible: ESB_0101 (no walking paths), YFD_0101 (no usable marker).
Confirmed in game 2026-12-31: 5 Imps [310] added to Blackdale area 0101; the changed level and list load and the user reports it works.
This also shows the game accepts packages packed by `ScriptPackage` (LZO blocks without real compression), which the Field Effects tab uses too.
Not confirmed in game: monsters from other maps (the model is looked up by name in one global table) and the 8 levels with embedded textures and sounds.

## New interface - built 2026-12-31 (needs a build and a look)

- Side menu instead of tabs (`ViewModels/MainWindowViewModel.cs`: NavPage/NavGroup; the TabControl is still there without headers, page order = the constants in that file), home page, Apply button always visible.
- World map page (`Views/WorldMapView.xaml`, `Views/WorldMapDrawing.cs`, `ViewModels/WorldMapViewModel.cs`) replaces Maps and Add Monsters. New: swapping a game monster for another one.
- Drawings: `Views/Charts.cs` (BrChart on Enemies, ArtFamily on Arts), colored percentages on Formations.
- **Minimaps** (`Data/MiniMaps.cs`): `PLAN/FIELD_DATA/P_FIELD_DATA.upk`, object Data_map, 80 bytes per area: +0 name, +4 row of word table 49 "City Locations"
  (area names, -1 = none), +16/+20 world X/Y of the upper left corner, +32/+36 size in world units (down, across), +40/+44 texture package and texture.
  Textures are DXT1 in `PLAN/MAP/FIELD/xxx/xxx_0000_NV0.upk`. Screen right = world +Y, screen up = world +X. All 85 areas have one; other floors (NV2...) are not shown.
- Swapped monsters: the row keeps its marker and condition; model, group, name and size come from the chosen monster. Normal rows also take its behaviour, rare and quest rows keep theirs.
- Source before this change: backup_original/src_before_ui. No longer used: AddMonstersView, AddMonstersViewModel, AreaDrawing, MapSpawnView, MapSpawnViewModel.

## Pictures of characters, enemies, weapons and items - built 2026-12-31 (needs a build and a look)

Files: `Data/GamePackage.cs` (objects, properties, references into other packages), `Data/GameTexture.cs` (DXT1, DXT5, G8), `Data/GameModel.cs` (SkeletalMesh reader and a small
software renderer), `Data/GamePictures.cs` (which picture belongs to what), `Views/Pictures.cs` (controls GameImage and ModelView). No game pictures are stored in the editor or the source:
everything is read from the game folder when it is shown.

- "Look" = row of table 262 (128 B): +8 mesh, **+12 km_material_id = color version**, **+108 km_face_id**. Table 259 / 260 +0 km_chara = that row.
- `MENU/US/RES_FUNC_DAT_US.upk` lists number -> picture: face_menu and face_battle (0-153), face_battle_mons (1000-1106), icon_item (11-99), icon_skill, icon_emblem.
- Pictures in `MENU/INTER`: MENU_9200_00 portraits 128x128, 9200_10 and 9200_51 narrow faces 128x32 (upper 24 rows used), 9100_00 icons 32x32, 9300_00 emblems.
- A face picture is named after the model (me1v_1_mk0010_2 -> `CHR/MK0010_00_00.upk`). If the row's label holds a model code that has a file, that one is used.
- Equipment (127): +4 km_primary_model = row of table 130 (98 weapon models, codes in GamePictures.cs), +6 color version, +16 km_icon. Models in `CHR/WA..WG, WK, WR_000000000.upk`.
  Icon columns of the other item tables: 137, 138, 139 at +6; 136 at +8; arts (72) at +8.
- SkeletalMesh v507: bounds, materials, origin, rotation, bones (48 B), depth, detail levels: sections (10 B: material, chunk, first index, triangles), indices (ushort),
  3 bone lists, chunks: first vertex, rigid vertices (33 B), soft vertices (40 B): place 12 B, tangents 3 x 4 B, texture place 8 B, bones.
- Color picture of a material = texture with "_DI" in its name from ReferencedTextures; holes come from following OpacityMask when BlendMode is not opaque.
  Versions B-D of weapons are the A texture with a coat of metal (WEP_CV1-3), shown as a tint.
- Checked outside Windows: all 2344 monster and 404 character rows have a face; all 1238 looks load a model; all 1185 weapon rows load a model (4 monster-only weapon models have none).
  Models stand in their stored pose (arms out). 3 guest rows have no portrait, their narrow face is shown.
- Source before this change: backup_original/src_before_pictures.

## Enemies page: enemy -> groups, and "Change many" - built 2026-12-31 (needs a build and a look)

- `Models/EnemyKinds.cs` (GroupPlaces, EnemyKind), `ViewModels/EnemyBrowserViewModel.cs`, `ViewModels/EnemyBulkViewModel.cs`. 2739 groups = 433 enemy names.
- Where a group is used: the maps' monster lists (977 groups), otherwise the row's label (5 labels of 8 bytes per row, right before table 123):
  QExxxx quest (338), EVxxxx story (318), DLC (56), mons_/uniq_mons/magic_square general entries (412), "@" no label (586), map code but not on a map (31), tests of the developers (18).
- Battle rank belongs to the group's units (table 123); HP, stats, defenses, gold and drops belong to the monster entry (table 259), which several groups can share.
- **Bug fixed (was in the original editor):** swapping, adding or removing a unit wrote the monster number as 4 bytes at +26 and so set the first BR range (+28/+29) to 0; it is 2 bytes.
  Battle ranks now move along with their unit, and added units get theirs written.
- Checked outside Windows: only the wanted bytes change, undo and "original numbers" give back the exact original, every monster entry is changed only once.
- Source before this change: backup_original/src_before_groups.
