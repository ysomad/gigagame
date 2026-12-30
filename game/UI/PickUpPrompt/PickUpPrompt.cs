using Game.Combat.Weapons;
using Game.Settings;

using Godot;

namespace Game.UI;

/// <summary>
/// The offer of a weapon in reach, under the crosshair: a dark card with the use key on a key cap, "Pick up" over the
/// weapon's name, and its icon. Changes only when the weapon does, so a steady frame allocates nothing.
/// </summary>
public partial class PickUpPrompt : PanelContainer
{
    private const int IconScale = 2;

    private Label _name = null!;
    private TextureRect _icon = null!;
    private WeaponId? _shown;

    public override void _Ready()
    {
        _name = GetNode<Label>("%Name");
        _icon = GetNode<TextureRect>("%Icon");
        _icon.CustomMinimumSize = new Vector2(WeaponIcons.Width, WeaponIcons.Height) * IconScale;
        GetNode<Label>("%Key").Text = InputActions.KeyLabel(InputActions.Use);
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
}
