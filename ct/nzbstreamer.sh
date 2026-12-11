#!/usr/bin/env bash
# NZBstreamer gebruikt de Community Scripts-wizard voor de LXC.
export COMMUNITY_SCRIPTS_URL="${COMMUNITY_SCRIPTS_URL:-https://raw.githubusercontent.com/strammermax/NZBstreamer/main}"
export COMMUNITY_SCRIPTS_CORE_URL="${COMMUNITY_SCRIPTS_CORE_URL:-https://raw.githubusercontent.com/community-scripts/core/main}"
core="${COMMUNITY_SCRIPTS_CORE_DIR:-$(dirname "${BASH_SOURCE[0]}")/../../core}/core/build.func"
if [[ -r "$core" ]]; then
  source "$core" || exit 1
else
  bouwfuncties="$(curl -fsSL "$COMMUNITY_SCRIPTS_CORE_URL/core/build.func")" || exit 1
  source /dev/stdin <<<"$bouwfuncties" || exit 1
fi

APP="NZBstreamer"
var_tags="${var_tags:-media}"
var_os="${var_os:-debian}"
var_version="${var_version:-12}"
var_arm64="${var_arm64:-yes}"
var_unprivileged="${var_unprivileged:-1}"
var_gpu="${var_gpu:-no}"

if command -v pct >/dev/null; then
  launcher="$(dirname "${BASH_SOURCE[0]}")/../deploy/lxc/NZBstreamer-lxc.sh"
  if [[ -f "$launcher" ]]; then
    keuze="$(bash "$launcher" --configure)" || exit 1
  else
    launcher="$(curl -fsSL --retry 3 "$COMMUNITY_SCRIPTS_URL/deploy/lxc/NZBstreamer-lxc.sh")" || exit 1
    keuze="$(bash -c "$launcher" -- --configure)" || exit 1
  fi
  mapfile -t configuratie <<<"$keuze"
  export ONDERDEEL="${configuratie[0]}" SERVER_PORT="${configuratie[1]:-}"
  export CLIENT_PORT="${configuratie[2]:-}" SERVER_URL="${configuratie[3]:-}"
  mode="${mode:-advanced}"
fi

if [[ "${ONDERDEEL:-server}" == client ]]; then
  var_cpu="${var_cpu:-1}"
  var_ram="${var_ram:-512}"
  var_disk="${var_disk:-4}"
else
  var_cpu="${var_cpu:-2}"
  var_ram="${var_ram:-2048}"
  var_disk="${var_disk:-16}"
fi

header_info "$APP"
variables
color
catch_errors

update_script() {
  echo "Werk NZBstreamer-server bij via de webinterface."
  exit 0
}

start
build_container
description
msg_ok "NZBstreamer is geïnstalleerd."
adres="$IP"
if [[ "$adres" == *:* ]]; then adres="[$adres]"; fi
if [[ "$ONDERDEEL" != client ]]; then echo "Server  http://$adres:$SERVER_PORT"; fi
if [[ "$ONDERDEEL" != server ]]; then echo "Client  http://$adres:$CLIENT_PORT"; fi
