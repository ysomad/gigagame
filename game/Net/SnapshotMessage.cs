using Game.Combat;
using Game.Simulation;

using System;

namespace Game.Net;

/// <summary>
/// Server to client, unreliable: every player's state after a server tick, and how far ahead this
/// client's inputs arrive (input slack), which the client uses to keep its clock ahead. Everyone gets
/// what draws a player (a reload and the body's pose included); only the owner gets its health, ammo, held
/// buttons and timers.
/// </summary>
public static class SnapshotMessage
{
    /// <summary>Sent before the server has any input from the client.</summary>
    public const int UnknownSlack = -128;
    public const int MaxSlack = 127;

    /// <summary>Timers go as ticks after the snapshot: up to 8 s, longer than any of them.</summary>
    public const int MaxTimerTicks = 1023;

    private const PoseClip LastClip = PoseClip.GetUp;

    public static void Write(
        ref BitWriter writer,
        long serverTick,
        int inputSlack,
        ReadOnlySpan<PlayerState> players,
        int ownerEntityId)
    {
        MessageHeader.Write(ref writer, MessageType.Snapshot);
        writer.WriteTick(serverTick);
        writer.WriteRanged(inputSlack, UnknownSlack, MaxSlack);
        writer.WriteRanged(players.Length, 0, MatchLimits.MaxPlayers);
        for (var i = 0; i < players.Length; i++)
        {
            var isOwner = players[i].EntityId == ownerEntityId;
            WritePublic(ref writer, players[i], serverTick);
            writer.WriteBool(isOwner);
            if (isOwner)
            {
                WriteOwner(ref writer, players[i], serverTick);
            }
        }
    }

    /// <summary>Fills <paramref name="players"/> (at least <see cref="MatchLimits.MaxPlayers"/> long).</summary>
    public static bool TryRead(
        ref BitReader reader,
        out long serverTick,
        out int inputSlack,
        Span<PlayerState> players,
        out int count)
    {
        serverTick = reader.ReadTick();
        inputSlack = reader.ReadRanged(UnknownSlack, MaxSlack);
        count = reader.ReadRanged(0, MatchLimits.MaxPlayers);
        for (var i = 0; i < count; i++)
        {
            var player = ReadPublic(ref reader, serverTick);
            if (reader.ReadBool())
            {
                ReadOwner(ref reader, ref player, serverTick);
            }

            players[i] = player;
        }

        return !reader.HasError;
    }

    private static void WritePublic(ref BitWriter writer, in PlayerState player, long serverTick)
    {
        writer.WriteRanged(player.EntityId, 0, MatchLimits.MaxEntityId);
        writer.WriteRanged((int)player.Body, 0, (int)HelloMessage.LastBody);
        writer.WriteVector(player.Position, StateQuantization.PositionLimit, StateQuantization.PositionBits);
        writer.WriteVector(player.Velocity, StateQuantization.VelocityLimit, StateQuantization.VelocityBits);
        writer.WriteBits(player.Yaw, 16);
        writer.WriteRanged((int)player.Stance, 0, (int)Stance.Crawling);
        writer.WriteRanged((int)player.LifeState, 0, (int)LifeState.Dead);
        writer.WriteBits(player.SpawnSerial, 8);
        writer.WriteRanged((int)player.Weapon, 0, (int)WeaponCatalog.LastId);
        WriteTimer(ref writer, player.ReloadEndTick, serverTick);
        writer.WriteBool(player.Scoped);
        WritePose(ref writer, player.Pose);
    }

    private static void WritePose(ref BitWriter writer, in PlayerPose pose)
    {
        writer.WriteRanged((int)pose.Clip, 0, (int)LastClip);
        writer.WriteBits(pose.Phase, 16);
        writer.WriteRanged(pose.BlendTicks, 0, PlayerAnimation.BlendTicks);
        if (pose.BlendTicks > 0)
        {
            writer.WriteRanged((int)pose.FromClip, 0, (int)LastClip);
            writer.WriteBits(pose.FromPhase, 16);
        }
    }

    private static PlayerPose ReadPose(ref BitReader reader)
    {
        var pose = new PlayerPose();
        pose.Clip = (PoseClip)reader.ReadRanged(0, (int)LastClip);
        pose.Phase = (ushort)reader.ReadBits(16);
        pose.BlendTicks = (byte)reader.ReadRanged(0, PlayerAnimation.BlendTicks);
        if (pose.BlendTicks > 0)
        {
            pose.FromClip = (PoseClip)reader.ReadRanged(0, (int)LastClip);
            pose.FromPhase = (ushort)reader.ReadBits(16);
        }

        return pose;
    }

    private static PlayerState ReadPublic(ref BitReader reader, long serverTick)
    {
        var player = new PlayerState();
        player.EntityId = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        player.Body = (BodyId)reader.ReadRanged(0, (int)HelloMessage.LastBody);
        player.Position = reader.ReadVector(StateQuantization.PositionLimit, StateQuantization.PositionBits);
        player.Velocity = reader.ReadVector(StateQuantization.VelocityLimit, StateQuantization.VelocityBits);
        player.Yaw = (ushort)reader.ReadBits(16);
        player.Stance = (Stance)reader.ReadRanged(0, (int)Stance.Crawling);
        player.LifeState = (LifeState)reader.ReadRanged(0, (int)LifeState.Dead);
        player.SpawnSerial = (byte)reader.ReadBits(8);
        player.Weapon = (WeaponId)reader.ReadRanged(0, (int)WeaponCatalog.LastId);
        player.ReloadEndTick = ReadTimer(ref reader, serverTick);
        player.Scoped = reader.ReadBool();
        player.Pose = ReadPose(ref reader);
        return player;
    }

    private static void WriteOwner(ref BitWriter writer, in PlayerState player, long serverTick)
    {
        writer.WriteRanged((int)player.HeldButtons, 0, (int)InputButtons.All);
        writer.WriteRanged(player.Health, 0, WeaponSettings.MaxHealth);
        writer.WriteRanged(player.Ammo, 0, WeaponCatalog.MaxMagazine);
        WriteTimer(ref writer, player.SlideReadyTick, serverTick);
        WriteTimer(ref writer, player.SlideEasyUntilTick, serverTick);
        WriteTimer(ref writer, player.SlideTapUntilTick, serverTick);
        WriteTimer(ref writer, player.CrouchOwedUntilTick, serverTick);
        WriteTimer(ref writer, player.NextAttackTick, serverTick);
        WriteTimer(ref writer, player.RespawnTick, serverTick);
    }

    private static void ReadOwner(ref BitReader reader, ref PlayerState player, long serverTick)
    {
        player.HeldButtons = (InputButtons)reader.ReadRanged(0, (int)InputButtons.All);
        player.Health = reader.ReadRanged(0, WeaponSettings.MaxHealth);
        player.Ammo = reader.ReadRanged(0, WeaponCatalog.MaxMagazine);
        player.SlideReadyTick = ReadTimer(ref reader, serverTick);
        player.SlideEasyUntilTick = ReadTimer(ref reader, serverTick);
        player.SlideTapUntilTick = ReadTimer(ref reader, serverTick);
        player.CrouchOwedUntilTick = ReadTimer(ref reader, serverTick);
        player.NextAttackTick = ReadTimer(ref reader, serverTick);
        player.RespawnTick = ReadTimer(ref reader, serverTick);
    }

    /// <summary>0 stays 0 (not set); a set tick goes as 1 or more ticks after the snapshot.</summary>
    private static void WriteTimer(ref BitWriter writer, long tick, long serverTick)
    {
        var after = tick == 0 ? 0 : Math.Clamp(tick - serverTick, 1, MaxTimerTicks);
        writer.WriteRanged((int)after, 0, MaxTimerTicks);
    }

    private static long ReadTimer(ref BitReader reader, long serverTick)
    {
        var after = reader.ReadRanged(0, MaxTimerTicks);
        return after == 0 ? 0 : serverTick + after;
    }
}
