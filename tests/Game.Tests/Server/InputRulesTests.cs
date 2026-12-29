using Game.Server;

using NUnit.Framework;

namespace Game.Tests.Server;

public class InputRulesTests
{
    [TestCase(100, 100, InputRejection.AlreadySimulated)]
    [TestCase(99, 100, InputRejection.AlreadySimulated)]
    [TestCase(101, 100, InputRejection.None)]
    [TestCase(100 + InputRules.MaxInputLeadTicks, 100, InputRejection.None)]
    [TestCase(101 + InputRules.MaxInputLeadTicks, 100, InputRejection.TooFarAhead)]
    public void WhyRejected(long inputTick, long serverTick, InputRejection expected)
    {
        Assert.That(InputRules.WhyRejected(inputTick, serverTick), Is.EqualTo(expected));
        Assert.That(InputRules.CanAccept(inputTick, serverTick), Is.EqualTo(expected == InputRejection.None));
    }
}
