using Game.Audio;

using System;

using NUnit.Framework;

namespace Game.Tests.Audio;

public class DeathVoicesTests
{
    /// <summary>A death sound left out of the list would never play.</summary>
    [Test]
    public void EveryDeathSoundIsAVoice()
    {
        foreach (var id in Enum.GetValues<SoundId>())
        {
            if (id.ToString().EndsWith("Death", StringComparison.Ordinal))
            {
                Assert.That(DeathVoices.Voices.ToArray(), Does.Contain(id), id.ToString());
            }
        }
    }

    [Test]
    public void VoicesFitTheWireAndTheTakenMask()
    {
        Assert.That(DeathVoices.Count, Is.InRange(1, DeathVoices.MaxVoices));
    }
}
