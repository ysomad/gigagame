using Game.Movement;
using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Combat;

/// <summary>Where attacks start and point: the eye of the stance and the input's yaw and pitch.</summary>
public static class Aim
{
    public static Vector3 Eye(in PlayerState state) =>
        state.Position + new Vector3(0f, MovementSettings.EyeHeightOf(state.Stance), 0f);

    /// <summary>Unit vector; yaw 0 looks along -Z, positive pitch looks up.</summary>
    public static Vector3 Direction(ushort yaw, short pitch)
    {
        var (sinYaw, cosYaw) = MathF.SinCos(YawAngle.ToRadians(yaw));
        var (sinPitch, cosPitch) = MathF.SinCos(PitchAngle.ToRadians(pitch));
        return new Vector3(-sinYaw * cosPitch, sinPitch, -cosYaw * cosPitch);
    }
}
