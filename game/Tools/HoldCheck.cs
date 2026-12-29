using Game.Assets;
using Game.Assets.Holds;
using Game.Client.FirstPerson;
using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks every gun's hold (<see cref="WeaponHold"/>): its scene is there with the nodes the game reads (missing
/// third-person ones throw), a gun with a stock has a left hand in both views, the hands are drawn where it puts them
/// in first person and on other players, and the gun is drawn at real size in both.
/// Run with <c>godot-mono --headless --path game -- --hold-check</c>; exits 1 on failure.
/// </summary>
public partial class HoldCheck : Node3D
{
    /// <summary>Hands farther than this from where the hold puts them, in meters, fail.</summary>
    private const float Tolerance = 0.01f;

    /// <summary>Frames per gun for it to be drawn and settle: longer than any draw at 60 frames a second.</summary>
    private const int SettleFrames = 90;

    private const float FrameSeconds = 1f / 60f;

    private static readonly string[] EyeMarkers =
    {
        WeaponHold.AimMarker, WeaponHold.RightShoulderMarker, WeaponHold.LeftShoulderMarker,
        WeaponHold.RightElbowMarker, WeaponHold.LeftElbowMarker,
    };

    private readonly List<string> _failures = new();

    public override async void _Ready()
    {
        var camera = new Camera3D();
        AddChild(camera);
        var viewmodel = new Viewmodel();
        camera.AddChild(viewmodel);
        var character = new CharacterModel(Colors.White, BodyId.Male);
        AddChild(character);
        foreach (var id in Enum.GetValues<WeaponId>())
        {
            if (!CheckScene(id))
            {
                continue;
            }

            var state = new PlayerState { Weapon = id };
            for (var frame = 0; frame < SettleFrames; frame++)
            {
                viewmodel.Show(state, 0, true, Vector2.Zero, 0f, Colors.White, FrameSeconds);
                character.ShowWeapon(id, true);
                character.ShowPose(new PlayerPose());
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            Expect(viewmodel.GripError, id + ": first-person hands");
            Expect(character.GripError, id + ": other players' hands");
            ExpectRealSize(viewmodel.WeaponModel, id + ": first-person gun");
            ExpectRealSize(character.HeldWeapon, id + ": other players' gun");
        }

        foreach (var failure in _failures)
        {
            GD.PrintErr(failure);
        }

        GD.Print(_failures.Count == 0 ? "hold check passed" : "hold check FAILED: " + _failures.Count + " problems");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private bool CheckScene(WeaponId id)
    {
        WeaponHold hold;
        try
        {
            hold = WeaponHold.Template(id);
        }
        catch (Exception exception)
        {
            _failures.Add(id + ": " + exception.Message);
            return false;
        }

        var ok = true;
        foreach (var marker in EyeMarkers)
        {
            if (hold.Eye.GetNodeOrNull(marker) == null)
            {
                _failures.Add(id + ": no " + WeaponHold.FirstPersonNode + "/" + marker);
                ok = false;
            }
        }

        if (Weapon.Of(id).Stock != null && (hold.LeftHand == null || hold.ThirdPersonLeftHand == null))
        {
            _failures.Add(id + ": a gun with a stock needs " + WeaponHold.LeftHandMarker + " in both views");
            ok = false;
        }

        if (hold.Grip == null || hold.ThirdPersonGrip == null)
        {
            _failures.Add(id + ": no " + WeaponHold.GripAnimation + " or " + WeaponHold.ThirdPersonGripAnimation
                + " animation in " + WeaponHold.HandPoseNode);
            ok = false;
        }

        return ok;
    }

    /// <summary>The gun drawn at the size of its file, the same in both views: never scaled by a bone or a node.</summary>
    private void ExpectRealSize(Node3D? gun, string what)
    {
        if (gun == null)
        {
            _failures.Add(what + " is not drawn");
            return;
        }

        var scale = gun.GlobalBasis.Scale;
        if (!scale.IsEqualApprox(Vector3.One))
        {
            _failures.Add(what + " is drawn at scale " + scale);
        }
    }

    private void Expect(float error, string what)
    {
        if (error > Tolerance)
        {
            _failures.Add(what + " is off by " + error.ToString("0.000") + " m");
        }
    }
}
