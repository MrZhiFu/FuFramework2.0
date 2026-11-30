#!/bin/bash
# PostToolUse hook: detect Unity C# edits or config table edits, remind compile verification
# Marker dedup: inject the reminder once per batch, not on every file write.
# Marker cleanup: only fu-unity-compile.sh (exit 0) removes it (all sessions --
#   compilation is project-global, a passing build covers every session's edits).

# Parse file_path + session_id from stdin JSON in one pass (no backslashes in
# this python code: it lives inside bash double quotes, see traps-tooling)
LINE=$(python -c "
import sys, json
try:
    data = json.load(sys.stdin)
    sid = data.get('session_id', '')
    fp = data.get('tool_input', {}).get('file_path', '')
except Exception:
    sid = ''
    fp = ''
print(sid + chr(10) + fp)
")

SESSION_ID=$(printf '%s' "$LINE" | head -1 | tr -cd 'A-Za-z0-9_-')
FILE=$(printf '%s' "$LINE" | tail -1)

# Session-scoped marker: parallel sessions don't collide or leak into each
# other's Stop checks. No session_id in stdin -> fall back to shared marker.
if [ -n "$SESSION_ID" ]; then
    MARKER="/tmp/.claude-cs-verify-pending-${SESSION_ID:0:20}"
else
    MARKER="/tmp/.claude-cs-verify-pending"
fi

# Normalize Windows backslashes to forward slashes (bash-level; avoids
# backslash-quoting hell inside the bash double-quoted python code above)
FILE="${FILE//\\//}"

# Unity C# scripts: remind compile verification
if echo "$FILE" | grep -qE 'Unity/Assets/.*\.cs$'; then
    if [ ! -f "$MARKER" ]; then
        touch "$MARKER"
        echo '{"hookSpecificOutput":{"hookEventName":"PostToolUse","additionalContext":"[CS EDIT PENDING VERIFY] Unity C# file(s) changed. After finishing all .cs edits, you MUST run: bash .claude/fu-unity-compile.sh (0 errors = pass). The reminder is cleared only by a passing run."}}'
    else
        echo '{}'
    fi
# Config tables (Luban source only: Config/Excels, Config/Local; NOT Unity/Assets
# which holds generated YooAsset output): remind Luban regeneration
elif echo "$FILE" | grep -qE 'Config/(Excels|Local)/.*\.(xlsx|xls|xlsm|csv)$'; then
    if [ ! -f "$MARKER" ]; then
        touch "$MARKER"
        echo '{"hookSpecificOutput":{"hookEventName":"PostToolUse","additionalContext":"[CONFIG EDIT PENDING REGEN] Config table file(s) changed. Regenerate code/data, then verify: Config/gen-client-bin.bat and Config/gen-server-bin.bat, then bash .claude/fu-unity-compile.sh."}}'
    else
        echo '{}'
    fi
else
    echo '{}'
fi
