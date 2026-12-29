using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Net.Messages;
using Game.UI;

using Godot;

using NUnit.Framework;

namespace Game.Tests.UI;

public class KillFeedEntryTests
{
    private const int Own = 1;
    private const int Other = 2;
    private const int Third = 3;

    [Test]
    public void OwnKillIsMarked()
    {
        var entry = KillFeedEntry.From(Killed(Own, Other, BodyPart.Chest), Own);

        Assert.That(entry.Involvement, Is.EqualTo(KillInvolvement.OwnKill));
        Assert.That(entry.KillerId, Is.EqualTo(Own));
        Assert.That(entry.VictimId, Is.EqualTo(Other));
        Assert.That(entry.Weapon, Is.EqualTo(WeaponId.Pistol1));
        Assert.That(entry.IsSelfKill, Is.False);
        Assert.That(entry.IsOwn, Is.True);
        Assert.That(entry.OwnId, Is.EqualTo(Own));
    }

    [Test]
    public void OwnDeathIsMarked()
    {
        var entry = KillFeedEntry.From(Killed(Other, Own, BodyPart.Chest), Own);

        Assert.That(entry.Involvement, Is.EqualTo(KillInvolvement.OwnDeath));
        Assert.That(entry.IsOwn, Is.True);
        Assert.That(entry.OwnId, Is.EqualTo(Own));
    }

    [Test]
    public void OthersKillIsNotMarked()
    {
        var entry = KillFeedEntry.From(Killed(Other, Third, BodyPart.Chest), Own);

        Assert.That(entry.Involvement, Is.EqualTo(KillInvolvement.None));
        Assert.That(entry.IsOwn, Is.False);
    }

    [TestCase(BodyPart.Head, true)]
    [TestCase(BodyPart.Chest, false)]
    [TestCase(BodyPart.Hands, false)]
    [TestCase(BodyPart.Legs, false)]
    public void HeadshotOnlyForTheHead(BodyPart part, bool headshot)
    {
        var entry = KillFeedEntry.From(Killed(Other, Third, part), Own);

        Assert.That(entry.IsHeadshot, Is.EqualTo(headshot));
    }

    [Test]
    public void SelfKillHasNoHeadshot()
    {
        var entry = KillFeedEntry.From(Killed(Other, Other, BodyPart.Head), Own);

        Assert.That(entry.IsSelfKill, Is.True);
        Assert.That(entry.IsHeadshot, Is.False);
        Assert.That(entry.Involvement, Is.EqualTo(KillInvolvement.None));
    }

    [Test]
    public void ANoScopeKillIsMarkedButNeverASelfKill()
    {
        var noScope = Killed(Other, Third, BodyPart.Chest) with { NoScope = true };

        Assert.That(KillFeedEntry.From(noScope, Own).IsNoScope, Is.True);
        Assert.That(KillFeedEntry.From(noScope with { VictimId = Other }, Own).IsNoScope, Is.False);
        Assert.That(KillFeedEntry.From(Killed(Other, Third, BodyPart.Chest), Own).IsNoScope, Is.False);
    }

    [Test]
    public void OwnSelfKillIsADeath()
    {
        var entry = KillFeedEntry.From(Killed(Own, Own, BodyPart.Chest), Own);

        Assert.That(entry.IsSelfKill, Is.True);
        Assert.That(entry.Involvement, Is.EqualTo(KillInvolvement.OwnDeath));
    }

    [Test]
    public void AStrikeKillShowsTheStrikeAndNoHeadshot()
    {
        var killed = new CombatEvent(
            CombatEventKind.Killed, Other, Third, WeaponId.Pistol1, AttackKind.Strike, 50, BodyPart.Head, Vector3.Zero);

        var entry = KillFeedEntry.From(killed, Own);

        Assert.That(entry.IsStrike, Is.True);
        Assert.That(entry.IsHeadshot, Is.False);
        Assert.That(KillFeedEntry.From(Killed(Other, Third, BodyPart.Head), Own).IsStrike, Is.False);
    }

    private static CombatEvent Killed(int attacker, int victim, BodyPart part) =>
        new(CombatEventKind.Killed, attacker, victim, WeaponId.Pistol1, AttackKind.Shot, 50, part, Vector3.Zero);
}
