using Microsoft.Xna.Framework.Content;
using MonoGameLibrary.Graphics;
using terraria.Hotbar;
using terraria.Items;
using terraria.Projectiles;
using terraria.Weapons;
using System;
using PlayerInventory = terraria.Inventory.Inventory;

namespace terraria.Players;

internal static class PlayerFactory
{
    public static Player Create(ContentManager content, PlayerInput input, ProjectileManager projectiles)
    {
        TextureAtlas playerAtlas = TextureAtlas.FromFile(content, "Player/Player.xml");

        IHotbarEntry[] hotbarEntries =
        [
            new WeaponHotbarEntry("Wooden Sword", WeaponFactory.Instance.CreateSword(), false),
            new WeaponHotbarEntry("Magic Dagger", WeaponFactory.Instance.CreateDagger(projectiles), false),
            new WeaponHotbarEntry("Fire Bow", WeaponFactory.Instance.CreateFireBow(projectiles), false),
            new ItemHotbarEntry("Health Potion", ItemFactory.Instance.CreateHealthPot()),
            new ItemHotbarEntry("Recall Potion", ItemFactory.Instance.CreateRecallPot()),
            new ItemHotbarEntry("Mana Potion", ItemFactory.Instance.CreateManaPot()),
            new ItemHotbarEntry("Swiftness Potion", ItemFactory.Instance.CreateSwiftPot()),
            new WeaponHotbarEntry("Ice Staff", WeaponFactory.Instance.CreateFrostStaff(projectiles), false),
            new WeaponHotbarEntry("Yo-yo", WeaponFactory.Instance.CreateYoyo(), false),
            new WeaponHotbarEntry("Whip", WeaponFactory.Instance.CreateWhip(), false),
        ];

        PlayerInventory inventory = new PlayerInventory(30);

        foreach (IHotbarEntry entry in hotbarEntries)
        {
            if (!inventory.TryAdd(entry))
            {
                throw new InvalidOperationException("Could not add a starting item to the inventory.");
            }
        }
        PlayerHotbar hotbar = new PlayerHotbar(inventory);

        return new Player(playerAtlas, hotbar, input);
    }

}
