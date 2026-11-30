#!/bin/bash
# Stop hook: if THIS session's verify marker still exists, C#/config edits made
# in this session were never followed by a passing fu-unity-compile.sh. Force a
# reminder. Session-scoped markers prevent parallel sessions from leaking.

# Parse session_id from stdin JSON (same one-pass python as check-cs-verify.sh)
SESSION_ID=$(python -c "
import sys, json
try:
    print(json.load(sys.stdin).get('session_id', ''))
except Exception:
    print('')
" | tr -cd 'A-Za-z0-9_-')

if [ -n "$SESSION_ID" ]; then
    MARKER="/tmp/.claude-cs-verify-pending-${SESSION_ID:0:20}"
else
    MARKER="/tmp/.claude-cs-verify-pending"
fi

if [ -f "$MARKER" ]; then
    rm -f "$MARKER"
    MSG="[VERIFY NOT DONE] Unity C# or config table files were edited this turn but compilation verification has not passed. You MUST run: bash .claude/fu-unity-compile.sh (0 errors = pass). If the edits were config tables, also run Config/gen-client-bin.bat / gen-server-bin.bat first."
    python -c "import json,sys; print(json.dumps({'systemMessage':sys.argv[1]}))" "$MSG"
else
    echo '{}'
fi
