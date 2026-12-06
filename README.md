# CSE3902 - Terraria Boss Rush

## Created by

- Nathan Cheng
- Anna Mansur
- Adam Rehan
- Jacob Su

Github page: [CSE3902](https://github.com/TheMagneticDude/TerrariaBossRush.git)

## Summary

This program uses MonoGame framework and C# to create a 2D boss-rush game inspired by Terraria. End goal will be to defeat a series of bosses with different weapons, items, and movement abilities. The game includes multiple bosses, player movement and attacking, and a hotbar system with usable items and weapons.

As of Sprint 2, this program includes a basic terraria guide character with movement, attacking, and item use abilities. There are three boss types with movement, animations, and player tracking abilities. You can also cycle through the current blocks and items.

As of Sprint 3, this program includes three different boss levels that you can swap between with J and K. Hotbar UI has been added along with player, block, and boss collisions. The player and enemies can now take damage and die as well. Special blocks now exist and have functions like causing player damage or slowing the player down.

As of Sprint 4, many different weapons have been added including a yoyo, a whip, two bows (one a flame bow), and two staffs which are magic weapons with different effects. The health bar and mana bar have been implemented along with updated UI for the hot bar and scrolling capabilities. A mana system has been implemented which works alongside the magic weapons. Mana and swiftness potions have been added along with UI for potion cooldowns and UI to show which buffs are active. Basic UI for health bars for bosses has been implemented too. There is now a starting game menu with options to start, resume, and quit the game along with an options section where you can rebind the keys.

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
| Hotbar Slot 4| `4`, Numpad `4` |
| Hotbar Slot 5 | `5`, Numpad `5` |
| Hotbar Slot 6 | `6`, Numpad `6` |
| Hotbar Slot 7| `7`, Numpad `7` |
| Hotbar Slot 8 | `8`, Numpad `8` |
| Hotbar Slot 9 | `9`, Numpad `9` |
| Hotbar Slot 0 | `0`, Numpad `0` |
| Use Potions | Left Mouse Button |
| Reset | `R` |
| Toggle Debug Hitboxes | `F3` + `B` |
| Next Level (Debug build, hitboxes on) | `K` |
| Previous Level (Debug build, hitboxes on) | `J` |

| Menu | `Esc` |

- These are the default controls, but Keybinds can be rebound under Menu -> Options

- Run project from root with: dotnet run --project terraria

## Known Bugs

- Bosses with large hitboxes and high velocity can clip through 1 wide walls  
- Currently no way to add or change multibinds from UI 

## Extra Tools/Processes

## Credits

- Sprite sheets from [The Spriters Resource](https://www.spriters-resource.com/pc_computer/terraria/)
