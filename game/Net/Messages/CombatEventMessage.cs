using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Simulation;
using Game.Simulation.Packing;

namespace Game.Net.Messages;

/// <summary>Server to client: one <see cref="CombatEvent"/>, on the channel <see cref="ChannelFor"/> gives.</summary>
public static class CombatEventMessage
{
    /// <summary>Damage is never bigger.</summary>
    private const int MaxDamage = 255;

    private const int LastKind = (int)CombatEventKind.Attacked;
    private const AttackKind LastAttack = AttackKind.Strike;

    /// <summary>
    /// Reliable, but <see cref="CombatEventKind.Attacked"/> (others' tracer and sound) is unreliable: a lost one is
    /// only a missing effect, and on the ordered reliable channel it would hold back the hits and kills behind it.
    /// </summary>
    public static Channel ChannelFor(CombatEventKind kind) =>
        kind == CombatEventKind.Attacked ? Channel.Unreliable : Channel.Reliable;

    public static void Write(ref BitWriter writer, in CombatEvent combatEvent)
    {
        MessageHeader.Write(ref writer, MessageType.CombatEvent);
        writer.WriteRanged((int)combatEvent.Kind, 0, LastKind);
        writer.WriteRanged(combatEvent.AttackerId, 0, MatchLimits.MaxEntityId);
        writer.WriteRanged(combatEvent.VictimId, 0, MatchLimits.MaxEntityId);
        writer.WriteRanged((int)combatEvent.Weapon, 0, (int)WeaponCatalog.LastId);
        writer.WriteRanged((int)combatEvent.Attack, 0, (int)LastAttack);
        writer.WriteRanged(combatEvent.Damage, 0, MaxDamage);
        writer.WriteRanged((int)combatEvent.Part, 0, (int)BodyPart.Legs);
        writer.WriteVector(combatEvent.Position, StateQuantization.PositionLimit, StateQuantization.PositionBits);
        writer.WriteBool(combatEvent.NoScope);
    }

    public static bool TryRead(ref BitReader reader, out CombatEvent combatEvent)
    {
        var kind = (CombatEventKind)reader.ReadRanged(0, LastKind);
        var attacker = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        var victim = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        var weapon = (WeaponId)reader.ReadRanged(0, (int)WeaponCatalog.LastId);
        var attack = (AttackKind)reader.ReadRanged(0, (int)LastAttack);
        var damage = reader.ReadRanged(0, MaxDamage);
        var part = (BodyPart)reader.ReadRanged(0, (int)BodyPart.Legs);
        var position = reader.ReadVector(StateQuantization.PositionLimit, StateQuantization.PositionBits);
        var noScope = reader.ReadBool();
        combatEvent = new CombatEvent(kind, attacker, victim, weapon, attack, damage, part, position, noScope);
        return !reader.HasError;
    }
}
