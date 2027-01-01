using System;

using Game.Client;
using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Net.LinkSim;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Combat;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>The strike and the kill heal between clients at the baseline bad network: 100 ms ping, 2% loss.</summary>
public class StrikeTests
{
    private const int Striker = 0;
    private const int Target = 1;

    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);

    private static LinkConditions Baseline => LinkConditions.FromPing(100, 5, 2f);

    [Test]
    public void AStrikeAtANeighbourHurtsAndPushesThemAway()
    {
        var match = Joined();
        WalkUpTo(match, Striker, Target);
        var before = Distance(match);

        Assert.That(Strike(match, Striker, Target), Is.True, "predicted at once");
        match.RunSeconds(0.1);
        var targetId = match.Client(Target).OwnEntityId;
        match.Server.TryGetPlayer(targetId, out var pushed);
        Assert.That(pushed.Velocity.Y, Is.GreaterThan(0f), "lifted");
        match.RunSeconds(0.6);

        match.Server.TryGetPlayer(targetId, out var target);
        Assert.That(target.Health, Is.EqualTo(WeaponSettings.MaxHealth - WeaponSettings.StrikeDamage));
        Assert.That(Distance(match), Is.GreaterThan(before + 1f), "knocked back");
        Assert.That(match.Client(Target).PredictedState.Health, Is.EqualTo(target.Health), "the victim knows");
        match.RunSeconds(1);
        match.Server.TryGetPlayer(targetId, out var settled);
        Assert.That(match.Client(Target).PredictedState.WithoutPose(), Is.EqualTo(settled.WithoutPose()));
    }

    [Test]
    public void AStrikeAwayFromEveryoneDoesNothingButOthersHearIt()
    {
        var match = Joined();

        Strike(match, Striker, Target, away: true);
        match.RunSeconds(0.6);

        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var target);
        Assert.That(target.Health, Is.EqualTo(WeaponSettings.MaxHealth));
        var strikerId = match.Client(Striker).OwnEntityId;
        Assert.That(CountStrikes(match.Client(Target), strikerId), Is.EqualTo(1));
    }

    [Test]
    public void TheServerHoldsTheCooldownWhateverTheClientSends()
    {
        var match = Joined();
        WalkUpTo(match, Striker, Target);
        for (var i = 0; i < 6; i++)
        {
            Strike(match, Striker, Target);
            match.RunSeconds(0.2);
        }

        match.RunSeconds(0.5);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var target);
        Assert.That(target.Health, Is.EqualTo(WeaponSettings.MaxHealth - WeaponSettings.StrikeDamage));
    }

    [Test]
    public void AKillHealsTheKillerUpToFull()
    {
        var match = Joined();
        Shoot(match, Target, Striker);
        match.RunSeconds(0.5);
        var strikerId = match.Client(Striker).OwnEntityId;
        match.Server.TryGetPlayer(strikerId, out var hurt);
        Assert.That(hurt.Health, Is.LessThan(WeaponSettings.MaxHealth));

        var shots = (WeaponSettings.MaxHealth + Pistol.HandsDamage - 1) / Pistol.HandsDamage;
        for (var i = 0; i < shots; i++)
        {
            Shoot(match, Striker, Target);
        }

        match.RunSeconds(0.5);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var dead);
        Assert.That(dead.IsAlive, Is.False);
        match.Server.TryGetPlayer(strikerId, out var healed);
        var expected = Math.Min(hurt.Health + WeaponSettings.KillHeal, WeaponSettings.MaxHealth);
        Assert.That(healed.Health, Is.EqualTo(expected));
        Assert.That(match.Client(Striker).PredictedState.Health, Is.EqualTo(expected), "the killer knows");
    }

    [Test]
    public void BothDieInATradeWhateverTheirSlots()
    {
        // No jitter or loss: both shots must reach the server in the same tick.
        var match = Joined(LinkConditions.FromPing(100, 0, 0f));
        var oneShot = Pistol.Damage(BodyPart.Chest);
        HurtUntilOneShotLeft(match, Striker, Target, oneShot);
        HurtUntilOneShotLeft(match, Target, Striker, oneShot);

        var aimAtTarget = AimAt(match, Striker, AttackResolverTests.Chest);
        var aimAtStriker = AimAt(match, Target, AttackResolverTests.Chest);
        var scope = InputButtons.Scope;
        for (var i = 0; i <= Pistol.ScopeInTicks + 1; i++)
        {
            var fire = i > Pistol.ScopeInTicks ? InputButtons.Fire : InputButtons.None;
            match.SetInput(Striker, new PlayerInput(0, 0, 0, aimAtTarget.Yaw, aimAtTarget.Pitch, scope | fire));
            match.SetInput(Target, new PlayerInput(0, 0, 0, aimAtStriker.Yaw, aimAtStriker.Pitch, scope | fire));
            match.Step();
        }

        match.SetInput(Striker, default);
        match.SetInput(Target, default);
        match.RunSeconds(0.5);
        match.Server.TryGetPlayer(match.Client(Striker).OwnEntityId, out var striker);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var target);
        Assert.That((striker.IsAlive, target.IsAlive), Is.EqualTo((false, false)), "no kill heal saves the lower slot");
    }

    private static void HurtUntilOneShotLeft(MatchHarness match, int from, int to, int oneShot)
    {
        var victimId = match.Client(to).OwnEntityId;
        match.Server.TryGetPlayer(victimId, out var victim);
        for (var i = 0; i < 10 && victim.Health > oneShot; i++)
        {
            Shoot(match, from, to);
            match.RunSeconds(0.3);
            match.Server.TryGetPlayer(victimId, out victim);
        }

        Assert.That(victim.Health, Is.InRange(1, oneShot), "one shot from death");
    }

    private static MatchHarness Joined() => Joined(Baseline);

    private static MatchHarness Joined(LinkConditions link)
    {
        var match = new MatchHarness(2, link);
        match.RunSeconds(1);
        Drain(match.Client(Striker));
        Drain(match.Client(Target));
        return match;
    }

    /// <summary>Walks at the target as drawn until the server has them well within reach, then stops.</summary>
    private static void WalkUpTo(MatchHarness match, int from, int to)
    {
        for (var i = 0; i < 400 && Distance(match) > WeaponSettings.StrikeRange * 0.6f; i++)
        {
            var aim = AimAt(match, from, AttackResolverTests.Chest);
            match.SetInput(from, new PlayerInput(0, PlayerInput.AxisMax, 0, aim.Yaw, aim.Pitch));
            match.Step();
        }

        match.SetInput(from, default);
        match.RunSeconds(0.5);
        Assert.That(Distance(match), Is.LessThan(WeaponSettings.StrikeRange * 0.8f), $"walked up to client {to}");
    }

    /// <summary>
    /// The strike key pressed one tick at the target's chest as drawn, or the other way; true if it was predicted.
    /// </summary>
    private static bool Strike(MatchHarness match, int from, int to, bool away = false)
    {
        var aim = AimAt(match, from, AttackResolverTests.Chest);
        aim.Yaw = away ? (ushort)(aim.Yaw + 32768) : aim.Yaw;
        match.SetInput(from, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, InputButtons.Strike));
        match.Step();
        match.SetInput(from, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch));
        match.Step();
        var struck = false;
        while (match.Client(from).OwnAttacks.TryDequeue(out var attack))
        {
            struck |= attack.Kind == AttackKind.Strike;
        }

        Assert.That(to, Is.Not.EqualTo(from));
        return struck;
    }

    /// <summary>One scoped pistol shot at the chest as drawn, then a pause longer than the fire rate.</summary>
    private static void Shoot(MatchHarness match, int from, int to)
    {
        var scope = InputButtons.Scope;
        var aim = AimAt(match, from, AttackResolverTests.Chest);
        match.SetInput(from, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, scope));
        for (var i = 0; i <= Pistol.ScopeInTicks; i++)
        {
            match.Step();
        }

        aim = AimAt(match, from, AttackResolverTests.Chest);
        match.SetInput(from, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, InputButtons.Fire | scope));
        match.Step();
        match.SetInput(from, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch));
        for (var i = 1; i < Pistol.ShotTicks * 2; i++)
        {
            match.Step();
        }

        Assert.That(to, Is.Not.EqualTo(from));
        Drain(match.Client(from));
    }

    /// <summary>From the client's predicted eye at the one other player it draws.</summary>
    private static (ushort Yaw, short Pitch) AimAt(MatchHarness match, int from, float height)
    {
        var client = match.Client(from);
        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        Assert.That(client.GetDrawnOtherPlayers(drawn), Is.EqualTo(1));
        var eye = Aim.Eye(client.PredictedState);
        var direction = (drawn[0].Position + new Vector3(0f, height, 0f) - eye).Normalized();
        var yaw = YawAngle.FromRadians(MathF.Atan2(-direction.X, -direction.Z));
        return (yaw, PitchAngle.FromRadians(MathF.Asin(direction.Y)));
    }

    /// <summary>Between the two players on the server, along the ground.</summary>
    private static float Distance(MatchHarness match)
    {
        match.Server.TryGetPlayer(match.Client(Striker).OwnEntityId, out var a);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var b);
        return new Vector2(a.Position.X - b.Position.X, a.Position.Z - b.Position.Z).Length();
    }

    private static int CountStrikes(ClientSession client, int attackerId)
    {
        var count = 0;
        while (client.Events.TryDequeue(out var combatEvent))
        {
            var strike = combatEvent.Kind == CombatEventKind.Attacked && combatEvent.Attack == AttackKind.Strike;
            count += strike && combatEvent.AttackerId == attackerId ? 1 : 0;
        }

        return count;
    }

    private static void Drain(ClientSession client)
    {
        while (client.Events.TryDequeue(out _))
        {
        }

        while (client.OwnAttacks.TryDequeue(out _))
        {
        }
    }
}
