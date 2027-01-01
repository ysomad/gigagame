using System;

using Game.Client;
using Game.Combat;
using Game.Combat.Explosions;
using Game.Combat.Pickups;
using Game.Combat.Projectiles;
using Game.Combat.Weapons;
using Game.Net.LinkSim;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>
/// The rocket launcher between clients at the baseline bad network, 100 ms ping and 2% loss: rockets flown on the
/// server, drawn from the launch and explosion events, splash, rocket jumps. Every spawn has a launcher lying on it.
/// </summary>
public class RocketTests
{
    private const int Shooter = 0;
    private const int Other = 1;

    private static readonly WeaponStats Rocket = WeaponCatalog.Stats(WeaponId.RocketLauncher1);

    [Test]
    public void ADirectHitKillsAndEveryoneSeesTheRocketFlyAndBurst()
    {
        var match = Armed();
        var shooterId = match.Client(Shooter).OwnEntityId;
        var otherId = match.Client(Other).OwnEntityId;
        DrainEvents(match.Client(Other));

        match.Server.TryGetPlayer(shooterId, out var shooter);
        match.Server.TryGetPlayer(otherId, out var other);
        AimAndFire(match, Aim.Eye(shooter), Blast.Point(other));
        match.RunSeconds(2);

        match.Server.TryGetPlayer(otherId, out other);
        Assert.That(other.IsAlive, Is.False, "a direct hit does its whole damage");
        var seen = DrainEvents(match.Client(Other));
        Assert.That(seen.Launched, Is.EqualTo(1));
        Assert.That(seen.Exploded, Is.EqualTo(1));
        Assert.That(seen.Killed, Is.EqualTo(1), "killed by the shooter's blast");
    }

    [Test]
    public void ARocketAtTheFeetThrowsTheShooterUpForHalfTheSplash()
    {
        var match = Armed();
        var shooterId = match.Client(Shooter).OwnEntityId;
        match.Server.TryGetPlayer(shooterId, out var before);
        DrainEvents(match.Client(Shooter));

        Fire(match, before.Yaw, (short)-PitchAngle.MaxDown);
        var highest = before.Position.Y;
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            match.Step();
            match.Server.TryGetPlayer(shooterId, out var now);
            highest = Math.Max(highest, now.Position.Y);
        }

        match.Server.TryGetPlayer(shooterId, out var after);
        Assert.That(highest - before.Position.Y, Is.GreaterThan(1f), "thrown well off the ground");
        Assert.That(after.IsAlive, Is.True);
        var taken = before.Health - after.Health;
        Assert.That(taken, Is.InRange(1, (int)(Rocket.SplashDamage * Rocket.SelfDamageScale)), "half at most");
        Assert.That(DrainEvents(match.Client(Shooter)).OwnHits, Is.EqualTo(1), "one hit marker, not two");
    }

    [Test]
    public void ARocketJumpIsNoAssistOnTheJumpersOwnDeath()
    {
        var match = Armed();
        var shooterId = match.Client(Shooter).OwnEntityId;
        var otherId = match.Client(Other).OwnEntityId;
        match.Server.TryGetPlayer(shooterId, out var shooter);
        Fire(match, shooter.Yaw, (short)-PitchAngle.MaxDown);
        match.RunSeconds(2);
        match.Server.TryGetPlayer(shooterId, out shooter);
        Assert.That(shooter.Health, Is.LessThan(WeaponSettings.MaxHealth), "hurt by the own blast");

        match.Server.TryGetPlayer(otherId, out var other);
        AimAndFire(match, Aim.Eye(other), Blast.Point(shooter), Other);
        match.RunSeconds(2);

        Assert.That(match.Client(Shooter).Scores.Length, Is.EqualTo(2));
        foreach (var row in match.Client(Shooter).Scores)
        {
            var expected = row.EntityId == shooterId ? (0, 1, 0) : (1, 0, 0);
            Assert.That((row.Kills, row.Deaths, row.Assists), Is.EqualTo(expected), $"entity {row.EntityId}");
        }
    }

    [Test]
    public void TheShootersPredictionDrawsTheRocketAtOnceFromTheirOwnShot()
    {
        var match = Armed();
        match.Server.TryGetPlayer(match.Client(Shooter).OwnEntityId, out var shooter);
        while (match.Client(Shooter).OwnAttacks.TryDequeue(out _))
        {
        }

        Fire(match, shooter.Yaw, 0);

        var found = false;
        while (match.Client(Shooter).OwnAttacks.TryDequeue(out var attack))
        {
            found |= attack.HasProjectile && attack.Projectile.Weapon == WeaponId.RocketLauncher1;
        }

        Assert.That(found, Is.True);
    }

    [Test]
    public void ALeaversRocketsVanishForEveryone()
    {
        var match = Armed();
        match.Server.TryGetPlayer(match.Client(Shooter).OwnEntityId, out var shooter);
        DrainEvents(match.Client(Other));

        Fire(match, shooter.Yaw, PitchAngle.Max / 2);
        match.RunSeconds(0.5);
        match.Switches[Shooter].Disconnect(1);
        match.RunSeconds(1);

        var seen = DrainEvents(match.Client(Other));
        Assert.That((seen.Launched, seen.Vanished, seen.Exploded), Is.EqualTo((1, 1, 0)));
    }

    /// <summary>Two players with launchers in hand, taken on touch off their spawns.</summary>
    private static MatchHarness Armed()
    {
        var spawns = TestMaps.ArenaSpawns();
        var pickups = new WeaponPickup[spawns.Length];
        for (var i = 0; i < spawns.Length; i++)
        {
            pickups[i] = new WeaponPickup(spawns[i].Feet, WeaponId.RocketLauncher1);
        }

        var match = new MatchHarness(2, LinkConditions.FromPing(100, 5, 2f), pickups);
        match.RunSeconds(1);
        match.Server.TryGetPlayer(match.Client(Shooter).OwnEntityId, out var shooter);
        Assert.That(shooter.Weapon, Is.EqualTo(WeaponId.RocketLauncher1));
        return match;
    }

    private static void AimAndFire(MatchHarness match, Vector3 from, Vector3 to, int client = Shooter)
    {
        var direction = (to - from).Normalized();
        Fire(match, YawAngle.Toward(direction), PitchAngle.FromRadians(MathF.Asin(direction.Y)), client);
    }

    /// <summary>A press of the trigger aimed so; the aim is held after.</summary>
    private static void Fire(MatchHarness match, ushort yaw, short pitch, int client = Shooter)
    {
        match.SetInput(client, new PlayerInput(0, 0, 0, yaw, pitch));
        match.RunSeconds(0.3);
        match.SetInput(client, new PlayerInput(0, 0, 0, yaw, pitch, InputButtons.Fire));
        match.Step();
        match.SetInput(client, new PlayerInput(0, 0, 0, yaw, pitch));
    }

    /// <summary>The events the client got; <c>OwnHits</c> are Hits it dealt itself.</summary>
    private static (int Launched, int Exploded, int Vanished, int Killed, int OwnHits) DrainEvents(
        ClientSession client)
    {
        var (launched, exploded, vanished, killed, ownHits) = (0, 0, 0, 0, 0);
        while (client.ProjectileEvents.TryDequeue(out var projectileEvent))
        {
            launched += projectileEvent.Kind == ProjectileEventKind.Launched ? 1 : 0;
            exploded += projectileEvent.Kind == ProjectileEventKind.Exploded ? 1 : 0;
            vanished += projectileEvent.Kind == ProjectileEventKind.Vanished ? 1 : 0;
        }

        while (client.Events.TryDequeue(out var combatEvent))
        {
            killed += combatEvent is { Kind: CombatEventKind.Killed, Attack: AttackKind.Blast } ? 1 : 0;
            var own = combatEvent.AttackerId == client.OwnEntityId && combatEvent.VictimId == client.OwnEntityId;
            ownHits += combatEvent.Kind == CombatEventKind.Hit && own ? 1 : 0;
        }

        return (launched, exploded, vanished, killed, ownHits);
    }
}
