namespace Game.Debug;

/// <summary>
/// Ids of the custom monitors shown in the editor's Debugger > Monitors tab and in the overlay. The
/// part before the slash is the category. Monitors cannot go below zero.
/// </summary>
public static class MonitorIds
{
    public const string Ping = "Net/Ping ms";
    public const string Jitter = "Net/Jitter ms";
    public const string SnapshotLoss = "Net/Snapshot loss %";
    public const string InKilobytes = "Net/In KB per s";
    public const string OutKilobytes = "Net/Out KB per s";

    public const string InputSlack = "Netcode/Input slack ticks";
    public const string TimeScale = "Netcode/Clock time scale";
    public const string Corrections = "Netcode/Corrections per s";
    public const string LastCorrection = "Netcode/Last correction cm";
    public const string InterpolationDelay = "Netcode/Interp delay ms";

    public const string Speed = "Player/Speed u per s";
    public const string OnGround = "Player/On ground";

    public const string GcGen0 = "Memory/GC gen0 runs";
    public const string GcGen1 = "Memory/GC gen1 runs";
    public const string GcGen2 = "Memory/GC gen2 runs";
    public const string AllocatedPerFrame = "Memory/Alloc bytes per frame";

    public const string ServerTick = "Server/Tick us";
    public const string ServerWorstFrame = "Server/Worst frame us";
    public const string ServerTicksPerSecond = "Server/Ticks per s";
    public const string ServerPlayers = "Server/Players";
    public const string ServerInKilobytes = "Server/In KB per s";
    public const string ServerOutKilobytes = "Server/Out KB per s";
}
