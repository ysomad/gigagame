using Game.Net.LinkSim;
using Game.Simulation;

using System;
using System.Net;
using System.Net.Sockets;

using Godot;

namespace Game.Net.Transport;

/// <summary>
/// <see cref="ITransport"/> over Godot's ENet. Known garbage: <c>Service</c> returns a new array per call
/// and <c>GetPacket</c> a new byte array per packet; everything else reuses buffers.
/// </summary>
public sealed class EnetTransport : ITransport, IDisposable
{
    private const int ChannelCount = (int)Channel.Reliable + 1;
    private const int QueueCapacity = 1024;

    /// <summary>Room beyond the player limit so a refused client still hears why.</summary>
    private const int ExtraPeers = 4;

    private readonly ENetConnection _connection = new();
    private readonly ENetPacketPeer?[] _peers = new ENetPacketPeer?[MatchLimits.MaxPlayers + ExtraPeers + 1];
    private readonly DelayedPacketQueue _received = new(QueueCapacity);

    private EnetTransport()
    {
    }

    /// <summary>
    /// Listens on <paramref name="address"/>: <see cref="NetworkPort.AnyAddress"/>, or one local address so
    /// replies leave through that interface (past a full-tunnel VPN, say).
    /// </summary>
    public static EnetTransport Listen(string address, int port)
    {
        if (!TryListen(address, port, out var transport) || transport == null)
        {
            throw new InvalidOperationException($"ENet could not listen on {address} port {port}");
        }

        return transport;
    }

    /// <summary>False when the port is taken, for example by a server already running.</summary>
    public static bool TryListen(int port, out EnetTransport? transport) =>
        TryListen(NetworkPort.AnyAddress, port, out transport);

    private static bool TryListen(string address, int port, out EnetTransport? transport)
    {
        transport = null;
        if (!IsUdpPortFree(port))
        {
            return false;
        }

        transport = new EnetTransport();
        var error = transport._connection.CreateHostBound(address, port, transport._peers.Length - 1, ChannelCount);
        if (error == Error.Ok)
        {
            return true;
        }

        transport._connection.Dispose();
        transport = null;
        return false;
    }

    public static EnetTransport Connect(string host, int port)
    {
        var transport = new EnetTransport();
        ThrowOnError(transport._connection.CreateHost(1, ChannelCount), "create client host");
        transport._connection.ConnectToHost(host, port, ChannelCount);
        return transport;
    }

    public void Poll()
    {
        while (true)
        {
            using var result = _connection.Service();
            var type = result[0].As<ENetConnection.EventType>();
            if (type == ENetConnection.EventType.None)
            {
                return;
            }

            if (type == ENetConnection.EventType.Error)
            {
                GD.PushError("ENet service error");
                return;
            }

            HandleEvent(type, result[1].As<ENetPacketPeer>(), result[3].AsInt32());
        }
    }

    public void Send(int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        var flags = channel == Channel.Reliable ? ENetPacketPeer.FlagReliable : ENetPacketPeer.FlagUnsequenced;
        PeerOrNull(peerId)?.Send((int)channel, data, (int)flags);
    }

    public void Flush() => _connection.Flush();

    public bool TryReceive(Span<byte> buffer, out ReceivedPacket packet) =>
        _received.TryDequeueDue(0, buffer, out packet);

    public void Disconnect(int peerId) => PeerOrNull(peerId)?.PeerDisconnectLater();

    public void Dispose()
    {
        _connection.Destroy();
        _connection.Dispose();
    }

    private void HandleEvent(ENetConnection.EventType type, ENetPacketPeer peer, int channel)
    {
        if (type == ENetConnection.EventType.Connect)
        {
            var id = AddPeer(peer);
            if (id < 0)
            {
                peer.PeerDisconnectNow();
                return;
            }

            Enqueue(TransportEventKind.Connected, id, Channel.Reliable, ReadOnlySpan<byte>.Empty);
        }
        else if (type == ENetConnection.EventType.Disconnect)
        {
            var id = FindPeer(peer);
            if (id >= 0)
            {
                _peers[id] = null;
                Enqueue(TransportEventKind.Disconnected, id, Channel.Reliable, ReadOnlySpan<byte>.Empty);
            }
        }
        else if (type == ENetConnection.EventType.Receive)
        {
            var id = FindPeer(peer);
            var data = peer.GetPacket();
            if (id >= 0 && channel is >= 0 and < ChannelCount)
            {
                Enqueue(TransportEventKind.Data, id, (Channel)channel, data);
            }
        }
    }

    private void Enqueue(TransportEventKind kind, int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        // Oversized or overflowing packets are dropped: nothing a client sends may crash the server.
        _received.TryEnqueue(new ReceivedPacket(kind, peerId, channel, data.Length), data, 0);
    }

    private int AddPeer(ENetPacketPeer peer)
    {
        for (var id = 1; id < _peers.Length; id++)
        {
            if (_peers[id] == null)
            {
                _peers[id] = peer;
                return id;
            }
        }

        return -1;
    }

    private int FindPeer(ENetPacketPeer peer)
    {
        for (var id = 1; id < _peers.Length; id++)
        {
            if (_peers[id] == peer)
            {
                return id;
            }
        }

        return -1;
    }

    private ENetPacketPeer? PeerOrNull(int peerId)
    {
        return peerId > 0 && peerId < _peers.Length ? _peers[peerId] : null;
    }

    /// <summary>Asks the OS directly, because a failed ENet bind prints an engine error.</summary>
    private static bool IsUdpPortFree(int port)
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);
            socket.DualMode = true;
            socket.Bind(new IPEndPoint(IPAddress.IPv6Any, port));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static void ThrowOnError(Error error, string action)
    {
        if (error != Error.Ok)
        {
            throw new InvalidOperationException($"ENet could not {action}: {error}");
        }
    }
}
