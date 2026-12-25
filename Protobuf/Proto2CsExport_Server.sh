#!/bin/bash

CDPATH= cd -P "$(dirname "$0")/../Tools/ProtoExport/bin/Debug/net8.0" || exit 1
exec dotnet ProtoExport.dll --mode server --inputPath ./../../../../../Protobuf/Proto/Network --outputPath ./../../../../../Server/FuFramework.Proto/Proto --namespaceName FuFramework.Proto.Proto --isGenerateErrorCode true
