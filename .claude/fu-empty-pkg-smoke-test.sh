#!/usr/bin/env bash
# fu-empty-pkg-smoke-test.sh - EmptyPkg first-launch acceptance (one command).
#
# 用途：取最新一次 EmptyPkg 构建产物（构建时需在构建窗口勾「上传+发布」，由构建系统完成
#       CDN 上传与 RemoteUpdateConfig.json 生成）→ 起 miniserve → 安装 APK → 清数据 → 启动
#       → 等 Hotfix 加载；任何一步失败即退出非 0。
# 用法（项目根执行）：
#   bash .claude/fu-empty-pkg-smoke-test.sh
#   bash .claude/fu-empty-pkg-smoke-test.sh --serial 127.0.0.1:7555 --package com.xxx
# 环境变量：
#   EMPTY_PKG_ADB      adb 路径（默认自动探测 MuMu 自带 → PATH）
#   EMPTY_PKG_PORT     CDN 端口（默认 8080）
#   EMPTY_PKG_TIMEOUT  等待 Hotfix 的超时秒数（默认 90）
#   ANDROID_SERIAL     设备 serial（默认 127.0.0.1:7555）
#
# 退出码：0 通过 / 1 验收失败 / 2 环境或参数错误。

set -uo pipefail

ROOT="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
PORT="${EMPTY_PKG_PORT:-8080}"
TIMEOUT="${EMPTY_PKG_TIMEOUT:-90}"
SERIAL="${ANDROID_SERIAL:-127.0.0.1:7555}"
APK=""
RES=""
PKG=""

while [ $# -gt 0 ]; do
	case "$1" in
		--serial) SERIAL="$2"; shift 2 ;;
		--apk) APK="$2"; shift 2 ;;
		--res) RES="$2"; shift 2 ;;
		--package) PKG="$2"; shift 2 ;;
		-h|--help) sed -n '2,17p' "$0"; exit 0 ;;
		*) echo "[accept] FAIL: unknown argument: $1" >&2; exit 2 ;;
	esac
done

log() { echo "[accept] $*"; }
fail() { echo "[accept] FAIL: $*" >&2; exit 1; }

detect_adb() {
	if [ -n "${EMPTY_PKG_ADB:-}" ]; then echo "$EMPTY_PKG_ADB"; return 0; fi
	local candidate
	for candidate in \
		"D:/Program Files/Netease/MuMu/nx_main/adb.exe" \
		"C:/Program Files/Netease/MuMu/nx_main/adb.exe"; do
		[ -x "$candidate" ] && { echo "$candidate"; return 0; }
	done
	candidate="$(command -v adb 2>/dev/null || true)"
	[ -n "$candidate" ] && { echo "$candidate"; return 0; }
	return 1
}

ADB="$(detect_adb)" || fail "adb not found; set EMPTY_PKG_ADB"

# 1) 定位最新 EmptyPkg 产物（也可用 --apk / --res 显式指定）
MANIFEST=""
if [ -z "$APK" ] || [ -z "$RES" ]; then
	MANIFEST="$(ls -t "$ROOT"/Unity/Builds/Android/EmptyPkg/dev/*/*/manifest.json 2>/dev/null | head -1 || true)"
	[ -n "$MANIFEST" ] || fail "no EmptyPkg manifest under Unity/Builds/Android/EmptyPkg"
fi
if [ -z "$APK" ]; then
	APK="$(grep -o '"artifactPath": *"[^"]*"' "$MANIFEST" | head -1 | sed 's/.*: *"//;s/"$//' | sed 's#\\\\#/#g')"
fi
if [ -z "$RES" ]; then
	RES="$(grep -o '"resourcePath": *"[^"]*"' "$MANIFEST" | head -1 | sed 's/.*: *"//;s/"$//' | sed 's#\\\\#/#g')"
fi
if [ -z "$PKG" ] && [ -n "$MANIFEST" ]; then
	PKG="$(grep -o '"applicationId": *"[^"]*"' "$MANIFEST" | head -1 | sed 's/.*: *"//;s/"$//')"
fi
PKG="${PKG:-com.fustudio.frameworkDemo}"
[ -f "$APK" ] || fail "APK not found: $APK"
[ -d "$RES" ] || fail "resource dir not found: $RES"

# 空包语义守卫：APK 内不得有任何 yoo bundle
BUNDLES="$(unzip -l "$APK" 2>/dev/null | grep -c 'assets/yoo/DefaultPackage/.*\.bundle$' || true)"
[ "$BUNDLES" = "0" ] || fail "APK contains $BUNDLES built-in bundle(s); not an empty package: $APK"
log "apk=$APK"
log "res=$RES"
log "package=$PKG"

# 2) 本地 CDN 由构建系统上传（构建窗口勾「上传+发布」，或请求 upload/publish）。
#    这里不再 stage，只检查 CDN 上是否已有更新配置（下一段 probe_cdn）。
log "checking CDN config (uploaded by build pipeline)"

# 3) 确保 miniserve 在端口监听 Tools/HttpCDN
probe_cdn() {
	curl -s -m 2 -o /dev/null -w '%{http_code}' "http://127.0.0.1:$PORT/CDN/Android/RemoteUpdateConfig.json" 2>/dev/null || true
}
if [ "$(probe_cdn)" != "200" ]; then
	log "starting miniserve on port $PORT"
	( "$ROOT/Tools/HttpCDN/miniserve.exe" "$ROOT/Tools/HttpCDN" --port "$PORT" --interfaces 127.0.0.1 > /tmp/fu-empty-pkg-miniserve.log 2>&1 & )
	for _ in $(seq 1 20); do
		sleep 0.5
		[ "$(probe_cdn)" = "200" ] && break
	done
fi
[ "$(probe_cdn)" = "200" ] || fail "CDN config missing: http://127.0.0.1:$PORT/CDN/Android/RemoteUpdateConfig.json; build EmptyPkg with upload+publish first, or check environment upload config (see /tmp/fu-empty-pkg-miniserve.log)"
log "CDN reachable at http://127.0.0.1:$PORT/CDN/Android/"

# 4) 设备准备：连接 / reverse / 安装 / 清数据 / 启动
case "$SERIAL" in *:*) "$ADB" connect "$SERIAL" >/dev/null 2>&1 || true ;; esac
"$ADB" -s "$SERIAL" get-state >/dev/null 2>&1 || fail "device not available: $SERIAL"
"$ADB" -s "$SERIAL" reverse "tcp:$PORT" "tcp:$PORT" >/dev/null || fail "adb reverse failed"
"$ADB" -s "$SERIAL" install -r "$APK" >/dev/null 2>&1 || fail "adb install failed"
"$ADB" -s "$SERIAL" shell pm clear "$PKG" >/dev/null 2>&1 || true
"$ADB" -s "$SERIAL" logcat -c >/dev/null 2>&1 || true
"$ADB" -s "$SERIAL" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || fail "failed to launch $PKG"
log "launched $PKG"

# 5) 等结果：Hotfix 加载 = 通过；启动失败 = 失败；超时 = 失败
PATTERN_SUCCESS="Hotfix 程序集加载完成"
PATTERN_FAILURE="启动失败|启动流程异常"
deadline=$((SECONDS + TIMEOUT))
while [ "$SECONDS" -lt "$deadline" ]; do
	sleep 2
	LOG="$("$ADB" -s "$SERIAL" logcat -d 2>/dev/null || true)"
	# here-string 判断：避免 `printf | grep -q` 在 pipefail 下把上游 SIGPIPE 误判为失败。
	if grep -q "$PATTERN_SUCCESS" <<<"$LOG"; then
		log "PASS: EmptyPkg first launch downloaded resources and loaded Hotfix"
		printf '%s\n' "$LOG" | grep -E "GameSetting 配置|进入启动流程|StartDownload|补充 AOT 元数据|Hotfix 程序集加载完成|注册模块" | grep -vE "DebugLogHandler|UnityEngine.Logger|UnityEngine.Debug|FuLogger:|\.cs:" | head -12
		exit 0
	fi
	if grep -qE "$PATTERN_FAILURE" <<<"$LOG"; then
		log "FAIL: startup error found"
		printf '%s\n' "$LOG" | grep -E "$PATTERN_FAILURE" | tail -3
		exit 1
	fi
done

log "FAIL: timed out after ${TIMEOUT}s waiting for Hotfix load"
"$ADB" -s "$SERIAL" logcat -d 2>/dev/null | grep -E "启动|RemoteUpdateConfig|下载|StartDownload|YooAsset|失败|异常" | grep -vE "DebugLogHandler|UnityEngine.Logger|UnityEngine.Debug|FuLogger:|\.cs:" | tail -15
exit 1
