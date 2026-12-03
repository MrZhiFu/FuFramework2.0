#!/bin/bash
# fu-device-probe.sh - 真机脚本探针（在运行中的游戏进程内执行 C# 探针）
#
# 用法（在项目根执行）：
#   bash .claude/fu-device-probe.sh check                  # 环境自检（adb / forward / 端到端一条最简探针）
#   bash .claude/fu-device-probe.sh forward                # 建立/重建 adb forward（幂等）
#   bash .claude/fu-device-probe.sh run <探针.cs> [选项]    # 编译投递执行
#   bash .claude/fu-device-probe.sh reverse                # 建立 adb reverse（设备 → PC 的游戏 HTTP 服务）
#   bash .claude/fu-device-probe.sh doctor                 # 故障排查指引
#
# run 的选项：--timeout N  --class C  --method M  --host H  --port P
#
# 环境变量：
#   DEVICE_PROBE_ADB          adb 路径（默认自动探测：MuMu 自带 → PATH）
#   DEVICE_PROBE_PORT         PC 本地端口（默认 6500）
#   DEVICE_PROBE_DEVICE_PORT  设备侧监听端口（默认 6500，与设备侧服务常量一致）
#   DEVICE_PROBE_HOST         连接地址（默认 127.0.0.1，经 adb forward）
#   DEVICE_PROBE_TIMEOUT_MS   探针超时（默认 30000）
#   ANDROID_SERIAL            多设备时指定设备
#   GAME_HTTP_PORT            游戏 HTTP 服务端口，供 reverse 子命令使用（默认 28080）
#   UNITY_CLI_PORT            bridge 实际端口（可选）。不设时脚本自动从 `unity-cli instances list`
#                             解析本项目实际端口（bridge 回退后会变，不能假设 6400）
#
# 前提：设备上跑的是 Development 构建（DeviceProbe 服务只在 DEVELOPMENT_BUILD 中编译）。
# 说明见 Unity/Assets/Scripts/Hotfix/Framework/DeviceProbe/README.md

set -uo pipefail

ROOT="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
UNITY_CLI="$ROOT/Tools/UnityCli/unity-cli.exe"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=fu-unity-cli-port.sh
. "$SCRIPT_DIR/fu-unity-cli-port.sh"

# bridge 端口：配置端口被占（常见于域重载前的孤儿 socket）时会回退到 +1，
# 而 unity-cli 普通命令不会读 lockfile、仍默认打 6400（可能残留"能握手不回包"的旧监听 → 超时）。
# 因此显式 UNITY_CLI_PORT 优先，否则按「本项目 + status=up」从 instances list 自动解析。
CLI_PORT="${UNITY_CLI_PORT:-}"
cli() { if [ -n "$CLI_PORT" ]; then "$UNITY_CLI" --port "$CLI_PORT" "$@"; else "$UNITY_CLI" "$@"; fi; }
PORT="${DEVICE_PROBE_PORT:-6500}"
DEVICE_PORT="${DEVICE_PROBE_DEVICE_PORT:-6500}"
GAME_HTTP_PORT="${GAME_HTTP_PORT:-28080}"
HOST="${DEVICE_PROBE_HOST:-127.0.0.1}"
TIMEOUT_MS="${DEVICE_PROBE_TIMEOUT_MS:-30000}"

die()  { echo "[device-probe] $*" >&2; exit 1; }
info() { echo "[device-probe] $*"; }

# 确定 bridge 端口（按需解析）：显式 UNITY_CLI_PORT 优先，否则自动发现本项目实际端口
ensure_cli_port() {
	[ -n "$CLI_PORT" ] && return 0
	CLI_PORT="$(fu_resolve_unity_cli_port "$UNITY_CLI" "$ROOT/Unity" 5000)" && return 0
	die "无法确定 bridge 端口：instances list 中没有「$ROOT/Unity」且 status=up 的实例。
  处理：① 确认 Unity 编辑器已打开、编译无错误；② 或显式指定 UNITY_CLI_PORT=<port>
        （实际端口见 ~/.unity-cli/editors/<pid>.json 的 port 字段）。"
}

# adb 探测：显式指定 → MuMu 自带 → PATH
detect_adb() {
	if [ -n "${DEVICE_PROBE_ADB:-}" ]; then
		printf '%s' "$DEVICE_PROBE_ADB"
		return 0
	fi
	local candidates=(
		"D:/Program Files/Netease/MuMu/nx_main/adb.exe"
		"C:/Program Files/Netease/MuMu/nx_main/adb.exe"
	)
	local candidate
	for candidate in "${candidates[@]}"; do
		if [ -f "$candidate" ]; then
			printf '%s' "$candidate"
			return 0
		fi
	done
	if command -v adb >/dev/null 2>&1; then
		printf 'adb'
		return 0
	fi
	return 1
}

detect_python() {
	if [ -n "${PYTHON_CMD:-}" ]; then
		printf '%s' "$PYTHON_CMD"
		return 0
	fi
	local candidate
	# WindowsApps 的 Store stub 用 --version 过滤掉
	for candidate in python3 python; do
		if command -v "$candidate" >/dev/null 2>&1 && "$candidate" --version >/dev/null 2>&1; then
			printf '%s' "$candidate"
			return 0
		fi
	done
	return 1
}

require_adb() {
	ADB="$(detect_adb)" || die "找不到 adb。设 DEVICE_PROBE_ADB 指向 adb 可执行文件"
}

cmd_forward() {
	require_adb
	local serial_arg=() out
	[ -n "${ANDROID_SERIAL:-}" ] && serial_arg=(-s "$ANDROID_SERIAL")

	if ! out="$("$ADB" "${serial_arg[@]}" forward "tcp:$PORT" "tcp:$DEVICE_PORT" 2>&1)"; then
		case "$out" in
			*10048*|*"cannot bind"*|*"只允许使用一次"*)
				die "adb forward 无法绑定 PC 本地端口 $PORT（已被占用）。
  最常见原因：Unity 编辑器正在 Play 模式跑着探针服务，占着 $PORT。
  处理：① 停掉 Play 模式后重试；或 ② 换一个本地端口：
        DEVICE_PROBE_PORT=6501 bash .claude/fu-device-probe.sh forward
        DEVICE_PROBE_PORT=6501 bash .claude/fu-device-probe.sh check"
				;;
			*)
				die "adb forward 失败：$out（先 adb devices 确认设备状态为 device）"
				;;
		esac
	fi
	info "adb forward tcp:$PORT -> 设备 tcp:$DEVICE_PORT 就绪"
}

# 设备 → PC 的反向转发：游戏里配的是 http://127.0.0.1:28080，
# 设备上的 127.0.0.1 指设备自己，必须把该端口反向映射回 PC 才能连到本机服务器。
cmd_reverse() {
	require_adb
	local serial_arg=() out
	[ -n "${ANDROID_SERIAL:-}" ] && serial_arg=(-s "$ANDROID_SERIAL")

	if ! out="$("$ADB" "${serial_arg[@]}" reverse "tcp:$GAME_HTTP_PORT" "tcp:$GAME_HTTP_PORT" 2>&1)"; then
		die "adb reverse 失败：$out"
	fi
	info "adb reverse tcp:$GAME_HTTP_PORT -> PC tcp:$GAME_HTTP_PORT 就绪"
	info "（设备访问 localhost:$GAME_HTTP_PORT 会转发到本机；设备重连/模拟器重启后需重新执行）"
}

# 端到端自检：直接投一条最简探针，能拿到 success 才算通
cmd_check() {
	ensure_cli_port
	require_adb
	if ! "$ADB" get-state >/dev/null 2>&1; then
		die "adb 无在线设备。模拟器先启动并 adb connect <IP>:<PORT>；真机检查 USB/无线调试"
	fi
	info "adb 设备在线：$("$ADB" ${ANDROID_SERIAL:+-s "$ANDROID_SERIAL"} get-serialno 2>/dev/null)"
	cmd_forward

	local py tmp
	py="$(detect_python)" || die "需要 python 组 params-file"
	tmp="$(mktemp 2>/dev/null || echo "/tmp/device-probe-check-$$.json")"
	trap 'rm -f "$tmp"' RETURN

	"$py" - "$tmp" "$TIMEOUT_MS" "$HOST" "$PORT" <<'PYEOF'
import json, sys
out, timeout, host, port = sys.argv[1:5]
params = {
    "code": 'public class Probe { public static object Main() { return "check-ok"; } }',
    "timeout_ms": int(timeout),
    "host": host,
    "port": int(port),
}
with open(out, "w", encoding="utf-8") as f:
    json.dump(params, f, ensure_ascii=False)
PYEOF

	local response
	response="$(cli raw device_script_execute --params-file "$tmp" --timeout-ms $((TIMEOUT_MS + 30000)) --output json 2>&1)"
	rm -f "$tmp"

	if printf '%s' "$response" | grep -q '"success": *true'; then
		info "端到端自检通过（探针返回 check-ok）"
	else
		echo "$response" >&2
		die "自检失败：见上方响应。常见原因：包非 Development 构建 / 游戏未在前台 / 服务未启动"
	fi
}

cmd_run() {
	[ $# -ge 1 ] || die "用法: run <探针.cs> [--timeout N] [--class C] [--method M] [--host H] [--port P]"
	local cs_file="$1"; shift
	[ -f "$cs_file" ] || die "探针文件不存在: $cs_file"
	[ -f "$UNITY_CLI" ] || die "unity-cli 不存在: $UNITY_CLI"

	local class_name="" method_name="" timeout="$TIMEOUT_MS"
	while [ $# -gt 0 ]; do
		case "$1" in
			--timeout) timeout="$2"; shift 2 ;;
			--class)   class_name="$2"; shift 2 ;;
			--method)  method_name="$2"; shift 2 ;;
			--host)    HOST="$2"; shift 2 ;;
			--port)    PORT="$2"; shift 2 ;;
			*) die "未知选项: $1" ;;
		esac
	done

	ensure_cli_port

	local py tmp
	py="$(detect_python)" || die "需要 python 组 params-file（探针代码含换行，不能直接 --json）"
	tmp="$(mktemp 2>/dev/null || echo "/tmp/device-probe-$$.json")"
	# trap 必须是脚本级变量：cmd_run 返回后 EXIT 才触发，local 已出作用域
	params_file="$tmp"
	trap 'rm -f "$params_file"' EXIT

	"$py" - "$cs_file" "$tmp" "$class_name" "$method_name" "$timeout" "$HOST" "$PORT" <<'PYEOF'
import json, sys
cs, out, cls, method, timeout, host, port = sys.argv[1:8]
params = {
    "code": open(cs, encoding="utf-8").read(),
    "timeout_ms": int(timeout),
    "host": host,
    "port": int(port),
}
if cls:
    params["class_name"] = cls
if method:
    params["method_name"] = method
with open(out, "w", encoding="utf-8") as f:
    json.dump(params, f, ensure_ascii=False)
PYEOF

	cli raw device_script_execute --params-file "$tmp" \
		--timeout-ms $((timeout + 30000)) --output json
}

cmd_doctor() {
	cat <<'EOF'
== fu-device-probe 故障排查 ==
1. 找不到 adb                 → 设 DEVICE_PROBE_ADB=<adb.exe 绝对路径>
2. adb 无设备                 → 模拟器：启动后 adb connect <IP>:<PORT>；真机：检查 USB/无线调试
3. forward 失败               → adb devices 确认状态是 device（非 unauthorized/offline），重跑 forward
4. DEVICE_CONNECT_FAILED      → 设备前台没跑游戏 / 包不是 Development 构建 / 设备侧服务未启动
4b. 游戏内 HTTP 连不上（Curl error 7 / Cannot connect to destination host）
                              → 设备上的 127.0.0.1 是设备自己，不是 PC：
                                bash .claude/fu-device-probe.sh reverse
                                （或把 Resources/GameSetting/GameSettingConfig_Local.asset 的 ServerUrl 改成 PC 局域网 IP）
5. DEVICE_TIMEOUT             → 探针死循环或超时过短：--timeout 调大
6. PROBE_ASYNC_UNSUPPORTED    → 设备侧只支持同步入口，把 async Run(ctx) 改成同步 Main()
7. PROBE_ENTRY_NOT_FOUND      → 探针里没有公开静态无参方法；用 --class/--method 指定
8. PROBE_THROWN               → 探针自己抛异常，看 error 文本
9. 编译失败（compilationErrors）→ 真机无 UnityEditor，凡引用 UnityEditor.* 一律失败
10. 结果为空                  → 探针返回 null 时渲染为 "(null)"，检查入口方法返回值
EOF
}

case "${1:-}" in
	check)   cmd_check ;;
	forward) cmd_forward ;;
	run)     shift; cmd_run "$@" ;;
	reverse) cmd_reverse ;;
	doctor)  cmd_doctor ;;
	*)
		sed -n '2,7p' "$0" | sed 's/^# \{0,2\}//' >&2
		exit 1
		;;
esac
