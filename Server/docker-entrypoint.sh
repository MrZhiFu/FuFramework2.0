#!/bin/sh
set -eu

# 空挂载不覆盖镜像。先复制到进程私有目录，再校验将要加载的文件。
dll=FuFramework.Hotfix.dll
if [ -e "external-hotfix/$dll" ] || [ -n "${FU_HOTFIX_SHA256:-}" ]; then
	: "${FU_HOTFIX_SHA256:?需指定外部热更文件的 SHA256 摘要}"
	[ -s "external-hotfix/$dll" ] || { echo "缺少外部热更文件 $dll" >&2; exit 1; }
	cp "external-hotfix/$dll" "hotfix/$dll"
	digest=$(sha256sum "hotfix/$dll")
	if [ "${digest%% *}" != "$(printf '%s' "$FU_HOTFIX_SHA256" | tr 'A-F' 'a-f')" ]; then
		echo "外部热更文件与指定版本不匹配" >&2
		exit 1
	fi
else
	cp "image-hotfix/$dll" "hotfix/$dll"
fi

for file in "hotfix/$dll" Data/tbachievement.bytes Data/tbglobaldefine.bytes Data/tbitem.bytes; do
	[ -s "$file" ] || { echo "缺少启动文件 $file" >&2; exit 1; }
done
exec dotnet FuFramework.Launcher.dll "$@"
