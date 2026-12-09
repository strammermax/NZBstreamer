#!/usr/bin/env bash
# Maak een NZBstreamer-LXC op een Proxmox-host en installeer een voorbereide Linux-build.
# Gebruik vanuit de NZBstreamer-checkout op de Proxmox-node:
#   BUILD=/pad/naar/linux-x64 bash deploy/lxc/maak-lxc.sh
#   CTID=140 IP=192.168.20.140/24 GW=192.168.20.1 BUILD=/pad/naar/linux-x64 bash deploy/lxc/maak-lxc.sh
# BUILD bevat de uitgepakte linux-x64 of linux-arm64 publicatie uit een releasepakket.
# Optioneel: CTID, NAAM, OPSLAG, SCHIJF (GB), RAM (MB), CPU, BRUG, IP, GW,
# TEMPLATE, TEMPLATE_OPSLAG, PLUGINS (komma-gescheiden plugin-id's).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT"
command -v pct >/dev/null || { echo "Dit script moet op een Proxmox-host draaien (pct ontbreekt)." >&2; exit 1; }

BUILD="$(cd "${BUILD:-$ROOT/dist/linux-x64}" 2>/dev/null && pwd)" || {
  echo "Geef BUILD op met het pad naar een uitgepakte linux-x64/linux-arm64-build." >&2
  exit 1
}
for bestand in nzbstreamer appsettings.json; do
  [ -f "$BUILD/$bestand" ] || { echo "Buildmap mist $bestand: $BUILD" >&2; exit 1; }
done
[ -x "$BUILD/nzbstreamer" ] || { echo "nzbstreamer is niet uitvoerbaar in $BUILD." >&2; exit 1; }

CTID="${CTID:-$(pvesh get /cluster/nextid)}"
NAAM="${NAAM:-nzbstreamer}"
OPSLAG="${OPSLAG:-local-lvm}"
SCHIJF="${SCHIJF:-16}"
RAM="${RAM:-2048}"
CPU="${CPU:-2}"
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
cp -a "$BUILD/." "$werk/"
mkdir -p "$werk/deploy/lxc"
cp "$ROOT/deploy/lxc/install.sh" "$ROOT/deploy/lxc/nzbstreamer.service" "$werk/deploy/lxc/"
tar -czf "$temp_tar" -C "$werk" .
echo "==> Linux-build naar LXC $CTID kopiëren"
pct push "$CTID" "$temp_tar" /tmp/nzbstreamer-linux-build.tgz
pct exec "$CTID" -- mkdir -p /tmp/nzbstreamer-linux-build
pct exec "$CTID" -- tar -xzf /tmp/nzbstreamer-linux-build.tgz -C /tmp/nzbstreamer-linux-build
echo "==> NZBstreamer installeren"
pct exec "$CTID" -- bash /tmp/nzbstreamer-linux-build/deploy/lxc/install.sh /tmp/nzbstreamer-linux-build "$PLUGINS"
pct exec "$CTID" -- rm -rf /tmp/nzbstreamer-linux-build /tmp/nzbstreamer-linux-build.tgz
echo "LXC $CTID klaar; NZBstreamer luistert op poort 8100."
