#!/bin/sh
# Installeert de statische webclient achter Nginx en stuurt /api door naar NZBstreamer.
# Gebruik: install-client.sh <map-met-webclient> <luisterpoort> <serveradres>
set -eu
bron="$(cd "${1:?Geef de map met index.html}" && pwd)"
poort="${2:-8080}"
server="${3:?Geef het bereikbare serveradres, bijvoorbeeld http://192.168.1.50:8100}"
[ -f "$bron/index.html" ] || { echo "Webclientmap mist index.html: $bron" >&2; exit 1; }
case "$poort" in ''|*[!0-9]*) echo "Ongeldige clientpoort: $poort" >&2; exit 1;; esac
[ "$poort" -ge 1 ] && [ "$poort" -le 65535 ] || { echo "Clientpoort moet tussen 1 en 65535 liggen." >&2; exit 1; }
printf '%s\n' "$server" | grep -Eq '^https?://([A-Za-z0-9.-]+|\[[0-9A-Fa-f:]+\])(:[0-9]{1,5})?$' || {
  echo "Serveradres moet http[s]://host[:poort] zijn, zonder pad of query." >&2
  exit 1
}

if ! command -v nginx >/dev/null 2>&1 || ! command -v curl >/dev/null 2>&1; then
  command -v apt-get >/dev/null 2>&1 || { echo "Nginx en curl zijn vereist." >&2; exit 1; }
  apt-get update
  DEBIAN_FRONTEND=noninteractive apt-get install -y nginx curl
fi

install -d -m 755 /opt/NZBstreamer/client
cp -a "$bron/." /opt/NZBstreamer/client/
cat > /etc/nginx/sites-available/nzbstreamer-client <<EOF_NGINX
server {
    listen $poort default_server;
    listen [::]:$poort default_server;
    server_name _;
    root /opt/NZBstreamer/client;
    index index.html;

    location /api/ {
        proxy_pass $server;
        proxy_ssl_server_name on;
        proxy_http_version 1.1;
        proxy_set_header Host \$http_host;
        proxy_set_header X-Real-IP \$remote_addr;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_buffering off;
        proxy_read_timeout 3600s;
        proxy_send_timeout 3600s;
    }

    location / {
        try_files \$uri \$uri/ /index.html;
    }
}
EOF_NGINX
rm -f /etc/nginx/sites-enabled/default
ln -sfn /etc/nginx/sites-available/nzbstreamer-client /etc/nginx/sites-enabled/nzbstreamer-client
nginx -t
systemctl enable --now nginx
systemctl reload nginx
curl -fsS --max-time 5 "http://127.0.0.1:$poort/" >/dev/null
echo "NZBstreamer-webclient luistert op poort $poort en gebruikt $server"
