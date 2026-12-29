namespace Game.Combat.Pickups;

public enum PickupRefusal : byte
{
    None,
    Dead,

    /// <summary>Taken, not back yet.</summary>
    NotReady,
    OutOfReach,
}
