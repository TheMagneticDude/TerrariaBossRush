using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using terraria.Combat;
using terraria.Collision;

namespace terraria.Projectiles;

public interface IProjectile
{
    CombatTeam Team { get; }
    ICollider Hitbox { get; }
    bool IsActive { get; }
    Vector2 Position { get; set;}
    Vector2 Velocity {get; set;}
    int Damage { get; }
    bool CanDealDamage { get; set; }
    AttackDefinition AttackData { get; }
    bool CanHitEnemy(HealthComponent target);
    void OnEnemyHit(HealthComponent target, bool damageApplied);

    void Deactivate();
    void Reactivate();
    void Destroy();
    
    void Update(GameTime gameTime);
    void Draw(SpriteBatch spriteBatch);
}
