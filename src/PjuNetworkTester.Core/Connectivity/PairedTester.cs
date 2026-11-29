using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PjuNetworkTester.Core.Connectivity;

public sealed class PairedTester : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly SslStream _tls;
    private readonly IPAddress _localAddress;
    private readonly IPAddress _peer;
    private readonly int _controlPort;
    private int _busy;
    private int _closed;

    public bool IsClosed => Volatile.Read(ref _closed) != 0;

    private PairedTester(TcpClient client, SslStream tls, IPAddress peer, int port)
    {
        _client = client;
        _tls = tls;
        _localAddress = ((IPEndPoint)client.Client.LocalEndPoint!).Address;
        _peer = peer;
        _controlPort = port;
    }

    public static async Task<PairedTester> ConnectAsync(IPAddress address, int controlPort, string pairingCode, CancellationToken cancellationToken = default)
    {
        Wire.ValidateAddress(address);
        if (controlPort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(controlPort));
        ArgumentNullException.ThrowIfNull(pairingCode);
        const string prefix = "PJU1-";
        var code = pairingCode.Trim();
        var material = new byte[Wire.TokenSize + 32];
        if (code.Length != prefix.Length + 64 || !code.StartsWith(prefix, StringComparison.Ordinal) ||
            !Convert.TryFromBase64Chars(code.AsSpan(prefix.Length), material, out var written) || written != material.Length)
            throw new FormatException("Invalid PJU pairing code.");

        using var deadline = Wire.Deadline(cancellationToken, Wire.HandshakeTime);
        var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        SslStream? tls = null;
        var pair = Wire.Frame(Wire.Pair);
        try
        {
            await client.ConnectAsync(address, controlPort, deadline.Token).ConfigureAwait(false);
            tls = new SslStream(client.GetStream(), false, (_, certificate, _, _) => certificate is not null &&
                CryptographicOperations.FixedTimeEquals(SHA256.HashData(certificate.GetRawCertData()), material.AsSpan(Wire.TokenSize)));
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "PJU Connectivity",
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                // The out-of-band pin is the trust anchor. Do not fetch issuers
                // or revocation data from destinations supplied by the peer.
                CertificateChainPolicy = new X509ChainPolicy
                {
                    DisableCertificateDownloads = true,
                    RevocationMode = X509RevocationMode.NoCheck,
                },
            }, deadline.Token).ConfigureAwait(false);
            material.AsSpan(0, Wire.TokenSize).CopyTo(pair.AsSpan(2));
            await tls.WriteAsync(pair, deadline.Token).ConfigureAwait(false);
            var accepted = await Wire.ReadAsync(tls, deadline.Token).ConfigureAwait(false);
            if (accepted is null || accepted[0] != Wire.Accepted)
                throw new AuthenticationException("The receiver did not accept the pairing code.");
            return new PairedTester(client, tls, address, controlPort);
        }
        catch
        {
            tls?.Dispose();
            client.Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(material);
            CryptographicOperations.ZeroMemory(pair);
        }
    }

    public Task<ConnectionTestResult> TestAsync(TestProtocol protocol, int port, CancellationToken cancellationToken = default)
    {
        if (!Wire.ValidTest(protocol, port, _controlPort))
            throw new ArgumentOutOfRangeException(nameof(port), "Select TCP or UDP and a port different from the control port.");
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _closed) != 0, this);
        if (Interlocked.Exchange(ref _busy, 1) != 0)
            throw new InvalidOperationException("Only one test at a time is allowed.");
        return RunTestAsync(protocol, port, cancellationToken);
    }

    private async Task<ConnectionTestResult> RunTestAsync(TestProtocol protocol, int port, CancellationToken cancellationToken)
    {
        using var control = Wire.Deadline(cancellationToken, Wire.ControlTime);
        try
        {
            await _tls.WriteAsync(Wire.TestFrame(protocol, port), control.Token).ConfigureAwait(false);
            var ready = await Wire.ReadAsync(_tls, control.Token).ConfigureAwait(false);
            if (ready is null)
                throw new IOException("The control connection closed before the listener was ready.");
            if (ready[0] == Wire.BindFailed && ready[1] is >= 1 and <= (byte)ListenerFailure.Other)
                return new ConnectionTestResult(protocol, port, (ListenerFailure)ready[1], null, null, false, null);
            if (ready[0] != Wire.Ready)
                throw new IOException("Unexpected control message.");

            var (input, expected) = Wire.ProbeTokens(ready.AsSpan(2));
            var elapsed = await ProbeAsync(protocol, port, input, expected, control.Token).ConfigureAwait(false);
            byte[]? report;
            try { report = await Wire.ReadAsync(_tls, control.Token).ConfigureAwait(false); }
            catch (Exception error) when (error is IOException || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                report = null;
            }
            if (report is null || report[0] != Wire.Report || report[1] > 3)
            {
                await DisposeAsync().ConfigureAwait(false);
                return new ConnectionTestResult(protocol, port, ListenerFailure.None, null, null, elapsed.HasValue, elapsed);
            }
            return new ConnectionTestResult(protocol, port, ListenerFailure.None, (report[1] & 1) != 0,
                (report[1] & 2) != 0, elapsed.HasValue, elapsed);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
        finally { Volatile.Write(ref _busy, 0); }
    }

    private async Task<double?> ProbeAsync(TestProtocol protocol, int port, byte[] input, byte[] expected, CancellationToken cancellationToken)
    {
        using var deadline = Wire.Deadline(cancellationToken, Wire.TesterProbeTime);
        var destination = new IPEndPoint(_peer, port);
        var source = new IPEndPoint(_localAddress, 0);

        try
        {
            if (protocol == TestProtocol.Tcp)
            {
                using var connection = new TcpClient(source) { NoDelay = true };
                var started = Stopwatch.GetTimestamp();
                await connection.ConnectAsync(_peer, port, deadline.Token).ConfigureAwait(false);
                using var stream = connection.GetStream();
                await stream.WriteAsync(input, deadline.Token).ConfigureAwait(false);
                var response = new byte[Wire.TokenSize];
                await stream.ReadExactlyAsync(response, deadline.Token).ConfigureAwait(false);
                return CryptographicOperations.FixedTimeEquals(response, expected) ? Stopwatch.GetElapsedTime(started).TotalMilliseconds : null;
            }
            else
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Bind(source);
                socket.Connect(destination);
                var started = Stopwatch.GetTimestamp();
                if (await socket.SendAsync(input.AsMemory(), SocketFlags.None, deadline.Token).ConfigureAwait(false) != input.Length)
                    return null;
                var response = new byte[Wire.TokenSize + 1];
                while (true)
                {
                    int length;
                    try { length = await socket.ReceiveAsync(response.AsMemory(), SocketFlags.None, deadline.Token).ConfigureAwait(false); }
                    catch (SocketException error) when (error.SocketErrorCode == SocketError.MessageSize) { continue; }
                    if (length == Wire.TokenSize && CryptographicOperations.FixedTimeEquals(response.AsSpan(0, length), expected))
                        return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                }
            }
        }
        catch (Exception error) when (error is SocketException or IOException ||
            (error is OperationCanceledException && !cancellationToken.IsCancellationRequested)) { return null; }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 0)
        {
            _client.Dispose(); // wake any in-flight I/O before disposing TLS
            _tls.Dispose();
        }
        return ValueTask.CompletedTask;
    }
}
