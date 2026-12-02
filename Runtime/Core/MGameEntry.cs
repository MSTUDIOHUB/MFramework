using System;
using UnityEngine;

namespace MFramework
{
    /// <summary>
    /// 为显式配置的 <see cref="MFrameworkApp"/> 提供 Unity 场景入口。
    /// </summary>
    /// <remarks>
    /// 请派生游戏专用的入口组件，并在 <see cref="Configure"/> 中注册服务。
    /// 该基类默认具有较早的脚本执行顺序，以便同场景普通组件在各自 <c>Awake</c> 或 <c>Start</c> 中安全访问服务。
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public abstract class MGameEntry : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("勾选后会在运行态调用 DontDestroyOnLoad，适合使用常规单场景切换的小型项目；使用 MSceneFlow 常驻 Bootstrap 场景时保持不勾选即可。")]
        private bool dontDestroyOnLoad;

        /// <summary>获取当前激活的场景入口实例；尚未初始化或已销毁时为 null。</summary>
        public static MGameEntry Current { get; private set; }

        /// <summary>获取由该场景入口持有的框架应用。</summary>
        public MFrameworkApp App { get; private set; }

        /// <summary>获取是否在启动时将入口宿主标记为跨场景保留。</summary>
        public bool UseDontDestroyOnLoad
        {
            get => dontDestroyOnLoad;
            protected set => dontDestroyOnLoad = value;
        }

        /// <summary>
        /// 注册该入口所需的框架服务与游戏服务。
        /// </summary>
        /// <param name="app">新创建的框架应用。</param>
        protected abstract void Configure(MFrameworkApp app);

        /// <summary>
        /// 所有服务完成初始化后调用一次；适合在此打开初始 UI 页面或切换到首个内容场景。
        /// </summary>
        /// <param name="app">已进入 Running 状态的框架应用。</param>
        protected virtual void OnInitialized(MFrameworkApp app)
        {
        }

        /// <summary>创建并初始化框架应用。</summary>
        protected virtual void Awake()
        {
            if (Current != null && Current != this)
            {
                Debug.LogWarning(
                    $"检测到重复的 MGameEntry（已存在 '{Current.name}'），将销毁后加载的重复入口 '{name}'。",
                    this);
                enabled = false;
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }

                return;
            }

            if (dontDestroyOnLoad && Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            Current = this;
            App = new MFrameworkApp();
            try
            {
                Configure(App);
                App.Initialize();
                OnInitialized(App);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                try
                {
                    // Configure 或 OnInitialized 也可能在创建资源后失败；立即关闭可避免等到场景销毁才释放。
                    App.Shutdown();
                }
                catch (Exception shutdownException)
                {
                    Debug.LogException(shutdownException, this);
                }

                if (ReferenceEquals(Current, this))
                {
                    Current = null;
                }

                enabled = false;
            }
        }

        /// <summary>驱动常规帧更新服务。</summary>
        protected virtual void Update()
        {
            if (App == null)
            {
                return;
            }

            try
            {
                App.Tick(new MFrameTime(Time.deltaTime, Time.unscaledDeltaTime));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        /// <summary>驱动固定时间步长服务。</summary>
        protected virtual void FixedUpdate()
        {
            if (App == null)
            {
                return;
            }

            try
            {
                App.FixedTick(Time.fixedDeltaTime);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        /// <summary>驱动帧末更新服务。</summary>
        protected virtual void LateUpdate()
        {
            if (App == null)
            {
                return;
            }

            try
            {
                App.LateTick(new MFrameTime(Time.deltaTime, Time.unscaledDeltaTime));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        /// <summary>关闭框架应用。</summary>
        protected virtual void OnDestroy()
        {
            if (ReferenceEquals(Current, this))
            {
                Current = null;
            }

            if (App == null)
            {
                return;
            }

            try
            {
                App.Shutdown();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }
}
