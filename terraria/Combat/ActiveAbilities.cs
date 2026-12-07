using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using terraria.Bosses;
using terraria.Players;
using terraria.Projectiles;

namespace terraria.Combat;

public sealed class ActiveAbilities
{
    private readonly ProjectileManager _projectiles;
    private readonly Dictionary<string, float> _cooldowns = new();

    public ActiveAbilities(ProjectileManager projectiles)
    {
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
    }

    public void Update(GameTime gameTime, IPlayer player, IReadOnlyList<IBoss> bosses)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(bosses);

        float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
        TickCooldowns(deltaTime);

    }

    public bool TryTriggerAbility(string abilityId, float cooldownDuration, Action executeAbility)
    {
        ArgumentNullException.ThrowIfNull(executeAbility);

        if (_cooldowns.TryGetValue(abilityId, out float remaining) && remaining > 0f)
        {
            return false;
        }

        executeAbility();
        _cooldowns[abilityId] = cooldownDuration;
        return true;
    }

    private void TickCooldowns(float deltaTime)
    {
        foreach (string key in _cooldowns.Keys)
        {
            if (_cooldowns[key] > 0f)
            {
                _cooldowns[key] = MathF.Max(0f, _cooldowns[key] - deltaTime);
            }
        }
    }

    public void Clear()
    {
        _cooldowns.Clear();
    }
}