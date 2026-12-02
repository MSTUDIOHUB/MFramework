---
title: MFramework 中文使用手册
---

# MFramework 中文使用手册

MFramework 是面向团结引擎与 Unity 制作的独立游戏运行时框架。当前 UPM 包名为 `com.mstudio.mframework`，公开命名空间统一为 `MFramework`（在任何脚本中只需一行 `using MFramework;` 即可使用全部功能）。

```mermaid
graph TD
    Entry[MGameEntry 场景入口] --> App[MFrameworkApp 显式服务容器]
    App --> Core[基础核心层\nEvent / Action / FSM]
    App --> Res[资源与场景层\nAddressables / Pool / SceneFlow]
    App --> View[表现与交互层\nUGUI / Audio]
    App --> Data[数据与平台层\nConfig / Save / Random / Platform]
```

## 文档导航

- **[使用手册](manual/index.md)**：各模块的接入方法、最小使用示例和使用边界。
- **[API 参考](api/index.md)**：按 14 个模块检索公开类、接口、结构体、枚举及成员签名。

## 5 分钟快速上手示例

> **最快体验方式**：在 Package Manager 中展开 **MFramework > Samples**，点击导入 **QuickStart 最小闭环示例**，将 `QuickStartSampleEntry` 挂到任意空白场景的物体上点击 Play 即可直接运行！

正式项目搭建步骤：
1. 在菜单栏点击 **Tools > MFramework > 创建场景入口节点 (Bootstrap Host)**（自动生成带标准三层全屏锚点的 `UIRoot`、`AudioHost`、`PoolInactiveRoot` 与 `EventSystem`）。
2. 在入口节点挂载继承自 `MGameEntry` 的脚本：

```csharp
using MFramework;
using UnityEngine;

public sealed class MyGameEntry : MGameEntry
{
    [SerializeField] private MUIRoot uiRoot;
    [SerializeField] private MUICatalog uiCatalog;       // Inspector 集中拖拽全部页面/弹窗预制体
    [SerializeField] private MAudioCatalog audioCatalog; // Inspector 集中配置全部 BGM/SFX
    [SerializeField] private GameObject audioHost;

    protected override void Configure(MFrameworkApp app)
    {
        var audio = new MAudio(audioHost);
        if (audioCatalog != null) audio.RegisterCatalog(audioCatalog);

        MUIService ui = uiRoot.CreateService();
        if (uiCatalog != null) ui.RegisterCatalog(uiCatalog);

        // 显式注册所需模块（尚未配置 Addressables 时，可直接用 CreateForBuildScenes 切换原生场景）
        app.Register<IMEventBus>(new MEventBus())
           .Register(new MActionRunner())
           .Register(new MPool())
           .Register(new MConfig())
           .Register(audio)
           .Register(MSceneFlow.CreateForBuildScenes())
           .Register(ui)
           .Register(new MUIRouter(ui, handleEscapeKey: true));
    }

    protected override void OnInitialized(MFrameworkApp app)
    {
        app.Get<MUIRouter>().Push<MainMenuPage>();
    }
}
```

初始化完成后：
- 在任何 `MUIPage` / `MUIPopup` 内部可直接使用内置的 `Router`、`GetService<MAudio>()`、`BindClick(...)` 与 `ShowLifetime`；
- 在普通场景组件（如角色、敌人）中可通过 `MGame.Get<MPool>()` 安全读取服务。

## 14 个模块速查表

| 模块 | 主要入口类型 | 使用手册 |
| :--- | :--- | :--- |
| **Core 核心** | `MFrameworkApp`、`MGameEntry`、`MDisposableBag` | [Core 手册](manual/core.md) |
| **Event 事件** | `MEventBus`、`IMEventBus` | [Event 手册](manual/event.md) |
| **Action 动作** | `MAction`、`MActionRunner`、`MActionHandle` | [Action 手册](manual/action.md) |
| **FSM 状态机** | `MStateMachine<TContext>`、`IMState<TContext>` | [FSM 手册](manual/state-machine.md) |
| **Pool 对象池** | `MPool`、`MPoolKey`、`IMPooledGameObject` | [Pool 手册](manual/pool.md) |
| **Addressables 资源** | `MAddressables`、`MAssetScope`、`MAssetLease<T>` | [Addressables 手册](manual/addressables.md) |
| **SceneFlow 场景流** | `MSceneFlow`、`MSceneFlowPlan`、`MSceneFlowRequest` | [SceneFlow 手册](manual/scene-flow.md) |
| **UGUI 界面导航** | `MUIRoot`、`MUIService`、`MUIRouter`、`MUIView` | [UGUI 手册](manual/ugui.md) |
| **Config 配置校验** | `MConfig`、`MConfigAsset`、`MConfigValidationContext` | [Config 手册](manual/config.md) |
| **Audio 音频** | `MAudio`、`MAudioId` | [Audio 手册](manual/audio.md) |
| **Platform 平台** | `MPlatformService`、`IMPlatformBridge` | [Platform 手册](manual/platform.md) |
| **Extensions 扩展** | `MVectorExtensions`、`MDisposableExtensions` | [Extensions 手册](manual/extensions.md) |
| **Random 随机源** | `MRandom`、`MRandomState`、`IMRandomSource` | [Random 手册](manual/random.md) |
| **Save 可靠存档** | `MSave<T>`、`MFileSaveStorage` | [Save 手册](manual/save.md) |
