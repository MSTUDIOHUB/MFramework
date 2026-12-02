using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MFramework
{
    /// <summary>MFramework 管理的所有 UGUI 页面、弹窗和覆盖层的基类组件。</summary>
    public abstract class MUIView : MonoBehaviour
    {
        private readonly MDisposableBag _showLifetime = new MDisposableBag();
        private readonly MDisposableBag _viewLifetime = new MDisposableBag();

        internal event Action<MUIView, MUIAction> ActionRequested;

        /// <summary>获取服务是否已经调用此视图的一次性创建钩子。</summary>
        public bool IsCreated { get; private set; }

        /// <summary>获取视图当前是否可见。</summary>
        public bool IsVisible { get; private set; }

        /// <summary>获取最近一次显示操作传入的参数。</summary>
        public object Arguments { get; private set; }

        /// <summary>获取由 UI 服务注入的框架应用；若通过独立测试构造则回退读取 <see cref="MGameEntry.Current"/>。</summary>
        protected MFrameworkApp App { get; private set; }

        /// <summary>获取当前绑定到此视图的 <see cref="MUIRouter"/>。</summary>
        protected MUIRouter Router { get; private set; }

        /// <summary>
        /// 获取跟随每次显示周期自动清理的生命周期容器（视图隐藏时自动 <c>Clear()</c>，适合托管事件订阅、动作句柄与按钮监听）。
        /// </summary>
        protected MDisposableBag ShowLifetime => _showLifetime;

        /// <summary>
        /// 获取跟随缓存视图实例销毁而释放的生命周期容器（视图被服务销毁时自动 <c>Dispose()</c>）。
        /// </summary>
        protected MDisposableBag ViewLifetime => _viewLifetime;

        /// <summary>向当前 <see cref="MUIRouter"/> 发送通用按钮操作。</summary>
        /// <param name="action">用户请求的语义化操作。</param>
        /// <remarks>隐藏视图发出的操作会被忽略；页面与弹窗也只有位于对应栈顶时才能驱动导航。</remarks>
        public void RequestAction(MUIAction action)
        {
            if (!IsVisible)
            {
                return;
            }

            ActionRequested?.Invoke(this, action);
        }

        /// <summary>从当前框架应用获取一个已注册的服务。</summary>
        /// <typeparam name="TService">注册服务时使用的类型键。</typeparam>
        /// <returns>已注册的服务实例。</returns>
        /// <exception cref="InvalidOperationException">未关联框架应用或服务尚未注册。</exception>
        protected TService GetService<TService>()
            where TService : class
        {
            MFrameworkApp app = App ?? MGameEntry.Current?.App;
            if (app == null)
            {
                throw new InvalidOperationException(
                    $"视图 '{GetType().Name}' 尚未关联 MFrameworkApp。请将 MUIService 注册到 MFrameworkApp 或确保 MGameEntry 已初始化。");
            }

            return app.Get<TService>();
        }

        /// <summary>尝试从当前框架应用获取一个服务。</summary>
        /// <typeparam name="TService">注册服务时使用的类型键。</typeparam>
        /// <param name="service">找到服务时接收实例。</param>
        /// <returns>找到服务时返回 <see langword="true"/>。</returns>
        protected bool TryGetService<TService>(out TService service)
            where TService : class
        {
            MFrameworkApp app = App ?? MGameEntry.Current?.App;
            if (app == null)
            {
                service = null;
                return false;
            }

            return app.TryGet(out service);
        }

        /// <summary>
        /// 在 <see cref="OnShow"/> 中一行绑定按钮点击回调，并在视图隐藏时自动解除监听（防止重复打开界面导致点击回调叠加）。
        /// </summary>
        /// <param name="button">目标 UGUI 按钮。</param>
        /// <param name="callback">点击回调。</param>
        protected void BindClick(Button button, UnityAction callback)
        {
            if (button == null)
            {
                throw new ArgumentNullException(nameof(button));
            }

            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            button.onClick.AddListener(callback);
            _showLifetime.Add(new ButtonClickSubscription(button, callback));
        }

        /// <summary>此缓存视图实例创建后执行一次。</summary>
        protected virtual void OnCreate()
        {
        }

        /// <summary>视图每次变为可见时执行。</summary>
        /// <param name="arguments">传给路由器或 UI 服务的参数。</param>
        protected virtual void OnShow(object arguments)
        {
        }

        /// <summary>视图每次变为隐藏时执行。</summary>
        protected virtual void OnHide()
        {
        }

        /// <summary>处理 Back、Cancel、Confirm、Previous 或 Next 操作。</summary>
        /// <param name="action">请求的语义化操作。</param>
        /// <returns>路由器指令；默认结果允许路由器应用约定行为。</returns>
        protected virtual MUIActionResult OnAction(MUIAction action)
        {
            return MUIActionResult.Unhandled();
        }

        /// <summary>UI 服务销毁此缓存实例前执行一次。</summary>
        protected virtual void OnDispose()
        {
        }

        internal void AttachApp(MFrameworkApp app)
        {
            if (app != null)
            {
                App = app;
            }
        }

        internal void AttachRouter(MUIRouter router)
        {
            Router = router;
        }

        internal void CreateView()
        {
            if (IsCreated)
            {
                return;
            }

            IsCreated = true;
            try
            {
                OnCreate();
            }
            catch (Exception createException)
            {
                var exceptions = new List<Exception> { createException };
                try
                {
                    _showLifetime.Clear();
                }
                catch (Exception showLifetimeException)
                {
                    exceptions.Add(showLifetimeException);
                }

                try
                {
                    _viewLifetime.Dispose();
                }
                catch (Exception viewLifetimeException)
                {
                    exceptions.Add(viewLifetimeException);
                }

                try
                {
                    OnDispose();
                }
                catch (Exception disposeException)
                {
                    exceptions.Add(disposeException);
                }

                IsCreated = false;
                IsVisible = false;
                Arguments = null;
                ActionRequested = null;
                MUIExceptionUtility.ThrowIfAny("UGUI 视图创建失败，回滚清理时也发生了异常。", exceptions);
            }
        }

        internal void ShowView(object arguments)
        {
            if (!IsCreated)
            {
                throw new InvalidOperationException("UGUI 视图必须先完成创建，之后才能显示。");
            }

            transform.SetAsLastSibling();
            if (IsVisible)
            {
                return;
            }

            object previousArguments = Arguments;
            Arguments = arguments;
            gameObject.SetActive(true);
            IsVisible = true;

            try
            {
                OnShow(arguments);
            }
            catch (Exception showException)
            {
                var exceptions = new List<Exception> { showException };
                IsVisible = false;

                // OnShow 可能已经完成了部分订阅，因此失败时仍尝试调用 OnHide 与清理 ShowLifetime。
                try
                {
                    OnHide();
                }
                catch (Exception hideException)
                {
                    exceptions.Add(hideException);
                }

                try
                {
                    _showLifetime.Clear();
                }
                catch (Exception bagException)
                {
                    exceptions.Add(bagException);
                }

                if (this != null && gameObject != null)
                {
                    gameObject.SetActive(false);
                }

                Arguments = previousArguments;
                MUIExceptionUtility.ThrowIfAny("UGUI 视图显示失败，回滚隐藏时也发生了异常。", exceptions);
            }
        }

        internal void HideView()
        {
            if (!IsVisible)
            {
                return;
            }

            IsVisible = false;
            var exceptions = new List<Exception>();
            try
            {
                try
                {
                    OnHide();
                }
                catch (Exception hideException)
                {
                    exceptions.Add(hideException);
                }

                try
                {
                    _showLifetime.Clear();
                }
                catch (Exception bagException)
                {
                    exceptions.Add(bagException);
                }
            }
            finally
            {
                // 即使业务钩子抛出异常，也不能留下仍可见但已被路由栈移除的孤儿视图。
                if (this != null && gameObject != null)
                {
                    gameObject.SetActive(false);
                }
            }

            MUIExceptionUtility.ThrowIfAny("UGUI 视图隐藏时发生了异常。", exceptions);
        }

        internal MUIActionResult EvaluateAction(MUIAction action)
        {
            return OnAction(action);
        }

        internal void DisposeView()
        {
            if (!IsCreated)
            {
                ActionRequested = null;
                return;
            }

            var exceptions = new List<Exception>();

            // 先断开动作事件，避免 OnHide 或 OnDispose 在销毁阶段再次发起导航。
            ActionRequested = null;
            try
            {
                HideView();
            }
            catch (Exception hideException)
            {
                exceptions.Add(hideException);
            }

            try
            {
                _viewLifetime.Dispose();
            }
            catch (Exception bagException)
            {
                exceptions.Add(bagException);
            }

            try
            {
                OnDispose();
            }
            catch (Exception disposeException)
            {
                exceptions.Add(disposeException);
            }
            finally
            {
                IsCreated = false;
                IsVisible = false;
                Arguments = null;
                Router = null;
                App = null;
                if (this != null && gameObject != null)
                {
                    gameObject.SetActive(false);
                }
            }

            MUIExceptionUtility.ThrowIfAny("UGUI 视图释放时发生了异常。", exceptions);
        }

        internal static TArgs CoerceArguments<TArgs>(MUIView view, object arguments)
        {
            if (arguments == null)
            {
                if (default(TArgs) != null)
                {
                    throw new ArgumentException(
                        $"视图 '{view.GetType().Name}' 需要非空的 {typeof(TArgs).Name} 值类型参数，但实际传入了 null。");
                }

                return default;
            }

            if (arguments is TArgs typed)
            {
                return typed;
            }

            throw new ArgumentException(
                $"视图 '{view.GetType().Name}' 期望接收 {typeof(TArgs).FullName} 类型的参数，但实际收到了 {arguments.GetType().FullName}。");
        }

        private sealed class ButtonClickSubscription : IDisposable
        {
            private Button _button;
            private UnityAction _callback;

            public ButtonClickSubscription(Button button, UnityAction callback)
            {
                _button = button;
                _callback = callback;
            }

            public void Dispose()
            {
                if (_button != null && _callback != null)
                {
                    _button.onClick.RemoveListener(_callback);
                }

                _button = null;
                _callback = null;
            }
        }
    }

    /// <summary>可加入路由器页面栈的完整菜单页面。</summary>
    public abstract class MUIPage : MUIView
    {
    }

    /// <summary>带强类型显示参数的菜单页面基类，省去手动转换 <c>object arguments</c>。</summary>
    /// <typeparam name="TArgs">页面接收的参数类型。</typeparam>
    public abstract class MUIPage<TArgs> : MUIPage
    {
        /// <inheritdoc />
        protected sealed override void OnShow(object arguments)
        {
            OnShow(CoerceArguments<TArgs>(this, arguments));
        }

        /// <summary>页面每次变为可见时执行，直接接收经过类型校验的参数。</summary>
        /// <param name="arguments">调用方传入的强类型参数。</param>
        protected abstract void OnShow(TArgs arguments);
    }

    /// <summary>显示在页面上方的模态 UGUI 弹窗。</summary>
    public abstract class MUIPopup : MUIView
    {
        /// <summary>弹窗每次关闭时触发，传递确认状态与可选结果值。</summary>
        public event Action<MUIPopupResult> Closed;

        /// <summary>收到关闭请求后，在弹窗隐藏前立即执行。</summary>
        /// <param name="result">用户是否确认，以及可选的业务值。</param>
        protected virtual void OnClosed(MUIPopupResult result)
        {
        }

        internal void ClosePopup(MUIPopupResult result)
        {
            MUIPopupResult effective = result ?? MUIPopupResult.Cancel();
            try
            {
                OnClosed(effective);
            }
            finally
            {
                Closed?.Invoke(effective);
            }
        }
    }

    /// <summary>带强类型显示参数的模态 UGUI 弹窗基类，省去手动转换 <c>object arguments</c>。</summary>
    /// <typeparam name="TArgs">弹窗接收的参数类型。</typeparam>
    public abstract class MUIPopup<TArgs> : MUIPopup
    {
        /// <inheritdoc />
        protected sealed override void OnShow(object arguments)
        {
            OnShow(CoerceArguments<TArgs>(this, arguments));
        }

        /// <summary>弹窗每次变为可见时执行，直接接收经过类型校验的参数。</summary>
        /// <param name="arguments">调用方传入的强类型参数。</param>
        protected abstract void OnShow(TArgs arguments);
    }

    /// <summary>非模态 UGUI 覆盖层，例如 HUD、加载遮罩或 Toast 层。</summary>
    public abstract class MUIOverlay : MUIView
    {
    }

    /// <summary>在保留单个异常原始堆栈的同时，统一报告多个生命周期异常。</summary>
    internal static class MUIExceptionUtility
    {
        public static void ThrowIfAny(string message, List<Exception> exceptions)
        {
            if (exceptions == null || exceptions.Count == 0)
            {
                return;
            }

            if (exceptions.Count == 1)
            {
                ExceptionDispatchInfo.Capture(exceptions[0]).Throw();
                return;
            }

            throw new AggregateException(message, exceptions);
        }
    }
}
