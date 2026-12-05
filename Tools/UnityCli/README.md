# Unity CLI

`unity-cli` 是 Unity Editor 的 CLI 工具，允许通过命令行（或 Claude Code）直接操控 Unity 编辑器：编译、Play、读运行时状态、注入 C# 代码求值等。

## 位置与使用

二进制**随仓库提供**，无需安装：

```
Tools/UnityCli/unity-cli.exe
```

调用（在**项目根**执行）：

```bash
Tools/UnityCli/unity-cli.exe system ping
Tools/UnityCli/unity-cli.exe tool call eval_csharp --json '{"code":"UnityEngine.Application.unityVersion"}'
```

需先打开 Unity 项目，bridge 包会随包管理器自动加载。

## 为什么随仓库提供

CLI 与 Unity 侧 bridge 包的版本**必须一致**（不一致会警告甚至命令失败）。两者同处一个仓库，升级时一并提交，版本永远对齐。

## bridge 包已改为本地嵌入包（带本项目补丁）

bridge 不再是 Git 依赖，而是放在：

```
Unity/Packages/com.akiojin.unity-cli-bridge/
```

`manifest.json` 里对应：

```json
"com.akiojin.unity-cli-bridge": "file:com.akiojin.unity-cli-bridge"
```

**为什么改成本地**：上游 bridge 不含脚本执行能力，本项目在其上加了两个自定义工具（`script_execute` / `device_script_execute`，见 `Editor/Tools/ScriptExecutionTools.cs`）和设备侧探针服务。Git 依赖是只读缓存（`Library/PackageCache/`），改了会被覆盖，所以必须改成嵌入包才能打补丁。

**代价**：升级时要手动重放补丁。

## 升级流程

1. 从 [GitHub Releases](https://github.com/akiojin/unity-cli/releases/latest) 下载 `unity-cli-win-x64`，覆盖本目录的 `unity-cli.exe`
2. 用同版本的 bridge 源码**整体替换** `Unity/Packages/com.akiojin.unity-cli-bridge/`（上游仓库 `UnityCliBridge/Packages/unity-cli-bridge`）
3. **重放本项目补丁**，逐项对照：
   - `Editor/Tools/ScriptExecutionTools.cs`（新增，两个 `[UnityCliTool]` 工具）
   - `Editor/Handlers/ScriptExecutionHandler.*.cs`、`DeviceScriptExecutionHandler.*.cs`（新增文件）
   - `Editor/Core/AsyncScriptTaskRegistry.cs`、`Editor/Helpers/FrameAwaiter.cs`、`Editor/Helpers/ScriptTaskContext.cs`（新增文件）
   - `Runtime/Models/IScriptTask.cs`、`Runtime/Models/DeviceProbeProtocol.cs`（新增文件）
   - `Editor/Handlers/ScriptExecutionHandler.Injection.cs`：`AutoUsings` 换成本项目命名空间（`AOT` / `Hotfix*`）
   - `Editor/Helpers/PlayModeCommandPolicy.cs`：放行名单加 `script_execute`、`device_script_execute`
4. 重启 Unity，等它重新编译
5. 验证：
   ```bash
   Tools/UnityCli/unity-cli.exe system ping          # 应返回 "CLI and bridge are both <版本>"
   Tools/UnityCli/unity-cli.exe tool list | wc -l    # 应比纯上游多 2 个（当前 156）
   ```

> `Editor/Tests/` 下的上游测试源码**仍保留在嵌入包中**（3 个 NUnit 测试文件），但**未接入测试编译**：该目录没有独立 `.asmdef`，`Editor/UnityCliBridge.Editor.asmdef` 也未引用 NUnit，因此不会成为可运行的测试程序集，也不会向 `tool list` 注入 `test_*` 工具。

> 本机 GitHub release 下载常因网络中断失败，用 `curl -L -C -` 断点续传补救。

## 新机器必做：关闭 CLI 自更新

**`unity-cli.exe` 是版本库文件**，而 CLI 默认会定时检查 GitHub 更新并在下次启动时替换自身。这会导致两个后果：

- 工作区出现一个 35 MB 的二进制改动（版本失控）
- 首次运行阻塞约 135 秒（GitHub 访问慢时）

克隆仓库后**先设置**（用户级环境变量，配一次永久生效）：

```powershell
[Environment]::SetEnvironmentVariable('UNITY_CLI_NO_AUTO_UPDATE','1','User')
[Environment]::SetEnvironmentVariable('UNITY_CLI_HOST','127.0.0.1','User')
```

新终端生效。`.claude/fu-unity-compile.sh` 内部已自带这两项设置，但**手动执行 `unity-cli` 命令时仍依赖用户级变量**。

## 完整能力

见 `.claude/rules/tooling/unity-cli.md`（AI 常驻加载）。
