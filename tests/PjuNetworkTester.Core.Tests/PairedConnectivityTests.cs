using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using PjuNetworkTester.Core.Connectivity;

namespace PjuNetworkTester.Core.Tests;

public sealed class PairedConnectivityTests
{
    [Theory]
    [InlineData(TestProtocol.Tcp)]
    [InlineData(TestProtocol.Udp)]
    public async Task PairedAppsExchangeDataOnAnExplicitPort(TestProtocol protocol)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var receiver = PairedReceiver.Start(IPAddress.Loopback, 0);
        var serving = receiver.RunAsync(deadline.Token);
        await using (var tester = await PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, receiver.PairingCode, deadline.Token))
        {
            var port = AvailablePort(protocol);
            Assert.NotEqual(receiver.Port, port);
            for (var i = 0; i < 2; i++)
            {
                var result = await tester.TestAsync(protocol, port, deadline.Token);
                Assert.True(result.ListenerReady);
                Assert.True(result.ReceiverReceived);
                Assert.True(result.ReceiverSent);
                Assert.True(result.TesterReceived);
                Assert.True(result.RoundTripMs >= 0);
                Assert.Equal(PathEvidence.RoundTripConfirmed, result.Evidence);
            }
        }
        await serving.WaitAsync(deadline.Token);
    }

    [Fact]
    public async Task AnOccupiedTestPortDoesNotBreakTheControlSession()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var receiver = PairedReceiver.Start(IPAddress.Loopback, 0);
        var serving = receiver.RunAsync(deadline.Token);
        using var reserved = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)reserved.Client.LocalEndPoint!).Port;
        await using (var tester = await PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, receiver.PairingCode, deadline.Token))
        {
            Assert.False((await tester.TestAsync(TestProtocol.Udp, port, deadline.Token)).ListenerReady);
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => tester.TestAsync(TestProtocol.Udp, receiver.Port, deadline.Token));
            reserved.Dispose();
            Assert.Equal(PathEvidence.RoundTripConfirmed, (await tester.TestAsync(TestProtocol.Udp, port, deadline.Token)).Evidence);
        }
        await serving.WaitAsync(deadline.Token);
    }

    [Fact]
    public async Task WrongSecretIsRejectedAndDoesNotConsumeThePairingCode()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var receiver = PairedReceiver.Start(IPAddress.Loopback, 0);
        var serving = receiver.RunAsync(deadline.Token);
        var code = receiver.PairingCode.ToCharArray();
        const int firstSecretCharacter = 5; // after the PJU1- prefix
        code[firstSecretCharacter] = code[firstSecretCharacter] == 'A' ? 'B' : 'A';
        await Assert.ThrowsAsync<AuthenticationException>(() => PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, new string(code), deadline.Token));
        await using (var tester = await PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, receiver.PairingCode, deadline.Token)) { }
        await serving.WaitAsync(deadline.Token);
    }

    [Fact]
    public async Task RejectsPublicDestinationsWithoutContactingThem()
    {
        var publicAddress = IPAddress.Parse("203.0.113.1");
        Assert.Throws<ArgumentException>(() => PairedReceiver.Start(publicAddress, 47070));
        await Assert.ThrowsAsync<ArgumentException>(() => PairedTester.ConnectAsync(publicAddress, 47070, string.Empty));
    }

    [Fact]
    public async Task ACodeFromAnotherReceiverDoesNotAuthenticateItsCertificate()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var receiver = PairedReceiver.Start(IPAddress.Loopback, 0);
        using var other = PairedReceiver.Start(IPAddress.Loopback, 0);
        var serving = receiver.RunAsync(deadline.Token);
        await Assert.ThrowsAsync<AuthenticationException>(() =>
            PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, other.PairingCode, deadline.Token));
        await using (var tester = await PairedTester.ConnectAsync(IPAddress.Loopback, receiver.Port, receiver.PairingCode, deadline.Token)) { }
        await serving.WaitAsync(deadline.Token);
    }

    [Fact]
    public async Task CancellingWaitClosesTheControlListener()
    {
        using var stop = new CancellationTokenSource();
        using var receiver = PairedReceiver.Start(IPAddress.Loopback, 0);
        var serving = receiver.RunAsync(stop.Token);
        stop.Cancel();
        await serving.WaitAsync(TimeSpan.FromSeconds(5));
        using var client = new TcpClient(AddressFamily.InterNetwork);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<SocketException>(() =>
            client.ConnectAsync(IPAddress.Loopback, receiver.Port, deadline.Token).AsTask());
    }

    [Theory]
    [InlineData(true, true, false, 2)]
    [InlineData(true, false, false, 2)]
    [InlineData(true, true, true, 3)]
    [InlineData(false, false, false, 1)]
    [InlineData(false, true, false, 4)]
    [InlineData(true, false, true, 4)]
    [InlineData(null, null, false, 0)]
    [InlineData(null, null, true, 3)]
    public void ClassifiesOnlyObservedPaths(bool? received, bool? sent, bool testerReceived, int expected) =>
        Assert.Equal((PathEvidence)expected, PathAssessment.Evaluate(received, sent, testerReceived));

    private static int AvailablePort(TestProtocol protocol)
    {
        using var socket = new Socket(AddressFamily.InterNetwork,
            protocol == TestProtocol.Tcp ? SocketType.Stream : SocketType.Dgram,
            protocol == TestProtocol.Tcp ? ProtocolType.Tcp : ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }
}
