using System;
using System.Timers;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Players;
using terraria.World;

namespace terraria.Items;

public class RecallPotion: Potion
{
    private const float CooldownDuration = 10f;

    private readonly Vector2 _recallLocation = new Vector2(200, 450);

    public override string Name => "Recall Potion";

    public RecallPotion(Texture2D texture)
        : base(texture, CooldownDuration)
    {
    }

    protected override void PotUseDone(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.Position = _recallLocation;
        player.Velocity = Vector2.Zero;
    }
}

