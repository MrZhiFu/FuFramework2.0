"""Test the real generators in an isolated checkout with a prebuilt Luban."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

repo = Path(__file__).resolve().parents[1]
if not (repo / "Tools/Luban/bin/Luban.dll").is_file():
    sys.exit("Build Luban before running this test.")


def generate(root, platform, extension, success):
    script = f"Config/gen-{platform}-bin.{extension}"
    if extension == "bat":
        command = ["cmd", "/d", "/c", str(Path(script)), "ci"]
    else:
        command = [sys.executable, repo / ".claude/run-bash.py", script, "ci"]
    result = subprocess.run(command, cwd=root, stdin=subprocess.DEVNULL, timeout=90,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    if (result.returncode == 0) != success:
        sys.stderr.buffer.write(result.stdout)
        raise AssertionError((script, result.returncode))


for ext in (["bat", "sh"] if os.name == "nt" else ["sh"]):
    with tempfile.TemporaryDirectory(prefix="fu luban ") as temp:
        root = Path(temp)
        for folder in ("Config", "Tools/Luban/bin"):
            shutil.copytree(repo / folder, root / folder)
        asset = "Unity/Assets/AssetBundleCollectorSetting.asset"
        (root / asset).parent.mkdir(parents=True)
        shutil.copy(repo / asset, root / asset)
        for target, data in [("client", "Unity/Assets/Bundles/Config/Data"),
                             ("server", "Server/FuFramework.Config/Data")]:
            generate(root, target, ext, True)
            assert any((root / data).glob("*.bytes")), data

        (root / "Config/sync_localization_yooasset_collectors.py").write_text("raise SystemExit(9)")
        generate(root, "client", ext, False)
        (root / "Config/sync_localization_yooasset_collectors.py").write_text("pass")
        (root / "Config/luban.conf").write_text("{}")
        for target in ("client", "server"):
            generate(root, target, ext, False)
        print(ext, "OK")
