using Game.Assets;
using Game.Combat.Weapons;
using Game.Simulation;

using Godot;

namespace Game.Characters;

/// <summary>
/// Both own arms in first person: the own body's character (<see cref="Body"/>) loaded once per arm and cut at load to
/// the triangles that arm moves, so no body or head comes into view. Each shoulder sits on the held gun's shoulder
/// node, each wrist on its hand node, the elbow bending toward its elbow node (<see cref="ArmRig"/>), the fingers in
/// the gun's grip (<see cref="HandPoseModifier"/>): all placed in the gun's viewmodel
/// (<see cref="ViewmodelSetup"/>), so a node dragged there moves the arm in the editor as in the game. Real size, in
/// the player's own color. Lives in the eye's space, the space of the shoulder and elbow nodes. A shoulder out of reach
/// of its hand comes forward, but not into view at the weapon's field of view (<see cref="KeepCutOutOfView"/>): the
/// arm runs off the screen's edge.
/// </summary>
[Tool]
public partial class ViewmodelArms : Node3D
{
    /// <summary>
    /// How far below the view's bottom edge a shoulder stays, in meters: the arm's thickness around its cut end, so
    /// none of it shows.
    /// </summary>
    public const float CutMargin = 0.1f;

    private readonly Arm _right = new(left: false);
    private readonly Arm _left = new(left: true);

    /// <summary>The body whose arms these are; set before they enter the tree.</summary>
    public BodyId Body { get; set; }

    /// <summary>How far, in meters, the hands were drawn last from their hand nodes: for checks.</summary>
    public float GripError => Mathf.Max(_right.Error, _left.Model?.Visible == true ? _left.Error : 0f);

    public override void _Ready()
    {
        _right.Load(this, Body);
        _left.Load(this, Body);
    }

    /// <summary>
    /// The arms on <paramref name="setup"/>'s gun, the shoulders and elbows as <paramref name="eye"/>'s nodes place
    /// them; <paramref name="eye"/> is in this node's space. Called when the held gun changes.
    /// </summary>
    public void Hold(ViewmodelSetup setup, Node3D eye)
    {
        _right.Hold(
            setup.RightHand, eye, ViewmodelSetup.RightShoulderMarker, ViewmodelSetup.RightElbowMarker, setup.Grip);
        _left.Hold(setup.LeftHand, eye, ViewmodelSetup.LeftShoulderMarker, ViewmodelSetup.LeftElbowMarker, setup.Grip);
    }

    /// <summary>Editor only: the grip again, as it is being keyed.</summary>
    public void Pose(Animation? grip)
    {
        _right.Fingers.Use(grip);
        _left.Fingers.Use(grip);
    }

    /// <summary>Editor only: each shoulder follows its node as it is dragged.</summary>
    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint())
        {
            Follow();
        }
    }

    /// <summary>
    /// Each shoulder at its node or, when the hand is out of reach from there, slid straight ahead until it is not:
    /// after the gun moved this frame.
    /// </summary>
    public void Follow()
    {
        _right.FollowShoulder();
        _left.FollowShoulder();
    }

    public void Paint(Color body)
    {
        _right.Paint(body);
        _left.Paint(body);
    }

    /// <summary>
    /// The view's bottom edge, meters down per meter ahead of the eye, at a vertical field of view of
    /// <paramref name="fov"/> degrees.
    /// </summary>
    public static float ViewSlope(float fov) => Mathf.Tan(Mathf.DegToRad(fov) * 0.5f);

    /// <summary>
    /// <paramref name="shoulder"/>, where the arm is cut, kept out of a view whose bottom edge falls
    /// <paramref name="slope"/> (<see cref="ViewSlope"/>), in the eye's space (looking -Z): as it is when below that
    /// edge by <see cref="CutMargin"/>, else on that plane, as near as it can be while the arm,
    /// <paramref name="reach"/> long, still reaches <paramref name="hand"/>. The hand comes first: when no point there
    /// reaches, straight below the hand at full reach, as low as it gets.
    /// </summary>
    public static Vector3 KeepCutOutOfView(Vector3 shoulder, Vector3 hand, float reach, float slope)
    {
        // The plane y = slope z - margin, its normal pointing into the view.
        var normal = new Vector3(0f, 1f, -slope).Normalized();
        var above = Above(shoulder, normal);
        if (above <= 0f)
        {
            return shoulder;
        }

        // The plane cuts the hand's reach in a disk; the shoulder goes to the disk's point nearest to it.
        var handAbove = Above(hand, normal);
        var radiusSquared = reach * reach - handAbove * handAbove;
        if (radiusSquared <= 0f)
        {
            return hand - normal * reach;
        }

        var onPlane = shoulder - normal * above;
        var center = hand - normal * handAbove;
        var fromCenter = onPlane - center;
        var radius = Mathf.Sqrt(radiusSquared);
        return fromCenter.LengthSquared() <= radiusSquared
            ? onPlane
            : center + fromCenter * (radius / fromCenter.Length());
    }

    /// <summary>How far <paramref name="point"/> is above the view's bottom plane, less the margin.</summary>
    private static float Above(Vector3 point, Vector3 normal) =>
        (point - new Vector3(0f, -CutMargin, 0f)).Dot(normal);


    /// <summary>One arm: its own copy of the body, cut down to the arm.</summary>
    private sealed class Arm
    {
        private readonly bool _left;
        private Skeleton3D? _skeleton;
        private ArmRig? _rig;
        private Node3D? _shoulder;
        private Node3D? _hand;
        private int _handBone = -1;
        private Node3D? _arms;
        private float _reach;

        /// <summary>The shoulder joint seen from the model's origin, in the arms' space.</summary>
        private Vector3 _shoulderFromOrigin;

        public Arm(bool left) => _left = left;

        public Node3D? Model { get; private set; }

        public HandPoseModifier Fingers { get; } = new();

        public float Error { get; private set; }

        public void Load(Node3D arms, BodyId body)
        {
            var model = ModelLoader.TryLoad(ModelPaths.Character(body));
            if (model == null || ModelLoader.FindSkeleton(model) is not { } skeleton)
            {
                return;
            }

            var pivot = ModelLoader.Turned(model, new Vector3(0f, Mathf.Pi, 0f));
            arms.AddChild(pivot);
            var upperArm = skeleton.FindBone(_left ? ModelPaths.LeftUpperArmBone : ModelPaths.UpperArmBone);
            _handBone = skeleton.FindBone(_left ? ModelPaths.LeftHandBone : ModelPaths.HandBone);
            if (upperArm < 0 || _handBone < 0)
            {
                pivot.QueueFree();
                return;
            }

            MeshCut.Keep(model, skeleton, MeshCut.BoneWithChildren(skeleton, upperArm), keepInside: true);
            _reach = ArmRig.Reach(skeleton, skeleton.GetBoneName(upperArm), skeleton.GetBoneName(_handBone));
            var shoulder = skeleton.GetBoneGlobalRest(upperArm).Origin;
            _shoulderFromOrigin = arms.ToLocal(skeleton.GlobalTransform * shoulder) - pivot.Position;
            _arms = arms;
            skeleton.AddChild(Fingers);
            _rig = _left ? ArmRig.Left(skeleton) : ArmRig.Right(skeleton);
            _skeleton = skeleton;
            // Only the game and the hold check read the error; a C# rebuild would leave the editor's link dead.
            if (!Engine.IsEditorHint())
            {
                skeleton.SkeletonUpdated += Measure;
            }

            Model = pivot;
        }

        public void Hold(Node3D? hand, Node3D eye, string shoulder, string elbow, Animation? grip)
        {
            if (Model == null || _rig == null)
            {
                return;
            }

            _hand = hand;
            _shoulder = eye.GetNodeOrNull<Node3D>(shoulder);
            var bend = eye.GetNodeOrNull<Node3D>(elbow);
            Model.Visible = hand != null && _shoulder != null && bend != null;
            _rig.Active = Model.Visible;
            if (hand != null && bend != null)
            {
                _rig.Aim(hand, bend);
            }

            Fingers.Use(grip);
            FollowShoulder();
        }

        public void FollowShoulder()
        {
            ModelLoader.HideBones(_skeleton);
            if (Model == null || _shoulder == null || _hand == null || _arms == null || !_hand.IsInsideTree())
            {
                return;
            }

            var shoulder = _shoulder.Position;
            var hand = _arms.ToLocal(_hand.GlobalPosition);
            var toHand = hand - shoulder;
            var across = toHand.X * toHand.X + toHand.Y * toHand.Y;
            if (toHand.LengthSquared() > _reach * _reach)
            {
                shoulder = across < _reach * _reach
                    ? shoulder with { Z = shoulder.Z + toHand.Z + Mathf.Sqrt(_reach * _reach - across) }
                    : shoulder + toHand - toHand.Normalized() * _reach;
            }

            var slope = ViewSlope(ViewmodelMaterial.Fov);
            Model.Position = KeepCutOutOfView(shoulder, hand, _reach, slope) - _shoulderFromOrigin;
        }

        public void Paint(Color body)
        {
            if (Model != null)
            {
                ModelLoader.PaintBody(Model, body);
            }
        }

        private void Measure()
        {
            if (_skeleton != null && _hand != null && _skeleton.IsInsideTree() && _hand.IsInsideTree())
            {
                var wrist = _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_handBone).Origin;
                Error = wrist.DistanceTo(_hand.GlobalPosition);
            }
        }
    }
}
