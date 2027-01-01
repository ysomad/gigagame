using System;

using Game.Combat.Weapons;
using Game.Physics;
using Game.Simulation;

using Godot;

namespace Game.Combat.Projectiles;

/// <summary>
/// The projectiles a client draws, all at one time: the server time the other players are drawn at, so a projectile
/// meets the bodies on screen where the server's met them. The own shots go in at once, from the own prediction, and
/// are matched to the server's launch by fire tick; others' go in when the server launches them, ahead of their
/// shooter's muzzle by its catch-up. Each flies until the map stops it (it then waits, hidden, for the server) or to
/// where the server says it exploded, and its blast is due when it gets there. Plain rules, no drawing; allocates
/// nothing.
/// </summary>
public sealed class ProjectileTracks
{
    public const int Capacity = ProjectilePool.Capacity;

    /// <summary>An own shot the server never launched (refused, or its shooter died) is dropped after this.</summary>
    private static readonly int ConfirmTicks = SimulationRate.ToTicks(1.0);

    /// <summary>A launched one never heard of again is dropped this long after its time was up.</summary>
    private static readonly int LostTicks = SimulationRate.ToTicks(2.0);

    private readonly Track[] _tracks = new Track[Capacity];

    public bool IsActive(int index) => _tracks[index].Active;

    public Projectile ProjectileAt(int index) => _tracks[index].Projectile;

    /// <summary>
    /// An own shot as the prediction made it, drawn until the server's launch replaces it; its index, or -1 when
    /// too many fly.
    /// </summary>
    public int AddOwn(in Projectile projectile, IPhysicsWorld world) => Add(projectile, world, confirmed: false);

    /// <summary>
    /// What the server said: a launch starts a track or confirms the own one, an end sets where it stops.
    /// </summary>
    public void Apply(in ProjectileEvent projectileEvent, int ownEntityId, IPhysicsWorld world)
    {
        var projectile = projectileEvent.Projectile;
        if (projectileEvent.Kind == ProjectileEventKind.Launched)
        {
            var own = projectile.OwnerEntityId == ownEntityId ? FindOwn(projectile.FireTick) : -1;
            if (own < 0)
            {
                Add(projectile, world, confirmed: true);
                return;
            }

            _tracks[own].Projectile = projectile;
            _tracks[own].Confirmed = true;
            _tracks[own].WallDistance = WallDistance(projectile, world);
            return;
        }

        var index = Find(projectile.Id);
        if (index < 0)
        {
            return;
        }

        ref var track = ref _tracks[index];
        var flown = track.Projectile;
        track.Ended = true;
        track.Explodes = projectileEvent.Kind == ProjectileEventKind.Exploded;
        track.End = projectileEvent.Position;
        track.EndDistance = Math.Max(0f, (projectileEvent.Position - flown.Origin).Dot(flown.Direction));
    }

    /// <summary>
    /// Ends the tracks that are over at <paramref name="time"/>: those that reached where they exploded, their
    /// blasts written to <paramref name="blasts"/> (count returned), and those never launched or never heard of
    /// again.
    /// </summary>
    public int Advance(double time, Span<ProjectileBlast> blasts)
    {
        var count = 0;
        for (var i = 0; i < Capacity; i++)
        {
            ref var track = ref _tracks[i];
            if (!track.Active)
            {
                continue;
            }

            var projectile = track.Projectile;
            if (track.Ended && ProjectileFlight.Distance(projectile, time) >= track.EndDistance)
            {
                track.Active = false;
                if (track.Explodes && count < blasts.Length)
                {
                    blasts[count++] = new ProjectileBlast(track.End, projectile.Weapon);
                }
            }
            else if (!track.Ended && !track.Confirmed && time > projectile.FireTick + ConfirmTicks)
            {
                track.Active = false;
            }
            else if (!track.Ended && time > projectile.LaunchTime + LostTicks
                     + WeaponCatalog.Stats(projectile.Weapon).ProjectileLifetimeTicks)
            {
                track.Active = false;
            }
        }

        return count;
    }

    /// <summary>
    /// Where track <paramref name="index"/> is drawn at <paramref name="time"/>; false while it is not to be seen:
    /// not yet fired, or stopped short and waiting for the server.
    /// </summary>
    public bool TryGetPosition(int index, double time, out Vector3 position)
    {
        var track = _tracks[index];
        var distance = ProjectileFlight.Distance(track.Projectile, time);
        var limit = track.Ended ? track.EndDistance : track.WallDistance;
        position = ProjectileFlight.PositionAt(track.Projectile, Math.Min(distance, limit));
        return track.Active && time > track.Projectile.LaunchTime && distance < limit;
    }

    public void Clear()
    {
        for (var i = 0; i < Capacity; i++)
        {
            _tracks[i].Active = false;
        }
    }

    private int Add(in Projectile projectile, IPhysicsWorld world, bool confirmed)
    {
        for (var i = 0; i < Capacity; i++)
        {
            if (!_tracks[i].Active)
            {
                _tracks[i] = new Track
                {
                    Active = true,
                    Confirmed = confirmed,
                    Projectile = projectile,
                    WallDistance = WallDistance(projectile, world),
                };
                return i;
            }
        }

        return -1;
    }

    private int Find(byte id)
    {
        for (var i = 0; i < Capacity; i++)
        {
            if (_tracks[i].Active && _tracks[i].Confirmed && _tracks[i].Projectile.Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindOwn(long fireTick)
    {
        for (var i = 0; i < Capacity; i++)
        {
            if (_tracks[i].Active && !_tracks[i].Confirmed && _tracks[i].Projectile.FireTick == fireTick)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>How far it flies before the map stops it, or its whole flight.</summary>
    private static float WallDistance(in Projectile projectile, IPhysicsWorld world)
    {
        var max = ProjectileFlight.MaxDistance(projectile);
        var end = ProjectileFlight.PositionAt(projectile, max);
        return world.RayCast(projectile.Origin, end, CollisionLayers.World, out var hit) ? hit.Fraction * max : max;
    }

    private struct Track
    {
        public bool Active;
        public bool Confirmed;
        public bool Ended;
        public bool Explodes;
        public Projectile Projectile;
        public float WallDistance;
        public float EndDistance;
        public Vector3 End;
    }
}
