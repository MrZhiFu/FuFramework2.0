# 界面体系

| 功能 | 路径 |
|---|---|
| UI 模块主入口 | `Hotfix/Framework/UI/UIModule.cs` |
| 打开 / 关闭 / 获取界面 | `UIModule.Open.cs`、`UIModule.Close.cs`、`UIModule.Get.cs` |
| 登录、创建角色与选角 | `Hotfix/Game/UI/Login/{WinLogin,WinPlayerCreate,WinPlayerList,LoginWindowTransition}.cs` |
| 层级与分组 | `UIModule.UIGroup.cs`、`UI/UIGroup.cs`、`UIModule.Const.cs` |
| 模糊背景与分级参数 | `UIModule.Blur.cs`、`UIModule.BlurCapture.cs`、`UIModule.Const.cs`、`Unity/Assets/Bundles/Shader/UIBlurBackground.shader` |
| 舞台抓屏与离屏相机 | `Unity/Assets/Scripts/AOT/Framework/Rendering/{UIBlurCaptureFeature,UICapture,UICaptureConst,UIOffscreenCamera}.cs` |
| UI 包管理（引用计数） | `UI/Fui/` |
| UI 事件 | `UI/Event/` |
| UI 工具与图标地址解析 | `UI/Utility/`、`Hotfix/Framework/Core/Utility/Utility.Fui.cs`（`GetIconUrl`、`ParseIcon`） |
| 界面基类 | `Hotfix/Framework/UI/View/WinBase*.cs`（`WinBase.cs` / `.Life.cs` / `.EventRegister.cs` 等分部） |
| 业务界面 | `Hotfix/Game/UI/{Bag,Common,Guide,Loading,Login,Main,Tips}/` |
| 生成的界面代码 | `Hotfix/Game/AutoGen/UI/`（`*.Gen.cs`，勿手改） |
| FairyGUI 工程 | `FairyGUIProject/` |
| 道具图标与底图 | `FairyGUIProject/assets/Icon/Res/`、`Unity/Assets/Bundles/UI/Icon/`、`Config/Excels/Tables/D-Item-道具表.xlsx`、`Hotfix/Game/Config/Item.Icons.cs`、`Hotfix/HotfixLauncher.cs`、`Hotfix/Game/UI/Bag/Comp/CompGoodItem.cs`、`Hotfix/Game/UI/Common/Comp/CompFlyItem.cs` |
| FGUI 编辑器插件 | `FairyGUIProject/plugins/`（含 `CSharpCodeGen`、`L10nKeyBind`） |
| FGUI Lua/TS API 签名参考 | `Tools/FairyGUI-Editor-master/plugin/LuaAPI/`（Lua 签名）、`Tools/FairyGUI-Editor-master/plugin/TsAPI/editor.d.ts`（TS 全量） |
| FGUI 运行时代码（内嵌） | `Unity/Assets/3rdPlugins/FairyGUI/Scripts/` |
| FGUI L10n 运行时钩子 | `3rdPlugins/FairyGUI/Scripts/UI/CustomExt/*.L10n.cs` |
| UI 点击路径日志（编辑器） | `3rdPlugins/FairyGUI/Scripts/UI/CustomExt/ClickPathLogger.cs`（`Stage.cs` 鼠标左键派发前调用） |
| 自定义组件/Loader 注册（无反射） | `HotfixLauncher.InitFGUI` + `Hotfix/Game/AutoGen/UI/CustomCompBind.cs`（生成）；生成规则 `FairyGUIProject/plugins/CSharpCodeGen/Src/GenBinder.lua` |
| 菜单优先级常量 | `Unity/Assets/Editor/FuFramework/Common/FuMenuPriority.cs` |
| AOT 侧启动界面 | `Unity/Assets/Scripts/AOT/Launch/UI/WinLauncher.Gen.cs` |
| 通用飞道具（图标飞行 + 残影拖尾） | `Hotfix/Game/UI/UIHelper.cs`（快捷入口）、`Hotfix/Game/UI/Common/WinFlyItem.cs`、`Hotfix/Game/UI/Common/WinFlyItem.Pool.cs`、`Hotfix/Game/UI/Common/Comp/CompFlyItem.cs`、`Hotfix/Game/UI/Common/FlyItem/`（常量与贝塞尔）、`Hotfix/Game/Events/FlyItemToTargetEventArgs.cs`；FGUI 组件 `FairyGUIProject/assets/Common/WinFlyItem.xml`、`Comp/CompFlyItem.xml` |

相关规则：`rules/ui/fgui-workflow.md`
