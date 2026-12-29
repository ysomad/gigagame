using Game.Client.FirstPerson;
using Game.Combat.Weapons;
using Game.Simulation;

using System;

using Godot;

namespace Game.Tools;

/// <summary>TEMP: saves a first-person frame per weapon, hip and scoped, into GIGA_VM_SHOTS.</summary>
public partial class ViewmodelShots : Node
{
    private readonly Camera3D _camera = new() { Fov = 90f, KeepAspect = Camera3D.KeepAspectEnum.Width, Near = 0.05f };
    private Viewmodel _viewmodel = null!;
    private string _folder = "";

    public override async void _Ready()
    {
        _folder = OS.GetEnvironment("GIGA_VM_SHOTS");
        GetWindow().Size = new Vector2I(1600, 900);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.55f, 0.6f, 0.65f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.6f, 0.6f, 0.6f),
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50f, 30f, 0f) });
        var floor = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(40f, 0.1f, 40f) } };
        floor.Position = new Vector3(0f, -1.7f, 0f);
        AddChild(floor);
        AddChild(_camera);
        _camera.Current = true;
        ViewmodelMaterial.SetFov(70f);
        _viewmodel = GD.Load<PackedScene>(Viewmodel.Scene).Instantiate<Viewmodel>();
        _camera.AddChild(_viewmodel);
        foreach (var weapon in Enum.GetValues<WeaponId>())
        {
            foreach (var scoped in new[] { false, true })
            {
                for (var frame = 0; frame < 90; frame++)
                {
                    var state = new PlayerState { Weapon = weapon };
                    _viewmodel.Show(state, 0, true, Vector2.Zero, scoped ? 1f : 0f, new Color(0.2f, 0.5f, 1f),
                        1f / 60f);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                }

                GetViewport().GetTexture().GetImage()
                    .SavePng(_folder + "/" + weapon + (scoped ? "_scoped" : "_hip") + ".png");
            }
        }

        GetTree().Quit();
    }
}
