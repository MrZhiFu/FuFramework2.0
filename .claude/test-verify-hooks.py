"""Run the real verification flow against isolated generator and Unity CLI fixtures."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

source = Path(__file__).resolve().parent
with tempfile.TemporaryDirectory(prefix="fu verify ") as temp:
    root = Path(temp)
    subprocess.run(["git", "init", "-q"], cwd=root, check=True)
    scripts = root / ".claude"
    shutil.copytree(source / "hooks", scripts / "hooks")
    for name in ("fu-unity-compile.sh", "fu-unity-cli-port.sh", "run-bash.py"):
        shutil.copy(source / name, scripts)
    config = root / "Config"
    config.mkdir()
    for side in ("client", "server"):
        stub = config / f"gen-{side}-bin"
        stub.with_suffix(".bat").write_text(
            f'@echo off\nif not "%1"=="ci" exit /b 2\necho {side}>>trace\nif "%FAIL%"=="{side}" exit /b 1\nexit /b 0\n')
        stub.with_suffix(".sh").write_text(
            f'test "$1" = ci || exit 2\necho {side} >>trace\ntest "$FAIL" != {side}\n', newline="\n")
    cli = root / "Tools/UnityCli/unity-cli.exe"
    cli.parent.mkdir(parents=True)
    cli.write_text("""#!/usr/bin/env bash
case "$*" in
  *refresh_assets*) [[ "$FAIL" != refresh ]] ;;
  *get_compilation_state*)
    if [[ ! -e started ]]; then touch started; echo '{"isCompiling":true}'
    elif [[ "$FAIL" == compile ]]; then echo '{"isCompiling":false,"errorCount":1}'
    else echo '{"isCompiling":false,"errorCount":0}'; fi ;;
esac
""", newline="\n")
    cli.chmod(0o755)
    gate = [sys.executable, str(scripts / "hooks/codex-verify.py")]

    def send(session, path=None, active=False):
        data = dict(session_id=session, cwd=temp, hook_event_name="Stop", stop_hook_active=active)
        if path:
            data.update(hook_event_name="PostToolUse", tool_input={"command": "*** Update File: " + path})
        return json.loads(subprocess.check_output(gate, cwd=root, input=json.dumps(data).encode()))

    def verify(fail, code, *args):
        (root / "started").unlink(missing_ok=True)
        trace = config / "trace"
        trace.unlink(missing_ok=True)
        result = subprocess.run([sys.executable, ".claude/run-bash.py", ".claude/fu-unity-compile.sh", *args],
                                env=dict(os.environ, FAIL=fail, UNITY_CLI_PORT="6400", LOCALAPPDATA=temp),
                                cwd=root, capture_output=True, timeout=30)
        assert result.returncode == code, (fail, result.stdout, result.stderr)
        assert trace.read_text().splitlines() == (["client"] if fail == "client" else ["client", "server"])

    cs = "Unity/Assets/Probe.cs"
    table = "Config/Excels/Probe.xlsx"
    assert "CS EDIT" in str(send("a", cs))
    assert not send("a", cs)
    assert "CONFIG EDIT" in str(send("a", table))
    assert not send("a", table)
    assert not send("b")
    assert "CONFIG EDIT" in str(send("b", table))
    assert not send("b", cs)
    assert send("a")["decision"] == "block"
    assert "systemMessage" in send("a", active=True)
    for failure, code in (("client", 6), ("server", 6), ("refresh", 6), ("compile", 1)):
        verify(failure, code)
        assert "--config" in send("a")["reason"]
    verify("", 0)
    assert not send("a") and not send("b")
    book = config / "Excels/Probe.xlsx"
    book.parent.mkdir()
    book.write_bytes(b"existing edits")
    start = json.dumps(dict(session_id="a", hook_event_name="SessionStart")).encode()
    subprocess.run([*gate, "--start"], input=start, check=True)
    assert not send("a")
    book.write_bytes(b"changed outside patch tool")
    assert "--config" in send("a")["reason"]
    snapshot = subprocess.check_output([*gate, "--prepare", "--config"], cwd=root)
    book.write_bytes(b"changed during generation")
    assert subprocess.run([*gate, "--finish"], input=snapshot, capture_output=True).returncode
    assert "--config" in send("a")["reason"]
    verify("", 0, "--config")
    assert not send("a")
    other = json.dumps(dict(session_id="b", hook_event_name="SessionStart")).encode()
    subprocess.run([*gate, "--start"], input=other, check=True)
    source_file = root / cs
    source_file.parent.mkdir(parents=True)
    source_file.write_text("class Probe {}")
    assert send("a").get("decision") == "block", "missed C# created by a script"
    snapshot = subprocess.check_output([*gate, "--prepare"], cwd=root)
    source_file.write_text("class Probe { int x; }")
    assert subprocess.run([*gate, "--finish"], input=snapshot, capture_output=True).returncode
    book.write_bytes(b"first session")
    snapshot = subprocess.check_output([*gate, "--prepare", "--config"], cwd=root)
    book.write_bytes(b"second session")
    assert subprocess.run([*gate, "--finish"], input=snapshot, capture_output=True).returncode
    assert all("--config" in send(s)["reason"] for s in ("a", "b"))
    verify("", 0, "--config")
    assert not send("a") and not send("b")
    source_file.unlink()
    assert send("b")["decision"] == "block"
    send("a", cs)
    snapshot = subprocess.check_output([*gate, "--prepare"], cwd=root)
    send("a", cs)
    assert subprocess.run([*gate, "--finish"], cwd=root, input=snapshot, capture_output=True).returncode
    assert send("a")["decision"] == "block"
    print("Verification gate OK")
