using Game.Net.Transport;

namespace Game.Tests.Fakes;

public sealed class ManualTimeSource : ITimeSource
{
    public double NowSeconds { get; set; }
}
