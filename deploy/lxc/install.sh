#!/bin/sh
# Installeert NZBstreamer (Native AOT, linux-x64 of linux-arm64) als systemd-dienst. Gebruik: install.sh <map-met-build>
set -eu
bron="${1:?Geef de map met nzbstreamer en appsettings.json}"
id nzbstreamer >/dev/null 2>&1 || useradd --system --home /var/lib/nzbstreamer --shell /usr/sbin/nologin nzbstreamer
install -d -o nzbstreamer -g nzbstreamer /var/lib/nzbstreamer
install -d /opt/nzbstreamer
install -m 755 "$bron/nzbstreamer" /opt/nzbstreamer/nzbstreamer
install -m 644 "$bron/appsettings.json" /opt/nzbstreamer/appsettings.json
install -m 644 "$(dirname "$0")/nzbstreamer.service" /etc/systemd/system/nzbstreamer.service
systemctl daemon-reload
systemctl enable --now nzbstreamer
systemctl restart nzbstreamer
echo "NZBstreamer draait op poort 8100"
