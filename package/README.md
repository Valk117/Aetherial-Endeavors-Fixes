# Aetherial Endeavors Fixes

This all-in-one patch helps the mods in [Aetherial Endeavors](https://thunderstore.io/c/outward/p/Outwardz/Aetherial_Endeavors/) work together in **Outward Definitive Edition**. It covers solo play, online co-op and split-screen.

## What it fixes

### Stability and compatibility

- **Crashes** — Addresses known causes of crashes during area changes, including scenery loading and NPC setup. Stops NPCs from trying to interact with characters who have already left the area.
- **Loading and performance** — Reduces startup stalls, repeated item checks and the buildup of old map markers and enemy tracking data as you travel.
- **Saves and world progress** — Fixes back-to-back saves that could skip previously visited areas. Keeps dungeon switches from sharing progress and fixes errors when restoring traps and quick slots.
- **Mod compatibility** — Resolves conflicts when several mods change the same skill, item or effect. Restores missing content when supported mods load out of order or their files end up in the wrong folders.

### Co-op compatibility

- **Online play** — Fixes recipe sharing and gathering errors when playing in a friend’s world. Gives late item updates more time to sync and keeps the world data timeout running while the game is paused.
- **Split-screen** — Keeps each player’s controls, inventory actions, banking and HUD tied to the right character. Both players see changes to the shared stash as items move in and out.

### Gameplay and progression

- **Combat, skills and status effects** — Corrects missing damage, extra hits, incorrect mana costs and passive bonuses that fail to apply. Restores interactions between spells, ammunition, weapon infusions and active buffs.
- **Crafting, cooking and enchanting** — Fixes recipes that fail to unlock, reject valid ingredients or produce nothing. Corrects food bonuses that cancel unrelated buffs and enchantments that stay active after you remove gear.
- **Quests, NPCs and shops** — Fixes dialogue and quest events that trigger too early, trainers that appear twice or spawn in the wrong place, and incorrect skill requirements. Restores missing merchant stock and loot drops.

### Interface, visuals and audio

- **HUD and menus** — Restores missing icons, effect timers and enchantment descriptions. Corrects misleading damage previews, misplaced overlays and old quest notifications that replay when you load a save.
- **Equipment and animations** — Corrects floating or misaligned gear after swapping weapons, using skills or interrupting an action. Improves hand placement while blocking and sheathing weapons.
- **Graphics and sound** — Restores missing textures, lighting, spell effects and sounds. Fixes overlapping music and lingering audio when you change areas or return to the title screen.

### Pack settings and balance

The pack also adjusts skill damage and mana refunds, limits banking to town branches and enables the HUD for new characters. You can still hide the HUD in Settings.

See the changelog for the full list of fixes and balance changes.

## How it works

The patch runs automatically in memory and leaves other mods’ files alone. To uninstall, close Outward and remove Fixes through your mod manager. Saved progress, settings and file changes from older releases can remain.

## Found a bug?

Tell me what happened in the [Valforge Discord](https://discord.gg/GPpz6uWPBK) and whether you were playing solo or co-op. Fixes keeps diagnostics local. If you share `BepInEx/LogOutput.log`, grab it before restarting and check it for personal details first.
