# Changelog

## 0.1.61

• One cumulative release for manual installs and mod managers. All compatibility fixes now run in memory. Removing both Fixes components and restarting stops the changes from this build.

• The package contains one patcher and one runtime plugin. The helper code is compiled into the patcher. No installer or embedded assemblies are needed.

• Fixed old quest updates reappearing on solo saves in the Antique Plateau. New quest updates and completions still appear.

• Added a short fade on the first music change in each direction between Harmattan and the Antique Plateau to address reported static.

• Restored both inventory panels and random effect descriptions with Enchantments Viewer 2.0.1. Version 1.0.2 remains supported.

• Kept the Fast Load defaults for new pack profiles without writing to Fast Load settings. Existing custom settings are preserved.

• Reduced repeated startup checks, isolated trainer fixes, and cleared old NPC tracking data on scene changes.

• Stopped enemy squads checking removed characters while returning to the main menu.

• Skipped two Champions of Elatt checks when that mod is absent to avoid warnings on smaller profiles.

• Fixed the Thief enchantment bonus activating when SideLoader could not load the matching fix. Other supported mods can still load their fixes independently.

• Fixed Ice Mage and Fire Mage trainer checks picking up old, disabled or backup files. The checks now skip linked folders and conflicting copies.

**Upgrading from 0.1.60 or earlier, or from the manual 0.1.61 installer?** Check both `BepInEx/patchers` and `BepInEx/plugins` for older manual copies of Fixes and remove those copies before updating. Earlier releases could edit other mods on disk. To restore their original files, reinstall the affected mods from clean packages. Entries below describe those older releases. Their file repairs, source bundles and restore tools are no longer part of this ZIP.

## 0.1.60

- Fixed six town NPCs playing a spell animation on arrival. The five Trainers of Aurai gossip NPCs and Ema Lockwell now start in a neutral pose.
- Refreshed the ground check for those six NPCs and Mark in Cierzo so Mark can sit without the game cancelling his animation.
- The local Unity memory warning summary now includes the departure area and load timing when available. This helps investigate intermittent warnings during travel.
- Fixed three merchant errors when Champions of Elatt preloads areas with RespecPotions 1.0.3 installed. Alchemists keep their existing prices, potion quantities and restock timers.
- Shoot n Load now fires Lightning Bullet inside the mobile Wind Sigil from Sigillic Contactor.
- Quick-Draw's auto-loaded Spell Bullet now turns into Lightning Bullet inside either Wind Sigil. It keeps its reduced base damage, Spell Fatigue and chance to return a bullet.
- Overlapping Wind Sigils give one lightning shot. Other special ammunition keeps its own effects.
- Fixed an expired Wind Sigil aura or Spell Fatigue stack interrupting a refresh and sometimes causing the same shot to hit repeatedly.

## 0.1.59

- Applied the existing Bank of Aurai fixes to fresh installs as well as upgrades.
- Fixed repeated loading warnings when SideLoader, Dragon Knight and Vik Backpack Expansion tried to keep child objects alive separately from their parents.
- Kept Harmattan's giant blue flowers under their existing distance display settings and corrected the mirrored collision box on the Prisma trainer's weapon.
- Checked that the graphics overhaul can read a material's smoothness value before using it.
- Skipped Champions of Elatt's physics cleanup for optional item -1950 when the item is absent.
- Recognized Leo's directions dialogue so SideLoader no longer reports a missing skill tree for that version of Leo.

## 0.1.58

- Fixed Guide of Winds trying to apply damage through its visual effect. Its aura sound now follows the player across area changes and save reloads without trying to stop through the wrong audio manager.
- Gave items waiting for a container or equipment owner up to 1.25 extra seconds to sync before normal cleanup. This can prevent a late update from being discarded.
- Fixed a texture warning when equipping Resplendent Blue Sand Armor and an incorrect ground sound check when only gear or water sounds should play.
- Skipped an optional enchantment preview lookup when Transmorphic is absent.
- Added a local summary if Unity reports overdue temporary job memory. It records the area and any trace Unity supplies.
- Changed how Vegetation Studio finds its manager, wind, lighting and cameras during area loads to avoid the Unity crash reported when leaving Old Sirocco for Caldera.
- Restored Lightning Bullet for regular Shoot n Load shots from off-hand pistols, main-hand handguns and muskets inside Sigil of Wind. Special ammunition keeps its own effects.
- Corrected the loading visuals for Wind Bullet and Charged Bullet to prevent warnings about a missing particle surface.
- Fixed modded trainers and informants in Harmattan, the inn and the academy loading dead or out of place. Affected NPCs return to their usual spots when the area loads and are protected from normal damage.
- Restored missing effect data for Repair Matrix, Killer Instinct and Assassin's Mark when loading a save or changing areas.
- Fixed repeated particle warnings from Possessed and certain elemental projectiles when their effects had no surface to spawn on.
- Stopped Sacred Weapon and ambush arrival visuals from triggering unused damage or status effects.
- Fixed Paladin Astora repeatedly trying to cast a spell while idle on the Antique Plateau.
- Fixed missing Champions of Elatt ambush enemies when starting quickly. Starting or loading a character offline may briefly wait for the enemy models to finish loading.
- Fixed Raid Mode applying stats to Champions of Elatt ambush enemies before their equipment was ready.
- Fixed an audio error when leaving split-screen after an ambient sound had already been removed.
- New characters start with Show HUD enabled for their local player. You can still hide it in the settings.
- Fixed Crusaders Equipment starting before item tags were ready, which could prevent Doomsayer and five other enchantments from registering.
- Fixed Custom Attributes combat text failing to appear when the game font loaded late.
- Fixed Immersive Time starting before translated time labels were available, which could prevent cave time data from saving.

## 0.1.57

- Fixed the idle animations of Aang, Katara and Soka repeatedly triggering failed spell casts on the Antique Plateau with Avatar Skilltrees installed.
- Fixed the four Transmorphic lantern enchantment previews so they display their intended colors.
- Restored the missing visual and two sound effects for Dragon Knight's Cauterize Wounds.
- Restored Dragon Knight's Last Stand blast with its original fire damage and knockback settings.
- Prevented the Antique Plateau item update loop from restarting mid-pass while it is still making progress.
- In offline Monsoon loads, skip the stale copy of Rafael's equipment when Crusader creates his new set. This includes the Wolf Sword.
- Added a fallback for equipment and status effects that emit particles from collapsed triangles on supported meshes.
- Added one local log summary after arriving on the Plateau to help investigate intermittent slowdowns. It records frame times and counts of quest and other notification calls.

## 0.1.56

- Fixed Champions of Elatt's roaming Green Shell Horror triggering Roland's teleport and dialogue outside the Blue Chamber quest in the Cabal of Wind Temple.
- Fixed imbue effects floating away from the Fang and Savage knives and daggers from Knives Master.

## 0.1.55

- Fixed Leo from Mages of Aurai returning to the middle of the Harmattan passageway after reloading. He now returns to his intended spot beside the market stall.
- Fixed the missing Pearlbird equipment tag used by the Phoenix enchantment and the Murmure bow. The Pearlbird, Black Pearlbird, and Jewel Bird masks remain eligible when Armor Typing Tags is absent.
- Fixed Ralph, the Weapons Researcher, and Steadfasty in Harmattan repeatedly playing a casting animation while idle.
- Fixed Blackrose Cooking Master fermentation so Chef's Fermentation Tools consume four Milk and produce two Cheese when the batch finishes.
- Fixed Gourmet Mastery failing to teach Poutine. Characters who already learned the skill receive the recipe when they load their save.
- Fixed Giant's Cooking failing to prevent Ambraine Withdrawal. Ambraine's beneficial effects still apply.
- Fixed Crab Cakes draining mana when eaten by a character with Taste of a Chef. The skill now grants the intended 30-mana recovery.
- Corrected the Stealth Up 2 tooltip to match its existing 30-point reduction in detectability and visual detectability.
- Restored the Fire Mage breakthrough prerequisite for both advanced skills taught by Ralph in Harmattan.

## 0.1.54

- Smoothed the Giantkind Poleaxe's block release. The left hand stays on the shaft as the weapon lowers, then eases back into the normal stance.
- Fixed Djinn's Chakram's Energetic Overload leaving weapons and shields misaligned. The skill uses the game's stock casting animation and keeps its explosion and effects.
- Fixed a repeated camera error when returning to the title screen.
- Fixed startup recipe checks failing in mod profiles with deeply nested folders.
- Restored missing weapon tags and imbues used by Cursed Diseases, Craftable Runic Blades, and the Elemental Armory Stormcancer add-on when Classfixes is disabled.
- Fixed the Elemental Armory add-on's hand infusions interfering with passive mana regeneration and logging repeated errors after reloading a save.

## 0.1.53

- Fixed the local player's Lexicon and Bloodcursed Lexicon floating during equipment swaps, sheathing, or putting the books away, including after Djinn's Chakram's Energetic Overload.
- Fixed the local player's Iron Sword appearing at the wrong angle when equipped and restored its original hip placement when sheathed.
- Smoothed the local player's Giantkind Poleaxe transition into and out of the shoulder carry and corrected the carry pose after interrupted actions.
- Fixed the Giantkind Poleaxe's left hand missing the shaft while blocking.
- Adjusted the Gold-Lich Staff's left-hand grip so the palm wraps around the shaft during the normal drawn stance and while blocking.
- Fixed music from areas that Champions of Elatt preloads behind the title screen continuing to play over the title theme or carrying into gameplay.

## 0.1.52

- Restored impact effects on affected Troglodyte hex and elemental decay projectiles when their effect groups failed to register.
- Fixed a base-game exception when the inventory rejects a full backpack on the ground. The backpack and its contents can still be picked up by equipping it.
- Changed another uNature foliage lookup after a Unity crash on the way into the Hermit's House. The game still reuses or creates its foliage thread manager as needed.
- Added equipment placement recovery for locally controlled characters. Sheathed weapons, held lexicons, and chakrams return to their normal attachment points if their visuals stay displaced after an interruption.
- Fixed an installation issue that left Loki's Backpack Enchantments missing in game. The patch restores the original folders so SideLoader can load the enchantments, recipe books, and merchant stock additions.
- Fixed Merchant's Balance in Loki's Backpack Enchantments. It now reduces the movement penalty of Mefino's Trade Backpack by 8 percentage points and keeps its +1 Protection.
- Fixed Trainers of Aurai's Fluid Movements check when a character has no main-hand weapon.
- Fixed Backpack Expansion throwing repeated errors when an enchanted Preservation Backpack is on the ground. Its timed reward still works while the backpack is worn.
- Fixed an error when Transmorphic reopened its appearance or enchanting menu with a recipe selection that was no longer available.

## 0.1.51

- Fixed Green-Egg Toast removing the sleep buff from a bed or tent. The food's Speed Up effect now coexists with sleep buffs and keeps its original duration.
- Fixed Forge Fire for the Ornate Pistol in WeaponBalancePatch. The recipe now accepts the Apollo Incense shown on the enchantment scroll.
- Fixed an error when previewing Forge Fire for the Ornate Pistol in Transmorphic's inventory enchanting menu.

## 0.1.50

- Changed how Outward finds duplicate foliage pools during area loads to avoid the Unity activity check implicated in crashes when leaving the Gold Lich's tower and Vigil Pylon. The game still cleans up duplicate pools.

## 0.1.49

- Changed how Outward registers foliage during area transitions to avoid the Unity lookup that crashed while loading Cierzo, Berg, and Dark Ziggurat.

## 0.1.48

- Restores the pack’s tested Fast Load settings before the game loads the plugin. Both SideLoader startup options stay off, while shorter loading waits and higher loading priority stay on. The pack also keeps the standard memory transition and both cleanup passes.

## 0.1.47

- Reduced SideLoader Extended Effects log spam from routine off-hand equipment and hit-condition checks.
- Removed the missing-skill-tree warning for Leo's hint dialogue in Cierzo.
- Moved the NPC Weapons message for areas without a static enemy container to the debug log.

## 0.1.46

- Fixed Crusader's Dispersion ground slam so it produces an ethereal burst and damages enemies while the Bone Shivering Weapon imbue is active.
- Corrected a false Champions of Elatt audio error during area transitions. The brief gap between audio managers during loading is now logged as informational.
- Increased Warlock's Devour Soul to 45 base Decay damage, 75 against a Frayed enemy, and 150 against a Frayed enemy while Aura of Despair is active. Killing a Frayed enemy with Devour Soul refunds half the mana spent on the cast, up to 20.

## 0.1.45

- Removed Bank of Aurai's F6 shortcut for placing a banker anywhere. Banking is available at its six built-in town branches. Previously placed shortcuts are ignored and account balances are preserved.
- Fixed Shared Recipes in co-op. Joining an online session now grants the host's known recipes that are available in your installed mods. Recipes learned during the session are shared in both directions. Both players need the updated fix and Shared Recipes. Local split-screen players also share their recipes.
- Corrected the sideways Explorer Lantern shown when an online co-op partner holds it while standing or moving.

## 0.1.44

- Fixed area changes trying to reuse another area’s saved defeat scenarios, including local split-screen co-op and travel after a defeat.
- Fixed Laura and the Juggernaut in Berg sharing interaction IDs with the Rune Sage.
- Fixed four dungeon switches in Abrassar sharing a save ID, so each switch can keep its own state.
- Fixed an equipment stats error when Raid Mode initializes the Champions of Elatt Shell Horror.
- Fixed effect registration when an effect is missing its type selector.
- Fixed the Champions of Elatt Shell Horror surviving a dungeon exit in Abrassar and reusing another creature’s network ID.
- Fixed Trainers of Aurai and Custom Attributes attempting to add duplicate components to cloned NPCs.
- Fixed the outside and train switches in Abandoned Living Quarters sharing interaction IDs.
- Fixed Caldera title-screen scenery taking interaction IDs from objects loaded by Champions of Elatt.
- Restored the sound when the Trainers of Aurai BoundNormal effect activates.
- Fixed five bombs failing to launch their Sigil of Alchemy projectile when using optional Alchemist 1.1.9.
- Fixed the dialogue error at the end of Heroic Peacemaker’s footprints clue in Abrassar.
- Fixed grenades bouncing before they explode when Grenade Explode on Impact is installed. Grenades now detonate when they hit an enemy or a surface, including after long drops. Grenades that never hit anything expire without exploding. This also applies to Alchemist’s Holy Hand Grenade.
- Fixed optional Alchemist compatibility warnings caused by checking similarly named files from Grenade Explode on Impact.
- Fixed Alchemist’s Massa Alba so it correctly swaps Energized and Dispirited in both directions.
- Fixed the Ice Assassin’s Martern skill in Avatar Skill Trees DE so it accepts all eight gameplay poison effects, including Extreme Poison, Marsh Poison, Sulphur Poisoning, and Plague.
- Fixed Warlock’s Aura of Despair so it spends current mana without reducing the available maximum. The tooltip now shows its ongoing mana cost.
- Rebalanced Warlock’s Devour Soul. It deals 20 base Decay damage, 60 against a Frayed enemy, or 120 if the enemy is Frayed and the caster’s Aura of Despair is active. Replaced the instant kill with damage.
- Devour Soul refunds half the mana spent on the cast, up to 20 mana, when it lands the killing blow on a Frayed enemy. Updated the Devour Soul and Frayed tooltips.
- Fixed Combat HUD showing incorrect damage numbers when Devour Soul hits. The popup now uses the damage resolved by the game.
- Fixed single-target homing spells failing when their locked enemy had already unloaded during an area transition.
- Fixed pressure plate traps repeatedly failing to initialize after a save reload.
- Fixed combat tracking errors when an enemy's AI controller is unavailable.
- Fixed rapid back-to-back saves trying to write to the same snapshot, which could leave previously visited area files out of the save.
- Fixed an outdated NPC Weapons stock reference for Engineer Orsten in Levant.
- Fixed an error that could occur when closing a merchant shop immediately after opening it.
- Frozen Vanguard's Avatar of Ice now shows the Wendigo icon in Reiloff's trainer menu, matching the skills inventory.
- Fixed repeated area-load notifications spawning extra copies of Laura, the Juggernaut, and other synchronized NPCs.
- Fixed Disintegrate buildup on Merton’s Wrathpoker and the Awakened Greatsword of Darkness when Classfixes is disabled.
- Fixed Elemental Armory’s Stormcancer add-on trying to load musket and handgun recipes when their Classfixes weapons are missing.
- Fixed the Ember Handgun recipe so linen cloth converts it into an Ember Pistol.
- Fixed repeated loading notifications spawning extra copies of Lore-Walker Proboina in Monsoon.

## 0.1.43

- Fixed the Avatar Skill Trees – DE passive Training bei der Erdnation applying flat impact. It now grants the advertised 5% increase to outgoing impact, so damage-over-time effects such as poison no longer drain stability because of this skill.

## 0.1.42

### Split-screen and local co-op fixes

- Fixed Combat HUD and effect timers on the second local player’s screen, including separate monitors with CoopMultiDisplay.
- Fixed Minimap errors after a local split-screen player leaves.
- Synced both players’ views of the shared stash as items are added or removed. Blocked transfers from outdated stash views and withdrawals that exceed the available silver.
- Fixed Champions of Elatt repeatedly rebuilding sounds in split screen. Solo audio now resumes when the second local player leaves.

### Other fixes

- Fixed Frost Bullet’s compatibility with Combat HUD so missing effect timers can be created.
- Fixed Klaus’s trainer setup while the character’s faction data is still syncing.
- Fixed compatibility with the optional Shared Stashes 1.0 mod in Outward Definitive Edition.
- Restored the Kazite Blademaster skill tree icon and removed an empty status effect from Smashing Dispersion.
- Prevented duplicate registration of identical SideLoader tags and the Dragon Knight Last Stand texture.

## 0.1.41

- Restored KaziteBlademaster 1.2.3 from the original mod-manager cache when installation flattened its SideLoader folders.
- Fixed the Grandmaster’s Preparation and Leaping Dispersion entries and the advanced skill prerequisite.
- Fixed Poison Kunai crafting and its recipe scroll.
- Fixed a load failure when a save still references a status from a disabled mod.

## 0.1.40

- Fixed Waterskin Reslotting to use each player's own spare waterskins in local co-op.
- Rebuilt missing Enchantments Viewer sections on local co-op inventory panels.
- Corrected Crusader and Juggernaut skill descriptions to reflect the player viewing them.
- Routed Combat HUD and Custom Attributes overlays to Player 2's display with CoopMultiDisplay.
- Corrected damage and attribute marker placement in vertical split screen.
- Restored the scene's ambient lighting when the two local cameras disagree about whether they are indoors.

## 0.1.39

- Fixed Hold to Aim Bows using one player's aim input for both players in local co-op.
- Fixed Bank of Aurai reading or moving the wrong player's silver in local co-op.

## 0.1.38

- Fixed AI positioning instances accumulating after enemies unload or their AI states are reinitialized.
- Fixed detached map-marker labels accumulating across area changes.

## 0.1.37

- Restored Ley Lines Blessing and Ley Lines Heir when Supportive Rune Sage and Classfixes Part 2 are installed together.

## 0.1.36

- Corrected an invalid tag reference in Avatar's Featherweight passive.
- Removed Avatar Aang's breakthrough reference to a nonexistent prerequisite slot.
- Added a Warlock trainer icon fallback using the author's installed package artwork.
- Fixed the missing protection bonus on Warlock's Unholy Resilience passive.
- Restored the missing amplified Mist and Possessed boon references in Avatar's German skill trees.
- Restored the Ninjutsu Chidori attack at the leap animation's impact.
- Fixed Ninjutsu Fireball terrain-impact damage, enemy Burning application and explosion target-count handling.
- Replaced Champions of Elatt's global audio-manager search during scene teardown with tracked manager lifetimes.
- Fixed Shinobi clone expiration errors after a summoned clone had already died or despawned.
- Fixed extended hit-effect errors from missing attackers interrupting effects on the target.

## 0.1.35

- Fixed Runic Arsenal cleanup hiding equipped chakrams and replacement off-hand weapons.
- Fixed repeated navigation activation errors on the friendly Jade Lich while preventing stale movement input.
- Removed an obsolete Alchemist training entry for a missing skill while preserving its quest dialogue.
- Fixed Alchemist NPC idle poses repeatedly triggering casting callbacks.

## 0.1.34

- Fixed Massa Alba failing to cleanse poison.
- Corrected Massa Alba's Possessed to Doom, Mist to Pain and Leywilt to Mana Cost Reduction exchanges.
- Prevented Massa Alba from removing Energized when its Despirited replacement is unavailable.
- Fixed the Alchemist scenery lamp not spawning in Abrassar.

## 0.1.33

- Fixed Ninjutsu quick-slot icon errors when the skill owner is unavailable.
- Fixed Whisperer damage deferral errors for hits without a typed damage list.
- Fixed summoned NPC enable and disable errors caused by missing quest references.
- Fixed Ranger Hermit setup failing when its optional merchant component is absent.
- Fixed debug test-status shortcut errors when no test status is assigned.
- Fixed weapon infusion effects attaching to small cloth details and retaining the previous weapon model after equipment changes.
- Fixed Champions of Elatt texture reload errors caused by invalid equipment-slot lookups.
- Fixed light fade errors when an effect light is missing or destroyed.
- Fixed delayed status activation errors after a pending status was removed or replaced.
- Fixed repeated weapon trail update errors caused by an uninitialized mesh.
- Fixed an NPC Weapons scene-load error when checking newly created loot for duplicates.
- Fixed missing guaranteed Firethorn and Snowthorn Claymore drops from the Guardian of the Compass in non-English game languages.
- Fixed a Transmorphic visual-pooling conflict that could give Light Mender's Lexicon another Lexicon's textures after equipment swaps.

## 0.1.32

- Fixed Transmorphic enchantment registration failing on specific-item recipes without an ingredient tag.
- Prevented obsolete Alchemist brew recipes from registering when their output items are missing.
- Recognized Alchemist's campfire Conjure definition to avoid an incorrect unsupported-file warning.

## 0.1.31

- Fixed Roaring Flames applying its shield infusion to off-hand firearms and preventing them from firing.
- Fixed Divine Flame Imbue failing to trigger Elemental Discharge and Dispersion.
- Fixed Infuse Doom failing to trigger Dispersion.

## 0.1.29

- Fixed Bladefall dealing impact but no health damage by restoring its main-hand weapon damage source.

- Fixed empty loaded effect data in QuickDraw and Spellslinger magazines that repeatedly logged status-stack errors.
- Updated Runic Barrier compatibility for version 1.0.2 so other rune definitions cannot remove its ward effects.

- Fixed Artificer's Golden Vow rejecting amplified Discipline, including Classfixes' stacking boon.
- Fixed shared firearm animations accumulating duplicate casting events and producing extra shots.
- Fixed Bolt Draw interrupting gun hits when the main hand is empty.
- Fixed special-ammunition statuses throwing errors after removing themselves during activation.
- Fixed repeated Spellbind effects losing their visual playback instances.
- Fixed missing Jinx visual entries interrupting the rest of the cast.
- Fixed impact resistance above 100 causing damage-over-time ticks to drain stability and stagger the character.

## 0.1.28

- Fixed Dragon Knight's Bladefall rejecting Rage upgraded by Shamanic Resonance, including Classfixes' stacking boon.
- Fixed compatibility checks stopping when another mod removes a temporary folder during startup.

## 0.1.26

- Corrected four Ice Mage and Fire Mage advanced-skill prerequisite coordinates to point to their existing breakthrough slot.
- Removed five references to nonexistent prerequisite slots in Ice Mage, Crusader and Martial Artist. Existing effective purchase requirements, skill prices and breakthrough rules stay unchanged.

## 0.1.25

- Stop active NPC behavior trees in the departing scene before the return-to-menu routine destroys characters, preventing tasks from running against removed objects.
- Recognize the full return-to-menu coroutine as an expected audio-manager transition, including the interval before the normal loading flag is set. Unexpected audio-manager loss during gameplay still reports an error.

## 0.1.24

- Reduced SideLoader startup overhead by preparing shared XML readers after custom content types register.
- Fixed a startup stall while SideLoader builds its debug console. The initial view shows the latest 10,000 characters; complete message history and disk logs remain available.
- Added a Startup / Enabled setting to disable these optimizations. Unrecognized SideLoader builds keep their original loading behavior.

## 0.1.23

- Corrected Mages of Aurai's Freeze effect, used by Hail Shot and Ice Barrage, to apply its speed penalty as a 25% modifier. The previous raw -25 value produced a negative movement-speed multiplier.
- Supports both the original Mages of Aurai 1.0.8 definition and the earlier template repair. Keeps existing damage, impact, duration and status behavior, and retains all earlier fixes.

## 0.1.22

- Fixed repeated Shinobi cooldown/hotbar errors when a skill has no available owner during loading or its owner has been destroyed. Normal cooldown checks continue until the owner is ready.
- Preserved the existing Ten, Chi and Jin cooldowns and stack behavior. Includes all earlier fixes, including the 0.1.21 hotbar loading, Runic Barrier and co-op synchronization updates.

## 0.1.21

- Fixed quick-slot loading errors when a saved slot is outside the current hotbar range. Other valid assignments continue loading.
- Added Runic Barrier 1.0.1 compatibility and delayed its visual setup until SideLoader finishes loading.
- Recognized five verified Palladium Knuckles, Heal Self and Conjure definitions that do not need the targeted repairs.
- Changed the co-op world-data timeout to real time so it still expires while the game is paused, and added host/client synchronization diagnostics.

## 0.1.20

- Fixed skill and effect loading errors caused by creating SideLoader's XML reader before custom types were available.
- Fixed Mendicants Jinx compatibility failing to load custom effect conditions.
- Delayed Runic Barrier's donor loading until a rune template finishes applying.

## 0.1.19

- Fixed Classfixes Part 2 and Supportive Rune Sage removing Runic Barrier's Shim effects.
- Preserved all four normal and amplified barrier activation and dismissal effect groups.
- Changed expected Champions audio-manager messages during loading and exit to informational messages.

## 0.1.18

- Addressed the reported Monsoon crash in Crusader NPC setup by moving delayed NPC retries and animation updates from worker threads to Unity's main thread.
- Stopped delayed callbacks when their scene unloads and removed unused console reads from those callbacks.

## 0.1.17

- Fixed a host-side error when a co-op player tries to gather without the required tool. Tool requirements and normal gathering are unchanged.
- Prevented errors when an interaction request arrives without an available action. Valid interactions still work normally.

## 0.1.16

- Corrected Clarity's mana-cost reduction so it uses the game's supported stat. Also updates the earlier version of this fix automatically.
- Fixed the Jinx compatibility patch missing NPC Weapons and Classfixes, so all three mods receive the combined skill changes.

## 0.1.15

- Added experimental Jinx compatibility for Mendicants, NPC Weapons and Classfixes Part 3. Keeps the Ki and Blood Spear effects alongside Classfixes' version of the skill.

## 0.1.14

- Fixed Mendicants' Perfect Self hunger reduction so it works as described.
- Restored the missing mana-cost reduction from Mendicants' Clarity buff.
- Fixed a poison-arrow recipe that could not drop from DLC Arrows outside of Caldera.

## 0.1.13

- Fixed conflicting interactions between modded trainers. All trainers, dialogue and training options are kept.
- Added more detail to enemy-placement reports to help track down remaining loading issues. This does not change enemy spawns.

## 0.1.12

- Fixed a lantern error that can occur when leaving an area or returning to the menu. Normal lantern lighting is unchanged.

## 0.1.11

- Fixed banker conversations starting before you interact and restarting on first use.
- Fixed repeated setup warnings when loading trainer dialogue, without changing training options.

## 0.1.10

- Fixed the lookup for a missing corruption visual used by Champions of Elatt.

## 0.1.9

- Fixed weapon damage and impact preview errors, including Fulmination and Molepig Sigh enchantment descriptions.
- Stopped unused Champions of Elatt images from being loaded as textures and causing shader warnings.

## 0.1.8

- Fixed the shadow and sound protections staying inactive with Champions of Elatt 1.1.0.
- Made the startup checks more reliable so a problem checking these protections does not stop the other runtime fixes.

## 0.1.7

- Fixed a conflict between Champions of Elatt and NPC Weapons that prevented the Runic Greatmace, Runic Shield and Thermal Spear appearances from loading.
- Addressed shadow and sound errors while Champions of Elatt loads areas.
- Corrected several Champions item appearance references and its missing Divine tag.
- Removed a broken Classfixes passive-cleanup entry and stopped normal loading checks from reporting false status-effect errors.

## 0.1.6

- Added solid collision to the Bank of Aurai banker.
- Fixed Martial Artist errors when showing enchantments on shop and preview weapons.
- Corrected Chef Ilese's icon lookup after the previous fix still left warnings.
- Fixed Travel Speed's potion and effect loading and two missing weapon tags.
- Stopped unused backpack images from being treated as active textures.
- Changed Leo's idle animation to address his repeated casting warnings.
- Added error details for the remaining status-effect issues.

## 0.1.5

- Fixed enchantment descriptions for effects that randomly choose a status.
- Fixed Chef Ilese's icon lookup, which was still causing warnings in 0.1.4.
- Fixed early texture lookups in Runic Arsenal, Runic Dagger and Craftable Runic Blades.
- Corrected several runic weapon labels and missing summon references.
- Fixed missing effect names in Crusader and Relic Keeper.
- Added better error details to help track down the remaining description and casting issues.

## 0.1.4

- Fixed missing setup for NPC Weapons' Generous Health Recovery effect.
- Repaired Golden Medicament's disease-cure references.
- Fixed a broken Permafrost effect setting in Frozen Vanguard.
- Fixed Chef Ilese's skill-tree icon and Cheese's visual reference.
- Corrected effect settings in NPC Weapons and Alchemical Expansion.
- Improved error details and fixed the patch's version reporting.

## 0.1.3

- Fixed a Quests of Aurai error when loading areas without its Vendavel quest. Kept the original quest behavior when the quest is active.
- Fixed Avatar of Ice using the wrong status-family setting.
- Fixed Trail Blaze looking for the wrong Blaze effect.
- Fixed Crawlberry Cake's corruption recovery and Grinding Tools' cleanup.
- Fixed Heal Self's strong-poison cleanse and Decay Sigil's cleanup.
- Corrected item labels for the Shinobi Scroll and Runic Halberd.
- Stopped Mods Communicator reporting an error when its optional player override file is absent. Existing override files still work normally.
- Added a movement diagnostic to help identify the remaining NPC warnings. It does not move or change NPCs.

## 0.1.2

- Fixed the pickup setup for NPC Weapons' Blood Sword and Blood Spear.
- Added a check for missing characters during NPC Weapons loot setup.
- Fixed Freeze and Mild Migraine failing to load their effects.
- Fixed Ice Nova looking for the wrong Chill effect.
- Fixed Flash Freeze's frost-damage bonus and Lost Memories' mana-cost penalty.
- Fixed Song of Plagues looking for the wrong name when curing advanced Hive Infestation.
- Fixed Thief's stealth bonus so it works while wearing the enchanted backpack and stops when you drop it. Kept its existing values.
- Fixed random status effects looking for an empty single-effect name and missing their chance/target settings.
- Added fuller error details to help identify remaining problems.

## 0.1.1

- Fixed hint-only NPCs such as Leo opening a broken training screen.
- Corrected Mark's invalid appearance setting in Mages of Aurai.
- Fixed NPC Weapons stopping partway through loot setup.
- Fixed the material-loading error affecting Cage Fists.
- Fixed FaceMakeover's textures being missed because of its folder layout.
- Fixed the shared scroll-quiver asset failing to load for TrainersOfAurai.
- Fixed Dragon Knight looking in the wrong place for Last Stand's icon.
- Stopped ExtendedEffects repeating "Event already registered" in the log.
- Added support for upgrading existing repaired installs.
- Renamed the log messages to Aetherial Endeavors Fixes.

## 0.1.0

- Restore CustomAttributes' missing leech event integration used by TrainersOfAurai.
- Adapt DragonKnight's status-effect factory call for older and newer TinyHelper signatures.
- Correct the Priest's Prayers and Palladium Knuckles XML syntax errors.
- Repair Skip Logos' missing field assignment and guard the lookup.
- Match exact file fingerprints, preserve originals, recognize completed repairs and reapply after a supported reinstall.
- Include source code, tested fingerprints and a restore tool.
