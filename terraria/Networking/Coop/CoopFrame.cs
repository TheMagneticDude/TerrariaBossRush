using terraria.Combat;
using terraria.Players;

namespace terraria.Networking;

internal sealed record CoopInput(long Tick, bool Left, bool Right, bool Jump, float AimX, float AimY, byte[] Presses)
{
    // Cumulative counters carry button presses across dropped or coalesced snapshots.
    internal static readonly KeyAction[] Actions =
    [
        KeyAction.SelectSlot1, KeyAction.SelectSlot2, KeyAction.SelectSlot3, KeyAction.SelectSlot4,
        KeyAction.SelectSlot5, KeyAction.SelectSlot6, KeyAction.SelectSlot7, KeyAction.SelectSlot8,
        KeyAction.SelectSlot9, KeyAction.SelectSlot10, KeyAction.hotbarScrollLeft, KeyAction.hotbarScrollRight,
        KeyAction.UseItem, KeyAction.Attack, KeyAction.MoveUp, KeyAction.Reset
    ];
}

internal sealed record CoopFrame(int Stage, int RoomRevision, long Tick, bool Complete,
    CoopPlayerPose Host, CoopPlayerPose Guest, CoopBossPose[] Bosses, CoopShot[] Shots);

internal sealed record CoopPlayerPose(float X, float Y, Player.PlayerState Animation, bool Right,
    int Health, int Mana, int Slot, bool HitFlash, bool Attacking, float AttackTime, float Rotation,
    float AimX, float AimY, StatusEffectVisualState Effects, int AttackId = 0);

internal readonly record struct CoopBossPose(float X, float Y, int Health, bool HitFlash, bool AltAnimation,
    bool Right, float Rotation, StatusEffectVisualState Effects);

internal enum CoopShotKind { Dagger, Arrow, Bolt, Stinger }

internal readonly record struct CoopShot(CoopShotKind Kind, float X, float Y, float Rotation, float Scale, uint Tint);
