using Game.Combat;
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
    private const float KillFeedTop = 16f;
    private static readonly Vector2 SlideBarSize = new(120, 6);
    private static readonly Vector2 SlideBarOffset = new(24, -72);
    private static readonly Color SlideBarBack = new(0f, 0f, 0f, 0.5f);
    private static readonly Color SlideBarFill = new(1f, 1f, 1f, 0.85f);

    private readonly Label _health = Ui.Label(string.Empty, 28);
    private readonly Label _ammo = Ui.Label(string.Empty, 28);
    private readonly Label _respawn = Ui.Label(string.Empty, 36);
    private readonly PickUpPrompt _pickUp = new();
    private const int StatsFontSize = 10;
    private const float Margin = 24f;
    private const float WeaponsBottom = -60f;

    private readonly Label _fps = Ui.Label(string.Empty, StatsFontSize);
    private readonly Label _network = Ui.Label(string.Empty, StatsFontSize);
    private readonly ColorRect _slideBar = new() { Color = SlideBarBack, Size = SlideBarSize, Visible = false };
    private readonly ColorRect _slideFill = new() { Color = SlideBarFill, Size = SlideBarSize };
    private readonly KillFeed _killFeed = new();
    private readonly WeaponPanel _weapons = new();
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

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Place(_health, LayoutPreset.BottomLeft, new Vector2(Margin, -56));
        PlaceSlideBar();
        PlaceWeapons();
        PlaceRight(_ammo, LayoutPreset.BottomRight, -56);
        Place(_respawn, LayoutPreset.Center, new Vector2(-120, 60));
        AddChild(_pickUp);
        Place(_fps, LayoutPreset.TopLeft, new Vector2(6, 4));
        Place(_network, LayoutPreset.TopLeft, new Vector2(6, 16));
        PlaceKillFeed();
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
        _slideFill.Size = new Vector2(SlideBarSize.X * (1f - left), SlideBarSize.Y);
    }

    /// <summary>Its right edge <see cref="Margin"/> from the screen's right side; rows grow to the left.</summary>
    private void PlaceKillFeed()
    {
        _killFeed.SetAnchorsPreset(LayoutPreset.TopRight);
        _killFeed.OffsetLeft = -Margin;
        _killFeed.OffsetRight = -Margin;
        _killFeed.OffsetTop = KillFeedTop;
        _killFeed.OffsetBottom = KillFeedTop;
        AddChild(_killFeed);
    }

    /// <summary>Right edge <see cref="Margin"/> from the screen's right side, its bottom just above the ammo.</summary>
    private void PlaceWeapons()
    {
        _weapons.SetAnchorsPreset(LayoutPreset.BottomRight);
        _weapons.GrowHorizontal = GrowDirection.Begin;
        _weapons.GrowVertical = GrowDirection.Begin;
        _weapons.OffsetLeft = -Margin;
        _weapons.OffsetRight = -Margin;
        _weapons.OffsetTop = WeaponsBottom;
        _weapons.OffsetBottom = WeaponsBottom;
        AddChild(_weapons);
    }

    private void PlaceSlideBar()
    {
        _slideBar.SetAnchorsPreset(LayoutPreset.BottomLeft);
        _slideBar.Position += SlideBarOffset;
        _slideBar.MouseFilter = MouseFilterEnum.Ignore;
        _slideFill.MouseFilter = MouseFilterEnum.Ignore;
        _slideBar.AddChild(_slideFill);
        AddChild(_slideBar);
    }

    /// <summary>
    /// A label whose right edge sits <see cref="Margin"/> from the screen's right side, at <paramref name="top"/>
    /// from the <paramref name="anchor"/>'s top or bottom; longer text grows to the left.
    /// </summary>
    private void PlaceRight(Label label, LayoutPreset anchor, float top)
    {
        label.SetAnchorsPreset(anchor);
        label.GrowHorizontal = GrowDirection.Begin;
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.OffsetLeft = -Margin;
        label.OffsetRight = -Margin;
        label.OffsetTop = top;
        label.OffsetBottom = top;
        label.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(label);
    }

    private void Place(Label label, LayoutPreset anchor, Vector2 offset)
    {
        label.SetAnchorsPreset(anchor);
        label.Position += offset;
        label.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(label);
    }
}
