using Game.Assets;
using Game.Simulation;

using Godot;

namespace Game.Characters;

/// <summary>
/// The root of the hitbox rig (<see cref="ModelPaths.HitboxRig"/>): the <see cref="Hitbox"/> capsules on the bones of
/// <see cref="ModelPaths.HitboxBody"/>'s character. In the editor it can show another <see cref="Body"/> in its place,
/// to see how the capsules sit on it: they stay on the saved character's bones, as the game hits every body with
/// them, and only its drawing is swapped. What it adds is never saved; the game never runs this.
/// </summary>
[Tool]
public partial class HitboxRig : Node3D
{
    /// <summary>The saved character the capsules hang on, read by <see cref="PoseBaker"/>.</summary>
    public const string CharacterNode = "Character";

    private bool _built;
    private BodyId _builtBody;

    /// <summary>The body drawn under the capsules.</summary>
    [Export]
    public BodyId Body { get; set; } = ModelPaths.HitboxBody;

    /// <summary>Editor only: the drawn body follows the inspector.</summary>
    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() && (!_built || Body != _builtBody))
        {
            Build();
        }
    }

    /// <summary>The saved character is shown before a save, so the scene keeps it visible, and hidden again after.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationEditorPreSave)
        {
            ShowSaved(true);
        }
        else if (what == NotificationEditorPostSave)
        {
            ShowSaved(Body == ModelPaths.HitboxBody);
        }
    }

    /// <summary>
    /// Run from <see cref="_Process"/> rather than <c>_Ready</c>: a rebuild of the C# code in the open editor drops this
    /// script's fields but keeps the nodes it added, so the stale preview is freed first.
    /// </summary>
    private void Build()
    {
        _built = true;
        _builtBody = Body;
        ModelLoader.FreeUnsaved(this);
        var saved = Body == ModelPaths.HitboxBody;
        ShowSaved(saved);
        if (saved || GetNodeOrNull<Node3D>(CharacterNode) is not { } character)
        {
            return;
        }

        var path = ModelPaths.Character(Body);
        if (ModelLoader.TryLoad(path) is not { } model)
        {
            GD.PushWarning("No model for ", Body, ": ", path);
            ShowSaved(true);
            return;
        }

        model.Name = Body.ToString();
        model.Transform = character.Transform;
        AddChild(model);
        ModelLoader.HideBones(ModelLoader.FindSkeleton(model));
    }

    private void ShowSaved(bool shown)
    {
        if (GetNodeOrNull<Node3D>(CharacterNode) is { } character)
        {
            character.Visible = shown;
        }
    }
}
