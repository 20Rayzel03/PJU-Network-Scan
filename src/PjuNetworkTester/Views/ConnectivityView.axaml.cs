using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PjuNetworkTester.Core.Connectivity;

namespace PjuNetworkTester.Views;

public partial class ConnectivityView : UserControl
{
    private CancellationTokenSource? _receiverLifetime;
    private CancellationTokenSource? _testerLifetime;
    private PairedTester? _tester;

    public ConnectivityView()
    {
        InitializeComponent();
        LoadAddresses();
    }

    private void RoleChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ReceiverPanel is null || TesterPanel is null)
            return;
        ReceiverPanel.IsVisible = RoleBox.SelectedIndex == 1;
        TesterPanel.IsVisible = !ReceiverPanel.IsVisible;
    }

    private void RefreshAddresses(object? sender, RoutedEventArgs e) => LoadAddresses();

    private void LoadAddresses()
    {
        var selected = (LocalAddressBox.SelectedItem as LocalAddress)?.Address;
        try
        {
            var addresses = NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses
                    .Where(entry => entry.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(entry => new LocalAddress(adapter.Name, entry.Address)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .Append(new LocalAddress("Nur dieser PC (Loopback)", IPAddress.Loopback)).ToArray();
            LocalAddressBox.ItemsSource = addresses;
            LocalAddressBox.SelectedItem = addresses.FirstOrDefault(entry => entry.Address.Equals(selected)) ?? addresses[0];
        }
        catch (NetworkInformationException)
        {
            LocalAddressBox.ItemsSource = new[] { new LocalAddress("Nur dieser PC (Loopback)", IPAddress.Loopback) };
            LocalAddressBox.SelectedIndex = 0;
            ConnectionStatus.Text = "Netzwerkschnittstellen konnten nicht gelesen werden.";
        }
    }

    private async void StartReceiver(object? sender, RoutedEventArgs e)
    {
        if (_receiverLifetime is not null || _testerLifetime is not null)
            return;
        if (LocalAddressBox.SelectedItem is not LocalAddress selected || !TryPort(ReceiverPortBox, out var port))
        {
            ConnectionStatus.Text = "Bitte lokale IPv4-Adresse und gültigen Steuerport auswählen.";
            return;
        }

        using var lifetime = new CancellationTokenSource();
        _receiverLifetime = lifetime;
        SetControls();
        try
        {
            using var receiver = PairedReceiver.Start(selected.Address, port);
            ReceiverCodeBox.Text = receiver.PairingCode;
            ConnectionStatus.Text = $"Warte auf Kopplung an {receiver.Address}:{receiver.Port} (TCP).";
            var progress = new Progress<ReceiverObservation>(report =>
            {
                if (_receiverLifetime != lifetime || lifetime.IsCancellationRequested)
                    return;
                ReceiverCodeBox.Text = string.Empty;
                ConnectionStatus.Text = report.Protocol is null
                    ? $"Mit {report.Peer} gekoppelt. Warte auf einen Test."
                    : report.Failure == ListenerFailure.None
                        ? $"{report.Protocol}/{report.Port}: Testdaten empfangen: {YesNo(report.Received)} · Antwort gesendet: {YesNo(report.Sent)}"
                        : $"{report.Protocol}/{report.Port}: {BindMessage(report.Failure)}";
            });
            await receiver.RunAsync(lifetime.Token, progress);
            ConnectionStatus.Text = "Empfang beendet. Für eine neue Kopplung erneut starten.";
        }
        catch (Exception error) when (error is ArgumentException or SocketException or CryptographicException)
        {
            ConnectionStatus.Text = $"Empfang konnte nicht gestartet werden: {error.Message}";
        }
        finally
        {
            _receiverLifetime = null;
            ReceiverCodeBox.Text = string.Empty;
            SetControls();
        }
    }

    private void StopReceiver(object? sender, RoutedEventArgs e) => _receiverLifetime?.Cancel();

    private async void ConnectTester(object? sender, RoutedEventArgs e)
    {
        if (_testerLifetime is not null || _receiverLifetime is not null)
            return;
        if (!IPAddress.TryParse(PeerBox.Text?.Trim(), out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
            !TryPort(TesterPortBox, out var port) || string.IsNullOrWhiteSpace(TesterCodeBox.Text))
        {
            ConnectionStatus.Text = "Bitte IPv4-Adresse, gültigen Steuerport und Einmalcode eingeben.";
            return;
        }
        var lifetime = new CancellationTokenSource();
        _testerLifetime = lifetime;
        SetControls();
        ConnectionStatus.Text = "Steuerverbindung wird aufgebaut …";
        try
        {
            _tester = await PairedTester.ConnectAsync(address, port, TesterCodeBox.Text, lifetime.Token);
            if (lifetime.IsCancellationRequested)
            {
                await CompleteTesterAsync();
                ConnectionStatus.Text = "Kopplung abgebrochen.";
                return;
            }
            TesterCodeBox.Text = string.Empty;
            ConnectionStatus.Text = $"Mit {address}:{port} gekoppelt. Protokoll und Testport auswählen.";
        }
        catch (Exception error) when (error is ArgumentException or FormatException or AuthenticationException or IOException or SocketException or OperationCanceledException)
        {
            ConnectionStatus.Text = error switch
            {
                AuthenticationException or FormatException => "Kopplung fehlgeschlagen. Bitte Einmalcode und Empfänger prüfen.",
                ArgumentException => "Nur private, Link-Local- und Loopback-IPv4-Adressen werden unterstützt.",
                _ when lifetime.IsCancellationRequested => "Kopplung abgebrochen.",
                _ => "Keine Steuerverbindung. Bitte IP-Adresse, Steuerport und Empfänger prüfen. Der Testport wurde nicht geprüft.",
            };
            await CompleteTesterAsync();
        }
        finally { SetControls(); }
    }

    private async void DisconnectTester(object? sender, RoutedEventArgs e)
    {
        _testerLifetime?.Cancel();
        if (_tester is not null)
        {
            await CompleteTesterAsync();
            ConnectionStatus.Text = "Steuerverbindung getrennt.";
        }
        SetControls();
    }

    private async void TestPort(object? sender, RoutedEventArgs e)
    {
        var tester = _tester;
        var lifetime = _testerLifetime;
        if (tester is null || lifetime is null || !TryPort(TestPortBox, out var port) ||
            !TryPort(TesterPortBox, out var controlPort) || port == controlPort)
        {
            ConnectionStatus.Text = "Der Testport muss gültig sein und sich vom Steuerport unterscheiden.";
            return;
        }
        var protocol = ProtocolBox.SelectedIndex == 0 ? TestProtocol.Tcp : TestProtocol.Udp;
        TestButton.IsEnabled = false;
        ConnectionStatus.Text = $"Teste {protocol}/{port} …";
        try
        {
            var result = await tester.TestAsync(protocol, port, lifetime.Token);
            if (_tester == tester)
                ConnectionStatus.Text = Describe(result);
        }
        catch (Exception error) when (error is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            if (_tester == tester)
            {
                ConnectionStatus.Text = "Steuerverbindung beendet oder Zeitlimit erreicht. Kein vollständiges Ergebnis. Bitte neu koppeln.";
                await CompleteTesterAsync();
            }
        }
        finally
        {
            if (_tester == tester && tester.IsClosed)
                await CompleteTesterAsync();
            SetControls();
        }
    }

    internal void EndSessions()
    {
        _receiverLifetime?.Cancel();
        _testerLifetime?.Cancel();
        if (_tester is not null)
            _ = CompleteTesterAsync();
    }

    private async ValueTask CompleteTesterAsync()
    {
        var tester = _tester;
        _tester = null;
        var lifetime = _testerLifetime;
        _testerLifetime = null;
        if (tester is not null)
            await tester.DisposeAsync();
        lifetime?.Dispose();
    }

    private void SetControls()
    {
        var receiving = _receiverLifetime is not null;
        var connecting = _testerLifetime is not null;
        RoleBox.IsEnabled = !receiving && !connecting;
        StartReceiverButton.IsEnabled = !receiving && !connecting;
        StopReceiverButton.IsEnabled = receiving;
        LocalAddressBox.IsEnabled = !receiving;
        ReceiverPortBox.IsEnabled = !receiving;
        ConnectButton.IsEnabled = !connecting && !receiving;
        DisconnectButton.IsEnabled = connecting;
        TestButton.IsEnabled = _tester is not null;
        PeerBox.IsEnabled = !connecting;
        TesterPortBox.IsEnabled = !connecting;
        TesterCodeBox.IsEnabled = !connecting;
    }

    private static bool TryPort(TextBox box, out int port) =>
        int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is >= 1 and <= 65535;

    private static string YesNo(bool? value) => value switch { true => "ja", false => "nein", null => "unbekannt" };

    private static string BindMessage(ListenerFailure failure) => failure switch
    {
        ListenerFailure.AddressInUse => "Testport am Empfänger belegt. Kein Test durchgeführt.",
        ListenerFailure.AccessDenied => "Empfänger darf nicht auf diesem Port lauschen. Kein Test durchgeführt.",
        _ => "Empfänger konnte den Testport nicht öffnen. Kein Test durchgeführt.",
    };

    private static string Describe(ConnectionTestResult result)
    {
        var label = $"{result.Protocol}/{result.Port}: ";
        if (!result.ListenerReady)
            return label + BindMessage(result.ListenerFailure);
        var evidence = result.Evidence switch
        {
            PathEvidence.RoundTripConfirmed => "Hin- und Rückweg bestätigt",
            PathEvidence.ForwardConfirmed => "Hinweg bestätigt, Rückweg nicht bestätigt",
            PathEvidence.NeitherConfirmed => "Kein Testdatenempfang bestätigt",
            PathEvidence.NoAuthenticatedReport => "Kein Empfängerbericht und keine gültige Antwort",
            _ => "Widersprüchliche Beobachtungen – bitte erneut testen",
        };
        var time = result.RoundTripMs is double ms ? $" ({ms:F1} ms)" : string.Empty;
        return $"{label}{evidence}{time}.\nEmpfänger: Daten empfangen: {YesNo(result.ReceiverReceived)} · Antwort gesendet: {YesNo(result.ReceiverSent)}.\nTester: gültige Antwort empfangen: {YesNo(result.TesterReceived)}.";
    }

    private sealed record LocalAddress(string Name, IPAddress Address)
    {
        public override string ToString() => $"{Name} – {Address}";
    }
}
