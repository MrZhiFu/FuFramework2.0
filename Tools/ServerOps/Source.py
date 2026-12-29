"""管理端的固定构建入口。Git 仅提供固定提交的输入，生成器和发布脚本来自宿主。"""
import base64
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Config"))
from client_schema import GENERATED, signature

SERVER = Path("Server/FuFramework.Config")
CLIENT = Path("Unity/Assets/Bundles/Config/Data")
SHARED = ("tbitem", "tbachievement", "tbglobaldefine")
REPO = Path(os.environ.get("FU_SOURCE_REPO", ROOT)).resolve()


def git(*args):
    result = subprocess.run(["git", "-C", REPO, *args], stdin=subprocess.DEVNULL,
                            stdout=subprocess.PIPE, check=True, timeout=90)
    return result.stdout.decode("utf-8", errors="replace").strip()


def refs():
    lines = git("for-each-ref", "--format=%(refname)", "refs/heads", "refs/remotes/origin", "refs/tags")
    return [x for x in lines.splitlines() if not x.endswith("/HEAD")]


def check(reference, commit):
    if reference not in refs() or not re.fullmatch("[a-f0-9]{40}", commit):
        raise ValueError("请选择合法的分支和完整提交")
    git("merge-base", "--is-ancestor", commit, reference)


def extract(target, commit, full):
    # 不运行分支里的脚本，数据预览只读表定义与 Excel。
    paths = ["Config/Defines", "Config/Excels"]
    if full:
        paths.append("Server")
    archive = target / "snapshot.zip"
    git("archive", "--format=zip", "-o", str(archive), commit, "--", *paths)
    with zipfile.ZipFile(archive) as package:
        for entry in package.infolist():
            name = entry.filename
            if entry.is_dir() or not re.fullmatch(
                    r"Config/(Excels/.+\.xlsx|Defines/.+\.xml)|Server/(.+\.(cs|csproj|sln|bat)|FuFramework.Launcher/Configs/app_log.config)", name):
                continue
            if "\\" in name or ":" in name or ".." in name.split("/") or (entry.external_attr >> 16) & 0o170000 == 0o120000:
                raise ValueError("无效的 Git 文件路径")
            package.extract(entry, target)
    archive.unlink()
    shutil.copyfile(ROOT / "Config/luban.conf", target / "Config/luban.conf")


def generate(target):
    generator = ROOT / "Tools/Luban/bin/Luban.dll"
    if not generator.is_file():
        raise ValueError("请在宿主先构建 Luban")
    for side, code, data, tables in [
        ("server", "cs-dotnet-bin", SERVER / "Data", SERVER / "Config"),
        ("client", "cs-bin", CLIENT, GENERATED),
    ]:
        params = [f"outputDataDir=../{data.as_posix()}", f"{code}.outputCodeDir=../{tables.as_posix()}",
                  "tableImporter.name=fuframework", "tableImporter.target=" + side,
                  "l10n.provider=fuframework", "l10n.textFile.keyFieldName=key", "l10n.textFile.path=./Excels/Local/"]
        if side == "client":
            params.append("dataPostprocess=split-localization")
        args = ["dotnet", generator, "-t", side, "-d", "bin", "-c", code, "--conf", "./luban.conf"]
        for value in params:
            args.extend(["-x", value])
        subprocess.run(args, cwd=target / "Config", stdout=sys.stderr, check=True, timeout=100)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def pack(src, output, client):
    # 仅发送双端业务表的客户端导出，绝不使用服务端数据作为客户端的回退。
    payload = {"schema": signature(client / GENERATED)}
    for name in SHARED:
        payload[name] = base64.b64encode((client / CLIENT / (name + ".bytes")).read_bytes()).decode("ascii")
    data = json.dumps(payload, separators=(",", ":")).encode("ascii")
    if len(data) > 4 * 1024 * 1024:
        raise ValueError("研发配置包超过 4 MiB，请拆分后发布")
    (output / "client.json").write_bytes(data)
    return {"server": signature(src / SERVER / "Config"), "client": payload["schema"],
            "hashes": {p.name: digest(p) for p in sorted((output / "Data").glob("*.bytes"))},
            "clientHash": digest(output / "client.json")}


def execute(body):
    op = body["op"]
    if op == "fetch":
        git("-c", "credential.interactive=false", "fetch", "--no-recurse-submodules", "--prune", "origin")
    if op in ("fetch", "refs"):
        return {"refs": refs()}
    ref = body["ref"]
    if ref not in refs():
        raise ValueError("分支不存在，请刷新")
    if op == "history":
        rows = git("log", "-60", "--format=%H%x09%as%x09%an%x09%s", ref, "--")
        return {"history": [line.split("\t", 3) for line in rows.splitlines() if line.count("\t") >= 3]}
    sha = body["commit"]
    check(ref, sha)
    if op == "snapshot":
        src = Path(body["src"])
        src.mkdir(parents=True)
        extract(src, sha, True)
        component = src / SERVER / "ConfigComponent.cs"
        if not component.exists() or "FU_CONFIG_HOME" not in component.read_text(encoding="utf-8-sig"):
            raise ValueError("该提交缺少受管配置热更能力，请选择升级后的提交")
        generate(src)
        return {}
    if op != "prepare":
        raise ValueError("未知操作")
    stage = Path(body["stage"])
    with tempfile.TemporaryDirectory(dir=stage.parent) as tmp:
        root = Path(tmp)
        extract(root, sha, False)
        generate(root)
        candidate = root / "candidate"
        shutil.copytree(root / SERVER / "Data", candidate / "Data")
        meta = pack(root, candidate, root)
        meta.update(ref=ref, commit=sha)
        (candidate / "schema.json").write_text(json.dumps(meta), encoding="utf8")
        candidate.rename(stage)
    return meta


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    if sys.argv[1] == "pack":
        source, output = map(Path, sys.argv[2:4])
        content = pack(source, output, source)
        (output / "schema.json").write_text(json.dumps(content), encoding="utf8")
    else:
        request = (dict(op="snapshot", src=sys.argv[2], ref=sys.argv[3], commit=sys.argv[4])
                   if sys.argv[1] == "snapshot" else json.load(sys.stdin.buffer))
        print(json.dumps(execute(request)))
