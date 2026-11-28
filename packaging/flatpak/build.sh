#!/usr/bin/env bash
# Baut ein lokales .flatpak-Bundle aus einem fertigen linux-x64-Publish-Verzeichnis.
# Benoetigt: flatpak, installierte org.freedesktop.Platform//25.08 (x86_64). Kein flatpak-builder.
# Usage: build.sh PUBLISH_DIR [OUTPUT_DIR]
set -euo pipefail
umask 022

readonly APP_ID="de.jqpollag.PjuNetworkTester"
readonly APP_BIN="PjuNetworkTester"
readonly LAUNCHER="pju-network-tester"
readonly INSTALL_SUBDIR="lib/pju-network-tester"
readonly ARCH="x86_64"
readonly BRANCH="stable"
readonly RUNTIME="org.freedesktop.Platform"
readonly RUNTIME_VERSION="25.08"
readonly RUNTIME_REPO="https://dl.flathub.org/repo/flathub.flatpakrepo"

die() { printf 'build.sh: Fehler: %s\n' "$*" >&2; exit 1; }
warn() { printf 'build.sh: Warnung: %s\n' "$*" >&2; }
usage() { printf 'Usage: %s PUBLISH_DIR [OUTPUT_DIR]\n' "$0" >&2; exit 2; }

[ "$#" -ge 1 ] && [ "$#" -le 2 ] || usage

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
DESKTOP_SRC="$SCRIPT_DIR/$APP_ID.desktop"
ICON_SRC="${PJU_ICON:-$SCRIPT_DIR/pju-logo-256.png}"

PUBLISH_DIR="$(cd -- "$1" 2>/dev/null && pwd -P)" || die "Publish-Verzeichnis nicht gefunden: $1"
OUTPUT_DIR="${2:-$PWD}"
mkdir -p -- "$OUTPUT_DIR"
OUTPUT_DIR="$(cd -- "$OUTPUT_DIR" && pwd -P)"
BUNDLE="$OUTPUT_DIR/$APP_ID-$ARCH.flatpak"

# --- Vorpruefungen ---------------------------------------------------------
command -v flatpak >/dev/null 2>&1 || die "flatpak nicht gefunden"
flatpak info "$RUNTIME/$ARCH/$RUNTIME_VERSION" >/dev/null 2>&1 \
  || die "Runtime $RUNTIME/$ARCH/$RUNTIME_VERSION nicht installiert (z.B.: flatpak install flathub $RUNTIME//$RUNTIME_VERSION)"

APPHOST="$PUBLISH_DIR/$APP_BIN"
[ -f "$APPHOST" ] || die "Apphost fehlt: $APPHOST (linux-x64-Publish-Verzeichnis angeben)"
[ "$(od -An -tx1 -N4 -- "$APPHOST" | tr -d ' \n')" = "7f454c46" ] || die "$APPHOST ist keine ELF-Datei"
[ "$(od -An -tx1 -j18 -N2 -- "$APPHOST" | tr -d ' \n')" = "3e00" ] || die "$APPHOST ist kein x86_64-Binary"

[ -f "$DESKTOP_SRC" ] || die "Desktop-Datei fehlt: $DESKTOP_SRC"
if command -v desktop-file-validate >/dev/null 2>&1; then
  desktop-file-validate "$DESKTOP_SRC" || die "Desktop-Datei ungueltig"
fi

[ -f "$ICON_SRC" ] || die "Icon fehlt: $ICON_SRC"
[ "$(od -An -tx1 -N8 -- "$ICON_SRC" | tr -d ' \n')" = "89504e470d0a1a0a" ] || die "Icon ist kein PNG: $ICON_SRC"
read -r w1 w2 w3 w4 h1 h2 h3 h4 < <(od -An -tu1 -j16 -N8 -- "$ICON_SRC") || true
[ -n "${h4:-}" ] || die "PNG-Header nicht lesbar: $ICON_SRC"
ICON_W=$(( (w1 << 24) | (w2 << 16) | (w3 << 8) | w4 ))
ICON_H=$(( (h1 << 24) | (h2 << 16) | (h3 << 8) | h4 ))
[ "$ICON_W" -eq "$ICON_H" ] || die "Icon ist nicht quadratisch (${ICON_W}x${ICON_H}); quadratisches PNG per PJU_ICON=... angeben"
[ "$ICON_W" -ge 16 ] && [ "$ICON_W" -le 512 ] || die "Icon-Groesse ${ICON_W}px ausserhalb 16..512; per PJU_ICON=... ersetzen"
case "$ICON_W" in
  16|22|24|32|48|64|96|128|192|256|512) ;;
  *) warn "Icon-Groesse ${ICON_W}px ist keine hicolor-Standardgroesse; Desktop zeigt es evtl. nicht an" ;;
esac

# --- Arbeitsverzeichnis mit sicherem Cleanup ---------------------------------
TMP_BASE="$(cd -- "${TMPDIR:-/tmp}" 2>/dev/null && pwd -P)" || die "TMPDIR nicht nutzbar: ${TMPDIR:-/tmp}"
WORK_DIR=""
PARTIAL=""
cleanup() {
  if [ -n "$WORK_DIR" ] && [ "$WORK_DIR" != "$TMP_BASE" ] && [ -d "$WORK_DIR" ]; then
    case "$WORK_DIR" in
      "$TMP_BASE"/pju-flatpak.*) rm -rf -- "$WORK_DIR" ;;
      *) warn "Cleanup uebersprungen, unerwarteter Pfad: $WORK_DIR" ;;
    esac
  fi
  if [ -n "$PARTIAL" ]; then rm -f -- "$PARTIAL"; fi
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
WORK_DIR="$(mktemp -d "$TMP_BASE/pju-flatpak.XXXXXXXX")"

BUILD_DIR="$WORK_DIR/build"
REPO_DIR="$WORK_DIR/repo"
FILES="$BUILD_DIR/files"

# --- Build -------------------------------------------------------------------
# Platform dient zugleich als SDK und Runtime; im Sandbox wird nichts kompiliert.
flatpak build-init --arch="$ARCH" "$BUILD_DIR" "$APP_ID" "$RUNTIME" "$RUNTIME" "$RUNTIME_VERSION"

install -d -- "$FILES/bin" "$FILES/$INSTALL_SUBDIR" "$FILES/share/applications" \
  "$FILES/share/icons/hicolor/${ICON_W}x${ICON_W}/apps"

cp -RPp -- "$PUBLISH_DIR/." "$FILES/$INSTALL_SUBDIR/"
chmod 0755 -- "$FILES/$INSTALL_SUBDIR/$APP_BIN"

cat > "$FILES/bin/$LAUNCHER" <<EOF
#!/bin/sh
exec /app/$INSTALL_SUBDIR/$APP_BIN "\$@"
EOF
chmod 0755 -- "$FILES/bin/$LAUNCHER"

install -m 0644 -- "$DESKTOP_SRC" "$FILES/share/applications/$APP_ID.desktop"
install -m 0644 -- "$ICON_SRC" "$FILES/share/icons/hicolor/${ICON_W}x${ICON_W}/apps/$APP_ID.png"

# Berechtigungen: nur Netzwerk (Inventarisierung), X11/XWayland, IPC (MIT-SHM).
# Kein Home-/Host-Dateisystem, kein Session-/Systembus, keine Geraete.
flatpak build-finish "$BUILD_DIR" \
  --command="$LAUNCHER" \
  --share=network \
  --share=ipc \
  --socket=x11

[ -f "$BUILD_DIR/export/share/applications/$APP_ID.desktop" ] || die "Desktop-Datei wurde nicht exportiert"
[ -f "$BUILD_DIR/export/share/icons/hicolor/${ICON_W}x${ICON_W}/apps/$APP_ID.png" ] || die "Icon wurde nicht exportiert"

flatpak build-export --arch="$ARCH" --subject="PJU Network Tester local bundle" \
  "$REPO_DIR" "$BUILD_DIR" "$BRANCH"

flatpak build-bundle --arch="$ARCH" --runtime-repo="$RUNTIME_REPO" \
  "$REPO_DIR" "$WORK_DIR/bundle.flatpak" "$APP_ID" "$BRANCH"

PARTIAL="$(mktemp -- "$OUTPUT_DIR/.pju-flatpak.XXXXXXXX")"
install -m 0644 -- "$WORK_DIR/bundle.flatpak" "$PARTIAL"
mv -fT -- "$PARTIAL" "$BUNDLE"
PARTIAL=""

printf 'Bundle: %s\n' "$BUNDLE"
if command -v sha256sum >/dev/null 2>&1; then
  sha256sum -- "$BUNDLE"
fi
