#!/bin/sh
# Installeert NZBstreamer (linux-x64 of linux-arm64) en optioneel generieke plugin-ZIP's.
# Gebruik: install.sh <map-met-build> [plugin-id,plugin-id,...] [serverpoort] [bindadres]
set -eu
bron="$(cd "${1:?Geef de map met nzbstreamer en appsettings.json}" && pwd)"
keuze="${2:-}"
poort="${3:-8100}"
bindadres="${4:-0.0.0.0}"
if [ -f "$bron/nzbstreamer" ]; then chmod +x "$bron/nzbstreamer"; fi
case "$poort" in ''|*[!0-9]*) echo "Ongeldige serverpoort: $poort" >&2; exit 1;; esac
[ "$poort" -ge 1 ] && [ "$poort" -le 65535 ] || { echo "Serverpoort moet tussen 1 en 65535 liggen." >&2; exit 1; }
case "$bindadres" in 0.0.0.0|127.0.0.1) ;; *) echo "Ongeldig bindadres: $bindadres" >&2; exit 1;; esac
if [ ! -x "$bron/nzbstreamer" ] || [ ! -f "$bron/appsettings.json" ]; then
  echo "De buildmap mist nzbstreamer of appsettings.json: $bron" >&2
  exit 1
fi
if [ -f "$bron/nzbstreamer.runtimeconfig.json" ] || [ -f "$bron/libhostpolicy.so" ]; then
  for bestand in nzbstreamer.dll nzbstreamer.deps.json nzbstreamer.runtimeconfig.json; do
    if [ ! -s "$bron/$bestand" ]; then
      echo "Onvolledig .NET-releasepakket: $bestand ontbreekt in $bron." >&2
      exit 1
    fi
  done
fi

command -v apt-get >/dev/null 2>&1 || { echo "De serverinstallatie verwacht een Debian-LXC met apt-get." >&2; exit 1; }
apt-get update
DEBIAN_FRONTEND=noninteractive apt-get install -y 7zip par2 ffmpeg unzip ca-certificates wget curl python3 sudo

plugins=""
if [ -d "$bron/plugins" ]; then
  for zip in "$bron"/plugins/plugin-*.zip; do
    [ -f "$zip" ] || continue
    naam=${zip##*/}
    id=${naam#plugin-}
    id=${id%-*.zip}
    plugins="$plugins $id"
  done
fi
if [ -n "$plugins" ]; then
  if [ -z "$keuze" ] && [ -t 0 ]; then
    echo "Beschikbare plugins:$plugins"
    printf "Plugin-id's om mee te installeren, komma-gescheiden (leeg = geen): "
    IFS= read -r keuze || keuze=""
  fi
  if [ -n "$keuze" ]; then
    if [ ! -f "$bron/SHA256SUMS" ]; then echo "SHA256SUMS ontbreekt; pluginbestanden worden niet geïnstalleerd." >&2; exit 1; fi
    (cd "$bron" && sha256sum -c SHA256SUMS)
  fi
fi

runtimes=$(dotnet --list-runtimes 2>/dev/null || true)
if { [ -n "$keuze" ] || { [ -f "$bron/nzbstreamer.runtimeconfig.json" ] && [ ! -f "$bron/libhostpolicy.so" ]; }; } &&
   ! printf '%s\n' "$runtimes" | grep -q '^Microsoft.AspNetCore.App 10\.'; then
  . /etc/os-release
  if [ "$ID" != debian ]; then echo "ASP.NET Core Runtime 10 wordt hier alleen op Debian ondersteund." >&2; exit 1; fi
  case "$VERSION_ID" in 12|13) ;; *) echo "ASP.NET Core Runtime 10 wordt op Debian 12/13 geïnstalleerd; versie $VERSION_ID wordt niet ondersteund." >&2; exit 1;; esac
  pakket="$(mktemp)"
  wget -q "https://packages.microsoft.com/config/debian/$VERSION_ID/packages-microsoft-prod.deb" -O "$pakket"
  dpkg -i "$pakket"
  rm -f "$pakket"
  apt-get update
  DEBIAN_FRONTEND=noninteractive apt-get install -y aspnetcore-runtime-10.0
fi

id nzbstreamer >/dev/null 2>&1 || useradd --system --home /var/lib/nzbstreamer --shell /usr/sbin/nologin nzbstreamer
for apparaat in /dev/dri/renderD* /dev/dri/card* /dev/nvidia[0-9]*; do
  [ -c "$apparaat" ] || continue
  for groep in render video; do
    if getent group "$groep" >/dev/null; then usermod -aG "$groep" nzbstreamer; fi
  done
  break
done
install -d -o nzbstreamer -g nzbstreamer /var/lib/nzbstreamer /var/lib/nzbstreamer/download
install -d -m 755 /opt/NZBstreamer/Server
# De .NET-apphost laadt de DLL's en runtimebestanden naast het uitvoerbare bestand.
find "$bron" -mindepth 1 -maxdepth 1 \
  ! -name deploy ! -name plugins ! -name webclient ! -name SHA256SUMS \
  ! -name nzbstreamer ! -name appsettings.json \
  -exec cp -Rt /opt/NZBstreamer/Server/ -- {} +
install -m 755 "$bron/nzbstreamer" /opt/NZBstreamer/Server/nzbstreamer
install -m 644 "$bron/appsettings.json" /opt/NZBstreamer/Server/appsettings.json
install -m 644 "$(dirname "$0")/nzbstreamer.service" /etc/systemd/system/nzbstreamer.service
install -o root -g root -m 755 "$(dirname "$0")/nzbstreamer-update.sh" /usr/local/sbin/nzbstreamer-update
printf 'nzbstreamer ALL=(root) NOPASSWD: /usr/local/sbin/nzbstreamer-update *\n' > /etc/sudoers.d/nzbstreamer-update
chmod 440 /etc/sudoers.d/nzbstreamer-update
visudo -cf /etc/sudoers.d/nzbstreamer-update >/dev/null
printf 'ASPNETCORE_URLS=http://%s:%s\n' "$bindadres" "$poort" > /etc/nzbstreamer.env
chmod 600 /etc/nzbstreamer.env

if [ -n "$keuze" ]; then
  systemctl stop nzbstreamer 2>/dev/null || true
  install -d -o nzbstreamer -g nzbstreamer /var/lib/nzbstreamer/plugins
  oude_ifs=$IFS
  IFS=,
  for id in $keuze; do
    IFS=$oude_ifs
    case "$id" in ''|*[!a-z0-9-]*) echo "Ongeldig plugin-id: $id" >&2; exit 1;; esac
    zip=$(find "$bron/plugins" -maxdepth 1 -type f -name "plugin-$id-*.zip" -print -quit)
    [ -n "$zip" ] || { echo "Geen lokale ZIP gevonden voor plugin $id." >&2; exit 1; }
    tmp=$(mktemp -d)
    while IFS= read -r entry; do
      case "$entry" in /*|..|../*|*/../*|*\\*|[A-Za-z]:*) echo "Ongeldig pad in plugin-ZIP: $entry" >&2; rm -rf "$tmp"; exit 1;; esac
    done <<EOF_ENTRIES
$(unzip -Z -1 "$zip")
EOF_ENTRIES
    unzip -q "$zip" -d "$tmp"
    grep -Eq '"id"[[:space:]]*:[[:space:]]*"'"$id"'"' "$tmp/plugin.json" || { echo "Plugin-id in $zip komt niet overeen." >&2; rm -rf "$tmp"; exit 1; }
    doel="/var/lib/nzbstreamer/plugins/$id"
    oud="${doel}.oud"
    rm -rf "$oud"
    if [ -d "$doel" ]; then mv "$doel" "$oud"; fi
    if mv "$tmp" "$doel"; then rm -rf "$oud"; else [ ! -d "$oud" ] || mv "$oud" "$doel"; exit 1; fi
    chown -R nzbstreamer:nzbstreamer "$doel"
    IFS=,
  done
  IFS=$oude_ifs
fi

nieuwe_installatie=0
if [ ! -f /var/lib/nzbstreamer/settings.json ] && [ ! -f /var/lib/nzbstreamer/gebruikers.db ]; then nieuwe_installatie=1; fi
systemctl daemon-reload
systemctl enable --now nzbstreamer
systemctl restart nzbstreamer
for poging in $(seq 1 60); do
  if curl -fsS --max-time 2 "http://127.0.0.1:$poort/api/health" >/dev/null 2>&1; then break; fi
  if [ "$poging" -eq 60 ] || ! systemctl is-active --quiet nzbstreamer; then
    journalctl -u nzbstreamer -n 30 --no-pager >&2
    exit 1
  fi
  sleep 1
done
if [ -t 0 ] && [ "$nieuwe_installatie" -eq 1 ]; then
  printf "Wil je NZBstreamer nu instellen? [j/N] "
  IFS= read -r antwoord || antwoord=""
  case "$antwoord" in
    j|J|ja|JA)
      systemctl stop nzbstreamer
      if runuser -u nzbstreamer -- /opt/NZBstreamer/Server/nzbstreamer --wizard --Data /var/lib/nzbstreamer; then
        systemctl start nzbstreamer
      else
        echo "De wizard is niet afgerond; je kunt hem later uitvoeren met: systemctl stop nzbstreamer && runuser -u nzbstreamer -- /opt/NZBstreamer/Server/nzbstreamer --wizard --Data /var/lib/nzbstreamer && systemctl start nzbstreamer"
        systemctl start nzbstreamer
      fi
      ;;
  esac
fi
echo "NZBstreamer draait op $bindadres poort $poort"
