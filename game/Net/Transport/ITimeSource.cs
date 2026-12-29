namespace Game.Net.Transport;

/// <summary>Monotonic real time for transport tools. The simulation never reads it.</summary>
public interface ITimeSource
{
    double NowSeconds { get; }
}
