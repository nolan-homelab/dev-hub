#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT"

if [[ ! -f .env ]]; then
  echo "Missing .env in $ROOT (need XAI_API_KEY and GITHUB_MODELS_TOKEN)." >&2
  exit 1
fi

docker compose config >/dev/null
docker compose build
docker compose up -d
docker compose ps