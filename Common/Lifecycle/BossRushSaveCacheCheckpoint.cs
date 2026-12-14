using System;
using System.Collections.Generic;
using ItemStatsSystem.Data;
using Saves;
using UnityEngine;

namespace BossRush
{
    /// <summary>复用官方资产采集对应的缓存键。失败只恢复本槽的 ES3 缓存，避免其他保存写进半笔交易。</summary>
    internal sealed class BossRushSaveCacheCheckpoint
    {
        private readonly int slot = SavesSystem.CurrentSlot;
        private readonly string logPrefix;
        private readonly List<Action> restore = new List<Action>(5);

        internal BossRushSaveCacheCheckpoint(string stateKey, string logPrefix)
            : this(stateKey, logPrefix, true) { }

        // 局内仅发布 Mod 事实时，不能顺带采集或恢复角色和仓库。
        internal BossRushSaveCacheCheckpoint(string stateKey, string logPrefix, bool includeAssets)
        {
            this.logPrefix = logPrefix;
            if (includeAssets)
            {
                Capture<ItemTreeData>("Item/MainCharacterItemData");
                Capture<float>("MainCharacterHealth");
                Capture<InventoryData>("Inventory/PlayerStorage");
                Capture<List<ItemTreeData>>("PlayerStorage_Buffer");
            }
            Capture<string>(stateKey);
        }

        private void Capture<T>(string key)
        {
            bool exists = SavesSystem.KeyExisits(key);
            T value = exists ? SavesSystem.Load<T>(key) : default(T);
            restore.Add(delegate
            {
                if (exists)
                {
                    if (!SavesSystem.KeyExisits(key) || !EqualityComparer<T>.Default.Equals(SavesSystem.Load<T>(key), value))
                        SavesSystem.Save<T>(key, value);
                }
                else if (SavesSystem.KeyExisits(key))
                    ES3.DeleteKey(key, new ES3Settings(SavesSystem.CurrentFilePath, ES3.Location.Cache));
            });
        }

        internal bool Restore()
        {
            if (slot != SavesSystem.CurrentSlot) return true;
            int index = 0;
            while (index < restore.Count)
            {
                try
                {
                    restore[index]();
                    // 一次恢复成功后就丢掉旧快照。其它键重试时保留宿主后来采集的新资产。
                    restore.RemoveAt(index);
                }
                catch (Exception e)
                {
                    index++;
                    Debug.LogWarning(logPrefix + "恢复保存缓存失败：" + e.Message);
                }
            }
            return restore.Count == 0;
        }
    }
}
