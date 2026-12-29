using System;

namespace Game.Simulation.Poses;

/// <summary>
/// How a looped movement clip walks, measured once from its feet: the ground speed it was made for and the
/// times in the clip each foot touches down. Plays the clip at the player's speed and its footsteps on the
/// drawn contacts. A foot is down while it is in the lowest <see cref="DownShare"/> of its height range;
/// it touches down again only after rising past <see cref="UpShare"/>.
/// </summary>
public sealed class ClipStride
{
    /// <summary>Slowest and fastest the clip plays to match ground speed, before the legs look wrong.</summary>
    public const float MinRate = 0.5f;
    public const float MaxRate = 2f;

    private const float DownShare = 0.2f;
    private const float UpShare = 0.5f;

    private readonly float[] _contacts;

    private ClipStride(float speed, float[] contacts, float leftDown, float length)
    {
        Speed = speed;
        _contacts = contacts;
        LeftDownFraction = leftDown / length;
        Length = length;
    }

    /// <summary>Metres per second the clip's planted foot slides back: the speed it was made for.</summary>
    public float Speed { get; }

    public float Length { get; }

    /// <summary>
    /// The part of the loop where the left foot first touches down; 0 if it never does. Walking clips
    /// line up on it, so switching between them keeps the stride.
    /// </summary>
    public float LeftDownFraction { get; }

    public int ContactCount => _contacts.Length;

    public float ContactAt(int index) => _contacts[index];

    /// <summary>
    /// From each foot's height and forward position (metres, in the character's space), sampled evenly over
    /// one loop of <paramref name="length"/> seconds.
    /// </summary>
    public static ClipStride FromFeet(
        float[] leftHeight, float[] leftForward, float[] rightHeight, float[] rightForward, float length)
    {
        var samples = leftHeight.Length;
        var step = length / samples;
        var contacts = new float[samples * 2];
        var count = AddContacts(leftHeight, step, contacts, 0);
        var leftDown = Earliest(contacts, count);
        count = AddContacts(rightHeight, step, contacts, count);
        Array.Resize(ref contacts, count);
        Array.Sort(contacts);

        var slides = new float[samples * 2];
        var slideCount = AddSlides(leftHeight, leftForward, step, slides, 0);
        slideCount = AddSlides(rightHeight, rightForward, step, slides, slideCount);
        Array.Sort(slides, 0, slideCount);
        var speed = slideCount > 0 ? slides[slideCount / 2] : 0f;
        return new ClipStride(speed, contacts, leftDown, length);
    }

    /// <summary>How fast to play the clip for <paramref name="groundSpeed"/>; 1 if it has no stride.</summary>
    public float RateFor(float groundSpeed) =>
        Speed > 0f ? Math.Clamp(groundSpeed / Speed, MinRate, MaxRate) : 1f;

    /// <summary>
    /// Whether the clip moving from <paramref name="from"/> to <paramref name="to"/> seconds, forwards or
    /// backwards and maybe wrapping the loop once, passed a contact.
    /// </summary>
    public bool Crossed(float from, float to, bool forwards)
    {
        if (!forwards)
        {
            (from, to) = (to, from);
        }

        var wrapped = to < from;
        for (var i = 0; i < _contacts.Length; i++)
        {
            var contact = _contacts[i];
            var passed = wrapped ? contact > from || contact <= to : contact > from && contact <= to;
            if (passed)
            {
                return true;
            }
        }

        return false;
    }

    private static float Earliest(float[] times, int count)
    {
        var earliest = count > 0 ? float.MaxValue : 0f;
        for (var i = 0; i < count; i++)
        {
            earliest = MathF.Min(earliest, times[i]);
        }

        return earliest;
    }

    private static int AddContacts(float[] height, float step, float[] into, int count)
    {
        var (low, high) = Range(height);
        var down = low + (high - low) * DownShare;
        var up = low + (high - low) * UpShare;

        // Start the scan where the foot is up, so a contact over the loop's seam is found once.
        var start = Array.IndexOf(height, high);
        var raised = true;
        for (var n = 1; n <= height.Length; n++)
        {
            var i = (start + n) % height.Length;
            if (raised && height[i] <= down)
            {
                into[count++] = i * step;
                raised = false;
            }
            else if (height[i] >= up)
            {
                raised = true;
            }
        }

        return count;
    }

    /// <summary>
    /// The planted foot's backward speed for each sample pair where it stays down; their median is the
    /// clip's speed, so the moments the foot lifts or lands do not pull it off.
    /// </summary>
    private static int AddSlides(float[] height, float[] forward, float step, float[] into, int count)
    {
        var (low, high) = Range(height);
        var down = low + (high - low) * DownShare;
        for (var i = 0; i < height.Length; i++)
        {
            var next = (i + 1) % height.Length;
            if (height[i] <= down && height[next] <= down)
            {
                into[count++] = (forward[i] - forward[next]) / step;
            }
        }

        return count;
    }

    private static (float Low, float High) Range(float[] values)
    {
        var low = float.MaxValue;
        var high = float.MinValue;
        foreach (var value in values)
        {
            low = MathF.Min(low, value);
            high = MathF.Max(high, value);
        }

        return (low, high);
    }
}
