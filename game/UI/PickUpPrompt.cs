using Game.Combat.Weapons;

using Godot;

namespace Game.UI;

/// <summary>
/// The offer of a weapon in reach, under the crosshair: a dark card with the use key on a key cap, "Pick up" over the
/// weapon's name, and its icon. Changes only when the weapon does, so a steady frame allocates nothing.
/// </summary>
public partial class PickUpPrompt : PanelContainer
{
    private const int KeySize = 30;
    private const int IconScale = 2;
    private const float BelowCrosshair = 70f;
    private static readonly Color CardColor = new(0f, 0f, 0f, 0.6f);
    private static readonly Color CaptionColor = new(1f, 1f, 1f, 0.6f);

    private readonly Label _name = Ui.Label(string.Empty, 20);
    private readonly TextureRect _icon = new()
    {
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(WeaponIcons.Width, WeaponIcons.Height) * IconScale,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
    };

    private WeaponId? _shown;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        AddThemeStyleboxOverride("panel", Card(CardColor, borderColor: null, radius: 8, padding: 10));
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        AddChild(row);
        row.AddChild(KeyCap());
        var text = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        text.AddThemeConstantOverride("separation", -2);
        var caption = Ui.Label(Texts.PickUp, 13);
        caption.Modulate = CaptionColor;
        text.AddChild(caption);
        text.AddChild(_name);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);
        row.AddChild(_icon);

        // Centered on the screen's middle column, growing both ways as the name changes, under the crosshair.
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.End;
        OffsetTop = BelowCrosshair;
        OffsetBottom = BelowCrosshair;
    }

    /// <summary>Offers <paramref name="weapon"/>; hidden when null.</summary>
    public void Offer(WeaponId? weapon)
    {
        if (weapon == _shown)
        {
            return;
        }

        _shown = weapon;
        Visible = weapon != null;
        if (weapon is { } id)
        {
            _name.Text = WeaponCatalog.Of(id).Name;
            _icon.Texture = WeaponIcons.Of(id);
        }
    }

    private static PanelContainer KeyCap()
    {
        var cap = new PanelContainer
        {
            CustomMinimumSize = new Vector2(KeySize, KeySize),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        cap.AddThemeStyleboxOverride("panel", Card(new Color(1f, 1f, 1f, 0.12f), Colors.White, radius: 5, padding: 2));
        var key = Ui.Label(Texts.UseKey, 18);
        key.HorizontalAlignment = HorizontalAlignment.Center;
        key.VerticalAlignment = VerticalAlignment.Center;
        cap.AddChild(key);
        return cap;
    }

    private static StyleBoxFlat Card(Color color, Color? borderColor, int radius, int padding)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(padding);
        if (borderColor is { } border)
        {
            box.BorderColor = border;
            box.SetBorderWidthAll(2);
        }

        return box;
    }
}
