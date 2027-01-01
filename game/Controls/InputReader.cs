using System;

using Game.Combat.Weapons;
using Game.Settings;
using Game.Simulation;
using Game.Simulation.Packing;

using Godot;

namespace Game.Controls;

/// <summary>
/// Turns the input map's actions (<see cref="InputActions"/>) into the simulation's input. By default WASD moves,
/// space jumps, Shift slides (held, while moving), C or Ctrl crouches, left mouse fires, right mouse held scopes,
/// R reloads, E picks up a weapon in reach, F uses the weapon's skill, Q strikes, T strikes a T-pose, 1 and 2 take
/// the primary and the pistol, the wheel swaps them, the mouse turns yaw and pitch; on macOS Ctrl changes the mouse
/// (<see cref="MouseButtons"/>). The camera reads the angles from here, so looking never waits for a tick. While
/// the mouse is free (a menu is open) the player stands still.
/// </summary>
public partial class InputReader : Node
{
    /// <summary>Just short of straight up, so the camera never flips.</summary>
    private const float MaxPitchRadians = MathF.PI / 2f - 0.01f;

    private static readonly float MaxDownRadians = PitchAngle.ToRadians(PitchAngle.MaxDown);

    private readonly GameSettings _settings;
    private readonly bool _macOS = OS.GetName() == "macOS";

    /// <summary>
    /// A wheel turn presses the other slot's key for two ticks of real time: a frame may run no tick, and the key
    /// must come up again for the next turn to be a new press.
    /// </summary>
    private static readonly ulong WheelPressMsec = (ulong)Math.Ceiling(SimulationRate.TickDt * 2000.0);

    private ulong _wheelUpAtMsec;
    private InputButtons _wheelButton;

    public InputReader(GameSettings settings)
    {
        _settings = settings;
    }

    public float YawRadians { get; private set; }

    public float PitchRadians { get; private set; }

    private static bool IsCaptured => Input.MouseMode == Input.MouseModeEnum.Captured;

    /// <summary>Scales mouse turning, so a zoomed view turns as far on screen per inch as an unzoomed one.</summary>
    public float LookScale { get; set; } = 1f;

    /// <summary>The slot of the weapon in hand as predicted, which a wheel turn swaps away from.</summary>
    public WeaponSlot HeldSlot { get; set; } = WeaponSlot.Secondary;

    /// <summary>Looks where the player spawned.</summary>
    public void FaceYaw(float yawRadians)
    {
        YawRadians = yawRadians;
        PitchRadians = 0f;
    }

    /// <summary>Turns the view to <paramref name="allowed"/> when a rule limits it, keeping its full turns.</summary>
    public void LimitYaw(ushort allowed)
    {
        YawRadians += YawAngle.Difference(YawAngle.FromRadians(YawRadians), allowed);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (!IsCaptured)
        {
            return;
        }

        if (inputEvent is InputEventMouseButton { Pressed: true } wheel
            && wheel.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if (Time.GetTicksMsec() >= _wheelUpAtMsec)
            {
                _wheelButton = HeldSlot == WeaponSlot.Primary ? InputButtons.SecondarySlot : InputButtons.PrimarySlot;
                _wheelUpAtMsec = Time.GetTicksMsec() + WheelPressMsec;
            }

            return;
        }

        if (inputEvent is InputEventMouseMotion motion)
        {
            var sensitivity = _settings.Sensitivity * LookScale;
            YawRadians -= motion.ScreenRelative.X * sensitivity;
            PitchRadians = Math.Clamp(
                PitchRadians - motion.ScreenRelative.Y * sensitivity,
                -MaxDownRadians,
                MaxPitchRadians);
        }
    }

    public PlayerInput Read()
    {
        var yaw = YawAngle.FromRadians(YawRadians);
        var pitch = PitchAngle.FromRadians(PitchRadians);
        if (!IsCaptured)
        {
            return new PlayerInput(0, 0, 0, yaw, pitch);
        }

        var buttons = Pressed(InputActions.Jump, InputButtons.Jump);
        buttons |= Pressed(InputActions.Slide, InputButtons.Slide);
        buttons |= Pressed(InputActions.Crouch, InputButtons.Crouch);
        var left = Input.IsActionPressed(InputActions.Fire);
        var right = Input.IsActionPressed(InputActions.Scope);
        buttons |= MouseButtons.Of(left, right, Input.IsPhysicalKeyPressed(Key.Ctrl), _macOS);
        buttons |= Pressed(InputActions.Reload, InputButtons.Reload);
        buttons |= Pressed(InputActions.Skill, InputButtons.Skill);
        buttons |= Pressed(InputActions.Use, InputButtons.Use);
        buttons |= Pressed(InputActions.Strike, InputButtons.Strike);
        buttons |= Pressed(InputActions.TPose, InputButtons.TPose);
        buttons |= SlotButtons();
        var forward = Axis(InputActions.MoveForward, InputActions.MoveBack);
        var strafe = Axis(InputActions.MoveRight, InputActions.MoveLeft);
        return new PlayerInput(0, forward, strafe, yaw, pitch, buttons);
    }

    /// <summary>1 and 2 held, or the other slot's key just after a wheel turn.</summary>
    private InputButtons SlotButtons()
    {
        var buttons = Pressed(InputActions.PrimarySlot, InputButtons.PrimarySlot);
        buttons |= Pressed(InputActions.SecondarySlot, InputButtons.SecondarySlot);
        return Time.GetTicksMsec() < _wheelUpAtMsec ? buttons | _wheelButton : buttons;
    }

    private static InputButtons Pressed(StringName action, InputButtons button)
    {
        return Input.IsActionPressed(action) ? button : InputButtons.None;
    }

    private static sbyte Axis(StringName positive, StringName negative)
    {
        var value = 0;
        value += Input.IsActionPressed(positive) ? PlayerInput.AxisMax : 0;
        value -= Input.IsActionPressed(negative) ? PlayerInput.AxisMax : 0;
        return (sbyte)value;
    }
}
