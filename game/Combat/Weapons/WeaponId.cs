namespace Game.Combat.Weapons;

/// <summary>
/// Every weapon, as it goes over the network and into <see cref="Simulation.PlayerState"/>. Sent in snapshots
/// and combat events: adding one is a protocol change. <see cref="WeaponCatalog"/> defines each one.
/// </summary>
public enum WeaponId : byte
{
    Pistol1,
    Revolver1,
    AssaultRifle1,
    AssaultRifle2,
    Bullpup1,
    Shotgun1,
    SniperRifle1,
    RocketLauncher1,
}
