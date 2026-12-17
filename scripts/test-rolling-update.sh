#!/usr/bin/env bash
set -euo pipefail

NAMESPACE="${NAMESPACE:-distributed-bank}"
DEPLOYMENT="${DEPLOYMENT:-account-api}"
IMAGE="${IMAGE:-}"
APP_URL="${APP_URL:-}"

if [[ -z "$IMAGE" ]]; then
  echo "Set IMAGE to an already-published image tag, for example account-api:v2." >&2
  exit 1
fi

kubectl set image deployment/"$DEPLOYMENT" "$DEPLOYMENT=$IMAGE" -n "$NAMESPACE"
kubectl rollout status deployment/"$DEPLOYMENT" -n "$NAMESPACE" --timeout=300s

kubectl get pods -n "$NAMESPACE" -l "app=$DEPLOYMENT" -o wide

if [[ -n "$APP_URL" ]]; then
  curl --fail --retry 10 --retry-delay 3 "$APP_URL"
fi

echo "Rolling update verified for $DEPLOYMENT"
