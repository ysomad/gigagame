using Game.Net.Protocol;

namespace Game.Net.Messages;

/// <summary>Server to client, reliable: why the connection is refused. The server disconnects after it.</summary>
public static class RejectedMessage
{
    public static void Write(ref BitWriter writer, RejectReason reason)
    {
        MessageHeader.Write(ref writer, MessageType.Rejected);
        writer.WriteRanged((int)reason, 0, (int)RejectReason.ServerFull);
    }

    public static bool TryRead(ref BitReader reader, out RejectReason reason)
    {
        reason = (RejectReason)reader.ReadRanged(0, (int)RejectReason.ServerFull);
        return !reader.HasError;
    }
}
