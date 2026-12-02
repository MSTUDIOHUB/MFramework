---
title: UGUI 模块
---

# UGUI：分层、导航与统一按钮语义

## 从项目问题开始

多级菜单如果由每个按钮自行 `SetActive`，很快会出现返回路径不一致、弹窗与页面抢占输入，以及“取消”和“上一步”各写一套逻辑。当前 UI 模块只面向 UGUI，把视图生命周期、页面历史、弹窗顺序和通用操作集中管理。

## 当前结构

- `MUIRoot`：在场景中引用 Page、Popup、Overlay 三个 `RectTransform` 层（可通过菜单 **GameObject > UI > MFramework UI Root** 一键生成带全屏锚点的标准结构）。
- `MUICatalog`：在 Inspector 中集中拖拽界面预制体的 `ScriptableObject` 清单，免去在入口脚本手写大量字段。
- `MUIService`：显式或按 `MUICatalog` 注册视图 Prefab，按具体类型缓存实例，并自动为视图注入 `App` 与 `Router`。
- `MUIRouter`：管理页面栈、弹窗栈、覆盖层、弹窗关闭结果回调和统一返回（可选自动监听 `Escape` 键）。
- `MUIView`：共同生命周期基类，内置 `Router`、`GetService<T>()`、`BindClick`、`ShowLifetime`（隐藏时自动清理）与 `ViewLifetime`（销毁时自动清理）。
- `MUIPage` / `MUIPage<TArgs>`、`MUIPopup` / `MUIPopup<TArgs>`、`MUIOverlay`：决定所在层级与可选强类型参数。
- `MUIActionButton`：适用于通用确认/取消/返回栏，把 `Button` 点击转换为 `Confirm`、`Cancel`、`Back`、`Previous` 或 `Next`。

## 初始化（推荐搭配 `MUICatalog`）

1. 在 Hierarchy 右键选择 **UI > MFramework UI Root** 创建标准画布。
2. 在 Project 窗口右键选择 **Create > MFramework > UI Catalog**，将做好的页面与弹窗预制体拖入列表。

```csharp
using MFramework;
using UnityEngine;

public sealed class GameEntry : MGameEntry
{
    [SerializeField] private MUIRoot uiRoot;
    [SerializeField] private MUICatalog uiCatalog;

    protected override void Configure(MFrameworkApp app)
    {
        MUIService ui = uiRoot.CreateService().RegisterCatalog(uiCatalog);
        app.Register(ui)
           .Register(new MUIRouter(ui, handleEscapeKey: true));
    }

    protected override void OnInitialized(MFrameworkApp app)
    {
        app.Get<MUIRouter>().Push<MainMenuPage>();
    }
}
```

## 编写页面与自动解绑（推荐日常写法）

普通业务按钮（如“开始游戏”、“打开商店”、“打开设置”）直接在 `OnShow` 中用 `BindClick` 绑定即可，页面隐藏时会自动移除监听并清理 `ShowLifetime` 内的事件订阅：

```csharp
public sealed class MainMenuPage : MUIPage
{
    [SerializeField] private Button startButton;
    [SerializeField] private Button settingsButton;

    protected override void OnShow(object arguments)
    {
        BindClick(startButton, () => GetService<MSceneFlow>().Transition("BattleScene"));
        BindClick(settingsButton, OpenSettings);

        GetService<IMEventBus>()
            .Subscribe<GoldChanged>(OnGoldChanged)
            .AddTo(ShowLifetime);
    }

    private void OpenSettings()
    {
        // 一行打开弹窗，并在弹窗关闭时直接拿到确认/取消结果
        Router.ShowPopup<SettingsPopup>(onClosed: result =>
        {
            if (result.Confirmed)
            {
                GetService<MAudio>().PlaySfx("sfx.confirm");
            }
        });
    }
}
```

需要传参的页面或弹窗可直接继承泛型基类 `MUIPage<TArgs>` / `MUIPopup<TArgs>`，省去手动转换 `object`：

```csharp
public sealed class StageSelectPage : MUIPage<int>
{
    protected override void OnShow(int chapterIndex)
    {
        // 直接使用强类型 chapterIndex
    }
}
```

## 页面栈、弹窗与覆盖层操作

```csharp
Router.Push<MainMenuPage>();
Router.Push<StageSelectPage>(2);
Router.Back();
Router.Replace<BattlePage>();
Router.PopToRoot();

Router.ShowPopup<SettingsPopup>(onClosed: result => { /* result.Confirmed */ });
Router.CloseTopPopup(MUIPopupResult.Confirm());

Router.ShowOverlay<LoadingOverlay>();
Router.HideOverlay<LoadingOverlay>();
```

## 统一语义操作

在 UGUI Button 上添加 `MUIActionButton`，选择 Back、Cancel、Confirm、Previous 或 Next。视图通过 `OnAction` 返回路由指令：

```csharp
public sealed class HowToPlayPage : MUIPage
{
    protected override MUIActionResult OnAction(MUIAction action)
    {
        if (action == MUIAction.Next)
        {
            return MUIActionResult.NavigateTo<BattlePage>();
        }

        if (action == MUIAction.Previous)
        {
            return MUIActionResult.Handled(); // 在页面内部切换到上一个教学步骤
        }

        if (action == MUIAction.Back)
        {
            return MUIActionResult.Back(); // 离开当前页面，返回页面历史
        }

        return MUIActionResult.Unhandled();
    }
}
```

还可返回 Handled、ClosePopup 或 Rejected。Rejected 会触发 Router 的 `ActionRejected` 事件，可由业务层显示 Toast 或行内错误。Cancel 表示撤销临时修改，不等同于离开页面；页面未处理 Cancel 时不会自动返回。

## 统一返回顺序

`RequestBack()` 返回 `bool`；视图消费操作或真正完成返回时为 true，到达根页面时为 false。`CanGoBack` 表示当前是否存在可关闭的弹窗或上一页。调用统一返回时：

1. 有弹窗时，先向顶层弹窗发送 `MUIAction.Back`；
2. 否则向当前页面发送 `MUIAction.Back`；
3. 若视图没有自定义处理（返回 `Unhandled`），弹窗默认对 `Cancel`、`Back` 或 `Previous` 以取消结果关闭，页面默认对 `Back` 或 `Previous` 返回上一层；
4. 页面已经在根部时触发 `RootBackRequested`，由游戏决定暂停、退出确认或平台返回。

## 当前边界

- 只支持 UGUI，不支持 UI Toolkit。
- Prefab 必须显式注册；当前服务不负责 Addressables 加载。
- 每种视图只缓存一个实例，因此“同类型页面再次 Push”代表回到已有缓存页，而不是创建一条同类型路由快照；它也不适合同时显示多个同类型业务弹窗。
- `Arguments` 是缓存视图最近一次成功显示时保存的 `object`，不是不可变的历史快照；Popup Value 也使用 `object`。业务层应在视图入口集中校验类型。
- 页面与弹窗只有处于对应栈顶时才能驱动导航；隐藏视图和被上层弹窗遮挡的页面动作会被忽略。
- `MUIService.Show/Hide` 是不修改路由栈的底层能力；Page 与 Popup 的正常业务导航应使用 Router，避免可见状态与历史分离。
- 视图创建、显示、隐藏与关闭钩子抛出异常时，框架会尽量恢复原页面或完成安全隐藏；生命周期钩子中同步发起的重入导航会被阻止。
- `MUIService.Dispose` 会销毁缓存实例并清空注册；视图应在 `OnHide` 或 `OnDispose` 清理订阅、Action 与资源 Scope。
