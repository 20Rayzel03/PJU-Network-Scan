using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PjuNetworkTester.Core.Connectivity;

public sealed record ReceiverObservation(IPAddress Peer, TestProtocol? Protocol = null, int Port = 0,
    bool Received = false, bool Sent = false, ListenerFailure Failure = ListenerFailure.None);

public sealed class PairedReceiver : IDisposable
{
    private readonly TcpListener _listener;
    private readonly X509Certificate2 _certificate;
    private readonly byte[] _secret;
    private int _started;

    private PairedReceiver(IPAddress address, TcpListener listener, X509Certificate2 certificate, byte[] secret)
    {
        Address = address;
        _listener = listener;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _certificate = certificate;
        _secret = secret;
        PairingCode = "PJU1-" + Convert.ToBase64String([.. secret, .. SHA256.HashData(certificate.RawData)]);
    }

    public IPAddress Address { get; }
    public int Port { get; }
    public string PairingCode { get; }

    public static PairedReceiver Start(IPAddress address, int controlPort)
    {
        Wire.ValidateAddress(address);
        ArgumentOutOfRangeException.ThrowIfNegative(controlPort);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(controlPort, 65535);
        var certificate = CreateCertificate();
        var listener = new TcpListener(address, controlPort);
        try
        {
            listener.ExclusiveAddressUse = true;
            listener.Start(4);
            return new PairedReceiver(address, listener, certificate, RandomNumberGenerator.GetBytes(Wire.TokenSize));
        }
        catch
        {
            listener.Stop();
            certificate.Dispose();
            throw;
        }
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=PJU Connectivity", key, HashAlgorithmName.SHA256);
        var now = DateTimeOffset.UtcNow;
        var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now.AddHours(1));
        if (!OperatingSystem.IsWindows())
            return certificate;

        // Schannel cannot use ephemeral keys; import into a temporary user key container.
        using (certificate)
        {
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var pkcs12 = certificate.Export(X509ContentType.Pkcs12, password);
            try { return X509CertificateLoader.LoadPkcs12(pkcs12, password, X509KeyStorageFlags.UserKeySet); }
            finally { CryptographicOperations.ZeroMemory(pkcs12); }
        }
    }

    public async Task RunAsync(CancellationToken cancellationToken, IProgress<ReceiverObservation>? progress = null)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("Receiver sessions can only be started once.");
        using var pairing = Wire.Deadline(cancellationToken, Wire.PairTime);
        using var lifetime = Wire.Deadline(cancellationToken, TimeSpan.FromMinutes(15));
        try
        {
            for (var attempt = 0; attempt < 12; attempt++)
            {
                using var client = await _listener.AcceptTcpClientAsync(pairing.Token).ConfigureAwait(false);
                var peer = ((IPEndPoint)client.Client.RemoteEndPoint!).Address;
                if (!Wire.IsLocalAddress(peer))
                    continue;
                client.NoDelay = true;
                using var tls = new SslStream(client.GetStream());
                using var handshake = Wire.Deadline(pairing.Token, Wire.HandshakeTime);
                try
                {
                    await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = _certificate,
                        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    }, handshake.Token).ConfigureAwait(false);
                    var frame = await Wire.ReadAsync(tls, handshake.Token).ConfigureAwait(false);
                    if (frame is null || frame[0] != Wire.Pair || !CryptographicOperations.FixedTimeEquals(frame.AsSpan(2), _secret))
                        continue;
                    await tls.WriteAsync(Wire.Frame(Wire.Accepted), handshake.Token).ConfigureAwait(false);
                }
                catch (Exception error) when (error is IOException or AuthenticationException or SocketException ||
                    (error is OperationCanceledException && !pairing.IsCancellationRequested))
                {
                    continue;
                }

                _listener.Stop(); // the code can authenticate exactly one session
                progress?.Report(new ReceiverObservation(peer));
                await ServeAsync(tls, peer, progress, lifetime.Token).ConfigureAwait(false);
                return;
            }
        }
        catch (OperationCanceledException) when (pairing.IsCancellationRequested || lifetime.IsCancellationRequested) { }
        finally { _listener.Stop(); }
    }

    private async Task ServeAsync(SslStream tls, IPAddress peer, IProgress<ReceiverObservation>? progress, CancellationToken cancellationToken)
    {
        try
        {
            for (var i = 0; i < Wire.MaxTests; i++)
            {
                using var idle = Wire.Deadline(cancellationToken, Wire.IdleTime);
                var request = await Wire.ReadAsync(tls, idle.Token).ConfigureAwait(false);
                if (request is null || request[0] == Wire.Close)
                    return;
                var protocol = (TestProtocol)request[1];
                var port = Wire.PortOf(request);
                if (request[0] != Wire.Test || !Wire.ValidTest(protocol, port, Port))
                    return;
                using var control = Wire.Deadline(cancellationToken, Wire.ControlTime);
                await ServeTestAsync(tls, peer, protocol, port, progress, control.Token).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is IOException or SocketException or OperationCanceledException) { }
    }

    private async Task ServeTestAsync(SslStream tls, IPAddress peer, TestProtocol protocol, int port,
        IProgress<ReceiverObservation>? progress, CancellationToken cancellationToken)
    {
        using var socket = new Socket(AddressFamily.InterNetwork,
            protocol == TestProtocol.Tcp ? SocketType.Stream : SocketType.Dgram,
            protocol == TestProtocol.Tcp ? ProtocolType.Tcp : ProtocolType.Udp);
        try
        {
            socket.ExclusiveAddressUse = true;
            socket.Bind(new IPEndPoint(Address, port));
            if (protocol == TestProtocol.Tcp)
                socket.Listen(4);
        }
        catch (SocketException error)
        {
            var reason = error.SocketErrorCode switch
            {
                SocketError.AddressAlreadyInUse => ListenerFailure.AddressInUse,
                SocketError.AccessDenied => ListenerFailure.AccessDenied,
                _ => ListenerFailure.Other,
            };
            await tls.WriteAsync(Wire.Frame(Wire.BindFailed, (byte)reason), cancellationToken).ConfigureAwait(false);
            progress?.Report(new ReceiverObservation(peer, protocol, port, Failure: reason));
            return;
        }

        var ready = Wire.Frame(Wire.Ready);
        RandomNumberGenerator.Fill(ready.AsSpan(2));
        var (request, response) = Wire.ProbeTokens(ready.AsSpan(2));
        await tls.WriteAsync(ready, cancellationToken).ConfigureAwait(false);
        using var deadline = Wire.Deadline(cancellationToken, Wire.ReceiverProbeTime);
        var received = false;
        var sent = false;
        try
        {
            if (protocol == TestProtocol.Tcp)
            {
                while (true)
                {
                    using var connection = await socket.AcceptAsync(deadline.Token).ConfigureAwait(false);
                    if (!((IPEndPoint)connection.RemoteEndPoint!).Address.Equals(peer))
                        continue;
                    using var stream = new NetworkStream(connection);
                    var input = new byte[Wire.TokenSize];
                    using var read = Wire.Deadline(deadline.Token, TimeSpan.FromSeconds(2));
                    try { await stream.ReadExactlyAsync(input, read.Token).ConfigureAwait(false); }
                    catch (IOException) { continue; }
                    catch (OperationCanceledException) when (!deadline.IsCancellationRequested) { continue; }
                    if (!CryptographicOperations.FixedTimeEquals(input, request))
                        continue;
                    received = true;
                    await stream.WriteAsync(response, deadline.Token).ConfigureAwait(false);
                    sent = true;
                    // Let the tester close first to reduce port reuse delays.
                    await stream.ReadAsync(input.AsMemory(0, 1), deadline.Token).ConfigureAwait(false);
                    break;
                }
            }
            else
            {
                var input = new byte[Wire.TokenSize + 1];
                var from = new IPEndPoint(IPAddress.Any, 0);
                while (true)
                {
                    SocketReceiveFromResult packet;
                    try { packet = await socket.ReceiveFromAsync(input.AsMemory(), SocketFlags.None, from, deadline.Token).ConfigureAwait(false); }
                    catch (SocketException error) when (error.SocketErrorCode == SocketError.MessageSize) { continue; }
                    if (packet.ReceivedBytes != Wire.TokenSize || !((IPEndPoint)packet.RemoteEndPoint).Address.Equals(peer)
                        || !CryptographicOperations.FixedTimeEquals(input.AsSpan(0, Wire.TokenSize), request))
                        continue;
                    received = true;
                    sent = await socket.SendToAsync(response.AsMemory(), SocketFlags.None, packet.RemoteEndPoint, deadline.Token)
                        .ConfigureAwait(false) == response.Length;
                    break;
                }
            }
        }
        catch (Exception error) when (error is IOException or SocketException or OperationCanceledException) { }
        socket.Dispose(); // close the test port before acknowledging completion, even on timeout
        var flags = (byte)((received ? 1 : 0) | (sent ? 2 : 0));
        await tls.WriteAsync(Wire.Frame(Wire.Report, flags), cancellationToken).ConfigureAwait(false);
        progress?.Report(new ReceiverObservation(peer, protocol, port, received, sent));
    }

    public void Dispose()
    {
        _listener.Stop();
        _certificate.Dispose();
        CryptographicOperations.ZeroMemory(_secret);
    }
}
