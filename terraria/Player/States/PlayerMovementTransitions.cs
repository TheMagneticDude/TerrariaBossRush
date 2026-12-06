using MonoGameLibrary.Input;

namespace terraria.Players.States;

internal static class PlayerMovementTransitions
{
    private const int JumpsAllowed = 2;

    public static bool CanJump(Player player)
    {
        return player.JumpsUsed < JumpsAllowed;
    }
    public static void UpdateGroundedState(Player player)
    {
        if (!player.IsGrounded)
        {
            player.ChangeState(Player.PlayerState.Fall);
        }
        else if (player.Input.IsNewPress(KeyAction.MoveUp))
        {
            player.ChangeState(Player.PlayerState.Jump);
        }
        else
        {
            ChangeToGroundMovement(player);
        }
    }

    public static void LandIfGrounded(Player player)
    {
        if (player.IsGrounded)
        {
            player.JumpsUsed = 0;
            ChangeToGroundMovement(player);
        }
    }

    private static void ChangeToGroundMovement(Player player)
    {
        player.ChangeState(player.Velocity.X != 0 ? Player.PlayerState.Walk : Player.PlayerState.Idle);
    }
}
