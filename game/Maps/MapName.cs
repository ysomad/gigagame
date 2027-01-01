using System.Text;

using Game.Net.Protocol;

namespace Game.Maps;

/// <summary>
/// A map's name is its scene's file name in <c>res://Maps/</c>, without the extension: ASCII letters and
/// digits only, so it is safe in a path and on the wire.
/// </summary>
public static class MapName
{
    public const int MaxLength = 32;
    private const int CharBits = 7;

    public static bool IsValid(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxLength)
        {
            return false;
        }

        foreach (var c in name)
        {
            if (!IsAllowed(c))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Writes an invalid name as empty, which every reader refuses.</summary>
    public static void Write(ref BitWriter writer, string name)
    {
        var valid = IsValid(name) ? name : string.Empty;
        writer.WriteRanged(valid.Length, 0, MaxLength);
        foreach (var c in valid)
        {
            writer.WriteBits(c, CharBits);
        }
    }

    /// <summary>Allocates the string: for joining, never per tick. False for an invalid name.</summary>
    public static bool TryRead(ref BitReader reader, out string name)
    {
        var length = reader.ReadRanged(0, MaxLength);
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)reader.ReadBits(CharBits));
        }

        name = builder.ToString();
        return !reader.HasError && IsValid(name);
    }

    private static bool IsAllowed(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9';
}
