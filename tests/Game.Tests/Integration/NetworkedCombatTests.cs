using Game.Assets;
using Game.Audio;
using Game.Client;
using Game.Combat;
using Game.Combat.Scores;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.LinkSim;
using Game.Net.Messages;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Combat;
using Game.Tests.Fakes;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>Combat between clients at the baseline bad network: 100 ms ping, 2% loss.</summary>
public class NetworkedCombatTests
{
    private const int Shooter = 0;
    private const int Target = 1;

    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);

    /// <summary>A press, then a release, a little slower than the pistol's fire rate.</summary>
    private static readonly int TicksPerShot = Pistol.ShotTicks * 2;

    /// <summary>Facing +X, so strafing moves along Z.</summary>
    private const ushort AcrossTheRow = 49152;

    /// <summary>Halfway up a standing player's trunk: a body shot does the chest's damage.</summary>
    private static readonly float ChestHeight = AttackResolverTests.Chest;

    private static LinkConditions Baseline => LinkConditions.FromPing(100, 5, 2f);

    [Test]
    public void ShotsAtTheDrawnStrafingTargetHitOnTheServer()
    {
        var match = Joined();
        var shots = 0;
        var hits = 0;
        for (var round = 0; round < 3; round++)
        {
            StrafeFor(match, round, 0.4);
            shots += FireAtDrawnTarget(match, bodyHeight: ChestHeight);
            match.RunSeconds(0.3);
            hits += CountEvents(match.Client(Shooter), CombatEventKind.Hit, match.Client(Shooter).OwnEntityId);
        }

        Assert.That(shots, Is.EqualTo(3));
        Assert.That(hits, Is.EqualTo(3), "every shot at the drawn box hit");
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var target);
        Assert.That(target.Health, Is.EqualTo(WeaponSettings.MaxHealth - 3 * Pistol.ChestDamage));
        Assert.That(match.Client(Target).PredictedState.Health, Is.EqualTo(target.Health), "the victim knows");
    }

    [Test]
    public void EachPlayerKeepsTheBodyTheyPickedAndOthersSeeIt()
    {
        var match = Joined();
        match.RunSeconds(0.5);

        Span<PlayerState> others = stackalloc PlayerState[MatchLimits.MaxPlayers];
        Assert.That(match.Client(Shooter).GetDrawnOtherPlayers(others), Is.EqualTo(1));
        Assert.That(others[0].Body, Is.EqualTo(MatchHarness.BodyOf(Target)));
        Assert.That(match.Client(Target).GetDrawnOtherPlayers(others), Is.EqualTo(1));
        Assert.That(others[0].Body, Is.EqualTo(MatchHarness.BodyOf(Shooter)));
        Assert.That(MatchHarness.BodyOf(Shooter), Is.Not.EqualTo(MatchHarness.BodyOf(Target)));
    }

    [Test]
    public void EveryoneKnowsEachDeathVoiceAndColorAndNoTwoShareOne()
    {
        var match = Joined();
        var shooterId = match.Client(Shooter).OwnEntityId;
        var targetId = match.Client(Target).OwnEntityId;

        foreach (var client in new[] { match.Client(Shooter), match.Client(Target) })
        {
            Assert.That(client.TryGetPlayer(shooterId, out var shooter), Is.True);
            Assert.That(client.TryGetPlayer(targetId, out var target), Is.True);
            Assert.That(shooter.DeathVoice, Is.EqualTo(match.Server.GetDeathVoice(shooterId)));
            Assert.That(target.DeathVoice, Is.EqualTo(match.Server.GetDeathVoice(targetId)));
            Assert.That(shooter.DeathVoice, Is.Not.EqualTo(target.DeathVoice));
            Assert.That(
                client.DeathVoiceOf(shooterId), Is.EqualTo(DeathVoices.At(match.Server.GetDeathVoice(shooterId))));
            Assert.That(shooter.Color, Is.EqualTo(match.Server.GetColor(shooterId)));
            Assert.That(target.Color, Is.EqualTo(match.Server.GetColor(targetId)));
            Assert.That(shooter.Color, Is.Not.EqualTo(target.Color));
            Assert.That(client.ColorOf(targetId), Is.EqualTo(PlayerColors.At(match.Server.GetColor(targetId))));
        }
    }

    [Test]
    public void OthersHearOfAShotButTheShooterDoesNot()
    {
        var match = Joined();
        var shooterId = match.Client(Shooter).OwnEntityId;
        Drain(match.Client(Shooter));
        Drain(match.Client(Target));

        Assert.That(FireAtDrawnTarget(match, bodyHeight: ChestHeight), Is.EqualTo(1));
        match.RunSeconds(0.5);

        Assert.That(CountEvents(match.Client(Target), CombatEventKind.Attacked, shooterId), Is.EqualTo(1));
        Assert.That(CountEvents(match.Client(Shooter), CombatEventKind.Attacked, shooterId), Is.Zero);
    }

    [Test]
    public void KillsAreAnnouncedAndTheDeadRespawnElsewhere()
    {
        var match = Joined();
        var targetId = match.Client(Target).OwnEntityId;
        match.Server.TryGetPlayer(targetId, out var before);
        // Seen from the side, the arm takes the shots: enough to kill at the weakest part's damage.
        var shots = (WeaponSettings.MaxHealth + Pistol.HandsDamage - 1) / Pistol.HandsDamage;
        for (var i = 0; i < shots; i++)
        {
            FireAtDrawnTarget(match, bodyHeight: ChestHeight);
        }

        match.RunSeconds(0.5);
        match.Server.TryGetPlayer(targetId, out var dead);
        Assert.That(dead.IsAlive, Is.False);
        var shooterId = match.Client(Shooter).OwnEntityId;
        Assert.That(CountEvents(match.Client(Target), CombatEventKind.Killed, shooterId), Is.EqualTo(1));

        match.RunSeconds(WeaponSettings.RespawnTicks / (double)SimulationRate.TicksPerSecond);
        match.Server.TryGetPlayer(targetId, out var respawned);
        Assert.That(respawned.IsAlive, Is.True);
        Assert.That(respawned.Health, Is.EqualTo(WeaponSettings.MaxHealth));
        Assert.That(respawned.SpawnSerial, Is.EqualTo((byte)(before.SpawnSerial + 1)));
        Assert.That(CountEvents(match.Client(Shooter), CombatEventKind.Spawned, 0), Is.GreaterThanOrEqualTo(1));
        Assert.That(match.Client(Target).PredictedState.IsAlive, Is.True, "the victim's own view follows");
    }

    [Test]
    public void KillsAndPingsReachEveryScoreboard()
    {
        var match = Joined();
        var shooterId = match.Client(Shooter).OwnEntityId;
        var targetId = match.Client(Target).OwnEntityId;
        var shots = (WeaponSettings.MaxHealth + Pistol.HandsDamage - 1) / Pistol.HandsDamage;
        for (var i = 0; i < shots; i++)
        {
            FireAtDrawnTarget(match, bodyHeight: ChestHeight);
        }

        match.RunSeconds(3);

        for (var client = 0; client < 2; client++)
        {
            var scores = match.Client(client).Scores;
            Assert.That(scores.Length, Is.EqualTo(2));
            var shooter = Row(scores, shooterId);
            var target = Row(scores, targetId);
            Assert.That((shooter.Kills, shooter.Deaths, shooter.Assists), Is.EqualTo((1, 0, 0)));
            Assert.That((target.Kills, target.Deaths, target.Assists), Is.EqualTo((0, 1, 0)));
            // 100 ms ping; the server sees up to a frame more, until the client's next input.
            Assert.That(shooter.PingMilliseconds, Is.InRange(80, 130));
            Assert.That(target.PingMilliseconds, Is.InRange(80, 130));
        }
    }

    [Test]
    public void CrouchingSlidingAndFightingCauseFewCorrections()
    {
        var match = Joined();
        var correctionsAtJoin = match.Client(Shooter).Corrections;
        for (var halfSecond = 0; halfSecond < 40; halfSecond++)
        {
            var yaw = (ushort)(halfSecond * 5000);
            if (halfSecond % 4 == 0)
            {
                SprintAndSlide(match, yaw);
                continue;
            }

            var buttons = (halfSecond % 4) switch
            {
                1 => InputButtons.Crouch,
                2 => InputButtons.Fire | InputButtons.Jump,
                _ => InputButtons.Reload,
            };
            match.SetInput(Shooter, new PlayerInput(0, PlayerInput.AxisMax, 0, yaw, 0, buttons));
            match.RunSeconds(0.25);
            match.SetInput(Shooter, new PlayerInput(0, PlayerInput.AxisMax, 0, yaw));
            match.RunSeconds(0.25);
        }

        match.SetInput(Shooter, default);
        match.RunSeconds(2);

        var client = match.Client(Shooter);
        match.Server.TryGetPlayer(client.OwnEntityId, out var own);
        Assert.That(client.Corrections - correctionsAtJoin, Is.LessThanOrEqualTo(2));
        Assert.That(client.PredictedState.WithoutPose(), Is.EqualTo(own.WithoutPose()));
    }

    /// <summary>Half a second: sprints, lets go of Sprint and presses it again quickly to slide.</summary>
    private static void SprintAndSlide(MatchHarness match, ushort yaw)
    {
        var sprint = new PlayerInput(0, PlayerInput.AxisMax, 0, yaw, 0, InputButtons.Sprint);
        match.SetInput(Shooter, sprint);
        match.RunSeconds(0.25);
        match.SetInput(Shooter, new PlayerInput(0, PlayerInput.AxisMax, 0, yaw));
        match.RunSeconds(0.05);
        match.SetInput(Shooter, sprint);
        match.RunSeconds(0.2);
    }

    [Test]
    public void PlayersBumpingIntoEachOtherAgreeAtRest()
    {
        var match = Joined();
        for (var i = 0; i < 6; i++)
        {
            var toward = AimAtDrawnTarget(match, 1f);
            match.SetInput(Shooter, new PlayerInput(0, PlayerInput.AxisMax, 0, toward.Yaw));
            var side = (sbyte)(i % 2 == 0 ? 60 : -60);
            match.SetInput(Target, new PlayerInput(0, PlayerInput.AxisMax, side, (ushort)(toward.Yaw + 32768)));
            match.RunSeconds(0.5);
        }

        match.SetInput(Shooter, default);
        match.SetInput(Target, default);
        match.RunSeconds(2);

        match.Server.TryGetPlayer(match.Client(Shooter).OwnEntityId, out var a);
        match.Server.TryGetPlayer(match.Client(Target).OwnEntityId, out var b);
        var gap = new Vector2(a.Position.X - b.Position.X, a.Position.Z - b.Position.Z);
        var apart = MathF.Max(MathF.Abs(gap.X), MathF.Abs(gap.Y));
        Assert.That(apart, Is.GreaterThanOrEqualTo(MovementSettings.HullHalfWidth * 2f - 1e-3f));
        Assert.That(match.Client(Shooter).PredictedState.WithoutPose(), Is.EqualTo(a.WithoutPose()));
        Assert.That(match.Client(Target).PredictedState.WithoutPose(), Is.EqualTo(b.WithoutPose()));
    }

    [Test]
    public void FightingAllocatesNothing()
    {
        var match = Joined();
        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        for (var i = 0; i < 16; i++)
        {
            FireAtDrawnTarget(match, 0.6f);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            var buttons = i % 2 == 0
                ? InputButtons.Fire | InputButtons.Crouch
                : InputButtons.Reload | InputButtons.Jump;
            match.SetInput(Shooter, new PlayerInput(0, PlayerInput.AxisMax, 30, (ushort)(i * 300), 0, buttons));
            match.SetInput(Target, new PlayerInput(0, PlayerInput.AxisMax, 0, (ushort)(i * 200), 0, InputButtons.Fire));
            match.Step();
            match.Client(Shooter).GetDrawnOtherPlayers(drawn);
            match.Client(Shooter).GetDrawnOwnState();
            Drain(match.Client(Shooter));
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    private static MatchHarness Joined()
    {
        var match = new MatchHarness(2, Baseline);
        match.RunSeconds(1);
        Drain(match.Client(Shooter));
        Drain(match.Client(Target));
        return match;
    }

    /// <summary>
    /// The target runs along Z, across the shooter's line of fire: spawns are a row along X. It keeps
    /// running while shot at, so without rewinding the shots would trail it.
    /// </summary>
    private static void StrafeFor(MatchHarness match, int round, double seconds)
    {
        var right = round % 2 == 0 ? PlayerInput.AxisMax : (sbyte)-PlayerInput.AxisMax;
        match.SetInput(Target, new PlayerInput(0, 0, right, AcrossTheRow));
        match.RunSeconds(seconds);
    }

    /// <summary>
    /// Scopes in fully (the pistol is then exact standing still: no spread to miss by), aims at the target as last
    /// drawn, presses fire for one tick, then releases.
    /// </summary>
    private static int FireAtDrawnTarget(MatchHarness match, float bodyHeight)
    {
        var scope = InputButtons.Scope;
        var aim = AimAtDrawnTarget(match, bodyHeight);
        match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, scope));
        for (var i = 0; i <= Pistol.ScopeInTicks; i++)
        {
            match.Step();
        }

        aim = AimAtDrawnTarget(match, bodyHeight);
        match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch, InputButtons.Fire | scope));
        match.Step();
        match.SetInput(Shooter, new PlayerInput(0, 0, 0, aim.Yaw, aim.Pitch));
        for (var i = 1; i < TicksPerShot; i++)
        {
            match.Step();
        }

        var shots = 0;
        while (match.Client(Shooter).OwnAttacks.TryDequeue(out var attack))
        {
            shots += attack.Kind == AttackKind.Shot ? 1 : 0;
        }

        return shots;
    }

    private static (ushort Yaw, short Pitch) AimAtDrawnTarget(MatchHarness match, float height)
    {
        var client = match.Client(Shooter);
        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        Assert.That(client.GetDrawnOtherPlayers(drawn), Is.EqualTo(1));
        var eye = Aim.Eye(client.PredictedState);
        var toTarget = drawn[0].Position + new Vector3(0f, height, 0f) - eye;
        var direction = toTarget.Normalized();
        var yaw = YawAngle.FromRadians(MathF.Atan2(-direction.X, -direction.Z));
        return (yaw, PitchAngle.FromRadians(MathF.Asin(direction.Y)));
    }

    private static ScoreRow Row(ReadOnlySpan<ScoreRow> scores, int entityId)
    {
        for (var i = 0; i < scores.Length; i++)
        {
            if (scores[i].EntityId == entityId)
            {
                return scores[i];
            }
        }

        Assert.Fail($"no row for {entityId}");
        return default;
    }

    private static int CountEvents(ClientSession client, CombatEventKind kind, int attackerId)
    {
        var count = 0;
        while (client.Events.TryDequeue(out var combatEvent))
        {
            count += combatEvent.Kind == kind && combatEvent.AttackerId == attackerId ? 1 : 0;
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
