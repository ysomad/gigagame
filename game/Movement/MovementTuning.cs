using Game.Simulation;

using Godot;

namespace Game.Movement;

/// <summary>
/// Movement feel, edited in the inspector and saved as a .tres. Defaults come from
/// <see cref="MovementSettings"/>; meters, meters per second, seconds.
/// </summary>
[GlobalClass]
public partial class MovementTuning : Resource
{
    [ExportGroup("Run")]
    [Export(PropertyHint.Range, "1,30,0.05,suffix:m/s")]
    public float WalkSpeed { get; set; } = MovementSettings.WalkSpeed;

    [Export(PropertyHint.Range, "1,30,0.05,suffix:m/s")]
    public float SprintSpeed { get; set; } = MovementSettings.SprintSpeed;

    [Export(PropertyHint.Range, "0,10,0.05,suffix:m/s")]
    public float StopSpeed { get; set; } = MovementSettings.StopSpeed;

    [Export(PropertyHint.Range, "0,30,0.1")]
    public float GroundAcceleration { get; set; } = MovementSettings.GroundAcceleration;

    [Export(PropertyHint.Range, "0,30,0.1")]
    public float AirAcceleration { get; set; } = MovementSettings.AirAcceleration;

    [Export(PropertyHint.Range, "0,10,0.05,suffix:m/s")]
    public float AirSpeedCap { get; set; } = MovementSettings.AirSpeedCap;

    [Export(PropertyHint.Range, "0,20,0.1")]
    public float Friction { get; set; } = MovementSettings.Friction;

    [ExportGroup("Jump")]
    [Export(PropertyHint.Range, "1,60,0.1,suffix:m/s²")]
    public float Gravity { get; set; } = MovementSettings.Gravity;

    [Export(PropertyHint.Range, "1,20,0.05,suffix:m/s")]
    public float JumpSpeed { get; set; } = MovementSettings.JumpSpeed;

    [ExportGroup("Crouch and slide")]
    [Export(PropertyHint.Range, "1,15,0.05,suffix:m/s")]
    public float CrouchSpeed { get; set; } = MovementSettings.CrouchSpeed;

    [Export(PropertyHint.Range, "1,30,0.05,suffix:m/s")]
    public float SlideStartSpeed { get; set; } = MovementSettings.SlideStartSpeed;

    [Export(PropertyHint.Range, "0,30,0.05,suffix:m/s")]
    public float SlideEndSpeed { get; set; } = MovementSettings.SlideEndSpeed;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float SlideFrictionScale { get; set; } = MovementSettings.SlideFrictionScale;

    [Export(PropertyHint.Range, "0,1,0.01")]
    public float SlideLateFrictionScale { get; set; } = MovementSettings.SlideLateFrictionScale;

    [Export(PropertyHint.Range, "0,3,0.01,suffix:s")]
    public float SlideEasyTime { get; set; } = SimulationRate.ToSeconds(MovementSettings.SlideEasyTicks);

    [Export(PropertyHint.Range, "0,180,1,suffix:°/s")]
    public float SlideTurnRate { get; set; } = MovementSettings.SlideTurnRate;

    [Export(PropertyHint.Range, "10,180,1,suffix:°")]
    public float SlideLookLimit { get; set; } = MovementSettings.SlideLookLimit;

    [Export(PropertyHint.Range, "0,15,0.05,suffix:m/s")]
    public float SlideBoost { get; set; } = MovementSettings.SlideBoost;

    [Export(PropertyHint.Range, "0,1,0.01,suffix:s")]
    public float SlideTapWindow { get; set; } = SimulationRate.ToSeconds(MovementSettings.SlideTapWindowTicks);

    [Export(PropertyHint.Range, "0,10,0.05,suffix:s")]
    public float SlideCooldown { get; set; } = SimulationRate.ToSeconds(MovementSettings.SlideCooldownTicks);

    [Export(PropertyHint.Range, "0,2,0.01,suffix:s")]
    public float CrouchCost { get; set; } = SimulationRate.ToSeconds(MovementSettings.CrouchCostTicks);
}
