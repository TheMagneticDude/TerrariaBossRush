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

    private  Vector2 _recallLocation
    {
        get
        {
            return WorldHandler.PixelToWorldSpace(Utils.MousePos);
        }
    }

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

