#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

PROJ="Quartz.Tests/Quartz.Tests.csproj"
ASSETS="Quartz.Tests/obj/project.assets.json"
BUILD_ARGS=()
if [[ -f "$ASSETS" && "$ASSETS" -nt "$PROJ" ]]; then
    BUILD_ARGS+=(--no-restore)
fi

dotnet build "$PROJ" -c Release -v quiet --nologo ${BUILD_ARGS[@]+"${BUILD_ARGS[@]}"}

BIN="Quartz.Tests/bin/Release/net10.0/Quartz.Tests"
if [[ -x "$BIN" ]]; then
    exec "$BIN" "$@"
fi
exec dotnet Quartz.Tests/bin/Release/net10.0/Quartz.Tests.dll "$@"
