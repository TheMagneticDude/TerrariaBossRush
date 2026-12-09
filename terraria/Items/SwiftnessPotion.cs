using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Players;

namespace terraria.Items;

public class SwiftnessPotion: Potion
{
    private const float CooldownDuration = 15f;
    private const float SwiftnessDuration = 15f;

    public override string Name => "Swiftness Potion";

    public SwiftnessPotion(Texture2D texture)
        : base(texture, CooldownDuration)
    {
    }

    protected override bool ApplyEffect(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.Swiftness(SwiftnessDuration);
        return true;
    }
}
