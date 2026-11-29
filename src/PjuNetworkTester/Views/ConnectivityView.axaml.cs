using System;
using System.ComponentModel;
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
using PjuNetworkTester.Core.Settings;
using PjuNetworkTester.ViewModels;

namespace PjuNetworkTester.Views;

public partial class ConnectivityView : UserControl
{
    private CancellationTokenSource? _receiverLifetime;
    private CancellationTokenSource? _testerLifetime;
    private PairedTester? _tester;
    private MainWindowViewModel? _viewModel;
    private Func<string>? _status;

    public ConnectivityView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_viewModel is not null)
                _viewModel.PropertyChanged -= PreferencesChanged;
            _viewModel = DataContext as MainWindowViewModel;
            if (_viewModel is not null)
                _viewModel.PropertyChanged += PreferencesChanged;
            RefreshLanguage();
        };
        SetStatus(() => T("Es läuft kein Verbindungstest.", "No connection test is running."));
        LoadAddresses();
    }

    private void PreferencesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.Labels))
            RefreshLanguage();
    }

    private void RefreshLanguage()
    {
        if (LocalAddressBox.ItemsSource is LocalAddress[] addresses)
        {
            var selected = (LocalAddressBox.SelectedItem as LocalAddress)?.Address;
            var translated = addresses.Select(entry => entry.Address.Equals(IPAddress.Loopback)
                ? LoopbackAddress() : entry).ToArray();
            LocalAddressBox.ItemsSource = translated;
            LocalAddressBox.SelectedItem = translated.FirstOrDefault(entry => entry.Address.Equals(selected));
        }
        if (_status is not null)
            ConnectionStatus.Text = _status();
    }

    private LocalAddress LoopbackAddress() => new(T("Nur dieser PC (Loopback)", "This PC only (loopback)"), IPAddress.Loopback);

    private string T(string german, string english) =>
        _viewModel?.SelectedLanguage?.Language == AppLanguage.English ? english : german;

    private void SetStatus(Func<string> status)
    {
        _status = status;
        ConnectionStatus.Text = status();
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
                .Append(LoopbackAddress()).ToArray();
            LocalAddressBox.ItemsSource = addresses;
            LocalAddressBox.SelectedItem = addresses.FirstOrDefault(entry => entry.Address.Equals(selected)) ?? addresses[0];
        }
        catch (NetworkInformationException)
        {
            LocalAddressBox.ItemsSource = new[] { LoopbackAddress() };
            LocalAddressBox.SelectedIndex = 0;
            SetStatus(() => T("Netzwerkschnittstellen konnten nicht gelesen werden.", "Could not read network interfaces."));
        }
    }

    private async void StartReceiver(object? sender, RoutedEventArgs e)
    {
        if (_receiverLifetime is not null || _testerLifetime is not null)
            return;
        if (LocalAddressBox.SelectedItem is not LocalAddress selected || !TryPort(ReceiverPortBox, out var port))
        {
            SetStatus(() => T("Bitte lokale IPv4-Adresse und gültigen Steuerport auswählen.", "Select a local IPv4 address and a valid control port."));
            return;
        }

        using var lifetime = new CancellationTokenSource();
        _receiverLifetime = lifetime;
        SetControls();
        try
        {
            using var receiver = PairedReceiver.Start(selected.Address, port);
            ReceiverCodeBox.Text = receiver.PairingCode;
            SetStatus(() => T($"Warte auf Kopplung an {receiver.Address}:{receiver.Port} (TCP).", $"Waiting to pair on {receiver.Address}:{receiver.Port} (TCP)."));
            var progress = new Progress<ReceiverObservation>(report =>
            {
                if (_receiverLifetime != lifetime || lifetime.IsCancellationRequested)
                    return;
                ReceiverCodeBox.Text = string.Empty;
                SetStatus(() => report.Protocol is null
                    ? T($"Mit {report.Peer} gekoppelt. Warte auf einen Test.", $"Paired with {report.Peer}. Waiting for a test.")
                    : report.Failure == ListenerFailure.None
                        ? T($"{report.Protocol}/{report.Port}: Testdaten empfangen: {YesNo(report.Received)} · Antwort gesendet: {YesNo(report.Sent)}",
                            $"{report.Protocol}/{report.Port}: Test data received: {YesNo(report.Received)} · Reply sent: {YesNo(report.Sent)}")
                        : $"{report.Protocol}/{report.Port}: {BindMessage(report.Failure)}");
            });
            await receiver.RunAsync(lifetime.Token, progress);
            SetStatus(() => T("Empfang beendet. Für eine neue Kopplung erneut starten.", "Receiver stopped. Start it again to pair."));
        }
        catch (Exception error) when (error is ArgumentException or SocketException or CryptographicException)
        {
            SetStatus(() => T($"Empfang konnte nicht gestartet werden: {error.Message}", $"Could not start the receiver: {error.Message}"));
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
            SetStatus(() => T("Bitte IPv4-Adresse, gültigen Steuerport und Einmalcode eingeben.", "Enter an IPv4 address, valid control port and one-time code."));
            return;
        }
        var lifetime = new CancellationTokenSource();
        _testerLifetime = lifetime;
        SetControls();
        SetStatus(() => T("Steuerverbindung wird aufgebaut …", "Opening the control connection …"));
        try
        {
            _tester = await PairedTester.ConnectAsync(address, port, TesterCodeBox.Text, lifetime.Token);
            if (lifetime.IsCancellationRequested)
            {
                await CompleteTesterAsync();
                SetStatus(() => T("Kopplung abgebrochen.", "Pairing cancelled."));
                return;
            }
            TesterCodeBox.Text = string.Empty;
            SetStatus(() => T($"Mit {address}:{port} gekoppelt. Protokoll und Testport auswählen.", $"Paired with {address}:{port}. Select a protocol and test port."));
        }
        catch (Exception error) when (error is ArgumentException or FormatException or AuthenticationException or IOException or SocketException or OperationCanceledException)
        {
            // Capture the outcome, not the session lifetime, for later relocalization.
            var cancelled = lifetime.IsCancellationRequested;
            SetStatus(() => error switch
            {
                AuthenticationException or FormatException => T("Kopplung fehlgeschlagen. Bitte Einmalcode und Empfänger prüfen.",
                    "Pairing failed. Check the one-time code and the receiver."),
                ArgumentException => T("Nur private, Link-Local- und Loopback-IPv4-Adressen werden unterstützt.",
                    "Only private, link-local and loopback IPv4 addresses are supported."),
                _ when cancelled => T("Kopplung abgebrochen.", "Pairing cancelled."),
                _ => T("Keine Steuerverbindung. Bitte IP-Adresse, Steuerport und Empfänger prüfen. Der Testport wurde nicht geprüft.",
                    "No control connection. Check the IP address, control port and receiver. The test port was not tested."),
            });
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
            SetStatus(() => T("Steuerverbindung getrennt.", "Control connection closed."));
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
            SetStatus(() => T("Der Testport muss gültig sein und sich vom Steuerport unterscheiden.", "Choose a valid test port different from the control port."));
            return;
        }
        var protocol = ProtocolBox.SelectedIndex == 0 ? TestProtocol.Tcp : TestProtocol.Udp;
        TestButton.IsEnabled = false;
        SetStatus(() => T($"Teste {protocol}/{port} …", $"Testing {protocol}/{port} …"));
        try
        {
            var result = await tester.TestAsync(protocol, port, lifetime.Token);
            if (_tester == tester)
                SetStatus(() => Describe(result));
        }
        catch (Exception error) when (error is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            if (_tester == tester)
            {
                SetStatus(() => T("Steuerverbindung beendet oder Zeitlimit erreicht. Kein vollständiges Ergebnis. Bitte neu koppeln.", "Control connection closed or timed out. No complete result. Pair again."));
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

    private string YesNo(bool? value) => value switch { true => T("ja", "yes"), false => T("nein", "no"), null => T("unbekannt", "unknown") };

    private string BindMessage(ListenerFailure failure) => failure switch
    {
        ListenerFailure.AddressInUse => T("Testport am Empfänger belegt. Kein Test durchgeführt.", "The receiver test port is already in use. No test was run."),
        ListenerFailure.AccessDenied => T("Empfänger darf nicht auf diesem Port lauschen. Kein Test durchgeführt.", "The receiver is not allowed to listen on this port. No test was run."),
        _ => T("Empfänger konnte den Testport nicht öffnen. Kein Test durchgeführt.", "The receiver could not open the test port. No test was run."),
    };

    private string Describe(ConnectionTestResult result)
    {
        var label = $"{result.Protocol}/{result.Port}: ";
        if (!result.ListenerReady)
            return label + BindMessage(result.ListenerFailure);
        var evidence = result.Evidence switch
        {
            PathEvidence.RoundTripConfirmed => T("Hin- und Rückweg bestätigt", "Forward and return paths confirmed"),
            PathEvidence.ForwardConfirmed => T("Hinweg bestätigt, Rückweg nicht bestätigt", "Forward path confirmed; return path not confirmed"),
            PathEvidence.NeitherConfirmed => T("Kein Testdatenempfang bestätigt", "Test data receipt not confirmed"),
            PathEvidence.NoAuthenticatedReport => T("Kein Empfängerbericht und keine gültige Antwort", "No receiver report and no valid reply"),
            _ => T("Widersprüchliche Beobachtungen – bitte erneut testen", "Conflicting observations — test again"),
        };
        var time = result.RoundTripMs is double ms ? $" ({ms:F1} ms)" : string.Empty;
        return T($"{label}{evidence}{time}.\nEmpfänger: Daten empfangen: {YesNo(result.ReceiverReceived)} · Antwort gesendet: {YesNo(result.ReceiverSent)}.\nTester: gültige Antwort empfangen: {YesNo(result.TesterReceived)}.",
            $"{label}{evidence}{time}.\nReceiver: Test data received: {YesNo(result.ReceiverReceived)} · Reply sent: {YesNo(result.ReceiverSent)}.\nTester: Valid reply received: {YesNo(result.TesterReceived)}.");
    }

    private sealed record LocalAddress(string Name, IPAddress Address)
    {
        public override string ToString() => $"{Name} – {Address}";
    }
}
