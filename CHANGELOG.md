# Terraria Boss Rush Change Log

## 2026-12-08

As of Sprint 5, the program has undergone significant refactoring and several new features have been implemented. Multiplayer functionality has been added through networking, along with a level timer and leaderboard. New development tools include a hitbox editor and room creation tool, making it easier to create and customize levels. Additional gameplay features include revamped boss rooms, swarm AI for slimes, and a barrier that protects the Eye boss from projectiles while it is in its aggro state. The player can now double jump, and new rooms have been designed for each of the boss stages.

### Sprint 5 Refactors

- Moved room mesh generation and world collision handling out of `RoomManager` into `MeshGenerator` and `WorldCollisionHandler`.
- Consolidated shared item use and cooldown logic for health, mana, recall, and swiftness potions in the `Potion` base class. Each potion still defines its own effect.
- Moved menu construction into `GumUIBuilder` and gave the versus lobby its own `VersusLobby` class.
- Organized multiplayer code into co-op, versus, and transport components. The multiplayer session uses `ISnapshotExchange` to support each mode’s own game-state updates.
- Moved item storage into a player inventory shared by the hotbar and inventory screen. Moved loadout setup out of `PlayerFactory` into `RoomLoadout`, which applies each stage’s loadout when the room loads in solo, co-op, and versus play.
- Updated `RoomFactory` and `BossFactory` to accept the boss target and projectile manager for the current match, allowing each versus race to create its own bosses and projectiles.
- Split active and passive combat abilities into `ActiveAbilities` and `PassiveAbilities`, with `CombatManager` coordinating both.

## 2026-11-16

As of Sprint 4, many different weapons have been added including a yoyo, a whip, two bows (one a flame bow), and two staffs which are magic weapons with different effects. The health bar and mana bar have been implemented along with updated UI for the hot bar and scrolling capabilities. A mana system has been implemented which works alongside the magic weapons. Mana and swiftness potions have been added along with UI for potion cooldowns and UI to show which buffs are active. Basic UI for health bars for bosses has been implemented too. There is now a starting game menu with options to start, resume, and quit the game along with an options section where you can rebind the keys.

## 2026-10-26

As of Sprint 3, this program includes three different boss levels that you can swap between with J and K. Hotbar UI has been added along with player, block, and boss collisions. The player and enemies can now take damage and die as well. Special blocks now exist and have functions like causing player damage or slowing the player down.

## 2026-10-05

As of Sprint 2, this program includes a basic terraria guide character with movement, attacking, and item use abilities. There are three boss types with movement, animations, and player tracking abilities. You can also cycle through the current blocks and items.
