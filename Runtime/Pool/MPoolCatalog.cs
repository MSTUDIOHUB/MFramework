using System;
using System.Collections.Generic;
using UnityEngine;

namespace MFramework
{
    /// <summary>描述 <see cref="MPoolCatalog"/> 中的单项预制体池配置。</summary>
    [Serializable]
    public struct MPoolCatalogEntry
    {
        /// <summary>对象池稳定标识 Key。</summary>
        public MPoolKey key;

        /// <summary>要复用的预制体引用。</summary>
        public GameObject prefab;

        /// <summary>最多保留的闲置实例数量；0 表示不限制。</summary>
        [Min(0)]
        public int maxInactive;

        /// <summary>注册时立即预热的实例数量；0 表示不预热。</summary>
        [Min(0)]
        public int prewarmCount;
    }

    /// <summary>
    /// 在 Inspector 中集中配置一组对象池预制体与预热数量，供 <see cref="MPool.RegisterCatalog"/> 一行批量注册。
    /// </summary>
    [CreateAssetMenu(menuName = "MFramework/Pool Catalog", fileName = "MPoolCatalog")]
    public sealed class MPoolCatalog : ScriptableObject
    {
        [SerializeField]
        private List<MPoolCatalogEntry> entries = new List<MPoolCatalogEntry>();

        /// <summary>获取清单中配置的对象池条目列表。</summary>
        public IReadOnlyList<MPoolCatalogEntry> Entries => entries;
    }
}
