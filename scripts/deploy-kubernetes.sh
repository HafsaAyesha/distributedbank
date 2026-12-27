#!/usr/bin/env bash
# Applies kubernetes/ with the image namespace and tag that Jenkins built and pushed.
#   DOCKERHUB_USERNAME=<user> IMAGE_TAG=<tag> ./scripts/deploy-kubernetes.sh [--render]
# --render prints the manifests without contacting a cluster.
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
NAMESPACE=distributed-bank
IMAGE_TAG="${IMAGE_TAG:-latest}"

if [[ ! "${DOCKERHUB_USERNAME:-}" =~ ^[a-z0-9]+$ ]]; then
  echo "DOCKERHUB_USERNAME must be set to a Docker Hub username (lowercase letters and digits)" >&2
  exit 1
fi
if [[ ! "$IMAGE_TAG" =~ ^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$ ]]; then
  echo "IMAGE_TAG is not a valid image tag: $IMAGE_TAG" >&2
  exit 1
fi

manifests=$(kubectl kustomize kubernetes |
  sed -E "s#image: DOCKERHUB_USERNAME/(distributed-bank-[a-z-]+):latest#image: ${DOCKERHUB_USERNAME}/\1:${IMAGE_TAG}#")

if grep -q 'DOCKERHUB_USERNAME' <<<"$manifests"; then
  echo "Unreplaced DOCKERHUB_USERNAME placeholder in the rendered manifests" >&2
  exit 1
fi

if [[ "${1:-}" == "--render" ]]; then
  printf '%s\n' "$manifests"
  exit 0
fi

kubectl apply -f - <<<"$manifests"

# Re-applying an unchanged "latest" reference does not start a rollout, so force one.
# Restart and wait for each service before starting the next to reduce CPU pressure.
if [[ "$IMAGE_TAG" == "latest" ]]; then
  for deployment in \
    customer-api \
    customer-grpc \
    account-api \
    transaction-api \
    ocelot-gateway \
    webstatus
  do
    echo "Restarting $deployment..."
    kubectl -n "$NAMESPACE" rollout restart "deployment/$deployment"
    kubectl -n "$NAMESPACE" rollout status "deployment/$deployment" --timeout=300s
  done
fi
