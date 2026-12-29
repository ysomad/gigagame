namespace Game.Net.Messages;

public enum CombatEventKind : byte
{
    /// <summary>An attack hurt someone: to the attacker (hit marker) and the victim (damage direction).</summary>
    Hit,

    /// <summary>Someone died: to everyone (kill feed).</summary>
    Killed,

    /// <summary>Someone came into the match or back to life: to everyone.</summary>
    Spawned,

    /// <summary>
    /// Someone attacked: to everyone but the attacker, who drew it already. <see cref="CombatEvent.Position"/>
    /// is where the attack stopped (a shot's tracer ends there).
    /// </summary>
    Attacked,
}
