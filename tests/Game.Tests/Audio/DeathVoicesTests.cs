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
    public void APlayerKeepsTheirVoice()
    {
        Assert.That(DeathVoices.Of(7), Is.EqualTo(DeathVoices.Of(7)));
    }

    [Test]
    public void PlayersInOrderGetEveryVoice()
    {
        var voices = DeathVoices.Voices.ToArray();
        var seen = new bool[voices.Length];
        for (var entityId = 1; entityId <= 16; entityId++)
        {
            seen[Array.IndexOf(voices, DeathVoices.Of(entityId))] = true;
        }

        Assert.That(seen, Is.All.True);
    }
}
