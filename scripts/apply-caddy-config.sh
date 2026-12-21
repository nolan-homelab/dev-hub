#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SOURCE="${CADDYFILE_SOURCE:-$ROOT/Caddyfile}"

if [[ ! -f "$SOURCE" ]]; then
  echo "Missing Caddyfile: $SOURCE" >&2
  exit 1
fi

sudo cp "$SOURCE" /etc/caddy/Caddyfile
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl enable caddy
sudo systemctl reload caddy || sudo systemctl start caddy
sudo systemctl --no-pager status caddy