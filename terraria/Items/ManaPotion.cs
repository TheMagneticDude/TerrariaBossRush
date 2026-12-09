using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Players;

namespace terraria.Items;

public class ManaPotion: Potion
{
    private const float CooldownDuration = 15f;

    public override string Name => "Mana Potion";

    public ManaPotion(Texture2D texture)
        : base(texture, CooldownDuration)
    {
    }

    protected override bool ApplyEffect(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (player.CurrentMana >= player.MaxMana)
        {
            return false;
        }

        player.RestoreMana(100);
        return true;

    }

}
