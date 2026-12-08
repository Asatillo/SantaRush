#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
DOTNET="${DOTNET:-$(command -v dotnet || true)}"
if [[ -z "$DOTNET" ]]; then
  DOTNET="$HOME/.dotnet/dotnet"
fi

cd "$ROOT"
python3 Tools/CompileCheck/compile_check.py --pass editor
"$DOTNET" run --project Tools/CompileCheck/TestRunner/TestRunner.csproj --configuration Release -- \
  Tools/CompileCheck/bin/editor/SantaRush.Tests.Gameplay.EditMode.dll "$@"
