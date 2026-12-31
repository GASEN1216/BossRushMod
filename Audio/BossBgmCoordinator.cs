// ============================================================================
// BossBgmCoordinator.cs - Boss 战循环 BGM / 胜利 stinger / 点唱机曲目的统一注册表
// ============================================================================
// 设计目标：**代码一次到位，正式曲目后补零改动**。
//   曲目映射走 Assets/Data/Audio/BgmTracks.json（AGENTS.md 4.8 第 3 层），
//   音频文件放 <modRoot>/Assets/Sounds/BGM/。表缺失或文件缺失一律静默跳过，
//   行为与「没有这套系统」完全一致——这是 M1 的验收口径。
//
// 【为什么用反射调官方 AudioManager】
//   compile_official.bat 没有引用 FMOD DLL，而 PlayCustomBGM 的返回类型是
//   FMOD.Studio.EventInstance?，签名里带不进来。因此只能 MethodInfo.Invoke 并忽略返回值
//   （PostCustomSFX 早有同款先例，见 Audio/BossRushAudioHooks.cs）。
//   BGM 起停是低频事件，不是热路径，反射开销无关紧要；返回值也确实用不到。
//
// 【为什么不用管「恢复原来的 BGM」】
//   竞技场局内**没有官方 BGM 循环**：PlayBGM 的调用方只有主界面、Credits 和基地点唱机；
//   局内环境声走独立的 ambientSource，与 bgmSource 分离。所以 Boss 战结束 StopBGM
//   即完全还原。切场景与玩家死亡另有官方自动 StopBGM 兜底。
//
// 【与龙王既有 dragonking.mp3 的关系】
//   龙王原本走 PostCustomSFX 播一次性音效（不循环、不占 bgmSource）。
//   规则：表里有 DragonKing 条目 → 由本协调器接管为循环 BGM；
//   没有条目 → 维持旧行为。零素材时行为完全不变。
//
// 【场景常驻 BGM（2026-09-26，天空岛）】
//   sceneTracks 是 Boss 曲下面的一层：地图会话 AcquireSceneBgm 后整趟循环；
//   Boss 曲起播时官方 PlayCustomBGM 自己会先 StopBGM，场景曲自然让位；
//   Boss 曲停下（StopBossBgm）时若场景租约仍属于当前场景，就接回场景曲而不是静音。
//   会话结束 ReleaseSceneBgm 停曲；租约按 owner 实例 id 与场景 handle 双重校验，跨局残留自动失效。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace BossRush
{
    /// <summary>Boss 标识常量。改名会让数据表静默失配，等同破坏契约。</summary>
    internal static class BossBgmKeys
    {
        internal const string DragonKing = "DragonKing";
        internal const string DragonDescendant = "DragonDescendant";
        internal const string PhantomWitch = "PhantomWitch";
        internal const string EclipseBloom = "EclipseBloom";
        internal const string StormLord = "StormLord";
        internal const string StormLordLoose = "StormLordLoose";
    }

    /// <summary>场景常驻 BGM 标识常量（BgmTracks.json 的 sceneTracks.sceneKey）。</summary>
    internal static class BossBgmScenes
    {
        internal const string SkyIsland = "SkyIsland";
    }

    /// <summary>stinger 事件常量。</summary>
    internal static class BossBgmEvents
    {
        /// <summary>单个自定义 Boss 被击败。</summary>
        internal const string BossVictory = "BossVictory";

        /// <summary>整局通关（胜利奖励箱流程启动时）。</summary>
        internal const string RunVictory = "RunVictory";
    }

    /// <summary>
    /// Boss BGM 协调器。全静态：一次会话内只有一份播放状态。
    /// 所有入口 no-throw，任何一步失败都退化为「没有音乐」，绝不影响玩法。
    /// </summary>
    internal static class BossBgmCoordinator
    {
        #region 常量

        private const string DataSubDirectory = "Audio";
        private const string DataFileName = "BgmTracks.json";
        private const string SoundRelativeDir = "Assets/Sounds/BGM";
        private const string LogPrefix = "[BossBGM] ";

        #endregion

        #region 状态

        private static bool _tableLoadAttempted;
        private static Dictionary<string, BossBgmTrackEntry> _bossTracks;
        private static Dictionary<string, string> _stingerFiles;
        private static List<BossBgmJukeboxEntry> _jukebox;
        private static Dictionary<string, BossBgmSceneEntry> _sceneTracks;

        /// <summary>场景常驻 BGM 租约：同一时间只有一张图的会话持有。</summary>
        private static string _sceneLeaseKey;
        private static int _sceneLeaseOwnerId;
        private static UnityEngine.Object _sceneLeaseOwner;
        private static int _sceneLeaseSceneHandle;

        /// <summary>当前在放的场景曲标识；null 表示没在放（没有租约，或被 Boss 曲顶掉）。</summary>
        private static string _playingSceneKey;

        /// <summary>当前由本协调器起播的 Boss 标识；null 表示没有在播。</summary>
        private static string _playingBossKey;

        /// <summary>
        /// 起播时所在场景的 handle。用于让播放记账**跨局自愈**：
        /// 玩家中途弃局（Boss 没死、死亡回调没走）时 _playingBossKey 会残留，
        /// 下一局同一个 Boss 会被误判成「已经在放」而永远不起播——表现为战斗静音。
        /// 比对场景 handle 就能识别出这种陈旧状态，且不需要新增任何全局场景订阅。
        /// </summary>
        private static int _playingSceneHandle;

        private sealed class BossBgmOwnerLease
        {
            internal int OwnerId;
            internal UnityEngine.Object Owner;
            internal string BossKey;
            internal long ActivationOrder;
        }

        private static readonly List<BossBgmOwnerLease> _ownerLeases =
            new List<BossBgmOwnerLease>();
        private static long _nextActivationOrder;

        /// <summary>文件存在性缓存（照 SoundFileExistsCached 先例，避免反复打盘）。</summary>
        private static readonly Dictionary<string, bool> _fileExists =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static MethodInfo _playCustomBgmMethod;
        /// <summary>正在放的那一首的官方事件实例（装箱），只用来临时压低。</summary>
        private static object _bgm;
        private static MethodInfo _stopBgmMethod;
        private static bool _audioMethodsResolved;

        #endregion

        #region 数据表

        /// <summary>
        /// 幂等装载数据表。表不存在时留空集合并记一次日志，之后所有查询都返回「无条目」。
        /// </summary>
        private static void EnsureTableLoaded()
        {
            if (_tableLoadAttempted) return;
            _tableLoadAttempted = true;

            _bossTracks = new Dictionary<string, BossBgmTrackEntry>(StringComparer.Ordinal);
            _stingerFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            _jukebox = new List<BossBgmJukeboxEntry>();
            _sceneTracks = new Dictionary<string, BossBgmSceneEntry>(StringComparer.Ordinal);

            try
            {
                string json;
                if (!JsonDataRegistry.TryReadDataFile(DataSubDirectory, DataFileName, out json))
                {
                    // 没有曲目表是完全合法的状态（正式曲目还没做），不喊错
                    ModBehaviour.DevLog(LogPrefix + "未找到曲目表，BGM 功能保持静默");
                    return;
                }

                BossBgmTrackTable table;
                string parseError;
                if (!BossBgmTrackTable.TryParse(json, out table, out parseError))
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 曲目表解析失败: " + parseError);
                    return;
                }

                if (table.bossTracks != null)
                {
                    for (int i = 0; i < table.bossTracks.Length; i++)
                    {
                        BossBgmTrackEntry entry = table.bossTracks[i];
                        if (entry == null) continue;
                        if (string.IsNullOrEmpty(entry.bossKey) || string.IsNullOrEmpty(entry.file)) continue;
                        if (entry.phase != 0)
                        {
                            // 二期阶段切歌的数据不应被 V1 代码当成主曲目播
                            ModBehaviour.DevLog(LogPrefix + "忽略 phase!=0 的条目（阶段切歌是二期功能）: "
                                + entry.bossKey);
                            continue;
                        }
                        _bossTracks[entry.bossKey] = entry;
                    }
                }

                if (table.stingers != null)
                {
                    for (int i = 0; i < table.stingers.Length; i++)
                    {
                        BossBgmStingerEntry entry = table.stingers[i];
                        if (entry == null) continue;
                        if (string.IsNullOrEmpty(entry.eventKey) || string.IsNullOrEmpty(entry.file)) continue;
                        _stingerFiles[entry.eventKey] = entry.file;
                    }
                }

                if (table.jukebox != null)
                {
                    for (int i = 0; i < table.jukebox.Length; i++)
                    {
                        BossBgmJukeboxEntry entry = table.jukebox[i];
                        if (entry == null) continue;
                        if (string.IsNullOrEmpty(entry.musicName) || string.IsNullOrEmpty(entry.file)) continue;
                        _jukebox.Add(entry);
                    }
                }

                if (table.sceneTracks != null)
                {
                    for (int i = 0; i < table.sceneTracks.Length; i++)
                    {
                        BossBgmSceneEntry entry = table.sceneTracks[i];
                        if (entry == null) continue;
                        if (string.IsNullOrEmpty(entry.sceneKey) || string.IsNullOrEmpty(entry.file)) continue;
                        _sceneTracks[entry.sceneKey] = entry;
                    }
                }

                ModBehaviour.DevLog(LogPrefix + "曲目表已装载: boss=" + _bossTracks.Count
                    + ", stinger=" + _stingerFiles.Count + ", jukebox=" + _jukebox.Count
                    + ", scene=" + _sceneTracks.Count);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 曲目表装载异常: " + e.Message);
            }
        }

        #endregion

        #region 查询

        /// <summary>
        /// 该 Boss 是否配了循环 BGM **且文件确实存在**。
        /// 调用方据此决定是否接管既有播放逻辑（龙王旧路径就靠它判断）。
        /// </summary>
        internal static bool HasBossTrack(string bossKey)
        {
            try
            {
                EnsureTableLoaded();
                if (string.IsNullOrEmpty(bossKey)) return false;

                BossBgmTrackEntry entry;
                if (!_bossTracks.TryGetValue(bossKey, out entry)) return false;
                return FileExists(ResolveSoundPath(entry.file));
            }
            catch (Exception)
            {
                return false;
            }
        }

        // 未装、换槽中或故事未就绪时跳过万间条目，保留已装的其他地图曲目。
        private static bool MyriadTrackUnlocked(string file)
        {
            try
            {
                if (!MyriadRaidScene.Enabled || !BossRushPacks.IsOn(BossRushPackIds.Myriad)) return false;
                var story = MyriadRuntimeModule.Persistence?.Load();
                return story != null && MyriadRules.Jukebox(file, story.EndingMask != 0, NpcQuestRuntimeModule.Finished(590407));
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[Myriad] jukebox " + ex);
                return false;
            }
        }

        /// <summary>点唱机曲目快照（后山 JukeboxTrackInjector 消费）。永不返回 null。</summary>
        internal static IList<BossBgmJukeboxEntry> GetJukeboxTracks()
        {
            try
            {
                EnsureTableLoaded();
                List<BossBgmJukeboxEntry> result = new List<BossBgmJukeboxEntry>();
                for (int i = 0; i < _jukebox.Count; i++)
                {
                    BossBgmJukeboxEntry entry = _jukebox[i];
                    if (entry == null) continue;
                    if (entry.file.StartsWith("Moonwatch/", StringComparison.Ordinal)
                        && (!MoonwatchRaidScene.Enabled || MoonwatchRuntimeModule.Visits?.Delivered != true)) continue;
                    if (entry.file.StartsWith("Myriad/", StringComparison.Ordinal) && !MyriadTrackUnlocked(entry.file)) continue;
                    if (!FileExists(ResolveSoundPath(entry.file))) continue;
                    result.Add(entry);
                }
                return result;
            }
            catch (Exception)
            {
                return new List<BossBgmJukeboxEntry>();
            }
        }

        /// <summary>音频文件的绝对路径。曲目名为空或拿不到 mod 路径时返回 null。</summary>
        internal static string ResolveSoundPath(string fileName)
        {
            try
            {
                if (string.IsNullOrEmpty(fileName)) return null;
                return BossRushPacks.AssetPath(
                    (fileName.StartsWith("Moonwatch/", StringComparison.Ordinal) ||
                     fileName.StartsWith("Myriad/Music/", StringComparison.Ordinal) ? "Assets/Sounds" : SoundRelativeDir)
                        .Replace('/', Path.DirectorySeparatorChar),
                    fileName.Replace('/', Path.DirectorySeparatorChar));
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion

        // 空间曲与可切换声部同样使用曲目表。只查询，不申请租约、不截断当前 BGM。
        internal static string ScoreFile(string key, bool layer = false)
        {
            EnsureTableLoaded();
            if (string.IsNullOrEmpty(key)) return null;
            BossBgmTrackEntry boss;
            if (_bossTracks.TryGetValue(key, out boss)) return ResolveSoundPath(layer ? boss.layer : boss.file);
            if (layer) return null;
            BossBgmSceneEntry scene;
            if (_sceneTracks.TryGetValue(key, out scene)) return ResolveSoundPath(scene.file);
            string name;
            return _stingerFiles.TryGetValue(key, out name) ? ResolveSoundPath(name) : null;
        }

        // 同一首曲子被更高优先级的租约抢占后可能重播，附加声部须跟随实际播放的那一次。
        internal static object BossEvent(string bossKey)
        {
            return _playingBossKey == bossKey && IsPlaybackFromCurrentScene() ? _bgm : null;
        }

        #region 播放

        /// <summary>
        /// 起播某 Boss 的循环 BGM。幂等：同一个 Boss 重复调用不会重启曲子。
        /// 无条目/无文件/官方 API 不可用时返回 false，调用方据此走旧逻辑或什么都不做。
        /// </summary>
        internal static bool PlayBossBgm(string bossKey)
        {
            try
            {
                EnsureTableLoaded();
                if (string.IsNullOrEmpty(bossKey)) return false;

                BossBgmTrackEntry entry;
                if (!_bossTracks.TryGetValue(bossKey, out entry)) return false;

                string path = ResolveSoundPath(entry.file);
                if (!FileExists(path)) return false;

                // 已经在放同一首：不重启，否则多阶段 Boss 每次阶段回调都会把曲子掐回开头。
                // 但只有在同一个场景里才算数——跨局的残留记账要当作没在放（见 _playingSceneHandle）。
                if (string.Equals(_playingBossKey, bossKey, StringComparison.Ordinal)
                    && IsPlaybackFromCurrentScene())
                {
                    return true;
                }

                if (!InvokePlayCustomBgm(path, entry.loop)) return false;

                // 官方 PlayCustomBGM 先 StopBGM：场景曲此刻已被顶掉，Boss 曲停下时再接回
                _playingSceneKey = null;
                _playingBossKey = bossKey;
                _playingSceneHandle = GetActiveSceneHandle();
                ModBehaviour.DevLog(LogPrefix + "起播 Boss BGM: " + bossKey);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 起播失败 " + bossKey + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 为一个具体 Boss 获取 BGM 租约。同一 owner 重复调用幂等；同 key 多 owner
        /// 会共享曲目，最后一个 owner 释放之前不会停。
        /// </summary>
        internal static bool AcquireBossBgm(string bossKey, UnityEngine.Object owner)
        {
            if (owner == null || !HasBossTrack(bossKey)) return false;
            try
            {
                EnsureOwnerLeasesForCurrentScene();
                int ownerId = owner.GetInstanceID();
                for (int i = 0; i < _ownerLeases.Count; i++)
                {
                    BossBgmOwnerLease existing = _ownerLeases[i];
                    if (existing.OwnerId == ownerId)
                    {
                        return string.Equals(existing.BossKey, bossKey, StringComparison.Ordinal);
                    }
                }

                BossBgmOwnerLease lease = new BossBgmOwnerLease();
                lease.OwnerId = ownerId;
                lease.Owner = owner;
                lease.BossKey = bossKey;
                lease.ActivationOrder = ++_nextActivationOrder;
                _ownerLeases.Add(lease);

                if (string.Equals(_playingBossKey, bossKey, StringComparison.Ordinal)
                    && IsPlaybackFromCurrentScene()) return true;
                if (PlayBossBgm(bossKey)) return true;

                _ownerLeases.Remove(lease);
                return false;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] owner BGM 获取失败: " + e.Message);
                return false;
            }
        }

        internal static void ReleaseBossBgm(string bossKey, UnityEngine.Object owner)
        {
            if (owner == null) return;
            try
            {
                EnsureOwnerLeasesForCurrentScene();
                int ownerId = owner.GetInstanceID();
                for (int i = _ownerLeases.Count - 1; i >= 0; i--)
                {
                    BossBgmOwnerLease lease = _ownerLeases[i];
                    if (lease.OwnerId == ownerId
                        && string.Equals(lease.BossKey, bossKey, StringComparison.Ordinal))
                    {
                        _ownerLeases.RemoveAt(i);
                    }
                }

                if (!string.Equals(_playingBossKey, bossKey, StringComparison.Ordinal)) return;
                if (HasLiveLeaseForKey(bossKey)) return;

                BossBgmOwnerLease resume = GetMostRecentLiveLease();
                if (resume != null)
                {
                    PlayBossBgm(resume.BossKey);
                }
                else
                {
                    StopBossBgm(bossKey);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] owner BGM 释放失败: " + e.Message);
            }
        }

        private static void EnsureOwnerLeasesForCurrentScene()
        {
            int current = GetActiveSceneHandle();
            if (_playingSceneHandle != 0 && current != 0 && _playingSceneHandle != current)
            {
                _ownerLeases.Clear();
                _playingBossKey = null;
                _playingSceneHandle = 0;
            }
            for (int i = _ownerLeases.Count - 1; i >= 0; i--)
            {
                if (_ownerLeases[i].Owner == null) _ownerLeases.RemoveAt(i);
            }
        }

        private static bool HasLiveLeaseForKey(string bossKey)
        {
            for (int i = 0; i < _ownerLeases.Count; i++)
                if (string.Equals(_ownerLeases[i].BossKey, bossKey, StringComparison.Ordinal)) return true;
            return false;
        }

        private static BossBgmOwnerLease GetMostRecentLiveLease()
        {
            BossBgmOwnerLease best = null;
            for (int i = 0; i < _ownerLeases.Count; i++)
            {
                BossBgmOwnerLease lease = _ownerLeases[i];
                if (best == null || lease.ActivationOrder > best.ActivationOrder) best = lease;
            }
            return best;
        }

        internal static int ActiveOwnerLeaseCount { get { EnsureOwnerLeasesForCurrentScene(); return _ownerLeases.Count; } }
        internal static string PlayingBossKey { get { return _playingBossKey; } }

        /// <summary>
        /// 停止本协调器起播的 BGM。
        /// bossKey 非空时只在「当前在放的正是它」时才停——避免 A Boss 的死亡回调
        /// 掐掉 B Boss 刚起播的曲子（多 Boss 波次里这是常态）。
        /// </summary>
        internal static void StopBossBgm(string bossKey = null)
        {
            try
            {
                if (_playingBossKey == null) return;
                if (!string.IsNullOrEmpty(bossKey)
                    && !string.Equals(_playingBossKey, bossKey, StringComparison.Ordinal))
                {
                    return;
                }

                // 记账来自上一局（玩家弃局后场景已换）：官方切场景时已经 StopBGM 过了，
                // 这里只清记账，不要再去停当前场景里可能正在放的别的东西。
                if (!IsPlaybackFromCurrentScene())
                {
                    _playingBossKey = null;
                    return;
                }

                string stopped = _playingBossKey;
                _playingBossKey = null;
                // 这张图有场景常驻曲：接回它（PlayCustomBGM 自带 StopBGM），否则才静音
                if (!TryResumeSceneBgm()) InvokeStopBgm();
                ModBehaviour.DevLog(LogPrefix + "停止 Boss BGM: " + stopped);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 停止失败: " + e.Message);
                _playingBossKey = null;
            }
        }

        #region 场景常驻 BGM

        /// <summary>该场景是否配了常驻曲**且文件确实存在**。</summary>
        internal static bool HasSceneTrack(string sceneKey)
        {
            try
            {
                EnsureTableLoaded();
                if (string.IsNullOrEmpty(sceneKey)) return false;
                BossBgmSceneEntry entry;
                if (!_sceneTracks.TryGetValue(sceneKey, out entry)) return false;
                return FileExists(ResolveSoundPath(entry.file));
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 地图会话开始时获取场景常驻 BGM 租约并起播（Boss 曲在放时先不抢，等它停下再接回）。
        /// 同一 owner 重复调用幂等；无条目/无文件/官方 API 不可用时返回 false，什么也不做。
        /// </summary>
        internal static bool AcquireSceneBgm(string sceneKey, UnityEngine.Object owner)
        {
            if (owner == null || !HasSceneTrack(sceneKey)) return false;
            try
            {
                int ownerId = owner.GetInstanceID();
                if (_sceneLeaseOwnerId == ownerId && string.Equals(_sceneLeaseKey, sceneKey, StringComparison.Ordinal)
                    && string.Equals(_playingSceneKey, sceneKey, StringComparison.Ordinal)) return true;

                _sceneLeaseKey = sceneKey;
                _sceneLeaseOwnerId = ownerId;
                _sceneLeaseOwner = owner;
                _sceneLeaseSceneHandle = GetActiveSceneHandle();

                if (_playingBossKey != null && IsPlaybackFromCurrentScene()) return true;
                return TryResumeSceneBgm();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 场景 BGM 获取失败 " + sceneKey + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 地图会话结束时释放租约。只有租约属于这个 owner 才生效；owner 可以已被销毁（按实例 id 比对）。
        /// 场景曲正在放且还在同一场景时停曲；已切场景则官方早已 StopBGM，只清记账。
        /// </summary>
        internal static void ReleaseSceneBgm(UnityEngine.Object owner)
        {
            if (ReferenceEquals(owner, null)) return;
            try
            {
                if (_sceneLeaseKey == null || _sceneLeaseOwnerId != owner.GetInstanceID()) return;
                int current = GetActiveSceneHandle();
                bool sameScene = _sceneLeaseSceneHandle == 0 || current == 0 || _sceneLeaseSceneHandle == current;
                string playing = _playingSceneKey;
                ClearSceneLease();
                if (playing != null && sameScene && _playingBossKey == null)
                {
                    InvokeStopBgm();
                    ModBehaviour.DevLog(LogPrefix + "停止场景 BGM: " + playing);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 场景 BGM 释放失败: " + e.Message);
                ClearSceneLease();
            }
        }

        internal static string PlayingSceneKey { get { return _playingSceneKey; } }

        /// <summary>租约仍属于当前场景且 owner 还活着时（重新）起播场景曲。成功返回 true。</summary>
        private static bool TryResumeSceneBgm()
        {
            if (!HasLiveSceneLease()) return false;
            BossBgmSceneEntry entry;
            if (_sceneTracks == null || !_sceneTracks.TryGetValue(_sceneLeaseKey, out entry)) return false;
            string path = ResolveSoundPath(entry.file);
            if (!FileExists(path) || !InvokePlayCustomBgm(path, entry.loop)) return false;
            _playingSceneKey = _sceneLeaseKey;
            ModBehaviour.DevLog(LogPrefix + "起播场景 BGM: " + _sceneLeaseKey);
            return true;
        }

        private static bool HasLiveSceneLease()
        {
            if (_sceneLeaseKey == null || _sceneLeaseOwner == null) return false;
            int current = GetActiveSceneHandle();
            if (_sceneLeaseSceneHandle != 0 && current != 0 && current != _sceneLeaseSceneHandle)
            {
                // 跨局残留：会话没走到释放就切了场景，官方切场景时已经停过曲子
                ClearSceneLease();
                return false;
            }
            return true;
        }

        private static void ClearSceneLease()
        {
            _sceneLeaseKey = null;
            _sceneLeaseOwnerId = 0;
            _sceneLeaseOwner = null;
            _sceneLeaseSceneHandle = 0;
            _playingSceneKey = null;
        }

        #endregion

        /// <summary>
        /// 播一次性 stinger。走 ModBehaviour.PlaySoundEffect（内部是官方 PostCustomSFX），
        /// 不占 bgmSource，因此不会打断正在放的循环 BGM。
        /// </summary>
        internal static void PlayStinger(string eventKey)
        {
            try
            {
                EnsureTableLoaded();
                if (string.IsNullOrEmpty(eventKey)) return;

                string file;
                if (!_stingerFiles.TryGetValue(eventKey, out file)) return;

                string path = ResolveSoundPath(file);
                if (!FileExists(path)) return;

                ModBehaviour owner = ModBehaviour.Instance;
                if (owner == null) return;
                owner.PlaySoundEffect(path);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] stinger 播放失败 " + eventKey + ": " + e.Message);
            }
        }

        /// <summary>
        /// 切场景后的状态复位。**不调 StopBGM**：官方在场景加载时已经停过，
        /// 这里只清「在放什么」的记账。
        ///
        /// 注意：调用它不是必须的——播放记账靠 _playingSceneHandle 自愈，
        /// 没有任何调用点时行为也正确。提供它只是为了让确有场景回调的模块能主动清干净。
        ///
        /// 【为什么至今零调用点，且**不要**接进 ModBehaviour.OnSceneLoaded】
        ///   2026-09-03 复核结论：接线会是净回归，不是修复。
        ///   OnSceneLoaded 不区分 LoadSceneMode，而本方法**无条件**清 _ownerLeases；
        ///   自愈路径 EnsureOwnerLeasesForCurrentScene 只在活动场景 handle 真的变了时才清。
        ///   additive 加载时活动场景不变：接线版会在 Boss 战中途抹掉租约，
        ///   之后 _playingBossKey 为 null，ReleaseBossBgm 提前返回、永远走不到 StopBossBgm，
        ///   曲子会一直放到下一次真正切场景。
        ///
        ///   而唯一的行为差量 _nextActivationOrder 归零既无害也无用：它只被
        ///   GetMostRecentLiveLease 读，那个方法只遍历 _ownerLeases——而 _ownerLeases
        ///   在上一行已经被清空了。所以接线换不到任何正确性。
        ///
        ///   本方法保留给「将来确有单场景回调的模块」，届时由那个模块自己调。
        /// </summary>
        internal static void NotifySceneChanged()
        {
            _ownerLeases.Clear();
            _playingBossKey = null;
            _playingSceneHandle = 0;
            _nextActivationOrder = 0L;
        }

        /// <summary>当前活动场景的 handle；取不到时返回 0。</summary>
        private static int GetActiveSceneHandle()
        {
            try
            {
                return UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>播放记账是否产生自当前场景（否则是上一局的残留）。</summary>
        private static bool IsPlaybackFromCurrentScene()
        {
            int current = GetActiveSceneHandle();
            if (current == 0 || _playingSceneHandle == 0)
            {
                // 拿不到场景信息时保守认为「还在同一局」：宁可少停一次，
                // 也不要把玩家正在听的曲子误判成陈旧记账而反复重启。
                return true;
            }
            return current == _playingSceneHandle;
        }

        #endregion

        #region 官方 AudioManager 反射

        private static void EnsureAudioMethodsResolved()
        {
            if (_audioMethodsResolved) return;
            _audioMethodsResolved = true;

            try
            {
                Type audioManagerType = Type.GetType("Duckov.AudioManager, TeamSoda.Duckov.Core");
                if (audioManagerType == null)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 找不到官方 AudioManager，BGM 功能不可用");
                    return;
                }

                // PlayCustomBGM(string filePath, bool loop = true)。带默认参数，
                // 反射 Invoke 必须显式补齐两个实参，不能只传一个。
                _playCustomBgmMethod = audioManagerType.GetMethod(
                    "PlayCustomBGM",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[] { typeof(string), typeof(bool) },
                    null);

                _stopBgmMethod = audioManagerType.GetMethod(
                    "StopBGM",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null);

                if (_playCustomBgmMethod == null)
                {
                    ModBehaviour.DevLog(LogPrefix + "[WARNING] 官方 PlayCustomBGM 签名不匹配（游戏更新？）");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 解析官方 AudioManager 失败: " + e.Message);
            }
        }

        private static bool InvokePlayCustomBgm(string path, bool loop)
        {
            EnsureAudioMethodsResolved();
            if (_playCustomBgmMethod == null) return false;
            try
            {
                // 返回值是 FMOD.Studio.EventInstance?，本程序集没引用 FMOD，只能装箱留着给 Level 用。
                _bgm = _playCustomBgmMethod.Invoke(null, new object[] { path, loop });
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] PlayCustomBGM 调用失败: " + e.Message);
                return false;
            }
        }

        /// <summary>重招落地时把配乐压一压。只动自己正在放的那一首；换曲、重放都从原来的响度起。</summary>
        internal static void Level(string bossKey, float volume)
        {
            Exception error;
            if (_bgm != null && string.Equals(_playingBossKey, bossKey, StringComparison.Ordinal))
                BossRushOfficialAudio.TrySetEventVolume(_bgm, volume, out error);
        }

        private static void InvokeStopBgm()
        {
            _bgm = null;
            EnsureAudioMethodsResolved();
            if (_stopBgmMethod == null) return;
            try
            {
                _stopBgmMethod.Invoke(null, null);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] StopBGM 调用失败: " + e.Message);
            }
        }

        #endregion

        #region 工具与生命周期

        private static bool FileExists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;

            bool exists;
            if (_fileExists.TryGetValue(path, out exists)) return exists;

            try
            {
                exists = File.Exists(path);
            }
            catch (Exception)
            {
                exists = false;
            }
            _fileExists[path] = exists;
            return exists;
        }

        /// <summary>宿主销毁时的静态缓存复位。</summary>
        internal static void ResetStaticCaches()
        {
            try
            {
                // 先撤场景租约：宿主销毁时 StopBossBgm 不能再把场景曲接回来
                bool scenePlaying = _playingSceneKey != null;
                ClearSceneLease();
                StopBossBgm();
                if (scenePlaying) InvokeStopBgm();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 复位 BGM 协调器失败: " + e.Message);
            }

            _tableLoadAttempted = false;
            _bossTracks = null;
            _stingerFiles = null;
            _jukebox = null;
            _sceneTracks = null;
            ClearSceneLease();
            _playingBossKey = null;
            _playingSceneHandle = 0;
            _ownerLeases.Clear();
            _nextActivationOrder = 0L;
            _fileExists.Clear();
            _playCustomBgmMethod = null;
            _stopBgmMethod = null;
            _audioMethodsResolved = false;
        }

        #endregion
    }
}
