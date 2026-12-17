#!/usr/bin/env bash
set -euo pipefail

NAMESPACE="${NAMESPACE:-distributed-bank}"
MONITORING_NAMESPACE="${MONITORING_NAMESPACE:-distributed-bank-monitoring}"
DELAY_SECONDS="${DELAY_SECONDS:-0}"

if [[ "$DELAY_SECONDS" =~ ^[0-9]+$ ]]; then
  if (( DELAY_SECONDS > 0)); then
    echo "Waiting $DELAY_SECONDS seconds before destructive cleanup..."
    sleep "$DELAY_SECONDS"
  fi
else
  echo "DELAY_SECONDS must be a non-negative integer" >&2
  exit 1
fi

kubectl delete hpa account-api-hpa -n "$NAMESPACE" --ignore-not-found
kubectl delete -k kubernetes --ignore-not-found || true
kubectl delete namespace "$MONITORING_NAMESPACE" --ignore-not-found --wait=false
kubectl delete pv customer-postgres-pv account-postgres-pv mongodb-pv --ignore-not-found

kubectl get all,pvc,pv,hpa -n "$NAMESPACE" 2>/dev/null || true
kubectl get namespace "$MONITORING_NAMESPACE" 2>/dev/null || true

echo "Cleanup complete. PV contents and database data may remain or require separate deletion."
