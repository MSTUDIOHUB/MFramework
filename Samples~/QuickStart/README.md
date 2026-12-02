# MFramework QuickStart 最小闭环示例

本示例专为初学者准备，无需预先配置 Addressables Group、无需外部美术资源，1 分钟即可体验 MFramework 的完整闭环。

## 运行方法

1. 在 Unity 或团结引擎中打开任意空白场景（或按 `Ctrl/Cmd + N` 新建一个空场景）。
2. 在 Hierarchy 中新建一个空 `GameObject`，挂载 `QuickStartSampleEntry` 组件。
3. 点击顶部 **Play** 按钮即可直接交互体验！

## 示例涵盖的核心用法

- **`MGameEntry` + `MUIView.GetService<T>()`**：在唯一入口注册模块，UI 页面内无需自己写静态单例即可直接获取服务。
- **`MUIRouter` 弹窗结果回调**：一行代码 `Router.ShowPopup<QuickStartResetPopup>(onClosed: result => ...)` 获取用户确认或取消结果，按键盘 `Esc` 可直接关闭弹窗。
- **`BindClick` 与 `ShowLifetime`**：在 `OnShow` 中一行绑定按钮与事件订阅，页面隐藏时自动解绑，不会因重复打开界面导致回调叠加。
- **`MAction.Tween`**：无需第三方插件即可完成按钮缩放弹跳和飘字渐隐上浮。
- **`MPool` 泛型生成**：`pool.Spawn<Text>("ui.toast.item", parent)` 直接拿到组件并安全复用。
- **`MRandom` + `MSave.CreateJson<T>()`**：使用 `Chance(0.25f)` 判定暴击，并一行创建 JSON 本地存档保存金币与随机流进度；关闭 Play 再重新进入仍能恢复上次金币数。
