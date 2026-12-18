"""Shared Claude/Codex edit and stop hooks, plus the Unity verification gate."""
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import uuid

ROOT = Path(__file__).resolve().parents[2]
RUNNER = "bash" if sys.argv[1:] == ["--claude"] else "python .claude/run-bash.py"
COMMAND = RUNNER + " .claude/fu-unity-compile.sh"
PATCH_PATH = re.compile(r"^\*\*\* (?:Add File|Update File|Delete File|Move to): (.+)$", re.MULTILINE)
PENDING = ROOT / ".fu-pending"
TABLE_TYPES = (".xlsx", ".xls", ".xlsm", ".csv")


def fingerprint(paths):
    digest = hashlib.sha256()
    for path in sorted(paths):
        if not path.is_symlink() and path.is_file():
            digest.update(path.relative_to(ROOT).as_posix().encode())
            digest.update(hashlib.sha256(path.read_bytes()).digest())
    return digest.hexdigest()


def scripts():
    # 只读 Assets 中 Git 跟踪或未忽略的 C#，覆盖脚本写入和删除，避免时间戳误报。
    paths = subprocess.check_output(
        ["git", "ls-files", "-co", "--exclude-standard", "-z", "--", ":(icase)Unity/Assets/*.cs"],
        cwd=ROOT).decode().split("\0")
    return fingerprint(ROOT / name for name in paths if name)


def tables():
    # openpyxl 写表不会经过 Edit/apply_patch，按内容核对，忽略 Excel 的临时锁文件。
    return fingerprint(path for folder in ("Config/Excels", "Config/Local")
                       for path in (ROOT / folder).rglob("*")
                       if path.suffix.lower() in TABLE_TYPES and not path.name.startswith("~$"))


def edits(event):
    data = event["tool_input"]
    paths = PATCH_PATH.findall(data.get("command", ""))
    if data.get("file_path"):
        paths.append(data["file_path"])
    kind = None
    for name in paths:
        path = Path(event.get("cwd") or ROOT, name.strip().replace("\\", "/")).resolve()
        if not path.is_relative_to(ROOT):
            continue
        rel = path.relative_to(ROOT).as_posix().lower()
        if rel.startswith(("config/excels/", "config/local/")) and rel.endswith(TABLE_TYPES):
            return "config"
        if rel.startswith("unity/assets/") and rel.endswith(".cs"):
            kind = "cs"
    return kind


def hook(event):
    session = hashlib.sha256(event["session_id"].encode()).hexdigest()
    baseline = PENDING / ("tables-" + session)
    code = PENDING / ("scripts-" + session)
    if event["hook_event_name"] == "SessionStart":
        PENDING.mkdir(exist_ok=True)
        if not baseline.exists():
            baseline.write_text(tables())
        if not code.exists():
            code.write_text(scripts())
        return {}
    stop = event["hook_event_name"] == "Stop"
    kind = None if stop else edits(event)
    if not stop and not kind:
        return {}
    pending = {p.suffix for p in PENDING.glob(session + ".*")}
    if stop:
        if baseline.exists() and baseline.read_text() != tables():
            pending.add(".config")
        if not pending and code.exists() and code.read_text() != scripts():
            pending.add(".cs")
        if not pending:
            return {}
        command = COMMAND + (" --config" if ".config" in pending else "")
        reason = f"[VERIFY NOT DONE] 在仓库根执行 {command}。若验证受阻，明确报告失败原因，不能宣称通过。"
        if event.get("stop_hook_active"):
            return {"systemMessage": reason}
        return {"decision": "block", "reason": reason}

    PENDING.mkdir(exist_ok=True)
    # 每次编辑都有独立标记，编译期间的新编辑不被上一轮清除。
    (PENDING / f"{session}.{uuid.uuid4().hex}.{kind}").touch()
    if ".config" in pending or (kind == "cs" and pending):
        return {}
    message = "[CONFIG EDIT PENDING REGEN] " if kind == "config" else "[CS EDIT PENDING VERIFY] "
    message += "主会话在仓库根执行 " + COMMAND + (" --config" if kind == "config" else "")
    return {"hookSpecificOutput": {"hookEventName": "PostToolUse", "additionalContext": message}}


def markers():
    return {p.name for p in PENDING.glob("*") if re.fullmatch(r"[a-f0-9]{64}\.[a-f0-9]{32}\.(cs|config)", p.name)}


def prepare(force):
    snapshot = markers()
    digest = None
    if force or any(name.endswith(".config") for name in snapshot):
        digest = tables()
        for side in ("client", "server"):
            script = f"gen-{side}-bin"
            cmd = (["cmd.exe", "/d", "/c", script + ".bat", "ci"] if os.name == "nt"
                   else ["bash", script + ".sh", "ci"])
            result = subprocess.run(cmd, cwd=ROOT / "Config", stdout=sys.stderr, stdin=subprocess.DEVNULL)
            if result.returncode:
                sys.exit(f"{script} failed ({result.returncode})")
    print(json.dumps([sorted(snapshot), digest, scripts()]))


def finish():
    snapshot, digest, code = json.load(sys.stdin)
    if code != scripts() or markers().difference(snapshot):
        sys.exit("New edits during verification. Run verification again.")
    if digest and digest != tables():
        sys.exit("Configuration changed during verification. Run again with --config.")
    for prefix, value in (("scripts-", code), ("tables-", digest)):
        if value:
            for baseline in PENDING.glob(prefix + "*"):
                baseline.write_text(value)
    for name in markers().intersection(snapshot):
        (PENDING / name).unlink(missing_ok=True)


if __name__ == "__main__":
    if sys.argv[1:] == ["--start"]:
        hook(json.load(sys.stdin.buffer))
    elif sys.argv[1:2] == ["--prepare"]:
        prepare("--config" in sys.argv[2:])
    elif sys.argv[1:] == ["--finish"]:
        finish()
    else:
        print(json.dumps(hook(json.load(sys.stdin.buffer))))
