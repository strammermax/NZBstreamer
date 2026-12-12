#!/usr/bin/env bash

command -v curl >/dev/null || { echo "curl ontbreekt op de Proxmox-host." >&2; exit 1; }
werk="$(mktemp -d)"
trap 'rm -rf "$werk"' EXIT
mkdir -p "$werk/install"

vensters=0
if [ -t 0 ]; then
  if ! command -v whiptail >/dev/null; then
    echo "Installeer whiptail op de Proxmox-host (apt install whiptail)." >&2
    exit 1
  fi
  vensters=1
fi

venster() {
  REPLY=$(whiptail --title "NZBstreamer LXC" --cancel-button "Annuleren" "$@" 3>&1 1>&2 2>&3) || {
    echo "Installatie geannuleerd." >&2
    exit 1
  }
}

melding() {
  if [ "$vensters" -eq 1 ]; then
    venster --msgbox "$1" 9 66
  else
    echo "$1" >&2
  fi
}

lees_keuze() {
  local prompt="$1" standaard="$2" invoer
  if [ "$vensters" -eq 1 ]; then
    venster --inputbox "$prompt" 10 66 "$standaard"
    REPLY="${REPLY:-$standaard}"
    return
  fi
  printf '%s [%s]: ' "$prompt" "$standaard"
  IFS= read -r invoer || {
    echo "Geen invoer beschikbaar voor: $prompt" >&2
    exit 1
  }
  REPLY="${invoer:-$standaard}"
}

vraag_poort() {
  local prompt="$1" standaard="$2" waarde
  while :; do
    lees_keuze "$prompt" "$standaard"
    waarde="$REPLY"
    if [[ "$waarde" =~ ^[0-9]+$ ]] && [ "$waarde" -ge 1 ] && [ "$waarde" -le 65535 ]; then
      REPLY="$waarde"
      return
    fi
    melding "Vul een poortnummer tussen 1 en 65535 in."
  done
}

onderdeel="${ONDERDEEL:-}"
if [ -z "$onderdeel" ] && [ "$vensters" -eq 1 ]; then
  venster --menu "Wat wil je installeren?" 14 66 3 \
    server "Alleen server" client "Alleen client" beide "Server en client"
  onderdeel="$REPLY"
elif [ -z "$onderdeel" ]; then
  echo "Wat wil je installeren?"
  PS3="Keuze [1-3]: "
  select keuze in "Alleen server" "Alleen client" "Server en client"; do
    case "$REPLY" in
      1) onderdeel=server; break ;;
      2) onderdeel=client; break ;;
      3) onderdeel=beide; break ;;
      *) echo "Kies 1, 2 of 3." ;;
    esac
  done
fi
case "$onderdeel" in server|client|beide) ;; *) echo "ONDERDEEL moet server, client of beide zijn." >&2; exit 1;; esac

serverpoort=""
clientpoort=""
serveradres=""
if [ "$onderdeel" != client ]; then
  vraag_poort "Serverpoort" "${SERVER_PORT:-8100}"
  serverpoort="$REPLY"
fi
if [ "$onderdeel" != server ]; then
  while :; do
    vraag_poort "Clientpoort" "${CLIENT_PORT:-8080}"
    clientpoort="$REPLY"
    [ "$clientpoort" != "$serverpoort" ] && break
    melding "Server- en clientpoort moeten verschillend zijn."
  done
fi
if [ "$onderdeel" = client ]; then
  while :; do
    lees_keuze "Adres van de NZBstreamer-server (http[s]://host[:poort])" "${SERVER_URL:-}"
    serveradres="$REPLY"
    if [[ "$serveradres" =~ ^https?://([A-Za-z0-9.-]+|\[[0-9A-Fa-f:]+\])(:[0-9]{1,5})?$ ]]; then break; fi
    melding "Vul een geldig serveradres in, zonder pad of query."
  done
elif [ "$onderdeel" = beide ]; then
  serveradres="http://127.0.0.1:$serverpoort"
fi

serverplugins="${PLUGINS:-}"
if [ "$onderdeel" != client ] && [ "$vensters" -eq 1 ] && [ "${PLUGINS+x}" != x ]; then
  # De huidige releaseplugins draaien allemaal op de server.
  venster --separate-output --checklist \
    "Kies serverplugins met Spatie. Kies OK om verder te gaan, ook zonder selectie." 20 72 10 \
    boekenlezer "Boekenlezer" OFF \
    embystreamer "Emby Streamer" OFF \
    jellystreamer "Jellyfin Streamer" OFF \
    kodistreamer "Kodi Streamer" OFF \
    muziek "Muziek" OFF \
    ondertitels "Ondertitels" OFF \
    plexstreamer "Plex Streamer" OFF \
    sabnzbd "SABnzbd" OFF \
    trailer "Trailers" OFF \
    wensenlijst "Wensenlijst" OFF
  serverplugins="${REPLY//$'\n'/,}"
fi
if [ "$onderdeel" != server ] && [ "$vensters" -eq 1 ]; then
  melding "De webclient gebruikt de plugins van de gekoppelde server. Er zijn geen aparte clientplugins beschikbaar."
fi
if [[ -n "$serverplugins" && ! "$serverplugins" =~ ^[a-z0-9-]+(,[a-z0-9-]+)*$ ]]; then
  melding "PLUGINS moet een komma-gescheiden lijst van geldige plugin-ID's zijn."
  exit 1
fi

gpu_doorgeven=no
if [ "$onderdeel" != client ] && [ "$vensters" -eq 1 ]; then
  for apparaat in /dev/dri/renderD* /dev/nvidia[0-9]*; do
    [ -c "$apparaat" ] || continue
    gpu_naam="GPU (${apparaat##*/})"
    if [[ "$apparaat" = /dev/dri/* ]] && command -v lspci >/dev/null; then
      gpu_pci="$(readlink -f "/sys/class/drm/${apparaat##*/}/device")"
      gpu_model="$(lspci -s "${gpu_pci##*/}" -mm 2>/dev/null | awk -F '"' 'NR == 1 {print $4 " " $6}')"
      [ -z "${gpu_model// /}" ] || gpu_naam="$gpu_model"
    elif [[ "$apparaat" = /dev/nvidia* ]] && command -v nvidia-smi >/dev/null; then
      gpu_model="$(nvidia-smi --id="${apparaat#/dev/nvidia}" --query-gpu=name --format=csv,noheader 2>/dev/null)"
      [ -z "$gpu_model" ] || gpu_naam="$gpu_model"
    fi
    gpu_vraag="$(printf 'Gevonden GPU: %s\n\nMag NZBstreamer de GPU gebruiken?\n\nDit geeft toegang voor hardwaredecodering en videotranscoding, bijvoorbeeld van H.265 naar H.264. Deze release gebruikt de GPU daar nog niet voor.\n\nDe toegang is gedeeld met de Proxmox-host en andere containers. Bij gelijktijdig gebruik delen ze de capaciteit.' "$gpu_naam")"
    if whiptail --title "NZBstreamer LXC" --yes-button "Ja" --no-button "Nee" \
      --yesno "$gpu_vraag" 19 72; then
      gpu_doorgeven=yes
    else
      [ "$?" -eq 1 ] || exit 1
    fi
    break
  done
fi

cat > "$werk/install/nzbstreamer-install.sh" <<EOF_CONFIG
#!/usr/bin/env bash
onderdeel='$onderdeel'
serverpoort='$serverpoort'
clientpoort='$clientpoort'
serveradres='$serveradres'
serverplugins='$serverplugins'
EOF_CONFIG
cat >> "$werk/install/nzbstreamer-install.sh" <<'EOF_INSTALL'
source /dev/stdin <<<"$FUNCTIONS_FILE_PATH"
color
verb_ip6
catch_errors
setting_up_container
network_check
update_os

case "$(arch_resolve 'amd64' 'arm64')" in
  amd64) rid=linux-x64 ;;
  arm64) rid=linux-arm64 ;;
  *) echo "Deze CPU-architectuur wordt niet ondersteund." >&2; exit 1 ;;
esac

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
apt-get install -y ca-certificates curl python3 coreutils tar
curl -fsSL --retry 3 -H 'Accept: application/vnd.github+json' -H 'User-Agent: NZBstreamer-LXC-installer' \
  'https://api.github.com/repos/strammermax/NZBstreamer/releases?per_page=100' -o "$work/releases.json"
mapfile -t release_info < <(python3 - "$work/releases.json" "$rid" "$onderdeel" <<'PY'
import json, re, sys
with open(sys.argv[1], encoding="utf-8") as f:
    releases = json.load(f)
pattern = re.compile(r"^pc-v[0-9]+(?:\.[0-9]+){2,3}$")
releases = [r for r in releases if pattern.fullmatch(r.get("tag_name", "")) and not r.get("draft")]
if not releases:
    raise SystemExit("Geen NZBstreamer-release gevonden.")
release = max(releases, key=lambda r: tuple(int(p) for p in r["tag_name"][4:].split(".")))
names = [f"nzbstreamer-{release['tag_name'][4:]}-{sys.argv[2]}.tar.gz"]
assets = {a.get("name"): a for a in release.get("assets", [])}
print(release["tag_name"])
for name in names:
    asset = assets.get(name)
    if not asset or not re.fullmatch(r"sha256:[0-9a-fA-F]{64}", asset.get("digest", "")):
        raise SystemExit(f"Release {release['tag_name']} mist {name} of een geldige SHA-256.")
    print(name)
    print(asset["browser_download_url"])
    print(asset["digest"][7:])
PY
)
[ "${#release_info[@]}" -ge 4 ] || { echo "Kon de nieuwste release niet bepalen." >&2; exit 1; }

download_asset() {
  local name="$1" url="$2" digest="$3" doel="$4"
  msg_info "Downloading $name"
  curl -fL --retry 3 -H 'User-Agent: NZBstreamer-LXC-installer' "$url" -o "$doel"
  echo "$digest  $doel" | sha256sum --check --status || { echo "SHA-256-controle van $name is mislukt." >&2; exit 1; }
  msg_ok "Verified $name"
}

serverpakket="$work/server.tar.gz"
download_asset "${release_info[1]}" "${release_info[2]}" "${release_info[3]}" "$serverpakket"
mkdir -p "$work/server"
tar -xzf "$serverpakket" -C "$work/server"
if [ -f "$work/server/nzbstreamer" ]; then chmod +x "$work/server/nzbstreamer"; fi

if [ "$onderdeel" != client ]; then
  installer="$work/server/deploy/lxc/install.sh"
  [ -f "$installer" ] || { echo "Release mist deploy/lxc/install.sh." >&2; exit 1; }
  if [ "${release_info[0]}" = pc-v2026.12.09.5 ]; then
    # Deze release bevat de .NET-bestanden, maar het verpakte installatiescript kopieert ze niet.
    curl -fsSL --retry 3 'https://raw.githubusercontent.com/strammermax/NZBstreamer/1360301dbcf03a3da6ce7b75f4a05486a631567a/deploy/lxc/install.sh' \
      -o "$installer" || exit 1
  fi
  bash "$installer" "$work/server" "$serverplugins" "$serverpoort" 0.0.0.0 </dev/null || exit 1
  install -d -o nzbstreamer -g nzbstreamer /var/lib/nzbstreamer/download
fi

if [ "$onderdeel" != server ]; then
  [ -f "$work/server/wwwroot/index.html" ] || { echo "Release mist de webclient in wwwroot." >&2; exit 1; }
  [ -f "$work/server/deploy/lxc/install-client.sh" ] || { echo "Release mist deploy/lxc/install-client.sh." >&2; exit 1; }
  bash "$work/server/deploy/lxc/install-client.sh" "$work/server/wwwroot" "$clientpoort" "$serveradres" || exit 1
  if [ "$onderdeel" = beide ]; then
    curl -fsS --max-time 5 "http://127.0.0.1:$clientpoort/api/health" >/dev/null || exit 1
  fi
fi

ip="$(hostname -I | awk '{print $1}')"
if [ "$onderdeel" != client ]; then echo "NZBstreamer-server: http://$ip:$serverpoort"; fi
if [ "$onderdeel" != server ]; then echo "NZBstreamer-client: http://$ip:$clientpoort"; fi
motd_ssh
customize
cleanup_lxc

# Een laat profielscript plaatst de adressen onder de containerbanner.
{
  printf "serverpoort='%s'\nclientpoort='%s'\n" "$serverpoort" "$clientpoort"
  cat <<'EOF_LOGIN'
case "$-" in
  *i*)
    nzb_adres=$(hostname -I 2>/dev/null | awk '{print $1}')
    if [ -n "$nzb_adres" ]; then
      case "$nzb_adres" in *:*) nzb_adres="[$nzb_adres]" ;; esac
      if [ -n "$serverpoort" ]; then
        nzb_status=Offline
        if curl --fail-early -fsS --max-time 2 \
          "http://127.0.0.1:$serverpoort/api/health" \
          "http://127.0.0.1:$serverpoort/api/aanmelden/status" >/dev/null 2>&1; then
          nzb_status=Online
        fi
        printf '  Server: http://%s:%s [%s]\n' "$nzb_adres" "$serverpoort" "$nzb_status"
      fi
      if [ -n "$clientpoort" ]; then
        nzb_status=Offline
        if curl -fsS --max-time 2 "http://127.0.0.1:$clientpoort/api/aanmelden/status" >/dev/null 2>&1; then
          nzb_status=Online
        fi
        printf '  Client: http://%s:%s [%s]\n' "$nzb_adres" "$clientpoort" "$nzb_status"
      fi
    fi
    unset nzb_adres nzb_status
    ;;
esac
unset serverpoort clientpoort
EOF_LOGIN
} > /etc/profile.d/zz-nzbstreamer-adressen.sh || exit 1
EOF_INSTALL

export COMMUNITY_SCRIPTS_ROOT="$werk"
_cs_boot="${COMMUNITY_SCRIPTS_CORE_DIR:-$(dirname "${BASH_SOURCE[0]}")/../../core}/core/build.func"
if [ -r "$_cs_boot" ]; then
  source "$_cs_boot" || exit 1
else
  _cs_build="$(curl -fsSL "${COMMUNITY_SCRIPTS_CORE_URL:-https://raw.githubusercontent.com/community-scripts/core/main}/core/build.func")" || exit 1
  source /dev/stdin <<<"$_cs_build" || exit 1
fi

APP="NZBstreamer"
var_install="nzbstreamer-install"
var_tags="media"
var_cpu="2"
var_ram="2048"
var_disk="16"
var_os="debian"
var_version="13"
var_arm64="yes"
var_unprivileged="1"
var_gpu="$gpu_doorgeven"

# De wizard roept deze functie ook aan bij het wisselen van scherm.
header_info() {
  printf '\n%s\n\n' "$APP"
}

header_info "$APP"
variables
color
catch_errors

update_script() {
  echo "Werk NZBstreamer bij via de webinterface."
  exit 0
}

# De Community Scripts-wizard kiest opslag, netwerk en containerinstellingen.
# Pas daarna voert build_container de installatie in de nieuwe LXC uit.
start || exit 1
build_container || exit 1
description
msg_ok "NZBstreamer is geïnstalleerd."
adres="$IP"
if [[ "$adres" == *:* ]]; then adres="[$adres]"; fi
if [ "$onderdeel" != client ]; then echo "Server  http://$adres:$serverpoort"; fi
if [ "$onderdeel" != server ]; then echo "Client  http://$adres:$clientpoort"; fi
