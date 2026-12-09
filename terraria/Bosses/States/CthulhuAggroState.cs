using System;

using Microsoft.Xna.Framework;

using terraria.Combat;

namespace terraria.Bosses.States;

public class CthulhuAggroState: IBossState
{
    private EyeOfCthulhu _eye;
    private float _timer;

    private const float BaseDuration = 1.0f;
    private const float BaseMoveSpeed = 100f;

    public CthulhuAggroState(EyeOfCthulhu eye)
    {
        _eye = eye;
    }

    public void Enter()
    {
        _timer = 0;
        _eye.SetAnimation("cthulhu-phase-2");
    }

    public void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

        _timer += elapsed;

        float moveSpeed = BaseMoveSpeed * TerrariaStats.BossMoveSpeedMultiplier;

        _eye.Position += new Vector2(-moveSpeed * elapsed, 0);

        
        if (_timer >= TerrariaStats.ScaleCooldown(1.0f))
        {
            _eye.ChangeState(new CthulhuNormalState(_eye));
        }
    }

}