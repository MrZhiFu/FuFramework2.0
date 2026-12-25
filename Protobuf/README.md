# Protobuf 协议生成

本目录存放**协议源文件**（`.proto`）与**协议生成脚本**。所有脚本最终都调用工具
`Tools/ProtoExport/bin/Debug/net8.0/ProtoExport.dll`（`dotnet` 运行，源码在 `Tools/ProtoExport/`）。

---

## 1. 目录结构

```
Protobuf/
  Proto/                        协议源文件（唯一需要手写/维护的地方）
    Network/                    网络协议（客户端 + 服务端导出）
      Bag.proto                 package Bag;       option module = 100
      Basic.proto               package Basic;     option module = 10
      Common.proto              package Common;    option module = 20
      Inner_Basic.proto         package Inner_Basic; option module = 2   （空置预留：服务器间内部协议占位，暂无消息）
      User.proto                package User;      option module = 300
    LocalData/                  存档协议（仅客户端导出，命名空间 Hotfix.Game.LocalData）
      Inventory.proto           package Inventory; option module = 8
      Player.proto              package Player;    option module = 9
      Language.proto            package Language;  option module = 10
      Sound.proto               package Sound;     option module = 11
      RedDot.proto              package RedDot;    option module = 12

  Proto2CsExport-All.bat          ★ 一键：客户端 + 服务端 + 注册表（网络协议）
  Proto2CsExport_Client.bat/.sh   仅导出网络协议客户端 C#
  Proto2CsExport_Server.bat/.sh   仅导出网络协议服务端 C#
  Proto2CsExport-LocalData.bat    仅导出存档协议客户端 C#（不碰服务端与注册表）
  gen-proto-registry.bat/.sh      仅生成协议消息注册表
  gen-proto-registry.py           注册表生成器实现（由上面的 .bat/.sh 调用）
```

---

## 2. 脚本说明

| 脚本 | 作用 | 何时用 |
|---|---|---|
| **`Proto2CsExport-All.bat`** | 客户端导出 → 服务端导出 → 生成注册表（**串行，任一失败即中止**） | **改了 proto，平时只跑这一个** |
| `Proto2CsExport_Client.bat` / `.sh` | 仅导出客户端 C# | 只想单独看/更新客户端 |
| `Proto2CsExport_Server.bat` / `.sh` | 仅导出服务端 C# | 只想单独更新服务端 |
| `Proto2CsExport-LocalData.bat` | 仅导出存档协议（`Proto/LocalData`）客户端 C# | 改了 `Proto/LocalData/*.proto` |
| `gen-proto-registry.bat` / `.sh` | 仅生成协议消息注册表（不碰 proto C#） | **没动 proto**，只新增/改了 `[NotifyMessageHandler]` 方法 |

**免交互参数**：`Proto2CsExport-All.bat` 与 `gen-proto-registry.bat` 支持传任意参数（惯例用 `ci`）跳过结尾的 `pause`，便于 CI / 脚本串联：

```bat
Protobuf\Proto2CsExport-All.bat ci
Protobuf\gen-proto-registry.bat ci
```

> Windows 单端导出脚本 `Proto2CsExport_Client.bat` 和 `Proto2CsExport_Server.bat` 仍会暂停。三个 Bash 入口默认无需按键。

---

## 3. 常用场景

### 3.1 增删改了 proto（最常见）

```bat
cd D:\_WorkSpace\Unity\FuFramework2.0
Protobuf\Proto2CsExport-All.bat
```
一条命令完成：客户端 C# → 服务端 C# → 协议消息注册表。

**跑完后**：
1. 回 Unity 让它**重新导入**（会重新生成 `AutoGen/Proto/Network/*.cs.meta`，见下方「注意事项」）；
2. 提交三样产出物（见 §4）。

改了存档协议（`Proto/LocalData/*.proto`）时单独跑：

```bat
Protobuf\Proto2CsExport-LocalData.bat ci
```

### 3.2 只新增了 `[NotifyMessageHandler]` 方法（没动 proto）

```bat
Protobuf\gen-proto-registry.bat
```

### 3.3 macOS / Linux

```bash
cd <repo>
bash Protobuf/Proto2CsExport_Client.sh
bash Protobuf/Proto2CsExport_Server.sh
bash Protobuf/gen-proto-registry.sh
```
三个脚本按自身位置定位工作目录，切换目录时忽略 `CDPATH`。无参或传入 `ci` 均不等待输入。脚本通过 `exec` 前台执行生成器，生成器返回 37 时调用方也收到 37。串行调用时遇到非零状态应立即停止，避免用旧的客户端代码生成注册表。

---

## 4. 产出物（需一并提交）

| 产出 | 路径 | 说明 |
|---|---|---|
| 客户端 C#（网络） | `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/Network/*.cs` | 命名空间 `Hotfix.Game.Proto`；类上带 `[MessageId(消息ID)]` |
| 客户端 C#（存档） | `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData/*.cs` | 命名空间 `Hotfix.Game.LocalData`；仅 `Proto2CsExport-LocalData.bat` 产出，无 `MessageId` |
| 服务端 C# | `Server/FuFramework.Proto/Proto/` | 命名空间 `FuFramework.Proto.Proto` |
| 协议消息 ID 常量 | `Unity/Assets/Scripts/Hotfix/Game/AutoGen/MessageIds/MessageIds.gen.cs` | 自动生成，**勿手改**；`MessageIds.<模块>.<消息>` 语义常量 |
| **协议消息注册表** | `Unity/Assets/Scripts/Hotfix/Game/AutoGen/Network/MessageRegistry.gen.cs` | 自动生成，**勿手改**；`Hotfix.Game.Network` 命名空间，实现 `IMessageRegistryProvider`，由 `HotfixLauncher` 注入 `NetworkModule.SetRegistryProvider`；把「消息 ID ↔ 类型」和「消息处理委托」在**编译期**固化，使网络模块**运行时不使用反射** |

> 消息 ID 规则：`ID = (option module << 16) | 序号`。例如 `Bag`（module=100）首个消息为 `6553600 + 10 = 6553610`。
>
> **Req→Resp 配对规则（客户端）**：`ReqXxx` 与 `RespXxx` 去前缀后同名即配对（需在**同一 proto 文件**内成对声明），
> 客户端生成物为有配对的 Req 追加 `IRequestMessage<RespXxx>` 映射接口，供 `INetworkChannel.Call` 的泛型约束在
> 编译期校验请求-响应配对；无配对响应的请求（如 `ReqHeartBeat`）保持基础 `IRequestMessage`，不可用于 `Call`。

---

## 5. 注意事项

1. **顺序不可颠倒**：注册表生成器扫描的是**导出后的 C#**（`Game/AutoGen/Proto/Network/*.cs`），不是 `.proto`。
   先跑注册表只会扫到旧 C#，产出错误的映射 —— 正因如此，`Proto2CsExport-All.bat` 把两者合成了一条按正确顺序执行的命令。

2. **导出会删除输出目录下的 `*.cs.meta`**（`AutoGen/Proto/Network/`、`AutoGen/Proto/LocalData/`）：`ProtoExport` 重写输出目录时不写 `.meta`。
   故跑完脚本后需**回 Unity 触发重新导入**（Unity 会重新生成 `.meta`），再提交 `.cs` 与 `.cs.meta`。

3. **`.bat` 必须保持纯 ASCII**：`cmd.exe` 按系统 ANSI 代码页（中文 Windows 为 **936/GBK**）解析 `.bat`，
   写入非 ASCII（如中文注释）会导致字节错位、**命令解析失败**。修改 `.bat` 时请勿加中文。

4. **`[NotifyMessageHandler]` 方法的可见性契约**：生成物会**直接调用**被标注的方法，故该方法必须是
   `internal` 或 `public`；`private` 会在生成期**报错并中止**（报错中指出文件、行号、方法名）。

5. **`Proto2CsExport_Client/Server.bat` 用相对路径 `cd ../Tools/ProtoExport/...`**：
   须在 `Protobuf/` 目录下运行（双击即可）；从其它目录调用会找不到工具。
   （`Proto2CsExport-All.bat` 与 `gen-proto-registry.*` 用脚本自身路径定位，可在任意目录运行。）

6. **CI 建议**：在流水线里跑 `Proto2CsExport-All.bat ci` 后执行 `git diff --exit-code <产出物>`，
   以捕获「改了 proto 却忘记重跑生成」的情况。
