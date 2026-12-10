using System;
using terraria.Hotbar;
using terraria.Items;
using terraria.Players;
using terraria.Projectiles;
using terraria.Weapons;

namespace terraria.Inventory;

internal static class RoomLoadout
{
    public static void Apply(IPlayer player, int stage, ProjectileManager projectiles)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(projectiles);

        IHotbarEntry[] entries = CreateEntries(stage, projectiles);
        Inventory inventory = player.Hotbar.Inventory;
        if (entries.Length > inventory.Count)
        {
            throw new InvalidOperationException("The inventory is too small for this room's items.");
        }

        inventory.Clear();
        foreach (IHotbarEntry entry in entries)
        {
            if (!inventory.TryAdd(entry))
            {
                throw new InvalidOperationException("Could not add a room item to the inventory.");
            }
        }

        player.Hotbar.SelectSlot(0, player);
    }

    private static IHotbarEntry[] CreateEntries(int stage, ProjectileManager projectiles)
    {
        switch (stage)
        {
            case 1:
                return
                [
                    new WeaponHotbarEntry("Wooden Sword", WeaponFactory.Instance.CreateSword(), false)
                ];
            case 2:
                return
                [
                    new WeaponHotbarEntry("Wooden Sword", WeaponFactory.Instance.CreateSword(), false),
                    new WeaponHotbarEntry("Magic Dagger", WeaponFactory.Instance.CreateDagger(projectiles), false),
                    new WeaponHotbarEntry("Wooden Bow", WeaponFactory.Instance.CreateBow(projectiles), false),
                    new WeaponHotbarEntry("Whip", WeaponFactory.Instance.CreateWhip(), false),
                    new ItemHotbarEntry("Health Potion", ItemFactory.Instance.CreateHealthPot()),
                    new ItemHotbarEntry("Recall Potion", ItemFactory.Instance.CreateRecallPot())
                ];
            case 3:
                return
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
                    new WeaponHotbarEntry("Whip", WeaponFactory.Instance.CreateWhip(), false)
                ];
            default:
                throw new ArgumentOutOfRangeException(nameof(stage));
        }
    }
}
