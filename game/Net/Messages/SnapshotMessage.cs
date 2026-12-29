using Game.Combat;
using Game.Combat.Pickups;
using Game.Combat.Weapons;
using Game.Net.Players;
using Game.Net.Protocol;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Simulation.Poses;

using System;

namespace Game.Net.Messages;

/// <summary>
/// Server to client, unreliable: every player's state after a server tick, and how far ahead this
/// client's inputs arrive (input slack), which the client uses to keep its clock ahead, and how long the
/// server held the newest of them (<see cref="HoldTime"/>), which takes it out of the ping. Everyone gets
/// what draws a player (a reload and the body's pose included); only the owner gets its health, ammo, held
/// buttons and timers. A player goes by server slot; what never changes (id, body) comes once in
/// <see cref="PlayerInfoMessage"/> and is filled in from the <see cref="PlayerRoster"/>.
/// </summary>
public static class SnapshotMessage
{
    /// <summary>Sent before the server has any input from the client.</summary>
    public const int UnknownSlack = -128;
    public const int MaxSlack = 127;

    /// <summary>Timers go as ticks after the snapshot: up to 8 s, longer than any of them.</summary>
    public const int MaxTimerTicks = 1023;

    private const PoseClip LastClip = PoseClip.Strike;

    public static void Write(
        ref BitWriter writer,
        long serverTick,
        int inputSlack,
        double inputHeldSeconds,
        ReadOnlySpan<PlayerState> players,
        ReadOnlySpan<int> slots,
        int ownerEntityId,
        uint pickupsOnMap = 0,
        int pickupCount = 0)
    {
        MessageHeader.Write(ref writer, MessageType.Snapshot);
        writer.WriteTick(serverTick);
        writer.WriteRanged(inputSlack, UnknownSlack, MaxSlack);
        HoldTime.Write(ref writer, inputHeldSeconds);
        WritePickups(ref writer, pickupsOnMap, pickupCount);
        writer.WriteRanged(players.Length, 0, MatchLimits.MaxPlayers);
        for (var i = 0; i < players.Length; i++)
        {
            var isOwner = players[i].EntityId == ownerEntityId;
            writer.WriteRanged(slots[i], 0, MatchLimits.MaxPlayers - 1);
            writer.WriteBits((uint)(players[i].EntityId & PlayerRoster.IdCheckMask), PlayerRoster.IdCheckBits);
            WritePublic(ref writer, players[i], serverTick);
            writer.WriteBool(isOwner);
            if (isOwner)
            {
                WriteOwner(ref writer, players[i], serverTick);
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="players"/> (at least <see cref="MatchLimits.MaxPlayers"/> long) with those
    /// <paramref name="roster"/> knows; one whose info has not come yet is left out.
    /// </summary>
    public static bool TryRead(
        ref BitReader reader,
        PlayerRoster roster,
        out long serverTick,
        out int inputSlack,
        out double inputHeldSeconds,
        Span<PlayerState> players,
        out int count,
        out uint pickupsOnMap)
    {
        serverTick = reader.ReadTick();
        inputSlack = reader.ReadRanged(UnknownSlack, MaxSlack);
        inputHeldSeconds = HoldTime.Read(ref reader);
        pickupsOnMap = ReadPickups(ref reader);
        var sent = reader.ReadRanged(0, MatchLimits.MaxPlayers);
        count = 0;
        for (var i = 0; i < sent; i++)
        {
            var slot = reader.ReadRanged(0, MatchLimits.MaxPlayers - 1);
            var idCheck = (int)reader.ReadBits(PlayerRoster.IdCheckBits);
            var player = ReadPublic(ref reader, serverTick);
            if (reader.ReadBool())
            {
                ReadOwner(ref reader, ref player, serverTick);
            }

            if (!reader.HasError && roster.TryResolve(slot, idCheck, out var info))
            {
                player.EntityId = info.EntityId;
                player.Body = info.Body;
                players[count++] = player;
            }
        }

        return !reader.HasError;
    }

    /// <summary>The map's pickups, one bit each in the map's order: set when the weapon lies there.</summary>
    private static void WritePickups(ref BitWriter writer, uint pickupsOnMap, int pickupCount)
    {
        writer.WriteRanged(pickupCount, 0, PickupRules.MaxPickups);
        if (pickupCount > 0)
        {
            writer.WriteBits(pickupsOnMap, pickupCount);
        }
    }

    private static uint ReadPickups(ref BitReader reader)
    {
        var pickupCount = reader.ReadRanged(0, PickupRules.MaxPickups);
        return pickupCount > 0 ? reader.ReadBits(pickupCount) : 0u;
    }

    private static void WritePublic(ref BitWriter writer, in PlayerState player, long serverTick)
    {
        writer.WriteVector(player.Position, StateQuantization.PositionLimit, StateQuantization.PositionBits);
        writer.WriteBits(player.Yaw, 16);
        writer.WriteRanged((int)player.Stance, 0, (int)Stance.Crawling);
        writer.WriteRanged((int)player.LifeState, 0, (int)LifeState.Dead);
        writer.WriteRanged(player.SpawnSerial, 0, PlayerState.SpawnSerials - 1);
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
        player.Position = reader.ReadVector(StateQuantization.PositionLimit, StateQuantization.PositionBits);
        player.Yaw = (ushort)reader.ReadBits(16);
        player.Stance = (Stance)reader.ReadRanged(0, (int)Stance.Crawling);
        player.LifeState = (LifeState)reader.ReadRanged(0, (int)LifeState.Dead);
        player.SpawnSerial = (byte)reader.ReadRanged(0, PlayerState.SpawnSerials - 1);
        player.Weapon = (WeaponId)reader.ReadRanged(0, (int)WeaponCatalog.LastId);
        player.ReloadEndTick = ReadTimer(ref reader, serverTick);
        player.Scoped = reader.ReadBool();
        player.Pose = ReadPose(ref reader);
        return player;
    }

    /// <summary>
    /// What only the player's own client needs to predict: velocity among it, as others are drawn from their pose
    /// and position alone.
    /// </summary>
    private static void WriteOwner(ref BitWriter writer, in PlayerState player, long serverTick)
    {
        writer.WriteVector(player.Velocity, StateQuantization.VelocityLimit, StateQuantization.VelocityBits);
        writer.WriteRanged((int)player.HeldButtons, 0, (int)InputButtons.All);
        writer.WriteRanged(player.Health, 0, WeaponSettings.MaxHealth);
        writer.WriteRanged(player.Ammo, 0, WeaponCatalog.MaxMagazine);
        WriteTimer(ref writer, player.SlideReadyTick, serverTick);
        WriteTimer(ref writer, player.SlideEasyUntilTick, serverTick);
        WriteTimer(ref writer, player.SlideTapUntilTick, serverTick);
        WriteTimer(ref writer, player.CrouchOwedUntilTick, serverTick);
        WriteTimer(ref writer, player.NextAttackTick, serverTick);
        WriteTimer(ref writer, player.RespawnTick, serverTick);
        writer.WriteRanged(player.ScopeTicks, 0, PlayerCombat.MaxScopeInTicks);
        writer.WriteRanged(player.BloomMilliDegrees, 0, PlayerCombat.MaxBloomMilliDegrees);
        writer.WriteBool(player.OnGround);
        WriteTimer(ref writer, player.SkillReadyTick, serverTick);
        WriteTimer(ref writer, player.StrikeReadyTick, serverTick);
        writer.WriteBool(player.HasHolstered);
        if (player.HasHolstered)
        {
            writer.WriteRanged((int)player.HolsteredWeapon, 0, (int)WeaponCatalog.LastId);
            writer.WriteRanged(player.HolsteredAmmo, 0, WeaponCatalog.MaxMagazine);
            WriteTimer(ref writer, player.HolsteredSkillReadyTick, serverTick);
        }
    }

    private static void ReadOwner(ref BitReader reader, ref PlayerState player, long serverTick)
    {
        player.Velocity = reader.ReadVector(StateQuantization.VelocityLimit, StateQuantization.VelocityBits);
        player.HeldButtons = (InputButtons)reader.ReadRanged(0, (int)InputButtons.All);
        player.Health = reader.ReadRanged(0, WeaponSettings.MaxHealth);
        player.Ammo = reader.ReadRanged(0, WeaponCatalog.MaxMagazine);
        player.SlideReadyTick = ReadTimer(ref reader, serverTick);
        player.SlideEasyUntilTick = ReadTimer(ref reader, serverTick);
        player.SlideTapUntilTick = ReadTimer(ref reader, serverTick);
        player.CrouchOwedUntilTick = ReadTimer(ref reader, serverTick);
        player.NextAttackTick = ReadTimer(ref reader, serverTick);
        player.RespawnTick = ReadTimer(ref reader, serverTick);
        player.ScopeTicks = reader.ReadRanged(0, PlayerCombat.MaxScopeInTicks);
        player.BloomMilliDegrees = reader.ReadRanged(0, PlayerCombat.MaxBloomMilliDegrees);
        player.OnGround = reader.ReadBool();
        player.SkillReadyTick = ReadTimer(ref reader, serverTick);
        player.StrikeReadyTick = ReadTimer(ref reader, serverTick);
        player.HasHolstered = reader.ReadBool();
        if (player.HasHolstered)
        {
            player.HolsteredWeapon = (WeaponId)reader.ReadRanged(0, (int)WeaponCatalog.LastId);
            player.HolsteredAmmo = reader.ReadRanged(0, WeaponCatalog.MaxMagazine);
            player.HolsteredSkillReadyTick = ReadTimer(ref reader, serverTick);
        }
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
