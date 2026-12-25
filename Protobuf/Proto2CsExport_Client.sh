#!/bin/bash

CDPATH= cd -P "$(dirname "$0")/../Tools/ProtoExport/bin/Debug/net8.0" || exit 1
exec dotnet ProtoExport.dll --mode unity --inputPath ./../../../../../Protobuf/Proto/Network --outputPath ./../../../../../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network --namespaceName Hotfix.Game.Proto --isGenerateErrorCode true
