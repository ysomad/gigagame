using Godot;

namespace Game.Net;

public sealed class GodotTimeSource : ITimeSource
{
    private const double MicrosecondsPerSecond = 1_000_000.0;

    public double NowSeconds => Time.GetTicksUsec() / MicrosecondsPerSecond;
}
