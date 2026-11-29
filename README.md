# PJU Network Tester

PJU Network Tester ist eine Desktop-App für Windows und Linux. Sie hilft dir, Geräte im eigenen Netzwerk zu finden und die Verbindung zwischen zwei PCs gezielt zu prüfen.

- **IP-Scanner:** Findet Geräte, die auf Ping antworten, und zeigt IP-Adresse, Antwortzeit, Hostname sowie – soweit ermittelbar – MAC-Adresse und Hersteller. Die Ergebnisliste lässt sich als Excel-Datei (`.xlsx`) exportieren.
- **Verbindungstest:** Zwei laufende App-Instanzen testen gemeinsam einen ausgewählten TCP- oder UDP-Port. Die App zeigt getrennt an, ob die Testdaten beim Empfänger ankamen und ob der Tester die Antwort erhielt.
- **Einstellungen:** Sprache und helles oder dunkles Design wechseln.

## Installation

Lade das passende Paket aus dem [GitHub-Release v0.5.2](https://github.com/20Rayzel03/PJU-Network-Scan/releases/tag/v0.5.2) herunter. Für den Zwei-PC-Verbindungstest brauchst du `v0.5.0` oder neuer auf beiden PCs.

- **Windows x64:** `PJU-Network-Tester-Setup.exe` ausführen und danach **PJU Network Tester** über das Startmenü öffnen.
- **Linux x86_64:** `de.jqpollag.PjuNetworkTester-x86_64.flatpak` herunterladen und im Download-Ordner ausführen:

  ```sh
  flatpak install --user ./de.jqpollag.PjuNetworkTester-x86_64.flatpak
  flatpak run de.jqpollag.PjuNetworkTester
  ```

  Falls die Laufzeit fehlt, kann Flatpak sie von Flathub nachladen. Für die Installation brauchst du kein `sudo` und keine zusätzlichen Flatpak-Freigaben.

  Für ein Update schließe zuerst die alte App. Lade die neue Datei herunter und ergänze beim ersten Befehl `--reinstall`.

## Geräte finden: IP-Scanner

1. Öffne **IP-Scanner** und gib eine einzelne IPv4-Adresse (`192.168.1.20`), ein Subnetz (`192.168.1.0/24`) oder einen Bereich (`192.168.1.20 - 192.168.1.50`) ein. Ersetze die Beispiele durch Adressen aus deinem eigenen Netz.
2. Klicke **Scan starten**. Standardmäßig siehst du nur Adressen, die auf Ping antworten. Mit **Offline-Adressen anzeigen** blendest du auch unbeantwortete Adressen ein; vollständig unbeantwortete `/24`-Netze können als eine Zeile zusammengefasst werden.
3. Mit **Excel exportieren** speicherst du die Ergebnisliste.

Keine Ping-Antwort bedeutet nicht zwingend, dass ein Gerät ausgeschaltet ist. Es kann zum Beispiel ICMP ignorieren. Im Linux-Flatpak ist die MAC-Erkennung nicht verfügbar; deshalb kann auch der daraus abgeleitete Hersteller fehlen.

## Zwei PCs verbinden: TCP oder UDP testen

Starte auf beiden Rechnern eine App-Version mit dem Reiter **Verbindungstest**. Beide PCs brauchen eine erreichbare IPv4-Verbindung im eigenen Netz.

1. **PC A – Empfänger:** Wähle **Empfänger** und die IPv4-Adresse der Netzwerkschnittstelle, über die PC B dich erreichen soll. Klicke **Auf Verbindung warten**. Gib PC B die IP-Adresse, den Steuerport (Standard `47070/TCP`) und den Einmalcode privat weiter. Der Code ist zwei Minuten gültig.
2. **PC B – Tester:** Wähle **Tester**, trage IP-Adresse, Steuerport und Einmalcode von PC A ein und klicke **Koppeln**. Klappt die Kopplung nicht, ist noch keine Aussage zum Testport möglich.
3. **PC B – Test starten:** Wähle **TCP** oder **UDP** und einen anderen Port als den Steuerport, zum Beispiel `47071`. Klicke **Port testen**. Der Empfänger lauscht auf diesem Port nur während des Tests. Weitere Ports kannst du einzeln testen. Beende die Sitzung mit **Trennen** oder **Empfang beenden**.

### Ergebnis richtig lesen

- **Hin- und Rückweg bestätigt:** Die Testdaten kamen an und der Tester hat eine gültige Antwort erhalten.
- **Nur Hinweg bestätigt:** Der Empfänger hat die Testdaten bestätigt, aber der Tester hat keine gültige Antwort erhalten. „Antwort gesendet“ bedeutet nur, dass das Senden am Empfänger gelang.
- **Keine Bestätigung:** Fehlende Antworten oder Berichte beweisen weder eine Firewall-Sperre noch einen Kabeldefekt. Meldet der Empfänger einen belegten Port, konnte der Test auf diesem Port gar nicht starten.

Wenn du prüfen willst, ob PC A seinerseits eine **neue** TCP-Verbindung zu PC B aufbauen kann, tausche die Rollen. Eine Antwort in einer bestehenden TCP-Verbindung ist dafür kein Nachweis. Die App ändert keine Firewall-Regeln. Der Verbindungstest prüft jeweils einen Port zwischen zwei gekoppelten Instanzen; er ist kein Portscanner und misst keinen Durchsatz.

## Sprache und Design umstellen

Öffne **Einstellungen** rechts neben **Verbindungstest**. Wähle unter **Sprache** `Deutsch` oder `English` und unter **Design** `Dunkel` oder `Hell`. Beides gilt sofort und wird beim nächsten Start wieder geladen. In der englischen Oberfläche heißt der Reiter **Settings**.

## Weiterführende Dokumentation

- [Details zum Zwei-PC-Verbindungstest](docs/two-pc-connectivity.md)
- [Windows-Build und Installer](docs/windows-publish-installer.md)
- [Linux-Flatpak bauen](packaging/flatpak/README.md)
- [Implementierungsplan](docs/implementation-plan.md)
