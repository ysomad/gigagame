using Game.Combat.Weapons;
using Game.Simulation;

using Godot;

namespace Game.UI;

/// <summary>
/// Health, the slide cooldown bar, the weapons carried and the skill (<see cref="WeaponPanel"/>), ammo, the respawn
/// countdown, the kill feed, and frames per second and ping when the player turns them on. Text changes only when a
/// value does, so a steady frame allocates nothing; the counters change at most a few times a second, so they stay
/// readable.
/// </summary>
public partial class Hud : Control
{
    private const float StatsSeconds = 0.25f;
    private const string ScenePath = "res://UI/Hud/Hud.tscn";

    private Label _health = null!;
    private Label _ammo = null!;
    private Label _respawn = null!;
    private PickUpPrompt _pickUp = null!;
    private Label _fps = null!;
    private Label _network = null!;
    private ProgressBar _slideBar = null!;
    private KillFeed _killFeed = null!;
    private WeaponPanel _weapons = null!;
    private int _shownHealth = -1;
    private int _shownAmmo = -1;
    private bool _shownReloading;
    private WeaponId? _shownWeapon;
    private int _shownRespawn = -1;
    private float _shownSlideCooldown;
    private int _shownFps = -1;
    private int _shownPing = -1;
    private int _shownLoss = -1;
    private float _statsLeft;

    public static Hud Create() => GD.Load<PackedScene>(ScenePath).Instantiate<Hud>();

    public override void _Ready()
    {
        _health = GetNode<Label>("%Health");
        _ammo = GetNode<Label>("%Ammo");
        _respawn = GetNode<Label>("%Respawn");
        _pickUp = GetNode<PickUpPrompt>("%PickUp");
        _fps = GetNode<Label>("%Fps");
        _network = GetNode<Label>("%Network");
        _slideBar = GetNode<ProgressBar>("%SlideBar");
        _killFeed = GetNode<KillFeed>("%KillFeed");
        _weapons = GetNode<WeaponPanel>("%Weapons");
    }

    /// <summary>The prompt to pick up <paramref name="weapon"/>; none when null.</summary>
    public void ShowPickUp(WeaponId? weapon) => _pickUp.Offer(weapon);

    /// <summary>
    /// <paramref name="respawnSeconds"/> is 0 while alive; <paramref name="slideCooldownLeft"/> is the share of the
    /// slide cooldown still to wait, 0 when a slide can start.
    /// </summary>
    public void Show(in PlayerState own, long tick, int respawnSeconds, float slideCooldownLeft)
    {
        ShowSlideCooldown(own.IsAlive ? slideCooldownLeft : 0f);
        _weapons.Show(own, tick);
        if (own.Health != _shownHealth)
        {
            _shownHealth = own.Health;
            _health.Text = Texts.Health(own.Health);
        }

        if (own.Weapon != _shownWeapon)
        {
            _shownWeapon = own.Weapon;
            _shownAmmo = -1;
        }

        if (own.Ammo != _shownAmmo || own.IsReloading != _shownReloading)
        {
            _shownAmmo = own.Ammo;
            _shownReloading = own.IsReloading;
            var magazine = WeaponCatalog.Stats(own.Weapon).Magazine;
            _ammo.Text = own.IsReloading ? Texts.Reloading : Texts.Ammo(own.Ammo, magazine);
        }

        if (respawnSeconds != _shownRespawn)
        {
            _shownRespawn = respawnSeconds;
            _respawn.Text = respawnSeconds > 0 ? Texts.RespawnIn(respawnSeconds) : string.Empty;
        }
    }

    /// <summary>
    /// Frames per second, and ping with snapshot loss, small in the top left corner, each only while its setting
    /// is on.
    /// </summary>
    public void ShowStats(bool showFps, bool showPing, double pingMilliseconds, double lossPercent, double delta)
    {
        _fps.Visible = showFps;
        _network.Visible = showPing;
        _statsLeft -= (float)delta;
        if (_statsLeft > 0f)
        {
            return;
        }

        _statsLeft = StatsSeconds;
        var fps = (int)Engine.GetFramesPerSecond();
        if (showFps && fps != _shownFps)
        {
            _shownFps = fps;
            _fps.Text = Texts.Fps(fps);
        }

        var ping = (int)Mathf.Round(pingMilliseconds);
        var loss = (int)Mathf.Round(lossPercent);
        if (showPing && (ping != _shownPing || loss != _shownLoss))
        {
            _shownPing = ping;
            _shownLoss = loss;
            _network.Text = Texts.Network(ping, loss);
        }
    }

    /// <summary>A kill to the feed, top right; <paramref name="killer"/> is not shown for a self kill.</summary>
    public void AddKill(
        in KillFeedEntry entry, string killer, Color killerColor, string victim, Color victimColor) =>
        _killFeed.Add(entry, killer, killerColor, victim, victimColor);

    /// <summary>The bar shows only while the cooldown runs and fills back up as it does.</summary>
    private void ShowSlideCooldown(float left)
    {
        if (left == _shownSlideCooldown)
        {
            return;
        }

        _shownSlideCooldown = left;
        _slideBar.Visible = left > 0f;
        _slideBar.Value = 1f - left;
    }
}
