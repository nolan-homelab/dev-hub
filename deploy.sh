#!/usr/bin/env bash
set -euo pipefail

APP_DIR="/srv/dev-hub"
LOG_FILE="/srv/dev-hub/deploy.log"

exec > >(tee -a "$LOG_FILE") 2>&1
echo "=== [$(date -u +"%Y-%m-%dT%H:%M:%SZ")] Starting deployment ==="

cd "$APP_DIR"

if [[ ! -f .env ]]; then
  echo "Missing .env in $APP_DIR (need XAI_API_KEY and GITHUB_MODELS_TOKEN)." >&2
  exit 1
fi

# 1. Fetch and reset strictly to origin/main
git fetch origin main
PREV_COMMIT=$(git rev-parse HEAD)
git reset --hard origin/main
NEW_COMMIT=$(git rev-parse HEAD)

if [ "$PREV_COMMIT" == "$NEW_COMMIT" ]; then
  echo "No new commits on main ($NEW_COMMIT). Exiting."
  exit 0
fi

echo "Deploying $PREV_COMMIT -> $NEW_COMMIT"

# 2. Final safety gate: run Secret Guard tests before building
if [ -f ".github/hooks/tests/secret-guard.test.cjs" ]; then
  echo "Running Secret Guard verification..."
  node --test .github/hooks/tests/secret-guard.test.cjs
fi

# 3. Build & verify .NET solution and Angular frontend
echo "Building .NET solution..."
dotnet build src/DevHub.sln -c Release --nologo

echo "Building Angular Mission Control..."
(cd src/Hub.Web && npm ci --prefer-offline && npm run build)

# 4. Validate compose and restart live stack (rollback on failure)
echo "Updating Docker Compose services..."
docker compose config >/dev/null
if ! docker compose up -d --build --remove-orphans; then
  echo "ERROR: Docker Compose failed! Rolling back to $PREV_COMMIT..."
  git reset --hard "$PREV_COMMIT"
  docker compose up -d --build
  exit 1
fi

# 5. Clean up dangling images to protect internal SSD space
docker image prune -f

echo "=== [$(date -u +"%Y-%m-%dT%H:%M:%SZ")] Deployment succeeded ($NEW_COMMIT) ==="