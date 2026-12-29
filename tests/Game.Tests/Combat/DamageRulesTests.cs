using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat;

public class DamageRulesTests
{
    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);

    [Test]
    public void EachPartTakesItsOwnDamage()
    {
        var pistol = WeaponId.Pistol1;
        Assert.That(DamageRules.Damage(pistol, AttackKind.Shot, BodyPart.Head), Is.EqualTo(Pistol.HeadDamage));
        Assert.That(DamageRules.Damage(pistol, AttackKind.Shot, BodyPart.Chest), Is.EqualTo(Pistol.ChestDamage));
        Assert.That(DamageRules.Damage(pistol, AttackKind.Shot, BodyPart.Hands), Is.EqualTo(Pistol.HandsDamage));
        Assert.That(DamageRules.Damage(pistol, AttackKind.Shot, BodyPart.Legs), Is.EqualTo(Pistol.LegsDamage));
        Assert.That(DamageRules.Damage(pistol, AttackKind.None, BodyPart.Head), Is.Zero);
    }

    [Test]
    public void ThePistolHurtsTheHeadMostAndTheHandsLeast()
    {
        Assert.That(Pistol.HeadDamage, Is.GreaterThan(Pistol.ChestDamage));
        Assert.That(Pistol.ChestDamage, Is.GreaterThan(Pistol.LegsDamage));
        Assert.That(Pistol.LegsDamage, Is.GreaterThan(Pistol.HandsDamage));
    }

    [Test]
    public void DamageKillsAtZeroAndStartsTheRespawnTimer()
    {
        var victim = Alive();

        Assert.That(DamageRules.Apply(ref victim, 80, 10), Is.False);
        Assert.That(victim.Health, Is.EqualTo(20));
        Assert.That(DamageRules.Apply(ref victim, 25, 11), Is.True);
        Assert.That(victim.Health, Is.Zero);
        Assert.That(victim.IsAlive, Is.False);
        Assert.That(victim.RespawnTick, Is.EqualTo(11 + WeaponSettings.RespawnTicks));
        Assert.That(DamageRules.Apply(ref victim, 25, 12), Is.False, "no second death");
    }

    [Test]
    public void RespawnIsDueAfterTheTimerAndGivesANewLife()
    {
        var player = Alive();
        player.Ammo = 2;
        DamageRules.Apply(ref player, 500, 100);
        var serial = player.SpawnSerial;

        Assert.That(DamageRules.IsRespawnDue(player, 100 + WeaponSettings.RespawnTicks - 1), Is.False);
        Assert.That(DamageRules.IsRespawnDue(player, 100 + WeaponSettings.RespawnTicks), Is.True);

        var spawn = new SpawnPoint(new Vector3(3f, 0f, 4f), 1234);
        DamageRules.Respawn(ref player, spawn);
        Assert.That(player.IsAlive, Is.True);
        Assert.That(player.Health, Is.EqualTo(WeaponSettings.MaxHealth));
        Assert.That(player.Position, Is.EqualTo(spawn.Feet));
        Assert.That(player.Yaw, Is.EqualTo(spawn.Yaw));
        Assert.That(player.Ammo, Is.EqualTo(Pistol.Magazine));
        Assert.That(player.SpawnSerial, Is.EqualTo((byte)(serial + 1)));
        Assert.That(player.RespawnTick, Is.Zero);
        Assert.That(player.Pose, Is.EqualTo(new PlayerPose { Clip = PoseClip.GetUp }), "a new life, nothing blended");
    }

    [Test]
    public void SpawnSerialWrapsWithinItsWireRange()
    {
        var player = Alive();
        player.SpawnSerial = PlayerState.SpawnSerials - 1;
        DamageRules.Respawn(ref player, new SpawnPoint(Vector3.Zero, 0));

        Assert.That(player.SpawnSerial, Is.Zero);
    }

    [Test]
    public void AHitThatDoesNotKillLeavesThePoseAlone()
    {
        var victim = Alive();
        victim.Pose = new PlayerPose { Clip = PoseClip.Idle, Phase = 123 };

        DamageRules.Apply(ref victim, 10, 10);

        Assert.That(victim.Pose, Is.EqualTo(new PlayerPose { Clip = PoseClip.Idle, Phase = 123 }));
    }

    [Test]
    public void DeathFellsTheBodyFromWhateverItDid()
    {
        var victim = Alive();
        victim.Pose = new PlayerPose { Clip = PoseClip.Sprint };

        DamageRules.Apply(ref victim, 500, 10);

        Assert.That(victim.Pose.Clip, Is.EqualTo(PoseClip.Death));
        Assert.That(victim.Pose.FromClip, Is.EqualTo(PoseClip.Sprint));
    }

    [Test]
    public void AStrikeHurtsTheSameWhereverItLandsWhateverIsInHand()
    {
        foreach (var part in new[] { BodyPart.Head, BodyPart.Chest, BodyPart.Hands, BodyPart.Legs })
        {
            var damage = DamageRules.Damage(WeaponId.Shotgun1, AttackKind.Strike, part);
            Assert.That(damage, Is.EqualTo(WeaponSettings.StrikeDamage));
        }
    }

    [Test]
    public void HealingStopsAtFullAndSkipsTheDead()
    {
        var player = Alive();
        DamageRules.Apply(ref player, 90, 10);

        DamageRules.Heal(ref player, 25);
        Assert.That(player.Health, Is.EqualTo(35));
        DamageRules.Heal(ref player, 500);
        Assert.That(player.Health, Is.EqualTo(WeaponSettings.MaxHealth));

        DamageRules.Apply(ref player, 500, 11);
        DamageRules.Heal(ref player, 25);
        Assert.That(player.Health, Is.Zero);
    }

    private static PlayerState Alive()
    {
        var player = new PlayerState();
        DamageRules.Respawn(ref player, new SpawnPoint(Vector3.Zero, 0));
        return player;
    }
}
