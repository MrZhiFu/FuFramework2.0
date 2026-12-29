"""本机契约测试。运行已发布网关和内存替身，不连接玩家库。"""
import hashlib
import http.client
import json
import os
from pathlib import Path
import socket
import struct
import subprocess
import sys
import tempfile
import threading
import time
from contextlib import ExitStack
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from socketserver import BaseRequestHandler, ThreadingTCPServer

HOST = "127.0.0.1"
LOGIN = 19660810
LIST = 19660814
ENTER = 19660816
HEART = 655370
ROLE = 5067117831687024640
CONTRACT = "application/x-protobuf"


def varint(n):
    assert n >= 0
    out = bytearray()
    while n >= 128:
        out.append(128 | (n & 127))
        n >>= 7
    return bytes(out) + bytes([n])


def field(tag, value):
    if isinstance(value, int):
        return varint(tag * 8) + varint(value)
    return varint(tag * 8 + 2) + varint(len(value)) + value


def envelope(message, body):
    return field(1, message) + field(2, 1) + field(3, body)


def packet(message, body=b""):
    return struct.pack(">IBBII", 14 + len(body), 4, 0, 105, message) + body


class GameHttp(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def do_POST(self):
        data = self.rfile.read(int(self.headers["Content-Length"]))
        assert self.headers["Content-Type"] == CONTRACT
        if self.path == "/game/api/req_player_list":
            assert data in (envelope(LIST, field(1, 0)), envelope(LIST, field(1, 23)))
            result = envelope(LIST + 1, field(1, field(1, ROLE)))
        elif self.path == "/game/api/req_user_login":
            result = envelope(LOGIN + 1, field(3, 23))
        else:
            raise AssertionError(self.path)
        self.send_response(200)
        self.send_header("Content-Type", CONTRACT)
        self.end_headers()
        self.wfile.write(result)


class GameTcp(BaseRequestHandler):
    def handle(self):
        with self.request.makefile("rb") as source:
            frame = packet(ENTER, field(1, ROLE))
            assert source.read(len(frame)) == frame  # 票据不得转发给游戏服
            self.request.sendall(packet(ENTER + 1))
            if source.read(14) == packet(HEART):
                self.request.sendall(packet(HEART + 1))


def port():
    with socket.socket() as tmp:
        tmp.bind((HOST, 0))
        return tmp.getsockname()[1]


def exercise(folder, dll, game, tcp, design, design_tcp):
    web, stream = port(), port()
    base = f"http://{HOST}:{web}"
    config = folder / "gateway.json"
    zone = dict(id=1, name="开发服", status="open",
                httpUrl=f"http://{HOST}:{game.server_port}",
                socketUrl=f"tcp://{HOST}:{tcp.server_address[1]}")
    second = dict(id=2, name="策划服", status="open", instanceId="DEV-002",
                  httpUrl=f"http://{HOST}:{design.server_port}",
                  socketUrl=f"tcp://{HOST}:{design_tcp.server_address[1]}")
    routing = dict(httpUrl=base, socketUrl=f"tcp://{HOST}:{stream}",
                   wsUrl=f"ws://{HOST}:{web}/ws", zones=[second, zone])

    def update():
        pending = config.with_suffix(".tmp")
        pending.write_text(json.dumps(routing), encoding="utf8")
        pending.replace(config)

    def call(path, body=None, expected=200):
        headers = {}
        if isinstance(body, dict):
            headers["Content-Type"] = "application/json"
            body = json.dumps(body)
        elif body is not None:
            headers["Content-Type"] = CONTRACT
        connection = http.client.HTTPConnection(HOST, web, timeout=3)
        try:
            connection.request("GET" if body is None else "POST", path, body, headers)
            response = connection.getresponse()
            assert response.status == expected, (path, response.status, expected)
            return response.read()
        finally:
            connection.close()

    def wait_for(status):
        for _ in range(100):
            assert child.poll() is None, "网关提前退出"
            try:
                zones = json.loads(call("/directory"))["zones"]
                if zones and zones[0]["status"] == status and zones[0].get("clientConfig") == zone.get("clientConfig"):
                    assert [z["id"] for z in zones] == [1, 2] and zones[1]["status"] == "open"
                    assert zones[0]["httpUrl"] == base + "/zones/1"
                    fields = {"id", "name", "status", "httpUrl", "socketUrl", "wsUrl", "isDefault", "sort"}
                    assert set(zones[1]) == fields
                    if "clientConfig" in zone:
                        fields.add("clientConfig")
                    assert set(zones[0]) == fields
                    return
            except ConnectionRefusedError:
                pass
            time.sleep(.1)
        raise AssertionError("区服状态未生效")

    update()
    child_env = dict(os.environ, FU_GATEWAY_CONFIG=str(config), ASPNETCORE_URLS=base,
                     FU_GATEWAY_TCP=f"{HOST}:{stream}", FU_GAME_ADMIN_TOKEN="test-admin", FU_CLIENT_ROOT=str(folder))
    child = subprocess.Popen(["dotnet", str(dll)], cwd=folder, env=child_env)
    try:
        wait_for("open")
        call("/metrics", expected=403)
        prefix = "/zones/1/game/api/"
        call(prefix + "reload", b"", 404)
        login = envelope(LOGIN, field(1, b"test"))
        answer = call(prefix + "req_user_login", login)
        key = answer[-64:]
        assert answer == envelope(LOGIN + 1, field(3, 23) + field(20, key))
        call(prefix + "req_player_list", envelope(LIST, field(1, 24) + field(20, key)), 403)
        call(prefix + "req_player_list", envelope(LIST, field(1, 23) + field(20, key)))
        args = dict(zoneId=1, roleId=str(ROLE), accessToken=key.decode())
        # 同一客户端能分别登录两个区，但账号凭证不能跨区使用。
        other = call("/zones/2/game/api/req_user_login", login)[-64:]
        call("/ticket", dict(args, zoneId=2), 401)
        call("/ticket", dict(args, zoneId=2, accessToken=other.decode()))
        call("/ticket", dict(args, accessToken="invalid"), 401)
        call("/ticket", dict(args, roleId=str(ROLE + 1)), 403)
        proof = json.loads(call("/ticket", args))["ticket"]
        # 配置切换前签发的会话与待消费票据仍然有效，只能读取当前区绑定的客户端包。
        call("/zones/1/config", expected=404)
        payload = b'{"client":true}'
        digest = hashlib.sha256(payload).hexdigest()
        (folder / (digest + ".json")).write_bytes(payload)
        zone["clientConfig"] = digest
        update()
        wait_for("open")
        assert call("/zones/1/config") == payload
        call("/zones/2/config", expected=404)
        call("/ticket", args)
        first = packet(ENTER, field(1, ROLE) + field(20, proof.encode()))
        with socket.create_connection((HOST, stream), timeout=3) as s, s.makefile("rb") as source:
            s.sendall(first[:4])
            time.sleep(.02)
            s.sendall(first[4:] + packet(HEART))
            assert source.read(14) == packet(ENTER + 1)
            assert source.read(14) == packet(HEART + 1)
        with socket.create_connection((HOST, stream), timeout=3) as s:
            s.sendall(first)
            assert not s.recv(1), "票据重复消费"
        zone["status"] = "maintenance"
        update()
        wait_for("maintenance")
        call("/zones/1/config", expected=404)
        call(prefix + "req_user_login", login, 503)
        call("/ticket", args, 503)
        print("PASS two open zones, cross-zone session isolation, identity, role ownership, TCP split/coalesce, one-use ticket, maintenance")
    finally:
        child.terminate()
        child.wait(timeout=10)


if __name__ == "__main__":
    root = Path.cwd() / "Unity" / ".unity" / "server-e" / "gw"
    root.mkdir(parents=True, exist_ok=True)
    with ExitStack() as stack:
        folder = stack.enter_context(tempfile.TemporaryDirectory(dir=root))
        api = stack.enter_context(ThreadingHTTPServer((HOST, 0), GameHttp))
        stream = stack.enter_context(ThreadingTCPServer((HOST, 0), GameTcp))
        design = stack.enter_context(ThreadingHTTPServer((HOST, 0), GameHttp))
        design_tcp = stack.enter_context(ThreadingTCPServer((HOST, 0), GameTcp))
        for fixture in (api, stream, design, design_tcp):
            threading.Thread(target=fixture.serve_forever, daemon=True).start()
            stack.callback(fixture.shutdown)
        exercise(Path(folder), Path(sys.argv[1]).resolve(strict=True), api, stream, design, design_tcp)
