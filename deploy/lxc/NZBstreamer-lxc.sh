#!/usr/bin/env bash
# Maak een NZBstreamer-LXC op een Proxmox-host en installeer een voorbereide Linux-build.
# Gebruik vanuit de NZBstreamer-checkout op de Proxmox-node:
#   BUILD=/pad/naar/linux-x64 bash deploy/lxc/NZBstreamer-lxc.sh
#   CTID=140 IP=192.168.20.140/24 GW=192.168.20.1 BUILD=/pad/naar/linux-x64 bash deploy/lxc/NZBstreamer-lxc.sh
#   ONDERDEEL=beide BUILD=/pad/naar/linux-x64 WEB_BUILD=/pad/naar/web/dist bash deploy/lxc/NZBstreamer-lxc.sh
# BUILD bevat de uitgepakte linux-x64 of linux-arm64 publicatie uit een releasepakket.
# ONDERDEEL: server (server met ingebouwde webclient), client (Nginx-webclient) of beide (aparte poorten).
# Optioneel: CTID, NAAM, OPSLAG, SCHIJF (GB), RAM (MB), CPU, BRUG, IP, GW,
# TEMPLATE, TEMPLATE_OPSLAG, PLUGINS, SERVER_PORT, CLIENT_PORT, SERVER_URL.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT"
command -v pct >/dev/null || { echo "Dit script moet op een Proxmox-host draaien (pct ontbreekt)." >&2; exit 1; }

if [ -z "${ONDERDEEL:-}" ]; then
  if [ -t 0 ]; then
    echo "Wat wil je in de nieuwe LXC installeren?"
    select antwoord in "Server" "Client" "Allebei"; do
      case "$antwoord" in Server) ONDERDEEL=server; break;; Client) ONDERDEEL=client; break;; Allebei) ONDERDEEL=beide; break;; esac
      echo "Kies 1, 2 of 3."
    done
  else
    echo "Zet ONDERDEEL op server, client of beide." >&2
    exit 1
  fi
fi
case "$ONDERDEEL" in allebei|both) ONDERDEEL=beide;; esac
case "$ONDERDEEL" in server|client|beide) ;; *) echo "ONDERDEEL moet server, client of allebei zijn." >&2; exit 1;; esac

vraag() {
  local naam="$1" standaard="$2" prompt="$3" huidig
  local -n variabele="$naam"
  huidig="${variabele:-}"
  [ -n "$huidig" ] && return
  if [ -t 0 ]; then
    printf '%s [%s]: ' "$prompt" "$standaard"
    IFS= read -r huidig || huidig=""
  fi
  variabele="${huidig:-$standaard}"
}

if [ "$ONDERDEEL" != client ]; then vraag SERVER_PORT 8100 "Serverpoort"; fi
if [ "$ONDERDEEL" != server ]; then vraag CLIENT_PORT 8080 "Clientpoort"; fi
if [ "$ONDERDEEL" = client ]; then vraag SERVER_URL "" "Adres van de NZBstreamer-server (http[s]://host:poort)"; fi
if [ "$ONDERDEEL" = beide ]; then SERVER_URL="http://127.0.0.1:${SERVER_PORT}"; fi
if [ "$ONDERDEEL" = beide ] && [ "$SERVER_PORT" = "$CLIENT_PORT" ]; then
  echo "Server- en clientpoort moeten verschillend zijn." >&2
  exit 1
fi
controleer_poort() {
  case "$1" in ''|*[!0-9]*) return 1;; esac
  [ "$1" -ge 1 ] && [ "$1" -le 65535 ]
}
if [ "$ONDERDEEL" != client ] && ! controleer_poort "$SERVER_PORT"; then echo "Ongeldige SERVER_PORT: $SERVER_PORT" >&2; exit 1; fi
if [ "$ONDERDEEL" != server ] && ! controleer_poort "$CLIENT_PORT"; then echo "Ongeldige CLIENT_PORT: $CLIENT_PORT" >&2; exit 1; fi
if [ "$ONDERDEEL" = client ]; then
  printf '%s\n' "$SERVER_URL" | grep -Eq '^https?://([A-Za-z0-9.-]+|\[[0-9A-Fa-f:]+\])(:[0-9]{1,5})?$' || {
    echo "SERVER_URL moet http[s]://host[:poort] zijn, zonder pad of query." >&2
    exit 1
  }
fi

if [ "$ONDERDEEL" != client ]; then
  BUILD="$(cd "${BUILD:-$ROOT/dist/linux-x64}" 2>/dev/null && pwd)" || {
    echo "Geef BUILD op met het pad naar een uitgepakte linux-x64/linux-arm64-build." >&2
    exit 1
  }
  for bestand in nzbstreamer appsettings.json; do
    [ -f "$BUILD/$bestand" ] || { echo "Buildmap mist $bestand: $BUILD" >&2; exit 1; }
  done
  [ -x "$BUILD/nzbstreamer" ] || { echo "nzbstreamer is niet uitvoerbaar in $BUILD." >&2; exit 1; }
fi
if [ "$ONDERDEEL" != server ]; then
  WEB_BUILD="$(cd "${WEB_BUILD:-$ROOT/web/dist}" 2>/dev/null && pwd)" || {
    echo "Geef WEB_BUILD op met een gebouwde webclientmap (bevat index.html)." >&2
    exit 1
  }
  [ -f "$WEB_BUILD/index.html" ] || { echo "Webclientmap mist index.html: $WEB_BUILD" >&2; exit 1; }
  if [ "$ONDERDEEL" = client ] && [ -z "$SERVER_URL" ]; then
    echo "Vul SERVER_URL in voor een client-LXC." >&2
    exit 1
  fi
fi

CTID="${CTID:-$(pvesh get /cluster/nextid)}"
NAAM="${NAAM:-nzbstreamer-${ONDERDEEL}}"
OPSLAG="${OPSLAG:-local-lvm}"
if [ "$ONDERDEEL" = client ]; then
  SCHIJF="${SCHIJF:-4}"
  RAM="${RAM:-512}"
  CPU="${CPU:-1}"
else
  SCHIJF="${SCHIJF:-16}"
  RAM="${RAM:-2048}"
  CPU="${CPU:-2}"
fi
BRUG="${BRUG:-vmbr0}"
IP="${IP:-dhcp}"
TEMPLATE_OPSLAG="${TEMPLATE_OPSLAG:-local}"
PLUGINS="${PLUGINS:-}"

if [ -z "${TEMPLATE:-}" ]; then
  pveam update >/dev/null
  arch="$(dpkg --print-architecture)"
  template="$(pveam available --section system | awk '{print $2}' | grep -E '^debian-1[23]-standard' | grep "_${arch}." | sort -V | tail -1)"
  [ -n "$template" ] || { echo "Geen Debian 12/13-template voor architectuur $arch gevonden." >&2; exit 1; }
  if ! pveam list "$TEMPLATE_OPSLAG" | grep -Fq "$template"; then
    pveam download "$TEMPLATE_OPSLAG" "$template"
  fi
  TEMPLATE="$TEMPLATE_OPSLAG:vztmpl/$template"
fi

net="name=eth0,bridge=$BRUG,ip=$IP"
if [ "$IP" != dhcp ] && [ -n "${GW:-}" ]; then net="$net,gw=$GW"; fi
echo "==> LXC $CTID ($NAAM) maken van $TEMPLATE"
pct create "$CTID" "$TEMPLATE" --hostname "$NAAM" --cores "$CPU" --memory "$RAM" --swap 512 \
  --rootfs "$OPSLAG:$SCHIJF" --net0 "$net" --unprivileged 1 --onboot 1 --start 1
sleep 8

werk="$(mktemp -d)"
temp_tar="$(mktemp)"
trap 'rm -rf "$werk"; rm -f "$temp_tar"' EXIT
if [ "$ONDERDEEL" != client ]; then
  cp -a "$BUILD/." "$werk/"
  mkdir -p "$werk/deploy/lxc"
  cp "$ROOT/deploy/lxc/install.sh" "$ROOT/deploy/lxc/nzbstreamer.service" "$werk/deploy/lxc/"
fi
if [ "$ONDERDEEL" != server ]; then
  mkdir -p "$werk/webclient" "$werk/deploy/lxc"
  cp -a "$WEB_BUILD/." "$werk/webclient/"
  cp "$ROOT/deploy/lxc/install-client.sh" "$werk/deploy/lxc/"
fi
tar -czf "$temp_tar" -C "$werk" .
echo "==> Installatiebestanden naar LXC $CTID kopiëren"
pct push "$CTID" "$temp_tar" /tmp/nzbstreamer-lxc.tgz
pct exec "$CTID" -- mkdir -p /tmp/nzbstreamer-lxc
pct exec "$CTID" -- tar -xzf /tmp/nzbstreamer-lxc.tgz -C /tmp/nzbstreamer-lxc
if [ "$ONDERDEEL" != client ]; then
  bind="0.0.0.0"
  if [ "$ONDERDEEL" = beide ]; then bind="0.0.0.0"; fi
  echo "==> NZBstreamer-server installeren op poort $SERVER_PORT"
  pct exec "$CTID" -- bash /tmp/nzbstreamer-lxc/deploy/lxc/install.sh /tmp/nzbstreamer-lxc "$PLUGINS" "$SERVER_PORT" "$bind"
fi
if [ "$ONDERDEEL" != server ]; then
  echo "==> Webclient installeren op poort $CLIENT_PORT"
  pct exec "$CTID" -- bash /tmp/nzbstreamer-lxc/deploy/lxc/install-client.sh /tmp/nzbstreamer-lxc/webclient "$CLIENT_PORT" "$SERVER_URL"
fi
pct exec "$CTID" -- rm -rf /tmp/nzbstreamer-lxc /tmp/nzbstreamer-lxc.tgz
echo "LXC $CTID klaar ($ONDERDEEL)."
CT_IP="$(pct exec "$CTID" -- hostname -I | awk '{print $1}')"
[ -n "$CT_IP" ] || CT_IP="${IP%/*}"
[ "$ONDERDEEL" = server ] && echo "Server + ingebouwde webclient: http://$CT_IP:$SERVER_PORT"
[ "$ONDERDEEL" = client ] && echo "Webclient: http://$CT_IP:$CLIENT_PORT (API via $SERVER_URL)"
[ "$ONDERDEEL" = beide ] && echo "Server: http://$CT_IP:$SERVER_PORT · aparte webclient: http://$CT_IP:$CLIENT_PORT"
