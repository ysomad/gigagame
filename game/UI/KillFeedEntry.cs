using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Net.Messages;

namespace Game.UI;

/// <summary>
/// What one kill feed row shows. A self kill has no killer to name; one by the own player is a death, not a kill.
/// A row the own player is in is outlined, and <see cref="OwnId"/>'s name marked.
/// </summary>
public readonly record struct KillFeedEntry(
    int KillerId,
    int VictimId,
    WeaponId Weapon,
    bool IsHeadshot,
    bool IsNoScope,
    bool IsSelfKill,
    bool IsStrike,
    KillInvolvement Involvement,
    int OwnId)
{
    public bool IsOwn => Involvement != KillInvolvement.None;

    public static KillFeedEntry From(in CombatEvent killed, int ownId)
    {
        var isSelfKill = killed.AttackerId == killed.VictimId;
        var isStrike = killed.Attack == AttackKind.Strike;
        var involvement = killed.VictimId == ownId ? KillInvolvement.OwnDeath
            : killed.AttackerId == ownId ? KillInvolvement.OwnKill
            : KillInvolvement.None;
        return new KillFeedEntry(
            killed.AttackerId,
            killed.VictimId,
            killed.Weapon,
            !isSelfKill && !isStrike && killed.Part == BodyPart.Head,
            !isSelfKill && killed.NoScope,
            isSelfKill,
            isStrike,
            involvement,
            ownId);
    }
}
