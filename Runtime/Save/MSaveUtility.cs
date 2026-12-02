using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MFramework
{
    /// <summary>
    /// 为 Unity 独立游戏提供一行创建本地 JSON 存档或小游戏/平台键值存档的静态工厂。
    /// </summary>
    public static class MSave
    {
        /// <summary>
        /// 使用 <see cref="Application.persistentDataPath"/> 下的目录与 <see cref="MJsonUtilitySaveSerializer{T}"/> 一行创建本地文件快照存档服务。
        /// </summary>
        /// <typeparam name="T">带 <see cref="SerializableAttribute"/> 标记的普通快照数据类。</typeparam>
        /// <param name="schemaVersion">当前业务结构版本，默认 1。</param>
        /// <param name="subDirectory">相对于 <see cref="Application.persistentDataPath"/> 的子目录名称，默认 "Saves"。</param>
        /// <param name="validate">可选的保存前/读取后业务数据校验回调。</param>
        /// <param name="contentVersion">可选内容版本标识。</param>
        /// <param name="migrations">可选旧版本迁移步骤。</param>
        /// <returns>配置完成的 <see cref="MSave{T}"/> 服务实例。</returns>
        public static MSave<T> CreateJson<T>(
            int schemaVersion = 1,
            string subDirectory = "Saves",
            Action<T> validate = null,
            string contentVersion = "",
            IEnumerable<IMSaveMigration> migrations = null)
            where T : class
        {
            string root = string.IsNullOrWhiteSpace(subDirectory)
                ? Application.persistentDataPath
                : Path.Combine(Application.persistentDataPath, subDirectory);
            return new MSave<T>(
                new MFileSaveStorage(root),
                new MJsonUtilitySaveSerializer<T>(validate),
                schemaVersion,
                contentVersion,
                migrations);
        }

        /// <summary>
        /// 使用 <see cref="MPlatformService"/>（或编辑器 <see cref="PlayerPrefs"/>）创建兼容 WebGL 与微信小游戏等无文件系统环境的完整快照存档服务。
        /// </summary>
        /// <typeparam name="T">带 <see cref="SerializableAttribute"/> 标记的普通快照数据类。</typeparam>
        /// <param name="platform">已初始化的平台桥接服务；传 null 时默认使用 <see cref="MEditorPlatformBridge"/>（基于 PlayerPrefs）。</param>
        /// <param name="schemaVersion">当前业务结构版本，默认 1。</param>
        /// <param name="keyPrefix">平台键值存储使用的前缀，默认 "msave."。</param>
        /// <param name="validate">可选的保存前/读取后业务数据校验回调。</param>
        /// <param name="contentVersion">可选内容版本标识。</param>
        /// <param name="migrations">可选旧版本迁移步骤。</param>
        /// <returns>配置完成的 <see cref="MSave{T}"/> 服务实例。</returns>
        public static MSave<T> CreatePlatformJson<T>(
            MPlatformService platform = null,
            int schemaVersion = 1,
            string keyPrefix = "msave.",
            Action<T> validate = null,
            string contentVersion = "",
            IEnumerable<IMSaveMigration> migrations = null)
            where T : class
        {
            IMSaveStorage storage = platform != null
                ? new MPlatformSaveStorage(platform, keyPrefix)
                : new MPlatformSaveStorage(CreateInitializedEditorPlatform(), keyPrefix);
            return new MSave<T>(
                storage,
                new MJsonUtilitySaveSerializer<T>(validate),
                schemaVersion,
                contentVersion,
                migrations);
        }

        private static MPlatformService CreateInitializedEditorPlatform()
        {
            var service = new MPlatformService(new MEditorPlatformBridge());
            service.Initialize(_ => { });
            return service;
        }
    }

    /// <summary>
    /// 基于 <see cref="MPlatformService"/> 字符串键值存储的完整快照后端（适用于微信小游戏、WebGL 或轻量 PlayerPrefs 环境）。
    /// </summary>
    /// <remarks>
    /// 快照信封以 Base64 字符串形式保存在平台键值存储中，完整保留 SHA-256 校验、版本迁移与主备双槽位恢复能力。
    /// </remarks>
    public sealed class MPlatformSaveStorage : IMSaveStorage
    {
        private static readonly object GlobalSyncRoot = new object();
        private readonly IMPlatformBridge _bridge;
        private readonly string _keyPrefix;
        private readonly int _maximumSnapshotBytes;

        /// <summary>使用 <see cref="MPlatformService"/> 创建平台键值存档后端。</summary>
        /// <param name="platform">平台服务实例，不能为 null。</param>
        /// <param name="keyPrefix">存储键前缀，不能为空或纯空白。</param>
        /// <param name="maximumSnapshotBytes">单个快照最大字节上限，默认 1 MiB，至少 80 字节。</param>
        public MPlatformSaveStorage(
            MPlatformService platform,
            string keyPrefix = "msave.",
            int maximumSnapshotBytes = 1024 * 1024)
            : this(platform != null ? platform.Bridge : throw new ArgumentNullException(nameof(platform)), keyPrefix, maximumSnapshotBytes)
        {
        }

        /// <summary>使用 <see cref="IMPlatformBridge"/> 创建平台键值存档后端。</summary>
        /// <param name="bridge">负责读写字符串的平台桥接，不能为 null。</param>
        /// <param name="keyPrefix">存储键前缀，不能为空或纯空白。</param>
        /// <param name="maximumSnapshotBytes">单个快照最大字节上限，默认 1 MiB，至少 80 字节。</param>
        public MPlatformSaveStorage(
            IMPlatformBridge bridge,
            string keyPrefix = "msave.",
            int maximumSnapshotBytes = 1024 * 1024)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            if (string.IsNullOrWhiteSpace(keyPrefix))
            {
                throw new ArgumentException("平台存档键前缀不能为空或纯空白字符。", nameof(keyPrefix));
            }

            if (maximumSnapshotBytes < 80)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumSnapshotBytes), "单快照最大字节数不能小于 80 字节。");
            }

            _keyPrefix = keyPrefix;
            _maximumSnapshotBytes = maximumSnapshotBytes;
        }

        /// <inheritdoc />
        public object GetSynchronizationRoot(string slot)
        {
            return GlobalSyncRoot;
        }

        /// <inheritdoc />
        public bool Exists(string slot, MSaveSource source)
        {
            EnsureBridgeReady();
            try
            {
                string raw = _bridge.LoadString(GetKey(slot, source), string.Empty);
                return !string.IsNullOrEmpty(raw);
            }
            catch (Exception exception)
            {
                throw new MSaveStorageException(MSaveStatus.IoFailure, "检查平台存储中的存档状态失败。", exception);
            }
        }

        /// <inheritdoc />
        public byte[] Read(string slot, MSaveSource source)
        {
            EnsureBridgeReady();
            string raw;
            try
            {
                raw = _bridge.LoadString(GetKey(slot, source), string.Empty);
            }
            catch (Exception exception)
            {
                throw new MSaveStorageException(MSaveStatus.IoFailure, "从平台存储读取存档快照失败。", exception);
            }

            if (string.IsNullOrEmpty(raw))
            {
                return null;
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(raw);
                if (bytes.Length > _maximumSnapshotBytes)
                {
                    throw new IOException("平台存储中的存档快照超过大小上限。");
                }

                return bytes;
            }
            catch (FormatException)
            {
                // 非法 Base64 说明存储内容已损坏；返回非空损坏字节让上层 MSaveEnvelope 统一判定为 Corrupt。
                return new byte[] { 0 };
            }
            catch (Exception exception)
            {
                throw new MSaveStorageException(MSaveStatus.IoFailure, "解析平台存储中的存档快照失败。", exception);
            }
        }

        /// <inheritdoc />
        public void Commit(string slot, byte[] snapshot, bool replaceExisting, bool preservePrevious)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (preservePrevious && !replaceExisting)
            {
                throw new ArgumentException("首次创建主档时不能要求备份不存在的旧主档。", nameof(preservePrevious));
            }

            EnsureBridgeReady();
            if (snapshot.Length > _maximumSnapshotBytes)
            {
                throw new MSaveStorageException(MSaveStatus.IoFailure, "新快照超过平台存储后端配置的大小上限。");
            }

            string mainKey = GetKey(slot, MSaveSource.Main);
            string encoded = Convert.ToBase64String(snapshot);
            bool publishingMain = false;

            try
            {
                string existingMain = _bridge.LoadString(mainKey, string.Empty);
                if (!replaceExisting && !string.IsNullOrEmpty(existingMain))
                {
                    throw new IOException("目标主档已经存在，不能按新建槽位直接写入。");
                }

                if (replaceExisting && preservePrevious && !string.IsNullOrEmpty(existingMain))
                {
                    _bridge.SaveString(GetKey(slot, MSaveSource.Backup), existingMain);
                }

                publishingMain = true;
                _bridge.SaveString(mainKey, encoded);
            }
            catch (Exception exception)
            {
                throw new MSaveStorageException(
                    publishingMain ? MSaveStatus.CommitUnknown : MSaveStatus.IoFailure,
                    publishingMain ? "写入平台主档时发生异常，提交结果未知；请重新读取核对。" : "准备写入平台备份或读取当前状态失败，原主档未受影响。",
                    exception);
            }
        }

        /// <inheritdoc />
        public bool Delete(string slot)
        {
            EnsureBridgeReady();
            string mainKey = GetKey(slot, MSaveSource.Main);
            string backupKey = GetKey(slot, MSaveSource.Backup);
            try
            {
                bool existed = !string.IsNullOrEmpty(_bridge.LoadString(mainKey, string.Empty))
                    || !string.IsNullOrEmpty(_bridge.LoadString(backupKey, string.Empty));

                if (existed)
                {
                    _bridge.SaveString(mainKey, string.Empty);
                    _bridge.SaveString(backupKey, string.Empty);
                }

                return existed;
            }
            catch (Exception exception)
            {
                throw new MSaveStorageException(MSaveStatus.IoFailure, "删除平台存储存档槽位失败。", exception);
            }
        }

        private void EnsureBridgeReady()
        {
            if (!_bridge.IsReady)
            {
                throw new MSaveStorageException(
                    MSaveStatus.IoFailure,
                    "平台桥接尚未完成初始化（IsReady == false），无法读写平台存档。请先调用 Initialize。");
            }
        }

        private string GetKey(string slot, MSaveSource source)
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                throw new ArgumentException("存档槽名不能为空。", nameof(slot));
            }

            if (source != MSaveSource.Main && source != MSaveSource.Backup)
            {
                throw new ArgumentOutOfRangeException(nameof(source));
            }

            return _keyPrefix + slot + (source == MSaveSource.Main ? ".main" : ".bak");
        }
    }
}
