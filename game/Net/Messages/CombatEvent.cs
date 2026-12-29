using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;

using Godot;

namespace Game.Net.Messages;

/// <summary>
/// A reliable combat event. Unused fields stay default: a spawn has no attacker, weapon, damage or attack;
/// only a hit or a kill has a body part.
/// <see cref="Position"/> is the attacker's for a hit, the victim's for a kill, the spawn's for a spawn,
/// where the attack stopped for an attack. <see cref="NoScope"/> marks a kill by a scoped weapon fired unscoped.
/// </summary>
public readonly record struct CombatEvent(
    CombatEventKind Kind,
    int AttackerId,
    int VictimId,
    WeaponId Weapon,
    AttackKind Attack,
    int Damage,
    BodyPart Part,
    Vector3 Position,
    bool NoScope = false);
