namespace Game.Combat.Weapons;

/// <summary>
/// A weapon's starting spread, in degrees and seconds, for its <see cref="WeaponStats"/>: how far a shot may stray
/// from the aim, hip or scoped, and what widens it. Without spread the defaults are perfectly accurate; bloom is the
/// same near-zero amount for every weapon.
/// </summary>
public sealed record WeaponSpread(
    float Hip = 0f,
    float Scoped = 0f,
    double ScopeInTime = 0,
    float Move = 0f,
    float Air = 0f,
    float CrouchScale = 1f,
    float BloomPerShot = 0.001f,
    float BloomMax = 0.01f,
    double BloomRecoveryTime = 0.3);
