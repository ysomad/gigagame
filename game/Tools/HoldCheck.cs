using Game.Assets;
using Game.Client.FirstPerson;
using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks every gun's hold bench (<see cref="WeaponHold"/>): it is there, with the hands and, on a long gun, the left
/// hand and the chest carry; and the hands are drawn where it puts them, on the first-person arms and on other
/// players carrying a long gun. Run with <c>godot-mono --headless --path game -- --hold-check</c>; exits 1 on failure.
/// </summary>
public partial class HoldCheck : Node3D
{
    /// <summary>Hands farther than this from where the hold puts them, in meters, fail.</summary>
    private const float Tolerance = 0.01f;

    /// <summary>Frames per gun for it to be drawn and settle: longer than any draw at 60 frames a second.</summary>
    private const int SettleFrames = 90;

    private const float FrameSeconds = 1f / 60f;

    private readonly List<string> _failures = new();
    private CharacterModel _character = null!;
    private WeaponId _id;
    private float _rightCarryError;
    private float _leftCarryError;

    public override async void _Ready()
    {
        var camera = new Camera3D();
        AddChild(camera);
        var viewmodel = GD.Load<PackedScene>(Viewmodel.Scene).Instantiate<Viewmodel>();
        camera.AddChild(viewmodel);
        var character = new CharacterModel(Colors.White, BodyId.Male);
        _character = character;
        AddChild(character);
        if (character.Skeleton != null)
        {
            character.Skeleton.SkeletonUpdated += MeasureCarry;
        }

        foreach (var id in Enum.GetValues<WeaponId>())
        {
            _id = id;
            var hold = WeaponHold.Of(id);
            if (!CheckBench(id, hold))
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

            Expect(viewmodel.GripError(), id + ": first-person hands");
            if (Weapon.Of(id).Stock != null)
            {
                Expect(_rightCarryError, id + ": carried, right hand");
                Expect(_leftCarryError, id + ": carried, left hand");
            }
        }

        foreach (var failure in _failures)
        {
            GD.PrintErr(failure);
        }

        GD.Print(_failures.Count == 0 ? "hold check passed" : "hold check FAILED: " + _failures.Count + " problems");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private bool CheckBench(WeaponId id, WeaponHold hold)
    {
        if (!hold.Found)
        {
            _failures.Add(id + ": no hold bench with RightHand and FirstPerson at " + ModelPaths.Hold(id));
            return false;
        }

        if (Weapon.Of(id).Stock != null && (hold.LeftHand == null || hold.Carry == null))
        {
            _failures.Add(id + ": a long gun's bench needs LeftHand and Side/Chest/Carry");
            return false;
        }

        return true;
    }

    /// <summary>
    /// A long gun on another player's chest: how far both hands are from where the hold puts them on it, read as the
    /// skeleton updates, the only time the reached pose can be read.
    /// </summary>
    private void MeasureCarry()
    {
        var hold = WeaponHold.Of(_id);
        var stock = Weapon.Of(_id).Stock;
        if (stock == null || hold.Carry is not { } carry || hold.LeftHand is not { } left
            || _character.Skeleton is not { } skeleton)
        {
            return;
        }

        var chest = WeaponHold.Unscaled(skeleton.GlobalTransform
            * skeleton.GetBoneGlobalPose(skeleton.FindBone(ModelPaths.UpperChestBone)));
        var gun = chest * carry * new Transform3D(Basis.Identity, -stock.Value);
        _rightCarryError = HandError(skeleton, ModelPaths.HandBone, gun * hold.RightHand);
        _leftCarryError = HandError(skeleton, ModelPaths.LeftHandBone, gun * left);
    }

    private static float HandError(Skeleton3D skeleton, string bone, Transform3D wanted) =>
        (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(skeleton.FindBone(bone)).Origin)
        .DistanceTo(wanted.Origin);

    private void Expect(float error, string what)
    {
        if (error > Tolerance)
        {
            _failures.Add(what + " are off by " + error.ToString("0.000") + " m");
        }
    }
}
