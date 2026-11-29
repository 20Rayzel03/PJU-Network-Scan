using PjuNetworkTester.Core.Scanning;

namespace PjuNetworkTester.Core.Settings;

public enum AppText
{
    AppTitle,
    RangePlaceholder,
    StartScan,
    Stop,
    ExportExcel,
    ShowOfflineAddresses,
    Ready,
    CheckingRange,
    Language,
    Status,
    AddressOrRange,
    Hostname,
    MacAddress,
    Vendor,
    Ping,
    Note,
    ScannerTab,
    ConnectivityTab,
    SettingsTab,
    ScannerIntro,
    Theme,
    Dark,
    Light,
    SettingsSaveError,
    ConnectionTitle,
    ConnectionIntro,
    Role,
    Tester,
    Receiver,
    LocalAddress,
    Refresh,
    ControlPort,
    WaitForPeer,
    StopReceiver,
    ReceiverCode,
    CodeHint,
    PeerAddress,
    TesterCode,
    Pair,
    Disconnect,
    TestProtocol,
    TestPort,
    StartTest,
    FirewallHint
}

public sealed class AppLocalizer(AppLanguage language)
{
    private static readonly IReadOnlyDictionary<AppText, string> German = new Dictionary<AppText, string>
    {
        [AppText.AppTitle] = "PJU Network Tester",
        [AppText.RangePlaceholder] = "10.1.5.0/24 oder 10.1.2.1 - 10.1.25.255",
        [AppText.StartScan] = "Scan starten",
        [AppText.Stop] = "Stop",
        [AppText.ExportExcel] = "Excel exportieren",
        [AppText.ShowOfflineAddresses] = "Offline-Adressen anzeigen",
        [AppText.Ready] = "Bereit.",
        [AppText.CheckingRange] = "IP-Bereich wird geprüft ...",
        [AppText.Language] = "Sprache",
        [AppText.Status] = "Status",
        [AppText.AddressOrRange] = "IP / Bereich",
        [AppText.Hostname] = "Hostname",
        [AppText.MacAddress] = "MAC-Adresse",
        [AppText.Vendor] = "Hersteller",
        [AppText.Ping] = "Ping",
        [AppText.Note] = "Bemerkung",
        [AppText.ScannerTab] = "IP-Scanner",
        [AppText.ConnectivityTab] = "Verbindungstest",
        [AppText.SettingsTab] = "Einstellungen",
        [AppText.ScannerIntro] = "IP-Bereiche scannen, Online-Geräte finden und nicht erreichbare /24-Netze zusammenfassen.",
        [AppText.Theme] = "Design",
        [AppText.Dark] = "Dunkel",
        [AppText.Light] = "Hell",
        [AppText.SettingsSaveError] = "Einstellungen konnten nicht gespeichert werden.",
        [AppText.ConnectionTitle] = "Zwei-PC-Verbindungstest",
        [AppText.ConnectionIntro] = "Auf einem PC Empfang starten. Am anderen PC mit IPv4-Adresse, Steuerport und Einmalcode koppeln. Danach jeweils genau einen TCP- oder UDP-Port testen.",
        [AppText.Role] = "Rolle",
        [AppText.Tester] = "Tester",
        [AppText.Receiver] = "Empfänger",
        [AppText.LocalAddress] = "Lokale Schnittstelle (IPv4)",
        [AppText.Refresh] = "Aktualisieren",
        [AppText.ControlPort] = "Steuerport",
        [AppText.WaitForPeer] = "Auf Verbindung warten",
        [AppText.StopReceiver] = "Empfang beenden",
        [AppText.ReceiverCode] = "Hier erscheint der Einmalcode",
        [AppText.CodeHint] = "Der Code ist zwei Minuten gültig und nur zur Weitergabe an den Tester gedacht.",
        [AppText.PeerAddress] = "IPv4-Adresse des Empfängers",
        [AppText.TesterCode] = "Einmalcode vom Empfänger",
        [AppText.Pair] = "Koppeln",
        [AppText.Disconnect] = "Trennen",
        [AppText.TestProtocol] = "Testprotokoll",
        [AppText.TestPort] = "Testport",
        [AppText.StartTest] = "Port testen",
        [AppText.FirewallHint] = "Keine Firewall-Regel wird automatisch geändert. Eine fehlende Antwort weist nicht allein auf die Firewall oder das Kabel hin."
    };

    private static readonly IReadOnlyDictionary<AppText, string> English = new Dictionary<AppText, string>
    {
        [AppText.AppTitle] = "PJU Network Tester",
        [AppText.RangePlaceholder] = "10.1.5.0/24 or 10.1.2.1 - 10.1.25.255",
        [AppText.StartScan] = "Start scan",
        [AppText.Stop] = "Stop",
        [AppText.ExportExcel] = "Export Excel",
        [AppText.ShowOfflineAddresses] = "Show offline addresses",
        [AppText.Ready] = "Ready.",
        [AppText.CheckingRange] = "Checking IP range ...",
        [AppText.Language] = "Language",
        [AppText.Status] = "Status",
        [AppText.AddressOrRange] = "IP / range",
        [AppText.Hostname] = "Hostname",
        [AppText.MacAddress] = "MAC address",
        [AppText.Vendor] = "Vendor",
        [AppText.Ping] = "Ping",
        [AppText.Note] = "Note",
        [AppText.ScannerTab] = "IP Scanner",
        [AppText.ConnectivityTab] = "Connection test",
        [AppText.SettingsTab] = "Settings",
        [AppText.ScannerIntro] = "Scan IP ranges, find online devices and group unreachable /24 networks.",
        [AppText.Theme] = "Theme",
        [AppText.Dark] = "Dark",
        [AppText.Light] = "Light",
        [AppText.SettingsSaveError] = "Could not save settings.",
        [AppText.ConnectionTitle] = "Two-PC connection test",
        [AppText.ConnectionIntro] = "Start the receiver on one PC. On the other, pair using the IPv4 address, control port and one-time code. Then test one TCP or UDP port at a time.",
        [AppText.Role] = "Role",
        [AppText.Tester] = "Tester",
        [AppText.Receiver] = "Receiver",
        [AppText.LocalAddress] = "Local interface (IPv4)",
        [AppText.Refresh] = "Refresh",
        [AppText.ControlPort] = "Control port",
        [AppText.WaitForPeer] = "Wait for connection",
        [AppText.StopReceiver] = "Stop receiver",
        [AppText.ReceiverCode] = "The one-time code appears here",
        [AppText.CodeHint] = "Share the code only with the tester. It is valid for two minutes.",
        [AppText.PeerAddress] = "Receiver IPv4 address",
        [AppText.TesterCode] = "One-time code from the receiver",
        [AppText.Pair] = "Pair",
        [AppText.Disconnect] = "Disconnect",
        [AppText.TestProtocol] = "Test protocol",
        [AppText.TestPort] = "Test port",
        [AppText.StartTest] = "Test port",
        [AppText.FirewallHint] = "No firewall rules are changed automatically. A missing reply alone does not identify a firewall or cable problem."
    };

    public string Translate(AppText text)
    {
        var dictionary = language == AppLanguage.English ? English : German;
        return dictionary[text];
    }

    public string TranslateStatusLabel(ScanDisplayStatus status)
    {
        return language switch
        {
            AppLanguage.English => status switch
            {
                ScanDisplayStatus.Online => "Online",
                ScanDisplayStatus.Offline => "Offline",
                ScanDisplayStatus.UnreachableSubnet => "Unreachable subnet",
                _ => status.ToString()
            },
            _ => status switch
            {
                ScanDisplayStatus.Online => "Online",
                ScanDisplayStatus.Offline => "Offline",
                ScanDisplayStatus.UnreachableSubnet => "Nicht erreichbarer Bereich",
                _ => status.ToString()
            }
        };
    }
}
