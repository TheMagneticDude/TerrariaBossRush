using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Players;

namespace terraria.Items;

public class HealthPotion : Potion
{
    private const float CooldownDuration = 10f;

    public override string Name => "Health Potion";

    public HealthPotion(Texture2D texture)
        : base(texture, CooldownDuration)
    {
    }

    protected override bool ApplyEffect(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (player.CurrentHealth >= player.MaxHealth)
        {
            return false;
        }
        player.Heal(30);
        return true;
    }
}
