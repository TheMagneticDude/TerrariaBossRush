using Microsoft.Xna.Framework.Content;
using MonoGameLibrary.Graphics;
using terraria.Hotbar;
using PlayerInventory = terraria.Inventory.Inventory;

namespace terraria.Players;

internal static class PlayerFactory
{
    public static Player Create(ContentManager content, PlayerInput input)
    {
        TextureAtlas playerAtlas = TextureAtlas.FromFile(content, "Player/Player.xml");
        PlayerInventory inventory = new PlayerInventory(30);
        PlayerHotbar hotbar = new PlayerHotbar(inventory);

        return new Player(playerAtlas, hotbar, input);
    }

}
