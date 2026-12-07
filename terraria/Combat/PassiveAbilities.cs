using System;
using System.Collections.Generic;
using System.Threading;

using Microsoft.Xna.Framework;
using terraria.Bosses;
using terraria.Players;
using terraria.Projectiles;

namespace terraria.Combat;

public sealed class PassiveAbilities
{
    private readonly HashSet<IProjectile> _affectedProjectiles = new();

    public void Update(GameTime gameTime, IPlayer player, IReadOnlyList<IBoss> bosses,
        IReadOnlyList<IProjectile> projectiles)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(bosses);
        ArgumentNullException.ThrowIfNull(projectiles);

        PruneInactiveProjectiles();

        foreach (IBoss boss in bosses)
        {
            if (boss.Health.IsDead)
            {
                continue;
            }

            if (boss is EyeOfCthulhu eye)
            {
                ApplyLimitlessBarrier(eye, projectiles);
            }
        }
    }

    private void ApplyLimitlessBarrier(EyeOfCthulhu eye, IReadOnlyList<IProjectile> projectiles)
    {
        const float innerRadius = 100;    // innermost barrier 
        const float outerRadius = 200f;   // radius where projectiles exponentially slow as they go towards innermost barrier
        const float releaseRadius = 210f; // radius where projectiles are released from the barrier's effects

        foreach (IProjectile projectile in projectiles)
        {
            if (projectile.Team != CombatTeam.Player)
            {
                continue;
            }

            Vector2 offset = projectile.Position - eye.Position;
            float distance = offset.Length();

            if (distance <= innerRadius)
            {
                Vector2 normal = distance > 0.001f ? offset / distance : Vector2.UnitX;
                projectile.Position = eye.Position + normal * innerRadius;
                projectile.Velocity = Vector2.Zero;

                if (!_affectedProjectiles.Contains(projectile))
                {
                    projectile.Deactivate();
                    _affectedProjectiles.Add(projectile);
                }
            }

            //exponentially slow approaching projectiles
            else if (distance <= outerRadius)
            {
                float d = MathHelper.Clamp((distance - innerRadius) / (outerRadius - innerRadius), 0f, 1f);

                float damping = MathHelper.Lerp(0.1f, 0.95f, d);
                projectile.Velocity *= damping;
            }
            //release projectiles from barrier when they move outside its range of effect
            else if (distance > releaseRadius && _affectedProjectiles.Remove(projectile))
            {
                projectile.Reactivate();
            }
        }
     
    }

    private void PruneInactiveProjectiles()
    {
        if (_affectedProjectiles.Count == 0)
        {
            return;
        }

        _affectedProjectiles.RemoveWhere(p => !p.IsActive);
    }

    public void Clear()
    {
        _affectedProjectiles.Clear();
    }
}