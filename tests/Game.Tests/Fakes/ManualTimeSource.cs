using Game.Net;

namespace Game.Tests.Fakes;

public sealed class ManualTimeSource : ITimeSource
{
    public double NowSeconds { get; set; }
}
