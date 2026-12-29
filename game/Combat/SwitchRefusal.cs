namespace Game.Combat;

/// <summary>Why a weapon slot cannot be taken in hand now.</summary>
public enum SwitchRefusal : byte
{
    None,
    Dead,
    AlreadyHeld,
    EmptySlot,
}
