using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MFramework
{
    /// <summary>
    /// 使用 Unity 原生 <see cref="SceneManager"/>（Build Settings 场景名或场景索引）实现的零配置 <see cref="MSceneFlow"/> 后端。
    /// </summary>
    /// <remarks>
    /// 适合尚未配置 Addressables 的初学者或中小型项目：只需把 Bootstrap 场景与内容场景加入 Unity 的
    /// <c>File &gt; Build Settings</c>，即可使用 <c>MSceneFlow.CreateForBuildScenes()</c> 执行分阶段 Additive 场景切换。
    /// </remarks>
    public sealed class MUnitySceneFlowBackend : IMSceneFlowBackend
    {
        private readonly Scene _bootstrapScene;

        /// <summary>创建原生 SceneManager 场景后端，并记录当前 Active Scene 作为优先 Bootstrap 场景。</summary>
        public MUnitySceneFlowBackend()
        {
            _bootstrapScene = SceneManager.GetActiveScene();
        }

        /// <inheritdoc />
        public IMSceneFlowLoadOperation LoadAsync(object key, int priority)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            AsyncOperation operation;
            if (key is string sceneName)
            {
                if (string.IsNullOrWhiteSpace(sceneName))
                {
                    throw new ArgumentException("场景名称不能为空或纯空白字符。", nameof(key));
                }

                operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }
            else if (key is int buildIndex)
            {
                if (buildIndex < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(key), "Build Settings 场景索引不能为负数。");
                }

                operation = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Additive);
            }
            else
            {
                throw new ArgumentException(
                    "MUnitySceneFlowBackend 仅接受非空场景名（string）或非负 Build Settings 索引（int）作为目标键。",
                    nameof(key));
            }

            if (operation == null)
            {
                return new FailedUnitySceneLoadOperation(
                    new InvalidOperationException(
                        $"Unity SceneManager 未能启动场景 '{key}' 的加载，请确认该场景已添加到 File > Build Settings。"));
            }

            operation.priority = priority;
            operation.allowSceneActivation = false;
            Scene pendingScene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            return new UnitySceneLoadOperation(key, pendingScene, operation);
        }

        /// <inheritdoc />
        public IMSceneFlowOperation ActivateAsync(IMSceneFlowScene scene)
        {
            MUnitySceneLease lease = RequireLease(scene);
            return lease.BeginActivation();
        }

        /// <inheritdoc />
        public IMSceneFlowOperation UnloadAsync(IMSceneFlowScene scene)
        {
            MUnitySceneLease lease = RequireLease(scene);
            EnsureAnotherSceneIsActive(lease.Scene);
            return lease.BeginUnload();
        }

        /// <inheritdoc />
        public void SetActiveScene(IMSceneFlowScene scene)
        {
            if (scene == null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            Scene unityScene = scene.Scene;
            if (!unityScene.IsValid() || !unityScene.isLoaded)
            {
                throw new InvalidOperationException("只有有效且已激活的场景才能设为 Unity Active Scene。");
            }

            if (!SceneManager.SetActiveScene(unityScene))
            {
                throw new InvalidOperationException("Unity 拒绝将该目标场景设为 Active Scene。");
            }
        }

        private static MUnitySceneLease RequireLease(IMSceneFlowScene scene)
        {
            if (scene == null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (scene is MUnitySceneLease lease)
            {
                return lease;
            }

            throw new ArgumentException(
                "MUnitySceneFlowBackend 只能操作由其自身创建的 MUnitySceneLease 场景实例。",
                nameof(scene));
        }

        private void EnsureAnotherSceneIsActive(Scene sceneToUnload)
        {
            if (SceneManager.GetActiveScene() != sceneToUnload)
            {
                return;
            }

            if (_bootstrapScene.IsValid()
                && _bootstrapScene.isLoaded
                && _bootstrapScene != sceneToUnload)
            {
                if (!SceneManager.SetActiveScene(_bootstrapScene))
                {
                    throw new InvalidOperationException(
                        "在卸载内容场景前，Unity 拒绝将 Bootstrap 场景切换为 Active Scene。");
                }

                return;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene candidate = SceneManager.GetSceneAt(i);
                if (candidate.IsValid() && candidate.isLoaded && candidate != sceneToUnload)
                {
                    if (!SceneManager.SetActiveScene(candidate))
                    {
                        throw new InvalidOperationException(
                            "在卸载内容场景前，Unity 拒绝将其他已加载场景切换为 Active Scene。");
                    }

                    return;
                }
            }
        }

        private sealed class FailedUnitySceneLoadOperation : IMSceneFlowLoadOperation
        {
            public FailedUnitySceneLoadOperation(Exception failure)
            {
                Failure = failure;
            }

            public bool IsDone => true;

            public float Progress => 0f;

            public Exception Failure { get; }

            public IMSceneFlowScene TakeScene()
            {
                throw new InvalidOperationException("失败的场景加载操作不持有有效场景。");
            }

            public void Dispose()
            {
            }
        }

        private sealed class UnitySceneLoadOperation : IMSceneFlowLoadOperation
        {
            private readonly object _key;
            private readonly Scene _scene;
            private AsyncOperation _operation;
            private bool _taken;
            private bool _abandoned;

            public UnitySceneLoadOperation(object key, Scene scene, AsyncOperation operation)
            {
                _key = key;
                _scene = scene;
                _operation = operation;
            }

            public bool IsDone => _abandoned
                || _operation == null
                || _operation.isDone
                || _operation.progress >= 0.9f;

            public float Progress => _operation == null
                ? 1f
                : Mathf.Clamp01(_operation.progress / 0.9f);

            public Exception Failure => null;

            public IMSceneFlowScene TakeScene()
            {
                if (_abandoned || _operation == null)
                {
                    throw new InvalidOperationException("该场景加载操作已被释放。");
                }

                if (_taken)
                {
                    throw new InvalidOperationException("场景所有权已被转移，不能重复调用 TakeScene。");
                }

                _taken = true;
                AsyncOperation op = _operation;
                _operation = null;
                return new MUnitySceneLease(_key, _scene, op);
            }

            public void Dispose()
            {
                if (_taken || _abandoned || _operation == null)
                {
                    _operation = null;
                    return;
                }

                _abandoned = true;
                AsyncOperation op = _operation;
                _operation = null;
                Scene abandonedScene = _scene;

                // Unity 无法直接卸载 allowSceneActivation = false 的半加载场景；必须先放行激活再立即卸载。
                op.allowSceneActivation = true;
                if (op.isDone)
                {
                    UnloadAbandonedScene(abandonedScene);
                }
                else
                {
                    op.completed += _ => UnloadAbandonedScene(abandonedScene);
                }
            }

            private static void UnloadAbandonedScene(Scene scene)
            {
                if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                {
                    SceneManager.UnloadSceneAsync(scene);
                }
            }
        }
    }

    /// <summary>表示由 <see cref="MUnitySceneFlowBackend"/> 加载并管理的 Additive 场景租约。</summary>
    public sealed class MUnitySceneLease : IMSceneFlowScene
    {
        private readonly object _key;
        private readonly Scene _scene;
        private AsyncOperation _loadOperation;
        private bool _isUnloadRequested;

        internal MUnitySceneLease(object key, Scene scene, AsyncOperation loadOperation)
        {
            _key = key;
            _scene = scene;
            _loadOperation = loadOperation;
        }

        /// <summary>获取加载此场景使用的场景名或索引键。</summary>
        public object Key => _key;

        /// <inheritdoc />
        public Scene Scene => _scene;

        /// <inheritdoc />
        public bool IsReleased { get; private set; }

        /// <inheritdoc />
        public void Dispose()
        {
            if (IsReleased || _isUnloadRequested)
            {
                return;
            }

            BeginUnload();
        }

        internal IMSceneFlowOperation BeginActivation()
        {
            if (IsReleased || _isUnloadRequested)
            {
                throw new InvalidOperationException("场景已请求卸载或已释放，不能再次激活。");
            }

            if (_loadOperation != null)
            {
                _loadOperation.allowSceneActivation = true;
            }

            return new ActivationOperation(this, _loadOperation);
        }

        internal IMSceneFlowOperation BeginUnload()
        {
            if (IsReleased)
            {
                return new CompletedOperation();
            }

            _isUnloadRequested = true;
            if (_loadOperation != null && !_loadOperation.isDone)
            {
                _loadOperation.allowSceneActivation = true;
                return new DeferredUnloadOperation(this, _loadOperation);
            }

            return StartSceneUnload();
        }

        private IMSceneFlowOperation StartSceneUnload()
        {
            if (!_scene.IsValid() || !_scene.isLoaded)
            {
                _isUnloadRequested = false;
                IsReleased = true;
                return new CompletedOperation();
            }

            if (SceneManager.sceneCount <= 1)
            {
                _isUnloadRequested = false;
                return new FailedOperation(new InvalidOperationException(
                    "MFramework 拒绝卸载最后一个已加载的 Unity 场景，请保持常驻 Bootstrap 场景处于已加载状态。"));
            }

            AsyncOperation unloadOperation = SceneManager.UnloadSceneAsync(_scene);
            if (unloadOperation == null)
            {
                _isUnloadRequested = false;
                return new FailedOperation(new InvalidOperationException(
                    $"Unity SceneManager 拒绝卸载场景 '{_key}'。"));
            }

            return new UnloadOperation(this, unloadOperation);
        }

        private void CompleteUnload(bool succeeded)
        {
            _isUnloadRequested = false;
            if (succeeded)
            {
                IsReleased = true;
                _loadOperation = null;
            }
        }

        private sealed class CompletedOperation : IMSceneFlowOperation
        {
            public bool IsDone => true;
            public float Progress => 1f;
            public Exception Failure => null;
            public void Dispose() { }
        }

        private sealed class FailedOperation : IMSceneFlowOperation
        {
            public FailedOperation(Exception failure) => Failure = failure;
            public bool IsDone => true;
            public float Progress => 0f;
            public Exception Failure { get; }
            public void Dispose() { }
        }

        private sealed class ActivationOperation : IMSceneFlowOperation
        {
            private readonly MUnitySceneLease _lease;
            private AsyncOperation _operation;

            public ActivationOperation(MUnitySceneLease lease, AsyncOperation operation)
            {
                _lease = lease;
                _operation = operation;
            }

            public bool IsDone => _operation == null || _operation.isDone;

            public float Progress => _operation == null ? 1f : Mathf.Clamp01(_operation.progress);

            public Exception Failure => IsDone && !_lease.Scene.isLoaded
                ? new InvalidOperationException("Unity 场景激活操作已完成，但该场景仍未处于已加载状态。")
                : null;

            public void Dispose()
            {
                _operation = null;
            }
        }

        private sealed class UnloadOperation : IMSceneFlowOperation
        {
            private readonly MUnitySceneLease _lease;
            private readonly AsyncOperation _operation;
            private Exception _failure;
            private bool _finished;

            public UnloadOperation(MUnitySceneLease lease, AsyncOperation operation)
            {
                _lease = lease;
                _operation = operation;
                if (_operation.isDone)
                {
                    FinalizeUnload();
                }
                else
                {
                    _operation.completed += OnCompleted;
                }
            }

            public bool IsDone => _finished;

            public float Progress => _finished ? (_failure == null ? 1f : 0f) : Mathf.Clamp01(_operation.progress);

            public Exception Failure => _failure;

            public void Dispose()
            {
            }

            private void OnCompleted(AsyncOperation op)
            {
                op.completed -= OnCompleted;
                FinalizeUnload();
            }

            private void FinalizeUnload()
            {
                if (_finished)
                {
                    return;
                }

                _finished = true;
                bool stillLoaded = _lease.Scene.IsValid() && _lease.Scene.isLoaded;
                if (stillLoaded)
                {
                    _failure = new InvalidOperationException("Unity 场景卸载操作已结束，但该场景仍处于已加载状态。");
                    _lease.CompleteUnload(false);
                }
                else
                {
                    _lease.CompleteUnload(true);
                }
            }
        }

        private sealed class DeferredUnloadOperation : IMSceneFlowOperation
        {
            private readonly MUnitySceneLease _lease;
            private IMSceneFlowOperation _innerUnload;

            public DeferredUnloadOperation(MUnitySceneLease lease, AsyncOperation activationOperation)
            {
                _lease = lease;
                activationOperation.completed += OnActivated;
            }

            public bool IsDone => _innerUnload != null && _innerUnload.IsDone;

            public float Progress => _innerUnload == null ? 0.25f : 0.5f + _innerUnload.Progress * 0.5f;

            public Exception Failure => _innerUnload?.Failure;

            public void Dispose()
            {
                _innerUnload?.Dispose();
            }

            private void OnActivated(AsyncOperation op)
            {
                op.completed -= OnActivated;
                _innerUnload = _lease.StartSceneUnload();
            }
        }
    }
}
