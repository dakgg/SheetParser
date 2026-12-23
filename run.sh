#!/usr/bin/env bash
# Usage: ./run.sh [--strict] [-o <outputDir>]
# Builds and runs SheetLoader. Config (sheet.json, credentials.json, token.json/) comes from word/env/.
set -euo pipefail

cd "$(dirname "$0")/SheetLoader"
exec dotnet run -v quiet -- "$@"
