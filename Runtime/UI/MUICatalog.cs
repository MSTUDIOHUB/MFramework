using System.Collections.Generic;
using UnityEngine;

namespace MFramework
{
    /// <summary>
    /// 在 Inspector 中集中配置一组 UGUI 页面、弹窗与覆盖层预制体，供 <see cref="MUIService.RegisterCatalog"/> 一行批量注册。
    /// </summary>
    [CreateAssetMenu(menuName = "MFramework/UI Catalog", fileName = "MUICatalog")]
    public sealed class MUICatalog : ScriptableObject
    {
        [SerializeField]
        [Tooltip("拖入继承自 MUIPage、MUIPopup 或 MUIOverlay 的界面预制体。")]
        private List<MUIView> views = new List<MUIView>();

        /// <summary>获取清单中配置的视图预制体列表。</summary>
        public IReadOnlyList<MUIView> Views => views;
    }
}
