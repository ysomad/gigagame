using Game.Combat.Hits;
using Game.Simulation;

namespace Game.Combat.Weapons;

/// <summary>
/// One weapon's balance in ticks, meters and hit points. Properties with a setter are tunable: the
/// game overrides them once at start from a <see cref="WeaponStatsTuning"/> and never again; their
/// starting values are in <see cref="WeaponCatalog"/>.
/// </summary>
public sealed class WeaponStats
{
    public WeaponStats(
        int magazine,
        double shotTime,
        double reloadTime,
        float range,
        float scopeZoom,
        int headDamage,
        int chestDamage,
        int handsDamage,
        int legsDamage,
        bool automatic = false,
        int pellets = 1,
        float pelletSpread = 0f,
        float mishapChance = 0f,
        int mishapSafeShots = 0,
        int fragmentCount = 0,
        float fragmentRange = 0f,
        int fragmentDamage = 0,
        float blastRadius = 0f,
        WeaponSpread? spread = null,
        float scopedPelletSpread = -1f,
        float scopedRange = -1f,
        double skillCooldown = 0,
        double drawTime = 0.5,
        float bulletRadius = 0f,
        ProjectileStats? projectile = null)
    {
        spread ??= new WeaponSpread();
        Magazine = magazine;
        ShotTicks = SimulationRate.ToTicks(shotTime);
        ReloadTicks = SimulationRate.ToTicks(reloadTime);
        Range = range;
        ScopeZoom = scopeZoom;
        HeadDamage = headDamage;
        ChestDamage = chestDamage;
        HandsDamage = handsDamage;
        LegsDamage = legsDamage;
        Automatic = automatic;
        Pellets = pellets;
        PelletSpread = pelletSpread;
        MishapChance = mishapChance;
        MishapSafeShots = mishapSafeShots;
        FragmentCount = fragmentCount;
        FragmentRange = fragmentRange;
        FragmentDamage = fragmentDamage;
        BlastRadius = blastRadius;
        BulletRadius = bulletRadius;
        HipSpread = spread.Hip;
        ScopedSpread = spread.Scoped;
        ScopeInTicks = SimulationRate.ToTicks(spread.ScopeInTime);
        MoveSpread = spread.Move;
        AirSpread = spread.Air;
        CrouchSpreadScale = spread.CrouchScale;
        BloomPerShot = spread.BloomPerShot;
        BloomMax = spread.BloomMax;
        BloomRecoveryTicks = SimulationRate.ToTicks(spread.BloomRecoveryTime);
        ScopedPelletSpread = scopedPelletSpread < 0f ? pelletSpread : scopedPelletSpread;
        ScopedRange = scopedRange < 0f ? range : scopedRange;
        SkillCooldownTicks = SimulationRate.ToTicks(skillCooldown);
        DrawTicks = SimulationRate.ToTicks(drawTime);
        projectile ??= new ProjectileStats();
        ProjectileSpeed = projectile.Speed;
        ProjectileRadius = projectile.Radius;
        ProjectileLifetimeTicks = SimulationRate.ToTicks(projectile.Lifetime);
        DirectDamage = projectile.DirectDamage;
        SplashDamage = projectile.SplashDamage;
        SplashRadius = projectile.SplashRadius;
        SelfDamageScale = projectile.SelfDamageScale;
        BlastKnockback = projectile.Knockback;
        SelfKnockbackScale = projectile.SelfKnockbackScale;
    }

    /// <summary>Sent in snapshots: at most <see cref="WeaponCatalog.MaxMagazine"/>.</summary>
    public int Magazine { get; }

    /// <summary>From one shot to the next.</summary>
    public int ShotTicks { get; private set; }

    public int ReloadTicks { get; private set; }

    public float Range { get; private set; }

    /// <summary>How much the view zooms while scoped: the tangent of half the field of view is divided by it.</summary>
    public float ScopeZoom { get; private set; }

    public int HeadDamage { get; private set; }

    public int ChestDamage { get; private set; }

    public int HandsDamage { get; private set; }

    public int LegsDamage { get; private set; }

    /// <summary>Fires while the trigger is held; otherwise once per press.</summary>
    public bool Automatic { get; }

    /// <summary>Rays one shot fires, each doing its body part's damage; see <see cref="PelletPattern"/>.</summary>
    public int Pellets { get; private set; }

    /// <summary>Degrees from the aim to the outer pellets.</summary>
    public float PelletSpread { get; private set; }

    /// <summary>
    /// Chance, 0 to 1, that a shot blows the gun up in the hands; see <see cref="Explosions.GunExplosion"/>.
    /// </summary>
    public float MishapChance { get; private set; }

    /// <summary>Shots after picking the gun up that never blow it up.</summary>
    public int MishapSafeShots { get; private set; }

    /// <summary>Pieces a blown-up gun throws.</summary>
    public int FragmentCount { get; private set; }

    public float FragmentRange { get; private set; }

    /// <summary>What one piece does to whoever it hits, wherever it hits.</summary>
    public int FragmentDamage { get; private set; }

    /// <summary>Anyone this close to a blown-up gun, with nothing in between, dies whatever the pieces do.</summary>
    public float BlastRadius { get; private set; }

    /// <summary>How thick a shot is: it hits a body passing this close to a hitbox. 0 is a thin ray.</summary>
    public float BulletRadius { get; private set; }

    /// <summary>
    /// Degrees from the aim a shot may stray from the hip, standing still; see <see cref="ShotSpread"/>.
    /// </summary>
    public float HipSpread { get; private set; }

    /// <summary>The same once scoped in fully (<see cref="ScopeInTicks"/>).</summary>
    public float ScopedSpread { get; private set; }

    /// <summary>From raising the sights to <see cref="ScopedSpread"/>; the spread narrows on the way.</summary>
    public int ScopeInTicks { get; private set; }

    /// <summary>Degrees added moving at walking speed, in step with speed.</summary>
    public float MoveSpread { get; private set; }

    /// <summary>Degrees added off the ground.</summary>
    public float AirSpread { get; private set; }

    /// <summary>The spread is multiplied by this crouched or crawling.</summary>
    public float CrouchSpreadScale { get; private set; }

    /// <summary>Degrees each shot adds to the next, up to <see cref="BloomMax"/>.</summary>
    public float BloomPerShot { get; private set; }

    public float BloomMax { get; private set; }

    /// <summary>From <see cref="BloomMax"/> back to none without shooting.</summary>
    public int BloomRecoveryTicks { get; private set; }

    /// <summary><see cref="PelletSpread"/> while scoped.</summary>
    public float ScopedPelletSpread { get; private set; }

    /// <summary><see cref="Range"/> while scoped.</summary>
    public float ScopedRange { get; private set; }

    /// <summary>From one use of the weapon's skill to the next; see <see cref="WeaponDefinition.Skill"/>.</summary>
    public int SkillCooldownTicks { get; private set; }

    /// <summary>From taking the weapon in hand to its first shot.</summary>
    public int DrawTicks { get; private set; }

    /// <summary>
    /// Meters per second a shot flies as a projectile that explodes where it lands
    /// (<see cref="Projectiles.ProjectileFlight"/>); 0 for a gun firing rays.
    /// </summary>
    public float ProjectileSpeed { get; private set; }

    /// <summary>A projectile hits a body passing this close to its box; walls stop it along its middle.</summary>
    public float ProjectileRadius { get; private set; }

    /// <summary>A projectile that has hit nothing explodes this long after it was fired.</summary>
    public int ProjectileLifetimeTicks { get; private set; }

    /// <summary>What a projectile does to the body it hits, on top of no splash.</summary>
    public int DirectDamage { get; private set; }

    /// <summary>What an explosion does at its middle, falling off to nothing at <see cref="SplashRadius"/>.</summary>
    public int SplashDamage { get; private set; }

    public float SplashRadius { get; private set; }

    /// <summary>The share of the splash its own shooter takes.</summary>
    public float SelfDamageScale { get; private set; }

    /// <summary>
    /// Meters per second an explosion pushes a body away from it at its middle, falling off as the damage does.
    /// </summary>
    public float BlastKnockback { get; private set; }

    /// <summary>The share of the push its own shooter gets: a rocket jump.</summary>
    public float SelfKnockbackScale { get; private set; }

    public bool FiresProjectiles => ProjectileSpeed > 0f;

    public float PelletSpreadFor(bool scoped) => scoped ? ScopedPelletSpread : PelletSpread;

    public float RangeFor(bool scoped) => scoped ? ScopedRange : Range;

    public int Damage(BodyPart part) => part switch
    {
        BodyPart.Head => HeadDamage,
        BodyPart.Hands => HandsDamage,
        BodyPart.Legs => LegsDamage,
        _ => ChestDamage,
    };

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public void Apply(WeaponStatsTuning tuning)
    {
        ShotTicks = SimulationRate.ToTicks(tuning.ShotTime);
        ReloadTicks = SimulationRate.ToTicks(tuning.ReloadTime);
        Range = tuning.Range;
        ScopeZoom = tuning.ScopeZoom;
        HeadDamage = tuning.HeadDamage;
        ChestDamage = tuning.ChestDamage;
        HandsDamage = tuning.HandsDamage;
        LegsDamage = tuning.LegsDamage;
        Pellets = tuning.Pellets;
        PelletSpread = tuning.PelletSpread;
        MishapChance = tuning.MishapChance;
        MishapSafeShots = tuning.MishapSafeShots;
        FragmentCount = tuning.FragmentCount;
        FragmentRange = tuning.FragmentRange;
        FragmentDamage = tuning.FragmentDamage;
        BlastRadius = tuning.BlastRadius;
        BulletRadius = tuning.BulletRadius;
        HipSpread = tuning.HipSpread;
        ScopedSpread = tuning.ScopedSpread;
        ScopeInTicks = SimulationRate.ToTicks(tuning.ScopeInTime);
        MoveSpread = tuning.MoveSpread;
        AirSpread = tuning.AirSpread;
        CrouchSpreadScale = tuning.CrouchSpreadScale;
        BloomPerShot = tuning.BloomPerShot;
        BloomMax = tuning.BloomMax;
        BloomRecoveryTicks = SimulationRate.ToTicks(tuning.BloomRecoveryTime);
        ScopedPelletSpread = tuning.ScopedPelletSpread;
        ScopedRange = tuning.ScopedRange;
        SkillCooldownTicks = SimulationRate.ToTicks(tuning.SkillCooldown);
        DrawTicks = SimulationRate.ToTicks(tuning.DrawTime);
        ProjectileSpeed = tuning.ProjectileSpeed;
        ProjectileRadius = tuning.ProjectileRadius;
        ProjectileLifetimeTicks = SimulationRate.ToTicks(tuning.ProjectileLifetime);
        DirectDamage = tuning.DirectDamage;
        SplashDamage = tuning.SplashDamage;
        SplashRadius = tuning.SplashRadius;
        SelfDamageScale = tuning.SelfDamageScale;
        BlastKnockback = tuning.BlastKnockback;
        SelfKnockbackScale = tuning.SelfKnockbackScale;
    }
}
