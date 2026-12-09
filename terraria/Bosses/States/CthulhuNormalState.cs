using System;

using Microsoft.Xna.Framework;

using terraria.Combat;

namespace terraria.Bosses.States;

public class CthulhuNormalState: IBossState
{
    private EyeOfCthulhu _eye;
    private float _timer;
    private int _dashDir;
    private Vector2 idleTarget;
    private float _movementTimer;
    private static Random random = new Random();

    public CthulhuNormalState(EyeOfCthulhu eye)
    {
        _eye = eye;
    }

    public void Enter()
    {
        _timer = 0;
        _movementTimer = 0;
        _dashDir = -1;
        idleTargeter();  
        _eye.SetAnimation("cthulhu-phase-1");
    }

    private void idleTargeter()
    {
        idleTarget = _eye.TargetPos;
        idleTarget.X += 250 + random.Next(150) * _dashDir;
        idleTarget.Y -= 200 - random.Next(80);
        _movementTimer = 0;
        _dashDir *= -1;
    }

    public void Update(GameTime gameTime) 
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        _eye.HandleRotation();
        _timer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        _movementTimer += (float) gameTime.ElapsedGameTime.TotalMilliseconds;


        _eye.RunToPosition(idleTarget);

        if (_movementTimer >= 500)
        {
            //retarget every time
            idleTargeter();
        }

        if (_timer >= TerrariaStats.ScaleCooldown(5.0f))
        {
            _eye.HandleAttack(gameTime);
            _eye.ChangeState(new CthulhuAggroState(_eye));
        }
    }
}