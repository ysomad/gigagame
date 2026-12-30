using Game.Combat;
using Game.Combat.Pickups;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.LinkSim;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Combat;
using Game.Tests.Fakes;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>
/// Carrying two weapons and the sniper's scope, between clients at the baseline bad network: 100 ms ping, 2% loss.
/// Every spawn has a sniper rifle lying on it, taken on touch into the holster; both players draw it, the pistol
/// going to the holster.
/// </summary>
public class WeaponSlotsTests
{
    private const int Shooter = 0;
    private const int Target = 1;
    private const int MaxShots = 8;

    private static readonly WeaponStats Sniper = WeaponCatalog.Stats(WeaponId.SniperRifle1);

    /// <summary>Hulls side by side, a little apart.</summary>
    private const float Touching = MovementSettings.HullHalfWidth * 2f + 0.1f;

    [Test]
    public void DrawingTheRifleHolstersThePistolAndASlotKeySwapsOnBothSides()
    {
        var match = Joined();
        var id = match.Client(Shooter).OwnEntityId;
        match.Server.TryGetPlayer(id, out var spawned);
        Assert.That((spawned.Weapon, spawned.HolsteredWeapon), Is.EqualTo((WeaponId.SniperRifle1, WeaponId.Pistol1)));

        Press(match, default, InputButtons.SecondarySlot, 8);
        match.RunSeconds(0.5);

        match.Server.TryGetPlayer(id, out var swapped);
        var predicted = match.Client(Shooter).PredictedState;
        Assert.That((swapped.Weapon, swapped.HolsteredWeapon), Is.EqualTo((WeaponId.Pistol1, WeaponId.SniperRifle1)));
        Assert.That(
            (predicted.Weapon, predicted.HolsteredWeapon), Is.EqualTo((swapped.Weapon, swapped.HolsteredWeapon)));
        Assert.That(predicted.HolsteredAmmo, Is.EqualTo(swapped.HolsteredAmmo));

        Press(match, default, InputButtons.PrimarySlot, 8);
        match.RunSeconds(0.5);
        match.Server.TryGetPlayer(id, out var back);
        Assert.That(back.Weapon, Is.EqualTo(WeaponId.SniperRifle1));
        Assert.That(match.Client(Shooter).PredictedState.Weapon, Is.EqualTo(WeaponId.SniperRifle1));
    }

    [Test]
    public void AnUnscopedSniperKillIsANoScope()
    {
        var match = Joined();
        WalkInto(match);
        Drain(match);

        var killed = FireUntilKilled(match, scoped: false);

        Assert.That(killed.NoScope, Is.True);
    }

    [Test]
    public void AScopedSniperKillIsNoNoScope()
    {
        var match = Joined();
        Drain(match);

        var killed = FireUntilKilled(match, scoped: true);

        Assert.That(killed.NoScope, Is.False);
    }

    /// <summary>
    /// Aims at the drawn target's chest and fires, scoped in fully or not, until the server kills it.
    /// </summary>
    private static CombatEvent FireUntilKilled(MatchHarness match, bool scoped)
    {
        var targetId = match.Client(Target).OwnEntityId;
        var scope = scoped ? InputButtons.Scope : InputButtons.None;
        for (var shot = 0; shot < MaxShots; shot++)
        {
            var aim = AimAtDrawnTarget(match, AttackResolverTests.Chest);
            match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, scope));
            for (var i = 0; i <= Sniper.ScopeInTicks; i++)
            {
                match.Step();
            }

            aim = AimAtDrawnTarget(match, AttackResolverTests.Chest);
            Press(match, aim, InputButtons.Fire | scope, Sniper.ShotTicks + 4);
            match.RunSeconds(0.3);
            while (match.Client(Target).Events.TryDequeue(out var combatEvent))
            {
                if (combatEvent.Kind == CombatEventKind.Killed && combatEvent.VictimId == targetId)
                {
                    return combatEvent;
                }
            }
        }

        Assert.Fail("the target never died");
        return default;
    }

    private static void Press(MatchHarness match, (ushort Yaw, short Pitch) aim, InputButtons buttons, int ticks)
    {
        match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, buttons));
        match.Step();
        var held = buttons & InputButtons.Scope;
        match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, held));
        for (var i = 1; i < ticks; i++)
        {
            match.Step();
        }
    }

    private static (ushort Yaw, short Pitch) AimAtDrawnTarget(MatchHarness match, float height)
    {
        var client = match.Client(Shooter);
        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        Assert.That(client.GetDrawnOtherPlayers(drawn), Is.EqualTo(1));
        var eye = Aim.Eye(client.PredictedState);
        var direction = (drawn[0].Position + new Vector3(0f, height, 0f) - eye).Normalized();
        var yaw = YawAngle.FromRadians(MathF.Atan2(-direction.X, -direction.Z));
        return (yaw, PitchAngle.FromRadians(MathF.Asin(direction.Y)));
    }

    /// <summary>The target walks up to the shooter until they bump.</summary>
    private static void WalkInto(MatchHarness match)
    {
        match.Server.TryGetPlayer(match.Client(Shooter).OwnEntityId, out var shooter);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var target);
        for (var step = 0; step < 40 && shooter.Position.DistanceTo(target.Position) > Touching; step++)
        {
            var toward = shooter.Position - target.Position;
            var yaw = YawAngle.FromRadians(MathF.Atan2(-toward.X, -toward.Z));
            match.SetInput(Target, new PlayerInput(0, PlayerInput.AxisMax, 0, yaw));
            match.RunSeconds(0.1);
            match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out target);
        }

        match.SetInput(Target, default);
        match.RunSeconds(0.5);
    }

    private static void Drain(MatchHarness match)
    {
        while (match.Client(Target).Events.TryDequeue(out _))
        {
        }
    }

    private static MatchHarness Joined()
    {
        var spawns = TestMaps.ArenaSpawns();
        var pickups = new WeaponPickup[spawns.Length];
        for (var i = 0; i < spawns.Length; i++)
        {
            pickups[i] = new WeaponPickup(spawns[i].Feet, WeaponId.SniperRifle1);
        }

        var match = new MatchHarness(2, LinkConditions.FromPing(100, 5, 2f), pickups);
        match.RunSeconds(1);
        match.PressAll(InputButtons.PrimarySlot);
        return match;
    }
}
