#!/usr/bin/env bash
# unity-cli 端口解析（供其他脚本 source）
#
# 背景：bridge 配置端口（默认 6400）被占用时会自动回退到 6401/6402…，但 unity-cli
# 的普通命令不会读锁文件、仍默认打 6400；而 6400 上可能残留"能握手、不回包"的旧监听，
# 表现为命令超时。这里统一从 `unity-cli instances list` 解析本项目实际在用的端口。
#
# 使用：
#   . "$SCRIPT_DIR/fu-unity-cli-port.sh"
#   port="$(fu_resolve_unity_cli_port "$UNITY_CLI" "$ROOT/Unity" 5000)" || 报错退出
#
# 规则：显式 UNITY_CLI_PORT 优先；否则只认 project_path 匹配且 status=up 的条目；
#       解析失败返回非 0，调用方必须明确报错，禁止静默回退默认端口。

# 探测可用的 python 解释器（过滤 WindowsApps 的 Store 占位 stub）
fu_detect_python() {
	if [ -n "${PYTHON_CMD:-}" ] && command -v "$PYTHON_CMD" >/dev/null 2>&1; then
		printf '%s' "$PYTHON_CMD"
		return 0
	fi
	local candidate
	for candidate in python3 python; do
		if command -v "$candidate" >/dev/null 2>&1 && "$candidate" --version >/dev/null 2>&1; then
			printf '%s' "$candidate"
			return 0
		fi
	done
	return 1
}

# 解析本项目 bridge 的实际端口并打印。
# 参数：$1 unity-cli 路径，$2 Unity 工程目录，$3 instances 探活超时毫秒（可选，默认 5000）
# 返回：0 成功（stdout 为端口号）；非 0 失败（调用方负责报错）
fu_resolve_unity_cli_port() {
	local cli="$1" project_dir="$2" timeout_ms="${3:-5000}"

	if [ -n "${UNITY_CLI_PORT:-}" ]; then
		printf '%s' "$UNITY_CLI_PORT"
		return 0
	fi

	local py
	py="$(fu_detect_python)" || {
		echo "[cli-port] 需要 python 解析 instances list（可设置 PYTHON_CMD 指定解释器）" >&2
		return 1
	}

	local json
	json="$("$cli" instances list --output json --timeout-ms "$timeout_ms" 2>/dev/null)" || return 1

	printf '%s' "$json" | "$py" -c '
import json, sys

project = sys.argv[1].replace("\\", "/").rstrip("/").lower()
try:
    data = json.load(sys.stdin).get("data") or []
except Exception:
    sys.exit(3)
for item in data:
    path = (item.get("project_path") or "").replace("\\", "/").rstrip("/").lower()
    if path == project and item.get("status") == "up" and item.get("port"):
        print(item["port"])
        sys.exit(0)
sys.exit(1)
' "$project_dir"
}
