# Flatpak-Packaging (Linux x86_64)

Erzeugt ein lokales `.flatpak`-Bundle `de.jqpollag.PjuNetworkTester`.
Nicht für Flathub gedacht, kein Auto-Update. Der Windows-Build verwendet weiterhin den bisherigen Ping-Code.

## Voraussetzungen

- .NET 10 SDK
- flatpak (1.16)
- Runtime `org.freedesktop.Platform//25.08` (x86_64), installiert, z.B.:
  `flatpak install --user flathub org.freedesktop.Platform//25.08`

`flatpak-builder` und ein separates SDK sind nicht nötig. Die Platform dient als SDK und Runtime, weil nur das fertige Publish-Ergebnis verpackt wird.

## Build

```sh
publish_dir="$(mktemp -d)"
dotnet publish src/PjuNetworkTester/PjuNetworkTester.csproj -c Release -r linux-x64 \
  --self-contained true -p:RuntimeIdentifiers=linux-x64 -o "$publish_dir"

packaging/flatpak/build.sh "$publish_dir" dist
# -> dist/de.jqpollag.PjuNetworkTester-x86_64.flatpak
```

Optional: `PJU_ICON=/pfad/icon.png` setzt ein anderes Icon (quadratisches PNG, 16 bis 512 px). Standard ist `pju-logo-256.png`, die vorhandene 256-px-Variante aus `src/PjuNetworkTester/Assets/pju-logo.ico`.

## Installation / Deinstallation

```sh
flatpak install --user --bundle dist/de.jqpollag.PjuNetworkTester-x86_64.flatpak
flatpak uninstall --user de.jqpollag.PjuNetworkTester
```

Das Bundle ist unsigniert. Es verweist auf die Flathub-Runtime-Repo-Datei (`https://dl.flathub.org/repo/flathub.flatpakrepo`), damit eine fehlende Runtime nachinstalliert werden kann.

## Smoke-Test (ohne LAN-Scan)

```sh
# 1. Installiert, Berechtigungen minimal (erwartet: network, ipc, x11, sonst nichts)
flatpak info --user de.jqpollag.PjuNetworkTester
flatpak info --user --show-permissions de.jqpollag.PjuNetworkTester

# 2. Kein Zugriff aufs Home-Verzeichnis
flatpak run --user --command=sh de.jqpollag.PjuNetworkTester -c \
  'test ! -e "$HOME/.bashrc" && echo ok-no-home'

# 3. Verfügbarkeit der Nachbar-Tools dokumentieren (fehlen erwartbar)
flatpak run --user --command=sh de.jqpollag.PjuNetworkTester -c \
  'command -v ip || echo no-ip; command -v arp || echo no-arp'

# 4. GUI startet, Menüeintrag und Icon sichtbar
flatpak run --user de.jqpollag.PjuNetworkTester
```

Für die Funktionsprüfung im UI `127.0.0.1` als einziges Ziel eingeben. Erwartet: eine Online-Adresse. Die bestehenden Unit-Tests laufen weiterhin außerhalb des Flatpaks per `dotnet test`.

## Grenzen der ersten Fassung

- **MAC-Lookup:** Der Scanner ruft `ip neighbor` und optional `arp -a` auf. Beide sind in `org.freedesktop.Platform` in der geprüften Version der Runtime nicht enthalten. MAC-Adressen bleiben dann leer. Das ist bewusst so: Es gibt weder Host-Zugriff noch einen privilegierten Helper.
- **ICMP:** Das Flatpak verwendet für IPv4 unprivilegierte ICMP-Datagramm-Sockets, kein externes `ping`. Es benötigt keine zusätzlichen Flatpak-Freigaben und kein `sudo`. Der Kernel muss ICMP-Datagramm-Sockets für die Nutzergruppe zulassen (`net.ipv4.ping_group_range`); Ziele, die nicht auf ICMP antworten, bleiben als offline markiert.
- **Grafik:** Nur X11/XWayland plus IPC. Die Testversion fordert keinen direkten Zugriff auf die GPU an.
- **Kein Zugriff auf:** Home, Host-Dateisystem, Session- und Systembus, Geräte.
