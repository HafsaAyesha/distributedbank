#!/usr/bin/env bash
set -Eeuo pipefail

PROJECT_ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
DOTNET_IMAGE=${DOTNET_IMAGE:-mcr.microsoft.com/dotnet/sdk:8.0}
SOLUTION=${SOLUTION:-src/SampleBank.sln}

fail() {
  echo "[FAIL] $1" >&2
  exit 1
}

cd "$PROJECT_ROOT" || fail "Unable to enter project directory: $PROJECT_ROOT"
mkdir -p TestResults

echo "[INFO] Docker .NET SDK image: $DOTNET_IMAGE"
if ! docker run --rm --platform linux/amd64 "$DOTNET_IMAGE" dotnet --version; then
  fail "Unable to access the .NET SDK image"
fi

DOCKER_RUN=(
  docker run --rm --platform linux/amd64
  -e DOTNET_NOLOGO=1
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1
  -e DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
  -v "$PROJECT_ROOT:/src"
  -v distributed-bank-nuget:/root/.nuget/packages
  -w /src
)

echo "[INFO] Restoring $SOLUTION"
if ! "${DOCKER_RUN[@]}" "$DOTNET_IMAGE" dotnet restore "$SOLUTION"; then
  fail "Restore failed"
fi

echo "[INFO] Building $SOLUTION in Release configuration"
if ! "${DOCKER_RUN[@]}" "$DOTNET_IMAGE" dotnet build "$SOLUTION" --configuration Release --no-restore; then
  fail "Release build failed"
fi

echo "[INFO] Running Account unit tests"
if ! "${DOCKER_RUN[@]}" "$DOTNET_IMAGE" dotnet test src/Tests/Account.Tests/Account.Tests.csproj --configuration Release --no-build --results-directory TestResults --logger "trx;LogFileName=Account.Tests.trx" --verbosity normal; then
  fail "Account unit tests failed"
fi

echo "[INFO] Running Customer unit tests"
if ! "${DOCKER_RUN[@]}" "$DOTNET_IMAGE" dotnet test src/Tests/Customer.Tests/Customer.Tests.csproj --configuration Release --no-build --results-directory TestResults --logger "trx;LogFileName=Customer.Tests.trx" --verbosity normal; then
  fail "Customer unit tests failed"
fi

python3 "$PROJECT_ROOT/scripts/trx-to-junit.py" \
  "$PROJECT_ROOT/TestResults/Account.Tests.trx" \
  "$PROJECT_ROOT/TestResults/Customer.Tests.trx" || fail "JUnit XML conversion failed"

echo "[PASS] Restore, Release build, and unit tests completed successfully"
echo "[INFO] Test reports: $PROJECT_ROOT/TestResults"
