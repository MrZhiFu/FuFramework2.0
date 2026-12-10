# 构建系统诊断表

规范见 `rules/`。本文件只做**症状 → 先查什么**。相关实现见 `Docs/构建打包工具链学习笔记/` 与 `Unity/Assets/Editor/FuFramework/Common/Build/README.md`。

| 症状 | 先查 |
|---|---|
| 资源包构建后 bundle 文件名不带内容哈希，新版本直接覆盖旧文件 | `BuildProductHelper.Resource.cs` 的 `FileNameStyle` 必须是显式 `BundleName_HashName`；不要读本机 EditorPrefs（`BundleBuilderSetting.GetPackageFileNameStyle` 的 key 按机器存），否则不同机器 / CI 产物命名不一致 |
| 回滚后客户端校验失败或反复重新下载 | 回滚依赖旧 bundle 文件仍在 CDN。稳定名命名（`BundleName`）会被新版本覆盖；必须内容寻址（`BundleName_HashName`），且上传不得清空目标目录 |
| 改了 AOT 代码或 `link.xml` 后，资源包里的 AOT 补充元数据与主包不一致 | AOT 补充元数据（裁剪池）只在 Player 构建后更新，而资源构建在 Player 之前。构建管线 `aot` 步骤会自动检查（对比 `Assets/link.xml`、`Assets/Scripts/AOT/**/*.cs`、`ProjectSettings/HybridCLRSettings.asset` 的 mtime）并在缺失/过期时执行 `HybridCLR/Generate/All` |
| 外部命令发布后，远端线上版本号文件名变成了临时名 | 指针文件必须以 `DefaultPackage.version` 文件名上传；`BuildUploader` 用唯一临时目录保持原文件名。命令模板需用 `{file}`，目标以 `/` 结尾 |
| 上传成功但玩家没更新 | 只上传没发布：`DefaultPackage.version` 指针未变。勾选「上传后发布」，或请求 `publish=true` |
| 上传把 report / buildlog / link.xml 也传上去了 | 上传白名单只含 `*.bundle`、`DefaultPackage_*.bytes`、`DefaultPackage_*.hash`；其余文件不应上传 |
| 构建请求勾了上传却被拦下 | 当前环境的 `BundleUploadMode` 为 `None`；到构建基础配置给该环境设置上传方式与目标 |
| 验收脚本报 `CDN config missing` | 构建时没勾「上传+发布」，或环境未配置上传方式；`RemoteUpdateConfig.json` 由发布步骤按环境配置的更新策略字段生成，不随资源上传自动产生 |
| 下拉选择的构建范围和实际产出对不上 | 显示标签数组与内部值数组必须同序（按下标一一对应）；只改标签顺序、不改值数组会整体错位（选空包实际出资源包） |
