#!/bin/sh
set -eu

repo='strammermax/NZBstreamer'
data='/var/lib/nzbstreamer'
install='/opt/NZBstreamer/Server'
service='nzbstreamer'

ongeldig() { echo "NZBstreamer-updater: $*" >&2; exit 1; }
tag_geldig() { printf '%s' "$1" | grep -Eq '^pc-v[0-9]+([.][0-9]+){2,3}$'; }

if [ "${1:-}" != '--apply' ]; then
  [ "$#" -eq 2 ] || ongeldig 'verwacht een releasetag en een gedownload updatebestand.'
  tag="$1"; pakket="$2"
  tag_geldig "$tag" || ongeldig 'ongeldige releasetag.'
  pakket=$(realpath -e -- "$pakket")
  versie=${tag#pc-v}
  case "$(uname -m)" in
    x86_64|amd64) rid='linux-x64' ;;
    aarch64|arm64) rid='linux-arm64' ;;
    *) ongeldig 'deze Linux-architectuur wordt niet ondersteund.' ;;
  esac
  verwacht="$data/updates/$tag/nzbstreamer-$versie-$rid.tar.gz"
  [ "$pakket" = "$verwacht" ] || ongeldig 'updatebestand staat niet in de verwachte NZBstreamer-map.'
  exec systemd-run --quiet --collect --unit=nzbstreamer-update --property=Type=oneshot /usr/local/sbin/nzbstreamer-update --apply "$tag" "$pakket"
fi

[ "$(id -u)" -eq 0 ] || ongeldig 'de installatiehelper moet als root draaien.'
[ "$#" -eq 3 ] || ongeldig 'ongeldige interne aanroep.'
herstart_bij_fout() {
  resultaat=$?
  if [ "$resultaat" -ne 0 ] && ! systemctl is-active --quiet "$service"; then systemctl start "$service" || true; fi
  exit "$resultaat"
}
trap herstart_bij_fout EXIT
tag="$2"; pakket="$3"
tag_geldig "$tag" || ongeldig 'ongeldige releasetag.'
versie=${tag#pc-v}
case "$(uname -m)" in
  x86_64|amd64) rid='linux-x64' ;;
  aarch64|arm64) rid='linux-arm64' ;;
  *) ongeldig 'deze Linux-architectuur wordt niet ondersteund.' ;;
esac
asset="nzbstreamer-$versie-$rid.tar.gz"
[ "$pakket" = "$data/updates/$tag/$asset" ] && [ -f "$pakket" ] || ongeldig 'updatebestand ontbreekt.'

api="https://api.github.com/repos/$repo/releases/tags/$tag"
json=$(mktemp)
trap 'rm -f "$json"' EXIT
curl -fsSL -H 'Accept: application/vnd.github+json' -H 'User-Agent: NZBstreamer-updater' "$api" -o "$json"
digest=$(python3 - "$json" "$asset" <<'PY'
import json, sys
with open(sys.argv[1], encoding='utf-8') as f:
    release = json.load(f)
asset = next((a for a in release.get('assets', []) if a.get('name') == sys.argv[2]), None)
if not asset or not isinstance(asset.get('digest'), str) or not asset['digest'].startswith('sha256:'):
    raise SystemExit('GitHub leverde geen SHA-256-digest voor de release.')
print(asset['digest'][7:])
PY
)
case "$digest" in *[!0-9a-fA-F]*|'') ongeldig 'GitHub-digest is ongeldig.';; esac
[ "${#digest}" -eq 64 ] || ongeldig 'GitHub-digest heeft een ongeldige lengte.'
echo "$digest  $pakket" | sha256sum --check --status || ongeldig 'SHA-256-controle van de download is mislukt.'

stage=$(mktemp -d "$install/.update.XXXXXX")
backup="$install.vorige"
trap 'resultaat=$?; rm -rf "$stage"; rm -f "$json"; if [ "$resultaat" -ne 0 ] && ! systemctl is-active --quiet "$service"; then systemctl start "$service" || true; fi; exit "$resultaat"' EXIT
tar -tzf "$pakket" | python3 -c 'import sys; from pathlib import PurePosixPath
for regel in sys.stdin:
 p=PurePosixPath(regel.strip())
 if p.is_absolute() or any(deel == ".." for deel in p.parts): raise SystemExit("Ongeldig pad in release-archief.")'
tar --no-same-owner -xzf "$pakket" -C "$stage"
chmod +x "$stage/nzbstreamer"
[ -x "$stage/nzbstreamer" ] && [ -f "$stage/appsettings.json" ] || ongeldig 'releasepakket is onvolledig.'

systemctl stop "$service"
rm -rf "$backup"
mv "$install" "$backup"
if ! mv "$stage" "$install"; then mv "$backup" "$install"; systemctl start "$service"; ongeldig 'de nieuwe servermap kon niet worden geplaatst.'; fi
if [ -f "$install/deploy/lxc/nzbstreamer-update.sh" ]; then install -o root -g root -m 755 "$install/deploy/lxc/nzbstreamer-update.sh" /usr/local/sbin/nzbstreamer-update; fi
systemctl daemon-reload
systemctl start "$service"

poort=$(sed -n 's/^ASPNETCORE_URLS=http:\/\/[^:]*:\([0-9][0-9]*\).*$/\1/p' /etc/nzbstreamer.env 2>/dev/null | head -n 1)
poort=${poort:-8100}
ok=0
i=0
while [ "$i" -lt 60 ]; do
  if curl -fsS "http://127.0.0.1:$poort/api/health" >/dev/null; then ok=1; break; fi
  systemctl is-active --quiet "$service" || break
  i=$((i + 1)); sleep 1
done
if [ "$ok" -ne 1 ]; then
  systemctl stop "$service" || true
  rm -rf "$install"
  mv "$backup" "$install"
  systemctl daemon-reload
  systemctl start "$service"
  ongeldig 'nieuwe server startte niet; vorige versie is teruggezet.'
fi
rm -rf "$backup"
rm -f "$pakket"
echo "NZBstreamer $versie is bijgewerkt."
