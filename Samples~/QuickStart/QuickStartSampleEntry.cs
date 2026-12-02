using System;
using MFramework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MFramework.Samples.QuickStart
{
    /// <summary>
    /// MFramework 零配置最小闭环示例：只需在任意空白场景新建一个 GameObject 并挂载本组件，点击 Play 即可运行！
    /// </summary>
    /// <remarks>
    /// 演示内容：
    /// 1. <see cref="MGameEntry"/> 服务注册与 <see cref="MUIView.GetService{TService}"/> 自动注入；
    /// 2. <see cref="MUIRouter"/> 页面切换、带回调结果的确认弹窗 <see cref="MUIRouter.ShowPopup{TPopup}(Action{MUIPopupResult})"/> 与 HUD 覆盖层；
    /// 3. <see cref="MUIView.BindClick"/> 与 <see cref="MUIView.ShowLifetime"/> 自动解绑事件，零内存泄漏；
    /// 4. <see cref="MEventBus"/> 发布得分变化事件；
    /// 5. <see cref="MAction.Tween(float, Action{float})"/> 实现按钮弹跳过渡；
    /// 6. <see cref="MPool"/> 复用奖励飘字实例；
    /// 7. <see cref="MRandom"/> + <see cref="MSave.CreateJson{T}"/> 保存金币与随机流进度。
    /// </remarks>
    public sealed class QuickStartSampleEntry : MGameEntry
    {
        private const string SaveSlot = "quickstart_slot";
        private const string FloatingToastKey = "ui.toast.item";

        private GameObject _runtimePrefabRoot;
        private QuickStartMainPage _mainPagePrefab;
        private QuickStartResetPopup _resetPopupPrefab;
        private QuickStartHudOverlay _hudOverlayPrefab;
        private GameObject _toastItemPrefab;

        protected override void Configure(MFrameworkApp app)
        {
            EnsureCameraAndEventSystem();

            // 为保证示例在任何空白场景零外部资产直接运行，动态构建最小 UGUI 预制体模板。
            MUIService ui = BuildRuntimeUIAndPrefabs();
            var poolRoot = new GameObject("PoolInactiveRoot");
            poolRoot.transform.SetParent(transform, false);

            var pool = new MPool(poolRoot.transform);
            pool.Register(FloatingToastKey, _toastItemPrefab, maxInactive: 8);
            pool.Prewarm(FloatingToastKey, 2);

            app.Register<IMEventBus>(new MEventBus())
               .Register(new MActionRunner())
               .Register(pool)
               .Register(MSave.CreateJson<QuickStartSaveData>(schemaVersion: 1, subDirectory: "QuickStartSample"))
               .Register(new QuickStartSession())
               .Register(ui)
               .Register(new MUIRouter(ui, handleEscapeKey: true));
        }

        protected override void OnInitialized(MFrameworkApp app)
        {
            var session = app.Get<QuickStartSession>();
            session.LoadOrInitialize(app.Get<MSave<QuickStartSaveData>>(), app.Get<IMEventBus>(), SaveSlot);

            MUIRouter router = app.Get<MUIRouter>();
            router.ShowOverlay<QuickStartHudOverlay>();
            router.Push<QuickStartMainPage>();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_runtimePrefabRoot != null)
            {
                Destroy(_runtimePrefabRoot);
            }
        }

        private MUIService BuildRuntimeUIAndPrefabs()
        {
            var canvasGo = new GameObject("QuickStartCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform pageLayer = QuickStartUIBuilder.CreateStretchRect("PageLayer", canvasGo.transform);
            RectTransform popupLayer = QuickStartUIBuilder.CreateStretchRect("PopupLayer", canvasGo.transform);
            RectTransform overlayLayer = QuickStartUIBuilder.CreateStretchRect("OverlayLayer", canvasGo.transform);

            _runtimePrefabRoot = new GameObject("RuntimePrefabs");
            _runtimePrefabRoot.SetActive(false);

            _mainPagePrefab = QuickStartMainPage.BuildPrefab(_runtimePrefabRoot.transform);
            _resetPopupPrefab = QuickStartResetPopup.BuildPrefab(_runtimePrefabRoot.transform);
            _hudOverlayPrefab = QuickStartHudOverlay.BuildPrefab(_runtimePrefabRoot.transform);
            _toastItemPrefab = QuickStartUIBuilder.BuildFloatingTextPrefab(_runtimePrefabRoot.transform);

            return new MUIService(pageLayer, popupLayer, overlayLayer)
                .Register(_mainPagePrefab)
                .Register(_resetPopupPrefab)
                .Register(_hudOverlayPrefab);
        }

        private static void EnsureCameraAndEventSystem()
        {
            if (Camera.main == null)
            {
                var cameraGo = new GameObject("Main Camera", typeof(Camera));
                Camera cam = cameraGo.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.11f, 0.13f, 0.18f);
                cameraGo.tag = "MainCamera";
            }

#if UNITY_2023_1_OR_NEWER
            EventSystem existing = FindFirstObjectByType<EventSystem>();
#else
            EventSystem existing = FindObjectOfType<EventSystem>();
#endif
            if (existing == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if !ENABLE_LEGACY_INPUT_MANAGER
                Type inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (inputSystemModule != null)
                {
                    es.AddComponent(inputSystemModule);
                    return;
                }
#endif
                es.AddComponent<StandaloneInputModule>();
            }
        }
    }

    /// <summary>完整存档快照结构。</summary>
    [Serializable]
    public sealed class QuickStartSaveData
    {
        public int Gold;
        public int DrawCount;
        public MRandomState LootRandomState;
    }

    /// <summary>金币变动事实事件。</summary>
    public readonly struct QuickStartGoldChangedEvent
    {
        public QuickStartGoldChangedEvent(int gold, int drawCount, int lastReward)
        {
            Gold = gold;
            DrawCount = drawCount;
            LastReward = lastReward;
        }

        public int Gold { get; }
        public int DrawCount { get; }
        public int LastReward { get; }
    }

    /// <summary>管理演示会话状态与确定性随机抽奖。</summary>
    public sealed class QuickStartSession
    {
        public int Gold { get; private set; }
        public int DrawCount { get; private set; }
        public MRandom LootRandom { get; private set; }

        public void LoadOrInitialize(MSave<QuickStartSaveData> saves, IMEventBus events, string slot)
        {
            if (saves.Exists(slot))
            {
                MSaveResult<QuickStartSaveData> loaded = saves.Load(slot);
                if (loaded.Succeeded)
                {
                    Gold = loaded.Value.Gold;
                    DrawCount = loaded.Value.DrawCount;
                    LootRandom = new MRandom(loaded.Value.LootRandomState);
                    events.Publish(new QuickStartGoldChangedEvent(Gold, DrawCount, 0));
                    return;
                }
            }

            ResetNewSession(saves, events, slot);
        }

        public int DrawAndSave(MSave<QuickStartSaveData> saves, IMEventBus events, string slot)
        {
            bool isCrit = LootRandom.Chance(0.25f);
            int baseReward = LootRandom.NextInt(5, 21);
            int reward = isCrit ? baseReward * 2 : baseReward;

            Gold += reward;
            DrawCount++;
            saves.SaveOrOverwrite(slot, new QuickStartSaveData
            {
                Gold = Gold,
                DrawCount = DrawCount,
                LootRandomState = LootRandom.CaptureState()
            });

            events.Publish(new QuickStartGoldChangedEvent(Gold, DrawCount, reward));
            return reward;
        }

        public void ResetNewSession(MSave<QuickStartSaveData> saves, IMEventBus events, string slot)
        {
            Gold = 0;
            DrawCount = 0;
            LootRandom = MRandom.CreateStream(2026UL, "quickstart.loot");
            saves.ResetAndSave(slot, new QuickStartSaveData
            {
                Gold = 0,
                DrawCount = 0,
                LootRandomState = LootRandom.CaptureState()
            });
            events.Publish(new QuickStartGoldChangedEvent(0, 0, 0));
        }
    }

    /// <summary>示例主界面页面：展示按钮自动解绑、对象池飘字、动作插值与打开确认弹窗。</summary>
    public sealed class QuickStartMainPage : MUIPage
    {
        [SerializeField] private Button drawButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private RectTransform toastContainer;

        public static QuickStartMainPage BuildPrefab(Transform parent)
        {
            RectTransform root = QuickStartUIBuilder.CreateStretchRect("QuickStartMainPage", parent);
            QuickStartMainPage page = root.gameObject.AddComponent<QuickStartMainPage>();

            RectTransform card = QuickStartUIBuilder.CreatePanel("Card", root, new Vector2(520f, 320f), new Color(0.17f, 0.2f, 0.27f, 0.96f));
            QuickStartUIBuilder.CreateLabel("Title", card, "MFramework QuickStart 示例", 26, new Vector2(0f, 105f));
            QuickStartUIBuilder.CreateLabel("Subtitle", card, "点击下方按钮体验抽奖存档、Tween 缩放、对象池飘字与弹窗确认", 15, new Vector2(0f, 62f));

            page.drawButton = QuickStartUIBuilder.CreateButton("DrawButton", card, "随机抽取金币并自动保存", new Vector2(0f, -10f), new Color(0.22f, 0.56f, 0.92f));
            page.resetButton = QuickStartUIBuilder.CreateButton("ResetButton", card, "重置存档（打开确认弹窗）", new Vector2(0f, -80f), new Color(0.75f, 0.29f, 0.29f));
            page.toastContainer = QuickStartUIBuilder.CreateStretchRect("ToastContainer", card);
            return page;
        }

        protected override void OnShow(object arguments)
        {
            BindClick(drawButton, OnDrawClicked);
            BindClick(resetButton, OnResetClicked);
        }

        private void OnDrawClicked()
        {
            var session = GetService<QuickStartSession>();
            var saves = GetService<MSave<QuickStartSaveData>>();
            var events = GetService<IMEventBus>();
            int reward = session.DrawAndSave(saves, events, "quickstart_slot");

            // 1. 使用 MAction.Tween 播放按钮轻快弹跳效果
            RectTransform buttonRect = drawButton.GetComponent<RectTransform>();
            GetService<MActionRunner>().Run(
                MAction.Sequence(
                    MAction.Tween(1f, 1.1f, 0.08f, s => buttonRect.localScale = Vector3.one * s),
                    MAction.Tween(1.1f, 1f, 0.12f, s => buttonRect.localScale = Vector3.one * s)),
                owner: this).AddTo(ShowLifetime);

            // 2. 使用 MPool 生成并自动回收奖励飘字
            MPool pool = GetService<MPool>();
            Text toast = pool.Spawn<Text>("ui.toast.item", toastContainer);
            RectTransform toastRect = toast.rectTransform;
            toastRect.anchoredPosition = new Vector2(0f, 20f);
            toast.text = $"+{reward} 金币";

            GetService<MActionRunner>().Run(
                MAction.Sequence(
                    MAction.Tween(0.6f, t =>
                    {
                        toastRect.SetAnchoredPositionY(20f + t * 55f);
                        Color c = toast.color;
                        c.a = 1f - t;
                        toast.color = c;
                    }),
                    MAction.Callback(() => pool.TryDespawn(toast.gameObject))),
                owner: this);
        }

        private void OnResetClicked()
        {
            Router.ShowPopup<QuickStartResetPopup>(onClosed: result =>
            {
                if (result.Confirmed)
                {
                    GetService<QuickStartSession>().ResetNewSession(
                        GetService<MSave<QuickStartSaveData>>(),
                        GetService<IMEventBus>(),
                        "quickstart_slot");
                }
            });
        }
    }

    /// <summary>示例确认弹窗：使用 MUIActionButton 发送 Confirm / Cancel，无需手写额外关闭代码。</summary>
    public sealed class QuickStartResetPopup : MUIPopup
    {
        public static QuickStartResetPopup BuildPrefab(Transform parent)
        {
            RectTransform root = QuickStartUIBuilder.CreateStretchRect("QuickStartResetPopup", parent);
            Image dimmer = root.gameObject.AddComponent<Image>();
            dimmer.color = new Color(0f, 0f, 0f, 0.65f);
            QuickStartResetPopup popup = root.gameObject.AddComponent<QuickStartResetPopup>();

            RectTransform dialog = QuickStartUIBuilder.CreatePanel("Dialog", root, new Vector2(440f, 220f), new Color(0.2f, 0.23f, 0.31f, 1f));
            QuickStartUIBuilder.CreateLabel("Prompt", dialog, "确定要清空本地存档并重新开始吗？", 20, new Vector2(0f, 42f));

            Button confirmBtn = QuickStartUIBuilder.CreateButton("ConfirmBtn", dialog, "确认重置", new Vector2(-95f, -45f), new Color(0.82f, 0.3f, 0.3f), new Vector2(160f, 46f));
            confirmBtn.gameObject.AddComponent<MUIActionButton>().Action = MUIAction.Confirm;

            Button cancelBtn = QuickStartUIBuilder.CreateButton("CancelBtn", dialog, "取消 (Esc)", new Vector2(95f, -45f), new Color(0.35f, 0.4f, 0.5f), new Vector2(160f, 46f));
            cancelBtn.gameObject.AddComponent<MUIActionButton>().Action = MUIAction.Cancel;

            return popup;
        }
    }

    /// <summary>示例顶部状态栏覆盖层：订阅事件总线实时刷新金币与次数。</summary>
    public sealed class QuickStartHudOverlay : MUIOverlay
    {
        [SerializeField] private Text statusText;

        public static QuickStartHudOverlay BuildPrefab(Transform parent)
        {
            RectTransform root = QuickStartUIBuilder.CreateStretchRect("QuickStartHudOverlay", parent);
            QuickStartHudOverlay hud = root.gameObject.AddComponent<QuickStartHudOverlay>();
            hud.statusText = QuickStartUIBuilder.CreateLabel("StatusLabel", root, "金币：0 | 累计抽取：0 次", 22, new Vector2(0f, 260f));
            return hud;
        }

        protected override void OnShow(object arguments)
        {
            GetService<IMEventBus>()
                .Subscribe<QuickStartGoldChangedEvent>(OnGoldChanged)
                .AddTo(ShowLifetime);

            var session = GetService<QuickStartSession>();
            RefreshText(session.Gold, session.DrawCount);
        }

        private void OnGoldChanged(QuickStartGoldChangedEvent message)
        {
            RefreshText(message.Gold, message.DrawCount);
        }

        private void RefreshText(int gold, int count)
        {
            statusText.text = $"当前金币：{gold}   |   累计抽取：{count} 次（已自动持久化到本地存档）";
        }
    }

    internal static class QuickStartUIBuilder
    {
        private static Font _cachedFont;

        public static RectTransform CreateStretchRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform CreatePanel(string name, Transform parent, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return rect;
        }

        public static Text CreateLabel(string name, Transform parent, string content, int fontSize, Vector2 anchoredPos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(780f, 44f);
            rect.anchoredPosition = anchoredPos;

            Text text = go.GetComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        public static Button CreateButton(string name, Transform parent, string label, Vector2 anchoredPos, Color bgColor, Vector2? customSize = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = customSize ?? new Vector2(320f, 50f);
            rect.anchoredPosition = anchoredPos;

            Image img = go.GetComponent<Image>();
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            CreateLabel("Label", rect, label, 18, Vector2.zero);
            return btn;
        }

        public static GameObject BuildFloatingTextPrefab(Transform parent)
        {
            Text label = CreateLabel("FloatingToast", parent, "+10 金币", 22, Vector2.zero);
            label.color = new Color(1f, 0.88f, 0.32f, 1f);
            return label.gameObject;
        }

        private static Font GetBuiltinFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return _cachedFont;
        }
    }
}
