namespace Game.Combat.Weapons;

/// <summary>What the player looks through scoped, if the weapon scopes at all.</summary>
public enum WeaponOptic : byte
{
    /// <summary>Nothing to raise: the scope button does nothing, as with a rocket launcher.</summary>
    None,

    /// <summary>The weapon's own sights, lined up in the viewmodel.</summary>
    IronSights,

    /// <summary>A telescopic sight: the view fills with its lens. Kills without it are no-scope kills.</summary>
    Scope,
}
