using Game.Simulation;
using Game.Simulation.Poses;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class PlayerInterpolationTests
{
    [Test]
    public void ThePhaseOfOneClipBlendsTheShortWayRoundTheLoop()
    {
        var from = State(new PlayerPose { Clip = PoseClip.Run, Phase = 65000 });
        var to = State(new PlayerPose { Clip = PoseClip.Run, Phase = 1000 });

        var halfway = PlayerInterpolation.Lerp(from, to, 0.5f);

        Assert.That(halfway.Pose.Phase, Is.EqualTo((65000 + (1000 + 65536 - 65000) / 2) % 65536));
    }

    [Test]
    public void ANewClipIsTakenAsItIs()
    {
        var from = State(new PlayerPose { Clip = PoseClip.Idle, Phase = 30000 });
        var to = State(new PlayerPose
        {
            Clip = PoseClip.Run,
            Phase = 512,
            FromClip = PoseClip.Idle,
            FromPhase = 30000,
            BlendTicks = 19,
        });

        Assert.That(PlayerInterpolation.Lerp(from, to, 0.5f).Pose, Is.EqualTo(to.Pose));
    }

    [Test]
    public void TheBlendBetweenClipsBlendsToo()
    {
        var from = State(new PlayerPose
        {
            Clip = PoseClip.Run,
            Phase = 512,
            FromClip = PoseClip.Idle,
            FromPhase = 300,
            BlendTicks = 10,
        });
        var to = from;
        var pose = to.Pose;
        pose.Phase = 1536;
        pose.BlendTicks = 8;
        to.Pose = pose;

        var halfway = PlayerInterpolation.Lerp(from, to, 0.5f).Pose;

        Assert.That(halfway.Phase, Is.EqualTo(1024));
        Assert.That(halfway.BlendTicks, Is.EqualTo(9));
    }

    private static PlayerState State(PlayerPose pose) => new() { Pose = pose };
}
