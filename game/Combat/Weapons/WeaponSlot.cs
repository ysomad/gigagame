namespace Game.Combat.Weapons;

/// <summary>Where a carried weapon goes: one of each, the other holstered.</summary>
public enum WeaponSlot : byte
{
    /// <summary>Every family but pistols.</summary>
    Primary,

    /// <summary>Pistols.</summary>
    Secondary,
}
