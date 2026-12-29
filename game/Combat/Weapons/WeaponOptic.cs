namespace Game.Combat.Weapons;

/// <summary>What the player looks through scoped.</summary>
public enum WeaponOptic : byte
{
    /// <summary>The weapon's own sights, lined up in the viewmodel.</summary>
    IronSights,

    /// <summary>A telescopic sight: the view fills with its lens. Kills without it are no-scope kills.</summary>
    Scope,
}
