using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace PjuNetworkTester.Core.Connectivity;

public enum TestProtocol : byte { Tcp = 1, Udp = 2 }
public enum PathEvidence { NoAuthenticatedReport, NeitherConfirmed, ForwardConfirmed, RoundTripConfirmed, Inconsistent }
public enum ListenerFailure : byte { None, AddressInUse, AccessDenied, Other }

public static class PathAssessment
{
    public static PathEvidence Evaluate(bool? receiverReceived, bool? receiverSent, bool testerReceived)
    {
        if (receiverReceived is not bool received || receiverSent is not bool sent)
            return testerReceived ? PathEvidence.RoundTripConfirmed : PathEvidence.NoAuthenticatedReport;
        if ((sent && !received) || (testerReceived && (!received || !sent)))
            return PathEvidence.Inconsistent;
        if (testerReceived)
            return PathEvidence.RoundTripConfirmed;
        return received ? PathEvidence.ForwardConfirmed : PathEvidence.NeitherConfirmed;
    }
}

public sealed record ConnectionTestResult(TestProtocol Protocol, int Port, ListenerFailure ListenerFailure,
    bool? ReceiverReceived, bool? ReceiverSent, bool TesterReceived, double? RoundTripMs)
{
    public bool ListenerReady => ListenerFailure == ListenerFailure.None;
    public PathEvidence Evidence => PathAssessment.Evaluate(ReceiverReceived, ReceiverSent, TesterReceived);
}

internal static class Wire
{
    internal const int TokenSize = 16;
    internal const int Size = 18;
    internal const byte Pair = 1, Accepted = 2, Test = 3, Ready = 4, Report = 5, BindFailed = 6, Close = 7;
    internal const int MaxTests = 50;
    internal static readonly TimeSpan PairTime = TimeSpan.FromMinutes(2);
    internal static readonly TimeSpan HandshakeTime = TimeSpan.FromSeconds(6);
    internal static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(3);
    internal static readonly TimeSpan ReceiverProbeTime = TimeSpan.FromSeconds(4);
    internal static readonly TimeSpan TesterProbeTime = TimeSpan.FromSeconds(3);
    internal static readonly TimeSpan ControlTime = TimeSpan.FromSeconds(7);

    internal static byte[] Frame(byte type, byte value = 0)
    {
        var frame = new byte[Size];
        frame[0] = type;
        frame[1] = value;
        return frame;
    }

    internal static async ValueTask<byte[]?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var frame = new byte[Size];
        if (await stream.ReadAsync(frame.AsMemory(0, 1), cancellationToken) == 0)
            return null;
        await stream.ReadExactlyAsync(frame.AsMemory(1), cancellationToken);
        return frame;
    }

    internal static byte[] TestFrame(TestProtocol protocol, int port)
    {
        var frame = Frame(Test, (byte)protocol);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), (ushort)port);
        return frame;
    }

    internal static int PortOf(byte[] frame) => BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(2));

    // A request observed on the test port must not reveal the response token.
    internal static (byte[] Request, byte[] Reply) ProbeTokens(ReadOnlySpan<byte> seed)
    {
        var tokens = SHA256.HashData(seed);
        return (tokens[..TokenSize], tokens[TokenSize..]);
    }

    internal static CancellationTokenSource Deadline(CancellationToken parent, TimeSpan time)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(parent);
        source.CancelAfter(time);
        return source;
    }

    internal static bool IsLocalAddress(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] is 10 or 127
            || bytes[0] == 172 && bytes[1] is >= 16 and <= 31
            || bytes[0] == 192 && bytes[1] == 168
            || bytes[0] == 169 && bytes[1] == 254
            || bytes[0] == 100 && bytes[1] is >= 64 and <= 127;
    }

    internal static void ValidateAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!IsLocalAddress(address))
            throw new ArgumentException("Only private, link-local, or loopback IPv4 addresses are allowed.", nameof(address));
    }

    internal static bool ValidTest(TestProtocol protocol, int port, int controlPort) =>
        protocol is TestProtocol.Tcp or TestProtocol.Udp && port is >= 1 and <= 65535 && port != controlPort;
}
