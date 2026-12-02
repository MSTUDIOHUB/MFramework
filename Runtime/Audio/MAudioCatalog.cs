using System;
using System.Collections.Generic;
using UnityEngine;

namespace MFramework
{
    /// <summary>描述 <see cref="MAudioCatalog"/> 中的单项音频资源配置。</summary>
    [Serializable]
    public struct MAudioCatalogEntry
    {
        /// <summary>音频稳定标识 ID。</summary>
        public MAudioId id;

        /// <summary>对应的音频片段资源。</summary>
        public AudioClip clip;

        /// <summary>同一 SFX 两次成功播放之间的最短真实时间间隔（秒）。</summary>
        [Min(0f)]
        public float minimumIntervalSeconds;

        /// <summary>单音效允许同时占用的最大声道数；0 表示仅受全局声道数约束。</summary>
        [Min(0)]
        public int maxConcurrentInstances;
    }

    /// <summary>
    /// 在 Inspector 中集中配置一组 BGM 与 SFX 条目，供 <see cref="MAudio.RegisterCatalog"/> 一行批量注册。
    /// </summary>
    [CreateAssetMenu(menuName = "MFramework/Audio Catalog", fileName = "MAudioCatalog")]
    public sealed class MAudioCatalog : ScriptableObject
    {
        [SerializeField]
        private List<MAudioCatalogEntry> entries = new List<MAudioCatalogEntry>();

        /// <summary>获取清单中配置的音频条目列表。</summary>
        public IReadOnlyList<MAudioCatalogEntry> Entries => entries;
    }
}
