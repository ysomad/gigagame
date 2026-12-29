using Game.Net.Protocol;

using System.Text;

namespace Game.Net.Players;

/// <summary>
/// Player names: short, plain ASCII letters, digits, space, '-', '_' and '.', so every font has them.
/// </summary>
public static class PlayerName
{
    public const int MaxLength = 16;
    public const string Fallback = "player";
    private const int CharBits = 7;

    /// <summary>Drops characters outside the allowed set, trims, cuts to the limit; empty is the fallback.</summary>
    public static string Sanitize(string? name)
    {
        var builder = new StringBuilder(MaxLength);
        foreach (var c in name ?? string.Empty)
        {
            if (builder.Length < MaxLength && IsAllowed(c))
            {
                builder.Append(c);
            }
        }

        var result = builder.ToString().Trim();
        return result.Length == 0 ? Fallback : result;
    }

    public static void Write(ref BitWriter writer, string name)
    {
        var clean = Sanitize(name);
        writer.WriteRanged(clean.Length, 0, MaxLength);
        foreach (var c in clean)
        {
            writer.WriteBits(c, CharBits);
        }
    }

    /// <summary>Allocates the string: for joining, never per tick.</summary>
    public static string Read(ref BitReader reader)
    {
        var length = reader.ReadRanged(0, MaxLength);
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)reader.ReadBits(CharBits));
        }

        return Sanitize(builder.ToString());
    }

    private static bool IsAllowed(char c) =>
        c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '-' or '_' or '.';
}
