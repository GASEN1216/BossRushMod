// ============================================================================
// BestiaryMapChampion.cs - 钓出来的冠军之影（P9，计划 6.10、6.11）：地图版，直接调征程底下的生成工厂
// ============================================================================
// 不走征程入口（CampaignFinalBoss 要终章契约、竞技场与路牌，在农场镇一定被拒，计划 6.10）：
//   SandstormChampionBoss.SpawnAsync(owner, 水边落点, isCurrent, false, 钓点所在子场景, 钓点坐标, 40 m)。
//   后三个参数是工厂与控制器为地图版加的：角色建在钓点子场景，存活判定看这个子场景还在不在（在农场镇里换子场景不提前收场），
//   场地圆心是钓点、离钓点超过 40 m 就暴怒；工厂不备星阙（控制器没有奖励可插，专属掉落交给 6.11 的统一结算）。征程不传这三个参数，行为不变。
// isCurrent 绑这一趟的关卡与钓点子场景；工厂返回后把生命重设成 20000（2026-12-22 由 40000 下调，四匣打完；覆盖工厂的 5000），
//   再标成地图版 Boss（P10 BestiaryMapBossLoot.MarkMapVersion）：倒下时官方 OnDead 前缀那一行做统一结算——当天没发过才掷星阙、
//   真放进尸体箱才记当天发过，没出给 3 个岚晶；岚潮后技能 ×2（加强表的生命就是 20000，重设一次不变）。
// 击杀：和百兽志家族同一口径（只认凶手是主角或伙伴），由 BestiaryLedger.CollectKill 经 KillIdOf 认出这只，记一次「目录外 Boss 击杀」
//   （稳定 Boss id BossId，不写征程任何存档、不上报征程目标）；鸭皇图鉴那一次由控制器自己的 OnBossDead 记（实例去重）。
// 每帧只读一次 Health.IsDead（不订死亡事件），倒下记读数、放手。
// 一趟同时最多一只（Busy 时钓鱼判档按前提不满足处理，水面翻一下）。
// ============================================================================

using System;
using ItemStatsSystem;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryMapChampion
    {
        /// <summary>稳定 Boss id（计划 6.11：按它记击杀与「上次成功发专属掉落的游戏日」；不用显示名或 preset 名，改名不影响存档）。</summary>
        internal const string BossId = "map_sandstorm_champion";
        /// <summary>鸭王征程终章（守擂的那个 = 冠军之影）。只读它的状态，不写。</summary>
        internal const string CampaignFinalChapter = "ch6";

        private CharacterMainControl boss;
        private LevelManager level;
        private bool spawning, settled;

        // ---- 读数（F3 读回） ----
        internal int Spawned, Downed, Failed;
        internal string LastFailure;
        internal Vector3 LastSpawnAt;

        internal bool Spawning { get { return spawning; } }
        internal bool Alive { get { return boss != null && boss.Health != null && !boss.Health.IsDead; } }
        /// <summary>正在生成或场上已有一只：钓鱼判档按前提不满足处理。</summary>
        internal bool Busy { get { return spawning || Alive; } }
        internal CharacterMainControl Boss { get { return boss; } }

        /// <summary>前提之一：在鸭王征程里打赢过一次冠军之影（终章已交付或待交付）。只读征程状态。</summary>
        internal static bool CampaignBeaten()
        {
            // 拆分版：冠军之影归鸭王征程，征程包没生效时按没打赢算（钓不出它，也就不出星阙）
            if (!BossRushPacks.IsOn(BossRushPackIds.Campaign)) return false;
#if BOSSRUSH_DEV
            if (DevForceCampaignBeaten.HasValue) return DevForceCampaignBeaten.Value;
#endif
            try
            {
                CampaignChapterState s = CampaignProgressService.GetState(CampaignFinalChapter);
                return s == CampaignChapterState.Completed || s == CampaignChapterState.ReadyToDeliver;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 在钓点旁升起一只。done(true) 表示场上真的有了一只（调用方这时才扣饵）；false 表示没刷成（不扣饵、提示一句见闻）。
        /// bobber 是官方落钩点，player 是主角此刻的位置（落点要从主角那里走得到）。
        /// </summary>
        internal async void Spawn(ModBehaviour owner, Scene ownerScene, Vector3 bobber, Vector3 player, Func<bool> stillRequested, Action<bool> done)
        {
            if (spawning) { if (done != null) done(false); return; }
            spawning = true;
            CharacterMainControl created = null;
            bool ok = false;
            try
            {
                LevelManager current = LevelManager.Instance;
                int slot = SavesSystem.CurrentSlot;
                Vector3 position;
                Func<bool> isCurrent = () => owner != null && current != null && LevelManager.Instance == current
                    && SavesSystem.CurrentSlot == slot && ownerScene.IsValid() && ownerScene.isLoaded
                    && (stillRequested == null || stillRequested());
                if (stillRequested == null || !isCurrent()) throw new InvalidOperationException("not_in_raid");
                if (!TryRiseAt(bobber, player, 0.15f, out position)) throw new InvalidOperationException("no_ground_by_the_water");
                Vector3 center = new Vector3(BestiaryFishingRules.FarmSpotX, BestiaryFishingRules.FarmSpotY, BestiaryFishingRules.FarmSpotZ);
                created = await SandstormChampionBoss.SpawnAsync(owner, position, isCurrent, false, ownerScene, center, BestiaryFishingRules.ChampionEnrageRadius);
                if (created == null) throw new InvalidOperationException("factory_returned_null");
                if (!isCurrent()) throw new InvalidOperationException("scene_gone");
                // 生命按计划 6.11 的表重设：工厂里先设 5000 再套征程那套 Boss 倍率（底值乘倍率、另挂一条生命百分比），地图版两样都不要。
                Stat hp = created.CharacterItem.GetStat("MaxHealth");
                if (hp == null) throw new InvalidOperationException("max_health_stat_missing");
                hp.RemoveAllModifiersFromSource(typeof(BossStatScaling));
                hp.BaseValue = BestiaryFishingRules.ChampionMapHealth;
                // 星阙走 P10 统一结算与每日上限；标不上时这只倒下不出星阙（工厂地图版不备），记一条警告。
                if (BestiaryMapBossLoot.MarkMapVersion(created, MapBossIds.SandstormChampion) == null)
                    Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + "冠军之影没标上地图版（这只倒下不出星阙）");
                created.Health.SetHealth(created.Health.MaxHealth);
                if (!isCurrent()) throw new OperationCanceledException("cast_gone");
                // 工厂把 isCurrent 交给战斗控制器；留场后只保留关卡与槽位门控。
                stillRequested = null;
                boss = created;
                level = current;
                settled = false;
                created = null;
                ok = true;
                Spawned++;
                LastSpawnAt = position;
                LastFailure = null;
                // 水面鼓起、沙柱升起（计划 6.13「小动物与彩蛋」，FX-B2）。
                BestiaryAbilityFx.ChampionRise(bobber, position);
                BossSignatureTell.Say(created, L10n.T("连水底下的沙，你也敢往外扯？", "Even the sand beneath the water—you dare haul it up?"), 3.0f);
                Debug.Log(BestiaryFishingRuntime.LogPrefix + "钓出冠军之影 at=" + position.ToString("F1") + " hp=" + BestiaryFishingRules.ChampionMapHealth);
            }
            catch (Exception e)
            {
                Failed++;
                LastFailure = e is OperationCanceledException ? "cancelled" : e.Message;
                Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + "冠军之影没升起来（不扣饵）: " + LastFailure);
            }
            finally
            {
                spawning = false;
                if (created != null) UnityEngine.Object.Destroy(created.gameObject);
                if (done != null)
                {
                    try { done(ok); }
                    catch (Exception e) { Debug.LogWarning(BestiaryFishingRuntime.LogPrefix + "钓鱼收尾出错: " + e.Message); }
                }
            }
        }

        /// <summary>
        /// 岸上落点（冠军之影与赤月夜家族共用）：从落钩点朝主角方向 4–8 m、左右错开，候选高度取主角脚下
        /// （BestiaryFishingRules.RiseCandidate：落钩点在水面，比岸低），取第一个从主角那里走得到、离主角至少 4 m 的点。
        /// </summary>
        internal static bool TryRiseAt(Vector3 bobber, Vector3 player, float lift, out Vector3 position)
        {
            position = Vector3.zero;
            float minimum = BestiaryFishingRules.RiseMinFromPlayer * BestiaryFishingRules.RiseMinFromPlayer;
            for (int k = 0; k < BestiaryFishingRules.RiseTries; k++)
            {
                float x, y, z;
                BestiaryFishingRules.RiseCandidate(bobber.x, bobber.z, player.x, player.y, player.z, k, out x, out y, out z);
                Vector3 resolved;
                if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(x, y, z), player, 3f, lift, out resolved)) continue;
                Vector3 gap = resolved - player;
                gap.y = 0f;
                if (gap.sqrMagnitude < minimum || !FieldAdventureRoute.IsWalkable(player, resolved)) continue;
                position = resolved;
                return true;
            }
            return false;
        }

        /// <summary>每帧（只在场上有一只时做事）：倒下了就记一次，场景没了就放手。</summary>
        internal void Frame()
        {
            if (ReferenceEquals(boss, null)) return;
            if (boss == null || level == null || LevelManager.Instance != level) { Forget(); return; }
            if (settled || boss.Health == null || !boss.Health.IsDead) return;
            settled = true;
            OnDown(boss.transform.position);
        }

        /// <summary>
        /// 倒下：只记读数（击杀由 BestiaryLedger.CollectKill 按凶手是主角或伙伴记，专属掉落由 P10 统一结算在官方 OnDead 前缀里发）。
        /// </summary>
        private void OnDown(Vector3 at)
        {
            Downed++;
            Debug.Log(BestiaryFishingRuntime.LogPrefix + "钓出来的冠军之影倒下 at=" + at.ToString("F1"));
        }

        /// <summary>
        /// 官方死亡派发里认这只是不是钓出来的冠军之影（BestiaryLedger.CollectKill 调，过滤与家族同一套）：是就返回 BossId，否则空。
        /// 只做两次引用比较，不查组件。
        /// </summary>
        internal static string KillIdOf(CharacterMainControl victim)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryFishingRuntime fishing = module != null ? module.Fishing : null;
            return fishing != null && victim != null && ReferenceEquals(fishing.Champion.Boss, victim) ? BossId : null;
        }

        private void Forget()
        {
            boss = null;
            level = null;
            settled = false;
        }

        /// <summary>出图 / 模块销毁：只放手（Boss 是关卡里的官方角色，跟着关卡走）。</summary>
        internal void Close()
        {
            Forget();
        }

#if BOSSRUSH_DEV
        /// <summary>F3：把「征程里打赢过冠军之影」当成真（只在内存，不写征程存档）。</summary>
        internal static bool? DevForceCampaignBeaten;

        /// <summary>F3：清场（不算击杀，不经伤害与死亡）。</summary>
        internal void DevClear()
        {
            if (boss != null) UnityEngine.Object.Destroy(boss.gameObject);
            Forget();
        }

        internal string DevDescribe()
        {
            return "champion alive=" + Alive + " spawning=" + spawning + " spawned=" + Spawned + " downed=" + Downed + " failed=" + Failed
                + (LastFailure != null ? " fail=" + LastFailure : "");
        }
#endif
    }
}
