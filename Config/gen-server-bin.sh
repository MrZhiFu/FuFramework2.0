#!/usr/bin/env bash
set -e
cd -- "$(dirname -- "$0")"

#============================================================
# Server config generation script (.bytes data, cs-dotnet-bin target)
#
# What it does:
#   1. Builds Luban automatically if Luban.dll is missing (fresh clone / new machine)
#   2. Generates config data & code (see passes below)
# Usage: non-interactive; works from any directory
# Note: rebuild Tools/Luban/build-luban.sh manually after changing Luban source
#============================================================

#Luban.dll is built automatically if missing (fresh clone / other machine).
if [ ! -f ../Tools/Luban/bin/Luban.dll ]; then
    echo "[Luban] bin/Luban.dll not found, building first ..."
    bash ../Tools/Luban/build-luban.sh
fi

dotnet ../Tools/Luban/bin/Luban.dll \
    -t server \
    -d bin \
    -c cs-dotnet-bin \
    -x outputDataDir=../Server/FuFramework.Config/Data \
    -x cs-dotnet-bin.outputCodeDir=../Server/FuFramework.Config/Config \
    -x tableImporter.name=fuframework \
    -x tableImporter.target=server \
    -x l10n.provider=fuframework \
    -x l10n.textFile.keyFieldName=key \
    -x l10n.textFile.path=./Excels/Local/ \
    --conf ./luban.conf
