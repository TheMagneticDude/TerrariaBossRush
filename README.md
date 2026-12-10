# CSE3902 - Terraria Boss Rush

## Created by

- Nathan Cheng
- Anna Mansur
- Adam Rehan
- Jacob Su

GitHub repository [CSE3902](https://github.com/TheMagneticDude/CSE3902)

## Summary

This program uses MonoGame framework and C# to create a 2D boss-rush game inspired by Terraria. The goal is to defeat a series of bosses with different weapons, items, and movement abilities. The game includes multiple bosses, player movement and attacking, and a hotbar system with usable items and weapons.

As of Sprint 4, many different weapons have been added including a yoyo, a whip, two bows (one a flame bow), and two staffs which are magic weapons with different effects. The health bar and mana bar have been implemented along with updated UI for the hot bar and scrolling capabilities. A mana system has been implemented which works alongside the magic weapons. Mana and swiftness potions have been added along with UI for potion cooldowns and UI to show which buffs are active. Basic UI for health bars for bosses has been implemented too. There is now a starting game menu with options to start, resume, and quit the game along with an options section where you can rebind the keys.

As of Sprint 5, the program has undergone significant refactoring and several new features have been added. Multiplayer has been implemented with LAN and online boss rush races, along with a level timer and leaderboard. Players have the ability to battle head-to-head in a speedrun challenge or play cooperatively. The player can now double jump, and the boss rooms have been redesigned with new layouts for each boss stage. Slimes now use swarm AI, and the Eye boss has a barrier that protects it from projectiles while it is in its aggro state. A hitbox editor and room creation tool have also been added to make it easier to create rooms and adjust boss hitboxes. Damage sliders and other various developer friendly settings have been added to the super secret menu.

## Getting Started

The game targets .NET 9. Install the .NET 9 SDK and run this command from the repository root.

```sh
dotnet run --project terraria
```

## Default Game Controls

| Action | Keyboard / Mouse |
| --- | --- |
| Jump | `W`, `↑`, `Space` |
| Move Left | `A`, `←` |
| Move Right | `D`, `→` |
| Attack | `Z`, `N`, or Left Mouse Button |
| Hotbar Slot 1 | `1`, Numpad `1` |
| Hotbar Slot 2 | `2`, Numpad `2` |
| Hotbar Slot 3 | `3`, Numpad `3` |
| Hotbar Slot 4 | `4`, Numpad `4` |
| Hotbar Slot 5 | `5`, Numpad `5` |
| Hotbar Slot 6 | `6`, Numpad `6` |
| Hotbar Slot 7 | `7`, Numpad `7` |
| Hotbar Slot 8 | `8`, Numpad `8` |
| Hotbar Slot 9 | `9`, Numpad `9` |
| Hotbar Slot 10 | `0`, Numpad `0` |
| Cycle Hotbar | Mouse Wheel |
| Toggle Inventory | `I` |
| Use Potions | Left Mouse Button |
| Reset | `R` |
| Toggle Debug Hitboxes | `F3` + `B` |
| Next Level (Debug build, hitboxes on) | `K` |
| Previous Level (Debug build, hitboxes on) | `J` |
| Menu | `Esc` |

- These are the default controls, but Keybinds can be rebound under Menu -> Options

## Multiplayer Races

Open **VS Mode** from the main menu and enter a username. For a LAN race, choose **Host LAN Race** and share the six-character lobby code. The other player enters the code and selects **Join LAN Race** while connected to the same local network.

To play over the internet, both players select **Switch to Online** and use **Host Online Race** and **Join Online Race** with the online lobby code.

## Weapons

- In ascending order of damage done

| Weapon | Effects | Type |
| --- | --- | --- |
| Wooden Sword | N/A | Melee |
| Wooden Yoyo | N/A | Melee |
| Wooden Bow | N/A | Ranged |
| Leather Whip | N/A | Melee |
| Fire Bow | Burning | Ranged |
| Amethyst Staff | N/A | Magic |
| Frost Staff | Slow | Magic |
| Magic Dagger | N/A | Magic |

## Potions

| Name | Effect |
| --- | --- |
| Health | Restores Health |
| Mana | Restore Mana |
| Swiftness | Increases player speed |
| Recall | Teleports player to cursor location |

## Known Bugs

- Bosses with large hitboxes and high velocity can clip through 1 wide walls  
- Currently no way to add or change multibinds from UI

## Extra Tools/Processes

Tool for room creation: [Room CSV Creator](https://roomsmith-cse3902.afuqtds.chatgpt.site/)
Hitbox Editor: Tool used to view and modify hitboxes for bosses.

## Credits

- Sprite sheets from [The Spriters Resource](https://www.spriters-resource.com/pc_computer/terraria/)

## AI Usage

- The room creation tool was created using codex
