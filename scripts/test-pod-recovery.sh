#!/usr/bin/env bash
set -euo pipefail

NAMESPACE="${NAMESPACE:-distributed-bank}"
DEPLOYMENT="${DEPLOYMENT:-account-api}"
APP_URL="${APP_URL:-}"

old_pod=$(kubectl get pod -n "$NAMESPACE" -l "app=$DEPLOYMENT" -o jsonpath='{.items[0].metadata.name}')
if [[ -z "$old_pod" ]]; then
  echo "No pod found for deployment $DEPLOYMENT" >&2
  exit 1
fi

echo "Deleting pod $old_pod"
kubectl delete pod -n "$NAMESPACE" "$old_pod" --wait=true
kubectl rollout status deployment/"$DEPLOYMENT" -n "$NAMESPACE" --timeout=180s

new_pod=$(kubectl get pod -n "$NAMESPACE" -l "app=$DEPLOYMENT" --field-selector=status.phase=Running -o jsonpath='{.items[0].metadata.name}')
echo "Replacement pod: $new_pod"
kubectl wait pod/"$new_pod" -n "$NAMESPACE" --for=condition=Ready --timeout=180s

if [[ -n "$APP_URL" ]]; then
  curl --fail --retry 10 --retry-delay 3 "$APP_URL"
fi

echo "Pod recovery verified for $DEPLOYMENT"
