# PJU Network Tester

PJU Network Tester ist eine Desktop-App für **Windows und Linux**. Mit dem **IP-Scanner** findest du Geräte im eigenen Netzwerk. Mit dem **Verbindungstest** prüfst du, ob Testdaten zwischen zwei PCs über einen bestimmten TCP- oder UDP-Port ankommen.

## Download und Installation

Die folgenden Downloads gehören zum [Release v0.5.0](https://github.com/20Rayzel03/PJU-Network-Scan/releases/tag/v0.5.0). Du musst die App nicht selbst bauen.

- **Windows x64:** [Installer herunterladen](https://github.com/20Rayzel03/PJU-Network-Scan/releases/download/v0.5.0/PJU-Network-Tester-Setup.exe), ausführen und die App über das Startmenü öffnen.
- **Linux x86_64:** [Flatpak herunterladen](https://github.com/20Rayzel03/PJU-Network-Scan/releases/download/v0.5.0/de.jqpollag.PjuNetworkTester-x86_64.flatpak). Im Download-Ordner ausführen:

  ```sh
  flatpak install --user ./de.jqpollag.PjuNetworkTester-x86_64.flatpak
  flatpak run de.jqpollag.PjuNetworkTester
  ```

  Falls die Laufzeit fehlt, kann Flatpak sie von Flathub nachladen. Wenn bereits eine ältere Fassung installiert ist, verwende den Installationsbefehl zusätzlich mit `--reinstall`.

- **Prüfsummen:** [SHA256SUMS](https://github.com/20Rayzel03/PJU-Network-Scan/releases/download/v0.5.0/SHA256SUMS)

## Geräte finden: IP-Scanner

1. Öffne **IP-Scanner**. Gib eine einzelne IPv4-Adresse (`192.168.1.20`), ein Subnetz (`192.168.1.0/24`) oder einen Bereich (`192.168.1.20 - 192.168.1.50`) aus deinem eigenen Netz ein.
2. Klicke **Scan starten**. Die Liste zeigt standardmäßig Adressen, die auf Ping antworten, sowie Antwortzeit, Hostname und – soweit ermittelbar – MAC-Adresse und Hersteller. **Offline-Adressen anzeigen** blendet auch unbeantwortete Adressen ein.
3. Mit **Excel exportieren** speicherst du die Ergebnisliste als `.xlsx`.

Eine fehlende Ping-Antwort heißt nicht unbedingt, dass das Gerät ausgeschaltet ist. Im Linux-Flatpak ist die MAC-Erkennung nicht verfügbar; deshalb kann auch der daraus abgeleitete Hersteller fehlen.

## Zwei PCs verbinden: TCP oder UDP testen

Installiere **v0.5.0** auf beiden PCs und öffne jeweils den Reiter **Verbindungstest**.

1. **PC A – Empfänger:** Wähle **Empfänger** und die IPv4-Adresse der Netzwerkschnittstelle, über die PC B dich erreichen soll. Klicke **Auf Verbindung warten**. Gib PC B die IP-Adresse, den Steuerport (Standard `47070/TCP`) und den Einmalcode privat weiter. Der Code ist zwei Minuten gültig.
2. **PC B – Tester:** Wähle **Tester**. Trage die IPv4-Adresse von PC A, den Steuerport und den Einmalcode ein. Klicke **Koppeln**. Wenn die Kopplung fehlschlägt, ist noch keine Aussage zum Testport möglich.
3. **PC B – Port testen:** Wähle **TCP** oder **UDP** und einen anderen Port als den Steuerport, zum Beispiel `47071`. Klicke **Port testen**. Weitere Ports lassen sich einzeln prüfen. Mit **Trennen** oder **Empfang beenden** schließt du die Sitzung.

**So liest du das Ergebnis:** Sind Hin- und Rückweg bestätigt, hat der Empfänger die Testdaten und der Tester die Antwort erhalten. Ist nur der Hinweg bestätigt, sind die Testdaten angekommen, aber der Tester hat keine gültige Antwort erhalten. Das allein beweist weder eine Firewall-Sperre noch einen Kabeldefekt. Für eine neue TCP-Verbindung in Gegenrichtung tausche die Rollen.

Der Verbindungstest ist kein Portscanner, misst keinen Durchsatz und ändert keine Firewall-Regeln. Weitere Details stehen in der [Anleitung zum Verbindungstest](https://github.com/20Rayzel03/PJU-Network-Scan/blob/v0.5.0/docs/two-pc-connectivity.md).

## Selbst bauen

Wenn du genau `v0.5.0` bauen möchtest, verwende den [Quellstand des Tags `v0.5.0`](https://github.com/20Rayzel03/PJU-Network-Scan/tree/v0.5.0).

- [Windows-Build und Installer](docs/windows-publish-installer.md)
- [Linux-Flatpak bauen](packaging/flatpak/README.md)
