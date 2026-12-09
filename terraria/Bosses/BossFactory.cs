using MonoGameLibrary.Graphics;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using terraria.Entity;
using terraria.Projectiles;
using System.Collections.Generic;

namespace terraria.Bosses;

public class BossFactory
{
    private TextureAtlas _queenBeeAtlas;

    private TextureAtlas _cthulhuAtlas;

    private TextureAtlas _slimeAtlas;

    public IEntity TargetPlayer { get; set; }
    public ProjectileManager Projectiles { get; set; }

    private static BossFactory instance = new BossFactory();
    
    public List<IBoss> ActiveBosses { get; private set; }

    public static BossFactory Instance
    {
        get
        {
            return instance;
        }
    }

    private BossFactory()
    {
        
    }

    public void LoadAllTextures(ContentManager content)
    {
        _queenBeeAtlas = TextureAtlas.FromFile(content,"Bosses/QueenBee.xml");
        _cthulhuAtlas = TextureAtlas.FromFile(content, "Bosses/Cthulhu.xml");
        _slimeAtlas = TextureAtlas.FromFile(content, "Bosses/Slime.xml");
    }

    public QueenBee CreateQueenBee() => CreateQueenBee(TargetPlayer, Projectiles);

    internal QueenBee CreateQueenBee(IEntity target, ProjectileManager projectiles)
    {
            AnimatedSprite sprite = _queenBeeAtlas.CreateAnimatedSprite("queen-bee-idle");

            sprite.CenterOrigin();

            return new QueenBee(sprite, _queenBeeAtlas, projectiles, target);
    }

    public EyeOfCthulhu CreateCthulhu() => CreateCthulhu(TargetPlayer);

    internal EyeOfCthulhu CreateCthulhu(IEntity target)
    {
        AnimatedSprite sprite = _cthulhuAtlas.CreateAnimatedSprite("cthulhu-phase-1");

        sprite.CenterOrigin();

        return new EyeOfCthulhu(sprite, _cthulhuAtlas, target);
    }

    public Slime CreateSlime() => CreateSlime(TargetPlayer);

    internal Slime CreateSlime(IEntity target)
    {
            AnimatedSprite sprite = _slimeAtlas.CreateAnimatedSprite("slime");

            sprite.CenterOrigin();

            return new Slime(sprite, _slimeAtlas, target);
    }

    public Slime CreateColoredSlime(IEntity target, Color c)
    {
            AnimatedSprite sprite = _slimeAtlas.CreateAnimatedSprite("slime");

            sprite.CenterOrigin();

            return new Slime(sprite, _slimeAtlas, c, target);
    }

}