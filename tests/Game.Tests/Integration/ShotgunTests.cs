using Game.Combat;
using Game.Combat.Explosions;
using Game.Combat.Pickups;
using Game.Combat.Scores;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.LinkSim;
using Game.Net.Messages;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Fakes;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>
/// Weapons off the map and the shotgun that blows up, between clients at the baseline bad network: 100 ms ping,
/// 2% loss. Every spawn has a shotgun lying on it.
/// </summary>
public class ShotgunTests
{
    private const int Holder = 0;
    private const int Other = 1;

    private static readonly WeaponStats Shotgun = WeaponCatalog.Stats(WeaponId.Shotgun1);

    /// <summary>Hulls side by side, a little apart.</summary>
    private const float Touching = MovementSettings.HullHalfWidth * 2f + 0.1f;

    /// <summary>Enough shots, reloading as needed, for a 30% chance to come up for sure.</summary>
    private const int MaxShots = 40;

    [Test]
    public void StandingOnAWeaponLeavesItUntilTheUseKeyIsPressed()
    {
        var spawns = TestMaps.ArenaSpawns();
        var pickups = new WeaponPickup[spawns.Length];
        for (var i = 0; i < spawns.Length; i++)
        {
            pickups[i] = new WeaponPickup(spawns[i].Feet, WeaponId.Shotgun1);
        }

        var match = new MatchHarness(2, LinkConditions.FromPing(100, 5, 2f), pickups);
        match.RunSeconds(1);
        match.Server.TryGetPlayer(match.Client(Holder).OwnEntityId, out var holder);

        Assert.That(holder.Weapon, Is.EqualTo(WeaponId.Pistol1));
    }

    [Test]
    public void PressingUseOnAWeaponTakesItAndTheOwnerKnows()
    {
        var match = Joined();
        var id = match.Client(Holder).OwnEntityId;
        match.Server.TryGetPlayer(id, out var holder);

        Assert.That(holder.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(holder.Ammo, Is.EqualTo(Shotgun.Magazine));
        Assert.That(match.Client(Holder).PredictedState.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(
            match.Client(Holder).PickupsOnMap & (1u << SpawnIndex(holder.Position)), Is.Zero, "taken, not drawn");
    }

    [Test]
    public void TheShotgunBlowsUpOnlyAfterItsSafeShotsKillingItsHolderAsASelfKill()
    {
        var match = Joined();
        var holderId = match.Client(Holder).OwnEntityId;
        WalkApart(match);

        var explodedAt = FireUntilDead(match, aimAway: true);

        Assert.That(explodedAt, Is.GreaterThan(Shotgun.MishapSafeShots), "the first shots are safe");
        match.RunSeconds(0.5);
        Assert.That(CountSelfKills(match.Client(Other), holderId), Is.EqualTo(1), "others see the gun go");
        var row = Row(match.Client(Other).Scores, holderId);
        Assert.That((row.Kills, row.Deaths), Is.EqualTo((0, 1)), "a death, not a kill");
    }

    [Test]
    public void TheBlastKillsAPlayerHuggingTheHolder()
    {
        var match = Joined();
        var holderId = match.Client(Holder).OwnEntityId;
        var otherId = match.Client(Other).OwnEntityId;
        WalkInto(match);
        match.Server.TryGetPlayer(holderId, out var holder);
        match.Server.TryGetPlayer(otherId, out var other);
        Assert.That(holder.Position.DistanceTo(other.Position), Is.LessThan(Touching), "hugging");

        FireUntilDead(match, aimAway: true);
        match.RunSeconds(0.5);

        match.Server.TryGetPlayer(otherId, out other);
        Assert.That(other.IsAlive, Is.False, "within the blast, in sight");
    }

    [Test]
    public void TheSkillBlowsTheShotgunUpAtOnceKillingTheHolderAndAHugger()
    {
        var match = Joined();
        var holderId = match.Client(Holder).OwnEntityId;
        var otherId = match.Client(Other).OwnEntityId;
        WalkInto(match);
        while (match.Client(Other).Events.TryDequeue(out _))
        {
        }

        Press(match, AwayFromOther(match), InputButtons.Skill, 4);
        match.RunSeconds(0.5);

        match.Server.TryGetPlayer(holderId, out var holder);
        match.Server.TryGetPlayer(otherId, out var other);
        Assert.That(holder.IsAlive, Is.False);
        Assert.That(CountSelfKills(match.Client(Other), holderId, AttackKind.Skill), Is.EqualTo(1));
        Assert.That(other.IsAlive, Is.False, "within the blast, in sight");
    }

    [Test]
    public void ATakenWeaponComesBackOnTheMapInTime()
    {
        var match = Joined();
        var holderId = match.Client(Holder).OwnEntityId;
        match.Server.TryGetPlayer(holderId, out var holder);
        var bit = 1u << SpawnIndex(holder.Position);
        Assert.That(match.Client(Other).PickupsOnMap & bit, Is.Zero);

        // Off the spot, so it is not taken again the moment it is back.
        match.SetInput(Holder, new PlayerInput(0, PlayerInput.AxisMax, 0, 0));
        match.RunSeconds(0.5);
        match.SetInput(Holder, default);
        match.RunSeconds(WeaponSettings.PickupRespawnTicks / (double)SimulationRate.TicksPerSecond);

        Assert.That(match.Client(Other).PickupsOnMap & bit, Is.EqualTo(bit));
    }

    /// <summary>Fires, reloading when empty, until the holder dies; returns the shot that killed them.</summary>
    private static int FireUntilDead(MatchHarness match, bool aimAway)
    {
        var holderId = match.Client(Holder).OwnEntityId;
        var yaw = aimAway ? AwayFromOther(match) : (ushort)0;
        for (var shot = 1; shot <= MaxShots; shot++)
        {
            match.Server.TryGetPlayer(holderId, out var before);
            if (before.Ammo == 0)
            {
                Press(match, yaw, InputButtons.Reload, Shotgun.ReloadTicks + 4);
            }

            Press(match, yaw, InputButtons.Fire, Shotgun.ShotTicks + 4);
            match.Server.TryGetPlayer(holderId, out var after);
            if (!after.IsAlive)
            {
                return shot;
            }
        }

        Assert.Fail("the shotgun never blew up");
        return 0;
    }

    private static void Press(MatchHarness match, ushort yaw, InputButtons button, int ticks)
    {
        match.SetInput(Holder, new PlayerInput(0, 0, 0, yaw, 0, button));
        match.Step();
        match.SetInput(Holder, new PlayerInput(0, 0, 0, yaw));
        for (var i = 1; i < ticks; i++)
        {
            match.Step();
        }
    }

    /// <summary>The other player walks up to the holder until they bump.</summary>
    private static void WalkInto(MatchHarness match)
    {
        match.Server.TryGetPlayer(match.Client(Holder).OwnEntityId, out var holder);
        match.Server.TryGetPlayer(match.Client(Other).OwnEntityId, out var other);
        for (var step = 0; step < 40 && holder.Position.DistanceTo(other.Position) > Touching; step++)
        {
            match.SetInput(Other, new PlayerInput(0, PlayerInput.AxisMax, 0, YawTo(other.Position, holder.Position)));
            match.RunSeconds(0.1);
            match.Server.TryGetPlayer(match.Client(Other).OwnEntityId, out other);
        }

        match.SetInput(Other, default);
        match.RunSeconds(0.5);
    }

    /// <summary>Spawns are random: the other walks off until well out of the blast.</summary>
    private static void WalkApart(MatchHarness match)
    {
        match.Server.TryGetPlayer(match.Client(Holder).OwnEntityId, out var holder);
        match.Server.TryGetPlayer(match.Client(Other).OwnEntityId, out var other);
        match.SetInput(Other, new PlayerInput(0, PlayerInput.AxisMax, 0, YawTo(holder.Position, other.Position)));
        match.RunSeconds(1.5);
        match.SetInput(Other, default);
        match.RunSeconds(0.5);
    }

    private static ushort AwayFromOther(MatchHarness match)
    {
        match.Server.TryGetPlayer(match.Client(Holder).OwnEntityId, out var holder);
        match.Server.TryGetPlayer(match.Client(Other).OwnEntityId, out var other);
        return YawTo(other.Position, holder.Position);
    }

    private static ushort YawTo(Vector3 from, Vector3 to)
    {
        var direction = to - from;
        return YawAngle.FromRadians(MathF.Atan2(-direction.X, -direction.Z));
    }

    private static MatchHarness Joined()
    {
        var spawns = TestMaps.ArenaSpawns();
        var pickups = new WeaponPickup[spawns.Length];
        for (var i = 0; i < spawns.Length; i++)
        {
            pickups[i] = new WeaponPickup(spawns[i].Feet, WeaponId.Shotgun1);
        }

        var match = new MatchHarness(2, LinkConditions.FromPing(100, 5, 2f), pickups);
        match.RunSeconds(1);
        match.PressUseAll();
        return match;
    }

    private static int SpawnIndex(Vector3 feet)
    {
        var spawns = TestMaps.ArenaSpawns();
        for (var i = 0; i < spawns.Length; i++)
        {
            if (new Vector2(spawns[i].Feet.X - feet.X, spawns[i].Feet.Z - feet.Z).Length() < 0.5f)
            {
                return i;
            }
        }

        Assert.Fail($"no spawn at {feet}");
        return -1;
    }

    private static int CountSelfKills(
        Game.Client.ClientSession client, int entityId, AttackKind attack = AttackKind.Shot)
    {
        var count = 0;
        while (client.Events.TryDequeue(out var combatEvent))
        {
            var selfKill = combatEvent.Kind == CombatEventKind.Killed && combatEvent.AttackerId == entityId
                && combatEvent.VictimId == entityId && combatEvent.Attack == attack
                && combatEvent.Weapon == WeaponId.Shotgun1;
            count += selfKill ? 1 : 0;
        }

        return count;
    }

    private static ScoreRow Row(ReadOnlySpan<ScoreRow> scores, int entityId)
    {
        foreach (var row in scores)
        {
            if (row.EntityId == entityId)
            {
                return row;
            }
        }

        Assert.Fail($"no row for {entityId}");
        return default;
    }
}
