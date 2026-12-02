# Changelog

## [0.2.0] - 2026-12-02

面向初学者的易用性升级、核心服务连接补齐与运行时稳定性修复。

### 新增与易用性优化

- **入口与全局服务获取**：为 `MGameEntry` 增加 `[DefaultExecutionOrder(-1000)]`、`[DisallowMultipleComponent]`、`OnInitialized(MFrameworkApp)` 启动钩子与可选 `DontDestroyOnLoad` 开关；新增受生命周期保护的 `MGame` 静态门面（`MGame.Get<T>()`、`TryGet<T>()`、`Has<T>()`），方便普通场景组件直接读取已注册服务。
- **UGUI 自动注入与开发提效**：`MUIView` 自动注入 `App` 与 `Router`，内置 `GetService<T>()`、`ShowLifetime`（隐藏时自动清理）、`ViewLifetime`（销毁时自动清理）与一行自动解绑按钮监听的 `BindClick`；新增泛型基类 `MUIPage<TArgs>` 与 `MUIPopup<TArgs>`；`MUIRouter.ShowPopup` 新增 `onClosed` 结果回调重载及可选 `HandleEscapeKey` 返回键监听；`MUIActionResult` 新增 `OpenPopup<TPopup>` 与 `ReplaceWith<TPage>`。
- **零配置原生场景流后端**：新增 `MUnitySceneFlowBackend` 与 `MSceneFlow.CreateForBuildScenes()`，支持无需配置 Addressables 直接切换 Unity `Build Settings` 中的 Additive 内容场景。
- **存档补齐与小游戏存储适配**：`MSave<T>` 与 `IMSaveStorage` 新增 `Exists(slot)`、`Delete(slot)`、`ResetAndSave(slot, value)` 及 `SaveOrOverwrite(..., forceReset)`；新增静态快捷工厂 `MSave.CreateJson<T>()` 与兼容微信小游戏 / WebGL / `PlayerPrefs` 的 `MPlatformSaveStorage`（`MSave.CreatePlatformJson<T>()`）。
- **面板资源清单与常用扩展**：
  - 新增 `MUICatalog`、`MAudioCatalog`、`MPoolCatalog` 与 `MConfigCatalog` 四类 `ScriptableObject` 资源清单及对应 `RegisterCatalog` 批量注册入口；
  - `MPoolKey` 与 `MAudioId` 支持 `[Serializable]` Inspector 序列化与 `string` 隐式转换；
  - `MPool` 新增泛型组件获取 `Spawn<TComponent>(...)`、默认原点重载与不抛归属异常的 `TryDespawn`；
  - `MAction` 新增 `Tween` 插值节点；
  - 新增 `MRandomExtensions`（`NextFloat`、`NextBool`、`Chance`、`Pick`、`Shuffle`）；
  - 为 `MActionHandle`、`MSceneFlowRequest` 及全部 `MAddressables` 请求实现 `IEnumerator`，支持在 Unity 协程中直接 `yield return` 等待完成；`MAddressables` 新增一行成功回调重载。
- **编辑器一键工具与示例**：新增 `MFrameworkEditorTools`（一键创建标准 `UIRoot` 三层全屏结构、创建 `Bootstrap` 入口节点、编辑器下免运行一键校验项目全部 `MConfigAsset`）；新增 `Samples~/QuickStart` 零外部美术依赖的最小闭环可运行示例并在 `package.json` 注册。

### 修复

- 修复 `MAssetLoadRequest<TAsset>`、`MGameObjectInstantiateRequest`、`MSceneLoadRequest` 与 `MAssetDownloadRequest` 在底层操作同步完成（如 Editor 默认 `AssetDatabase` 模式或缓存命中）时丢失 `Completed` 订阅回调的问题。
- 修复 `MActionRunner.Tick`、`MFrameworkApp.Tick/FixedTick/LateTick` 与 `MGameEntry` 中单个动作或模块抛出异常会导致同帧后续动作及模块跳过更新的问题。

## [0.1.0] - 2026-10-26

首次以独立 UPM 包公开发布，采用 Apache License 2.0。

### 运行时与使用文档

- 提供显式模块注册与生命周期管理、泛型事件总线、动作编排、状态机、对象池、Addressables 资源管理、UGUI 界面导航、音频、配置校验、平台桥接与常用扩展。
- 提供 `MSceneFlow`：有序阶段命令、先加载后卸载与先卸载后加载两种策略、取消与 Finally 收尾、可替换场景后端，以及显式的场景所有权转移。
- 提供无 Unity 依赖的 `MStudio.MFramework.Foundation` 程序集和独立 `netstandard2.1` 构建工程。
- 提供 `MSave<T>` 完整快照存档：SHA-256 完整性校验、逐版本迁移、可选提交凭据校验、显式备份恢复和可替换后端；文件后端使用进程内共享锁、同目录临时文件与 Replace/Move 发布，并区分发布前失败和提交结果未知。
- 提供 `IMRandomSource`、`MRandom` 与 `MRandomState`：固定 PCG 算法、无偏整数抽样、命名流派生及带版本的状态恢复。
- 提供带字段路径的配置错误和显式引用解析，以及中文 XML 注释、14 模块使用手册、API 参考与 EditMode/PlayMode 测试源码。

### 分发与文档

- 包根目录可直接通过 Git URL 安装；补充依赖、测试运行和许可证说明。
- 文档支持从随附 API 参考快照构建 DocFX 站点，并将更新 API 元数据作为显式维护步骤。
- 排除文档站点输出、编译输出、本机缓存和操作系统临时文件；保留源码、文档配置与 API 参考快照。

### 兼容性

- 将团结格式的 95 个资产 GUID 规范化为 Unity 通用的 32 位十六进制表示，保留真实资产身份；115 个资产重新导入后的身份一致。
- 对象池按编译版本使用新旧对象标识 API，兼容旧版 `GetInstanceID()` 与新版 `GetEntityId()`。
- 修正场景流顺序测试的事件订阅时机，完整记录同步启动阶段，保留原有的全阶段顺序断言。
- 包的最低引擎声明为 2022.3，开发项目使用团结引擎 1.10.4（Editor 2022.3.62t16）。原版 Unity 2022.3 的兼容性结果以对应编辑器的导入与测试为准。
- 保留 Addressables 1.22.3、UGUI 1.0.0 的最低依赖声明；Unity 6 项目需在宿主中先安装适用于该编辑器的依赖版本。Unity 6000.6.5f1 实测使用 Addressables 2.11.2、UGUI 2.6.0、Unity Test Framework 1.8.0，150 项 EditMode 与 9 项 PlayMode 测试全部通过。
