using Game.Simulation;

using System;

namespace Game.Combat.Hits;

/// <summary>
/// Recent states of every player slot, preallocated. Rewinds a slot to a past time by blending the
/// snapshot ticks around it, exactly as clients blend snapshots to draw other players.
/// </summary>
public sealed class HitboxHistory
{
    /// <summary>The rewind limit, a snapshot interval either side, and the current tick.</summary>
    private const int Capacity = LagCompensation.MaxRewindTicks + SimulationRate.TicksPerSnapshot * 2 + 1;

    private readonly TickBuffer<PlayerState>[] _slots;

    public HitboxHistory(int slotCount)
    {
        _slots = new TickBuffer<PlayerState>[slotCount];
        for (var i = 0; i < slotCount; i++)
        {
            _slots[i] = new TickBuffer<PlayerState>(Capacity);
        }
    }

    public void Record(int slot, long tick, in PlayerState state) => _slots[slot].Set(tick, state);

    /// <summary>Forgets a slot, when a new player takes it.</summary>
    public void Clear(int slot) => _slots[slot].Clear();

    /// <summary>
    /// The slot's state at <paramref name="time"/> (in ticks), blended between the snapshot ticks around
    /// it. A missing side falls back to the other; false if neither is recorded.
    /// </summary>
    public bool TrySample(int slot, double time, out PlayerState state)
    {
        var buffer = _slots[slot];
        var older = (long)Math.Floor(time / SimulationRate.TicksPerSnapshot) * SimulationRate.TicksPerSnapshot;
        var newer = older + SimulationRate.TicksPerSnapshot;
        var hasOlder = buffer.TryGet(older, out var from);
        var hasNewer = buffer.TryGet(newer, out var to);
        if (hasOlder && hasNewer)
        {
            var fraction = (float)((time - older) / SimulationRate.TicksPerSnapshot);
            state = PlayerInterpolation.Lerp(from, to, fraction);
            return true;
        }

        state = hasOlder ? from : to;
        return hasOlder || hasNewer;
    }
}
