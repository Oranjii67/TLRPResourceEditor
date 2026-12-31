# The Last Remnant Editor: how to use every page

*Guide for version 3.0.4beta, 31 December 2026*

## The basics

Every change follows the same three steps:

1. Open a page from the menu on the left and change what you like.
2. Click **Apply to game** at the bottom left.
3. Start the game. If it was already open, close it and start it again.

The text above the button tells you where you stand. “Not in the game yet” means you still need to click it. “The game has all of them” means you are done.

**Click Apply to game before you close the editor.** Changes you have not applied or saved as a mod file are lost.

Three pages do not use that button. They have their own save button, and the top right corner of the page says so:

| Page | Button to click | What it changes |
| --- | --- | --- |
| World map | Save to game | The map files |
| Field effects | Save to game files | Two script files |
| Save game editor | Write Save | One of your saved games |

Close the game before you save on these three pages. The editor keeps a copy of the original files.

### When you see a change in the game

| You changed | Works with your current save? |
| --- | --- |
| Enemies, drops, arts, formations, battle statuses | Yes, after restarting the game |
| World map, field effects | Yes, after restarting the game and entering the area again |
| Stats of a weapon or accessory | Only for copies you get from now on. Copies you already own keep their old stats. |
| Characters (starting stats, class, arts) | Only for characters who have not joined yet. For Rush, start a new game. |
| Guest unions | Only with a save from before the guests join |

To change characters or weapons you already have, use the **Save game editor**.

### Useful everywhere

- Search boxes accept part of a name. Most also accept the number in brackets, such as `310`.
- Drag a 3D model to turn it. Double-click it to put it back.
- Rest the mouse on a name or box to see an explanation, where there is one.
- Orange usually marks something you changed.

## World map

This page shows which monsters roam where, on the game’s own minimaps. Choose a map in the first box at the top and an area in the second.

| Dot | Meaning |
| --- | --- |
| Red | A monster of the game |
| Red with a ring | A rare or quest monster |
| Orange | A monster you swapped |
| Blue | A monster you added |
| Small grey | A free place where you can add one |

Turn the mouse wheel to zoom and drag to move the map. **Show all** fits the whole area again. Rest the mouse on a dot to see the names and faces of its monsters.

Some dots have no corridor around them. They are on another floor, which the minimap does not show.

### Swap a monster

1. Click a red dot. The box on the right lists every monster that can appear there, and when.
2. Click the one you want to replace.
3. Under **Monster to add or swap in**, search for the new monster and click it.
4. Click “Replace with …” in the box above.
5. Click **Save to game**.

Only one of the listed monsters is there at a time: the first whose conditions are met. The new monster keeps the conditions of the old one. **Put original back** undoes the swap.

### Add a monster

1. Click a small grey dot.
2. Pick a monster from the list on the right.
3. Set the three numbers below, or leave them as they are.
4. Click “Add … here”, then **Save to game**.

| Setting | What it does |
| --- | --- |
| Chance to be there (%) | Drawn again each time you enter the area |
| Comes back after a battle (seconds) | Most monsters of the game use 120 to 720 |
| From story progress (0 = always) | The monster appears only from that point of the story |

You can add up to 31 monsters per area. Two of the 85 areas cannot take any.

### Remove what you did

- One added monster: click its blue dot, then **Remove**.
- Everything on all maps: **Put all maps back to normal**, then **Save to game**.

**Edit its stats and drops** opens the selected monster on the Enemies and drops page.

## Field effects

This page sets how many seconds Rush’s effects last while you walk around the map. They are not battle effects.

| Setting | Original | What it does |
| --- | --- | --- |
| Timeshift | 7.1 s | How long time stays slowed |
| Timeshift refill | 14.3 s | How long the empty gauge takes to fill up. Lower is better for you. |
| Provoke Aura | 20 s | Monsters that notice Rush get angry and chase him |
| Charm Aura | 20 s | Monsters that notice Rush become charmed |
| Terrify Aura | 20 s | Monsters that notice Rush cower |

1. Close the game.
2. Change the seconds.
3. Click **Save to game files**.

The time for an aura is how long Rush carries it. **Restore originals** puts the two original files back. **Reload** shows what the game files hold now.

These changes are not part of mod files, so someone who loads your mod file does not get them.

## Enemies and drops

Pick an enemy first, then one of its groups. A group is one battle: who fights in it, how strong they are and where you meet them. The same enemy usually has many groups.

1. Under **1. Pick an enemy**, search by name, place or group number, for example `imp`, `blackdale` or `310`.
2. In the list below it, click a group. Each one shows its units, its battle rank (BR) and its place.
3. At the top right, click one of the **units in this group**. The first tabs below show that unit.

Next to the units you can add a unit (**➕**, up to five), remove the selected one (**➖**, the first must stay) or change it into another enemy (**✸**).

Two kinds of numbers behave differently:

- **Battle rank** belongs to this group only.
- **HP, other stats, defenses, gold and drops** belong to the enemy itself. If other groups use the same enemy, they change too. An orange note tells you how many.

### Encounter tab: battle rank

| Box | Meaning |
| --- | --- |
| Default BR range | The enemy’s BR, between these two numbers, until the second range starts |
| Second and third BR range | Used once your own BR reaches **Starting at player BR** |
| Bonus BR | Extra BR range added on top |
| Max BR | The enemy’s BR limit; 0 means no limit |
| Use Default BR Range Only | Gives all three ranges the first range |

The chart shows the result. Boxes above the dashed line mean the enemy has a higher BR than you.

### Stats tab

Change HP, AP, strength and the other base stats, the nine defenses, and the enemy’s weapons (**✸** next to Mainhand and Offhand). The game adds more to the base stats as the BR rises.

### Change many tab

This changes many enemies in one go.

1. Choose who: this group only, every enemy of this name, or every enemy the search on the left found. With an empty search box, that is every enemy in the game.
2. For each stat you want, choose **multiply by**, **add** or **set to**, and type a number. To lower a stat, add a number below 0 or multiply by less than 1.
3. Compare **Now** and **After**.
4. Click the **Change … groups** button.

**Undo last change** takes back the last step. **Put original numbers back** restores the game’s own values for the enemies you chose, including changes you made to them earlier.

### Drops tab

Each enemy has seven slots: always, common, uncommon, rare, very rare, and two that need a magazine.

1. Click a slot.
2. Search for an item on the right and click it.
3. Click **Use for selected slot**, then set the amount. **Empty slot** removes the item.

The two magazine slots have their own chance, and Rush must own the magazine shown below the list. The gold is at the top.

### Drop rates (all) tab

These chances apply to every enemy in the game. They are normally 45% common, 30% uncommon, 15% rare and 3% very rare.

- Double-click a cell to change one number.
- To change all four chances, type a number next to **Multiply all four chances by** and click **Multiply**.
- Defeating more enemies in a chain raises the level. Each level has its own row.
- **Reset to original** restores the whole table.

## Characters

This page sets what a character has when they join you. Characters who are already in your party keep what is in your save.

Pick a character on the left. Then change:

- **Battle Rank and class.** The game may change the class later, depending on what the character does in battle.
- **Base stats:** HP, AP, AP per turn, strength, intellect, speed, unique and tension.
- **Starting arts:** the arts they already know when they join.
- **Arts they offer to learn later:** which mystic and item art they ask about, and at which BR.

### Change the starting arts

1. Choose the tab for the kind of art.
2. In a box such as One-Handed, click **+ Add art**, then pick the art from the list. **x** removes an art.

Arts are stored in sets, and several characters can share one set. A note tells you who else uses it. To change only one character, choose another set at **Uses art set**. Some characters use an empty placeholder set that is locked; choose another set first to give them arts.

## Guest unions

Guest unions are the groups that help you in story and quest battles.

1. Pick the event on the left. You can search by event or by character.
2. Pick the union, then one of its units.
3. Change that unit’s battle rank and stats in the box below.

Some guests are marked **shared**. They are normal characters you can also recruit, such as David or Emma. Changing them here changes them everywhere, including in your party.

**Formation id** is the formation the union uses, and -1 means none is fixed. Leave it alone unless you know the number, because a wrong one may break the battle.

Test guest changes with a save from before the guests join. A later save already holds its own copy.

## Equipment focus

Characters other than Rush ask him for better equipment as the battle rank (BR) rises. This page sets when they ask and what they ask for.

At the top, **Battles between equipment requests** counts for everyone. The game uses 10. A lower number means they ask more often.

For one character:

1. Pick the character on the left.
2. **First and second question at BR:** when the character asks Rush to choose between Balanced, Combat and Mystic.
3. **Stop asking at BR:** after this BR the character no longer asks for equipment.
4. **Focuses offered:** which of the three can be chosen.
5. In section 4, click a focus to see its list of requests. Each step has a BR, a main-hand item and an off-hand item.

### Change what they ask for

1. Click a step in the table.
2. Search for an item in the **Equipment picker** and click it.
3. Click **Set main-hand** or **Set off-hand**. The **Clear** buttons empty them again.
4. Change the number under **Ask at BR** if you want. -1 means the step is not used.

Rush and a few others never ask for equipment, so their table is empty and the buttons are grey. That is normal.

Leave **Path row** and the boxes under **Show advanced** alone. What the advanced boxes do is not confirmed.

## Formations

Pick a formation on the left. Every level (I, II, III) and every upgrade is a separate entry with its own numbers.

- **Stats per position:** a percentage for each member of the union. 100 is normal, green is a bonus and red is a penalty. Position 1 is the leader.
- **Special effect:** the same kind of effect that weapons and accessories have.
- **Enemies aim at front %:** how often enemies attack the front rank. At 100 they always do, at 0 they always go for the back.
- **Union needs this many members with each trait:** what the union must have before you can use the formation. 0 means nothing is needed.
- **No need to find or buy it:** makes the formation available from the start.

### Move the members

The grid shows where everyone stands, with the front at the top.

1. Click a member’s number.
2. Click the square to move them to. If someone is already there, the two swap places.
3. Below the grid, tick who counts as front rank.

All levels of a formation usually share one layout, so they move together. **Reset positions** restores it.

### Change several at once

Choose this formation, all its levels, or every formation in the list on the left. Then click **Remove penalties**, **Remove trait requirements**, **No need to find** or **Reset**.

Many enemy groups use the first Melee Stance, so improving it can help them too.

## Weapons and items

Search for a weapon, shield or accessory on the left and click it. The page has two tabs. Your changes apply to copies you get from now on.

### Stats and trade tab

| Box | Meaning |
| --- | --- |
| ATK, MYS | Physical and mystic attack |
| DEF, M. DEF | Physical and mystic defense |
| Evasion, Mystic evasion | Percent |
| Crit boxes | Percentages for critical hits and critical defense |
| Buy, sell and break | Prices, and whether it can be sold or broken down |
| Never requested by characters | Nobody asks Rush for this item |

**Requested by** lists the characters whose equipment focus asks for this item. The picture next to it shows the item.

### Effects tab

The top part belongs to this item only: its damage type, the status it can cause and its elements (flame, thunder, frost, acid, venom). **Instakill** marks weapons that can kill at once.

The lower part is the **special effect**, for example a bonus to HP or strength. Many items can share one effect.

**Give the item another effect:** pick one in the list and click **Use on this item**.

**Change what an effect does:**

1. Read the note. If other items use the effect too, click **Make own copy** first. Otherwise you change all of them.
2. Change the numbers. **x** removes a property.
3. To add one, pick a property in the box at the bottom, click **Add**, and set its number.
4. Pick a matching **Text shown in game**. This is only a label and does not change what the effect does.

**Reset effect** brings back the game’s own values.

## Arts

Find an art with the search box, or choose a group such as a weapon style or a school of mystic arts. The table at the top shows every version of the art: levels I to V, and Nimble, Swift, Mighty and Peerless. Each version has its own numbers. Click one to edit it.

| Box | Meaning |
| --- | --- |
| AP cost | What the art costs |
| Power | Damage, or healing for healing arts |
| Critical chance % | Chance of a critical hit |
| Effect chance % | Chance that the status below happens |
| Time cost | Lower for Nimble and Swift, higher for Mighty and Peerless |
| Range | 2 = right next to the target, 30 = far shots |
| Damage type, Element | What kind of damage it does |
| Inflicts status, Removes status | What it causes or cures |
| Damage per hit % | How the damage is split over the hits. The game’s own numbers add up to 100. |
| Uses item 1 and 2 | Items the art uses up, and how many |

Leave **AI weight**, **Power index** and **RG rate** alone. What they do is not confirmed.

### Change many arts at once

1. Choose a stat and a number to multiply it by. 2 doubles it and 0.5 halves it.
2. Choose all versions of this art, or every art in the list on the left.
3. Click **Multiply**. **Reset these arts** undoes it for the same choice.

Enemies use the same arts, so a stronger art also makes them stronger.

## Battle statuses

This page sets how many turns ailments and boosts last in battle. Double-click a number under **Duration (turns)** to change it.

- The first table is for statuses on a whole union, such as paralysis, poison, curse, decoy and boosts.
- The second is for statuses on one unit, such as petrification, burns and frost.

0 means the game sets no fixed length here, as with Enthralled (charm) and morale. Tick **Show only statuses with a fixed duration** to hide those.

Timeshift and the three auras are on the **Field effects** page.

## Save game editor

This page changes one of your saved games, so it works for characters and weapons you already have. It does not use Apply to game.

1. Close the game.
2. Click **Open Save...** and choose a save. The files are called `savegame` and a number.
3. Pick a character and change the numbers.
4. Click **Write Save**, start the game and load that save.

The previous version is kept next to the save, with “backup” in its name.

| You can change | Highest value |
| --- | --- |
| HP | 9999 |
| AP | 999 |
| AP per turn | 50 |
| Speed | 150 |
| Strength, intellect, unique, tension | 255 |
| Level of each stat | 99 |
| ATK, MYS, DEF and M. DEF of their weapons | 255 |
| Critical percentages of their weapons | 100 |

**Set all levels** changes the levels of all six stats at once. **Reset to item’s table stats** gives a weapon the normal numbers of its kind.

## My changes

This page lists everything you changed and lets you save, share or remove it.

| Button | What it does |
| --- | --- |
| Apply to game | Same as the button at the bottom left |
| Load... | Opens a mod file. You can add it to your changes or replace them. |
| Save... | Saves your changes as a `.tlrmod` file you can keep or share |
| Export list as CSV... | Writes a readable list of every change |
| Clear all changes | Empties the list. The game only changes when you click Apply to game. |

Mod files hold the changes from every page that uses Apply to game. They do not include the World map, Field effects or Save game editor pages.

The editor loads the changes that are already in the game each time it starts.

### Enemy battle ranks in Excel

1. Under **Enemy BR spreadsheet**, click **Export...** and save the file.
2. Open it in Excel and type new numbers. An empty box means no change.
3. To raise or lower the current number instead, type `'+5` or `-5`. The apostrophe before the plus is needed, because Excel otherwise turns `+5` into a plain 5 and the BR becomes 5.
4. Save it as CSV, then click **Import...** in the editor.
5. Click **Apply to game**.

### Settings at the top

- **Language:** the language of the names in the editor.
- **Game folder:** click the folder button if the editor cannot find the game.
- **Player Speed:** how fast Rush moves, from 25% to 500%.
- **Battle Turbo:** how fast battles play, from 25% to 500%.

## If something goes wrong

| Problem | What to do |
| --- | --- |
| Nothing changed in the game | Check that the text above **Apply to game** says “The game has all of them”. Then close the game fully and start it again. |
| “Windows refused” or “did not allow” | Close the editor, right-click it and choose **Run as administrator** |
| A file is in use | Close the game and try again |
| A weapon has its old stats | You are looking at a copy you already owned. Get a new one, or use the Save game editor. |
| The editor shows an error or closes | The details are in `crash_log.txt`, in the same folder as the editor |

### Go back to the normal game

1. On **My changes**, click **Clear all changes**, then **Apply to game**.
2. On **World map**, click **Put all maps back to normal**, then **Save to game**.
3. On **Field effects**, click **Restore originals**.

To undo a save edit, use the backup file next to your save.

## What has been tested in the game

The features on the left have been seen working in the game. Those on the right have only been checked outside it, so keep a spare save when you try them.

| Seen working in the game | Not tried in the game yet |
| --- | --- |
| A different battle rank for each unit of a group | Weapon and accessory effects, drops and drop rates |
| Adding roaming monsters on the World map | Swapping roaming monsters, field effects |
| Character stats in the Save game editor | Arts, formations, battle statuses |
| Stats of owned weapons in the Save game editor | Starting stats and arts, guest unions, equipment focus |

When you test, change one obvious thing by a lot, such as HP multiplied by 5. A small change is hard to notice.
