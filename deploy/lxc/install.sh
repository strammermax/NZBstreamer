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
nieuwe_installatie=0
if [ ! -f /var/lib/nzbstreamer/settings.json ] && [ ! -f /var/lib/nzbstreamer/gebruikers.db ]; then nieuwe_installatie=1; fi
systemctl daemon-reload
systemctl enable --now nzbstreamer
systemctl restart nzbstreamer
if [ -t 0 ] && [ "$nieuwe_installatie" -eq 1 ]; then
  printf "Wil je NZBstreamer nu instellen? [j/N] "
  IFS= read -r antwoord || antwoord=""
  case "$antwoord" in
    j|J|ja|JA)
      systemctl stop nzbstreamer
      if runuser -u nzbstreamer -- /opt/nzbstreamer/nzbstreamer --wizard --Data /var/lib/nzbstreamer; then
        systemctl start nzbstreamer
      else
        echo "De wizard is niet afgerond; je kunt hem later uitvoeren met: systemctl stop nzbstreamer && runuser -u nzbstreamer -- /opt/nzbstreamer/nzbstreamer --wizard --Data /var/lib/nzbstreamer && systemctl start nzbstreamer"
        systemctl start nzbstreamer
      fi
      ;;
  esac
fi
echo "NZBstreamer draait op poort 8100"
