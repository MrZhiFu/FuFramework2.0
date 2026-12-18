#!/usr/bin/env bash
# FuFramework Unity 编译验证脚本。
#
# 用途：改完 .cs 后跑一次，确认 Unity 侧编译 0 错误。
# 内部流程：解析 bridge 端口 -> 连上编辑器 -> 停 Play -> 清控制台 -> 刷新资源 -> 轮询编译状态 -> 判定结果。
# 端口来源：UNITY_CLI_PORT 显式指定优先；否则从 `unity-cli instances list` 自动发现本项目实际端口
#           （bridge 配置端口被占用时会回退到 6401/6402…，不能假设 6400）。
#
# 退出码：
#   0 = 编译完成且无错误
#   1 = 有编译错误（会打印错误列表）
#   2 = Unity 编辑器未连接
#   3 = 等待超时，编译未结束（不能当作通过）
#   4 = 读不到编译状态（unity-cli 返回异常）
#   6 = 配置生成、资源刷新或验证状态检查失败
#   5 = 编译完成但未检测到域重载（改动未生效，不能当作通过）
set -u

# 禁止自更新：CLI 是版本库文件，自更新会覆盖它并污染工作区（还会阻塞退出上百秒）
export UNITY_CLI_NO_AUTO_UPDATE=1
export UNITY_CLI_HOST=127.0.0.1

# CLI 随项目分发（不在 PATH 中），用仓库根解析绝对路径，保证任意 cwd 都能找到
REPO_ROOT="$(git rev-parse --show-toplevel)"
UNITY_CLI="$REPO_ROOT/Tools/UnityCli/unity-cli.exe"
UNITY_PROJECT_DIR="$REPO_ROOT/Unity"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck source=fu-unity-cli-port.sh
. "$SCRIPT_DIR/fu-unity-cli-port.sh"

UNITY_CLI_TIMEOUT_MS=15000   # 单条 unity-cli 命令的超时
POLL_INTERVAL=2              # 轮询编译状态的间隔（秒）
WAIT_SECONDS=120             # 等待编译完成的上限（秒）

# --config 也覆盖通过脚本改表、没有触发 Edit 钩子的情况。
gate="$SCRIPT_DIR/hooks/codex-verify.py"
snapshot=$(python "$gate" --prepare "$@") || exit 6

# ---------- 步骤 1：解析端口并确认编辑器在线 ----------
# bridge 可能已回退到 6401/6402…，先取本项目实际端口；取不到就明确报错，绝不静默打默认 6400
if ! CLI_PORT="$(fu_resolve_unity_cli_port "$UNITY_CLI" "$UNITY_PROJECT_DIR" "$UNITY_CLI_TIMEOUT_MS")"; then
  echo "[fu-unity-compile] ERROR: cannot determine the bridge port for $UNITY_PROJECT_DIR."
  echo "[fu-unity-compile] Open the Unity project (and wait for compilation) or set UNITY_CLI_PORT=<port>."
  exit 2
fi
cli() { "$UNITY_CLI" --port "$CLI_PORT" "$@"; }

# ---------- 域重载确认准备 ----------
# 只等 isCompiling=false 不够：编译结束后域重载可能被推迟（尤其在编辑器失焦时）。
# 记录日志基线，编译后必须看到新的 "Reloading assemblies" 才判定改动真正生效。
LOG_FILE="${LOCALAPPDATA//\\//}/Unity/Editor/Editor.log"
LOG_SIZE_BEFORE=0
if [ -f "$LOG_FILE" ]; then
  LOG_SIZE_BEFORE=$(wc -c < "$LOG_FILE" 2>/dev/null | tr -d '[:space:]')
  [ -n "$LOG_SIZE_BEFORE" ] || LOG_SIZE_BEFORE=0
fi
new_log_contains_reload() {
  [ -f "$LOG_FILE" ] || return 1
  tail -c +$((LOG_SIZE_BEFORE + 1)) "$LOG_FILE" 2>/dev/null | grep -q "Reloading assemblies"
}

# 连不上就没法继续，直接退出 2，避免后面的命令逐个超时拖时间
if ! cli system ping --timeout-ms "$UNITY_CLI_TIMEOUT_MS" >/dev/null 2>&1; then
  echo "[fu-unity-compile] ERROR: Unity Editor not connected (unity-cli ping failed)."
  echo "[fu-unity-compile] Open the Unity project first, then retry."
  exit 2
fi

# ---------- 步骤 2：停掉 Play 模式 ----------
# Play 模式下资源库操作会被 bridge 阻断（PLAY_MODE_BLOCKED），不停 Play 刷新必然失败
if cli tool call get_editor_state --output json >/dev/null 2>&1; then
  if cli tool call get_editor_state --output json 2>/dev/null | grep -q '"isPlaying"[[:space:]]*:[[:space:]]*true'; then
    echo "[fu-unity-compile] NOTE: stopping Play mode first."
    cli tool call stop_game >/dev/null 2>&1
  fi
fi

# ---------- 步骤 3：清控制台 + 刷新资源 ----------
# 必须先清：read_console 是消费式读取，上一次的残留错误会干扰本次判定
cli tool call clear_console >/dev/null 2>&1
# 刷新失败时读到的可能是上一次的编译状态。
if ! cli tool call refresh_assets >/dev/null 2>&1; then
  echo "[fu-unity-compile] ERROR: refresh_assets failed; compilation state may be stale."
  exit 6
fi

# ---------- 步骤 4：轮询等待编译结束 ----------
# 编译是异步的：刷新后要等 isCompiling 变 false 才能读错误数，否则读到的是上一轮状态
state=""
compiling="unknown"
saw_compiling=0
elapsed=0

# 先观察最多 5 秒：轮询间隔可能错过极短的编译窗口；出现编译或新的域重载即视为有变化。
observe=0
while [ "$observe" -lt 5 ]; do
  if new_log_contains_reload; then break; fi
  state=$(cli tool call get_compilation_state --output json --timeout-ms "$UNITY_CLI_TIMEOUT_MS" 2>/dev/null)
  compiling=$(printf '%s' "$state" | grep -o '"isCompiling"[[:space:]]*:[[:space:]]*[a-z]*' | grep -o 'true\|false' | head -1)
  if [ "$compiling" = "true" ]; then saw_compiling=1; break; fi
  sleep 1
  observe=$((observe + 1))
done

while [ "$elapsed" -lt "$WAIT_SECONDS" ]; do
  state=$(cli tool call get_compilation_state --output json --timeout-ms "$UNITY_CLI_TIMEOUT_MS" 2>/dev/null)
  # JSON 字段用 grep 提取，不依赖 jq（Git Bash 环境不保证有 jq）
  compiling=$(printf '%s' "$state" | grep -o '"isCompiling"[[:space:]]*:[[:space:]]*[a-z]*' | grep -o 'true\|false' | head -1)
  if [ "$compiling" = "true" ]; then
    saw_compiling=1
  fi
  if [ "$compiling" = "false" ]; then
    break
  fi
  sleep "$POLL_INTERVAL"
  elapsed=$((elapsed + POLL_INTERVAL))
done

# ---------- 步骤 5：编译没结束就不能判通过 ----------
# 这一条是防"假 PASS"的关键：超时退出循环时 isCompiling 可能仍是 true，
# 若此时直接读 errorCount 会得到 0，从而误报编译通过
if [ "$compiling" != "false" ]; then
  echo "[fu-unity-compile] ERROR: compilation did not finish within ${WAIT_SECONDS}s."
  echo "[fu-unity-compile] Last state:"
  printf '%s\n' "$state"
  exit 3
fi

# ---------- 步骤 6：读错误数并判定 ----------
errors=$(printf '%s' "$state" | grep -o '"errorCount"[[:space:]]*:[[:space:]]*[0-9]*' | grep -o '[0-9]\+' | head -1)

# 取不到 errorCount 说明返回体异常，与"0 错误"是两回事，用独立退出码区分
if [ -z "${errors:-}" ]; then
  echo "[fu-unity-compile] ERROR: could not read compilation state from unity-cli."
  printf '%s\n' "$state"
  exit 4
fi

if [ "$errors" = "0" ]; then
  # 域重载确认：编译通过不等于改动生效；后台可能把重载推迟到窗口聚焦。
  if [ -f "$LOG_FILE" ]; then
    if new_log_contains_reload; then
      pass_message="[fu-unity-compile] PASS: no compile errors (domain reload confirmed)."
    elif [ "$saw_compiling" = "1" ]; then
      reload_wait=0
      reload_ok=0
      while [ "$reload_wait" -lt 60 ]; do
        sleep 1
        reload_wait=$((reload_wait + 1))
        if new_log_contains_reload; then
          reload_ok=1
          break
        fi
      done
      if [ "$reload_ok" != "1" ]; then
        echo "[fu-unity-compile] ERROR: compile finished but no domain reload detected within 60s."
        echo "[fu-unity-compile] The editor may be deferring the reload until it regains focus; do not treat this as pass."
        exit 5
      fi
      pass_message="[fu-unity-compile] PASS: no compile errors (domain reload confirmed)."
    else
      pass_message="[fu-unity-compile] PASS: no compile errors (no code changes detected; nothing to reload)."
    fi
  else
    echo "[fu-unity-compile] WARN: cannot verify domain reload (Editor.log not found at $LOG_FILE)."
    pass_message="[fu-unity-compile] PASS: no compile errors."
  fi
  printf '%s' "$snapshot" | python "$gate" --finish || exit 6
  echo "$pass_message"
  exit 0
fi

# ---------- 步骤 7：有错时列出错误详情 ----------
# 只取 Error/Exception 两类，限制 20 条避免刷屏；参数经临时文件传入（schema 要求严格）
echo "[fu-unity-compile] FAIL: $errors compile error(s):"
params_file="${TMPDIR:-/tmp}/fu-console-params.$$.json"
printf '{"logTypes": ["Error", "Exception"], "count": 20}\n' > "$params_file"
cli tool call read_console --params-file "$params_file" 2>&1
rm -f "$params_file"
exit 1
