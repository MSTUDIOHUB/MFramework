using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MFramework.Editor
{
    /// <summary>
    /// 提供面向初学者的 MFramework 编辑器一键搭建与校验菜单。
    /// </summary>
    internal static class MFrameworkEditorTools
    {
        private const string CreateUIRootHierarchyMenu = "GameObject/UI/MFramework UI Root";
        private const string CreateUIRootToolsMenu = "Tools/MFramework/创建标准 UI Root (Canvas + 三层结构)";
        private const string CreateBootstrapToolsMenu = "Tools/MFramework/创建场景入口节点 (Bootstrap Host)";
        private const string ValidateConfigsMenu = "Tools/MFramework/校验项目中所有 MConfig 配置资产";

        [MenuItem(CreateUIRootHierarchyMenu, false, 10)]
        private static void CreateUIRootFromGameObjectMenu(MenuCommand menuCommand)
        {
            GameObject root = CreateStandardUIRoot(menuCommand?.context as GameObject);
            Selection.activeGameObject = root;
        }

        [MenuItem(CreateUIRootToolsMenu, false, 100)]
        private static void CreateUIRootFromToolsMenu()
        {
            GameObject root = CreateStandardUIRoot(null);
            Selection.activeGameObject = root;
        }

        [MenuItem(CreateBootstrapToolsMenu, false, 101)]
        private static void CreateBootstrapHost()
        {
            var root = new GameObject("MFrameworkBootstrap");
            Undo.RegisterCreatedObjectUndo(root, "Create MFramework Bootstrap Host");

            var audioHost = new GameObject("AudioHost");
            audioHost.transform.SetParent(root.transform, false);

            var poolHost = new GameObject("PoolInactiveRoot");
            poolHost.transform.SetParent(root.transform, false);

            CreateStandardUIRoot(root);
            Selection.activeGameObject = root;
            Debug.Log("已创建 MFrameworkBootstrap 节点（含 AudioHost、PoolInactiveRoot 与标准 UIRoot）。请将继承自 MGameEntry 的入口脚本挂载到 MFrameworkBootstrap 上。", root);
        }

        [MenuItem(ValidateConfigsMenu, false, 200)]
        private static void ValidateAllProjectConfigs()
        {
            string[] guids = AssetDatabase.FindAssets("t:MConfigAsset");
            if (guids == null || guids.Length == 0)
            {
                Debug.Log("MFramework 配置检查：当前项目中尚未创建任何 MConfigAsset 配置资产。");
                return;
            }

            var configs = new MConfig();
            var assetLookup = new Dictionary<(Type, string), MConfigAsset>();
            int loadedCount = 0;
            int registrationErrors = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                MConfigAsset asset = AssetDatabase.LoadAssetAtPath<MConfigAsset>(path);
                if (asset == null)
                {
                    continue;
                }

                loadedCount++;
                try
                {
                    configs.RegisterByRuntimeType(asset);
                    assetLookup[(asset.GetType(), asset.Id)] = asset;
                }
                catch (Exception exception)
                {
                    registrationErrors++;
                    Debug.LogError($"[MFramework 配置注册失败] {path}: {exception.Message}", asset);
                }
            }

            IReadOnlyList<MConfigValidationError> validationErrors = configs.ValidateAll();
            for (int i = 0; i < validationErrors.Count; i++)
            {
                MConfigValidationError error = validationErrors[i];
                assetLookup.TryGetValue((error.ConfigType, error.ConfigId), out MConfigAsset sourceAsset);
                Debug.LogError($"[MFramework 配置校验未通过] {error}", sourceAsset);
            }

            int totalErrors = registrationErrors + validationErrors.Count;
            if (totalErrors == 0)
            {
                Debug.Log($"MFramework 配置校验全部通过：共检查 {loadedCount} 个配置资产，0 项错误。");
            }
            else
            {
                Debug.LogWarning($"MFramework 配置校验结束：共检查 {loadedCount} 个配置资产，发现 {totalErrors} 项问题（点击上方红色日志可直接定位资产）。");
            }
        }

        private static GameObject CreateStandardUIRoot(GameObject parentContext)
        {
            var rootObject = new GameObject("UIRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MUIRoot));
            Undo.RegisterCreatedObjectUndo(rootObject, "Create MFramework UI Root");

            if (parentContext != null)
            {
                GameObjectUtility.SetParentAndAlign(rootObject, parentContext);
            }

            Canvas canvas = rootObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform pageLayer = CreateStretchLayer("PageLayer", rootObject.transform);
            RectTransform popupLayer = CreateStretchLayer("PopupLayer", rootObject.transform);
            RectTransform overlayLayer = CreateStretchLayer("OverlayLayer", rootObject.transform);

            MUIRoot uiRoot = rootObject.GetComponent<MUIRoot>();
            var serializedRoot = new SerializedObject(uiRoot);
            serializedRoot.FindProperty("pageLayer").objectReferenceValue = pageLayer;
            serializedRoot.FindProperty("popupLayer").objectReferenceValue = popupLayer;
            serializedRoot.FindProperty("overlayLayer").objectReferenceValue = overlayLayer;
            serializedRoot.ApplyModifiedPropertiesWithoutUndo();

            EnsureEventSystemExists();
            return rootObject;
        }

        private static RectTransform CreateStretchLayer(string name, Transform parent)
        {
            var layerObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = layerObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            return rect;
        }

        private static void EnsureEventSystemExists()
        {
#if UNITY_2023_1_OR_NEWER
            EventSystem existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
#else
            EventSystem existing = UnityEngine.Object.FindObjectOfType<EventSystem>();
#endif
            if (existing != null)
            {
                return;
            }

            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            Undo.RegisterCreatedObjectUndo(eventSystemObject, "Create EventSystem");

#if !ENABLE_LEGACY_INPUT_MANAGER
            Type newInputModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputModule != null)
            {
                eventSystemObject.AddComponent(newInputModule);
                return;
            }
#endif
            eventSystemObject.AddComponent<StandaloneInputModule>();
        }
    }
}
