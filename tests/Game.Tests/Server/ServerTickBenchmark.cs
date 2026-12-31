using Game.Combat.Pickups;
using Game.Combat.Weapons;
using Game.Net.LinkSim;
using Game.Simulation;
using Game.Tests.Fakes;

using System;
using System.Diagnostics;

using NUnit.Framework;

namespace Game.Tests.Server;

/// <summary>
/// Server CPU per tick with a full match firing at the baseline bad network. Not a pass/fail test: run it in
/// Release with <c>dotnet test -c Release --filter Category=Benchmark</c> and read the output.
/// </summary>
[Explicit]
[Category("Benchmark")]
public class ServerTickBenchmark
{
    private const int WarmupSeconds = 3;
    private const int MeasuredSeconds = 30;

    /// <param name="rockets">Everyone on rocket launchers lying on the spawns, keeping rockets in the air.</param>
    [TestCase(false, TestName = "FullMatchServerTick")]
    [TestCase(true, TestName = "FullMatchWithRocketsServerTick")]
    public void FullMatchServerTick(bool rockets)
    {
        var match = new MatchHarness(
            MatchLimits.MaxPlayers, LinkConditions.FromPing(100, 5, 2f), rockets ? Launchers() : null);
        SetInputs(match, 0, rockets);
        match.RunSeconds(WarmupSeconds);

        var ticks = MeasuredSeconds * SimulationRate.TicksPerSecond;
        long total = 0;
        long worst = 0;
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < ticks; i++)
        {
            SetInputs(match, i, rockets);
            match.Time.NowSeconds += SimulationRate.TickDt;
            var started = Stopwatch.GetTimestamp();
            match.Server.Tick();
            var elapsed = Stopwatch.GetTimestamp() - started;
            total += elapsed;
            worst = Math.Max(worst, elapsed);
            match.UpdateClients();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        var budget = 1_000_000.0 / SimulationRate.TicksPerSecond;
        TestContext.Out.WriteLine(
            $"players {match.Server.PlayerCount}, avg {ToMicroseconds(total) / ticks:F2} us/tick, " +
            $"worst {ToMicroseconds(worst):F1} us, budget {budget:F0} us, allocated {allocated} bytes");
        Assert.That(match.Server.PlayerCount, Is.EqualTo(MatchLimits.MaxPlayers));
    }

    /// <summary>Everyone runs and turns, fires a press every few ticks, crouches now and then, and half hold
    /// Slide with a short gap each second, so the press after it slides; with rockets, launchers are taken on touch.
    /// </summary>
    private static void SetInputs(MatchHarness match, int tick, bool rockets)
    {
        for (var i = 0; i < MatchLimits.MaxPlayers; i++)
        {
            var buttons = (tick + i) % 8 == 0 ? InputButtons.Fire : InputButtons.None;
            buttons |= (tick / 256 + i) % 4 == 0 ? InputButtons.Crouch : InputButtons.None;
            var slideGap = tick % SimulationRate.TicksPerSecond is >= 100 and < 104;
            buttons |= i % 2 == 0 && !slideGap ? InputButtons.Slide : InputButtons.None;
            var yaw = (ushort)(i * 6000 + tick * 40);
            match.SetInput(i, new PlayerInput(0, 127, (sbyte)(i * 20 - 90), yaw, 0, buttons));
        }
    }

    private static WeaponPickup[] Launchers()
    {
        var spawns = TestMaps.ArenaSpawns();
        var pickups = new WeaponPickup[spawns.Length];
        for (var i = 0; i < spawns.Length; i++)
        {
            pickups[i] = new WeaponPickup(spawns[i].Feet, WeaponId.RocketLauncher1);
        }

        return pickups;
    }

    private static double ToMicroseconds(long timestamp) => timestamp * 1_000_000.0 / Stopwatch.Frequency;
}
