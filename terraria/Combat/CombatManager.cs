using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using terraria.Bosses;
using terraria.Collision;
using terraria.Hitboxes;
using terraria.Players;
using terraria.Projectiles;
using terraria.Weapons;

namespace terraria.Combat;

public sealed class CombatManager
{
    private readonly ProjectileManager _projectiles;
    private readonly Swing _firstSwing = new();
    private readonly Swing _secondSwing = new();

    private sealed class Swing
    {
        public readonly HashSet<IBoss> Hits = new();
        private IWeapon _weapon;
        private int _attackId;

        public void Track(IWeapon weapon)
        {
            int attackId = weapon?.AttackId ?? 0;
            if (weapon == _weapon && attackId == _attackId)
                return;

            Hits.Clear();
            _weapon = weapon;
            _attackId = attackId;
        }
    }

    private readonly PassiveAbilities _passiveAbilities = new();
    private readonly ActiveAbilities _activeAbilities;

    public CombatManager(ProjectileManager projectiles)
    {
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
        _activeAbilities = new ActiveAbilities(projectiles);
    }

    public void Update(GameTime gameTime, IPlayer player, IReadOnlyList<IBoss> bosses,
        IReadOnlyList<CollisionSurface> worldMesh) => Update(gameTime, player, bosses, worldMesh, null);

    internal void Update(GameTime gameTime, IPlayer player, IReadOnlyList<IBoss> bosses,
        IReadOnlyList<CollisionSurface> worldMesh, IPlayer partner)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(bosses);
        ArgumentNullException.ThrowIfNull(worldMesh);

        _activeAbilities.Update(gameTime, player, bosses);
        _passiveAbilities.Update(gameTime, player, bosses, _projectiles.Projectiles);

        _projectiles.Update(gameTime);
        CheckPlayerCollisions(player, bosses, _firstSwing);
        if (partner != null)
            CheckPlayerCollisions(partner, bosses, _secondSwing);

        CheckProjectileCollisions(player, partner, bosses, worldMesh);
        _projectiles.RemoveInactive();
    }

    private static void CheckPlayerCollisions(IPlayer player, IReadOnlyList<IBoss> bosses, Swing swing)
    {
        swing.Track(player.EquippedWeapon);
        if (player.IsDead)
        {
            return;
        }

        foreach (IBoss boss in bosses)
        {
            if (boss.Health.IsDead)
            {
                continue;
            }

            CheckMeleeHit(player.EquippedWeapon, boss, swing);
            if (!boss.Health.IsDead && !player.IsDead && BossTouchesPlayer(boss, player.Hitbox))
            {
                player.TakeDamage(boss.ContactDamage);
            }

            if (player.IsDead)
            {
                break;
            }
        }
    }

    private static void CheckMeleeHit(IWeapon weapon, IBoss boss, Swing swing)
    {
        if (weapon == null || !weapon.IsAttacking || weapon.Hitbox == null)
        {
            return;
        }

        if (swing.Hits.Contains(boss) || !HitsBoss(weapon.Hitbox, boss))
        {
            return;
        }

        swing.Hits.Add(boss);
        boss.Health.ReceiveHit(weapon.AttackData);
    }

    private void CheckProjectileCollisions(IPlayer player, IPlayer partner, IReadOnlyList<IBoss> bosses,
        IReadOnlyList<CollisionSurface> worldMesh)
    {
        foreach (IProjectile projectile in _projectiles.Projectiles)
        {
            if (!projectile.IsActive || projectile.Hitbox == null)
            {
                continue;
            }

            CheckTerrainHit(projectile, worldMesh);
            if (!projectile.IsActive)
            {
                continue;
            }

            if (projectile.Team == CombatTeam.Enemy)
            {
                CheckProjectilePlayerHit(projectile, player);
                if (projectile.IsActive && partner != null)
                    CheckProjectilePlayerHit(projectile, partner);
            }
            else if (projectile.Team == CombatTeam.Player)
            {
                CheckProjectileEnemyHits(projectile, bosses);
            }
        }
    }

    private static void CheckProjectilePlayerHit(IProjectile projectile, IPlayer player)
    {
        if (player.IsDead || !projectile.Hitbox.Intersects(player.Hitbox))
        {
            return;
        }

        // ReceiveHit applies damage and effects together, respecting invulnerability.
        player.ReceiveHit(projectile.AttackData);
        projectile.Destroy();
    }

    private static void CheckTerrainHit(IProjectile projectile, IReadOnlyList<CollisionSurface> worldMesh)
    {
        foreach (CollisionSurface surface in worldMesh)
        {
            if (projectile.Hitbox.Intersects(surface))
            {
                projectile.Destroy();
                return;
            }
        }
    }

    private static void CheckProjectileEnemyHits(IProjectile projectile, IReadOnlyList<IBoss> bosses)
    {
        foreach (IBoss boss in bosses)
        {
            if (boss.Health.IsDead || !projectile.CanHitEnemy(boss.Health)
                || !HitsBoss(projectile.Hitbox, boss))
            {
                continue;
            }

            bool damageApplied = boss.Health.ReceiveHit(projectile.AttackData);
            projectile.OnEnemyHit(boss.Health, damageApplied);
            if (!projectile.IsActive)
            {
                return;
            }
        }
    }

    private void LimitlessBarrier(IProjectile projectile, IBoss b)
    {
        if (!(b is EyeOfCthulhu))
        {
            return;
        }

        
    }
    private static bool BossTouchesPlayer(IBoss boss, ICollider player) =>
        (boss as IAuthoredCombatHitbox)?.CombatHitbox?.Intersects(player) ?? boss.Hitbox.Intersects(player);

    private static bool HitsBoss(ICollider attack, IBoss boss) =>
        (boss as IAuthoredCombatHitbox)?.CombatHitbox?.Intersects(attack) ?? attack.Intersects(boss.Hitbox);

    public void Clear()
    {
        _passiveAbilities.Clear();
        _activeAbilities.Clear();
        _projectiles.Clear();
        _firstSwing.Track(null);
        _secondSwing.Track(null);
    }
}
