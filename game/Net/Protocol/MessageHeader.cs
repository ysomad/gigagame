namespace Game.Net.Protocol;

public static class MessageHeader
{
    private const int TypeBits = 4;

    public static void Write(ref BitWriter writer, MessageType type) => writer.WriteBits((uint)type, TypeBits);

    public static bool TryRead(ref BitReader reader, out MessageType type)
    {
        type = (MessageType)reader.ReadBits(TypeBits);
        return !reader.HasError && type <= MessageType.Projectile;
    }
}
