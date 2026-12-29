namespace Game.Simulation;

/// <summary>
/// Numbers every machine derives alike from the match seed and what happened, without a shared random stream:
/// the gun's pieces, a shot's spread.
/// </summary>
public static class SeedHash
{
    /// <summary>splitmix64's finalizer: every input bit flips about half the output bits.</summary>
    public static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>The low 24 bits as a number from 0 up to, not including, 1.</summary>
    public static float ToUnit(ulong bits) => (uint)(bits & 0xFFFFFF) / (float)(1 << 24);
}
