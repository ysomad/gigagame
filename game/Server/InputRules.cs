using Game.Simulation;

namespace Game.Server;

/// <summary>Which input ticks the server takes from a client.</summary>
public static class InputRules
{
    /// <summary>One second: far more than ping plus input slack.</summary>
    public const int MaxInputLeadTicks = SimulationRate.TicksPerSecond;

    /// <summary>
    /// Input packets read from one client per tick; the rest are dropped unread. An honest client sends one per
    /// tick; a quarter second of them may bunch up behind a stall. More is a flood.
    /// </summary>
    public const int MaxInputPacketsPerTick = SimulationRate.TicksPerSecond / 4;

    public static InputRejection WhyRejected(long inputTick, long serverTick)
    {
        if (inputTick <= serverTick)
        {
            return InputRejection.AlreadySimulated;
        }

        if (inputTick > serverTick + MaxInputLeadTicks)
        {
            return InputRejection.TooFarAhead;
        }

        return InputRejection.None;
    }

    public static bool CanAccept(long inputTick, long serverTick) =>
        WhyRejected(inputTick, serverTick) == InputRejection.None;
}
