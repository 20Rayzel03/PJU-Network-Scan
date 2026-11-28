using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace PjuNetworkTester.Core.Scanning;

internal static class LinuxIcmpEcho
{
    private const int HeaderLength = 8;
    private const int PayloadLength = 32;
    private const byte EchoRequest = 8;
    private const byte EchoReply = 0;

    public static async Task<long?> SendAsync(IPAddress address, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("Unprivileged ICMP echo sockets require Linux.");
        if (!IsIPv4UnicastOrLoopback(address))
            throw new ArgumentException("Only IPv4 unicast or loopback addresses are supported.", nameof(address));

        cancellationToken.ThrowIfCancellationRequested();

        // Type 8, code 0; identifier and checksum stay 0 – Linux sets both on ping sockets.
        var request = new byte[HeaderLength + PayloadLength];
        request[0] = EchoRequest;
        var sequence = (ushort)RandomNumberGenerator.GetInt32(0, ushort.MaxValue + 1);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(6, 2), sequence);
        RandomNumberGenerator.Fill(request.AsSpan(HeaderLength));

        var response = new byte[request.Length + 1];

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        var token = timeoutCts.Token;

        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Icmp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, 0), token).ConfigureAwait(false);

            var start = Stopwatch.GetTimestamp();
            if (await socket.SendAsync(request, SocketFlags.None, token).ConfigureAwait(false) != request.Length)
                return null;

            while (true)
            {
                var received = await socket.ReceiveAsync(response, SocketFlags.None, token).ConfigureAwait(false);
                if (IsMatchingReply(response.AsSpan(0, received), request, sequence))
                    return (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null; // timeout
        }
    }

    private static bool IsMatchingReply(ReadOnlySpan<byte> reply, ReadOnlySpan<byte> request, ushort sequence) =>
        reply.Length == request.Length
        && reply[0] == EchoReply
        && reply[1] == 0
        && BinaryPrimitives.ReadUInt16BigEndian(reply.Slice(6, 2)) == sequence
        && reply.Slice(HeaderLength).SequenceEqual(request.Slice(HeaderLength));

    private static bool IsIPv4UnicastOrLoopback(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;

        Span<byte> bytes = stackalloc byte[4];
        if (!address.TryWriteBytes(bytes, out var written) || written != 4)
            return false;

        if (bytes[0] == 127)
            return true;

        // Exclude 0.0.0.0/8, multicast (224/4), reserved and limited broadcast (240/4).
        return bytes[0] != 0 && bytes[0] < 224;
    }
}
