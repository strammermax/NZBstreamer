#!/usr/bin/env bash
# Maak een NZBstreamer-LXC op een Proxmox-host met de nieuwste GitHub-release.
# Gebruik vanuit de repository:
#   bash deploy/lxc/NZBstreamer-lxc.sh
# Of geef lokaal een uitgepakte build mee:
#   BUILD=/pad/naar/linux-x64 bash deploy/lxc/NZBstreamer-lxc.sh
#   CTID=140 IP=192.168.20.140/24 GW=192.168.20.1 BUILD=/pad/naar/linux-x64 bash deploy/lxc/NZBstreamer-lxc.sh
#   ONDERDEEL=beide BUILD=/pad/naar/linux-x64 WEB_BUILD=/pad/naar/web/dist bash deploy/lxc/NZBstreamer-lxc.sh
# Zonder BUILD haalt het script de nieuwste pc-v GitHub-release op en controleert de SHA-256-digest.
# ONDERDEEL: server (server met ingebouwde webclient), client (Nginx-webclient) of beide (aparte poorten).
# Optioneel: CTID, NAAM, OPSLAG, SCHIJF (GB), RAM (MB), CPU, BRUG, IP, GW,
# TEMPLATE, TEMPLATE_OPSLAG, PLUGINS, SERVER_PORT, CLIENT_PORT, SERVER_URL.
set -euo pipefail
SCRIPT_FILE="${BASH_SOURCE[0]-${0:-}}"
SCRIPT_ROOT="$(cd "$(dirname "$SCRIPT_FILE")/../.." 2>/dev/null && pwd || true)"
ROOT=""
if [ -f "$SCRIPT_ROOT/deploy/lxc/install.sh" ]; then ROOT="$SCRIPT_ROOT"; cd "$ROOT"; fi
modus="${1:-}"
if [ "$modus" != --install-in-container ] && [ "$modus" != --configure ]; then
  command -v pct >/dev/null || { echo "Dit script moet op een Proxmox-host draaien (pct ontbreekt)." >&2; exit 1; }
fi

if [ -z "${ONDERDEEL:-}" ]; then
  if [ -t 0 ]; then
    echo "Wat wil je in de nieuwe LXC installeren?" >&2
    select antwoord in "Server" "Client" "Allebei"; do
      case "$antwoord" in Server) ONDERDEEL=server; break;; Client) ONDERDEEL=client; break;; Allebei) ONDERDEEL=beide; break;; esac
      echo "Kies 1, 2 of 3." >&2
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
    printf '%s [%s]: ' "$prompt" "$standaard" >&2
    IFS= read -r huidig || huidig=""
  fi
  variabele="${huidig:-$standaard}"
}

if [ "$ONDERDEEL" != client ]; then vraag SERVER_PORT 8100 "Serverpoort"; fi
if [ "$ONDERDEEL" != server ]; then vraag CLIENT_PORT 8080 "Clientpoort"; fi
if [ "$ONDERDEEL" = client ]; then vraag SERVER_URL "" "Adres van de NZBstreamer-server (http[s]://host:poort)"; fi
normaliseer_poort() {
  local -n poort="$1"
  if ! [[ "$poort" =~ ^[0-9]{1,5}$ ]] || (( 10#$poort < 1 || 10#$poort > 65535 )); then
    echo "Ongeldige $1: $poort (gebruik 1 t/m 65535)." >&2
    exit 1
  fi
  poort="$((10#$poort))"
}
if [ "$ONDERDEEL" != client ]; then normaliseer_poort SERVER_PORT; fi
if [ "$ONDERDEEL" != server ]; then normaliseer_poort CLIENT_PORT; fi
if [ "$ONDERDEEL" = beide ]; then
  if [ "$SERVER_PORT" = "$CLIENT_PORT" ]; then
    echo "Server- en clientpoort moeten verschillend zijn." >&2
    exit 1
  fi
  SERVER_URL="http://127.0.0.1:${SERVER_PORT}"
fi
if [ "$ONDERDEEL" = client ]; then
  patroon='^https?://([A-Za-z0-9.-]+|\[[0-9A-Fa-f:]+\])(:([0-9]{1,5}))?$'
  [[ "$SERVER_URL" =~ $patroon ]] || {
    echo "SERVER_URL moet http[s]://host[:poort] zijn, zonder pad of query." >&2
    exit 1
  }
  upstream_poort="${BASH_REMATCH[3]}"
  if [ -n "$upstream_poort" ]; then normaliseer_poort upstream_poort; fi
fi
if [ "$modus" = --configure ]; then
  printf '%s\n' "$ONDERDEEL" "${SERVER_PORT:-}" "${CLIENT_PORT:-}" "${SERVER_URL:-}"
  exit
fi

werk="$(mktemp -d)"
opruimen() { rm -rf "$werk"; }
trap opruimen EXIT

if [ -z "${BUILD:-}" ]; then
  command -v curl >/dev/null || { echo "curl ontbreekt; installeer curl of geef BUILD op." >&2; exit 1; }
  command -v python3 >/dev/null || { echo "python3 ontbreekt; installeer python3 of geef BUILD op." >&2; exit 1; }
  command -v sha256sum >/dev/null || { echo "sha256sum ontbreekt; installeer coreutils." >&2; exit 1; }
  arch="$(dpkg --print-architecture)"
  case "$arch" in amd64) rid=linux-x64;; arm64) rid=linux-arm64;; *) echo "Proxmox-architectuur niet ondersteund: $arch" >&2; exit 1;; esac
  api="$werk/releases.json"
  curl -fsSL --retry 3 -H 'Accept: application/vnd.github+json' -H 'User-Agent: NZBstreamer-LXC-installer' \
    'https://api.github.com/repos/strammermax/NZBstreamer/releases?per_page=100' -o "$api"
  release_info="$(python3 - "$api" "$rid" <<'PY'
import json, re, sys
with open(sys.argv[1], encoding='utf-8') as f:
    releases = json.load(f)
pattern = re.compile(r'^pc-v[0-9]+(?:\.[0-9]+){2,3}$')
releases = [r for r in releases if pattern.fullmatch(r.get('tag_name', '')) and not r.get('draft')]
if not releases:
    raise SystemExit('Geen NZBstreamer-release gevonden op GitHub.')
def version(release):
    return tuple(int(part) for part in release['tag_name'][4:].split('.'))
release = max(releases, key=version)
name = f"nzbstreamer-{release['tag_name'][4:]}-{sys.argv[2]}.tar.gz"
asset = next((a for a in release.get('assets', []) if a.get('name') == name), None)
if not asset:
    raise SystemExit(f"Release {release['tag_name']} mist {name}.")
digest = asset.get('digest', '')
if not re.fullmatch(r'sha256:[0-9a-fA-F]{64}', digest):
    raise SystemExit(f"Release {release['tag_name']} heeft geen geldige SHA-256 voor {name}.")
url = asset.get('browser_download_url', '')
prefix = 'https://github.com/strammermax/NZBstreamer/releases/download/'
if not url.startswith(prefix):
    raise SystemExit('Releasebestand heeft een onverwachte download-URL.')
print(release['tag_name'], name, url, digest[7:], sep='\t')
PY
  )"
  IFS=$'\t' read -r release_tag asset_name asset_url expected_digest <<< "$release_info"
  pakket="$werk/$asset_name"
  echo "==> NZBstreamer $release_tag ($rid) van GitHub ophalen"
  curl -fL --retry 3 -H 'User-Agent: NZBstreamer-LXC-installer' "$asset_url" -o "$pakket"
  echo "$expected_digest  $pakket" | sha256sum --check --status || { echo "SHA-256-controle van de release is mislukt." >&2; exit 1; }
  BUILD="$werk/build"
  mkdir -p "$BUILD"
  tar -xzf "$pakket" -C "$BUILD"
fi
BUILD="$(cd "$BUILD" 2>/dev/null && pwd)" || {
  echo "Geef BUILD op met het pad naar een uitgepakte linux-x64/linux-arm64-build." >&2
  exit 1
}
if [ "$ONDERDEEL" != client ]; then
  for bestand in nzbstreamer appsettings.json; do
    [ -f "$BUILD/$bestand" ] || { echo "Buildmap mist $bestand: $BUILD" >&2; exit 1; }
  done
fi
if [ "$ONDERDEEL" != server ]; then
  web_bron="${WEB_BUILD:-}"
  if [ -z "$web_bron" ]; then
    if [ -f "$BUILD/wwwroot/index.html" ]; then web_bron="$BUILD/wwwroot"
    elif [ -n "$ROOT" ] && [ -f "$ROOT/web/dist/index.html" ]; then web_bron="$ROOT/web/dist"
    fi
  fi
  WEB_BUILD="$(cd "$web_bron" 2>/dev/null && pwd)" || {
    echo "Geef WEB_BUILD op met een gebouwde webclientmap (bevat index.html)." >&2
    exit 1
  }
  [ -f "$WEB_BUILD/index.html" ] || { echo "Webclientmap mist index.html: $WEB_BUILD" >&2; exit 1; }
  if [ "$ONDERDEEL" = client ] && [ -z "$SERVER_URL" ]; then
    echo "Vul SERVER_URL in voor een client-LXC." >&2
    exit 1
  fi
fi

stage="$werk/installatie"
helper_dir="$BUILD/deploy/lxc"
if [ -n "$ROOT" ]; then helper_dir="$ROOT/deploy/lxc"; fi
mkdir -p "$stage/deploy/lxc"
if [ "$ONDERDEEL" != client ]; then
  for bestand in install.sh nzbstreamer.service nzbstreamer-update.sh; do
    [ -f "$helper_dir/$bestand" ] || { echo "LXC-build mist deploy/lxc/$bestand." >&2; exit 1; }
  done
  cp -a "$BUILD/." "$stage/"
  chmod +x "$stage/nzbstreamer"
  for bestand in install.sh nzbstreamer.service nzbstreamer-update.sh; do
    install -m 644 "$helper_dir/$bestand" "$stage/deploy/lxc/$bestand"
  done
fi
if [ "$ONDERDEEL" != server ]; then
  [ -f "$helper_dir/install-client.sh" ] || { echo "LXC-build mist deploy/lxc/install-client.sh." >&2; exit 1; }
  mkdir -p "$stage/webclient"
  cp -a "$WEB_BUILD/." "$stage/webclient/"
  install -m 644 "$helper_dir/install-client.sh" "$stage/deploy/lxc/install-client.sh"
fi
if [ "$modus" = --install-in-container ]; then
  if [ "$ONDERDEEL" != client ]; then
    bash "$stage/deploy/lxc/install.sh" "$stage" "${PLUGINS:-}" "$SERVER_PORT"
  fi
  if [ "$ONDERDEEL" != server ]; then
    bash "$stage/deploy/lxc/install-client.sh" "$stage/webclient" "$CLIENT_PORT" "$SERVER_URL"
  fi
  exit
fi

temp_tar="$werk/installatie.tgz"
tar -czf "$temp_tar" -C "$stage" .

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
for ((poging = 0; poging < 60; poging++)); do
  if pct exec "$CTID" -- systemctl show --property=SystemState >/dev/null 2>&1; then break; fi
  sleep 1
done
if (( poging == 60 )); then
  echo "LXC $CTID is niet op tijd opgestart." >&2
  exit 1
fi
echo "==> Installatiebestanden naar LXC $CTID kopiëren"
pct push "$CTID" "$temp_tar" /tmp/nzbstreamer-lxc.tgz
pct exec "$CTID" -- mkdir -p /tmp/nzbstreamer-lxc
pct exec "$CTID" -- tar -xzf /tmp/nzbstreamer-lxc.tgz -C /tmp/nzbstreamer-lxc
if [ "$ONDERDEEL" != client ]; then
  echo "==> NZBstreamer-server installeren op poort $SERVER_PORT"
  pct exec "$CTID" -- bash /tmp/nzbstreamer-lxc/deploy/lxc/install.sh /tmp/nzbstreamer-lxc "$PLUGINS" "$SERVER_PORT"
fi
if [ "$ONDERDEEL" != server ]; then
  echo "==> Webclient installeren op poort $CLIENT_PORT"
  pct exec "$CTID" -- bash /tmp/nzbstreamer-lxc/deploy/lxc/install-client.sh /tmp/nzbstreamer-lxc/webclient "$CLIENT_PORT" "$SERVER_URL"
fi
pct exec "$CTID" -- rm -rf /tmp/nzbstreamer-lxc /tmp/nzbstreamer-lxc.tgz
echo "LXC $CTID klaar ($ONDERDEEL)."
CT_IP="$(pct exec "$CTID" -- hostname -I | awk '{print $1}')"
[ -n "$CT_IP" ] || CT_IP="${IP%/*}"
case "$ONDERDEEL" in
  server) echo "Server + ingebouwde webclient: http://$CT_IP:$SERVER_PORT";;
  client) echo "Webclient: http://$CT_IP:$CLIENT_PORT (API via $SERVER_URL)";;
  beide) echo "Server: http://$CT_IP:$SERVER_PORT · aparte webclient: http://$CT_IP:$CLIENT_PORT";;
esac
