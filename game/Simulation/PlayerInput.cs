using Game.Simulation.Packing;

namespace Game.Simulation;

/// <summary>
/// One tick of a player's input, stored exactly as it goes on the wire. The constructor clamps pitch
/// and drops unknown buttons, so whatever a client sends, the simulation sees only valid values.
/// </summary>
public readonly struct PlayerInput
{
    public const sbyte AxisMax = sbyte.MaxValue;

    /// <summary><see cref="ViewDelay"/> steps per tick.</summary>
    public const int ViewDelayStepsPerTick = 256;

    public PlayerInput(
        long tick,
        sbyte forward,
        sbyte right,
        ushort yaw,
        short pitch = 0,
        InputButtons buttons = InputButtons.None,
        ushort viewDelay = 0)
    {
        Tick = tick;
        Forward = forward;
        Right = right;
        Yaw = yaw;
        Pitch = PitchAngle.Clamp(pitch);
        Buttons = buttons & InputButtons.All;
        ViewDelay = viewDelay;
    }

    public long Tick { get; }

    /// <summary>-127 back to 127 forward.</summary>
    public sbyte Forward { get; }

    /// <summary>-127 left to 127 right.</summary>
    public sbyte Right { get; }

    public ushort Yaw { get; }

    /// <summary>See <see cref="PitchAngle"/>. Not used by movement; aims shots.</summary>
    public short Pitch { get; }

    public InputButtons Buttons { get; }

    /// <summary>
    /// How far behind this input's tick the other players were drawn when it was sampled, in
    /// 1/<see cref="ViewDelayStepsPerTick"/> ticks. A claim: the server checks it before rewinding.
    /// </summary>
    public ushort ViewDelay { get; }

    public double ViewDelayTicks => ViewDelay / (double)ViewDelayStepsPerTick;

    public bool Jump => Has(InputButtons.Jump);

    public bool Has(InputButtons button) => (Buttons & button) != 0;

    public PlayerInput WithTick(long tick) => new(tick, Forward, Right, Yaw, Pitch, Buttons, ViewDelay);

    public PlayerInput WithYaw(ushort yaw) => new(Tick, Forward, Right, yaw, Pitch, Buttons, ViewDelay);

    public PlayerInput WithViewDelay(ushort viewDelay) => new(Tick, Forward, Right, Yaw, Pitch, Buttons, viewDelay);
}
