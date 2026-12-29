"""隔离 HTTPS 生产策略回归。使用合成密码，联网查询 Pwned Passwords，不连接真实部署。"""

import json
import os
import secrets
import shutil
import ssl
import subprocess
import tempfile
import time
import urllib.request
from pathlib import Path

from smoke import LAB, Smoke, otp_code, publish


class ProductionSmoke(Smoke):
    """临时证书只在测试客户端受信，管理服务仍执行正常的 HTTPS 校验。"""

    def __init__(self, root):
        super().__init__(root)
        self.url = self.url.replace("http:", "https:")
        self.env.pop("FU_ADMIN_LOCAL")
        self.env.update(ASPNETCORE_URLS=self.url,
                        ASPNETCORE_Kestrel__Certificates__Default__Path=str(root / "tls.crt"),
                        ASPNETCORE_Kestrel__Certificates__Default__KeyPath=str(root / "tls.key"))
        config = root / "config.json"
        data = json.loads(config.read_text())
        del data["accounts"]
        data["production"] = True
        config.write_text(json.dumps(data))
        openssl = shutil.which("openssl") or Path(os.environ.get("ProgramFiles", "")) / "Git/usr/bin/openssl.exe"
        subprocess.run([openssl, "req", "-x509", "-newkey", "rsa:2048", "-keyout", "tls.key", "-out", "tls.crt",
                        "-days", "1", "-nodes", "-subj", "/CN=127.0.0.1", "-addext", "subjectAltName=IP:127.0.0.1"],
                       cwd=root, env=self.env, check=True, capture_output=True, timeout=30)
        context = ssl.create_default_context(cafile=str(root / "tls.crt"))
        self.http = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPSHandler(context=context))

    def initialize(self):
        """只有初始化许可可以触发查询，已泄露的非重复密码应被真实范围接口拒绝。"""
        self.start("--initialize")
        api = self.api
        assert api("/api/auth/options")["passwordMin"] == 12
        link = json.loads((self.root / "state/setup-link.json").read_text())["url"]
        api("/api/auth/initialize", {"ticket": link.split("#setup=")[1]})
        for password in ("123456", "123456789012", "aaaaaaaaaaaa", "password1234"):
            api("/api/auth/setup", {"password": password}, status=400)
        secret = self.passwords["admin"]
        key = api("/api/auth/setup", {"password": secret})["key"]
        assert not (self.root / "state/identity.json").exists()
        step = int(time.time()) // 30
        if time.time() % 30 > 28:
            time.sleep(2)
            step = int(time.time()) // 30
        previous = otp_code(key, step - 1)
        profile = api("/api/auth/setup", {"code": previous})
        assert not profile["mustChange"] and profile["hasOtp"] and profile["production"]
        session = api("/api/security/sessions")[0]
        assert 28780 <= session["end"] - time.time() <= 28801
        return key, previous

    def verify_production(self):
        """同一次登录下验证查询、写入、防重放、限流和审计。"""
        key, previous = self.initialize()
        api = self.api
        for path in ("security/create", "security/edit", "security/renew", "security/password",
                     "security/reset", "security/revoke", "source/prepare", "source/build", "source/fetch"):
            api("/api/" + path, {}, status=428)
        env = {"name": "QA", "version": "a"}
        api("/api/environments", env, status=428)
        api("/api/environments", env, status=403, **{"X-Fu-Verification": previous})
        assert api("/api/environments") == []
        step = int(time.time()) // 30
        approved = {"X-Fu-Verification": otp_code(key, step)}
        game = api("/api/environments", env, **approved)
        path = "/api/environments/" + game["id"] + "/"
        player = {"roleId": "9007199254740993"}
        assert api(path + "player", player) == player
        order = {**player, "operationId": "qa-order", "reason": "qa", "level": 2, "version": 0}
        for op in ("start", "stop", "deploy", "restart", "rollback", "hotfix", "config", "configRollback",
                   "share", "maintenance", "kick", "player"):
            api(path + op, order, status=428)
        api(path + "player", order, status=403, **approved)
        code = otp_code(key, step + 1)
        result = api(path + "player", order, **{"X-Fu-Verification": code})
        assert result["operator"] == "admin" and result["operationId"] == "qa-order"
        assert "verification" not in result
        self.stop()
        self.start()
        for _ in range(5):
            api(path + "kick", player, status=403, **{"X-Fu-Verification": code})
        api(path + "kick", player, status=429, **{"X-Fu-Verification": code})
        assert api(path + "player", player) == player
        rows = api("/api/audit")
        assert any(row["action"] == "account.verify" and row["result"] == "failed" for row in rows)
        assert any(row.get("operationId") == "qa-order" and row["result"] == "success" for row in rows)
        assert all(value not in json.dumps(rows) for value in (key, self.passwords["admin"], "X-Fu-Verification"))
        print("Production policy passed")


if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("请勿在禁用断言的模式下运行测试。")
    LAB.mkdir(exist_ok=True, parents=True)
    lab = ProductionSmoke(Path(tempfile.mkdtemp(dir=LAB, prefix="production-")))
    publish(lab.root, lab.env)
    try:
        lab.verify_production()
    finally:
        lab.stop()
