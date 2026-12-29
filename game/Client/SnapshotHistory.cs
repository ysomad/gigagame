using Game.Simulation;

using System;

namespace Game.Client;

/// <summary>
/// Recent snapshots, and a render clock that trails the newest one so other players are drawn
/// between two known states. The render clock never moves backwards.
/// </summary>
public sealed class SnapshotHistory
{
    /// <summary>Three snapshot intervals: one lost snapshot still leaves two to draw between.</summary>
    public const int InterpolationDelayTicks = SimulationRate.TicksPerSnapshot * 3;

    /// <summary>Further behind than this, the render clock jumps forward instead of speeding up.</summary>
    private const int MaxRenderLagTicks = SimulationRate.TicksPerSecond / 4;

    private const int Capacity = SimulationRate.SnapshotsPerSecond / 2;
    private const int CatchUpToleranceTicks = SimulationRate.TicksPerSnapshot;
    private const double FasterRate = 1.1;
    private const double SlowerRate = 0.9;

    private readonly long[] _ticks = new long[Capacity];
    private readonly int[] _counts = new int[Capacity];
    private readonly PlayerState[][] _players = new PlayerState[Capacity][];
    private int _next;
    private double _renderTick;

    public SnapshotHistory()
    {
        for (var i = 0; i < Capacity; i++)
        {
            _ticks[i] = long.MinValue;
            _players[i] = new PlayerState[MatchLimits.MaxPlayers];
        }
    }

    public long NewestTick { get; private set; } = long.MinValue;

    public double RenderTick => _renderTick;

    /// <summary>Stores a snapshot newer than any before; older ones are ignored.</summary>
    public void Add(long tick, ReadOnlySpan<PlayerState> players)
    {
        if (tick <= NewestTick)
        {
            return;
        }

        if (NewestTick == long.MinValue)
        {
            _renderTick = tick - InterpolationDelayTicks;
        }

        NewestTick = tick;
        _ticks[_next] = tick;
        _counts[_next] = players.Length;
        players.CopyTo(_players[_next]);
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Advances the render clock by one client tick.</summary>
    public void OnTick()
    {
        if (NewestTick == long.MinValue)
        {
            return;
        }

        var target = NewestTick - InterpolationDelayTicks;
        if (_renderTick < target - MaxRenderLagTicks)
        {
            _renderTick = target;
            return;
        }

        var rate = _renderTick < target - CatchUpToleranceTicks ? FasterRate
            : _renderTick > target + CatchUpToleranceTicks ? SlowerRate
            : 1.0;
        _renderTick = Math.Min(_renderTick + rate, NewestTick);
    }

    /// <summary>The time, in ticks, that other players are drawn at with <paramref name="tickFraction"/>.</summary>
    public double DrawTime(float tickFraction) => Math.Min(_renderTick + tickFraction, NewestTick);

    /// <summary>
    /// Writes every player except <paramref name="excludedEntityId"/> as drawn at the render clock plus
    /// <paramref name="tickFraction"/>; returns the count.
    /// </summary>
    public int Interpolate(float tickFraction, int excludedEntityId, Span<PlayerState> output)
    {
        var time = DrawTime(tickFraction);
        FindBracket(time, out var older, out var newer);
        if (newer < 0)
        {
            return 0;
        }

        var fraction = older < 0 || _ticks[newer] == _ticks[older]
            ? 1f
            : (float)((time - _ticks[older]) / (_ticks[newer] - _ticks[older]));
        var count = 0;
        var newerPlayers = _players[newer];
        for (var i = 0; i < _counts[newer]; i++)
        {
            if (newerPlayers[i].EntityId == excludedEntityId)
            {
                continue;
            }

            output[count++] = older >= 0 && TryFind(older, newerPlayers[i].EntityId, out var from)
                ? PlayerInterpolation.Lerp(from, newerPlayers[i], fraction)
                : newerPlayers[i];
        }

        return count;
    }

    /// <summary>Newest snapshot at or before <paramref name="time"/>, oldest at or after it.</summary>
    private void FindBracket(double time, out int older, out int newer)
    {
        older = -1;
        newer = -1;
        for (var i = 0; i < Capacity; i++)
        {
            if (_ticks[i] == long.MinValue)
            {
                continue;
            }

            if (_ticks[i] <= time && (older < 0 || _ticks[i] > _ticks[older]))
            {
                older = i;
            }

            if (_ticks[i] >= time && (newer < 0 || _ticks[i] < _ticks[newer]))
            {
                newer = i;
            }
        }

        if (newer < 0)
        {
            newer = older;
        }
    }

    private bool TryFind(int frame, int entityId, out PlayerState player)
    {
        var players = _players[frame];
        for (var i = 0; i < _counts[frame]; i++)
        {
            if (players[i].EntityId == entityId)
            {
                player = players[i];
                return true;
            }
        }

        player = default;
        return false;
    }
}
