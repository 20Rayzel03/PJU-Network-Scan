# Zwei-PC-Verbindungstest (Vorschau)

Die App auf beiden PCs starten und den Reiter **Verbindungstest** öffnen. Zum lokalen Ausprobieren den Branch `feat/two-pc-connectivity` mit dem .NET-10-SDK aus dem Repository-Ordner starten:

```sh
dotnet run --project src/PjuNetworkTester/PjuNetworkTester.csproj -c Release
```

1. **Empfänger:** Rolle wählen, die IPv4-Adresse der gewünschten lokalen Schnittstelle auswählen und **Auf Verbindung warten** anklicken. IP-Adresse, Steuerport (Standard `47070/TCP`) und den einmaligen Kopplungscode dem Tester privat mitteilen. Für zwei Instanzen auf demselben PC eignet sich `127.0.0.1`.
2. **Tester:** IP, Steuerport und vollständigen Code eingeben und **Koppeln** klicken. Die verschlüsselte Steuerverbindung identifiziert die Empfängerinstanz anhand des Codes. Sie muss erreichbar sein, bevor eine Aussage zum Testport möglich ist.
3. Protokoll und **einen anderen Testport** wählen (z. B. `47071/UDP`). **Port testen** wählen. Der Port am Empfänger wird nur für diesen Test geöffnet, nachdem die Steuerverbindung authentifiziert wurde. Weitere Tests lassen sich einzeln in derselben Sitzung starten. Beendet wird mit **Trennen** bzw. **Empfang beenden**.

Die App unterscheidet einen belegten oder nicht bindbaren Empfängerport, einen fehlenden Empfängerbericht, bestätigten Eingang und eine gültige Antwort. Aus einer fehlenden Antwort wird **nicht** automatisch auf eine Firewall-Regel geschlossen. „Antwort gesendet“ bedeutet, dass das Senden lokal gelang; erst die Beobachtung am Tester bestätigt den Rückweg. Bei TCP umfasst die gemessene Zeit den Aufbau der Testverbindung. Für eine neue Verbindung in Gegenrichtung die Rollen tauschen; eine Antwort in einer bestehenden Verbindung ist kein Test dafür.

Nur private, Link-Local- oder Loopback-IPv4-Adressen und ein gekoppeltes Gegenüber werden unterstützt. Die App richtet keine Firewall-Regeln ein. Auf den Testports werden nur kurze Testwerte übertragen, keine Nutzdaten. Der Code gilt zum einmaligen Koppeln für bis zu zwei Minuten; Sitzungen enden auch nach Inaktivität. Ein Durchsatztest und IPv6 sind noch nicht enthalten. Die Vorschau ist nicht Teil des bereits veröffentlichten Releases v0.2.0.
