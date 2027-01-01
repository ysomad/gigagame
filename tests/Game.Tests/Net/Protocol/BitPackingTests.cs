using System;

using Game.Net.Protocol;

using NUnit.Framework;

namespace Game.Tests.Net.Protocol;

public class BitPackingTests
{
    [Test]
    public void RoundTripsMixedValues()
    {
        var buffer = new byte[64];
        var writer = new BitWriter(buffer);
        writer.WriteBool(true);
        writer.WriteBits(0b101, 3);
        writer.WriteBits(uint.MaxValue, 32);
        writer.WriteRanged(-7, -10, 10);
        writer.WriteTick(123456789);
        writer.WriteBits(0, 0);
        writer.WriteBits(0xABCD, 16);

        var reader = new BitReader(buffer.AsSpan(0, writer.BytesWritten));
        Assert.That(reader.ReadBool(), Is.True);
        Assert.That(reader.ReadBits(3), Is.EqualTo(0b101u));
        Assert.That(reader.ReadBits(32), Is.EqualTo(uint.MaxValue));
        Assert.That(reader.ReadRanged(-10, 10), Is.EqualTo(-7));
        Assert.That(reader.ReadTick(), Is.EqualTo(123456789L));
        Assert.That(reader.ReadBits(0), Is.Zero);
        Assert.That(reader.ReadBits(16), Is.EqualTo(0xABCDu));
        Assert.That(reader.HasError, Is.False);
    }

    [Test]
    public void RangedValuesAreClampedOnWrite()
    {
        var buffer = new byte[4];
        var writer = new BitWriter(buffer);
        writer.WriteRanged(99, 0, 10);

        var reader = new BitReader(buffer);
        Assert.That(reader.ReadRanged(0, 10), Is.EqualTo(10));
    }

    [Test]
    public void WriterOverflowIsReportedNotThrown()
    {
        var buffer = new byte[1];
        var writer = new BitWriter(buffer);
        writer.WriteBits(1, 8);
        writer.WriteBits(1, 1);

        Assert.That(writer.HasOverflowed, Is.True);
        Assert.That(writer.BytesWritten, Is.EqualTo(1));
    }

    [Test]
    public void ReadingPastEndSetsError()
    {
        var reader = new BitReader(new byte[1]);
        reader.ReadBits(8);
        reader.ReadBits(1);

        Assert.That(reader.HasError, Is.True);
    }

    [Test]
    public void RangedValueOutsideRangeSetsError()
    {
        var buffer = new byte[] { 15 };
        var reader = new BitReader(buffer);
        reader.ReadRanged(0, 10);

        Assert.That(reader.HasError, Is.True);
    }
}
