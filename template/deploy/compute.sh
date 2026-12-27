#!/usr/bin/env bash
# Run on a dedicated OCI Compute host behind the service's TLS load balancer.
set -euo pipefail
: "${IMAGE:?Supply an OCIR image pinned by digest}"
: "${SERVICE_ID:?Supply a unique lower-case container name}"
[[ "$IMAGE" =~ ^[a-z0-9.-]+/[a-z0-9._/-]+@sha256:[0-9a-f]{64}$ ]]
[[ "$SERVICE_ID" =~ ^[a-z][a-z0-9-]{0,62}$ ]]
port="${SERVICE_PORT:-8080}"
[[ "$port" =~ ^[0-9]{1,5}$ ]] && (( port >= 1024 && port <= 65535 )) || exit 2
settings="/etc/chowkberam/$SERVICE_ID.env"
test -r "$settings"
docker pull "$IMAGE"
old="$SERVICE_ID-previous"
if docker container inspect "$old" >/dev/null 2>&1; then
  echo "Resolve the previous deployment before continuing" >&2
  exit 1
fi
previous=false
if docker container inspect "$SERVICE_ID" >/dev/null 2>&1; then
  docker rename "$SERVICE_ID" "$old"
  previous=true
  docker stop -t 30 "$old"
fi
if docker run -d --name "$SERVICE_ID" --restart unless-stopped --env-file "$settings" \
  --security-opt=no-new-privileges --cap-drop ALL -p "$port:8080" "$IMAGE"; then
  for i in {1..30}; do
    if curl -fsS --max-time 4 "http://127.0.0.1:$port/health/ready" >/dev/null; then
      if $previous; then docker rm "$old"; fi
      exit 0
    fi
    sleep 2
  done
fi
docker rm -f "$SERVICE_ID" || true
if $previous; then
  docker rename "$old" "$SERVICE_ID"
  docker start "$SERVICE_ID"
fi
echo "Replacement failed readiness" >&2
exit 1
