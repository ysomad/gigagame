using Game.Simulation;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// One weapon's balance, edited in the inspector inside <see cref="WeaponTuning"/>. Defaults come from
/// <see cref="WeaponCatalog"/>; hit points, meters, seconds.
/// </summary>
[GlobalClass]
public partial class WeaponStatsTuning : Resource
{
    private static readonly WeaponStats Defaults = WeaponCatalog.Stats(WeaponCatalog.Loadout);

    public WeaponStatsTuning()
    {
    }

    /// <summary>A tuning that starts from <paramref name="weapon"/>'s values in the catalog.</summary>
    public WeaponStatsTuning(WeaponId weapon)
    {
        var stats = WeaponCatalog.Stats(weapon);
        Weapon = weapon;
        ShotTime = SimulationRate.ToSeconds(stats.ShotTicks);
        ReloadTime = SimulationRate.ToSeconds(stats.ReloadTicks);
        Range = stats.Range;
        ScopeZoom = stats.ScopeZoom;
        HeadDamage = stats.HeadDamage;
        ChestDamage = stats.ChestDamage;
        HandsDamage = stats.HandsDamage;
        LegsDamage = stats.LegsDamage;
        Pellets = stats.Pellets;
        PelletSpread = stats.PelletSpread;
        MishapChance = stats.MishapChance;
        MishapSafeShots = stats.MishapSafeShots;
        FragmentCount = stats.FragmentCount;
        FragmentRange = stats.FragmentRange;
        FragmentDamage = stats.FragmentDamage;
        BlastRadius = stats.BlastRadius;
        BulletRadius = stats.BulletRadius;
        HipSpread = stats.HipSpread;
        ScopedSpread = stats.ScopedSpread;
        ScopeInTime = SimulationRate.ToSeconds(stats.ScopeInTicks);
        MoveSpread = stats.MoveSpread;
        AirSpread = stats.AirSpread;
        CrouchSpreadScale = stats.CrouchSpreadScale;
        BloomPerShot = stats.BloomPerShot;
        BloomMax = stats.BloomMax;
        BloomRecoveryTime = SimulationRate.ToSeconds(stats.BloomRecoveryTicks);
        ScopedPelletSpread = stats.ScopedPelletSpread;
        ScopedRange = stats.ScopedRange;
        SkillCooldown = SimulationRate.ToSeconds(stats.SkillCooldownTicks);
        DrawTime = SimulationRate.ToSeconds(stats.DrawTicks);
        ProjectileSpeed = stats.ProjectileSpeed;
        ProjectileRadius = stats.ProjectileRadius;
        ProjectileLifetime = SimulationRate.ToSeconds(stats.ProjectileLifetimeTicks);
        DirectDamage = stats.DirectDamage;
        SplashDamage = stats.SplashDamage;
        SplashRadius = stats.SplashRadius;
        SelfDamageScale = stats.SelfDamageScale;
        BlastKnockback = stats.BlastKnockback;
        SelfKnockbackScale = stats.SelfKnockbackScale;
    }

    /// <summary>Which weapon this tunes.</summary>
    [Export]
    public WeaponId Weapon { get; set; } = WeaponCatalog.Loadout;

    [ExportGroup("Firing")]
    [Export(PropertyHint.Range, "0.02,2,0.01,suffix:s")]
    public float ShotTime { get; set; } = SimulationRate.ToSeconds(Defaults.ShotTicks);

    [Export(PropertyHint.Range, "0,5,0.05,suffix:s")]
    public float ReloadTime { get; set; } = SimulationRate.ToSeconds(Defaults.ReloadTicks);

    [Export(PropertyHint.Range, "1,500,1,suffix:m")]
    public float Range { get; set; } = Defaults.Range;

    [Export(PropertyHint.Range, "1,500,1,suffix:m")]
    public float ScopedRange { get; set; } = Defaults.ScopedRange;

    [Export(PropertyHint.Range, "1,8,0.05,suffix:x")]
    public float ScopeZoom { get; set; } = Defaults.ScopeZoom;

    [Export(PropertyHint.Range, "0,2,0.01,suffix:s")]
    public float DrawTime { get; set; } = SimulationRate.ToSeconds(Defaults.DrawTicks);

    /// <summary>At most a snapshot timer's reach.</summary>
    [Export(PropertyHint.Range, "0,8,0.1,suffix:s")]
    public float SkillCooldown { get; set; } = SimulationRate.ToSeconds(Defaults.SkillCooldownTicks);

    [ExportGroup("Spread")]
    [Export(PropertyHint.Range, "0,15,0.05,suffix:°")]
    public float HipSpread { get; set; } = Defaults.HipSpread;

    [Export(PropertyHint.Range, "0,15,0.05,suffix:°")]
    public float ScopedSpread { get; set; } = Defaults.ScopedSpread;

    /// <summary>At most <see cref="PlayerCombat.MaxScopeInTicks"/>.</summary>
    [Export(PropertyHint.Range, "0,1.5,0.01,suffix:s")]
    public float ScopeInTime { get; set; } = SimulationRate.ToSeconds(Defaults.ScopeInTicks);

    [Export(PropertyHint.Range, "0,15,0.05,suffix:°")]
    public float MoveSpread { get; set; } = Defaults.MoveSpread;

    [Export(PropertyHint.Range, "0,15,0.05,suffix:°")]
    public float AirSpread { get; set; } = Defaults.AirSpread;

    [Export(PropertyHint.Range, "0.1,1,0.01,suffix:x")]
    public float CrouchSpreadScale { get; set; } = Defaults.CrouchSpreadScale;

    [Export(PropertyHint.Range, "0,5,0.05,suffix:°")]
    public float BloomPerShot { get; set; } = Defaults.BloomPerShot;

    /// <summary>At most <see cref="PlayerCombat.MaxBloomMilliDegrees"/>.</summary>
    [Export(PropertyHint.Range, "0,15,0.05,suffix:°")]
    public float BloomMax { get; set; } = Defaults.BloomMax;

    [Export(PropertyHint.Range, "0.05,3,0.05,suffix:s")]
    public float BloomRecoveryTime { get; set; } = SimulationRate.ToSeconds(Defaults.BloomRecoveryTicks);

    [ExportGroup("Damage")]
    [Export(PropertyHint.Range, "0,200,1")]
    public int HeadDamage { get; set; } = Defaults.HeadDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int ChestDamage { get; set; } = Defaults.ChestDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int HandsDamage { get; set; } = Defaults.HandsDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int LegsDamage { get; set; } = Defaults.LegsDamage;

    [ExportGroup("Pellets")]
    [Export(PropertyHint.Range, "1,16,1")]
    public int Pellets { get; set; } = Defaults.Pellets;

    [Export(PropertyHint.Range, "0,15,0.1,suffix:°")]
    public float PelletSpread { get; set; } = Defaults.PelletSpread;

    [Export(PropertyHint.Range, "0,15,0.1,suffix:°")]
    public float ScopedPelletSpread { get; set; } = Defaults.ScopedPelletSpread;

    [ExportGroup("Mishap")]
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float MishapChance { get; set; } = Defaults.MishapChance;

    [Export(PropertyHint.Range, "0,20,1")]
    public int MishapSafeShots { get; set; } = Defaults.MishapSafeShots;

    [Export(PropertyHint.Range, "0,32,1")]
    public int FragmentCount { get; set; } = Defaults.FragmentCount;

    [Export(PropertyHint.Range, "0,20,0.5,suffix:m")]
    public float FragmentRange { get; set; } = Defaults.FragmentRange;

    [Export(PropertyHint.Range, "0,200,1")]
    public int FragmentDamage { get; set; } = Defaults.FragmentDamage;

    [Export(PropertyHint.Range, "0,10,0.25,suffix:m")]
    public float BlastRadius { get; set; } = Defaults.BlastRadius;

    [Export(PropertyHint.Range, "0,0.5,0.01,suffix:m")]
    public float BulletRadius { get; set; } = Defaults.BulletRadius;

    [ExportGroup("Projectile")]
    [Export(PropertyHint.Range, "0,100,0.5,suffix:m/s")]
    public float ProjectileSpeed { get; set; } = Defaults.ProjectileSpeed;

    [Export(PropertyHint.Range, "0,0.5,0.01,suffix:m")]
    public float ProjectileRadius { get; set; } = Defaults.ProjectileRadius;

    [Export(PropertyHint.Range, "0,10,0.1,suffix:s")]
    public float ProjectileLifetime { get; set; } = SimulationRate.ToSeconds(Defaults.ProjectileLifetimeTicks);

    [Export(PropertyHint.Range, "0,200,1")]
    public int DirectDamage { get; set; } = Defaults.DirectDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int SplashDamage { get; set; } = Defaults.SplashDamage;

    [Export(PropertyHint.Range, "0,10,0.1,suffix:m")]
    public float SplashRadius { get; set; } = Defaults.SplashRadius;

    [Export(PropertyHint.Range, "0,1,0.05,suffix:x")]
    public float SelfDamageScale { get; set; } = Defaults.SelfDamageScale;

    [Export(PropertyHint.Range, "0,40,0.5,suffix:m/s")]
    public float BlastKnockback { get; set; } = Defaults.BlastKnockback;

    [Export(PropertyHint.Range, "0,2,0.05,suffix:x")]
    public float SelfKnockbackScale { get; set; } = Defaults.SelfKnockbackScale;
}
