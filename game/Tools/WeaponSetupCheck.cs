using System;
using System.Collections.Generic;

using Game.Assets;
using Game.Characters;
using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks every gun's viewmodel and worldmodel (<see cref="ViewmodelSetup"/>, <see cref="WorldmodelSetup"/>): both
/// scenes are there with the nodes the game reads, a gun with a stock has a left hand in both, the hands are drawn
/// where they put them in first person and on other players, the gun is drawn at real size in both, and scoped its
/// sights sit on the screen's center.
/// Run with <c>godot-mono --headless --path game -- --weapon-setup-check</c>; exits 1 on failure.
/// </summary>
public partial class WeaponSetupCheck : Node3D
{
    /// <summary>Hands farther than this from where the viewmodel and worldmodel put them, in meters, fail.</summary>
    private const float Tolerance = 0.01f;

    /// <summary>Scoped sights farther than this from the view axis, in meters, fail.</summary>
    private const float SightTolerance = 0.0005f;

    /// <summary>Frames per gun for it to be drawn and settle: longer than any draw at 60 frames a second.</summary>
    private const int SettleFrames = 90;

    private const float FrameSeconds = 1f / 60f;

    private static readonly string[] EyeMarkers =
    [
        ViewmodelSetup.AimMarker, ViewmodelSetup.RightShoulderMarker, ViewmodelSetup.LeftShoulderMarker,
        ViewmodelSetup.RightElbowMarker, ViewmodelSetup.LeftElbowMarker,
    ];

    private readonly List<string> _failures = [];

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
            ExpectSightsCentered(camera, viewmodel, state, id);
            Expect(character.GripError, id + ": other players' hands");
            ExpectRealSize(viewmodel.WeaponModel, id + ": first-person gun");
            ExpectRealSize(character.HeldWeapon, id + ": other players' gun");
        }

        foreach (var failure in _failures)
        {
            GD.PrintErr(failure);
        }

        GD.Print(_failures.Count == 0
            ? "weapon setup check passed"
            : "weapon setup check FAILED: " + _failures.Count + " problems");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    /// <summary>Scoped and settled, the rear and front sights sit on the screen's center.</summary>
    private void ExpectSightsCentered(Camera3D camera, Viewmodel viewmodel, PlayerState state, WeaponId id)
    {
        if (WeaponCatalog.Of(id).Optic == WeaponOptic.None)
        {
            return;
        }

        viewmodel.Show(state, 0, true, Vector2.Zero, 1f, Colors.White, FrameSeconds);
        var weapon = Weapon.Of(id);
        var toView = camera.GlobalTransform.AffineInverse() * viewmodel.WeaponModel.GlobalTransform;
        ExpectOnAxis(toView * weapon.RearSight, id + ": scoped rear sight");
        ExpectOnAxis(toView * weapon.FrontSight, id + ": scoped front sight");
    }

    private void ExpectOnAxis(Vector3 point, string what)
    {
        var off = new Vector2(point.X, point.Y).Length();
        if (off > SightTolerance)
        {
            _failures.Add(what + " is off the screen's center by " + off.ToString("0.0000") + " m");
        }
    }

    private bool CheckScene(WeaponId id)
    {
        ViewmodelSetup viewmodel;
        WorldmodelSetup worldmodel;
        try
        {
            viewmodel = ViewmodelSetup.Template(id);
            worldmodel = WorldmodelSetup.Template(id);
        }
        catch (Exception exception)
        {
            _failures.Add(id + ": " + exception.Message);
            return false;
        }

        var ok = true;
        foreach (var marker in EyeMarkers)
        {
            if (viewmodel.Eye.GetNodeOrNull(marker) == null)
            {
                _failures.Add(id + ": no viewmodel " + ViewmodelSetup.FirstPersonNode + "/" + marker);
                ok = false;
            }
        }

        if (Weapon.Of(id).Stock != null && (viewmodel.LeftHand == null || worldmodel.LeftHand == null))
        {
            _failures.Add(
                id + ": a gun with a stock needs " + ViewmodelSetup.LeftHandMarker + " in viewmodel and worldmodel");
            ok = false;
        }

        if (viewmodel.Grip == null || worldmodel.Grip == null)
        {
            _failures.Add(id + ": no " + ViewmodelSetup.GripAnimation + " or " + ViewmodelSetup.WorldmodelGripAnimation
                + " animation in " + ModelPaths.Grip(id));
            ok = false;
        }

        return ok;
    }

    /// <summary>
    /// The gun drawn at the size of its file, the same in both views: never scaled by a bone or a node.
    /// </summary>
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
