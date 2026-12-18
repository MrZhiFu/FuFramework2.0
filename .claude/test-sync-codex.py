"""在临时仓库中验证同步，不改工作区。运行 python .claude/test-sync-codex.py。"""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import tomllib
import uuid

source = Path(__file__).resolve().parent
with tempfile.TemporaryDirectory(prefix="fu hooks ") as temp:
    root = Path(temp)
    for name in ("skills", "agents", "memory/feature-map"):
        shutil.copytree(source / name, root / ".claude" / name)
    shutil.copy(source / "sync-codex.py", root / ".claude")
    shutil.copy(source.parent / "CLAUDE.md", root)

    def run(*args, code=0, event=None):
        result = subprocess.run([sys.executable, ".claude/sync-codex.py", *args], cwd=root,
                                input=json.dumps({"hook_event_name": event}), capture_output=True, text=True)
        assert result.returncode == code, (result.stdout, result.stderr)
        if event:
            return json.loads(result.stdout)["hookSpecificOutput"]["additionalContext"]
        return result.stdout

    run()
    run("--check")
    native = "bash .claude/fu-unity-compile.sh"
    adapted = "python .claude/run-bash.py .claude/fu-unity-compile.sh"
    assert native + " --config" in (root / "CLAUDE.md").read_text(encoding="utf-8")
    assert adapted + " --config" in (root / "AGENTS.md").read_text(encoding="utf-8")
    for path in (root / ".claude/skills").glob("*/SKILL.md"):
        original = path.read_text(encoding="utf-8")
        generated = (root / ".agents/skills" / path.parent.name / "SKILL.md").read_text(encoding="utf-8")
        assert "run-bash.py" not in original, path
        assert original.count("bash .claude/") == generated.count("python .claude/run-bash.py .claude/"), path
    assert adapted in run("--hook", event="SessionStart")
    for name in ("agent-quality-checker", "agent-feature-reviewer"):
        role_file = root / ".codex/agents" / (name + ".toml")
        assert tomllib.loads(role_file.read_text(encoding="utf-8"))["sandbox_mode"] == "read-only"
        header = (root / ".claude/agents" / (name + ".md")).read_text(encoding="utf-8").split("---")[1]
        tools = json.loads(next(line[6:] for line in header.splitlines() if line.startswith("tools:")))
        assert set(tools) <= {"Read", "Grep", "Glob"}
    skill = "skills/fu-config-edit/SKILL.md"
    role = "agents/agent-fu-dev"
    for path in ("CLAUDE.md", ".claude/" + skill, ".claude/" + role + ".md"):
        with (root / path).open("a", encoding="utf-8") as file:
            file.write("\n同步测试\n")
    assert len(run("--check", code=1).splitlines()) == 3
    assert "fu-using-project-skills" in run("--hook", event="SessionStart")
    for path in ("AGENTS.md", ".agents/" + skill):
        assert "同步测试" in (root / path).read_text(encoding="utf-8")
    agent = root / (".codex/" + role + ".toml")
    assert "同步测试" in tomllib.loads(agent.read_text(encoding="utf-8"))["developer_instructions"]
    (root / (".claude/" + role + ".md")).unlink()
    custom = agent.with_name("custom.toml")
    custom.write_text("# custom")
    (root / (".agents/" + skill)).write_text("drift")
    assert len(run("--check", code=1).splitlines()) == 2
    context = run("--hook", event="UserPromptSubmit")
    assert "ui.md" in context and "config.md" in context
    assert not agent.exists() and custom.exists()
    run("--check")

    # 与真实项目一样从 Unity 子目录调用注册命令，避免只测根目录。
    subprocess.run(["git", "init", "-q"], cwd=root, check=True)
    shutil.copytree(source / "hooks", root / ".claude/hooks")
    shutil.copy(source / "run-bash.py", root / ".claude")
    cwd = root / "Unity"
    cwd.mkdir()
    hooks = json.loads((source.parent / ".codex/hooks.json").read_text(encoding="utf-8"))["hooks"]
    session = uuid.uuid4().hex
    for event in ("SessionStart", "UserPromptSubmit", "PostToolUse", "Stop"):
        command = hooks[event][0]["hooks"][0]["command"]
        payload = dict(hook_event_name=event, session_id=session, cwd=str(cwd),
                       tool_input={"command": "*** Update File: Assets/Probe.cs"})
        output = json.loads(subprocess.check_output(command, shell=True, cwd=cwd,
                                                   input=json.dumps(payload).encode()))
        if event == "Stop":
            assert output["decision"] == "block" and "VERIFY NOT DONE" in output["reason"]
            assert adapted in output["reason"]
        else:
            assert output["hookSpecificOutput"]["hookEventName"] == event
            assert output["hookSpecificOutput"]["additionalContext"]
    for script, event in (("check-cs-verify.sh", "PostToolUse"), ("check-verify-pending.sh", "Stop")):
        payload = dict(hook_event_name=event, session_id="claude", cwd=str(cwd),
                       tool_input={"file_path": "../Config/Excels/Probe.xlsx"})
        result = subprocess.check_output([sys.executable, root / ".claude/run-bash.py",
                                          root / ".claude/hooks" / script], cwd=cwd,
                                         input=json.dumps(payload).encode())
        assert native + " --config" in str(json.loads(result)) and b"run-bash.py" not in result
    print("OK")

# 可选检查直接验证本机 Codex 可见内容，避免仅验证文件存在。
if "--native" in sys.argv:
    cli = ["codex"]
    if sys.platform == "win32" and not shutil.which("codex"):
        cli = ["powershell.exe", "-NoProfile", "-Command", "codex"]
    prompt = json.loads(subprocess.check_output(
        [*cli, "debug", "prompt-input", "项目配置验收"], cwd=source.parent))
    messages = [part.get("text", "") for item in prompt for part in item.get("content", [])
                if isinstance(part, dict)]
    tools = json.dumps([item["tools"] for item in prompt if item["type"] == "additional_tools"])
    guide = (source.parent / "AGENTS.md").read_text(encoding="utf-8").strip()
    assert any(guide in msg for msg in messages)
    for skill in (source / "skills").glob("*/SKILL.md"):
        assert any(f"- {skill.parent.name}: (file:" in msg for msg in messages), skill
    for role in (source / "agents").glob("*.md"):
        assert role.stem + ": {" in tools, role
    print("Codex prompt OK")
