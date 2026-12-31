using Game.Combat.Projectiles;
using Game.Combat.Weapons;
using Game.Net.Protocol;
using Game.Simulation;
using Game.Simulation.Packing;

namespace Game.Net.Messages;

/// <summary>
/// Server to client, reliable: one <see cref="ProjectileEvent"/>. A launch carries everything its flight follows from
/// (<see cref="ProjectileFlight"/>); an explosion or a vanishing only the id and where.
/// </summary>
public static class ProjectileMessage
{
    private const int LastKind = (int)ProjectileEventKind.Vanished;

    public static void Write(ref BitWriter writer, in ProjectileEvent projectileEvent)
    {
        var projectile = projectileEvent.Projectile;
        MessageHeader.Write(ref writer, MessageType.Projectile);
        writer.WriteRanged((int)projectileEvent.Kind, 0, LastKind);
        writer.WriteBits(projectile.Id, 8);
        if (projectileEvent.Kind != ProjectileEventKind.Launched)
        {
            var position = projectileEvent.Position;
            writer.WriteVector(position, StateQuantization.PositionLimit, StateQuantization.PositionBits);
            return;
        }

        writer.WriteRanged(projectile.OwnerEntityId, 0, MatchLimits.MaxEntityId);
        writer.WriteRanged((int)projectile.Weapon, 0, (int)WeaponCatalog.LastId);
        writer.WriteVector(projectile.Origin, StateQuantization.PositionLimit, StateQuantization.PositionBits);
        writer.WriteBits(projectile.Yaw, 16);
        writer.WriteBits((ushort)projectile.Pitch, 16);
        writer.WriteTick(projectile.FireTick);
        writer.WriteBits(projectile.CatchUp, 16);
    }

    public static bool TryRead(ref BitReader reader, out ProjectileEvent projectileEvent)
    {
        var kind = (ProjectileEventKind)reader.ReadRanged(0, LastKind);
        var projectile = new Projectile { Id = (byte)reader.ReadBits(8) };
        if (kind != ProjectileEventKind.Launched)
        {
            var position = reader.ReadVector(StateQuantization.PositionLimit, StateQuantization.PositionBits);
            projectileEvent = new ProjectileEvent(kind, projectile, position);
            return !reader.HasError;
        }

        projectile.OwnerEntityId = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        projectile.Weapon = (WeaponId)reader.ReadRanged(0, (int)WeaponCatalog.LastId);
        projectile.Origin = reader.ReadVector(StateQuantization.PositionLimit, StateQuantization.PositionBits);
        projectile.Yaw = (ushort)reader.ReadBits(16);
        projectile.Pitch = PitchAngle.Clamp((short)reader.ReadBits(16));
        projectile.FireTick = reader.ReadTick();
        projectile.CatchUp = (ushort)reader.ReadBits(16);
        projectileEvent = new ProjectileEvent(kind, projectile, projectile.Origin);
        return !reader.HasError;
    }
}
