using System;

using Game.Net.Protocol;
using Game.Simulation;

namespace Game.Net.Messages;

/// <summary>
/// Client to server, unreliable: the newest inputs on consecutive ticks, newest first, and the newest
/// snapshot the client had with how long it held it (<see cref="HoldTime"/>). Each input is sent several times, so one
/// lost packet loses nothing.
/// </summary>
public static class InputMessage
{
    public const int MaxInputs = 4;

    /// <summary>Newest input tick minus the newest snapshot tick goes in 10 bits; this means none yet.</summary>
    private const int UnknownSnapshotAge = 1023;

    public static void Write(
        ref BitWriter writer,
        ReadOnlySpan<PlayerInput> newestFirst,
        long newestSnapshotTick,
        double snapshotHeldSeconds)
    {
        MessageHeader.Write(ref writer, MessageType.Input);
        writer.WriteRanged(newestFirst.Length, 1, MaxInputs);
        var newestTick = newestFirst[0].Tick;
        writer.WriteTick(newestTick);
        var age = newestSnapshotTick == long.MinValue
            ? UnknownSnapshotAge
            : Math.Clamp(newestTick - newestSnapshotTick, 0, UnknownSnapshotAge - 1);
        writer.WriteRanged((int)age, 0, UnknownSnapshotAge);
        HoldTime.Write(ref writer, snapshotHeldSeconds);
        for (var i = 0; i < newestFirst.Length; i++)
        {
            writer.WriteBits((byte)newestFirst[i].Forward, 8);
            writer.WriteBits((byte)newestFirst[i].Right, 8);
            writer.WriteBits(newestFirst[i].Yaw, 16);
            writer.WriteBits((ushort)newestFirst[i].Pitch, 16);
            writer.WriteRanged((int)newestFirst[i].Buttons, 0, (int)InputButtons.All);
            writer.WriteBits(newestFirst[i].ViewDelay, 16);
        }
    }

    /// <summary>
    /// Fills <paramref name="newestFirst"/> (at least <see cref="MaxInputs"/> long).
    /// <paramref name="newestSnapshotTick"/> is <see cref="long.MinValue"/> when the client had none;
    /// <paramref name="snapshotHeldSeconds"/> is NaN when unknown.
    /// </summary>
    public static bool TryRead(
        ref BitReader reader,
        Span<PlayerInput> newestFirst,
        out int count,
        out long newestSnapshotTick,
        out double snapshotHeldSeconds)
    {
        count = reader.ReadRanged(1, MaxInputs);
        var newestTick = reader.ReadTick();
        var age = reader.ReadRanged(0, UnknownSnapshotAge);
        newestSnapshotTick = age == UnknownSnapshotAge ? long.MinValue : newestTick - age;
        snapshotHeldSeconds = HoldTime.Read(ref reader);
        for (var i = 0; i < count; i++)
        {
            var forward = (sbyte)reader.ReadBits(8);
            var right = (sbyte)reader.ReadBits(8);
            var yaw = (ushort)reader.ReadBits(16);
            var pitch = (short)reader.ReadBits(16);
            var buttons = (InputButtons)reader.ReadRanged(0, (int)InputButtons.All);
            var viewDelay = (ushort)reader.ReadBits(16);
            newestFirst[i] = new PlayerInput(newestTick - i, forward, right, yaw, pitch, buttons, viewDelay);
        }

        return !reader.HasError;
    }
}
