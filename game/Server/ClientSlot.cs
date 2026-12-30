using Game.Audio;
using Game.Combat.Scores;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Net.Ping;
using Game.Players;
using Game.Simulation;

using System;

namespace Game.Server;

/// <summary>Server-side record of one connected player. Reused between players.</summary>
public sealed class ClientSlot
{
    /// <summary>Two seconds of inputs; more than <see cref="InputRules.MaxInputLeadTicks"/>.</summary>
    private const int InputCapacity = SimulationRate.TicksPerSecond * 2;

    public bool IsPlaying { get; private set; }

    public int PeerId { get; private set; }

    public string Name { get; private set; } = PlayerName.Fallback;

    /// <summary>Index into <see cref="DeathVoices"/>, picked at join.</summary>
    public int DeathVoice { get; private set; }

    /// <summary>Index into <see cref="PlayerColors"/>, picked at join.</summary>
    public int Color { get; private set; }

    /// <summary>Inputs by tick, their view delay already checked.</summary>
    public TickBuffer<PlayerInput> Inputs { get; } = new(InputCapacity);

    /// <summary>Input of the last simulated tick; repeated when the next one is missing.</summary>
    public PlayerInput LastInput { get; set; }

    /// <summary>Input packets read this tick, against <see cref="InputRules.MaxInputPacketsPerTick"/>.</summary>
    public int InputPacketsThisTick { get; set; }

    /// <summary>Newest input tick received, capped at the accepted lead; null before the first input.</summary>
    public long? NewestInputTick { get; set; }

    /// <summary>The server's own guess of how far behind this client draws others, in ticks.</summary>
    public double ViewDelayEstimateTicks { get; set; }

    /// <summary>
    /// The spawn this player last came in at, never picked twice in a row (<see cref="SpawnPicker"/>).
    /// </summary>
    public int LastSpawn { get; set; } = SpawnPicker.NoSpawn;

    public int Kills { get; set; }

    public int Deaths { get; set; }

    public int Assists { get; set; }

    /// <summary>Slots that hurt this player in the current life (<see cref="Scoring"/>).</summary>
    public int DamagedBy { get; set; }

    /// <summary>Real time when <see cref="NewestInputTick"/> arrived.</summary>
    public double NewestInputArrivedSeconds { get; set; }

    /// <summary>Network round trip: from sending a snapshot until an input acks it, less the client's hold.</summary>
    public SmoothedPing Ping;

    /// <summary>The ping everyone was last told, in milliseconds.</summary>
    public int SentPingMilliseconds { get; set; }

    public int PingMilliseconds => (int)Math.Round(Ping.Value);

    /// <summary>
    /// Shots fired since the weapon in hand was picked up or spawned with: the server's own count, never sent,
    /// for <see cref="Combat.Explosions.GunExplosion.MayExplode"/>.
    /// </summary>
    public int ShotsWithWeapon { get; set; }

    /// <summary>The same for the holstered weapon, swapped in with it.</summary>
    public int ShotsWithHolstered { get; set; }

    /// <summary>The holstered weapon was taken in hand: the counts go with their weapons.</summary>
    public void SwapWeapons()
    {
        (ShotsWithWeapon, ShotsWithHolstered) = (ShotsWithHolstered, ShotsWithWeapon);
    }

    /// <summary>
    /// <paramref name="player"/> picked a weapon up, holding <paramref name="heldBefore"/> before: the new one starts
    /// from none, the one sent to the holster keeps its count, a holster emptied forgets it.
    /// </summary>
    public void PickedUp(in PlayerState player, WeaponId heldBefore)
    {
        ShotsWithHolstered = !player.HasHolstered ? 0
            : player.HolsteredWeapon == heldBefore ? ShotsWithWeapon
            : ShotsWithHolstered;
        ShotsWithWeapon = 0;
    }

    /// <summary>A weapon picked up on touch went to the empty holster: it starts from none.</summary>
    public void Holstered()
    {
        ShotsWithHolstered = 0;
    }

    public void Start(int peerId, string name, int deathVoice, int color)
    {
        IsPlaying = true;
        PeerId = peerId;
        Name = name;
        DeathVoice = deathVoice;
        Color = color;
        Inputs.Clear();
        LastInput = default;
        NewestInputTick = null;
        ViewDelayEstimateTicks = 0;
        LastSpawn = SpawnPicker.NoSpawn;
        Kills = 0;
        Deaths = 0;
        Assists = 0;
        DamagedBy = 0;
        ShotsWithWeapon = 0;
        ShotsWithHolstered = 0;
        Ping.Clear();
        SentPingMilliseconds = 0;
    }

    public void Stop()
    {
        IsPlaying = false;
    }
}
