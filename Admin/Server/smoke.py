"""在 Unity/.unity 中发布临时 Admin 和 Game 测试替身，不连接 Mongo 或现有服务器。"""

import base64
import hashlib
import hmac
import json
import os
import secrets
import shutil
import socket
import struct
import subprocess
import tempfile
import time
import urllib.error
import urllib.request
from pathlib import Path

SERVER = Path(__file__).resolve().parent
LAB = SERVER.parents[1] / "Unity" / ".unity" / "server-e" / "admin"
PROJECT = """<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>"""
# TestHttpHandler 和在线列表的 data 是已编码字符串，GM 角色快照是直接嵌套对象。
GAME = r'''
using System.Text.Json.Nodes;

var app = WebApplication.CreateBuilder(args).Build();
new Thread(() =>
{
    while (Console.ReadLine() is { } line && line != "stop") { }
    app.Lifetime.StopApplication();
}) { IsBackground = true }.Start();
app.Run(async context =>
{
    if (context.Request.Headers["X-Fu-Admin"].ToString() != Environment.GetEnvironmentVariable("FU_GAME_ADMIN_TOKEN"))
    {
        context.Response.StatusCode = 403;
        return;
    }
    var token = context.RequestAborted;
    var body = (await JsonNode.ParseAsync(context.Request.Body, cancellationToken: token))!.AsObject();
    JsonNode data = context.Request.Path.Value switch
    {
        "/game/api/test" => "{\"Message\":\"hello\"}",
        "/game/api/reload" => (body["config"] ?? body["version"])!.DeepClone(),
        "/game/api/req_admin_player" or "/game/api/kick_off_line_by_user_id_player" => body,
        "/game/api/get_online_player_list" => "[{\"RoleId\":9007199254740993,\"CreateTime\":\"date\"}]",
        _ => "wrong"
    };
    var result = new JsonObject { ["code"] = 0, ["message"] = "", ["data"] = data };
    await context.Response.WriteAsync(result.ToJsonString(), token);
});
await app.RunAsync();
File.WriteAllText("game-stopped.txt", Environment.GetEnvironmentVariable("DataBaseName"));
'''


def publish(root, env):
    """所有中间文件和发布内容均写入本次临时目录。"""
    shutil.copytree(SERVER, root / "Server", ignore=shutil.ignore_patterns("bin", "obj", "__pycache__"))
    shutil.copytree(SERVER.parent / "Web", root / "Web")
    stub = root / "Stub"
    stub.mkdir()
    (stub / "FuFramework.Launcher.csproj").write_text(PROJECT, encoding="utf-8")
    (stub / "Program.cs").write_text(GAME, encoding="utf-8")
    for project, output in [("Server", "admin"), ("Stub", "game")]:
        subprocess.run(["dotnet", "publish", str(root / project), "-c", "Release", "-o", str(root / output)],
                       env=env, cwd=root, check=True, timeout=120)
    for version in ("a", "b", "c", "broken", "badcfg", "tampered"):
        target = root / "artifacts" / version
        shutil.copytree(root / "game", target)
        (target / "hotfix").mkdir()
        (target / "hotfix" / "FuFramework.Hotfix.dll").write_text(version)
        if version in ("a", "b"):
            (target / "Data").mkdir()
            (target / "Data/tbitem.bytes").write_bytes(b"original")
            (target / "client.json").write_bytes(b"{}")
            meta = {"server": "server", "client": "client", "clientHash": hashlib.sha256(b"{}").hexdigest(),
                    "hashes": {"tbitem.bytes": hashlib.sha256(b"original").hexdigest()}}
            (target / "schema.json").write_text(json.dumps(meta))
        if version == "broken":
            (target / "FuFramework.Launcher.dll").write_bytes(b"x")
        if version == "badcfg":
            (target / "app_config.json").write_text("{}")
        if version == "c":
            (target / "host.dll").write_bytes(b"x")
        if version in ("a", "tampered"):
            files = {p.relative_to(target).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest().upper()
                     for p in target.rglob("*") if p.is_file()}
            manifest = {"version": version, "branch": "feature/qa", "files": files}
            (target / "manifest.json").write_text(json.dumps(manifest))
        if version == "tampered":
            (target / "hotfix" / "FuFramework.Hotfix.dll").write_text("changed")
    try:
        (root / "artifacts" / "linked").symlink_to(root / "artifacts" / "a", target_is_directory=True)
    except OSError:
        # 未授予创建符号链接权限时仍执行路径拒绝用例。
        pass


def otp_code(key, step):
    """为隔离测试的验证器生成指定时间步的动态码。"""
    digest = hmac.digest(base64.b32decode(key), struct.pack(">Q", step), "sha1")
    index = digest[-1] & 15
    number = int.from_bytes(digest[index:index + 4], "big") & 0x7fffffff
    return f"{number % 1000000:06d}"


class Smoke:
    """用新目录、随机账号密码、空闲回环端口和专用 stdin 执行发布回归。"""

    def __init__(self, root):
        self.root = root
        self.proc = None
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            self.url = f"http://127.0.0.1:{sock.getsockname()[1]}"
        self.cookies = {}
        self.passwords = {role: secrets.token_hex(32) for role in ("admin", "developer", "qa", "viewer", "design")}
        self.env = {**os.environ, "TEMP": str(root), "TMP": str(root), "TMPDIR": str(root),
                    "FU_ADMIN_ROOT": str(root / "state"), "FU_ADMIN_CONFIG": str(root / "config.json"),
                    "ASPNETCORE_URLS": self.url, "FU_ADMIN_SUPERVISED": "1", "FU_ADMIN_LOCAL": "1"}
        config = {
            "accounts": [{"name": k, "role": k, "token": v} for k, v in self.passwords.items()],
            "artifacts": str(root / "artifacts"), "gatewayConfig": str(root / "gateway.json"),
            "portBase": 42300, "mongoUrl": "mongodb://127.0.0.1:1",
        }
        self.public = {"id": 1001, "name": "public", "httpUrl": "http://127.0.0.1:1",
                       "socketUrl": "tcp://127.0.0.1:2", "isDefault": True}
        (root / "config.json").write_text(json.dumps(config))
        (root / "gateway.json").write_text(json.dumps({"zones": []}))
        self.http = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def api(self, path, body=None, user="developer", status=200, **headers):
        """仅向本轮测试服务发请求，错误不回显敏感内容。"""
        request = urllib.request.Request(self.url + path, data=None if body is None else json.dumps(body).encode(),
                                         headers={"Cookie": self.cookies.get(user, ""), "X-Fu-Request": "admin",
                                                  "Content-Type": "application/json", **headers})
        try:
            with self.http.open(request, timeout=45) as response:
                code, data = response.status, response.read()
                if cookies := response.headers.get_all("Set-Cookie"):
                    self.cookies[user] = cookies[-1].split(";")[0]
        except urllib.error.HTTPError as error:
            code, data = error.code, error.read()
        assert code == status, (path, code, status)
        return json.loads(data) if path != "/" else len(data)

    def start(self, *args):
        with (self.root / "admin.log").open("ab") as log:
            self.proc = subprocess.Popen(["dotnet", str(self.root / "admin" / "FuFramework.Admin.dll"), *args],
                                         cwd=self.root, env=self.env, stdin=subprocess.PIPE, stdout=log,
                                         stderr=subprocess.STDOUT, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        for _ in range(100):
            assert self.proc.poll() is None, self.proc.returncode
            try:
                if self.api("/health")["ok"]:
                    return
            except urllib.error.URLError:
                time.sleep(0.25)
        raise TimeoutError("Admin 启动超时")

    def stop(self):
        if self.proc and self.proc.poll() is None:
            self.proc.stdin.write(b"stop\n")
            self.proc.stdin.close()
            assert self.proc.wait(45) == 0

    def config_check(self, path, current):
        """模拟已预览的不可变配置，覆盖发布、恢复、损坏拒绝和旧预览失效。"""
        key = secrets.token_hex(16)
        target = self.root / "state" / current["id"] / "configs" / key
        target.mkdir(parents=True)
        meta = json.loads((self.root / "artifacts/a/schema.json").read_text())
        (target / "client.json").write_bytes(b"{}")
        (target / "Data").mkdir()
        item = target / "Data/tbitem.bytes"
        meta["hashes"]["tbitem.bytes"] = hashlib.sha256(b"updated").hexdigest()
        (target / "schema.json").write_text(json.dumps(meta))
        fingerprint = hashlib.sha256((target / "schema.json").read_bytes()).hexdigest()
        preview = dict(version="a", base="base", updated=current["updatedAt"], fingerprint=fingerprint)
        (target / "preview.json").write_text(json.dumps(preview))
        item.write_bytes(b"invalid")
        self.api(path + "config", {"id": key}, status=409)
        item.write_bytes(b"updated")
        assert self.api(path + "config", {"id": key})["configVersion"] == key
        assert self.api(path + "restart", {})["configVersion"] == key
        assert self.api(path + "configRollback", {})["configVersion"] == "base"
        self.api(path + "config", {"id": key}, status=409)

    def authenticator(self, data):
        """用独立实现生成验证码，验证首次绑定、会话失效和防重放。"""
        api = self.api
        user = data["name"]
        api("/api/auth/login", data, user)
        key = api("/api/security/begin", {"current": data["password"]}, user)["key"]
        assert key not in str(api("/api/security/sessions", user="admin"))

        api("/api/security/bind", {"code": otp_code(key, int(time.time()) // 30)}, user)
        api("/api/me", user=user, status=401)
        assert api("/api/auth/login", data, user) == {"challenge": True}
        login = {**data, "code": otp_code(key, int(time.time()) // 30 + 1)}
        api("/api/auth/login", login, user)
        api("/api/auth/login", login, user, 401)
        assert key not in str(api("/api/audit", user="admin"))

    def credentials(self):
        """从旧名单升级，验证本机单次登录、改密、强退和权限变更。"""
        api = self.api
        assert "accounts" not in json.loads((self.root / "config.json").read_text())
        api("/api/me", user="none", Authorization="Bearer " + self.passwords["admin"], status=401)
        options = api("/api/auth/options", user="none")
        assert options["mode"] == "local" and options["needsSetup"] and not options["canSetup"]
        # 首位为零的六位密码必须原样保留。
        digits = f"0{secrets.randbelow(100000):05d}"
        password = {"password": digits}
        api("/api/auth/setup", password, "none", 401)
        api("/api/auth/login", {"name": "admin", **password}, "none", 403)
        ticket = secrets.token_hex(32)
        (self.root / "state" / ("launch-" + hashlib.sha256(ticket.encode()).hexdigest().upper())).touch()
        setup = api("/api/auth/local", {"ticket": ticket}, "admin")
        assert setup["name"] == "admin" and setup["canSetup"] and "id" not in setup
        api("/api/auth/local", {"ticket": ticket}, "none", 401)
        api("/api/me", user="admin", status=401)
        api("/api/environments", user="admin", status=401)
        api("/api/security/password", password, "admin", 401)
        api("/api/security/users", user="admin", status=401)
        api("/api/auth/setup", {"password": "short"}, "admin", 400)
        assert api("/api/auth/options", user="admin")["canSetup"]
        assert not api("/api/auth/options", user="none")["canSetup"]
        old = self.cookies["admin"]
        profile = api("/api/auth/setup", password, "admin")
        assert profile["name"] == "admin" and profile["hasPassword"] and profile["mode"] == "local"
        assert options["passwordMin"] == setup["passwordMin"] == profile["passwordMin"] == 6
        assert self.cookies["admin"] != old
        assert not api("/api/auth/options", user="none")["needsSetup"]
        api("/api/auth/setup", password, "admin", 409)
        api("/api/me", user="none", status=401, Cookie=old)
        api("/api/auth/logout", {}, "admin")
        api("/api/auth/login", {"name": "admin", **password}, "admin")
        api("/api/security/password", {"current": digits, "password": digits[1:]}, "admin", 400)
        api("/api/security/password", {"current": digits, "password": self.passwords["admin"]}, "admin")
        self.stop()
        self.start()
        ticket = secrets.token_hex(32)
        (self.root / "state" / ("launch-" + hashlib.sha256(ticket.encode()).hexdigest().upper())).touch()
        assert api("/api/auth/local", {"ticket": ticket}, "admin")["hasPassword"]
        for role, password in self.passwords.items():
            if role != "admin":
                api("/api/security/reset", {"name": role, "password": password}, "admin")
            api("/api/auth/login", {"name": role, "password": password, "remember": True}, role)
            assert api("/api/me", user=role)["role"] == role
        api("/api/security/users", user="qa", status=403)
        api("/api/security/edit", {"name": "admin", "role": "viewer", "enabled": False}, "admin", 409)
        api("/api/security/create", {"name": "other", "role": "qa", "password": "short"}, "admin", 400)
        data = {"name": "other", "role": "qa", "password": secrets.token_hex(16)}
        api("/api/security/create", {**data, "password": digits}, "admin")
        api("/api/security/create", data, "admin", 409)
        api("/api/security/reset", {"name": "other", "password": digits[1:]}, "admin", 400)
        letters = "".join(secrets.choice("abcdefghijklmnopqrstuvwxyz") for _ in range(6))
        account = {"name": "other", "password": letters}
        api("/api/security/reset", account, "admin")
        api("/api/auth/login", account, "other")
        api("/api/security/reset", data, "admin")
        api("/api/me", user="other", status=401)
        api("/api/auth/login", data, "other")
        sid = api("/api/me", user="other")["id"]
        api("/api/security/revoke", {"id": sid}, "viewer", 404)
        api("/api/security/revoke", {"id": sid}, "admin")
        api("/api/me", user="other", status=401)
        api("/api/auth/login", data, "other")
        api("/api/security/edit", {"name": "other", "role": "viewer", "enabled": False}, "admin")
        api("/api/me", user="other", status=401)
        api("/api/auth/login", data, "other", 401)
        api("/api/security/edit", {"name": "other", "role": "viewer", "enabled": True}, "admin")
        assert api("/api/auth/login", data, "other")["role"] == "viewer"
        self.authenticator(data)
        api("/api/auth/logout", {}, "other")
        api("/api/me", user="other", status=401)
        api("/api/auth/login", data, "other", 403, **{"X-Fu-Request": ""})
        for _ in range(4):
            api("/api/auth/login", {"name": "other", "password": "invalid"}, "other", 401)
        api("/api/auth/login", data, "other", 429)
        assert "password" not in json.dumps(api("/api/security/users", user="admin"))
        state = (self.root / "state" / "identity.json").read_text()
        assert all(secret not in state for secret in [*self.passwords.values(), data["password"], ticket])
        assert all(cookie.split("=")[1] not in state for cookie in self.cookies.values() if not cookie.endswith("="))

    def rename_admin(self):
        """模拟已运行的旧版后台，确认同名保护、权限转移以及重启不会重复迁移。"""
        self.stop()
        identity = self.root / "state" / "identity.json"
        instances = self.root / "state" / "instances.json"
        data = json.loads(identity.read_text())
        state = json.loads(instances.read_text())
        data["localName"] = "ops"
        data["users"]["ops"] = data["users"].pop("admin")
        for session in data["sessions"].values():
            if session["name"] == "admin":
                session["name"] = "ops"
        data["users"]["admin"] = {"role": "viewer", "enabled": True}
        data["events"][0]["name"] = "ops"
        identity.write_text(json.dumps(data))
        game = state["instances"][0]
        game["owner"], game["sharedWith"] = "ops", ["qa", "ops"]
        instances.write_text(json.dumps(state))
        self.start()
        assert self.api("/api/me", user="admin")["name"] == "ops"
        self.stop()
        data = json.loads(identity.read_text())
        assert data["users"].pop("admin")["role"] == "viewer"
        identity.write_text(json.dumps(data))
        self.start()
        self.api("/api/me", user="admin", status=401)
        self.api("/api/auth/login", {"name": "ops", "password": self.passwords["admin"]}, "none", 401)
        profile = self.api("/api/auth/login", {"name": "admin", "password": self.passwords["admin"]}, "admin")
        assert profile["name"] == profile["role"] == "admin"
        self.api("/api/security/create", {"name": "ops", "role": "viewer", "password": secrets.token_hex(16)}, "admin", 409)
        game["owner"], game["sharedWith"] = "admin", ["qa", "admin"]
        assert json.loads(instances.read_text()) == state
        self.stop()
        self.start()
        assert self.api("/api/me", user="admin")["id"] == profile["id"]
        saved = json.loads(identity.read_text())
        assert saved["localName"] == "admin" and "ops" not in saved["users"]
        assert any(row["name"] == "ops" for row in saved["events"])

    def verify(self):
        api = self.api
        self.start()
        assert api("/") > 80
        self.credentials()
        assert api("/api/me")["name"] == "developer"
        assert len(api("/api/artifacts")) == 5
        api("/api/environments", user="none", status=401)
        api("/api/environments", Origin="https://unrelated.example.org", status=403)
        api("/api/environments", {"name": "A", "version": "a"}, user="viewer", status=403)
        for version in ("../", "..", "./a", "badcfg", "A", "a.", "/", "a:b", "linked"):
            api("/api/environments", {"name": "A", "version": version}, status=400)
        env = api("/api/environments", {"name": "A", "version": "a", "sharedWith": ["viewer", "qa"]})
        assert env["status"] == "running" and env["branch"] == "feature/qa"
        gateway = self.root / "gateway.json"
        initial = json.loads(gateway.read_text())
        assert initial["zones"][0]["isDefault"] is False
        initial["zones"].insert(0, self.public)
        gateway.write_text(json.dumps(initial))
        assert len(api("/api/environments", user="admin")) == 1
        assert not api("/api/environments", user="design")
        path = "/api/environments/" + env["id"] + "/"
        api(path + "restart", {}, user="viewer", status=403)
        api(path + "restart", {}, user="qa", status=403)
        api(path + "logs", user="design", status=404)
        player = {"roleId": "9007199254740993"}
        assert api(path + "online", user="viewer") == [{**player, "createTime": "date"}]
        assert api(path + "player", player, user="viewer") == player
        order = {**player, "operationId": "ticket", "version": 0, "level": 2, "reason": "ok"}
        api(path + "player", order, user="viewer", status=403)
        api(path + "player", {**order, "operator": "admin"}, user="qa", status=400)
        assert api(path + "player", order, user="qa")["operator"] == "qa"
        assert api(path + "kick", player, user="qa")["ok"]
        shared = api(path + "share", {"sharedWith": []})
        assert "accessKey" not in env and "accessKey" not in shared
        assert not api("/api/environments", user="qa")
        routes = json.loads((self.root / "gateway.json").read_text())["zones"]
        assert len(routes) == 2 and routes[0] == self.public
        assert routes[1] == initial["zones"][1] and routes[1]["instanceId"] == env["id"]
        assert "accessKey" not in routes[1]
        # 即使区号和端点相同，也不能覆盖无归属标记的手工路由。
        managed = gateway.read_bytes()
        del routes[1]["instanceId"]
        gateway.write_text(json.dumps({"zones": routes}))
        try:
            api(path + "restart", {}, status=409)
            assert json.loads(gateway.read_text())["zones"] == routes
        finally:
            gateway.write_bytes(managed)
        api("/api/source/build", {}, user="developer", status=403)
        api("/api/source/refs", {}, user="viewer", status=403)
        api(path + "config", {"id": "../"}, status=400)
        api(path + "configRollback", {}, status=409)
        self.config_check(path, shared)
        api(path + "deploy", {"version": "tampered"}, status=409)
        assert api("/api/environments")[0]["version"] == "a"
        assert api(path + "hotfix", {"version": "b"})["version"] == "b"
        api(path + "hotfix", {"version": "c"}, status=409)
        assert api(path + "restart", {})["version"] == "b"
        assert api(path + "rollback", {})["version"] == "a"
        assert api(path + "deploy", {"version": "c"})["version"] == "c"
        api(path + "deploy", {"version": "broken"}, status=503)
        current = api("/api/environments")[0]
        assert current["status"] == "running" and current["version"] == "c"
        assert api(path + "stop", {})["status"] == "stopped"
        assert api(path + "start", {})["status"] == "running"
        assert api(path + "maintenance", {"maintenance": True})["maintenance"]
        assert api(path + "logs")["lines"]
        audit = json.dumps(api("/api/audit"))
        self.stop()
        # 模拟旧版托管实例升级，验证数据库、内部凭证和手工路由保持不变。
        state_path = self.root / "state" / "instances.json"
        state = json.loads(state_path.read_text())
        instance = state["instances"][0]
        assert "accessKey" not in instance
        assert all(value not in audit for value in [*self.passwords.values(), *self.cookies.values(), instance["secret"]])
        old = json.loads(gateway.read_text())
        del old["zones"][1]["instanceId"]
        old["zones"][1]["accessKey"] = instance["accessKey"] = "legacy"
        gateway.write_text(json.dumps(old))
        state_path.write_text(json.dumps(state))
        marker = self.root / "state" / env["id"] / "release-c" / "game-stopped.txt"
        assert marker.read_text().startswith("fu_e_")
        # 已确认的本地快照不应受产物下架和审计尾行断写影响。
        launcher = self.root / "artifacts" / "c" / "FuFramework.Launcher.dll"
        launcher.rename(launcher.with_suffix(".retired"))
        with (self.root / "state" / "audit.jsonl").open("ab") as stream:
            stream.write(b'{"at":')
        self.start()
        restored = api("/api/environments")[0]
        del instance["accessKey"]
        assert json.loads(state_path.read_text()) == state and "accessKey" not in restored
        routes = json.loads(gateway.read_text())["zones"]
        assert routes[0] == self.public and routes[1]["instanceId"] == env["id"]
        assert "accessKey" not in routes[1]
        assert restored["status"] == "running" and restored["version"] == "c" and restored["maintenance"]
        assert api("/api/audit", user="admin")[0]["action"] == "审计记录不完整"


if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("请勿在禁用断言的模式下运行测试。")
    LAB.mkdir(exist_ok=True, parents=True)
    lab = Smoke(Path(tempfile.mkdtemp(dir=LAB, prefix="regression-")))
    print(f"Admin regression {lab.root}", flush=True)
    publish(lab.root, lab.env)
    try:
        lab.verify()
        lab.rename_admin()
    finally:
        lab.stop()
    print("Admin regression passed")
