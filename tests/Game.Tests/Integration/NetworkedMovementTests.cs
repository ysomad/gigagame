using System;

using Game.Client;
using Game.Movement;
using Game.Net.LinkSim;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Integration;

/// <summary>A server and two clients at the baseline bad network: 100 ms ping, 2% loss.</summary>
public class NetworkedMovementTests
{
    private const int PingMilliseconds = 100;
    private const int JitterMilliseconds = 5;
    private const float LossPercent = 2f;

    /// <summary>
    /// Snapshots that arrive before the clock syncs on joining are all corrections. After that the
    /// inputs are sent 4 times each, so 2% loss should almost never cost one.
    /// </summary>
    private const int MaxCorrectionsAfterJoin = 2;

    private const double JoinSeconds = 1;

    private static LinkConditions Baseline =>
        LinkConditions.FromPing(PingMilliseconds, JitterMilliseconds, LossPercent);

    [Test]
    public void TwoClientsPlayAMinuteWithFewCorrectionsAndAgreeAtRest()
    {
        var match = new MatchHarness(2, Baseline);
        match.RunSeconds(JoinSeconds);
        var correctionsAtJoin = new[] { match.Client(0).Corrections, match.Client(1).Corrections };
        for (var halfSecond = 0; halfSecond < 116; halfSecond++)
        {
            // Client 0 strafe-jumps (jump pressed every other half second), client 1 runs into walls and stairs.
            var jump = halfSecond % 2 == 0 ? InputButtons.Jump : InputButtons.None;
            match.SetInput(0, 127, (sbyte)(halfSecond % 3 * 60 - 60), (ushort)(halfSecond * 2000), jump);
            match.SetInput(1, (sbyte)(halfSecond % 4 < 2 ? 127 : -127), 50, (ushort)(halfSecond * 3500));
            match.RunSeconds(0.5);
        }

        match.SetInput(0, 0, 0, 0);
        match.SetInput(1, 0, 0, 0);
        match.RunSeconds(2);

        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        for (var i = 0; i < 2; i++)
        {
            var client = match.Client(i);
            match.Server.TryGetPlayer(client.OwnEntityId, out var own);
            Assert.That(client.State, Is.EqualTo(ClientState.Playing));
            var corrections = client.Corrections - correctionsAtJoin[i];
            Assert.That(corrections, Is.LessThanOrEqualTo(MaxCorrectionsAfterJoin), $"client {i}");
            var mismatch = $"client {i}: {Describe(client.PredictedState)} vs {Describe(own)}";
            Assert.That(client.PredictedState.WithoutPose(), Is.EqualTo(own.WithoutPose()), mismatch);

            Assert.That(client.GetDrawnOtherPlayers(drawn), Is.EqualTo(1));
            match.Server.TryGetPlayer(drawn[0].EntityId, out var other);
            Assert.That((drawn[0].Position).DistanceTo(other.Position), Is.LessThan(1e-3f), $"client {i} other");
        }
    }

    [Test]
    public void OtherPlayerMovesSmoothlyUnderLoss()
    {
        var match = new MatchHarness(2, Baseline);
        match.RunSeconds(JoinSeconds);
        match.SetInput(0, 127, 0, 0);
        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        var previousZ = float.MaxValue;
        var maxStep = 0f;
        for (var i = 0; i < SimulationRate.TicksPerSecond * 3; i++)
        {
            match.Step();
            match.Client(1).GetDrawnOtherPlayers(drawn);
            var z = drawn[0].Position.Z;
            Assert.That(z, Is.LessThanOrEqualTo(previousZ + 1e-4f), $"tick {i}");
            if (previousZ != float.MaxValue)
            {
                maxStep = Math.Max(maxStep, previousZ - z);
            }

            previousZ = z;
        }

        // Walking one tick moves WalkSpeed * TickDt; allow catch-up speed on top.
        Assert.That(maxStep, Is.LessThan(MovementSettings.WalkSpeed * SimulationRate.TickDt * 1.5f));
    }

    private static string Describe(in PlayerState state) =>
        $"{state.Position} {state.Velocity} {state.Yaw} {state.HeldButtons} {state.Stance}";
}
