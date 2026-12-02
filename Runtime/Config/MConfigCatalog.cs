using System.Collections.Generic;
using UnityEngine;

namespace MFramework
{
    /// <summary>
    /// 在 Inspector 中集中挂载多种类型的 <see cref="MConfigAsset"/> 配置资产，供 <see cref="MConfig.RegisterCatalog"/> 一行注册并统一校验。
    /// </summary>
    [CreateAssetMenu(menuName = "MFramework/Config Catalog", fileName = "MConfigCatalog")]
    public sealed class MConfigCatalog : ScriptableObject
    {
        [SerializeField]
        [Tooltip("拖入项目中需要注册的各类 MConfigAsset 配置资产（不同配置类型可混合放入同一清单）。")]
        private List<MConfigAsset> configs = new List<MConfigAsset>();

        /// <summary>获取清单中配置资产的只读列表。</summary>
        public IReadOnlyList<MConfigAsset> Configs => configs;
    }
}
