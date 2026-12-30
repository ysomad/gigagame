using System.Text;

namespace Game.Players;

/// <summary>
/// Player names: short, plain ASCII letters, digits, space, '-', '_' and '.', so every font has them.
/// </summary>
public static class PlayerName
{
    public const int MaxLength = 16;
    public const string Fallback = "player";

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

    private static bool IsAllowed(char c) =>
        c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or ' ' or '-' or '_' or '.';
}
