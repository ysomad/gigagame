using Game.Combat.Weapons;

using System;

using Godot;

namespace Game.Combat;

/// <summary>
/// Hard landings hurt: the speed a tick's landing takes away above <see cref="WeaponSettings.SafeFallSpeed"/>,
/// times <see cref="WeaponSettings.FallDamagePerSpeed"/>. Falling out of the map kills. The server's alone, as
/// all health is; a death by falling is a self kill without an attack.
/// </summary>
public static class FallDamage
{
    /// <summary>Below this height a player has fallen out of the map.</summary>
    public const float OutOfMapHeight = -50f;

    /// <summary>
    /// Damage for a tick that took the vertical speed from <paramref name="velocityYBefore"/> to
    /// <paramref name="velocityYAfter"/>: only a landing stops a fall that fast.
    /// </summary>
    public static int Damage(float velocityYBefore, float velocityYAfter)
    {
        var stopped = velocityYAfter - velocityYBefore - WeaponSettings.SafeFallSpeed;
        return stopped > 0f ? (int)MathF.Ceiling(stopped * WeaponSettings.FallDamagePerSpeed) : 0;
    }

    public static bool IsOutOfMap(Vector3 feet) => feet.Y < OutOfMapHeight;
}
