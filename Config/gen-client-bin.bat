@echo off

rem ============================================================
rem  Client config generation script (.bytes data, cs-bin target)
rem
rem  What it does:
rem    1. Builds Luban automatically if Luban.dll is missing (fresh clone / new machine)
rem    2. Generates config data & code (see passes below)
rem  Usage: run under the Config/ directory; ends with a pause
rem  Note: rebuild Tools/Luban/build-luban.bat manually after changing Luban source
rem ============================================================

rem Luban.dll is built automatically if missing (fresh clone / other machine).
if not exist "..\Tools\Luban\bin\Luban.dll" (
    echo [Luban] bin/Luban.dll not found, building first ...
    call "..\Tools\Luban\build-luban.bat" ci
)

dotnet ../Tools/Luban/bin/Luban.dll ^
    -t client ^
    -d bin ^
    -c cs-bin ^
    -c cs-l10n-key ^
    -x outputDataDir=../Unity/Assets/Bundles/Config/Data ^
    -x cs-bin.outputCodeDir=../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate ^
    -x cs-l10n-key.outputCodeDir=../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Extension ^
    -x outputSaver.cs-l10n-key.cleanUpOutputDir=false ^
    -x tableImporter.name=fuframework ^
    -x tableImporter.target=client ^
    -x l10n.provider=fuframework ^
    -x l10n.textFile.keyFieldName=key ^
    -x l10n.textFile.path=./Excels/Local/ ^
    -x dataPostprocess=split-localization ^
    --conf ./Luban.conf

rem Framework-shared enums (fw group, Hotfix.Framework.Config):
rem   enums only; cs-bin skips fw-group enums so only one copy is generated.

dotnet ../Tools/Luban/bin/Luban.dll ^
    -t framework ^
    -c cs-enums ^
    -x cs-enums.outputCodeDir=../Unity/Assets/Scripts/Hotfix/Framework/Config/AutoGen ^
    -x outputSaver.cs-enums.cleanUpOutputDir=false ^
    -x tableImporter.name=fuframework ^
    -x tableImporter.target=framework ^
    --conf ./Luban.conf

dotnet ../Tools/Luban/bin/Luban.dll ^
    -t aot ^
    -d bin ^
    -c cs-l10n-key ^
    -x outputDataDir=../Unity/Assets/Resources/LaunchLocalizationText ^
    -x cs-l10n-key.outputCodeDir=../Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen ^
    -x cs-l10n-key.className=LaunchL10nKey ^
    -c cs-enums ^
    -x cs-enums.outputCodeDir=../Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen ^
    -x outputSaver.cs-enums.cleanUpOutputDir=false ^
    -x outputSaver.cs-l10n-key.cleanUpOutputDir=false ^
    -x tableImporter.name=fuframework ^
    -x tableImporter.target=aot ^
    -x l10n.provider=fuframework ^
    -x l10n.textFile.keyFieldName=key ^
    -x l10n.textFile.path=./Excels/Local/ ^
    -x dataPostprocess=split-aot-localization ^
    --conf ./Luban.conf

rem Language registry (short standalone call): LanguageDef is a -c- table,
rem   must be imported with client importer view; -o bypasses group filter to
rem   include the table, -f loads table data without producing data files;
rem   output goes to AOT AutoGen (AOT.Launch.Localization namespace)

dotnet ../Tools/Luban/bin/Luban.dll ^
    -t aot ^
    -c cs-language-registry ^
    -o Tables.TbLanguageDef ^
    -f ^
    -x cs-language-registry.outputCodeDir=../Unity/Assets/Scripts/AOT/Launch/Localization/AutoGen ^
    -x outputSaver.cs-language-registry.cleanUpOutputDir=false ^
    -x tableImporter.name=fuframework ^
    -x tableImporter.target=client ^
    -x l10n.provider=fuframework ^
    -x l10n.textFile.keyFieldName=key ^
    -x l10n.textFile.path=./Excels/Local/ ^
    --conf ./Luban.conf

python sync_localization_yooasset_collectors.py

pause

