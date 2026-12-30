using Game.Controls;
using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Controls;

public class MouseButtonsTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void LeftFiresAndRightScopesWithoutCtrl(bool macOS)
    {
        Assert.That(MouseButtons.Of(true, false, false, macOS), Is.EqualTo(InputButtons.Fire));
        Assert.That(MouseButtons.Of(false, true, false, macOS), Is.EqualTo(InputButtons.Scope));
    }

    [Test]
    public void CtrlChangesNothingOffMacOS()
    {
        Assert.That(MouseButtons.Of(true, true, true, false), Is.EqualTo(InputButtons.Fire | InputButtons.Scope));
    }

    [Test]
    public void OnMacOSWithCtrlTheClickMacOSTurnsIntoARightClickFires()
    {
        Assert.That(MouseButtons.Of(false, true, true, true), Is.EqualTo(InputButtons.Fire));
        Assert.That(MouseButtons.Of(false, false, true, true), Is.EqualTo(InputButtons.None));
    }
}
