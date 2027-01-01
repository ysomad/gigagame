using System;
using System.Diagnostics;

using Game.Movement;
using Game.Physics;
using Game.Simulation;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks the Jolt adapter against <see cref="AnalyticPhysicsWorld"/> on the same boxes and slope:
/// same hits, fractions and normals, and no allocation. Also times the queries and runs the movement
/// on both, for every hull shape. Run with <c>godot-mono --headless --path game -- --physics-check</c>;
/// exits 1 on failure.
/// </summary>
public partial class PhysicsCheck : Node3D
{
    private const int TimedCalls = 20000;
    private const float DistanceTolerance = 0.005f;
    private const float NormalTolerance = 0.999f;
    private const int MaxReportedMismatches = 5;
    private const int MovementTicks = SimulationRate.TicksPerSecond * 10;

    private static readonly (Vector3 Center, Vector3 HalfExtents)[] Boxes =
    [
        (new(0f, -0.5f, 0f), new(200f, 0.5f, 200f)),
        (new(5f, 1.5f, 0f), new(0.5f, 1.5f, 5f)),
        (new(-4f, 0.5f, -4f), new(1f, 0.5f, 1f)),
        (new(0f, 0.15f, -8f), new(2f, 0.15f, 0.5f)),
    ];

    private static readonly Vector3 SlopeNormal = new Vector3(-1f, 0.6f, 0f).Normalized();
    private static readonly Vector3 SlopePoint = new(14f, 0f, 0f);

    private readonly AnalyticPhysicsWorld _analytic = new();
    private static readonly ShapeDescription[] Hulls = MovementSettings.AllHulls();

    private readonly GodotPhysicsWorld _jolt = new(Hulls);
    private int _physicsFrames;
    private int _failures;

    public override void _Ready()
    {
        foreach (var (center, halfExtents) in Boxes)
        {
            _analytic.AddBox(center, halfExtents);
            AddStaticBody(new BoxShape3D { Size = (halfExtents * 2f) }, center);
        }

        _analytic.AddHalfSpace(SlopeNormal, SlopePoint);
        var plane = new Plane(SlopeNormal, SlopePoint);
        AddStaticBody(new WorldBoundaryShape3D { Plane = plane }, Godot.Vector3.Zero);
        AddChild(_jolt);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (++_physicsFrames < 2)
        {
            return;
        }

        SetPhysicsProcess(false);
        foreach (var hull in Hulls)
        {
            CheckShapeCasts(hull);
            CheckOverlaps(hull);
        }

        CheckStartInside();
        CheckRays();
        CheckAllocationAndTime();
        CompareMovement();
        GD.Print(_failures == 0 ? "physics check passed" : $"physics check FAILED: {_failures} problems");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void AddStaticBody(Shape3D shape, Godot.Vector3 position)
    {
        var body = new StaticBody3D { CollisionLayer = CollisionLayers.World, Position = position };
        body.AddChild(new CollisionShape3D { Shape = shape });
        AddChild(body);
    }

    private void CheckShapeCasts(ShapeDescription hull)
    {
        var casts = 0;
        var mismatches = 0;
        var worstDistance = 0f;
        for (var i = 0; i < 4000; i++)
        {
            var from = Start(i, hull);
            if (_analytic.Overlaps(hull, from, CollisionLayers.World))
            {
                continue;
            }

            casts++;
            var motion = Motion(i);
            var analyticHit = _analytic.ShapeCast(hull, from, motion, CollisionLayers.World, out var a);
            var joltHit = _jolt.ShapeCast(hull, from, motion, CollisionLayers.World, out var j);
            var distance = analyticHit && joltHit ? MathF.Abs(a.Fraction - j.Fraction) * motion.Length() : 0f;
            worstDistance = MathF.Max(worstDistance, distance);
            if (analyticHit != joltHit || distance > DistanceTolerance
                || (analyticHit && a.Normal.Dot(j.Normal) < NormalTolerance))
            {
                ReportMismatch(++mismatches, from, motion, analyticHit, a, joltHit, j);
            }
        }

        _failures += mismatches;
        GD.Print(
            "shape casts, hull ", hull.HalfExtents.Y * 2f, " m: ", casts, " compared, ", mismatches,
            " mismatches, worst distance ",
            (worstDistance * 1000f).ToString("F2"), " mm");
    }

    /// <summary>Both worlds ignore a solid the shape starts inside, so it can move out.</summary>
    private void CheckStartInside()
    {
        var inside = new Vector3(-4f, 0.9f, -4f);
        var motion = new Vector3(3f, 0f, 0f);
        var analyticHit = _analytic.ShapeCast(MovementSettings.Hull, inside, motion, CollisionLayers.World, out _);
        var joltHit = _jolt.ShapeCast(MovementSettings.Hull, inside, motion, CollisionLayers.World, out _);
        var ok = !analyticHit && !joltHit;
        _failures += ok ? 0 : 1;
        GD.Print("start inside: analytic hit ", analyticHit, ", jolt hit ", joltHit, ok ? "" : " FAILED");
    }

    private void CheckRays()
    {
        var mismatches = 0;
        for (var i = 0; i < 2000; i++)
        {
            var from = Start(i);
            var to = from + Motion(i) * 3f;
            var analyticHit = _analytic.RayCast(from, to, CollisionLayers.World, out var a);
            var joltHit = _jolt.RayCast(from, to, CollisionLayers.World, out var j);
            var distance = analyticHit && joltHit ? MathF.Abs(a.Fraction - j.Fraction) * (to - from).Length() : 0f;
            if (analyticHit != joltHit || distance > DistanceTolerance)
            {
                ReportMismatch(++mismatches, from, to - from, analyticHit, a, joltHit, j);
            }
        }

        _failures += mismatches;
        GD.Print("rays: ", mismatches, " mismatches");
    }

    private void CheckOverlaps(ShapeDescription hull)
    {
        var mismatches = 0;
        var inside = 0;
        for (var i = 0; i < 4000; i++)
        {
            var at = Start(i, hull) + Motion(i) * 0.1f;
            var analytic = _analytic.Overlaps(hull, at, CollisionLayers.World);
            var jolt = _jolt.Overlaps(hull, at, CollisionLayers.World);
            inside += analytic ? 1 : 0;
            if (analytic != jolt)
            {
                mismatches++;
                if (mismatches <= MaxReportedMismatches)
                {
                    GD.Print("  overlap mismatch at ", at, ": analytic ", analytic, ", jolt ", jolt);
                }
            }
        }

        _failures += mismatches;
        GD.Print("overlaps, hull ", hull.HalfExtents.Y * 2f, " m: ", inside, " inside, ", mismatches, " mismatches");
    }

    private void CheckAllocationAndTime()
    {
        // Through the interface, as the game calls it.
#pragma warning disable CA1859
        IPhysicsWorld world = _jolt;
#pragma warning restore CA1859
        world.ShapeCast(MovementSettings.Hull, Start(0), Motion(0), CollisionLayers.World, out _);
        world.RayCast(Start(0), Start(1), CollisionLayers.World, out _);
        world.Overlaps(MovementSettings.Hull, Start(0), CollisionLayers.World);
        var bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        for (var i = 0; i < TimedCalls; i++)
        {
            world.ShapeCast(MovementSettings.Hull, Start(i), Motion(i), CollisionLayers.World, out _);
        }

        var castTicks = Stopwatch.GetTimestamp() - started;
        started = Stopwatch.GetTimestamp();
        for (var i = 0; i < TimedCalls; i++)
        {
            world.RayCast(Start(i), Start(i) + Motion(i), CollisionLayers.World, out _);
        }

        var rayTicks = Stopwatch.GetTimestamp() - started;
        started = Stopwatch.GetTimestamp();
        for (var i = 0; i < TimedCalls; i++)
        {
            world.Overlaps(MovementSettings.Hull, Start(i), CollisionLayers.World);
        }

        var overlapTicks = Stopwatch.GetTimestamp() - started;
        var bytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
        _failures += bytes == 0 ? 0 : 1;
        GD.Print(
            "shape cast ", Microseconds(castTicks, TimedCalls), " us/call, ray ", Microseconds(rayTicks, TimedCalls),
            " us/call, overlap ", Microseconds(overlapTicks, TimedCalls), " us/call, allocated ", bytes, " bytes");
    }

    /// <summary>
    /// The same bot on both worlds. How far apart they end is informative: tiny differences grow.
    /// The Jolt hull ending inside geometry fails the check.
    /// </summary>
    private void CompareMovement()
    {
        var onAnalytic = new PlayerState { Position = new Vector3(0f, 0.1f, 5f) };
        var onJolt = onAnalytic;
        var insideTicks = 0;
        var started = Stopwatch.GetTimestamp();
        for (var tick = 1; tick <= MovementTicks; tick++)
        {
            // Jumps, and slides and crouches now and then, so every hull moves.
            var buttons = tick % 90 < 10 ? InputButtons.Jump : InputButtons.None;
            var cycle = tick % 400;
            buttons |= cycle is >= 150 and < 230 or >= 234 and < 300 ? InputButtons.Slide : InputButtons.None;
            buttons |= cycle > 300 ? InputButtons.Crouch : InputButtons.None;
            var input = new PlayerInput(tick, 127, (sbyte)(tick % 200 - 100), (ushort)(tick * 97), 0, buttons);
            PlayerMovement.Step(ref onAnalytic, input, _analytic);
            PlayerMovement.Step(ref onJolt, input, _jolt);
            var hull = MovementSettings.HullOf(onJolt.Stance);
            var center = onJolt.Position + new Vector3(0f, hull.HalfExtents.Y, 0f);
            insideTicks += _jolt.Overlaps(hull, center, CollisionLayers.World) ? 1 : 0;
        }

        var elapsed = Stopwatch.GetTimestamp() - started;
        _failures += insideTicks;
        GD.Print("movement ", MovementTicks, " ticks: apart by ",
            onAnalytic.Position.DistanceTo(onJolt.Position).ToString("F4"), " m, ",
            Microseconds(elapsed, MovementTicks * 2), " us per player tick, jolt hull inside geometry on ",
            insideTicks, " ticks");
    }

    private static void ReportMismatch(
        int count,
        Vector3 from,
        Vector3 motion,
        bool analyticHit,
        in PhysicsHit analytic,
        bool joltHit,
        in PhysicsHit jolt)
    {
        if (count > MaxReportedMismatches)
        {
            return;
        }

        GD.Print("  mismatch from ", from, " motion ", motion, ": analytic ", analyticHit, " ", analytic.Fraction, " ",
            analytic.Normal, ", jolt ", joltHit, " ", jolt.Fraction, " ", jolt.Normal);
    }

    private static string Microseconds(long ticks, int calls) =>
        (ticks * 1_000_000.0 / Stopwatch.Frequency / calls).ToString("F2");

    /// <summary>
    /// Hull centers spread over the test boxes with the hull's bottom at three heights, none exactly
    /// on a top face, so no cast ties two faces at once.
    /// </summary>
    private static Vector3 Start(int i, ShapeDescription hull)
    {
        var x = (i * 7919 % 3000) / 100f - 15f;
        var z = (i * 104729 % 3000) / 100f - 15f;
        var y = (i % 3) switch { 0 => 0.37f, 1 => 1.23f, _ => 3.51f } + hull.HalfExtents.Y;
        return new Vector3(x, y, z);
    }

    private static Vector3 Start(int i) => Start(i, MovementSettings.Hull);

    private static Vector3 Motion(int i)
    {
        var angle = i * 0.618f;
        var down = (i % 4) * -0.8f;
        return new Vector3(MathF.Cos(angle) * 6f, down, MathF.Sin(angle) * 6f);
    }
}
