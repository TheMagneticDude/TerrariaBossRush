using System;

using Microsoft.Xna.Framework;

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
        _dashDir = 1;
        idleTarget = _queenBee.TargetPos;
        idleTarget.X += 30 + random.Next(150) * _dashDir;
        idleTarget.Y -= 250 - random.Next(80);
        _queenBee.SetAnimation("queen-bee-idle");
    }

    public void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        _timer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        _movementTimer += (float) gameTime.ElapsedGameTime.TotalMilliseconds;

            

        //randomly targets a position above the player 
        _queenBee.RunToPosition(idleTarget);
            

        if (_movementTimer >= 250)
        {
            idleTarget = _queenBee.TargetPos;
            idleTarget.X += 30 + random.Next(150) * _dashDir;
            idleTarget.Y -= 250 - random.Next(80);
            _movementTimer = 0;
            _dashDir *= -1;
            // _queenBee.Velocity /= 2;
        }

        //timer to test states
        if (_timer >= 3)
        {
            _queenBee.ChangeState(new QueenBeeFlyingState(_queenBee));
        }
    }
}