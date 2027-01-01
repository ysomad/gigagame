using System;

using Game.Movement;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

using static Game.Tests.Fakes.Moves;

namespace Game.Tests.Movement;

public class PlayerCollisionTests
{
    private const float Width = MovementSettings.HullHalfWidth * 2f;

    [Test]
    public void TwoPlayersWalkingIntoEachOtherStopAtTheirHulls()
    {
        var world = TestMaps.Floor();
        var players = new[]
        {
            Settled(world, new Vector3(0f, 0f, 2f), 1),
            Settled(world, new Vector3(0f, 0f, -2f), 2),
        };
        var inputs = new[] { Input(Full, 0), Input(Full, FacePlusZ) };
        var hulls = new PlayerHull[2];
        for (var tick = 1; tick <= OneSecond * 2; tick++)
        {
            // In slot order against where the others are now, as the server does.
            for (var i = 0; i < players.Length; i++)
            {
                hulls[0] = PlayerHull.Of(players[0]);
                hulls[1] = PlayerHull.Of(players[1]);
                var scene = new CollisionScene(world, hulls, players[i].EntityId);
                PlayerSimulation.Step(ref players[i], inputs[i].WithTick(tick), scene);
            }

            Assert.That(players[0].Position.Z - players[1].Position.Z, Is.GreaterThanOrEqualTo(Width), $"tick {tick}");
        }

        Assert.That(players[0].Position.Z - players[1].Position.Z, Is.EqualTo(Width).Within(0.01f));
    }

    [Test]
    public void APlayerCanStandOnAnothersHead()
    {
        var world = TestMaps.Floor();
        var below = Settled(world, Vector3.Zero, 2);
        var hulls = new[] { PlayerHull.Of(below) };
        var dropFrom = new Vector3(0.1f, MovementSettings.HullHeight + 0.5f, 0f);
        var above = new PlayerState { EntityId = 1, Position = dropFrom };

        Run(ref above, world, default, OneSecond, others: hulls);

        var scene = new CollisionScene(world, hulls, above.EntityId);
        Assert.That(above.Position.Y, Is.EqualTo(below.Position.Y + MovementSettings.HullHeight).Within(0.01f));
        Assert.That(PlayerMovement.TryFindGround(scene, above.Stance, above.Position, above.Velocity, out _), Is.True);
    }

    [Test]
    public void BunnyHoppingIntoAPlayerNeverPassesThrough()
    {
        var world = TestMaps.Floor();
        var target = Settled(world, new Vector3(0f, 0f, -6f), 2);
        var hulls = new[] { PlayerHull.Of(target) };
        var hopper = Settled(world, Vector3.Zero, 1);
        hopper.Velocity = new Vector3(0f, 0f, -MovementSettings.MaxSpeed / 2f);
        for (var tick = 1; tick <= OneSecond; tick++)
        {
            var buttons = tick % 2 == 0 ? InputButtons.Jump : InputButtons.None;
            Run(ref hopper, world, Input(Full, 0, buttons), 1, tick, hulls);
            var gapZ = hopper.Position.Z - target.Position.Z;
            var gapY = hopper.Position.Y - target.Position.Y;
            Assert.That(gapZ >= Width - 1e-3f || gapY >= MovementSettings.HullHeight - 1e-3f, Is.True, $"tick {tick}");
        }
    }

    [Test]
    public void AHullStartingInsideAnotherCanWalkOut()
    {
        var world = TestMaps.Floor();
        var other = Settled(world, Vector3.Zero, 2);
        var hulls = new[] { PlayerHull.Of(other) };
        var stuck = Settled(world, new Vector3(0.1f, 0f, 0f), 1);

        Run(ref stuck, world, Input(Full, 0), OneSecond / 2, others: hulls);

        Assert.That(MathF.Abs(stuck.Position.Z - other.Position.Z), Is.GreaterThan(Width));
    }
}
