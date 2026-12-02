using System;

namespace MFramework
{
    /// <summary>
    /// 为普通场景组件（如角色、敌人、拾取物）提供受生命周期保护的全局服务查询入口。
    /// </summary>
    /// <remarks>
    /// 该静态门面仅转发当前激活的 <see cref="MGameEntry.Current"/> 所持有的 <see cref="MFrameworkApp"/>，
    /// 避免初学者为了在场景物体中获取服务而自行散落编写不受控的单例。纯 C# 领域逻辑与单元测试仍建议直接传递 <see cref="MFrameworkApp"/> 或具体服务接口。
    /// </remarks>
    public static class MGame
    {
        /// <summary>获取当前是否存在已完成初始化且正在运行的框架入口。</summary>
        public static bool IsReady => MGameEntry.Current != null
            && MGameEntry.Current.App != null
            && MGameEntry.Current.App.State == MFrameworkAppState.Running;

        /// <summary>获取当前场景入口持有的 <see cref="MFrameworkApp"/>。</summary>
        /// <exception cref="InvalidOperationException">当前不存在已初始化的 <see cref="MGameEntry"/>。</exception>
        public static MFrameworkApp App
        {
            get
            {
                MGameEntry entry = MGameEntry.Current;
                if (entry == null || entry.App == null)
                {
                    throw new InvalidOperationException(
                        "尚未找到已初始化的 MGameEntry。请确认场景中挂载并启用了继承自 MGameEntry 的入口组件。");
                }

                return entry.App;
            }
        }

        /// <summary>从当前运行中的框架入口获取一个必须存在的服务。</summary>
        /// <typeparam name="TService">注册服务时使用的类型键。</typeparam>
        /// <returns>已注册的服务实例。</returns>
        /// <exception cref="InvalidOperationException">入口尚未初始化，或请求的服务类型尚未注册。</exception>
        public static TService Get<TService>()
            where TService : class
        {
            return App.Get<TService>();
        }

        /// <summary>尝试从当前运行中的框架入口获取一个服务；入口未就绪或服务未注册时返回 <see langword="false"/>。</summary>
        /// <typeparam name="TService">注册服务时使用的类型键。</typeparam>
        /// <param name="service">找到服务时接收实例。</param>
        /// <returns>找到服务时返回 <see langword="true"/>。</returns>
        public static bool TryGet<TService>(out TService service)
            where TService : class
        {
            MGameEntry entry = MGameEntry.Current;
            if (entry == null || entry.App == null)
            {
                service = null;
                return false;
            }

            return entry.App.TryGet(out service);
        }

        /// <summary>检查当前框架入口是否已注册指定类型的服务。</summary>
        /// <typeparam name="TService">注册服务时使用的类型键。</typeparam>
        /// <returns>入口就绪且服务已注册时返回 <see langword="true"/>。</returns>
        public static bool Has<TService>()
            where TService : class
        {
            MGameEntry entry = MGameEntry.Current;
            return entry != null && entry.App != null && entry.App.Has<TService>();
        }
    }
}
