using System;
using static terraria.Constants;

namespace terraria.Combat;

public static class TerrariaStats
{
    public static int BasePlayerHealth { get; set; } = 100;
    public static int BasePlayerMana { get; set; } = 200;

    public static int BaseBlueSlimeHealth { get; set; } = 25;
    public static int BaseBlueSlimeContact { get; set; } = 7;

    public static int BaseEyeHealth { get; set; } = 2800;
    public static int BaseEyeContact { get; set; } = 15;
    public static int BaseEyeSecondFormContact { get; set; } = 23;

    public static int BaseQueenBeeHealth { get; set; } = 3400;
    public static int BaseQueenBeeContact { get; set; } = 30;
    public static int BaseQueenBeeStingerDamage { get; set; } = 22;

    public static int BaseWoodenSwordDamage { get; set; } = 7;
    public static int BaseMagicDaggerDamage { get; set; } = 1000;
    public static int BaseWoodenBowDamage { get; set; } = 9;
    public static int BaseAmethystStaffDamage { get; set; } = 15;
    public static int BaseWoodenYoyoDamage { get; set; } = 9;
    public static int BaseLeatherWhipDamage { get; set; } = 14;
    public static int BaseFireBowDamage { get; set; } = 11;
    public static int BaseFrostStaffDamage { get; set; } = 15;

    public static int PlayerHealth { get; private set; }
    public static int PlayerMana { get; private set; }

    public static int BlueSlimeHealth { get; private set; }
    public static int BlueSlimeContact { get; private set; }

    public static int EyeHealth { get; private set; }
    public static int EyeContact { get; private set; }
    public static int EyeSecondFormContact { get; private set; }

    public static int QueenBeeHealth { get; private set; }
    public static int QueenBeeContact { get; private set; }
    public static AttackDefinition QueenBeeStinger { get; private set; }
    public static AttackDefinition QueenBeePoisonStinger { get; private set; }

    public static AttackDefinition WoodenSword { get; private set; }
    public static AttackDefinition MagicDagger { get; private set; }
    public static AttackDefinition WoodenBow { get; private set; }
    public static AttackDefinition AmethystStaff { get; private set; }
    public static AttackDefinition WoodenYoyo { get; private set; }
    public static AttackDefinition LeatherWhip { get; private set; }
    public static AttackDefinition FireBow { get; private set; }
    public static AttackDefinition FrostStaff { get; private set; }



    //boss AI aggression adjusters
    public static float BossMoveSpeedMultiplier { get; private set; } = 1.0f;
    public static float BossChargeSpeedMultiplier { get; private set; } = 1.0f;
    public static float BossCooldownMultiplier { get; private set; } = 1.0f;
    public static float BossProjectileSpeedMultiplier { get; private set; } = 1.0f;



    static TerrariaStats()
    {
        ApplyDifficulty();
    }

    public static void ApplyDifficulty()
    {
        // 0 = easy
        // 1 = medium (1.0x baseline)
        // 2 = hard
        float enemyHealthMult = Difficulty switch
        {
            0 => 0.75f,
            1 => 1.0f,
            2 => 1.6f,
            _ => 1.0f
        };

        float enemyDamageMult = Difficulty switch
        {
            0 => 0.75f,
            1 => 1.0f,
            2 => 1.5f,
            _ => 1.0f
        };

        float playerVitalMult = Difficulty switch
        {
            0 => 1.25f,
            1 => 1.0f,
            2 => 0.85f,
            _ => 1.0f
        };

        float weaponDamageMult = Difficulty switch
        {
            0 => 1.15f,
            1 => 1.0f,
            2 => 0.9f,
            _ => 1.0f
        };

        //player stats
        PlayerHealth = Scale(BasePlayerHealth, playerVitalMult);
        PlayerMana = Scale(BasePlayerMana, playerVitalMult);

        //boss stats
        BlueSlimeHealth = Scale(BaseBlueSlimeHealth, enemyHealthMult);
        BlueSlimeContact = Scale(BaseBlueSlimeContact, enemyDamageMult);

        EyeHealth = Scale(BaseEyeHealth, enemyHealthMult);
        EyeContact = Scale(BaseEyeContact, enemyDamageMult);
        EyeSecondFormContact = Scale(BaseEyeSecondFormContact, enemyDamageMult);

        QueenBeeHealth = Scale(BaseQueenBeeHealth, enemyHealthMult);
        QueenBeeContact = Scale(BaseQueenBeeContact, enemyDamageMult);

        int stingerDmg = Scale(BaseQueenBeeStingerDamage, enemyDamageMult);
        QueenBeeStinger = new(stingerDmg);
        QueenBeePoisonStinger = new(stingerDmg,
            new StatusEffectDefinition(StatusEffectType.Poison, 10f * enemyDamageMult, 2f * enemyDamageMult));

        //wepon
        WoodenSword = new(Scale(BaseWoodenSwordDamage, weaponDamageMult));
        MagicDagger = new(Scale(BaseMagicDaggerDamage, weaponDamageMult));
        WoodenBow = new(Scale(BaseWoodenBowDamage, weaponDamageMult));
        AmethystStaff = new(Scale(BaseAmethystStaffDamage, weaponDamageMult));
        WoodenYoyo = new(Scale(BaseWoodenYoyoDamage, weaponDamageMult));
        LeatherWhip = new(Scale(BaseLeatherWhipDamage, weaponDamageMult));
        FireBow = new(Scale(BaseFireBowDamage, weaponDamageMult),
            new StatusEffectDefinition(StatusEffectType.Burning, 3f, 4f * weaponDamageMult));
        FrostStaff = new(Scale(BaseFrostStaffDamage, weaponDamageMult),
            new StatusEffectDefinition(StatusEffectType.Slow, 3f, 0.5f));


        BossMoveSpeedMultiplier = Difficulty switch
    {
        0 => 0.80f, 
        1 => 1.00f, 
        2 => 1.30f, 
        _ => 1.00f
    };

    BossChargeSpeedMultiplier = Difficulty switch
    {
        0 => 0.75f, 
        1 => 1.00f, 
        2 => 1.40f, 
        _ => 1.00f
    };

    BossCooldownMultiplier = Difficulty switch
    {
        0 => 1.35f, 
        1 => 1.00f, 
        2 => 0.65f, 
        _ => 1.00f
    };

    BossProjectileSpeedMultiplier = Difficulty switch
    {
        0 => 0.80f,
        1 => 1.00f,
        2 => 1.30f,
        _ => 1.00f
    };
    }

    public static float ScaleCooldown(float baseSeconds) => baseSeconds * BossCooldownMultiplier;

    public static void ResetDefaults()
    {
        BasePlayerHealth = 100;
        BasePlayerMana = 200;

        BaseBlueSlimeHealth = 25;
        BaseBlueSlimeContact = 7;

        BaseEyeHealth = 2800;
        BaseEyeContact = 15;
        BaseEyeSecondFormContact = 23;

        BaseQueenBeeHealth = 3400;
        BaseQueenBeeContact = 30;
        BaseQueenBeeStingerDamage = 22;

        BaseWoodenSwordDamage = 7;
        BaseMagicDaggerDamage = 1000;
        BaseWoodenBowDamage = 9;
        BaseAmethystStaffDamage = 15;
        BaseWoodenYoyoDamage = 9;
        BaseLeatherWhipDamage = 14;
        BaseFireBowDamage = 11;
        BaseFrostStaffDamage = 15;

        ApplyDifficulty();
    }

    private static int Scale(int baseValue, float multiplier) =>
        Math.Max(1, (int)MathF.Round(baseValue * multiplier));
}