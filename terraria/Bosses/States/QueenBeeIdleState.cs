using System;

using Microsoft.Xna.Framework;

using terraria.Combat;

namespace terraria.Bosses.States;

public class QueenBeeIdleState: IBossState
{
    private QueenBee _queenBee;
    private float _timer;
    private float _movementTimer;
    private int _dashDir;
    private Vector2 idleTarget;

    private static Random random = new Random();



    public QueenBeeIdleState(QueenBee queenBee)
    {
        _queenBee = queenBee;
    }

    public void Enter()
    {
        _timer = 0;
        _movementTimer = 0;
        _dashDir = -1;
        idleTargeter();        
        _queenBee.SetAnimation("queen-bee-idle");
    }

    private void idleTargeter()
    {
        idleTarget = _queenBee.TargetPos;
        idleTarget.X += (30 + random.Next((int) TerrariaStats.ScaleCooldown(150f))) * _dashDir;
        idleTarget.Y -= 250 - random.Next((int) TerrariaStats.ScaleCooldown(80));
        _movementTimer = 0;
        _dashDir *= -1;
    }

    public void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        _timer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        _movementTimer += (float) gameTime.ElapsedGameTime.TotalMilliseconds;

            

        //randomly targets a position above the player 
        _queenBee.RunToPosition(idleTarget);
            

        if (_movementTimer >= TerrariaStats.ScaleCooldown(250f))
        {
            idleTargeter();
            // _queenBee.Velocity /= 2;
        }

        //timer to test states
        if (_timer >= TerrariaStats.ScaleCooldown(3.0f))
        {
            _queenBee.ChangeState(new QueenBeeFlyingState(_queenBee));
        }
    }
}