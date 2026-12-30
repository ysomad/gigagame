using Game.Net.Protocol;
using Game.Players;

using System.Text;

namespace Game.Net.Messages;

/// <summary>A <see cref="PlayerName"/> on the wire: length, then 7 bits per character, sanitized both ways.</summary>
public static class PlayerNameField
{
    private const int CharBits = 7;

    public static void Write(ref BitWriter writer, string name)
    {
        var clean = PlayerName.Sanitize(name);
        writer.WriteRanged(clean.Length, 0, PlayerName.MaxLength);
        foreach (var c in clean)
        {
            writer.WriteBits(c, CharBits);
        }
    }

    /// <summary>Allocates the string: for joining, never per tick.</summary>
    public static string Read(ref BitReader reader)
    {
        var length = reader.ReadRanged(0, PlayerName.MaxLength);
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)reader.ReadBits(CharBits));
        }

        return PlayerName.Sanitize(builder.ToString());
    }
}
